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
        public static void DrawBackground(StageDef stage, Vec2 cam, bool menu = false)
        {
            float dx = Clampf(cam.x, -1200.0f, 1200.0f), dy = Clampf((float)(cam.y + 150.0f), -500.0f, 500.0f);
            float skyX = (float)(-40.0f + Clampf((float)(-dx * 0.03f), -40.0f, 40.0f));
            float skyY = (float)(-40.0f + Clampf((float)(-dy * 0.03f), -40.0f, 40.0f));
            StageArt.DrawBackground(stage.theme, skyX, skyY, menu);
        }

        public static void DrawPlatforms(Match m)
        {
            foreach (var p in m.platforms) StageArt.DrawPlatform(p, m.Stage().theme);
        }

        // render_light.cpp without RTX, at "Haute" quality: the effects drawn the frame before light the backdrop and
        // the platforms (their pools spread on the floors in depth), the fighters cast a shadow away from them.
        const int kMaxLights = 16;
        const float kReach = 200.0f, kDepth = 4.0f;  // how far a light falls past its bright pixels; a floor's depth per px
        static readonly Vector4 kNoFloor = new Vector4(-2.0f, -1.0f, -1.0f, 0.0f);
        static Material lit;
        static readonly Vector4[] lightA = new Vector4[kMaxLights], lightB = new Vector4[kMaxLights];
        static readonly System.Collections.Generic.List<FxArt.Light> sorted = new System.Collections.Generic.List<FxArt.Light>();

        // The strongest lights that can reach the frame, in frame px, into lit; how many.
        static int Pick(Rl.Camera2D cam, float reach, float gainFloor, float gainElse)
        {
            sorted.Clear();
            sorted.AddRange(FxArt.LastLights());
            sorted.Sort((p, q) => q.k.CompareTo(p.k));
            float W = Rl.kScreenW, H = Rl.kScreenH;
            int n = 0;
            foreach (var L in sorted)
            {
                if (n == kMaxLights || L.k < 0.02f) break;
                var c = Rl.GetWorldToScreen2D(L.at, cam);
                float r = L.r * cam.zoom, R = reach * cam.zoom;
                if (c.x < -r - R || c.x > W + r + R || c.y < -r - R || c.y > H + r + R) continue;
                lightA[n] = new Vector4(c.x, c.y, r, R);
                lightB[n] = new Vector4(L.c.r / 255.0f, L.c.g / 255.0f, L.c.b / 255.0f, L.k);
                ++n;
            }
            if (n == 0) return 0;
            if (lit == null) lit = new Material(Resources.Load<Shader>("Lit"));
            lit.SetVectorArray("_LightA", lightA);  // always 16 long: the first set fixes the array's size
            lit.SetVectorArray("_LightB", lightB);
            lit.SetFloat("_Count", n);
            lit.SetVector("_Gain", new Vector4(gainFloor, gainElse, 0.0f, 0.0f));
            lit.SetVector("_FloorY", kNoFloor);
            lit.SetVector("_Ends", Vector4.zero);
            return n;
        }

        // light::backdrop: the effects light the sky a little, everywhere in view.
        public static void LightBackdrop(Match m, Rl.Camera2D cam)
        {
            if (!Settings.Current.highQuality) return;  // Moyenne: no light
            if (Pick(cam, 2.0f * kReach, 0.0f, 0.2f * StageArt.LightGain(m.Stage().theme)) == 0) return;
            float z = cam.zoom;
            Rl.BeginShaderMode(lit);
            Rl.DrawRectangleRec(cam.target.x - cam.offset.x / z - 20.0f, cam.target.y - cam.offset.y / z - 20.0f,
                                Rl.kScreenW / z + 40.0f, Rl.kScreenH / z + 40.0f, Rl.WHITE);
            Rl.EndShaderMode();
        }

        // light::arena steps 1 and 2: each platform drawn again through the light, its picture masking it; then the shadows.
        public static void LightArena(Match m, Rl.Camera2D cam)
        {
            if (!Settings.Current.highQuality) return;
            var theme = m.Stage().theme;
            float g = StageArt.LightGain(theme);
            if (Pick(cam, kReach, 1.4f * g, 0.45f * g) > 0)
            {
                foreach (var p in m.platforms)
                {
                    var y = kNoFloor;
                    var x = Vector4.zero;
                    if (StageArt.FloorOf(p, theme, out var fl))
                    {
                        float Y(float w) => Rl.GetWorldToScreen2D(new Vector2(0.0f, w), cam).y;
                        float X(float w) => Rl.GetWorldToScreen2D(new Vector2(w, 0.0f), cam).x;
                        y = new Vector4(Y(fl.back), Y(fl.walk), Y(fl.front), kDepth);
                        x = new Vector4(X(fl.leftBack), X(fl.rightBack), X(fl.leftFront), X(fl.rightFront));
                    }
                    lit.SetVector("_FloorY", y);
                    lit.SetVector("_Ends", x);
                    Rl.BeginShaderMode(lit);  // again: its next draw sets the pass with this floor
                    StageArt.DrawPlatform(p, theme);
                }
                Rl.EndShaderMode();
            }
            Shadows(m, cam, g);
        }

        // The fighter's shadow on its floor, away from each effect that lights it: short under a light above it, long when
        // the light is low beside it.
        static void Shadows(Match m, Rl.Camera2D cam, float gain)
        {
            var lights = FxArt.LastLights();
            if (lights.Count == 0) return;
            var theme = m.Stage().theme;
            foreach (var f in m.fighters)
            {
                if (!f.Active() || f.state == FState.LedgeHang || f.state == FState.Respawn) continue;
                int on = -1;
                for (int i = 0; i < m.platforms.Count; ++i)
                {
                    var r = m.platforms[i].rect;
                    if (f.pos.x >= r.Left() - 4.0f && f.pos.x <= r.Right() + 4.0f && r.Top() >= f.pos.y - 4.0f &&
                        (on < 0 || r.Top() < m.platforms[on].rect.Top()))
                        on = i;
                }
                if (on < 0 || !StageArt.FloorOf(m.platforms[on], theme, out var fl)) continue;
                var rect = m.platforms[on].rect;
                float H = f.Height(), near = 1.0f - Clampf((fl.walk - f.pos.y) / 300.0f, 0.0f, 1.0f);
                if (near <= 0.0f) continue;
                // Only on this floor: clipped to its band, between its ends where the shadow lies (not on its rails, ridges...).
                float kk = (fl.walk - fl.back) / MathF.Max(fl.front - fl.back, 1.0f);
                var a = Rl.GetWorldToScreen2D(new Vector2(MathF.Max(rect.Left(), Lerpf(fl.leftBack, fl.leftFront, kk)), fl.back), cam);
                var b = Rl.GetWorldToScreen2D(new Vector2(MathF.Min(rect.Right(), Lerpf(fl.rightBack, fl.rightFront, kk)), fl.front), cam);
                Rl.BeginClip(a.x, a.y, b.x, b.y);
                foreach (var L in lights)
                {
                    var mid = f.Center();
                    float dx = mid.x - L.at.x, dy = mid.y - L.at.y;
                    float k = gain * L.k * near * Clampf(1.0f - (MathF.Sqrt(dx * dx + dy * dy) - L.r) / H, 0.0f, 1.0f);
                    if (k < 0.05f) continue;
                    float above = MathF.Max(fl.walk - L.at.y, 0.3f * H), len = H * Clampf(MathF.Abs(dx) / above, 0.25f, 1.8f);
                    float dir = dx >= 0.0f ? 1.0f : -1.0f, rx = 0.5f * len + 0.3f * f.Width(), ry = 0.45f * (fl.front - fl.walk);
                    var c = new Color32(16, 10, 24, (byte)(255.0f * MathF.Min(0.6f, 0.55f * k)));
                    Rl.PushMatrix(Matrix4x4.Translate(new Vector3(f.pos.x + dir * 0.5f * len, fl.walk + 0.15f * (fl.front - fl.walk), 0.0f)) *
                                  Matrix4x4.Scale(new Vector3(1.0f, ry / rx, 1.0f)));
                    Vfx.Ring(Vector2.zero, 0.0f, rx, c, Rl.WithAlpha(c, 0.0f));
                    Rl.PopMatrix();
                }
                Rl.EndClip();
            }
        }

        // render_light.cpp arena (its last step) and reflections, without RTX: each glossy floor mirrors the sky behind it
        // (`back`: the frame before the fighters) and, by its walk line, what stands on it (the frame now), screen-blended.
        public static RenderTexture BeforeFighters(Match m)
        {
            if (!Settings.Current.reflections) return null;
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
            mirror.SetVector("_Size", new Vector4(cam.offset.x, cam.offset.y, Rl.kScreenW, Rl.kScreenH));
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

        static readonly Color32 kOrbCyan = new Color32(111, 227, 255, 255), kOrbPale = new Color32(200, 245, 255, 255);

        // The Éclipse's cage: a truncated icosahedron's 90 edges on the unit sphere.
        static readonly (Vector3 a, Vector3 b)[] kCage = Cage();
        static (Vector3, Vector3)[] Cage()
        {
            float p = (1.0f + MathF.Sqrt(5.0f)) * 0.5f;
            var v = new System.Collections.Generic.List<Vector3>();
            foreach (var b in new[] { new Vector3(0, 1, 3 * p), new Vector3(1, 2 + p, 2 * p), new Vector3(p, 2, 2 * p + 1) })
                for (int s = 0; s < 8; ++s)
                {
                    var q = new Vector3((s & 1) != 0 ? -b.x : b.x, (s & 2) != 0 ? -b.y : b.y, (s & 4) != 0 ? -b.z : b.z);
                    foreach (var r in new[] { q, new Vector3(q.y, q.z, q.x), new Vector3(q.z, q.x, q.y) })
                        if (!v.Exists(u => (u - r).sqrMagnitude < 1e-4f)) v.Add(r);
                }
            var e = new System.Collections.Generic.List<(Vector3, Vector3)>();
            for (int i = 0; i < v.Count; ++i)
                for (int j = i + 1; j < v.Count; ++j)
                    if (MathF.Abs((v[i] - v[j]).magnitude - 2.0f) < 1e-3f) e.Add((v[i].normalized, v[j].normalized));
            Debug.Assert(v.Count == 60 && e.Count == 90, "the cage is a truncated icosahedron");
            return e.ToArray();
        }

        // One ray of the corona, from its base at r0 (w radians each side) to its tip, fading over three colours.
        static void Ray(Vector2 c, float a, float w, float r0, float r1, Color32 c0, Color32 c1, Color32 c2)
        {
            Vector2 D(float t, float r) => c + new Vector2(MathF.Cos(t), MathF.Sin(t)) * r;
            Vector2 l = D(a - w, r0), rt = D(a + w, r0), tip = D(a, r1), ml = (l + tip) * 0.5f, mr = (rt + tip) * 0.5f;
            Rl.Quad4(l, ml, mr, rt, c0, c1, c1, c0);
            Rl.Quad4(ml, tip, tip, mr, c1, c2, c2, c1);
        }

        // A jagged line of lightning: a cyan glow under a white core.
        static void Zap(Vector2[] p, float k)
        {
            for (int i = 1; i < p.Length; ++i) Rl.DrawLineEx(p[i - 1], p[i], MathF.Max(2.0f, 5.0f * k), Rl.WithAlpha(kOrbCyan, 0.55f));
            for (int i = 1; i < p.Length; ++i) Rl.DrawLineEx(p[i - 1], p[i], MathF.Max(1.0f, 1.8f * k), Rl.WHITE);
        }

        // A forked bolt from r0 out to r1, its kinks drawn from seed.
        static void Bolt(Vector2 c, uint seed, float a, float r0, float r1, float k)
        {
            Vector2 d = new Vector2(MathF.Cos(a), MathF.Sin(a)), n = new Vector2(-d.y, d.x);
            float J(uint i) => (Vfx.Hash01(seed * 16 + i) - 0.5f) * 18.0f * k;
            var p = new Vector2[8];
            for (int i = 0; i < 8; ++i) p[i] = c + d * (r0 + (r1 - r0) * i / 7.0f) + (i == 0 || i == 7 ? Vector2.zero : n * J((uint)i));
            Vector2 end = c + (p[3] - c) * 1.35f + new Vector2(J(9), J(10));
            Zap(p, k);
            Zap(new[] { p[3], (p[3] + end) * 0.5f + n * J(11) * 0.6f, end }, k * 0.6f);
        }

        // The swirl round the orb, a comet ribbon on a tilted ellipse: its back half (behind the orb) or its front half.
        static void Swirl(Vector2 c, float k, float spin, bool front)
        {
            const int N = 48;
            float tilt = Deg2rad(-10.0f), ct = MathF.Cos(tilt), st = MathF.Sin(tilt), rx = 136.0f * k, ry = 30.0f * k;
            Vector2 P(float t, float off)
            {
                var nrm = new Vector2(MathF.Cos(t) * ry, MathF.Sin(t) * rx).normalized * off;
                float x = rx * MathF.Cos(t) + nrm.x, y = ry * MathF.Sin(t) + nrm.y;
                return c + new Vector2(x * ct - y * st, x * st + y * ct);
            }
            void Band(float t0, float t1, float w, Color32 col, bool soft)
            {
                float W(float u) => w * 0.5f * MathF.Pow(MathF.Max(0.0f, MathF.Sin(kPi * MathF.Pow(u, 1.6f))), 0.7f);
                Color32 edge = soft ? Rl.WithAlpha(col, 0.0f) : col;
                for (int i = 0; i < N; ++i)
                {
                    float u0 = i / (float)N, u1 = (i + 1) / (float)N, a0 = t0 + (t1 - t0) * u0, a1 = t0 + (t1 - t0) * u1;
                    if (MathF.Sin((a0 + a1) * 0.5f) > 0.0f != front) continue;  // below the centre = nearer us
                    Rl.Quad4(P(a0, 0.0f), P(a1, 0.0f), P(a1, W(u1)), P(a0, W(u0)), col, col, edge, edge);
                    Rl.Quad4(P(a0, 0.0f), P(a1, 0.0f), P(a1, -W(u1)), P(a0, -W(u0)), col, col, edge, edge);
                }
            }
            float a = Deg2rad(215.0f) + spin, b = Deg2rad(480.0f) + spin;
            Band(a, b, 44.0f * k, Rl.WithAlpha(kOrbCyan, 0.5f), true);
            Band(a, b, 22.0f * k, Rl.WithAlpha(kOrbCyan, 0.9f), false);
            Band(a + Deg2rad(40.0f), b, 8.4f * k, Rl.WHITE, false);
        }

        // The Couronne: the orb's life in ten pieces round it, 4 HP each; the piece just lost flashes white.
        static void Couronne(Vector2 c, float k, float hp, bool hit)
        {
            int lit = (int)MathF.Ceiling(MathF.Max(0.0f, hp) / 4.0f);
            float r = 74.0f * k;
            for (int i = 0; i < 10; ++i)
            {
                float a0 = i * 36.0f + 2.5f - 90.0f, a1 = a0 + 31.0f;  // clockwise from the top
                Rl.DrawRing(c, r - 5.5f * k, r + 5.5f * k, a0, a1, 8, Rl.WithAlpha(Ui.kNight, 0.7f));
                Rl.DrawRing(c, r - 3.5f * k, r + 3.5f * k, a0, a1, 8,
                            i < lit ? kOrbCyan : i == lit && hit ? Rl.WHITE : Rl.WithAlpha(Ui.kSilver, 0.18f));
            }
        }

        // The Clash Orb, « Éclipse »: below 2 the HUD / menu badge, 2 in play (corona, lightning, swirl, cage, Couronne of hp).
        public static void DrawClashOrb(Vector2 c, float r, float time, int detail, float hp = 40.0f, bool hit = false)
        {
            if (detail < 2)  // the void, its white rim, the spark
            {
                Rl.DrawCircleV(c, r, Ui.kNight);
                float w = MathF.Max(1.0f, r * 0.17f);
                Rl.DrawRing(c, r - w * 0.5f, r + w * 0.5f, 0.0f, 360.0f, 32, Rl.WHITE);
                Ui.Spark(c, r * 0.64f, 0.0f, Rl.WHITE, 0.2f);
                return;
            }
            float k = r / 55.0f;  // the board draws the void 55 units wide
            Color32 halo = Rl.WithAlpha(kOrbCyan, 0.38f);
            Vfx.Ring(c, 50.0f * k, 70.0f * k, halo, halo);
            Vfx.Ring(c, 70.0f * k, 140.0f * k, halo, Rl.WithAlpha(kOrbCyan, 0.0f));
            for (int i = 0; i < 22; ++i)  // the corona, flickering
            {
                float tip = 110.0f + 40.0f * Vfx.Hash01((uint)i) + 8.0f * MathF.Sin(time * 5.0f + i * 1.7f);
                Ray(c, i * 2.0f * kPi / 22.0f + 0.07f, kPi / 22.0f, 58.0f * k, tip * k,
                    Rl.WithAlpha(kOrbPale, 0.85f), Rl.WithAlpha(kOrbCyan, 0.5f), new Color32(30, 95, 200, 0));
            }
            for (int i = 0; i < 18; ++i)
            {
                float tip = 82.0f + 22.0f * Vfx.Hash01((uint)i + 40) + 5.0f * MathF.Sin(time * 7.0f + i * 2.3f);
                Ray(c, i * 2.0f * kPi / 18.0f, kPi / 18.0f, 58.0f * k, tip * k,
                    Rl.WithAlpha(Rl.WHITE, 0.9f), Rl.WithAlpha(kOrbCyan, 0.45f), Rl.WithAlpha(kOrbCyan, 0.0f));
            }
            uint strike = (uint)(time * 12.0f);  // the lightning strikes anew 12 times a second
            for (int i = 0; i < 6; ++i)
            {
                uint s = strike * 8 + (uint)i;
                if (Vfx.Hash01(s * 3) < 0.6f)
                    Bolt(c, s, (i + Vfx.Hash01(s * 3 + 1) * 0.6f - 0.3f) * kPi / 3.0f, 56.0f * k, (110.0f + 40.0f * Vfx.Hash01(s * 3 + 2)) * k, k);
            }
            float spin = time * 2.0f * kPi / 2.5f;
            Swirl(c, k, spin, false);
            Vfx.Ring(c, 55.0f * k, 70.0f * k, Rl.WHITE, Rl.WithAlpha(Rl.WHITE, 0.0f));  // the void's white edge
            Rl.DrawCircleV(c, 55.0f * k, Ui.kNight);
            Vfx.Ring(c + new Vector2(11.0f, -11.0f) * k, 0.0f, 30.0f * k, new Color32(11, 30, 85, 255), Ui.kNight);
            float ax = Deg2rad(22.0f), ay = time * 2.0f * kPi / 12.0f;  // the cage turns once in 12 s
            Vector2 Cg(Vector3 v, out float z)
            {
                float y = v.y * MathF.Cos(ax) - v.z * MathF.Sin(ax), z1 = v.y * MathF.Sin(ax) + v.z * MathF.Cos(ax);
                z = -v.x * MathF.Sin(ay) + z1 * MathF.Cos(ay);
                return c + new Vector2(v.x * MathF.Cos(ay) + z1 * MathF.Sin(ay), -y) * (50.0f * k);
            }
            foreach (var (a, b) in kCage)
            {
                Vector2 p = Cg(a, out float za), q = Cg(b, out float zb);
                float z = (za + zb) * 0.5f;  // only its front edges show through the void
                if (z > 0.0f) Rl.DrawLineEx(p, q, MathF.Max(1.0f, 2.2f * k * (0.45f + 0.55f * z)), Rl.WithAlpha(kOrbCyan, 0.35f * (0.55f + 0.45f * z)));
            }
            float rim = MathF.Max(1.5f, 2.5f * k);
            Rl.DrawRing(c, 56.0f * k - rim * 0.5f, 56.0f * k + rim * 0.5f, 0.0f, 360.0f, 48, Rl.WHITE);
            var flare = c + new Vector2(38.0f, -40.0f) * k;  // the diamond flare on its rim
            float beat = 1.0f + 0.15f * MathF.Sin(time * 2.0f * kPi / 1.8f);
            Ui.Glow(flare, 26.0f * k * beat, Rl.WHITE);
            Rl.DrawCircleV(flare, 10.0f * k, Rl.WHITE);
            Ui.Spark(flare, 46.0f * k * beat, 0.0f, Rl.WHITE, 0.11f);
            Swirl(c, k, spin, true);
            for (int i = 0; i < 20; ++i)  // sparks fly off
            {
                float t = time * (0.6f + 0.4f * Vfx.Hash01((uint)i + 80)) + Vfx.Hash01((uint)i + 100), u = t - MathF.Floor(t);
                uint lane = (uint)i * 31 + (uint)MathF.Floor(t) * 7;
                float a = Vfx.Hash01(lane) * 2.0f * kPi, rr = (92.0f + 58.0f * u) * k, len = (3.0f + 6.0f * Vfx.Hash01(lane + 1)) * k;
                var d = new Vector2(MathF.Cos(a), MathF.Sin(a) * 0.8f);
                Rl.DrawLineEx(c + d * rr, c + d * (rr + len), MathF.Max(1.0f, 1.6f * k), Rl.WithAlpha(kOrbPale, 1.0f - u));
            }
            Couronne(c, k, hp, hit);
        }

        public static void DrawOrb(Match m, float time)
        {
            var o = m.orb;
            if (!o.active) return;
            if (o.life < 120 && (o.life / 6) % 2 == 0) return;  // about to vanish: blink
            float grow = Smoothstep((60 * 18 - o.life) / 18.0f);  // it opens up as it appears
            var c = new Vector2(o.pos.x, o.pos.y - MathF.Sin(time * 2.0f * kPi / 3.0f) * o.radius * 0.15f);
            DrawClashOrb(c, o.radius * grow, time, 2, o.hp, o.flash > 0);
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
                if (p.fuse > 0) continue;  // a seal on the floor, behind the fighters: Fx.H02Marks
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
