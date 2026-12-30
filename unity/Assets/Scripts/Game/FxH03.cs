using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using static ClashHorizon.Core.MathUtil;
using static ClashHorizon.Core.MoveId;

namespace ClashHorizon.Game
{
    // Shiden's lightning (Blender: tools/blender/h03_vfx.py), where and when the approved previews show it. Places are pixels
    // from his feet, 150 to his height, as Fuyuri's (FxH02.cs, which plays the cues of both).
    public sealed partial class Fx
    {
        static Cue Swing(int slot, int move, int from, string name) => new Cue { slot = slot, move = move, from = from, name = name };

        static readonly Cue[] kH03Cues =
        {
            Swing(-1, Jab, 3, "trail1"), Swing(-1, Jab2, 3, "trail2"), Swing(-1, Jab3, 3, "trail3"),
            Swing(-1, FTilt, 4, "t_ftilt"), Swing(-1, UTilt, 5, "t_utilt"), Swing(-1, DTilt, 4, "t_dtilt"), Swing(-1, DashAttack, 4, "t_dashattack"),
            Swing(-1, FSmash, 15, "t_fsmash"), Swing(-1, USmash, 12, "t_usmash"), Swing(-1, DSmash, 9, "t_dsmash"),
            Swing(-1, NAir, 7, "t_nair"), Swing(-1, FAir, 11, "t_fair"), Swing(-1, BAir, 8, "t_bair"), Swing(-1, UAir, 7, "t_uair"), Swing(-1, DAir, 13, "t_dair"),
            Swing(-1, SSpecial, 14, "t_skillb"), Swing(-1, DSpecial, 14, "t_skillc"), Swing(-1, USpecial, 12, "t_skilld"),
            Swing(0, FTilt, 4, "t_w0_ftilt"), Swing(0, UTilt, 5, "t_w0_utilt"), Swing(0, DTilt, 4, "t_w0_dtilt"), Swing(0, DashAttack, 4, "t_w0_dashattack"),
            Swing(0, FSmash, 15, "t_w0_fsmash"), Swing(0, USmash, 12, "t_w0_usmash"), Swing(0, DSmash, 9, "t_w0_dsmash"), Swing(0, NAir, 7, "t_w0_nair"),
            Swing(0, FAir, 11, "t_w0_fair"), Swing(0, BAir, 8, "t_w0_bair"), Swing(0, UAir, 7, "t_w0_uair"), Swing(0, DAir, 13, "t_w0_dair"),
            Swing(0, SSpecial, 14, "t_w0_skillb"), Swing(0, DSpecial, 14, "t_w0_skillc"), Swing(0, USpecial, 12, "t_w0_skilld"),
            Swing(1, SSpecial, 9, "t_w1_side"),
            Swing(0, Jab, 4, "trail_g1"), Swing(0, Jab2, 3, "trail_g2"), Swing(0, Jab3, 4, "trail_g3"),
            new Cue { slot = -1, move = DSmash, from = 9, name = "quake", x = 14, stays = true },
            new Cue { slot = 0, move = DSmash, from = 9, name = "quake", x = 14, stays = true },
            new Cue { slot = -1, move = NSpecial, from = 10, name = "stake_in", x = 74, stays = true },
            new Cue { slot = 0, move = NSpecial, from = 10, name = "stake_in", x = 74, stays = true },
            new Cue { slot = -1, move = DSpecial, from = 14, name = "geyser", x = 84, stays = true },
            new Cue { slot = 0, move = DSpecial, from = 14, name = "geyser", x = 84, stays = true },
            new Cue { slot = 1, move = DSpecial, from = 10, name = "quake", x = 58, stays = true },
            new Cue { slot = -1, move = USpecial, from = 8, name = "quake", x = 24, stays = true },
            new Cue { slot = 0, move = USpecial, from = 8, name = "quake", x = 24, stays = true },
            new Cue { slot = 1, move = USpecial, from = 6, name = "quake", x = 20, stays = true },
            new Cue { slot = 1, move = Jab3, from = 9, name = "muzzle", x = 66, up = 101, size = 0.8f },
            new Cue { slot = 1, move = NSpecial, from = 17, name = "muzzle", x = 60, up = 104, stays = true },
            new Cue { slot = 1, move = SSpecial, from = 10, name = "muzzle", x = 70, up = 86, size = 0.8f },
            new Cue { slot = -1, move = FinalSmash, from = 15, name = "wrap" },
            new Cue { slot = -1, move = FinalSmash, from = 118, name = "beam", x = 88, up = 96, stays = true },
            new Cue { slot = -1, move = FinalSmash, from = 118, name = "muzzle", x = 92, up = 96, stays = true },
            // the gauntlets' ultimate: the climb starts on the floor, the fists lead the dive, the floor erupts
            Swing(0, FinalSmash, 34, "t_w0_dashattack"),
            new Cue { slot = 0, move = FinalSmash, from = 43, name = "tower", x = 20, stays = true },
            new Cue { slot = 0, move = FinalSmash, from = 71, until = 79, name = "meteor" },
            new Cue { slot = 0, move = FinalSmash, from = 78, name = "cataclysm", x = 40, stays = true },
            // the cannon's: what it fires is drawn by H03Lasting until it leaves
            new Cue { slot = 1, move = FinalSmash, from = 61, name = "muzzle", x = 96, up = 84, stays = true },
            new Cue { slot = 1, move = FinalSmash, from = 62, name = "quake", x = -10, stays = true, size = 0.8f },
        };

        // A blow's star. Upward ones stand on the floor (g3, hit3) or not (the same with an "a").
        static readonly Dictionary<int, string> kH03Stars = new Dictionary<int, string>
        {
            [Jab] = "hit1", [Jab2] = "hit2", [Jab3] = "hit3a", [FTilt] = "hit2", [UTilt] = "hit1", [DTilt] = "hit1", [DashAttack] = "hit2",
            [FSmash] = "g2", [USmash] = "g3a", [DSmash] = "g1", [NAir] = "hit1", [FAir] = "hit2", [BAir] = "hit2", [UAir] = "hit3a", [DAir] = "g1",
            [SSpecial] = "hit2", [DSpecial] = "hit3a", [USpecial] = "hit1", [FThrow] = "hit2", [BThrow] = "hit2", [UThrow] = "hit3a", [DThrow] = "hit2"
        };
        // The fist gathers the lightning while a smash charges.
        static readonly Dictionary<int, (int from, int until, float x, float up)> kH03Charge = new Dictionary<int, (int, int, float, float)>
            { [FSmash] = (6, 15, -62, 88), [USmash] = (5, 12, 14, 62), [DSmash] = (5, 9, 0, 146) };

        // His blows: the lightning star of each fist, two lit pictures of the storm of punches spread over the foe.
        bool H03Hit(List<Fighter> F, GameEvent e, Vec2 pos, bool crit)
        {
            int by = e.a >= 0 ? e.a : e.b >= 0 ? F[e.b].lastHitBy : -1;
            if (by < 0 || by >= F.Count || F[by].def.hero != Hero.H03 || FxArt.InfoOf("pfx_h03_hit1") == null) return false;
            var f = F[by];
            int mv = e.a >= 0 && f.CurrentMove() != null ? f.move : -1, side = mv is BAir or BThrow ? -f.facing : f.facing;
            string name = mv < 0 ? "hit1" : kH03Stars.TryGetValue(mv, out var s) ? s : "hit1";
            float size = 1.0f;
            if (mv == FinalSmash && f.weapon == 0)
            {
                name = f.moveFrame >= 78 ? "g3a" : f.moveFrame >= 46 ? "hit1" : "g3a";
                if (e.b >= 0) pos = F[e.b].pos + H02At(0, 80, side);
                crit = false;
            }
            else if (mv == FinalSmash && f.weapon < 0)
            {
                int n = (f.moveFrame - 49) / 4;
                bool last = f.moveFrame >= 118;
                name = last ? "g3a" : "hit1";
                if (e.b >= 0) pos = F[e.b].pos + H02At(last ? 0 : n % 2 == 0 ? 14 : -14, last ? 90 : n % 3 == 0 ? 60 : n % 3 == 1 ? 112 : 86, side);
                crit = false;
            }
            else if (crit) name = "crit";
            else if (mv >= 0 && f.weapon == 0 && mv <= Jab3) name = mv == Jab ? "g1" : mv == Jab2 ? "g2" : "g3a";
            else if (mv == Pummel) size = 0.8f;
            HeroFx("h03", name, pos, size, 0.0f, side);
            return true;
        }

        void H03Event(Match m, GameEvent e)
        {
            var F = m.fighters;
            if (e.a < 0 || e.a >= F.Count || F[e.a].def.hero != Hero.H03) return;
            int side = F[e.a].facing;
            switch (e.type)
            {
                case EvType.StakeBolt:
                    if (e.b >= 0) HeroFx("h03", "bolt", F[e.b].pos, 1.0f, 0.0f, side);
                    Audio.Play(Sfx.HitElectric, 0.6f, 1.2f);
                    break;
                case EvType.Overload:
                    HeroFx("h03", "over", e.pos, 1.0f, 0.0f, side);
                    shake = Maxf(shake, 9.0f);
                    Audio.Play(Sfx.HitElectric, 0.9f, 0.8f);
                    break;
                case EvType.Explosion:  // the cannon's shot on the stake, or the end of its ultimate
                    if (e.strength < 140.0f) { HeroFx("h03", "boom", e.pos); break; }
                    HeroFx("h03", "nova", e.pos);
                    shake = Maxf(shake, 22.0f);
                    Audio.Play(Sfx.HitElectric, 1.0f, 0.6f);
                    break;
            }
        }

        // What lasts: his stake (behind everybody), the sparks of a full gauge, the lightning a charge gathers.
        void H03Lasting(bool back)
        {
            if (match == null) return;
            float T(string name) => FxArt.InfoOf("pfx_h03_" + name)?.Duration() ?? 0.0f;
            foreach (var p in match.projectiles)
            {
                if (!back || !p.stake || !p.alive || p.age / 60.0f < T("stake_in") * 0.7f) continue;
                float left = p.life / 60.0f, gone = T("stake_out");
                if (left < gone) FxArt.Draw("pfx_h03_stake_out", gone - left, V(p.pos), kH02Px, 0.0f, false);
                else FxArt.Draw("pfx_h03_stake", p.age / 60.0f, V(p.pos), kH02Px, 0.0f, false);
            }
            foreach (var f in match.fighters)
            {
                if (back || f.def.hero != Hero.H03 || !f.Active()) continue;
                float t = match.frame / 60.0f;
                if (f.surge >= Match.kSurgeMax) FxArt.Draw("pfx_h03_aura", t, V(f.pos), kH02Px, 0.0f, f.facing < 0);
                if (f.CurrentMove() == null) continue;
                (int from, int until, float x, float up) c = kH03Charge.TryGetValue(f.move, out var k) ? k : default;
                if (f.weapon == 1 && f.move == NSpecial) c = (4, 17, 60, 104);   // at the muzzle
                if (f.weapon == 0 && f.move == FinalSmash) c = (12, 34, -48, 50);
                if (f.weapon == 1 && f.move == FinalSmash && f.moveFrame >= 33 && f.moveFrame < 62)
                {   // the storm grows on the raised barrel (33 to 58), then comes down in front of it, where the shot starts
                    float grow = Minf(1.0f, (f.moveFrame - 32) / 26.0f), down = Clampf((f.moveFrame - 57) / 5.0f, 0.0f, 1.0f);
                    float s = 0.12f + 0.88f * MathF.Sqrt(grow);
                    Vec2 up = H02At(9, 168 + 88 * s, f.facing), front = H02At(180, 94, f.facing), corner = H02At(130, 230, f.facing);
                    Vec2 at = up * ((1 - down) * (1 - down)) + corner * (2 * down * (1 - down)) + front * (down * down);
                    FxArt.Draw("pfx_h03_sun", t, V(f.pos + at), kH02Px * s, 0.0f, f.facing < 0);
                    if (down <= 0.0f) c = (33, 58, 9, 168 + 88 * s);
                }
                if (c.until > 0 && f.moveFrame >= c.from && f.moveFrame < c.until)
                    FxArt.Draw("pfx_h03_charge", t, V(f.pos + H02At(c.x, c.up, f.facing)), kH02Px * (1.0f + 0.3f * Minf(1.0f, f.charge / 50.0f)), 0.0f, f.facing < 0);
            }
        }
    }
}
