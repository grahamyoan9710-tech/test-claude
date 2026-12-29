using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ClashHorizon.Core;
using ClashHorizon.Game;
using Unity.Networking.Transport;
using UnityEngine.InputSystem;

namespace ClashHorizon.Tests
{
    public class OnlineTests
    {
        // A friend's code is typed key by key, without the desktop's text input: a digit needs no Shift, the other keys give nothing.
        // No letter here: asking its name crashes the editor when it runs without a display.
        [Test]
        public void EachKeyGivesItsSign()
        {
            Assert.AreEqual("6789", Controls.SignOf(Key.Digit6) + Controls.SignOf(Key.Digit7) + Controls.SignOf(Key.Digit8) + Controls.SignOf(Key.Digit9));
            Assert.AreEqual("069", Controls.SignOf(Key.Digit0) + Controls.SignOf(Key.Numpad6) + Controls.SignOf(Key.Numpad9));
            Assert.AreEqual("", Controls.SignOf(Key.Enter) + Controls.SignOf(Key.Backspace) + Controls.SignOf(Key.NumpadMinus) + Controls.SignOf(Key.UpArrow));
        }

        // Two ends of a bad network: each packet takes `min` to `max` updates (so some arrive swapped), some never arrive.
        sealed class BadNet
        {
            public int now;
            readonly Rng rng = new Rng(99);
            readonly int min, max;
            readonly float loss;
            public readonly End a, b;
            public BadNet(int min, int max, float loss)
            {
                (this.min, this.max, this.loss) = (min, max, loss);
                (a, b) = (new End { net = this }, new End { net = this });
                (a.to, b.to) = (b, a);
            }
            public sealed class End : ILink
            {
                public BadNet net;
                public End to;
                readonly List<(int at, byte[] data)> box = new List<(int, byte[])>();
                public void Send(byte[] data, int length)
                {
                    if (net.rng.Chance(net.loss)) return;
                    to.box.Add((net.now + net.rng.Irange(net.min, net.max), data.AsSpan(0, length).ToArray()));
                }
                public int Receive(byte[] into)
                {
                    int i = box.FindIndex(p => p.at <= net.now);
                    if (i < 0) return 0;
                    var d = box[i].data;
                    box.RemoveAt(i);
                    d.CopyTo(into, 0);
                    return d.Length;
                }
                public void Accept() { }
                public void Dispose() { }
            }
        }

        static MatchConfig Rules(uint seed) => new MatchConfig { stage = 4, seed = seed };

        // A CPU fight's inputs, played back by both sides online and by the plain fight they are compared with.
        static List<InputState[]> Script(uint seed, int frames)
        {
            var cfg = Rules(seed);
            cfg.slots[0] = new MatchConfig.Slot(true, 0, true, 9);
            cfg.slots[1] = new MatchConfig.Slot(true, 1, true, 9);
            var m = new Match(cfg);
            var brains = new[] { new CpuBrain(9, seed), new CpuBrain(9, seed + 1) };
            var script = new List<InputState[]>();
            for (int f = 0; f < frames; ++f)
            {
                var ins = new InputState[4];
                for (int i = 0; i < 2; ++i) ins[i] = InputState.Unpack(brains[i].Think(m, i).Pack());
                m.Tick(ins);
                script.Add(ins);
            }
            return script;
        }

        static (OnlineFight host, OnlineFight guest) Connect(BadNet net, uint seed)
        {
            var host = OnlineFight.Host(net.a, Rules(seed), 0, "t");
            var guest = OnlineFight.Join(net.b, 1, "t");
            for (; net.now < 200 && (host.State != OnlineFight.Status.Playing || guest.State != OnlineFight.Status.Playing); ++net.now)
            {
                host.Update(default);
                guest.Update(default);
            }
            Assert.AreEqual((OnlineFight.Status.Playing, OnlineFight.Status.Playing), (host.State, guest.State), "connected");
            return (host, guest);
        }

        [TestCase(0, 0, 0.0f)]
        [TestCase(1, 3, 0.05f)]
        [TestCase(4, 8, 0.10f)]  // 130 to 270 ms there and back, one packet in ten lost
        [TestCase(9, 16, 0.20f)]
        public void Rollback_PlaysTheSameFight(int min, int max, float loss)
        {
            const int frames = 3600;
            var script = Script(5, frames);
            var net = new BadNet(min, max, loss);
            var sides = Connect(net, 5);
            var seen = new Dictionary<(EvType, int, int), int>();
            int updates = 0, from = sides.guest.Frame;
            for (; sides.guest.Frame < frames - 60 && updates < frames * 4; ++net.now, ++updates)
            {
                sides.host.Update(script[Math.Min(sides.host.Frame, frames - 1)][0]);
                if (sides.guest.Update(script[Math.Min(sides.guest.Frame, frames - 1)][1]))
                    foreach (var e in sides.guest.Match.events)
                        seen[(e.type, e.a, e.b)] = seen.TryGetValue((e.type, e.a, e.b), out int n) ? n + 1 : 1;
                Assert.AreEqual((OnlineFight.Status.Playing, OnlineFight.Status.Playing), (sides.host.State, sides.guest.State), $"update {updates}");
            }
            TestContext.WriteLine($"{updates} updates for {sides.guest.Frame} frames, rollbacks {sides.host.Rollbacks} and {sides.guest.Rollbacks}, " +
                                  $"longest {sides.host.LongestRollback} and {sides.guest.LongestRollback}, frames apart {sides.host.Frame - sides.guest.Frame}");

            // The plain fight, with the same inputs kDelay frames later: the same state, and no event the guest did not see
            var cfg = Rules(5);
            cfg.slots[0] = new MatchConfig.Slot(true, 0, false, 5);
            cfg.slots[1] = new MatchConfig.Slot(true, 1, false, 5, 1);
            var plain = new Match(cfg);
            var (at, sum) = sides.guest.Checked;
            Assert.Greater(at, frames - 200, "the fights were compared to the end");
            for (int f = 0; f < at; ++f)
            {
                plain.Tick(f < OnlineFight.kDelay ? new InputState[4] : script[f - OnlineFight.kDelay]);
                foreach (var e in plain.events)
                {
                    if (f < from) continue;  // shown while connecting
                    seen.TryGetValue((e.type, e.a, e.b), out int n);
                    seen[(e.type, e.a, e.b)] = n - 1;
                }
            }
            Assert.AreEqual(plain.Checksum(), sum, "the same fight as without a network");
            foreach (var kv in seen) Assert.GreaterOrEqual(kv.Value, 0, $"{kv.Key} was never shown");
            if (max == 0) Assert.LessOrEqual(sides.guest.LongestRollback, 0, "the input delay hides a good network");
        }

        [Test]
        public void Rollback_FindsADesync()
        {
            var net = new BadNet(1, 3, 0.0f);
            var (host, guest) = Connect(net, 8);
            for (int i = 0; i < 300 && host.State == OnlineFight.Status.Playing; ++i, ++net.now)
            {
                if (i == 100) guest.Match.fighters[0].percent += 0.001f;
                host.Update(default);
                guest.Update(default);
            }
            Assert.AreEqual(OnlineFight.Status.Desync, host.State);
        }

        [Test]
        public void Leaving_Silence_And_OtherVersion_AreTold()
        {
            var net = new BadNet(1, 2, 0.0f);
            var (host, guest) = Connect(net, 3);
            guest.Leave();
            for (int i = 0; i < 5; ++i, ++net.now) host.Update(default);
            Assert.AreEqual(OnlineFight.Status.Left, host.State);

            net = new BadNet(1, 2, 0.0f);
            (host, guest) = Connect(net, 3);
            for (int i = 0; i < 310; ++i, ++net.now) host.Update(default);  // the guest's machine is off
            Assert.AreEqual(OnlineFight.Status.Lost, host.State);

            net = new BadNet(1, 2, 0.0f);
            (host, guest) = Connect(net, 3);
            for (int i = 0; i < 900; ++i, ++net.now)  // the guest's versus screen takes 15 s
            {
                host.Update(default);
                if (i % 6 == 0) guest.Listen();
            }
            for (int i = 0; i < 400; ++i, ++net.now) { host.Update(default); guest.Update(default); }
            Assert.AreEqual((OnlineFight.Status.Playing, OnlineFight.Status.Playing), (host.State, guest.State));
            Assert.Greater(guest.Frame, 200);

            net = new BadNet(1, 2, 0.0f);
            host = OnlineFight.Host(net.a, Rules(1), 0, "16.7");
            guest = OnlineFight.Join(net.b, 1, "16.8");
            for (int i = 0; i < 30; ++i, ++net.now) { host.Update(default); guest.Update(default); }
            Assert.AreEqual((OnlineFight.Status.Connecting, OnlineFight.Status.OtherVersion), (host.State, guest.State));
        }

        // The menu's way: both choose, get ready, fight, come back and fight again, on a bad network.
        [Test]
        public void Room_StartsWhenBothAreReady_ThenARematch()
        {
            var net = new BadNet(2, 9, 0.2f);
            var host = OnlineFight.Host(net.a, Rules(7), 0, "t");
            var guest = OnlineFight.Join(net.b, 1, "t");
            host.Ready = guest.Ready = false;
            void Run(int updates)
            {
                for (int i = 0; i < updates; ++i, ++net.now) { host.Update(default); guest.Update(default); }
            }
            Run(120);
            Assert.AreEqual((OnlineFight.Status.Room, OnlineFight.Status.Room), (host.State, guest.State));
            Assert.AreEqual((1, 0, 4), (host.Other, guest.Other, guest.Rules.stage));
            guest.Character = 0;
            guest.Ready = true;
            Run(60);
            Assert.AreEqual((OnlineFight.Status.Room, true, 0), (host.State, host.OtherReady, host.Other), "waits for the host");
            host.Ready = true;
            Run(120);
            Assert.AreEqual((OnlineFight.Status.Playing, OnlineFight.Status.Playing), (host.State, guest.State));
            Assert.AreEqual((0, 0), (guest.Match.cfg.slots[0].character, guest.Match.cfg.slots[1].character));
            uint first = host.Match.cfg.seed;

            host.Rest();
            Run(20);  // the guest is still at the end of the fight
            Assert.AreEqual((OnlineFight.Status.Room, OnlineFight.Status.Playing), (host.State, guest.State));
            guest.Rest();
            host.Rules.stage = 2;
            Run(60);
            Assert.AreEqual((OnlineFight.Status.Room, OnlineFight.Status.Room, 2), (host.State, guest.State, guest.Rules.stage), "nobody is ready");
            host.Ready = guest.Ready = true;
            Run(400);
            Assert.AreEqual((OnlineFight.Status.Playing, OnlineFight.Status.Playing), (host.State, guest.State));
            Assert.AreEqual((2, host.Match.cfg.seed), (guest.Match.cfg.stage, guest.Match.cfg.seed));
            Assert.AreNotEqual(first, host.Match.cfg.seed);
            Assert.Greater(guest.Checked.frame, 0);
            Assert.AreEqual(OnlineFight.Status.Playing, host.State);

            host.Rest();
            guest.Rest();
            Run(30);
            guest.Leave();
            Run(12);
            Assert.AreEqual(OnlineFight.Status.Left, host.State, "leaving the room is told too");
        }

        [Test]
        public void Garbage_IsIgnored()
        {
            var net = new BadNet(0, 0, 0.0f);
            var (host, guest) = Connect(net, 4);
            var rng = new Rng(1);
            for (int i = 0; i < 600; ++i, ++net.now)
            {
                var junk = new byte[rng.Irange(1, 60)];
                for (int k = 0; k < junk.Length; ++k) junk[k] = (byte)rng.Next();
                junk[0] = (byte)(1 + i % 4);
                net.b.Send(junk, junk.Length);
                host.Update(default);
                guest.Update(default);
            }
            Assert.AreEqual((OnlineFight.Status.Playing, OnlineFight.Status.Playing), (host.State, guest.State));
        }

        [Test]
        public void Udp_PlaysOnOneMachine()
        {
            var a = UdpLink.Host(0);
            PlaysOnOneMachine(a, UdpLink.Join("127.0.0.1", a.LocalPort));
        }

        // The relay's link without the relay: Unity's transport straight to the same machine.
        [Test]
        public void Transport_PlaysOnOneMachine()
        {
            var a = NetworkDriver.Create();
            Assert.AreEqual((0, 0), (a.Bind(NetworkEndpoint.LoopbackIpv4), a.Listen()));
            var b = NetworkDriver.Create();
            PlaysOnOneMachine(new RelayLink(a), new RelayLink(b, b.Connect(a.GetLocalEndpoint())));
        }

        static void PlaysOnOneMachine(ILink a, ILink b)
        {
            var host = OnlineFight.Host(a, Rules(6), 0, "t");
            var guest = OnlineFight.Join(b, 1, "t");
            for (int i = 0; i < 2000 && guest.Frame < 200; ++i)
            {
                host.Update(default);
                guest.Update(default);
                System.Threading.Thread.Sleep(1);
            }
            Assert.GreaterOrEqual(guest.Frame, 200);
            Assert.Greater(guest.Checked.frame, 0);
            host.Leave();
            for (int i = 0; i < 500 && guest.State == OnlineFight.Status.Playing; ++i)
            {
                guest.Update(default);
                System.Threading.Thread.Sleep(1);
            }
            Assert.AreEqual(OnlineFight.Status.Left, guest.State);  // the goodbye got through
            guest.Leave();
        }

        // A field a copy shares with its fight would be changed by the frames played after it.
        [Test]
        public void Clone_SharesOnlyWhatNeverChanges()
        {
            var cfg = Rules(2);
            cfg.slots[0] = new MatchConfig.Slot(true, 0, true, 9);
            var m = new Match(cfg);
            m.projectiles.Add(new Projectile());
            m.items.Add(new WeaponItem());
            var c = m.Clone();
            var shared = new HashSet<string> { "cfg", "stageDef", "def" };
            foreach (var (x, y) in new (object, object)[] { (m, c), (m.fighters[0], c.fighters[0]), (m.projectiles[0], c.projectiles[0]), (m.items[0], c.items[0]), (m.orb, c.orb) })
            {
                Assert.AreNotSame(x, y);
                foreach (var f in x.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    if (!f.FieldType.IsValueType && f.FieldType != typeof(string) && !shared.Contains(f.Name))
                        Assert.AreNotSame(f.GetValue(x), f.GetValue(y), x.GetType().Name + "." + f.Name);
            }
        }

        [Test]
        public void Inputs_SurviveTheirPacking()
        {
            var i = new InputState { stick = new Vec2(-1.0f, 0.5f), cstick = new Vec2(0.0f, 1.0f), attack = true, weapon = true, digital = true };
            var o = InputState.Unpack(i.Pack());
            Assert.AreEqual((-1.0f, 0.0f, 1.0f), (o.stick.x, o.cstick.x, o.cstick.y));
            Assert.AreEqual(0.5f, o.stick.y, 0.01f);
            Assert.AreEqual((true, true, true, false, false), (o.attack, o.weapon, o.digital, o.jump, o.tapJump));
            Assert.AreEqual(o.Pack(), InputState.Unpack(o.Pack()).Pack(), "stable");
        }

        // FloatRounding.cs rounds the game's code to float at each step (this test's own code is not): in double this gives 16777216.
        [Test]
        public void Core_RoundsEveryStep() =>
            Assert.AreEqual(16777215.0f, Swing.SwingAngle(new HitboxDef { a0 = -1.0f, a1 = 16777216.0f, end = 1 }, 1.0f));

        [Test]
        public void SinCos_AreAccurate()
        {
            for (float r = -13.0f; r < 700.0f; r += 0.0137f)
            {
                Assert.AreEqual(MathF.Sin(r), MathUtil.Sin(r), 1e-7f);
                Assert.AreEqual(MathF.Cos(r), MathUtil.Cos(r), 1e-7f);
            }
        }
    }
}
