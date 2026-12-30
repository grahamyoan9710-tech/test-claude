// Port of tests/sim_test.cpp.
using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using ClashHorizon.Core;
using static ClashHorizon.Core.MathUtil;
using static ClashHorizon.Core.MoveId;
using static ClashHorizon.Core.Fighter;
using static ClashHorizon.Core.Match;
using static ClashHorizon.Tests.Sim;

namespace ClashHorizon.Tests
{
    // Plays the old game's rules (Match.oldGame) for a test that compares whole matches with its dumps.
    sealed class OldGameAttribute : Attribute, ITestAction
    {
        public ActionTargets Targets => ActionTargets.Test;
        public void BeforeTest(ITest t) => ClashHorizon.Core.Match.oldGame = true;
        public void AfterTest(ITest t) => ClashHorizon.Core.Match.oldGame = false;
    }

    // Shared helpers for the match tests and the parity traces.
    static class Sim
    {
        public static MatchConfig Duel(int stage, int c0, int c1, bool cpu0, bool cpu1, int stocks = 3)
        {
            var cfg = new MatchConfig { stage = stage, stocks = stocks };
            cfg.slots[0] = new MatchConfig.Slot(true, c0, cpu0, 9);
            cfg.slots[1] = new MatchConfig.Slot(true, c1, cpu1, 9);
            return cfg;
        }
        public static void SkipCountdown(Match m) { var none = new InputState[4]; while (!m.Started()) m.Step(none); }
        public static bool Sane(Match m)
        {
            foreach (var f in m.fighters)
            {
                if (!float.IsFinite(f.pos.x) || !float.IsFinite(f.pos.y) || !float.IsFinite(f.percent)) return false;
                if (MathF.Abs(f.pos.x) > 5000 || MathF.Abs(f.pos.y) > 5000) return false;
            }
            return true;
        }
        public static InputState Key(float x, float y, bool attack = false, bool jump = false, bool shield = false,
                                     bool special = false, bool grab = false, bool smash = false)
            => new InputState { stick = new Vec2(x, y), attack = attack, jump = jump, shield = shield,
                                special = special, grab = grab, smash = smash };
        public static int CharIndex(string name)
        {
            var r = Roster.All();
            for (int i = 0; i < r.Count; ++i) if (r[i].name == name) return i;
            return 0;
        }
        // CPUs only (levels 9, 8, 7, 6), 3 stocks: plays until the end or maxFrames. koPercents gets each victim's
        // percent at its KO; onStep sees the match after every frame.
        public static BattleResult CpuBattle(int stage, int[] chars, uint seed, int maxFrames, List<float> koPercents = null,
                                             Action<Match> onStep = null)
        {
            var cfg = new MatchConfig { stage = stage, stocks = 3, seed = seed };
            for (int i = 0; i < chars.Length; ++i) cfg.slots[i] = new MatchConfig.Slot(true, chars[i], true, 9);
            var m = new Match(cfg);
            var brains = new List<CpuBrain>();
            for (int i = 0; i < chars.Length; ++i) brains.Add(new CpuBrain(9 - i, seed + (uint)i * 77u));
            var r = new BattleResult();
            for (int i = 0; i < maxFrames && !m.finished; ++i)
            {
                var @in = new InputState[4];
                for (int k = 0; k < m.fighters.Count; ++k) @in[m.fighters[k].port] = brains[k].Think(m, k);
                var before = new List<float>();
                foreach (var f in m.fighters) before.Add(f.percent);
                m.Step(@in);
                foreach (var e in m.events)
                    if (e.type == EvType.KO && koPercents != null) koPercents.Add(before[e.a]);
                onStep?.Invoke(m);
                Assert.IsTrue(Sane(m), $"insane state at frame {m.frame}");
            }
            r.frames = m.frame; r.winner = m.winner; r.finished = m.finished;
            return r;
        }
    }

    sealed class BattleResult { public int frames = 0; public int winner = -1; public bool finished = false; }

    // Drives fighter 0 like a keyboard player.
    sealed class Pad
    {
        readonly Match m;
        public readonly InputState[] @in = new InputState[4];
        public Pad(Match m) { this.m = m; }
        public void Run(int frames, InputState s) { for (int i = 0; i < frames; ++i) { @in[0] = s; m.Step(@in); } }
        public void Idle(int frames) => Run(frames, new InputState());
    }

    public class SimTests
    {
        [Test]
        public void TestKnockback()
        {
            float a = Match.ComputeKnockback(10, 10, 100, 100, 30);
            float b = Match.ComputeKnockback(100, 10, 100, 100, 30);
            float c = Match.ComputeKnockback(100, 10, 130, 100, 30);
            Assert.IsTrue(b > a, $"more percent -> more knockback ({b} vs {a})");
            Assert.IsTrue(c < b, $"heavier -> less knockback ({c} vs {b})");
        }

        [Test]
        public void TestJabHits()
        {
            var m = new Match(Duel(0, 0, 0, false, false));
            SkipCountdown(m);
            m.fighters[0].pos = new Vec2(0, 0); m.fighters[0].facing = 1; m.fighters[1].pos = new Vec2(45, 0);
            var @in = new InputState[4];
            for (int i = 0; i < 20; ++i) m.Step(@in);
            @in[0].attack = true; m.Step(@in); @in[0].attack = false;
            for (int i = 0; i < 20; ++i) m.Step(@in);
            Assert.IsTrue(m.fighters[1].percent > 0.0f, $"victim percent {m.fighters[1].percent}");
            Assert.IsTrue(m.fighters[0].percent == 0.0f, "attacker untouched");
        }

        [Test]
        public void TestJabHitsWhenOverlapping()
        {   // fighters standing inside each other (victim a little in front, on top, or just behind) still get hit
            foreach (int c in new[] { 0, 1 })
                foreach (float vx in new[] { 10.0f, 0.0f, -12.0f })
                {
                    var m = new Match(Duel(0, c, c, false, false));
                    SkipCountdown(m);
                    m.fighters[0].pos = new Vec2(0, 0); m.fighters[0].facing = 1; m.fighters[1].pos = new Vec2(vx, 0);
                    var @in = new InputState[4];
                    for (int i = 0; i < 20; ++i) m.Step(@in);
                    @in[0].attack = true; m.Step(@in); @in[0].attack = false;
                    for (int i = 0; i < 20; ++i) m.Step(@in);
                    Assert.IsTrue(m.fighters[1].percent > 0.0f, $"char {c}, victim at {vx}: percent {m.fighters[1].percent}");
                }
        }

        // A blow is critical on a fighter at the end of its own attack; never on a guard, a throw, an ultimate or a shot.
        [Test]
        public void TestBoxesFollowTheDrawings()
        {
            var @in = new InputState[4];
            // Katana down tilt: the blade is drawn up to 127 units in front of her.
            float Dealt(int x)
            {
                var m = new Match(Duel(0, 0, 1, false, false));
                SkipCountdown(m);
                m.fighters[0].weapon = 0;
                m.fighters[0].pos = new Vec2(0, 0); m.fighters[0].facing = 1;
                m.fighters[1].pos = new Vec2(x, 0);
                m.StartMove(m.fighters[0], DTilt);
                for (int i = 0; i < 40; ++i) m.Step(@in);
                return m.fighters[1].percent;
            }
            Assert.IsTrue(Dealt(145) > 0.0f, "the tip of the drawn blade hits");
            Assert.AreEqual(0.0f, Dealt(185), "nothing beyond it");

            var f = new Match(Duel(0, 0, 1, false, false)).fighters[0];
            f.pos = new Vec2(0, 0); f.facing = 1; f.grounded = true;
            f.state = FState.Idle; f.stateFrame = 0;
            float stand = f.Hurtbox().Top();
            f.state = FState.Knockdown; f.stateFrame = 30;
            Assert.IsTrue(f.Hurtbox().Top() > stand + 30.0f, "lying down, a high blow misses her");
            f.state = FState.Attack; f.move = NAir; f.moveFrame = 8;
            Rect right = f.Hurtbox();
            f.facing = -1;
            Rect left = f.Hurtbox();
            Assert.IsTrue(MathF.Abs(right.x + left.x + left.w) < 0.01f && right.y == left.y, "mirrored when she turns");
        }

        [Test]
        public void TestCriticalHits()
        {
            const int kIdle = -1, kWindUp = 0, kActive = 1, kRecovery = 2;
            static (float damage, bool crit) Hit(int phase, bool byHand = true, bool thrown = false, bool ult = false, bool shield = false)
            {
                var m = new Match(Duel(0, 0, 0, false, false));
                SkipCountdown(m);
                var v = m.fighters[1];
                if (phase >= 0)
                {
                    m.SetState(v, FState.Attack);
                    v.move = FSmash;
                    var boxes = v.CurrentMove().hitboxes;
                    int last = 0;
                    foreach (var b in boxes) last = Math.Max(last, b.end);
                    v.moveFrame = phase == kWindUp ? boxes[0].start - 1 : phase == kActive ? last - 1 : last;
                }
                if (shield) m.SetState(v, FState.Shield);
                var h = HitboxDef.Default;
                h.damage = 10.0f;
                m.events.Clear();
                m.ApplyHit(byHand ? m.fighters[0] : null, v, h, v.Center(), 1, 1.0f, thrown, ult);
                return (v.percent, m.events.Exists(e => e.crit));
            }
            Assert.AreEqual((10.0f, false), Hit(kIdle), "a fighter who is not attacking");
            Assert.AreEqual((10.0f, false), Hit(kWindUp), "before its attack");
            Assert.AreEqual((10.0f, false), Hit(kActive), "a trade");
            Assert.AreEqual((10.0f * kCritMul, true), Hit(kRecovery), "after its attack");
            Assert.AreEqual((10.0f, false), Hit(kRecovery, byHand: false), "a projectile");
            Assert.AreEqual((10.0f, false), Hit(kRecovery, thrown: true), "a throw");
            Assert.AreEqual((10.0f, false), Hit(kRecovery, ult: true), "an ultimate");
            Assert.AreEqual((0.0f, false), Hit(kRecovery, shield: true), "a shield");
        }

        [Test]
        public void TestCancels()
        {   // a normal that hits can be cut into a jump once its last hitbox is over; a missed one only near its end
            static (int at, int last, int duration) CutAt(float victimX)
            {
                var m = new Match(Duel(0, 0, 0, false, false));
                SkipCountdown(m);
                var f = m.fighters[0];
                f.pos = new Vec2(0, 0); f.facing = 1; m.fighters[1].pos = new Vec2(victimX, 0);
                var @in = new InputState[4];
                for (int i = 0; i < 20; ++i) m.Step(@in);
                m.StartMove(f, FTilt);
                var mv = f.MoveDef(FTilt);
                int last = 0;
                foreach (var h in mv.hitboxes) last = Math.Max(last, h.end);
                for (int frame = 0; frame < 200 && f.state == FState.Attack; ++frame)
                {
                    @in[0].jump = f.moveFrame >= last && frame % 2 == 0;
                    m.Step(@in);
                }
                return (f.state == FState.JumpSquat ? f.moveFrame : -1, last, mv.duration);
            }
            var hit = CutAt(45.0f);
            Assert.IsTrue(hit.at >= 0 && hit.at <= hit.last + 3, $"a forward tilt that hits jumps right after its last hitbox ({hit.at}, last hitbox {hit.last})");
            var miss = CutAt(600.0f);
            Assert.IsTrue(miss.at > hit.at && miss.at < miss.duration, $"a missed one jumps later, before its end ({miss.at} of {miss.duration})");
        }

        [Test]
        public void TestSmashKills()
        {
            var m = new Match(Duel(3, 2, 0, false, false));  // no side walls: Abîme Lunaire's cliffs bounce the victim back
            SkipCountdown(m);
            m.fighters[0].pos = new Vec2(200, 0); m.fighters[0].facing = 1;
            m.fighters[1].pos = new Vec2(270, 0); m.fighters[1].percent = 150;
            var @in = new InputState[4];
            for (int i = 0; i < 10; ++i) m.Step(@in);
            @in[0].cstick = new Vec2(1, 0); m.Step(@in); @in[0].cstick = new Vec2(0, 0);
            int stocks = m.fighters[1].stocks;
            for (int i = 0; i < 300; ++i) m.Step(@in);
            var v = m.fighters[1];
            Assert.IsTrue(v.stocks < stocks || v.state == FState.Dead || v.state == FState.Respawn,
                $"Titan fsmash should KO at 150% (pos {v.pos.x:F0},{v.pos.y:F0})");
        }

        static Match FreshKeys()
        {
            var m = new Match(Duel(0, 0, 2, false, false));
            SkipCountdown(m);
            m.fighters[0].pos = new Vec2(-200, 0); m.fighters[1].pos = new Vec2(300, 0);   // no facing set, as in C++
            var none = new InputState[4];
            for (int i = 0; i < 30; ++i) m.Step(none);
            return m;
        }

        static int MoveAfter(params (int n, InputState s)[] script)
        {
            var m = FreshKeys(); var p = new Pad(m);
            foreach (var (n, s) in script) p.Run(n, s);
            return m.fighters[0].state == FState.Attack ? m.fighters[0].move : -1;
        }

        [Test]
        public void TestKeyboardControls()
        {
            {
                var m = FreshKeys(); var p = new Pad(m);
                float y0 = m.fighters[0].pos.y, minShort = y0, minFull = y0;
                p.Run(2, Key(0, 0, false, true));
                for (int i = 0; i < 60; ++i) { p.Idle(1); minShort = Math.Min(minShort, m.fighters[0].pos.y); }
                for (int i = 0; i < 40; ++i) { p.Run(1, Key(0, 0, false, true)); minFull = Math.Min(minFull, m.fighters[0].pos.y); }
                for (int i = 0; i < 40; ++i) { p.Idle(1); minFull = Math.Min(minFull, m.fighters[0].pos.y); }
                for (int i = 0; i < 40; ++i) p.Run(1, Key(0, 0, false, true));
                Assert.IsTrue(minFull < minShort - 40.0f, $"full hop ({y0 - minFull:F0}) higher than short hop ({y0 - minShort:F0})");
            }
            Assert.AreEqual(FSmash, MoveAfter((1, Key(1, 0, true))), "right+attack together = forward smash");
            Assert.AreEqual(FTilt, MoveAfter((6, Key(1, 0)), (1, Key(1, 0, true))), "hold right then attack = forward tilt");
            Assert.AreEqual(DashAttack, MoveAfter((20, Key(1, 0)), (1, Key(1, 0, true))), "run then attack = dash attack");
            Assert.AreEqual(USmash, MoveAfter((1, Key(0, -1, true))), "up+attack together = up smash");
            Assert.AreEqual(UTilt, MoveAfter((6, Key(0, -1)), (1, Key(0, -1, true))), "hold up then attack = up tilt");
            Assert.AreEqual(NAir, MoveAfter((1, Key(0, 0, true, true)), (8, new InputState())),
                "jump and attack together: the attack waits for the jump and comes out in the air");
            {
                var m = FreshKeys();
                m.EquipWeapon(m.fighters[0], 0);
                var p = new Pad(m);
                InputState up = Key(0, -1), upAttack = Key(0, -1, true);
                up.tapJump = true; upAttack.tapJump = true; up.digital = true; upAttack.digital = true;
                p.Run(1, up); p.Run(1, upAttack); p.Run(8, up);
                var f = m.fighters[0];
                Assert.IsTrue(!f.grounded && f.state == FState.Attack && f.move == NAir,
                    $"with a weapon, up then attack jumps and gives the air M1 (state {(int)f.state}, move {f.move})");
            }
            Assert.AreEqual(DSmash, MoveAfter((1, Key(0, 1, true))), "down+attack together = down smash");
            Assert.AreEqual(DTilt, MoveAfter((8, Key(0, 1)), (1, Key(0, 1, true))), "crouch then attack = down tilt");
            Assert.AreEqual(Jab, MoveAfter((1, Key(0, 0, true))), "attack = jab");
            Assert.AreEqual(FSmash, MoveAfter((1, Key(0, 0, smash: true))), "smash key = forward smash");
            Assert.AreEqual(USmash, MoveAfter((1, Key(0, -1, smash: true))), "smash key + up = up smash");
            Assert.AreEqual(USpecial, MoveAfter((1, Key(0, -1, special: true))), "up+special = up special");
            Assert.AreEqual(SSpecial, MoveAfter((1, Key(1, 0, special: true))), "side+special = side special");
            int Aerial(InputState s) => MoveAfter((1, Key(0, 0, false, true)), (12, Key(0, 0, false, true)), (1, s));
            Assert.AreEqual(NAir, Aerial(Key(0, 0, true)), "neutral air");
            Assert.AreEqual(FAir, Aerial(Key(1, 0, true)), "forward air");
            Assert.AreEqual(BAir, Aerial(Key(-1, 0, true)), "back air");
            Assert.AreEqual(DAir, Aerial(Key(0, 1, true)), "down air");
            Assert.AreEqual(UAir, Aerial(Key(0, -1, true)), "up air");
            {
                var m = FreshKeys(); var p = new Pad(m);
                p.Run(5, Key(0, 0, shield: true));
                Assert.AreEqual(FState.Shield, m.fighters[0].state, "shield held");
                p.Run(1, Key(-1, 0, shield: true));
                Assert.AreEqual(FState.Roll, m.fighters[0].state, "shield + direction = roll");
                p.Idle(40);
                p.Run(5, Key(0, 0, shield: true));
                p.Run(1, Key(0, 1, shield: true));
                Assert.AreEqual(FState.SpotDodge, m.fighters[0].state, "shield + down = spot dodge");
            }
            {
                var m = FreshKeys();
                m.fighters[1].pos = new Vec2(-150, 0);
                var p = new Pad(m);
                p.Idle(5); p.Run(1, Key(0, 0, grab: true)); p.Idle(10);
                Assert.AreEqual(FState.Holding, m.fighters[0].state, "grab connects");
                p.Run(8, Key(0, -1)); p.Idle(40);
                Assert.IsTrue(m.fighters[1].percent > 0.0f, "up throw deals damage");
            }
            {
                var m = FreshKeys(); var f = m.fighters[0];
                f.pos = new Vec2(-550, -40); f.grounded = false; f.state = FState.Air;   // direct, as in C++ (plateau edge -520)
                var p = new Pad(m);
                for (int i = 0; i < 60 && f.state != FState.LedgeHang; ++i) p.Idle(1);
                Assert.AreEqual(FState.LedgeHang, f.state, $"ledge grabbed (pos {f.pos.x:F0},{f.pos.y:F0})");
                p.Idle(10); p.Run(1, Key(1, 0)); p.Idle(40);
                Assert.IsTrue(f.grounded && f.groundPlat == 0 && f.pos.x > -520.0f, $"climbed on stage ({f.pos.x:F0},{f.pos.y:F0})");
            }
            {
                var m = new Match(Duel(1, 0, 2, false, false));
                SkipCountdown(m);
                var f = m.fighters[0];
                f.pos = new Vec2(-210, -160); f.grounded = false; f.groundPlat = -1; f.state = FState.Air;
                var p = new Pad(m);
                p.Idle(30);
                Assert.IsTrue(f.grounded && f.groundPlat == 1, "standing on the soft platform");
                p.Run(1, Key(0, 1)); p.Idle(20);
                Assert.IsTrue(f.pos.y > -100.0f, $"dropped through (y={f.pos.y:F0})");
            }
        }

        static Match FreshCombo()
        {
            var m = new Match(Duel(0, 4, 2, false, false));
            SkipCountdown(m);
            m.fighters[0].pos = new Vec2(-200, 0); m.fighters[0].facing = 1; m.fighters[1].pos = new Vec2(300, 0);
            var none = new InputState[4];
            for (int i = 0; i < 30; ++i) m.Step(none);
            return m;
        }

        // The move fighter 0 is in (-1 if none) and the fighter itself (C++ copies it; the match is thrown away here).
        static (int mv, Fighter f) RunCombo(params (int n, InputState s)[] script)
        {
            var m = FreshCombo(); var p = new Pad(m);
            foreach (var (n, s) in script) p.Run(n, s);
            var f = m.fighters[0];
            return (f.state == FState.Attack ? f.move : -1, f);
        }

        static InputState PadY(float y, bool attack = false, bool special = false)
        { var s = Key(0, y, attack, false, false, special); s.tapJump = true; return s; }

        static InputState Keys(float y, bool attack = false, bool special = false)
        { var s = PadY(y, attack, special); s.digital = true; return s; }

        [Test]
        public void TestCombos()
        {
            Assert.AreEqual(FSmash, RunCombo((1, Key(0, 0, true, special: true))).mv, "attack + special together = forward smash");
            Assert.AreEqual(USmash, RunCombo((1, Key(0, -1, true, special: true))).mv, "up + attack + special = up smash");
            Assert.AreEqual(FSmash, RunCombo((1, Key(0, 0, true)), (1, Key(0, 0, true, special: true))).mv, "special a frame after the attack still makes the smash");
            var r = RunCombo((2, Key(0, 1)), (2, Key(1, 1)), (1, Key(1, 0)), (1, Key(1, 0, true)));
            Assert.AreEqual(FSmash, r.mv, "quarter circle forward + attack = forward smash");
            Assert.IsTrue(r.f.charge > 0 && !r.f.charging, $"... at full power without charging (charge {r.f.charge})");
            r = RunCombo((2, Key(0, 1)), (2, Key(-1, 1)), (1, Key(-1, 0)), (1, Key(-1, 0, true)));
            Assert.IsTrue(r.mv == FSmash && r.f.facing < 0, "the quarter circle the other way turns around");
            r = RunCombo((3, Key(0, 1)), (1, Key(0, -1)), (1, Key(0, -1, true)));
            Assert.IsTrue(r.mv == USmash && r.f.charge > 0, "down, up + attack = up smash at full power");
            r = RunCombo((3, Key(0, 1)), (3, Key(1, 1)), (14, Key(1, 0)), (1, Key(1, 0, true)));
            Assert.IsTrue(r.mv == FSmash && r.f.charge > 0, "a slow quarter circle (forward held 14 frames) still charges the smash");
            r = RunCombo((2, Key(0, 1)), (2, Key(1, 1)), (2, Key(1, 0)), (2, Key(0, 0)), (1, Key(0, 0, true)));
            Assert.IsTrue(r.mv == FSmash && r.f.charge > 0, "the stick let go 2 frames before the button still charges the smash");
            Assert.AreEqual(FTilt, RunCombo((8, Key(1, 0)), (1, Key(1, 0, true))).mv, "holding forward then attack stays a tilt");
            InputState up = Key(0, -1); up.tapJump = true;
            Assert.IsFalse(RunCombo((1, up), (12, up)).f.grounded, "the stick flicked up jumps (tap jump)");
            Assert.IsTrue(RunCombo((1, Key(0, -1)), (12, Key(0, -1))).f.grounded, "no tap jump without the setting (keyboards)");
            InputState upTilt = Key(0, -1, true); upTilt.tapJump = true;
            Assert.AreEqual(UTilt, RunCombo((6, Key(0, -0.4f)), (1, upTilt)).mv, "tap jump still allows the up tilt");
            Assert.AreEqual(USmash, RunCombo((1, PadY(-1)), (1, PadY(-1, true))).mv, "stick up then attack in the jump's crouch = up smash");
            Assert.AreEqual(USpecial, RunCombo((1, PadY(-1)), (1, PadY(-1, false, true))).mv, "stick up then special = up special");
            Assert.AreEqual(USmash, RunCombo((1, Keys(-1, true))).mv, "Up + attack together (keys) = up smash");
            Assert.AreEqual(UTilt, RunCombo((1, Keys(-1)), (2, Keys(-1)), (1, Keys(-1, true))).mv, "Up then attack a little after (keys) = up tilt");
            Assert.AreEqual(USpecial, RunCombo((1, Keys(-1)), (1, Keys(-1, false, true))).mv, "Up then special (keys) = up special");
            Assert.IsFalse(RunCombo((1, Keys(-1)), (14, Keys(-1))).f.grounded, "Up alone (keys) jumps");
            Assert.IsFalse(RunCombo((8, Key(0, 0, shield: true)), (1, PadY(-1)), (12, PadY(-1))).f.grounded, "stick up out of the shield jumps");
        }

        // Fighter 0 at x 0 facing right, the others at foesX: its state one frame after the input.
        static Fighter AttackAt(float[] foesX, InputState s, bool air = false, bool teams = false)
        {
            var cfg = new MatchConfig { stage = 0, stocks = 3, teams = teams };
            cfg.slots[0] = new MatchConfig.Slot(true, 0, false, 9, 0);
            for (int i = 0; i < foesX.Length; ++i) cfg.slots[i + 1] = new MatchConfig.Slot(true, 0, false, 9, i == 0 ? 0 : 1);
            var m = new Match(cfg);
            SkipCountdown(m);
            var f = m.fighters[0];
            f.pos = new Vec2(0, 0); f.facing = 1;
            for (int i = 0; i < foesX.Length; ++i) m.fighters[i + 1].pos = new Vec2(foesX[i], 0);
            var p = new Pad(m);
            p.Idle(20);
            if (air)
            {
                f.pos.y = -150.0f; f.vel = new Vec2(); f.grounded = false; f.groundPlat = -1;
                m.SetState(f, FState.Air);
            }
            p.Run(1, s);
            Assert.AreEqual(FState.Attack, f.state, "the attack starts");
            return f;
        }

        [Test]
        public void TestTurnToNearestFoe()
        {
            var behind = new[] { -60.0f };
            Assert.AreEqual(-1, AttackAt(behind, Key(0, 0, true)).facing, "jab: turns to the foe behind");
            Assert.AreEqual(-1, AttackAt(behind, Key(0, 0, smash: true)).facing, "smash");
            Assert.AreEqual(-1, AttackAt(behind, Key(0, 0, special: true)).facing, "special");
            Assert.AreEqual(-1, AttackAt(behind, Key(0, 0, grab: true)).facing, "grab");
            Assert.AreEqual(-1, AttackAt(behind, Key(0, 0, true), air: true).facing, "aerial");
            Assert.AreEqual(1, AttackAt(new[] { 60.0f }, Key(0, 0, true)).facing, "a foe in front: no turn");
            Assert.AreEqual(1, AttackAt(behind, Key(1, 0, true)).facing, "a direction held away from the foe counts");
            var back = AttackAt(behind, Key(-1, 0, true), air: true);
            Assert.IsTrue(back.move == BAir && back.facing == 1, $"the back air keeps hitting behind (move {back.move}, facing {back.facing})");
            Assert.AreEqual(1, AttackAt(behind, Key(0, -1, special: true), air: true).facing, "the up special in the air never turns");
            Assert.AreEqual(-1, AttackAt(new[] { 300.0f, -80.0f, 200.0f }, Key(0, 0, true)).facing, "4 players: the nearest one");
            Assert.AreEqual(1, AttackAt(new[] { 80.0f, -200.0f, 300.0f }, Key(0, 0, true)).facing, "4 players: the nearest one, in front");
            Assert.AreEqual(-1, AttackAt(new[] { 40.0f, -200.0f }, Key(0, 0, true), teams: true).facing, "never a teammate");
        }

        static (int move, float dx, Fighter f) JabStep(float x, float sx)
        {
            var m = new Match(Duel(0, 4, 2, false, false));
            SkipCountdown(m);
            var f = m.fighters[0];
            f.pos = new Vec2(x, 0); f.facing = 1; m.fighters[1].pos = new Vec2(x + 700.0f, 0);
            var p = new Pad(m);
            p.Idle(30);
            float x0 = f.pos.x;
            p.Run(1, Key(0, 0, true));
            int move = f.move;
            for (int i = 0; i < 40 && f.state == FState.Attack; ++i) p.Run(1, Key(sx, 0));
            return (move, f.pos.x - x0, f);
        }

        [Test]
        public void TestAttackStep()
        {
            var still = JabStep(-200.0f, 0.0f);
            Assert.IsTrue(still.move == Jab && still.dx > 3.0f && still.dx < 30.0f, $"no direction held: a jab steps forward a little (moved {still.dx:F1})");
            var fwd = JabStep(-200.0f, 1.0f);
            Assert.IsTrue(fwd.move == Jab && fwd.dx > 8.0f && fwd.f.facing == 1, $"the stick forward moves the jab forward (moved {fwd.dx:F1})");
            var back = JabStep(-200.0f, -1.0f);
            Assert.IsTrue(back.dx < -8.0f && back.f.facing == 1, $"... and back, still facing forward (moved {back.dx:F1}, facing {back.f.facing})");
            var m = new Match(Duel(0, 4, 2, false, false));   // no SkipCountdown, as in C++
            float right = 0.0f;
            foreach (var pl in m.platforms)
                if (pl.solid && pl.rect.Top() == 0.0f) right = MathF.Max(right, pl.rect.Right());
            var edge = JabStep(right - 6.0f, 1.0f);
            Assert.IsTrue(edge.f.grounded && edge.f.pos.x <= right, $"never off the edge (x {edge.f.pos.x:F1}, edge {right:F1})");
        }

        [Test]
        public void TestBounce()
        {
            var m = new Match(Duel(0, 4, 2, false, false));
            SkipCountdown(m);
            var f = m.fighters[0];
            Platform ground = m.platforms[0];
            foreach (var pl in m.platforms) if (pl.solid && pl.rect.Top() == 0.0f) ground = pl;
            f.state = FState.Hitstun; f.hitstun = 20; f.tumble = true;
            f.grounded = false; f.groundPlat = -1; f.vel = new Vec2(0, 0);
            f.pos = new Vec2(ground.rect.Center().x, ground.rect.Top() - 2.0f);
            f.kbVel = new Vec2(0, 6.0f);
            m.MoveFighter(f);
            Assert.IsTrue(f.state == FState.Hitstun && f.kbVel.y < -3.0f && !f.grounded, $"a spiked fighter bounces off the floor (state {f.state}, kb.y {f.kbVel.y:F1})");
            f.pos = new Vec2(ground.rect.Left() - f.Width() * 0.5f - 2.0f, ground.rect.Top() + 30.0f);  // flying into the stage's side
            f.kbVel = new Vec2(8.0f, 0); f.vel = new Vec2(0, 0);
            m.MoveFighter(f);
            Assert.IsTrue(f.kbVel.x < -3.0f && f.hitstun >= 12, $"... and off a wall (kb.x {f.kbVel.x:F1})");
            Platform ledge = ground;
            foreach (var pl in m.platforms) if (!pl.solid) ledge = pl;
            Assert.IsFalse(ledge.solid, "Abîme Lunaire has pass-through ledges");
            f.pos = new Vec2(ledge.rect.Center().x, ledge.rect.Bottom() + f.Height() + 2.0f);  // launched up into a ledge
            f.kbVel = new Vec2(0, -12.0f); f.vel = new Vec2(0, 0);
            m.MoveFighter(f);
            Assert.IsTrue(f.kbVel.y > 3.0f && f.pos.y - f.Height() >= ledge.rect.Bottom() - 0.5f, $"... and off a ledge's underside (kb.y {f.kbVel.y:F1})");
            f.state = FState.Air; f.kbVel = new Vec2(0, 0);
            f.pos = new Vec2(ledge.rect.Center().x, ledge.rect.Bottom() + f.Height() + 2.0f);
            f.vel = new Vec2(0, -12.0f);
            m.MoveFighter(f);
            Assert.Less(f.pos.y - f.Height(), ledge.rect.Bottom() - 1.0f, "a jump still goes up through it");
        }

        [Test]
        public void TestStringRest()
        {
            var m = FreshCombo(); var p = new Pad(m);
            var f = m.fighters[0];
            bool third = false;
            for (int i = 0; i < 90 && !third; ++i)  // mashing attack: jab, jab 2, jab 3
            {
                p.Run(1, Key(0, 0, i % 4 == 0));
                third = f.state == FState.Attack && f.move == Jab3;
            }
            Assert.IsTrue(third, "mashing attack reaches the string's third hit");
            while (f.state == FState.Attack) p.Idle(1);
            p.Run(1, Key(0, 0, true));
            Assert.AreNotEqual(FState.Attack, f.state, "right after a 3-hit string, attack waits");
            p.Idle(Fighter.kStringRest);
            p.Run(1, Key(0, 0, true));
            Assert.IsTrue(f.state == FState.Attack && f.move == Jab, $"the rest over, a new string starts (move {f.move})");
        }

        static MatchConfig TeamsCfg()
        {
            var cfg = new MatchConfig { stage = 0, stocks = 2, teams = true };
            cfg.slots[0] = new MatchConfig.Slot(true, 4, false, 9, 0);
            cfg.slots[1] = new MatchConfig.Slot(true, 2, true, 9, 0);
            cfg.slots[2] = new MatchConfig.Slot(true, 3, true, 9, 1);
            cfg.slots[3] = new MatchConfig.Slot(true, 0, true, 9, 1);
            return cfg;
        }

        [Test]
        public void TestTeams()
        {
            {   // a teammate's jab does nothing
                var m = new Match(TeamsCfg());
                SkipCountdown(m);
                var a = m.fighters[0]; var mate = m.fighters[1];
                a.pos = new Vec2(0, 0); a.facing = 1; mate.pos = new Vec2(40, 0);
                m.fighters[2].pos = new Vec2(-400, 0); m.fighters[3].pos = new Vec2(-500, 0);
                var @in = new InputState[4];
                for (int i = 0; i < 20; ++i) m.Step(@in);
                float before = mate.percent;
                var p = new Pad(m);
                for (int i = 0; i < 6; ++i) { p.Run(1, Key(0, 0, true)); p.Idle(12); }
                Assert.IsTrue(mate.percent == before, $"no damage to a teammate ({before:F1}% -> {mate.percent:F1}%)");
                m.fighters[2].pos = new Vec2(40, 0); m.fighters[2].vel = new Vec2();
                p.Idle(10);
                float foe = m.fighters[2].percent;
                for (int i = 0; i < 6; ++i) { p.Run(1, Key(0, 0, true)); p.Idle(12); }
                Assert.IsTrue(m.fighters[2].percent > foe, $"the other team takes the hits ({m.fighters[2].percent:F1}%)");
            }
            {   // CPUs play it out: one team wins, and the ranking starts with it
                var c = TeamsCfg();
                c.slots[0].cpu = true;
                var m = new Match(c);
                var brains = new List<CpuBrain>();
                foreach (var f in m.fighters) brains.Add(new CpuBrain(9, 77u + 13u * (uint)f.id));
                var @in = new InputState[4];
                for (int i = 0; i < 60 * 60 * 8 && !m.finished; ++i)
                {
                    for (int k = 0; k < m.fighters.Count; ++k) @in[m.fighters[k].port] = brains[k].Think(m, k);
                    m.Step(@in);
                }
                Assert.IsTrue(m.finished, "the team battle ends");
                Assert.IsTrue(m.winnerTeam == 0 || m.winnerTeam == 1, $"a team wins ({m.winnerTeam})");
                int standing = 0;
                foreach (var f in m.fighters)
                    if (!f.eliminated) { ++standing; Assert.IsTrue(f.team == m.winnerTeam, "only the winning team is left"); }
                Assert.IsTrue(standing >= 1, "someone is left");
                var rk = m.Ranking();
                Assert.IsTrue(m.fighters[rk[0]].team == m.winnerTeam && m.fighters[rk[1]].team == m.winnerTeam,
                              "the winning team is ranked first");
                Assert.IsTrue(Sane(m), "sane");
            }
        }

        [Test]
        public void TestFinalSmash()
        {
            var m = new Match(Duel(0, 3, 2, false, false));  // N° 07: its bare-handed ultimate is an attack
            SkipCountdown(m);
            var f = m.fighters[0]; var v = m.fighters[1];
            f.pos = new Vec2(-100, 0); f.facing = 1;
            v.pos = new Vec2(150, 0); v.percent = 60;
            m.orb = new Orb { active = true, hp = 40, life = 10000 };
            var p = new Pad(m);
            for (int i = 0; i < 400 && !f.finalSmash; ++i)
            {
                m.orb.pos = new Vec2(-55, -60); m.orb.vel = new Vec2(0, 0); f.pos.x = -100;  // the jab's step would walk it past the orb
                p.Run(1, Key(0, 0, i % 4 == 0));
            }
            Assert.IsTrue(f.finalSmash && f.ult >= kUltMax, $"breaking the orb fills the ultimate meter (orb hp {m.orb.hp:F0}, meter {f.ult:F0})");
            p.Idle(30);
            p.Run(1, Key(0, -1, false, false, false, true));
            Assert.IsTrue(f.move != FinalSmash, "an up special does not waste the ultimate");
            p.Idle(80);
            p.Run(1, Key(0, 0, false, false, false, true));
            Assert.IsTrue(f.move != FinalSmash, "the neutral special with a full meter stays the special (only U unleashes the ultimate)");
            p.Idle(80);
            p.Run(1, new InputState { ultimate = true });
            Assert.IsTrue(f.state == FState.Attack && f.move == FinalSmash, "the ultimate button unleashes the final smash");
            Assert.IsTrue(f.ult == 0.0f && !f.finalSmash, $"the meter is spent ({f.ult:F0})");
            Assert.IsTrue(m.freezeTimer > 0, "cinematic freeze");
            int stocks = v.stocks;
            p.Idle(300);
            Assert.IsTrue(v.stocks < stocks, $"final smash KOs a 60% Titan (percent {v.percent:F0})");
        }

        [Test]
        public void TestUltMeter()
        {
            var m = new Match(Duel(0, 2, 0, false, false));
            m.cfg.items = false;
            SkipCountdown(m);
            var f = m.fighters[0]; var v = m.fighters[1];
            f.pos = new Vec2(-40, 0); f.facing = 1;
            v.pos = new Vec2(10, 0);
            var p = new Pad(m);
            var ult = new InputState { ultimate = true };
            p.Run(1, ult);
            Assert.IsTrue(f.state != FState.Attack, "an empty meter cannot unleash the ultimate");
            p.Idle(10);
            float before = v.percent;
            p.Run(1, Key(0, 0, true));
            p.Idle(30);
            float dealt = v.percent - before;
            Assert.IsTrue(dealt > 0.0f, $"jab connects ({dealt:F1}%)");
            Assert.IsTrue(f.ult > 0.0f && MathF.Abs(f.ult - 2.0f * v.ult) < 0.01f,
                          $"a hit fills the dealer's meter twice as fast as the taker's ({f.ult:F2} / {v.ult:F2})");
            int readyEvents = 0;
            m.GainUlt(f, kUltMax);  // what breaking the orb does
            foreach (var e in m.events) readyEvents += e.type == EvType.UltReady && e.a == f.id ? 1 : 0;
            Assert.IsTrue(f.finalSmash && f.ult == kUltMax, $"the orb fills the meter ({f.ult:F0})");
            Assert.IsTrue(readyEvents == 1, $"one UltReady event ({readyEvents})");
            p.Idle(40);
            p.Run(1, ult);
            Assert.IsTrue(f.state == FState.Attack && f.move == FinalSmash, "full meter + ultimate button = final smash");
            p.Idle(200);
            Assert.IsTrue(f.ult == 0.0f, $"its user gains no meter from the final smash ({f.ult:F1})");
        }

        [Test]
        public void TestUltEdgeCases()
        {
            {
                var m = new Match(Duel(0, 0, 3, false, false));
                m.cfg.items = false;
                SkipCountdown(m);
                var a = m.fighters[0]; var b = m.fighters[1];
                a.ult = kUltMax; a.finalSmash = true;
                foreach (var f in new[] { a, b })  // both fall out of the stage on the same frame
                {
                    f.pos = new Vec2(0, 3000); f.grounded = false; f.groundPlat = -1;
                }
                var p = new Pad(m);
                for (int i = 0; i < 200 && !(a.state == FState.Respawn && b.state == FState.Respawn); ++i) p.Idle(1);
                p.Idle(20);
                Assert.IsTrue(a.state == FState.Respawn && b.state == FState.Respawn, "both respawning");
                Assert.IsTrue(MathF.Abs(a.pos.x - b.pos.x) >= 100.0f, $"side-by-side respawn platforms (x {a.pos.x:F0} / {b.pos.x:F0})");
                Assert.IsTrue(a.finalSmash && a.ult == kUltMax, "a KO keeps a full ultimate meter");
            }
            {
                var m = new Match(Duel(0, 0, 2, false, false));
                m.cfg.items = false;
                SkipCountdown(m);
                var f = m.fighters[0];
                f.ult = kUltMax; f.finalSmash = true;
                var p = new Pad(m);
                p.Run(2, new InputState { ultimate = true });
                Assert.IsTrue(f.move == FinalSmash && f.intangible > 0, $"the final smash user is intangible ({f.intangible})");
            }
        }

        [Test, OldGame]
        public void TestWeapons()
        {
            int fuyuri = CharIndex("Fuyuri"), other = CharIndex("N° 07");
            var cfg = Duel(0, fuyuri, other, false, false);
            cfg.items = false;
            cfg.weapons = false;  // no random drops: the test drops them itself
            var m = new Match(cfg);
            SkipCountdown(m);
            var f = m.fighters[0]; var v = m.fighters[1];
            f.pos = new Vec2(-200, 0); f.facing = 1;
            v.pos = new Vec2(250, 0);
            var p = new Pad(m);
            p.Idle(20);
            Assert.IsTrue(f.weapon < 0, $"everyone starts bare-handed (weapon {f.weapon})");
            var press = new InputState { weapon = true };
            p.Run(1, press);
            p.Idle(1);
            Assert.IsTrue(f.weapon < 0, $"the button alone does nothing without a weapon (weapon {f.weapon})");
            m.DropWeaponFor(1, 0);  // the other fighter's weapon: it cannot be taken
            m.items[m.items.Count - 1].pos = new Vec2(-150, -300);
            for (int i = 0; i < 120 && m.items.Count > 0 && !m.items[m.items.Count - 1].grounded; ++i) p.Idle(1);
            Assert.IsTrue(m.items.Count > 0 && m.items[m.items.Count - 1].grounded, "a dropped weapon lands on the stage");
            p.Run(30, Key(1, 0));
            p.Run(1, press);
            p.Idle(1);
            Assert.IsTrue(f.weapon < 0 && m.items.Count == 1, $"another character's weapon cannot be taken (weapon {f.weapon})");
            m.items.Clear();
            m.DropWeaponFor(0, 0);  // the glaive
            m.items[m.items.Count - 1].pos = new Vec2(f.pos.x + 60, -300);
            for (int i = 0; i < 120 && m.items.Count > 0 && !m.items[m.items.Count - 1].grounded; ++i) p.Idle(1);
            p.Run(20, Key(1, 0));
            p.Idle(5);
            Assert.IsTrue(f.weapon < 0 && m.items.Count == 1, $"walking over its weapon does not take it (weapon {f.weapon})");
            int Summons()
            {
                int n = 0;
                foreach (var e in m.events) n += e.type == EvType.WeaponSummon && e.a == f.id ? 1 : 0;
                return n;
            }
            if (m.items.Count > 0) { f.pos.x = m.items[m.items.Count - 1].pos.x; f.vel.x = 0.0f; }  // back on it, standing still
            p.Idle(3);
            p.Run(kPickupFrames / 2, press);
            p.Idle(1);
            Assert.IsTrue(f.weapon < 0, $"a short hold does not take it (weapon {f.weapon})");
            for (int i = 0; i < kPickupFrames && f.weapon < 0; ++i) p.Run(1, press);
            Assert.IsTrue(f.weapon == 0 && m.items.Count == 0 && Summons() == 1,
                          $"standing on it + holding the button takes weapon A (weapon {f.weapon})");
            p.Idle(1);
            p.Run(1, press);
            p.Idle(1);
            Assert.IsTrue(f.weapon == 0 && f.weapons == 1, $"with weapon A only, the button does not switch (weapon {f.weapon})");
            m.DropWeaponFor(0, 1);  // weapon B, its own item
            m.items[m.items.Count - 1].pos = new Vec2(0, -300);  // over the plateau, clear of the ledges
            for (int i = 0; i < 120 && m.items.Count > 0 && !m.items[m.items.Count - 1].grounded; ++i) p.Idle(1);
            if (m.items.Count > 0) f.pos.x = m.items[m.items.Count - 1].pos.x;
            p.Idle(3);
            for (int i = 0; i < kPickupFrames + 5 && f.weapon != 1; ++i) p.Run(1, press);
            Assert.IsTrue(f.weapon == 1 && f.weapons == 3 && m.items.Count == 0, $"holding the button over weapon B takes it too (weapon {f.weapon})");
            p.Idle(1);
            p.Run(1, press);
            Assert.IsTrue(f.weapon == 0, $"with both, the next press switches to weapon A, no cooldown (weapon {f.weapon})");
            p.Idle(1);
            p.Run(1, press);
            Assert.IsTrue(f.weapon == 1, $"and back to B (weapon {f.weapon})");
            p.Idle(1);
            p.Run(30, press);  // held: one switch only
            Assert.IsTrue(f.weapon == 0, $"holding the button switches once (weapon {f.weapon})");
            p.Idle(10);
            // Not in the middle of a move: the press waits for it to end.
            p.Run(1, Key(0, 0, true));
            Assert.IsTrue(f.state == FState.Attack, "the M1 starts");
            int w0 = f.weapon;
            p.Run(1, press);
            Assert.IsTrue(f.weapon == w0 && f.state == FState.Attack, $"no switch during a move (weapon {f.weapon})");
            bool switched = false;
            for (int i = 0; i < 40 && !switched; ++i) { p.Idle(1); switched = f.weapon != w0; }
            Assert.IsTrue(switched, $"the press is kept until the move ends (weapon {f.weapon}, state {(int)f.state})");
            // The weapon's own skills.
            if (f.weapon != 0) { p.Idle(10); p.Run(1, press); }
            p.Idle(20);
            f.facing = 1;
            p.Run(1, Key(0, 0, false, false, false, true));
            Assert.IsTrue(f.state == FState.Attack && f.MoveDef(f.move).name == "Roue du glaive", "the wheel replaces the neutral special");
            p.Idle(60);
            ProjectileDef spear = ProjectileDef.Default;  // a thrown weapon that comes back
            spear.velocity = new Vec2(11, 0); spear.lifetime = 50; spear.boomerang = spear.piercing = true;
            m.SpawnProjectiles(f, spear);
            bool thrown = false, back = false;
            for (int i = 0; i < 200; ++i)
            {
                p.Idle(1);
                if (m.projectiles.Count > 0) thrown = true;
                if (thrown && m.projectiles.Count == 0) { back = true; break; }
            }
            Assert.IsTrue(thrown && back, $"the spear flies and comes back (thrown {thrown} back {back})");
            // A KO: back to bare hands.
            int stocks = f.stocks;
            f.pos = new Vec2(0, m.Stage().blast.Bottom() + 100.0f);
            f.grounded = false; f.groundPlat = -1;
            p.Idle(5);
            Assert.IsTrue(f.stocks < stocks && f.weapon < 0 && f.weapons == 0, $"a KO loses both weapons (stocks {f.stocks}, weapon {f.weapon})");
            p.Idle(400);
            Assert.IsTrue(f.weapon < 0, $"it respawns bare-handed (weapon {f.weapon})");

            // The CPUs take their weapon and switch between their two.
            var c2 = Duel(0, CharIndex("Hakuen"), CharIndex("N° 08"), true, true);
            c2.items = false;
            var m2 = new Match(c2);
            var brains = new List<CpuBrain>();
            foreach (var g in m2.fighters) brains.Add(new CpuBrain(7, 5u + 11u * (uint)g.id));
            var @in = new InputState[4];
            bool[] armed = { false, false }, both = { false, false };
            var seen = new bool[2, 2];
            for (int t = 0; t < 60 * 90 && !m2.finished; ++t)  // the take needs a 1 s hold, often cut by the foe
            {
                for (int k = 0; k < m2.fighters.Count; ++k) @in[m2.fighters[k].port] = brains[k].Think(m2, k);
                m2.Step(@in);
                for (int k = 0; k < 2; ++k)
                    if (m2.fighters[k].weapon >= 0) { armed[k] = true; seen[k, m2.fighters[k].weapon] = true; }
            }
            for (int k = 0; k < 2; ++k) both[k] = seen[k, 0] && seen[k, 1];
            Assert.IsTrue(armed[0] && armed[1], $"the CPUs take their weapons ({armed[0]} {armed[1]})");
            {  // both weapons of a fighter drop, one after the other (not one item giving both)
                var c3 = Duel(0, fuyuri, other, false, false);
                c3.items = false;
                var m3 = new Match(c3);
                bool[] dropped = { false, false };
                var idle = new InputState[4];
                for (int t = 0; t < 60 * 90 && !(dropped[0] && dropped[1]); ++t)
                {
                    m3.Step(idle);
                    foreach (var e in m3.events)
                        if (e.type == EvType.WeaponSpawn && (int)e.strength == fuyuri) dropped[e.b & 1] = true;
                }
                Assert.IsTrue(dropped[0] && dropped[1], $"weapons A and B both drop on the stage ({dropped[0]} {dropped[1]})");
            }
            Assert.IsTrue(both[0] || both[1], $"the CPUs switch between their two weapons ({both[0]} {both[1]})");
        }

        [Test]  // the game's own rules and map, not the old game's
        public void TestCpusFetchWeaponsOnLunaire()
        {
            for (uint seed = 5; seed < 10; ++seed)
            {
                var c = Duel(0, CharIndex("Hakuen"), CharIndex("N° 08"), true, true);
                c.items = false;
                var m = new Match(c);
                var brains = new[] { new CpuBrain(7, seed), new CpuBrain(7, seed + 11) };
                var @in = new InputState[4];
                bool both = false;
                for (int t = 0; t < 60 * 90 && !m.finished; ++t)
                {
                    for (int k = 0; k < 2; ++k) @in[k] = brains[k].Think(m, k);
                    m.Step(@in);
                    both |= m.fighters[0].weapons == 3 || m.fighters[1].weapons == 3;
                    foreach (var it in m.items) Assert.Less(MathF.Abs(it.pos.x), 805.0f, "no weapon drops on the cliffs");
                }
                Assert.IsTrue(both, $"a CPU gets both its weapons (seed {seed})");
            }
        }

        [Test]
        public void TestWeaponStrikes()
        {
            var r = Roster.All();
            for (int c = 0; c < r.Count; ++c)
                for (int slot = 0; slot < 2; ++slot)
                {
                    var cfg = Duel(0, c, c == 0 ? 1 : 0, false, false);
                    cfg.items = false;
                    var m = new Match(cfg);
                    SkipCountdown(m);
                    var f = m.fighters[0];
                    f.pos = new Vec2(-60, 0); f.facing = 1;
                    m.fighters[1].pos = new Vec2(20, 0);
                    m.EquipWeapon(f, slot);
                    var p = new Pad(m);
                    p.Run(1, Key(0, 0, true));
                    string name = f.state == FState.Attack ? f.MoveDef(f.move).name : "-";
                    bool strike = f.state == FState.Attack && f.move == Jab &&
                                  (f.MoveDef(Jab).nextMove < 0 || f.WeaponDef().kit) &&  // a kit's jab starts its combo
                                  f.MoveDef(Jab).name != r[c].moves[Jab].name;
                    bool hit = false;
                    for (int i = 0; i < 60 && !hit; ++i) { p.Idle(1); hit = m.fighters[1].percent > 0.0f; }
                    Assert.IsTrue(strike && hit, $"{r[c].name} weapon {slot}: the jab becomes the weapon's strike and hits (move \"{name}\", hit {hit})");
                }
        }

        // A weapon kit: every ground attack is its 3-hit M1 combo, a smash its finisher at once (the heavy attack),
        // every aerial its air M1, the specials its own skills; bare-handed the flick is still a smash.
        [Test]
        public void TestWeaponKits()
        {
            var r = Roster.All();
            for (int c = 0; c < r.Count; ++c)
                for (int slot = -1; slot < 2; ++slot)
                {
                    if (slot >= 0 && !r[c].weapons[slot].kit) continue;
                    if (slot < 0 && !r[c].weapons[0].kit && !r[c].weapons[1].kit) continue;
                    bool Own(int id) => r[c].weapons[slot].tilts && r[c].weapons[slot].moves.Exists(x => x.first == id);
                    var cfg = Duel(0, c, c == 0 ? 1 : 0, false, false);
                    cfg.items = false;
                    var m = new Match(cfg);
                    SkipCountdown(m);
                    var f = m.fighters[0]; var v = m.fighters[1];
                    f.pos = new Vec2(-60, 0); f.facing = 1;
                    v.pos = new Vec2(10, 0);
                    if (slot >= 0) m.EquipWeapon(f, slot);
                    var p = new Pad(m);
                    p.Idle(10);
                    if (slot < 0)
                    {
                        p.Run(1, Key(1, 0, true));  // a flick forward + attack
                        Assert.IsTrue(f.move == FSmash, $"{r[c].name} bare-handed: the flick is a smash (move {f.move})");
                        continue;
                    }
                    p.Run(1, Key(0, 0, true));  // a plain attack
                    Assert.IsTrue(f.state == FState.Attack && f.move == Jab, $"{r[c].name} weapon {slot}: the attack starts the M1 (move {f.move})");
                    int seen = 1, hits = 0;
                    float pct = v.percent;
                    for (int i = 0; i < 120; ++i)
                    {
                        p.Run(1, Key(0, 0, i % 4 < 2));  // mashing the attack button
                        if (f.state == FState.Attack && f.move == Jab + seen && seen < 3) ++seen;
                        if (v.percent > pct) { ++hits; pct = v.percent; }
                    }
                    Assert.IsTrue(seen == 3 && hits >= 3, $"{r[c].name} weapon {slot}: the M1 chains its 3 hits ({seen} moves, {hits} hits)");
                    for (int i = 0; i < 120 && f.state != FState.Idle; ++i) p.Idle(1);
                    p.Run(1, Key(1, 0, true));  // a flick forward + attack
                    Assert.IsTrue(f.state == FState.Attack && f.move == (Own(FSmash) ? FSmash : Jab3), $"{r[c].name} weapon {slot}: the flick is the heavy attack, the finisher or the kit's own smash (move {f.move})");
                    f.pos = new Vec2(-60, -200);
                    f.grounded = false;
                    m.SetState(f, FState.Air);
                    p.Idle(1);  // the attack button let go
                    p.Run(1, Key(0, -1, true));  // up + attack in the air
                    Assert.IsTrue(f.state == FState.Attack && f.move == (Own(UAir) ? UAir : NAir), $"{r[c].name} weapon {slot}: every aerial is the air M1 or the kit's own (move {f.move})");
                    foreach (int id in new[] { NSpecial, SSpecial, USpecial, DSpecial })
                        Assert.IsTrue(f.MoveDef(id).Exists() && (f.MoveDef(id).name != r[c].moves[id].name || (r[c].name == "Shiden" && slot == 0)), $"{r[c].name} weapon {slot}: skill {id} is its own");  // his fists keep their skills in the gauntlets
                }
        }

        // Hakuen's katana ultimate cuts through: he lands past the foe with his back to it, holds it there, then sends it
        // away from him (RosterH01.cs).
        [Test]
        public void TestHakuenUltPassesThrough()
        {
            var cfg = Duel(0, 0, 1, false, false);
            cfg.items = false;
            var m = new Match(cfg);
            SkipCountdown(m);
            var f = m.fighters[0]; var v = m.fighters[1];
            f.pos = new Vec2(-120, 0); f.facing = 1;
            v.pos = new Vec2(40, 0);
            m.EquipWeapon(f, 0);
            var p = new Pad(m);
            p.Idle(10);
            f.ult = kUltMax; f.finalSmash = true;
            p.Run(1, new InputState { ultimate = true });
            Assert.IsTrue(f.move == FinalSmash, "the ultimate starts");
            for (int i = 0; i < 300 && f.move == FinalSmash && f.moveFrame < 45; ++i) p.Idle(1);
            Assert.IsTrue(f.pos.x > v.pos.x + 150.0f, $"past the foe ({f.pos.x:F0}, foe at {v.pos.x:F0})");
            Assert.AreEqual(1, f.facing, "his back to the foe");
            Assert.AreEqual(FState.Captured, v.state, "the foe hangs behind him");
            for (int i = 0; i < 300 && v.state == FState.Captured; ++i) p.Idle(1);
            p.Idle(6);
            Assert.IsTrue(v.vel.x + v.kbVel.x < 0.0f, "launched away from him");
        }

        // Every ultimate (bare-handed and with each weapon) hits, lets its victim go, and can KO at high percent.
        [Test]
        public void TestAllUltimates()
        {
            var r = Roster.All();
            for (int c = 0; c < r.Count; ++c)
                for (int slot = -1; slot <= 1; ++slot)
                    for (int pass = 0; pass < 2; ++pass)  // 0: at 30%, how much damage; 1: at 130%, does it KO
                    {
                        var cfg = Duel(0, c, c == 0 ? 1 : 0, false, false);
                        cfg.items = false;
                        var m = new Match(cfg);
                        SkipCountdown(m);
                        var f = m.fighters[0]; var v = m.fighters[1];
                        f.pos = new Vec2(-120, 0); f.facing = 1;
                        v.pos = new Vec2(40, 0);
                        v.percent = pass == 0 ? 30.0f : 130.0f;
                        if (slot >= 0) m.EquipWeapon(f, slot);
                        var p = new Pad(m);
                        p.Idle(10);
                        f.ult = kUltMax; f.finalSmash = true;
                        p.Run(1, new InputState { ultimate = true });
                        string name = f.MoveDef(FinalSmash).name;
                        Assert.IsTrue(f.move == FinalSmash, $"{r[c].name}/{slot}: ultimate starts");
                        float before = v.percent;
                        int stocks = v.stocks, captured = 0, maxCaptured = 0;
                        bool sawForm = false;
                        float peak = before;
                        for (int i = 0; i < 360; ++i)
                        {
                            p.Idle(1);
                            if (v.stocks == stocks) peak = MathUtil.Maxf(peak, v.percent);
                            captured = v.state == FState.Captured ? captured + 1 : 0;
                            maxCaptured = Math.Max(maxCaptured, captured);
                            sawForm = sawForm || f.form >= 0;
                            if (!Sane(m)) break;
                        }
                        Assert.IsTrue(Sane(m), $"{name}: sane");
                        Assert.IsTrue(v.state != FState.Captured, $"{name}: the victim is released (state {(int)v.state})");
                        Assert.IsTrue(maxCaptured < 140, $"{name}: held {maxCaptured} frames");
                        if (pass == 0)
                        {
                            float dealt = peak - before;
                            Assert.IsTrue(dealt >= 10.0f || v.stocks < stocks, $"{name}: deals damage ({dealt:F1}%)");
                            TestContext.WriteLine($"  {r[c].name,-10} {name,-32} {dealt,5:F1}%{(v.stocks < stocks ? "  KO at 30%" : "")}{(maxCaptured > 0 ? "  (capture)" : "")}{(sawForm ? "  (transformation)" : "")}");
                        }
                        else
                            Assert.IsTrue(v.stocks < stocks || sawForm, $"{name}: KOs at 130% ({v.percent:F0}%, pos {v.pos.x:F0},{v.pos.y:F0})");
                    }
        }

        static string TextFormatShield(float shield) => $"shield left {100.0f * shield / kMaxShield,2:F0}%";

        // Ultimates can be blocked: a fighter holding its shield is never caught, takes no damage while the shield
        // holds, and the shield pays for it (it is left low, or breaks under the heaviest ones).
        [Test]
        public void TestUltimatesBlocked()
        {
            var r = Roster.All();
            int broken = 0, total = 0;
            for (int c = 0; c < r.Count; ++c)
                for (int slot = -1; slot <= 1; ++slot)
                {
                    var cfg = Duel(0, c, c == 0 ? 1 : 0, false, false);
                    cfg.items = false;
                    var m = new Match(cfg);
                    SkipCountdown(m);
                    var f = m.fighters[0]; var v = m.fighters[1];
                    f.pos = new Vec2(-120, 0); f.facing = 1;
                    v.pos = new Vec2(40, 0);
                    v.percent = 30.0f;
                    if (slot >= 0) m.EquipWeapon(f, slot);
                    var @in = new InputState[4];
                    @in[1].shield = true;
                    for (int i = 0; i < 10; ++i) m.Step(@in);
                    f.ult = kUltMax; f.finalSmash = true;
                    @in[0].ultimate = true;
                    m.Step(@in);
                    @in[0].ultimate = false;
                    string name = f.MoveDef(FinalSmash).name;
                    bool caught = false, broke = false;
                    float hurtWhileShielded = 0.0f, last = v.percent;
                    for (int i = 0; i < 360 && f.state == FState.Attack && f.move == FinalSmash; ++i)
                    {
                        m.Step(@in);
                        caught = caught || (v.state == FState.Captured && !broke);
                        broke = broke || v.state == FState.ShieldBreak || v.shield <= 0.0f;  // (worn out and hit in the same frame)
                        if (!broke) hurtWhileShielded += MathUtil.Maxf(0.0f, v.percent - last);
                        last = v.percent;
                    }
                    ++total;
                    if (broke) ++broken;
                    Assert.IsTrue(!caught, $"{name}: a shield stops the catch");
                    Assert.IsTrue(hurtWhileShielded < 0.01f, $"{name}: no damage through the shield ({hurtWhileShielded:F1}%)");
                    TestContext.WriteLine($"  {r[c].name,-10} {name,-32} {(broke ? "breaks the shield" : TextFormatShield(v.shield))}");
                }
            TestContext.WriteLine($"  {total - broken}/{total} ultimates blocked without breaking the shield");
        }

        // Level 10 is level 9 with double damage (the match applies it, not the brain).
        [Test]
        public void TestLevel10()
        {
            var dealt = new float[2];
            for (int pass = 0; pass < 2; ++pass)
            {
                var cfg = Duel(0, 0, 0, true, false);
                cfg.slots[0].level = pass == 0 ? 9 : 10;
                cfg.items = false;
                var m = new Match(cfg);
                SkipCountdown(m);
                m.fighters[0].pos = new Vec2(-40, 0); m.fighters[0].facing = 1; m.fighters[1].pos = new Vec2(20, 0);
                var @in = new InputState[4];
                @in[0].attack = true; m.Step(@in); @in[0].attack = false;
                for (int i = 0; i < 25; ++i) m.Step(@in);
                dealt[pass] = m.fighters[1].percent;
            }
            Assert.IsTrue(dealt[0] > 0.0f && MathF.Abs(dealt[1] - 2.0f * dealt[0]) < 0.01f,
                          $"level 10 jab {dealt[1]:F1}% vs level 9 {dealt[0]:F1}%");
        }

        [Test]
        public void TestTraining()
        {
            var cfg = Duel(3, 2, 0, false, true);  // no side walls: Abîme Lunaire's cliffs bounce the dummy back
            cfg.training = true; cfg.items = false;
            var m = new Match(cfg);
            SkipCountdown(m);
            var dummy = new CpuBrain(5, 3);
            dummy.SetDummy(CpuBrain.kDummyStand);
            var v = m.fighters[1];
            v.percent = 200;
            m.fighters[0].pos = new Vec2(200, 0); m.fighters[0].facing = 1; v.pos = new Vec2(270, 0);
            var @in = new InputState[4];
            for (int i = 0; i < 10; ++i) { @in[1] = dummy.Think(m, 1); m.Step(@in); }
            Assert.IsTrue(@in[1].stick.Len() == 0.0f && !@in[1].attack && !@in[1].jump, "standing dummy does nothing");
            @in[0].cstick = new Vec2(1, 0); m.Step(@in); @in[0].cstick = new Vec2(0, 0);
            int falls = v.falls;
            for (int i = 0; i < 600; ++i) { @in[1] = dummy.Think(m, 1); m.Step(@in); }
            Assert.IsTrue(v.falls > falls, "the dummy was KO'd");
            Assert.IsTrue(v.stocks == 3 && !v.eliminated && !m.finished, $"no stock lost in training (stocks {v.stocks})");
            v.percent = 80;
            m.ResetPositions();
            Assert.IsTrue(v.percent == 0.0f && m.fighters[0].percent == 0.0f, "reset clears damage");
            {   // The options of the training pause menu
                var t = new Match(cfg);
                SkipCountdown(t);
                var me = t.fighters[0]; var dm = t.fighters[1];
                var none = new InputState[4];
                t.trainInfiniteUlt = true;
                t.Step(none);
                Assert.IsTrue(me.finalSmash && me.ult >= kUltMax, "infinite ultimate: the meter is full");
                me.pos = new Vec2(-100, 0); me.facing = 1; dm.pos = new Vec2(100, 0);
                var p = new Pad(t);
                p.Idle(20);
                var ult = new InputState { ultimate = true };
                p.Run(1, ult);
                Assert.IsTrue(me.move == FinalSmash, "the ultimate goes");
                p.Idle(600);
                Assert.IsTrue(me.finalSmash, "... and the meter fills up again");
                t.trainInfiniteUlt = false; t.trainZeroPercent = true;
                t.ResetPositions();
                me.pos = new Vec2(0, 0); me.facing = 1; dm.pos = new Vec2(40, 0);
                p.Idle(30);
                int fallsBefore = dm.falls;
                bool hit = false;
                for (int i = 0; i < 4; ++i)
                {
                    p.Run(1, Key(0, 0, true));
                    for (int j = 0; j < 14; ++j)
                    {
                        p.Idle(1);
                        foreach (var e in t.events) hit = hit || (e.type == EvType.Hit && e.b == dm.id);
                    }
                }
                Assert.IsTrue(hit && dm.percent == 0.0f && dm.falls == fallsBefore, $"hit, and it stays at 0 % ({dm.percent:F1}%)");
                t.trainZeroPercent = false;
                t.SetTrainFight(true);
                Assert.IsTrue(dm.stocks == Match.kTrainStocks && me.stocks == Match.kTrainStocks, "fight mode: 3 stocks each");
                bool gameSet = false;
                for (int k = 0; k < 3; ++k)
                    for (int i = 0; i < 1500 && dm.stocks > 2 - k; ++i)
                    {
                        if (dm.Active() && dm.state != FState.Respawn) dm.pos = new Vec2(0, 3000);  // under the blast zone
                        t.Step(none);
                        foreach (var e in t.events) gameSet = gameSet || e.type == EvType.GameSet;
                    }
                Assert.IsTrue(dm.stocks == 0 && dm.eliminated && gameSet, $"three falls end the fight (stocks {dm.stocks})");
                Assert.IsTrue(!t.finished, "the training goes on");
                for (int i = 0; i < 200; ++i) t.Step(none);
                Assert.IsTrue(dm.stocks == Match.kTrainStocks && !dm.eliminated && me.stocks == Match.kTrainStocks,
                              $"then the fight starts over (stocks {dm.stocks})");
                t.SetTrainFight(false);
                int falls2 = dm.falls;
                for (int i = 0; i < 1500 && dm.falls == falls2; ++i)
                {
                    if (dm.Active() && dm.state != FState.Respawn) dm.pos = new Vec2(0, 3000);
                    t.Step(none);
                }
                Assert.IsTrue(dm.falls > falls2 && dm.stocks == Match.kTrainStocks, "fight mode off: lives are infinite again");
            }
        }

        [Test]
        public void TestRecovery()
        {
            var roster = Roster.All();
            for (int c = 0; c < roster.Count; ++c)
                for (int side = -1; side <= 1; side += 2)
                {
                    var m = new Match(Duel(0, c, 0, true, false));
                    SkipCountdown(m);
                    var brain = new CpuBrain(9, (uint)(42 + c));
                    var f = m.fighters[0];
                    m.fighters[1].pos = new Vec2(-side * 300.0f, 0);
                    f.pos = new Vec2(side * 700.0f, 60.0f);
                    f.grounded = false;
                    f.airJumps = 0;  // worst case: only the special can save us
                    f.state = FState.Air;
                    bool safe = false;
                    for (int i = 0; i < 600 && f.stocks == 3; ++i)
                    {
                        var @in = new InputState[4];
                        @in[0] = brain.Think(m, 0);
                        m.Step(@in);
                        if (f.state == FState.LedgeHang || (f.grounded && f.groundPlat == 0))
                        {
                            safe = true;
                            break;  // back on the stage: what the CPU does next is not the recovery
                        }
                    }
                    Assert.IsTrue(safe && f.stocks == 3,
                        $"{roster[c].name} failed to recover from x={side * 700} (pos {f.pos.x:F0},{f.pos.y:F0} state {(int)f.state})");
                }
        }

        // Every stage, every fighter: thrown off either side (and into the Valley of the End's gap), it gets back.
        [Test]
        public void TestRecoveryStages()
        {
            var roster = Roster.All();
            int tries = 0, saved = 0;
            for (int st = 1; st < Stage.List().Count; ++st)
            {
                var sd = Stage.List()[st];
                float outer = 0.0f;
                bool gap = false;
                foreach (var p in sd.platforms)
                    if (p.solid)
                    {
                        outer = Maxf(outer, Maxf(MathF.Abs(p.@base.Left()), MathF.Abs(p.@base.Right())));
                        gap = gap || (p.@base.Left() > 0.0f);  // a solid entirely on the right: there is a hole in the middle
                    }
                for (int c = 0; c < roster.Count; ++c)
                    for (int @from = -1; @from <= (gap ? 2 : 1); @from += (gap ? 1 : 2))
                    {
                        if (@from == 0) continue;
                        var m = new Match(Duel(st, c, 0, true, false));
                        SkipCountdown(m);
                        var brain = new CpuBrain(9, (uint)(77 + c * 3 + st));
                        var f = m.fighters[0];
                        bool inGap = @from == 2;
                        m.fighters[1].pos = new Vec2(inGap ? 300.0f : -@from * 260.0f, 0);
                        m.fighters[1].grounded = true;
                        f.pos = inGap ? new Vec2(0.0f, 120.0f) : new Vec2(@from * (outer + 260.0f), 60.0f);
                        f.grounded = false;
                        f.airJumps = 0;  // worst case: only the special can save us
                        f.state = FState.Air;
                        bool safe = false;
                        for (int i = 0; i < 600 && f.stocks == 3; ++i)
                        {
                            var @in = new InputState[4];
                            @in[0] = brain.Think(m, 0);
                            m.Step(@in);
                            if (f.state == FState.LedgeHang || (f.grounded && f.groundPlat >= 0 && m.platforms[f.groundPlat].solid))
                                safe = true;
                        }
                        ++tries;
                        if (safe && f.stocks == 3) ++saved;
                        Assert.IsTrue(safe && f.stocks == 3,
                            $"{roster[c].name} failed to recover on {sd.name} from {(inGap ? "the gap" : @from < 0 ? "the left" : "the right")} (pos {f.pos.x:F0},{f.pos.y:F0} state {(int)f.state})");
                    }
            }
            TestContext.WriteLine($"  {saved}/{tries} recoveries");
        }

        [Test]
        public void TestBattles()
        {
            var roster = Roster.All();
            int nChars = roster.Count;
            int finished = 0, total = 0;
            long frames = 0;
            var koPct = new List<float>();
            var wins = new int[nChars];
            for (int stage = 0; stage < Stage.List().Count; ++stage)
                for (int k = 0; k < 4; ++k)
                {
                    int[] chars = k % 2 == 1 ? new[] { k % nChars, (k + 1) % nChars }
                                             : new[] { k % nChars, (k + 1) % nChars, (k + 2) % nChars, (k + 3) % nChars };
                    var r = CpuBattle(stage, chars, (uint)(1000 + stage * 10 + k), 60 * 60 * 8, koPct);
                    ++total;
                    if (r.finished) { ++finished; if (r.winner >= 0) wins[chars[r.winner]]++; }
                    frames += r.frames;
                    TestContext.WriteLine($"  stage {stage}, {chars.Length} fighters: {(r.finished ? "finished" : "TIMEOUT")} in {r.frames / 60.0f:F1}s");
                }
            Assert.IsTrue(finished >= total - 2, $"most CPU battles should end ({finished}/{total})");
            float avg = 0;
            foreach (float p in koPct) avg += p;
            if (koPct.Count > 0) avg /= (float)koPct.Count;
            TestContext.WriteLine(FormattableString.Invariant($"  KOs: {koPct.Count}, average KO percent: {avg:F0}%, avg match {frames / 60.0f / total:F1}s"));
            for (int c = 0; c < nChars; ++c) TestContext.WriteLine($"  wins {roster[c].name,-6} {wins[c]}");
        }

        // 1100 CPU duels: nobody wins or loses nearly all of theirs. Unity stops a test after 180 s by default: this one may
        // need longer.
        [Test, Timeout(600000)]
        public void TestBalance()
        {
            var roster = Roster.All();
            int n = roster.Count;
            var wins = new int[n]; var games = new int[n];
            var koAt = new List<float>[n];  // per fighter: the victim's percent at each of its KOs
            for (int c = 0; c < n; ++c) koAt[c] = new List<float>();
            int timeouts = 0, earlyUlt = 0;
            const int kIn = 3;  // the first fighters of the roster are the ones the game ships
            var pair = new int[kIn, kIn];  // how many duels each won against each
            for (int a = 0; a < n; ++a)
                for (int b = 0; b < n; ++b)
                {
                    if (a == b) continue;
                    bool shipped = a < kIn && b < kIn;  // five times the duels
                    for (uint seed = 0; seed < (shipped ? 200 : 40); ++seed)  // 3 duels on one stage were noise (a fighter at 33 or 67 %)
                    {
                        var cfg = Duel((int)(seed % (uint)Stage.List().Count), a, b, true, true);
                        cfg.seed = 50 + seed;
                        var m = new Match(cfg);
                        var ba = new CpuBrain(9, seed * 3 + 1); var bb = new CpuBrain(9, seed * 3 + 2);
                        int[] ultUntil = { -1, -1 };  // a KO up to this frame comes from that fighter's ultimate
                        for (int i = 0; i < 60 * 60 * 6 && !m.finished; ++i)
                        {
                            var @in = new InputState[4];
                            @in[0] = ba.Think(m, 0);
                            @in[1] = bb.Think(m, 1);
                            float[] pct = { m.fighters[0].percent, m.fighters[1].percent };
                            int[] by = { m.fighters[0].lastHitBy, m.fighters[1].lastHitBy };
                            for (int k = 0; k < 2; ++k)
                                if (m.fighters[k].state == FState.Attack && m.fighters[k].move == FinalSmash) ultUntil[k] = m.frame + 150;
                            m.Step(@in);
                            foreach (var e in m.events)  // a KO by the opponent's blow (not a fall on its own)
                                if (e.type == EvType.KO && e.a >= 0 && e.a < 2 && by[e.a] == 1 - e.a)
                                {
                                    koAt[e.a == 0 ? b : a].Add(pct[e.a]);
                                    if (pct[e.a] < 70.0f && m.frame <= ultUntil[1 - e.a]) ++earlyUlt;
                                }
                        }
                        if (!m.finished) ++timeouts;
                        int won = !m.finished ? -1 : m.winner == 0 ? a : m.winner == 1 ? b : -1;
                        if (shipped && won >= 0) ++pair[won, a + b - won];
                        if (seed >= 40) continue;
                        games[a]++; games[b]++;
                        if (won >= 0) wins[won]++;
                    }
                }
            var lines = new List<string>();
            var rate = new float[n];
            for (int c = 0; c < n; ++c)
            {
                rate[c] = 100.0f * wins[c] / Math.Max(1, games[c]);
                lines.Add($"  {Name6(roster[c].name)} win rate {Pct(rate[c], 3)}%");
            }
            for (int b = 1; b < kIn; ++b)
                for (int a = 0; a < b; ++a) lines.Add($"  {roster[b].name} beats {roster[a].name} in {Pct(pair[b, a] / 4.0f, 3)}% of 400 duels");
            int early = 0, all = 0;
            for (int c = 0; c < n; ++c)
            {
                var k = koAt[c];
                if (k.Count == 0) continue;
                float sum = 0.0f, low = 1e9f;
                int under = 0;
                foreach (float p in k) { sum = (float)(sum + p); low = Minf(low, p); if (p < 70.0f) ++under; }
                early += under; all += k.Count;
                lines.Add($"  {Name6(roster[c].name)} KOs at {Pct((float)(sum / k.Count), 3)}% on average, the earliest at {Pct(low, 3)}%, " +
                          $"{Pct((float)(100.0f * under / k.Count), 2)}% of them under 70%");
            }
            lines.Add($"  {all} KOs, {Pct((float)(100.0f * early / Math.Max(1, all)), 0)}% of them under 70% ({earlyUlt} of those by an ultimate)");
            foreach (var l in lines) TestContext.WriteLine(l);
            // The fighters not in the game yet keep their old hit boxes: with the redrawn ones and the new arenas (30/12), N° 07 wins 23% and N° 08 77%.
            for (int c = 0; c < n; ++c)
                Assert.IsTrue(rate[c] >= (c < kIn ? 25.0f : 20.0f) && rate[c] <= (c < kIn ? 70.0f : 80.0f), $"{roster[c].name} wins {rate[c]:F0}% of its duels");
            for (int b = 1; b < kIn; ++b)
                for (int a = 0; a < b; ++a)
                    Assert.IsTrue(pair[b, a] >= 140 && pair[b, a] <= 260, $"{roster[b].name} wins {pair[b, a] / 4.0f:F0}% against {roster[a].name}");
            Assert.IsTrue(timeouts <= 8, $"{timeouts} duels timed out");
        }

        // printf's %*.0f: glibc rounds the exact value, ties to even (Mono's F0 rounds 52.5 up).
        static string Pct(float v, int width) =>
            Math.Round((double)v, MidpointRounding.ToEven).ToString("F0", CultureInfo.InvariantCulture).PadLeft(width);
        // printf's %-6s pads by bytes: "N° 03" is 6 bytes in UTF-8.
        static string Name6(string s) => s + new string(' ', Math.Max(0, 6 - System.Text.Encoding.UTF8.GetByteCount(s)));

        [Test]
        public void TestDeterminism()
        {
            var a = CpuBattle(1, new[] { 0, 3, 4 }, 777, 60 * 60 * 3);
            var b = CpuBattle(1, new[] { 0, 3, 4 }, 777, 60 * 60 * 3);
            Assert.IsTrue(a.frames == b.frames && a.winner == b.winner,
                          $"same seed, same result ({a.frames}/{a.winner} vs {b.frames}/{b.winner})");
        }

        [Test]
        public void TestHakuen()
        {
            int h = CharIndex("Hakuen"), o = CharIndex("N° 07");
            Assert.IsTrue(Roster.All()[h].name == "Hakuen", "Hakuen is in the roster");
            Match Fresh(float gap)
            {
                var cfg = Duel(0, h, o, false, false);
                cfg.items = false;
                cfg.weapons = false;
                var mm = new Match(cfg);
                SkipCountdown(mm);
                mm.fighters[0].pos = new Vec2(0, 0);
                mm.fighters[0].facing = 1;
                mm.fighters[1].pos = new Vec2(gap, 0);
                mm.fighters[1].facing = -1;
                mm.fighters[0].weapon = 0;  // the nodachi in hand (its drops wait for the clips)
                mm.fighters[0].weapons = 1;
                return mm;
            }
            var @in = new InputState[4];
            void Sheathe(Match mm)  // hold the jab until it sheathes
            {
                @in[0] = Key(0, 0, true);
                for (int i = 0; i < 120 && mm.fighters[0].move != Extra1; ++i) mm.Step(@in);
                Assert.IsTrue(mm.fighters[0].move == Extra1, $"holding the jab sheathes (move {mm.fighters[0].move})");
            }
            {  // let go in the window: the Coupe-éclair, whose hit gives will
                var m = Fresh(70);
                var f = m.fighters[0];
                Sheathe(m);
                bool glint = false;
                for (int i = 0; i < 200 && f.charge < f.MoveDef(Extra1).perfectFrom + 2; ++i)
                {
                    m.Step(@in);
                    foreach (var e in m.events) glint |= e.type == EvType.Glint;
                }
                Assert.IsTrue(glint, "the Glint shows the perfect window");
                @in[0] = new InputState();
                m.Step(@in);
                Assert.IsTrue(f.move == Extra2, $"let go in the window: the Coupe-éclair (move {f.move})");
                for (int i = 0; i < 60 && f.state == FState.Attack; ++i) m.Step(@in);
                Assert.IsTrue(m.fighters[1].percent > 0.0f && f.will == 1, $"it hits and gives one will ({m.fighters[1].percent:F0}%, will {f.will})");
                f.will = kWillMax;  // full will: she awakens as soon as she can act
                for (int i = 0; i < 5 && f.form < 0; ++i) m.Step(@in);
                Assert.IsTrue(f.form == f.def.willForm && f.will == 0, $"full will awakens her (form {f.form}, will {f.will})");
                for (int i = 0; i < 120 && f.state != FState.Idle; ++i) m.Step(@in);
                m.fighters[1].pos = new Vec2(400, 0);
                int shots = m.projectiles.Count;
                float x0 = f.pos.x;
                bool hidden = false;
                @in[0] = Key(0, 0, true);
                for (int i = 0; i < 12; ++i)
                {
                    m.Step(@in);
                    @in[0] = new InputState();
                    hidden |= f.move == FTilt && f.intangible > 0 && f.moveFrame < f.MoveDef(FTilt).teleportFrame;
                }
                Assert.IsTrue(f.move == FTilt && hidden, $"awake, her jab is the blink cut and she vanishes (move {f.move})");
                Assert.IsTrue(f.pos.x - x0 > 40.0f, $"she reappears ahead ({f.pos.x - x0:F0} px)");
                Assert.IsTrue(m.projectiles.Count > shots, $"awake, her jab throws a crescent ({shots} -> {m.projectiles.Count})");
                @in[0] = Key(0, 0, true);
                for (int i = 0; i < 40 && f.move != UTilt; ++i)
                {
                    m.Step(@in);
                    @in[0] = i % 2 != 0 ? Key(0, 0, true) : new InputState();
                }
                Assert.IsTrue(f.move == UTilt, $"the second blink cut follows (move {f.move})");
            }
            {  // bare-handed: the Coupe-éclair gives no will
                var m = Fresh(70);
                var f = m.fighters[0];
                f.weapon = -1;
                f.weapons = 0;
                Sheathe(m);
                for (int i = 0; i < 200 && f.charge < f.MoveDef(Extra1).perfectFrom + 2; ++i) m.Step(@in);
                @in[0] = new InputState();
                m.Step(@in);
                for (int i = 0; i < 60 && f.state == FState.Attack; ++i) m.Step(@in);
                Assert.IsTrue(m.fighters[1].percent > 0.0f && f.will == 0, $"bare-handed, its hit gives no will ({m.fighters[1].percent:F0}%, will {f.will})");
            }
            {  // the nodachi's neutral: cuts open ahead, four in a row, then the long recharge
                var m = Fresh(200);
                var f = m.fighters[0];
                var v = m.fighters[1];
                int casts = 0;
                void Spam(int frames)
                {
                    for (int i = 0; i < frames; ++i)
                    {
                        @in[0] = Key(0, 0, false, false, false, f.state != FState.Attack && i % 2 == 0);
                        m.Step(@in);
                        if (f.state == FState.Attack && f.move == NSpecial && f.moveFrame == 1) ++casts;
                    }
                }
                Spam(240);  // four 52-frame cuts
                Assert.IsTrue(casts == 4, $"four cuts in a row ({casts})");
                Assert.IsTrue(f.moveCooldown[NSpecial] > 6 * 60, $"then a long recharge ({f.moveCooldown[NSpecial]} frames)");
                Spam(60);
                Assert.IsTrue(casts == 4, $"no fifth while it recharges ({casts})");
                Assert.IsTrue(v.percent > 0.0f, $"the cuts open on the opponent 200 px ahead ({v.percent:F0}%)");
                @in[0] = new InputState();
            }
            {  // let go too early: the plain cut
                var m = Fresh(70);
                Sheathe(m);
                @in[0] = new InputState();
                for (int i = 0; i < 40 && m.fighters[0].move == Extra1; ++i) m.Step(@in);
                Assert.IsTrue(m.fighters[0].move == Extra3, $"let go too early: the plain cut (move {m.fighters[0].move})");
            }
            {  // the Prescience held: the opponent's blows are parried, the third fills the will and he ripostes
                var m = Fresh(40);
                var f = m.fighters[0];
                var v = m.fighters[1];
                for (int i = 0; i < 260 && f.parried < 3; ++i)
                {
                    @in[0] = Key(0, 1, false, false, false, true);
                    @in[1] = Key(0, 0, i >= 12 && i % 4 < 2);  // once he is in the parry window
                    m.Step(@in);
                }
                Assert.IsTrue(f.parried == 3, $"three blows parried ({f.parried})");
                Assert.IsTrue(f.will == kWillMax, $"the third parry fills the will ({f.will})");
                @in[1] = new InputState();
                float before = v.percent;
                for (int i = 0; i < 40; ++i) m.Step(@in);
                Assert.IsTrue(v.percent > before, $"the riposte hits ({before:F0}% -> {v.percent:F0}%)");
            }
            {  // each blade has its own ultimate (the cuts); the thunder stays bare-handed
                var m = Fresh(200);
                var d = m.fighters[0].def;
                foreach (int s in new[] { 0, 1 })
                {
                    string a = "none";
                    foreach (var (id, md) in d.weapons[s].moves)
                        if (id == FinalSmash) a = md.name;
                    Assert.IsTrue(a != "none" && a != d.moves[FinalSmash].name, $"weapon {(char)('A' + s)} has its own ultimate ({a})");
                }
            }
            {  // her ultimate: each bolt strikes where the opponent stood when it appeared; stepping away dodges it
                var m = Fresh(200);
                var f = m.fighters[0];
                var v = m.fighters[1];
                f.weapon = -1;  // bare-handed: the blades cut instead
                f.weapons = 0;
                f.ult = kUltMax;
                f.finalSmash = true;
                @in[0] = new InputState { ultimate = true };
                m.Step(@in);
                @in[0] = new InputState();
                for (int i = 0; i < 120 && m.projectiles.Count == 0; ++i) m.Step(@in);
                Assert.IsTrue(m.projectiles.Count > 0, "the first bolt appears");
                float spot = m.projectiles[0].pos.x, before = v.percent;
                v.pos.x = spot - 300.0f;  // steps away before it strikes
                for (int i = 0; i < 32; ++i) m.Step(@in);  // (it strikes after 28 frames, the next one 10 frames later)
                Assert.IsTrue(m.projectiles[0].pos.x == spot && v.percent == before, $"the bolt stays on its spot and misses ({v.percent - before:F0}%)");
                for (int i = 0; i < 30; ++i) m.Step(@in);
                Assert.IsTrue(v.percent > before, $"the next bolt falls where he stands now ({v.percent - before:F0}%)");
            }
        }

        [Test]
        public void TestFuyuri()
        {
            int fu = CharIndex("Fuyuri");
            Assert.IsTrue(Roster.All()[fu].name == "Fuyuri", "Fuyuri is in the roster");
            var @in = new InputState[4];
            Match Fresh(float gap, int slot)
            {
                var cfg = Duel(0, fu, CharIndex("N° 08"), false, false);
                cfg.items = cfg.weapons = false;
                var m = new Match(cfg);
                SkipCountdown(m);
                (m.fighters[0].pos, m.fighters[0].facing) = (new Vec2(0, 0), 1);
                (m.fighters[1].pos, m.fighters[1].facing) = (new Vec2(gap, 0), -1);
                if (slot >= 0) m.EquipWeapon(m.fighters[0], slot);
                @in[0] = @in[1] = new InputState();
                for (int i = 0; i < 20; ++i) m.Step(@in);
                return m;
            }
            // Plays a move to its end (and its shots): the hits, the most marks the foe carried, the marks blown up.
            (int hits, int marks, int blown) Play(Match m, int id, int frames = 120)
            {
                int hits = 0, marks = 0, blown = 0;
                m.StartMove(m.fighters[0], id);
                Assert.AreEqual(id, m.fighters[0].move, "the move plays, not the kit's M1");
                for (int i = 0; i < frames; ++i)
                {
                    m.Step(@in);
                    marks = Math.Max(marks, m.fighters[1].marks);
                    foreach (var e in m.events)
                    {
                        if (e.type == EvType.Hit && e.b == 1) ++hits;
                        if (e.type == EvType.MarksBurst) blown += (int)e.strength;
                    }
                }
                return (hits, marks, blown);
            }
            foreach (var (slot, id, gap, hits, marks) in new[]
            {
                (-1, NSpecial, 150.0f, 1, 1), (0, NSpecial, 70.0f, 4, 3), (0, SSpecial, 130.0f, 1, 2), (0, USpecial, 60.0f, 1, 1),
                (0, FTilt, 80.0f, 1, 1), (0, UTilt, 60.0f, 1, 1), (0, DTilt, 80.0f, 1, 1), (1, NSpecial, 200.0f, 1, 2)
            })
            {
                var r = Play(Fresh(gap, slot), id);
                Assert.IsTrue(r.hits == hits && r.marks == marks && r.blown == 0, $"weapon {slot}, move {id}: {r.hits} hits and {r.marks} marks, not {hits} and {marks}");
            }
            foreach (var (slot, id, gap) in new[] { (-1, SSpecial, 140.0f), (-1, USpecial, 50.0f), (0, DSpecial, 75.0f), (1, SSpecial, 150.0f), (1, DSpecial, 82.0f) })
            {
                float plain = 0.0f;
                foreach (int carried in new[] { 0, 5 })
                {
                    var m = Fresh(gap, slot);
                    (m.fighters[1].marks, m.fighters[1].markTimer) = (carried, 400);
                    var r = Play(m, id);
                    float dealt = m.fighters[1].percent;
                    Assert.IsTrue(r.hits > 0 && r.blown == carried && m.fighters[1].marks == 0, $"weapon {slot}, move {id}: {r.hits} hits, {r.blown} of {carried} marks blown up");
                    if (carried == 0) plain = dealt;
                    else Assert.IsTrue(dealt > plain + 5.0f, $"weapon {slot}, move {id}: five marks hurt more ({dealt:F1}% against {plain:F1}%)");
                }
            }
            {  // the marks: five at most, gone after a while
                var m = Fresh(200, 1);
                for (int i = 0; i < 3; ++i) { m.fighters[0].moveCooldown[NSpecial] = 0; m.fighters[1].pos = new Vec2(200, 0); Play(m, NSpecial, 60); }
                Assert.AreEqual(kMarksMax, m.fighters[1].marks, "five marks at most");
                for (int i = 0; i < 600; ++i) m.Step(@in);
                Assert.AreEqual(0, m.fighters[1].marks, "they fade");
            }
            {  // the trap: nothing happens until a foe steps on it; then it pulls it in and explodes
                var m = Fresh(300, 1);
                var v = m.fighters[1];
                var r = Play(m, DSpecial, 60);
                Assert.IsTrue(r.hits == 0 && m.projectiles.Count == 1, "the trap waits");
                var trap = m.projectiles[0];
                Assert.IsTrue(MathF.Abs(trap.pos.y) < 0.01f, $"on the floor ({trap.pos.y})");
                v.pos = new Vec2(trap.pos.x + 40.0f, 0);
                m.Step(@in);
                Assert.IsTrue(trap.lit && v.percent == 0.0f, "a foe steps on it");
                float x = v.pos.x;
                for (int i = 0; i < 9; ++i) m.Step(@in);
                Assert.IsTrue(v.pos.x < x - 5.0f, $"it pulls ({x - v.pos.x:F0})");
                for (int i = 0; i < 4; ++i) m.Step(@in);
                Assert.IsTrue(v.percent > 0.0f && m.projectiles.Count == 0, "and explodes");
                m = Fresh(300, 1);
                Play(m, DSpecial, 400);
                Assert.IsTrue(m.projectiles.Count == 0 && m.fighters[1].percent == 0.0f, "nobody steps on it: it fades");
            }
            {  // the counter answers a blow, and only then
                var m = Fresh(60, -1);
                Assert.AreEqual(0, Play(m, DSpecial).hits, "no blow, no answer");
                m.fighters[0].moveCooldown[DSpecial] = 0;
                m.fighters[1].pos = m.fighters[0].pos + new Vec2(60, 0);
                m.StartMove(m.fighters[0], DSpecial);
                for (int i = 0; i < 8; ++i) m.Step(@in);
                m.StartMove(m.fighters[1], Jab);
                for (int i = 0; i < 40; ++i) m.Step(@in);
                Assert.IsTrue(m.fighters[1].percent > 0.0f && m.fighters[0].percent == 0.0f, "she turns the blow against its author");
            }
        }

        [Test]
        public void TestShiden()
        {
            int sh = CharIndex("Shiden");
            Assert.AreEqual("Shiden", Roster.All()[sh].name, "Shiden is in the roster");
            var @in = new InputState[4];
            Match Fresh(float gap, int slot)
            {
                var cfg = Duel(0, sh, CharIndex("N° 08"), false, false);
                cfg.items = cfg.weapons = false;
                var m = new Match(cfg);
                SkipCountdown(m);
                (m.fighters[0].pos, m.fighters[0].facing) = (new Vec2(0, 0), 1);
                (m.fighters[1].pos, m.fighters[1].facing) = (new Vec2(gap, 0), -1);
                if (slot >= 0) m.EquipWeapon(m.fighters[0], slot);
                for (int i = 0; i < 20; ++i) m.Step(@in);
                return m;
            }
            // Plays a move to its end: how many blows, bolts from the stake, overloads and explosions.
            (int hits, int bolts, int over, int booms) Play(Match m, int id, int frames = 60)
            {
                int hits = 0, bolts = 0, over = 0, booms = 0;
                m.fighters[0].moveCooldown[id] = 0;
                m.StartMove(m.fighters[0], id);
                for (int i = 0; i < frames; ++i)
                {
                    m.Step(@in);
                    foreach (var e in m.events)
                    {
                        if (e.type == EvType.Hit && e.b == 1) ++hits;
                        if (e.type == EvType.StakeBolt) ++bolts;
                        if (e.type == EvType.Overload) ++over;
                        if (e.type == EvType.Explosion) ++booms;
                    }
                }
                return (hits, bolts, over, booms);
            }
            foreach (var (slot, id, gap) in new[]
            {
                (-1, Jab, 60.0f), (-1, Jab2, 60.0f), (-1, Jab3, 50.0f), (-1, FTilt, 70.0f), (-1, UTilt, 50.0f), (-1, DTilt, 60.0f), (-1, FSmash, 75.0f), (-1, DSmash, 45.0f),
                (-1, NSpecial, 55.0f), (-1, SSpecial, 140.0f), (-1, USpecial, 40.0f), (-1, DSpecial, 60.0f), (0, Jab, 65.0f), (0, Jab3, 50.0f), (0, FSmash, 80.0f), (0, SSpecial, 140.0f),
                (1, Jab, 75.0f), (1, Jab3, 75.0f), (1, DTilt, 200.0f), (1, NSpecial, 220.0f), (1, SSpecial, 150.0f), (1, DSpecial, 45.0f)
            })
                Assert.IsTrue(Play(Fresh(gap, slot), id, 90).hits >= 1, $"weapon {slot}, move {id} lands at {gap}");
            {  // the stake: it stays, calls a bolt on each blow near it, and only the cannon's shot blows it up
                var m = Fresh(55, -1);
                var v = m.fighters[1];
                Play(m, NSpecial);
                Assert.IsTrue(m.projectiles.Count == 1 && m.projectiles[0].stake, "the stake stands");
                v.pos = new Vec2(60, 0); v.vel = v.kbVel = new Vec2(0, 0);
                int before = m.fighters[0].surge;
                Assert.AreEqual(1, Play(m, Jab, 20).bolts, "a blow by the stake calls one bolt");
                Assert.IsTrue(m.fighters[0].surge > before + 11, "and fills the gauge faster");
                m.fighters[0].pos = new Vec2(-250, 0); m.fighters[0].facing = 1;
                v.pos = new Vec2(100, 0); v.vel = v.kbVel = new Vec2(0, 0);
                m.EquipWeapon(m.fighters[0], 1);
                for (int i = 0; i < 40; ++i) m.Step(@in);
                (m.fighters[0].pos, m.fighters[0].facing, v.pos) = (new Vec2(-250, 0), 1, new Vec2(100, 0));
                float hurt = v.percent;
                var r = Play(m, NSpecial, 70);
                Assert.IsTrue(r.booms == 1 && m.projectiles.Count == 0 && v.percent > hurt + 8.0f, $"the cannon's shot blows it up ({r.booms}, {v.percent - hurt:F1}%)");
            }
            {  // two stakes: the second takes the place of the first; left alone, it goes without a sound
                var m = Fresh(400, -1);
                Play(m, NSpecial); m.fighters[0].pos = new Vec2(-200, 0); Play(m, NSpecial);
                Assert.AreEqual(1, m.projectiles.Count, "one stake at a time");
                Assert.IsTrue(Play(m, Jab, 500).booms == 0 && m.projectiles.Count == 0, "it fades");
            }
            {  // three sets, three ultimates; each lands all its blows, and leaves him on his feet
                var names = new HashSet<string>();
                foreach (int slot in new[] { -1, 0, 1 })
                {
                    var m = Fresh(200, slot);
                    Fighter f = m.fighters[0], v = m.fighters[1];
                    names.Add(f.MoveDef(FinalSmash).name);
                    float top = 0.0f, far = v.pos.x;
                    int hits = 0;
                    m.StartFinalSmash(f);
                    for (int i = 0; i < 220; ++i)
                    {
                        m.Step(@in);
                        if (f.move == FinalSmash && f.state == FState.Attack) { top = Minf(top, v.pos.y); far = Maxf(far, v.pos.x); }
                        foreach (var e in m.events) if (e.type == EvType.Hit && e.b == 1) ++hits;
                    }
                    Assert.IsTrue(hits >= 6 && v.percent > 35.0f, $"weapon {slot}: the ultimate lands ({hits} blows, {v.percent:F0}%)");
                    Assert.IsTrue(f.grounded, $"weapon {slot}: he is back on a floor ({f.pos.y})");
                    if (slot == 0) Assert.Less(top, -150.0f, "the gauntlets carry the foe to the sky");
                    if (slot == 1) Assert.Greater(far, 330.0f, "the cannon's storm takes the foe along");
                }
                Assert.AreEqual(3, names.Count, "one ultimate for each set");
            }
            {  // the Overload: a full gauge goes off in a heavy blow, never in a light one
                float Heavy(int gauge)
                {
                    var m = Fresh(75, -1);
                    m.fighters[0].surge = gauge;
                    Assert.AreEqual(gauge >= kSurgeMax ? 1 : 0, Play(m, FSmash).over, "the gauge goes off when it is full");
                    if (gauge >= kSurgeMax) Assert.AreEqual(0, m.fighters[0].surge, "and is empty again");
                    return m.fighters[1].percent;
                }
                Assert.IsTrue(Heavy(kSurgeMax) > Heavy(0) + 3.0f, "it hurts more");
                var l = Fresh(60, -1);
                l.fighters[0].surge = kSurgeMax;
                Assert.IsTrue(Play(l, Jab).over == 0 && l.fighters[0].surge == kSurgeMax, "a jab keeps it");
            }
        }
    }
}
