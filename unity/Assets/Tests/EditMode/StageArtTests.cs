using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;

namespace ClashHorizon.Tests
{
    public class StageArtTests
    {
        // Also checks the import: a scaled NPOT picture (1024 x 256) would change k.
        [Test]
        public void Place_FitsPicturesToPlatforms()
        {
            var solid = new Platform { rect = new Rect { x = -500, y = 0, w = 1000, h = 40 }, solid = true };
            Assert.IsTrue(StageArt.Place(solid, StageTheme.Frost, out var s));
            Assert.AreEqual("arena_givre_solid", s.name);
            Assert.AreEqual(18.0f, s.top);
            Assert.AreEqual(1000.0f / (728.0f - 144.0f), s.k, 1e-5f);
            Assert.AreEqual(-500.0f - 72.0f * s.k, s.l, 1e-3f);

            var thin = new Platform { rect = new Rect { x = -100, y = -200, w = 200, h = 10 } };
            Assert.IsTrue(StageArt.Place(thin, StageTheme.Frost, out var t));
            Assert.AreEqual("arena_givre_thin", t.name);
            Assert.AreEqual(220.0f / 176.0f, t.k, 1e-5f);
            Assert.AreEqual(-110.0f, t.l);

            var small = new Platform { rect = new Rect { x = 0, y = 0, w = 200, h = 40 }, solid = true };
            Assert.IsTrue(StageArt.Place(small, StageTheme.Clouds, out var c));
            Assert.IsTrue(c.small);
            Assert.AreEqual(10.0f, c.top);

            Assert.IsFalse(StageArt.Place(thin, StageTheme.Lunar, out _));  // a set's platforms are no pictures
            Assert.IsFalse(StageArt.Place(thin, StageTheme.Kurenai, out _));
        }
    }
}
