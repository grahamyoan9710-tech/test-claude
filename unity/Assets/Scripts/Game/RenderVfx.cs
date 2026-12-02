using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // render_vfx.cpp, as the old game draws it with its effects switch (kVfx) off: no afterimages, smears or sprite beams.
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

    public static partial class Render
    {
        // render_vfx.cpp drawBeams: with the effects off, a plain white band along the beam's hitbox, growing over 3 frames.
        public static void DrawBeams(Match m)
        {
            foreach (var f in m.fighters)
            {
                MoveDef mv = f.CurrentMove();
                if (mv == null || mv.beam.start < 0 || f.moveFrame < mv.beam.start || f.moveFrame >= mv.beam.end) continue;
                BeamDef b = mv.beam;
                float ang = Deg2rad(b.angle);
                var dir = new Vec2((float)(MathF.Cos(ang) * f.facing), -MathF.Sin(ang));
                Vec2 a = f.Center() + new Vec2((float)(b.from.x * f.facing), b.from.y);
                float len = (float)(b.length * MathF.Min(1.0f, (f.moveFrame - b.start + 1) / 3.0f));
                Vec2 e = a + dir * len;
                Rl.DrawLineEx(new Vector2(a.x, a.y), new Vector2(e.x, e.y), b.width, Rl.WithAlpha(Rl.WHITE, 0.45f));
            }
        }
    }
}
