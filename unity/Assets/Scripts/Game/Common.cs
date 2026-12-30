using System;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    public enum FontKind { Ui, Title, Damage, Display, Body }

    // common.hpp: the slot colours and the text helpers.
    public static class Common
    {
        static readonly Color32[] kPorts = { new Color32(255, 79, 79, 255), new Color32(79, 155, 255, 255),
                                             new Color32(255, 200, 61, 255), new Color32(62, 214, 138, 255) };
        public static Color32 PortColor(int port) => kPorts[port & 3];
        public static Color32 TeamColor(int team) => team == 1 ? kPorts[1] : kPorts[0];
        public static Color32 SlotColor(Fighter f) => f.inTeam ? TeamColor(f.team) : PortColor(f.port);

        // An element's colour: its weapons' rings, its hit sparks.
        public static Color32 HitFxColor(HitFx f) => f switch
        {
            HitFx.Fire => new Color32(255, 120, 40, 255), HitFx.Electric => new Color32(120, 230, 255, 255),
            HitFx.Slash => new Color32(210, 230, 255, 255), HitFx.Dark => new Color32(150, 70, 220, 255),
            HitFx.Magic => new Color32(255, 130, 220, 255), HitFx.Shadow => new Color32(150, 90, 230, 255),
            HitFx.Ice => new Color32(140, 210, 255, 255), HitFx.Star => new Color32(190, 140, 255, 255),
            HitFx.Water => new Color32(60, 170, 240, 255), HitFx.Rose => new Color32(245, 100, 170, 255),
            HitFx.Lightning => new Color32(240, 50, 60, 255), HitFx.Light => new Color32(255, 226, 140, 255),
            HitFx.Wind => new Color32(80, 220, 190, 255), HitFx.Arcane => new Color32(170, 110, 240, 255),
            HitFx.Sand => new Color32(230, 180, 70, 255), HitFx.Blood => new Color32(200, 30, 44, 255),
            HitFx.Moon => new Color32(130, 100, 230, 255), HitFx.Sun => new Color32(255, 190, 70, 255),
            HitFx.Nature => new Color32(90, 210, 140, 255), _ => new Color32(255, 234, 190, 255),
        };

        // Its glow: combo counters, weapon names.
        public static Color32 HitFxGlow(HitFx f) => f switch
        {
            HitFx.Blood => new Color32(255, 150, 150, 255), HitFx.Dark => new Color32(220, 180, 255, 255),
            HitFx.Lightning => new Color32(255, 170, 170, 255), _ => MixColor(HitFxColor(f), Rl.WHITE, 0.55f),
        };

        public static Color32 MixColor(Color32 a, Color32 b, float t)
        {
            t = Math.Clamp(t, 0.0f, 1.0f);
            static byte L(byte x, byte y, float t) => (byte)(x + (y - x) * t);  // truncates like the C++ cast
            return new Color32(L(a.r, b.r, t), L(a.g, b.g, t), L(a.b, b.b, t), L(a.a, b.a, t));
        }

        // common.hpp percentColor, « Ligne d'horizon »: Éclat, gold from 60 %, coral from 110 %, then red
        public static Color32 PercentColor(float p)
        {
            if (p < 60.0f) return MixColor(new Color32(255, 243, 230, 255), new Color32(255, 200, 112, 255), p / 60.0f);
            if (p < 110.0f) return MixColor(new Color32(255, 200, 112, 255), new Color32(255, 122, 82, 255), (p - 60.0f) / 50.0f);
            if (p < 170.0f) return MixColor(new Color32(255, 122, 82, 255), new Color32(232, 52, 44, 255), (p - 110.0f) / 60.0f);
            return MixColor(new Color32(232, 52, 44, 255), new Color32(150, 20, 28, 255), MathF.Min(1.0f, (p - 170.0f) / 80.0f));
        }

        // The old game's SDF and bitmap faces of a kind share one font here.
        static Rl.GameFont[] fonts;
        public static Rl.GameFont GameFont(FontKind k)
        {
            if (fonts == null)
            {
                var inter = new Rl.GameFont("Inter-Medium", 2048, 1984, -494);
                fonts = new[] { inter, new Rl.GameFont("ArchivoExtraCondensed-ExtraBold", 1000, 878, -210),
                                new Rl.GameFont("Exo2-BlackItalic", 1000, 999, -201),
                                new Rl.GameFont("ArchivoExpanded-ExtraBold", 1000, 878, -210), inter };
            }
            return fonts[(int)k];
        }

        public static float TextSpacing(float size, FontKind k) => k == FontKind.Title ? size * 0.03f : k == FontKind.Display ? size * 0.035f
                                                                : k == FontKind.Damage || k == FontKind.Body ? 0.0f : size * 0.01f;
        internal static float FontScale(FontKind k) => k switch
        {
            FontKind.Title => 0.99f, FontKind.Damage => 1.1f, FontKind.Display => 1.088f, FontKind.Body => 1.21f, _ => 0.836f,
        };
        internal static float FontRaise(FontKind k) => k == FontKind.Title ? 0.136f : k == FontKind.Ui ? -0.08f : 0.0f;

        // The top y that centres a kind's capitals on cy.
        public static float CapsY(float cy, float size, FontKind k) => cy - size * (k switch
        {
            FontKind.Title => 0.351f, FontKind.Damage => 0.6f, FontKind.Display => 0.535f, FontKind.Body => 0.605f, _ => 0.498f,
        });

        public static float TextWidth(string text, float size, FontKind k = FontKind.Ui)
        {
            float s = size * FontScale(k);
            return Rl.MeasureTextEx(GameFont(k), text, s, TextSpacing(s, k)).x;
        }

        public static void DrawText(string text, float x, float y, float size, Color32 col, FontKind k = FontKind.Ui)
        {
            float s = size * FontScale(k);
            Rl.DrawTextEx(GameFont(k), text, new Vector2(x, y - size * FontRaise(k)), s, TextSpacing(s, k), col);
        }

        public static void DrawTextOutlined(string text, float x, float y, float size, Color32 col, Color32 outline, float thick = -1.0f,
                                            FontKind k = FontKind.Ui)
        {
            if (thick < 0.0f) thick = MathF.Max(1.5f, size * 0.07f);
            if (thick > 0.0f && outline.a > 0)
            {
                int dirs = thick > 3.0f ? 16 : 8;
                for (int i = 0; i < dirs; ++i)
                {
                    float a = i * 2.0f * MathF.PI / dirs;
                    DrawText(text, x + MathF.Cos(a) * thick, y + MathF.Sin(a) * thick, size, outline, k);
                }
            }
            DrawText(text, x, y, size, col, k);
        }

        // The fiche's title (screen_gallery.cpp), the name on a fighter's card.
        public static string Nick(CharacterDef d) => d.id switch
        {
            "p02" => "GIVRE STELLAIRE", "p03" => "BRASIER ROUGE", "p07" => "FOUDRE ROUGE", "p08" => "LUMIÈRE BLANCHE", "h01" => "HAKUEN", "h02" => "FUYURI", "h03" => "SHIDEN",
            _ => d.series.ToUpperInvariant(),
        };
    }
}
