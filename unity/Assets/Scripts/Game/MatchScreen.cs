using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Core.MathUtil;

namespace ClashHorizon.Game
{
    // match_screen.cpp: one fight, its loop and its camera (the pause is in MatchPause.cs).
    public sealed partial class MatchScreen
    {
        public enum Result { Running, Finished, Quit, Options }

        const int kCutHold = Match.kCutHold, kCutOut = 14;  // frames a final smash's cut-in holds the fight, then slides out
        Match m;  // online, another object after each rollback
        readonly OnlineFight online;  // null: both players are here
        readonly bool onlineCpu;      // --demo: a CPU plays this machine's side
        readonly List<CpuBrain> brains = new List<CpuBrain>();
        readonly InputState[] inputs = new InputState[4];  // reused: no garbage per frame
        Vec2 camPos = new Vec2(0.0f, -150.0f);
        float camZoom = 0.8f, finishZoom = 1.0f, time;
        Vector2 shake;
        int endTimer;
        readonly Fx fx = new Fx();
        readonly UltAura aura = new UltAura();
        readonly WeaponDrops drops = new WeaponDrops();
        int shown;  // frames drawn, for « PRÊTS ? »
        readonly float[] popValue, seenPercent;  // « +14 % »: the damage a fighter took, summed over a combo
        readonly int[] popAge;
        Vec2 starFrom;  // the broken Clash Orb's spark flying to its winner
        int starTo = -1, starT;

        public Match Match => m;

        public MatchScreen(OnlineFight online, bool cpu, bool debug) : this(online.Match, debug) => (this.online, onlineCpu) = (online, cpu);
        public MatchScreen(MatchConfig cfg, bool debug = false) : this(new Match(cfg), debug) { }

        MatchScreen(Match m, bool debug)
        {
            this.m = m;
            var cfg = m.cfg;
            this.debug = debug || Settings.Current.showHitboxes;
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
            Audio.SetMusic(2);  // shortcut: also in attract mode until the menus (P4)
            UpdateCamera(true);
        }

        // One frame (1/60 s). catchUp: an extra step this frame, whose keys were already read.
        public Result Update(bool catchUp = false)
        {
            time += 1.0f / 60.0f;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (!catchUp && kb != null && kb.f1Key.wasPressedThisFrame) debug = !debug;
            if (online != null) return UpdateOnline(catchUp);
            foreach (var f in m.fighters)  // a pad unplugged mid-fight pauses it
            {
                int dev = Controls.PortDevice(f.port);
                bool lost = !f.cpu && !f.eliminated && dev >= Controls.kPad1 && !Controls.DeviceAvailable(dev);
                if (lost && !padLost[f.port & 3] && !m.finished && !paused) { OpenPause(f.port); Audio.Play(Sfx.MenuBack); }
                padLost[f.port & 3] = lost;
            }
            if (paused) return UpdatePause();
            bool anyHuman = false;
            foreach (var f in m.fighters)
            {
                if (f.cpu) continue;
                anyHuman = true;
                if (!catchUp && m.Started() && !m.finished && Controls.PortPausePressed(f.port))
                {
                    OpenPause(f.port);
                    Audio.Play(Sfx.MenuSelect);
                    return Result.Running;
                }
            }
            if (!anyHuman && !catchUp && Controls.AnyPausePressed()) { OpenPause(-1); return Result.Running; }
            bool slow = m.finished && endTimer < 36 && endTimer % 3 != 0;  // « GAME »: the fight's last blow at a third of the speed
            if (!m.CutHeld && !slow) StepFight();
            m.CountCut();
            return AfterStep();
        }

        Result AfterStep()
        {
            UpdateCamera(false);
            shake = fx.ShakeOffset() * Settings.Current.ShakeScale;  // shortcut: no attract-mode halving until an attract fight is ported
            if (m.finished)
            {
                if (endTimer == 0) Audio.SetMusic(0);
                if (++endTimer > 87) return Result.Finished;
            }
            return Result.Running;
        }

        // No pause and no slowed end online: the fight runs on for the other player.
        int leaveAsk;  // frames left to press it again
        Result UpdateOnline(bool catchUp)
        {
            bool playing = online.State == OnlineFight.Status.Playing, quit = !catchUp && Controls.AnyPausePressed();
            if (leaveAsk > 0) --leaveAsk;
            else if (quit) (quit, leaveAsk) = (false, 180);
            if (!m.finished && (!playing || quit))
            {
                Debug.Log($"online: {(playing ? "quit" : online.State.ToString())} at frame {online.Frame}");
                return Result.Quit;
            }
            if (online.Update(onlineCpu ? brains[online.Port].Think(m, online.Port) : Controls.ReadOnline(online.Port)))
            {
                m = online.Match;
                Show();
            }
            if (!m.finished && endTimer > 0)  // the last blow was a wrong guess
            {
                endTimer = 0;
                Audio.SetMusic(2);
            }
            var r = AfterStep();
            if (r == Result.Finished) Debug.Log($"online: finished at frame {online.Frame}, winner {m.winner}, {online.Rollbacks} rollbacks, longest {online.LongestRollback}");
            return r;
        }

        void StepFight()
        {
            Array.Clear(inputs, 0, inputs.Length);
            foreach (var f in m.fighters)
            {
                if (f.cpu) { inputs[f.port] = brains[f.id].Think(m, f.id); continue; }
                inputs[f.port] = Controls.Read(f.port);
                MaskHeld(ref inputs[f.port], ref heldIn[f.port & 3]);
            }
            DemoShows();
            m.Step(inputs);
            Show();
        }

        void Show()  // the last step's effects and sounds
        {
            fx.OnEvents(m);
            fx.Update(m);
            aura.Update(m, fx);
            drops.Update(m, fx);
            TrackCallouts();  // shortcut: always, until the menus' attract mode (P4) skips it
        }

        // main.cpp --ult, --weapon, --skill (with --demo): the first fighter shows off, the second stands still.
        int ultShow = -2, weaponShow = -1;
        char skillShow;
        float skillGap;  // how far the foe stands
        bool ultFired;
        public void ShowUltimate(int slot) { ultShow = Math.Clamp(slot, -1, 1); if (brains.Count > 1) brains[1].SetDummy(CpuBrain.kDummyStand); }
        public void ShowWeapon(int slot) => weaponShow = slot;
        public void ShowSkill(char dir, float gap) { (skillShow, skillGap) = (dir, gap); if (brains.Count > 1) brains[1].SetDummy(CpuBrain.kDummyStand); }

        void DemoShows()
        {
            if (weaponShow >= 0 && m.Started() && m.fighters.Count > 0)  // the demo's weapon kit: never lost
            {
                var f = m.fighters[0];
                if (f.weapon != weaponShow && f.Active() && f.state != FState.Attack) m.EquipWeapon(f, weaponShow);
            }
            if (ultShow >= -1 && !ultFired && m.Started() && m.fighters.Count >= 2)
            {
                Fighter f = m.fighters[0], v = m.fighters[1];
                if (m.frame > 260 && m.frame % 30 == 0 && f.grounded && v.grounded)  // after « GO ! », both standing
                {
                    if (ultShow >= 0 && f.weapon != ultShow) m.EquipWeapon(f, ultShow);
                    (f.pos, f.facing, v.pos, v.percent) = (new Vec2(-170.0f, 0.0f), 1, new Vec2(30.0f, 0.0f), 60.0f);
                    f.ult = Fighter.kUltMax;
                    f.finalSmash = true;
                    inputs[f.port] = new InputState { ultimate = true };
                    ultFired = true;
                }
                else if (f.cpu) inputs[f.port] = new InputState();
            }
            if (skillShow != 0 && m.Started() && m.fighters.Count >= 2)  // the demo's special, once its cooldown is over
            {
                var f = m.fighters[0];
                inputs[f.port] = new InputState();
                if (skillShow == 'j')  // its M1 combo (jab, jab2, jab3): a press every 12 frames, the dummy within the blade's reach
                {
                    if (m.frame > 260 && m.frame % 150 == 0) (f.pos, f.facing, m.fighters[1].pos) = (new Vec2(-170.0f, 0.0f), 1, new Vec2(-170.0f + skillGap, 0.0f));
                    inputs[f.port].attack = m.frame > 260 && m.frame % 150 < 60 && m.frame % 12 == 0;
                }
                else if (skillShow == 'm') ShowMoves(f, m.fighters[1]);
                else if (skillShow == 'a') ShowAirCombo(f, m.fighters[1]);
                else if (m.frame > 260 && m.frame % 150 == 0 && f.grounded && f.state != FState.Attack)
                {
                    (f.pos, f.facing, m.fighters[1].pos) = (new Vec2(-170.0f, 0.0f), 1, new Vec2(-170.0f + skillGap, 0.0f));
                    inputs[f.port].special = true;
                    inputs[f.port].stick = skillShow == 's' ? new Vec2(1, 0) : skillShow == 'u' ? new Vec2(0, -1) : skillShow == 'd' ? new Vec2(0, 1) : new Vec2(0, 0);
                }
                if (f.CurrentMove()?.counterStart >= 0 && f.moveFrame == 6) inputs[m.fighters[1].port].attack = true;  // a counter needs a blow
            }
        }

        // --skill m: the awakened combo (ids FTilt, UTilt, DTilt), neutral air, awakened air cut (FAir), ledge attack, get-up
        // attack, each landing on the foe: one show every 150 frames from 300, the combo first at 750.
        void ShowMoves(Fighter f, Fighter v)
        {
            if (m.frame < 300) return;
            int k = m.frame / 150 % 5, t = m.frame % 150, edge = 0;
            ref var i = ref inputs[f.port];
            if (t == 0)
            {
                foreach (var g in m.fighters)
                {
                    (g.vel, g.kbVel, g.grounded, g.percent) = (new Vec2(), new Vec2(), true, 30.0f);
                    m.SetState(g, FState.Idle);
                }
                while (!m.LedgeValid(edge)) edge += 2;
                Vec2 L = m.LedgePoint(edge);
                float[] gaps = { 150, 85, 130, 75, 70 };
                float x = k == 3 ? L.x + f.Width() * 0.7f : -100.0f;
                (f.pos, f.facing, v.pos, v.facing) = (new Vec2(x, L.y), 1, new Vec2(x + gaps[k], L.y), -1);
                f.form = -1;
                if (k == 0 || k == 2) m.StartForm(f, f.def.willForm);
                if (k == 3)
                {
                    (f.pos, f.grounded, f.groundPlat, f.ledgeCooldown) = (new Vec2(L.x - 30.0f, L.y + f.Height() * 0.7f), false, -1, 0);
                    m.SetState(f, FState.Air);
                }
                if (k == 4) m.SetState(f, FState.Knockdown);
            }
            bool air = k == 1 || k == 2;
            if (air) i.jump = t == 40;
            i.attack = k == 0 ? t >= 40 && t < 90 && t % 6 == 0 : t == (k == 1 ? 58 : k == 2 ? 62 : 40);
        }

        // --skill a: Hakuen's katana air combo (launcher, blink chase, slam and its landing blow), then her air grab:
        // one show every 300 frames from 300.
        int comboStep;
        void ShowAirCombo(Fighter f, Fighter v)
        {
            if (m.frame < 300) return;
            int k = m.frame / 300 % 3, t = m.frame % 300;
            ref var i = ref inputs[f.port];
            if (t == 0)
            {
                foreach (var g in m.fighters)
                {
                    (g.vel, g.kbVel, g.grounded, g.percent) = (new Vec2(), new Vec2(), k == 0, 30.0f);
                    m.SetState(g, k == 0 ? FState.Idle : FState.Air);
                }
                if (f.weapon != 0) m.EquipWeapon(f, 0);
                (f.pos, f.facing, v.pos, v.facing) = k == 0 ? (new Vec2(-100, 0), 1, new Vec2(-60, 0), -1) :
                    k == 1 ? (new Vec2(-100, -200), 1, new Vec2(-60, -245), -1) : (new Vec2(-250, -290), 1, new Vec2(-50, -330), -1);
                comboStep = 0;
            }
            if (k == 1) { i.grab = t == 4; return; }
            if (k == 2 && t == 4) (i.smash, comboStep) = (true, 1);  // a long blink, then the slam from high
            else if (k == 0 && t == 20) (i.smash, i.stick) = (true, new Vec2(0, -1));
            else if (comboStep == 0 && f.move == MoveId.USmash && f.landedHit && f.moveFrame >= 16) (i.smash, comboStep) = (true, 1);
            else if (comboStep == 1 && f.move == MoveId.UAir && f.landedHit && f.moveFrame >= 12) (i.smash, i.stick, comboStep) = (true, new Vec2(0, 1), 2);
        }

        // The results screen's stats (app.hpp): orbs each fighter broke, its biggest blow in %, the fight's length from « GO ».
        int goFrame = -1;
        readonly int[] orbs = new int[4];
        readonly float[] bestHit = new float[4], gained = new float[4];
        public int OrbsBroken(int id) => id >= 0 && id < 4 ? orbs[id] : 0;
        public float BestHit(int id) => id >= 0 && id < 4 ? bestHit[id] : 0.0f;
        public int FightFrames => goFrame < 0 ? 0 : m.frame - goFrame;

        // match_screen.cpp trackCallouts
        void TrackCallouts()
        {
            foreach (var f in m.fighters) if (f.id < 4) gained[f.id] = f.percent - seenPercent[f.id];
            TrackPops(m, seenPercent, popValue, popAge);
            foreach (var e in m.events)
            {
                if (e.type == EvType.Go && goFrame < 0) goFrame = m.frame;
                if (e.type == EvType.OrbBreak && e.a >= 0 && e.a < 4) ++orbs[e.a];
                if (e.type == EvType.Hit && e.a >= 0 && e.a < 4 && e.b >= 0 && e.b < 4 && e.a != e.b)
                    bestHit[e.a] = MathF.Max(bestHit[e.a], gained[e.b]);  // e.strength is the knockback, not the damage
            }
            foreach (var e in m.events)
            {
                if (e.type != EvType.UltReady || e.a < 0 || e.a >= m.fighters.Count) continue;
                GameEvent orb = null;  // won by breaking the Clash Orb: its spark flies to the winner first
                foreach (var o in m.events) if (o.type == EvType.OrbBreak && o.a == e.a) orb = o;
                if (orb != null) { starFrom = orb.pos; starTo = e.a; starT = 0; }
                else aura.Burst(m.fighters[e.a], fx);
            }
            if (starTo >= 0 && ++starT >= 36)  // there: the ultimate's burst
            {
                if (m.fighters[starTo].Active()) aura.Burst(m.fighters[starTo], fx);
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
            Vector2 go = Render.GoShake(m), cut = m.cutT >= 0 ? Ui.Slam((float)((float)(m.cutT / 60.0f) - 0.6f)) : Vector2.zero;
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
        public void Draw()
        {
            ++shown;
            var cam = Camera();
            var gs = Settings.Current;
            Rl.BeginWorld(gs.WorldScale, gs.antiAlias == 1, gs.sharpness);  // the fight at Graphismes' size, the overlay at the frame's
            Render.DrawBackground(m.Stage(), camPos, false, time);
            Rl.BeginMode2D(cam);
            Render.LightBackdrop(m, cam);
            Render.DrawPlatforms(m);
            Render.LightArena(m, cam);  // the effects' light on the platforms, the shadows
            ArenaLayers.DrawWorld(m, time);
            Render.DrawOrb(m, time);
            aura.DrawDim();
            fx.DrawBack();
            drops.DrawBack(m, cam);
            // Grabbed fighters and victims are drawn late so they stay visible, then an armed attacker over them (the blade stays in sight), Fuyuri always; a final smash darkens the scene behind its user.
            int star = m.freezeTimer > 0 ? m.freezeOwner : -1;
            Render.DrawTwinRings(m);
            for (int pass = 0; pass < 3; ++pass)
                foreach (var f in m.fighters)
                {
                    bool late = f.state == FState.Hitstun || f.state == FState.Grabbed;
                    bool over = f.state == FState.Attack ? f.weapon >= 0 || f.def.hero == Hero.H02 : f.state == FState.Holding && f.def.hero == Hero.H02;
                    if (pass != (over ? 2 : late ? 1 : 0) || f.id == star) continue;
                    aura.Draw(f, m, false);
                    Render.DrawFighter(f, m, time, debug, aura.Light(f));
                    aura.Draw(f, m, true);
                }
            if (star >= 0)
            {
                float k = (float)(MathF.Min(1.0f, (30 - m.freezeTimer) / 8.0f) * MathF.Min(1.0f, m.freezeTimer / 6.0f));
                Rl.DrawRectangle(-5000, -5000, 10000, 10000, Rl.WithAlpha(Rl.BLACK, 0.6f * k));
                Render.DrawFighter(m.fighters[star], m, time, debug);
            }
            Render.DrawBeams(m);
            Render.DrawProjectiles(m, time);
            fx.DrawImpacts();
            drops.DrawFront(m);
            if (debug)  // F1: the blast zone, the platforms and the ledges
            {
                var b = m.Stage().blast;
                Rl.DrawRectangleLinesEx(b.x, b.y, b.w, b.h, 4, Rl.RED);
                foreach (var p in m.platforms) Rl.DrawRectangleLinesEx(p.rect.x, p.rect.y, p.rect.w, p.rect.h, 2, Rl.SKYBLUE);
                for (int l = 0; l < m.LedgeCount(); ++l)
                    if (m.LedgeValid(l)) Rl.DrawCircleV(new Vector2(m.LedgePoint(l).x, m.LedgePoint(l).y), 6, Rl.ORANGE);
            }
            Rl.EndMode2D();
            ArenaLayers.DrawFront(m.Stage().theme, camPos, time);
            fx.DrawScreen(cam);
            Rl.EndWorld();
            Rl.BeginMode2D(cam);
            Render.DrawFighterTags(m);
            DrawCallouts();
            Rl.EndMode2D();
            Render.DrawOffscreenBubbles(m, cam, time);
            drops.DrawPrompts(m, cam, f => f.cpu || (online != null && f.port != online.Port) ? -1 : Controls.PortDevice(f.port));
            Render.DrawHud(m, fx.hudHit, time);
            if (!paused) Render.DrawCountdown(m, shown / 60.0f);
            DrawUltCutIn();
            if (m.finished) DrawGame();  // shortcut: shown in every fight, until attract mode (which skips it) comes with the menus (P4)
            if (leaveAsk > 0 && !m.finished)
            {
                string ask = (Controls.PadPrompts() ? "START" : "ÉCHAP") + " encore une fois : quitter le combat";
                Common.DrawTextOutlined(ask, (Rl.kScreenW - Common.TextWidth(ask, 22)) * 0.5f, 84, 22, Rl.WHITE, Ui.kInk);
            }
            if (debug) Common.DrawTextOutlined("F1 : zones de coup", 10, Rl.kScreenH - 150, 16, Rl.WHITE, Ui.kInk);
            if (paused) DrawPause();
        }

        // drawUltCutIn: a final smash's cut-in, held kCutHold frames, then slid out in kCutOut.
        void DrawUltCutIn()
        {
            int c = m.cutT;
            if (c < 0 || c >= kCutHold + kCutOut || m.freezeOwner < 0 || m.freezeOwner >= m.fighters.Count) return;
            Fighter f = m.fighters[m.freezeOwner];
            var (fill, deep) = Ui.Flood(f.def.hero);
            float s = c / 60.0f, o = Ui.Seg((float)((c - kCutHold) / 60.0f), 0.0f, kCutOut / 60.0f, 0.7f, 0.0f, 0.2f, 1.0f), keep = 1.0f - o;
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Rl.WithAlpha(Ui.kNight, (float)(0.74f * Ui.Seg(s, 0.0f, 0.2f, 0.0f, 0.0f, 0.58f, 1.0f) * keep)));
            Vector2 sh = Ui.Slam(s - 0.6f);
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(sh.x, sh.y, 0.0f)));
            float inT = Ui.Seg(s, 0.14f, 0.48f, 0.7f, 0.0f, 0.2f, 1.0f);
            if (inT > 0.0f)  // the band, from the left
            {
                float bx = (float)(-1420.0f * (1.0f - inT) + 1420.0f * o), y = 196.0f;
                Rl.DrawRectangleRec(bx, y, 1280, 328, fill);
                Ui.SpeedFrame((int)(s * 24.0f), bx, y, 1280, 328, deep);
                Rl.DrawRectangleRec(bx, y, 1280, 14, deep);
                Rl.DrawRectangleRec(bx, y + 314, 1280, 14, deep);
                Rl.DrawRectangleRec(bx, y - 4, 1350, 4, Ui.kSilver);
                Rl.DrawRectangleRec(bx, y + 328, 1280, 4, Ui.kSilver);
            }
            float by = (float)(120.0f * (1.0f - Ui.Seg(s, 0.0f, 0.28f, 0.7f, 0.0f, 0.2f, 1.0f) * keep));
            float ww = Ui.BigWidth("ULTIME ", 92, Ui.Face.Wide), run = (float)((time / 9.0f) % 1.0f) * 3.0f * ww;
            for (int k = 0; k < 2; ++k)  // « ULTIME » running along two night bars
            {
                float y0 = k == 0 ? -by : 600.0f + by;
                Rl.DrawRectangleRec(0, y0, Rl.kScreenW, 120, Ui.kNight);
                Rl.BeginScissorMode(0, (int)MathF.Max(0.0f, y0), Rl.kScreenW, 120);
                for (int r = 0; r < 6; ++r)
                    Ui.BigHollow("ULTIME ", (k == 0 ? -run : run - 3.0f * ww) + r * ww, y0 + 14, 92, Ui.Face.Wide, 1.5f, Rl.WithAlpha(fill, 0.6f), 1.0f);
                Rl.EndScissorMode();
            }
            float up = (float)((s - 0.32f) / 0.5f);
            if (up > 0.0f)  // the fighter's side special, sliding in pixel-sharp at 4x
            {
                Hero h = f.def.hero;
                int anim = FighterArt.kSheetMove0 + MoveId.SSpecial;
                if (f.weapon == 0 && FighterArt.HasSheet(h, FighterArt.kSheetWeapon0 + MoveId.SSpecial)) anim = FighterArt.kSheetWeapon0 + MoveId.SSpecial;
                if (f.weapon == 1 && FighterArt.HasSheet(h, FighterArt.kSheetWeapon1 + MoveId.SSpecial)) anim = FighterArt.kSheetWeapon1 + MoveId.SSpecial;
                if (!FighterArt.HasSheet(h, anim)) anim = FighterArt.kSheetIdle;
                int n = FighterArt.SheetFrames(f.def, anim);
                if (n > 0)
                {
                    float k = Ui.Seg(up, 0.0f, 0.6f), dx = up < 0.6f ? -220.0f + 234.0f * k : 14.0f - 14.0f * Ui.Seg(up, 0.6f, 1.0f);
                    FighterArt.DrawClipPx(f.def, anim, Math.Min(4, n - 1), (float)(20.0f + dx + 1420.0f * o),
                                          (float)(690.0f - FighterArt.SheetHeight(f.def, anim) * 4.0f), 4.0f, k * keep);
                }
            }
            float ut = Ui.Seg(s, 0.52f, 0.88f, 0.2f, 0.8f, 0.2f, 1.0f), at = ut * keep;
            if (at > 0.0f)  // « J1  ULTIME · HAKUEN »
            {
                string tag = Render.Who(f), txt = "ULTIME · " + Common.Nick(f.def);
                float tw = (float)(Ui.CapsWidth(tag, 11, 0.08f) + 0.88f + 14.0f), xw = (float)(Ui.CapsWidth(txt, 13, 0.34f) + 4.42f);
                float x0 = (float)(1218.0f - xw - 12.0f - tw), cy = (float)(299.0f + 12.0f * (1.0f - ut));
                Rl.DrawRectangleRec(x0, cy - 11, tw, 22, Rl.WithAlpha(Ui.kNight, at));
                Ui.Caps(tag, x0 + 7, cy, 11, 0.08f, Rl.WithAlpha(Common.SlotColor(f), at));
                Ui.Caps(txt, x0 + tw + 12, cy, 13, 0.34f, Rl.WithAlpha(Ui.kNight, at));
            }
            if (s >= 0.5f) Ui.SwooshFrame((int)((s - 0.5f) * 24.0f), 370 + 1420.0f * o, 334, 900, 160, Rl.WithAlpha(deep, keep));
            float un = Ui.Seg(s, 0.6f, 1.05f), an = un * keep;
            if (an > 0.0f)  // the ultimate's name, fitted to 860 px (Fuyuri: 660, clear of the arm she holds out)
            {
                string nm = f.MoveDef(MoveId.FinalSmash).name.ToUpperInvariant();  // upperFr: the same for French names
                float em = 96.0f, room = f.def.hero == Hero.H02 ? 660.0f : 860.0f;
                while (em > 48.0f && Ui.BigWidth(nm, em, Ui.Face.Cond) > room) em -= 2.0f;
                float w = Ui.BigWidth(nm, em, Ui.Face.Cond);
                Ui.Big(nm, (float)(1224.0f - w + 60.0f * (1.0f - un) + 1420.0f * o), (float)(324.0f + (96.0f - em) * 0.42f), em, Ui.Face.Cond,
                       Rl.WithAlpha(Rl.WHITE, an), 0.84f, 0.0f, 0.0f, Ui.kNight);
            }
            float us = Ui.Seg(s, 0.7f, 1.06f, 0.2f, 0.8f, 0.2f, 1.0f), asub = us * keep;
            if (asub > 0.0f)  // the weapon it was won with
            {
                bool armed = f.weapon >= 0 && f.weapon < f.def.weapons.Length;
                string sub = (armed ? f.def.weapons[f.weapon].name : "Mains nues") + " · gagnée en brisant la Clash Orb";
                Common.DrawText(sub, 1218.0f - Common.TextWidth(sub, 15, FontKind.Body), (float)(420.0f + 12.0f * (1.0f - us)), 15,
                                Rl.WithAlpha(Ui.kNight, asub), FontKind.Body);
            }
            Rl.PopMatrix();
        }

        // « GAME » (2.33 s, cut at 1.45 s by the brush): the screen darkens, bars close in, the word slams.
        void DrawGame()
        {
            float u = (float)(endTimer / 60.0f / 2.33f), bar = 76.0f * Ui.Seg(u, 0.0f, 0.1f);
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Rl.WithAlpha(Ui.kNight, (float)(0.82f * Clampf((float)((u - 0.25f) / 0.02f), 0.0f, 1.0f))));
            Rl.DrawRectangleRec(0, 0, Rl.kScreenW, bar, Ui.kNight);
            Rl.DrawRectangleRec(0, Rl.kScreenH - bar, Rl.kScreenW, bar, Ui.kNight);
            if (u < 0.26f) return;
            float sc = u < 0.32f ? 1.7f - 0.73f * Ui.Seg(u, 0.26f, 0.32f) : u < 0.37f ? 0.97f + 0.04f * Ui.Seg(u, 0.32f, 0.37f) : 1.01f - 0.01f * Ui.Seg(u, 0.37f, 0.46f);
            float split = u < 0.32f ? 44.0f - 28.0f * Ui.Seg(u, 0.26f, 0.32f) : 16.0f - 6.0f * Ui.Seg(u, 0.32f, 0.46f);
            Ui.Scaled(sc, 640, 350, () => Ui.Choc("GAME", 640, 250, 200, split, Ui.Seg(u, 0.26f, 0.32f), 5.0f, Ui.Face.Wide, 1.0f, 0.04f));
            float l = 700.0f * Ui.Seg(u, 0.32f, 0.46f);
            Rl.DrawRectangleRec(640 - l * 0.5f, 470, l, 4, Ui.kSilver);
        }

        // match_screen.cpp drawCallouts: « +14 % » over a hit fighter, the Clash Orb's spark flying to its winner.
        void DrawCallouts()
        {
            if (m.freezeTimer > 0) return;  // not over an ultimate's cinematic
            foreach (var f in m.fighters)
            {
                if (!f.Active() || f.state == FState.Grabbed) continue;
                int i = f.id;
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
                Vec2 to = f.Center(), mid = (starFrom + to) * 0.5f + new Vec2(0.0f, -140.0f);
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
