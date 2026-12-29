using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClashHorizon.Game
{
    // The slice of raylib the game draws with, on Unity's GL immediate mode, under raylib's names.
    // Every primitive uses the Rl shader, which takes colours as raw bytes so the target gets raylib's exact values.
    public static class Rl
    {
        public const int kScreenW = 1280, kScreenH = 720;
        public static readonly Color32 BLACK = new Color32(0, 0, 0, 255);
        public static readonly Color32 WHITE = new Color32(255, 255, 255, 255);
        public static readonly Color32 RED = new Color32(230, 41, 55, 255);
        public static readonly Color32 PURPLE = new Color32(200, 122, 255, 255);
        public static readonly Color32 BLUE = new Color32(0, 121, 241, 255);
        public static readonly Color32 YELLOW = new Color32(253, 249, 0, 255);
        public static readonly Color32 ORANGE = new Color32(255, 161, 0, 255);
        public static readonly Color32 SKYBLUE = new Color32(102, 191, 255, 255);

        public enum Blend { Frame, Additive, Copy, Premul, Erase }  // ui::frameBlend, BLEND_ADDITIVE, plain overwrite, a premultiplied layer, a hole by the source's alpha

        // Camera2D without rotation (the game never turns it): screen = (world - target) * zoom + offset
        public struct Camera2D { public Vector2 offset, target; public float zoom; }

        const float kDeg2Rad = 3.14159265358979323846f / 180.0f;  // raylib's DEG2RAD
        static readonly int[] kQuadTris = { 0, 1, 2, 0, 2, 3 };  // rlgl's index order for a quad
        static Material mat;
        static Texture bound;
        static bool boundFont;
        static Blend blend = Blend.Frame;
        static bool dirty = true;
        static Vector4 tint;  // BeginTint: rgb as raw bytes / 255, a the amount
        static Vector4 main, hot;  // BeginPalette: raw bytes / 255 (none: main.w 0)
        static Vector4 clip;  // BeginClip: frame px x0, y0, x1, y1 (none: x1 <= x0)
        static Vector4 plane;  // BeginPlaneClip: a, b, c, 1 (none: w 0)
        static Material shader;  // BeginShaderMode: draws with it instead of Rl.shader
        static RenderTexture prevTarget;
        // rlPushMatrix / rlPopMatrix: the model matrix kept here, so nesting never depends on how GL composes
        static Matrix4x4 baseMv, model = Matrix4x4.identity;
        static readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();
        static bool scissor;
        static float sx0, sy0, sx1, sy1;
        static readonly Vector2[] rq = new Vector2[4], ruv = new Vector2[4];

        static Material Mat => mat != null ? mat : (mat = new Material(Resources.Load<Shader>("Rl")));

        // common.hpp
        public static Color32 WithAlpha(Color32 c, float a)
        {
            c.a = (byte)Math.Clamp((float)(a * 255.0f), 0.0f, 255.0f);
            return c;
        }

        public static void BeginTextureMode(RenderTexture rt)
        {
            prevTarget = RenderTexture.active;
            RenderTexture.active = rt;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, kScreenW, kScreenH, 0);  // raylib's origin: top left, y down; 1280 × 720 at any render size
            baseMv = GL.modelview;
            model = Matrix4x4.identity;
            stack.Clear();
            scissor = false;
            dirty = true;
        }

        public static void EndTextureMode()
        {
            GL.PopMatrix();
            RenderTexture.active = prevTarget;
        }

        // A layer: what is drawn until EndLayer lands on the target as one picture at alpha, as the old SDF type fades whole
        // (copies drawn straight at alpha would stack). Layers don't nest.
        static RenderTexture layer, layerPrev;
        public static void BeginLayer()
        {
            layerPrev = RenderTexture.active;
            layer = RenderTexture.GetTemporary(layerPrev.descriptor);
            RenderTexture.active = layer;
            GL.Clear(false, true, Color.clear);
            dirty = true;
        }

        public static void EndLayer(float alpha)
        {
            RenderTexture.active = layerPrev;
            GL.modelview = baseMv;  // the layer is already placed
            var (was, clip) = (blend, scissor);
            scissor = false;  // the glyphs were clipped on their way in
            BeginBlendMode(Blend.Premul);  // the layer's colours are premultiplied by the Frame blend
            byte a = (byte)Math.Clamp((float)(alpha * 255.0f), 0.0f, 255.0f);
            DrawTexturePro(layer, new Rect(0, 0, layer.width, layer.height), new Rect(0, 0, kScreenW, kScreenH), new Color32(a, a, a, a));
            BeginBlendMode(was);
            scissor = clip;
            GL.modelview = baseMv * model;
            dirty = true;
            RenderTexture.ReleaseTemporary(layer);
        }

        // The fight at its own size (Graphismes): smaller then enlarged by AMD FSR 1 (EASU, then RCAS sharpening), or twice
        // the frame then halved (SSAA), FXAA on its edges. The menus and the HUD stay at the frame's size. Doesn't nest.
        // shortcut: the fight stops at 3840 px wide (SSAA on a 4K screen is native), raise it for 8K screens.
        static Material post;
        static RenderTexture world, worldPrev;
        static bool worldFxaa;
        static float worldSharp;
        public static (int w, int h) WorldSize(float scale)
        {
            var f = RenderTexture.active;
            float fw = f != null ? f.width : kScreenW, fh = f != null ? f.height : kScreenH;
            float k = Math.Min(scale, Math.Max(1.0f, 3840.0f / fw));
            return (Math.Max(64, (int)(fw * k + 0.5f)), Math.Max(36, (int)(fh * k + 0.5f)));
        }

        public static void BeginWorld(float scale, bool fxaa, int sharpness)
        {
            worldPrev = RenderTexture.active;
            var (w, h) = WorldSize(scale);
            world = null;
            if (w == worldPrev.width && h == worldPrev.height && !fxaa) return;  // native: straight into the frame
            worldFxaa = fxaa;
            worldSharp = Mathf.Pow(2.0f, -2.0f * (1.0f - sharpness / 100.0f));  // FSR 1's stops: 100 the sharpest
            world = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            world.filterMode = FilterMode.Bilinear;
            RenderTexture.active = world;
            GL.Clear(false, true, Color.black);
            dirty = true;
        }

        public static void EndWorld()
        {
            if (world == null) return;
            if (post == null) post = new Material(Resources.Load<Shader>("Post"));
            RenderTexture dst = worldPrev, src = world, a = null, b = null;
            bool up = src.width * 1.01f < dst.width;
            GL.PushMatrix();
            if (worldFxaa)
            {
                var to = up ? a = RenderTexture.GetTemporary(src.descriptor) : dst;
                Graphics.Blit(src, to, post, 0);
                src = to;
            }
            if (up)
            {
                b = RenderTexture.GetTemporary(dst.width, dst.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                b.filterMode = FilterMode.Bilinear;
                Graphics.Blit(src, b, post, 1);
                post.SetFloat("_Sharp", worldSharp);
                Graphics.Blit(b, dst, post, 2);
            }
            else if (!worldFxaa) Graphics.Blit(src, dst);  // SSAA: halved by the bilinear filter, each pixel the mean of 4
            GL.PopMatrix();
            RenderTexture.active = dst;
            RenderTexture.ReleaseTemporary(world);
            if (a != null) RenderTexture.ReleaseTemporary(a);
            if (b != null) RenderTexture.ReleaseTemporary(b);
            world = null;
            dirty = true;
        }

        // The effects' bloom: each effect drawn also calls Glow, then DrawGlow draws them again alone in a small picture, spreads
        // their light over the frame (Post.shader 3 to 6) and lays it on top. The arena and the fighters give none, so nothing
        // else gets brighter, and a halo never ends at its sheet's edge. Costs nothing while no effect is on screen.
        struct GlowQuad { public Texture t; public Vector2 a, b, c, d, ua, ub, uc, ud; public Color32 col; public Vector4 main, hot; public Blend blend; }
        static readonly List<GlowQuad> glows = new List<GlowQuad>();
        const int kGlowW = 640, kGlowH = 360, kGlowLevels = 6;
        static readonly RenderTexture[] spread = new RenderTexture[kGlowLevels];

        public static void Glow(Texture t, Vector2[] q, Vector2[] uv, Color32 col)
        {
            Vector2 P(Vector2 p) => new Vector2(model.m00 * p.x + model.m01 * p.y + model.m03, model.m10 * p.x + model.m11 * p.y + model.m13);
            glows.Add(new GlowQuad { t = t, a = P(q[0]), b = P(q[1]), c = P(q[2]), d = P(q[3]), ua = uv[0], ub = uv[1], uc = uv[2], ud = uv[3],
                                     col = col, main = main, hot = hot, blend = blend });
        }

        public static void ClearGlow() => glows.Clear();

        public static void DrawGlow()
        {
            if (glows.Count == 0) return;
            if (post == null) post = new Material(Resources.Load<Shader>("Post"));
            var to = RenderTexture.active;
            RenderTexture Level(int k)
            {
                var t = RenderTexture.GetTemporary(kGlowW >> k, kGlowH >> k, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                t.filterMode = FilterMode.Bilinear;
                t.wrapMode = TextureWrapMode.Clamp;
                return t;
            }
            for (int k = 0; k < kGlowLevels; ++k) spread[k] = Level(k);
            RenderTexture.active = spread[0];
            GL.Clear(false, true, Color.clear);
            GL.modelview = baseMv;  // the quads are already placed
            var (was, wasMain, wasHot) = (blend, main, hot);
            foreach (var g in glows)
            {
                if (g.main != main || g.hot != hot) dirty = true;
                (main, hot) = (g.main, g.hot);
                BeginBlendMode(g.blend);
                (rq[0], rq[1], rq[2], rq[3]) = (g.a, g.b, g.c, g.d);
                (ruv[0], ruv[1], ruv[2], ruv[3]) = (g.ua, g.ub, g.uc, g.ud);
                TexQuad(g.t, rq, ruv, g.col);
            }
            glows.Clear();
            (main, hot) = (wasMain, wasHot);
            BeginBlendMode(was);
            GL.PushMatrix();
            for (int k = 1; k < kGlowLevels; ++k) Graphics.Blit(spread[k - 1], spread[k], post, k == 1 ? 3 : 4);
            for (int k = kGlowLevels - 1; k > 1; --k) Graphics.Blit(spread[k], spread[k - 1], post, 5);
            post.SetTexture("_Core", spread[0]);
            Graphics.Blit(spread[1], to, post, 6);
            GL.PopMatrix();
            foreach (var t in spread) RenderTexture.ReleaseTemporary(t);
            RenderTexture.active = to;
            GL.modelview = baseMv * model;
            dirty = true;
        }

        public static Blend CurrentBlend => blend;
        public static void BeginBlendMode(Blend b)
        {
            if (b != blend) dirty = true;
            blend = b;
        }

        static void SetBlend(Material m, Blend b)
        {
            var (src, dst, srcA, dstA) = b switch
            {
                Blend.Additive => (BlendMode.SrcAlpha, BlendMode.One, BlendMode.SrcAlpha, BlendMode.One),
                Blend.Copy => (BlendMode.One, BlendMode.Zero, BlendMode.One, BlendMode.Zero),
                Blend.Premul => (BlendMode.One, BlendMode.OneMinusSrcAlpha, BlendMode.One, BlendMode.OneMinusSrcAlpha),
                Blend.Erase => (BlendMode.Zero, BlendMode.OneMinusSrcAlpha, BlendMode.Zero, BlendMode.OneMinusSrcAlpha),
                _ => (BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, BlendMode.One, BlendMode.OneMinusSrcAlpha),
            };
            m.SetFloat("_Src", (float)src);
            m.SetFloat("_Dst", (float)dst);
            m.SetFloat("_SrcA", (float)srcA);
            m.SetFloat("_DstA", (float)dstA);
        }

        // Binds a texture (null: white, for shapes) and the blend before a GL.Begin; a font atlas is coverage only.
        static void Use(Texture t, bool font = false)
        {
            if (t == null) t = Texture2D.whiteTexture;
            if (!dirty && t == bound && font == boundFont) return;
            var m = shader != null ? shader : Mat;
            m.mainTexture = t;
            m.SetFloat("_Font", font ? 1.0f : 0.0f);
            m.SetVector("_Tint", tint);  // a vector, not SetColor: no gamma conversion
            m.SetVector("_Main", main);
            m.SetVector("_Hot", hot);
            m.SetVector("_Clip", clip);
            m.SetVector("_Plane", plane);
            SetBlend(m, blend);
            m.SetPass(0);
            bound = t;
            boundFont = font;
            dirty = false;
        }

        // fighter_art.cpp beginTint / EndShaderMode: what is drawn in between has its texels mixed towards c by amount.
        public static void BeginTint(Color32 c, float amount)
        {
            tint = new Vector4(c.r / 255.0f, c.g / 255.0f, c.b / 255.0f, amount);
            dirty = true;
        }

        public static void EndTint()
        {
            tint = Vector4.zero;
            dirty = true;
        }

        // What is drawn in between has its red turned into c and its yellow into pale, everything between them too, the white
        // kept: one crimson and gold sheet serves every fighter.
        public static void BeginPalette(Color32 c, Color32 pale)
        {
            main = new Vector4(c.r / 255.0f, c.g / 255.0f, c.b / 255.0f, 1.0f);
            hot = new Vector4(pale.r / 255.0f, pale.g / 255.0f, pale.b / 255.0f, 1.0f);
            dirty = true;
        }

        public static void EndPalette()
        {
            main = Vector4.zero;
            dirty = true;
        }

        // BeginShaderMode / EndShaderMode: what is drawn in between goes through m (its own blend), as raylib's shader mode.
        public static void BeginShaderMode(Material m)
        {
            shader = m;
            dirty = true;
        }

        public static void EndShaderMode() => BeginShaderMode(null);

        // beginClip for any shape (BeginScissorMode clips textured rects only): Rl.shader keeps frame px x0..x1, y0..y1.
        public static void BeginClip(float x0, float y0, float x1, float y1)
        {
            clip = new Vector4(x0, y0, x1, y1);
            dirty = true;
        }

        public static void EndClip() => BeginClip(0.0f, 0.0f, 0.0f, 0.0f);

        // the big text shader's clip (ui_prestige.cpp setBigClip): keeps a·x + b·y <= c, frame px, any shape
        public static void BeginPlaneClip(float a, float b, float c)
        {
            plane = new Vector4(a, b, c, 1.0f);
            dirty = true;
        }

        public static void EndPlaneClip()
        {
            plane = Vector4.zero;
            dirty = true;
        }

        static void V(float x, float y, Color32 c)
        {
            GL.MultiTexCoord3(1, c.r / 255.0f, c.g / 255.0f, c.b / 255.0f);
            GL.MultiTexCoord2(2, c.a / 255.0f, 0.0f);
            GL.Vertex3(x, y, 0.0f);
        }

        // rlPushMatrix + rlMultMatrixf, rlPopMatrix
        public static void PushMatrix(Matrix4x4 m)
        {
            stack.Push(model);
            model *= m;
            GL.modelview = baseMv * model;
            dirty = true;  // the next draw sets its pass again under the new matrix
        }

        public static void PopMatrix()
        {
            model = stack.Pop();
            GL.modelview = baseMv * model;
            dirty = true;
        }

        // A full-target quad instead of GL.Clear, which would gamma-convert the colour.
        public static void ClearBackground(Color32 c)
        {
            var keep = blend;
            BeginBlendMode(Blend.Copy);
            DrawRectangle(0, 0, kScreenW, kScreenH, c);
            BeginBlendMode(keep);
        }

        // Covers pixels x..x+w-1, y..y+h-1, like raylib's two triangles on integer corners.
        public static void DrawRectangle(int x, int y, int w, int h, Color32 c) => DrawRectangleRec(x, y, w, h, c);

        public static void DrawRectangleRec(float x, float y, float w, float h, Color32 c)
        {
            Use(null);
            GL.Begin(GL.TRIANGLES);
            V(x, y, c); V(x, y + h, c); V(x + w, y, c);
            V(x + w, y, c); V(x, y + h, c); V(x + w, y + h, c);
            GL.End();
        }

        public static void DrawRectangleLinesEx(float x, float y, float w, float h, float t, Color32 c)
        {
            if (t > w || t > h)
            {
                if (w >= h) t = h / 2;
                else t = w / 2;
            }
            DrawRectangleRec(x, y, w, t, c);
            DrawRectangleRec(x, y - t + h, w, t, c);
            DrawRectangleRec(x, y + t, t, h - t * 2.0f, c);
            DrawRectangleRec(x - t + w, y + t, t, h - t * 2.0f, c);
        }

        // shortcut: axis-aligned lines only (all P2 draws); add GL.LINES at +0.5 when a screen draws a slanted one.
        public static void DrawLine(int x0, int y0, int x1, int y1, Color32 c)
        {
            if (y0 == y1) DrawRectangle(Math.Min(x0, x1), y0, Math.Abs(x1 - x0), 1, c);
            else if (x0 == x1) DrawRectangle(x0, Math.Min(y0, y1), 1, Math.Abs(y1 - y0), c);
            else throw new NotImplementedException("slanted DrawLine");
        }

        // raylib's triangle strip {s - r, s + r, e - r, e + r}: triangles (2, 0, 1) and (3, 2, 1).
        public static void DrawLineEx(Vector2 s, Vector2 e, float thick, Color32 c)
        {
            float dx = e.x - s.x, dy = e.y - s.y;
            float len = MathF.Sqrt((float)((float)(dx * dx) + (float)(dy * dy)));
            if (len <= 0.0f || thick <= 0.0f) return;
            float scale = thick / (2.0f * len), rx = -scale * dy, ry = scale * dx;
            Use(null);
            GL.Begin(GL.TRIANGLES);
            V(e.x - rx, e.y - ry, c); V(s.x - rx, s.y - ry, c); V(s.x + rx, s.y + ry, c);
            V(e.x + rx, e.y + ry, c); V(e.x - rx, e.y - ry, c); V(s.x + rx, s.y + ry, c);
            GL.End();
        }

        // raylib's DrawCircleSector(c, r, 0, 360, 36): fan triangles (c, p(a + 10), p(a)).
        public static void DrawCircleV(Vector2 c, float r, Color32 col)
        {
            if (r <= 0.0f) r = 0.1f;
            DrawEllipse(c, r, r, col);
        }

        // raylib's DrawEllipse (its centre on whole pixels: the caller truncates), the same fan.
        public static void DrawEllipse(Vector2 c, float rh, float rv, Color32 col)
        {
            Vector2 P(float deg) => new Vector2((float)(c.x + (float)(MathF.Cos(kDeg2Rad * deg) * rh)),
                                                (float)(c.y + (float)(MathF.Sin(kDeg2Rad * deg) * rv)));
            Use(null);
            GL.Begin(GL.TRIANGLES);
            for (int i = 0; i < 36; ++i)
            {
                Vector2 a = P(i * 10.0f), b = P(i * 10.0f + 10.0f);
                V(c.x, c.y, col); V(b.x, b.y, col); V(a.x, a.y, col);
            }
            GL.End();
        }

        // raylib's DrawEllipseLines: 36 one-pixel lines (p(a + 10), p(a)).
        public static void DrawEllipseLines(Vector2 c, float rh, float rv, Color32 col)
        {
            Vector2 P(float deg) => new Vector2((float)(c.x + (float)(MathF.Cos(kDeg2Rad * deg) * rh)),
                                                (float)(c.y + (float)(MathF.Sin(kDeg2Rad * deg) * rv)));
            Use(null);
            GL.Begin(GL.LINES);
            for (int i = 0; i < 36; ++i)
            {
                Vector2 a = P(i * 10.0f), b = P(i * 10.0f + 10.0f);
                V(b.x, b.y, col); V(a.x, a.y, col);
            }
            GL.End();
        }

        // shortcut: expects inner < outer, start < end and enough segments (raylib fixes those up); every caller does.
        public static void DrawRing(Vector2 c, float inner, float outer, float start, float end, int segments, Color32 col)
        {
            float step = (end - start) / segments;
            Vector2 P(float deg, float r) => new Vector2(c.x + MathF.Cos(kDeg2Rad * deg) * r, c.y + MathF.Sin(kDeg2Rad * deg) * r);
            for (int i = 0; i < segments; ++i)
            {
                float a = start + i * step;
                Quad(P(a, outer), P(a, inner), P(a + step, inner), P(a + step, outer), col);
            }
        }

        public static void DrawTriangle(Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            Use(null);
            GL.Begin(GL.TRIANGLES);
            V(a.x, a.y, col); V(b.x, b.y, col); V(c.x, c.y, col);
            GL.End();
        }

        // ui::quad with one colour: triangles (a, b, c) and (a, c, d).
        public static void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            Use(null);
            GL.Begin(GL.TRIANGLES);
            V(a.x, a.y, col); V(b.x, b.y, col); V(c.x, c.y, col);
            V(a.x, a.y, col); V(c.x, c.y, col); V(d.x, d.y, col);
            GL.End();
        }

        // ui::quad / vfx::quad with a colour per corner: triangles (a, b, c) and (a, c, d).
        public static void Quad4(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            Use(null);
            GL.Begin(GL.TRIANGLES);
            V(a.x, a.y, ca); V(b.x, b.y, cb); V(c.x, c.y, cc);
            V(a.x, a.y, ca); V(c.x, c.y, cc); V(d.x, d.y, cd);
            GL.End();
        }

        // An rlgl quad: corners q in draw order, uv in raylib's top-down texture space.
        public static void TexQuad(Texture t, Vector2[] q, Vector2[] uv, Color32 c, bool font = false)
        {
            Use(t, font);
            GL.Begin(GL.TRIANGLES);
            foreach (int k in kQuadTris)
            {
                GL.TexCoord2(uv[k].x, 1.0f - uv[k].y);  // Unity textures are stored bottom-up
                V(q[k].x, q[k].y, c);
            }
            GL.End();
        }

        // shortcut: only textured rectangles (pictures, text) are clipped, in the current local space; the HUD clips only
        // those, at scale 1. Clip shapes too (a stencil or GL.Viewport) when a screen needs it.
        public static void BeginScissorMode(int x, int y, int w, int h)
        {
            scissor = true;
            sx0 = x; sy0 = y; sx1 = x + w; sy1 = y + h;
        }

        public static void EndScissorMode() => scissor = false;

        // An axis-aligned textured rectangle, its corners' uv given (TL, BL, BR, TR), cut to the scissor if one is on.
        static void TexRect(Texture t, float x0, float y0, float x1, float y1, Vector2 tl, Vector2 bl, Vector2 br, Vector2 tr,
                            Color32 c, bool font = false)
        {
            if (scissor)
            {
                float cx0 = Math.Max(x0, sx0), cy0 = Math.Max(y0, sy0), cx1 = Math.Min(x1, sx1), cy1 = Math.Min(y1, sy1);
                if (cx0 >= cx1 || cy0 >= cy1) return;
                Vector2 Uv(float x, float y)
                {
                    float s = (x - x0) / (x1 - x0), v = (y - y0) / (y1 - y0);
                    return Vector2.Lerp(Vector2.Lerp(tl, tr, s), Vector2.Lerp(bl, br, s), v);
                }
                (tl, bl, br, tr) = (Uv(cx0, cy0), Uv(cx0, cy1), Uv(cx1, cy1), Uv(cx1, cy0));
                (x0, y0, x1, y1) = (cx0, cy0, cx1, cy1);
            }
            rq[0] = new Vector2(x0, y0); rq[1] = new Vector2(x0, y1); rq[2] = new Vector2(x1, y1); rq[3] = new Vector2(x1, y0);
            ruv[0] = tl; ruv[1] = bl; ruv[2] = br; ruv[3] = tr;
            TexQuad(t, rq, ruv, c, font);
        }

        // After a draw outside Rl (VoxelSet): the next draw binds its material again.
        public static void Rebind() => dirty = true;

        // SetTextureFilter: the sampler is the texture's own, so the next draw binds it again.
        public static void SetTextureFilter(Texture t, FilterMode f)
        {
            t.filterMode = f;
            dirty = true;
        }

        // DrawTexturePro with origin {0, 0} and rotation 0: corners TL, BL, BR, TR.
        // shortcut: no flip (a negative source width); stage pictures never flip, add it when a caller does.
        public static void DrawTexturePro(Texture t, Rect src, Rect dst, Color32 tint)
        {
            float w = t.width, h = t.height, x1 = (float)(dst.x + dst.width), y1 = (float)(dst.y + dst.height);
            float u0 = src.x / w, v0 = src.y / h, u1 = (float)(src.x + src.width) / w, v1 = (float)(src.y + src.height) / h;
            TexRect(t, dst.x, dst.y, x1, y1, new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0), tint);
        }

        // ---- Text: a raylib Font is sized by its ascent - descent box, a Unity one by its em ----
        public sealed class GameFont
        {
            public readonly Font font;
            public readonly float emPerSize, ascPerSize;

            public GameFont(string name, int upem, int asc, int desc)
            {
                font = Resources.Load<Font>("Fonts/" + name);
                emPerSize = (float)upem / (asc - desc);
                ascPerSize = (float)asc / (asc - desc);
            }
        }

        // The glyphs are rasterised at the size they land at in the target (a 1280 × 720 raster stretched to the window was soft and
        // blocky): sy is the target's pixels per frame unit, the model's scale included.
        static int FontSize(GameFont f, float size, float sy) => Math.Clamp((int)MathF.Round(size * f.emPerSize * sy), 4, 400);
        static Vector2 TargetPx()
        {
            var t = RenderTexture.active;
            return new Vector2((t != null ? t.width : Screen.width) / (float)kScreenW * Math.Abs(model.m00),
                               (t != null ? t.height : Screen.height) / (float)kScreenH * Math.Abs(model.m11));
        }
        static Vector2 Flip(Vector2 uv) => new Vector2(uv.x, 1.0f - uv.y);  // TexQuad flips it back

        public static void DrawTextEx(GameFont f, string s, Vector2 pos, float size, float spacing, Color32 tint)
        {
            if (tint.a == 0 || string.IsNullOrEmpty(s)) return;
            Vector2 px = TargetPx();
            int u = FontSize(f, size, px.y);
            f.font.RequestCharactersInTexture(s, u);
            dirty = true;  // the request may have rebuilt the atlas
            Texture tex = f.font.material.mainTexture;
            float k = size * f.emPerSize / u, x = pos.x, bl = pos.y + size * f.ascPerSize;
            // Each glyph one texel to one target pixel, on whole pixels: a half-pixel offset would blur it by bilinear.
            float Snap(float v, float m, float o, float p) { float t = (v * m + o) * p; return v + (MathF.Round(t) - t) / (p * m); }
            float pxx = px.x / Math.Abs(model.m00), pxy = px.y / Math.Abs(model.m11);
            foreach (char ch in s)
            {
                if (!f.font.GetCharacterInfo(ch, out CharacterInfo ci, u)) continue;
                if (ch != ' ' && ch != '\t')
                {
                    float gx = Snap(x + ci.minX * k, model.m00, model.m03, pxx), gy = Snap(bl - ci.maxY * k, model.m11, model.m13, pxy);
                    TexRect(tex, gx, gy, gx + (ci.maxX - ci.minX) / px.x, gy + (ci.maxY - ci.minY) / px.y,
                            Flip(ci.uvTopLeft), Flip(ci.uvBottomLeft), Flip(ci.uvBottomRight), Flip(ci.uvTopRight), tint, true);
                }
                x += ci.advance * k + spacing;
            }
        }

        public static Vector2 MeasureTextEx(GameFont f, string s, float size, float spacing)
        {
            if (string.IsNullOrEmpty(s)) return Vector2.zero;
            int u = FontSize(f, size, TargetPx().y);
            f.font.RequestCharactersInTexture(s, u);
            float k = size * f.emPerSize / u, w = 0.0f;
            foreach (char ch in s)
                if (f.font.GetCharacterInfo(ch, out CharacterInfo ci, u)) w += ci.advance * k;
            return new Vector2(w + (s.Length - 1) * spacing, size);
        }

        // GetCameraMatrix2D without rotation, on the modelview like rlgl: screen = world * zoom + (offset - target * zoom).
        public static void BeginMode2D(Camera2D c)
        {
            var m = Matrix4x4.identity;
            m.m00 = m.m11 = c.zoom;
            m.m03 = (float)((float)(-c.target.x * c.zoom) + c.offset.x);
            m.m13 = (float)((float)(-c.target.y * c.zoom) + c.offset.y);
            PushMatrix(m);
        }

        public static void EndMode2D() => PopMatrix();

        // GetWorldToScreen2D without rotation.
        public static Vector2 GetWorldToScreen2D(Vector2 p, Camera2D c) => (p - c.target) * c.zoom + c.offset;

        // Where the 1280 × 720 frame goes in the window: as big as fits, centred, black bars for another ratio (app.cpp).
        public static Rect Viewport()
        {
            float sc = Mathf.Min(Screen.width / (float)kScreenW, Screen.height / (float)kScreenH);
            float w = Mathf.Max(64, Mathf.Round(kScreenW * sc)), h = Mathf.Max(36, Mathf.Round(kScreenH * sc));
            return new Rect(Mathf.Floor((Screen.width - w) / 2), Mathf.Floor((Screen.height - h) / 2), w, h);
        }

        // Puts the frame on screen; call from OnGUI.
        public static void Show(RenderTexture rt)
        {
            if (Event.current.type != EventType.Repaint) return;
            var m = Mat;
            SetBlend(m, Blend.Copy);
            m.SetFloat("_Show", 1.0f);
            Graphics.DrawTexture(Viewport(), rt, m);
            m.SetFloat("_Show", 0.0f);
            dirty = true;
        }
    }
}
