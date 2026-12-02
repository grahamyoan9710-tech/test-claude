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
    }
}
