using System;
using UnityEngine;

namespace ClashHorizon.Game
{
    // render_vfx.cpp. shortcut: only ring and hash01 so far; the rest come with the effects (P3 step G).
    public static class Vfx
    {
        public static int SegsFor(float r) => Math.Clamp((int)(r * 0.45f), 10, 44);

        // A stable pseudo-random 0..1 per index.
        public static float Hash01(uint i)
        {
            unchecked
            {
                uint x = i * 2654435761u;
                x ^= x >> 13;
                x *= 0x5bd1e995u;
                x ^= x >> 15;
                return (x & 0xFFFF) / 65535.0f;
            }
        }

        // A ring from r0 to r1, its colour fading from inner to outer.
        public static void Ring(Vector2 c, float r0, float r1, Color32 inner, Color32 outer, int seg = 0)
        {
            if (r1 <= 0.5f) return;
            if (seg <= 0) seg = SegsFor(MathF.Max(r0, r1));
            r0 = MathF.Max(0.0f, r0);
            for (int i = 0; i < seg; ++i)
            {
                float a0 = 2.0f * MathF.PI * i / seg, a1 = 2.0f * MathF.PI * (i + 1) / seg;
                Vector2 d0 = new Vector2(MathF.Cos(a0), MathF.Sin(a0)), d1 = new Vector2(MathF.Cos(a1), MathF.Sin(a1));
                Rl.Quad4(c + d0 * r0, c + d0 * r1, c + d1 * r1, c + d1 * r0, inner, outer, outer, inner);
            }
        }
    }
}
