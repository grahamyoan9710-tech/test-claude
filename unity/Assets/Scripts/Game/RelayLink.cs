using System;
using System.Linq;
using System.Threading.Tasks;
using ClashHorizon.Core;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using Unity.Services.Qos;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace ClashHorizon.Game
{
    // Two players through Unity Relay: the host gets a 6-sign code, the other one types it. Works behind any router, on PC and phone.
    public sealed class RelayLink : ILink
    {
        public string Code { get; private set; }  // the host's, to give to the other player
        NetworkDriver driver;
        NetworkConnection other;
        bool accepted, read;  // read: this update's packets are being read

        // connection: the host's when joining; default: wait for the other player
        public RelayLink(NetworkDriver driver, NetworkConnection connection = default) => (this.driver, other) = (driver, connection);

        public static async Task<RelayLink> Host(string profile = null)
        {
            await SignIn(profile);
            var room = await RelayService.Instance.CreateAllocationAsync(1, await Nearest());
            string code = await RelayService.Instance.GetJoinCodeAsync(room.AllocationId);
            Debug.Log("online: relay in " + room.Region);
            var link = new RelayLink(Driver(room.ToRelayServerData(RelayProtocol.DTLS))) { Code = code };
            if (link.driver.Bind(NetworkEndpoint.AnyIpv4) == 0 && link.driver.Listen() == 0) return link;
            link.Dispose();
            throw new InvalidOperationException("Relay: no free network port");
        }

        // The region with the best ping. Left to itself, Unity takes the first of its list (the US) when all its pings are lost.
        static async Task<string> Nearest()
        {
            try
            {
                var pings = await QosService.Instance.GetSortedRelayQosResultsAsync(null);  // only the regions that answered
                Debug.Log("online: pings " + string.Join(", ", pings.Select(p => $"{p.Region} {p.AverageLatencyMs} ms")));
                if (pings.Count > 0) return pings[0].Region;
            }
            catch (Exception e) { Debug.LogWarning("online: no pings, " + e.Message); }
            double utc = TimeZoneInfo.Local.BaseUtcOffset.TotalHours;
            if (utc < -1.0 || utc > 4.0) return null;  // Unity's default
            return (await RelayService.Instance.ListRegionsAsync()).Find(r => r.Id.StartsWith("europe", StringComparison.Ordinal))?.Id;
        }

        // A wrong code throws RelayServiceException.
        public static async Task<RelayLink> Join(string code, string profile = null)
        {
            await SignIn(profile);
            var room = await RelayService.Instance.JoinAllocationAsync(code);
            var driver = Driver(room.ToRelayServerData(RelayProtocol.DTLS));
            return new RelayLink(driver, driver.Connect());
        }

        // An anonymous player, kept on this machine; profile: another one, for a second copy of the game on the same PC.
        static async Task SignIn(string profile)
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync(profile == null ? new InitializationOptions() : new InitializationOptions().SetProfile(profile));
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        static NetworkDriver Driver(RelayServerData server)
        {
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref server);
            return NetworkDriver.Create(settings);
        }

        public void Accept() => accepted = true;

        public void Send(byte[] data, int length)
        {
            if (!other.IsCreated || driver.BeginSend(other, out var w, length) != 0) return;  // like a lost packet
            w.WriteBytes(new Span<byte>(data, 0, length));
            driver.EndSend(w);
            driver.ScheduleFlushSend().Complete();
        }

        // Call until it returns 0: the network moves on once per round.
        public int Receive(byte[] into)
        {
            if (!read)
            {
                driver.ScheduleUpdate().Complete();
                if (!other.IsCreated && !accepted) other = driver.Accept();
            }
            read = true;
            while (other.IsCreated)
            {
                var e = driver.PopEventForConnection(other, out var r);
                if (e == NetworkEvent.Type.Empty) break;
                if (e == NetworkEvent.Type.Disconnect) other = default;
                if (e != NetworkEvent.Type.Data || r.Length > into.Length) continue;
                int n = r.Length;
                r.ReadBytes(new Span<byte>(into, 0, n));
                return n;
            }
            read = false;
            return 0;
        }

        public void Dispose()
        {
            if (other.IsCreated) driver.Disconnect(other);
            driver.ScheduleFlushSend().Complete();  // the goodbye too
            driver.Dispose();
        }
    }
}
