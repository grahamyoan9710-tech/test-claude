using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // match_screen.cpp: one fight, its loop and its camera.
    // shortcut: no pause or audio yet; P3 step H adds them.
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
        readonly float[] popValue, seenPercent;  // « +14 % »: the damage a fighter took, summed over a combo
        readonly int[] popAge;
        Vec2 starFrom;  // the broken Clash Orb's spark flying to its winner
        int starTo = -1, starT;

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
            popValue = new float[m.fighters.Count];
            seenPercent = new float[m.fighters.Count];
            popAge = new int[m.fighters.Count];
            Array.Fill(popAge, 1000);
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
            TrackCallouts();  // shortcut: always, until the menus' attract mode (P4) skips it
        }

        // match_screen.cpp trackCallouts. shortcut: no results stats (go frame, orbs broken, best hit) until the results screen (P3 step H).
        void TrackCallouts()
        {
            TrackPops(m, seenPercent, popValue, popAge);
            foreach (var e in m.events)
            {
                if (e.type != EvType.UltReady || e.a < 0 || e.a >= m.fighters.Count) continue;
                GameEvent orb = null;  // won by breaking the Clash Orb: its spark flies to the winner first
                foreach (var o in m.events) if (o.type == EvType.OrbBreak && o.a == e.a) orb = o;
                if (orb != null) { starFrom = orb.pos; starTo = e.a; starT = 0; }
                else UltReadyFx(e.a);
            }
            if (starTo >= 0 && ++starT >= 36)  // there: its column of light
            {
                if (m.fighters[starTo].Active()) UltReadyFx(starTo);
                starTo = -1;
            }
        }

        // The damage each fighter took this frame, summed while the hits keep coming (a combo); age: frames since the last.
        public static void TrackPops(Match m, float[] seen, float[] value, int[] age)
        {
            foreach (var f in m.fighters)
            {
                int i = f.id;
                float gain = f.percent - seen[i];
                seen[i] = f.percent;
                if (gain > 0.01f && f.Active())
                {
                    value[i] = age[i] < 45 ? value[i] + gain : gain;
                    age[i] = 0;
                }
                else if (age[i] < 1000) ++age[i];
            }
        }

        // The ultimate's column of light: the owner's ParticleFX one, else the shared one.
        void UltReadyFx(int who)
        {
            Vec2 at = m.fighters[who].pos;
            if (!fx.MoveFx(m, who, "pfx_ult_ready", at)) fx.MoveFx(m, who, "sys_ult_ready", at);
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

        // match_screen.cpp drawWorld + drawOverlay (the stage foreground and the ultimate's front layer are empty there).
        // shortcut: no stage lights yet (P3 step G3).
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
            Render.DrawBeams(m);
            Render.DrawProjectiles(m, time);
            fx.DrawImpacts();
            Rl.EndMode2D();
            fx.DrawScreen(cam);
            Rl.BeginMode2D(cam);
            Render.DrawFighterTags(m);
            DrawCallouts();
            Rl.EndMode2D();
            Render.DrawOffscreenBubbles(m, cam, time);
            Render.DrawItemPrompts(m, cam, time);
            Render.DrawHud(m, fx.hudHit, time);
            Render.DrawCountdown(m, shown / 60.0f);
        }

        // match_screen.cpp drawCallouts: the Clash Orb's spark over whoever holds the ultimate, « +14 % » over a hit fighter.
        void DrawCallouts()
        {
            if (m.freezeTimer > 0) return;  // not over an ultimate's cinematic
            foreach (var f in m.fighters)
            {
                if (!f.Active() || f.state == FState.Grabbed) continue;
                int i = f.id;
                if (f.finalSmash && i != starTo)  // the spark turning over whoever holds the ultimate
                {
                    Vec2 c = Render.UltStarPos(m, i);
                    float rot = (float)((float)(time * 2.0f) * MathF.PI / 9.0f);
                    Ui.Spark(new Vector2(c.x, c.y), 15.0f, rot, Ui.kInk, 0.24f);
                    Ui.Spark(new Vector2(c.x, c.y), 12.0f, rot, Rl.WHITE);
                }
                if (i < popAge.Length && popAge[i] < 70 && !fx.ComboShown(i))  // « +14 % » rising over its tag (a combo has its counter)
                {
                    int age = popAge[i];
                    float t = age / 70.0f, a = age < 50 ? 1.0f : (float)(1.0f - (age - 50) / 20.0f);
                    float pop = age < 8 ? (float)(1.0f + (float)(0.15f * (float)(1.0f - age / 8.0f))) : 1.0f;
                    string txt = "+" + Math.Max(1, (int)MathF.Round(popValue[i], MidpointRounding.AwayFromZero)) + " %";
                    float size = 30.0f * pop, w = Common.TextWidth(txt, size, FontKind.Title);
                    float y = (float)((float)(Render.TagTop(m, i) - 22.0f) - (float)(16.0f * (float)(1.0f - (float)((1.0f - t) * (1.0f - t)))));
                    Common.DrawTextOutlined(txt, (float)(f.pos.x - (float)(w * 0.5f)), Common.CapsY(y, size, FontKind.Title), size,
                                            Rl.WithAlpha(new Color32(255, 200, 112, 255), a), Rl.WithAlpha(Ui.kInk, a), 2.5f, FontKind.Title);
                }
            }
            if (starTo >= 0)  // flying from the broken orb to its winner, on an arc
            {
                Fighter f = m.fighters[starTo];
                Vec2 to = Render.UltStarPos(m, starTo), mid = (starFrom + to) * 0.5f + new Vec2(0.0f, -140.0f);
                for (int k = 2; k >= 0; --k)  // two fading copies behind it
                {
                    float t = Smoothstep(Maxf(0.0f, starT - k * 3.0f) / 36.0f), u = 1.0f - t;
                    Vec2 p = starFrom * (float)(u * u) + mid * (float)((float)(2.0f * u) * t) + to * (float)(t * t);
                    float r = (k == 0 ? 18.0f : 14.0f - k * 2.0f) * (f.Active() ? 1.0f : 0.0f);
                    Ui.Spark(new Vector2(p.x, p.y), r, (float)(time * 6.0f), Rl.WithAlpha(Rl.WHITE, k == 0 ? 1.0f : 0.35f));
                }
            }
        }
    }
}
