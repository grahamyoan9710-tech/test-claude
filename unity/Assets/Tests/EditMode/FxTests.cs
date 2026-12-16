using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;

namespace ClashHorizon.Tests
{
    public class FxTests
    {
        // fx.cpp: blows in a row on a stunned fighter show the counter from the third one.
        [Test]
        public void ComboCounterShowsFromTheThirdHit()
        {
            var m = new Match(Sim.Duel(0, 0, 1, false, false));
            var fx = new Fx();
            for (int i = 0; i < 3; ++i)
            {
                m.fighters[1].state = FState.Hitstun;
                m.events.Clear();
                m.events.Add(new GameEvent { type = EvType.Hit, pos = m.fighters[1].Center(), dir = new Vec2(1, 0), strength = 50, a = 0, b = 1 });
                fx.OnEvents(m);
                fx.Update(m);
                Assert.AreEqual(i >= 2, fx.ComboShown(1));
                Assert.AreEqual(1, fx.hudHit[1]);  // the hit card flashes from this frame
                ++m.frame;
            }
        }
    }
}
