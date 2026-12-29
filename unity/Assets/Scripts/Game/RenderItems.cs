using System;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // render_weapons.cpp's icons and render_body.cpp's portraits (the weapons on the stage: WeaponDrops).
    public static partial class Render
    {
        // A picture fitted in a size x size square around center.
        static bool DrawFitted(string name, Vector2 center, float size, float alpha = 1.0f)
        {
            if (!StageArt.PictureSize(name, out float w, out float h) || w <= 0.0f || h <= 0.0f) return false;
            float k = size / MathF.Max(w, h);
            Rl.DrawTexturePro(StageArt.Picture(name), new UnityEngine.Rect(0, 0, w, h),
                              new UnityEngine.Rect(center.x - w * k * 0.5f, center.y - h * k * 0.5f, w * k, h * k), Rl.WithAlpha(Rl.WHITE, alpha));
            return true;
        }

        public static bool DrawWeaponIcon(CharacterDef d, int slot, Vector2 center, float size, float alpha = 1.0f) =>
            DrawFitted(d.id + ((slot & 1) != 0 ? "_icon_b" : "_icon_a"), center, size, alpha);

        // The portrait, or without one the top of the still picture.
        public static void DrawPortrait(CharacterDef d, Vector2 center, float size)
        {
            if (DrawFitted(d.id + "_portrait", center, size)) return;
            string still = d.id + "_still";
            if (!StageArt.PictureSize(still, out float w, out float h) || w <= 0.0f || h <= 0.0f) return;
            float side = MathF.Min(w, h * 0.32f), k = size / side;
            Rl.DrawTexturePro(StageArt.Picture(still), new UnityEngine.Rect((w - side) * 0.5f, 0, side, side),
                              new UnityEngine.Rect(center.x - size * 0.5f, center.y - size * 0.5f, side * k, side * k), Rl.WHITE);
        }

        public static void DrawPortraitDisc(CharacterDef d, Vector2 center, float radius)
        {
            float side = radius * 1.41f;  // the square inside the disc
            Rl.BeginScissorMode((int)(center.x - side * 0.5f), (int)(center.y - side * 0.5f), (int)side, (int)side);
            DrawPortrait(d, center, radius * 1.9f);
            Rl.EndScissorMode();
        }
    }
}
