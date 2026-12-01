using System;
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

        public enum Blend { Frame, Additive, Copy }  // ui::frameBlend, BLEND_ADDITIVE, plain overwrite

        // Camera2D without rotation (the game never turns it): screen = (world - target) * zoom + offset
        public struct Camera2D { public Vector2 offset, target; public float zoom; }

        const float kDeg2Rad = 3.14159265358979323846f / 180.0f;  // raylib's DEG2RAD
        static readonly int[] kQuadTris = { 0, 1, 2, 0, 2, 3 };  // rlgl's index order for a quad
        static Material mat;
        static Texture bound;
        static Blend blend = Blend.Frame;
        static bool dirty = true;
        static RenderTexture prevTarget;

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
            GL.LoadPixelMatrix(0, rt.width, rt.height, 0);  // raylib's origin: top left, y down
            dirty = true;
        }

        public static void EndTextureMode()
        {
            GL.PopMatrix();
            RenderTexture.active = prevTarget;
        }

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
                _ => (BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, BlendMode.One, BlendMode.OneMinusSrcAlpha),
            };
            m.SetFloat("_Src", (float)src);
            m.SetFloat("_Dst", (float)dst);
            m.SetFloat("_SrcA", (float)srcA);
            m.SetFloat("_DstA", (float)dstA);
        }

        // Binds a texture (null: white, for shapes) and the blend before a GL.Begin.
        static void Use(Texture t)
        {
            if (t == null) t = Texture2D.whiteTexture;
            if (!dirty && t == bound) return;
            var m = Mat;
            m.mainTexture = t;
            SetBlend(m, blend);
            m.SetPass(0);
            bound = t;
            dirty = false;
        }

        static void V(float x, float y, Color32 c)
        {
            GL.MultiTexCoord3(1, c.r / 255.0f, c.g / 255.0f, c.b / 255.0f);
            GL.MultiTexCoord2(2, c.a / 255.0f, 0.0f);
            GL.Vertex3(x, y, 0.0f);
        }

        // A full-target quad instead of GL.Clear, which would gamma-convert the colour.
        public static void ClearBackground(Color32 c)
        {
            var keep = blend;
            BeginBlendMode(Blend.Copy);
            DrawRectangle(0, 0, RenderTexture.active.width, RenderTexture.active.height, c);
            BeginBlendMode(keep);
        }

        // Covers pixels x..x+w-1, y..y+h-1, like raylib's two triangles on integer corners.
        public static void DrawRectangle(int x, int y, int w, int h, Color32 c)
        {
            Use(null);
            GL.Begin(GL.TRIANGLES);
            V(x, y, c); V(x, y + h, c); V(x + w, y, c);
            V(x + w, y, c); V(x, y + h, c); V(x + w, y + h, c);
            GL.End();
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
            Vector2 P(float deg) => new Vector2((float)(c.x + (float)(MathF.Cos(kDeg2Rad * deg) * r)),
                                                (float)(c.y + (float)(MathF.Sin(kDeg2Rad * deg) * r)));
            Use(null);
            GL.Begin(GL.TRIANGLES);
            for (int i = 0; i < 36; ++i)
            {
                Vector2 a = P(i * 10.0f), b = P(i * 10.0f + 10.0f);
                V(c.x, c.y, col); V(b.x, b.y, col); V(a.x, a.y, col);
            }
            GL.End();
        }

        // An rlgl quad: corners q in draw order, uv in raylib's top-down texture space.
        public static void TexQuad(Texture t, Vector2[] q, Vector2[] uv, Color32 c)
        {
            Use(t);
            GL.Begin(GL.TRIANGLES);
            foreach (int k in kQuadTris)
            {
                GL.TexCoord2(uv[k].x, 1.0f - uv[k].y);  // Unity textures are stored bottom-up
                V(q[k].x, q[k].y, c);
            }
            GL.End();
        }

        // DrawTexturePro with origin {0, 0} and rotation 0: corners TL, BL, BR, TR.
        // shortcut: no flip (a negative source width); stage pictures never flip, add it when a caller does.
        public static void DrawTexturePro(Texture t, Rect src, Rect dst, Color32 tint)
        {
            float w = t.width, h = t.height, x1 = (float)(dst.x + dst.width), y1 = (float)(dst.y + dst.height);
            float u0 = src.x / w, v0 = src.y / h, u1 = (float)(src.x + src.width) / w, v1 = (float)(src.y + src.height) / h;
            TexQuad(t, new[] { new Vector2(dst.x, dst.y), new Vector2(dst.x, y1), new Vector2(x1, y1), new Vector2(x1, dst.y) },
                    new[] { new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0) }, tint);
        }

        // GetCameraMatrix2D without rotation, on the modelview like rlgl: screen = world * zoom + (offset - target * zoom).
        public static void BeginMode2D(Camera2D c)
        {
            var m = Matrix4x4.identity;
            m.m00 = m.m11 = c.zoom;
            m.m03 = (float)((float)(-c.target.x * c.zoom) + c.offset.x);
            m.m13 = (float)((float)(-c.target.y * c.zoom) + c.offset.y);
            GL.PushMatrix();
            GL.MultMatrix(m);
            dirty = true;  // the next draw sets its pass again under the new matrix
        }

        public static void EndMode2D()
        {
            GL.PopMatrix();
            dirty = true;
        }

        // Puts the frame on screen; call from OnGUI.
        // shortcut: stretches to the window, letterbox when windows of another ratio matter.
        public static void Show(RenderTexture rt)
        {
            if (Event.current.type != EventType.Repaint) return;
            var m = Mat;
            SetBlend(m, Blend.Copy);
            m.SetFloat("_Show", 1.0f);
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), rt, m);
            m.SetFloat("_Show", 0.0f);
            dirty = true;
        }
    }
}
