using ClashHorizon.Game;
using NUnit.Framework;
using UnityEngine;

namespace ClashHorizon.Tests
{
    public class AudioTests
    {
        static readonly string[] kLines = { "blueteam", "choose", "game", "go", "one", "random", "redteam", "stage", "superclash",
                                            "teambattle", "three", "title", "training", "two", "winner" };

        [Test]
        public void EverySoundAndLineLoads()
        {
            Assert.AreEqual((int)Sfx.Count, Audio.kSfxNames.Length);
            foreach (var n in Audio.kSfxNames) Assert.IsNotNull(Resources.Load<AudioClip>("Audio/sfx_" + n), n);
            foreach (var k in kLines) Assert.IsNotNull(Resources.Load<AudioClip>("Audio/voice_" + k), k);
        }

        [Test]
        public void MusicIsSilentOffAndPlaysInBattle()
        {
            var off = new float[44100];
            Audio.SetMusic(0);
            Audio.OnMusic(off);
            for (int i = off.Length - 1000; i < off.Length; ++i) Assert.AreEqual(0.0f, off[i]);
            var on = new float[22050];
            Audio.SetMusic(2);
            Audio.OnMusic(on);
            float peak = 0.0f;
            foreach (var s in on)
            {
                Assert.That(s, Is.InRange(-1.0f, 1.0f));
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }
            Assert.Greater(peak, 0.05f);
            Audio.SetMusic(0);
        }
    }
}
