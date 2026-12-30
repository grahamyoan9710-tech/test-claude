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
    public sealed partial class Fx
    {
        sealed class SpriteFx
        {
            public string name;
            public Vec2 pos, off;
            public float size, rot;
            public bool flip;
            public int t, follow = -1;  // the fighter it moves with; -1: none, drawn in front; -2: none, drawn behind
            public Color32 tint = Rl.WHITE;
            public CharacterDef fire;  // whose colours the crimson and gold sheet takes (Ui.BeginFire); null: its own
            // FxH02.cs: played by that fighter's move from that frame, removed at age `end`; follows in front; grows in
            public int owner = -1, move, from, end = int.MaxValue;
            public bool front;
            public float grow0 = 1.0f, grow, rise = 1.0f, floor;
        }

        sealed class Part  // a pixel chip, or one ray of a star
        {
            public bool ray;
            public Vec2 pos, vel;
            public float life, maxLife, size, size1, gravity, drag = 0.92f, rot, rotVel;
            public Color32 color;
        }

        sealed class KoTear { public Vec2 pos, dir; public Color32 color; public int t; }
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
        readonly int[] flight = new int[4];  // frames each fighter's launch trail has been fed; 0: none
        int boil;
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

        // The ultimate's and the falling weapons' sheets, in d's colours.
        internal void Fire(string name, Vec2 at, float size, CharacterDef d, bool behind)
        {
            if (FxArt.InfoOf(name) != null) sprites.Add(new SpriteFx { name = name, pos = at, size = size, follow = behind ? -2 : -1, fire = d });
        }

        internal void Shake(float px) => shake = Maxf(shake, px);
        internal void Unname(string weapon) => texts.RemoveAll(t => t.text == weapon && t.t <= 1);  // just taken: its plate is still there, naming it

        internal bool MoveFx(Match m, int who, string name, Vec2 at, float size = 1.0f)
        {
            if (who < 0 || who >= m.fighters.Count || FxArt.InfoOf(name) == null) return false;
            var f = m.fighters[who];
            PlayFx(name, at, FxArt.Size(name, f.def, size), 0.0f, f.facing < 0);
            return true;
        }

        // The drawn hit: star flare, crescent, lightning, sparks and ink in the owner's colour, its white-hot core on top.
        bool HitSpark(Vec2 pos, Vec2 dir, float kb, bool big, Color32 tint)
        {
            if (FxArt.InfoOf("pfx_hb_hit") == null) return false;
            if (dir.Len2() < 0.01f) dir = new Vec2(1.0f, 0.0f);
            float heavy = Clampf(kb / 120.0f, 0.12f, 1.6f) * (big ? 1.3f : 1.0f), size = 0.34f + 0.24f * Minf(heavy, 1.4f), rot = MathF.Atan2(dir.y, dir.x);
            PlayFx("pfx_hb_hit", pos, size, rot, false, tint);
            PlayFx("pfx_hb_hit_core", pos, size, rot);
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

        // Hakuen's hit (Blender, tools/blender/h01_vfx_v2.py): a star for the fists, a cut along the swing for a weapon,
        // and flames that always rise. A crit (a kill or a critical hit) plays the _crit sheets.
        void H01Hit(Fighter a, Vec2 pos, Vec2 dir, bool big, bool crit, float height)
        {
            if (dir.Len2() < 0.01f) dir = new Vec2(1.0f, 0.0f);
            bool blade = a.weapon >= 0;
            // Angles in degrees with the attacker facing right, y down (+ = clockwise): the knockback, or the jab's swing.
            float sw = MathF.Atan2(dir.y, dir.x * a.facing) * 180.0f / kPi, z = big ? (blade ? 0.70f : 0.74f) : (blade ? 0.62f : 0.58f);
            if (a.move == MoveId.Jab) { z = blade ? 0.58f : 0.56f; if (blade) sw = 50.0f; }
            else if (a.move == MoveId.Jab2) { z = blade ? 0.60f : 0.58f; if (blade) sw = -50.0f; }
            else if (a.move == MoveId.Jab3) { z = blade ? 0.66f : 0.74f; if (blade) sw = 80.0f; }
            bool flip = blade && sw < 0.0f;  // an upward cut is mirrored and turned over, so its bulge still faces forward
            float rot = flip ? sw + 180.0f : sw;
            if (a.facing < 0) { flip = !flip; rot = -rot; }
            string fx = (blade ? "pfx_h01_cut" : "pfx_h01_star") + (crit ? "_crit" : "");
            float k = height / 150.0f;  // the sheets are drawn at 150 px per fighter height; the crit ones bigger
            PlayFx(fx, pos, k * z * (crit ? (blade ? 0.65f : 0.72f) : 1.0f), rot * kPi / 180.0f, flip);
            PlayFx(crit ? "pfx_h01_flames_crit" : "pfx_h01_flames", pos, k * z * (crit ? 0.72f : 1.0f), 0.0f, a.facing < 0);  // never turned
        }

        // h01Height > 0: Hakuen's floor crack (bolt, white-hot crack cooling to crimson, debris, smoke) instead of the wave
        void GroundImpact(Match m, Vec2 feet, Color32 tint, float px, float h01Height = 0.0f)  // the solid ground right under the feet, if any
        {
            foreach (var p in m.platforms)
            {
                var r = p.rect;
                if (!p.solid || feet.x < r.Left() + 6.0f || feet.x > r.Right() - 6.0f || feet.y < r.Top() - 30.0f || feet.y > r.Top() + 40.0f)
                    continue;
                if (h01Height > 0.0f && FxArt.InfoOf("pfx_h01_crack") != null)
                {
                    PlayFx("pfx_h01_crack", new Vec2(feet.x, r.Top()), h01Height / 100.0f);
                    return;
                }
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
            {
                H02Event(m, e);
                H03Event(m, e);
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
                        bool big = e.impact || e.crit || kb >= 140.0f, lethal = (e.impact && kb >= 140.0f) || kb >= 200.0f;
                        Color32 hitCol = e.fx == HitFx.Normal ? new Color32(255, 196, 72, 255) : Common.HitFxColor(e.fx);
                        Color32 tint = Common.MixColor(Has(e.a) ? Common.HitFxColor(HeroElement(F[e.a].def.hero)) : hitCol, Rl.WHITE, 0.35f);
                        float px = Has(e.b) ? FighterArt.PixelScale(F[e.b].def) : Has(e.a) ? FighterArt.PixelScale(F[e.a].def) : 1.0f;
                        bool h01 = Has(e.a) && F[e.a].def.hero == Hero.H01 && FxArt.InfoOf("pfx_h01_star") != null;
                        float hh = Has(e.b) ? F[e.b].Height() : Has(e.a) ? F[e.a].Height() : 150.0f;
                        if (h01 && Has(e.b))  // a swing reports its first touch (above the head on a down cut): the hit stays on the chest
                        {
                            Vec2 c = F[e.b].Center();
                            float x = Clampf(pos.x, c.x - hh * 0.1f, c.x + hh * 0.1f);
                            if (Has(e.a) && F[e.a].weapon >= 0) x = c.x + Math.Sign(e.dir.x) * hh * 0.1f;  // a cut: past the centre on the launch side, where the hurt pose leans
                            pos = new Vec2(x, Clampf(pos.y, c.y - hh * 0.12f, c.y + hh * 0.05f));
                        }
                        if (H01SkillHit(F, e) || H02Hit(F, e, pos, lethal || e.crit) || H03Hit(F, e, pos, lethal || e.crit)) { }
                        else if (h01) H01Hit(F[e.a], pos, e.dir, big, lethal || e.crit, hh);
                        else if (!HitSpark(pos, e.dir, kb, big, Has(e.a) ? Common.HitFxColor(HeroElement(F[e.a].def.hero)) : hitCol)) PixelImpact(pos, e.dir, kb, hitCol, false);
                        if (kb >= 140.0f && Has(e.b)) GroundImpact(m, F[e.b].pos, tint, px, h01 ? hh : 0.0f);  // the ground bursts under the victim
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
                        if ((e.crit || kb >= 100.0f) && !lethal) Audio.Play(Sfx.ImpactBoom, Clampf(kb / 400.0f, 0.25f, 0.45f), 1.3f);  // a thump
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
                        if (Has(e.a)) kos.Add(new KoTear { pos = e.pos, dir = e.dir, color = Common.MixColor(c, Rl.WHITE, 0.08f) });
                        shake = Maxf(shake, 24.0f);
                        Audio.Play(Sfx.KO, 1.0f);
                        Audio.Play(Sfx.Crowd, 0.6f, rng.Range(0.95f, 1.05f));
                        if (e.a >= 0 && m.frame - lethalAt[e.a & 3] < 180) break;  // its lethal blow already had the picture
                        int killer = Has(e.b) && e.b != e.a && F[e.b].Active() ? e.b : -1;
                        StartImpact(m, e.pos, 5, true);
                        if (killer >= 0) punchPos = F[killer].Center();
                        break;
                    }
                    case EvType.Jump: MoveFx(m, e.a, "pfx_hb_jump", e.pos); Audio.Play(Sfx.Jump, 0.35f, rng.Range(0.95f, 1.05f)); break;
                    case EvType.AirJump: MoveFx(m, e.a, "pfx_hb_jump", e.pos, 0.8f); Audio.Play(Sfx.AirJump, 0.35f, rng.Range(0.95f, 1.05f)); break;
                    case EvType.Dash: MoveFx(m, e.a, "pfx_hb_dash", e.pos); break;
                    case EvType.Land:  // a landing, a slide when it lands running, the body thrown down on the ground
                    {
                        bool down = Has(e.a) && (F[e.a].state == FState.Knockdown || F[e.a].state == FState.Hitstun);
                        bool sliding = Has(e.a) && MathF.Abs(F[e.a].vel.x) > 5.0f;
                        MoveFx(m, e.a, sliding && !down ? "pfx_hb_dash" : "pfx_hb_land", e.pos);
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
                        H01Parry(F, e);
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
        }

        public void Update(Match m)
        {
            var F = m.fighters;
            match = m;
            sprites.RemoveAll(s => !H02Tick(s, F));
            boil = m.frame;
            for (int i = 0; i < Math.Min(F.Count, flight.Length); ++i)  // the launch trail: drawn smoke puffs, struck by small bolts
            {
                var f = F[i];
                Vec2 v = f.vel + f.kbVel;
                // a live trail keeps following the fighter as it slows at the top of its arc
                if (!f.Active() || f.state != FState.Hitstun || f.grounded || f.hitlag > 0 || v.Len2() <= (flight[i] > 0 ? 9.0f : 144.0f)) { flight[i] = 0; continue; }
                int n = flight[i]++;
                float sp = MathF.Sqrt(v.Len2()), k = Clampf(sp / 24.0f, 0.6f, 1.15f);
                Vec2 nrm = new Vec2(-v.y / sp, v.x / sp), at = f.Center() + nrm * rng.Range(-6.0f, 6.0f);
                Color32 slot = Common.SlotColor(f);
                if (n % 2 == 0)
                    sprites.Add(new SpriteFx { name = "pfx_hb_smoke", pos = at, size = FxArt.Size("pfx_hb_smoke", f.def, 2.0f * k), rot = rng.Range(-0.4f, 0.4f),
                                               flip = rng.Range(0.0f, 1.0f) < 0.5f, follow = -2, tint = Common.MixColor(slot, Rl.WHITE, 0.8f) });
                if (n % 6 == 3)
                    foreach (var (name, c) in new[] { ("pfx_hb_bolt", slot), ("pfx_hb_bolt_core", Rl.WHITE) })
                        sprites.Add(new SpriteFx { name = name, pos = at, size = FxArt.Size(name, f.def, 1.6f * k), rot = MathF.Atan2(v.y, v.x), follow = -2, tint = c });
            }
            for (int i = 0; i < Math.Min(F.Count, castSeen.Length); ++i)  // a move's technique effect, once per move
            {
                var f = F[i];
                var md = f.CurrentMove();
                var now = (md != null ? (int)f.move : -1, md != null ? f.moveFrame : -1);
                string cf = md?.castFx;
                int cfFrame = md?.castFxFrame ?? -1;
                // Hakuen's katana ledge and get-up attacks are shared moves, so Roster hangs no effect on them: their trail starts here.
                if (md != null && cf == null && f.def.id == "h01" && f.weapon == 0 && (f.move == MoveId.LedgeAttack || f.move == MoveId.GetupAttack))
                {
                    cf = f.move == MoveId.LedgeAttack ? "pfx_h01_a_ledgeattack" : "pfx_h01_a_getupattack";
                    cfFrame = md.hitboxes[0].start;
                }
                if (cf != null && f.moveFrame == cfFrame && now != castSeen[i] && cf.StartsWith("pfx_", StringComparison.Ordinal) &&
                    FxArt.InfoOf(cf) != null)
                {
                    var at = f.pos + new Vec2(md.castFxAt.x * f.facing, md.castFxAt.y);
                    float size = FxArt.Size(cf, f.def, md.castFxScale);
                    sprites.Add(new SpriteFx { name = cf, pos = at, off = md.castFxAt, size = size, flip = f.facing < 0, follow = md.castFxStays ? -2 : i });
                    if (FxArt.InfoOf(cf + "_front") != null)  // its part in front of the fighter
                        sprites.Add(new SpriteFx { name = cf + "_front", pos = at, off = md.castFxAt, size = size, flip = f.facing < 0 });
                }
                H02Cues(m, f, i, castSeen[i]);
                H01Cues(f, i, castSeen[i]);
                castSeen[i] = now;
            }
            foreach (var s in sprites)
                if (s.follow >= 0 && s.follow < F.Count)
                    s.pos = F[s.follow].pos + new Vec2(s.off.x * F[s.follow].facing, s.off.y + (s.rise < 1.0f ? (s.floor - F[s.follow].pos.y) * (1.0f - s.rise) : 0.0f));
            sprites.RemoveAll(s => FxArt.InfoOf(s.name) is not { } I || (s.t / 60.0f >= I.Duration() && !(I.loop && s.end < int.MaxValue)));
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

        void DrawSprite(SpriteFx s)
        {
            if (s.fire != null) Ui.BeginFire(s.fire);
            if (s.t >= 0) FxArt.Draw(s.name, s.t / 60.0f, V(s.pos), s.size * Minf(1.0f, s.grow0 + s.grow * s.t), s.rot, s.flip, 1.0f, s.tint);
            if (s.fire != null) Ui.EndFire();
        }

        // The techniques' effects behind the fighters.
        public void DrawBack()
        {
            if (match != null) { H02Dusk(); H01Dusk(); }
            foreach (var s in sprites)
                if (s.follow != -1 && !s.front) DrawSprite(s);
            H02Marks(true);
            H03Lasting(true);
        }

        // The marks, the smoke and the pixel chips in front of everything in the world.
        public void DrawImpacts()
        {
            foreach (var s in sprites)
                if (s.follow == -1 || s.front) DrawSprite(s);
            H02Marks(false);
            H03Lasting(false);
            foreach (var p in parts) DrawPart(p);
        }

        void DrawPart(Part p)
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

        // On the screen: the KO tears at its edge, the combo counters, the weapons' names.
        public void DrawScreen(Rl.Camera2D cam)
        {
            if (FxArt.InfoOf("pfx_hb_ko") != null)
                foreach (var k in kos)
                {
                    Vector2 sp = Rl.GetWorldToScreen2D(V(k.pos), cam);
                    float rot = Round(MathF.Atan2(-k.dir.x, k.dir.y) / (0.5f * kPi)) * 0.5f * kPi;
                    var at = new Vector2(Clampf(sp.x, 0.0f, Rl.kScreenW), Clampf(sp.y, 0.0f, Rl.kScreenH));
                    float size = MathF.Abs(MathF.Sin(rot)) > 0.5f ? 0.95f : 0.62f;
                    FxArt.Draw("pfx_hb_ko", k.t / 60.0f, at, size, rot, false, 1.0f, k.color, false);
                    FxArt.Draw("pfx_hb_ko_core", k.t / 60.0f, at, size, rot, false, 1.0f, null, false);  // the white-hot core over the tinted body
                }
            Rl.DrawGlow();  // over every effect, under the texts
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
