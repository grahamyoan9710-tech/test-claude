using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // How a weapon comes into the fight (yoyo, 28 Dec): the sky is cut open, the weapon shoots down in flames and stays
    // planted, its button shows above it, fire climbs round it while the button is held, then it bursts into light and
    // flies to the hand. Pictures only: the match drops it slowly, from higher up; here the sky opens kSky frames before
    // it lands, so it strikes on the same frame. The state follows the items, not the events: online, a rollback can lose
    // or repeat an event. Sheets: tools/blender/ult_drop_vfx.py. An icon is drawn point at the
    // bottom left, hilt at the top right; one without a blade (the talismans) hangs above the floor instead.
    public sealed class WeaponDrops
    {
        const int kSky = 26, kFall = 11, kFly = 14;  // frames from the cut to the landing; the weapon leaves the cut; its flight to the hand
        const float kLength = 82.0f, kLeanPlanted = 13.0f * kPi / 180.0f, kSunk = 7.0f;  // world units; how it stands in the floor
        internal const float kPx = 170.0f / 150.0f;  // world units per pixel of the sheets (150 px per fighter height)
        const float kDrop = kPx * 0.5f;  // the sheets round a weapon, drawn for one twice as long (yoyo, 29 Dec: much smaller)

        sealed class Drop
        {
            public Vec2 at;
            public int sky = -1, land = -1, near, hold, gone = -1, who = -1;  // frames since the cut, the landing, the taking; near: 0 .. 7
            public float glow, left = 1.0f;  // the hold's fire, 0 .. 1 (it dies down when the button is let go); 0: nobody took it, it goes
            public bool here, held, slip;  // slip: its moving platform went away from under it, it falls to the next floor
        }
        readonly Dictionary<int, Drop> drops = new Dictionary<int, Drop>();  // by character * 2 + slot: never two of the same on the stage
        readonly List<int> dead = new List<int>();

        internal static float Ease(float x) { x = 1.0f - Clampf(x, 0.0f, 1.0f); return 1.0f - x * x * x; }

        // Frames until the match lands it, falling as Match.UpdateItems does; a large number with no platform under it.
        public static int FramesToLand(Match m, WeaponItem it, out float floor)
        {
            floor = float.MaxValue;
            foreach (var p in m.platforms)
                if (it.pos.x >= p.rect.Left() && it.pos.x <= p.rect.Right() && p.rect.Top() >= it.pos.y - 6.0f) floor = Minf(floor, p.rect.Top());
            if (floor == float.MaxValue) { floor = it.pos.y; return 9999; }
            int n = 0;
            for (float y = it.pos.y, v = it.vel.y; y + v + 2.0f < floor; y += v, ++n) v = Minf(Match.kItemMaxFall, v + Match.kItemGravity);
            return n;
        }

        static bool Over(Fighter f, WeaponItem it) => CircleRect(new Vec2(it.pos.x, it.pos.y - 18.0f), 34.0f, f.Hurtbox());  // Match.UpdateItems' reach

        // The closest fighter that can take it (both can, in a mirror match).
        static Fighter Owner(Match m, int key, Vec2 at)
        {
            Fighter best = null;
            foreach (var f in m.fighters)
                if (f.Active() && f.charIndex == key / 2 && ((f.weapons >> (key & 1)) & 1) == 0 &&
                    (best == null || (f.pos - at).Len2() < (best.pos - at).Len2())) best = f;
            return best;
        }

        public void Update(Match m, Fx fx)  // once per frame of the fight
        {
            foreach (var d in drops.Values) d.here = false;
            foreach (var it in m.items)
            {
                int key = it.character * 2 + (it.slot & 1);
                if (!drops.TryGetValue(key, out var d) || d.gone >= 0) drops[key] = d = new Drop();
                d.here = true;
                d.at = it.pos;
                var def = Roster.All()[it.character];
                if (d.land >= 0 && !it.grounded) (d.land, d.slip) = (-1, true);
                if (d.land >= 0) ++d.land;
                else if (it.grounded)
                {
                    d.land = 0;
                    fx.Fire("pfx_drop_land", it.pos, kDrop, def, true);
                    fx.Fire("pfx_drop_land_front", it.pos, kDrop, def, false);
                    fx.Shake(11.0f);
                    Audio.Play(Sfx.ImpactBoom, 0.5f, 1.2f);
                }
                else if (!d.slip)
                {
                    int sky = kSky - 1 - FramesToLand(m, it, out float floor);
                    if (sky >= 0 && d.sky < 0) Audio.Play(Sfx.WeaponPickup, 0.4f, 0.7f);
                    if (sky >= kFall && d.sky < kFall) Audio.Play(Sfx.Swing, 0.5f, 0.7f);
                    d.sky = Math.Max(d.sky, sky);
                    if (d.sky >= 0) d.at.y = floor;
                }
                d.held = it.hold > d.hold;
                if (d.held && d.glow <= 0.0f) Audio.Play(Sfx.HitFire, 0.35f, 0.8f);
                d.glow = Clampf(d.glow + (d.held ? 1.0f / 6.0f : -0.1f), 0.0f, 1.0f);
                d.hold = it.hold;
                d.left = Minf(1.0f, it.life / 20.0f);
                var owner = Owner(m, key, it.pos);
                d.near = Math.Clamp(d.near + (d.land >= 0 && owner != null && Over(owner, it) ? 1 : -1), 0, 7);
            }
            foreach (var (key, d) in drops)
            {
                if (d.here) continue;
                if (d.gone >= 0) ++d.gone;
                else if ((d.land >= 0 || d.slip) && d.hold >= Match.kPickupFrames - 3)  // the hold was complete on the next frame (online may skip some)
                {
                    foreach (var f in m.fighters)
                        if (f.charIndex == key / 2 && ((f.weapons >> (key & 1)) & 1) != 0 && (d.who < 0 || (f.pos - d.at).Len2() < (m.fighters[d.who].pos - d.at).Len2())) d.who = f.id;
                    if (d.who >= 0)
                    {
                        d.gone = 0;
                        fx.Fire("pfx_drop_take", d.at + new Vec2(8.5f, -31.5f), kPx * 0.5f, Roster.All()[key / 2], false);  // smaller than drawn: it must not hide the fighter
                        fx.Shake(5.0f);
                        fx.Unname(Roster.All()[key / 2].weapons[key & 1].name);
                    }
                }
                if (d.gone < 0 || d.gone > 16) dead.Add(key);
            }
            foreach (int key in dead) drops.Remove(key);
            dead.Clear();
        }

        static Vector2 V(Vec2 v) => new Vector2(v.x, v.y);
        static readonly Vector2[] q = new Vector2[4], uv = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };

        static bool HasBlade(int key) => Roster.All()[key / 2].weapons[key & 1].blade > 0.0f;

        // The weapon's icon, its point at tip, leaning to the right by lean; white: how much it is light.
        static void DrawWeapon(int key, Vector2 tip, float lean, float length, float white, float alpha = 1.0f)
        {
            string name = Roster.All()[key / 2].id + ((key & 1) != 0 ? "_icon_b" : "_icon_a");
            if (!StageArt.PictureSize(name, out float w, out float h) || w <= 0.0f || h <= 0.0f) return;
            bool blade = HasBlade(key);
            float k = length * (blade ? 1.0f : 0.75f) / MathF.Sqrt(w * w + h * h), a = blade ? lean - MathF.Atan2(0.86f * w, h) : 0.0f, c = MathF.Cos(a), s = MathF.Sin(a);
            Vector2 P(float x, float y)
            {
                float lx = (x - (blade ? 0.03f : 0.5f) * w) * k, ly = (y - 0.985f * h) * k;
                return new Vector2(tip.x + lx * c - ly * s, tip.y + lx * s + ly * c);
            }
            (q[0], q[1], q[2], q[3]) = (P(0, 0), P(w, 0), P(w, h), P(0, h));
            if (white > 0.0f) Rl.BeginTint(new Color32(255, 245, 230, 255), Minf(1.0f, white));
            Rl.TexQuad(StageArt.Picture(name), q, uv, Rl.WithAlpha(Rl.WHITE, alpha));
            if (white > 0.0f) Rl.EndTint();
        }

        // Behind the fighters.
        public void DrawBack(Match m, Rl.Camera2D cam)
        {
            foreach (var (key, d) in drops)
            {
                var def = Roster.All()[key / 2];
                Vector2 at = V(d.at), sky = at - new Vector2(0.0f, 300.0f);
                int since = d.land >= 0 ? kSky + d.land : d.sky;
                float hold = Minf(1.0f, d.hold / (float)Match.kPickupFrames);
                Ui.BeginFire(def);
                if (d.sky >= 0 && since < 32 && !d.slip) FxArt.DrawFrame("pfx_drop_tear", since / 2, sky, kDrop);
                if (d.land >= 0)
                {
                    float a = Ease((d.land - 12) / 20.0f) * (1.0f - Ease(d.gone / 6.0f)) * (1.0f - 0.35f * hold * d.glow) * d.left;
                    FxArt.DrawFrame("pfx_drop_planted", m.frame / 2 % 30, at, kDrop, 0.0f, false, a);
                    if (d.gone < 0) FxArt.DrawFrame("pfx_drop_hold", (int)(hold * 31.0f), at, kDrop, 0.0f, false, d.glow);
                }
                else if (d.sky >= kFall)
                {
                    float u = (d.sky - kFall) / (float)(kSky - kFall);
                    if (!d.slip) at.y = Lerpf(sky.y, at.y, MathF.Pow(u, 1.25f));
                    FxArt.DrawFrame("pfx_drop_comet", m.frame / 2 % 12, at, kDrop, 0.0f, false, Minf(1.0f, u * 7.0f));
                }
                Ui.EndFire();
                if (d.gone >= 0) continue;
                if (d.land < 0)
                {
                    if (d.sky >= kFall) DrawWeapon(key, at, 0.0f, kLength, 0.65f);
                    continue;
                }
                if (Blinked(m, key)) continue;
                float ring = 5.0f * kPi / 180.0f * MathF.Exp(-d.land / 7.0f) * MathF.Sin(d.land * 1.5f);  // it still quivers from the blow
                float floor = Rl.GetWorldToScreen2D(at, cam).y + 2.0f * cam.zoom;
                Rl.BeginClip(-1e4f, -1e4f, 1e4f, floor);  // the point is in the floor
                at.y += HasBlade(key) ? kSunk : -9.0f + 4.0f * MathF.Sin(m.frame * 0.05f);
                DrawWeapon(key, at, kLeanPlanted + ring, kLength, Maxf(0.75f * Maxf(0.0f, 1.0f - d.land / 14.0f), 0.55f * hold * hold * d.glow));
                Rl.EndClip();
            }
        }

        static bool Blinked(Match m, int key)  // about to vanish: nobody took it
        {
            foreach (var it in m.items)
                if (it.character * 2 + (it.slot & 1) == key) return it.life < 120 && it.life / 6 % 2 == 0;
            return false;
        }

        // Before the fighters: the fire's front, and the taken weapon, all light, flying to the hand.
        public void DrawFront(Match m)
        {
            foreach (var (key, d) in drops)
            {
                if (d.gone < 0 && d.glow > 0.0f)
                {
                    Ui.BeginFire(Roster.All()[key / 2]);
                    FxArt.DrawFrame("pfx_drop_hold_front", (int)(Minf(1.0f, d.hold / (float)Match.kPickupFrames) * 31.0f), V(d.at), kDrop, 0.0f, false, d.glow);
                    Ui.EndFire();
                }
                if (d.gone < 0 || d.gone >= kFly || d.who >= m.fighters.Count) continue;
                var f = m.fighters[d.who];
                float u = Ease(d.gone / 12.0f), len = kLength * (1.0f - 0.1f * u), h = f.def.height / 170.0f;
                Vector2 from = V(d.at) + new Vector2(8.5f, -31.5f), hand = V(f.pos) + new Vector2(26.0f * f.facing, -74.0f) * h;
                Vector2 p = Vector2.Lerp(from, hand, u) - new Vector2(0.0f, 27.0f * MathF.Sin(u * kPi));
                DrawWeapon(key, p + new Vector2(-0.14f, 0.41f) * len, kLeanPlanted + 1.2f * u, len, 1.0f, 1.0f - Maxf(0.0f, (d.gone - 9) / 5.0f));
            }
        }

        // On the screen, above each planted weapon: its owner's face and its name; the button and the katana that lights up
        // as it is held show once its owner stands on it. deviceOf: what a fighter plays with here, -1 for a CPU or online.
        public void DrawPrompts(Match m, Rl.Camera2D cam, Func<Fighter, int> deviceOf)
        {
            foreach (var (key, d) in drops)
            {
                bool taken = d.gone >= 0;
                if (d.land < 16 || d.gone >= 16) continue;
                var f = taken ? m.fighters[d.who] : Owner(m, key, d.at);
                int dev = f != null ? deviceOf(f) : -1;
                float left = taken ? 1.0f - Ease((d.gone - 6) / 8.0f) : d.left, y = d.at.y - 98.0f;
                float near = dev >= 0 ? Ease(d.near / 7.0f) : d.glow;  // nothing to press for a CPU: its hold only
                if (f != null && near > 0.0f && MathF.Abs(f.pos.x - d.at.x) < 90.0f) y = Lerpf(y, Minf(y, Render.TagTop(m, f.id) - 4.0f), near);  // over the « J1 »
                Vector2 foot = Rl.GetWorldToScreen2D(new Vector2(d.at.x + 12.0f, y), cam);
                float s = 1.25f * Clampf(cam.zoom, 0.72f, 1.0f) * (0.8f + 0.2f * Ease((d.land - 16) / 8.0f));
                foot = new Vector2(Clampf(foot.x, 150.0f * s, Rl.kScreenW - 150.0f * s), Maxf(foot.y + 3.0f * MathF.Sin(m.frame * 0.09f), (45.0f + 80.0f * near) * s));
                Rl.PushMatrix(Matrix4x4.TRS(new Vector3(foot.x, foot.y, 0.0f), Quaternion.identity, new Vector3(s, s, 1.0f)));
                var def = Roster.All()[key / 2];
                if (BeginFaded(left * Ease((d.land - 16) / 8.0f)))
                {
                    Ui.WeaponPlate(def, def.weapons[key & 1].name, -26.0f - 6.0f * near);
                    EndFaded();
                }
                if (BeginFaded(left * near))
                {
                    Ui.HoldBlade(def, new Vector2(-52.0f, -62.0f), taken ? 1.0f : d.hold / (float)Match.kPickupFrames, m.frame, taken ? d.gone / 9.0f : -1.0f);
                    if (dev >= 0) Ui.HoldButton(def, dev, new Vector2(-65.0f, -66.0f), taken || d.held, 0.5f + 0.5f * MathF.Sin(m.frame * 0.35f));
                    EndFaded();
                }
                Rl.PopMatrix();
            }
        }

        // Many shapes faded as one picture; false: nothing to see.
        static float faded;
        static bool BeginFaded(float alpha)
        {
            faded = alpha;
            if (alpha > 0.01f && alpha < 0.99f) Rl.BeginLayer();
            return alpha > 0.01f;
        }

        static void EndFaded()
        {
            if (faded < 0.99f) Rl.EndLayer(faded);
        }
    }

    public static partial class Ui
    {
        // The Blender fire (the ultimate, the falling weapons) is painted in Hakuen's crimson and gold; between these two, its
        // crimson turns into the fighter's colour and its gold into a pale one, its white stays white (Rl.BeginPalette).
        internal static (Color32 main, Color32 pale) FireColors(CharacterDef d)
        {
            if (d.hero == Hero.H01) return (new Color32(232, 28, 40, 255), new Color32(255, 196, 96, 255));
            if (d.id == "h02") return (new Color32(4, 226, 132, 255), new Color32(168, 255, 216, 255));  // the jade of her own effects (FxH02)
            Color.RGBToHSV(AuraColor(d.hero), out float h, out _, out _);
            return (Color.HSVToRGB(h, 0.97f, 0.92f), Color.HSVToRGB(h, 0.35f, 1.0f));
        }

        public static void BeginFire(CharacterDef d)
        {
            if (d.hero == Hero.H01) return;
            var (main, pale) = FireColors(d);
            Rl.BeginPalette(main, pale);
        }

        public static void EndFire() => Rl.EndPalette();

        // The weapon's name on a leaning night plate, its owner's face at the left; centred on x 0, its top at y.
        public static void WeaponPlate(CharacterDef d, string name, float y)
        {
            const float kH = 20.0f, kEm = 11.5f, kSpace = 0.12f, k = kLean;
            name = name.ToUpperInvariant();
            var main = FireColors(d).main;
            var tex = StageArt.Picture(d.id + "_portrait");
            float face = tex != null ? 22.0f : 0.0f, w = BigWidth(name, kEm, Face.Wide, kSpace) + 20.0f + face, x = -0.5f * w;
            void Box(float x0, float y0, float x1, float y1, Color32 c) =>  // leaning, its foot at x0 .. x1
                Rl.Quad(new Vector2(x0 + k * (y1 - y0), y0), new Vector2(x1 + k * (y1 - y0), y0), new Vector2(x1, y1), new Vector2(x0, y1), c);
            Box(x - 2.0f, y - 2.0f, x + w + 2.0f, y + kH + 2.0f, Rl.WithAlpha(kNight, 0.55f));
            Box(x, y, x + w, y + kH, Rl.WithAlpha(kNight, 0.92f));
            Box(x, y, x + 3.0f, y + kH, main);
            Box(x + 3.0f, y + kH - 1.4f, x + w, y + kH, Rl.WithAlpha(kSilver, 0.75f));
            if (tex != null)
            {
                Box(x + 2.4f, y - 7.6f, x + 5.6f + face, y + kH, kSilver);
                Box(x + 4.0f, y - 6.0f, x + 4.0f + face, y + kH, Shade(main, 0.45f));
                const float kSide = 38.0f, kUp = 26.0f;
                float tall = kSide * tex.height / tex.width;
                var q = new[] { new Vector2(x + 4.0f + k * kUp, y - 6.0f), new Vector2(x + 4.0f + face + k * kUp, y - 6.0f), new Vector2(x + 4.0f + face, y + kH), new Vector2(x + 4.0f, y + kH) };
                Rl.TexQuad(tex, q, Array.ConvertAll(q, p => new Vector2((p.x - x + 2.0f) / kSide, (p.y - y + 9.0f) / tall)), Rl.WHITE);
            }
            Big(name, x + 12.0f + face + k * 8.0f, y + kH * 0.5f - 0.5f * kEm, kEm, Face.Wide, Rl.WHITE, 1.0f, kSpace, 0.0f, kNight);
        }

        // The button to hold, its right edge at c: the pad's own outline, or a cut plate for a key; it fills when pressed.
        public static void HoldButton(CharacterDef d, int dev, Vector2 c, bool pressed, float beat)
        {
            const float r = 17.0f;
            var main = FireColors(d).main;
            Color32 face = pressed ? main : new Color32(16, 18, 38, 255);
            if (pressed) c.y += 1.5f;
            if (dev >= Controls.kPad1)
            {
                Controls.PadButton b = Controls.PadButtonFor(Controls.Action.Weapon);
                Controls.PadFamily f = Controls.DeviceFamily(dev);
                float w = PadGlyphWidth(b, 2.0f * r, f);
                Glow(new Vector2(c.x - 0.5f * w, c.y), 1.7f * r, Rl.WithAlpha(main, pressed ? 0.9f : 0.3f + 0.4f * beat));
                var box = new UnityEngine.Rect(c.x - w, c.y - r, w, 2.0f * r);
                RoundRect(Grow(box, 2.5f), r + 2.5f, kNight, kNight);
                RoundRect(box, r, face, face);
                PadGlyph(b, c.x - w, c.y - r, 2.0f * r, f);
                return;
            }
            string label = Controls.KeyName(Controls.KeyFor(dev, Controls.Action.Weapon));
            float em = label.Length > 1 ? 17.0f : 27.0f, tw = BigWidth(label, em, Face.Cond), hw = Maxf(r, 0.5f * tw + 8.0f);
            c.x -= hw;
            void Plate(float g, Color32 col)  // two corners cut
            {
                const float cut = 5.0f;
                float x0 = c.x - hw - g, x1 = c.x + hw + g, y0 = c.y - r - g, y1 = c.y + r + g;
                Rl.Quad(new Vector2(x0, y0 + cut), new Vector2(x0 + cut, y0), new Vector2(x1, y0), new Vector2(x1, y1 - cut), col);
                Rl.Quad(new Vector2(x0, y0 + cut), new Vector2(x1, y1 - cut), new Vector2(x1 - cut, y1), new Vector2(x0, y1), col);
            }
            Glow(c, 1.7f * hw, Rl.WithAlpha(main, pressed ? 0.9f : 0.3f + 0.4f * beat));
            Plate(3.2f, kNight);
            Plate(1.8f, kSilver);
            Plate(0.0f, face);
            Big(label, c.x - 0.5f * tw, c.y - 0.5f * em, em, Face.Cond, Rl.WHITE, 1.0f, 0.0f, 0.0f, kNight);
        }

        // yoyo's pick (28 Dec): a katana that lights up from its guard, at `at`, to its tip as p goes 0 .. 1; done 0 .. 1: a cut
        // of light through it once it is full.
        public static void HoldBlade(CharacterDef d, Vector2 at, float p, int t, float done = -1.0f)
        {
            const float kL = 150.0f, kW = 4.6f;
            var (main, pale) = FireColors(d);
            p = Clampf(p, 0.0f, 1.0f);
            (Vector2 top, Vector2 bot) Edge(float u)
            {
                float b = -9.0f * u * u, tip = Clampf((u - 0.86f) / 0.14f, 0.0f, 1.0f);
                return (at + new Vector2(u * kL, b - kW * (1.0f - 0.96f * MathF.Pow(tip, 1.6f))), at + new Vector2(u * kL, b + kW - 1.6f * MathF.Pow(tip, 1.5f)));
            }
            void Body(float u0, float u1, float up, float down, Color32 c)  // the blade from u0 to u1, its edges moved out by up and down
            {
                const int n = 24;
                var (a, b) = Edge(u0);
                for (int i = 1; i <= n && u1 > u0; ++i)
                {
                    var (a1, b1) = Edge(Lerpf(u0, u1, i / (float)n));
                    Vector2 U = new Vector2(0.0f, up), D = new Vector2(0.0f, down);
                    Rl.Quad(a - U, a1 - U, b1 + D, b + D, c);
                    (a, b) = (a1, b1);
                }
            }
            Body(-0.01f, 1.02f, 2.4f, 2.4f, Rl.WithAlpha(kNight, 0.9f));
            Body(0.0f, 1.0f, 0.0f, 0.0f, new Color32(54, 60, 86, 255));
            Body(0.0f, 0.97f, 0.0f, -7.8f, Rl.WithAlpha(kSilver, 0.55f));
            Rl.DrawRectangleRec(at.x - 4.6f, at.y - 11.5f, 9.0f, 22.5f, kNight);
            Rl.DrawRectangleRec(at.x - 2.8f, at.y - 9.7f, 5.4f, 18.9f, new Color32(232, 176, 64, 255));
            var was = Rl.CurrentBlend;
            if (p > 0.0f)
            {
                Rl.BeginBlendMode(Rl.Blend.Additive);
                foreach (var (g, a) in kBladeGlow) Body(0.0f, p, g, g, Rl.WithAlpha(main, a));
                Rl.BeginBlendMode(was);
                Body(0.0f, p, 0.0f, 0.0f, main);
                Body(0.0f, p, -2.2f, -1.4f, pale);
                Body(Maxf(0.0f, p - 0.22f), p, -3.0f, -2.2f, Rl.WHITE);
                var head = at + new Vector2(p * kL, -9.0f * p * p);
                float r = 12.0f + 2.5f * MathF.Sin(t * 1.3f);
                Glow(head, 1.4f * r, Rl.WithAlpha(pale, 0.8f));
                Spark(head, r, 0.1f, Rl.WHITE, 0.11f);
            }
            if (done < 0.0f || done >= 1.0f) return;
            float len = 95.0f * WeaponDrops.Ease(done), thick = 5.0f * (1.0f - done);
            Vector2 mid = at + new Vector2(62.0f, -6.0f), along = new Vector2(0.94f, -0.34f), across = new Vector2(0.34f, 0.94f);
            Rl.Quad(mid - along * len, mid + across * thick, mid + along * len, mid - across * thick, Rl.WithAlpha(Rl.WHITE, 1.0f - done * done));
        }
        static readonly (float grow, float alpha)[] kBladeGlow = { (7.0f, 0.10f), (4.0f, 0.18f), (2.0f, 0.30f) };
    }
}
