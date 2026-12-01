using System.Linq;
using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;

namespace ClashHorizon.Tests
{
    public class FighterArtTests
    {
        static CharacterDef Def(string id) => Roster.All().First(c => c.id == id);

        [Test]
        public void Clips_LoadFromSheetsTxt()
        {
            var h01 = Def("h01");
            Assert.IsTrue(FighterArt.HasClips(h01.hero));
            Assert.AreEqual(8, FighterArt.SheetFrames(h01, FighterArt.kSheetMove0 + MoveId.Jab));
            // the last airborne frame, found in the pixels (Python/PIL gives the same)
            Assert.AreEqual(6, FighterArt.SheetLastAir(h01, FighterArt.kSheetMove0 + MoveId.USpecial));
            Assert.AreEqual(5, FighterArt.SheetLastAir(Def("p02"), FighterArt.kSheetWeapon1 + MoveId.USpecial));
        }

        [Test]
        public void ClipFrame_HoldsTheImpactWhileTheHitboxIsOut()
        {
            var S = new FighterArt.Sheet { frames = 10, nImpacts = 1 };
            S.impacts[0] = 4;
            var p = new Pose { sheetHits = 1 };
            p.sheetHitA[0] = 0.3f;
            p.sheetHitB[0] = 0.5f;
            int At(float t) { p.sheetT = t; return FighterArt.ClipFrame(S, p); }
            Assert.AreEqual(new[] { 0, 2, 4, 7, 9 }, new[] { At(0f), At(0.2f), At(0.4f), At(0.75f), At(1f) });
        }
    }
}
