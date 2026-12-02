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
    }
}
