using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // render_hud.cpp. shortcut: only goShake so far; the HUD comes with P3 step E.
    public static partial class Render
    {
        // "GO!" slams the camera as the fight starts.
        public static Vector2 GoShake(Match m) => m.countdown > 0 ? Vector2.zero : Ui.Slam((float)((m.frame - 200) / 60.0f));
    }
}
