using ClashHorizon.Game;
using NUnit.Framework;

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
        public void Menu_SetsUpTheFightThenGoes()
        {
            var fighters = new[] { 0, 1 };
            var menu = new MenuScreen(fighters, -1, 0, 2);
            Assert.AreEqual(MenuScreen.Result.Stay, menu.Update(new Controls.MenuNav { up = true }));  // COMBAT -> ARÈNE
            menu.Update(new Controls.MenuNav { right = true });
            menu.Update(new Controls.MenuNav { up = true, left = true });  // MODE: 1 -> 2 players
            menu.Update(new Controls.MenuNav { up = true });
            menu.Update(new Controls.MenuNav { up = true, right = true });  // JOUEUR 1: 0 -> 1
            Assert.AreEqual(MenuScreen.Result.Fight, menu.Update(new Controls.MenuNav { start = true }));
            Assert.AreEqual(new[] { 1, 1 }, fighters);
            Assert.AreEqual((2, 2), (menu.stage, menu.humans));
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
