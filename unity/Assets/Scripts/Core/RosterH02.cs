using System;
using System.Collections.Generic;
using static ClashHorizon.Core.Kit;
using static ClashHorizon.Core.RosterNormals;
using static ClashHorizon.Core.MoveId;
using static ClashHorizon.Core.Moves;

namespace ClashHorizon.Core
{
    // Fuyuri, the priestess of the talismans. Her frames follow her clips (the `ticks` of their sheet lines); her hits are
    // placed on her drawings, measured from her feet at 150 px a height. Her effects: Game/FxH02.cs.
    public static partial class Roster
    {
        const float kPx = 100.0f / 150.0f;  // a pixel of her drawings in the builders' units (a height of 100)
        const float kHeldOnly = 9000.0f;    // a blow out of everybody's reach: it lands on the foes her ultimate holds, wherever they are
        static Vec2 OnDrawing(float x, float up) => new Vec2(x * kPx, (75.0f - up) * kPx);

        static HitboxDef Box(int start, int end, float x, float up, float radius, float dmg, float angle, float bkb, float kbg,
                             HitFx fx, int marks = 0, int group = 0)
        {
            Vec2 o = OnDrawing(x, up);
            HitboxDef h = Hb(start, end, o.x, o.y, radius, dmg, angle, bkb, kbg, Limb.ArmFront, group, fx);
            h.marks = marks;
            return h;
        }

        static CharacterDef MakeH02()
        {
            Builder k = Start(2, "Talismans", BuildSize.Light, HitFx.Nature,
                              Colours(C(240, 234, 236), C(176, 30, 44), C(104, 214, 132), C(42, 32, 44), C(206, 40, 52)),
                              Colours(C(240, 234, 236), C(40, 96, 84), C(228, 190, 96), C(42, 32, 44), C(206, 40, 52)));
            CharacterDef c = k.c;
            c.id = "h02"; c.name = "Fuyuri"; c.hero = Hero.H02; c.walkStride = 1.6f; c.runStride = 2.4f;
            HitFx e = k.e;
            k.P = 0.88f; c.weight += 4;  // balance (SimTests.TestBalance)

            // Bare hands: aikido. Plain blows (the green spirits are for her skills), struck where her palm or her foot is.
            MoveDef[] m = c.moves;
            foreach (MoveDef x in m) Edit(x.hitboxes, h => { h.fx = HitFx.Normal; return h; });
            var palms = new (int move, int box, int start, int end, float x, float up)[]
            {
                (Jab, 0, 3, 5, 70, 94), (Jab2, 0, 4, 6, 66, 82), (Jab3, 0, 6, 9, 72, 92),
                (FTilt, 0, 6, 9, 78, 94), (UTilt, 0, 4, 7, 62, 88), (UTilt, 1, 7, 11, 46, 138), (DTilt, 0, 5, 8, 74, 20),
                (DashAttack, 0, 5, 9, 88, 98), (DashAttack, 1, 9, 16, 88, 98),
                (FSmash, 0, 14, 17, 100, 72), (USmash, 0, 11, 15, 40, 154), (DSmash, 0, 8, 11, 86, 50), (DSmash, 1, 13, 16, -86, 50),
                (NAir, 0, 6, 10, 0, 80), (NAir, 1, 10, 24, 0, 80), (FAir, 0, 10, 14, 88, 78), (BAir, 0, 7, 11, -82, 58),
                (UAir, 0, 6, 11, 24, 164), (DAir, 0, 12, 16, 46, 8), (DAir, 1, 16, 22, 46, 8),
                (LedgeAttack, 0, 11, 15, 64, 16), (GetupAttack, 0, 12, 15, 86, 50), (GetupAttack, 1, 16, 19, -86, 50)
            };
            foreach (var p in palms)
            {
                HitboxDef h = m[p.move].hitboxes[p.box];
                h.start = p.start; h.end = p.end; h.offset = OnDrawing(p.x, p.up) * k.S;
                if (p.move == DAir) h.angle = 300;
                m[p.move].hitboxes[p.box] = h;
            }
            for (int i = 1; i >= 0; --i)  // the neutral air: her two open palms, on top of her body
            {
                HitboxDef h = m[NAir].hitboxes[i];
                h.offset = OnDrawing(74, 88) * k.S; h.radius *= 0.65f;
                m[NAir].hitboxes.Insert(i, h);
            }
            m[Jab].comboAt = 11; m[Jab2].comboAt = 12; m[Jab2].duration = 19; m[Jab3].duration = 31;
            m[Pummel].duration = 19; m[Pummel].throwFrame = 3;

            MoveDef palm = Shot("Paume des esprits", e, ProjVisual.Orb, k.Pfx("palm"), 8.3f, 16, 7, 42);
            palm.duration = 41; palm.projectile.spawnOffset = OnDrawing(84, 96); palm.projectile.hit.marks = 1;
            MoveDef slide = Mv("Paume glissante", 38, new List<HitboxDef> { Imp(Box(13, 17, 82, 98, 24, 9, 40, 50, 80, e, -1)) });
            slide.vel = new List<VelEvent>
            {
                Ve(4, VelMode.SetX, 15, 0), Ve(4, VelMode.SetY, 0, -1, 0, true), Ve(8, VelMode.SetX, 9, 0), Ve(11, VelMode.SetX, 4, 0),
                Ve(14, VelMode.SetX, 0.5f, 0)
            };
            slide.gravityMul = 0.3f; slide.frictionMul = 0.1f; slide.pose = PoseHint.Rush;
            MoveDef spiral = Mv("Spirale ascendante", 39, new List<HitboxDef>
            {
                Imp(Box(7, 11, 76, 100, 24, 9, 86, 62, 62, e, -1)), Box(7, 20, 0, 90, 36, 7, 86, 58, 60, e, -1)
            });
            spiral.vel = new List<VelEvent> { Ve(5, VelMode.Set, 1.5f, -15.5f, 3.5f) };
            spiral.gravityMul = 0.5f; spiral.helplessAfter = true; spiral.pose = PoseHint.Spin;
            MoveDef aiki = Mv("Contre aïki", 58, new List<HitboxDef> { Imp(Box(31, 35, 112, 94, 40, 12, 38, 62, 95, e, -1)) });
            aiki.counterStart = 5; aiki.counterEnd = 26; aiki.gravityMul = 0.3f; aiki.pose = PoseHint.HandSign;
            aiki.vel = new List<VelEvent> { Ve(28, VelMode.SetX, 4, 0) };
            Skills(k, -1, palm, slide, spiral, aiki);

            // The ultimate: a giant spirit of herself does what she does. It catches whoever stands before her, drags them round,
            // lifts them, slams them on the floor and drives its palm through them. The foe goes from hand to hand (holdPath).
            var giant = new List<HitboxDef> { Cap(Hb(40, 45, 75, -45, 112, 5, 0, 0, 0, Limb.None, 0, e)) };
            foreach (var (at, dmg) in new[] { (55, 3.0f), (62, 3.0f), (75, 3.0f), (85, 10.0f) })
                giant.Add(Hb(at, at + 3, 0, kHeldOnly, 1, dmg, 0, 0, 0, Limb.None, giant.Count, e));
            giant.Add(Lau(Hb(118, 124, 0, kHeldOnly, 1, 22, 30, 94, 108, Limb.None, giant.Count, e)));
            MoveDef guardian = Cine("GARDIENNE DE JADE", 165, giant, PoseHint.HandSign, UltFx.Cinematic);
            guardian.vel = new List<VelEvent> { Ve(1, VelMode.Set, 0, 0) };
            guardian.holdPath = new[]
            {
                (0, OnDrawing(140, 215)), (52, OnDrawing(72, 205)), (58, OnDrawing(-200, 180)), (64, OnDrawing(-95, 95)),
                (70, OnDrawing(-35, 390)), (81, OnDrawing(150, 75)), (90, OnDrawing(160, 95)), (93, OnDrawing(168, 115)),
                (97, OnDrawing(176, 133)), (102, OnDrawing(184, 148)), (108, OnDrawing(192, 160))
            };
            for (int i = 0; i < guardian.holdPath.Length; ++i) guardian.holdPath[i].at *= k.S;
            UltimateOf(k, -1, guardian);

            MakeGlaive(k);
            MakeTalismans(k);
            return c;
        }

        // Weapon A, long sweeps and thrusts: every cut leaves a mark, the third M1 and the slam set them off.
        static void MakeGlaive(Builder k)
        {
            const HitFx sl = HitFx.Slash;
            WeaponDef w = Arm(k, 0, "Glaive", "Lame courbe sur une hampe, anneaux d'or", WeaponVisual.Held, KitShape.Lance, 94, 1.0f,
                              new[] { "Estoc", "Balayage", "Moulinet" });
            w.fx = sl; w.tilts = true;
            MoveDef Cut(string name, int duration, float dmg, float angle, float bkb, float kbg)
            {
                MoveDef m = Mv(name, duration, new List<HitboxDef>
                {
                    Sw(0, 0, 0, 0, 0.6f, 1.0f, 18, dmg, angle, bkb, kbg), Sw(0, 0, 0, 0, 0.2f, 0.6f, 20, dmg * 0.8f, angle, bkb, kbg)
                }, 8);
                Sc(m, k.S, k.P * 0.88f);
                return m;
            }
            w.moves.Add((FTilt, Cut("Grand balayage", 32, 10.5f, 361, 24, 85)));
            w.moves.Add((UTilt, Cut("Lune levante", 30, 7.5f, 92, 34, 100)));
            w.moves.Add((DTilt, Cut("Fauche basse", 22, 8, 40, 22, 60)));
            w.moves.Add((FAir, Cut("Grande taille plongeante", 38, 11, 361, 30, 92)));

            // The blade's path, seen from her shoulder: the angles it cuts between and the farthest its tip goes (in pixels).
            var cuts = new (int move, int box, int duration, int start, int end, float a0, float a1, float tip, int marks)[]
            {
                (Jab, 0, 24, 5, 8, -2, -4, 165, 1), (Jab2, 0, 26, 6, 9, 40, -20, 185, 1), (Jab3, 0, 34, 8, 13, -36, 30, 144, -1),
                (NAir, 0, 38, 4, 8, 27, -56, 122, 1), (NAir, 2, 38, 12, 17, 104, -18, 118, 0), (FTilt, 0, 32, 6, 10, -70, 4, 146, 1),
                (UTilt, 0, 30, 7, 12, -11, 68, 133, 1), (DTilt, 0, 22, 5, 9, -70, -22, 151, 1), (FAir, 0, 38, 10, 15, 42, -35, 160, 1)
            };
            foreach (var x in cuts)
                foreach (var (id, m) in w.moves)
                {
                    if (id != x.move) continue;
                    m.duration = x.duration;
                    float r = (x.tip / 150.0f - kGripDist) * k.c.height / w.blade;  // the tip, as a share of the blade
                    for (int i = x.box; i < x.box + 2; ++i)
                    {
                        HitboxDef h = m.hitboxes[i];
                        h.start = x.start; h.end = x.end; h.a0 = x.a0; h.a1 = x.a1; h.marks = x.marks; h.fx = sl;
                        h.reach0 = i == x.box ? 0.5f * r : 0.0f; h.reach1 = i == x.box ? r : 0.5f * r;
                        m.hitboxes[i] = h;
                    }
                    if (id == Jab) m.comboAt = 15;
                    if (id == Jab2) m.comboAt = 16;
                }

            var turns = new List<HitboxDef>();
            for (int i = 0; i < 4; ++i)
            {
                bool last = i == 3;
                foreach (float x in new[] { 104.0f, 52.0f })
                    turns.Add(Box(4 + i * 8, 8 + i * 8, x, 86, 26, last ? 5.0f : 2.0f, last ? 40 : 10, last ? 50 : 16, last ? 75 : 4, sl, last ? 0 : 1, i));
            }
            MoveDef wheel = Mv("Roue du glaive", 45, turns);
            wheel.vel = new List<VelEvent> { Ve(1, VelMode.SetX, 1, 0), Ve(32, VelMode.SetX, 0, 0) };
            wheel.frictionMul = 0; wheel.gravityMul = 0.4f; wheel.pose = PoseHint.Spin;
            MoveDef lunge = Mv("Longue estocade", 39, new List<HitboxDef>
            {
                Imp(Box(13, 17, 126, 60, 22, 11, 30, 52, 82, sl, 2)), Imp(Box(13, 17, 74, 68, 22, 9, 30, 48, 78, sl, 2))
            });
            lunge.vel = new List<VelEvent> { Ve(10, VelMode.SetX, 15, 0), Ve(10, VelMode.SetY, 0, -1, 0, true), Ve(14, VelMode.SetX, 1, 0) };
            lunge.gravityMul = 0.3f; lunge.frictionMul = 0.1f; lunge.pose = PoseHint.Thrust;
            MoveDef leap = Mv("Envol tournoyant", 37, new List<HitboxDef>
            {
                Imp(Box(8, 12, 88, 118, 28, 8, 88, 62, 62, sl, 1)), Box(8, 24, 0, 90, 44, 6, 86, 56, 60, sl, 1)
            });
            leap.vel = new List<VelEvent> { Ve(6, VelMode.Set, 1.5f, -15.5f, 3.5f) };
            leap.gravityMul = 0.5f; leap.helplessAfter = true; leap.pose = PoseHint.Spin;
            MoveDef slam = Mv("Frappe du sceau", 46, new List<HitboxDef>
            {
                Imp(Box(16, 20, 112, 62, 26, 13, 82, 60, 78, sl, -1)), Imp(Box(16, 20, 104, 16, 30, 11, 82, 58, 76, sl, -1))
            });
            slam.gravityMul = 0.6f; slam.pose = PoseHint.Overhead;
            Skills(k, 0, wheel, lunge, leap, slam);

            // The ultimate: she rushes through her foe four times, from both sides, then drops on it from the sky.
            var rushes = new List<HitboxDef>
            {
                Cap(Hb(34, 41, 60, -5, 62, 5, 0, 0, 0, Limb.None, 0, sl)), Cap(Hb(34, 41, 145, -5, 62, 5, 0, 0, 0, Limb.None, 0, sl))
            };
            foreach (int at in new[] { 44, 56, 70, 82 }) rushes.Add(Hb(at, at + 3, 0, kHeldOnly, 1, 3.5f, 0, 0, 0, Limb.None, rushes.Count, sl));
            HitboxDef drop = Lau(Hb(113, 119, 0, kHeldOnly, 1, 27, 50, 94, 108, Limb.None, rushes.Count, sl));
            drop.marks = -1;
            rushes.Add(drop);
            MoveDef moons = Cine("QUATRE LUNES ROUGES", 162, rushes, PoseHint.Rush, UltFx.Cinematic);
            moons.holdInPlace = true; moons.holdAt = new Vec2(0, -10); moons.frictionMul = 0;
            const float beyond = 100;
            moons.vel = new List<VelEvent> { Ve(1, VelMode.Set, 0, 0), Ve(36, VelMode.Set, 26, 0) };
            foreach (int at in new[] { 37, 54, 68, 80 }) { moons.vel.Add(Ve(at, VelMode.Past, beyond, 5)); moons.vel.Add(Ve(at + 5, VelMode.Set, 0, 0)); }
            moons.vel.AddRange(new[]
            {
                Ve(88, VelMode.Past, -beyond, 4), Ve(92, VelMode.Set, 2, -13), Ve(97, VelMode.Set, 1, -6), Ve(101, VelMode.Set, 0, -1), Ve(107, VelMode.Set, 0, 0),
                Ve(108, VelMode.Set, 2, 20.4f), Ve(108, VelMode.Past, -74, 5), Ve(113, VelMode.Set, 0, 0)
            });
            UltimateOf(k, 0, moons);
        }

        // Weapon B, short palm blows and thrown charms: the blows leave marks, the charm two, the other skills set them off.
        static void MakeTalismans(Builder k)
        {
            HitFx e = k.e;
            WeaponDef w = Arm(k, 1, "Talismans", "Liasse de papiers scellés, ruban vert", WeaponVisual.Held, KitShape.Magic, 0, 1.0f,
                              new[] { "Talisman frappé", "Talisman glissé", "Double talisman" });
            var palms = new (int move, int box, float x, float up)[]
            {
                (Jab, 0, 96, 98), (Jab2, 0, 92, 84), (Jab3, 0, 100, 95), (NAir, 0, 78, 92), (NAir, 1, -66, 68)
            };
            foreach (var p in palms)
                foreach (var (id, m) in w.moves)
                {
                    if (id != p.move) continue;
                    HitboxDef h = m.hitboxes[p.box];
                    h.offset = OnDrawing(p.x, p.up) * k.S; h.marks = 1;
                    m.hitboxes[p.box] = h;
                    if (id == Jab) m.comboAt = 11;
                    if (id == Jab2) m.comboAt = 13;
                }

            MoveDef charm = Shot("Talisman d'esprit", e, ProjVisual.Star, k.Pfx("charm"), 7.7f, 15, 9, 48);
            charm.duration = 41; charm.projectile.spawnOffset = OnDrawing(76, 96); charm.projectile.hit.marks = 2;
            MoveDef three = Mv("Trois talismans", 38, new List<HitboxDef>());
            for (int i = 0; i < 3; ++i)
            {
                ProjectileDef p = Proj(OnDrawing(66, 84), new Vec2(8, -1.7f + 1.75f * i), 0, 36, 12, 4.2f, 34, 55, e, ProjVisual.Star);
                p.fx = k.Pfx("charm"); p.hit.marks = -1;
                if (i == 0) { three.projectileFrame = 11; three.projectile = p; continue; }  // Sc scales only this one
                p.spawnOffset = p.spawnOffset * k.S; p.hit.damage *= k.P;
                three.shots.Add(new ProjShot { frame = 11 + 2 * i, def = p });
            }
            three.pose = PoseHint.Throw;
            MoveDef cloud = Mv("Envolée de papier", 56, new List<HitboxDef> { Box(50, 55, 0, 20, 44, 8, 75, 55, 65, e, -1) });
            cloud.vel = new List<VelEvent> { Ve(6, VelMode.Set, 0, -10, 2) };
            cloud.gravityMul = 0.25f; cloud.helplessAfter = true; cloud.pose = PoseHint.Raise;
            MoveDef trap = Mv("Sceau au sol", 42, new List<HitboxDef>());
            trap.projectileFrame = 12;
            trap.projectile = Proj(OnDrawing(128, 0), new Vec2(0, 0), 0, 300, 26, 0, 0, 0, e, ProjVisual.Star);
            trap.projectile.fx = k.Pfx("trap"); trap.projectile.ignoreGround = true; trap.projectile.piercing = true;
            trap.projectile.armDelay = 12; trap.projectile.fuse = 10;
            trap.projectile.pull = 9; trap.projectile.pullRadius = 90;
            trap.projectile.explodeRadius = 74;
            trap.projectile.explode = Imp(Hb(0, 0, 0, 0, 74, 12, 86, 66, 78, Limb.None, 0, e));
            trap.projectile.explode.marks = -1;
            trap.pose = PoseHint.Stomp;
            Skills(k, 1, charm, three, cloud, trap);

            // The ultimate: the talismans hold every foe around where it stands, go off one after
            // the other, then all together. A foe who shields the catch is out of it.
            var seal = new List<HitboxDef> { Cap(Hb(34, 38, 0, -10, 340, 5, 0, 0, 0, Limb.None, 0, e)) };
            for (int i = 0; i < 8; ++i) seal.Add(Hb(98 + i * 4, 101 + i * 4, 0, 0, 1, 2.4f, 0, 0, 0, Limb.None, 1 + i, e));
            HitboxDef burst = Lau(Hb(146, 152, 0, 0, 1, 22, 75, 94, 108, Limb.None, 9, e));
            burst.marks = -1;
            seal.Add(burst);
            MoveDef hundred = Cine("SCEAU DES CENT ESPRITS", 165, seal, PoseHint.HandSign, UltFx.Cinematic);
            hundred.holdInPlace = true; hundred.holdAt = new Vec2(0, -16);
            UltimateOf(k, 1, hundred);
        }
    }
}
