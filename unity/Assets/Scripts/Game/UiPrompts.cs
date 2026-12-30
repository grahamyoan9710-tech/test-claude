using System;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // ui.cpp: the shapes, the mouse and the key and pad prompts of the pause (and of the menus, P4).
    public static partial class Ui
    {
        public static readonly Color32 kNightUp = new Color32(7, 11, 34, 255), kDanger = new Color32(255, 154, 122, 255);

        public static void Fill(Rect r, Color32 c) => Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, c);

        // common.hpp shade
        public static Color32 Shade(Color32 c, float k) => new Color32((byte)Clampf(c.r * k, 0.0f, 255.0f),
            (byte)Clampf(c.g * k, 0.0f, 255.0f), (byte)Clampf(c.b * k, 0.0f, 255.0f), c.a);

        // The colour of a fighter's aura: its element's glow, the colour itself for the dark element.
        public static Color32 AuraColor(Core.Hero h)
        {
            Core.HitFx e = Fx.HeroElement(h);
            return e == Core.HitFx.Dark ? Common.HitFxGlow(e) : Common.HitFxColor(e);  // fx.cpp AuraLook: outer is the colour, inner the glow
        }

        public static void Glow(Vector2 c, float radius, Color32 col)
        {
            float a = col.a / 255.0f;
            Color32 clear = Rl.WithAlpha(col, 0.0f);
            Vfx.Ring(c, 0.0f, radius, Rl.WithAlpha(col, a * 0.55f), clear);
            Vfx.Ring(c, 0.0f, radius * 0.5f, Rl.WithAlpha(col, a * 0.45f), clear);
        }

        // Spaced capitals in the title face, the spacing in em (the face's em is 1/1.574 of its size).
        public static float TrackedWidth(string text, float size, float em)
        {
            float s = size * Common.FontScale(FontKind.Title);
            return Rl.MeasureTextEx(Common.GameFont(FontKind.Title), text, s, em * s / 1.574f).x;
        }

        public static float Tracked(string text, float x, float y, float size, float em, Color32 col)
        {
            float s = size * Common.FontScale(FontKind.Title);
            Rl.DrawTextEx(Common.GameFont(FontKind.Title), text, new Vector2(x, y - size * Common.FontRaise(FontKind.Title)), s, em * s / 1.574f, col);
            return TrackedWidth(text, size, em);
        }

        // The pointer in the 1280x720 frame (the frame fills the window): the mouse, or the ring a pad's left stick moves in the
        // menus (A clicks at the ring, the d-pad goes back to plain menu moves). `mouse` is the one that moved or clicked last.
        static Vector2 mouse, prevMouse, phys;
        static readonly Vector2[] ring = new Vector2[8];
        static readonly bool[] ringOn = new bool[8];
        static bool menus, arrowOn, pressed;
        static int uiFrames;
        public static bool MouseMoved { get; private set; }
        public static Vector2 MousePos => mouse;
        public static int PointerOwner { get; private set; } = -1;  // the pad that moved or clicked last, -1: the mouse
        public static bool RingOn(int pad) => menus && pad < 8 && ringOn[pad];

        // Call it once a frame, before the screens; inMenus: false during a fight (the stick is the fighter's then).
        public static void NewFrame(bool inMenus = true)
        {
            menus = inMenus;
            pressed = false;
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null)
            {
                Vector2 p = m.position.ReadValue();
                var v = Rl.Viewport();
                p = new Vector2((p.x - v.x) * Rl.kScreenW / v.width, (Screen.height - p.y - v.y) * Rl.kScreenH / v.height);
                if (p != phys || m.leftButton.wasPressedThisFrame) { mouse = p; PointerOwner = -1; arrowOn = uiFrames > 3; }
                phys = p;
                pressed = m.leftButton.wasPressedThisFrame;
            }
            if (UnityEngine.InputSystem.Keyboard.current is { } kb && kb.anyKey.wasPressedThisFrame) arrowOn = false;
            for (int i = 0; i < 8; ++i)
            {
                var g = menus ? Controls.PadAt(i) : null;
                if (g == null) { ringOn[i] = false; continue; }
                Vector2 l = g.leftStick.ReadUnprocessedValue();
                var st = Controls.Deadzone(l.x, -l.y, 0.22f);
                float len = st.Len();
                if (len > 0.0f)
                {
                    if (!ringOn[i]) ring[i] = new Vector2(Rl.kScreenW * (0.5f + 0.1f * i), Rl.kScreenH * 0.5f);
                    ringOn[i] = true;
                    float speed = 3.0f + 13.0f * len * len;  // slow near the centre to aim, fast at the rim
                    ring[i] = new Vector2(Math.Clamp(ring[i].x + st.x * speed, 0.0f, Rl.kScreenW),
                                          Math.Clamp(ring[i].y + st.y * speed, 0.0f, Rl.kScreenH));
                    mouse = ring[i];
                    PointerOwner = i;
                    arrowOn = false;
                }
                if (g.dpad.up.isPressed || g.dpad.down.isPressed || g.dpad.left.isPressed || g.dpad.right.isPressed) ringOn[i] = false;
                if (ringOn[i] && g.buttonSouth.wasPressedThisFrame) { mouse = ring[i]; PointerOwner = i; pressed = true; arrowOn = false; }
            }
            MouseMoved = uiFrames > 3 && mouse != prevMouse;
            prevMouse = mouse;
            ++uiFrames;
        }

        public static bool Hovered(Rect r) => r.Contains(mouse);
        // shortcut: two pointers clicking in the same frame, the last pad wins; fine for 2 players.
        public static bool MousePressed => pressed;
        public static bool Clicked(Rect r) => Hovered(r) && MousePressed;

        // The cursors of the approved design (Prestige): arrow 2 for the mouse, pointer G3 for each pad.
        // Arrow 2: silver dart, a band on its leading edge (the dart clipped 4.5 px from that edge, x1.5).
        static readonly Vector2[] arrowPts = { new Vector2(0, 0), new Vector2(45, 33), new Vector2(24, 37.5f), new Vector2(9, 57) };
        static readonly Vector2[] bandPts = { new Vector2(0, 0), new Vector2(7.73f, 5.67f), new Vector2(14.67f, 49.63f), new Vector2(9, 57) };
        const float kCur = 0.45f;  // yoyo: the design size was far too big on the 1280 x 720 canvas

        public static void DrawCursors(SlotSetup[] slots)
        {
            if (!menus) return;
            for (int i = 0; i < 8; ++i)
            {
                if (!ringOn[i]) continue;
                // G3: the dart with its band in the player's colour, and a silver plate cut at 12 degrees with J1, J2...
                Vector2 c = ring[i];
                int who = Array.FindIndex(slots, s => s.type == 1 && s.device == Controls.kPad1 + i);  // -1: nobody's yet
                Dart(c, who >= 0 ? Common.PortColor(who) : kBlue);
                Vector2 V(float x, float y) => c + new Vector2(x, y) * kCur;
                Rl.Quad(V(26.7f, 41.7f), V(63.8f, 41.7f), V(59.4f, 63.3f), V(26.7f, 63.3f), kNight);
                Rl.Quad(V(28.5f, 43.5f), V(61.5f, 43.5f), V(57.6f, 61.5f), V(28.5f, 61.5f), kSilver);
                Big(who >= 0 ? $"J{who + 1}" : "?", c.x + 33.0f * kCur, c.y + 44.5f * kCur, 16.5f * kCur, Face.Cond, kNight, 1.0f, 0.0f, 0.0f, kNight);
            }
            if (arrowOn) Dart(phys, kBlue);
        }

        static void Dart(Vector2 at, Color32 band)
        {
            Vector2 P(int k) => at + arrowPts[k] * kCur;
            Vector2 B(int k) => at + bandPts[k] * kCur;
            for (int k = 0; k < 4; ++k) { Rl.DrawLineEx(P(k), P((k + 1) % 4), 6.0f * kCur, kNight); Rl.DrawCircleV(P(k), 3.0f * kCur, kNight); }
            Rl.DrawTriangle(P(0), P(1), P(2), kSilver);
            Rl.DrawTriangle(P(0), P(2), P(3), kSilver);
            Rl.Quad(B(0), B(1), B(2), B(3), band);
            for (int k = 0; k < 4; ++k) Rl.DrawLineEx(P(k), P((k + 1) % 4), 1.5f * kCur, kNight);
        }

        // A rounded rectangle shaded from top to bottom: a fan around its centre.
        // shortcut: 6 segments a corner for every size, finer when a big rounded shape shows its facets.
        static readonly Vector2[] roundPts = new Vector2[28];
        public static void RoundRect(Rect r, float rad, Color32 top, Color32 bottom)
        {
            if (r.width <= 0.0f || r.height <= 0.0f) return;
            rad = Clampf(rad, 0.0f, MathF.Min(r.width, r.height) * 0.5f);
            const int kSeg = 6;
            int n = 0;
            for (int k = 0; k < 4; ++k)  // top right, bottom right, bottom left, top left
            {
                float cx = k <= 1 ? r.x + r.width - rad : r.x + rad, cy = k == 0 || k == 3 ? r.y + rad : r.y + r.height - rad;
                for (int i = 0; i <= kSeg; ++i)
                {
                    float a = (k - 1 + (float)i / kSeg) * MathF.PI * 0.5f;
                    roundPts[n++] = new Vector2(cx + MathF.Cos(a) * rad, cy + MathF.Sin(a) * rad);
                }
            }
            Color32 At(float y) => Common.MixColor(top, bottom, (y - r.y) / r.height);
            var m = new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
            Color32 mc = At(m.y);
            for (int i = 0; i < n; ++i)
            {
                Vector2 a = roundPts[i], b = roundPts[(i + 1) % n];
                Color32 ca = At(a.y);
                Rl.Quad4(m, b, a, a, mc, At(b.y), ca, ca);
            }
        }

        // The old DrawRectangleRounded: roundness is the radius over half the short side.
        public static void Rounded(Rect r, float roundness, Color32 c) => RoundRect(r, roundness * MathF.Min(r.width, r.height) * 0.5f, c, c);

        public static void RoundLine(Vector2 a, Vector2 b, float t, Color32 col)
        {
            Rl.DrawLineEx(a, b, t, col);
            Rl.DrawCircleV(a, t * 0.5f, col);
            Rl.DrawCircleV(b, t * 0.5f, col);
        }

        public static void Diamond(Vector2 c, float r, Color32 col) =>
            Rl.Quad(new Vector2(c.x, c.y - r), new Vector2(c.x + r, c.y), new Vector2(c.x, c.y + r), new Vector2(c.x - r, c.y), col);

        public static void ArrowTri(Vector2 c, float s, float dir, Color32 col) =>
            Rl.DrawTriangle(new Vector2(c.x + dir * s * 0.6f, c.y), new Vector2(c.x - dir * s * 0.4f, c.y - s * 0.6f),
                            new Vector2(c.x - dir * s * 0.4f, c.y + s * 0.6f), col);

        public static void Centred(string s, Vector2 c, float size, Color32 col) =>
            Common.DrawText(s, c.x - Common.TextWidth(s, size) * 0.5f, c.y - size * 0.5f, size, col);

        public static float KeycapWidth(string label, float h) => MathF.Max(h, Common.TextWidth(label, h * 0.44f, FontKind.Body) + h * 0.66f);

        public static float Keycap(string label, float x, float y, float h, bool lit = false)
        {
            float ts = h * 0.44f, w = KeycapWidth(label, h), rad = MathF.Max(3.0f, h * 0.28f);
            var r = new Rect(x, y, w, h);
            if (lit) RoundRect(r, rad, kCream, kCream);
            else
            {
                Color32 rim = Rl.WithAlpha(kCream, 0.32f), face = Rl.WithAlpha(kInk, 0.92f);
                RoundRect(r, rad, rim, rim);
                RoundRect(new Rect(x + 1.0f, y + 1.0f, w - 2.0f, h - 3.0f), rad - 1.0f, face, face);
            }
            Common.DrawText(label, x + (w - Common.TextWidth(label, ts, FontKind.Body)) * 0.5f, Common.CapsY(y + h * 0.5f - 1.0f, ts, FontKind.Body),
                            ts, lit ? kInk : kCream, FontKind.Body);
            return w;
        }

        // Pad glyphs are outline only, with no colour of their own (yoyo, 16 Dec): a cream line over whatever is behind.
        static void OutlineBox(Rect r, float rad, float t, Color32 c)
        {
            rad = MathF.Min(rad, MathF.Min(r.width, r.height) * 0.5f);
            float inner = MathF.Max(0.0f, rad - t);
            Fill(new Rect(r.x + rad, r.y, r.width - 2.0f * rad, t), c);
            Fill(new Rect(r.x + rad, r.yMax - t, r.width - 2.0f * rad, t), c);
            Fill(new Rect(r.x, r.y + rad, t, r.height - 2.0f * rad), c);
            Fill(new Rect(r.xMax - t, r.y + rad, t, r.height - 2.0f * rad), c);
            Rl.DrawRing(new Vector2(r.x + rad, r.y + rad), inner, rad, 180.0f, 270.0f, 8, c);
            Rl.DrawRing(new Vector2(r.xMax - rad, r.y + rad), inner, rad, 270.0f, 360.0f, 8, c);
            Rl.DrawRing(new Vector2(r.xMax - rad, r.yMax - rad), inner, rad, 0.0f, 90.0f, 8, c);
            Rl.DrawRing(new Vector2(r.x + rad, r.yMax - rad), inner, rad, 90.0f, 180.0f, 8, c);
        }

        // A face button where it sits on the pad: 0 bottom, 1 right, 2 left, 3 top.
        static void FaceButton(int pos, Vector2 c, float r, Controls.PadFamily f)
        {
            Rl.DrawRing(c, r - MathF.Max(1.4f, r * 0.12f), r, 0.0f, 360.0f, 40, kCream);
            if (f != Controls.PadFamily.PlayStation)
            {
                string letter = f == Controls.PadFamily.Xbox ? pos switch { 0 => "A", 1 => "B", 2 => "X", _ => "Y" }
                                                             : pos switch { 0 => "B", 1 => "A", 2 => "Y", _ => "X" };
                Centred(letter, new Vector2(c.x, c.y + r * 0.02f), r * 1.45f, kCream);
                return;
            }
            float t = MathF.Max(1.5f, r * 0.14f);
            if (pos == 0)
            {
                float s = r * 0.4f;
                RoundLine(new Vector2(c.x - s, c.y - s), new Vector2(c.x + s, c.y + s), t, kCream);
                RoundLine(new Vector2(c.x - s, c.y + s), new Vector2(c.x + s, c.y - s), t, kCream);
            }
            else if (pos == 1) Rl.DrawRing(c, r * 0.44f - t * 0.5f, r * 0.44f + t * 0.5f, 0.0f, 360.0f, 40, kCream);
            else if (pos == 2)
            {
                float s = r * 0.38f;
                Vector2 a = new Vector2(c.x - s, c.y - s), b = new Vector2(c.x + s, c.y - s), d = new Vector2(c.x + s, c.y + s), e = new Vector2(c.x - s, c.y + s);
                RoundLine(a, b, t, kCream);
                RoundLine(b, d, t, kCream);
                RoundLine(d, e, t, kCream);
                RoundLine(e, a, t, kCream);
            }
            else
            {
                Vector2 a = new Vector2(c.x, c.y - r * 0.48f), b = new Vector2(c.x + r * 0.47f, c.y + r * 0.33f), d = new Vector2(c.x - r * 0.47f, c.y + r * 0.33f);
                RoundLine(a, b, t, kCream);
                RoundLine(b, d, t, kCream);
                RoundLine(d, a, t, kCream);
            }
        }

        static readonly string[,] kShoulderText = { { "LB", "RB", "LT", "RT" }, { "L1", "R1", "L2", "R2" }, { "L", "R", "ZL", "ZR" } };
        static string ShoulderText(Controls.PadButton b, Controls.PadFamily f) => kShoulderText[(int)f, b - Controls.PadButton.LB];
        static float ShoulderWidth(Controls.PadButton b, float h, Controls.PadFamily f) =>
            MathF.Max(h * 1.45f, Common.TextWidth(ShoulderText(b, f), h * 0.52f) + h * 0.7f);

        // A trigger is the taller, rounder box; a bumper the flatter one.
        static void Shoulder(Controls.PadButton b, float x, float y, float h, Controls.PadFamily f)
        {
            float w = ShoulderWidth(b, h, f), t = MathF.Max(1.4f, h * 0.06f);
            bool trigger = b == Controls.PadButton.LT || b == Controls.PadButton.RT;
            if (trigger) OutlineBox(new Rect(x, y, w, h), h * 0.45f, t, kCream);
            else OutlineBox(new Rect(x, y + h * 0.12f, w, h * 0.76f), h * 0.22f, t, kCream);
            Centred(ShoulderText(b, f), new Vector2(x + w * 0.5f, y + h * (trigger ? 0.53f : 0.49f)), h * 0.5f, kCream);
        }

        // Start (or Back): a small capsule on a PlayStation pad, a ring on the others.
        static void StartGlyph(float x, float y, float h, Controls.PadFamily f, bool back = false)
        {
            float cy = y + h * 0.5f;
            bool ps = f == Controls.PadFamily.PlayStation, nintendo = f == Controls.PadFamily.Nintendo;
            float t = MathF.Max(1.5f, h * 0.075f);
            if (ps) OutlineBox(new Rect(x, cy - h * 0.3f, h * 1.1f, h * 0.6f), h * 0.3f, MathF.Max(1.4f, h * 0.06f), kCream);
            else Rl.DrawRing(new Vector2(x + h * 0.45f, cy), h * 0.42f - MathF.Max(1.4f, h * 0.05f), h * 0.42f, 0.0f, 360.0f, 40, kCream);
            var c = new Vector2(x + (ps ? h * 0.55f : h * 0.45f), cy);
            if (nintendo)
            {
                RoundLine(new Vector2(c.x - h * 0.17f, c.y), new Vector2(c.x + h * 0.17f, c.y), t * 1.3f, kCream);
                if (!back) RoundLine(new Vector2(c.x, c.y - h * 0.17f), new Vector2(c.x, c.y + h * 0.17f), t * 1.3f, kCream);
            }
            else if (back)
            {
                Rl.DrawRectangleLinesEx(c.x - h * 0.17f, c.y - h * 0.15f, h * 0.22f, h * 0.18f, t * 0.8f, kCream);
                Rl.DrawRectangleLinesEx(c.x - h * 0.05f, c.y - h * 0.03f, h * 0.22f, h * 0.18f, t * 0.8f, kCream);
            }
            else
                for (int i = -1; i <= 1; ++i)
                    RoundLine(new Vector2(c.x - h * 0.15f, c.y + i * h * 0.12f), new Vector2(c.x + h * 0.15f, c.y + i * h * 0.12f), t, kCream);
        }

        public static float PadGlyphWidth(Controls.PadButton b, float h, Controls.PadFamily f) => b switch
        {
            Controls.PadButton.None => 0.0f,
            Controls.PadButton.LB or Controls.PadButton.RB or Controls.PadButton.LT or Controls.PadButton.RT => ShoulderWidth(b, h, f),
            Controls.PadButton.Start or Controls.PadButton.Back => f == Controls.PadFamily.PlayStation ? h * 1.1f : h * 0.9f,
            _ => h,
        };

        // shortcut: no stick or d-pad glyph until a screen shows one (P4)
        public static float PadGlyph(Controls.PadButton b, float x, float y, float h, Controls.PadFamily f)
        {
            var c = new Vector2(x + h * 0.5f, y + h * 0.5f);
            float r = h * 0.48f;
            switch (b)
            {
                case Controls.PadButton.A: FaceButton(0, c, r, f); break;
                case Controls.PadButton.B: FaceButton(1, c, r, f); break;
                case Controls.PadButton.X: FaceButton(2, c, r, f); break;
                case Controls.PadButton.Y: FaceButton(3, c, r, f); break;
                case Controls.PadButton.LB: case Controls.PadButton.RB: case Controls.PadButton.LT: case Controls.PadButton.RT: Shoulder(b, x, y, h, f); break;
                case Controls.PadButton.Start: StartGlyph(x, y, h, f); break;
                case Controls.PadButton.Back: StartGlyph(x, y, h, f, true); break;
            }
            return PadGlyphWidth(b, h, f);
        }

        // The key or the pad button a device plays an action with.
        public static float ActionPromptWidth(int dev, Controls.Action a, float h) => dev >= Controls.kPad1
            ? PadGlyphWidth(Controls.PadButtonFor(dev, a), h, Controls.DeviceFamily(dev)) : KeycapWidth(Controls.KeyName(Controls.KeyFor(dev, a)), h);

        public static float ActionPrompt(int dev, Controls.Action a, float x, float y, float h, bool lit = false)
        {
            if (dev < Controls.kPad1) return Keycap(Controls.KeyName(Controls.KeyFor(dev, a)), x, y, h, lit);
            Controls.PadButton b = Controls.PadButtonFor(dev, a);
            Controls.PadFamily f = Controls.DeviceFamily(dev);
            if (lit) Glow(new Vector2(x + PadGlyphWidth(b, h, f) * 0.5f, y + h * 0.5f), h * 1.2f, kCream);
            return PadGlyph(b, x, y, h, f);
        }

        public static void DrawPortraitIn(Core.CharacterDef d, Vector2 center, float size, Rect box)
        {
            Rl.BeginScissorMode((int)box.x, (int)box.y, (int)box.width, (int)box.height);
            Render.DrawPortrait(d, center, size);
            Rl.EndScissorMode();
        }

        // render_body.cpp drawArtDisc: the face of the character's art in a disc, or the portrait without art.
        // shortcut: only the three real fighters' art is framed (kArtFaces), the others get their portrait; add a face per art when one ships.
        static readonly Vector2[] discPts = new Vector2[40], discUv = new Vector2[40], fanQ = new Vector2[4], fanUv = new Vector2[4];
        public static void DrawArtDisc(Core.CharacterDef d, Vector2 center, float radius)
        {
            const float kSpan = 1.1f;
            if (!(d.id is "h01" or "h02" or "h03") || !StageArt.PictureSize(d.id + "_art", out float w, out float h) || w <= 0.0f || h <= 0.0f)
            {
                Render.DrawPortraitDisc(d, center, radius);
                return;
            }
            float k = 2.0f * radius / (kSpan * w);
            var at = new Vector2(center.x, center.y + 0.08f * kSpan * w * k);
            var face = d.id == "h02" ? new Vector2(0.62f * w, 0.40f * h) : d.id == "h03" ? new Vector2(0.55f * w, 0.36f * h) : new Vector2(0.72f * w, 0.51f * h);
            for (int i = 0; i < 40; ++i)
            {
                float a = i * MathF.PI * 2.0f / 40.0f;
                discPts[i] = new Vector2(center.x + MathF.Cos(a) * radius, center.y + MathF.Sin(a) * radius);
                Vector2 src = face + (discPts[i] - at) / k;
                discUv[i] = new Vector2(src.x / w, src.y / h);
            }
            Texture tex = StageArt.Picture(d.id + "_art");
            for (int i = 1; i + 1 < 40; ++i)
            {
                fanQ[0] = discPts[0]; fanQ[1] = discPts[i]; fanQ[2] = fanQ[3] = discPts[i + 1];
                fanUv[0] = discUv[0]; fanUv[1] = discUv[i]; fanUv[2] = fanUv[3] = discUv[i + 1];
                Rl.TexQuad(tex, fanQ, fanUv, Rl.WHITE);
            }
        }
    }
}
