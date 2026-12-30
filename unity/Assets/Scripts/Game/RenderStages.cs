using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // render_stages.cpp: each arena is painted pictures, a backdrop and one per platform kind.
    // shortcut: whole platform pictures only (drawRows part 0): the front cuts and lamps serve RTX only, off by default; port them with RTX.
    public static class StageArt
    {
        // The picture row a solid, thin or small platform's top lies on, and a solid picture's painted rim past its ends.
        // The solid picture's top floor: its back and front rows, and its insets from each
        // end of the picture on its back and front rows; light: how strongly the effects light it (more at night).
        struct Arena
        {
            public string key;
            public float solidTop, thinTop, smallTop, edge, floorBack, floorFront, insetBack, insetFront, light;
        }
        static readonly Arena[] kArenas =  // by StageTheme
        {
            new Arena { key = "lunaire", solidTop = 26, thinTop = 10, smallTop = 26, edge = 9, floorBack = 3, floorFront = 48, insetBack = 30, insetFront = 4, light = 0.9f },
            new Arena { key = "givre", solidTop = 18, thinTop = 12, smallTop = 0, edge = 72, floorBack = 10, floorFront = 31, insetBack = 76, insetFront = 62, light = 0.6f },
            new Arena { key = "ecarlate", solidTop = 22, thinTop = 14, smallTop = 0, edge = 12, floorBack = 4, floorFront = 26, light = 1.0f },
            new Arena { key = "kurenai", solidTop = 54, thinTop = 10, smallTop = 0, edge = 125, floorBack = 30, floorFront = 77, insetBack = 142, insetFront = 108, light = 1.6f },
            new Arena { key = "nuees", solidTop = 72, thinTop = 18, smallTop = 10, edge = 10, floorBack = 58, floorFront = 115, insetBack = 72, insetFront = 4, light = 0.5f },
            // the three new arenas (tools/pixellab/pxa/arenas, 2x): measured on their cropped platform pictures
            new Arena { key = "volcano", solidTop = 48, thinTop = 16, smallTop = 0, edge = 44, floorBack = 8, floorFront = 92, insetBack = 90, insetFront = 4, light = 1.0f },
            new Arena { key = "temple", solidTop = 114, thinTop = 8, smallTop = 0, edge = 50, floorBack = 84, floorFront = 144, insetBack = 80, insetFront = 16, light = 0.8f },
            new Arena { key = "storm", solidTop = 52, thinTop = 4, smallTop = 0, edge = 60, floorBack = 16, floorFront = 76, insetBack = 80, insetFront = 44, light = 1.4f },
        };
        public static float LightGain(StageTheme t) => kArenas[(int)t].light;
        public static string Key(StageTheme t) => kArenas[(int)t].key;
        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        public struct Placed { public string name; public float top, l, k, w, h; public bool small; }

        // fighter_art.cpp pictureOf: loaded once; null when the arena paints no such part
        public static Texture2D Picture(string name)
        {
            if (!pictures.TryGetValue(name, out var t)) pictures[name] = t = Resources.Load<Texture2D>("Sprites/" + name);
            return t;
        }

        public static bool PictureSize(string name, out float w, out float h)
        {
            var t = Picture(name);
            w = t != null ? t.width : 0.0f;
            h = t != null ? t.height : 0.0f;
            return t != null;
        }

        static string PictureName(Arena a, string part) => "arena_" + a.key + "_" + part;

        // A solid picture's painted rim hangs past the platform's ends; thin and small ones overhang 10 px a side.
        public static bool Place(Platform p, StageTheme theme, out Placed o)
        {
            Arena a = kArenas[(int)theme];
            o = default;
            o.small = p.solid && p.rect.w < 300.0f && PictureSize(PictureName(a, "small"), out o.w, out o.h);
            o.name = PictureName(a, o.small ? "small" : p.solid ? "solid" : "thin");
            o.top = o.small ? a.smallTop : p.solid ? a.solidTop : a.thinTop;
            if (!PictureSize(o.name, out o.w, out o.h)) return false;
            if (p.solid && !o.small)
            {
                o.k = (float)(p.rect.w / (float)(o.w - (float)(2.0f * a.edge)));
                o.l = (float)(p.rect.x - (float)(a.edge * o.k));
            }
            else
            {
                o.k = (float)((float)(p.rect.w + 20.0f) / o.w);
                o.l = (float)(p.rect.x - 10.0f);
            }
            return true;
        }

        // A solid platform's top floor seen in depth (world units): its back edge, walk line and front edge, and its ends on
        // the back and front edges. False for a thin platform or a small island.
        public struct Floor { public float back, walk, front, leftBack, rightBack, leftFront, rightFront; }
        public static bool FloorOf(Platform p, StageTheme theme, out Floor f)
        {
            f = default;
            Arena a = kArenas[(int)theme];
            if (!p.solid || p.rect.w < 300.0f || !Place(p, theme, out var pl) || pl.small) return false;
            float k = pl.k, l = pl.l, r = l + pl.w * k;
            f = new Floor
            {
                back = p.rect.y - (a.solidTop - a.floorBack) * k, walk = p.rect.y, front = p.rect.y + (a.floorFront - a.solidTop) * k,
                leftBack = l + a.insetBack * k, rightBack = r - a.insetBack * k,
                leftFront = l + a.insetFront * k, rightFront = r - a.insetFront * k,
            };
            return true;
        }

        // The sky covers the screen and 40 px more each side, so the parallax never shows its edge. In the menus an arena
        // shows its thumb picture when it has one.
        public static void DrawBackground(StageTheme theme, float skyX, float skyY, bool menu = false)
        {
            string name = PictureName(kArenas[(int)theme], menu && Picture(PictureName(kArenas[(int)theme], "thumb")) != null ? "thumb" : "bg");
            if (!PictureSize(name, out float w, out float h)) return;
            const float bw = Rl.kScreenW + 80.0f, bh = Rl.kScreenH + 80.0f;
            float k = Maxf(bw / w, bh / h), kw = (float)(w * k), kh = (float)(h * k);
            Rl.DrawTexturePro(Picture(name), new UnityEngine.Rect(0, 0, w, h),
                              new UnityEngine.Rect((float)(skyX + (float)((float)(bw - kw) * 0.5f)), (float)(skyY + (float)((float)(bh - kh) * 0.5f)), kw, kh), Rl.WHITE);
        }

        // A card's picture: the middle of the sky, cropped to cover it.
        public static void DrawThumb(StageTheme theme, UnityEngine.Rect r)
        {
            string name = PictureName(kArenas[(int)theme], "thumb");
            if (Picture(name) == null) name = PictureName(kArenas[(int)theme], "bg");
            if (!PictureSize(name, out float w, out float h)) return;
            float k = Maxf(r.width / w, r.height / h), sw = r.width / k, sh = r.height / k;
            Rl.DrawTexturePro(Picture(name), new UnityEngine.Rect((w - sw) * 0.5f, (h - sh) * 0.5f, sw, sh), r, Rl.WHITE);
        }

        // Scaled as a whole, its proportions kept (stretched pixel art smears).
        public static void DrawPlatform(Platform p, StageTheme theme)
        {
            if (!Place(p, theme, out var pl)) return;
            Rl.DrawTexturePro(Picture(pl.name), new UnityEngine.Rect(0, 0, pl.w, pl.h),
                              new UnityEngine.Rect(pl.l, (float)(p.rect.y + (float)(-pl.top * pl.k)), (float)(pl.w * pl.k), (float)(pl.h * pl.k)), Rl.WHITE);
        }
    }
}
