using System;
using System.Collections.Generic;
using System.Globalization;
using ClashHorizon.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClashHorizon.Game
{
    // fighter_art.cpp's effects: the sheets listed as "fx" lines in assets/sprites/sheets.txt.
    public static class FxArt
    {
        public sealed class Info
        {
            public int frames;
            public float fw, fh, ax, ay, fps = 15.0f, hit;
            public bool loop, pixel, own;
            public float Duration() => frames / fps;
        }

        // glow: a ParticleFX effect's halo (glowOf); light: its mean colour, brightened; beams: per frame, that light
        // from (x, y frame pixels), spreading z, strength w
        sealed class Fx { public Info info; public Texture2D tex, glow; public Color32 light; public Vector4[] beams; }
        public struct Light { public Vector2 at; public float r; public Color32 c; public float k; }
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
                if (tex == null) break;
                F = new Fx { info = I, tex = tex };
                // -nographics (the tests): no pixels, no halo or light. A sheet with its own bloom gets no halo, but still lights.
                // The ultimate and the falling weapons neither: they stay lit for long (the shadows would shake) and change colour (Ui.BeginFire).
                // Nor Shiden's white lightning, nor Fuyuri's: her green and red together turned the floors white, and her marks loop for 8 s.
                bool lamp = !name.StartsWith("pfx_ult_") && !name.StartsWith("pfx_drop_") && !name.StartsWith("pfx_h02_") && !name.StartsWith("pfx_h03_");
                if (lamp && name.StartsWith("pfx_") && Array.IndexOf(kSmoke, name) < 0 && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    var src = PixelsOf(tex);
                    if (!I.own) F.glow = GlowOf(src, tex.width, tex.height, I);
                    if (!I.pixel) LightOf(F, src, tex.width, tex.height);  // pixel art does not light: its yellow turned the dark ones olive
                }
                break;
            }
            return cache[name] = F;
        }

        // Dust and smoke: no bloom (too bright) and no light (they lit the floor like lamps).
        static readonly string[] kSmoke = { "pfx_jump", "pfx_airjump", "pfx_land", "pfx_dash", "pfx_trail", "pfx_hb_jump", "pfx_hb_land", "pfx_hb_dash", "pfx_hb_smoke" };
        const int kGlowPad = 32, kGlowDown = 4;

        // glowOf: the light a ParticleFX effect's site draws live is lost in its GIF export, so each frame is padded by
        // kGlowPad, premultiplied, shrunk kGlowDown times and blurred, its filled core dimmed (it shines already); one row.
        static Texture2D GlowOf(Color32[] src, int W, int H, Info I)
        {
            int fw = (int)I.fw, fh = (int)I.fh, pw = fw + 2 * kGlowPad, ph = fh + 2 * kGlowPad;
            int gw = pw / kGlowDown, gh = ph / kGlowDown, cols = Math.Max(1, W / fw);
            var px = new Color32[gw * I.frames * gh];
            var ch = new[] { new float[gw * gh], new float[gw * gh], new float[gw * gh], new float[gw * gh] };  // r g b, cover
            for (int k = 0; k < I.frames; ++k)
            {
                int cx = k % cols * fw, bottom = H - k / cols * fh - fh;  // the frame's bottom row (rows are stored bottom-up)
                for (int oy = 0; oy < gh; ++oy)
                    for (int ox = 0; ox < gw; ++ox)
                    {
                        // shortcut: a box shrink where raylib's ImageResize filters (Mitchell); the blur after hides it
                        int x0 = ox * pw / gw, x1 = (ox + 1) * pw / gw, y0 = oy * ph / gh, y1 = (oy + 1) * ph / gh;
                        float r = 0, g = 0, b = 0, a = 0;
                        for (int y = Math.Max(y0, kGlowPad); y < Math.Min(y1, kGlowPad + fh); ++y)
                            for (int x = Math.Max(x0, kGlowPad); x < Math.Min(x1, kGlowPad + fw); ++x)
                            {
                                var c = src[(bottom + y - kGlowPad) * W + cx + x - kGlowPad];
                                r += c.r * c.a / 255; g += c.g * c.a / 255; b += c.b * c.a / 255; a += c.a;
                            }
                        float n = (x1 - x0) * (y1 - y0);
                        int o = oy * gw + ox;
                        ch[0][o] = r / n; ch[1][o] = g / n; ch[2][o] = b / n; ch[3][o] = a / n;
                    }
                foreach (var p in ch) Blur(p, gw, gh);
                for (int o = 0; o < gw * gh; ++o)
                {
                    float cv = ch[3][o] / 255.0f, keep = 1.0f - 0.8f * cv * cv;  // squared: thin shapes keep their glow
                    px[o / gw * gw * I.frames + k * gw + o % gw] =
                        new Color32((byte)(ch[0][o] * keep), (byte)(ch[1][o] * keep), (byte)(ch[2][o] * keep), 255);
                }
            }
            var t = new Texture2D(gw * I.frames, gh, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        // Its light: the mean colour at full brightness, saturated (a white effect still lights in its tint); each frame
        // lights from the centre of its bright pixels, as wide as they spread, as strongly as they are many.
        static void LightOf(Fx F, Color32[] px, int W, int H)
        {
            var I = F.info;
            double r = 0, g = 0, b = 0, n = 0;
            foreach (var c in px)
                if (c.a > 0) { r += c.r; g += c.g; b += c.b; ++n; }
            if (n == 0) return;
            double m = 255.0 / (Math.Max(Math.Max(r, g), Math.Max(b, 1.0)) / n);
            Color.RGBToHSV(new Color32((byte)Math.Min(255.0, r / n * m), (byte)Math.Min(255.0, g / n * m), (byte)Math.Min(255.0, b / n * m), 255),
                           out float h, out float s, out _);
            F.light = Color.HSVToRGB(h, Math.Max(s, 0.55f), 1.0f);
            int fw = (int)I.fw, fh = (int)I.fh, cols = Math.Max(1, W / fw);
            F.beams = new Vector4[I.frames];
            float most = 0.0f;
            for (int f = 0; f < I.frames; ++f)
            {
                int cx = f % cols * fw, cy = f / cols * fh;
                double w = 0, x = 0, y = 0, x2 = 0;
                for (int v = 0; v < fh && cy + v < H; ++v)
                    for (int u = 0; u < fw && cx + u < W; ++u)
                    {
                        var c = px[(H - 1 - cy - v) * W + cx + u];  // rows bottom-up
                        if (c.a == 0) continue;
                        double e = (c.r + c.g + c.b) / 765.0;
                        w += e; x += e * u; y += e * v; x2 += e * ((double)u * u + (double)v * v);
                    }
                var B = new Vector4(0.5f * fw, 0.5f * fh, 0.0f, (float)w);
                if (w > 0)
                {
                    B.x = (float)(x / w); B.y = (float)(y / w);
                    B.z = 1.4f * MathF.Sqrt((float)Math.Max(0.0, x2 / w - (double)B.x * B.x - (double)B.y * B.y));
                }
                most = Math.Max(most, B.w);
                F.beams[f] = B;
            }
            for (int f = 0; f < I.frames; ++f) F.beams[f].w = most > 0.0f ? MathF.Sqrt(F.beams[f].w / most) : 0.0f;
        }

        // The light of the ParticleFX effects drawn this frame and the one before (the fighters may be drawn first).
        static readonly List<Light>[] lights = { new List<Light>(), new List<Light>() };
        public static void NewFrame()
        {
            (lights[0], lights[1]) = (lights[1], lights[0]);
            lights[1].Clear();
        }
        public static List<Light> LastLights() => lights[0];

        // A sheet's pixels, bottom-up: read back from the GPU once, as the sheets import unreadable (a CPU copy of all the
        // pfx sheets would hold 400 MB).
        static Color32[] PixelsOf(Texture2D tex)
        {
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.CopyTexture(tex, 0, 0, rt, 0, 0);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var img = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, true);
            img.ReadPixels(new UnityEngine.Rect(0, 0, tex.width, tex.height), 0, 0, false);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = img.GetPixels32();
            UnityEngine.Object.Destroy(img);
            return px;
        }

        // raylib's ImageBlurGaussian(img, 4) on one channel: four rounds of a 9-wide box, across then down (down truncates).
        public static void Blur(float[] p, int w, int h)
        {
            var t = new float[p.Length];
            for (int round = 0; round < 4; ++round)
            {
                Box(p, t, w, h, 1, w, false);
                Box(t, p, h, w, w, 1, true);
            }
        }

        // One box pass along `lines` lines of len pixels, pixel i of line l at l * lineStep + i * step; the window shrinks at the ends.
        static void Box(float[] src, float[] dst, int len, int lines, int step, int lineStep, bool truncate)
        {
            for (int l = 0; l < lines; ++l)
            {
                int o = l * lineStep, n = 4;
                float sum = 0;
                for (int i = 0; i < 4; ++i) sum += src[o + i * step];
                for (int i = 0; i < len; ++i)
                {
                    if (i - 5 >= 0) { sum -= src[o + (i - 5) * step]; --n; }
                    if (i + 4 < len) { sum += src[o + (i + 4) * step]; ++n; }
                    float v = sum / n;
                    dst[o + i * step] = truncate ? (int)v : v;
                }
            }
        }

        public static Info InfoOf(string name) => Of(name)?.info;

        public static float LoopTime(string name, float t)
        {
            var F = Of(name);
            return F != null ? MathF.Max(0.0f, t) % F.info.Duration() : t;
        }

        static readonly Vector2[] q = new Vector2[4], uv = new Vector2[4];

        // Frame `frame` with its anchor at `at`, size world units per pixel, turned by rot and mirrored by flip.
        // castLight false: a decoration (the shield, the stars, the KO burst) that lights nothing.
        public static bool DrawFrame(string name, int frame, Vector2 at, float size, float rot = 0.0f, bool flip = false, float alpha = 1.0f,
                                     Color32? tint = null, bool castLight = true)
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
            if (F.glow != null && Settings.Current.highQuality)  // the halo (Haute quality), drawn twice: the light reads over the bright arenas too
            {
                const float p = kGlowPad;
                q[0] = P(-p, -p); q[1] = P(I.fw + p, -p); q[2] = P(I.fw + p, I.fh + p); q[3] = P(-p, I.fh + p);
                float g0 = (float)i / I.frames, g1 = (float)(i + 1) / I.frames;
                uv[0] = new Vector2(g0, 0.0f); uv[1] = new Vector2(g1, 0.0f); uv[2] = new Vector2(g1, 1.0f); uv[3] = new Vector2(g0, 1.0f);
                var was = Rl.CurrentBlend;
                Rl.BeginBlendMode(Rl.Blend.Additive);
                Rl.TexQuad(F.glow, q, uv, col);
                Rl.TexQuad(F.glow, q, uv, col);
                Rl.BeginBlendMode(was);
            }
            if (castLight && F.beams != null && i < F.beams.Length && Settings.Current.highQuality)  // its light on the arena
            {
                var B = F.beams[i];
                lights[1].Add(new Light { at = P(B.x, B.y), r = B.z * size, c = F.light, k = B.w * col.a / 255.0f });
            }
            return true;
        }

        // The effect t seconds in: looped, or held on its last frame.
        public static bool Draw(string name, float t, Vector2 at, float size, float rot = 0.0f, bool flip = false, float alpha = 1.0f,
                                Color32? tint = null, bool castLight = true)
        {
            var F = Of(name);
            if (F == null) return false;
            int frame = (int)MathF.Floor(MathF.Max(0.0f, t) * F.info.fps);
            frame = F.info.loop ? frame % F.info.frames : Math.Min(frame, F.info.frames - 1);
            return DrawFrame(name, frame, at, size, rot, flip, alpha, tint, castLight);
        }

        // A slice [s0, s1] of a frame's width laid on a quad (TL, TR, BR, BL): the launch trail bends its ribbon along a path.
        public static void DrawSlice(string name, int frame, Vector2[] quad, float s0, float s1, Color32 c)
        {
            var F = Of(name);
            if (F == null) return;
            var I = F.info;
            int i = Math.Clamp(frame, 0, I.frames - 1), cols = Math.Max(1, F.tex.width / (int)I.fw);
            float tw = F.tex.width, th = F.tex.height, cx = i % cols * I.fw, cy = i / cols * I.fh;
            float u0 = (cx + s0 * I.fw) / tw, u1 = (cx + s1 * I.fw) / tw, v0 = cy / th, v1 = (cy + I.fh) / th;
            uv[0] = new Vector2(u0, v0); uv[1] = new Vector2(u1, v0); uv[2] = new Vector2(u1, v1); uv[3] = new Vector2(u0, v1);
            Rl.TexQuad(F.tex, quad, uv, c);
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
