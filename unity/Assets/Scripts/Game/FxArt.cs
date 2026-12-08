using System;
using System.Collections.Generic;
using System.Globalization;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // fighter_art.cpp's effects: the sheets listed as "fx" lines in assets/sprites/sheets.txt.
    // shortcut: no halo, light or beams until the effects (P3 step G2); each loads on first use until the menus preload them (P4).
    public static class FxArt
    {
        public sealed class Info
        {
            public int frames;
            public float fw, fh, ax, ay, fps = 15.0f, hit;
            public bool loop, pixel, own;
            public float Duration() => frames / fps;
        }

        sealed class Fx { public Info info; public Texture2D tex; }
        static readonly Dictionary<string, Fx> cache = new Dictionary<string, Fx>();  // misses too (null)
        static readonly bool[] kInt = { true, false, false, false, false, false, true, false, true, true };  // the %d fields

        // "fx key frames fw fh ax ay [fps loop hit pixel own]", read like the old sscanf: null when the key and the
        // first five numbers do not all parse, or there are no frames.
        public static Info Parse(string line, out string key)
        {
            var t = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            key = t.Length >= 2 && t[0] == "fx" ? t[1] : null;
            if (key == null) return null;
            var v = new float[10];
            v[5] = 15.0f;
            int n = 1;
            for (int i = 0; i < 10 && i + 2 < t.Length; ++i, ++n)  // a field that does not parse ends the line, like sscanf
            {
                if (kInt[i])
                {
                    if (!int.TryParse(t[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int d)) break;
                    v[i] = d;
                }
                else if (!float.TryParse(t[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) break;
            }
            if (n < 6 || v[0] <= 0) return null;
            return new Info { frames = (int)v[0], fw = v[1], fh = v[2], ax = v[3], ay = v[4], fps = v[5] > 0.0f ? v[5] : 15.0f,
                              loop = v[6] != 0, hit = v[7], pixel = v[8] != 0, own = v[9] != 0 };
        }

        // Every effect's key, once, in the index's order; the loading screen decodes each with Preload.
        public static List<string> Keys()
        {
            var keys = new List<string>();
            foreach (var line in FighterArt.SpriteIndex().Split('\n'))
                if (Parse(line, out string key) != null && !keys.Contains(key)) keys.Add(key);
            return keys;
        }
        public static void Preload(string name) => Of(name);

        // The first line of that key wins; its sheet missing, the effect is missing.
        static Fx Of(string name)
        {
            if (cache.TryGetValue(name, out var F)) return F;
            foreach (var line in FighterArt.SpriteIndex().Split('\n'))
            {
                var I = Parse(line, out string key);
                if (I == null || key != name) continue;
                var tex = Resources.Load<Texture2D>("Sprites/fx_" + name);
                if (tex != null) F = new Fx { info = I, tex = tex };
                break;
            }
            return cache[name] = F;
        }

        public static Info InfoOf(string name) => Of(name)?.info;

        public static float LoopTime(string name, float t)
        {
            var F = Of(name);
            return F != null ? MathF.Max(0.0f, t) % F.info.Duration() : t;
        }

        static readonly Vector2[] q = new Vector2[4], uv = new Vector2[4];

        // Frame `frame` with its anchor at `at`, size world units per pixel, turned by rot and mirrored by flip.
        public static bool DrawFrame(string name, int frame, Vector2 at, float size, float rot = 0.0f, bool flip = false, float alpha = 1.0f,
                                     Color32? tint = null)
        {
            var F = Of(name);
            if (F == null || alpha <= 0.0f) return F != null;
            var I = F.info;
            int i = Math.Clamp(frame, 0, I.frames - 1);
            float c = MathF.Cos(rot), s = MathF.Sin(rot), fl = flip ? -1.0f : 1.0f;
            Vector2 P(float x, float y)
            {
                float lx = (x - I.ax) * size * fl, ly = (y - I.ay) * size;
                return new Vector2(at.x + lx * c - ly * s, at.y + lx * s + ly * c);
            }
            q[0] = P(0, 0); q[1] = P(I.fw, 0); q[2] = P(I.fw, I.fh); q[3] = P(0, I.fh);
            float tw = F.tex.width, th = F.tex.height;
            int cols = Math.Max(1, F.tex.width / (int)I.fw);  // cellOf: one row, or several past 8192 px
            float cx = i % cols * I.fw, cy = i / cols * I.fh;
            float u0 = cx / tw, u1 = (cx + I.fw) / tw, v0 = cy / th, v1 = (cy + I.fh) / th;
            uv[0] = new Vector2(u0, v0); uv[1] = new Vector2(u1, v0); uv[2] = new Vector2(u1, v1); uv[3] = new Vector2(u0, v1);
            var col = tint ?? Rl.WHITE;
            col.a = (byte)(col.a * Math.Clamp(alpha, 0.0f, 1.0f));
            Rl.TexQuad(F.tex, q, uv, col);
            return true;
        }

        // The effect t seconds in: looped, or held on its last frame.
        public static bool Draw(string name, float t, Vector2 at, float size, float rot = 0.0f, bool flip = false, float alpha = 1.0f,
                                Color32? tint = null)
        {
            var F = Of(name);
            if (F == null) return false;
            int frame = (int)MathF.Floor(MathF.Max(0.0f, t) * F.info.fps);
            frame = F.info.loop ? frame % F.info.frames : Math.Min(frame, F.info.frames - 1);
            return DrawFrame(name, frame, at, size, rot, flip, alpha, tint);
        }

        static readonly (string name, float grow)[] kGrow = { ("pfx_jump", 1.05f), ("pfx_airjump", 1.05f), ("pfx_land", 1.05f),
            ("pfx_dash", 1.05f), ("pfx_trail", 1.6f), ("pfx_h01_ult", 1.05f / 0.8f) };

        // fxSize: a pixel-art effect at its fighter's pixel size (a few a little bigger), the others at size per 170 of height.
        public static float Size(string name, CharacterDef d, float size = 1.0f)
        {
            var I = InfoOf(name);
            if (I == null || !I.pixel) return size * d.height / 170.0f;
            foreach (var (n, g) in kGrow)
                if (n == name) return FighterArt.PixelScale(d) * g;
            return FighterArt.PixelScale(d);
        }
    }
}
