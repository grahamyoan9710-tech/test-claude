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
            Assert.IsTrue(StageArt.Place(solid, StageTheme.Kurenai, out var s));
            Assert.AreEqual("arena_kurenai_solid", s.name);
            Assert.AreEqual(54.0f, s.top);
            Assert.AreEqual(1000.0f / (1054.0f - 250.0f), s.k, 1e-5f);
            Assert.AreEqual(-500.0f - 125.0f * s.k, s.l, 1e-3f);

            var thin = new Platform { rect = new Rect { x = -100, y = -200, w = 200, h = 10 } };
            Assert.IsTrue(StageArt.Place(thin, StageTheme.Kurenai, out var t));
            Assert.AreEqual("arena_kurenai_thin", t.name);
            Assert.AreEqual(220.0f / 158.0f, t.k, 1e-5f);
            Assert.AreEqual(-110.0f, t.l);

            var small = new Platform { rect = new Rect { x = 0, y = 0, w = 200, h = 40 }, solid = true };
            Assert.IsTrue(StageArt.Place(small, StageTheme.Clouds, out var c));
            Assert.IsTrue(c.small);
            Assert.AreEqual(10.0f, c.top);

            Assert.IsTrue(StageArt.Place(thin, StageTheme.Lunar, out var lt));  // the moon arena's high ledges
            Assert.AreEqual("arena_lunaire_thin", lt.name);
            var cliff = new Platform { rect = new Rect { x = 805, y = -260, w = 255, h = 440 }, solid = true };
            Assert.IsTrue(StageArt.Place(cliff, StageTheme.Lunar, out var lc));  // its side cliffs
            Assert.IsTrue(lc.small);
        }

        // The layered arenas (tools/maps2d) find their layers, and every layer has the sky's size or they would not line up.
        [Test]
        public void LayeredArenas_HaveTheirLayers()
        {
            Assert.IsTrue(ArenaLayers.Has(StageTheme.Kurenai));
            Assert.IsTrue(ArenaLayers.Has(StageTheme.Lunar));
            Assert.IsFalse(ArenaLayers.Has(StageTheme.Frost));
            foreach (var key in new[] { "kurenai", "lunaire" })
            {
                var sky = StageArt.Picture("arena_" + key + "_sky");
                foreach (var part in key == "kurenai" ? new[] { "far", "near" } : new[] { "mid", "nearl", "nearr" })
                {
                    var p = StageArt.Picture("arena_" + key + "_" + part);
                    Assert.IsNotNull(p, part);
                    Assert.AreEqual(sky.width, p.width, part);
                    Assert.AreEqual(sky.height, p.height, part);
                }
            }
        }
    }
}
