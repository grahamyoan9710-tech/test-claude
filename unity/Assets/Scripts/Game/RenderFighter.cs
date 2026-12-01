using System;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // render_fighter.cpp drawFighter and its animation clock.
    // shortcut: generated clips only (their pose needs no springs, jelly or cloth); no shadow, respawn ring, afterimages,
    // Clash Orb outline, form aura, shield bubble or element tints yet: they come with the effects (P3 step G).
    public static partial class Render
    {
        // render_fighter.cpp Anim, the fields a clip uses. The clock stops in hit-stop and in another's final smash freeze.
        public sealed class Anim { public int frame = -1, move = -1; public FState state; public float clock; public Pose pose; }
        static readonly Anim[] anims = { new Anim(), new Anim(), new Anim(), new Anim() };
        static Match animMatch;

        // animFor: a new match, a rewind or a gap of 20 frames starts over; otherwise one step per drawn frame
        public static Anim AnimFor(Fighter f, Match m)
        {
            if (animMatch != m)
            {
                animMatch = m;
                foreach (var x in anims) x.frame = -1;
            }
            var a = anims[f.id & 3];
            if (a.frame < 0 || m.frame < a.frame || m.frame > a.frame + 20)
            {
                a.clock = f.id * 0.37f;
                a.pose = Pose.ComputePose(f, m, a.clock);
            }
            else if (m.frame > a.frame)
            {
                bool frozen = f.hitlag > 0 || (m.freezeTimer > 0 && m.freezeOwner != f.id);
                bool changed = f.state != a.state || f.move != a.move;
                if (frozen && !changed)  // hit-stop: hold the pose
                {
                    a.frame = m.frame;
                    return a;
                }
                if (!frozen) a.clock += 1.0f / 60.0f;
                a.pose = Pose.ComputePose(f, m, a.clock);
            }
            else return a;  // drawn again on the same frame
            a.frame = m.frame;
            a.state = f.state;
            a.move = f.move;
            return a;
        }

        public static void DrawFighter(Fighter f, Match m, float time)
        {
            if (!f.Active()) return;
            Anim anim = AnimFor(f, m);
            float at = anim.clock + f.id;  // animation time (stops in hit-stop)
            bool usingFs = f.state == FState.Attack && f.move == MoveId.FinalSmash;
            MoveDef mv = f.CurrentMove();

            float alpha = 1.0f;
            if (f.intangible > 0 && f.state != FState.LedgeHang && !usingFs) alpha = 0.6f;
            if (f.invincible > 0) alpha = (m.frame / 4) % 2 != 0 ? 0.45f : 0.9f;
            if (mv != null && mv.teleportFrame >= 0 && f.moveFrame >= mv.intangibleStart && f.moveFrame < mv.teleportFrame) alpha = 0.12f;

            Color32 flashCol = Rl.WHITE;  // shortcut: white for every element until the effects port hitFxGlow (P3 step G)
            float flash = f.flash > 0 ? 0.45f * MathF.Min(1.0f, f.flash / 10.0f) : 0.0f;
            if (mv != null)
            {
                if (f.charging)
                {
                    flashCol = new Color32(255, 235, 120, 255);
                    flash = (float)(0.14f + (float)(0.1f * MathF.Sin((float)(time * 30.0f))));
                }
                else if (mv.counterStart >= 0 && !f.counterTriggered && f.moveFrame >= mv.counterStart && f.moveFrame < mv.counterEnd)
                {
                    flashCol = new Color32(130, 190, 255, 255);
                    flash = (float)(0.18f + (float)(0.08f * MathF.Sin((float)(time * 25.0f))));
                }
                else if (mv.armorStart >= 0 && f.moveFrame >= mv.armorStart && f.moveFrame < mv.armorEnd)
                {
                    flashCol = new Color32(255, 150, 60, 255);
                    flash = MathF.Max(flash, 0.2f);
                }
            }
            if (usingFs) flash = MathF.Max(flash, (float)(0.1f + (float)(0.04f * MathF.Sin((float)(at * 6.0f)))));

            Vec2 feet = f.pos;
            if (f.hitlag > 0 && f.state == FState.Hitstun)  // hit-stop: the blow shakes the victim along its launch
            {
                Vec2 d = f.kbVel.Len2() > 0.01f ? f.kbVel.Norm() : new Vec2(1.0f, 0.0f);
                feet += d * (float)(MathF.Sin((float)(m.frame * 2.7f)) * MathF.Min(9.0f, (float)(2.0f + (float)(0.5f * f.hitlag))));
            }
            FighterArt.DrawCharacter(f.def, anim.pose, feet, f.facing, 1.0f, alpha, flashCol, flash, at);
        }

        // Height of a fighter's name tag; tags of fighters standing close together stack up.
        static readonly float[] tagYs = new float[8];
        static float TagY(Match m, int id)
        {
            for (int i = 0; i <= id && i < m.fighters.Count && i < 8; ++i)
            {
                Fighter o = m.fighters[i];
                float y = o.state == FState.Knockdown ? o.pos.y - o.Height() * 0.5f - 30.0f : o.pos.y - o.Height() - 36.0f;
                for (bool moved = true; moved;)
                {
                    moved = false;
                    for (int j = 0; j < i; ++j)
                    {
                        Fighter p = m.fighters[j];
                        if (!p.Active() || p.state == FState.Grabbed) continue;
                        if (MathF.Abs(p.pos.x - o.pos.x) < 56.0f && MathF.Abs(tagYs[j] - y) < 22.0f)
                        {
                            y = tagYs[j] - 24.0f;
                            moved = true;
                        }
                    }
                }
                tagYs[i] = y;
            }
            return tagYs[Math.Min(id, 7)];
        }

        // shortcut: the tags are always on until the settings (P4).
        public static void DrawFighterTags(Match m)
        {
            if (m.freezeTimer > 0) return;  // no tags during an ultimate cinematic
            foreach (var f in m.fighters)
            {
                if (!f.Active() || f.state == FState.Grabbed) continue;
                // « Prestige »: the tag in the player's colour (a CPU's grey), a short stem under it pointing at the head
                Color32 pc = f.cpu && !f.inTeam ? Ui.kCpuTag : Common.SlotColor(f);
                string tag = f.cpu ? "CPU" : "J" + (f.port + 1);
                float top = TagY(m, f.id) + (f.finalSmash ? -24.0f : 2.0f), w = Ui.CapsWidth(tag, 15, 0.08f);
                Ui.Caps(tag, f.pos.x - w * 0.5f, top + 8, 15, 0.08f, pc);
                if (!f.finalSmash) Rl.DrawRectangleRec(f.pos.x - 1.5f, top + 16, 3, 12, pc);
            }
        }
    }
}
