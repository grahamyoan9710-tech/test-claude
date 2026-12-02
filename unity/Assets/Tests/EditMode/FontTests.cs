using ClashHorizon.Game;
using NUnit.Framework;
using UnityEngine;

namespace ClashHorizon.Tests
{
    public class FontTests
    {
        // A Unity font size is its em in pixels, as Rl.GameFont assumes: Archivo Expanded's H is 688/1000 em tall, 989/1000 em wide.
        [Test]
        public void FontSizeIsTheEm()
        {
            var f = new Rl.GameFont("ArchivoExpanded-ExtraBold", 1000, 878, -210);
            Assert.NotNull(f.font, "fonts not synced");
            const int u = 100;
            f.font.RequestCharactersInTexture("H", u);
            Assert.IsTrue(f.font.GetCharacterInfo('H', out CharacterInfo ci, u));
            Assert.AreEqual(68.8f, ci.maxY, 1.5f);
            Assert.AreEqual(98.9f, ci.advance, 1.5f);
        }
    }
}
