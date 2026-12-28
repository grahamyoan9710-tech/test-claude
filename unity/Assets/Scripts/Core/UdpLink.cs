using System;
using System.Net;
using System.Net.Sockets;

namespace ClashHorizon.Core
{
    // Direct UDP between two machines: the same PC, the same network, or an open port. Players behind routers need a relay service.
    public sealed class UdpLink : ILink
    {
        public const int kPort = 7777;
        readonly Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
        EndPoint last;
        EndPoint other;  // the only sender listened to, once known

        public static UdpLink Host(int port)
        {
            var l = new UdpLink();
            l.socket.Bind(new IPEndPoint(IPAddress.Any, port));
            return l;
        }

        public static UdpLink Join(string host, int port)
        {
            var l = new UdpLink();
            l.socket.Bind(new IPEndPoint(IPAddress.Any, 0));
            l.other = new IPEndPoint(Array.Find(Dns.GetHostAddresses(host), a => a.AddressFamily == AddressFamily.InterNetwork), port);
            return l;
        }

        public int LocalPort => ((IPEndPoint)socket.LocalEndPoint).Port;
        public void Accept() => other = last;

        public void Send(byte[] data, int length)
        {
            var to = other ?? last;
            if (to == null) return;
            try { socket.SendTo(data, length, SocketFlags.None, to); }
            catch (SocketException) { }  // like a lost packet
        }

        public int Receive(byte[] into)
        {
            for (int tries = 0; tries < 64; ++tries)
            {
                try
                {
                    if (socket.Available == 0) return 0;
                    EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    int n = socket.ReceiveFrom(into, ref from);
                    if (n == 0 || other != null && !from.Equals(other)) continue;
                    last = from;
                    return n;
                }
                catch (SocketException) { }  // Windows: the other game closed its port, or a packet too big
            }
            return 0;
        }

        public void Dispose() => socket.Dispose();
    }
}
