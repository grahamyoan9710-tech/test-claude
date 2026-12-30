using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Ui;

namespace ClashHorizon.Game
{
    // render_hud.cpp: the fighters' cards, the off-screen bubbles and the countdown.
    public static partial class Render
    {
        // "GO!" slams the camera as the fight starts.
        public static Vector2 GoShake(Match m) => m.countdown > 0 ? Vector2.zero : Ui.Slam((float)((m.frame - 200) / 60.0f));

        // Exo 2 outlined 3 px all round in night (the mock-up's eight text-shadows).
        static void ExoOut(string s, float x, float baseY, float em, Color32 c, float a)
        {
            for (int i = 0; i < 8; ++i)
                Exo(s, x + 3.0f * MathF.Cos(i * MathF.PI / 4), baseY + 3.0f * MathF.Sin(i * MathF.PI / 4), em, Rl.WithAlpha(kNight, a));
            Exo(s, x, baseY, em, Rl.WithAlpha(c, a));
        }

        // Small condensed capitals (Archivo 62 %), the top of their line box (line-height .84) at `top`.
        static float CondWidth(string s, float em, float ls) => Rl.MeasureTextEx(Common.GameFont(FontKind.Title), s, 1.088f * em, ls * em).x;
        static void Cond(string s, float x, float top, float em, float ls, Color32 c) =>
            Rl.DrawTextEx(Common.GameFont(FontKind.Title), s, new Vector2(x, top + (0.84f - 1.088f) * 0.5f * em), 1.088f * em, ls * em, c);

        // The damage warms up as in Smash: white, then yellow, orange, red and a deep red.
        static Color32 Heat(float p) => p < 30 ? Rl.WHITE : p < 60 ? new Color32(255, 233, 168, 255) : p < 100 ? new Color32(255, 179, 107, 255)
                                      : p < 150 ? new Color32(255, 107, 74, 255) : new Color32(229, 35, 58, 255);

        // The Clash Orb's banner, top centre, while it is in play: the orb, when it leaves (its life is the Couronne round it).
        static void OrbBanner(Match m, float time)
        {
            var o = m.orb;
            if (!o.active) return;
            const float w = 236.0f, h = 46.0f, y = 14.0f;
            float x = (Rl.kScreenW - w) * 0.5f;
            Rl.DrawRectangleRec(x, y, w, h, Rl.WithAlpha(kNight, 0.82f));
            DrawClashOrb(new Vector2(x + 27, y + h * 0.5f), 9.5f, time, 1);
            Caps("CLASH ORB", x + 54, y + 14, 11, 0.2f, kSilver);
            int left = Math.Max(1, (o.life + 59) / 60);
            Common.DrawText($"part dans {left} s", x + 54, Common.CapsY(y + 31, 13, FontKind.Body), 13, kMist, FontKind.Body);
        }

        // "ULTIME PRÊT": Éclat with night capitals, a rim breathing out of it; returns its left edge.
        static float UltBadge(float right, float bottom, float time)
        {
            float w = CapsWidth("ULTIME PRÊT", 11, 0.14f) + 20.0f, x = right - w, y = bottom - 22;
            float k = 0.5f - 0.5f * MathF.Cos(time * 2.0f * MathF.PI / 1.4f), g = 2.0f + 4.0f * k;
            Rl.DrawRectangleLinesEx(x - g, y - g, w + 2 * g, 22 + 2 * g, 2.0f, Rl.WithAlpha(kBlue, 0.6f * (1.0f - k)));
            Rl.DrawRectangleRec(x, y, w, 22, kBlue);
            Caps("ULTIME PRÊT", x + 10, y + 11, 11, 0.14f, kNight);
            return x;
        }

        static readonly Color32 kUltEmpty = new Color32(40, 44, 58, 255), kUltPale = new Color32(200, 245, 255, 255);

        static void Fan(Vector2[] q, Color32 c)
        {
            for (int i = 1; i + 1 < q.Length; ++i) Rl.DrawTriangle(q[0], q[i], q[i + 1], c);
        }

        // A convex polygon grown by d with mitred corners, bevelled past SVG's miter limit 4 (the board's outline and blur).
        static Vector2[] Mitre(Vector2[] q, float d)
        {
            int n = q.Length;
            float area = 0.0f;
            for (int i = 0; i < n; ++i) area += q[i].x * q[(i + 1) % n].y - q[(i + 1) % n].x * q[i].y;
            float s = area > 0.0f ? 1.0f : -1.0f;
            Vector2 Normal(Vector2 e) => new Vector2(e.y, -e.x).normalized * s;
            var o = new Vector2[n];
            for (int i = 0; i < n; ++i)
            {
                Vector2 n0 = Normal(q[i] - q[(i + n - 1) % n]), n1 = Normal(q[(i + 1) % n] - q[i]);
                Vector2 m = (n0 + n1) * (d / (1.0f + Vector2.Dot(n0, n1)));
                o[i] = q[i] + (m.magnitude > 4.0f * d ? m.normalized * d : m);
            }
            return o;
        }

        // The part of a convex polygon below the line y.
        static Vector2[] Below(Vector2[] q, float y)
        {
            var o = new System.Collections.Generic.List<Vector2>(6);
            for (int i = 0; i < q.Length; ++i)
            {
                Vector2 p = q[i], nx = q[(i + 1) % q.Length];
                if (p.y >= y) o.Add(p);
                if ((p.y >= y) != (nx.y >= y)) o.Add(Vector2.Lerp(p, nx, (y - p.y) / (nx.y - p.y)));
            }
            return o.ToArray();
        }

        // Cut i of the ultimate meter: 13 px wide, 9 + 2i tall, leaning 30°, standing on T + 134.
        static Vector2[] UltCut(int i, float L, float T, float dx = 0.0f)
        {
            float x = L + 34 + i * 21 + dx, b = T + 134, h = 9 + i * 2.0f, lean = h * 0.57735f;
            return new[] { new Vector2(x, b), new Vector2(x + 13, b), new Vector2(x + 13 + lean, b - h + 3), new Vector2(x + lean + 3, b - h) };
        }

        // The ultimate meter (HUD board C1 « Oblique »): ten blade cuts under the name, short to tall, each filling from the
        // bottom behind a white edge. Full, they burn white over two afterimages and one big slash cuts through them all.
        static void UltBar(Fighter f, float L, float T, float a)
        {
            Color32 A(Color32 c, float k = 1.0f) => Rl.WithAlpha(c, k * a);
            if (!f.finalSmash)
            {
                float n = f.ult / Fighter.kUltMax * 10.0f;
                for (int i = 0; i < 10; ++i)
                {
                    var c = UltCut(i, L, T);
                    Fan(Mitre(c, 1.5f), A(kNight));
                    Fan(c, A(kUltEmpty));
                    float k = Math.Clamp(n - i, 0.0f, 1.0f), h = (9 + i * 2.0f) * k, y = T + 134 - h;
                    if (k <= 0.0f) continue;
                    Fan(Below(c, y), A(kBlue));
                    if (k < 1.0f) Rl.DrawLineEx(new Vector2(c[0].x + h * 0.57735f, y), new Vector2(c[0].x + 13 + h * 0.57735f, y), 2.2f, A(Rl.WHITE));
                }
                return;
            }
            Vector2 P(float x, float y) => new Vector2(L + x, T + y);
            var blade = new[] { P(14, 150), P(24, 146), P(272, 92), P(264, 97) };
            for (int g = 0; g < 2; ++g)
                for (int i = 0; i < 10; ++i) Fan(UltCut(i, L, T, g == 0 ? -26 : -14), A(kBlue, g == 0 ? 0.16f : 0.32f));
            var was = Rl.CurrentBlend;  // the board's 3.2 px blur: grown copies added on
            Rl.BeginBlendMode(Rl.Blend.Additive);
            for (int i = 0; i <= 10; ++i)
                for (int r = 1; r <= 3; ++r) Fan(Mitre(i < 10 ? UltCut(i, L, T) : blade, 2.5f * r), A(kBlue, 0.14f));
            Rl.BeginBlendMode(was);
            Color32 Burn(float y)
            {
                float t = Math.Clamp((y - T - 104) / 30.0f, 0.0f, 1.0f);
                return A(t < 0.5f ? Color32.Lerp(Rl.WHITE, kUltPale, t * 2) : Color32.Lerp(kUltPale, kBlue, t * 2 - 1));
            }
            for (int i = 0; i < 10; ++i)
            {
                var c = UltCut(i, L, T);
                Fan(Mitre(c, 1.5f), A(kNight));
                Rl.Quad4(c[0], c[1], c[2], c[3], Burn(c[0].y), Burn(c[1].y), Burn(c[2].y), Burn(c[3].y));
            }
            Fan(Mitre(blade, 1.5f), A(kNight));
            Fan(blade, A(kBlue));
            Rl.DrawLineEx(P(22, 147.5f), P(268, 94), 1.8f, A(Rl.WHITE));
            Vector2 sc = P(270, 93);
            float sr = 13.0f, q = sr * 0.2f;
            Vector2[] st = { sc + new Vector2(0, -sr), sc + new Vector2(q, -q), sc + new Vector2(sr, 0), sc + new Vector2(q, q),
                             sc + new Vector2(0, sr), sc + new Vector2(-q, q), sc + new Vector2(-sr, 0), sc + new Vector2(-q, -q) };
            for (int i = 0; i < 8; ++i) Rl.DrawTriangle(sc, st[i], st[(i + 1) % 8], A(Rl.WHITE));
        }

        static readonly Vector2[] kJolt ={ new Vector2(6, -3), new Vector2(-5, 2), new Vector2(4, 1), new Vector2(-2, -1), new Vector2(0, 0) };
        static readonly float[] kBand1 = { 14, -6, 8 }, kBand2 = { -10, 9, -4 };

        // One card, 260 x 112 from (L, T), `a` its entrance. The square leans 12° about its middle (46, 60): its lower half
        // deeper, a light rim inside the upper one, night around. The bust is the pixel portrait, cut at the square's foot.
        static void FighterCard(Match m, Fighter f, float L, float T, float a, int hitAge, float time)
        {
            bool dead = f.eliminated, grey = f.cpu && !f.inTeam;
            Color32 pc = grey ? new Color32(163, 167, 175, 255) : Common.SlotColor(f);
            Color32 sq = dead ? kDim : pc, line = dead ? kDim : grey ? kCpuTag : pc;

            Vector2 P(float x, float y) => new Vector2(L + x + kLean * (60.0f - y), T + y);
            void QuadP(float x0, float y0, float x1, float y1, Color32 c, float k = 1.0f) =>
                Rl.Quad(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1), Rl.WithAlpha(c, k * a));
            QuadP(8, 22, 84, 98, kNight);
            QuadP(10, 24, 82, 96, sq);
            QuadP(10, 24, 82, 25, Rl.WHITE, 0.35f);
            QuadP(10, 25, 11, 60, Rl.WHITE, 0.35f);
            QuadP(81, 25, 82, 60, Rl.WHITE, 0.35f);
            QuadP(10, 60, 82, 96, Common.MixColor(sq, kNight, 0.42f));
            var pic = StageArt.Picture(f.def.id + "_portrait");
            if (pic != null)
            {
                bool roomy = f.def.id is "h01" or "h02" or "h03";  // their portraits leave room around them: drawn larger
                float s = (roomy ? 140.0f : 101.0f) / 240.0f;
                Rl.BeginScissorMode((int)(L - 4), (int)(T - 26), 100, 122);
                Rl.DrawTexturePro(pic, new UnityEngine.Rect(0, 0, pic.width, pic.height),
                                  new UnityEngine.Rect(L + (roomy ? -7.0f : -11.0f), T + (roomy ? -34.0f : -26.0f), pic.width * s, pic.height * s),
                                  Rl.WithAlpha(dead ? new Color32(120, 124, 140, 255) : Rl.WHITE, a));
                Rl.EndScissorMode();
            }

            // The stocks: silver dots ringed with night, a lost one hollow
            if (!dead && (!m.cfg.training || m.trainFight))
            {
                int total = Math.Max(m.cfg.stocks, f.stocks), shown = Math.Min(total, 5);
                for (int i = 0; i < shown; ++i)
                {
                    var c = new Vector2(L + 102.5f + i * 14.0f, T + 12.5f);
                    if (i < f.stocks)
                    {
                        Rl.DrawCircleV(c, 6.0f, Rl.WithAlpha(kNight, a));
                        Rl.DrawCircleV(c, 4.5f, Rl.WithAlpha(kSilver, a));
                    }
                    else
                    {
                        Rl.DrawRing(c, 3.0f, 4.5f, 0, 360, 24, Rl.WithAlpha(kSilver, 0.45f * a));
                    }
                }
                if (total > 5) Cond("×" + f.stocks, L + 98 + 5 * 14.0f, T + 6, 15, 0.06f, Rl.WithAlpha(kSilver, a));
            }

            // The damage (60 px, its line box at 22): hit, it jolts, its red and blue copies split off and two bands of it jump
            float baseY = T + 75.94f, nx = L + 96.0f;
            if (dead)
            {
                ExoOut("K.O.", nx, baseY, 44, kDim, a);
            }
            else
            {
                string pct = ((int)f.percent).ToString();
                Color32 col = Heat(f.percent);
                float s = hitAge / 60.0f, nw = ExoWidth(pct, 60);
                Vector2 j = Vector2.zero;
                if (s < 0.256f)
                {
                    int k = Math.Min(3, (int)(s / 0.064f));
                    j = Vector2.LerpUnclamped(kJolt[k], kJolt[k + 1], s / 0.064f - k);
                }
                void Number(float dx, Color32 c, bool outlined, float k = 1.0f)
                {
                    float x = nx + j.x + dx, b = baseY + j.y;
                    if (outlined)
                    {
                        ExoOut(pct, x, b, 60, c, a);
                        ExoOut("%", x + nw + 2, b, 27, c, a);
                    }
                    else
                    {
                        Exo(pct, x, b, 60, Rl.WithAlpha(c, k * a));
                        Exo("%", x + nw + 2, b, 27, Rl.WithAlpha(c, k * a));
                    }
                }
                if (s < 0.288f)
                {
                    float sp = s < 0.096f ? 9.0f : s < 0.192f ? 6.0f : 3.0f;
                    Number(-sp, kSplitR, false, 0.85f);
                    Number(sp, kSplitB, false, 0.85f);
                }
                Number(0, col, true);
                if (s < 0.224f)
                {
                    int st = s < 0.064f ? 0 : s < 0.128f ? 1 : 2;
                    float top = T + 22 + j.y;
                    Rl.BeginScissorMode((int)(L + 60), (int)(top + 10.8f), 200, (int)14.4f);
                    Number(kBand1[st], col, true);
                    Rl.EndScissorMode();
                    Rl.BeginScissorMode((int)(L + 60), (int)(top + 36.0f), 200, (int)14.4f);
                    Number(kBand2[st], col, true);
                    Rl.EndScissorMode();
                }
            }

            // The name on a night strip topped with the player's colour
            Rl.DrawRectangleRec(L + 58, T + 88, 190, 20, Rl.WithAlpha(kNight, 0.78f * a));
            Rl.DrawRectangleRec(L + 58, T + 88, 190, 2, Rl.WithAlpha(line, a));
            string nick = Common.Nick(f.def);
            float em = 15.0f;
            while (em > 10.0f && CondWidth(nick, em, 0.06f) > 144.0f) em -= 0.5f;
            Cond(nick, L + 98, T + 98 - 0.42f * em, em, 0.06f, Rl.WithAlpha(dead ? kDim : kSilver, a));
            if (!dead) UltBar(f, L, T, a);

            // The weapons taken, top right (the one in hand first, rimmed); its special's cooldown over it
            float wx = L + 248;
            if (!dead)
                for (int ws = 0; ws < 2; ++ws)
                {
                    int slot = ws == 0 ? f.weapon : f.weapon ^ 1;
                    if (slot < 0 || ((f.weapons >> slot) & 1) == 0) continue;
                    float bx = wx - 26, by = T + 1;
                    Rl.DrawRectangleRec(bx, by, 26, 26, Rl.WithAlpha(kNight, (ws == 0 ? 0.78f : 0.5f) * a));
                    if (ws == 0) Rl.DrawRectangleLinesEx(bx, by, 26, 26, 1.5f, Rl.WithAlpha(line, a));
                    DrawWeaponIcon(f.def, slot, new Vector2(bx + 13, by + 13), 20.0f, (ws == 0 ? 1.0f : 0.45f) * a);
                    var sp = f.MoveDef(MoveId.NSpecial);
                    if (ws == 0 && sp.cooldown > 0 && f.moveCooldown[MoveId.NSpecial] > 0)  // its special recharging
                    {
                        Rl.DrawRectangleRec(bx, by, 26, 26, Rl.WithAlpha(kNight, 0.65f * a));
                        string sec = ((f.moveCooldown[MoveId.NSpecial] + 59) / 60).ToString();
                        Common.DrawText(sec, bx + (26 - Common.TextWidth(sec, 14, FontKind.Body)) * 0.5f, Common.CapsY(by + 13, 14, FontKind.Body), 14,
                                        Rl.WithAlpha(kSilver, a), FontKind.Body);
                    }
                    else if (ws == 0 && sp.charges > 1 && f.moveUses[MoveId.NSpecial] > 0)  // uses left in a row
                    {
                        string uses = (sp.charges - f.moveUses[MoveId.NSpecial]).ToString();
                        Common.DrawText(uses, bx + 26 - Common.TextWidth(uses, 11, FontKind.Body) - 2, Common.CapsY(by + 26 - 7, 11, FontKind.Body), 11,
                                        Rl.WithAlpha(kSilver, a), FontKind.Body);
                    }
                    wx -= 30;
                }

            // The Clash Orb's prize, over the card: the badge, and the button that unleashes it
            if (f.finalSmash && !dead)
            {
                float bl = UltBadge(L + 248, T - 4, time) - 6;
                if (!f.cpu)
                {
                    int dev = Controls.PortDevice(f.port);
                    Ui.ActionPrompt(dev, Controls.Action.Ultimate, bl - Ui.ActionPromptWidth(dev, Controls.Action.Ultimate, 20), T - 25, 20, true);
                }
            }
        }

        // The cards along the bottom; hitAge is the frames since each port's card took a hit.
        public static void DrawHud(Match m, int[] hitAge, float time)
        {
            OrbBanner(m, time);
            int n = m.fighters.Count, i = 0;
            float gap = n <= 2 ? 88.0f : n == 3 ? 24.0f : 12.0f;
            float x = (Rl.kScreenW - (n * 260.0f + (n - 1) * gap)) * 0.5f + 20.0f;
            foreach (var f in m.fighters)
            {
                // They rise as GO lands, one after the other
                float e = Seg((m.frame - 215.0f - 6.0f * i++) / 60.0f, 0.0f, 0.5f);
                if (e > 0.0f) FighterCard(m, f, x, 578.0f /* 8 px up: room for the ult meter */ + 40.0f * (1.0f - e), e, hitAge[f.id & 3], time);
                x += 260.0f + gap;
            }
        }

        // A bubble on the edge, pointing at the fighter out of sight: the fighter in it, who it is and how far.
        public static void DrawOffscreenBubbles(Match m, Rl.Camera2D cam, float time)
        {
            const float margin = 56.0f, bottom = 540.0f;  // clear of the cards
            foreach (var f in m.fighters)
            {
                if (!f.Active()) continue;
                Vec2 fc = f.Center();
                Vector2 sp = Rl.GetWorldToScreen2D(new Vector2(fc.x, fc.y), cam);
                if (sp.x > -10 && sp.x < Rl.kScreenW + 10 && sp.y > -10 && sp.y < Rl.kScreenH + 10) continue;
                var b = new Vector2(Math.Clamp(sp.x, margin, Rl.kScreenW - margin), Math.Clamp(sp.y, margin, bottom));
                Color32 pc = Common.SlotColor(f);
                Vector2 dir = (sp - b).normalized, perp = new Vector2(-dir.y, dir.x);
                Rl.DrawTriangle(b + dir * 35.0f + perp * 9.0f, b + dir * 49.0f, b + dir * 35.0f - perp * 9.0f, pc);
                Rl.DrawCircleV(b, 37, pc);
                Rl.DrawCircleV(b, 33, Rl.WithAlpha(kNight, 0.92f));
                float scale = 52.0f / f.def.height;
                FighterArt.DrawCharacter(f.def, Pose.ComputePose(f, m, time), new Vec2(b.x, b.y + f.def.height * scale * 0.5f), f.facing,
                                         scale, 1.0f, Rl.WHITE, f.flash > 0 ? 0.5f : 0.0f, time);
                int metres = (int)((sp - b).magnitude / 30.0f);
                string who = f.cpu ? (metres > 0 ? $"CPU · {metres} m" : "CPU") : metres > 0 ? $"J{f.port + 1} · {metres} m" : $"J{f.port + 1}";
                float ww = Common.TextWidth(who, 14, FontKind.Title);
                Common.DrawTextOutlined(who, b.x - ww * 0.5f, Common.CapsY(b.y + 49, 14, FontKind.Title), 14, Rl.WHITE, kNight, 2.0f, FontKind.Title);
            }
        }

        public static void DrawCountdown(Match m, float shown)
        {
            Vector2 sh = GoShake(m);
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(sh.x, sh.y, 0)));
            // « PRÊTS ? » over its rule, from the moment the fight shows (still under the choc), gone as 3 lands
            if (m.countdown > 180)
            {
                float inK = Seg(shown, 0.0f, 0.216f);
                float outK = MathF.Max(Seg(shown, 0.576f, 0.72f), Math.Clamp((188.0f - m.countdown) / 8.0f, 0.0f, 1.0f));
                float a = inK * (1.0f - outK);
                if (a > 0.0f)
                {
                    float ls = 0.5f - 0.28f * inK, w = BigWidth("PRÊTS ?", 62, Face.Wide, ls);
                    Big("PRÊTS ?", 640.0f - w * 0.5f, 300, 62, Face.Wide, Rl.WithAlpha(Rl.WHITE, a), 1.088f, ls, 2.0f, Rl.WithAlpha(kNight, a));
                    Rl.DrawRectangleRec(640.0f - 250.0f * inK, 384, 500.0f * inK, 3, Rl.WithAlpha(kSilver, a));
                }
            }
            // 3, 2, 1: J1's red, J2's blue, then silver, each slab sliding in from the left and on to the right. The mock-up's
            // 0.45 s held for the game's second: the landing and the leaving keep their pace.
            if (m.countdown > 0 && m.countdown <= 180)
            {
                int n = (m.countdown + 59) / 60;
                float s = ((180 - m.countdown) % 60) / 60.0f;
                float arrive = Seg(s, 0.0f, 0.081f), leave = Seg(s, 0.901f, 1.0f);
                float dx = s < 0.081f ? -300.0f * (1.0f - arrive) : 140.0f * leave;
                Lean(546 + dx, 886 + dx, Rl.WithAlpha(n == 3 ? kSplitR : n == 2 ? kSplitB : kSilver, 1.0f - leave));
                float sc = s < 0.081f ? 1.6f - 0.6f * arrive : s < 0.901f ? 1.0f - 0.02f * Seg(s, 0.081f, 0.901f) : 0.98f - 0.08f * leave;
                float al = s < 0.901f ? arrive : 1.0f - leave, split = 34.0f - 26.0f * Seg(s, 0.0f, 0.351f);
                string num = n == 3 ? "3" : n == 2 ? "2" : "1";
                Scaled(sc, 640, 356, () => Choc(num, 640, 206, 300, split, al));
            }
            // GO: the red and the blue halves meet on the blade and part, the word torn between them
            float g = (m.frame - 200) / 60.0f;
            if (m.countdown <= 0 && g >= 0.0f && g < 0.9f)
            {
                float u = g / 0.9f;
                float a = 0.92f * (1.0f - Seg(u, 0.30f, 0.62f));
                float off = u < 0.14f ? 720.0f * (1.0f - Seg(u, 0.0f, 0.14f)) : 120.0f * Seg(u, 0.30f, 0.62f);
                Lean(-400 - off, 716 - off, Rl.WithAlpha(kSplitR, a));
                Lean(716 + off, 1700 + off, Rl.WithAlpha(kSplitB, a));
                float sc = u < 0.12f ? 1.9f - 0.93f * Seg(u, 0.0f, 0.12f) : u < 0.24f ? 0.97f + 0.05f * Seg(u, 0.12f, 0.24f)
                         : u < 0.72f ? 1.02f + 0.01f * Seg(u, 0.24f, 0.72f) : 1.03f + 0.11f * Seg(u, 0.72f, 1.0f);
                float al = u < 0.12f ? Seg(u, 0.0f, 0.12f) : u < 0.72f ? 1.0f : 1.0f - Seg(u, 0.72f, 1.0f);
                float split = u < 0.12f ? 48.0f - 32.0f * Seg(u, 0.0f, 0.12f) : 16.0f - 6.0f * Seg(u, 0.12f, 0.72f);
                Scaled(sc, 640, 346, () => Choc("GO !", 640, 226, 240, split, al));
            }
            Rl.PopMatrix();
        }
    }
}
