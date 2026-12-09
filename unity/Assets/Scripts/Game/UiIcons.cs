using System;
using UnityEngine;

namespace ClashHorizon.Game
{
    // ui.hpp Icon: the results screen's, the main menu's, the settings' and the select screen's
    public enum Icon { Fighters, Arenas, Rematch, Home, Options, Quit, Dice, Close, ChevronL, ChevronR, Sliders, Person }

    // ui.cpp icon: line icons drawn on a 24-unit grid
    public static partial class Ui
    {
        const float kBreak = 1e9f;  // between two strokes of a path
        static readonly float[] kFightersPath = { 3, 19.5f, 4, 16, 9, 14, 14, 16, 15, 19.5f, kBreak, 0, 15.5f, 5.5f, 18, 7, 18, 10.5f,
                                                  15.5f, 12, kBreak, 0, 17, 14.2f, 20, 16, 21, 19.5f };
        static readonly float[] kArenasPath = { 6, 8, 18, 8, kBreak, 0, 4, 13.5f, 20, 13.5f, kBreak, 0, 3, 19, 21, 19 };
        static readonly float[] kRematchHook = { 17.3f, 3.5f, 17.3f, 6.7f, 14, 6.7f };
        static readonly float[] kHomePath = { 4, 11, 12, 4, 20, 11, kBreak, 0, 6.5f, 9.5f, 6.5f, 20, 17.5f, 20, 17.5f, 9.5f, kBreak, 0,
                                              10, 20, 10, 14, 14, 14, 14, 20 };
        static readonly float[] kQuitPath = { 14, 4, 6, 4, 6, 20, 14, 20, kBreak, 0, 10, 12, 20, 12, kBreak, 0, 16.5f, 8.5f, 20, 12, 16.5f, 15.5f };
        static readonly float[] kClosePath = { 6, 6, 18, 18, kBreak, 0, 18, 6, 6, 18 }, kChevronL = { 14.5f, 6, 8.5f, 12, 14.5f, 18 },
            kChevronR = { 9.5f, 6, 15.5f, 12, 9.5f, 18 };
        static readonly float[] kSlidersPath = { 4, 7, 13, 7, kBreak, 0, 17, 7, 20, 7, kBreak, 0, 4, 17, 7, 17, kBreak, 0, 11, 17, 20, 17 },
            kPersonPath = { 5, 20, 6.5f, 16.5f, 12, 14.5f, 17.5f, 16.5f, 19, 20 };
        static readonly Vector2[] iconRun = new Vector2[16], iconArc = new Vector2[15], iconDie = new Vector2[21];

        public static void DrawIcon(Icon i, Vector2 c, float size, Color32 col, float stroke = 1.75f)
        {
            float k = size / 24.0f, t = MathF.Max(1.2f, stroke * k);
            switch (i)
            {
                case Icon.Fighters:  // two busts
                    CircleStroke(c, k, 9, 8.5f, 3.5f, t, col);
                    Strokes(kFightersPath, c, k, t, col);
                    break;
                case Icon.Arenas: Strokes(kArenasPath, c, k, t, col); break;  // a platform over the ground
                case Icon.Rematch:  // a circle arrow
                    for (int j = 0; j < 15; ++j)
                    {
                        float a = -MathF.PI * 0.25f + j * (MathF.PI * 1.6f) / 14.0f;
                        iconArc[j] = new Vector2(c.x + MathF.Cos(a) * 7.5f * k, c.y + MathF.Sin(a) * 7.5f * k);
                    }
                    Polyline(iconArc, 15, t, col);
                    Strokes(kRematchHook, c, k, t, col);
                    break;
                case Icon.Home: Strokes(kHomePath, c, k, t, col); break;
                case Icon.Options:  // a gear
                    CircleStroke(c, k, 12, 12, 3, t, col);
                    for (int j = 0; j < 8; ++j)
                    {
                        float a = j * MathF.PI / 4.0f, x = MathF.Cos(a), y = MathF.Sin(a);
                        Strokes(new[] { 12 + x * 6.5f, 12 + y * 6.5f, 12 + x * 9, 12 + y * 9 }, c, k, t, col);
                    }
                    CircleStroke(c, k, 12, 12, 6.5f, t, col);
                    break;
                case Icon.Quit: Strokes(kQuitPath, c, k, t, col); break;  // a door and an arrow out
                case Icon.Close: Strokes(kClosePath, c, k, t, col); break;
                case Icon.ChevronL: Strokes(kChevronL, c, k, t, col); break;
                case Icon.ChevronR: Strokes(kChevronR, c, k, t, col); break;
                case Icon.Sliders:
                    Strokes(kSlidersPath, c, k, t, col);
                    CircleStroke(c, k, 15, 7, 2, t, col);
                    CircleStroke(c, k, 9, 17, 2, t, col);
                    break;
                case Icon.Person:  // one bust
                    CircleStroke(c, k, 12, 8, 3.5f, t, col);
                    Strokes(kPersonPath, c, k, t, col);
                    break;
                case Icon.Dice:  // a rounded square (radius 3.5) and the five
                    for (int q = 0, n = 0; q < 4; ++q)
                        for (int j = 0; j < 5; ++j)
                        {
                            float a = (q - 1 + j / 4.0f) * MathF.PI * 0.5f;
                            iconDie[n++] = new Vector2(c.x + ((q <= 1 ? 4.5f : -4.5f) + MathF.Cos(a) * 3.5f) * k,
                                                       c.y + ((q == 0 || q == 3 ? -4.5f : 4.5f) + MathF.Sin(a) * 3.5f) * k);
                        }
                    iconDie[20] = iconDie[0];
                    Polyline(iconDie, 21, t, col);
                    foreach (var (x, y) in new[] { (8.5f, 8.5f), (15.5f, 8.5f), (12.0f, 12.0f), (8.5f, 15.5f), (15.5f, 15.5f) })
                        Rl.DrawCircleV(new Vector2(c.x + (x - 12.0f) * k, c.y + (y - 12.0f) * k), 1.2f * k, col);
                    break;
            }
        }

        // ui.cpp strokes: grid points (x, y pairs), round caps and joins
        static void Strokes(float[] pts, Vector2 c, float k, float t, Color32 col)
        {
            int n = 0;
            void Flush()
            {
                if (n >= 2) Polyline(iconRun, n, t, col);
                for (int j = 0; j < n; ++j) Rl.DrawCircleV(iconRun[j], t * 0.5f, col);
                n = 0;
            }
            for (int j = 0; j + 1 < pts.Length; j += 2)
            {
                if (pts[j] >= kBreak) Flush();
                else iconRun[n++] = new Vector2(c.x + (pts[j] - 12.0f) * k, c.y + (pts[j + 1] - 12.0f) * k);
            }
            Flush();
        }

        static void CircleStroke(Vector2 c, float k, float cx, float cy, float r, float t, Color32 col) =>
            Rl.DrawRing(new Vector2(c.x + (cx - 12.0f) * k, c.y + (cy - 12.0f) * k), r * k - t * 0.5f, r * k + t * 0.5f, 0, 360, 32, col);

        // ui.cpp polyline: one mitred strip, no overlapping joints, so it stays clean when translucent
        static void Polyline(Vector2[] p, int n, float t, Color32 col)
        {
            if (n < 2) return;
            Vector2 Normal(int i)  // of segment i -> i + 1
            {
                float dx = p[i + 1].x - p[i].x, dy = p[i + 1].y - p[i].y, l = MathF.Max(1e-4f, MathF.Sqrt(dx * dx + dy * dy));
                return new Vector2(-dy / l, dx / l);
            }
            Vector2 pl = default, pr = default;
            for (int i = 0; i < n; ++i)
            {
                Vector2 m = Normal(Math.Min(i, n - 2));
                float len = t * 0.5f;
                if (i > 0 && i < n - 1)
                {
                    Vector2 a = Normal(i - 1), b = Normal(i);
                    float mx = a.x + b.x, my = a.y + b.y, ml = MathF.Sqrt(mx * mx + my * my);
                    if (ml > 1e-3f)
                    {
                        m = new Vector2(mx / ml, my / ml);
                        len /= MathF.Max(0.35f, m.x * a.x + m.y * a.y);
                    }
                }
                Vector2 l = p[i] + m * len, r = p[i] - m * len;
                if (i > 0) Rl.Quad(pl, pr, r, l, col);
                pl = l;
                pr = r;
            }
        }
    }
}
