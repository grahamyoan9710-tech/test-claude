using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // render_world.cpp
    public static partial class Render
    {
        // The sky drifts against the camera at 3 %, by 40 px at most.
        public static void DrawBackground(StageDef stage, Vec2 cam)
        {
            float dx = Clampf(cam.x, -1200.0f, 1200.0f), dy = Clampf((float)(cam.y + 150.0f), -500.0f, 500.0f);
            float skyX = (float)(-40.0f + Clampf((float)(-dx * 0.03f), -40.0f, 40.0f));
            float skyY = (float)(-40.0f + Clampf((float)(-dy * 0.03f), -40.0f, 40.0f));
            StageArt.DrawBackground(stage.theme, skyX, skyY);
        }

        public static void DrawPlatforms(Match m)
        {
            foreach (var p in m.platforms) StageArt.DrawPlatform(p, m.Stage().theme);
        }

        // render_light.cpp arena (its last step) and reflections, without RTX: each glossy floor mirrors the sky behind it
        // (`back`: the frame before the fighters) and, by its walk line, what stands on it (the frame now), screen-blended.
        // shortcut: no effects' light on the platforms, shadows or backdrop light (they need the effects' lights), until those come.
        public static RenderTexture BeforeFighters(Match m)
        {
            foreach (var p in m.platforms)
                if (StageArt.FloorOf(p, m.Stage().theme, out var fl) && fl.gloss > 0.0f) return Rl.CopyFrame();
            return null;
        }

        static Material mirror;
        public static void DrawReflections(Match m, Rl.Camera2D cam, RenderTexture back, float time)
        {
            if (back == null) return;
            var now = Rl.CopyFrame();
            if (mirror == null) mirror = new Material(Resources.Load<Shader>("Mirror"));
            mirror.SetTexture("_Now", now);
            mirror.SetTexture("_Back", back);
            mirror.SetVector("_Cam", new Vector4(cam.zoom, cam.target.x, cam.target.y, 0.0f));
            mirror.SetVector("_Size", new Vector4(cam.offset.x, cam.offset.y, now.width, now.height));
            foreach (var p in m.platforms)
            {
                if (!StageArt.FloorOf(p, m.Stage().theme, out var fl) || fl.gloss <= 0.0f) continue;
                mirror.SetVector("_Floor", new Vector4(fl.back, fl.walk, fl.front, fl.gloss));
                mirror.SetVector("_Ends", new Vector4(fl.leftBack, fl.rightBack, fl.leftFront, fl.rightFront));
                mirror.SetVector("_Rain", new Vector4(fl.rain ? 1.2f : 0.0f, time, 0.0f, 0.0f));
                Rl.DrawRectWith(mirror, p.rect.x + 2.0f, fl.back, p.rect.x + p.rect.w - 2.0f, fl.front);
            }
            RenderTexture.ReleaseTemporary(now);
            RenderTexture.ReleaseTemporary(back);
        }

        static Color32 Ramp3(float t, Color32 c0, float m, Color32 c1, Color32 c2)
        {
            t = Clampf(t, 0.0f, 1.0f);
            return t < m ? Common.MixColor(c0, c1, t / m) : Common.MixColor(c1, c2, (t - m) / (1.0f - m));
        }

        // One half of the Clash Orb: the sky (top) or the gold earth (bottom), an elliptical radial gradient as an 18x4 polar mesh.
        static void OrbHalf(Vector2 c, float r, bool top)
        {
            float gx = (top ? -0.24f : 0.2f) * r, gy = (top ? -0.7f : 0.75f) * r, rx = 1.8f * r, ry = 0.9f * r, sy = top ? -1.0f : 1.0f;
            Vector2 At(int i, int j)
            {
                float a = kPi * i / 18, q = r * j / 4;
                return new Vector2(MathF.Cos(a) * q, sy * MathF.Sin(a) * q);
            }
            Color32 Col(Vector2 p)
            {
                float d = MathF.Sqrt((p.x - gx) * (p.x - gx) / (rx * rx) + (p.y - gy) * (p.y - gy) / (ry * ry));
                return top ? Ramp3(d, new Color32(216, 236, 255, 255), 0.35f, new Color32(95, 162, 255, 255), new Color32(11, 30, 85, 255))
                           : Ramp3(d, new Color32(255, 226, 168, 255), 0.4f, new Color32(255, 181, 71, 255), new Color32(106, 50, 8, 255));
            }
            for (int i = 0; i < 18; ++i)
                for (int j = 0; j < 4; ++j)
                {
                    Vector2 p0 = At(i, j), p1 = At(i + 1, j), p2 = At(i + 1, j + 1), p3 = At(i, j + 1);
                    Rl.Quad4(c + p0, c + p1, c + p2, c + p3, Col(p0), Col(p1), Col(p2), Col(p3));
                }
        }

        // The Clash Orb: 0 a plain sphere, 1 the HUD badge, 2 in play (halo, turning ring, glint, cracks as it loses its life).
        public static void DrawClashOrb(Vector2 c, float r, float time, int detail, float damage = 0.0f)
        {
            float k = r / 62.0f;  // the mockup draws it 62 units wide
            if (detail >= 2)
            {
                Vfx.Ring(c, r, r * 1.58f, Rl.WithAlpha(Rl.WHITE, 0.26f), Rl.WithAlpha(Rl.WHITE, 0.0f));
                float spin = time * 2.0f * kPi / 9.0f, thick = MathF.Max(1.5f, 3.0f * k);
                for (int i = 0; i < 36; ++i)
                {
                    float a = spin + i * 2.0f * kPi / 36.0f;
                    Rl.DrawRing(c, 80.0f * k - thick * 0.5f, 80.0f * k + thick * 0.5f, a * 180.0f / kPi, (a + 0.05f) * 180.0f / kPi, 2,
                                Rl.WithAlpha(Ui.kCream, 0.55f));
                }
            }
            OrbHalf(c, r, true);
            OrbHalf(c, r, false);
            if (detail >= 2)
            {
                var g = Rl.WithAlpha(Rl.WHITE, 0.5f);  // the glint of the sky
                Rl.Quad4(new Vector2(c.x - 44 * k, c.y - 30 * k), new Vector2(c.x - 36 * k, c.y - 46 * k), new Vector2(c.x - 20 * k, c.y - 50 * k),
                         new Vector2(c.x - 30 * k, c.y - 36 * k), g, g, g, g);
                float w = MathF.Max(1.5f, 4.0f * k);  // cracks, as it loses its life
                void Crack(params Vector2[] p)
                {
                    for (int i = 1; i < p.Length; ++i) Rl.DrawLineEx(c + p[i - 1] * k, c + p[i] * k, w, Rl.WHITE);
                }
                if (damage >= 0.3f) Crack(new Vector2(-10, -60), new Vector2(-4, -30), new Vector2(-22, -14));
                if (damage >= 0.65f) Crack(new Vector2(30, 26), new Vector2(14, 18), new Vector2(18, 50));
            }
            float outline = (detail == 1 ? 10.0f : detail >= 2 ? 6.0f : 8.0f) * k;
            Rl.DrawRing(c, r - outline * 0.5f, r + outline * 0.5f, 0.0f, 360.0f, 48, Ui.kInk);
            if (detail != 1)  // the horizon line, out of the sphere in play
            {
                float half = detail >= 2 ? 96.0f * k : r;
                if (detail >= 2) Ui.HorizonLine(c.x - half, c.x + half, c.y, 6.0f * k);
                else Rl.DrawRectangleRec(c.x - half, c.y - MathF.Max(0.75f, k * 4.0f), half * 2.0f, MathF.Max(1.5f, k * 8.0f), Rl.WHITE);
            }
            if (detail >= 1)  // the logo's spark at its heart
            {
                float beat = detail >= 2 ? 1.0f + 0.12f * MathF.Sin(time * 2.0f * kPi / 1.8f) : 1.0f;
                Ui.Spark(c, 40.0f * k * beat, 0.0f, Rl.WHITE, detail >= 2 ? 0.15f : 0.2f);
                if (detail >= 2) Rl.DrawCircleV(c, 6.0f * k, Rl.WHITE);
            }
        }

        public static void DrawOrb(Match m, float time)
        {
            var o = m.orb;
            if (!o.active) return;
            if (o.life < 120 && (o.life / 6) % 2 == 0) return;  // about to vanish: blink
            float grow = Smoothstep((60 * 18 - o.life) / 18.0f);  // it opens up as it appears
            var c = new Vector2(o.pos.x, o.pos.y - MathF.Sin(time * 2.0f * kPi / 3.0f) * o.radius * 0.15f);
            DrawClashOrb(c, o.radius * grow, time, 2, 1.0f - o.hp / 40.0f);
            if (o.flash > 0) Rl.DrawCircleV(c, o.radius * 1.05f, Rl.WithAlpha(Rl.WHITE, 0.8f * o.flash / 8.0f));
        }

        // A ParticleFX effect (pfx_*): picked by the owner, so shown even with the effects off.
        static bool ChosenFx(string fx) => fx != null && fx.StartsWith("pfx_", StringComparison.Ordinal);

        // A projectile drawn by its effect, sized on its hitbox: the effect's hit radius is the projectile's radius.
        // Flying shapes turn with their course; a column rises from the ground; a still mine or orb stays upright.
        static bool ShotSprite(Projectile p, Vector2 c, Vector2 d, float r, float k, float age, uint seed, float time, float px)
        {
            var I = FxArt.InfoOf(p.fx);
            if (I == null) return false;
            float size = I.pixel ? px : r / (I.hit > 0.0f ? I.hit : 0.4f * MathF.Min(I.fw, I.fh));
            float t = FxArt.LoopTime(p.fx, time + Vfx.Hash01(seed) * I.Duration());
            if (ChosenFx(p.fx) && !I.loop) t = age / 60.0f;
            if (p.visual == ProjVisual.Pillar)  // a big strike on a fighter stays rooted on the floor under it
                return FxArt.Draw(p.fx, age / 60.0f, c + new Vector2(0.0f, MathF.Min(r * 1.2f, 60.0f)), size, 0.0f, false, k);
            if (p.vel.Len2() < 1.0f)  // a bolt leans away from its caster; a still orb is flipped at random
                return FxArt.Draw(p.fx, t, c, size, 0.0f, p.column ? d.x < 0.0f : (seed & 1u) != 0, k);
            bool flip = d.x < 0.0f;  // mirrored, not upside down, when it flies to the left
            float rot = flip ? MathF.Atan2(-d.y, -d.x) : MathF.Atan2(d.y, d.x);
            return FxArt.Draw(p.fx, t, c, size, rot, flip, k);
        }

        // shortcut: the effects are off in the old game too, so no warnings or placeholder shapes: a white ring on the hitbox.
        public static void DrawProjectiles(Match m, float time)
        {
            for (int i = 0; i < m.projectiles.Count; ++i)
            {
                var p = m.projectiles[i];
                var c = new Vector2(p.pos.x, p.pos.y);
                Vec2 v = p.vel.Len2() > 0.01f ? p.vel.Norm() : new Vec2(1.0f, 0.0f);
                var d = new Vector2(v.x, v.y);
                bool own = p.owner >= 0 && p.owner < m.fighters.Count;
                if (p.column && own) d.x = m.fighters[p.owner].pos.x > p.pos.x ? -1.0f : 1.0f;  // a bolt comes from its caster's side
                float r = p.radius;
                float k = MathF.Min(1.0f, p.life / 8.0f) * MathF.Min(1.0f, (p.age + 1) / 3.0f);
                uint seed = unchecked((uint)i * 7919u + (uint)(p.owner + 1) * 104729u);
                if (ChosenFx(p.fx))  // its own warning: it fades in until it strikes
                {
                    if (!p.Armed()) k *= 0.3f + 0.7f * p.age / (float)Math.Max(1, p.armDelay);
                    if (ShotSprite(p, c, d, r, k, p.age, seed, time, own ? FxArt.Size(p.fx, m.fighters[p.owner].def) : 1.0f)) continue;
                }
                Rl.DrawRing(c, MathF.Max(1.0f, r - 2.5f), r, 0, 360, 32, Rl.WithAlpha(Rl.WHITE, (p.Armed() ? 0.75f : 0.3f) * k));
            }
        }
    }
}
