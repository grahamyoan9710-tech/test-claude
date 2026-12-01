using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // match_screen.cpp: one fight, its loop and its camera.
    // shortcut: no pause, audio or callouts yet; P3 steps G2 and H add them.
    public sealed class MatchScreen
    {
        public enum Result { Running, Finished }

        const int kCutHold = 66;  // frames a final smash's cut-in holds the fight
        readonly Match m;
        readonly List<CpuBrain> brains = new List<CpuBrain>();
        readonly InputState[] inputs = new InputState[4];  // reused: no garbage per frame
        Vec2 camPos = new Vec2(0.0f, -150.0f);
        float camZoom = 0.8f, finishZoom = 1.0f, time;
        Vector2 shake;
        int endTimer, cutT = -1;
        readonly Fx fx = new Fx();
        int shown;  // frames drawn, for « PRÊTS ? »

        public Match Match => m;

        public MatchScreen(MatchConfig cfg)
        {
            m = new Match(cfg);
            foreach (var f in m.fighters)
            {
                var b = new CpuBrain(f.cpuLevel, cfg.seed + 31u * (uint)(f.id + 1));
                if (cfg.training && f.cpu) b.SetDummy(CpuBrain.kDummyStand);
                brains.Add(b);
            }
            UpdateCamera(true);
        }

        // One frame (1/60 s).
        public Result Update()
        {
            time += 1.0f / 60.0f;
            bool held = cutT >= 0 && cutT < kCutHold;
            bool slow = m.finished && endTimer < 36 && endTimer % 3 != 0;  // « GAME »: the fight's last blow at a third of the speed
            if (!held && !slow) StepFight();
            cutT = m.freezeTimer > 0 ? cutT + 1 : -1;
            UpdateCamera(false);
            shake = fx.ShakeOffset();  // shortcut: shakeScale 1 and no attract-mode halving until the menus (P4)
            if (m.finished && ++endTimer > 87) return Result.Finished;
            return Result.Running;
        }

        void StepFight()
        {
            Array.Clear(inputs, 0, inputs.Length);
            foreach (var f in m.fighters)
                inputs[f.port] = f.cpu ? brains[f.id].Think(m, f.id) : Controls.Read(f.port);  // shortcut: no maskHeld until the menus (P4)
            m.Step(inputs);
            fx.OnEvents(m);
            fx.Update(m);
        }

        public void UpdateCamera(bool snap)
        {
            var blast = m.Stage().blast;
            Vec2 ClampIn(Vec2 c) => new Vec2(Clampf(c.x, (float)(blast.Left() + 250.0f), (float)(blast.Right() - 250.0f)),
                                             Clampf(c.y, (float)(blast.Top() + 250.0f), (float)(blast.Bottom() - 150.0f)));
            float minX = -260.0f, maxX = 260.0f, minY = -260.0f, maxY = 60.0f;
            foreach (var f in m.fighters)
            {
                if (!f.Active()) continue;
                Vec2 c = ClampIn(f.Center());
                minX = Minf(minX, (float)(c.x - 160.0f));
                maxX = Maxf(maxX, (float)(c.x + 160.0f));
                minY = Minf(minY, (float)(c.y - 170.0f));
                maxY = Maxf(maxY, (float)(c.y + 130.0f));
            }
            float w = (float)(maxX - minX), h = (float)(maxY - minY);
            float zoom = Clampf((float)(1.0f * Minf((float)(Rl.kScreenW / w), (float)((float)(Rl.kScreenH - 120.0f) / h))), 0.42f, 1.35f);
            var target = new Vec2((float)((float)(minX + maxX) * 0.5f), (float)((float)((float)(minY + maxY) * 0.5f) + (float)(50.0f / zoom)));
            // An ultimate: the camera tightens on its user and on the fighters it is dealing with.
            int ultUser = -1;
            foreach (var f in m.fighters)
                if (f.Active() && f.state == FState.Attack && f.move == MoveId.FinalSmash) ultUser = f.id;
            if (ultUser >= 0)
            {
                Fighter u = m.fighters[ultUser];
                Vec2 uc = ClampIn(u.Center());
                float x0 = (float)(uc.x - 150.0f), x1 = (float)(uc.x + 150.0f), y0 = (float)(uc.y - 160.0f), y1 = (float)(uc.y + 120.0f);
                foreach (var o in m.fighters)
                {
                    if (o.id == ultUser || !o.Active()) continue;
                    float d = (o.Center() - u.Center()).Len();
                    bool involved = (o.state == FState.Captured && o.captor == ultUser) ||
                                    (o.state == FState.Hitstun && o.lastHitBy == ultUser && d < 760.0f) || d < 380.0f;
                    if (!involved) continue;
                    Vec2 c = ClampIn(o.Center());
                    x0 = Minf(x0, (float)(c.x - 130.0f));
                    x1 = Maxf(x1, (float)(c.x + 130.0f));
                    y0 = Minf(y0, (float)(c.y - 150.0f));
                    y1 = Maxf(y1, (float)(c.y + 110.0f));
                }
                float uz = Clampf(Minf((float)(Rl.kScreenW / (float)(x1 - x0)), (float)((float)(Rl.kScreenH - 140.0f) / (float)(y1 - y0))), 0.62f, 1.4f);
                var ut = new Vec2((float)((float)(x0 + x1) * 0.5f), (float)((float)((float)(y0 + y1) * 0.5f) + (float)(30.0f / uz)));
                float dur = Math.Max(1, u.MoveDef(MoveId.FinalSmash).duration), t = u.moveFrame;
                float k = (float)(Smoothstep((float)(t / 18.0f)) * (float)(1.0f - Smoothstep((float)((float)(t - (float)(dur - 24.0f)) / 24.0f))));
                target = Lerpv(target, ut, k);
                zoom = Lerpf(zoom, Maxf(zoom, uz), k);
            }
            if (m.freezeTimer > 0 && m.freezeOwner >= 0)  // final smash close-up
            {
                target = m.fighters[m.freezeOwner].Center();
                zoom = 1.45f;
            }
            if (m.finished)  // « GAME »: the camera pushes in x1.5 in 0.62 s, onto the winner
            {
                if (endTimer == 0) finishZoom = camZoom;
                float u = Minf(1.0f, (float)(endTimer / 37.0f));
                float k = u < 0.7f ? (float)(0.84f * Ui.Seg(u, 0.0f, 0.7f, 0.12f, 0.8f, 0.2f, 1.0f))
                                   : (float)(0.84f + (float)(0.16f * Ui.Seg(u, 0.7f, 1.0f, 0.12f, 0.8f, 0.2f, 1.0f)));
                if (m.winner >= 0 && m.fighters[m.winner].Active()) target = Lerpv(target, m.fighters[m.winner].Center(), k);
                zoom = (float)(finishZoom * (float)(1.0f + (float)(0.5f * k)));
            }
            if (snap)
            {
                camPos = target;
                camZoom = zoom;
                return;
            }
            float speed = m.freezeTimer > 0 || m.finished ? 0.2f : ultUser >= 0 ? 0.12f : 0.08f;  // keeps up with an ultimate
            camPos += (target - camPos) * speed;
            camZoom = m.finished ? zoom : (float)(camZoom + (float)((float)(zoom - camZoom) * (m.freezeTimer > 0 ? 0.15f : ultUser >= 0 ? 0.08f : 0.05f)));
        }

        public Rl.Camera2D Camera()
        {
            Vector2 go = Render.GoShake(m), cut = cutT >= 0 ? Ui.Slam((float)((float)(cutT / 60.0f) - 0.6f)) : Vector2.zero;
            Vec2 target = camPos;
            float zoom = camZoom, k = fx.Punch;
            if (k > 0.0f)  // impact: the camera punches in on the blow (shortcut: no attract mode until the menus, P4)
            {
                Vec2 to = fx.PunchFocus - camPos;
                if (to.Len() > 260.0f) to = to.Norm() * 260.0f;
                target = camPos + to * (float)((float)(k / (float)(1.0f + k)) + (float)(0.3f * k));
                zoom = (float)(zoom * (float)(1.0f + k));
            }
            return new Rl.Camera2D
            {
                offset = new Vector2((float)((float)((float)((float)(Rl.kScreenW * 0.5f) + shake.x) + go.x) + cut.x),
                                     (float)((float)((float)((float)(Rl.kScreenH * 0.5f) + shake.y) + go.y) + cut.y)),
                target = new Vector2(target.x, target.y),
                zoom = zoom,
            };
        }

        // match_screen.cpp drawWorld + drawOverlay. shortcut: no beams, foreground or callouts yet (P3 step G2).
        public void Draw()
        {
            ++shown;
            var cam = Camera();
            Render.DrawBackground(m.Stage(), camPos);
            Rl.BeginMode2D(cam);
            Render.DrawPlatforms(m);
            Render.DrawOrb(m, time);
            Render.DrawItems(m, time);
            fx.DrawBack();
            // Grabbed fighters and victims are drawn last so they stay visible; a final smash darkens the scene behind its user.
            int star = m.freezeTimer > 0 ? m.freezeOwner : -1;
            for (int pass = 0; pass < 2; ++pass)
                foreach (var f in m.fighters)
                {
                    bool late = f.state == FState.Hitstun || f.state == FState.Grabbed;
                    if ((pass == 1) == late && f.id != star) Render.DrawFighter(f, m, time);
                }
            if (star >= 0)
            {
                float k = (float)(MathF.Min(1.0f, (30 - m.freezeTimer) / 8.0f) * MathF.Min(1.0f, m.freezeTimer / 6.0f));
                Rl.DrawRectangle(-5000, -5000, 10000, 10000, Rl.WithAlpha(Rl.BLACK, 0.6f * k));
                Render.DrawFighter(m.fighters[star], m, time);
            }
            Render.DrawProjectiles(m, time);
            fx.DrawImpacts();
            Rl.EndMode2D();
            fx.DrawScreen(cam);
            Rl.BeginMode2D(cam);
            Render.DrawFighterTags(m);
            Rl.EndMode2D();
            Render.DrawOffscreenBubbles(m, cam, time);
            Render.DrawItemPrompts(m, cam, time);
            Render.DrawHud(m, fx.hudHit, time);
            Render.DrawCountdown(m, shown / 60.0f);
        }
    }
}
