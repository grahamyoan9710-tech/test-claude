using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;
using Vector2 = UnityEngine.Vector2;

namespace ClashHorizon.Tests
{
    public class MatchScreenTests
    {
        // Same fighter twice: both get the ring; a fighter alone doesn't. CPUs carry their number.
        [Test]
        public void TwinsAreMarked()
        {
            var cfg = new MatchConfig();
            for (int i = 0; i < 3; ++i) cfg.slots[i] = new MatchConfig.Slot(true, i == 1 ? 1 : 0, i > 0, 5);
            var m = new Match(cfg);
            Assert.IsTrue(Render.Twin(m.fighters[0], m));
            Assert.IsFalse(Render.Twin(m.fighters[1], m));
            Assert.IsTrue(Render.Twin(m.fighters[2], m));
            Assert.AreEqual("J1", Render.Who(m.fighters[0]));
            Assert.AreEqual("CPU 3", Render.Who(m.fighters[2]));
        }

        [Test]
        public void Slam_KeyFrames()
        {
            Assert.AreEqual(Vector2.zero, Ui.Slam(-0.1f));
            Assert.AreEqual(new Vector2(-10.0f, 5.0f), Ui.Slam(0.0f));
            Assert.AreEqual(Vector2.zero, Ui.Slam(0.45f));
            Vector2 v = Ui.Slam(0.0675f);  // u = 0.15: the second key
            Assert.AreEqual(9.0f, v.x, 1e-4f);
            Assert.AreEqual(-6.0f, v.y, 1e-4f);
        }

        [Test]
        public void Bezier_SolvesXThenReturnsY()
        {
            Assert.AreEqual(0.3f, Ui.Bezier(0.3f, 0.1f, 0.1f, 0.6f, 0.6f), 1e-4f);   // y(u) = x(u): gives t back
            Assert.AreEqual(0.5f, Ui.Bezier(0.5f, 0.42f, 0.0f, 0.58f, 1.0f), 1e-4f);  // ease-in-out, symmetric
            Assert.AreEqual(0.0f, Ui.Seg(0.0f, 0.0f, 1.0f), 1e-6f);
            Assert.AreEqual(1.0f, Ui.Seg(5.0f, 0.0f, 1.0f), 1e-6f);  // clamped
        }

        [Test]
        public void DemoConfig_CpusOnTheShippedFighters()
        {
            MatchConfig c = GameMain.DemoConfig(new[] { 0, 7 }, 6);
            Assert.AreEqual(1, c.stage);  // 6 % 5 stages
            Assert.IsTrue(c.slots[0].active && c.slots[0].cpu && c.slots[0].character == 0 && c.slots[0].level == 9);
            Assert.IsTrue(c.slots[1].active && c.slots[1].cpu && c.slots[1].character == 2 && c.slots[1].level == 8);
            Assert.IsFalse(c.slots[2].active || c.slots[3].active);
            Assert.AreEqual(12345u, c.seed);
            Assert.AreEqual(1, GameMain.DemoConfig(new[] { 0, 1 }, -1).stage);  // the old demo's default stage
        }

        // a plain launch: P1 plays against a CPU of the settings' default level
        [Test]
        public void DemoConfig_HumansPlayTheFirstSlots()
        {
            MatchConfig c = GameMain.DemoConfig(new[] { 0, 1 }, -1, 1);
            Assert.IsFalse(c.slots[0].cpu);
            Assert.IsTrue(c.slots[1].cpu && c.slots[1].level == 5);
        }

        // controls.cpp deadzone: nothing inside the inner ring, full tilt from the outer one, a ramp between
        [Test]
        public void Deadzone_RampsFromInnerToOuter()
        {
            Assert.AreEqual(0.0f, Controls.Deadzone(0.2f, 0.0f, 0.22f).x);
            Assert.AreEqual(1.0f, Controls.Deadzone(0.0f, -0.95f, 0.22f).Len(), 1e-5f);
            Assert.AreEqual((0.6f - 0.22f) / (0.92f - 0.22f), Controls.Deadzone(0.6f, 0.0f, 0.22f).x, 1e-5f);
        }

        // match_screen.cpp trackCallouts: « +N % » sums the hits that come within 45 frames, then starts over
        [Test]
        public void TrackPops_SumsACombo()
        {
            Match m = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1)).Match;
            float[] seen = new float[2], value = new float[2];
            int[] age = { 1000, 1000 };
            m.fighters[1].percent = 10.0f;
            MatchScreen.TrackPops(m, seen, value, age);
            Assert.AreEqual(10.0f, value[1], 1e-4f);
            Assert.AreEqual(0, age[1]);
            for (int k = 0; k < 20; ++k) MatchScreen.TrackPops(m, seen, value, age);
            m.fighters[1].percent = 14.0f;
            MatchScreen.TrackPops(m, seen, value, age);
            Assert.AreEqual(14.0f, value[1], 1e-4f);  // within the combo: summed
            for (int k = 0; k < 50; ++k) MatchScreen.TrackPops(m, seen, value, age);
            m.fighters[1].percent = 20.0f;
            MatchScreen.TrackPops(m, seen, value, age);
            Assert.AreEqual(6.0f, value[1], 1e-4f);  // after it: a new count
            Assert.AreEqual(0.0f, value[0]);  // the other fighter took nothing
            Assert.AreEqual(1000, age[0]);  // capped
        }

        [Test]
        public void Camera_SnapFramesBothFighters()
        {
            var ms = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1));
            Match m = ms.Match;
            var blast = m.Stage().blast;  // the clamps to the blast zone must not bite here
            Assert.IsTrue(blast.Left() + 250.0f < -100.0f && blast.Right() - 250.0f > 100.0f);
            Assert.IsTrue(blast.Top() + 250.0f < -50.0f && blast.Bottom() - 150.0f > -50.0f);
            Fighter a = m.fighters[0], b = m.fighters[1];
            a.pos = new Vec2(-100.0f, -50.0f + a.def.height * 0.5f);  // centres (-100, -50) and (100, -50)
            b.pos = new Vec2(100.0f, -50.0f + b.def.height * 0.5f);
            ms.UpdateCamera(true);
            Rl.Camera2D cam = ms.Camera();
            // box x -260..260, y -260..80: zoom min(1280/520, 600/340) capped at 1.35; target y = -90 + 50/1.35
            Assert.AreEqual(1.35f, cam.zoom, 1e-5f);
            Assert.AreEqual(0.0f, cam.target.x, 1e-4f);
            Assert.AreEqual(-52.963f, cam.target.y, 1e-3f);
            Assert.AreEqual(640.0f, cam.offset.x, 1e-4f);  // no shake before GO
            Assert.AreEqual(360.0f, cam.offset.y, 1e-4f);
        }

        [Test]
        public void Update_StepsTheMatchOncePerCall()
        {
            var ms = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1));
            ms.Update();
            ms.Update();
            Assert.AreEqual(2, ms.Match.frame);
        }

        // render_fighter.cpp animFor: the clip clock stops in hit-stop and starts over after a gap of 20 frames
        [Test]
        public void AnimClock_HoldsInHitStop()
        {
            var ms = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1));
            Match m = ms.Match;
            Fighter f = m.fighters[0];
            Assert.AreEqual(0.0f, Render.AnimFor(f, m).clock);
            m.frame++;
            Assert.AreEqual(1.0f / 60.0f, Render.AnimFor(f, m).clock, 1e-6f);
            f.hitlag = 5;
            m.frame++;
            Assert.AreEqual(1.0f / 60.0f, Render.AnimFor(f, m).clock, 1e-6f);
            f.hitlag = 0;
            m.frame += 25;
            Assert.AreEqual(0.0f, Render.AnimFor(f, m).clock);
        }
    }
}
