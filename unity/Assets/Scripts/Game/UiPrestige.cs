using System;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // ui_prestige.cpp. shortcut: only bezier, seg and slam so far; the rest of the UI comes with the menus (P4).
    public static class Ui
    {
        static float At(float u, float a, float b)  // 3a·u(1-u)² + 3b·u²(1-u) + u³, rounded at each step as in C++
        {
            float w = (float)(1.0f - u);
            float t1 = (float)((float)((float)((float)(3.0f * a) * u) * w) * w);
            float t2 = (float)((float)((float)((float)(3.0f * b) * u) * u) * w);
            return (float)((float)(t1 + t2) + (float)((float)(u * u) * u));
        }

        // A CSS-style cubic bezier easing: solves x(u) = t, returns y(u).
        public static float Bezier(float t, float x1, float y1, float x2, float y2)
        {
            t = Clampf(t, 0.0f, 1.0f);
            float u = t;
            for (int i = 0; i < 8; ++i)  // Newton on x(u) = t
            {
                float x = (float)(At(u, x1, x2) - t), w = (float)(1.0f - u);
                float d1 = (float)((float)((float)(3.0f * x1) * w) * w);
                float d2 = (float)((float)((float)(6.0f * (float)(x2 - x1)) * u) * w);
                float d3 = (float)((float)((float)(3.0f * (float)(1.0f - x2)) * u) * u);
                float dx = (float)((float)(d1 + d2) + d3);
                if (MathF.Abs(x) < 1e-5f || MathF.Abs(dx) < 1e-6f) break;
                u = Clampf((float)(u - (float)(x / dx)), 0.0f, 1.0f);
            }
            return At(u, y1, y2);
        }

        // The easing over the stretch a..b of t.
        public static float Seg(float t, float a, float b, float x1 = 0.2f, float y1 = 0.9f, float x2 = 0.1f, float y2 = 1.0f) =>
            Bezier((float)((float)(t - a) / Maxf(1e-6f, (float)(b - a))), x1, y1, x2, y2);

        static readonly float[] kt = { 0.0f, 0.15f, 0.30f, 0.50f, 0.70f, 1.0f };
        static readonly Vector2[] kv = { new Vector2(-10, 5), new Vector2(9, -6), new Vector2(-6, 4), new Vector2(4, -2), new Vector2(-2, 1),
                                         new Vector2(0, 0) };

        // A heavy impact's damped jolt, s seconds after it (0.45 s long).
        public static Vector2 Slam(float s)
        {
            if (s < 0.0f || s >= 0.45f) return Vector2.zero;
            float u = (float)(s / 0.45f);
            int k = 0;
            while (k < 4 && u >= kt[k + 1]) ++k;
            float v = (float)((float)(u - kt[k]) / (float)(kt[k + 1] - kt[k]));
            return new Vector2((float)(kv[k].x + (float)((float)(kv[k + 1].x - kv[k].x) * v)),
                               (float)(kv[k].y + (float)((float)(kv[k + 1].y - kv[k].y) * v)));
        }
    }
}
