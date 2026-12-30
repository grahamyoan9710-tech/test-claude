using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Common;
using URect = UnityEngine.Rect;

namespace ClashHorizon.Game
{
    // screen_results.cpp: the podium on the left, the table and the rematch buttons on the right.
    // Update returns -1 while it stays, else the button: 0 rematch, 1 other fighters, 2 other arena, 3 main menu.
    public sealed class ResultsScreen
    {
        public struct Row { public CharacterDef def; public int id, port, team, kos, falls, orbs, stocks, weapon, level; public bool cpu; public float damage, bestHit; }

        static readonly string[] kButtons = { "REVANCHE", "CHANGER DE PERSO", "CHANGER D'ARÈNE", "MENU PRINCIPAL" };
        static readonly Icon[] kIcons = { Icon.Rematch, Icon.Fighters, Icon.Arenas, Icon.Home };
        static readonly Color32 kRim = new Color32(214, 226, 255, 255);
        static readonly float[] kColRight = { 340, 404, 500, 572 };

        public readonly List<Row> rows = new List<Row>();
        readonly string stageName;
        readonly int stocks, seconds, winnerTeam = -1;
        readonly bool[] ready = new bool[4];
        readonly Row winner;
        readonly bool hasWinner;
        readonly OnlineFight online;  // null: everyone is here
        int frames, sel, goTimer = -1;
        public int Frames => frames;

        public ResultsScreen(MatchScreen ms, OnlineFight online = null)
        {
            this.online = online;
            var m = ms.Match;
            foreach (int id in m.Ranking())
            {
                var f = m.fighters[id];
                rows.Add(new Row
                {
                    def = f.def, id = f.id, port = f.port, cpu = f.cpu, kos = f.kos, falls = f.falls, damage = f.damageDealt,
                    team = f.inTeam ? f.team : -1, orbs = ms.OrbsBroken(f.id), bestHit = ms.BestHit(f.id), stocks = f.stocks,
                    weapon = f.weapon, level = f.cpuLevel,
                });
            }
            stageName = m.Stage().name;
            stocks = m.cfg.stocks;
            seconds = ms.FightFrames / 60;
            winnerTeam = m.cfg.teams ? m.winnerTeam : -1;
            int w = m.cfg.teams ? (rows.Count > 0 ? rows[0].id : -1) : m.winner;
            hasWinner = w >= 0 && (m.cfg.teams ? m.winnerTeam >= 0 : true);
            if (hasWinner) winner = rows.Find(r => r.id == w);
            Audio.SetMusic(1);
        }

        static int RowsEnd(int n) => 124 + n * 80;
        static URect ButtonRect(int i, int n) => new URect(660 + (i % 2) * 296, RowsEnd(n) + 56 + (i / 2) * 66, 288, 56);
        static URect ChipRect(int i, int n)
        {
            float x0 = Math.Min(1000.0f, 1244 - n * 104 + 8);
            return new URect(x0 + i * 104, RowsEnd(n) + 14, 96, 28);
        }
        static Color32 RowColor(Row r) => r.cpu ? Ui.kCpuTag : r.team >= 0 ? TeamColor(r.team) : PortColor(r.port);
        static string Tag(Row r) => r.cpu ? "CPU" : "J" + (r.port + 1);

        internal static string VoiceKey(string name)
        {
            var s = new System.Text.StringBuilder();
            foreach (char c in name) if (c < 128 && char.IsLetter(c)) s.Append(char.ToLowerInvariant(c));
            return s.ToString();
        }

        public int Update(Controls.MenuNav nav)
        {
            ++frames;
            if (frames == 25) Audio.Voice("winner");
            if (frames == 105 && hasWinner) Audio.Voice(winnerTeam >= 0 ? (winnerTeam == 1 ? "redteam" : "blueteam") : VoiceKey(winner.def.name));
            if (frames <= 40) return -1;
            int n = rows.Count, old = sel;
            if (nav.left || nav.right) sel ^= 1;
            if (nav.up || nav.down) sel ^= 2;
            bool click = false;
            for (int b = 0; b < 4; ++b)
            {
                var r = ButtonRect(b, n);
                if (Ui.MouseMoved && Ui.Hovered(r)) sel = b;
                if (Ui.Clicked(r)) { sel = b; click = true; }
            }
            if (sel != old) Audio.Play(Sfx.MenuMove, 0.6f);
            if (online != null) return UpdateOnline(nav, click);
            int humans = 0, readyCount = 0;
            for (int i = 0; i < n; ++i)
            {
                var r = rows[i];
                if (r.cpu) continue;
                ++humans;
                if ((sel == 0 && Controls.DeviceConfirm(Controls.PortDevice(r.port))) || Ui.Clicked(ChipRect(i, n)))
                {
                    ready[i] = !ready[i];
                    Audio.Play(ready[i] ? Sfx.MenuSelect : Sfx.MenuBack);
                }
                if (ready[i]) ++readyCount;
            }
            if (nav.back) { Audio.Play(Sfx.MenuBack); return 1; }  // back goes to the match setup
            bool go = click || (sel == 0 ? nav.start || (humans == 0 && nav.confirm) : nav.confirm || nav.start);
            if (go) { Audio.Play(Sfx.MenuSelect); return sel; }
            if (humans > 0 && readyCount == humans)
            {
                if (goTimer < 0) goTimer = humans > 1 ? 180 : 45;
                if (--goTimer <= 0) return 0;
            }
            else goTimer = -1;
            return -1;
        }

        bool Here => online.State == OnlineFight.Status.Room;  // the other player is still there

        // Online: REVANCHE is « I am ready », the fight starts when both are; only the host changes the arena. 1 is also where to
        // read that the other player left.
        int UpdateOnline(Controls.MenuNav nav, bool go)
        {
            for (int i = 0; i < rows.Count; ++i) ready[i] = Here && (rows[i].port == online.Port ? online.Ready : online.OtherReady);
            if (nav.back) { Audio.Play(Sfx.MenuBack); return 1; }
            if (!go && !nav.confirm && !nav.start) return -1;
            if (Here && sel == 0) online.Ready = !online.Ready;
            bool no = Here && (sel == 0 ? !online.Ready : sel == 2 && online.Port == 1);
            Audio.Play(no ? Sfx.MenuBack : Sfx.MenuSelect);
            return Here && (sel == 0 || no) ? -1 : sel == 0 ? 1 : sel;
        }

        float In(float s, float d, float len, float x1 = 0.2f, float y1 = 0.9f, float x2 = 0.1f) => Ui.Seg(s, d, d + len, x1, y1, x2, 1.0f);

        public void Draw(float t)
        {
            float s = frames / 60.0f;
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);
            DrawPodium(s, t);
            DrawTable(s);
        }

        void DrawPodium(float s, float t)
        {
            (Color32 fill, Color32 deep) fl = hasWinner ? Ui.Flood(winner.def.hero) : (Ui.kDim, Ui.kNightUp);
            Vector2 sh = Ui.Slam(s - 0.5f);
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(sh.x, sh.y, 0.0f)));
            float ox = -700.0f * (1.0f - In(s, 0.0f, 0.42f, 0.7f, 0.0f, 0.2f));
            Ui.Lean(-400 + ox, 500 + ox, fl.fill);
            Ui.Lean(500 + ox, 620 + ox, fl.deep);
            if (hasWinner)
            {
                string word = Nick(winner.def) + " ";
                float ww = Ui.BigWidth(word, 300, Ui.Face.Cond);
                Ui.BigClip(620 + ox, true);
                for (int row = 0; row < 2; ++row)  // the top row runs left, the bottom one right
                {
                    float off = t / (row == 0 ? 34.0f : 44.0f) % 1.0f * 3.0f * ww, x0 = row == 0 ? -off : -3.0f * ww + off;
                    for (int r = 0; r < 6; ++r)
                        Ui.BigHollow(word, x0 + r * ww + ox, row == 0 ? 36.0f : 300.0f, 300, Ui.Face.Cond, 2.0f, Rl.WithAlpha(Ui.kNight, 0.18f));
                }
                Ui.BigClipOff();
            }
            Ui.Lean(618 + ox, 622 + ox, Ui.kSilver);
            if (hasWinner)
            {
                float a = In(s, 0.2f, 0.6f);
                bool victory = FighterArt.ClipInfo(winner.def, FighterArt.kSheetVictory, out int fn, out float fw, out float fh, out float fps);
                if (!victory) FighterArt.ClipInfo(winner.def, FighterArt.kSheetIdle, out fn, out fw, out fh, out fps);
                float ct = victory ? MathF.Max(0.0f, s - 0.3f) % 3.0f : t;
                int frame = victory ? FighterArt.FrameAt(winner.def, FighterArt.kSheetVictory, ct) : (int)(ct * fps) % Math.Max(1, fn);
                FighterArt.DrawClipPx(winner.def, victory ? FighterArt.kSheetVictory : FighterArt.kSheetIdle, Math.Max(0, frame), 292 - fw * 2, 680 - fh * 4 + 60 * (1 - a), 4, a);
                DrawPlates(s);
            }
            float g = In(s, 0.42f, 0.3f);
            Rl.Quad(new Vector2(36, 520), new Vector2(36 + 593 * g, 520), new Vector2(36 + 551 * g, 720), new Vector2(36, 720), Ui.kNight);
            float u = (s - 0.5f) / 0.5f;
            if (u > 0)
            {
                string w = hasWinner ? "VICTOIRE" : "ÉGALITÉ";
                float sc = u < 0.35f ? 1.25f - 0.27f * Ui.Seg(u, 0, 0.35f) : 0.98f + 0.02f * Ui.Seg(u, 0.35f, 1);
                Ui.Scaled(sc, 52, 641.5f, () => Ui.Big(w, 52, 534, 160, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, Ui.Seg(u, 0, 0.35f)), 0.84f, 0, 0, Ui.kNight));
            }
            if (s >= 0.85f) Ui.SwooshFrame((int)((s - 0.85f) * 24), 44, 634, 558, 99.2f, fl.fill);
            Rl.PopMatrix();
        }

        void DrawPlates(float s)
        {
            float u = In(s, 0.62f, 0.4f, 0.2f, 0.8f, 0.2f), y = 452 + 12 * (1 - u);
            bool team = winnerTeam >= 0;
            string tag = team ? "ÉQUIPE" : Tag(winner), who = team ? (winnerTeam == 1 ? "ROUGE" : "BLEUE") : Nick(winner.def);
            Color32 tc = team ? TeamColor(winnerTeam) : RowColor(winner);
            float tw = Ui.CapsWidth(tag, 11, 0.08f) + 0.88f + 14, nw = Ui.CapsWidth(who, 18, 0.3f) + 5.4f;
            Rl.DrawRectangleRec(40, y, tw + 12 + nw + 12, 22, Rl.WithAlpha(Ui.kNight, u));
            Ui.Caps(tag, 47, y + 11, 11, 0.08f, Rl.WithAlpha(tc, u));
            Ui.Caps(who, 40 + tw + 12, y + 11, 18, 0.3f, Rl.WithAlpha(Ui.kSilver, u));
            string info = (team ? Nick(winner.def) + " · " : "") + "N° " + winner.def.id.Substring(1)
                + " · " + (winner.weapon >= 0 ? winner.def.weapons[winner.weapon & 1].name : "Mains nues")
                + (winner.stocks > 0 ? $" · {winner.stocks} vie{(winner.stocks > 1 ? "s" : "")} restante{(winner.stocks > 1 ? "s" : "")}" : "");
            float v = In(s, 0.66f, 0.4f, 0.2f, 0.8f, 0.2f), iy = 484 + 12 * (1 - v);
            Rl.DrawRectangleRec(40, iy, TextWidth(info, 14, FontKind.Body) + 18, 25, Rl.WithAlpha(Ui.kNight, v));
            DrawText(info, 49, iy + 4, 14, Rl.WithAlpha(Rl.WHITE, v), FontKind.Body);
        }

        static void Face(CharacterDef d, float x, float y, float a)
        {
            bool roomy = d.id is "h01" or "h02" or "h03";
            float sc = (roomy ? 96 : 68) / 240.0f;
            if (!StageArt.PictureSize(d.id + "_portrait", out float pw, out float ph)) return;
            Rl.BeginScissorMode((int)x, (int)y, 48, 48);
            Rl.DrawTexturePro(StageArt.Picture(d.id + "_portrait"), new URect(0, 0, pw, ph),
                new URect(x + (roomy ? -12 : -11), y + (roomy ? -10 : -7), pw * sc, ph * sc), Rl.WithAlpha(Rl.WHITE, a));
            Rl.EndScissorMode();
        }

        void DrawTable(float s)
        {
            int n = rows.Count;
            float Slide(float d) => In(s, d, 0.4f);
            float u = Slide(0.5f), dx = 48 * (1 - u);
            Ui.Big("RÉSULTATS", 660 + dx, 44, 46, Ui.Face.Cond, Rl.WithAlpha(Ui.kSilver, u), 0.84f, 0, 0, Ui.kNight);
            string rules = $"{stageName} · {stocks} vie{(stocks > 1 ? "s" : "")} · {seconds / 60}:{seconds % 60:00}";
            DrawText(rules, 1244 + dx - TextWidth(rules, 12, FontKind.Body), 56, 12, Rl.WithAlpha(Ui.kMist, u), FontKind.Body);

            u = Slide(0.56f); dx = 48 * (1 - u);
            float cy = 104 + 0.534f * 10;
            Color32 head = Rl.WithAlpha(Ui.kDim, u);
            Ui.Caps("PLACE", 660 + dx, cy, 10, 0.2f, head);
            Ui.Caps("JOUEUR", 778 + dx, cy, 10, 0.2f, head);
            string[] cols = { "KO", "CHUTES", "DÉGÂTS", "ORBES" };
            float[] colX = { 992, 1064, 1160, 1234 };
            for (int c = 0; c < 4; ++c) Ui.Caps(cols[c], colX[c] - 2 - Ui.CapsWidth(cols[c], 10, 0.2f) + dx, cy, 10, 0.2f, head);

            int maxKo = 0, maxOrb = 0, best = -1;
            for (int i = 0; i < n; ++i)
            {
                maxKo = Math.Max(maxKo, rows[i].kos);
                maxOrb = Math.Max(maxOrb, rows[i].orbs);
                if (rows[i].bestHit >= 1 && (best < 0 || rows[i].bestHit > rows[best].bestHit)) best = i;
            }
            for (int i = 0; i < n; ++i)
            {
                var r = rows[i];
                u = Slide(0.62f + 0.06f * i);
                float x = 660 + 48 * (1 - u), y = 124 + 80 * i;
                Rl.DrawRectangleLinesEx(x, y, 584, 72, 1, i == 0 ? Rl.WithAlpha(Ui.kSilver, 0.6f * u) : Rl.WithAlpha(kRim, 0.16f * u));
                Ui.Exo((i + 1).ToString(), x + 12, y + 51.56f, 44, Rl.WithAlpha(i == 0 ? Ui.kSilver : Ui.kMist, u));
                Rl.DrawRectangleRec(x + 56, y + 12, 48, 48, Rl.WithAlpha(new Color32(14, 22, 64, 255), u));
                Face(r.def, x + 56, y + 12, u);
                // its tag in its colour on a night plate, its name condensed (shrunk to fit), its first award under them (tied: everyone gets it)
                string tag = Tag(r);
                float tw = Ui.CapsWidth(tag, 10, 0.08f) + 0.8f + 14, ty = y + 23.08f;
                Rl.DrawRectangleRec(x + 118, ty - 9, tw, 18, Rl.WithAlpha(Ui.kNight, u));
                Ui.Caps(tag, x + 125, ty, 10, 0.08f, Rl.WithAlpha(RowColor(r), u));
                string nick = Nick(r.def);
                float em = 24;
                while (em > 14 && Ui.BigWidth(nick, em, Ui.Face.Cond) > 296 - (118 + tw + 8)) em -= 0.5f;
                Ui.Big(nick, x + 118 + tw + 8, ty - 0.42f * em, em, Ui.Face.Cond, Rl.WithAlpha(Ui.kSilver, u), 0.84f, 0, 0, Ui.kNight);
                string award = maxKo > 0 && r.kos == maxKo ? "Le plus de KO" : maxOrb > 0 && r.orbs == maxOrb ? "Casseur d'orbe"
                    : i == best ? $"Plus gros coup : {(int)MathF.Round(r.bestHit, MidpointRounding.AwayFromZero)} %" : "";
                float ax = x + 118;
                if (award != "") { DrawText(award, ax, y + 42, 12, Rl.WithAlpha(Ui.kBlue, u), FontKind.Body); ax += TextWidth(award, 12, FontKind.Body) + (r.cpu ? 6 : 0); }
                if (r.cpu) DrawText(award != "" ? $"· niveau {r.level}" : $"Niveau {r.level}", ax, y + 42, 12, Rl.WithAlpha(Ui.kMist, u), FontKind.Body);
                string[] vals = { r.kos.ToString(), r.falls.ToString(), ((int)r.damage).ToString(), r.orbs.ToString() };
                Color32 vc = i == 0 ? Ui.kSilver : new Color32(201, 209, 230, 255);
                for (int c = 0; c < 4; ++c) Ui.Exo(vals[c], x + kColRight[c] - Ui.ExoWidth(vals[c], 27), y + 46.27f, 27, Rl.WithAlpha(vc, u));
            }

            u = Slide(0.74f); dx = 48 * (1 - u);
            float baseY = RowsEnd(n);
            Ui.Caps("REVANCHE ?", 660 + dx, baseY + 22 + 0.534f * 11, 11, 0.2f, Rl.WithAlpha(Ui.kSilver, u));
            int humans = 0, readyCount = 0;
            for (int i = 0; i < n; ++i)
            {
                var r = rows[i];
                var c = ChipRect(i, n);
                bool on = r.cpu || ready[i];
                if (!r.cpu) { ++humans; if (ready[i]) ++readyCount; }
                Color32 pc = RowColor(r);
                Rl.DrawRectangleLinesEx(c.x + dx, c.y, c.width, c.height, 1, on && !r.cpu ? Rl.WithAlpha(pc, 0.7f * u) : Rl.WithAlpha(kRim, 0.2f * u));
                float ccy = c.y + 14, lx = c.x + dx + 10;
                lx += Ui.Caps(Tag(r), lx, ccy, 10, 0.08f, Rl.WithAlpha(r.cpu ? Ui.kSilver : pc, u)) + 6;
                if (r.cpu) DrawText("Auto", lx, CapsY(ccy, 11, FontKind.Body), 11, Rl.WithAlpha(Ui.kMist, u), FontKind.Body);
                else if (ready[i])
                {
                    Color32 ok = Rl.WithAlpha(Ui.kSilver, u);
                    DrawText("Prêt", lx, CapsY(ccy, 11, FontKind.Body), 11, ok, FontKind.Body);
                    lx += TextWidth("Prêt", 11, FontKind.Body) + 6;
                    Rl.DrawLineEx(new Vector2(lx, ccy + 0.5f), new Vector2(lx + 3.5f, ccy + 4), 2, ok);
                    Rl.DrawLineEx(new Vector2(lx + 3.5f, ccy + 4), new Vector2(lx + 10, ccy - 4), 2, ok);
                }
                else if (online != null && r.port != online.Port)
                    DrawText(Here ? "…" : "Parti", lx, CapsY(ccy, 11, FontKind.Body), 11, Rl.WithAlpha(Ui.kMist, u), FontKind.Body);
                else if (u >= 0.95f)  // the key that makes it ready: no fade, it comes once the line has landed
                {
                    int dev = online == null ? Controls.PortDevice(r.port) : Controls.PadPrompts() ? Controls.kPad1 : Controls.kKeyboard1;  // online, any device
                    if (dev >= Controls.kPad1) Ui.PadGlyph(Controls.PadButton.A, lx, ccy - 9, 18, Controls.PromptFamily());
                    else Ui.Keycap(dev == Controls.kKeyboard2 ? "." : "ESPACE", lx, ccy - 9, 18);
                }
            }
            if (s >= 1.2f)  // an Éclat sweep under REVANCHE
            {
                float p = (s - 1.2f) % 1.4f / 1.4f, w = 276 * (p < 0.55f ? Ui.Seg(p, 0, 0.55f, 0.6f, 0, 0.2f) : 1 - Ui.Seg(p, 0.56f, 1, 0.6f, 0, 0.2f));
                var b0 = ButtonRect(0, n);
                Rl.DrawRectangleRec(p < 0.55f ? b0.x : b0.x + 276 - w, b0.y + 60, w, 4, Ui.kBlue);
            }
            for (int b = 0; b < 4; ++b)
            {
                u = Slide(0.8f + 0.04f * b);
                var r = ButtonRect(b, n);
                float x = r.x + 48 * (1 - u), y = r.y;
                bool hot = sel == b;
                Color32 tc;
                if (b == 0)
                {
                    Rl.Quad(new Vector2(x + 12, y), new Vector2(x + 288, y), new Vector2(x + 276, y + 56), new Vector2(x, y + 56), Rl.WithAlpha(Ui.kSilver, u));
                    tc = Rl.WithAlpha(Ui.kNight, u);
                    string sub = goTimer >= 0 ? $"Départ dans {Math.Max(1, (goTimer + 59) / 60)} s" : $"{readyCount + n - humans} / {n} prêts";  // the CPUs count as ready
                    DrawText(sub, x + 272 - TextWidth(sub, 12, FontKind.Body), CapsY(y + 28, 12, FontKind.Body), 12, tc, FontKind.Body);
                }
                else
                {
                    if (hot || Ui.Hovered(r)) Rl.DrawRectangleRec(x, y, 288, 56, Rl.WithAlpha(Ui.kSilver, 0.08f * u));
                    Rl.DrawRectangleLinesEx(x, y, 288, 56, 1, hot ? Rl.WithAlpha(Ui.kSilver, 0.6f * u) : Rl.WithAlpha(kRim, 0.24f * u));
                    tc = Rl.WithAlpha(Ui.kSilver, b == 2 && online != null && online.Port == 1 ? 0.35f * u : u);
                }
                float ix = x + (b == 0 ? 20 : 10);
                Ui.DrawIcon(kIcons[b], new Vector2(ix + 18, y + 28), 20, tc, 1.8f);
                Ui.Caps(kButtons[b], ix + 48, y + 28, 12, 0.12f, tc);
            }
        }
    }
}
