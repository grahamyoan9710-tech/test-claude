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

        [Test]
        public void Jabs_AChainedOneSkipsTheGuardFrame_HakuenOnly()
        {
            var S = new FighterArt.Sheet { frames = 12, nImpacts = 1 };
            S.impacts[0] = 4;
            int First(int who, int move, bool chained)
            {
                Match m = new MatchScreen(GameMain.DemoConfig(new[] { who, 1 - who }, 1)).Match;
                Fighter f = m.fighters[0];
                f.weapon = 0; f.grounded = true; f.form = -1; f.stringRest = 0;
                f.state = chained ? FState.Attack : FState.Idle;
                f.move = chained ? move - 1 : -1;
                m.StartMove(f, move);
                Assert.AreEqual(move, f.move);
                Pose p = Pose.ComputePose(f, m, 0.0f);
                return FighterArt.ClipFrame(S, p);
            }
            Assert.AreEqual(new[] { 0, 1, 1, 0 }, new[] { First(0, MoveId.Jab, false), First(0, MoveId.Jab2, true), First(0, MoveId.Jab3, true), First(0, MoveId.Jab3, false) });
            Assert.AreEqual(new[] { 0, 0, 0 }, new[] { First(1, MoveId.Jab, false), First(1, MoveId.Jab2, true), First(1, MoveId.Jab3, true) });
        }

        [Test]
        public void TintOf_AnAwakenedFormShowsUnderAWeakFlash()
        {
            var white = new UnityEngine.Color32(255, 255, 255, 255);
            var p = new Pose { form = Form.Awakened, formColor = new UnityEngine.Color32(100, 0, 0, 255) };
            Assert.IsTrue(FighterArt.TintOf(p, white, 0.0f, out var tc, out float amount));
            Assert.AreEqual((p.formColor, 0.08f), (tc, amount));
            Assert.IsTrue(FighterArt.TintOf(p, white, 0.45f, out tc, out amount));  // a real hit flash wins
            Assert.AreEqual((white, 0.45f), (tc, amount));
            p.form = Form.None;
            Assert.IsFalse(FighterArt.TintOf(p, white, 0.0f, out _, out _));
        }

        [Test]
        public void Sheathe_TheDrawnFrameFadesOut()
        {
            Match m = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1)).Match;
            Fighter f = m.fighters[0];
            f.state = FState.Attack; f.move = MoveId.Extra1;
            float At(int frame) { f.moveFrame = frame; return Pose.ComputePose(f, m, 0.0f).sheetFade; }
            Assert.AreEqual(new[] { 1.0f, 0.5f, 0.0f }, new[] { At(0), At(4), At(8) });
        }
    }
}
