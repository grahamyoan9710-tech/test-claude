using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // The drawn arenas cut into layers (tools/maps2d): in a fight each layer slides against the camera at its own rate,
    // and the ambience plays from baked pictures. Kurenai: rain, lantern glow, mist, roof splashes, red lightning.
    // Lunaire: bobbing islands, twinkling stars, drifting clouds, a breathing moon, rising motes. The menus keep the
    // whole picture (arena_<key>_bg).
    public static class ArenaLayers
    {
        struct Layer { public string part; public float rate, bob, phase; }
        struct Lamp { public int layer; public float x, y, size; }  // backdrop px of the layer it hangs on

        static Layer L(string part, float rate, float bob = 0.0f, float phase = 0.0f) => new Layer { part = part, rate = rate, bob = bob, phase = phase };
        // rate: screen px per world unit of camera travel (the old single picture: 0.03); bob: backdrop px up and down.
        static readonly Layer[] kKurenai = { L("sky", 0.015f), L("far", 0.05f), L("near", 0.12f) };
        static readonly Layer[] kLunaire = { L("sky", 0.015f), L("mid", 0.05f, 2.0f, 1.0f), L("nearl", 0.12f, 3.0f, 0.0f), L("nearr", 0.12f, 3.0f, 2.2f) };
        static readonly Lamp[] kKurenaiLamps =
        {
            new Lamp { layer = 2, x = 1312, y = 49, size = 30 }, new Lamp { layer = 2, x = 1160, y = 124, size = 24 },
            new Lamp { layer = 2, x = 1330, y = 298, size = 34 }, new Lamp { layer = 2, x = 173, y = 341, size = 32 },
            new Lamp { layer = 2, x = 1127, y = 335, size = 26 }, new Lamp { layer = 2, x = 409, y = 352, size = 22 },
            new Lamp { layer = 2, x = 535, y = 353, size = 18 }, new Lamp { layer = 2, x = 624, y = 358, size = 14 },
            new Lamp { layer = 1, x = 998, y = 354, size = 12 }, new Lamp { layer = 1, x = 902, y = 359, size = 10 },
            new Lamp { layer = 1, x = 711, y = 365, size = 8 }, new Lamp { layer = 1, x = 766, y = 370, size = 6 },
        };
        static readonly Vector2[] kKurenaiRoofLamps = { new Vector2(65, 183), new Vector2(989, 183), new Vector2(400, 203), new Vector2(180, 203), new Vector2(655, 201), new Vector2(868, 201) };  // arena_kurenai_solid px
        static readonly Color32 kLamp = new Color32(255, 77, 51, 255), kMoon = new Color32(191, 153, 255, 255), kMote = new Color32(217, 153, 255, 255);
        const float kTau = 2.0f * kPi, kBob = 8.0f;  // the islands' bob, in seconds

        static Layer[] LayersOf(StageTheme t) => t == StageTheme.Kurenai ? kKurenai : t == StageTheme.Lunar ? kLunaire : null;
        static Texture2D Pic(StageTheme t, string part) => StageArt.Picture("arena_" + StageArt.Key(t) + "_" + part);
        public static bool Has(StageTheme t) => LayersOf(t) != null && Pic(t, "sky") != null;

        // StageArt.DrawBackground's cover (the screen and 40 px more each side): each layer slides by 40 px at most.
        struct Frame { public float x, y, k; }
        static Frame At(Texture2D sky, float dx, float dy, float rate, float bob)
        {
            const float bw = Rl.kScreenW + 80.0f, bh = Rl.kScreenH + 80.0f;
            float k = Maxf(bw / sky.width, bh / sky.height);
            float sx = Clampf(-dx * rate, -40.0f, 40.0f), sy = Clampf(-dy * rate * 0.5f + bob * k, -40.0f, 40.0f);
            return new Frame { x = -40.0f + sx + (bw - sky.width * k) * 0.5f, y = -40.0f + sy + (bh - sky.height * k) * 0.5f, k = k };
        }

        static void Put(Texture2D tex, Frame f, float ax, float ay, Color32 tint)
        {
            if (tex == null) return;
            Rl.DrawTexturePro(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new UnityEngine.Rect(f.x + ax * f.k, f.y + ay * f.k, tex.width * f.k, tex.height * f.k), tint);
        }

        // A soft round light (amb_lamp_glow: a Gaussian over 6 sigma) of sigma r around (x, y), added.
        static void Glow(float x, float y, float r, Color32 c, float a)
        {
            var g = StageArt.Picture("amb_lamp_glow");
            if (g == null || a <= 0.0f) return;
            Rl.DrawTexturePro(g, new UnityEngine.Rect(0, 0, g.width, g.height), new UnityEngine.Rect(x - 3.0f * r, y - 3.0f * r, 6.0f * r, 6.0f * r), Rl.WithAlpha(c, a));
        }

        // A tile that wraps (amb_*: repeat), scrolled by (ox, oy) texture px, over the whole screen at 2 texture px per unit.
        static void Tile(string name, float ox, float oy)
        {
            var t = StageArt.Picture(name);
            if (t == null) return;
            Rl.DrawTexturePro(t, new UnityEngine.Rect(Wrap(ox, t.width), Wrap(oy, t.height), 2.0f * Rl.kScreenW, 2.0f * Rl.kScreenH),
                              new UnityEngine.Rect(0, 0, Rl.kScreenW, Rl.kScreenH), Rl.WHITE);
        }

        static float Wrap(float v, float m) => ((v % m) + m) % m;
        static float Flicker(int i, float time)
        {
            float a = kTau * (time % 6.0f) / 6.0f;
            return 1.0f + 0.10f * MathF.Sin(5.0f * a + i * 2.399f) + 0.06f * MathF.Sin(13.0f * a + i * 1.7f);
        }

        // Red lightning over Kurenai: a double flash every 9 s.
        static float Lightning(float time)
        {
            float u = time % 9.0f, f = 0.0f;
            if (u >= 2.10f) f += MathF.Exp(-(u - 2.10f) / 0.09f);
            if (u >= 2.32f) f += 0.7f * MathF.Exp(-(u - 2.32f) / 0.09f);
            return f;
        }

        static float Hash(int a, int b)
        {
            uint h = (uint)a * 374761393u + (uint)b * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / 4294967296.0f;
        }

        // In place of StageArt.DrawBackground in a fight (camera dx, dy as Render.DrawBackground clamps them); false when
        // the arena has no layers.
        public static bool DrawBack(StageTheme t, float dx, float dy, float time)
        {
            var layers = LayersOf(t);
            var sky = layers != null ? Pic(t, "sky") : null;
            if (sky == null) return false;
            var blend = Rl.CurrentBlend;
            float flash = t == StageTheme.Kurenai ? Lightning(time) : 0.0f, a = kTau * (time % 16.0f) / 16.0f;
            for (int i = 0; i < layers.Length; ++i)
            {
                var ly = layers[i];
                var f = At(sky, dx, dy, ly.rate, ly.bob * MathF.Sin(kTau * (time % kBob) / kBob + ly.phase));
                var pic = Pic(t, ly.part);
                Put(pic, f, 0, 0, Rl.WHITE);
                Rl.BeginBlendMode(Rl.Blend.Additive);
                if (flash > 0.01f)  // the lightning lights the sky red, the town a little
                    Put(pic, f, 0, 0, i == 0 ? Rl.WithAlpha(new Color32(255, 110, 128, 255), MathF.Min(1.0f, flash)) : Rl.WithAlpha(Rl.WHITE, (i == 1 ? 0.5f : 0.25f) * MathF.Min(1.0f, flash)));
                if (i == 0)
                {
                    if (t == StageTheme.Lunar)
                    {
                        for (int s = 0; s < 3; ++s)  // three star groups twinkling on their own beats
                            Put(Pic(t, "stars" + (s + 1)), f, 0, 0, Rl.WithAlpha(Rl.WHITE, MathF.Max(0.0f, MathF.Sin((3 + s) * a + 2.1f * s))));
                        Glow(f.x + 940.0f * f.k, f.y + 150.0f * f.k, 150.0f * f.k, kMoon, 0.10f + 0.04f * MathF.Sin(a));
                    }
                    Rl.BeginBlendMode(blend);
                    for (int j = 0; j < 2; ++j)  // two cloud banks drifting across, fading in and out
                    {
                        float u = (time / 16.0f + 0.5f * j) % 1.0f, fade = MathF.Sin(kPi * u);
                        if (t == StageTheme.Kurenai) Put(Pic(t, "wisp"), f, 1160.0f - 520.0f * u, 40.0f + 50.0f * j, Rl.WithAlpha(Rl.WHITE, fade));
                        else Put(Pic(t, "wisp"), f, 420.0f + 500.0f * u, 330.0f + 40.0f * j, Rl.WithAlpha(Rl.WHITE, fade));
                    }
                }
                if (t == StageTheme.Kurenai)
                {
                    Rl.BeginBlendMode(Rl.Blend.Additive);
                    for (int j = 0; j < kKurenaiLamps.Length; ++j)
                    {
                        var lp = kKurenaiLamps[j];
                        if (lp.layer != i) continue;
                        float fl = Flicker(j, time), x = f.x + lp.x * f.k, y = f.y + lp.y * f.k;
                        Glow(x, y, lp.size * f.k * 1.4f, kLamp, 0.40f * fl);
                        Glow(x, y, lp.size * f.k * 0.45f, kLamp, 0.30f * (fl - 0.85f));
                    }
                    Rl.BeginBlendMode(blend);
                    var mist = StageArt.Picture("amb_kurenai_mist");
                    if (i == 1 && mist != null)  // mist rolling down the far street
                        Rl.DrawTexturePro(mist, new UnityEngine.Rect(Wrap(time / 20.0f * mist.width, mist.width), 0, sky.width, mist.height),
                                          new UnityEngine.Rect(f.x, f.y + 330.0f * f.k, sky.width * f.k, mist.height * f.k), Rl.WHITE);
                }
                Rl.BeginBlendMode(blend);
            }
            if (t == StageTheme.Kurenai)  // far rain, behind the roofs we fight on
            {
                Rl.BeginBlendMode(Rl.Blend.Additive);
                float v = 1066.0f * (time % 60.0f);
                Tile("amb_kurenai_rain_far", 0.18f * v + 0.6f * dx, -v);
                Rl.BeginBlendMode(blend);
            }
            return true;
        }

        // In the camera, after the platforms: Kurenai's roof lanterns glow and rain splashes on the roof's floor.
        public static void DrawWorld(Match m, float time)
        {
            var theme = m.Stage().theme;
            if (theme != StageTheme.Kurenai || !Has(theme)) return;
            var splash = StageArt.Picture("amb_splash");
            var blend = Rl.CurrentBlend;
            foreach (var p in m.platforms)
            {
                if (!p.solid || !StageArt.Place(p, theme, out var pl) || pl.small) continue;
                Rl.BeginBlendMode(Rl.Blend.Additive);
                for (int j = 0; j < kKurenaiRoofLamps.Length; ++j)
                {
                    var q = kKurenaiRoofLamps[j];
                    Glow(pl.l + q.x * pl.k, p.rect.y + (q.y - pl.top) * pl.k, 30.0f, kLamp, 0.38f * Flicker(kKurenaiLamps.Length + j, time));
                }
                Rl.BeginBlendMode(blend);
                if (splash == null || !StageArt.FloorOf(p, theme, out var fl)) continue;
                for (int i = 0; i < 70; ++i)  // each splash plays its 4 frames once per 6 s, somewhere new each time
                {
                    float t0 = 6.0f * Hash(i, 0), age = Wrap(time - t0, 6.0f);
                    int frame = (int)(age * 24.0f), n = (int)MathF.Floor((time - t0) / 6.0f);
                    if (frame > 3) continue;
                    float x = Lerpf(fl.leftFront + 10.0f, fl.rightFront - 10.0f, Hash(i, 2 * n + 1)), y = Lerpf(fl.back + 4.0f, fl.front - 4.0f, Hash(i, 2 * n + 2));
                    Rl.DrawTexturePro(splash, new UnityEngine.Rect(frame * 14, 0, 14, 8), new UnityEngine.Rect(x - 3.5f, y - 2.0f, 7.0f, 4.0f), Rl.WHITE);
                }
            }
        }

        // On the screen, over the fight: Kurenai's near rain, Lunaire's rising motes.
        public static void DrawFront(StageTheme t, Vec2 cam, float time)
        {
            if (!Has(t)) return;
            float dx = Clampf(cam.x, -1200.0f, 1200.0f);
            var blend = Rl.CurrentBlend;
            Rl.BeginBlendMode(Rl.Blend.Additive);
            if (t == StageTheme.Kurenai)
            {
                float v = 1654.0f * (time % 60.0f);
                Tile("amb_kurenai_rain_near", 0.22f * v + 2.4f * dx, -v);
            }
            else
            {
                var mote = StageArt.Picture("amb_mote_glow");
                float H = Rl.kScreenH + 40.0f, a = kTau * (time % 16.0f) / 16.0f;
                for (int i = 0; mote != null && i < 70; ++i)
                {
                    float laps = Hash(i, 3) > 0.5f ? 2.0f : 1.0f, s = Hash(i, 4) > 0.66f ? 2.0f : 1.0f;
                    float y = Wrap(Hash(i, 2) * H - laps * H * (time % 16.0f) / 16.0f, H) - 20.0f;
                    float x = Wrap(Hash(i, 1) * Rl.kScreenW + 6.0f * MathF.Sin(2.0f * a + i) - 0.6f * dx, Rl.kScreenW);
                    float r = 7.0f * s;
                    Rl.DrawTexturePro(mote, new UnityEngine.Rect(0, 0, mote.width, mote.height), new UnityEngine.Rect(x - r, y - r, 2.0f * r, 2.0f * r), Rl.WithAlpha(kMote, 0.7f));
                }
            }
            Rl.BeginBlendMode(blend);
        }
    }
}
