using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;
using UnityEngine;

namespace ClashHorizon.Tests
{
    public class PauseTests
    {
        [Test]
        public void PercentColorRunsFromCreamToDeepRed()
        {
            Assert.AreEqual(new Color32(255, 243, 230, 255), Common.PercentColor(0));
            Assert.AreEqual(new Color32(255, 200, 112, 255), Common.PercentColor(60));
            Assert.AreEqual(new Color32(150, 20, 28, 255), Common.PercentColor(250));
        }

        [Test]
        public void HeldButtonStaysReleasedUntilLetGo()
        {
            var held = new InputState { attack = true };
            var now = new InputState { attack = true };
            MatchScreen.MaskHeld(ref now, ref held);
            Assert.IsFalse(now.attack);
            now = new InputState();
            MatchScreen.MaskHeld(ref now, ref held);
            Assert.IsFalse(held.attack);
            now = new InputState { attack = true };
            MatchScreen.MaskHeld(ref now, ref held);
            Assert.IsTrue(now.attack);
        }
    }
}
