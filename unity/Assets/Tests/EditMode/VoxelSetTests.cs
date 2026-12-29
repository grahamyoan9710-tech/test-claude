using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;
using UnityEngine;

namespace ClashHorizon.Tests
{
    public class VoxelSetTests
    {
        // The 3D set must land where the 2D fight camera puts the world on the fight plane: the floors under the
        // fighters' feet, the walls where they bounce.
        [Test]
        public void Projection_MatchesFightCameraOnThePlane()
        {
            var cam = new Rl.Camera2D { offset = new Vector2(655, 352), target = new Vector2(-120, -150), zoom = 0.83f };
            foreach (var w in new[] { new Vector2(0, 0), new Vector2(-520, 0), new Vector2(700, -260), new Vector2(170, -170) })
            {
                Vector2 want = Rl.GetWorldToScreen2D(w, cam);
                Vector2 got = VoxelSet.FramePoint(new Vector3(w.x / 100.0f, 0, -w.y / 100.0f), cam, 19.35f, 2.38f);
                Assert.AreEqual(want.x, got.x, 0.01f, $"x of {w}");
                Assert.AreEqual(want.y, got.y, 0.01f, $"y of {w}");
            }
            // Behind the plane, things shrink towards the eye's height: a floor's back edge shows above its walk line.
            Vector2 back = VoxelSet.FramePoint(new Vector3(0, 1.5f, 0), cam, 19.35f, 2.38f);
            Assert.Less(back.y, Rl.GetWorldToScreen2D(Vector2.zero, cam).y);
        }

        [Test]
        public void Lunaire_IsA3DSet()
        {
            Assert.Greater(VoxelSet.VertexCount(StageTheme.Lunar), 100000);
            var plateau = new Platform { rect = new ClashHorizon.Core.Rect(-520, 0, 1040, 70), solid = true };
            Assert.IsFalse(StageArt.Place(plateau, StageTheme.Lunar, out _), "no picture over the 3D set");
        }
    }
}
