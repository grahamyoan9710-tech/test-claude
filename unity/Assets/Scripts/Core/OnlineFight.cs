using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace ClashHorizon.Core
{
    // Carries packets between two players; they can get lost, late, doubled or swapped. UdpLink, or RelayLink through Unity.
    public interface ILink : IDisposable
    {
        void Send(byte[] data, int length);
        int Receive(byte[] into);  // the packet's length, 0: none waiting
        void Accept();             // the last packet's sender is the other player: from now on only them
    }

    // A fight between two machines with rollback: each plays its own inputs at once and guesses the other player's (the same as
    // before). When a guess was wrong, the fight goes back to that frame and replays with the real input.
    // Only inputs travel, so both fights must compute the same bits: see FloatRounding.cs and MathUtil.Sin.
    // Connected, the players are in the room; a fight starts when both are ready, and Rest() brings them back there for the next one.
    public sealed class OnlineFight
    {
        public enum Status { Connecting, Room, Playing, Left, Lost, OtherVersion, Desync }

        public const int kDelay = 2;       // frames before a player's own input plays: hides most rollbacks
        const int kMaxGuess = 8;           // frames played without news before waiting (133 ms)
        const int kSilence = 300;          // frames without a packet: the other player is gone
        const int kRing = 128, kSnaps = 16, kCheckEvery = 30, kMaxSent = 40;
        const byte kRoom = 1, kStart = 2, kInputs = 3, kBye = 4;

        public Status State { get; private set; } = Status.Connecting;
        public Match Match { get; private set; }  // null until connected; another object after each rollback
        public int Port { get; }                  // this machine's player: 0 hosts, 1 joins
        public bool Ready = true;                 // this player wants the fight; a menu asks them first
        public int Character;                     // theirs; not to change once ready
        public int Other { get; private set; }    // the other player's
        public bool OtherReady { get; private set; }
        public int Ping { get; private set; }     // ms there and back, measured in the room
        public MatchConfig Rules { get; private set; }  // the host's: arena, stocks, orbs, weapons
        public int Frame => frame;                // the next frame to play
        public (int frame, uint sum) Checked => (checkFrame, check);  // the last frame compared with the other machine
        public int Rollbacks { get; private set; }
        public int LongestRollback { get; private set; }

        readonly ILink link;
        readonly uint version;
        uint id;                     // the seed of this fight, or of the last one in the room (0: none yet)
        static readonly Stopwatch clock = Stopwatch.StartNew();
        int heard, heardAt;          // the other machine's clock in its last room packet, and ours then
        int frame;
        int got = -1;                // the other player's inputs are known up to here
        int acked = -1;              // and they have ours up to here
        int queued = kDelay - 1;     // ours are chosen up to here
        int wrong = int.MaxValue;    // the first frame played on a wrong guess
        int silent, updates;
        readonly ulong[] mine = new ulong[kRing], theirs = new ulong[kRing], guessed = new ulong[kRing];
        readonly Match[] snaps = new Match[kSnaps];  // the fight before each of the last frames
        readonly List<GameEvent>[] played = new List<GameEvent>[kSnaps];
        readonly List<GameEvent> fresh = new List<GameEvent>(), known = new List<GameEvent>();
        readonly InputState[] inputs = new InputState[4];
        int theirFrame, theirLead, lastWait;
        float ahead;                 // how many frames this machine runs before the other one
        int nextCheck = kCheckEvery, checkFrame, theirCheckFrame;
        uint check, theirCheck;
        readonly byte[] packet = new byte[1200];

        OnlineFight(ILink link, int port, int character, string version)
        {
            (this.link, Port, Character) = (link, port, character);
            this.version = Fingerprint(version);
        }

        // rules: the stage, the stocks and the drops; its fighters are replaced by the two players'.
        public static OnlineFight Host(ILink link, MatchConfig rules, int character, string version) =>
            new OnlineFight(link, 0, character, version) { Rules = rules.Clone() };
        public static OnlineFight Join(ILink link, int character, string version) => new OnlineFight(link, 1, character, version) { Rules = new MatchConfig() };

        // Two games can play together when 10 s of a CPU fight end the same on both: same rules, same float bits.
        static uint Fingerprint(string version)
        {
            var c = new MatchConfig();
            c.slots[0] = new MatchConfig.Slot(true, 0, true, 9);
            c.slots[1] = new MatchConfig.Slot(true, 1, true, 9);
            var m = new Match(c);
            var brains = new[] { new CpuBrain(9, 1), new CpuBrain(9, 2) };
            var ins = new InputState[4];
            for (int i = 0; i < 600; ++i)
            {
                for (int k = 0; k < 2; ++k) ins[k] = brains[k].Think(m, k);
                m.Step(ins);
            }
            uint h = m.Checksum();
            foreach (char ch in version) h = (h ^ ch) * 16777619u;
            return h;
        }

        // Call 60 times a second. True when the fight moved: draw it, its events are the ones not shown yet.
        public bool Update(InputState local)
        {
            ++silent;
            Receive();
            if (State == Status.Room && Port == 0 && Ready && OtherReady)
            {
                if (id != 0) Rules.seed = Math.Max(1u, Rules.seed * 1664525u + 1013904223u);  // a rematch
                Rules.slots[0] = new MatchConfig.Slot(true, Character, false, 5, 0);
                Rules.slots[1] = new MatchConfig.Slot(true, Other, false, 5, 1);
                Rules.slots[2] = Rules.slots[3] = MatchConfig.Slot.Default;
                Begin();
                Send(kStart);
            }
            else if ((State == Status.Connecting || State == Status.Room) && updates % 10 == 1) Send(kRoom);
            if ((State == Status.Room || State == Status.Playing) && silent > kSilence) State = Status.Lost;
            if (State != Status.Playing) return false;

            fresh.Clear();
            bool moved = wrong < frame;
            if (moved) Replay();
            wrong = int.MaxValue;
            if (frame - got <= kMaxGuess && !Early())
            {
                mine[++queued % kRing] = local.Pack();
                Play(frame++);
                moved = true;
            }
            Verify();
            Send(kInputs);
            Match.events.Clear();
            Match.events.AddRange(fresh);
            return moved;
        }

        // Instead of Update while no fight frame plays (a wipe, the versus screen): the other player still hears from this machine,
        // however long its frames take. Unity Relay drops a player silent for 10 s.
        public void Listen()
        {
            Receive();
            if (updates % 10 == 1 && (State == Status.Connecting || State == Status.Room || State == Status.Playing)) Send(State == Status.Playing ? kInputs : kRoom);
        }

        void Receive()
        {
            ++updates;
            for (int n = 0, len; n < 64 && (len = link.Receive(packet)) > 0; ++n) Read(len);
        }

        public void Leave()
        {
            if (State == Status.Playing || State == Status.Room) for (int i = 0; i < 3; ++i) Send(kBye);  // one can get lost
            State = Status.Left;
            link.Dispose();
        }

        // The fight is over: back to the room, not ready.
        public void Rest()
        {
            if (State == Status.Playing) (State, Ready, OtherReady, silent) = (Status.Room, false, false, 0);
        }

        void Begin()
        {
            id = Rules.seed;
            Match = new Match(Rules.Clone());
            (frame, got, acked, queued, wrong) = (0, -1, -1, kDelay - 1, int.MaxValue);
            (theirFrame, theirLead, lastWait, ahead) = (0, 0, 0, 0.0f);
            (nextCheck, checkFrame, theirCheckFrame, check, theirCheck) = (kCheckEvery, 0, 0, 0, 0);
            (Rollbacks, LongestRollback) = (0, 0);
            Array.Clear(mine, 0, kRing);
            for (int i = 0; i < kSnaps; ++i) played[i] = new List<GameEvent>();
            silent = 0;
            State = Status.Playing;
        }

        void Play(int f)
        {
            snaps[f % kSnaps] = Match.Clone();
            ulong other = got < 0 ? 0 : theirs[Math.Min(f, got) % kRing];
            guessed[f % kRing] = other;
            inputs[Port] = InputState.Unpack(mine[f % kRing]);
            inputs[1 - Port] = InputState.Unpack(other);
            Match.Tick(inputs);
            var log = played[f % kSnaps];
            log.Clear();
            log.AddRange(Match.events);
            foreach (var e in log)
            {
                int k = known.FindIndex(o => o.type == e.type && o.a == e.a && o.b == e.b);
                if (k >= 0) known.RemoveAt(k);  // already seen and heard before the rollback
                else fresh.Add(e);
            }
        }

        void Replay()
        {
            ++Rollbacks;
            LongestRollback = Math.Max(LongestRollback, frame - wrong);
            known.Clear();
            for (int f = wrong; f < frame; ++f) known.AddRange(played[f % kSnaps]);
            Match = snaps[wrong % kSnaps];
            for (int f = wrong; f < frame; ++f) Play(f);
            known.Clear();
        }

        // The machine that runs before the other one waits a frame now and then, or only the other one would roll back.
        bool Early()
        {
            ahead += ((frame - theirFrame - theirLead) * 0.5f - ahead) * 0.05f;
            if (ahead < 0.75f || updates - lastWait < 20) return false;
            lastWait = updates;
            return true;
        }

        // Every 30 frames, both compare a frame whose inputs are all known.
        void Verify()
        {
            for (; nextCheck < frame && nextCheck <= got + 1; nextCheck += kCheckEvery)
                (checkFrame, check) = (nextCheck, snaps[nextCheck % kSnaps].Checksum());
            if (checkFrame > 0 && checkFrame == theirCheckFrame && check != theirCheck) State = Status.Desync;
        }

        void Send(byte kind)
        {
            using (var stream = new MemoryStream(packet))
            using (var w = new BinaryWriter(stream))
            {
                w.Write(kind);
                w.Write(id);
                if (kind == kRoom || kind == kStart)
                {
                    w.Write(version); w.Write((byte)Character); w.Write((byte)Other); w.Write(Ready);
                    w.Write((byte)Rules.stage); w.Write((byte)Rules.stocks); w.Write(Rules.items); w.Write(Rules.weapons);
                    int now = (int)clock.ElapsedMilliseconds;
                    w.Write(now); w.Write(heardAt == 0 ? 0 : heard + now - heardAt);  // their clock now, the trip here aside
                }
                if (kind == kInputs)
                {
                    int n = Math.Min(queued - acked, kMaxSent);
                    w.Write(got); w.Write(frame); w.Write((sbyte)Math.Clamp(frame - theirFrame, -99, 99)); w.Write(checkFrame); w.Write(check);
                    w.Write(acked + 1); w.Write((byte)n);
                    for (int f = acked + 1; n > 0; ++f, --n) { w.Write((uint)mine[f % kRing]); w.Write((ushort)(mine[f % kRing] >> 32)); }
                }
                link.Send(packet, (int)stream.Position);
            }
        }

        void Read(int length)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(packet, 0, length))) Read(r);
            }
            catch (EndOfStreamException) { }  // cut or not ours
        }

        void Read(BinaryReader r)
        {
            byte kind = r.ReadByte();
            uint from = r.ReadUInt32();
            if (kind == kRoom || kind == kStart)
            {
                uint v = r.ReadUInt32();
                if (v != version)
                {
                    if (Port == 1 && State == Status.Connecting) State = Status.OtherVersion;  // the host waits for another player
                    return;
                }
                int theirs = r.ReadByte(), ours = r.ReadByte();
                bool ready = r.ReadBoolean();
                var rules = new MatchConfig { stage = r.ReadByte(), stocks = Math.Max((int)r.ReadByte(), 1), items = r.ReadBoolean(), weapons = r.ReadBoolean() };
                int sent = r.ReadInt32(), echo = r.ReadInt32();
                if (Math.Max(theirs, ours) >= Roster.All().Count || rules.stage >= Stage.List().Count) return;
                if (State == Status.Playing && Port == 0 && kind == kRoom && from != id) Send(kStart);  // ours got lost
                if (State != Status.Connecting && State != Status.Room) return;
                if (kind == kRoom ? from != id || heardAt != 0 && sent < heard : from == id || Port == 0) return;  // late
                if (State == Status.Connecting) { link.Accept(); State = Status.Room; }
                int now = (int)clock.ElapsedMilliseconds;
                (Other, OtherReady, heard, heardAt, silent) = (theirs, ready, sent, now, 0);
                if (echo > 0) Ping = Ping == 0 ? now - echo : Math.Min(now - echo, Ping + 4);  // the network's: a slow frame at either end does not count
                if (Port == 0) return;
                Rules = rules;
                if (kind == kRoom) return;
                Rules.seed = from;
                Rules.slots[0] = new MatchConfig.Slot(true, theirs, false, 5, 0);
                Rules.slots[1] = new MatchConfig.Slot(true, ours, false, 5, 1);
                Begin();
                return;
            }
            if (State != Status.Playing && State != Status.Room || from != id) return;
            if (kind == kBye) { State = Status.Left; return; }
            silent = 0;
            if (kind != kInputs || State == Status.Room) return;  // in the room: they are still at the end of the last fight
            int ack = r.ReadInt32(), at = r.ReadInt32(), lead = r.ReadSByte(), cf = r.ReadInt32();
            uint c2 = r.ReadUInt32();
            if (ack > acked && ack <= queued) acked = ack;
            if (at >= theirFrame) (theirFrame, theirLead) = (at, lead);
            if (cf > theirCheckFrame) (theirCheckFrame, theirCheck) = (cf, c2);
            int first = r.ReadInt32(), count = r.ReadByte();
            for (int f = first; f < first + count; ++f)
            {
                ulong v = r.ReadUInt32() | (ulong)r.ReadUInt16() << 32;
                if (f != got + 1 || f >= frame + kRing / 2) continue;
                theirs[f % kRing] = v;
                got = f;
                if (f < frame && guessed[f % kRing] != v) wrong = Math.Min(wrong, f);
            }
        }
    }
}
