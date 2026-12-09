using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // screen_poses.cpp drawAnimSheet (--screen anim --tab N): one fighter's clips, 10 frames each, with the hitboxes out.
    // shortcut: no text (title, labels, frame numbers) until P4 ports the fonts.
    public static class ScreenPoses
    {
        struct Strip
        {
            public int move;    // MoveId, or -1 for a gait
            public int gait;    // 0 walk, 1 run, 2 jump arc, 3 ledge (hanging, then climbing up)
            public int weapon;  // the picked-up weapon held (0, 1), or none
            public Strip(int move, int gait = 0, int weapon = -1) { this.move = move; this.gait = gait; this.weapon = weapon; }
        }

        const int kCols = 10, kRows = 5, kPages = 6;
        static readonly Strip[,] kStrips =
        {
            { new Strip(-1, 0), new Strip(-1, 1), new Strip(-1, 2), new Strip(MoveId.DashAttack), new Strip(MoveId.FTilt) },
            { new Strip(MoveId.Jab), new Strip(MoveId.Jab2), new Strip(MoveId.Jab3), new Strip(MoveId.UTilt), new Strip(MoveId.DTilt) },
            { new Strip(MoveId.FSmash), new Strip(MoveId.USmash), new Strip(MoveId.DSmash), new Strip(MoveId.FAir), new Strip(MoveId.BAir) },
            { new Strip(MoveId.NSpecial), new Strip(MoveId.SSpecial), new Strip(MoveId.USpecial), new Strip(MoveId.DSpecial),
              new Strip(MoveId.FinalSmash) },
            { new Strip(MoveId.Jab), new Strip(MoveId.Jab, 0, 0), new Strip(MoveId.Jab, 0, 1), new Strip(MoveId.NSpecial, 0, 0),
              new Strip(MoveId.NSpecial, 0, 1) },
            { new Strip(-1, 3), new Strip(MoveId.Grab), new Strip(MoveId.Pummel), new Strip(MoveId.FThrow), new Strip(MoveId.BThrow) },
        };

        static Vector2 V(Vec2 v) => new Vector2(v.x, v.y);

        public static void DrawAnimSheet(int setTab, float time)
        {
            var roster = Roster.All();
            int ci = Math.Clamp(setTab / kPages, 0, roster.Count - 1), page = setTab % kPages;
            CharacterDef d = roster[ci];
            Rl.ClearBackground(new Color32(58, 72, 84, 255));
            const float x0 = 150.0f, colW = 112.0f, y0 = 34.0f, rowH = 136.0f;
            for (int row = 0; row < kRows; ++row)
            {
                Strip st = kStrips[page, row];
                float floor = y0 + (row + 1) * rowH - 14.0f;  // exact: whole numbers
                if (row % 2 == 0) Rl.DrawRectangle(0, (int)(floor - rowH + 14.0f), Rl.kScreenW, (int)rowH, new Color32(64, 79, 92, 255));
                Rl.DrawLine(0, (int)floor, Rl.kScreenW, (int)floor, new Color32(40, 50, 60, 255));
                var cfg = new MatchConfig { items = false, weapons = false };
                cfg.slots[0] = new MatchConfig.Slot(true, ci, true, 5);
                cfg.slots[1] = new MatchConfig.Slot(true, ci == 0 ? 1 : 0, true, 5);
                var held = new Fighter { def = d, weapon = st.weapon };  // the move as performed with the weapon in hand
                MoveDef mvd = st.move >= 0 ? held.MoveDef(st.move) : null;
                if (mvd != null && mvd.duration <= 0) continue;  // the fighter has no such move
                for (int c = 0; c < kCols; ++c)
                {
                    var m = new Match(cfg);
                    Fighter f = m.fighters[0];
                    if (st.weapon >= 0) m.EquipWeapon(f, st.weapon);
                    f.facing = 1;
                    f.grounded = true;
                    float when = time, lift = 0.0f;
                    bool active = false, onLedge = false;
                    if (mvd == null)
                    {
                        if (st.gait == 3)  // hanging (4 columns), then climbing up (6), placed as the core does from the corner (0, 0)
                        {
                            Vec2 hang = new Vec2(-(float)((float)(d.width * 0.5f) + 2.0f), (float)(d.height * 0.75f));
                            Vec2 top = new Vec2((float)(d.width * 0.7f), 0.0f);
                            onLedge = true;
                            f.grounded = false;
                            if (c < 4)
                            {
                                f.state = FState.LedgeHang;
                                f.pos = hang;
                                when = (float)(time + (float)(c * 0.27f));  // the hanging loop at different moments
                            }
                            else
                            {
                                f.state = FState.LedgeClimb;
                                f.stateFrame = (c - 4) * 18 / 5;
                                f.ledgeFrom = hang;
                                f.ledgeTo = top;
                                float t = Smoothstep(Minf(1.0f, f.stateFrame / 18.0f));
                                f.pos = Lerpv(hang, top, t);
                                f.pos.y -= (float)(MathF.Sin((float)(t * kPi)) * 20.0f);
                            }
                        }
                        else if (st.gait == 0)  // one cycle of each gait (driven by the distance covered)
                        {
                            f.state = FState.Walk;
                            f.pos.x = (float)((float)((float)(c / (float)kCols) * 0.76f) * d.height);
                        }
                        else if (st.gait == 1)
                        {
                            f.state = FState.Run;
                            f.stateFrame = 20;
                            f.pos.x = (float)((float)((float)(c / (float)kCols) * 1.32f) * d.height);
                        }
                        else if (c < 2)
                        {
                            f.state = FState.JumpSquat;
                            f.timer = d.jumpSquat;
                            f.stateFrame = c == 0 ? 0 : Math.Max(0, d.jumpSquat - 1);
                        }
                        else if (c < 8)
                        {
                            f.state = FState.Air;
                            f.grounded = false;
                            f.vel = new Vec2(0.0f, (float)(-12.0f + (float)((c - 2) * 4.4f)));
                            lift = (float)(70.0f * MathF.Sin((float)((float)((c - 1) / 7.0f) * kPi)));
                        }
                        else
                        {
                            f.state = FState.Landing;
                            f.timer = 8;
                            f.stateFrame = (c - 8) * 4;
                        }
                    }
                    else
                    {
                        bool air = st.move >= MoveId.NAir && st.move <= MoveId.DAir;
                        f.state = FState.Attack;
                        f.move = st.move;
                        f.moveFrame = (int)MathF.Round((float)((float)(c / (float)(kCols - 1)) * (float)(mvd.duration - 1)),
                                                       MidpointRounding.AwayFromZero);
                        f.stateFrame = f.moveFrame;
                        f.grounded = !air;
                        if (air) lift = 30.0f;
                        foreach (var h in mvd.hitboxes) active = active || (f.moveFrame >= h.start && f.moveFrame < h.end);
                    }
                    Pose p = Pose.ComputePose(f, m, when);
                    float scale = (float)(Minf(0.92f, 92.0f / d.height) * (onLedge ? 0.62f : 1.0f));
                    float cx = (float)(x0 + (float)((c + 0.5f) * colW));
                    if (active)
                        Rl.DrawRectangle((int)(float)((float)(cx - (float)(colW * 0.5f)) + 2.0f), (int)(floor - rowH + 18.0f),
                                         (int)(colW - 4.0f), 4, new Color32(230, 80, 70, 255));
                    if (onLedge)  // the stage's corner, the fighter where the core puts it
                    {
                        var corner = new Vec2((float)(cx - 8.0f), (float)((float)(floor - (float)((float)(d.height * 0.75f) * scale)) - 6.0f));
                        Rl.DrawRectangle((int)corner.x, (int)corner.y, (int)(float)(colW * 0.5f), (int)(float)(floor - corner.y),
                                         new Color32(92, 104, 116, 255));
                        FighterArt.DrawCharacter(d, p, corner + f.pos * scale, 1, scale, 1.0f, Rl.WHITE, 0.0f, time);
                        continue;
                    }
                    var feet = new Vec2(cx, (float)(floor - lift));
                    FighterArt.DrawCharacter(d, p, feet, 1, scale, 1.0f, Rl.WHITE, 0.0f, time);
                    if (mvd == null) continue;
                    // the hitboxes out on this frame, exactly as the hit detection places them
                    Color32 col = Rl.WithAlpha(mvd.isGrab ? Rl.PURPLE : Rl.RED, 0.35f);
                    foreach (HitShape h in HitShapesUtil.HitShapes(mvd, f.moveFrame, new Vec2(0.0f, (float)(-d.height * 0.5f)), 1, d.height,
                                                                   f.BladeLength()))
                    {
                        Vector2 a = V(feet + h.a * scale), b = V(feet + h.b * scale);
                        float r = (float)(h.radius * scale);
                        Rl.DrawLineEx(a, b, (float)(r * 2.0f), col);
                        Rl.DrawCircleV(a, r, col);
                        Rl.DrawCircleV(b, r, col);
                    }
                }
            }
        }
    }
}
