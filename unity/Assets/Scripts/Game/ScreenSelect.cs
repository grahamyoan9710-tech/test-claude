using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Common;
using PadButton = ClashHorizon.Game.Controls.PadButton;
using URect = UnityEngine.Rect;

namespace ClashHorizon.Game
{
    // menus.cpp « Prestige » character select, two players: each fighter in his colour on his side, cut by a blade leaning
    // 12°, in his own pixel art (x4), his name on a night plate; between the blades the roster, the head to head and FIGHT.
    // The last tile, the dice, draws a fighter at random when the match starts. Two players pick at the same time, each with
    // his own keys and pad; alone, one cursor picks J1 then the CPU (or the target).
    // shortcut: fixed ports (J1 = keyboard 1 or pad 1, J2 = keyboard 2 or pad 2), no joining nor device swap, and no « Règles & mode »
    // drawer (the mode comes from the main menu, the rules from the settings); add them if players ask for 4 at the select.
    public sealed class CharSelectScreen
    {
        public enum Result { Stay, Next, Back }
        static readonly (string full, string abbr)[] kStatName = { ("PUISSANCE", "PUI"), ("VITESSE", "VIT"), ("POIDS", "POI"), ("SAUT", "SAU"), ("AÉRIEN", "AIR") };
        const float kTile = 80, kTileH = 96, kTileGap = 8;
        public readonly int[] fighters;  // edited in place
        public int picking;              // the side choosing (0, 1), 2 when both are chosen; two players: see locked
        readonly int shipped;
        readonly bool training;
        bool cpu1;                       // the right side is the CPU (HAUT / BAS or a click on its plate flips it, like menus.cpp's type)
        bool both => !training && !cpu1;  // two players pick at the same time
        public int Humans => both ? 2 : 1;
        readonly bool[] locked = new bool[2];
        int frames;
        readonly int[] pickAt = new int[2];
        readonly Controls.MenuNav[] ports = new Controls.MenuNav[2];  // ReadPortNav runs once a frame

        public CharSelectScreen(int[] fighters, int humans, bool training, int shipped)
        {
            this.fighters = fighters;
            this.training = training;
            this.shipped = shipped;
            cpu1 = humans < 2;
        }

        // The middle of the column between the blades at height y: it leans with them.
        static float MidX(float y) => 716.0f - Ui.kLean * y;
        URect TileRect(int i)
        {
            float y = 134.0f, x0 = MidX(y + kTileH * 0.5f) - ((shipped + 1) * kTile + shipped * kTileGap) * 0.5f;
            return new URect(x0 + i * (kTile + kTileGap), y, kTile, kTileH);
        }
        static URect GoRect() => new URect(MidX(594) - 150, 566, 300, 56);

        // A fighter's five bars, 1 to 10, on fixed ranges: power (each move's hardest hit, on average), speed, weight, jump, air.
        public static int[] StatBars(CharacterDef d)
        {
            float sum = 0.0f;
            int n = 0;
            for (int m = MoveId.Jab; m <= MoveId.DSpecial; ++m)
            {
                float best = 0.0f;
                foreach (var h in d.moves[m].hitboxes) best = MathF.Max(best, h.damage);
                if (best > 0.0f) { sum += best; ++n; }
            }
            static int Bar(float v, float lo, float hi) => Math.Clamp((int)MathF.Round(1.0f + 9.0f * (v - lo) / (hi - lo), MidpointRounding.AwayFromZero), 1, 10);
            return new[] { Bar(n > 0 ? sum / n : 0.0f, 8.5f, 12.0f), Bar(d.runSpeed, 7.5f, 10.5f), Bar(d.weight, 75.0f, 125.0f),
                           Bar(d.jumpVel * d.jumpVel / (2.0f * d.gravity), 170.0f, 215.0f), Bar(d.airSpeed, 4.5f, 6.0f) };
        }

        bool Cpu(int col) => !training && col == 1 && cpu1;
        string Who(int col) => training ? (col == 0 ? "J1" : "CIBLE") : Cpu(col) ? "CPU" : $"J{col + 1}";
        string How(int col) => training && col == 1 ? "MANNEQUIN · RÉGLABLE EN PAUSE"
            : Cpu(col) ? (Settings.Current.cpuLevel >= Fighter.kMaxCpuLevel ? "IA · NIVEAU 10 X2" : "IA · NIVEAU " + Settings.Current.cpuLevel)
            : Controls.DeviceName(Controls.PortDevice(col));
        Color32 Mark(int col) => Cpu(col) ? Ui.kCpuTag : PortColor(col);
        CharacterDef Def(int col) => fighters[col] < shipped ? Roster.All()[fighters[col]] : null;  // null: at random
        bool Choosing(int col) => both ? !locked[col] : picking == col;
        bool Ready => both ? locked[0] && locked[1] : picking >= 2;

        // Player <-> CPU on the right side; who already chose keeps his pick.
        void Flip()
        {
            if (both) picking = locked[0] ? 1 : 0;
            else (locked[0], locked[1]) = (picking > 0, false);
            cpu1 = !cpu1;
            Audio.Play(Sfx.MenuMove);
        }
        static URect PlateRect(int col, string who, string how, float dy)
        {
            float whoW = Ui.CapsWidth(who, 12, 0.08f) + 0.96f, w = 30.0f + whoW + Ui.CapsWidth(how, 11, 0.2f) + 2.2f;
            return new URect(col == 0 ? 36.0f : Rl.kScreenW - 36.0f - w, 30 + dy, w, 28);
        }

        void Pick(int col, int fighter)
        {
            if (fighters[col] == fighter) return;
            fighters[col] = fighter;
            pickAt[col] = frames;
            Audio.Play(Sfx.MenuMove, 0.6f);
        }

        public Result Update(Controls.MenuNav nav)
        {
            ++frames;
            int n = shipped + 1;
            bool flip = !training && (Ui.Clicked(PlateRect(1, Who(1), How(1), 0)) || (!both && picking < 2 && (nav.up || nav.down)));
            for (int col = 0; col < 2 && both && !flip; ++col)
            {
                var p = Controls.ReadPortNav(col);
                flip = (p.up || p.down) && !locked[col];
                if (!flip) ports[col] = p;
            }
            if (flip) { Flip(); return Result.Stay; }
            bool ready = Ready;
            if (both)
            {
                nav.confirm = nav.back = false;  // each one's own keys; Entrée or Start still go
                for (int col = 0; col < 2; ++col)
                {
                    var p = ports[col];
                    if (!locked[col] && (p.left || p.right)) Pick(col, (fighters[col] + (p.left ? n - 1 : 1)) % n);
                    if (p.confirm && ready) nav.confirm = true;
                    else if (p.confirm && !locked[col]) { locked[col] = true; Audio.Play(Sfx.MenuSelect, 0.7f); }
                    else if (p.back && locked[col]) { locked[col] = false; Audio.Play(Sfx.MenuBack); }
                    else nav.back |= p.back;
                }
            }
            else if (picking < 2 && (nav.left || nav.right)) Pick(picking, (fighters[picking] + (nav.left ? n - 1 : 1)) % n);
            // a pad's ring picks for its own port; the mouse picks for the first one still choosing
            int own = Ui.PointerOwner, mc = !both ? picking : own is 0 or 1 ? (locked[own] ? -1 : own) : Array.IndexOf(locked, false);
            for (int i = 0; i < n; ++i)
            {
                if (mc < 0 || mc >= 2 || !Ui.Hovered(TileRect(i))) continue;
                if (Ui.MouseMoved) Pick(mc, i);
                if (!Ui.MousePressed) continue;
                Pick(mc, i);
                if (!both) nav.confirm = true;
                else { locked[mc] = true; Audio.Play(Sfx.MenuSelect, 0.7f); }
            }
            if (nav.start || Ui.Clicked(GoRect()) || (nav.confirm && ready))
            {
                Audio.Play(Sfx.MenuSelect);
                return Result.Next;
            }
            if (both && nav.back) { Audio.Play(Sfx.MenuBack); return Result.Back; }
            if (both) return Result.Stay;
            if (nav.confirm) { ++picking; Audio.Play(Sfx.MenuSelect, 0.7f); }
            if (!nav.back) return Result.Stay;
            Audio.Play(Sfx.MenuBack);
            if (picking == 0) return Result.Back;
            --picking;
            return Result.Stay;
        }

        public void Draw(float t)
        {
            float sec = frames / 60.0f;
            float In(float s, float delay, float len) => Ui.Seg(s, delay, delay + len);
            float Up(float delay) => Ui.Seg(sec, delay, delay + 0.4f, 0.2f, 0.8f, 0.2f);  // rising 12 px as it fades in
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);
            const FontKind kB = FontKind.Body;
            for (int col = 0; col < 2; ++col)
            {
                bool L = col == 0;
                CharacterDef d = Def(col);
                var (fill, deep) = d != null ? Ui.Flood(d.hero) : (Ui.kDim, new Color32(58, 68, 99, 255));
                float since = (frames - pickAt[col]) / 60.0f, ox = (L ? -560.0f : 560.0f) * (1.0f - In(sec, 0.0f, 0.45f));
                // his colour, his name scrolling in it tone on tone (the right one the other way, slower), the blade
                Ui.Lean(L ? -400 + ox : 1032 + ox, L ? 400 + ox : 1700 + ox, fill);
                string word = (d != null ? Nick(d) : "HASARD") + " ";
                float ww = Ui.BigWidth(word, 300, Ui.Face.Cond), off = (t * 3.0f * ww / (L ? 36.0f : 44.0f)) % (3.0f * ww);
                if (L) Rl.BeginScissorMode(0, 0, (int)(400 + ox), Rl.kScreenH);
                else Rl.BeginScissorMode((int)(1032 + ox), 0, Rl.kScreenW, Rl.kScreenH);
                for (int k = 0, copies = (int)(Rl.kScreenW / ww) + 5; k < copies; ++k)
                    Ui.BigHollow(word, (L ? -off : -3.0f * ww + off) + k * ww + ox, 70, 300, Ui.Face.Cond, 2.0f, Rl.WithAlpha(Ui.kNight, 0.18f));
                Rl.EndScissorMode();  // shortcut: a square clip, the deep band covers its slant
                Ui.Lean(L ? 400 + ox : 912 + ox, L ? 520 + ox : 1032 + ox, deep);
                Ui.Lean(L ? 518 + ox : 910 + ox, L ? 522 + ox : 914 + ox, Ui.kSilver);

                // the fighter x4 facing the other, centred in his side; he slides in again when he changes
                float fa = MathF.Min(In(sec, 0.14f, 0.6f), In(since, 0.0f, 0.3f));
                float fdx = (L ? -1.0f : 1.0f) * (90.0f * (1.0f - In(sec, 0.14f, 0.6f)) + 40.0f * (1.0f - In(since, 0.0f, 0.3f)));
                if (d == null)  // drawn at random: a "?" tone on tone
                    Ui.Big("?", (L ? 214.0f : 1066.0f) - Ui.BigWidth("?", 420, Ui.Face.Cond) * 0.5f + fdx, 150, 420, Ui.Face.Cond,
                           Rl.WithAlpha(Ui.kNight, 0.3f * fa), 0.84f, 0.0f, 0.0f, Ui.kNight);
                else if (FighterArt.ClipInfo(d, FighterArt.kSheetIdle, out _, out float fw, out _, out _))
                    TitleScreen.Figure(d, t + col * 0.37f, (L ? 192.0f : 1032.0f) - fw * 2.0f + fdx, Rl.kScreenH, 4.0f, !L, fa);

                // who plays him, on a night plate on top; a blue ring while he is choosing
                {
                    float a = Up(0.3f), dy = 12.0f * (1.0f - a);
                    string who = Who(col), how = How(col);
                    float whoW = Ui.CapsWidth(who, 12, 0.08f) + 0.96f;
                    var c = PlateRect(col, who, how, dy);
                    Rl.DrawRectangleRec(c.x, c.y, c.width, c.height, Rl.WithAlpha(Ui.kNight, a));
                    Ui.Caps(who, L ? c.x + 10 : c.xMax - 10 - whoW, c.y + 14, 12, 0.08f, Rl.WithAlpha(Mark(col), a));
                    Ui.Caps(how, L ? c.x + 20 + whoW : c.x + 10, c.y + 14, 11, 0.2f, Rl.WithAlpha(Ui.kSilver, a));
                    if (Choosing(col)) Rl.DrawRectangleLinesEx(c.x - 3, c.y - 3, c.width + 6, c.height + 6, 2.0f, Ui.kBlue);
                    if (!L && !training)  // how to flip it, under its plate
                    {
                        const string kFlip = "HAUT / BAS · JOUEUR OU CPU";
                        Ui.Caps(kFlip, c.xMax - Ui.CapsWidth(kFlip, 10, 0.2f) - 2, c.yMax + 14, 10, 0.2f, Rl.WithAlpha(Ui.kSilver, (Ui.Hovered(c) ? 1.0f : 0.6f) * a));
                    }
                }
                // his number and martial art on his colour, his name on a night plate cut like the blade, his weapons
                string nick = d != null ? Nick(d) : "ALÉATOIRE";
                string[] lines = Ui.BigWidth(nick, 96, Ui.Face.Cond) <= 400 ? new[] { nick } : nick.Split(' ');
                float nh = 18.0f + 80.64f * lines.Length, top = 672.64f - nh;
                {
                    float a = MathF.Min(Up(0.36f), In(since, 0.05f, 0.3f)), dy = 12.0f * (1.0f - a);
                    string art = d != null ? MatchScreen.Fiche(d).art : "";
                    string lab = d == null ? "N° ? · TIRÉ AU SORT" : "N° " + d.id.Substring(1) + (art == "" ? "" : " · " + art.ToUpperInvariant());
                    float lw = 18.0f + Ui.CapsWidth(lab, 13, 0.3f) + 3.9f, lh = 10.0f + 1.088f * 13;
                    float lx = L ? 36.0f : Rl.kScreenW - 36.0f - lw, ly = top - 34.0f + dy;
                    Rl.DrawRectangleRec(lx, ly, lw, lh, Rl.WithAlpha(fill, a));
                    Ui.Caps(lab, lx + 9, ly + lh * 0.5f, 13, 0.3f, Rl.WithAlpha(Ui.kNight, a));
                }
                {
                    float a = MathF.Min(In(sec, 0.3f, 0.45f), In(since, 0.0f, 0.3f)), py = top + 18.0f * (1.0f - a), nw = 0.0f;
                    foreach (string l in lines) nw = MathF.Max(nw, Ui.BigWidth(l, 96, Ui.Face.Cond));
                    float pw = nw + 44.0f, px = L ? 36.0f : Rl.kScreenW - 36.0f - pw;
                    Color32 pc = Rl.WithAlpha(Ui.kNight, a);
                    if (L) Rl.Quad(V(px, py), V(px + pw, py), V(px + pw - 24, py + nh), V(px, py + nh), pc);
                    else Rl.Quad(V(px + 24, py), V(px + pw, py), V(px + pw, py + nh), V(px, py + nh), pc);
                    for (int i = 0; i < lines.Length; ++i)
                    {
                        float lw = Ui.BigWidth(lines[i], 96, Ui.Face.Cond);
                        Ui.Big(lines[i], L ? px + 14 : px + pw - 14 - lw, py + 12 + 80.64f * i, 96, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0.0f, 0.0f, Ui.kNight);
                    }
                }
                if (d != null)  // the two weapons that fall on the arena
                {
                    float a = MathF.Min(Up(0.42f), In(since, 0.08f, 0.3f)), y0 = 684 + 12.0f * (1.0f - a), w = 5.0f + 6.0f + 9.0f - 8.0f;
                    for (int ws = 0; ws < 2; ++ws) w += 10.0f + Ui.CapsWidth(ws == 0 ? "A" : "B", 10, 0.0f) + 16.0f + TextWidth(d.weapons[ws].name, 13, kB);
                    float x = (L ? 40.0f : Rl.kScreenW - 40.0f - w);
                    Rl.DrawRectangleRec(x, y0, w, 26, Rl.WithAlpha(Ui.kNight, a));
                    x += 5.0f;
                    for (int ws = 0; ws < 2; ++ws)
                    {
                        string k = ws == 0 ? "A" : "B";
                        float cw = 10.0f + Ui.CapsWidth(k, 10, 0.0f);
                        Rl.DrawRectangleRec(x, y0 + 4.5f, cw, 17, Rl.WithAlpha(Ui.kSilver, a));
                        Ui.Caps(k, x + 5, y0 + 13, 10, 0.0f, Rl.WithAlpha(Ui.kNight, a));
                        x += cw + 8.0f;
                        DrawText(d.weapons[ws].name, x, y0 + (26 - 1.21f * 13) * 0.5f, 13, Rl.WithAlpha(Rl.WHITE, a), kB);
                        x += TextWidth(d.weapons[ws].name, 13, kB) + 14.0f;
                    }
                }
            }

            // ---- The centre column, leaning with the blades ----
            {
                float a = Up(0.2f);
                string head = training ? "ENTRAÎNEMENT" : "CHOIX DES COMBATTANTS";
                Ui.Caps(head, MidX(36) - Ui.CapsWidth(head, 12, 0.3f) * 0.5f, 30 + 12.0f * (1.0f - a) + 0.534f * 12, 12, 0.3f, Rl.WithAlpha(Ui.kSilver, a));
                bool two = both && !locked[0] && !locked[1];
                int ch = both ? Array.IndexOf(locked, false) : picking;
                string step = two ? "CHOISISSEZ" : ch >= 0 && ch < 2 ? Who(ch) + " CHOISIT" : "PRÊTS";
                Ui.Caps(step, MidX(96) - Ui.CapsWidth(step, 11, 0.24f) * 0.5f, 96 + 12.0f * (1.0f - a), 11, 0.24f,
                        Rl.WithAlpha(two ? Ui.kSilver : ch >= 0 && ch < 2 ? Mark(ch) : Ui.kBlue, a));
            }
            for (int i = 0; i <= shipped; ++i)
            {
                URect rr = TileRect(i);
                float a = In(sec, 0.3f + 0.04f * i, 0.4f);
                rr.y -= 16.0f * (1.0f - a);
                if (i == shipped)  // the dice: at random
                {
                    Ui.DrawIcon(Icon.Dice, V(rr.x + 40, rr.y + 38), 28, Rl.WithAlpha(Ui.kMist, a), 1.5f);
                    Ui.Caps("HASARD", rr.x + 40 - Ui.CapsWidth("HASARD", 9, 0.14f) * 0.5f, rr.y + 62 + 0.534f * 9, 9, 0.14f, Rl.WithAlpha(Ui.kMist, a));
                }
                CharacterDef d = i < shipped ? Roster.All()[i] : null;
                if (d != null) Rl.DrawRectangleRec(rr.x, rr.y, rr.width, rr.height, Rl.WithAlpha(new Color32(14, 22, 64, 255), a));
                if (d != null && StageArt.PictureSize(d.id + "_portrait", out float pw, out float ph))
                {
                    bool roomy = d.id == "h01";  // his portrait leaves room around him: framed larger
                    float w = roomy ? 150.0f : 110.0f;
                    Rl.BeginScissorMode((int)rr.x, (int)rr.y, (int)rr.width, (int)rr.height);
                    Rl.DrawTexturePro(StageArt.Picture(d.id + "_portrait"), new URect(0, 0, pw, ph),
                                      new URect(rr.x + (roomy ? -16.0f : -14.0f), rr.y + (roomy ? -20.0f : -8.0f), w, ph * w / pw), Rl.WithAlpha(Rl.WHITE, a));
                    Rl.EndScissorMode();
                }
                if (d != null)
                {
                    Rl.DrawRectangleRec(rr.x, rr.y + 76, 80, 20, Rl.WithAlpha(Ui.kNight, 0.86f * a));
                    Ui.Big(Nick(d).Split(' ')[0], rr.x + 7, rr.y + 80.12f, 14, Ui.Face.Cond, Rl.WithAlpha(Ui.kSilver, a), 0.84f, 0.04f, 0.0f, Ui.kNight);
                }
                int first = fighters[0] == i ? 0 : fighters[1] == i ? 1 : -1;
                if (first >= 0) Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, 3.0f, Rl.WithAlpha(Mark(first), a));
                else if (Ui.Hovered(rr)) Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, 2.0f, Rl.WithAlpha(Ui.kSilver, a));
                else Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, 1.0f, Rl.WithAlpha(new Color32(214, 226, 255, 255), (d == null ? 0.3f : 0.16f) * a));
                float tx = rr.xMax;
                for (int c = 0; c < 2; ++c)  // who picked it, in the corner
                {
                    if (fighters[c] != i) continue;
                    string who = Who(c);
                    float tw = 12.0f + Ui.CapsWidth(who, 10, 0.08f) + 0.8f;
                    tx -= tw;
                    Rl.DrawRectangleRec(tx, rr.y, tw, 18, Rl.WithAlpha(Mark(c), a));
                    Ui.Caps(who, tx + 6, rr.y + 9, 10, 0.08f, Rl.WithAlpha(Ui.kNight, a));
                    tx -= 2;
                }
            }
            {
                const string help = "← → ou un clic pour choisir · le dé : un combattant au hasard";
                float a = Up(0.58f);
                DrawText(help, MidX(351) - TextWidth(help, 12, kB) * 0.5f, 344.0f + 12.0f * (1.0f - a), 12, Rl.WithAlpha(Ui.kMist, a), kB);
            }
            // Head to head, as on a match night: the left one's bars grow to the left, the right one's to the right
            int[][] bars = { Def(0) is CharacterDef d0 ? StatBars(d0) : null, Def(1) is CharacterDef d1 ? StatBars(d1) : null };
            {
                float a = Up(0.6f);
                Ui.Caps("FACE-À-FACE", MidX(378) - Ui.CapsWidth("FACE-À-FACE", 11, 0.3f) * 0.5f, 372 + 12.0f * (1.0f - a) + 0.534f * 11, 11, 0.3f,
                        Rl.WithAlpha(Ui.kSilver, a));
            }
            float grow = Ui.Seg(sec, 0.7f, 1.4f, 0.2f, 0.8f, 0.2f);
            for (int k = 0; k < 5; ++k)
            {
                float a = Up(0.62f + 0.04f * k), top = 396.0f + 26.0f * k + 12.0f * (1.0f - a), x = MidX(407.0f + 26.0f * k) - 170.0f;
                int v0 = bars[0]?[k] ?? 0, v1 = bars[1]?[k] ?? 0;
                string s0 = bars[0] != null ? v0.ToString() : "-", s1 = bars[1] != null ? v1.ToString() : "-";
                Ui.Exo(s0, x + 24 - Ui.ExoWidth(s0, 19), top + 18.58f, 19, Rl.WithAlpha(bars[0] == null ? Ui.kDim : v0 >= v1 ? Rl.WHITE : Ui.kMist, a));
                Ui.Exo(s1, x + 316, top + 18.58f, 19, Rl.WithAlpha(bars[1] == null ? Ui.kDim : v1 >= v0 ? Rl.WHITE : Ui.kMist, a));
                float vis0 = x + 28 + 98.0f * (1.0f - grow), vis1 = x + 214 + 98.0f * grow;
                for (int j = 0; j < 10; ++j)
                {
                    float lx = x + 118 - 10.0f * j, l0 = MathF.Max(lx, vis0), rx = x + 214 + 10.0f * j, r1 = MathF.Min(rx + 8, vis1);
                    if (l0 < lx + 8) Rl.DrawRectangleRec(l0, top + 8, lx + 8 - l0, 6, j < v0 ? Rl.WithAlpha(Mark(0), a) : Rl.WithAlpha(Ui.kSilver, 0.14f * a));
                    if (r1 > rx) Rl.DrawRectangleRec(rx, top + 8, r1 - rx, 6, j < v1 ? Rl.WithAlpha(Mark(1), a) : Rl.WithAlpha(Ui.kSilver, 0.14f * a));
                }
                string sn = kStatName[k].full;
                Ui.Big(sn, x + 170 - Ui.BigWidth(sn, 15, Ui.Face.Cond, 0.06f) * 0.5f, top, 15, Ui.Face.Cond, Rl.WithAlpha(Ui.kMist, a), 22.0f / 15.0f, 0.06f, 0.0f, Ui.kNight);
            }
            {
                string tip = training ? "Vies infinies · mannequin réglable en pause" : "Tout le monde commence à mains nues.";
                float a = Up(0.82f);
                DrawText(tip, MidX(541) - TextWidth(tip, 12, kB) * 0.5f, 534 + 12.0f * (1.0f - a), 12, Rl.WithAlpha(Ui.kSilver, a), kB);
            }
            {
                float a = Up(0.9f), y = 652 + 12.0f * (1.0f - a);
                float k1 = Ui.PKeyWidth("ENTRÉE", PadButton.A, 22), k2 = Ui.PKeyWidth("ÉCHAP", PadButton.B, 22);
                float t1 = TextWidth("Valider", 12, kB), t2 = TextWidth("Retour", 12, kB);
                float x = MidX(663) - (k1 + t1 + k2 + t2 + 44) * 0.5f;
                x += Ui.PKey("ENTRÉE", PadButton.A, x, y, 22, false, a) + 8;
                DrawText("Valider", x, y + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, a), kB);
                x += t1 + 28;
                x += Ui.PKey("ÉCHAP", PadButton.B, x, y, 22, false, a) + 8;
                DrawText("Retour", x, y + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, a), kB);
            }
            {
                float a = Up(0.86f);
                URect g = GoRect();
                g.y += 12.0f * (1.0f - a);
                bool ready = Ready;
                Color32 gc = Rl.WithAlpha(Ui.Hovered(g) ? Rl.WHITE : Ui.kSilver, a);
                Rl.Quad(V(g.x + 12, g.y), V(g.xMax, g.y), V(g.xMax - 12, g.yMax), V(g.x, g.yMax), gc);
                string go = training ? "S'ENTRAÎNER !" : "COMBATTRE !";
                float kw = Ui.PKeyWidth("ENTRÉE", PadButton.Start, 22), gs = 19.0f;
                while (gs > 14.0f && kw + 14 + Ui.CapsWidth(go, gs, 0.14f) > g.width - 40) gs -= 0.5f;
                float x = g.x + (g.width - kw - 14 - Ui.CapsWidth(go, gs, 0.14f)) * 0.5f;
                InkKey("ENTRÉE", PadButton.Start, x, g.y + 17, a);
                Ui.Caps(go, x + kw + 14, g.y + 28, gs, 0.14f, Rl.WithAlpha(Ui.kNight, a));
                if (ready && sec >= 1.1f)  // an Éclat sweep along its foot
                {
                    float p = (sec - 1.1f) % 1.4f / 1.4f;
                    float w = 282.0f * (p < 0.55f ? Ui.Seg(p, 0.0f, 0.55f, 0.6f, 0.0f, 0.2f) : 1.0f - Ui.Seg(p, 0.56f, 1.0f, 0.6f, 0.0f, 0.2f));
                    Rl.DrawRectangleRec(p < 0.55f ? g.x + 6 : g.x + 288 - w, g.y + 52, w, 4, Ui.kBlue);
                }
            }
        }

        internal static Vector2 V(float x, float y) => new Vector2(x, y);

        // A key cap in night ink on a white plate (a pad shows its own glyph).
        internal static float InkKey(string key, PadButton pad, float x, float y, float a)
        {
            if (Controls.PadPrompts()) return Ui.PKey(key, pad, x, y, 22, false, a);
            float w = Ui.PKeyWidth(key, pad, 22);
            Rl.DrawRectangleLinesEx(x, y, w, 22, 1.0f, Rl.WithAlpha(Ui.kNight, 0.4f * a));
            Ui.Caps(key, x + (w - Ui.CapsWidth(key, 8.8f, 0.1f)) * 0.5f, y + 11, 8.8f, 0.1f, Rl.WithAlpha(Ui.kNight, a));
            return w;
        }
    }

    // menus.cpp stage select: the arena fills the screen, its sheet and the plan of its platforms on the left, every arena
    // below, "?" (drawn at random) last. Browse (from the main menu's ARÈNES): ENTRÉE trains in it.
    public sealed class StageSelectScreen
    {
        public enum Result { Stay, Go, Back }
        const int kCols = 6;
        public int stage;
        public bool random;
        public readonly bool browse;
        int frames;

        public StageSelectScreen(int stage, bool browse)
        {
            this.stage = Math.Clamp(stage, 0, Stage.List().Count - 1);
            this.browse = browse;
        }

        static URect CardRect(int i)
        {
            int n = Stage.List().Count + 1, row = i / kCols, col = i % kCols, inRow = Math.Min(kCols, n - row * kCols);
            const float w = 189, h = 112, gap = 10;
            return new URect((Rl.kScreenW - (inRow * w + (inRow - 1) * gap)) * 0.5f + col * (w + gap), 516.0f + row * (h + 12), w, h);
        }
        string GoLabel => browse ? "S'ENTRAÎNER ICI" : "COMBATTRE ICI";
        URect GoRect()
        {
            float w = MathF.Max(300.0f, 54.0f + Ui.PKeyWidth("ENTRÉE", PadButton.A, 22) + Ui.CapsWidth(GoLabel, 17, 0.14f));
            return new URect(Rl.kScreenW - 36 - w, 648, w, 56);
        }

        // The arena the match is played in: "?" draws one now.
        public int Chosen() => random ? UnityEngine.Random.Range(0, Stage.List().Count) : stage;

        public Result Update(Controls.MenuNav nav)
        {
            ++frames;
            int n = Stage.List().Count + 1, rows = (n + kCols - 1) / kCols, sel = random ? n - 1 : stage, before = sel;
            if (nav.left) sel = (sel + n - 1) % n;
            if (nav.right) sel = (sel + 1) % n;
            if (nav.up || nav.down)  // same column in the other row (the last row may be shorter)
                sel = Math.Min(n - 1, (sel / kCols + (nav.down ? 1 : rows - 1)) % rows * kCols + sel % kCols);
            bool go = nav.confirm || nav.start || Ui.Clicked(GoRect());
            for (int i = 0; i < n; ++i)
            {
                if (!Ui.Hovered(CardRect(i))) continue;
                if (Ui.MouseMoved) sel = i;
                if (Ui.MousePressed) { sel = i; go = true; }
            }
            random = sel == n - 1;
            if (!random) stage = sel;
            if (sel != before) Audio.Play(Sfx.MenuMove, 0.6f);
            if (go) { Audio.Play(Sfx.MenuSelect); return Result.Go; }
            if (!nav.back) return Result.Stay;
            Audio.Play(Sfx.MenuBack);
            return Result.Back;
        }

        public void Draw(float t)
        {
            float sec = frames / 60.0f;
            float Up(float delay) => Ui.Seg(sec, delay, delay + 0.4f, 0.2f, 0.8f, 0.2f);
            const FontKind kB = FontKind.Body;
            var stages = Stage.List();
            int n = stages.Count, shown = random ? (int)(t * 1.5f) % n : stage;  // "?": the arena behind flips through them all
            StageDef cur = stages[shown];
            // shortcut: the backdrop is the sky picture drifting, without the platforms and the vignette of the old game
            StageArt.DrawBackground(cur.theme, -40.0f + MathF.Sin(t * 0.045f) * 40.0f, -40.0f);
            float ox = -640.0f * (1.0f - Ui.Seg(sec, 0.0f, 0.45f));
            Ui.Lean(-400 + ox, 600 + ox, Ui.kNight, Ui.kLean, 0, 497);
            Ui.Lean(600 + ox, 604 + ox, Ui.kSilver, Ui.kLean, 0, 497);
            Rl.DrawRectangle(0, 496, Rl.kScreenW, Rl.kScreenH - 496, Ui.kNight);
            Rl.DrawRectangle(0, 496, Rl.kScreenW, 1, Rl.WithAlpha(Ui.kSilver, 0.16f));
            {
                float a = Up(0.15f), dy = 12.0f * (1.0f - a);
                string title = browse ? "ARÈNES" : "CHOIX DE L'ARÈNE";
                float tw = Ui.Caps(title, 36, 30 + dy + 0.534f * 12, 12, 0.3f, Rl.WithAlpha(Ui.kSilver, a));
                Ui.Caps(random ? $"? / {n}" : $"{stage + 1} / {n}", 36 + tw + 18, 30 + dy + 0.534f * 12, 11, 0.16f, Rl.WithAlpha(Ui.kMist, a));
            }
            // its sheet: where it comes from, its name, a line about it, the plan of its platforms
            const float x = 36, w = 440;
            {
                float a = Up(0.25f), dy = 12.0f * (1.0f - a);
                Ui.Caps(random ? "TOUTES LES ARÈNES" : cur.series.ToUpperInvariant(), x, 92 + dy + 0.534f * 11, 11, 0.22f, Rl.WithAlpha(Ui.kBlue, a));
                string name = random ? "AU HASARD" : cur.name.ToUpperInvariant();
                float y = 112 + dy;
                foreach (string l in Ui.BigWidth(name, 72, Ui.Face.Cond) <= 470 ? new[] { name } : name.Split(' '))
                {
                    Ui.Big(l, x, y, 72, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0.0f, 0.0f, Ui.kNight);
                    y += 0.84f * 72;
                }
                y += 12;
                foreach (string l in MatchScreen.Wrap(random ? "Une des arènes, tirée au sort au début du combat." : cur.blurb, w, 18))
                {
                    DrawTextOutlined(l, x, y, 18, Rl.WithAlpha(Ui.kSilver, a), Rl.WithAlpha(Ui.kInk, a), 2.0f);
                    y += 18 * 1.3f;
                }
                Ui.Caps("PLATEFORMES", x, y + 14 + 0.534f * 10, 10, 0.24f, Rl.WithAlpha(Ui.kMist, a));
                DrawMap(cur, new URect(x, y + 30, 420, 150), t, a, random);
            }

            // every arena: its sky, its name on a night strip; the chosen one lifted, ringed in white
            void Card(int i, string label, bool sel)
            {
                URect rr = CardRect(i);
                if (sel) rr.y -= 6;
                float k = Ui.Seg(sec, 0.1f + 0.04f * i, 0.5f + 0.04f * i);
                rr.y += 40.0f * (1.0f - k);
                bool hov = Ui.Hovered(rr);
                if (i < n) StageArt.DrawThumb(stages[i].theme, rr);
                else
                {
                    Rl.DrawRectangleRec(rr.x, rr.y, rr.width, rr.height, Ui.kNightUp);
                    Ui.DrawIcon(Icon.Dice, new Vector2(rr.x + rr.width * 0.5f, rr.y + 42), 30, Ui.kMist, 1.5f);
                }
                Rl.DrawRectangleRec(rr.x, rr.yMax - 24, rr.width, 24, Rl.WithAlpha(Ui.kNight, 0.86f));
                string up = label.ToUpperInvariant();
                float fs = 16.0f;
                while (fs > 11.0f && Ui.BigWidth(up, fs, Ui.Face.Cond, 0.04f) > rr.width - 16) fs -= 0.5f;
                Ui.Big(up, rr.x + 8, rr.yMax - 12 - 0.42f * fs, fs, Ui.Face.Cond, Ui.kSilver, 0.84f, 0.04f, 0.0f, Ui.kNight);
                if (sel) Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, 3.0f, Ui.kSilver);
                else Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, hov ? 2.0f : 1.0f, Rl.WithAlpha(Ui.kSilver, hov ? 0.7f : 0.16f));
                if (k < 1.0f) Rl.DrawRectangleRec(rr.x - 3, rr.y - 3, rr.width + 6, rr.height + 6, Rl.WithAlpha(Ui.kNight, 1.0f - k));  // fading in
            }
            for (int i = 0; i < n; ++i) Card(i, stages[i].name, !random && i == stage);
            Card(n, "Au hasard", random);

            // the keys; go
            {
                float b = Up(0.5f), hx = 36;
                hx += Ui.PKey("FLÈCHES", PadButton.None, hx, 665, 22, false, b) + 8;
                DrawText("Choisir", hx, 665 + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, b), kB);
                hx += TextWidth("Choisir", 12, kB) + 28;
                hx += Ui.PKey("ÉCHAP", PadButton.B, hx, 665, 22, false, b) + 8;
                DrawText("Retour", hx, 665 + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, b), kB);
                URect g = GoRect();
                g.y += 12.0f * (1.0f - b);
                Color32 gc = Rl.WithAlpha(Ui.Hovered(g) ? Rl.WHITE : Ui.kSilver, b);
                Rl.Quad(CharSelectScreen.V(g.x + 12, g.y), CharSelectScreen.V(g.xMax, g.y), CharSelectScreen.V(g.xMax - 12, g.yMax), CharSelectScreen.V(g.x, g.yMax), gc);
                float kw = Ui.PKeyWidth("ENTRÉE", PadButton.A, 22), gw = Ui.CapsWidth(GoLabel, 17, 0.14f), gx = g.x + (g.width - kw - 14 - gw) * 0.5f;
                CharSelectScreen.InkKey("ENTRÉE", PadButton.A, gx, g.y + 17, b);
                Ui.Caps(GoLabel, gx + kw + 14, g.y + 28, 17, 0.14f, Rl.WithAlpha(Ui.kNight, b));
            }
        }

        // The arena seen from far: x -700..700, y -320..140 (feet on the ground at 0); grounds cyan, thin platforms a white
        // line, a moving one swinging over its dashed course; the legend under it.
        static void DrawMap(StageDef s, URect map, float t, float a, bool random)
        {
            Rl.DrawRectangleRec(map.x, map.y, map.width, map.height, Rl.WithAlpha(Ui.kNightUp, a));
            Rl.DrawRectangleLinesEx(map.x, map.y, map.width, map.height, 1.0f, Rl.WithAlpha(Ui.kSilver, 0.12f * a));
            float Sx(float wx) => map.x + 10 + (wx + 700.0f) * 400.0f / 1400.0f;
            float Sy(float wy) => map.y + 10 + (wy + 320.0f) * 130.0f / 460.0f;
            if (random)
                Ui.Big("?", map.x + (map.width - Ui.BigWidth("?", 100, Ui.Face.Cond)) * 0.5f, map.y + 33, 100, Ui.Face.Cond, Rl.WithAlpha(Ui.kDim, a), 0.84f, 0.0f, 0.0f, Ui.kNight);
            else
            {
                Rl.DrawRectangleRec(map.x, Sy(0), map.width, 1, Rl.WithAlpha(Ui.kSilver, 0.1f * a));
                foreach (Platform p in s.platforms)
                {
                    Core.Rect b = p.@base;
                    if (p.solid)
                    {
                        float gx = Sx(b.x), gy = Sy(b.y), gw = Sx(b.x + b.w) - gx;
                        Rl.DrawRectangleRec(gx, gy, gw, b.h * 130.0f / 460.0f, Rl.WithAlpha(Ui.kBlue, 0.3f * a));
                        Rl.DrawRectangleRec(gx, gy, gw, 2, Rl.WithAlpha(Ui.kSilver, a));
                        continue;
                    }
                    float offX = 0, offY = 0;
                    if (p.period > 0)
                    {
                        float ph = MathF.Sin(t * 60.0f * 2.0f * MathF.PI / p.period);
                        offX = p.amplitude.x * ph;
                        offY = p.amplitude.y * ph;
                        float x0 = Sx(b.x - MathF.Abs(p.amplitude.x)), x1 = Sx(b.x + b.w + MathF.Abs(p.amplitude.x));
                        for (float dx = x0; dx < x1; dx += 6) Rl.DrawRectangleRec(dx, Sy(b.y) + 1, MathF.Min(3.0f, x1 - dx), 1, Rl.WithAlpha(Ui.kMist, 0.7f * a));
                    }
                    Rl.DrawRectangleRec(Sx(b.x + offX), Sy(b.y + offY), Sx(b.x + b.w) - Sx(b.x), 3, Rl.WithAlpha(Ui.kSilver, a));
                }
            }
            const FontKind kB = FontKind.Body;
            float lx = map.x, ly = map.yMax + 16;
            Rl.DrawRectangleRec(lx, ly - 4, 14, 8, Rl.WithAlpha(Ui.kBlue, 0.3f * a));
            Rl.DrawRectangleRec(lx, ly - 4, 14, 2, Rl.WithAlpha(Ui.kSilver, a));
            foreach (string label in new[] { "Sol", "Plateforme fine", "Mobile" })
            {
                DrawText(label, lx + 20, ly - 1.21f * 6.5f, 13, Rl.WithAlpha(Ui.kMist, a), kB);
                lx += 20 + TextWidth(label, 13, kB) + 18;
                if (label == "Sol") Rl.DrawRectangleRec(lx, ly - 1, 14, 3, Rl.WithAlpha(Ui.kSilver, a));
                else if (label != "Mobile") for (int i = 0; i < 3; ++i) Rl.DrawRectangleRec(lx + i * 5.0f, ly, 3, 1, Rl.WithAlpha(Ui.kMist, a));
            }
        }
    }
}
