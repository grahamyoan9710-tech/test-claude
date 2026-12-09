using System;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // ui_prestige.cpp. shortcut: the HUD, title and main menu helpers so far; the other menu helpers come with their screens (P4).
    public static partial class Ui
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

        public static readonly Color32 kNight = new Color32(3, 5, 15, 255), kSilver = new Color32(238, 242, 250, 255),
            kDim = new Color32(93, 106, 142, 255), kSplitR = new Color32(255, 79, 79, 255), kSplitB = new Color32(79, 155, 255, 255),
            kCpuTag = new Color32(201, 205, 212, 255), kBlue = new Color32(111, 227, 255, 255);
        public static readonly Color32 kMist = new Color32(163, 174, 203, 255), kInk = new Color32(23, 23, 58, 255),
            kCream = new Color32(255, 243, 230, 255), kRed = new Color32(255, 96, 82, 255), kRedDark = new Color32(168, 34, 44, 255);
        public const float kLean = 153.0f / 720.0f;

        public static Rect Grow(Rect r, float px) => new Rect(r.x - px, r.y - px, r.width + 2 * px, r.height + 2 * px);

        // A box leaning by s px, filled top to bottom.
        public static void Slanted(Rect r, float s, Color32 top, Color32 bottom) =>
            Rl.Quad4(new Vector2(r.x + s, r.y), new Vector2(r.x + r.width, r.y), new Vector2(r.x + r.width - s, r.y + r.height),
                     new Vector2(r.x, r.y + r.height), top, top, bottom, bottom);

        public static void SlantedOutline(Rect r, float s, float t, Color32 c)
        {
            var p = new[] { new Vector2(r.x + s, r.y), new Vector2(r.x + r.width, r.y), new Vector2(r.x + r.width - s, r.y + r.height),
                            new Vector2(r.x, r.y + r.height) };
            for (int i = 0; i < 4; ++i)
            {
                Rl.DrawLineEx(p[i], p[(i + 1) % 4], t, c);
                Rl.DrawCircleV(p[i], t * 0.5f, c);
            }
        }

        static readonly float[] kHorizonStops = { 0.0f, 0.18f, 0.5f, 0.82f, 1.0f };

        // The cream line that fades out at both ends.
        public static void HorizonLine(float x0, float x1, float y, float thick, float a = 1.0f)
        {
            if (x1 <= x0) return;
            Color32 C(float k) => Rl.WithAlpha(kCream, k);
            var cols = new[] { C(0.0f), C(0.8f * a), C(a), C(0.8f * a), C(0.0f) };
            float y0 = y - thick * 0.5f, y1 = y + thick * 0.5f;
            for (int i = 0; i < 4; ++i)
            {
                float l = x0 + (x1 - x0) * kHorizonStops[i], r = x0 + (x1 - x0) * kHorizonStops[i + 1];
                Rl.Quad4(new Vector2(l, y0), new Vector2(r, y0), new Vector2(r, y1), new Vector2(l, y1), cols[i], cols[i + 1], cols[i + 1], cols[i]);
            }
        }

        // The four-pointed star: points of r, waists of r·waist.
        public static void Spark(Vector2 c, float r, float rot, Color32 col, float waist = 0.2f)
        {
            var p = new Vector2[8];
            for (int i = 0; i < 8; ++i)
            {
                float a = rot + i * MathF.PI / 4.0f - MathF.PI / 2.0f, q = i % 2 == 0 ? r : r * waist * 1.41f;
                p[i] = new Vector2(c.x + MathF.Cos(a) * q, c.y + MathF.Sin(a) * q);
            }
            for (int i = 0; i < 8; ++i) Rl.DrawTriangle(c, p[i], p[(i + 1) % 8], col);
        }
        public enum Face { Cond, Wide, Exo }

        // flood: a fighter's cut-in colours, the band and its shade.
        // shortcut: heroes the old game coloured by their aura take Hakuen's; port fx.cpp auraColor with their fighters (P8).
        public static (Color32 fill, Color32 deep) Flood(Core.Hero h) => h switch
        {
            Core.Hero.P01 => (new Color32(139, 92, 246, 255), new Color32(76, 42, 158, 255)),
            Core.Hero.P02 => (new Color32(143, 200, 255, 255), new Color32(63, 127, 196, 255)),
            Core.Hero.P03 => (new Color32(255, 122, 61, 255), new Color32(184, 70, 28, 255)),
            Core.Hero.P07 => (new Color32(255, 46, 99, 255), new Color32(163, 22, 62, 255)),
            Core.Hero.P08 => (new Color32(244, 210, 122, 255), new Color32(184, 145, 58, 255)),
            _ => (new Color32(229, 64, 79, 255), new Color32(158, 31, 49, 255)),
        };

        // speedFrame: the speed lines (12 frames of 1280 x 328, 3 a row) stretched over a band.
        public static void SpeedFrame(int frame, float x, float y, float w, float h, Color32 col)
        {
            frame = ((frame % 12) + 12) % 12;
            var t = StageArt.Picture("ui_vitesse");
            if (t != null) Rl.DrawTexturePro(t, new Rect(frame % 3 * 1280.0f, frame / 3 * 328.0f, 1280, 328), new Rect(x, y, w, h), col);
        }

        // swooshFrame: the brush underline (10 frames of 900 x 160, 5 a row); it stays on the last.
        public static void SwooshFrame(int frame, float x, float y, float w, float h, Color32 col)
        {
            if (frame < 0) return;
            frame = Math.Min(frame, 9);
            var t = StageArt.Picture("ui_souligne");
            if (t != null) Rl.DrawTexturePro(t, new Rect(frame % 5 * 900.0f, frame / 5 * 160.0f, 900, 160), new Rect(x, y, w, h), col);
        }

        // brushFrame: the wipe's brush (20 frames of 640 x 360, 5 a row) over the whole screen.
        public static void BrushFrame(int frame, Color32 col)
        {
            if (frame < 0 || frame >= 20) return;
            var t = StageArt.Picture("ui_pinceau");
            if (t != null) Rl.DrawTexturePro(t, new Rect(frame % 5 * 640.0f, frame / 5 * 360.0f, 640, 360), new Rect(0, 0, Rl.kScreenW, Rl.kScreenH), col);
        }

        // ---- Transition (ui.cpp wipe): the brush between the menus (53 frames, covered at 25), the choc into a fight
        // (48, covered at 23), the blade into the VS (60, the old screen's halves fly apart over the new one).
        public enum WipeKind { Horizon, Game, Flash, Cut }
        public static int WipeFrames(WipeKind w) => w == WipeKind.Flash ? 48 : w == WipeKind.Cut ? 60 : 53;
        public static int WipeSwap(WipeKind w) => w == WipeKind.Cut ? 0 : w == WipeKind.Flash ? 23 : 25;
        static readonly Vector2[] kHalfA = { new Vector2(0, 0), new Vector2(716, 0), new Vector2(563, 720), new Vector2(0, 720) },
                                  kHalfB = { new Vector2(716, 0), new Vector2(1280, 0), new Vector2(1280, 720), new Vector2(563, 720) };

        public static void Wipe(WipeKind w, int frame, Texture old, (Color32 fill, Color32 deep) a, (Color32 fill, Color32 deep) b)
        {
            float sec = frame / 60.0f;
            if (w == WipeKind.Flash)  // in (0-42 %), they hold, out again (56-100 %)
            {
                float u = sec / 0.8f;
                float off = u < 0.42f ? 780.0f * (1.0f - Bezier(u / 0.42f, 0.7f, 0.0f, 0.3f, 1.0f))
                            : u < 0.56f ? 0.0f : 780.0f * Bezier((u - 0.56f) / 0.44f, 0.7f, 0.0f, 0.3f, 1.0f);
                Lean(-400.0f - off, 719.0f - off, a.fill);
                Lean(713.0f + off, 1700.0f + off, b.fill);
            }
            else if (w == WipeKind.Cut)  // the blade grows down (0-20 %), the halves fly apart (22-100 %), the blade fades (45-100 %)
            {
                float k = Seg(sec, 0.22f, 1.0f, 0.6f, 0.0f, 0.2f, 1.0f);
                if (old != null)
                {
                    SnapQuad(old, kHalfA, new Vector2(-560.0f * k, -50.0f * k), 1.0f - k);
                    SnapQuad(old, kHalfB, new Vector2(560.0f * k, 50.0f * k), 1.0f - k);
                }
                float grow = Seg(sec, 0.0f, 0.2f, 0.7f, 0.0f, 0.2f, 1.0f), fade = sec < 0.45f ? 1.0f : 1.0f - (sec - 0.45f) / 0.55f, y1 = 720.0f * grow;
                Rl.Quad(new Vector2(712, 0), new Vector2(720, 0), new Vector2(720 - kLean * y1, y1), new Vector2(712 - kLean * y1, y1), Rl.WithAlpha(kSilver, fade));
            }
            else
            {
                BrushFrame((int)MathF.Floor(sec * 24.0f), a.deep);
                BrushFrame((int)MathF.Floor(sec * 24.0f) - 1, a.fill);
            }
        }

        // The old screen's polygon p (screen points) moved by off.
        static void SnapQuad(Texture t, Vector2[] p, Vector2 off, float alpha)
        {
            var q = new Vector2[4];
            var uv = new Vector2[4];
            for (int i = 0; i < 4; ++i) (q[i], uv[i]) = (p[i] + off, new Vector2(p[i].x / Rl.kScreenW, p[i].y / Rl.kScreenH));
            Rl.TexQuad(t, q, uv, Rl.WithAlpha(Rl.WHITE, alpha));
        }

        // A slab leaning like the blade, from y0 to y1.
        public static void Lean(float x0, float x1, Color32 c, float k = kLean, float y0 = 0.0f, float y1 = 720.0f) =>
            Rl.Quad(new Vector2(x0 - k * y0, y0), new Vector2(x1 - k * y0, y0), new Vector2(x1 - k * y1, y1), new Vector2(x0 - k * y1, y1), c);

        // draw() scaled by s around (ox, oy).
        public static void Scaled(float s, float ox, float oy, Action draw)
        {
            if (MathF.Abs(s - 1.0f) < 1e-4f)
            {
                draw();
                return;
            }
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(ox, oy, 0)) * Matrix4x4.Scale(new Vector3(s, s, 1)) * Matrix4x4.Translate(new Vector3(-ox, -oy, 0)));
            draw();
            Rl.PopMatrix();
        }

        static FontKind KindOf(Face f) => f == Face.Wide ? FontKind.Display : f == Face.Exo ? FontKind.Damage : FontKind.Title;
        static float BoxOf(Face f) => f == Face.Exo ? 1.2f : 1.088f;
        public static float BigWidth(string s, float em, Face f, float ls = 0.0f) =>
            Rl.MeasureTextEx(Common.GameFont(KindOf(f)), s, em * BoxOf(f), ls * em).x;

        // Display type set by its em, its top on the line box of lh em.
        // shortcut: the stroke is copies of the text around a circle of half the stroke, not the old SDF band (a fading word is
        // drawn whole on a layer so the copies don't show through); move to an SDF font material if the edges look off.
        public static void Big(string s, float x, float top, float em, Face f, Color32 fill, float lh, float ls, float stroke, Color32 strokeCol)
        {
            if (fill.a == 0) return;
            float size = em * BoxOf(f), y = top + (lh - BoxOf(f)) * 0.5f * em;
            var font = Common.GameFont(KindOf(f));
            bool fade = stroke > 0.0f && fill.a < 255 && RenderTexture.active != null;  // the frame is always a target
            if (fade) Rl.BeginLayer();
            if (stroke > 0.0f)
            {
                float r = 0.5f * stroke;
                int dirs = r > 3.0f ? 16 : 8;
                for (int i = 0; i < dirs; ++i)
                {
                    float a = i * 2.0f * MathF.PI / dirs;
                    Rl.DrawTextEx(font, s, new Vector2(x + MathF.Cos(a) * r, y + MathF.Sin(a) * r), size, ls * em, strokeCol);
                }
            }
            Rl.DrawTextEx(font, s, new Vector2(x, y), size, ls * em, fade ? Rl.WithAlpha(fill, 1.0f) : fill);
            if (fade) Rl.EndLayer(fill.a / 255.0f);
        }

        // Display type hollow: a ring of stroke px round its letters, empty inside, the whole at col's alpha (ui::bigHollow).
        // shortcut: the ring is the glyphs' copies round a circle of the stroke less the glyphs, so it lies just outside the letters
        // instead of across their edge (half a stroke out); move to an SDF font material if the edges look off.
        public static void BigHollow(string s, float x, float top, float em, Face f, float stroke, Color32 col, float lh = 0.84f, float ls = 0.0f)
        {
            if (col.a == 0) return;
            float size = em * BoxOf(f), y = top + (lh - BoxOf(f)) * 0.5f * em;
            var font = Common.GameFont(KindOf(f));
            Rl.BeginLayer();
            for (int i = 0, dirs = stroke > 3.0f ? 16 : 8; i < dirs; ++i)
            {
                float a = i * 2.0f * MathF.PI / dirs;
                Rl.DrawTextEx(font, s, new Vector2(x + MathF.Cos(a) * stroke, y + MathF.Sin(a) * stroke), size, ls * em, Rl.WithAlpha(col, 1.0f));
            }
            var was = Rl.CurrentBlend;
            Rl.BeginBlendMode(Rl.Blend.Erase);
            Rl.DrawTextEx(font, s, new Vector2(x, y), size, ls * em, Rl.WHITE);
            Rl.BeginBlendMode(was);
            Rl.EndLayer(col.a / 255.0f);
        }

        // ui_prestige.cpp bigClip: big type cut at the blade x + k y = x0, its left kept (or its right). Rl clips every draw
        // meanwhile, so only big type goes between this and BigClipOff.
        public static void BigClip(float x0, bool keepLeft, float k = kLean)
        {
            float sg = keepLeft ? 1.0f : -1.0f;
            Rl.BeginPlaneClip(sg, sg * k, sg * x0);
        }

        public static void BigClipOff() => Rl.EndPlaneClip();

        // The word torn in red and blue around its white self, centred on cx.
        public static void Choc(string s, float cx, float top, float em, float split, float alpha = 1.0f, float stroke = 5.0f, Face f = Face.Wide,
                                float lh = 1.0f, float ls = 0.0f)
        {
            if (alpha <= 0.0f) return;
            float x = cx - BigWidth(s, em, f, ls) * 0.5f;
            Color32 r = Rl.WithAlpha(kSplitR, 0.95f * alpha), b = Rl.WithAlpha(kSplitB, 0.95f * alpha);
            Big(s, x - split, top, em, f, r, lh, ls, stroke, r);
            Big(s, x + split, top, em, f, b, lh, ls, stroke, b);
            Big(s, x, top, em, f, Rl.WithAlpha(Rl.WHITE, alpha), lh, ls, stroke, Rl.WithAlpha(kNight, alpha));
        }

        // The damage face, set on its baseline.
        public static float ExoWidth(string s, float em) => Rl.MeasureTextEx(Common.GameFont(FontKind.Damage), s, 1.2f * em, 0.0f).x;
        public static void Exo(string s, float x, float baseY, float em, Color32 c) =>
            Rl.DrawTextEx(Common.GameFont(FontKind.Damage), s, new Vector2(x, baseY - 0.999f * em), 1.2f * em, 0.0f, c);

        // Small capitals centred on cy; returns their width.
        public static float CapsWidth(string s, float size, float ls) =>
            Rl.MeasureTextEx(Common.GameFont(FontKind.Display), s, size * 1.088f, ls * size).x;
        public static float Caps(string s, float x, float cy, float size, float ls, Color32 col)
        {
            Rl.DrawTextEx(Common.GameFont(FontKind.Display), s, new Vector2(x, cy - 0.535f * size), size * 1.088f, ls * size, col);
            return CapsWidth(s, size, ls);
        }

        // A key in small capitals on a night plate (filled: silver), or its pad glyph when the prompts are a pad's; returns its width.
        public static float PKeyWidth(string key, Controls.PadButton pad, float h) =>
            Controls.PadPrompts() && pad != Controls.PadButton.None ? PadGlyphWidth(pad, h, Controls.PromptFamily())
                                                                     : MathF.Max(h, CapsWidth(key, h * 0.4f, 0.1f) + h * 0.6f);
        public static float PKey(string key, Controls.PadButton pad, float x, float y, float h, bool filled = false, float alpha = 1.0f)
        {
            if (Controls.PadPrompts() && pad != Controls.PadButton.None) return PadGlyph(pad, x, y, h, Controls.PromptFamily());
            float w = PKeyWidth(key, pad, h), ts = h * 0.4f;
            if (filled) Rl.DrawRectangleRec(x, y, w, h, Rl.WithAlpha(kSilver, alpha));
            else
            {
                Rl.DrawRectangleRec(x, y, w, h, Rl.WithAlpha(kNight, 0.6f * alpha));
                Rl.DrawRectangleLinesEx(x, y, w, h, 1.0f, Rl.WithAlpha(kSilver, 0.55f * alpha));
            }
            Caps(key, x + (w - CapsWidth(key, ts, 0.1f)) * 0.5f, y + h * 0.5f, ts, 0.1f, Rl.WithAlpha(filled ? kNight : kSilver, alpha));
            return w;
        }

        // The logo's entrance: CLASH (< 0: not there yet), H◎RIZON and its lines, the star's pop (it overshoots, degrees).
        public struct LogoIn
        {
            public float cut, word, lines, starScale, starRot;
            public static LogoIn Done => new LogoIn { cut = 1, word = 1, lines = 1, starScale = 1 };
        }

        // ui_prestige.cpp prestigeLogo: CLASH over H◎RIZON between two lines, in a 1200-wide box at (x, y) scaled by s.
        public static void PrestigeLogo(float x, float y, float s, float time, LogoIn inn)
        {
            const float kCut = 64.0f / 300.0f;  // the cut's lean (626 -> 562 over the 300 px of CLASH)
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(x, y, 0)) * Matrix4x4.Scale(new Vector3(s, s, 1)));
            if (inn.cut >= 0.0f)  // CLASH, 300 px, centred, its line box at 93; the halves either side of the cut slide in along it
            {
                float cx = (1200.0f - BigWidth("CLASH", 300, Face.Cond)) * 0.5f, k = 1.0f - inn.cut;
                for (int half = 0; half < 2; ++half)
                {
                    var off = half == 0 ? new Vector2(-62.0f * k, 293.0f * k) : new Vector2(3.0f + 59.0f * k, -14.0f - 279.0f * k);
                    float px = x + ((half == 0 ? 626.0f : 636.0f) + off.x) * s, py = y + (93.0f + off.y) * s, sg = half == 0 ? 1.0f : -1.0f;
                    Rl.BeginPlaneClip(sg, sg * kCut, sg * (px + kCut * py));  // the cut, on screen
                    Big("CLASH", cx + off.x, 93.0f + off.y, 300, Face.Cond, Rl.WHITE, 1.0f, 0.0f, 0.0f, kNight);
                }
                Rl.EndPlaneClip();
            }
            // H◎RIZON, 64 px spaced 0.26 em, centred (the padding balances the last letter's spacing)
            var F = Common.GameFont(FontKind.Display);
            float em = 64.0f, ls = 0.26f * em, size = em * 1.088f;
            float hW = Rl.MeasureTextEx(F, "H", size, ls).x + ls, rW = Rl.MeasureTextEx(F, "RIZON", size, ls).x + ls;
            float ringW = 64.8f, x0 = ls + (1200.0f - ls - (hW + ringW + ls + rW)) * 0.5f;
            float wy = 380.0f + 16.0f * (1.0f - inn.word), ty = wy + (1.0f - 1.088f) * 0.5f * em;
            Color32 ink = Rl.WithAlpha(kSilver, inn.word);
            if (inn.word > 0.0f)
            {
                Rl.DrawTextEx(F, "H", new Vector2(x0, ty), size, ls, ink);
                Rl.DrawTextEx(F, "RIZON", new Vector2(x0 + hW + ringW + ls, ty), size, ls, ink);
                var oc = new Vector2(x0 + hW + 32.5f * ringW / 65.0f, wy + 31.0f);  // the ring: an ellipse band 10 thick
                Vector2 Pt(float a, float rx, float ry) => new Vector2(oc.x + MathF.Cos(a) * rx, oc.y + MathF.Sin(a) * ry);
                for (int i = 0; i < 72; ++i)
                {
                    float a0 = i * 2.0f * MathF.PI / 72, a1 = (i + 1) * 2.0f * MathF.PI / 72;
                    Rl.Quad(Pt(a0, 29.5f, 23.5f), Pt(a1, 29.5f, 23.5f), Pt(a1, 19.5f, 13.5f), Pt(a0, 19.5f, 13.5f), ink);
                }
                if (inn.starScale > 0.0f)  // the star turns once in 15.7 s and breathes (x1.12 every 1.2 s)
                {
                    float sc = (1.0f + 0.12f * (0.5f - 0.5f * MathF.Cos(time * MathF.PI / 1.2f))) * inn.starScale;
                    Glow(oc, 17.0f * sc, Rl.WithAlpha(kBlue, 0.6f * inn.word));
                    Spark(oc, 12.5f * sc, (time / 15.7f * 360.0f + inn.starRot) * Mathf.Deg2Rad, Rl.WithAlpha(kBlue, inn.word), 0.2307f);
                }
            }
            if (inn.lines > 0.0f)  // the two thin lines, growing from the word outwards
            {
                float l = 87.0f * inn.lines;
                Rl.DrawRectangleRec(244.0f + 87.0f - l, 410, l, 3, kSilver);
                Rl.DrawRectangleRec(869.0f, 410, l, 3, kSilver);
            }
            Rl.PopMatrix();
        }
    }
}
