using System;
using UnityEngine;
using static ClashHorizon.Game.Common;

namespace ClashHorizon.Game
{
    // ui.cpp « Épure »: the dusk over an arena, the header, the footer hints and the outlined plates of the quiet screens.
    public static partial class Ui
    {
        public static readonly Color32 kNavy = new Color32(42, 39, 88, 255), kNavyDeep = new Color32(33, 31, 72, 255),
            kSoft = new Color32(218, 211, 234, 255), kMuted = new Color32(171, 166, 204, 255), kDeep = new Color32(23, 23, 58, 255),
            kHair = new Color32(255, 243, 230, 36);
        static readonly Color32 kDuskTop = new Color32(20, 20, 58, 255), kDuskMid = new Color32(35, 30, 77, 255),
            kDuskLow = new Color32(59, 37, 86, 255);

        static void GradientV(float y0, float y1, Color32 top, Color32 bottom) =>
            Rl.Quad4(new Vector2(0, y0), new Vector2(Rl.kScreenW, y0), new Vector2(Rl.kScreenW, y1), new Vector2(0, y1), top, top, bottom, bottom);

        public static void Dusk(float a)
        {
            GradientV(0, 396, Rl.WithAlpha(kDuskTop, a), Rl.WithAlpha(kDuskMid, a));
            GradientV(396, Rl.kScreenH, Rl.WithAlpha(kDuskMid, a), Rl.WithAlpha(kDuskLow, a));
        }

        // shortcut: the sky only, no vignette (as on the character select); port vignette() if the edges look flat.
        public static void StageBackdrop(int stage, float t, float dim)
        {
            var list = Core.Stage.List();
            Render.DrawBackground(list[Math.Clamp(stage, 0, list.Count - 1)], new Core.Vec2(MathF.Sin(t * 0.045f) * 800.0f, -150.0f), true);
            if (dim > 0.0f) Dusk(dim * 0.8f);
        }

        // The screen's name at the top left, on its little horizon line.
        public static void Header(string title)
        {
            const float size = 30, x = 64, y = 34;
            DrawText(title, x, y, size, kCream, FontKind.Display);
            Rl.DrawRectangleRec(x, y + size + 12, 40, 2, kCream);
            Rl.DrawCircleV(new Vector2(x + 43, y + size + 13), 3.5f, kBlue);
        }

        public static float PromptWidth(string key, Controls.PadButton pad, float h) =>
            Controls.PadPrompts() && pad != Controls.PadButton.None ? PadGlyphWidth(pad, h, Controls.PromptFamily()) : KeycapWidth(key, h);
        public static float Prompt(string key, Controls.PadButton pad, float x, float y, float h) =>
            Controls.PadPrompts() && pad != Controls.PadButton.None ? PadGlyph(pad, x, y, h, Controls.PromptFamily()) : Keycap(key, x, y, h);

        // A hairline and the hints right-aligned on a dark fade (no info, no call to action: no screen here needs them yet).
        public static void Footer(params (string key, Controls.PadButton pad, string label)[] hints)
        {
            const float y = Rl.kScreenH - 76.0f, cy = Rl.kScreenH - 38.0f, kh = 24, ts = 13;
            const FontKind B = FontKind.Body;
            GradientV(y, Rl.kScreenH, Rl.WithAlpha(kDeep, 0.0f), Rl.WithAlpha(kDeep, 0.55f));
            Rl.DrawRectangleRec(0, y, Rl.kScreenW, 1, kHair);
            float x = Rl.kScreenW - 40.0f;
            foreach (var h in hints) x -= PromptWidth(h.key, h.pad, kh) + 8 + TextWidth(h.label, ts, B) + 22;
            foreach (var h in hints)
            {
                x += Prompt(h.key, h.pad, x, cy - kh * 0.5f, kh) + 8;
                DrawText(h.label, x, CapsY(cy, ts, B), ts, kSoft, B);
                x += TextWidth(h.label, ts, B) + 22;
            }
        }

        // raylib's DrawRectangleRoundedLinesEx: a band thick wide just outside the rounded rectangle.
        static readonly Vector2[] lineIn = new Vector2[32], lineOut = new Vector2[32];
        public static void RoundLines(Rect r, float rad, float thick, Color32 col)
        {
            if (r.width <= 0.0f || r.height <= 0.0f) return;
            rad = Math.Clamp(rad, 0.0f, MathF.Min(r.width, r.height) * 0.5f);
            const int kSeg = 7;
            int n = 0;
            for (int k = 0; k < 4; ++k)  // top right, bottom right, bottom left, top left
            {
                float cx = k <= 1 ? r.xMax - rad : r.x + rad, cy = k == 0 || k == 3 ? r.y + rad : r.yMax - rad;
                for (int i = 0; i <= kSeg; ++i, ++n)
                {
                    float a = (k - 1 + (float)i / kSeg) * MathF.PI * 0.5f;
                    var u = new Vector2(MathF.Cos(a), MathF.Sin(a));
                    lineIn[n] = new Vector2(cx, cy) + u * rad;
                    lineOut[n] = new Vector2(cx, cy) + u * (rad + thick);
                }
            }
            for (int i = 0; i < n; ++i)
            {
                int j = (i + 1) % n;
                Rl.Quad(lineOut[i], lineOut[j], lineIn[j], lineIn[i], col);
            }
        }

        // The pulsing cream ring around the chosen plate.
        public static void Rim(Rect r, float rad, float t) =>
            RoundLines(Grow(r, 4.0f), rad + 4.0f, 2.0f, Rl.WithAlpha(kCream, 0.55f + 0.35f * (0.5f + 0.5f * MathF.Sin(t * 4.0f))));

        // Spaced body text centred on cy, the spacing in em; returns its width.
        public static float Label(string text, float x, float cy, float size, float em, Color32 col)
        {
            float s = size * FontScale(FontKind.Body);
            Rl.DrawTextEx(GameFont(FontKind.Body), text, new Vector2(x, CapsY(cy, size, FontKind.Body)), s, em * size, col);
            return Rl.MeasureTextEx(GameFont(FontKind.Body), text, s, em * size).x;
        }
    }
}
