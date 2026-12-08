using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Common;

namespace ClashHorizon.Game
{
    // screen_versus.cpp « Prestige », between the arena and the fight: each side in its fighter's flat colour, his name
    // scrolling tone on tone in it, the two meeting on one white blade; the fighters face to face (x4), their names on
    // plates of their deep colour, VS slammed on a night plate; where and how along the bottom.
    public sealed class VersusScreen
    {
        public const int kFrames = 165;  // then the fight; ENTRÉE skips it after 24 frames
        static readonly float[] kShakeT = { 0.0f, 0.18f, 0.36f, 0.56f, 1.0f };
        static readonly Vector2[] kShakeV = { new Vector2(-10, 5), new Vector2(8, -6), new Vector2(-5, 4), new Vector2(3, -2), Vector2.zero };
        readonly Match m;
        readonly List<Fighter>[] side = { new List<Fighter>(), new List<Fighter>() };
        int frames;

        public VersusScreen(Match m)
        {
            this.m = m;
            int shown = 0;  // a team battle: red against blue; otherwise one on the left, the next on the right...
            foreach (var f in m.fighters) side[m.cfg.teams ? (f.team & 1) : shown++ % 2].Add(f);
        }

        // true once the fight starts
        public bool Update(Controls.MenuNav nav) => ++frames >= kFrames || (frames > 24 && (nav.confirm || nav.start));

        static Vector2 V(float x, float y) => new Vector2(x, y);

        public void Draw(float t)
        {
            float sec = frames / 60.0f, kl = Ui.kLean;
            float In(float delay, float len, float x1 = 0.2f, float y1 = 0.9f, float x2 = 0.1f) => Ui.Seg(sec, delay, delay + len, x1, y1, x2);
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);

            Vector2 sh = Vector2.zero;  // the shake as VS lands
            if (sec >= 0.85f && sec < 1.3f)
            {
                float u = (sec - 0.85f) / 0.45f;
                for (int k = 0; k + 1 < kShakeT.Length; ++k)
                    if (u >= kShakeT[k] && u < kShakeT[k + 1]) sh = Vector2.Lerp(kShakeV[k], kShakeV[k + 1], (u - kShakeT[k]) / (kShakeT[k + 1] - kShakeT[k]));
            }
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(sh.x, sh.y, 0.0f)));

            // each side's colour slides in, its name scrolling in it, outlined tone on tone
            for (int k = 0; k < 2; ++k)
            {
                bool L = k == 0;
                Fighter lead = side[k].Count > 0 ? side[k][0] : null;
                var (fill, deep) = lead != null ? Ui.Flood(lead.def.hero) : (Ui.kDim, Ui.kNight);
                float ox = (L ? -760.0f : 760.0f) * (1.0f - In(0.0f, 0.36f, 0.7f, 0.0f, 0.2f));
                Ui.Lean(L ? -400 + ox : 836 + ox, L ? 596 + ox : 1700 + ox, fill);
                if (lead != null)
                {
                    string word = Nick(lead.def) + " ";
                    float ww = Ui.BigWidth(word, 300, Ui.Face.Cond);
                    // shortcut: a square clip where the blade meets the rows (y 40-582), the deep band hides the rest
                    if (L) Rl.BeginScissorMode(0, 0, (int)(713 - kl * 582 + ox), Rl.kScreenH);
                    else Rl.BeginScissorMode((int)(719 - kl * 40 + ox), 0, Rl.kScreenW, Rl.kScreenH);
                    for (int row = 0; row < 2; ++row)
                    {
                        bool back = (row == 0) != L;  // left: the top row runs left, the bottom one right; mirrored on the right
                        float off = (t / (row == 0 ? 30.0f : 40.0f) % 1.0f) * 3.0f * ww, x0 = back ? -3.0f * ww + off : -off;
                        for (int r = 0; r < 6; ++r)
                            Ui.Big(word, x0 + r * ww + ox, row == 0 ? 40.0f : 330.0f, 300, Ui.Face.Cond, fill, 0.84f, 0.0f, 2.0f, Rl.WithAlpha(Ui.kNight, 0.18f));
                    }
                    Rl.EndScissorMode();
                }
                Ui.Lean(L ? 596 + ox : 719 + ox, L ? 713 + ox : 836 + ox, deep);
            }
            if (sec >= 0.3f)  // the blade, growing from its middle
            {
                float g = In(0.3f, 0.3f), h = 360.0f * g;
                Rl.Quad(V(713 - kl * (360 - h), 360 - h), V(719 - kl * (360 - h), 360 - h), V(719 - kl * (360 + h), 360 + h),
                        V(713 - kl * (360 + h), 360 + h), Rl.WithAlpha(Ui.kSilver, g));
            }

            // the fighters face to face in their own pixel art (x4); the second of a side smaller, behind
            for (int k = 0; k < 2; ++k)
            {
                bool L = k == 0;
                float a = In(0.32f, 0.55f), dx = (L ? -140.0f : 140.0f) * (1.0f - a);
                for (int i = Math.Min(1, side[k].Count - 1); i >= 0; --i)
                {
                    CharacterDef d = side[k][i].def;
                    if (!FighterArt.ClipInfo(d, FighterArt.kSheetIdle, out _, out float fw, out _, out _)) continue;
                    float sc = i == 0 ? 4.0f : 3.0f, back = i == 0 ? 0.0f : 170.0f;
                    TitleScreen.Figure(d, t + i * 0.37f, (L ? 60.0f - back : 1244.0f - fw * sc + back) + dx, Rl.kScreenH, sc, !L, a);
                }
            }

            // who fights: player and number, then the name on a plate of his deep colour (its edge cut like the blade)
            for (int k = 0; k < 2; ++k)
            {
                if (side[k].Count == 0) continue;
                bool R = k == 1;
                Fighter fr = side[k][0];
                var (_, deep) = Ui.Flood(fr.def.hero);
                string nick = Nick(fr.def);
                string[] lines = Ui.BigWidth(nick, 96, Ui.Face.Cond) <= 360 ? new[] { nick } : nick.Split(' ');
                float nh = 12.0f + 80.64f * lines.Length + 6.0f, top = 646.6f - nh, nw = 0.0f;
                foreach (string l in lines) nw = MathF.Max(nw, Ui.BigWidth(l, 96, Ui.Face.Cond));
                float pw = nw + 44.0f, na = In(R ? 0.65f : 0.55f, 0.45f);
                float px = R ? Rl.kScreenW - 40.0f - pw : 40.0f, py = top + 20.0f * (1.0f - na);
                Color32 plate = Rl.WithAlpha(deep, na);
                if (R) Rl.Quad(V(px + 24, py), V(px + pw, py), V(px + pw, py + nh), V(px, py + nh), plate);
                else Rl.Quad(V(px, py), V(px + pw, py), V(px + pw - 24, py + nh), V(px, py + nh), plate);
                for (int i = 0; i < lines.Length; ++i)
                {
                    float w = Ui.BigWidth(lines[i], 96, Ui.Face.Cond);
                    Ui.Big(lines[i], R ? px + pw - 14 - w : px + 14, py + 12 + 80.64f * i, 96, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, na), 0.84f, 0.0f, 0.0f, Ui.kNight);
                }
                // the label above: his player's tag (J1 in its colour, a CPU grey) and his number, night under it
                float la = In(R ? 0.6f : 0.5f, 0.4f, 0.2f, 0.8f, 0.2f), ly = top - 36.0f + 12.0f * (1.0f - la);
                string tag = fr.cpu ? "CPU" : $"J{fr.port + 1}", art = MatchScreen.Fiche(fr.def).art;
                string lab = "N° " + fr.def.id.Substring(1) + (art == "" ? "" : " · " + art.ToUpperInvariant());
                float tw = 18.0f + Ui.CapsWidth(tag, 11, 0.08f) + 0.88f, lw = Ui.CapsWidth(lab, 13, 0.3f) + 3.9f;
                float bw = tw + 12.0f + lw + 9.0f, bx = R ? Rl.kScreenW - 40.0f - bw : 40.0f;
                Rl.DrawRectangleRec(bx, ly, bw, 28, Rl.WithAlpha(Ui.kNight, la));
                float tx = R ? bx + bw - tw : bx, lx = R ? bx + 9.0f : bx + tw + 12.0f;
                Rl.DrawRectangleRec(tx, ly, tw, 28, Rl.WithAlpha(fr.cpu ? Ui.kCpuTag : SlotColor(fr), la));
                Ui.Caps(tag, tx + 9, ly + 14, 11, 0.08f, Rl.WithAlpha(Ui.kNight, la));
                Ui.Caps(lab, lx, ly + 14, 13, 0.3f, Rl.WithAlpha(Ui.kSilver, la));
            }

            // VS: a night plate slams onto the blade, the letters land a beat later
            if (sec >= 0.78f)
            {
                float g = In(0.78f, 0.3f), w = 320.0f * g, x = 640.0f - w * 0.5f, c = 34.0f * g;
                Rl.Quad(V(x + c, 262), V(x + w, 262), V(x + w - c, 422), V(x, 422), Ui.kNight);
            }
            if (sec >= 0.85f)
            {
                float u = (sec - 0.85f) / 0.5f;
                float sc = u < 0.3f ? 1.7f - 0.74f * Ui.Seg(u, 0.0f, 0.3f) : u < 0.55f ? 0.96f + 0.06f * Ui.Seg(u, 0.3f, 0.55f)
                         : 1.02f - 0.02f * Ui.Seg(u, 0.55f, 1.0f);
                float al = u < 0.3f ? Ui.Seg(u, 0.0f, 0.3f) : 1.0f, vw = Ui.BigWidth("VS", 132, Ui.Face.Wide);
                Ui.Scaled(sc, 640, 276 + 66, () => Ui.Big("VS", 640 - vw * 0.5f, 276, 132, Ui.Face.Wide, Rl.WithAlpha(Rl.WHITE, al), 1.0f, 0.0f, 0.0f, Ui.kNight));
            }
            Rl.PopMatrix();

            // the lower third: where, and how
            {
                float k = In(1.05f, 0.45f), y = 664.0f + 56.0f * (1.0f - k);
                Rl.DrawRectangleRec(0, y, Rl.kScreenW, 56, Ui.kNight);
                var stages = Stage.List();
                string[] parts = { stages[Math.Clamp(m.cfg.stage, 0, stages.Count - 1)].name.ToUpperInvariant(),
                                   $"{m.cfg.stocks} VIE{(m.cfg.stocks > 1 ? "S" : "")}", m.cfg.teams ? "EN ÉQUIPES" : "CHACUN POUR SOI" };
                float total = 2 * (26.0f + 6.0f + 26.0f);
                foreach (string p in parts) total += Ui.CapsWidth(p, 13, 0.32f) + 4.16f;
                float x = (Rl.kScreenW - total) * 0.5f;
                for (int i = 0; i < 3; ++i)
                {
                    x += Ui.Caps(parts[i], x, y + 28, 13, 0.32f, Ui.kSilver) + 4.16f;
                    if (i == 2) break;
                    Ui.Diamond(V(x + 29, y + 28), 4.2f, Ui.kSilver);
                    x += 58.0f;
                }
            }
        }
    }
}
