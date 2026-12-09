using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Ui;

namespace ClashHorizon.Game
{
    // render_items.cpp, render_weapons.cpp's icons and render_body.cpp's portraits.
    // shortcut: no beacon (the effects are off in the old game too) and no button over the hold bar until the devices (P4).
    public static partial class Render
    {
        static CharacterDef OwnerOf(WeaponItem it)
        {
            var all = Roster.All();
            return all[Math.Clamp(it.character, 0, all.Count - 1)];
        }

        static float BobOf(WeaponItem it, float time) => it.grounded ? MathF.Sin(time * 3.0f + it.age * 0.02f) * 5.0f : 0.0f;
        static bool BlinkedOut(WeaponItem it) => it.life < 120 && (it.life / 6) % 2 == 0;  // about to vanish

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

        // The weapons lying on the stage (whose they are: DrawItemPrompts).
        public static void DrawItems(Match m, float time)
        {
            foreach (var it in m.items)
                if (!BlinkedOut(it))
                    DrawWeaponIcon(OwnerOf(it), it.slot, new Vector2(it.pos.x, it.pos.y - 46.0f + BobOf(it, time)), 76.0f);
        }

        // Whose weapon: the owner's portrait in a ring, on the screen; above it, the hold so far.
        public static void DrawItemPrompts(Match m, Rl.Camera2D cam, float time)
        {
            foreach (var it in m.items)
            {
                if (BlinkedOut(it)) continue;
                var d = OwnerOf(it);
                Vector2 tag = Rl.GetWorldToScreen2D(new Vector2(it.pos.x, it.pos.y - 104.0f + BobOf(it, time)), cam);
                Rl.DrawCircleV(tag, 21.0f * cam.zoom, Rl.WithAlpha(Common.HitFxColor(d.weapons[it.slot & 1].fx), 0.9f));
                Rl.DrawCircleV(tag, 18.0f * cam.zoom, new Color32(24, 30, 34, 235));
                DrawPortraitDisc(d, tag, 18.0f * cam.zoom);
                if (!it.grounded) continue;
                Fighter owner = null;  // the closest one that does not have it yet (both, in a mirror match)
                foreach (var f in m.fighters)
                    if (f.Active() && ((f.weapons >> it.slot) & 1) == 0 && f.charIndex == it.character &&
                        (owner == null || (f.pos - it.pos).Len2() < (owner.pos - it.pos).Len2()))
                        owner = f;
                if (owner == null || it.hold <= 0) continue;  // (a human owner's button comes with the devices)
                var bar = new UnityEngine.Rect(tag.x - 34.0f, tag.y - 21.0f * cam.zoom - 17.0f, 68.0f, 9.0f);
                float k = MathF.Min(1.0f, it.hold / (float)Match.kPickupFrames);
                var shade = new Color32(12, 12, 18, 230);
                Slanted(Grow(bar, 2.0f), 4.0f, shade, shade);
                if (k > 0.0f) Slanted(new UnityEngine.Rect(bar.x, bar.y, bar.width * k, bar.height), 3.0f, kRed, kRedDark);
                SlantedOutline(Grow(bar, 2.0f), 4.0f, 1.5f, Rl.WHITE);
            }
        }
    }
}
