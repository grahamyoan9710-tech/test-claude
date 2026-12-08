using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // fx.cpp with the effects off (kVfx false): the ParticleFX marks, smoke and technique effects, the pixel chips, the KO
    // tear, the combo counter, the weapon names, the screen shake and the zoom punch.
    // No screen flash nor impact picture: the old game draws them only with kVfx on.
    public sealed class Fx
    {
        sealed class SpriteFx
        {
            public string name;
            public Vec2 pos, off;
            public float size, rot;
            public bool flip;
            public int t, follow = -1;  // the fighter it moves with; -1: none, drawn in front; -2: none, drawn behind
            public Color32 tint = Rl.WHITE;
        }

        sealed class Part  // a pixel chip, or one ray of a star
        {
            public bool ray;
            public Vec2 pos, vel;
            public float life, maxLife, size, size1, gravity, drag = 0.92f, rot, rotVel;
            public Color32 color;
        }

        sealed class KoTear { public Vec2 pos, dir; public Color32 color; public int t, seed; }
        sealed class TrailPt { public Vec2 pos; public float w; public int age; }  // one frame of a launched fighter's flight
        sealed class FloatText { public Vec2 pos; public string text; public Color32 color; public int t; }

        sealed class Combo
        {
            public int attacker = -1, hits, lastHit = -1000, since;
            public bool live;
            public float basePercent, damage;
            public Vec2 pos;
            public Color32 color = Rl.WHITE;
        }

        const int kMaxParts = 1400;
        static readonly Color32 kShieldTint = new Color32(170, 220, 255, 255);
        readonly List<SpriteFx> sprites = new List<SpriteFx>();
        readonly List<Part> parts = new List<Part>();
        readonly List<KoTear> kos = new List<KoTear>();
        const int kTrailLife = 18;
        readonly List<TrailPt>[] trails = { new List<TrailPt>(), new List<TrailPt>(), new List<TrailPt>(), new List<TrailPt>() };
        readonly Color32[] trailColor = new Color32[4];
        readonly List<FloatText> texts = new List<FloatText>();
        readonly Combo[] combos = { new Combo(), new Combo(), new Combo(), new Combo() };
        readonly int[] stunnedAt = { -10, -10, -10, -10 }, lethalAt = { -1000, -1000, -1000, -1000 }, beamMark = { -1, -1, -1, -1 };
        readonly float[] calmPercent = new float[4];
        readonly (int move, int frame)[] castSeen = new (int, int)[8];  // (0, 0), like the old value-initialized array
        public readonly int[] hudHit = { 99, 99, 99, 99 };  // frames since each card took a hit
        readonly Rng rng = new Rng(4242);
        int lastImpact = -1000, impT, impLen;
        float punch, shake;
        Vec2 punchPos;

        public float Punch => punch;  // the camera's extra zoom (0: none)
        public Vec2 PunchFocus => punchPos;
        public bool ComboShown(int id) => combos[id & 3].hits >= 3;
        public Vector2 ShakeOffset() => shake < 0.3f ? Vector2.zero : new Vector2(rng.Range(-shake, shake), rng.Range(-shake, shake));

        internal static HitFx HeroElement(Hero h)  // render.hpp heroElement: the element of a fighter's effects
        {
            foreach (var c in Roster.All())
                if (c.hero == h) return c.element;
            return HitFx.Normal;
        }

        static Vector2 V(Vec2 v) => new Vector2(v.x, v.y);
        static float Round(float v) => MathF.Round(v, MidpointRounding.AwayFromZero);  // std::round

        Part Add(bool ray, Vec2 pos, Vec2 vel, float life, float size, float size1, Color32 c, float gravity = 0.0f, float drag = 0.92f)
        {
            var p = new Part { ray = ray, pos = pos, vel = vel, size = size, size1 = size1, color = c, gravity = gravity, drag = drag };
            if (parts.Count >= kMaxParts) return p;  // dropped
            p.life = p.maxLife = Maxf(1.0f, life);
            p.rot = rng.Range(0.0f, 360.0f);
            p.rotVel = rng.Range(-12.0f, 12.0f);
            parts.Add(p);
            return p;
        }

        // Only the ParticleFX (pfx_) sheets: the old game's effects switch (kVfx) is off, which hides the others.
        void PlayFx(string name, Vec2 at, float size, float rot = 0.0f, bool flip = false, Color32? tint = null)
        {
            if (!name.StartsWith("pfx_", StringComparison.Ordinal) || FxArt.InfoOf(name) == null) return;
            sprites.Add(new SpriteFx { name = name, pos = at, size = size, rot = rot, flip = flip, tint = tint ?? Rl.WHITE });
        }

        internal bool MoveFx(Match m, int who, string name, Vec2 at, float size = 1.0f)
        {
            if (who < 0 || who >= m.fighters.Count || FxArt.InfoOf(name) == null) return false;
            var f = m.fighters[who];
            PlayFx(name, at, FxArt.Size(name, f.def, size), 0.0f, f.facing < 0);
            return true;
        }

        // The owner's ParticleFX mark: a critical blow, a blade's cut, a launch upward or a quick hit.
        bool HitSpark(Vec2 pos, Vec2 dir, float kb, HitFx fx, bool big, Color32 tint, float px)
        {
            float heavy = Clampf(kb / 120.0f, 0.12f, 1.6f) * (big ? 1.3f : 1.0f);
            if (dir.Len2() < 0.01f) dir = new Vec2(1.0f, 0.0f);
            bool crit = big || kb >= 110.0f, cut = fx == HitFx.Slash, up = dir.y < -0.8f && kb >= 40.0f, flip = dir.x < 0.0f;
            float rot = cut && !crit ? (flip ? MathF.Atan2(-dir.y, -dir.x) : MathF.Atan2(dir.y, dir.x)) : 0.0f;
            float size = 0.55f + 0.25f * Minf(heavy, 1.2f);
            string p = crit ? "pfx_hit_crit" : cut ? "pfx_hit_slash" : up ? "pfx_hit_rise" : "pfx_hit_quick";
            var I = FxArt.InfoOf(p);
            if (I == null) return false;  // (the old drawn mark shows only with the effects on)
            PlayFx(p, pos, I.pixel ? px : 1.8f * size, I.pixel ? 0.0f : rot, flip, cut && !crit ? tint : Rl.WHITE);
            return true;
        }

        void PixelImpact(Vec2 pos, Vec2 dir, float strength, Color32 c, bool star = true)
        {
            if (dir.Len2() < 0.01f) dir = new Vec2(1.0f, 0.0f);
            float s = Clampf(strength / 100.0f, 0.2f, 1.8f), a0 = MathF.Atan2(dir.y, dir.x);
            for (int i = 0, n = 3 + (int)(s * 8.0f); i < n; ++i)
            {
                float a = a0 + rng.Range(-1.1f, 1.1f);
                Add(false, pos, new Vec2(MathF.Cos(a), MathF.Sin(a)) * rng.Range(2.0f, 3.5f + 3.5f * s), rng.Range(10.0f, 14.0f + 8.0f * s),
                    rng.Range(3.0f, 4.0f + 1.5f * s), 2.0f, c, 0.3f, 0.9f);
            }
            if (!star) return;
            int rays = s < 0.4f ? 4 : s < 1.0f ? 6 : 8;
            float r0 = rng.Range(0.0f, 2.0f * kPi);
            for (int i = 0; i < rays; ++i)
                Add(true, pos, new Vec2(0.0f, 0.0f), s < 1.0f ? 6.0f : 8.0f, 10.0f + 12.0f * s, 8.0f + 10.0f * s, c).rot =
                    r0 + 2.0f * kPi * i / rays + rng.Range(-0.2f, 0.2f);
        }

        void GroundImpact(Match m, Vec2 feet, Color32 tint, float px)  // the solid ground right under the feet, if any
        {
            foreach (var p in m.platforms)
            {
                var r = p.rect;
                if (!p.solid || feet.x < r.Left() + 6.0f || feet.x > r.Right() - 6.0f || feet.y < r.Top() - 30.0f || feet.y > r.Top() + 40.0f)
                    continue;
                var I = FxArt.InfoOf("pfx_hit_wave");
                if (I != null) PlayFx("pfx_hit_wave", new Vec2(feet.x, r.Top()), I.pixel ? px : 1.0f, 0.0f, false, tint);
                return;
            }
        }

        void StartImpact(Match m, Vec2 pos, int len, bool ko)
        {
            if (impT < impLen) { impLen = Math.Max(impLen, len); return; }  // already on screen: one picture for everybody
            if (!ko && m.frame - lastImpact < 16) return;  // never a strobe
            lastImpact = m.frame;
            impT = -1;  // Update brings it to frame 0
            impLen = len;
            rng.Next();  // the old impact picture's seed
            punch = Maxf(punch, ko ? 0.1f : 0.16f);
            punchPos = pos;
            shake = Maxf(shake, ko ? 26.0f : 22.0f);
            Audio.Play(Sfx.ImpactBoom, 1.0f, rng.Range(0.95f, 1.05f));
        }

        // hitSound: the element's sound, then the blow's (a heavier blow sounds lower)
        void HitSound(HitFx fx, float kb, bool big)
        {
            float p = rng.Range(0.92f, 1.08f);
            switch (fx)
            {
                case HitFx.Fire: Audio.Play(Sfx.HitFire, 0.7f, p); break;
                case HitFx.Electric: Audio.Play(Sfx.HitElectric, 0.7f, p); break;
                case HitFx.Slash: Audio.Play(Sfx.HitSlash, 0.8f, p); break;
                case HitFx.Shadow: Audio.Play(Sfx.HitElectric, 0.5f, 0.6f * p); Audio.Play(Sfx.HitSlash, 0.75f, 0.85f * p); break;
                case HitFx.Wind: Audio.Play(Sfx.WindGust, 0.55f, 1.25f * p); Audio.Play(Sfx.HitSlash, 0.4f, 1.1f * p); break;
                case HitFx.Arcane: Audio.Play(Sfx.HitSlash, 0.8f, 0.85f * p); Audio.Play(Sfx.WindGust, 0.35f, 0.7f * p); break;
                case HitFx.Rose: Audio.Play(Sfx.PetalSwish, 0.8f, p); Audio.Play(Sfx.HitSlash, 0.45f, 1.2f * p); break;
                case HitFx.Light: Audio.Play(Sfx.HitHoly, 0.75f, p); break;
                case HitFx.Moon: Audio.Play(Sfx.HitGloom, 0.8f, p); break;
                case HitFx.Dark: Audio.Play(Sfx.HitGloom, 0.7f, 0.9f * p); Audio.Play(Sfx.HitSlash, 0.5f, 0.8f * p); break;
                case HitFx.Ice: Audio.Play(Sfx.IceCrack, 0.8f, p); break;
                case HitFx.Star: Audio.Play(Sfx.HitGloom, 0.55f, 1.3f * p); Audio.Play(Sfx.HitElectric, 0.25f, 1.5f * p); break;
                case HitFx.Blood: Audio.Play(Sfx.HitSlash, 0.85f, 0.8f * p); break;
                case HitFx.Magic: Audio.Play(Sfx.HitElectric, 0.35f, 1.4f * p); break;
                case HitFx.Sun: Audio.Play(Sfx.WindGust, 0.45f, 1.5f * p); Audio.Play(Sfx.HitHoly, 0.35f, 0.8f * p); break;
                case HitFx.Lightning: Audio.Play(Sfx.HitElectric, 0.8f, 1.15f * p); break;
                case HitFx.Nature: Audio.Play(Sfx.HitGloom, 0.6f, 1.15f * p); Audio.Play(Sfx.BeamBlast, 0.3f, 1.4f * p); break;
                case HitFx.Sand: Audio.Play(Sfx.HitSlash, 0.9f, 0.75f * p); Audio.Play(Sfx.HitHeavy, 0.3f, 0.8f * p); break;
                case HitFx.Water: Audio.Play(Sfx.WindGust, 0.5f, 0.6f * p); Audio.Play(Sfx.HitLight, 0.4f, 0.7f * p); break;
            }
            Sfx s = kb < 40.0f ? Sfx.HitLight : kb < 100.0f ? Sfx.HitMedium : Sfx.HitHeavy;
            float pitch = Clampf(1.15f - kb / 600.0f, 0.85f, 1.15f) * rng.Range(0.96f, 1.04f);
            Audio.Play(s, Clampf(0.5f + kb / 150.0f, 0.5f, 1.0f) * (big ? 1.0f : 0.9f), pitch);
        }

        // What the fight's last frame did: marks, smoke, chips, the combo counters, the jolts.
        public void OnEvents(Match m)
        {
            var F = m.fighters;
            int nf = F.Count;
            bool Has(int i) => i >= 0 && i < nf;
            foreach (var e in m.events)
                switch (e.type)
                {
                    case EvType.Hit:
                    {
                        float kb = e.strength;
                        Vec2 pos = e.pos;
                        if (Has(e.b))  // huge hitboxes (final smash): sparks on the victim
                        {
                            var v = F[e.b];
                            Vec2 d = pos - v.Center();
                            if (d.Len() > v.Height() * 0.6f) pos = v.Center() + d.Norm() * (v.Height() * 0.3f);
                        }
                        bool big = e.impact || kb >= 140.0f, lethal = (e.impact && kb >= 140.0f) || kb >= 200.0f;
                        Color32 hitCol = e.fx == HitFx.Normal ? new Color32(255, 196, 72, 255) : Common.HitFxColor(e.fx);
                        Color32 tint = Common.MixColor(Has(e.a) ? Common.HitFxColor(HeroElement(F[e.a].def.hero)) : hitCol, Rl.WHITE, 0.35f);
                        float px = Has(e.b) ? FighterArt.PixelScale(F[e.b].def) : Has(e.a) ? FighterArt.PixelScale(F[e.a].def) : 1.0f;
                        if (!HitSpark(pos, e.dir, kb, e.fx, big, tint, px)) PixelImpact(pos, e.dir, kb, hitCol, false);
                        if (kb >= 140.0f && Has(e.b)) GroundImpact(m, F[e.b].pos, tint, px);  // the ground bursts under the victim
                        if (Has(e.b) && !m.cfg.training)  // combo counter (training has its own panel)
                        {
                            int atk = e.a >= 0 ? e.a : F[e.b].lastHitBy;
                            var c = combos[e.b & 3];
                            if (!(c.live && c.attacker == atk && stunnedAt[e.b & 3] >= m.frame - 2))
                            {
                                c = combos[e.b & 3] = new Combo { attacker = atk, basePercent = calmPercent[e.b & 3], live = true };
                                if (Has(atk)) c.color = Common.HitFxGlow(HeroElement(F[atk].def.hero));
                            }
                            if (c.lastHit != m.frame) ++c.hits;  // (several hitboxes landing on one frame count once)
                            c.lastHit = m.frame;
                            c.since = 0;
                        }
                        if (lethal && e.b >= 0) lethalAt[e.b & 3] = m.frame;
                        shake = Maxf(shake, Minf(12.0f, kb / 12.0f));
                        if (e.b >= 0) hudHit[e.b & 3] = 0;
                        HitSound(e.fx, kb, big);
                        if (kb >= 100.0f && !lethal) Audio.Play(Sfx.ImpactBoom, Clampf(kb / 400.0f, 0.25f, 0.45f), 1.3f);  // a thump
                        if (lethal) StartImpact(m, pos, e.impact ? 4 : 3, false);
                        break;
                    }
                    case EvType.ShieldHit:
                    {
                        if (Has(e.b)) PlayFx("pfx_shield_hit", e.pos, FxArt.Size("pfx_shield_hit", F[e.b].def));
                        PixelImpact(e.pos, e.dir, 25.0f, kShieldTint, false);
                        shake = Maxf(shake, 2.5f);
                        Audio.Play(Sfx.ShieldHit, 0.6f, rng.Range(0.95f, 1.1f));
                        break;
                    }
                    case EvType.ShieldBreak:
                    {
                        if (Has(e.a)) PlayFx("pfx_shield_break", e.pos, FxArt.Size("pfx_shield_break", F[e.a].def));
                        shake = Maxf(shake, 12.0f);
                        Audio.Play(Sfx.ShieldBreak, 1.0f);
                        break;
                    }
                    case EvType.KO:
                    {
                        Color32 c = Has(e.a) ? Common.SlotColor(F[e.a]) : Rl.WHITE;
                        if (Has(e.a)) kos.Add(new KoTear { pos = e.pos, dir = e.dir, color = Common.MixColor(c, Rl.WHITE, 0.2f), seed = m.frame });
                        shake = Maxf(shake, 24.0f);
                        Audio.Play(Sfx.KO, 1.0f);
                        Audio.Play(Sfx.Crowd, 0.6f, rng.Range(0.95f, 1.05f));
                        if (e.a >= 0 && m.frame - lethalAt[e.a & 3] < 180) break;  // its lethal blow already had the picture
                        int killer = Has(e.b) && e.b != e.a && F[e.b].Active() ? e.b : -1;
                        StartImpact(m, e.pos, 5, true);
                        if (killer >= 0) punchPos = F[killer].Center();
                        break;
                    }
                    case EvType.Jump: MoveFx(m, e.a, "pfx_jump", e.pos); Audio.Play(Sfx.Jump, 0.35f, rng.Range(0.95f, 1.05f)); break;
                    case EvType.AirJump: MoveFx(m, e.a, "pfx_airjump", e.pos); Audio.Play(Sfx.AirJump, 0.35f, rng.Range(0.95f, 1.05f)); break;
                    case EvType.Dash: MoveFx(m, e.a, "pfx_dash", e.pos); break;
                    case EvType.Land:  // a landing, a slide when it lands running, the body thrown down on the ground
                    {
                        bool down = Has(e.a) && (F[e.a].state == FState.Knockdown || F[e.a].state == FState.Hitstun);
                        bool sliding = Has(e.a) && MathF.Abs(F[e.a].vel.x) > 5.0f;
                        MoveFx(m, e.a, sliding && !down ? "pfx_dash" : "pfx_land", e.pos);
                        if (down)
                        {
                            PixelImpact(e.pos, new Vec2(0.0f, -1.0f), 20.0f + e.strength * 3.0f, new Color32(226, 222, 214, 255), false);
                            shake = Maxf(shake, Minf(6.0f, e.strength * 0.4f));
                        }
                        Audio.Play(Sfx.Land, Clampf(0.2f + e.strength / 25.0f, 0.2f, 0.8f));
                        break;
                    }
                    case EvType.Grab: Audio.Play(Sfx.Grab, 0.8f); break;
                    case EvType.Throw: Audio.Play(Sfx.Swing, 0.8f, 0.8f); break;
                    case EvType.Projectile:  // the shot's own sound
                    {
                        float p = rng.Range(0.95f, 1.05f);
                        switch (e.fx)
                        {
                            case HitFx.Wind: Audio.Play(Sfx.WindGust, 0.6f, 1.3f * p); break;
                            case HitFx.Rose: Audio.Play(Sfx.PetalSwish, 0.7f, 0.9f * p); break;
                            case HitFx.Light: Audio.Play(Sfx.HitHoly, 0.4f, 1.3f * p); Audio.Play(Sfx.Projectile, 0.4f, 1.2f * p); break;
                            case HitFx.Moon: Audio.Play(Sfx.HitGloom, 0.5f, 1.2f * p); break;
                            case HitFx.Ice: Audio.Play(Sfx.Swing, 0.7f, 0.8f * p); Audio.Play(Sfx.IceCrack, 0.3f, 1.3f * p); break;
                            case HitFx.Star: Audio.Play(Sfx.BeamBlast, 0.4f, 1.6f * p); break;
                            case HitFx.Shadow: Audio.Play(Sfx.HitSlash, 0.6f, 0.7f * p); Audio.Play(Sfx.WindGust, 0.4f, 0.8f * p); break;
                            case HitFx.Arcane: Audio.Play(Sfx.BeamBlast, 0.5f, 1.3f * p); break;
                            case HitFx.Blood: Audio.Play(Sfx.HitSlash, 0.5f, 1.4f * p); break;
                            case HitFx.Electric:
                            case HitFx.Lightning: Audio.Play(Sfx.HitElectric, 0.7f, 0.8f * p); break;
                            case HitFx.Sun: Audio.Play(Sfx.WindGust, 0.6f, 1.4f * p); break;
                            case HitFx.Nature: Audio.Play(Sfx.BeamBlast, 0.5f, 1.2f * p); break;
                            case HitFx.Water: Audio.Play(Sfx.WindGust, 0.7f, 0.6f * p); break;
                            case HitFx.Sand: Audio.Play(Sfx.BeamBlast, 0.5f, 0.9f * p); break;
                            default: Audio.Play(Sfx.Projectile, 0.5f, e.fx == HitFx.Fire ? 0.8f : e.fx == HitFx.Dark ? 1.4f : 1.0f); break;
                        }
                        break;
                    }
                    case EvType.Tech: Audio.Play(Sfx.ShieldHit, 0.6f, 1.5f); break;
                    case EvType.LedgeGrab: Audio.Play(Sfx.Ledge, 0.6f); break;
                    case EvType.Glint:  // a timed draw is ready: the move's spark on the hand at the hip
                    {
                        if (!Has(e.a)) break;
                        var f = F[e.a];
                        if (f.CurrentMove()?.sparkFx is string g)
                            PlayFx(g, f.pos + new Vec2(0.18f * f.Height() * f.facing, -0.45f * f.Height()), FxArt.Size(g, f.def));
                        Audio.Play(Sfx.Counter, 0.45f, 1.6f);
                        break;
                    }
                    case EvType.Counter:  // the parrying move's own spark, where the blade meets the blow
                    {
                        if (Has(e.a) && F[e.a].CurrentMove()?.sparkFx is string g)
                        {
                            var f = F[e.a];
                            PlayFx(g, e.pos + new Vec2(0.2f * f.Height() * f.facing, 0.0f), FxArt.Size(g, f.def));
                        }
                        shake = Maxf(shake, 6.0f);
                        Audio.Play(Sfx.Counter, 0.9f);
                        break;
                    }
                    case EvType.Reflect: shake = Maxf(shake, 5.0f); Audio.Play(Sfx.Reflect, 0.9f, rng.Range(0.95f, 1.05f)); break;
                    case EvType.Swing: Audio.Play(Sfx.Swing, Clampf(0.2f + e.strength / 30.0f, 0.2f, 0.7f), Clampf(1.3f - e.strength / 40.0f, 0.7f, 1.3f)); break;
                    case EvType.Countdown: Audio.Play(Sfx.Beep, 0.4f); Audio.Voice(e.strength >= 2.5f ? "three" : e.strength >= 1.5f ? "two" : "one"); break;
                    case EvType.Go: Audio.Play(Sfx.Go, 0.8f); Audio.Voice("go"); break;
                    case EvType.GameSet: Audio.Play(Sfx.GameSet, 0.9f); Audio.Voice("game"); Audio.Play(Sfx.Crowd, 0.9f, 0.9f); break;
                    case EvType.Clank:
                    {
                        PixelImpact(e.pos, new Vec2(0.0f, -1.0f), 60.0f, Rl.WHITE);
                        shake = Maxf(shake, 4.0f);
                        Audio.Play(Sfx.ShieldHit, 0.6f, 1.6f);
                        break;
                    }
                    case EvType.OrbSpawn: Audio.Play(Sfx.Go, 0.6f, 1.4f); break;
                    case EvType.OrbHit: shake = Maxf(shake, 3.0f); Audio.Play(Sfx.HitMedium, 0.6f, 1.4f); Audio.Play(Sfx.ShieldHit, 0.4f, 1.3f); break;
                    case EvType.OrbBreak:
                    {
                        for (int i = 0; i < 4; ++i)
                            PixelImpact(e.pos, new Vec2(MathF.Cos(i * kPi * 0.5f), MathF.Sin(i * kPi * 0.5f)), 140.0f,
                                        i % 2 == 1 ? new Color32(255, 181, 71, 255) : new Color32(95, 162, 255, 255), i == 0);
                        shake = Maxf(shake, 14.0f);
                        Audio.Play(Sfx.ShieldBreak, 1.0f, 1.2f);
                        Audio.Play(Sfx.GameSet, 0.8f, 1.25f);
                        Audio.Play(Sfx.Crowd, 0.8f, 1.1f);
                        break;
                    }
                    case EvType.FinalSmash:
                        shake = Maxf(shake, 10.0f);
                        Audio.Play(Sfx.UltUnleash, 1.0f);
                        Audio.Play(Sfx.CutIn, 0.9f);
                        Audio.Voice("superclash");
                        Audio.Play(Sfx.DomainDrone, 0.85f, e.a >= 0 ? 0.85f + 0.05f * (e.a % 4) : 1.0f);
                        Audio.Play(Sfx.Crowd, 0.9f, 1.15f);
                        break;
                    case EvType.UltReady: shake = Maxf(shake, 3.0f); Audio.Play(Sfx.UltReady, 0.95f); break;
                    case EvType.SuperFlash: Audio.Play(Sfx.CutIn, 0.7f, 1.1f); break;
                    case EvType.Explosion:
                    {
                        float r = Maxf(20.0f, e.strength);
                        shake = Maxf(shake, Minf(20.0f, r / 5.0f));
                        Audio.Play(Sfx.Explosion, Clampf(r / 90.0f, 0.5f, 1.0f), rng.Range(0.9f, 1.1f));
                        break;
                    }
                    case EvType.WeaponSpawn: Audio.Play(Sfx.WeaponPickup, 0.4f, 0.7f); break;
                    case EvType.WeaponLand: shake = Maxf(shake, 4.0f); Audio.Play(Sfx.Land, 0.7f, 0.8f); Audio.Play(Sfx.ShieldHit, 0.35f, 0.9f); break;
                    case EvType.WeaponSummon:  // the weapon's name over its holder, in its colour
                    {
                        var chars = Roster.All();
                        var w = chars[Math.Clamp((int)e.strength, 0, chars.Count - 1)].weapons[e.b & 1];
                        Vec2 at = Has(e.a) ? F[e.a].pos - new Vec2(0.0f, F[e.a].Height() + 100.0f) : e.pos - new Vec2(0.0f, 70.0f);
                        texts.Add(new FloatText { pos = at, text = w.name, color = Common.HitFxGlow(w.fx) });
                        Audio.Play(Sfx.WeaponPickup, 0.9f);
                        break;
                    }
                    case EvType.Transform:  // Hakuen's shock wave (the others' waves show with the effects on)
                    {
                        if (Has(e.a) && F[e.a].def.hero == Hero.H01) MoveFx(m, e.a, "pfx_h01_wave", F[e.a].pos, 1.5f);
                        shake = Maxf(shake, 12.0f);
                        Audio.Play(Sfx.UltReady, 0.9f, 0.8f);
                        Audio.Play(Sfx.BeamBlast, 0.7f, 0.7f);
                        break;
                    }
                    case EvType.Capture: shake = Maxf(shake, 8.0f); Audio.Play(Sfx.Counter, 0.8f, 0.8f); break;
                }
        }

        public void Update(Match m)
        {
            var F = m.fighters;
            foreach (var s in sprites) ++s.t;
            for (int i = 0; i < Math.Min(F.Count, trails.Length); ++i)  // a fighter sent flying leaves an ink-brush trail, embers and smoke
            {
                var f = F[i];
                var tr = trails[i];
                foreach (var p in tr) ++p.age;
                tr.RemoveAll(p => p.age > kTrailLife);
                Vec2 v = f.vel + f.kbVel;
                if (!f.Active() || f.state != FState.Hitstun || f.grounded || f.hitlag > 0 || v.Len2() <= 144.0f)
                    continue;
                Color32 c = trailColor[i] = Common.SlotColor(f);
                float speed = v.Len();
                tr.Insert(0, new TrailPt { pos = f.Center(), w = Clampf(speed / 24.0f, 0.55f, 1.2f) * 0.42f * f.Height() });
                Vec2 back = v * (-1.0f / speed), side = new Vec2(-back.y, back.x);
                Add(false, f.Center() + side * rng.Range(-0.3f, 0.3f) * f.Height(), back * rng.Range(2.0f, 5.0f) + side * rng.Range(-2.5f, 2.5f),
                    rng.Range(14.0f, 24.0f), rng.Range(5.0f, 8.0f), 2.0f, Common.MixColor(c, Rl.WHITE, 0.3f), 0.18f);
                if (m.frame % 2 == 0 && FxArt.InfoOf("pfx_trail") != null)  // the smoke, darker as it nears the KO
                    sprites.Add(new SpriteFx
                    {
                        name = "pfx_trail", pos = f.Center() + back * (0.45f * f.Height()), size = FxArt.Size("pfx_trail", f.def),
                        flip = m.frame % 4 == 0, follow = -2,
                        tint = Common.MixColor(Rl.WHITE, new Color32(58, 54, 62, 255), Clampf(f.percent / 240.0f + f.stateFrame / 60.0f, 0.0f, 0.85f)),
                    });
            }
            for (int i = 0; i < Math.Min(F.Count, castSeen.Length); ++i)  // a move's technique effect, once per move
            {
                var f = F[i];
                var md = f.CurrentMove();
                var now = (md != null ? (int)f.move : -1, md != null ? f.moveFrame : -1);
                string cf = md?.castFx;
                if (cf != null && f.moveFrame == md.castFxFrame && now != castSeen[i] && cf.StartsWith("pfx_", StringComparison.Ordinal) &&
                    FxArt.InfoOf(cf) != null)
                {
                    var at = f.pos + new Vec2(md.castFxAt.x * f.facing, md.castFxAt.y);
                    float size = FxArt.Size(cf, f.def, md.castFxScale);
                    sprites.Add(new SpriteFx { name = cf, pos = at, off = md.castFxAt, size = size, flip = f.facing < 0, follow = md.castFxStays ? -2 : i });
                    if (FxArt.InfoOf(cf + "_front") != null)  // its part in front of the fighter
                        sprites.Add(new SpriteFx { name = cf + "_front", pos = at, off = md.castFxAt, size = size, flip = f.facing < 0 });
                }
                castSeen[i] = now;
            }
            foreach (var s in sprites)
                if (s.follow >= 0 && s.follow < F.Count)
                    s.pos = F[s.follow].pos + new Vec2(s.off.x * F[s.follow].facing, s.off.y);
            sprites.RemoveAll(s => FxArt.InfoOf(s.name) is not { } I || s.t / 60.0f >= I.Duration());
            foreach (var p in parts)
            {
                p.vel = new Vec2(p.vel.x, p.vel.y + p.gravity) * p.drag;
                p.pos += p.vel;
                p.rot += p.rotVel;
                p.life -= 1.0f;
            }
            parts.RemoveAll(p => p.life <= 0.0f);
            foreach (var k in kos) ++k.t;
            kos.RemoveAll(k => k.t > 70);
            if (impT < impLen) ++impT;
            if (!(impT >= 0 && impT < impLen))
            {
                punch *= 0.82f;
                if (punch < 0.002f) punch = 0.0f;
            }
            foreach (var f in F)  // combo counters
            {
                int i = f.id & 3;
                bool stunned = f.Active() && (f.state == FState.Hitstun || f.state == FState.Grabbed || f.state == FState.Captured || f.hitlag > 0);
                if (stunned) stunnedAt[i] = m.frame;
                else calmPercent[i] = f.percent;
                var c = combos[i];
                if (!c.live && c.hits == 0) continue;
                ++c.since;
                if (f.Active())
                {
                    c.pos = f.Center() - new Vec2(0.0f, f.Height() * 0.5f + 80.0f);
                    c.damage = Maxf(0.0f, f.percent - c.basePercent);
                }
                if (c.live && (!stunned || !f.Active())) c.live = false;
                if (!c.live && c.since > 70) combos[i] = new Combo();
            }
            foreach (var t in texts) ++t.t;
            texts.RemoveAll(t => t.t > 100);
            foreach (var f in F)  // a beam shakes the screen as it fires, then rumbles while it lasts
            {
                if (!f.Active()) continue;
                int i = f.id & 3;
                var mv = f.CurrentMove();
                if (mv != null && mv.beam.start >= 0 && f.moveFrame >= mv.beam.start && f.moveFrame < mv.beam.end)
                {
                    int mark = (int)f.move * 1000 + mv.beam.start;
                    float w = mv.beam.width / 160.0f;
                    if (beamMark[i] != mark)
                    {
                        beamMark[i] = mark;
                        float big = Clampf(w, 0.5f, 1.0f);
                        Audio.Play(Sfx.BeamBlast, 0.6f + 0.4f * big, mv.beam.width > 100.0f ? 0.8f : 1.1f);
                        Audio.Play(Sfx.BeamHum, 0.5f + 0.4f * big, mv.beam.width > 100.0f ? 0.8f : 1.2f);
                        shake = Maxf(shake, 4.0f + 8.0f * big);
                    }
                    shake = Maxf(shake, 2.0f + 3.0f * Clampf(w, 0.0f, 1.0f));
                }
                else if (mv == null) beamMark[i] = -1;
            }
            shake *= 0.8f;
            for (int i = 0; i < hudHit.Length; ++i) hudHit[i] = Math.Min(hudHit[i] + 1, 99);
        }

        void DrawSprite(SpriteFx s) => FxArt.Draw(s.name, s.t / 60.0f, V(s.pos), s.size, s.rot, s.flip, 1.0f, s.tint);

        // The techniques' effects behind the fighters.
        public void DrawBack()
        {
            foreach (var s in sprites)
                if (s.follow != -1) DrawSprite(s);
            for (int i = 0; i < trails.Length; ++i) DrawTrail(trails[i], trailColor[i]);
        }

        // Clash Horizon's launch trail: a brush stroke whose tail splits into three strands (dark ink under a coloured body
        // and a white-hot core), with speed lines at its head.
        static void DrawTrail(List<TrailPt> tr, Color32 c)
        {
            if (tr.Count < 2) return;
            Color32 ink = new Color32(34, 26, 38, 255), hot = Common.MixColor(c, Rl.WHITE, 0.55f);
            for (int layer = 0; layer < 3; ++layer)
            {
                Rl.BeginBlendMode(layer < 2 ? Rl.Blend.Frame : Rl.Blend.Additive);  // cel bands: ink, the colour, then the light
                for (int s = -1; s <= 1; ++s)
                {
                    float reach = s == 0 ? 1.0f : 0.72f;  // the side strands end first: a dry brush's split tail
                    for (int j = 0; j + 1 < tr.Count; ++j)
                    {
                        TrailPt p = tr[j], q = tr[j + 1];
                        float kp = 1.0f - p.age / (kTrailLife * reach), kq = 1.0f - q.age / (kTrailLife * reach);
                        if (kq <= 0.0f) break;
                        Vec2 d = q.pos - p.pos;
                        if (d.Len2() < 0.01f) continue;
                        d = d.Norm();
                        var n = new Vec2(-d.y, d.x);
                        float wp = p.w * kp, wq = q.w * kq;
                        // The strands spread apart toward the tail.
                        Vec2 op = n * (s * p.w * 0.38f * (1.0f - kp * 0.6f)), oq = n * (s * q.w * 0.38f * (1.0f - kq * 0.6f));
                        float scale = (layer == 0 ? 0.62f : layer == 1 ? 0.42f : 0.14f) * (s == 0 ? 1.0f : 0.7f);
                        Color32 col = layer == 0 ? ink : layer == 1 ? c : hot;
                        Color32 cp = Rl.WithAlpha(col, Minf(1.0f, kp * 1.6f) * (layer == 0 ? 0.8f : 1.0f));
                        Color32 cq = Rl.WithAlpha(col, Minf(1.0f, kq * 1.6f) * (layer == 0 ? 0.8f : 1.0f));
                        Rl.Quad4(V(p.pos + op + n * (wp * scale)), V(q.pos + oq + n * (wq * scale)),
                                 V(q.pos + oq - n * (wq * scale)), V(p.pos + op - n * (wp * scale)), cp, cq, cq, cp);
                    }
                }
            }
            if (tr[0].age < 2)  // speed lines along the head, a new pattern each frame
            {
                Vec2 d = (tr[1].pos - tr[0].pos).Norm(), n = new Vec2(-d.y, d.x);
                float w = tr[0].w;
                for (int i = 0; i < 4; ++i)
                {
                    float off = ((tr[1].pos.x * 7.0f + i * 13.0f) % 10.0f / 10.0f - 0.5f) * 1.6f * w, len = w * (1.4f + 0.3f * i);
                    Vec2 a = tr[0].pos + n * off + d * (0.5f * w);
                    Rl.DrawLineEx(V(a), V(a + d * len), 3.0f, Rl.WithAlpha(Rl.WHITE, 0.55f));
                }
            }
            Rl.BeginBlendMode(Rl.Blend.Frame);
        }

        // The marks, the smoke and the pixel chips in front of everything in the world.
        public void DrawImpacts()
        {
            foreach (var s in sprites)
                if (s.follow == -1) DrawSprite(s);
            foreach (var p in parts) DrawPart(p);
        }

        static void DrawPart(Part p)
        {
            float k = p.life / p.maxLife, a = Minf(1.0f, k * (p.ray ? 2.0f : 3.0f));
            if (p.ray)
            {
                var d = new Vector2(MathF.Cos(p.rot), MathF.Sin(p.rot));
                float r0 = 6.0f + p.size1 * (1.0f - k), r1 = r0 + p.size * k, w = 2.0f + 2.0f * k;
                Vector2 at = V(p.pos);
                Rl.DrawLineEx(at + d * r0, at + d * r1, w + 2.0f, Rl.WithAlpha(p.color, a));
                Rl.DrawLineEx(at + d * r0, at + d * r1, w, Rl.WithAlpha(Rl.WHITE, a));
                return;
            }
            float s = Maxf(2.0f, Round(Lerpf(p.size1, p.size, k))), x = Round(p.pos.x - s / 2.0f), y = Round(p.pos.y - s / 2.0f);
            Rl.DrawRectangleRec(x - 1.0f, y - 1.0f, s + 2.0f, s + 2.0f, Rl.WithAlpha(new Color32(34, 26, 38, 255), a));
            Rl.DrawRectangleRec(x, y, s, s, Rl.WithAlpha(k > 0.75f ? Rl.WHITE : p.color, a));
        }

        static float Hash(int seed, int i) => (uint)(seed * 73856093 ^ i * 19349663) % 1000u / 1000.0f;
        static float EaseOut(float t) => 1.0f - (1.0f - t) * (1.0f - t) * (1.0f - t);

        // Clash Horizon's KO: at the screen's edge, a flash, a three-strand brush blast back into the screen (ink, the
        // fighter's colour, a white core), a shockwave ring, ink rays and droplets; all of it eases out over 70 frames.
        static void DrawKo(KoTear k, Vector2 sp)
        {
            var at = new Vector2(Clampf(sp.x, 0.0f, Rl.kScreenW), Clampf(sp.y, 0.0f, Rl.kScreenH));
            var inward = new Vector2(-k.dir.x, -k.dir.y);
            float t = k.t, fade = Clampf(1.0f - (t - 18.0f) / 52.0f, 0.0f, 1.0f), grow = EaseOut(Minf(1.0f, t / 6.0f));
            Color32 ink = new Color32(34, 26, 38, 255), hot = Common.MixColor(k.color, Rl.WHITE, 0.6f);
            Vector2 Turn(Vector2 v, float deg)
            {
                float r = deg * kPi / 180.0f, cs = MathF.Cos(r), sn = MathF.Sin(r);
                return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
            }
            // The blast: three strands fanning out, each a wedge from the edge, thinning as it fades.
            for (int layer = 0; layer < 3; ++layer)
            {
                Rl.BeginBlendMode(layer < 2 ? Rl.Blend.Frame : Rl.Blend.Additive);  // cel bands: ink, the colour, then the light
                for (int s = -1; s <= 1; ++s)
                {
                    Vector2 d = Turn(inward, s * 11.0f), n = new Vector2(-d.y, d.x);
                    float len = 560.0f * grow * (s == 0 ? 1.0f : 0.7f + 0.1f * Hash(k.seed, s + 5)), w = 92.0f * (s == 0 ? 1.0f : 0.55f) * (0.35f + 0.65f * fade);
                    float scale = layer == 0 ? 1.0f : layer == 1 ? 0.72f : 0.28f;
                    Color32 col = Rl.WithAlpha(layer == 0 ? ink : layer == 1 ? k.color : hot, fade * (layer == 0 ? 0.85f : 1.0f));
                    Vector2 tip = at + d * (len * (layer == 0 ? 1.04f : 1.0f)), b0 = at + n * (w * scale), b1 = at - n * (w * scale);
                    Rl.Quad4(b0, at + d * (len * 0.45f) + n * (w * scale * 0.55f), at + d * (len * 0.45f) - n * (w * scale * 0.55f), b1, col, col, col, col);
                    Rl.DrawTriangle(at + d * (len * 0.45f) + n * (w * scale * 0.55f), tip, at + d * (len * 0.45f) - n * (w * scale * 0.55f), col);
                }
            }
            Rl.BeginBlendMode(Rl.Blend.Additive);
            if (t < 5.0f)  // the flash
                Rl.DrawCircleV(at, 120.0f + 160.0f * (t / 5.0f), Rl.WithAlpha(Rl.WHITE, 1.0f - t / 5.0f));
            Rl.DrawCircleV(at, 70.0f * (0.4f + 0.6f * fade), Rl.WithAlpha(hot, 0.5f * fade));  // the glow at the edge
            if (t < 32.0f)  // the shockwave
            {
                float r = 50.0f + 420.0f * EaseOut(t / 32.0f), th = 18.0f * (1.0f - t / 32.0f) + 2.0f;
                Rl.DrawRing(at, r - th, r, 0.0f, 360.0f, 48, Rl.WithAlpha(hot, 1.0f - t / 32.0f));
            }
            // Ink rays and droplets thrown back into the screen.
            for (int i = 0; i < 12; ++i)
            {
                Vector2 d = Turn(inward, (Hash(k.seed, i) - 0.5f) * 150.0f);
                float reach = 260.0f + 420.0f * Hash(k.seed, i + 40), r1 = reach * EaseOut(Minf(1.0f, t / 10.0f)), r0 = r1 * EaseOut(Minf(1.0f, t / 36.0f));
                if (r1 - r0 > 2.0f)
                {
                    Rl.BeginBlendMode(Rl.Blend.Frame);
                    Rl.DrawLineEx(at + d * r0, at + d * r1, 9.0f, Rl.WithAlpha(ink, fade));
                    Rl.BeginBlendMode(Rl.Blend.Additive);
                    Rl.DrawLineEx(at + d * r0, at + d * r1, 4.0f, Rl.WithAlpha(i % 3 == 0 ? Rl.WHITE : k.color, fade));
                }
                float dist = (90.0f + 330.0f * Hash(k.seed, i + 80)) * EaseOut(Minf(1.0f, t / 16.0f)), rad = (5.0f + 12.0f * Hash(k.seed, i + 120)) * fade;
                Vector2 drop = at + Turn(d, 8.0f) * dist;
                Rl.BeginBlendMode(Rl.Blend.Frame);
                Rl.DrawCircleV(drop, rad + 2.5f, Rl.WithAlpha(ink, fade));
                Rl.DrawCircleV(drop, rad, Rl.WithAlpha(k.color, fade));
            }
            Rl.BeginBlendMode(Rl.Blend.Frame);
        }

        // On the screen: the KO bursts at its edge, the combo counters, the weapons' names.
        public void DrawScreen(Rl.Camera2D cam)
        {
            foreach (var k in kos) DrawKo(k, Rl.GetWorldToScreen2D(V(k.pos), cam));
            foreach (var c in combos)
            {
                if (c.hits < 3) continue;
                float fade = c.live ? 1.0f : Clampf((70 - c.since) / 25.0f, 0.0f, 1.0f);
                if (fade <= 0.0f) continue;
                Vector2 sp = Rl.GetWorldToScreen2D(V(c.pos), cam);
                float pop = c.since < 8 ? 1.0f + 0.45f * (1.0f - c.since / 8.0f) : 1.0f, size = Minf(52.0f, 34.0f + 2.0f * c.hits) * pop;
                string num = c.hits.ToString();
                float nw = Common.TextWidth(num, size, FontKind.Title), lw = Common.TextWidth("COUPS !", size * 0.5f, FontKind.Title);
                float x = Clampf(sp.x - (nw + 8.0f + lw) / 2.0f, 10.0f, Rl.kScreenW - nw - lw - 18.0f);
                float y = Clampf(sp.y - size - (c.live ? 0.0f : (1.0f - fade) * 20.0f), 70.0f, Rl.kScreenH - 170.0f);
                Color32 col = Rl.WithAlpha(Common.MixColor(c.color, Rl.WHITE, 0.25f), fade), ink = Rl.WithAlpha(Ui.kInk, fade);
                Common.DrawTextOutlined(num, x, y, size, col, ink, 3.5f, FontKind.Title);
                Common.DrawTextOutlined("COUPS !", x + nw + 8.0f, y + size * 0.42f, size * 0.5f, Rl.WithAlpha(Rl.WHITE, fade), ink, 2.5f, FontKind.Title);
                if (c.damage >= 1.0f)
                    Common.DrawTextOutlined($"+{(int)c.damage} %", x + nw + 8.0f, y + size * 0.92f, size * 0.36f,
                                            Rl.WithAlpha(Common.MixColor(c.color, Rl.WHITE, 0.6f), fade), ink, 2.0f);
            }
            foreach (var t in texts)
            {
                Vector2 sp = Rl.GetWorldToScreen2D(V(t.pos), cam);
                float u = t.t / 100.0f, a = Minf(1.0f, (1.0f - u) * 5.0f), pop = t.t < 8 ? 1.0f + 0.5f * (1.0f - t.t / 8.0f) : 1.0f;
                float size = 30.0f * pop, w = Common.TextWidth(t.text, size, FontKind.Title);
                float x = Clampf(sp.x - w / 2.0f, 10.0f, Rl.kScreenW - w - 10.0f), y = Clampf(sp.y - 50.0f * u, 10.0f, Rl.kScreenH - 140.0f);
                Common.DrawTextOutlined(t.text, x, y, size, Rl.WithAlpha(t.color, a), Rl.WithAlpha(Ui.kInk, a), 3.0f, FontKind.Title);
            }
        }
    }
}
