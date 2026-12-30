using System;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // render_fighter.cpp drawFighter and its animation clock.
    // shortcut: generated clips only (their pose needs no springs, jelly or cloth); no effects' light tint (litBy): the
    // two shipped fighters' effects cast none, port it with a fighter whose effects do. Afterimages and smears stay off.
    public static partial class Render
    {
        // render_fighter.cpp Anim, the fields a clip uses. The clock stops in hit-stop and in another's final smash freeze.
        public sealed class Anim { public int frame = -1, move = -1, moveFrame = -1; public FState state; public float clock; public Pose pose; }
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
                bool changed = f.state != a.state || f.move != a.move || f.moveFrame != a.moveFrame;  // the tick a hit lands: its own pose, then held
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
            a.moveFrame = f.moveFrame;
            return a;
        }

        public static void DrawFighter(Fighter f, Match m, float time, bool debugBoxes = false, float light = 0.0f)
        {
            if (!f.Active()) return;
            Anim anim = AnimFor(f, m);
            float at = anim.clock + f.id;  // animation time (stops in hit-stop)
            bool usingFs = f.state == FState.Attack && f.move == MoveId.FinalSmash;
            bool plain = f.def.hero is Hero.H02 or Hero.H03;  // Fuyuri, Shiden: their own effects tell a counter or an ultimate, no tint nor sparkles
            MoveDef mv = f.CurrentMove();

            float alpha = 1.0f;
            if (f.intangible > 0 && f.state != FState.LedgeHang && !usingFs) alpha = 0.6f;
            if (f.invincible > 0) alpha = (m.frame / 4) % 2 != 0 ? 0.45f : 0.9f;
            if (mv != null && mv.teleportFrame >= 0 && f.moveFrame >= (f.def.hero == Hero.H03 ? mv.teleportFrame - 5 : mv.intangibleStart) && f.moveFrame < mv.teleportFrame && !Fx.DrawsItsVanish(f)) alpha = 0.12f;  // Shiden gathers his lightning first

            // A blow lights the victim up in its element; the tints stay light (a strong one flattens the clip).
            Color32 flashCol = f.flashFx == HitFx.Normal ? Rl.WHITE : Common.MixColor(Common.HitFxGlow(f.flashFx), Rl.WHITE, 0.3f);
            float flash = f.flash > 0 ? 0.45f * MathF.Min(1.0f, f.flash / 10.0f) : 0.0f;
            if (mv != null)
            {
                if (f.charging)
                {
                    flashCol = new Color32(255, 235, 120, 255);
                    flash = (float)(0.14f + (float)(0.1f * MathF.Sin((float)(time * 30.0f))));
                }
                else if (!plain && mv.counterStart >= 0 && !f.counterTriggered && f.moveFrame >= mv.counterStart && f.moveFrame < mv.counterEnd)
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
            if (usingFs && !plain)
            {
                flashCol = Common.MixColor(Common.HitFxGlow(Fx.HeroElement(f.def.hero)), Rl.WHITE, 0.3f);
                flash = MathF.Max(flash, (float)(0.1f + (float)(0.04f * MathF.Sin((float)(at * 6.0f)))));
            }

            Vec2 feet = f.pos;
            if (f.hitlag > 0 && f.state == FState.Hitstun)  // hit-stop: the blow shakes the victim along its launch
            {
                Vec2 d = f.kbVel.Len2() > 0.01f ? f.kbVel.Norm() : new Vec2(1.0f, 0.0f);
                feet += d * (float)(MathF.Sin((float)(m.frame * 2.7f)) * MathF.Min(9.0f, (float)(2.0f + (float)(0.5f * f.hitlag))));
            }
            float H = f.def.height;
            Vec2 c = f.Center();
            Pose pose = anim.pose;

            DrawGroundShadow(f, m, alpha);
            if (f.state == FState.Respawn)
            {
                var ring = new Vector2((int)feet.x, (int)(feet.y + 6));
                Rl.DrawEllipse(ring, 60, 12, Rl.WithAlpha(Common.SlotColor(f), 0.35f));
                Rl.DrawEllipseLines(ring, 60, 12, Rl.WithAlpha(Rl.WHITE, 0.8f));
                for (int i = 0; i < 3; ++i)
                {
                    float a = (float)(time * 2.0f + i * 2.1f);
                    Rl.DrawCircleV(new Vector2((float)(feet.x + (float)(MathF.Cos(a) * 55.0f)), (float)((float)(feet.y + 6) + (float)(MathF.Sin(a) * 10.0f))),
                                   4, Rl.WithAlpha(Rl.WHITE, 0.9f));
                }
            }

            // drawFormAvatar: an awakened form's aura behind the fighter
            FormDef fd = f.FormDef();
            bool aura = fd != null && fd.aura != null && fd.aura.StartsWith("pfx_");
            if (aura) FxArt.Draw(fd.aura, FxArt.LoopTime(fd.aura, at), new Vector2(f.pos.x, f.pos.y), FxArt.Size(fd.aura, f.def), 0.0f, f.facing < 0, 0.95f);
            Vec2 Off(float ang, float r) => feet + new Vec2((float)(MathF.Cos(ang) * r), (float)(MathF.Sin(ang) * r));
            if (light > 0.0f)  // the ultimate is ready (UltAura): a line of light hugs the body, its shape swells away again and again
            {
                var (main, pale) = Ui.FireColors(f.def);
                float beat = 0.85f + 0.15f * MathF.Sin(at * 2.0f * MathF.PI / 0.8f);
                for (int i = 0; i < 3; ++i)
                {
                    float j = (at / 0.8f + i / 3.0f) % 1.0f;
                    FighterArt.DrawCharacter(f.def, pose, feet, f.facing, 1.0f + 0.3f * j, alpha * light * 0.35f * (1.0f - j) * MathF.Min(1.0f, j * 8.0f), main, 1.0f, at);
                }
                foreach (var (r, al, crisp) in kLightPasses)
                    for (int i = 0; i < 8; ++i)
                        FighterArt.DrawCharacter(f.def, pose, Off(i * MathF.PI / 4.0f, r), f.facing, 1.0f, alpha * light * al * (crisp ? 1.0f : beat),
                                                 crisp ? Common.MixColor(pale, Rl.WHITE, 0.8f) : main, 1.0f, at);
            }
            if (aura)  // the form's rim light: a crisp line hugging the body over a soft glow, in the aura's colours
            {
                Hero h = f.def.hero;
                int k = h == Hero.P01 ? 0 : h == Hero.P02 ? 1 : h == Hero.P03 ? 2 : h == Hero.P08 ? 3 : 4;
                float beat = (float)(0.8f + (float)(0.2f * MathF.Sin((float)((float)(at * 2.0f * MathF.PI) / 1.2f))));
                foreach (var (r, al, crisp) in kRimPasses)
                    for (int i = 0; i < 8; ++i)
                        FighterArt.DrawCharacter(f.def, pose, Off((float)(i * MathF.PI) / 4.0f, r), f.facing, 1.0f,
                                                 (float)(alpha * al * (crisp ? 1.0f : beat)), crisp ? kRim[k, 1] : kRim[k, 0], 1.0f, at);
            }
            FighterArt.DrawCharacter(f.def, pose, feet, f.facing, 1.0f, alpha, flashCol, flash, at);

            var cv = new Vector2(c.x, c.y);
            if (f.state == FState.Shield || f.state == FState.ShieldStun)  // the bubble, smaller as it wears out (its rim 100 px out)
            {
                float r = (float)((float)(H * 0.62f) * (float)(0.35f + (float)(0.65f * f.shield / Fighter.kMaxShield)));
                FxArt.Draw("pfx_shield", FxArt.LoopTime("pfx_shield", at), cv, r / 100.0f, 0.0f, false, 0.9f, null, false);
            }
            // sparkles all around during the ultimate, stars turning over the head of a dazed fighter
            if (usingFs && !plain && FxArt.InfoOf("pfx_sparkle") is FxArt.Info I)
                FxArt.Draw("pfx_sparkle", at, cv, (float)(1.5f * H) / I.fh, 0.0f, f.facing < 0, alpha, null, false);
            if (f.state == FState.ShieldBreak && f.grounded && FxArt.InfoOf("pfx_stun_stars") is FxArt.Info J)
                FxArt.Draw("pfx_stun_stars", at, new Vector2(c.x, (float)(c.y - (float)(H * 0.55f))), (float)(0.62f * H) / J.fw, 0.0f, false, alpha, null, false);
            if (!debugBoxes) return;
            var hr = f.Hurtbox();  // F1: the hurtbox and the move's live hitboxes
            Rl.DrawRectangleLinesEx(hr.x, hr.y, hr.w, hr.h, 2, f.IsIntangible() ? Rl.BLUE : Rl.YELLOW);
            if (mv == null) return;
            foreach (var h in mv.hitboxes)
            {
                if (f.moveFrame < h.start || f.moveFrame >= h.end) continue;
                Color32 col = Rl.WithAlpha(mv.isGrab ? Rl.PURPLE : h.capture ? Rl.ORANGE : Rl.RED, 0.45f);
                if (h.swing)  // a capsule along the blade, where it is drawn
                {
                    BladeSeg sg = Swing.SwingSegment(h, Swing.SwingAngle(h, (float)f.moveFrame), f.Height(), f.BladeLength());
                    var a0 = new Vector2((float)(c.x + (float)(sg.a.x * f.facing)), (float)(c.y + sg.a.y));
                    var a1 = new Vector2((float)(c.x + (float)(sg.b.x * f.facing)), (float)(c.y + sg.b.y));
                    Rl.DrawLineEx(a0, a1, (float)(h.radius * 2.0f), col);
                    Rl.DrawCircleV(a0, h.radius, col);
                    Rl.DrawCircleV(a1, h.radius, col);
                    continue;
                }
                var e0 = new Vector2((float)(c.x + (float)(h.offset.x * f.facing)), (float)(c.y + h.offset.y));
                var e1 = e0 + new Vector2((float)(h.span.x * f.facing), h.span.y);
                if (e1 != e0) Rl.DrawLineEx(e0, e1, (float)(h.radius * 2.0f), col);
                if (e1 != e0) Rl.DrawCircleV(e1, h.radius, col);
                Rl.DrawCircleV(e0, h.radius, col);
            }
        }

        // Someone else plays the same fighter: a ring in its player's colour marks the ground under it.
        public static bool Twin(Fighter f, Match m)
        {
            foreach (var o in m.fighters) if (o != f && o.def.hero == f.def.hero) return true;
            return false;
        }

        // Before every fighter, so no ring covers one. In the air the ring stays on the ground below, fading like the shadow.
        public static void DrawTwinRings(Match m)
        {
            foreach (var f in m.fighters)
            {
                if (!f.Active() || !Twin(f, m) || !GroundBelow(f, m, out float ground, out float k)) continue;
                Color32 pc = Common.SlotColor(f);
                float r = 56.0f * (0.7f + 0.3f * k);
                Rl.PushMatrix(Matrix4x4.TRS(new Vector3(f.pos.x, ground + 2.0f, 0.0f), Quaternion.identity, new Vector3(1.0f, 0.2f, 1.0f)));
                Rl.DrawRing(Vector2.zero, 0.0f, r, 0, 360, 48, Rl.WithAlpha(pc, 0.22f * k));
                Rl.DrawRing(Vector2.zero, r * 0.81f, r, 0, 360, 48, Rl.WithAlpha(pc, k));
                Rl.PopMatrix();
            }
        }

        // The floor under a fighter; k: 1 on it, 0 from 480 px above it.
        static bool GroundBelow(Fighter f, Match m, out float ground, out float k)
        {
            (ground, k) = (1e9f, 0.0f);
            if (f.state == FState.LedgeHang || f.state == FState.Respawn) return false;
            foreach (var p in m.platforms)
            {
                if (f.pos.x < p.rect.Left() - 4.0f || f.pos.x > p.rect.Right() + 4.0f || p.rect.Top() < f.pos.y - 4.0f) continue;
                ground = MathF.Min(ground, p.rect.Top());
            }
            k = 1.0f - MathF.Max(0.0f, ground - f.pos.y) / 480.0f;
            return k >= 0.0f;
        }

        static readonly Color32[,] kRim =
        {
            { new Color32(138, 77, 255, 255), new Color32(201, 162, 255, 255) },  // 01 violet
            { new Color32(92, 200, 240, 255), new Color32(216, 246, 255, 255) },  // 02 frost
            { new Color32(232, 38, 26, 255), new Color32(255, 138, 61, 255) },    // 03 crimson
            { new Color32(169, 212, 255, 255), new Color32(234, 245, 255, 255) }, // 08 white-blue
            { new Color32(232, 52, 60, 255), new Color32(255, 138, 76, 255) },    // Hakuen blood red
        };
        static readonly (float r, float al, bool crisp)[] kRimPasses = { (6.0f, 0.16f, false), (4.0f, 0.32f, false), (2.0f, 1.0f, true) };

        static readonly (float r, float al, bool crisp)[] kLightPasses = { (10.0f, 0.05f, false), (7.0f, 0.08f, false), (4.5f, 0.14f, false), (2.8f, 0.9f, false), (1.3f, 1.0f, true) };

        // A soft shadow on the ground under the fighter: darkest under the feet, fading out 480 px above it.
        static void DrawGroundShadow(Fighter f, Match m, float alpha)
        {
            if (!GroundBelow(f, m, out float ground, out float k)) return;
            float rx = (float)(f.Width() * (float)(0.55f + (float)(0.45f * k))), ry = (float)(5.0f + (float)(3.5f * k));
            Color32 col = Rl.WithAlpha(new Color32(44, 24, 18, 255), (float)((float)(0.62f * k) * alpha));
            Rl.PushMatrix(Matrix4x4.TRS(new Vector3(f.pos.x, ground, 0.0f), Quaternion.identity, new Vector3(1.0f, ry / rx, 1.0f)));
            Vfx.Ring(Vector2.zero, 0.0f, rx, col, Rl.WithAlpha(col, 0.0f));
            Rl.PopMatrix();
        }

        // Height of a fighter's name tag; tags of fighters standing close together stack up.
        static readonly float[] tagYs = new float[8];
        public static float TagTop(Match m, int id) => (float)(TagY(m, id) + 2.0f);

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
                        if (MathF.Abs(p.pos.x - o.pos.x) < (o.cpu && p.cpu ? 92.0f : 70.0f) && MathF.Abs(tagYs[j] - y) < 32.0f)
                        {
                            y = tagYs[j] - 34.0f;
                            moved = true;
                        }
                    }
                }
                tagYs[i] = y;
            }
            return tagYs[Math.Min(id, 7)];
        }

        public static string Who(Fighter f) => (f.cpu ? "CPU " : "J") + (f.port + 1);

        // A leaning plate in the player's colour, its name in night; centred on x, its top at y.
        public static void Plate(string s, float x, float y, float em, Color32 c, float a = 1.0f)
        {
            float w = Ui.CapsWidth(s, em, 0.04f) + em * 0.9f, h = em * 1.3f, k = h * 0.2f;
            void Box(float d, Color32 col) => Rl.Quad(new Vector2(x - w * 0.5f + k - d, y - d), new Vector2(x + w * 0.5f + k + d, y - d),
                                                      new Vector2(x + w * 0.5f + d, y + h + d), new Vector2(x - w * 0.5f - d, y + h + d), Rl.WithAlpha(col, a));
            Box(2.5f, Ui.kNight);
            Box(0.0f, c);
            Ui.Caps(s, x - Ui.CapsWidth(s, em, 0.04f) * 0.5f + k * 0.5f, y + h * 0.5f, em, 0.04f, Rl.WithAlpha(Ui.kNight, a));
        }

        public static void DrawFighterTags(Match m)
        {
            if (!Settings.Current.playerTags || m.freezeTimer > 0) return;  // no tags during an ultimate cinematic
            foreach (var f in m.fighters)
            {
                if (!f.Active() || f.state == FState.Grabbed) continue;
                // « Prestige »: the tag on a plate in the player's colour, pointing at the head
                float top = TagTop(m, f.id), x = f.pos.x;
                Color32 pc = Common.SlotColor(f);
                Plate(Who(f), x, top - 3, 16, pc);
                Rl.DrawTriangle(new Vector2(x - 7, top + 18), new Vector2(x, top + 27), new Vector2(x + 7, top + 18), pc);
            }
        }
    }
}
