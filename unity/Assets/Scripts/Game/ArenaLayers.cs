using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // The drawn arenas cut into layers (tools/maps2d): in a fight each layer slides against the camera at its own rate,
    // and the ambience plays from baked pictures. Kurenai: rain, lantern glow, mist, roof splashes, red lightning.
    // Lunaire: bobbing islands, twinkling stars, drifting clouds, a breathing moon, rising motes. Volcano Forge: glowing
    // forges, running lava falls, smoke, embers, a lava surge. Sunken Temple: light rays, a fish school, bubbles, specks.
    // Storm Train: rain, clouds and poles rushing past, lightning, blinking signal lamps, wheel sparks. The menus keep the
    // whole picture (arena_<key>_bg).
    public static class ArenaLayers
    {
        struct Layer { public string part; public float rate, bob, phase; }
        struct Lamp { public int layer; public float x, y, size; }  // backdrop px of the layer it hangs on
        struct Fall { public int layer; public float x, y; public string name; }  // a lava fall's 8-frame strip, added

        static Layer L(string part, float rate, float bob = 0.0f, float phase = 0.0f) => new Layer { part = part, rate = rate, bob = bob, phase = phase };
        static Lamp P(int layer, float x, float y, float size) => new Lamp { layer = layer, x = x, y = y, size = size };
        // rate: screen px per world unit of camera travel (the old single picture: 0.03); bob: backdrop px up and down.
        static readonly Layer[] kKurenai = { L("sky", 0.015f), L("far", 0.05f), L("near", 0.12f) };
        static readonly Layer[] kLunaire = { L("sky", 0.015f), L("mid", 0.05f, 2.0f, 1.0f), L("nearl", 0.12f, 3.0f, 0.0f), L("nearr", 0.12f, 3.0f, 2.2f) };
        static readonly Layer[] kThree = { L("sky", 0.015f), L("mid", 0.05f), L("near", 0.12f) };  // the three new arenas
        static readonly Lamp[] kKurenaiLamps =
        {
            P(2, 1312, 49, 30), P(2, 1160, 124, 24), P(2, 1330, 298, 34), P(2, 173, 341, 32), P(2, 1127, 335, 26), P(2, 409, 352, 22),
            P(2, 535, 353, 18), P(2, 624, 358, 14), P(1, 998, 354, 12), P(1, 902, 359, 10), P(1, 711, 365, 8), P(1, 766, 370, 6),
        };
        // forge mouths, the tops of the lava falls, the caldera (its surge: kVolcanoSurge) and the lava under it
        static readonly Lamp[] kVolcanoLamps =
        {
            P(1, 90, 370, 44), P(1, 344, 370, 30), P(1, 210, 470, 36), P(1, 890, 412, 20), P(1, 1030, 410, 30),
            P(2, 1228, 392, 30), P(2, 1130, 584, 30), P(0, 760, 644, 96), P(0, 824, 744, 48),
        };
        const int kVolcanoSurge = 7;
        static readonly Fall[] kVolcanoFalls =  // tools/maps2d/export_newmaps.py FALLS, at 2x
        {
            new Fall { layer = 1, x = 168, y = 448, name = "fall1" }, new Fall { layer = 2, x = 1096, y = 496, name = "fall2" },
            new Fall { layer = 0, x = 740, y = 524, name = "fall3" },
        };
        static readonly Vector2[] kKurenaiRoofLamps = { new Vector2(65, 183), new Vector2(989, 183), new Vector2(400, 203), new Vector2(180, 203), new Vector2(655, 201), new Vector2(868, 201) };  // arena_kurenai_solid px
        static readonly Vector2[] kStormSparks = { new Vector2(170, 225), new Vector2(565, 225) };  // arena_storm_solid px: the two bogies
        static readonly Color32 kLamp = new Color32(255, 77, 51, 255), kMoon = new Color32(191, 153, 255, 255), kMote = new Color32(217, 153, 255, 255);
        static readonly Color32 kLava = new Color32(255, 107, 31, 255), kEmber = new Color32(255, 140, 51, 255), kSpeck = new Color32(179, 255, 242, 255);
        static readonly Color32 kSignal = new Color32(255, 191, 89, 255), kSpark = new Color32(255, 179, 77, 255), kRay = new Color32(140, 255, 235, 255);
        const float kTau = 2.0f * kPi, kBob = 8.0f;  // the islands' bob, in seconds

        static Layer[] LayersOf(StageTheme t) => t == StageTheme.Kurenai ? kKurenai : t == StageTheme.Lunar ? kLunaire
            : t == StageTheme.Volcano || t == StageTheme.Temple || t == StageTheme.Storm ? kThree : null;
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

        static void Put(Texture2D tex, Frame f, float ax, float ay, Color32 tint, float scale = 1.0f)
        {
            if (tex == null) return;
            Rl.DrawTexturePro(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new UnityEngine.Rect(f.x + ax * f.k, f.y + ay * f.k, tex.width * f.k * scale, tex.height * f.k * scale), tint);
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

        // A double flash: Kurenai's red lightning every 9 s; the storm's two bolts (which: 0 or 1) in an 8 s cycle.
        static float Flash(float u, float t0, float gap) => (u >= t0 ? MathF.Exp(-(u - t0) / 0.09f) : 0.0f) + (u >= t0 + gap ? 0.7f * MathF.Exp(-(u - t0 - gap) / 0.09f) : 0.0f);
        static float Lightning(float time) => Flash(time % 9.0f, 2.10f, 0.22f);
        static float Storm(float time, out int which)
        {
            float u = time % 8.0f, a = Flash(u, 2.0f, 0.2f), b = Flash(u, 5.6f, 0.2f);
            which = b > a ? 1 : 0;
            return MathF.Max(a, b);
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
            int bolt = 0;
            float flash = t == StageTheme.Kurenai ? Lightning(time) : t == StageTheme.Storm ? Storm(time, out bolt) : 0.0f;
            float a = kTau * (time % 16.0f) / 16.0f, a8 = kTau * (time % 8.0f) / 8.0f;
            for (int i = 0; i < layers.Length; ++i)
            {
                var ly = layers[i];
                var f = At(sky, dx, dy, ly.rate, ly.bob * MathF.Sin(kTau * (time % kBob) / kBob + ly.phase));
                var pic = Pic(t, ly.part);
                Put(pic, f, 0, 0, Rl.WHITE);
                Rl.BeginBlendMode(Rl.Blend.Additive);
                if (flash > 0.01f)  // the lightning lights the sky, the scenery a little
                {
                    float k = MathF.Min(1.0f, flash);
                    if (t == StageTheme.Kurenai)
                        Put(pic, f, 0, 0, i == 0 ? Rl.WithAlpha(new Color32(255, 110, 128, 255), k) : Rl.WithAlpha(Rl.WHITE, (i == 1 ? 0.5f : 0.25f) * k));
                    else
                        Put(pic, f, 0, 0, Rl.WithAlpha(new Color32(200, 210, 255, 255), (i == 0 ? 0.5f : i == 1 ? 0.2f : 0.1f) * k));
                }
                if (i == 0)
                {
                    if (t == StageTheme.Lunar)
                    {
                        for (int s = 0; s < 3; ++s)  // three star groups twinkling on their own beats
                            Put(Pic(t, "stars" + (s + 1)), f, 0, 0, Rl.WithAlpha(Rl.WHITE, MathF.Max(0.0f, MathF.Sin((3 + s) * a + 2.1f * s))));
                        Glow(f.x + 940.0f * f.k, f.y + 150.0f * f.k, 150.0f * f.k, kMoon, 0.10f + 0.04f * MathF.Sin(a));
                    }
                    if (t == StageTheme.Temple)
                        for (int j = 0; j < 2; ++j)  // two sets of light rays breathing out of step (drawn at the backdrop's half size)
                            Put(Pic(t, "rays" + (j + 1)), f, 0, 0, Rl.WithAlpha(kRay, 0.2f * (0.6f + 0.4f * MathF.Sin(a8 * (1 + j) + 2.1f * j))), 2.0f);
                    Rl.BeginBlendMode(blend);
                    if (t == StageTheme.Storm && flash > 0.01f)
                        Put(Pic(t, "bolt" + (bolt + 1)), f, 0, 0, Rl.WithAlpha(Rl.WHITE, MathF.Min(1.0f, 2.0f * flash)));
                    var wisp = Pic(t, "wisp");
                    for (int j = 0; wisp != null && j < 3; ++j)  // cloud banks or smoke drifting across, fading in and out
                    {
                        float u = (time / 16.0f + 0.5f * j) % 1.0f, fade = MathF.Sin(kPi * u);
                        if (t == StageTheme.Kurenai && j < 2) Put(wisp, f, 1160.0f - 520.0f * u, 40.0f + 50.0f * j, Rl.WithAlpha(Rl.WHITE, fade));
                        else if (t == StageTheme.Lunar && j < 2) Put(wisp, f, 420.0f + 500.0f * u, 330.0f + 40.0f * j, Rl.WithAlpha(Rl.WHITE, fade));
                        else if (t == StageTheme.Volcano && j < 2) Put(wisp, f, 940.0f - 660.0f * u, 120.0f + 140.0f * j, Rl.WithAlpha(Rl.WHITE, fade));
                        else if (t == StageTheme.Storm)  // blown past fast: the train runs right to left
                        {
                            u = (time / 4.0f + j / 3.0f) % 1.0f;
                            Put(wisp, f, 1200.0f - 1400.0f * u, 20.0f + 70.0f * j, Rl.WithAlpha(Rl.WHITE, MathF.Sin(kPi * u)));
                        }
                    }
                    if (t == StageTheme.Temple)  // a fish school crossing the far water, waving as one
                    {
                        float u = (time / 16.0f) % 1.0f;
                        Put(Pic(t, "fish"), f, 1370.0f - 1640.0f * u, 248.0f + 12.0f * MathF.Sin(3.0f * kTau * u), Rl.WHITE);
                    }
                }
                var lamps = t == StageTheme.Kurenai ? kKurenaiLamps : t == StageTheme.Volcano ? kVolcanoLamps : null;
                if (lamps != null)
                {
                    Rl.BeginBlendMode(Rl.Blend.Additive);
                    for (int j = 0; j < lamps.Length; ++j)
                    {
                        var lp = lamps[j];
                        if (lp.layer != i) continue;
                        float fl = Flicker(j, time), x = f.x + lp.x * f.k, y = f.y + lp.y * f.k;
                        if (t == StageTheme.Kurenai)
                        {
                            Glow(x, y, lp.size * f.k * 1.4f, kLamp, 0.40f * fl);
                            Glow(x, y, lp.size * f.k * 0.45f, kLamp, 0.30f * (fl - 0.85f));
                        }
                        else  // the caldera surges now and then
                            Glow(x, y, lp.size * f.k * 1.4f, kLava, 0.32f * fl * (j == kVolcanoSurge ? 1.0f + 1.2f * MathF.Exp(-Wrap(time - 5.0f, 8.0f) / 0.6f) : 1.0f));
                    }
                }
                if (t == StageTheme.Volcano)  // bright bands running down the lava falls
                {
                    Rl.BeginBlendMode(Rl.Blend.Additive);
                    int frame = (int)(time * 13.6f) % 8;
                    foreach (var fa in kVolcanoFalls)
                    {
                        var strip = Pic(t, fa.name);
                        if (fa.layer != i || strip == null) continue;
                        float fw = strip.width / 8.0f;
                        Rl.DrawTexturePro(strip, new UnityEngine.Rect(frame * fw, 0, fw, strip.height),
                                          new UnityEngine.Rect(f.x + fa.x * f.k, f.y + fa.y * f.k, fw * f.k, strip.height * f.k), Rl.WHITE);
                    }
                }
                Rl.BeginBlendMode(blend);
                var mist = t == StageTheme.Kurenai ? StageArt.Picture("amb_kurenai_mist") : null;
                if (i == 1 && mist != null)  // mist rolling down the far street
                    Rl.DrawTexturePro(mist, new UnityEngine.Rect(Wrap(time / 20.0f * mist.width, mist.width), 0, sky.width, mist.height),
                                      new UnityEngine.Rect(f.x, f.y + 330.0f * f.k, sky.width * f.k, mist.height * f.k), Rl.WHITE);
            }
            if (t == StageTheme.Storm)  // telegraph poles whipping past behind the train, about two a second
            {
                var poles = StageArt.Picture("amb_storm_poles");
                if (poles != null)
                    Rl.DrawTexturePro(poles, new UnityEngine.Rect(Wrap(1472.0f * time + 0.3f * dx, poles.width), 0, Rl.kScreenW, poles.height),
                                      new UnityEngine.Rect(0, 0.23f * Rl.kScreenH, Rl.kScreenW, poles.height), Rl.WHITE);
            }
            if (t == StageTheme.Kurenai || t == StageTheme.Storm)  // far rain, behind the platforms we fight on
            {
                Rl.BeginBlendMode(Rl.Blend.Additive);
                float v = 1066.0f * (time % 60.0f);
                if (t == StageTheme.Kurenai) Tile("amb_kurenai_rain_far", 0.18f * v + 0.6f * dx, -v);
                else Tile("amb_storm_rain_far", 0.55f * v + 600.0f * (time % 60.0f) + 0.6f * dx, -v);
                Rl.BeginBlendMode(blend);
            }
            return true;
        }

        // In the camera, after the platforms: Kurenai's roof lanterns glow and rain splashes on the roof's floor; the
        // Storm Train's signal lamps blink and its wheels throw sparks.
        public static void DrawWorld(Match m, float time)
        {
            var theme = m.Stage().theme;
            if ((theme != StageTheme.Kurenai && theme != StageTheme.Storm) || !Has(theme)) return;
            var splash = StageArt.Picture("amb_splash");
            var blend = Rl.CurrentBlend;
            int thin = 0;
            foreach (var p in m.platforms)
            {
                if (!StageArt.Place(p, theme, out var pl) || pl.small) continue;
                if (theme == StageTheme.Storm)
                {
                    Rl.BeginBlendMode(Rl.Blend.Additive);
                    if (!p.solid)  // the lantern under each signal beam, on and off, out of step
                        Glow(pl.l + 94.0f * pl.k, p.rect.y + (50.0f - pl.top) * pl.k, 10.0f, kSignal, MathF.Sin(kTau * (time * 0.9f + 0.5f * thin++)) > 0.0f ? 0.45f : 0.0f);
                    else
                        foreach (var b in kStormSparks)
                            for (int k = 0; k < 3; ++k)  // sparks flung back from the bogie, falling as they go
                            {
                                float ph = (time * 3.0f + k / 3.0f + b.x * 0.01f) % 1.0f;
                                Glow(pl.l + b.x * pl.k + 60.0f * ph, p.rect.y + (b.y - pl.top) * pl.k - 25.0f * ph * (1.0f - ph) * 4.0f + 10.0f * k, 2.5f, kSpark, 0.6f * (1.0f - ph));
                            }
                    Rl.BeginBlendMode(blend);
                    continue;
                }
                if (!p.solid) continue;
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

        // Sparks or specks drifting over the whole screen: n of them rising `speed` or twice that screen heights per 16 s (negative: falling).
        static void Drift(string pic, int n, float speed, float sway, float size, Color32 c, float alpha, float dx, float time, int seed)
        {
            var tex = StageArt.Picture(pic);
            float H = Rl.kScreenH + 40.0f, a = kTau * (time % 16.0f) / 16.0f;
            for (int i = 0; tex != null && i < n; ++i)
            {
                float laps = speed * (Hash(i, seed + 3) > 0.5f ? 2.0f : 1.0f), s = Hash(i, seed + 4) > 0.66f ? 2.0f : 1.0f;
                float y = Wrap(Hash(i, seed + 2) * H - laps * H * (time % 16.0f) / 16.0f, H) - 20.0f;
                float x = Wrap(Hash(i, seed + 1) * Rl.kScreenW + sway * MathF.Sin(2.0f * a + i) - 0.6f * dx, Rl.kScreenW);
                float r = size * s, tw = 0.6f + 0.4f * MathF.Sin(7.0f * a + 6.3f * Hash(i, seed + 5));
                Rl.DrawTexturePro(tex, new UnityEngine.Rect(0, 0, tex.width, tex.height), new UnityEngine.Rect(x - r, y - r, 2.0f * r, 2.0f * r), Rl.WithAlpha(c, alpha * tw));
            }
        }

        // On the screen, over the fight: rain (Kurenai, Storm Train), motes (Lunaire), embers (Volcano Forge), specks and
        // bubbles (Sunken Temple).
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
            else if (t == StageTheme.Storm)
            {
                float v = 1654.0f * (time % 60.0f);
                Tile("amb_storm_rain_near", 0.65f * v + 900.0f * (time % 60.0f) + 2.4f * dx, -v);
            }
            else if (t == StageTheme.Lunar)
                for (int i = 0; i < 70; ++i)  // the motes keep their first look: steady, no twinkle
                {
                    var mote = StageArt.Picture("amb_mote_glow");
                    if (mote == null) break;
                    float H = Rl.kScreenH + 40.0f, a = kTau * (time % 16.0f) / 16.0f;
                    float laps = Hash(i, 3) > 0.5f ? 2.0f : 1.0f, s = Hash(i, 4) > 0.66f ? 2.0f : 1.0f;
                    float y = Wrap(Hash(i, 2) * H - laps * H * (time % 16.0f) / 16.0f, H) - 20.0f;
                    float x = Wrap(Hash(i, 1) * Rl.kScreenW + 6.0f * MathF.Sin(2.0f * a + i) - 0.6f * dx, Rl.kScreenW);
                    float r = 7.0f * s;
                    Rl.DrawTexturePro(mote, new UnityEngine.Rect(0, 0, mote.width, mote.height), new UnityEngine.Rect(x - r, y - r, 2.0f * r, 2.0f * r), Rl.WithAlpha(kMote, 0.7f));
                }
            else if (t == StageTheme.Volcano)
                Drift("amb_mote_glow", 90, 3.0f, 12.0f, 6.0f, kEmber, 0.8f, dx, time, 10);
            else if (t == StageTheme.Temple)
            {
                Drift("amb_mote_glow", 110, -1.0f, 18.0f, 4.0f, kSpeck, 0.35f, dx, time, 20);
                Rl.BeginBlendMode(blend);
                Drift("amb_bubble", 28, 3.0f, 7.0f, 4.0f, Rl.WHITE, 0.9f, dx, time, 30);
            }
            Rl.BeginBlendMode(blend);
        }
    }
}
