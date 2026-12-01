using ClashHorizon.Core;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // render_world.cpp
    public static partial class Render
    {
        // The sky drifts against the camera at 3 %, by 40 px at most.
        public static void DrawBackground(StageDef stage, Vec2 cam)
        {
            float dx = Clampf(cam.x, -1200.0f, 1200.0f), dy = Clampf((float)(cam.y + 150.0f), -500.0f, 500.0f);
            float skyX = (float)(-40.0f + Clampf((float)(-dx * 0.03f), -40.0f, 40.0f));
            float skyY = (float)(-40.0f + Clampf((float)(-dy * 0.03f), -40.0f, 40.0f));
            StageArt.DrawBackground(stage.theme, skyX, skyY);
        }

        public static void DrawPlatforms(Match m)
        {
            foreach (var p in m.platforms) StageArt.DrawPlatform(p, m.Stage().theme);
        }
    }
}
