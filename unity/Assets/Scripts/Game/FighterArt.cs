using System;
using System.Collections.Generic;
using System.Globalization;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // src/game/fighter_art.cpp: the frame-by-frame clips generated for a fighter, listed in assets/sprites/sheets.txt.
    public static class FighterArt
    {
        public const int kSheetIdle = 0, kSheetWalk = 1, kSheetRun = 2, kSheetCrouch = 3, kSheetJumpSquat = 4,
            kSheetJump = 5, kSheetAirJump = 6, kSheetFall = 7, kSheetLand = 8, kSheetShield = 9, kSheetRoll = 10,
            kSheetSpotDodge = 11, kSheetAirDodge = 12, kSheetHurt = 13, kSheetTumble = 14, kSheetKnockdown = 15,
            kSheetGetUp = 16, kSheetHelpless = 17, kSheetLedge = 18, kSheetClimb = 19, kSheetHold = 20,
            kSheetGrabbed = 21, kSheetDizzy = 22, kSheetVictory = 23, kSheetDash = 24,
            kSheetMove0 = 25,                                     // + MoveId: one clip per move
            kSheetWeapon0 = kSheetMove0 + MoveId.MOVE_COUNT,      // + MoveId: the move done with weapon slot 0
            kSheetWeapon1 = kSheetWeapon0 + MoveId.MOVE_COUNT,    // ... with weapon slot 1
            kSheetWState0 = kSheetWeapon1 + MoveId.MOVE_COUNT,    // + state: the state while holding weapon slot 0
            kSheetWState1 = kSheetWState0 + kSheetMove0,          // ... weapon slot 1
            kSheetCount = kSheetWState1 + kSheetMove0;

        public sealed class Sheet  // a generated animation: frames side by side
        {
            public bool ok, loop;
            public Texture2D tex, glow;  // glow: a light laid over the frame, added
            public int frames, impact = -1, nImpacts;
            public int[] impacts = { -1, -1, -1, -1 };  // every blow's frame, in order (sheets.txt "7,22")
            public float fw, fh, ax, ay, pxPerH = 1;     // frame size, the feet, pixels per fighter height
            public float fps = 15.0f, drop;
            public int lastAir = -1;  // up specials: the last frame drawn in the air
        }

        sealed class Art
        {
            public readonly Sheet[] sheets = new Sheet[kSheetCount];
            public bool clips, clipsTried;  // at least one sheet; sheets loaded
            public Art() { for (int i = 0; i < kSheetCount; ++i) sheets[i] = new Sheet(); }
        }

        static readonly Art[] g_art = new Art[(int)Hero.Count];
        static string index;
        static string[] names;

        internal static string SpriteIndex() => index ??= Resources.Load<TextAsset>("Sprites/sheets").text;

        static string HeroKey(Hero h)
        {
            foreach (var c in Roster.All())
                if (c.hero == h) return c.id;
            return "";
        }

        public static string SheetName(int anim)
        {
            if (names == null)
            {
                string[] states = { "idle", "walk", "run", "crouch", "jumpsquat", "jump", "airjump", "fall", "land",
                    "shield", "roll", "spotdodge", "airdodge", "hurt", "tumble", "knockdown", "getup", "helpless",
                    "ledge", "climb", "hold", "grabbed", "dizzy", "victory", "dash" };
                string[] moves = { "jab", "jab2", "jab3", "ftilt", "utilt", "dtilt", "dashattack", "fsmash", "usmash",
                    "dsmash", "nair", "fair", "bair", "uair", "dair", "nspecial", "sspecial", "uspecial", "dspecial",
                    "grab", "pummel", "fthrow", "bthrow", "uthrow", "dthrow", "ledgeattack", "getupattack", "extra1",
                    "extra2", "extra3", "ultimate" };
                var n = new string[kSheetCount];
                for (int i = 0; i < kSheetMove0; ++i)
                {
                    n[i] = states[i];
                    n[kSheetWState0 + i] = "w0_" + states[i];
                    n[kSheetWState1 + i] = "w1_" + states[i];
                }
                for (int m = 0; m < MoveId.MOVE_COUNT; ++m)
                {
                    n[kSheetMove0 + m] = moves[m];
                    n[kSheetWeapon0 + m] = "w0_" + moves[m];
                    n[kSheetWeapon1 + m] = "w1_" + moves[m];
                }
                names = n;
            }
            return anim >= 0 && anim < kSheetCount ? names[anim] : "";
        }

        // The last frame whose feet are well off the ground (lifted more than 15 % of the height), -1 if none.
        static int LastAirFrame(Texture2D tex, int frames, int fw, float ay, float pxh)
        {
            Color32[] px = tex.GetPixels32();  // bottom-up: raylib's row y is row h - 1 - y
            int w = tex.width, h = tex.height, last = -1;
            for (int k = 0; k < frames; ++k)
            {
                int bottom = -1;
                for (int y = h - 1; y >= 0 && bottom < 0; --y)
                    for (int x = k * fw; x < (k + 1) * fw && x < w; ++x)
                        if (px[(h - 1 - y) * w + x].a > 0)
                        {
                            bottom = y;
                            break;
                        }
                if (bottom >= 0 && (float)(ay - bottom) > (float)(0.15f * pxh)) last = k;
            }
            return last;
        }

        static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        // "sheet <who> <anim> frames fw fh ax ay pxPerH loop [impacts] [fps] [drop]", as loadSheets' sscanf reads it.
        static void LoadSheets(Art A, string fighter)
        {
            foreach (string line in SpriteIndex().Split('\n'))
            {
                string[] t = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (t.Length < 10 || t[0] != "sheet" || t[1] != fighter) continue;
                int frames = int.Parse(t[3], CultureInfo.InvariantCulture), loop = int.Parse(t[9], CultureInfo.InvariantCulture);
                float fw = F(t[4]), fh = F(t[5]), ax = F(t[6]), ay = F(t[7]), pxh = F(t[8]);
                string impact = t.Length > 10 ? t[10] : "-1";
                float fps = t.Length > 11 ? F(t[11]) : 15.0f, drop = t.Length > 12 ? F(t[12]) : 0.0f;
                if (frames <= 0 || pxh <= 0.0f) continue;
                string anim = t[2];
                int id = Array.LastIndexOf(SheetNames(), anim);  // the last match, as loadSheets does
                if (id < 0) continue;
                string key = fighter + "_" + anim;
                var tex = Resources.Load<Texture2D>("Sprites/" + key);
                if (tex == null) continue;
                var S = A.sheets[id];
                S.lastAir = anim.Contains("uspecial") ? LastAirFrame(tex, frames, (int)fw, ay, pxh) : -1;
                S.tex = tex;  // mipmaps, trilinear and the -0.6 bias come from the import (SpriteImport.cs)
                S.frames = frames;
                S.fw = fw; S.fh = fh; S.ax = ax; S.ay = ay; S.pxPerH = pxh;
                S.loop = loop != 0;
                S.nImpacts = 0;
                foreach (string c in impact.Split(','))  // "7" or "7,22,30": increasing frames
                {
                    if (S.nImpacts == 4 || !int.TryParse(c, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) break;
                    if (v >= 0 && v < frames && (S.nImpacts == 0 || v > S.impacts[S.nImpacts - 1])) S.impacts[S.nImpacts++] = v;
                }
                S.impact = S.nImpacts > 0 ? S.impacts[0] : -1;
                S.glow = Resources.Load<Texture2D>("Sprites/" + key + "_glow");
                S.fps = fps > 0.0f ? fps : 15.0f;
                S.drop = drop;
                S.ok = true;
                A.clips = true;
            }
        }

        static string[] SheetNames()
        {
            SheetName(0);
            return names;
        }

        // The fighter's clips, loaded the first time they are needed.
        static Art ClipsOf(Hero h)
        {
            if ((int)h < 0 || (int)h >= g_art.Length) return null;
            var A = g_art[(int)h] ??= new Art();
            if (!A.clipsTried)
            {
                A.clipsTried = true;
                LoadSheets(A, HeroKey(h));
            }
            return A;
        }

        // The loading screen's: the fighter's clips now, not in his first fight.
        public static void Preload(Hero h) => ClipsOf(h);

        public static bool HasSheet(Hero h, int a)
        {
            var A = ClipsOf(h);
            return A != null && a >= 0 && a < kSheetCount && A.sheets[a].ok;
        }

        public static bool HasClips(Hero h)
        {
            if ((int)h < 0 || (int)h >= g_art.Length) return false;
            var A = g_art[(int)h];
            if (A != null && A.clipsTried) return A.clips;
            return SpriteIndex().Contains("sheet " + HeroKey(h) + " ");  // not loaded yet: listed is enough
        }

        static Sheet Ok(CharacterDef d, int a)
        {
            var A = ClipsOf(d.hero);
            return A != null && a >= 0 && a < kSheetCount && A.sheets[a].ok ? A.sheets[a] : null;
        }

        public static float SheetDrop(CharacterDef d, int a)
        {
            var S = Ok(d, a);
            return S == null ? 0.0f : (float)((float)(S.drop * d.height) / S.pxPerH);
        }

        // fighter_art.cpp pixelScale: world units per pixel of the fighter's clips
        public static float PixelScale(CharacterDef d)
        {
            var A = ClipsOf(d.hero);
            if (A != null) foreach (var S in A.sheets) if (S.ok) return d.height / S.pxPerH;
            return d.height / 170.0f;  // no clips: the effects' old scale
        }

        public static int SheetLastAir(CharacterDef d, int sheet) => Ok(d, sheet)?.lastAir ?? -1;
        public static int SheetFrames(CharacterDef d, int sheet) => Ok(d, sheet)?.frames ?? 0;
        // fighter_art.cpp clipInfo: a clip's frame count, frame size and speed; false when the fighter has no such sheet
        public static bool ClipInfo(CharacterDef d, int sheet, out int frames, out float fw, out float fh, out float fps)
        {
            var S = Ok(d, sheet);
            frames = S?.frames ?? 0; fw = S?.fw ?? 0.0f; fh = S?.fh ?? 0.0f; fps = S?.fps ?? 0.0f;
            return S != null;
        }
        public static float SheetHeight(CharacterDef d, int sheet) => Ok(d, sheet)?.fh ?? 0.0f;

        // fighter_art.cpp drawClipPx: a clip's frame, its top left at (x, y) on screen, each pixel `scale` px.
        // flip: facing left. shortcut: no tint, nothing on screen asks for one yet.
        public static void DrawClipPx(CharacterDef d, int anim, int frame, float x, float y, float scale, float alpha, bool flip = false)
        {
            var S = Ok(d, anim);
            if (S == null || alpha <= 0.0f) return;
            int i = ((frame % S.frames) + S.frames) % S.frames;
            x = MathF.Round(x, MidpointRounding.AwayFromZero);  // on the frame's own pixel grid (render scale 1)
            y = MathF.Round(y, MidpointRounding.AwayFromZero);
            var tex = Smooth(S.tex);  // its texels are 1/4 of the sheet's
            Rl.DrawTexturePro(tex, flip ? new UnityEngine.Rect((i + 1) * S.fw * 4, 0, -S.fw * 4, S.fh * 4) : new UnityEngine.Rect(i * S.fw * 4, 0, S.fw * 4, S.fh * 4),
                              new UnityEngine.Rect(x, y, (float)(S.fw * scale), (float)(S.fh * scale)), Rl.WithAlpha(Rl.WHITE, alpha));
        }

        // The menus show a clip 4 times its pixels, where the old game's point sampling looked blocky (yoyo, 15/12):
        // Scale2x twice (AdvMAME4x) rounds the stairs, the trilinear filter does the rest at any size.
        // shortcut: made on its first draw (a hitch of a few tens of ms), bake them at load if it shows.
        static readonly Dictionary<Texture2D, Texture2D> smooth = new Dictionary<Texture2D, Texture2D>();
        static Texture2D Smooth(Texture2D src)
        {
            if (smooth.TryGetValue(src, out var t)) return t;
            int w = src.width, h = src.height;
            var px = FxArt.PixelsOf(src);
            for (int k = 0; k < px.Length; ++k) if (px[k].a == 0) px[k] = default;  // one "empty" for the comparisons
            px = Scale2x(Scale2x(px, w, h), w * 2, h * 2);
            t = new Texture2D(w * 4, h * 4, TextureFormat.RGBA32, true, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(true, true);
            return smooth[src] = t;
        }

        // scale2x.it: each pixel becomes 4, a corner taking the neighbours' colour where two of them meet across it.
        public static Color32[] Scale2x(Color32[] p, int w, int h)
        {
            static bool Eq(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
            var o = new Color32[w * h * 4];
            for (int y = 0; y < h; ++y)
                for (int x = 0; x < w; ++x)
                {
                    Color32 P = p[y * w + x], A = p[Math.Max(y - 1, 0) * w + x], D = p[Math.Min(y + 1, h - 1) * w + x];
                    Color32 C = p[y * w + Math.Max(x - 1, 0)], B = p[y * w + Math.Min(x + 1, w - 1)];
                    int r0 = 2 * y * 2 * w + 2 * x, r1 = r0 + 2 * w;
                    o[r0] = Eq(C, A) && !Eq(C, D) && !Eq(A, B) ? A : P;
                    o[r0 + 1] = Eq(A, B) && !Eq(A, C) && !Eq(B, D) ? B : P;
                    o[r1] = Eq(D, C) && !Eq(D, B) && !Eq(C, A) ? C : P;
                    o[r1 + 1] = Eq(B, D) && !Eq(B, A) && !Eq(D, C) ? D : P;
                }
            return o;
        }

        // The clip's frame at pose.sheetT, each blow's frame held while its hitbox is out (sheetHitA..B).
        public static int ClipFrame(Sheet S, Pose pose)
        {
            if (S.loop && pose.sheetPhase >= 0.0f) return (int)MathF.Floor((float)(pose.sheetPhase * S.frames)) % S.frames;
            if (S.loop) return (int)MathF.Floor((float)(Maxf(0.0f, pose.sheetT) * S.fps)) % S.frames;
            float t = Clampf(pose.sheetT, 0.0f, 1.0f);
            int m = Math.Min(S.nImpacts, pose.sheetHits);
            if (m == 0) return Math.Clamp((int)(float)(t * S.frames), 0, S.frames - 1);
            int from = 0;
            float since = 0.0f;
            for (int i = 0; i < m; ++i)
            {
                float a = pose.sheetHitA[i], b = Maxf(a, pose.sheetHitB[i]);
                int k = S.impacts[i];
                if (t < a)
                {
                    int n = k - from;
                    if (n <= 0) return k;
                    return Math.Clamp(from + (int)(float)((float)((float)(t - since) / Maxf(1e-3f, (float)(a - since))) * n), from, k - 1);
                }
                if (t < b) return k;
                from = k + 1;
                since = b;
            }
            int rest = S.frames - from;
            if (rest <= 0) return S.frames - 1;
            return Math.Min(S.frames - 1, from + (int)(float)((float)((float)(t - since) / Maxf(1e-3f, (float)(1.0f - since))) * rest));
        }

        // In the air, an up special stops on its last airborne frame: its clip ends standing.
        static int SheetFrame(Sheet S, Pose pose)
        {
            int k = ClipFrame(S, pose);
            return pose.sheetAir && S.lastAir >= 0 ? Math.Min(k, S.lastAir) : k;
        }

        // fighter_art.hpp Xf, as drawCharacter builds it: clips are drawn flat (rot 0, squash 1, sx 1).
        public struct Xf
        {
            public Vec2 center;
            public int facing;
            public float scale;
            public Vector2 Apply(Vec2 l) => new Vector2((float)(center.x + (float)((float)(l.x * facing) * scale)),
                                                        (float)(center.y + (float)(l.y * scale)));
        }

        static Xf Xform(CharacterDef d, Vec2 feet, int facing, float scale) =>
            new Xf { center = new Vec2(feet.x, (float)(feet.y + (float)((float)(-d.height * 0.5f) * scale))), facing = facing, scale = scale };

        // fighter_art.cpp tintOf: the hit flash, a transformation's colour. False when nothing tints the fighter.
        // (no afterimage amount: the old game draws none)
        public static bool TintOf(Pose pose, Color32 flashColor, float flash, out Color32 tc, out float amount)
        {
            tc = flashColor;
            amount = Clampf(flash, 0.0f, 1.0f);
            float formK = pose.form == Form.Awakened ? 0.08f : 0.0f;  // light: more made her whites look dirty
            if (formK > amount)
            {
                tc = Common.MixColor(pose.formColor, flashColor, amount / formK);
                amount = formK;
            }
            return amount > 0.01f;
        }

        // shortcut: no lights (litBy) on the fighter: the two shipped fighters' effects cast none, port it with one whose do.
        static bool DrawSheet(CharacterDef d, Pose pose, Xf X, float alpha, Color32 flashColor, float flash)
        {
            if (pose.sheet < 0 || pose.sheet >= kSheetCount || alpha <= 0.0f) return false;
            var A = ClipsOf(d.hero);
            if (A == null || !A.sheets[pose.sheet].ok) return false;
            var S = A.sheets[pose.sheet];
            int i = pose.sheetFade > 0.0f ? Math.Max(1, SheetFrame(S, pose)) : SheetFrame(S, pose);
            // Frame pixels to the fighter's frame: the anchor on the feet (y = +H/2), S.pxPerH pixels per fighter height.
            float H = d.height, k = H / S.pxPerH, flip = pose.sheetFlip ? -1.0f : 1.0f;
            Vector2 P(float x, float y) => X.Apply(new Vec2((float)((float)((float)(x - S.ax) * k) * flip),
                                                            (float)((float)((float)(y - S.ay) * k) + (float)(0.5f * H))));
            Vector2[] q = { P(0, 0), P(S.fw, 0), P(S.fw, S.fh), P(0, S.fh) };
            float tw = S.tex.width, th = S.tex.height;
            float u0 = (float)(i * S.fw) / tw, u1 = (float)((i + 1) * S.fw) / tw, v1 = S.fh / th;
            Vector2[] uv = { new Vector2(u0, 0.0f), new Vector2(u1, 0.0f), new Vector2(u1, v1), new Vector2(u0, v1) };
            var c = new Color32(255, 255, 255, (byte)(float)(255.0f * Clampf(alpha, 0.0f, 1.0f)));
            bool shaded = TintOf(pose, flashColor, flash, out Color32 tc, out float amount);
            if (shaded) Rl.BeginTint(tc, amount);
            Rl.TexQuad(S.tex, q, uv, c);
            if (shaded) Rl.EndTint();
            if (S.glow != null && flash < 1.0f)
            {
                Rl.BeginBlendMode(Rl.Blend.Additive);
                Rl.TexQuad(S.glow, q, uv, c);
                Rl.BeginBlendMode(Rl.Blend.Frame);
            }
            if (pose.sheetFade > 0.0f)  // the drawn blade: a white glint over the sheathed pose, then gone
            {
                float f0 = S.fw / tw;
                Rl.BeginTint(Rl.WHITE, 0.6f * pose.sheetFade);
                Rl.TexQuad(S.tex, q, new[] { new Vector2(0.0f, 0.0f), new Vector2(f0, 0.0f), new Vector2(f0, v1), new Vector2(0.0f, v1) },
                           new Color32(255, 255, 255, (byte)(float)(255.0f * Clampf(alpha * pose.sheetFade, 0.0f, 1.0f))));
                Rl.EndTint();
            }
            return true;
        }

        // render_body.cpp drawCharacter: the pose's clip, else the idle clip.
        // shortcut: no still-picture fallback, both ported fighters have an idle clip.
        public static void DrawCharacter(CharacterDef d, Pose pose, Vec2 feet, int facing, float scale, float alpha,
                                         Color32 flashColor, float flash, float time)
        {
            if (pose.sheet >= 0 && HasSheet(d.hero, pose.sheet) &&
                DrawSheet(d, pose, Xform(d, feet + pose.sheetOffset * scale, facing, scale), alpha, flashColor, flash))
                return;
            if (!HasSheet(d.hero, kSheetIdle)) return;
            var idle = pose.Copy();
            idle.sheet = kSheetIdle;
            idle.sheetT = time;
            idle.sheetPhase = -1.0f;
            DrawSheet(d, idle, Xform(d, feet, facing, scale), alpha, flashColor, flash);
        }
    }
}
