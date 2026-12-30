using System;
using System.Collections.Generic;
using static ClashHorizon.Core.Kit;
using static ClashHorizon.Core.RosterNormals;
using static ClashHorizon.Core.MoveId;

namespace ClashHorizon.Core
{
    // Shiden, the lightning fist: English boxing, two gauntlets, an arm cannon. His frames follow his clips
    // (scripts/import_h03.py), his hits are placed on his fists as they are drawn. His effects: Game/FxH03.cs. His blows fill
    // the Overload gauge, faster by his lightning stake (Match.Surge).
    public static partial class Roster
    {
        static CharacterDef MakeH03()
        {
            Builder k = Start(3, "Foudre", BuildSize.Medium, HitFx.Lightning,
                              Colours(C(240, 238, 246), C(106, 40, 190), C(150, 70, 240), C(222, 214, 236), C(168, 70, 230)),
                              Colours(C(40, 36, 52), C(222, 170, 60), C(255, 210, 110), C(222, 214, 236), C(168, 70, 230)));
            CharacterDef c = k.c;
            k.P = 0.83f;  // balance (SimTests.TestBalance)
            c.id = "h03"; c.name = "Shiden"; c.hero = Hero.H03; c.surges = true; c.walkStride = 1.5f; c.runStride = 2.4f;
            HitFx e = k.e;

            // Bare hands: boxing. Where the fist is on the drawing that hits (pixels from his feet, 150 a height).
            MoveDef[] m = c.moves;
            m[NAir].hitboxes.Insert(1, m[NAir].hitboxes[0]); m[NAir].hitboxes.Insert(3, m[NAir].hitboxes[2]);  // both fists, front and back
            var fists = new (int move, int box, int start, int end, float x, float up)[]
            {
                (Jab, 0, 4, 6, 80, 98), (Jab2, 0, 5, 7, 76, 90), (Jab3, 0, 7, 10, 62, 124),
                (FTilt, 0, 7, 10, 84, 73), (UTilt, 0, 5, 8, 60, 104), (UTilt, 1, 8, 13, 36, 146), (DTilt, 0, 6, 9, 76, 34),
                (DashAttack, 0, 7, 12, 90, 87), (DashAttack, 1, 12, 18, 90, 82),
                (FSmash, 0, 15, 18, 92, 84), (USmash, 0, 12, 16, 6, 146), (DSmash, 0, 9, 13, 48, 26), (DSmash, 1, 9, 13, -20, 32),
                (NAir, 0, 7, 11, 54, 100), (NAir, 1, 7, 11, -54, 100), (NAir, 2, 11, 21, 50, 97), (NAir, 3, 11, 21, -50, 95),
                (FAir, 0, 11, 15, 66, 82), (BAir, 0, 8, 12, -66, 96), (UAir, 0, 7, 12, 34, 150), (DAir, 0, 13, 17, 30, 46), (DAir, 1, 17, 23, 30, 46),
                (LedgeAttack, 0, 12, 16, 76, 34), (GetupAttack, 0, 13, 16, 48, 26), (GetupAttack, 1, 13, 16, -20, 32)
            };
            foreach (var p in fists)
            {
                HitboxDef h = m[p.move].hitboxes[p.box];
                h.start = p.start; h.end = p.end; h.offset = OnDrawing(p.x, p.up) * k.S;
                if (p.move == DAir) h.angle = 290;
                m[p.move].hitboxes[p.box] = h;
            }
            foreach (int id in new[] { DSmash, GetupAttack }) Edit(m[id].hitboxes, h => { h.radius *= 1.25f; h.group = 0; return h; });  // one blow on the floor
            m[Jab].comboAt = 11; m[Jab2].comboAt = 12; m[Jab2].duration = 19; m[Jab3].duration = 31;
            HitboxDef up = m[Jab3].hitboxes[0];  // the uppercut
            up.angle = 78; up.baseKB = 52; up.impact = true;
            m[Jab3].hitboxes[0] = up;
            m[Pummel].duration = 19; m[Pummel].throwFrame = 8;
            m[USpecial].helplessAfter = true;

            HandSkills(k, -1, 1.0f);
            Surtension(k);
            MakeGauntlets(k);
            MarteauFoudre(k);
            MakeCannon(k);
            SoleilDOrage(k);
            return c;
        }

        // The four skills of his fists, bare or in the gauntlets.
        static void HandSkills(Builder k, int slot, float power)
        {
            HitFx e = k.e;
            MoveDef stake = Mv("Pieu de foudre", 41, new List<HitboxDef>());
            stake.projectileFrame = 10;
            stake.projectile = Proj(OnDrawing(74, 0), new Vec2(0, 0), 0, 420, 34, 7 * power, 46, 45, e, ProjVisual.Bolt);
            stake.projectile.hit.angle = 80;
            stake.projectile.fx = k.Pfx("stake"); stake.projectile.stake = true;
            stake.projectile.piercing = true; stake.projectile.ignoreGround = true;
            stake.projectile.explodeRadius = 92;  // only the cannon's shot sets it off
            stake.projectile.explode = Imp(Hb(0, 0, 0, 0, 92, 13, 80, 62, 80, Limb.None, 0, e));
            stake.gravityMul = 0.6f; stake.pose = PoseHint.Stomp;
            MoveDef hook = Mv("Esquive-crochet", 38, new List<HitboxDef> { Imp(Box(14, 18, 84, 94, 26, 10 * power, 32, 52, 82, e)) });
            hook.vel = new List<VelEvent>
            {
                Ve(3, VelMode.SetX, 12, 0), Ve(3, VelMode.SetY, 0, -1, 0, true), Ve(10, VelMode.SetX, 9, 0), Ve(15, VelMode.SetX, 3, 0), Ve(19, VelMode.SetX, 0, 0)
            };
            hook.intangibleStart = 4; hook.intangibleEnd = 11; hook.refaceFrame = 13;  // he weaves under the blow, past the foe if it is close, and hits it from there
            hook.gravityMul = 0.3f; hook.frictionMul = 0.1f; hook.pose = PoseHint.Rush;
            MoveDef jump = Mv("Poing-tremplin", 40, new List<HitboxDef>
            {
                Imp(Box(8, 12, 20, 20, 42, 7 * power, 82, 54, 58, e)), Box(12, 18, 34, 146, 24, 6 * power, 84, 56, 60, e, 0, 1)
            });
            jump.vel = new List<VelEvent> { Ve(1, VelMode.Scale, 0.4f, 0.2f), Ve(12, VelMode.Set, 1.5f, -16.5f, 3.5f) };
            jump.gravityMul = 0.5f; jump.helplessAfter = true; jump.pose = PoseHint.Uppercut;
            MoveDef burst = Mv("Uppercut de terre", 42, new List<HitboxDef>
            {
                Imp(Box(14, 18, 66, 104, 28, 12 * power, 84, 62, 78, e)), Imp(Box(14, 20, 84, 30, 34, 10 * power, 84, 60, 74, e))
            });
            burst.gravityMul = 0.6f; burst.pose = PoseHint.Uppercut;
            Skills(k, slot, stake, hook, jump, burst);
        }

        // The ultimate, the same with every weapon: he appears in front of the foe, a storm of punches, then the lightning
        // leaves his fist across the whole screen.
        // Bare hands: he appears on the foe, a storm of punches, then the lightning leaves his fist.
        static void Surtension(Builder k)
        {
            HitFx e = k.e;
            var v = new List<HitboxDef> { Cap(Hb(40, 46, 46, -6, 58, 6, 0, 0, 0, Limb.None, 0, e)) };
            Multi(v, 49, 13, 4, 50, -6, 52, 2.0f, Limb.None, e, 1, 0);
            v.Add(Lau(Hb(118, 126, 60, -14, 70, 22, 38, 94, 108, Limb.None, 14, e)));
            foreach (float x in new[] { 180.0f, 300.0f, 420.0f }) v.Add(Lau(Hb(118, 134, x, -14, 62, 20, 38, 90, 104, Limb.None, 14, e)));
            MoveDef u = Cine("SURTENSION", 158, v, PoseHint.Rush, UltFx.Cinematic);
            u.teleportFrame = 40; u.teleportToTarget = true; u.holdAt = new Vec2(62, -4);
            UltimateOf(k, -1, u);
        }

        // Gauntlets: a dash, a rocket uppercut that carries every foe it catches to the sky, then both fists drive them into
        // the floor, which erupts further and further on both sides. He comes down as far as he went up, wherever he started.
        static void MarteauFoudre(Builder k)
        {
            HitFx e = k.e;
            var v = new List<HitboxDef> { Cap(Hb(34, 44, 40, -8, 60, 8, 0, 0, 0, Limb.None, 0, e)) };
            Multi(v, 47, 4, 5, 40, -50, 60, 3.0f, Limb.None, e, 1, 0);
            v.Add(Lau(Hb(79, 86, 20, -10, 105, 24, 62, 94, 108, Limb.None, 9, e)));
            for (int i = 0; i < 3; ++i)
                foreach (int side in new[] { 1, -1 })
                    v.Add(Lau(Hb(83 + 4 * i, 90 + 4 * i, side * (150.0f + 110.0f * i), -20, 64, 20, 66, 90, 104, Limb.None, 9, e)));
            MoveDef u = Cine("MARTEAU-FOUDRE", 124, v, PoseHint.Uppercut, UltFx.Cinematic);
            u.vel = new List<VelEvent>
            {
                Ve(1, VelMode.Set, 0, 0), Ve(34, VelMode.Set, 22, 0), Ve(43, VelMode.Set, 3, -24), Ve(47, VelMode.Set, 2, -18), Ve(51, VelMode.Set, 1, -10),
                Ve(55, VelMode.Set, 0, -4), Ve(60, VelMode.Set, 0, 0), Ve(72, VelMode.Set, 3, 38), Ve(78, VelMode.Set, 0, 0)
            };
            u.holdAt = new Vec2(44, -62); u.holdFrom = 64; u.holdThen = new Vec2(48, -2); u.holdPull = 0.8f;
            UltimateOf(k, 0, u);
        }

        // Cannon: the barrel to the sky, a storm bigger than him grows on it, he swings it down and fires. It drags the foes
        // it meets along, then falls in on itself and blows up.
        static void SoleilDOrage(Builder k)
        {
            HitFx e = k.e;
            MoveDef u = Cine("SOLEIL D'ORAGE", 132, new List<HitboxDef>(), PoseHint.Cast, UltFx.Cinematic);
            u.projectileFrame = 62;
            u.projectile = Proj(OnDrawing(180, 94), new Vec2(6, 0), 0, 58, 60, 3, 30, 0, e, ProjVisual.Orb);
            u.projectile.fx = k.Pfx("sun"); u.projectile.piercing = true; u.projectile.ignoreGround = true;
            u.projectile.rehit = 7; u.projectile.carries = true; u.projectile.hit.angle = 10;
            u.projectile.pull = 2.4f; u.projectile.pullRadius = 170;
            u.projectile.explodeRadius = 150;
            u.projectile.explode = Imp(Hb(0, 0, 0, 0, 150, 24, 48, 94, 108, Limb.None, 0, e));
            u.vel = new List<VelEvent> { Ve(1, VelMode.Set, 0, 0), Ve(62, VelMode.Set, -7, 0), Ve(74, VelMode.Set, 0, 0) };
            UltimateOf(k, 1, u);
        }

        // Weapon A, two gauntlets with pistons: the same boxing, heavier.
        static void MakeGauntlets(Builder k)
        {
            WeaponDef w = Arm(k, 0, "Gantelets à pistons", "Deux gantelets violets et or, chargés de foudre", WeaponVisual.Held, KitShape.Gauntlet, 0, 1.12f,
                              new[] { "Direct à piston", "Crochet lourd", "Uppercut-fusée" });
            w.tilts = true;
            var blows = new (int move, int duration, int start, int end, float x, float up, int comboAt)[]
            {
                (Jab, 22, 6, 9, 84, 88, 12), (Jab2, 22, 6, 9, 100, 80, 13), (Jab3, 36, 9, 13, 66, 132, 0)
            };
            foreach (var b in blows)
                foreach (var (id, m) in w.moves)
                {
                    if (id != b.move) continue;
                    HitboxDef h = m.hitboxes[0];
                    h.start = b.start; h.end = b.end; h.offset = OnDrawing(b.x, b.up) * k.S;
                    if (id == Jab3) { h.angle = 80; h.radius *= 1.1f; }
                    m.hitboxes[0] = h;
                    m.duration = b.duration;
                    if (b.comboAt > 0) m.comboAt = b.comboAt;
                }
            w.moves.RemoveAll(x => x.first == NAir);
            for (int id = FTilt; id <= DAir; ++id)
            {
                MoveDef own = k.c.moves[id].Clone();
                Edit(own.hitboxes, h => { h.fx = k.e; h.offset.x += (h.offset.x < 0.0f ? -8.0f : 8.0f) * kPx; h.radius *= 1.12f; return h; });
                w.moves.Add((id, own));
            }
            HandSkills(k, 0, 1.0f);
        }

        // Weapon B, the arm cannon: rams and shots in every direction. The charged shot blows up the stake it meets.
        static void MakeCannon(Builder k)
        {
            HitFx e = k.e;
            WeaponDef w = Arm(k, 1, "Canon-tonnerre", "Un canon violet passé au bras", WeaponVisual.Held, KitShape.Gauntlet, 0, 1.0f,
                              new[] { "Coup de canon", "Canon levé", "Tir à bout portant" });
            w.tilts = true;
            var blows = new (int move, int duration, int start, int end, float x, float up, float r, int comboAt)[]
            {
                (Jab, 22, 7, 10, 100, 86, 1.0f, 12), (Jab2, 24, 7, 11, 88, 118, 1.05f, 14), (Jab3, 36, 9, 13, 104, 98, 1.25f, 0)
            };
            foreach (var b in blows)
                foreach (var (id, m) in w.moves)
                {
                    if (id != b.move) continue;
                    HitboxDef h = m.hitboxes[0];
                    h.start = b.start; h.end = b.end; h.offset = OnDrawing(b.x, b.up) * k.S; h.radius *= b.r;
                    if (id == Jab3) h.angle = 40;
                    m.hitboxes[0] = h;
                    m.duration = b.duration;
                    if (b.comboAt > 0) m.comboAt = b.comboAt;
                }
            w.moves.RemoveAll(x => x.first == NAir);
            // One bolt from the muzzle: when, from where, which way.
            void Dart(int id, string name, int duration, int at, float x, float up, float vx, float vy, float dmg, float angle = 361.0f, float hop = 0.0f)
            {
                MoveDef m = Mv(name, duration, new List<HitboxDef>(), 8);
                m.projectileFrame = at;
                m.projectile = Proj(OnDrawing(x, up), new Vec2(vx, vy), 0, 26, 12, dmg, 26, 62, e, ProjVisual.Bolt);
                m.projectile.fx = k.Pfx("dart"); m.projectile.hit.angle = angle;
                if (hop > 0.0f) m.vel = new List<VelEvent> { Ve(at, VelMode.SetY, 0, -hop) };
                Sc(m, k.S, k.P);
                w.moves.Add((id, m));
            }
            Dart(UTilt, "Tir vertical", 34, 9, 52, 140, 8, -10.5f, 6, 86);
            Dart(DTilt, "Tir accroupi", 28, 7, 80, 68, 13, 1.0f, 5);
            Dart(NAir, "Tir aérien", 34, 7, 64, 90, 13, 0, 6);
            Dart(FAir, "Tir plongeant", 36, 8, 62, 46, 10.5f, 8, 7);
            Dart(BAir, "Tir arrière", 34, 8, -64, 90, -13, 0, 7);
            Dart(UAir, "Tir au ciel", 32, 7, 52, 142, 8, -10.5f, 6, 84);
            Dart(DAir, "Tir au sol", 38, 10, 60, 44, 6, 11.5f, 8, 80, 6.0f);

            MoveDef shot = Shot("Tir chargé", e, ProjVisual.Orb, k.Pfx("shot"), 13, 17, 9, 48);
            shot.duration = 44; shot.projectileFrame = 17; shot.projectile.spawnOffset = OnDrawing(60, 104); shot.projectile.detonates = true;
            shot.chargeFrame = 9; shot.maxCharge = 50; shot.chargeDamageMul = 1.0f;
            shot.vel = new List<VelEvent> { Ve(17, VelMode.SetX, -5, 0) };
            MoveDef recoil = Mv("Poing à réaction", 36, new List<HitboxDef> { Imp(Box(11, 17, 106, 86, 26, 11, 34, 54, 84, e)) });
            recoil.vel = new List<VelEvent>
            {
                Ve(10, VelMode.SetX, 19, 0), Ve(10, VelMode.SetY, 0, -2, 0, true), Ve(16, VelMode.SetX, 7, 0), Ve(20, VelMode.SetX, 0.5f, 0)
            };
            recoil.gravityMul = 0.3f; recoil.frictionMul = 0.1f; recoil.pose = PoseHint.Rush;
            MoveDef rocket = Mv("Saut-canon", 38, new List<HitboxDef> { Imp(Box(6, 11, 32, 8, 34, 9, 80, 56, 62, e)) });
            rocket.vel = new List<VelEvent> { Ve(1, VelMode.Scale, 0.4f, 0.2f), Ve(6, VelMode.Set, 1.5f, -17.0f, 3.5f) };
            rocket.gravityMul = 0.5f; rocket.helplessAfter = true; rocket.pose = PoseHint.Stomp;
            MoveDef ground = Mv("Tir au plancher", 44, new List<HitboxDef> { Imp(Box(10, 15, 58, 16, 42, 12, 82, 60, 78, e)) });
            ground.vel = new List<VelEvent> { Ve(10, VelMode.Set, -3.5f, -9.0f) };
            ground.gravityMul = 0.8f; ground.pose = PoseHint.Stomp;
            Skills(k, 1, shot, recoil, rocket, ground);
        }
    }
}
