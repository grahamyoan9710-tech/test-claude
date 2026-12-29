using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // render.hpp Pose: what the fighter shows this frame.
    // shortcut: the clip fields only, the skeleton (computePose's joints) waits for a fighter without clips.
    public sealed class Pose
    {
        public const int kSheetHits = 4;
        public int sheet = -1;          // the generated animation shown (FighterArt.kSheet*)
        public float sheetT;            // looping animations: seconds; the others: 0..1 through the move
        public bool sheetFlip;          // the clip is drawn mirrored (a roll backwards)
        public bool sheetAir;           // airborne: an up special's clip stops on its last frame in the air
        public float sheetPhase = -1;   // looping clips driven by the distance covered (walk, run): 0..1 through the cycle
        public Vec2 sheetOffset;        // the clip is drawn from here instead of the feet (climbing a ledge: from the top)
        public float[] sheetHitA = { -1, -1, -1, -1 }, sheetHitB = { -1, -1, -1, -1 };  // the blows' windows, 0..1
        public int sheetHits;
        public int sheetFrom;           // the clip starts on this frame
        public float sheetFade;         // the sheathe: its first frame (blade drawn) glints and fades over the crouch
        public Form form;                          // the fighter's transformation, and its colour (palette 0's accent)
        public UnityEngine.Color32 formColor;

        public Pose Copy()
        {
            var p = (Pose)MemberwiseClone();
            p.sheetHitA = (float[])sheetHitA.Clone();
            p.sheetHitB = (float[])sheetHitB.Clone();
            return p;
        }

        // render_fighter.cpp computePose, its last step: the clip for the fighter's state.
        public static Pose ComputePose(Fighter f, Match m, float time)
        {
            var p = new Pose();
            p.form = f.FormKind();
            Color3 a = f.def.palettes[0].accent;
            p.formColor = new UnityEngine.Color32(a.r, a.g, a.b, 255);
            PickClip(p, f, m, (float)(time + (float)(f.id * 1.7f)));
            return p;
        }

        // When a move's drawn blows land (0..1 through the move): the windows where its hitboxes are out (hitboxes that
        // overlap or follow each other merge into one blow), else what it throws, casts or fires. None: the clip plays evenly.
        static void ClipImpact(MoveDef md, float dur, Pose p)
        {
            var w = new List<(int a, int b)>();
            foreach (var h in md.hitboxes)
                if (h.end > h.start) w.Add((h.start, h.end));  // (a throw's hitbox is never out: start == end)
            if (w.Count == 0)
            {
                if (md.throwFrame >= 0) w.Add((md.throwFrame, md.throwFrame + 3));
                else if (md.projectileFrame >= 0)  // a held technique keeps its cast pose until it ends
                    w.Add((md.projectileFrame, Math.Max(md.projectileFrame + 4, md.channelEnd)));
                else if (md.shots.Count > 0)
                    foreach (var s in md.shots) w.Add((s.frame, s.frame + 4));
                else if (md.teleportFrame >= 0) w.Add((md.teleportFrame, md.teleportFrame + 2));
            }
            w.Sort();  // by start, then end, as std::sort orders pairs
            p.sheetHits = 0;
            foreach (var (a, b) in w)
            {
                if (p.sheetHits > 0 && (float)((float)a / dur) <= p.sheetHitB[p.sheetHits - 1])  // overlaps or touches: the same blow
                {
                    p.sheetHitB[p.sheetHits - 1] = Maxf(p.sheetHitB[p.sheetHits - 1], (float)b / dur);
                    continue;
                }
                if (p.sheetHits == kSheetHits) break;
                p.sheetHitA[p.sheetHits] = (float)a / dur;
                p.sheetHitB[p.sheetHits] = (float)b / dur;
                ++p.sheetHits;
            }
        }

        // Frame-by-frame clips generated for the fighter replace the skeleton for the states and moves they cover.
        static void PickClip(Pose p, Fighter f, Match m, float tt)
        {
            Hero h = f.def.hero;
            if (!FighterArt.HasClips(h)) return;
            float sf = f.stateFrame;
            // A weapon that changes the look has its own states (w1_idle...); a weapon whose clips are not made yet
            // borrows the other one's.
            int slot = f.weapon == 1 && !FighterArt.HasSheet(h, FighterArt.kSheetWState1 + FighterArt.kSheetIdle) ? 0 : f.weapon;
            int wstates = slot == 0 ? FighterArt.kSheetWState0 : slot == 1 ? FighterArt.kSheetWState1 : -1;
            int Own(int a) => wstates >= 0 && FighterArt.HasSheet(h, wstates + a) ? wstates + a : a;
            bool Loop(int a)
            {
                a = Own(a);
                if (!FighterArt.HasSheet(h, a)) return false;
                p.sheet = a;
                p.sheetT = tt;
                return true;
            }
            int MoveClip(int move)  // the move's clip with the weapon held, else bare-handed
            {
                int withWeapon = slot == 0 ? FighterArt.kSheetWeapon0 : slot == 1 ? FighterArt.kSheetWeapon1 : -1;
                return withWeapon >= 0 && FighterArt.HasSheet(h, withWeapon + move) ? withWeapon + move : FighterArt.kSheetMove0 + move;
            }
            bool Once(int a, float t)
            {
                a = Own(a);
                if (!FighterArt.HasSheet(h, a)) return false;
                p.sheet = a;
                p.sheetT = Clampf(t, 0.0f, 1.0f);
                return true;
            }
            switch (f.state)
            {
                case FState.Idle: case FState.Respawn: Loop(FighterArt.kSheetIdle); break;
                case FState.Walk: case FState.Run:  // the steps follow the ground covered (no skating)
                {
                    bool run = f.state == FState.Run;
                    const float kDash = 22.0f;  // the dash, then the run
                    if (run && sf < kDash && Once(FighterArt.kSheetDash, sf / kDash)) break;
                    if (Loop(run ? FighterArt.kSheetRun : FighterArt.kSheetWalk))
                    {
                        float cycle = f.def.height * (run ? f.def.runStride : f.def.walkStride), u = (float)(f.pos.x * (float)f.facing) / cycle;
                        p.sheetPhase = u - MathF.Floor(u);
                    }
                    break;
                }
                case FState.Crouch: Once(FighterArt.kSheetCrouch, (float)(sf + 1.0f) / 5.0f); break;
                case FState.JumpSquat:
                    if (!Once(FighterArt.kSheetJumpSquat, (float)(sf + 1.0f) / Math.Max(1, f.timer))) Once(FighterArt.kSheetCrouch, 1.0f);
                    break;
                case FState.Air:
                {
                    if (f.tumble && Loop(FighterArt.kSheetTumble)) break;  // still flying from a heavy blow
                    // The air jump replays the jump clip: the airjump clips are somersaults, and the owner wants no spin.
                    int since = m.frame - f.airJumpFrame;
                    if (since >= 0 && since < 20 && Once(FighterArt.kSheetJump, since / 20.0f)) break;
                    if (f.vel.y < 0.0f && Once(FighterArt.kSheetJump, sf / 20.0f)) break;
                    if (Loop(FighterArt.kSheetFall) && !FighterArt.Loops(f.def, p.sheet)) p.sheetT = f.vel.y / 4.6f;  // two drawings: slow, then fast
                    break;
                }
                case FState.Landing: Once(FighterArt.kSheetLand, sf / Math.Max(1, f.timer)); break;
                case FState.Shield: case FState.ShieldStun: Once(FighterArt.kSheetShield, (float)(sf + 1.0f) / 6.0f); break;
                case FState.Roll:
                    if (Once(FighterArt.kSheetRoll, sf / 28.0f)) p.sheetFlip = f.actionDir * f.facing < 0;  // rolls the way it goes
                    break;
                case FState.SpotDodge: Once(FighterArt.kSheetSpotDodge, sf / 24.0f); break;
                case FState.AirDodge: Once(FighterArt.kSheetAirDodge, sf / 34.0f); break;
                case FState.Hitstun:
                    if (!(f.tumble && sf > 10.0f && Loop(FighterArt.kSheetTumble)) && (f.grounded || !Once(FighterArt.kSheetAirHurt, 0.0f)))
                        Once(FighterArt.kSheetHurt, sf / 14.0f);
                    break;
                case FState.Knockdown: Once(FighterArt.kSheetKnockdown, (float)(0.5f + (float)(sf / 20.0f))); break;  // already falling: its second half
                case FState.GetUp: Once(FighterArt.kSheetGetUp, sf / Math.Max(1, f.timer)); break;
                case FState.Helpless:  // the up special's last airborne frame held (the helpless loop looked like squats)
                {
                    int clip = MoveClip(MoveId.USpecial);
                    if (FighterArt.SheetLastAir(f.def, clip) >= 0)
                    {
                        p.sheet = clip;
                        p.sheetT = 1.0f;
                        p.sheetAir = true;
                        break;
                    }
                    if (!Loop(FighterArt.kSheetHelpless)) Loop(FighterArt.kSheetFall);
                    break;
                }
                case FState.LedgeHang: Loop(FighterArt.kSheetLedge); break;
                case FState.LedgeClimb:  // the fighter rises from the ledge to the stage; the clip's first frame hangs lower
                    if (Once(FighterArt.kSheetClimb, sf / 18.0f))
                    {
                        float t = Smoothstep(Clampf(sf / 18.0f, 0.0f, 1.0f));  // as the climb moves the fighter
                        p.sheetOffset = new Vec2(0.0f, (float)((float)(1.0f - t) * FighterArt.SheetDrop(f.def, p.sheet)));
                    }
                    break;
                case FState.Holding: if (!Loop(FighterArt.kSheetHold)) Loop(FighterArt.kSheetIdle); break;
                case FState.Grabbed: case FState.Captured: if (!Loop(FighterArt.kSheetGrabbed)) Once(FighterArt.kSheetHurt, 0.5f); break;
                case FState.ShieldBreak: if (!Loop(FighterArt.kSheetDizzy)) Loop(FighterArt.kSheetIdle); break;
                case FState.Attack:
                {
                    MoveDef md = f.CurrentMove();
                    if (md == null || f.move < 0 || f.move >= MoveId.MOVE_COUNT) break;
                    int clip = MoveClip(f.move);
                    if (!FighterArt.HasSheet(h, clip)) break;
                    float dur = Math.Max(1, md.duration);
                    p.sheet = clip;
                    p.sheetAir = md.helplessAfter && !f.grounded;
                    p.sheetT = Clampf(f.moveFrame / dur, 0.0f, 1.0f);
                    ClipImpact(md, dur, p);
                    // Hakuen's jabs open on the guard: a chained one skips it, or the guard flashes between two hits.
                    if (f.moveChained && f.def.id == "h01" && f.move is MoveId.Jab2 or MoveId.Jab3) p.sheetFrom = 1;
                    if (md.perfectMove >= 0) p.sheetFade = Clampf(1.0f - f.moveFrame / 8.0f, 0.0f, 1.0f);  // the clip cuts from drawn to sheathed
                    break;
                }
            }
        }
    }
}
