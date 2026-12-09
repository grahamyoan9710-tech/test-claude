using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace ClashHorizon.Tests
{
    public class ResultsTests
    {
        [Test]
        public void ResultsRowsFollowTheRankingAfterAFullFight()
        {
            var ms = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1));
            for (int k = 0; k < 216000 && ms.Update(false) != MatchScreen.Result.Finished; ++k) { }
            var rank = ms.Match.Ranking();
            var res = new ResultsScreen(ms);
            Assert.AreEqual(rank.Count, res.rows.Count);
            for (int i = 0; i < rank.Count; ++i) Assert.AreEqual(rank[i], res.rows[i].id);
            Assert.Greater(ms.FightFrames, 0);
            Assert.GreaterOrEqual(res.rows[0].bestHit, 0.0f);
            Assert.AreEqual(-1, res.Update(new Controls.MenuNav { confirm = true }));  // input waits 40 frames
        }

        [Test]
        public void Selects_PickBothFightersThenTheArena()
        {
            var fighters = new[] { 0, 1 };
            var css = new CharSelectScreen(fighters, 1, false, 2);
            css.Update(new Controls.MenuNav { right = true });  // J1: 0 -> 1
            Assert.AreEqual(CharSelectScreen.Result.Stay, css.Update(new Controls.MenuNav { confirm = true }));  // the CPU's turn
            css.Update(new Controls.MenuNav { left = true });  // CPU: 1 -> 0
            css.Update(new Controls.MenuNav { back = true });  // J1 again
            Assert.AreEqual(0, css.picking);
            css.Update(new Controls.MenuNav { confirm = true });
            css.Update(new Controls.MenuNav { confirm = true });
            Assert.AreEqual(CharSelectScreen.Result.Next, css.Update(new Controls.MenuNav { confirm = true }));
            Assert.AreEqual(new[] { 1, 0 }, fighters);
            Assert.AreEqual(CharSelectScreen.Result.Back, new CharSelectScreen(fighters, 1, false, 2).Update(new Controls.MenuNav { back = true }));
            var flip = new CharSelectScreen(fighters, 1, false, 2);
            flip.Update(new Controls.MenuNav { down = true });  // the CPU becomes J2
            Assert.AreEqual(2, flip.Humans);

            var pick = new StageSelectScreen(Stage.List().Count - 1, false);
            pick.Update(new Controls.MenuNav { right = true });  // the last arena -> "?"
            Assert.IsTrue(pick.random);
            pick.Update(new Controls.MenuNav { right = true });  // wraps to the first
            Assert.AreEqual((false, 0), (pick.random, pick.stage));
            Assert.AreEqual(StageSelectScreen.Result.Go, pick.Update(new Controls.MenuNav { confirm = true }));
            Assert.AreEqual(0, pick.Chosen());
            foreach (var d in Roster.All()) Assert.That(CharSelectScreen.StatBars(d), Has.Length.EqualTo(5).And.All.InRange(1, 10));
        }

        [Test]
        public void Versus_SkipsOnlyAfter24FramesElseEndsOnItsOwn()
        {
            var m = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1)).Match;
            var vs = new VersusScreen(m);
            Assert.IsFalse(vs.Update(new Controls.MenuNav { confirm = true }));  // frame 1: too soon
            for (int f = 2; f < 25; ++f) Assert.IsFalse(vs.Update(default));
            Assert.IsTrue(vs.Update(new Controls.MenuNav { confirm = true }));  // frame 25
            var idle = new VersusScreen(m);
            for (int f = 1; f < VersusScreen.kFrames; ++f) Assert.IsFalse(idle.Update(default));
            Assert.IsTrue(idle.Update(default));
        }

        [Test]
        public void Settings_RoundTripAndClampBadLines()
        {
            var s = new Settings { masterVolume = 33, vsync = false, screenShake = 1, stocks = 5, items = false, cpuLevel = 9, tapJump = false, padStyle = 3,
                                  highQuality = false, upscale = 2, antiAlias = 2, sharpness = 80 };
            s.keys[1][3] = Key.B;
            s.pad[4, 1] = Controls.PadButton.Y;
            var back = Settings.FromText(s.ToText());
            Assert.AreEqual(s.ToText(), back.ToText());
            Assert.AreEqual(Key.B, back.keys[1][3]);
            Assert.AreEqual(Controls.PadButton.Y, back.pad[4, 1]);
            var bad = Settings.FromText("stocks=9\r\nmusic_volume=-4\nnope\nkb2.jump=99999\ncpu_level=x\nshow_fps = 1\npad.jump=40\n");
            Assert.AreEqual(Key.Comma, bad.keys[1][4]);  // no such key: the default
            Assert.AreEqual(Controls.PadButton.Back, bad.pad[4, 0]);  // clamped
            Assert.AreEqual(5, bad.stocks);
            Assert.AreEqual(0, bad.musicVolume);
            Assert.AreEqual(5, bad.cpuLevel);  // unreadable: the default
            Assert.IsTrue(bad.showFps);
        }

        [Test]
        public void Loading_CyclesTipsLoadsAllThenHolds()
        {
            var l = new LoadingScreen(2, 6);
            Assert.Greater(l.Count, 3);
            Assert.IsFalse(l.Update(true));
            Assert.AreEqual(0, l.tip);
            int f = 1;
            while (!l.Update(false)) Assert.Less(++f, 5000);
            Assert.AreEqual(l.Count, l.next);
            Assert.GreaterOrEqual(f, 30);  // « PRÊT » holds before the title
        }

        [Test]
        public void Gallery_WrapsBothWaysAndGoesBack()
        {
            var g = new GalleryScreen(2);
            Assert.IsFalse(g.Update(new Controls.MenuNav { up = true }));
            Assert.AreEqual(1, g.sel);
            g.Update(new Controls.MenuNav { down = true });
            Assert.AreEqual(0, g.sel);
            Assert.IsTrue(g.Update(new Controls.MenuNav { back = true }));
        }

        [Test]
        public void MainMenu_WalksToTrainingAndSkipsWhatIsNotReady()
        {
            Assert.AreEqual(TitleScreen.Result.Menu, new TitleScreen().Update(new Controls.MenuNav { confirm = true }));
            var main = new MainMenuScreen();
            main.Update(new Controls.MenuNav { down = true });
            main.Update(new Controls.MenuNav { down = true });
            Assert.AreEqual(MainMenuScreen.kTraining, main.Update(new Controls.MenuNav { confirm = true }));
            main.Update(new Controls.MenuNav { down = true });  // EN LIGNE says « not yet »
            Assert.AreEqual(-1, main.Update(new Controls.MenuNav { confirm = true }));
            main.Update(new Controls.MenuNav { back = true });
            Assert.AreEqual(MainMenuScreen.kQuit, main.sel);
        }
    }
}
