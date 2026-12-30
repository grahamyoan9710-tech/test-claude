using System.Collections.Generic;
using static ClashHorizon.Core.Kit;
using static ClashHorizon.Core.MoveId;
using static ClashHorizon.Core.RosterNormals;

namespace ClashHorizon.Core
{
    public static partial class Roster
    {
        const float kAmbushGap = 134.0f;                    // the ultimate lands this far past the foe's body
        const float kAmbushBehind = 46.0f + kAmbushGap;     // then the foe's middle is this far behind his (two medium bodies)

        // Hakuen's katana skills and ultimate as redrawn (tools/pixellab/pxa/h01/b3), in the manner of Vergil (DMC):
        // he cuts through and stands with his back to the foe, the cuts open after. New game only: the old one keeps the
        // C++ kit (ParityTests). Their effects play from Game/FxH01.cs, so the moves carry none.
        static void KatanaKit(CharacterDef c)
        {
            MoveDef far = MoveOf(c, 0, NSpecial);
            far.castFx = null;
            far.projectile.fx = "pfx_h01_fente";             // the cuts on the spot (the hit field of its sheet sizes it)
            MoveDef dash = MoveOf(c, 0, SSpecial);
            dash.castFx = null;
            dash.turnAfterTeleport = false;                  // past the foe, facing on; its cut lies along the path (DrawnHits)
            for (int i = 0; i < dash.hitboxes.Count; ++i)    // so it sends the foe back the way he came, not into him
            {
                HitboxDef h = dash.hitboxes[i];
                h.reverse = true;
                dash.hitboxes[i] = h;
            }
            MoveOf(c, 0, USpecial).castFx = null;
            MoveOf(c, 0, DSpecial).sparkFx = null;
            MoveDef ult = MoveOf(c, 0, FinalSmash);
            ult.castFx = null;
            ult.vel = new List<VelEvent>();                   // the stance stays planted, as drawn
            ult.teleportPast = kAmbushGap;
            ult.turnAfterTeleport = true;                     // he reappears with his back to the foe, which hangs behind him
            ult.holdAt = new Vec2(-kAmbushBehind, -10.0f);
            for (int i = 0; i < ult.hitboxes.Count; ++i)
            {
                HitboxDef h = ult.hitboxes[i];
                h.offset = new Vec2(-kAmbushBehind, h.offset.y);
                h.reverse = !h.capture;                       // the blows send the foe away from him
                ult.hitboxes[i] = h;
            }
            AirCombos(c.weapons[0]);
            DawnForge(c);
            PurpleSentence(c);
        }

        // Forge de l'aube (bare hands): he stands still, a hand on the empty scabbard; thin cuts open on every foe, round
        // after round, then the lightning falls on all of them as the hand closes (frame 80). Each strike lands where its
        // foe stood when it appeared.
        static void DawnForge(CharacterDef c)
        {
            MoveDef m = c.moves[FinalSmash];
            ProjectileDef cut = m.shots[0].def, bolt = m.shots[m.shots.Count - 1].def;
            cut.column = false; cut.armDelay = 4; cut.lifetime = 12;
            cut.hit.damage = 4.0f; cut.hit.baseKB = 14.0f; cut.hit.growth = 0.0f; cut.fx = "pfx_h01_forge_cut";
            bolt.armDelay = 14; bolt.lifetime = 34; bolt.hit.damage = 18.0f; bolt.fx = "pfx_h01_forge_bolt";
            m.shots = new List<ProjShot>();
            for (int k = 0; k < 4; ++k) m.shots.Add(new ProjShot { frame = 34 + k * 8, def = cut });
            m.shots.Add(new ProjShot { frame = 66, def = bolt });
            m.duration = m.intangibleEnd = 106;
            m.vel = new List<VelEvent>();  // planted, as drawn
        }

        // Sentence pourpre (war fans): both fans, thrown straight ahead, catch the foes in their line and hold them where
        // they are; the fans circle them for 9 cuts, come back, and snap shut: the flames launch them. Nobody in the line:
        // the fans come back empty.
        static void PurpleSentence(CharacterDef c)
        {
            var w = c.weapons[1];
            int at = w.moves.FindIndex(static x => x.Item1 == FinalSmash);
            MoveDef old = w.moves[at].Item2;
            HitFx e = old.hitboxes[0].fx;
            var v = new List<HitboxDef>();
            for (int k = 0; k < 6; ++k)  // the flight: 45 units a box, 2 frames each, out to 315
                v.Add(Cap(Hb(36 + 2 * k, 37 + 2 * k, 50 + 45 * k, -10, 40, 5, 0, 0, 0, Limb.None, 0, e)));
            for (int k = 0; k < 9; ++k)  // only a held foe is struck by these, wherever it is
                v.Add(Hb(56 + 5 * k, 58 + 5 * k, 0, 0, 1, 2.6f, 361, 18, 6, Limb.None, 1 + k, e));
            v.Add(Lau(Hb(110, 114, 0, 0, 1, 20, 70, 94, 108, Limb.None, 10, e)));  // the snap
            MoveDef m = Cine(old.name, 136, v, PoseHint.Throw, UltFx.Cinematic);
            m.holdInPlace = true; m.holdAt = new Vec2(0.0f, -20.0f);  // held where caught, lifted a little
            m.vel = new List<VelEvent>();
            w.moves[at] = (FinalSmash, m);
        }

        // Hakuen's katana air combos (tools/pixellab/pxa/h01/b4), in the manner of Vergil (DMC) and Brawlhalla: heavy up
        // launches and he leaps after the foe, heavy in the air blinks to it and cuts, heavy down in the air catches it and
        // dives with it to the floor, grab in the air catches it and throws it down. New game only, like the kit above.
        static void AirCombos(WeaponDef w)
        {
            const HitFx sl = HitFx.Slash;
            // Lune montante: a fixed launch straight up (no growth: the same height at any percent), and he follows.
            MoveDef rise = Mv("Lune montante", 34, new List<HitboxDef> { Imp(Hb(8, 12, 36, -14, 26, 7.0f, 90, 93, 0, Limb.Weapon, 0, sl)) });
            rise.vel.Add(Ve(10, VelMode.Set, 1.0f, -11.0f));
            rise.endOnLand = true;
            rise.castFx = "pfx_h01_a_usmash"; rise.castFxFrame = 8;  // the crescent rises with him
            // Pas-éclair: a blink to a foe in range (in front of it, facing it), then the cut; out of range a short blink on.
            MoveDef chase = Mv("Pas-éclair", 30, new List<HitboxDef> { Hb(6, 10, 34, -4, 24, 6.0f, 88, 42, 10, Limb.Weapon, 0, sl) }, 8);
            chase.teleportFrame = 5; chase.teleportToTarget = true; chase.teleportRange = 260.0f; chase.teleportDist = 70.0f;
            chase.teleportDrop = 45.0f;  // her air drawings float about 50 above her feet: the cut lines up with the foe
            chase.intangibleStart = 3; chase.intangibleEnd = 6;  // while her clip is blank: the cut shows solid
            chase.gravityMul = 0.3f; chase.allowDrift = false; chase.cooldown = 90;
            chase.castFx = "pfx_h01_a_uair"; chase.castFxFrame = 6;
            // Chute écarlate: the cleave catches, he dives with the foe; the landing blow bounces it off the floor. Still in
            // the air at the end: it throws the foe down.
            MoveDef slam = Mv("Chute écarlate", 44, new List<HitboxDef>
            {
                Cap(Hb(8, 12, 40, 14, 30, 4.0f, 270, 0, 0, Limb.Weapon, 0, sl)),
                Lau(Hb(36, 39, 40, 10, 30, 5.0f, 270, 50, 60, Limb.Weapon, 1, sl))
            }, 14);
            slam.vel.Add(Ve(1, VelMode.Set, 0.0f, -1.5f));
            slam.vel.Add(Ve(16, VelMode.Set, 0.0f, 14.0f));  // 280 units in reach; once the catch's hitlag is over
            slam.vel.Add(Ve(36, VelMode.Set, 0.0f, 2.0f));   // no floor in reach: the dive stops (it never drags him off)
            slam.gravityMul = 0.0f; slam.allowDrift = false; slam.holdAt = new Vec2(40.0f, -4.0f);  // its feet never below his: never in the floor
            slam.landMove = BAir;
            slam.castFx = "pfx_h01_a_dair"; slam.castFxFrame = 8; slam.castFxStays = true;  // the cleave hangs where it caught, he dives out of it
            MoveDef land = Mv("Chute écarlate", 24, new List<HitboxDef> { Lau(Hb(1, 4, 36, 34, 32, 7.0f, 80, 55, 70, Limb.Weapon, 0, sl)) });
            land.holdAt = new Vec2(40.0f, -4.0f);
            // Serre: the free hand catches, pulls the foe in, then throws it down.
            MoveDef grab = Mv("Serre", 34, new List<HitboxDef>
            {
                Cap(Hb(5, 9, 30, -6, 20, 3.0f, 270, 0, 0, Limb.ArmBack, 0)),
                Hb(12, 15, 26, 4, 18, 3.0f, 270, 0, 0, Limb.LegFront, 1),
                Lau(Hb(20, 23, 24, 20, 24, 6.0f, 270, 60, 70, Limb.ArmBack, 2))
            });
            grab.vel.Add(Ve(1, VelMode.Set, 0.0f, 0.0f));
            grab.gravityMul = 0.0f; grab.allowDrift = false; grab.holdAt = new Vec2(30.0f, -4.0f);  // she hangs while she holds it
            grab.airOnly = true; grab.endOnLand = true; grab.cooldown = 120;
            w.moves.Add((USmash, rise)); w.moves.Add((UAir, chase)); w.moves.Add((DAir, slam));
            w.moves.Add((BAir, land)); w.moves.Add((FSmash, grab));
            w.combos = true;
        }
    }
}
