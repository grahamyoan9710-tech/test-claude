using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;
using static ClashHorizon.Core.MoveId;

namespace ClashHorizon.Game
{
    // Fuyuri's effects (Blender: tools/blender/h02_vfx.py, h02_spirits.py, h02_ults.py, h02_kit.py), where and when the approved previews
    // show them. Places are pixels from her feet, 150 to her height; angles are degrees upwards.
    public sealed partial class Fx
    {
        // An effect of one of her moves. Its clock is the move's: a hit pause holds it with her, and it goes if the move is cut.
        sealed class Cue
        {
            public int slot, move, from, until;  // with this weapon (-1: bare hands), these frames; until 0: its last picture
            public string name;
            public float x, up, size = 1.0f, grow0 = 1.0f, grow = 0.0f, rise = 1.0f;  // rise: how much of her climb it follows
            public bool behind, stays;           // behind her; left on the floor where it appears
        }

        static Cue Trail(int move, int from, string name) => new Cue { slot = 0, move = move, from = from, name = name };

        static readonly Cue[] kH02Cues =
        {
            Trail(Jab, 5, "trail1"), Trail(Jab2, 4, "trail2"), Trail(Jab3, 2, "trail3"), Trail(FTilt, 6, "trail_ftilt"),
            Trail(UTilt, 5, "trail_utilt"), Trail(DTilt, 5, "trail_dtilt"), Trail(NAir, 4, "trail_nair"), Trail(FAir, 8, "trail_fair"),
            Trail(NSpecial, 0, "trail_nspecial"), Trail(SSpecial, 11, "trail_sspecial"), Trail(USpecial, 6, "trail_uspecial"),
            Trail(DSpecial, 13, "trail_dspecial"),
            new Cue { slot = 0, move = DSpecial, from = 16, name = "slam", x = 104, up = 2, stays = true },
            new Cue { slot = -1, move = NSpecial, from = 5, until = 14, name = "palm", x = 16, up = 74, grow0 = 0.12f, grow = 0.022f },
            new Cue { slot = -1, move = SSpecial, from = 5, name = "slide", x = 130, up = 2, stays = true },
            new Cue { slot = -1, move = USpecial, from = 4, name = "spiral", size = 1.05f, rise = 0.55f, behind = true },
            new Cue { slot = -1, move = USpecial, from = 4, name = "spiral_front", size = 1.05f, rise = 0.55f },
            new Cue { slot = -1, move = DSpecial, from = 1, name = "guard", up = 2 },  // it burns away from frame 25 on: her counter jumps there
            new Cue { slot = 1, move = USpecial, from = 6, until = 56, name = "lift", up = 14, grow0 = 0.4f, grow = 0.06f, behind = true },
            new Cue { slot = 1, move = USpecial, from = 6, until = 56, name = "lift_front", up = 14, grow0 = 0.4f, grow = 0.06f },
            new Cue { slot = 1, move = USpecial, from = 55, name = "pop", size = 0.6f, stays = true },
            new Cue { slot = 1, move = FinalSmash, from = 4, until = 34, name = "ward", x = 10, up = 2, size = 0.8f },
            new Cue { slot = -1, move = FinalSmash, from = 30, name = "great", behind = true },
            new Cue { slot = -1, move = FinalSmash, from = 85, name = "quake", x = 150, stays = true },
            new Cue { slot = -1, move = FinalSmash, from = 116, name = "hand", x = 195, up = 165, stays = true },
        };

        // Angle and size of a blow's star (bare hands) and of its cut (the glaive).
        static readonly Dictionary<int, (float angle, float size)> kH02Stars = new Dictionary<int, (float, float)>
        {
            [Jab] = (0, 0.62f), [Jab2] = (-24, 0.62f), [Jab3] = (0, 0.85f), [FTilt] = (0, 0.72f), [UTilt] = (58, 0.70f), [DTilt] = (0, 0.60f),
            [DashAttack] = (14, 0.82f), [FSmash] = (0, 0.78f), [USmash] = (80, 0.76f), [DSmash] = (-6, 0.70f), [NAir] = (4, 0.62f),
            [FAir] = (-14, 0.74f), [BAir] = (180, 0.74f), [UAir] = (84, 0.66f), [DAir] = (-62, 0.76f), [SSpecial] = (0, 0.64f),
            [USpecial] = (0, 0.60f), [Pummel] = (0, 0.50f), [FThrow] = (10, 0.66f), [BThrow] = (150, 0.66f), [UThrow] = (80, 0.66f),
            [DThrow] = (60, 0.66f)
        };
        static readonly Dictionary<int, (float angle, float size)> kH02Cuts = new Dictionary<int, (float, float)>
        {
            [Jab] = (3, 0.70f), [Jab2] = (-68, 0.74f), [Jab3] = (64, 0.88f), [FTilt] = (72, 0.78f), [UTilt] = (82, 0.76f), [DTilt] = (30, 0.68f),
            [NAir] = (-74, 0.72f), [FAir] = (-80, 0.80f), [SSpecial] = (3, 0.62f), [USpecial] = (84, 0.84f), [DSpecial] = (-74, 0.72f)
        };
        static readonly float[] kH02Wheel = { 70, -60, 75, -74 };  // the wheel's four cuts
        static readonly (float x, float up)[] kH02Pops =          // the talismans of her ultimate go off here, round the foe
            { (-52, 40), (46, 120), (-30, 150), (60, 60), (-60, 100), (20, 30), (38, 165), (0, 95) };
        const float kH02Px = 96.0f / 150.0f;                       // world units per pixel of her drawings
        const float kH02Lift = 16.0f;                              // her ultimate lifts the foe this much (Roster.MakeH02, holdAt)
        readonly int[] h02Shot = new int[4];                       // the skill each fighter last threw something with
        Match match;

        static Vec2 H02At(float x, float up, int facing) => new Vec2(x * facing, -up) * kH02Px;

        SpriteFx H02Fx(string name, Vec2 at, float size, float angle = 0.0f, int facing = 1, bool behind = false)
        {
            var s = new SpriteFx { name = "pfx_h02_" + name, pos = at, size = size * kH02Px, rot = -angle * facing * kPi / 180.0f,
                                   flip = facing < 0, follow = behind ? -2 : -1 };
            if (FxArt.InfoOf(s.name) != null) sprites.Add(s);
            return s;
        }

        // Her move's effects, as its frames come (a frame can be skipped: a counter jumps to its riposte).
        void H02Cues(Match m, Fighter f, int i, (int move, int frame) was)
        {
            if (f.def.hero != Hero.H02 || f.CurrentMove() == null) return;
            bool fresh = f.move != was.move || f.moveFrame < was.frame;
            bool Now(int frame) => f.moveFrame >= frame && (fresh || was.frame < frame);
            foreach (var c in kH02Cues)
            {
                if (c.move != f.move || c.slot != f.weapon || !Now(c.from)) continue;
                var s = H02Fx(c.name, f.pos + H02At(c.x, c.up, f.facing), c.size, 0.0f, f.facing, c.behind);
                s.grow0 = c.grow0; s.grow = c.grow;
                if (c.stays) continue;
                s.off = H02At(c.x, c.up, 1);
                s.follow = i; s.front = !c.behind;
                s.rise = c.rise; s.floor = f.pos.y;
                s.owner = i; s.move = c.move; s.from = c.from;
                if (c.until > 0) s.end = c.until - c.from;
            }
            if (f.move == FinalSmash && f.weapon >= 0 && Now(f.weapon == 1 ? 128 : 109))  // under every foe she holds: the last seal, or the floor splits
                foreach (var v in m.fighters)
                    if (v.state == FState.Captured && v.captor == f.id)
                    {
                        if (f.weapon == 1) H02Fx("final", v.pos + new Vec2(0.0f, kH02Lift) + H02At(0, 12, 1), 1.0f, 0.0f, f.facing);
                        else H02Fx("fall", v.capturePos, 1.0f, 0.0f, f.facing);
                    }
        }

        // The clock of a move's effect; false: the move was cut, or it is over.
        static bool H02Tick(SpriteFx s, List<Fighter> F)
        {
            if (s.owner < 0) { ++s.t; return s.t < s.end; }
            var f = F[s.owner];
            bool same = f.CurrentMove() != null && f.move == s.move;
            if (same && f.moveFrame >= s.from) s.t = f.moveFrame - s.from;
            else ++s.t;
            return s.t < s.end && (same || f.state == FState.Helpless || (s.move <= Jab2 && f.move == s.move + 1));
        }

        // Her blows: a star for the hands, a cut along the blade, the green spirits for the talismans and the skills.
        bool H02Hit(List<Fighter> F, GameEvent e, Vec2 pos, bool crit)
        {
            int by = e.a >= 0 ? e.a : e.b >= 0 ? F[e.b].lastHitBy : -1;
            if (by < 0 || by >= F.Count || F[by].def.hero != Hero.H02 || FxArt.InfoOf("pfx_h02_star") == null) return false;
            var f = F[by];
            int mv = f.CurrentMove() != null ? f.move : -1, side = f.facing;
            if (e.a < 0)  // what she threw (the trap has its own seal)
            {
                int with = h02Shot[by & 3];
                if (with != DSpecial) H02Fx("pop", e.b >= 0 ? new Vec2(F[e.b].pos.x, pos.y) : pos, with == SSpecial ? 0.60f : f.weapon == 1 ? 1.05f : 0.95f, 0.0f, side);
            }
            else if (mv == FinalSmash)
            {
                int n = (f.moveFrame - 98) / 4;
                if (f.weapon == 1 && f.moveFrame >= 98 && n < kH02Pops.Length && e.b >= 0)
                    H02Fx("pop", F[e.b].pos + new Vec2(0.0f, kH02Lift) + H02At(kH02Pops[n].x, kH02Pops[n].up, side), 0.62f + 0.05f * n, 0.0f, side);
            }
            else if (e.fx == HitFx.Slash)
            {
                int n = Math.Clamp((f.moveFrame - 4) / 8, 0, 3);
                var (angle, size) = mv == NSpecial ? (kH02Wheel[n], 0.50f + 0.06f * n) : kH02Cuts.TryGetValue(mv, out var c) ? c : (0.0f, 0.70f);
                H02Fx(crit ? "cut_crit" : "cut", pos, crit ? 0.80f : size, angle, side);
            }
            else if (e.fx == HitFx.Nature && f.weapon == 1)
                H02Fx("pop", pos, mv == Jab3 ? 0.75f : 0.55f, 0.0f, side);
            else if (mv == DSpecial)
                H02Fx("riposte", pos, 0.80f, 0.0f, side);
            else
            {
                var (angle, size) = kH02Stars.TryGetValue(mv, out var c) ? c : (0.0f, 0.70f);
                H02Fx(crit ? "star_crit" : "star", pos, crit ? 0.80f : size, angle, side);
                if (e.fx == HitFx.Nature && e.b >= 0)  // a skill: the spirits go off on the foe just after
                {
                    var s = H02Fx("pop", F[e.b].pos, mv == SSpecial ? 0.72f : 0.66f, 0.0f, side);
                    s.t = -6; s.follow = e.b; s.front = true; s.off = H02At(0, 86, 1);
                }
            }
            return true;
        }

        void H02Event(Match m, GameEvent e)
        {
            var F = m.fighters;
            int side = e.a >= 0 && e.a < F.Count ? F[e.a].facing : 1;
            bool hers = e.a >= 0 && e.a < F.Count && F[e.a].def.hero == Hero.H02;
            if (e.type == EvType.MarksBurst && e.b >= 0)
            {
                for (int i = 0; i < (int)e.strength; ++i) H02Fx("pop", MarkAt(F[e.b], i, m.frame, out _), 0.42f, 0.0f, i % 2 == 0 ? 1 : -1);
                Audio.Play(Sfx.HitElectric, 0.35f + 0.08f * e.strength, 1.3f);
            }
            if (!hers) return;
            switch (e.type)
            {
                case EvType.Projectile: h02Shot[e.a & 3] = F[e.a].move; break;
                case EvType.Counter: H02Fx("catch", F[e.a].pos + H02At(70, 96, side), 0.92f, 0.0f, side); break;
                case EvType.TrapLit: H02Fx("seal", e.pos + H02At(0, 4, 1), 1.0f, 0.0f, side); Audio.Play(Sfx.Counter, 0.5f, 1.3f); break;
                case EvType.Capture:  // the storm of papers round the foe, or the cuts of the glaive through it, on her move's clock
                    if (F[e.a].move != FinalSmash || F[e.a].weapon < 0 || e.b < 0) break;
                    bool papers = F[e.a].weapon == 1;
                    foreach (string part in papers ? new[] { "storm", "storm_front" } : new[] { "cuts" })
                    {
                        var s = H02Fx(part, F[e.b].pos, 1.0f, 0.0f, papers ? 1 : side, part == "storm");
                        s.owner = e.a; s.move = FinalSmash; s.from = papers ? 32 : 34;
                    }
                    break;
            }
        }

        // The spirit marks turn round whoever carries them, the far half behind the body.
        static Vec2 MarkAt(Fighter f, int i, int frame, out bool far)
        {
            float a = 0.09f * frame + i * 2.0f * kPi / Match.kMarksMax, s = MathF.Sin(a);
            far = s > 0.0f;
            return f.pos + H02At(62.0f * MathF.Cos(a), 84.0f + 14.0f * s, 1);
        }

        // The stage goes dark under her ultimate, so the papers, the spirits and the cuts stand out; the fighters stay lit.
        void H02Dusk()
        {
            float k = 0.0f;
            foreach (var f in match.fighters)
                if (f.def.hero == Hero.H02 && f.move == FinalSmash && f.CurrentMove() is MoveDef mv)
                    k = Maxf(k, Minf(1.0f, (f.moveFrame - 24) / 8.0f) * Minf(1.0f, (mv.duration - f.moveFrame) / 12.0f));
            if (k > 0.0f) Rl.DrawRectangle(-5000, -5000, 10000, 10000, Rl.WithAlpha(Rl.BLACK, 0.5f * k));
        }

        void H02Marks(bool back)
        {
            if (match == null) return;
            foreach (var f in match.fighters)
                for (int i = 0; f.Active() && i < f.marks; ++i)
                {
                    Vec2 at = MarkAt(f, i, match.frame, out bool far);
                    if (far == back) FxArt.Draw("pfx_h02_mark", (match.frame + 9 * i) / 60.0f, V(at), 0.72f * kH02Px, 0.0f, false, Minf(1.0f, f.markTimer / 40.0f));
                }
            if (!back) return;
            foreach (var p in match.projectiles)  // the seal on the floor, until somebody steps on it (then "seal" plays)
                if (p.fuse > 0 && !p.lit && p.alive)
                    FxArt.Draw(p.fx, p.age / 60.0f, V(p.pos + H02At(0, 6, 1)), Minf(1.0f, 0.3f + 0.09f * p.age) * kH02Px, 0.0f, false, Minf(1.0f, p.life / 20.0f));
        }
    }
}
