using ClashHorizon.Game;
using NUnit.Framework;

namespace ClashHorizon.Tests
{
    public class FxArtTests
    {
        // Read like the old sscanf: the optional fields default, too few fields or no frames drop the line.
        [Test]
        public void ParsesFxLinesLikeTheOldLoader()
        {
            var I = FxArt.Parse("fx pfx_h01_crescent 12 330 360 240.0 180.0 30 1 50 0 1", out string key);
            Assert.AreEqual("pfx_h01_crescent", key);
            Assert.AreEqual(12, I.frames);
            Assert.AreEqual(330.0f, I.fw);
            Assert.AreEqual(180.0f, I.ay);
            Assert.AreEqual(30.0f, I.fps);
            Assert.IsTrue(I.loop);
            Assert.AreEqual(50.0f, I.hit);
            Assert.IsFalse(I.pixel);
            Assert.IsTrue(I.own);

            var S = FxArt.Parse("fx short 8 10 20 5 6", out _);
            Assert.AreEqual(15.0f, S.fps);
            Assert.IsFalse(S.loop);
            Assert.IsNull(FxArt.Parse("fx few 8 10 20 5", out _));
            Assert.IsNull(FxArt.Parse("fx none 0 10 20 5 6", out _));

            var C = FxArt.InfoOf("pfx_h01_crescent");  // the real line, its sheet loaded
            Assert.IsNotNull(C);
            Assert.AreEqual(12, C.frames);
            Assert.AreEqual(50.0f, C.hit);
            Assert.IsTrue(C.own);
        }

        // The halo's blur: a flat picture stays flat (the window shrinks at the edges), a dot spreads evenly both ways.
        [Test]
        public void BlurKeepsFlatAndSpreadsEvenly()
        {
            var flat = new float[16 * 12];
            for (int i = 0; i < flat.Length; ++i) flat[i] = 100.0f;
            FxArt.Blur(flat, 16, 12);
            foreach (float v in flat) Assert.AreEqual(100.0f, v);

            var dot = new float[21 * 21];
            dot[10 * 21 + 10] = 255.0f * 81.0f;
            FxArt.Blur(dot, 21, 21);
            Assert.Greater(dot[10 * 21 + 10], dot[10 * 21 + 14]);
            Assert.AreEqual(dot[10 * 21 + 6], dot[10 * 21 + 14], 1.0f);  // (running float sums: a unit either way)
            Assert.AreEqual(dot[6 * 21 + 10], dot[14 * 21 + 10], 1.0f);
        }
    }
}
