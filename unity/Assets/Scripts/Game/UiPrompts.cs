using System;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // ui.cpp: the shapes, the mouse and the key and pad prompts of the pause (and of the menus, P4).
    public static partial class Ui
    {
        public static readonly Color32 kNightUp = new Color32(7, 11, 34, 255), kDanger = new Color32(255, 154, 122, 255);
        static readonly Color32 kPlastic = new Color32(40, 48, 52, 255), kRim = new Color32(140, 158, 154, 255),
            kLight = new Color32(234, 230, 218, 255);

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
                p = new Vector2(p.x * Rl.kScreenW / Screen.width, (Screen.height - p.y) * Rl.kScreenH / Screen.height);
                if (p != phys || m.leftButton.wasPressedThisFrame) { mouse = p; PointerOwner = -1; arrowOn = uiFrames > 3; }
                phys = p;
                pressed = m.leftButton.wasPressedThisFrame;
            }
            if (UnityEngine.InputSystem.Keyboard.current is { } kb && kb.anyKey.wasPressedThisFrame) arrowOn = false;
            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < 8; ++i)
            {
                if (!menus || i >= pads.Count) { ringOn[i] = false; continue; }
                var g = pads[i];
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

        // The cursors of the approved design: a silver arrow for the mouse, a ring in the player's colour with its J tag for each pad.
        // Arrow 2 (Prestige): silver dart, Éclat band on its leading edge (the band is the dart clipped 4.5 px from that edge, x1.5).
        static readonly Vector2[] arrowPts = { new Vector2(0, 0), new Vector2(45, 33), new Vector2(24, 37.5f), new Vector2(9, 57) };
        static readonly Vector2[] bandPts = { new Vector2(0, 0), new Vector2(7.73f, 5.67f), new Vector2(14.67f, 49.63f), new Vector2(9, 57) };

        public static void DrawCursors()
        {
            if (!menus) return;
            for (int i = 0; i < 8; ++i)
            {
                if (!ringOn[i]) continue;
                Vector2 c = ring[i];
                // Ring A2 (Prestige): the white O of the logo, its star in the player's colour, one turn per 15.7 s.
                EllipseBand(c, 25.5f, 19.5f, 10.2f, kNight);
                EllipseBand(c, 25.5f, 19.5f, 4.8f, kSilver);
                float spin = Time.unscaledTime * (MathF.PI * 2.0f / 15.7f);
                Star(c, 11.6f, spin, kNight);
                Star(c, 9.75f, spin, Common.PortColor(i));
            }
            if (!arrowOn) return;
            Vector2 P(int k) => phys + arrowPts[k];
            Vector2 B(int k) => phys + bandPts[k];
            for (int k = 0; k < 4; ++k) { Rl.DrawLineEx(P(k), P((k + 1) % 4), 6.0f, kNight); Rl.DrawCircleV(P(k), 3.0f, kNight); }
            Rl.DrawTriangle(P(0), P(1), P(2), kSilver);
            Rl.DrawTriangle(P(0), P(2), P(3), kSilver);
            Rl.Quad(B(0), B(1), B(2), B(3), kBlue);
            Rl.DrawLineEx(phys + new Vector2(3, 9), phys + new Vector2(11.4f, 48), 1.35f, Rl.WithAlpha(kNight, 0.55f));
            for (int k = 0; k < 4; ++k) Rl.DrawLineEx(P(k), P((k + 1) % 4), 1.5f, kNight);
        }

        // An ellipse outline w thick, as 36 quads.
        static void EllipseBand(Vector2 c, float rx, float ry, float w, Color32 col)
        {
            Vector2 P(int k, float d) { float a = k * MathF.PI / 18.0f; return new Vector2(c.x + MathF.Cos(a) * (rx + d), c.y + MathF.Sin(a) * (ry + d)); }
            for (int k = 0; k < 36; ++k) Rl.Quad(P(k, w * 0.5f), P(k, -w * 0.5f), P(k + 1, -w * 0.5f), P(k + 1, w * 0.5f), col);
        }

        // The logo's 4-point star (tips r, waist r * 0.325), turned by rot radians.
        static void Star(Vector2 c, float r, float rot, Color32 col)
        {
            Vector2 At(float a, float d) => new Vector2(c.x + MathF.Cos(a + rot) * d, c.y + MathF.Sin(a + rot) * d);
            for (int k = 0; k < 4; ++k)
            {
                float a = k * MathF.PI * 0.5f;
                Rl.Quad(c, At(a - MathF.PI * 0.25f, r * 0.325f), At(a, r), At(a + MathF.PI * 0.25f, r * 0.325f), col);
            }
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

        static void DarkDisc(Vector2 c, float r) => DarkDisc(c, r, kPlastic);
        static void DarkDisc(Vector2 c, float r, Color32 body)
        {
            Rl.DrawCircleV(new Vector2(c.x, c.y + r * 0.16f), r, Shade(body, 0.45f));
            Rl.DrawCircleV(c, r, kRim);
            Rl.DrawCircleV(c, r - MathF.Max(1.2f, r * 0.1f), body);
        }

        static readonly Color32[] kXboxFace = { new Color32(82, 178, 60, 255), new Color32(228, 60, 56, 255), new Color32(46, 122, 232, 255),
                                                new Color32(240, 182, 28, 255) };

        // A face button where it sits on the pad: 0 bottom, 1 right, 2 left, 3 top.
        static void FaceButton(int pos, Vector2 c, float r, Controls.PadFamily f)
        {
            if (f == Controls.PadFamily.Xbox)
            {
                Color32 col = kXboxFace[pos];
                string letter = pos switch { 0 => "A", 1 => "B", 2 => "X", _ => "Y" };
                Rl.DrawCircleV(new Vector2(c.x, c.y + r * 0.16f), r, Shade(col, 0.45f));
                Rl.DrawCircleV(c, r, Shade(col, 0.8f));
                Rl.DrawCircleV(new Vector2(c.x, c.y - r * 0.07f), r * 0.9f, col);
                float size = r * 1.75f;
                Common.DrawTextOutlined(letter, c.x - Common.TextWidth(letter, size) * 0.5f, c.y + r * 0.02f - size * 0.5f, size, Rl.WHITE,
                                        Shade(col, 0.4f), MathF.Max(1.0f, r * 0.08f));
                return;
            }
            if (f == Controls.PadFamily.Nintendo)
            {
                DarkDisc(c, r, new Color32(56, 64, 68, 255));
                Centred(pos switch { 0 => "B", 1 => "A", 2 => "Y", _ => "X" }, new Vector2(c.x, c.y + r * 0.02f), r * 1.7f, kCream);
                return;
            }
            DarkDisc(c, r);
            float t = MathF.Max(1.6f, r * 0.17f);
            if (pos == 0)
            {
                var col = new Color32(124, 178, 242, 255);
                float s = r * 0.4f;
                RoundLine(new Vector2(c.x - s, c.y - s), new Vector2(c.x + s, c.y + s), t, col);
                RoundLine(new Vector2(c.x - s, c.y + s), new Vector2(c.x + s, c.y - s), t, col);
            }
            else if (pos == 1) Rl.DrawRing(c, r * 0.44f - t * 0.5f, r * 0.44f + t * 0.5f, 0.0f, 360.0f, 40, new Color32(255, 98, 106, 255));
            else if (pos == 2)
            {
                var col = new Color32(242, 130, 210, 255);
                float s = r * 0.38f;
                Vector2 a = new Vector2(c.x - s, c.y - s), b = new Vector2(c.x + s, c.y - s), d = new Vector2(c.x + s, c.y + s), e = new Vector2(c.x - s, c.y + s);
                RoundLine(a, b, t, col);
                RoundLine(b, d, t, col);
                RoundLine(d, e, t, col);
                RoundLine(e, a, t, col);
            }
            else
            {
                var col = new Color32(66, 218, 178, 255);
                Vector2 a = new Vector2(c.x, c.y - r * 0.48f), b = new Vector2(c.x + r * 0.47f, c.y + r * 0.33f), d = new Vector2(c.x - r * 0.47f, c.y + r * 0.33f);
                RoundLine(a, b, t, col);
                RoundLine(b, d, t, col);
                RoundLine(d, a, t, col);
            }
        }

        static readonly string[,] kShoulderText = { { "LB", "RB", "LT", "RT" }, { "L1", "R1", "L2", "R2" }, { "L", "R", "ZL", "ZR" } };
        static string ShoulderText(Controls.PadButton b, Controls.PadFamily f) => kShoulderText[(int)f, b - Controls.PadButton.LB];
        static float ShoulderWidth(Controls.PadButton b, float h, Controls.PadFamily f) =>
            MathF.Max(h * 1.45f, Common.TextWidth(ShoulderText(b, f), h * 0.52f) + h * 0.7f);

        static void Shoulder(Controls.PadButton b, float x, float y, float h, Controls.PadFamily f)
        {
            float w = ShoulderWidth(b, h, f);
            bool trigger = b == Controls.PadButton.LT || b == Controls.PadButton.RT;
            Color32 shadow = Shade(kLight, 0.5f);
            if (trigger)
            {
                Rounded(new Rect(x, y + 3.0f, w, h * 0.7f), 1.0f, shadow);
                Rounded(new Rect(x, y + h * 0.3f + 3.0f, w, h * 0.7f), 0.3f, shadow);
                Rounded(new Rect(x, y, w, h * 0.7f), 1.0f, kLight);
                Rounded(new Rect(x, y + h * 0.3f, w, h * 0.7f), 0.3f, kLight);
                Rounded(new Rect(x + w * 0.2f, y + h * 0.1f, w * 0.6f, h * 0.12f), 1.0f, Rl.WithAlpha(Rl.WHITE, 0.7f));
            }
            else
            {
                float top = y + h * 0.12f, hh = h * 0.76f;
                Rounded(new Rect(x, top + 3.0f, w, hh), 0.6f, shadow);
                Rounded(new Rect(x, top, w, hh), 0.6f, kLight);
                Rounded(new Rect(x + 3.0f, top + hh * 0.62f, w - 6.0f, hh * 0.3f), 1.0f, Shade(kLight, 0.86f));
            }
            Centred(ShoulderText(b, f), new Vector2(x + w * 0.5f, y + h * (trigger ? 0.56f : 0.47f)), h * 0.52f, kInk);
        }

        // Start (or Back): a small capsule on a PlayStation pad, a dark disc on the others.
        static void StartGlyph(float x, float y, float h, Controls.PadFamily f, bool back = false)
        {
            float cy = y + h * 0.5f;
            bool ps = f == Controls.PadFamily.PlayStation, nintendo = f == Controls.PadFamily.Nintendo;
            if (ps)
            {
                var r = new Rect(x, cy - h * 0.3f, h * 1.1f, h * 0.6f);
                Rounded(new Rect(r.x, r.y + 3.0f, r.width, r.height), 1.0f, Shade(kPlastic, 0.45f));
                Rounded(r, 1.0f, kRim);
                Rounded(Grow(r, -MathF.Max(1.2f, h * 0.05f)), 1.0f, kPlastic);
            }
            else DarkDisc(new Vector2(x + h * 0.45f, cy), h * 0.42f);
            var c = new Vector2(x + (ps ? h * 0.55f : h * 0.45f), cy);
            float t = MathF.Max(1.5f, h * 0.075f);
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
            ? PadGlyphWidth(Controls.PadButtonFor(a), h, Controls.DeviceFamily(dev)) : KeycapWidth(Controls.KeyName(Controls.KeyFor(dev, a)), h);

        public static float ActionPrompt(int dev, Controls.Action a, float x, float y, float h, bool lit = false)
        {
            if (dev < Controls.kPad1) return Keycap(Controls.KeyName(Controls.KeyFor(dev, a)), x, y, h, lit);
            Controls.PadButton b = Controls.PadButtonFor(a);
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
        // shortcut: only Hakuen's art is framed (kArtFaces), the others get their portrait; add a face per art when one ships.
        static readonly Vector2[] discPts = new Vector2[40], discUv = new Vector2[40], fanQ = new Vector2[4], fanUv = new Vector2[4];
        public static void DrawArtDisc(Core.CharacterDef d, Vector2 center, float radius)
        {
            const float kSpan = 1.1f;
            if (d.id != "h01" || !StageArt.PictureSize("h01_art", out float w, out float h) || w <= 0.0f || h <= 0.0f)
            {
                Render.DrawPortraitDisc(d, center, radius);
                return;
            }
            float k = 2.0f * radius / (kSpan * w);
            var at = new Vector2(center.x, center.y + 0.08f * kSpan * w * k);
            var face = new Vector2(0.72f * w, 0.51f * h);
            for (int i = 0; i < 40; ++i)
            {
                float a = i * MathF.PI * 2.0f / 40.0f;
                discPts[i] = new Vector2(center.x + MathF.Cos(a) * radius, center.y + MathF.Sin(a) * radius);
                Vector2 src = face + (discPts[i] - at) / k;
                discUv[i] = new Vector2(src.x / w, src.y / h);
            }
            Texture tex = StageArt.Picture("h01_art");
            for (int i = 1; i + 1 < 40; ++i)
            {
                fanQ[0] = discPts[0]; fanQ[1] = discPts[i]; fanQ[2] = fanQ[3] = discPts[i + 1];
                fanUv[0] = discUv[0]; fanUv[1] = discUv[i]; fanUv[2] = fanUv[3] = discUv[i + 1];
                Rl.TexQuad(tex, fanQ, fanUv, Rl.WHITE);
            }
        }
    }
}
