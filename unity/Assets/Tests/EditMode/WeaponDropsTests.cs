using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;

namespace ClashHorizon.Tests
{
    public class WeaponDropsTests
    {
        // The sky opens a fixed time before the match lands the weapon: the guess must follow Match.UpdateItems' fall exactly.
        [Test]
        public void TheLandingIsForeseenToTheFrame([Values(0, 1, 2, 3, 4)] int stage)
        {
            var cfg = Sim.Duel(0, 1, 1, false, false);
            cfg.stage = stage;
            cfg.weapons = false;
            var m = new Match(cfg);
            while (!m.Started()) m.Step(new InputState[4]);
            m.SpawnWeapon(0, 0, new Vec2(0.0f, m.platforms[0].rect.Top() - 620.0f));
            var it = m.items[0];
            for (int i = 0; i < 200 && !it.grounded; ++i)
            {
                int left = WeaponDrops.FramesToLand(m, it, out float floor);
                m.Step(new InputState[4]);
                if (left < 40) Assert.AreEqual(left == 0, it.grounded, $"{left} frames before");  // higher up, a moving platform may still slide under it
                if (it.grounded) Assert.AreEqual(floor, it.pos.y, 6.0f);
            }
            Assert.IsTrue(it.grounded);
        }
    }
}
