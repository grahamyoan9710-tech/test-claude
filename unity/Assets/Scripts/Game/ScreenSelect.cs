using System;
using System.Collections.Generic;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Common;
using PadButton = ClashHorizon.Game.Controls.PadButton;
using URect = UnityEngine.Rect;

namespace ClashHorizon.Game
{
    // app.h SlotSetup, one card: type 0 nobody, 1 a player on device, 2 the computer at level; character == shipped: the dice;
    // team -1: by its place (cards 1-2 red, 3-4 blue)
    public sealed class SlotSetup { public int type, device, character, level = 5, team = -1; }

    // menus.cpp « Prestige » character select: each card's fighter in his colour on his side, cut by a blade leaning 12°, in
    // his own pixel art (x4), who plays him on a night plate; between the blades the roster, the head to head and FIGHT.
    // The last tile, the dice, draws a fighter at random when the match starts. Nobody picks a device (Claim): player 1's is
    // the one they press, each other pad joins with START, a second player on the keyboard with pavé 1.
    // Each has its own cursor: on the plate it turns the card into a player, the CPU or nobody, under it ← → pick their button preset, on the
    // fighter ← → pick him (your own card's or a CPU's). Above the roster « Règles & mode » (R, Y, or the cursor on it) opens
    // the drawer: the mode, lives, orb, weapons, and each card's player or CPU level, and team. Three or four
    // players: four cards leaning like the blade, the roster in a row on top, FIGHT bottom right.
    // shortcut: no right click and no ‹ › arrows by a focused fighter (the old game had both), add them if players miss them.
    public sealed class CharSelectScreen
    {
        public enum Result { Stay, Next, Back }
        static readonly (string full, string abbr)[] kStatName = { ("PUISSANCE", "PUI"), ("VITESSE", "VIT"), ("POIDS", "POI"), ("SAUT", "SAU"), ("AÉRIEN", "AIR") };
        const float kTile = 80, kTileH = 96, kTileGap = 8;
        const int kCols = 4;  // the cards; training: two (you and the dummy)
        // menus.cpp four cards: card i's left edge passes through (151 + 296 i, 0); its colour down to kCardInfo, its plate under it
        const float kCardY0 = 206, kCardInfo = 524, kCardY1 = 640, kCardW = 272;
        static float CardLeft(int i, float y) => 151.0f + i * 296.0f - Ui.kLean * y;
        public readonly SlotSetup[] slots;  // edited in place
        readonly int shipped;
        readonly bool training;
        int frames, cssCol;  // cssCol: the card the mouse picks for
        readonly (bool on, int col, int row)[] cur = new (bool, int, int)[Controls.kDeviceCount];  // row -1 « Règles & mode », 0 the plate, 2 the button preset (a player's card), 1 the fighter
        readonly int[] pickAt = new int[kCols], pickSeen = { -3, -3, -3, -3 };
        bool wide = true;  // two sides (two cards joined or fewer), else four cards
        readonly int[] side = new int[kCols];  // two sides: each card's (0 left, 1 right, -1 not shown)
        bool rulesOpen;
        int rulesSel, rulesAnim;

        public CharSelectScreen(SlotSetup[] slots, bool training, int shipped)
        {
            (this.slots, this.training, this.shipped) = (slots, training, shipped);
            for (int d = 0; d < cur.Length; ++d) cur[d] = (OwnedCard(d) >= 0, Math.Max(0, OwnedCard(d)), 1);
            Layout();
        }

        int Cols => training ? 2 : kCols;
        // menus.cpp layoutCss: two cards joined or fewer on two sides (the players, then free cards), else four cards
        void Layout()
        {
            int nj = 0, k = 0;
            for (int i = 0; i < Cols; ++i) nj += Joined(i) ? 1 : 0;
            wide = nj <= 2;
            Array.Fill(side, -1);
            for (int i = 0; i < Cols && wide; ++i) if (Joined(i)) side[i] = k++;
            for (int i = 0; i < Cols && wide && k < 2; ++i) if (!Joined(i)) side[i] = k++;
            for (int d = 0; d < cur.Length; ++d) if (cur[d].on && !Shown(cur[d].col)) cur[d].col = NextCard(cur[d].col, 1);
        }
        bool Shown(int col) => wide ? side[col] >= 0 : col < Cols;
        int NextCard(int col, int dir)  // the next card on screen that way
        {
            for (int k = 1; k <= Cols; ++k)
                if (Shown(((col + dir * k) % Cols + Cols) % Cols)) return ((col + dir * k) % Cols + Cols) % Cols;
            return col;
        }
        URect Panel(int col) => wide ? new URect(side[col] == 0 ? 0 : 850, 0, 430, Rl.kScreenH) : new URect(CardLeft(col, 423), kCardY0, kCardW, kCardY1 - kCardY0);

        // The middle of the column between the blades at height y: it leans with them.
        static float MidX(float y) => 716.0f - Ui.kLean * y;
        URect TileRect(int i)  // between the blades; four cards: in a row on top
        {
            float y = wide ? 134.0f : 82.0f, w = (shipped + 1) * kTile + shipped * kTileGap, x0 = wide ? MidX(y + kTileH * 0.5f) - w * 0.5f : (Rl.kScreenW - w) * 0.5f;
            return new URect(x0 + i * (kTile + kTileGap), y, kTile, kTileH);
        }
        URect GoRect() => wide ? new URect(MidX(594) - 150, 566, 300, 56) : new URect(Rl.kScreenW - 336, 648, 300, 56);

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

        // menus.cpp freeDevice / assignDevice: one device per player card; taking another card's device gives it yours.
        public static int FreeDevice(SlotSetup[] slots, int col)
        {
            for (int pass = 0; pass < 2; ++pass)  // a plugged-in one first: the pads, keyboard 2, keyboard 1
                for (int k = 1; k <= Controls.kDeviceCount; ++k)
                {
                    int d = k <= 4 ? k + 1 : 6 - k;
                    bool used = pass == 0 && !Controls.DeviceAvailable(d);
                    for (int j = 0; j < slots.Length && !used; ++j) used = j != col && slots[j].type == 1 && slots[j].device == d;
                    if (!used) return d;
                }
            return slots[col].device;
        }
        public static void AssignDevice(SlotSetup[] slots, int col, int device)
        {
            int old = slots[col].type == 1 ? slots[col].device : -1;
            (slots[col].type, slots[col].device) = (1, device);
            for (int j = 0; j < slots.Length; ++j)
                if (j != col && slots[j].type == 1 && slots[j].device == device) slots[j].device = old >= 0 && old != device ? old : FreeDevice(slots, j);
        }

        // Someone takes a device nobody plays with. START on a pad joins as the next player (join: on the select screen and in the
        // settings). Anything else is player 1 changing device: from the keyboard, or an unplugged pad, to that pad, and back to the
        // keyboard with one of its keys. So a second pad never takes player 1's place. solo (training): only card 1 plays.
        // The player who took it, or -1.
        public static int Take(SlotSetup[] slots, int d, bool start, bool join, bool solo)
        {
            if (solo ? slots[0].device == d : Array.Exists(slots, s => s.type == 1 && s.device == d)) return -1;
            int p = 0;
            if (start && join && !solo) p = Array.FindIndex(slots, s => s.type != 1);
            else if (!solo && slots[0].type != 1 || d >= Controls.kPad1 && slots[0].device >= Controls.kPad1 && Controls.DeviceAvailable(slots[0].device)) p = -1;
            if (p < 0) return -1;
            if (solo) slots[0].device = d;
            else AssignDevice(slots, p, d);
            return p;
        }
        public static int Claim(SlotSetup[] slots, bool join, bool solo)
        {
            bool arrows = solo || !Array.Exists(slots, s => s.type == 1 && s.device == Controls.kKeyboard2);
            for (int d = 0; d < Controls.kDeviceCount; ++d)
            {
                if (!Controls.Used(d, arrows)) continue;
                int p = Take(slots, d, Controls.PadPressed(d - Controls.kPad1, PadButton.Start), join, solo);
                if (p == 0) Controls.Bind(0, d);  // in a fight too
                if (p >= 0) return p;
            }
            return -1;
        }

        bool Joined(int col) => training || slots[col].type != 0;
        bool Teams => !training && Settings.Current.teams;
        int SlotTeam(int col) => TeamOf(slots, col);
        public static int TeamOf(SlotSetup[] slots, int i) => slots[i].team >= 0 ? slots[i].team & 1 : i / 2;
        static string TeamName(int team) => team == 1 ? "BLEUE" : "ROUGE";
        public bool Ready => training || Array.FindAll(slots, s => s.type != 0).Length >= 2 && (!Teams || BothTeams());
        bool BothTeams()
        {
            var seen = new bool[2];
            for (int i = 0; i < slots.Length; ++i) if (slots[i].type != 0) seen[SlotTeam(i)] = true;
            return seen[0] && seen[1];
        }
        int OwnedCard(int d) => training ? (slots[0].device == d ? 0 : -1) : Array.FindIndex(slots, 0, kCols, s => s.type == 1 && s.device == d);
        bool CanPick(int col, int d) => training ? col == 1 || slots[0].device == d : slots[col].type == 2 || (slots[col].type == 1 && slots[col].device == d);
        bool Cpu(int col) => training ? col == 1 : slots[col].type == 2;
        bool Human(int col) => training ? col == 0 : slots[col].type == 1;
        int RowOf(int col, int row) => row == 1 && !Joined(col) || row == 2 && !Human(col) ? 0 : row;  // where a cursor is once its card changed
        string Who(int col) => training ? (col == 0 ? "J1" : "CIBLE") : Cpu(col) ? "CPU" : $"J{col + 1}";
        string How(int col) => training && col == 1 ? "MANNEQUIN · RÉGLABLE EN PAUSE"
            : Cpu(col) ? (slots[col].level >= Fighter.kMaxCpuLevel ? "IA · NIVEAU 10 X2" : "IA · NIVEAU " + slots[col].level)
            : Controls.DeviceName(slots[col].device);
        Color32 Tint(int col) => Teams ? TeamColor(SlotTeam(col)) : PortColor(col);
        Color32 Mark(int col) => !training && !Teams && Cpu(col) ? Ui.kCpuTag : Tint(col);
        CharacterDef Def(int col) => Joined(col) && slots[col].character < shipped ? Roster.All()[slots[col].character] : null;  // null: at random or free
        URect PlateRect(int col, string who, string how, float dy)
        {
            if (!wide) return new URect(CardLeft(col, 231) + 12, 218 + dy, MathF.Min(28.0f + Ui.CapsWidth(who, 11, 0.08f) + Ui.CapsWidth(how, 10, 0.16f), kCardW - 24), 26);
            float whoW = Ui.CapsWidth(who, 12, 0.08f) + 0.96f, w = 30.0f + whoW + Ui.CapsWidth(how, 11, 0.2f) + 2.2f;
            return new URect(side[col] == 0 ? 36.0f : Rl.kScreenW - 36.0f - w, 30 + dy, w, 28);
        }

        // the button preset under the plate, « TOUCHES ‹ YOYO › »
        URect KeysRect(int col, float dy)
        {
            float w = 58.0f + Ui.CapsWidth("TOUCHES", 9, 0.16f) + Ui.CapsWidth(Settings.Current.PresetOf(col).name, 11, 0.08f);
            if (!wide) return new URect(CardLeft(col, 505) + 12, 492 + dy, w, 26);  // by his feet
            return new URect(side[col] == 0 ? 36.0f : Rl.kScreenW - 36.0f - w, 62 + dy, w, 28);
        }
        void DrawKeys(int col, float dy, float a)
        {
            URect r = KeysRect(col, dy);
            string name = Settings.Current.PresetOf(col).name;
            float cy = r.y + r.height * 0.5f, x = r.x + 10;
            Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kNight, a));
            Ui.Caps("TOUCHES", x, cy, 9, 0.16f, Rl.WithAlpha(Ui.kMist, a));
            x += Ui.CapsWidth("TOUCHES", 9, 0.16f) + 10;
            Ui.DrawIcon(Icon.ChevronL, V(x + 5, cy), 11, Rl.WithAlpha(Ui.kSilver, a), 2.0f);
            Ui.Caps(name, x + 14, cy, 11, 0.08f, Rl.WithAlpha(Ui.kSilver, a));
            Ui.DrawIcon(Icon.ChevronR, V(r.xMax - 13, cy), 11, Rl.WithAlpha(Ui.kSilver, a), 2.0f);
        }

        // menus.cpp changeField: row -1 the rules (col 0 lives, 1 orb, 2 weapons, 3 the mode); row 1 the fighter; row 0 who
        // plays the card (nobody, a player on `by` or a free device, the CPU); row 2 the CPU's level;
        // row 3 the team; row 4 the player's button preset.
        void ChangeField(int col, int row, int delta, int by)
        {
            Audio.Play(Sfx.MenuMove, 0.6f);
            var st = Settings.Current;
            if (row < 0)
            {
                if (col == 0) st.stocks = 1 + (st.stocks - 1 + delta + 5) % 5;
                else if (col == 1) st.items = !st.items;
                else if (col == 2) st.weapons = !st.weapons;
                else if (st.teams = !st.teams) Audio.Voice("teambattle");
                Settings.Save();
                return;
            }
            var s = slots[col];
            if (row == 3) { s.team = 1 - SlotTeam(col); return; }
            if (row == 4)
            {
                st.choice[col] = (st.choice[col] + delta + st.PresetCount) % st.PresetCount;
                Settings.Save();
                return;
            }
            if (row == 1) { s.character = (s.character + delta + shipped + 1) % (shipped + 1); return; }
            if (training)
            {
                return;
            }
            if (row == 2 && s.type == 2) { s.level = Math.Clamp(s.level + delta, 1, Fighter.kMaxCpuLevel); return; }
            bool byFree = by >= 0 && OwnedCard(by) < 0;
            s.type = (s.type + delta + 3) % 3;
            if (s.type == 2) s.level = st.cpuLevel;
            if (s.type == 1) AssignDevice(slots, col, byFree ? by : FreeDevice(slots, col));
        }

        string JoinHow => "sur une manette" + (Array.Exists(slots, s => s.type == 1 && s.device == Controls.kKeyboard2) ? "" : ", ou PAVÉ 1 au clavier");

        void Announce(int col)
        {
            Audio.Play(Sfx.MenuSelect, 0.7f);
            Audio.Voice(slots[col].character >= shipped ? "random" : ResultsScreen.VoiceKey(Roster.All()[slots[col].character].name));
        }

        // One device's cursor (menus.cpp): a keyboard without one drives the other keyboard's, its attack key joins; a pad joins with START (Claim).
        // shortcut: a pad that gives its card away keeps its cursor (the old game sent it back to "A to join"); A on a free plate
        // takes one again, change it if play-tests trip on it
        public void Steer(int d, Controls.MenuNav n)
        {
            if (!(n.up || n.down || n.left || n.right || n.confirm || n.prev)) return;
            Layout();
            if (!cur[d].on && OwnedCard(d) is int own && own >= 0) cur[d] = (true, own, 1);
            int e = !cur[d].on && !n.confirm && d <= Controls.kKeyboard2 && cur[1 - d].on ? 1 - d : d;
            if (!cur[e].on)
            {
                int free = training ? 0 : Array.FindIndex(slots, s => s.type != 1);  // the first card no player plays
                if (!n.confirm || free < 0 || training || e >= Controls.kPad1) return;
                AssignDevice(slots, free, e);
                cur[e] = (true, free, 1);
                Audio.Play(Sfx.MenuSelect);
                return;
            }
            var (_, col, row) = cur[e];
            row = RowOf(col, row);
            int[] order = Array.FindAll(wide ? new[] { -1, 0, 2, 1 } : new[] { -1, 0, 1, 2 }, r => RowOf(col, r) == r);  // from the top, as they lie
            int at = Math.Clamp(Array.IndexOf(order, row) + (n.up ? -1 : n.down ? 1 : 0), 0, order.Length - 1);
            bool moved = order[at] != row;
            row = order[at];
            bool pick = row == 1 && CanPick(col, e), keys = row == 2 && OwnedCard(e) == col;
            int dx = (n.right ? 1 : 0) - (n.left ? 1 : 0);
            if (dx != 0 && pick) ChangeField(col, 1, dx, e);
            else if (dx != 0 && keys) ChangeField(col, 4, dx, e);
            else if (dx != 0 && row >= 0) (col, moved) = (NextCard(col, dx), true);
            if (moved) Audio.Play(Sfx.MenuMove, 0.6f);
            cur[e] = (true, col, row);
            if (n.confirm && row < 0) OpenRules();
            else if (n.confirm && pick) Announce(col);
            else if (n.confirm && row == 0) ChangeField(col, 0, 1, e);
            else if (n.confirm && keys) ChangeField(col, 4, 1, e);
            if (n.prev && (row == 0 || pick || keys)) ChangeField(col, keys ? 4 : row, -1, e);
        }

        // ---- « Règles & mode »: the button above the roster, the drawer from the right (menus.cpp) ----
        const float kSheetX = 810, kSX = 840, kSW = 404;
        static readonly Color32 kRim = new Color32(214, 226, 255, 255);
        static readonly string[] kSegLabel = { "HUMAIN", "IA" };
        static readonly int[] kSegType = { 1, 2, 0 };
        static bool InSheet(Vector2 p) => p.x > kSheetX - Ui.kLean * p.y;
        static URect CloseRect() => new URect(1204, 36, 40, 40);
        static URect ModeRect() => new URect(kSX, 150, kSW, 48);
        static URect ModeSeg(int k) => new URect(kSX + k * (kSW + 8) * 0.5f, 150, (kSW - 8) * 0.5f, 48);
        static URect RuleRowRect(int i) => new URect(kSX, 238 + i * 50.0f, kSW, 48);
        static URect ValidateRect() => new URect(kSX, 650, kSW, 52);
        float RowsY => training ? 264 : 424;
        URect PlayerRowRect(int col) => new URect(kSX, RowsY + col * 48.0f, kSW, 44);
        static float SegW(int k) => k < 2 ? 20.0f + Ui.CapsWidth(kSegLabel[k], 10, 0.1f) : 34.0f;
        float TagW => 18 + Ui.CapsWidth(training ? "CIBLE" : "J4", 12, 0.08f);
        static URect ToggleSeg(URect f, int k)
        {
            float x = f.x + 1;
            for (int j = 0; j < k; ++j) x += SegW(j);
            return new URect(x, f.y + 1, SegW(k), f.height - 2);
        }
        // where a click splits a field into "less" (left) and "more": a rule's value sits on the right of its row
        static float FieldSplit(URect r, int col, int row) => row < 0 && col < 3 ? r.xMax - 63 : r.x + r.width * 0.5f;
        // a player row: its tag, the HUMAIN | IA | - toggle (0), the device or level (2), the team chip (3)
        URect SheetField(int col, int row)
        {
            if (row < 0) return col == 3 ? ModeRect() : RuleRowRect(col);
            URect r = PlayerRowRect(col);
            float y = r.y + r.height * 0.5f - 17, tx = r.x + TagW + 10, tw = SegW(0) + SegW(1) + SegW(2) + 2;
            if (row == 0) return new URect(tx, y, tw, 34);
            if (row == 3) return new URect(r.xMax - 64, y, 64, 34);
            return new URect(tx + tw + 10, y, r.xMax - (Teams ? 72.0f : 0.0f) - (tx + tw + 10), 34);
        }
        // the drawer's fields in keyboard / pad order; training: nothing to set (the dummy is set in the pause)
        List<(int col, int row)> SheetItems()
        {
            var items = new List<(int col, int row)>();
            if (training) { items.Add((0, 0)); return items; }
            foreach (int c in new[] { 3, 0, 1, 2 }) items.Add((c, -1));
            for (int c = 0; c < kCols; ++c)
            {
                items.Add((c, 0));
                if (slots[c].type == 2) items.Add((c, 2));
                if (slots[c].type != 0 && Teams) items.Add((c, 3));
            }
            return items;
        }
        string RulesLine()
        {
            var st = Settings.Current;
            return training ? "Entraînement · " + Controls.DeviceName(slots[0].device)
                : (Teams ? "En équipes" : "Chacun pour soi") + " · " + st.stocks + (st.stocks > 1 ? " vies" : " vie") +
                  (st.items ? " · Orbe" : " · Sans orbe") + (st.weapons ? " · Armes" : " · Sans armes");
        }
        URect RulesRect()
        {
            float tw = MathF.Max(Ui.CapsWidth("RÈGLES & MODE", 12, 0.14f) + 1.68f, TextWidth(RulesLine(), 11.5f, FontKind.Body));
            float w = MathF.Max(316.0f, 51.0f + tw + 11.0f + Ui.PKeyWidth("R", PadButton.Y, 22) + 10.0f);
            return wide ? new URect(MidX(90) - w * 0.5f, 66, w, 48) : new URect(Rl.kScreenW - 36 - w, 22, w, 48);
        }
        string Tip()
        {
            var st = Settings.Current;
            bool cpu10 = false;
            for (int c = 0; c < kCols; ++c) cpu10 |= slots[c].type == 2 && slots[c].level >= Fighter.kMaxCpuLevel;
            return training ? "Vies infinies · mannequin réglable en pause"
                : !Ready ? (Array.FindAll(slots, s => s.type != 0).Length >= 2 ? "Il faut un combattant dans chaque équipe." : "Il faut au moins 2 combattants.")
                : !st.items ? "Sans orbe, personne ne pourra lancer son ultime."
                : cpu10 ? "Niveau 10 : l'ordinateur frappe deux fois plus fort."
                : st.weapons ? "Tout le monde commence à mains nues." : "Sans armes : tout le combat à mains nues.";
        }
        public void OpenRules()
        {
            (rulesOpen, rulesSel) = (true, 0);
            Audio.Play(Sfx.MenuSelect);
        }

        // Up / down a field, left / right (or the attack key, a step back) its value; R, Y, ENTRÉE, ÉCHAP or a click outside close it.
        void UpdateRules(Controls.MenuNav nav, bool sheetKey)
        {
            var items = SheetItems();
            int n = items.Count;
            bool teams = Teams;
            rulesSel = Math.Clamp(rulesSel, 0, n - 1);
            if (sheetKey || nav.start || nav.back && !nav.prev || Ui.Clicked(CloseRect()) || Ui.Clicked(ValidateRect()) || Ui.MousePressed && !InSheet(Ui.MousePos))
            {
                rulesOpen = false;
                Audio.Play(Sfx.MenuBack);
                return;
            }
            if (nav.up || nav.down)
            {
                rulesSel = (rulesSel + (nav.down ? 1 : n - 1)) % n;
                Audio.Play(Sfx.MenuMove, 0.6f);
            }
            var (col, row) = items[rulesSel];
            int dx = (nav.right ? 1 : 0) - (nav.left ? 1 : 0);
            if (row < 0 && col == 3)  // the mode: left, each for themselves; right, teams
            {
                if (dx < 0 && teams || dx > 0 && !teams || nav.confirm) ChangeField(3, -1, 1, nav.device);
            }
            else
            {
                if (dx != 0) ChangeField(col, row, dx, nav.device);
                if (nav.confirm) ChangeField(col, row, 1, nav.device);
                if (nav.prev) ChangeField(col, row, -1, nav.device);
            }
            for (int i = 0; i < n; ++i)  // the mouse: the field under it is focused; a click on its left half goes back (the toggle: the part clicked)
            {
                var (c, r) = items[i];
                URect f = SheetField(c, r);
                if (!Ui.Hovered(f)) continue;
                if (Ui.MouseMoved || Ui.MousePressed) rulesSel = i;
                if (!Ui.MousePressed) break;
                bool leftHalf = Ui.MousePos.x < FieldSplit(f, c, r);
                if (r < 0 && c == 3) { if (leftHalf == teams) ChangeField(3, -1, 1, -1); }
                else if (r == 0)
                {
                    for (int k = 0; k < 3; ++k)
                        if (Ui.Hovered(ToggleSeg(f, k)) && kSegType[k] != slots[c].type)
                            ChangeField(c, 0, (kSegType[k] - slots[c].type + 3) % 3 == 1 ? 1 : -1, -1);
                }
                else ChangeField(c, r, leftHalf && r != 3 ? -1 : 1, -1);
                break;
            }
        }

        public Result Update(Controls.MenuNav nav)
        {
            ++frames;
            int was = slots[0].device, who = Claim(slots, true, training);
            if (who >= 0)  // that press only takes the card
            {
                if (OwnedCard(was) < 0) cur[was].on = false;  // the device player 1 left
                cur[slots[who].device] = (true, who, 1);
                Audio.Play(Sfx.MenuSelect);
                return Result.Stay;
            }
            bool sheetKey = (UnityEngine.InputSystem.Keyboard.current?.rKey.wasPressedThisFrame ?? false) || Controls.PadAnyPressed(PadButton.Y);
            if (rulesOpen) { UpdateRules(nav, sheetKey); return Result.Stay; }  // the drawer takes every device
            if (sheetKey || Ui.Clicked(RulesRect())) { OpenRules(); return Result.Stay; }
            for (int d = 0; d < Controls.kDeviceCount && !rulesOpen; ++d) Steer(d, Controls.ReadMenuNavFor(d));
            if (rulesOpen) return Result.Stay;
            Layout();
            // the mouse: a card picks the card the tiles go to, a click on a free card or a plate changes who plays it
            for (int col = 0; col < Cols; ++col)
            {
                if (!Shown(col) || !Ui.Hovered(Panel(col))) continue;
                cssCol = col;
                if (Human(col) && Ui.Clicked(KeysRect(col, 0))) ChangeField(col, 4, Ui.MousePos.x < KeysRect(col, 0).center.x ? -1 : 1, -1);
                else if (Ui.MousePressed && (!Joined(col) || Ui.Hovered(PlateRect(col, Who(col), How(col), 0)))) ChangeField(col, 0, 1, -1);
            }
            for (int i = 0; i <= shipped; ++i)
            {
                if (!Ui.Clicked(TileRect(i))) continue;
                if (!Joined(cssCol)) AssignDevice(slots, cssCol, FreeDevice(slots, cssCol));
                slots[cssCol].character = i;
                Announce(cssCol);
            }
            if (nav.start || Ui.Clicked(GoRect()))
            {
                Audio.Play(Ready ? Sfx.MenuSelect : Sfx.MenuBack);
                return Ready ? Result.Next : Result.Stay;
            }
            if (!nav.back || nav.prev) return Result.Stay;  // K, / and pavé 2 step a field back (Steer), not out
            Audio.Play(Sfx.MenuBack);
            return Result.Back;
        }

        public void Draw(float t)
        {
            Layout();
            float sec = frames / 60.0f;
            float In(float s, float delay, float len) => Ui.Seg(s, delay, delay + len);
            float Up(float delay) => Ui.Seg(sec, delay, delay + 0.4f, 0.2f, 0.8f, 0.2f);  // rising 12 px as it fades in
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);
            const FontKind kB = FontKind.Body;
            void Ring(URect f) => Rl.DrawRectangleLinesEx(f.x - 3, f.y - 3, f.width + 6, f.height + 6, 2.0f, Ui.kBlue);  // the focus
            bool CursorOn(int col, int row) => Array.Exists(cur, c => c.on && c.col == col && RowOf(col, c.row) == row);
            var tagAt = new Vector2[kCols, 3];  // where the cursors' tags go on each card's plate (0), fighter (1) and preset (2)
            if (!wide) Ui.Caps(training ? "ENTRAÎNEMENT" : "CHOIX DES COMBATTANTS", 36, 30 + 0.534f * 12, 12, 0.3f, Rl.WithAlpha(Ui.kSilver, Up(0.2f)));
            for (int col = 0; col < Cols; ++col)
            {
                if (!Shown(col)) continue;
                bool L = side[col] == 0, free = !Joined(col);
                CharacterDef d = Def(col);
                int seen = free ? -2 : slots[col].character;  // a fighter that changes comes in again
                if (seen != pickSeen[col]) (pickSeen[col], pickAt[col]) = (seen, frames);
                var (fill, deep) = free ? (Ui.kNightUp, new Color32(14, 21, 56, 255)) : d != null ? Ui.Flood(d.hero) : (Ui.kDim, new Color32(58, 68, 99, 255));
                float since = (frames - pickAt[col]) / 60.0f, ox = (L ? -560.0f : 560.0f) * (1.0f - In(sec, 0.0f, 0.45f));
                if (!wide)  // menus.cpp four cards: his colour, his feet on the night plate, his name and stats in a line under it
                {
                    float a = In(sec, 0.1f + 0.05f * col, 0.45f), dy = 40.0f * (1.0f - a), x0 = 151.0f + col * 296.0f;
                    Rl.PushMatrix(Matrix4x4.Translate(new Vector3(0, dy, 0)));
                    Ui.Lean(x0, x0 + kCardW - 34, Rl.WithAlpha(fill, a), Ui.kLean, kCardY0, kCardInfo);
                    Ui.Lean(x0 + kCardW - 34, x0 + kCardW, Rl.WithAlpha(deep, a), Ui.kLean, kCardY0, kCardInfo);
                    Ui.Lean(x0, x0 + kCardW, Rl.WithAlpha(Ui.kNightUp, a), Ui.kLean, kCardInfo, kCardY1);
                    Ui.Lean(x0, x0 + kCardW, Rl.WithAlpha(Ui.kSilver, a), Ui.kLean, kCardInfo - 1, kCardInfo + 1);
                    float fa4 = MathF.Min(a, In(since, 0.0f, 0.3f));
                    if (d != null && FighterArt.ClipInfo(d, FighterArt.kSheetIdle, out _, out float fw4, out float fh4, out _))
                    {
                        Rl.BeginClip(CardLeft(col, kCardInfo), kCardY0 + dy, CardLeft(col, kCardY0) + kCardW, kCardInfo + dy);
                        TitleScreen.Figure(d, t + col * 0.37f, CardLeft(col, kCardInfo - fh4) + (kCardW - fw4 * 2.0f) * 0.5f, kCardInfo, 2.0f, false, fa4);
                        Rl.EndClip();
                    }
                    else if (!free)
                        Ui.Big("?", CardLeft(col, 360) + (kCardW - Ui.BigWidth("?", 240, Ui.Face.Cond)) * 0.5f, 264, 240, Ui.Face.Cond,
                               Rl.WithAlpha(Ui.kNight, 0.3f * fa4), 0.84f, 0.0f, 0.0f, Ui.kNight);
                    if (free)
                    {
                        string who4 = $"J{col + 1}";
                        float cx = CardLeft(col, 330) + kCardW * 0.5f;
                        Ui.BigHollow(who4, cx - Ui.BigWidth(who4, 120, Ui.Face.Cond) * 0.5f, 250, 120, Ui.Face.Cond, 2.0f, Rl.WithAlpha(Ui.kSilver, 0.55f * a));
                        float kw = Ui.PKeyWidth("START", PadButton.Start, 24), lw = TextWidth("Rejoindre", 14, kB);
                        var jr = new URect(CardLeft(col, 400) + (kCardW - kw - 8 - lw) * 0.5f, 388, kw + 8 + lw, 24);
                        Ui.PKey("START", PadButton.Start, jr.x, jr.y, 24, false, a);
                        DrawText("Rejoindre", jr.x + kw + 8, jr.y + (24 - 1.21f * 14) * 0.5f, 14, Rl.WithAlpha(Ui.kSilver, a), kB);
                        string sub4 = JoinHow;
                        DrawText(sub4, CardLeft(col, 430) + (kCardW - TextWidth(sub4, 12, kB)) * 0.5f, 422, 12, Rl.WithAlpha(Ui.kMist, a), kB);
                        if (CursorOn(col, 0) || Ui.Hovered(Panel(col))) Ring(new URect(jr.x - 10, jr.y - 8, jr.width + 20, 60));
                        tagAt[col, 0] = V(jr.x - 10, jr.y - 36 + dy);
                        Rl.PopMatrix();
                        continue;
                    }
                    string who = Who(col), how = How(col);
                    var c = PlateRect(col, who, how, 0);
                    float whoW = Ui.CapsWidth(who, 11, 0.08f), hs = 10.0f;
                    while (hs > 7.0f && 28.0f + whoW + Ui.CapsWidth(how, hs, 0.16f) > c.width) hs -= 0.5f;
                    Rl.DrawRectangleRec(c.x, c.y, c.width, c.height, Rl.WithAlpha(Ui.kNight, a));
                    Ui.Caps(who, c.x + 9, c.y + 13, 11, 0.08f, Rl.WithAlpha(Mark(col), a));
                    Ui.Caps(how, c.x + 19 + whoW, c.y + 13, hs, 0.16f, Rl.WithAlpha(Ui.kSilver, a));
                    if (CursorOn(col, 0) || Ui.Hovered(c)) Ring(c);
                    tagAt[col, 0] = V(c.xMax + 8, c.y + 4 + dy);
                    if (Human(col))
                    {
                        URect kr = KeysRect(col, 0);
                        DrawKeys(col, 0, a);
                        if (CursorOn(col, 2) || Ui.Hovered(kr)) Ring(kr);
                        tagAt[col, 2] = V(kr.x, kr.y - 24 + dy);
                    }
                    string art4 = d != null ? MatchScreen.Fiche(d).art : "";
                    string lab4 = d == null ? "N° ? · TIRÉ AU SORT" : "N° " + d.id.Substring(1) + (art4 == "" ? "" : " · " + art4.ToUpperInvariant());
                    Rl.DrawRectangleRec(CardLeft(col, 545) + 14, 536, 14.0f + Ui.CapsWidth(lab4, 10, 0.2f), 18, Rl.WithAlpha(fill, a));
                    Ui.Caps(lab4, CardLeft(col, 545) + 21, 545, 10, 0.2f, Rl.WithAlpha(Ui.kNight, a));
                    string nick4 = d != null ? Nick(d) : "ALÉATOIRE";
                    float ns = 34.0f;
                    while (ns > 20.0f && Ui.BigWidth(nick4, ns, Ui.Face.Cond) > kCardW - 40) ns -= 1.0f;
                    Ui.Big(nick4, CardLeft(col, 575) + 14, 562 + (34.0f - ns) * 0.84f, ns, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0.0f, 0.0f, Ui.kNight);
                    if (d != null)
                    {
                        int[] b = StatBars(d);
                        float x = CardLeft(col, 616) + 14;
                        for (int k = 0; k < 5; ++k)
                        {
                            Ui.Caps(kStatName[k].abbr, x, 616, 10, 0.1f, Rl.WithAlpha(Ui.kMist, a));
                            x += Ui.CapsWidth(kStatName[k].abbr, 10, 0.1f) + 5;
                            Ui.Exo(b[k].ToString(), x, 621, 14, Rl.WithAlpha(Rl.WHITE, a));
                            x += Ui.ExoWidth(b[k].ToString(), 14) + 11;
                        }
                    }
                    tagAt[col, 1] = V(CardLeft(col, 520) + kCardW - 14, kCardInfo - 26 + dy);
                    Rl.PopMatrix();
                    continue;
                }
                // his colour, his name scrolling in it tone on tone (the right one the other way, slower), cut by the blade
                Ui.Lean(L ? -400 + ox : 1032 + ox, L ? 400 + ox : 1700 + ox, fill);
                Ui.Lean(L ? 400 + ox : 912 + ox, L ? 520 + ox : 1032 + ox, deep);
                string word = (free ? $"J{col + 1}" : d != null ? Nick(d) : "HASARD") + " ";
                float ww = Ui.BigWidth(word, 300, Ui.Face.Cond), off = (t * 3.0f * ww / (L ? 36.0f : 44.0f)) % (3.0f * ww);
                Ui.BigClip((L ? 520.0f : 912.0f) + ox, L);
                for (int k = 0, copies = (int)(Rl.kScreenW / ww) + 5; k < copies; ++k)
                    Ui.BigHollow(word, (L ? -off : -3.0f * ww + off) + k * ww + ox, 70, 300, Ui.Face.Cond, 2.0f, Rl.WithAlpha(Ui.kNight, 0.18f));
                Ui.BigClipOff();
                Ui.Lean(L ? 518 + ox : 910 + ox, L ? 522 + ox : 914 + ox, Ui.kSilver);

                // the fighter x4 facing the other, centred in his side; he slides in again when he changes
                float fa = MathF.Min(In(sec, 0.14f, 0.6f), In(since, 0.0f, 0.3f));
                float fdx = (L ? -1.0f : 1.0f) * (90.0f * (1.0f - In(sec, 0.14f, 0.6f)) + 40.0f * (1.0f - In(since, 0.0f, 0.3f)));
                if (d == null && !free)  // drawn at random: a "?" tone on tone
                    Ui.Big("?", (L ? 214.0f : 1066.0f) - Ui.BigWidth("?", 420, Ui.Face.Cond) * 0.5f + fdx, 150, 420, Ui.Face.Cond,
                           Rl.WithAlpha(Ui.kNight, 0.3f * fa), 0.84f, 0.0f, 0.0f, Ui.kNight);
                else if (FighterArt.ClipInfo(d, FighterArt.kSheetIdle, out _, out float fw, out _, out _))
                    TitleScreen.Figure(d, t + col * 0.37f, (L ? 192.0f : 1032.0f) - fw * 2.0f + fdx, Rl.kScreenH, 4.0f, !L, fa);

                if (free)  // nobody plays it yet: how to join
                {
                    float a = Up(0.3f), dy = 12.0f * (1.0f - a), cx = L ? 214.0f : 1066.0f;
                    string who = $"J{col + 1}";
                    Ui.BigHollow(who, cx - Ui.BigWidth(who, 160, Ui.Face.Cond) * 0.5f, 236 + dy, 160, Ui.Face.Cond, 2.0f, Rl.WithAlpha(Ui.kSilver, 0.55f * a));
                    float kw = Ui.PKeyWidth("START", PadButton.Start, 26), lw = TextWidth("Rejoindre", 16, kB);
                    var jr = new URect(cx - (kw + 10 + lw) * 0.5f, 404 + dy, kw + 10 + lw, 26);
                    Ui.PKey("START", PadButton.Start, jr.x, jr.y, 26, false, a);
                    DrawText("Rejoindre", jr.x + kw + 10, jr.y + (26 - 1.21f * 16) * 0.5f, 16, Rl.WithAlpha(Ui.kSilver, a), kB);
                    string sub = JoinHow;
                    DrawText(sub, cx - TextWidth(sub, 13, kB) * 0.5f, jr.y + 38, 13, Rl.WithAlpha(Ui.kMist, a), kB);
                    if (CursorOn(col, 0) || Ui.Hovered(Panel(col)))
                        Ring(new URect(jr.x - 12, jr.y - 10, jr.width + 24, 70));
                    tagAt[col, 0] = V(jr.x - 12, jr.y - 38);
                    continue;
                }
                // who plays him, on a night plate on top: his tag in his colour, his device or level
                {
                    float a = Up(0.3f), dy = 12.0f * (1.0f - a);
                    string who = Who(col), how = How(col);
                    float whoW = Ui.CapsWidth(who, 12, 0.08f) + 0.96f;
                    var c = PlateRect(col, who, how, dy);
                    Rl.DrawRectangleRec(c.x, c.y, c.width, c.height, Rl.WithAlpha(Ui.kNight, a));
                    Ui.Caps(who, L ? c.x + 10 : c.xMax - 10 - whoW, c.y + 14, 12, 0.08f, Rl.WithAlpha(Mark(col), a));
                    Ui.Caps(how, L ? c.x + 20 + whoW : c.x + 10, c.y + 14, 11, 0.2f, Rl.WithAlpha(Ui.kSilver, a));
                    if (CursorOn(col, 0) || Ui.Hovered(c)) Ring(c);
                    tagAt[col, 0] = L ? V(c.xMax + 10, c.y + 5) : V(c.x - 10, c.y + 5);
                    if (Human(col))
                    {
                        URect kr = KeysRect(col, dy);
                        DrawKeys(col, dy, a);
                        if (CursorOn(col, 2) || Ui.Hovered(kr)) Ring(kr);
                        tagAt[col, 2] = L ? V(kr.xMax + 10, kr.y + 5) : V(kr.x - 10, kr.y + 5);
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
                    tagAt[col, 1] = V(L ? 36.0f : Rl.kScreenW - 36.0f, top - 60.0f);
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
            if (wide)
            {
                float a = Up(0.2f);
                string head = training ? "ENTRAÎNEMENT" : "CHOIX DES COMBATTANTS";
                Ui.Caps(head, MidX(36) - Ui.CapsWidth(head, 12, 0.3f) * 0.5f, 30 + 12.0f * (1.0f - a) + 0.534f * 12, 12, 0.3f, Rl.WithAlpha(Ui.kSilver, a));
            }
            {  // the rules button
                float a = Up(0.26f);
                URect b = RulesRect();
                b.y += 12.0f * (1.0f - a);
                bool onIt = Array.Exists(cur, c => c.on && c.row < 0);
                if (onIt || Ui.Hovered(b)) Rl.DrawRectangleRec(b.x, b.y, b.width, b.height, Rl.WithAlpha(Ui.kSilver, 0.08f * a));
                Rl.DrawRectangleLinesEx(b.x, b.y, b.width, b.height, 1.0f, Rl.WithAlpha(kRim, 0.3f * a));
                Rl.DrawRectangleRec(b.x + 6, b.y + 7, 34, 34, Rl.WithAlpha(Ui.kSilver, a));
                Ui.DrawIcon(Icon.Sliders, V(b.x + 23, b.y + 24), 20, Rl.WithAlpha(Ui.kNight, a), 1.9f);
                Ui.Caps("RÈGLES & MODE", b.x + 51, b.y + 15.05f, 12, 0.14f, Rl.WithAlpha(Ui.kSilver, a));
                DrawText(RulesLine(), b.x + 51, b.y + 25.6f, 11.5f, Rl.WithAlpha(Ui.kMist, a), kB);
                Ui.PKey("R", PadButton.Y, b.xMax - 10 - Ui.PKeyWidth("R", PadButton.Y, 22), b.y + 13, 22, false, a);
                if (onIt) Ring(b);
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
                    bool roomy = d.id is "h01" or "h02" or "h03";  // their portraits leave room around them: framed larger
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
                int[] pickers = Array.FindAll(new[] { 0, 1, 2, 3 }, c => c < Cols && Joined(c) && slots[c].character == i);
                int first = pickers.Length > 0 ? pickers[0] : -1;
                if (first >= 0) Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, 3.0f, Rl.WithAlpha(Mark(first), a));
                else if (Ui.Hovered(rr)) Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, 2.0f, Rl.WithAlpha(Ui.kSilver, a));
                else Rl.DrawRectangleLinesEx(rr.x, rr.y, rr.width, rr.height, 1.0f, Rl.WithAlpha(new Color32(214, 226, 255, 255), (d == null ? 0.3f : 0.16f) * a));
                float tx = rr.xMax;
                foreach (int c in pickers)  // who picked it, in the corner
                {
                    string who = Who(c);
                    float tw = 12.0f + Ui.CapsWidth(who, 10, 0.08f) + 0.8f;
                    tx -= tw;
                    Rl.DrawRectangleRec(tx, rr.y, tw, 18, Rl.WithAlpha(Mark(c), a));
                    Ui.Caps(who, tx + 6, rr.y + 9, 10, 0.08f, Rl.WithAlpha(Ui.kNight, a));
                    tx -= 2;
                }
            }
            {
                string help = training ? "← → ou un clic pour choisir · le dé : un combattant au hasard" : $"← → combattant · {(wide ? "↑" : "↓")} tes touches · START : rejoindre";
                float a = Up(0.58f);
                DrawText(help, (wide ? MidX(351) : Rl.kScreenW * 0.5f) - TextWidth(help, 12, kB) * 0.5f, (wide ? 344.0f : 186.0f) + 12.0f * (1.0f - a), 12, Rl.WithAlpha(Ui.kMist, a), kB);
            }
            if (!wide)  // the tip and the keys bottom left
            {
                DrawText(Tip(), 36, 650, 13, Rl.WithAlpha(Ready ? Ui.kSilver : Ui.kSplitR, Up(0.5f)), kB);
                float a = Up(0.55f), x = 36;
                x += Ui.PKey("ESPACE", PadButton.A, x, 676, 22, false, a) + 8;
                DrawText("Choisir", x, 676 + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, a), kB);
                x += TextWidth("Choisir", 12, kB) + 28;
                x += Ui.PKey("ÉCHAP", PadButton.B, x, 676, 22, false, a) + 8;
                DrawText("Retour", x, 676 + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, a), kB);
            }
            // Head to head, as on a match night: the left one's bars grow to the left, the right one's to the right
            int sl = Array.IndexOf(side, 0), sr = Array.IndexOf(side, 1);
            int[][] bars = { wide && Def(sl) is CharacterDef d0 ? StatBars(d0) : null, wide && Def(sr) is CharacterDef d1 ? StatBars(d1) : null };
            if (wide)
            {
                float a = Up(0.6f);
                Ui.Caps("FACE-À-FACE", MidX(378) - Ui.CapsWidth("FACE-À-FACE", 11, 0.3f) * 0.5f, 372 + 12.0f * (1.0f - a) + 0.534f * 11, 11, 0.3f,
                        Rl.WithAlpha(Ui.kSilver, a));
            }
            float grow = Ui.Seg(sec, 0.7f, 1.4f, 0.2f, 0.8f, 0.2f);
            for (int k = 0; k < 5 && wide; ++k)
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
                    if (l0 < lx + 8) Rl.DrawRectangleRec(l0, top + 8, lx + 8 - l0, 6, j < v0 ? Rl.WithAlpha(Mark(sl), a) : Rl.WithAlpha(Ui.kSilver, 0.14f * a));
                    if (r1 > rx) Rl.DrawRectangleRec(rx, top + 8, r1 - rx, 6, j < v1 ? Rl.WithAlpha(Mark(sr), a) : Rl.WithAlpha(Ui.kSilver, 0.14f * a));
                }
                string sn = kStatName[k].full;
                Ui.Big(sn, x + 170 - Ui.BigWidth(sn, 15, Ui.Face.Cond, 0.06f) * 0.5f, top, 15, Ui.Face.Cond, Rl.WithAlpha(Ui.kMist, a), 22.0f / 15.0f, 0.06f, 0.0f, Ui.kNight);
            }
            if (wide)
            {
                string tip = Tip();
                float a = Up(0.82f);
                DrawText(tip, MidX(541) - TextWidth(tip, 12, kB) * 0.5f, 534 + 12.0f * (1.0f - a), 12, Rl.WithAlpha(Ui.kSilver, a), kB);
            }
            if (wide)
            {
                float a = Up(0.9f), y = 652 + 12.0f * (1.0f - a);
                float k1 = Ui.PKeyWidth("ESPACE", PadButton.A, 22), k2 = Ui.PKeyWidth("ÉCHAP", PadButton.B, 22);
                float t1 = TextWidth("Choisir", 12, kB), t2 = TextWidth("Retour", 12, kB);
                float x = MidX(663) - (k1 + t1 + k2 + t2 + 44) * 0.5f;
                x += Ui.PKey("ESPACE", PadButton.A, x, y, 22, false, a) + 8;
                DrawText("Choisir", x, y + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, a), kB);
                x += t1 + 28;
                x += Ui.PKey("ÉCHAP", PadButton.B, x, y, 22, false, a) + 8;
                DrawText("Retour", x, y + (22 - 14.52f) * 0.5f, 12, Rl.WithAlpha(Ui.kMist, a), kB);
            }
            {
                float a = Up(0.86f);
                URect g = GoRect();
                g.y += 12.0f * (1.0f - a);
                bool ready = Ready;
                Color32 gc = Rl.WithAlpha(!ready ? Ui.kDim : Ui.Hovered(g) ? Rl.WHITE : Ui.kSilver, a);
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
            // whose cursor is where: a tag in the player's colour by the field (on the right side and four cards' fighters, stacked to the left)
            var stacked = new int[kCols * 3 + 1];  // the last: the rules button, its tags on its top edge going right
            for (int dev = 0; dev < cur.Length; ++dev)
            {
                if (!cur[dev].on) continue;
                int col = cur[dev].col, row = RowOf(col, cur[dev].row), own = OwnedCard(dev);
                int slot = row < 0 ? kCols * 3 : row * kCols + col;
                Vector2 at = row < 0 ? V(RulesRect().x, RulesRect().y - 22) : tagAt[col, row];
                string label = own >= 0 ? $"J{own + 1}" : dev == Controls.kKeyboard1 ? "C1" : dev == Controls.kKeyboard2 ? "C2" : "M";
                bool left = row >= 0 && (wide ? side[col] != 0 : row == 1);
                float w = 12.0f + Ui.CapsWidth(label, 10, 0.08f) + 0.8f, x = left ? at.x - w - stacked[slot] * (w + 4) : at.x + stacked[slot] * (w + 4);
                ++stacked[slot];
                Rl.DrawRectangleRec(x, at.y, w, 18, own >= 0 ? Mark(own) : Ui.kBlue);
                Ui.Caps(label, x + 6, at.y + 9, 10, 0.08f, Ui.kNight);
            }
            if (rulesOpen) DrawRules(Ring);
            else rulesAnim = 0;
        }

        // the drawer over the dimmed screen, in from the right (menus.cpp)
        void DrawRules(Action<URect> ring)
        {
            const FontKind kB = FontKind.Body;
            float so = ++rulesAnim / 60.0f;
            var items = SheetItems();
            var sel = items[Math.Clamp(rulesSel, 0, items.Count - 1)];
            bool teams = Teams;
            var st = Settings.Current;
            bool Focus(int col, int row) => sel.col == col && sel.row == row || Ui.Hovered(SheetField(col, row));
            float Rin(float delay) => Ui.Seg(so, delay, delay + 0.36f);  // each line slides in after it
            void Label(string s, float y, float a) => Ui.Caps(s, kSX + 40.0f * (1.0f - a), y + 0.534f * 10, 10, 0.24f, Rl.WithAlpha(Ui.kMist, a));
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Rl.WithAlpha(Ui.kNight, 0.7f * Ui.Seg(so, 0.0f, 0.3f, 0.0f, 0.0f, 0.58f)));
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(640.0f * (1.0f - Ui.Seg(so, 0.0f, 0.42f)), 0.0f, 0.0f)));
            Rl.Quad(V(kSheetX, 0), V(Rl.kScreenW + 1, 0), V(Rl.kScreenW + 1, Rl.kScreenH), V(kSheetX - Ui.kLean * Rl.kScreenH, Rl.kScreenH), Ui.kNightUp);
            Ui.Lean(kSheetX - 4, kSheetX, Ui.kSilver);
            {
                float a = Ui.Seg(so, 0.18f, 0.58f), b = Rin(0.2f);
                Ui.Big("RÈGLES & MODE", kSX + 30.0f * (1.0f - a), 36, 60, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0.0f, 0.0f, Ui.kNight);
                DrawText(training ? "Clavier ou manette : appuie dessus, elle devient la tienne." : "Ce combat, et qui joue : un humain ou l'ordinateur.",
                         kSX + 40.0f * (1.0f - b), 96, 13, Rl.WithAlpha(Ui.kMist, b), kB);
                URect cl = CloseRect();
                if (Ui.Hovered(cl)) Rl.DrawRectangleRec(cl.x, cl.y, cl.width, cl.height, Rl.WithAlpha(Ui.kSilver, 0.1f));
                Rl.DrawRectangleLinesEx(cl.x, cl.y, cl.width, cl.height, 1.0f, Rl.WithAlpha(kRim, 0.2f));
                Ui.DrawIcon(Icon.Close, V(cl.x + 20, cl.y + 20), 18, Ui.kSilver, 1.8f);
            }
            if (!training)
            {
                Label("MODE DE JEU", 132, Rin(0.22f));
                float a = Rin(0.24f), dx = 40.0f * (1.0f - a);
                for (int k = 0; k < 2; ++k)
                {
                    URect c = ModeSeg(k);
                    c.x += dx;
                    bool chosen = (k == 1) == teams;
                    if (chosen) Rl.DrawRectangleRec(c.x, c.y, c.width, c.height, Rl.WithAlpha(Ui.kSilver, a));
                    else
                    {
                        if (Ui.Hovered(c)) Rl.DrawRectangleRec(c.x, c.y, c.width, c.height, Rl.WithAlpha(Ui.kSilver, 0.06f * a));
                        Rl.DrawRectangleLinesEx(c.x, c.y, c.width, c.height, 1.0f, Rl.WithAlpha(kRim, 0.2f * a));
                    }
                    Color32 ink = Rl.WithAlpha(chosen ? Ui.kNight : Ui.kMist, a);
                    string lab = k == 0 ? "CHACUN POUR SOI" : "EN ÉQUIPES";
                    float gx = c.x + (c.width - 27 - Ui.CapsWidth(lab, 11, 0.12f)) * 0.5f;
                    Ui.DrawIcon(k == 0 ? Icon.Person : Icon.Fighters, V(gx + 9, c.y + 24), 18, ink, 1.8f);
                    Ui.Caps(lab, gx + 27, c.y + 24, 11, 0.12f, ink);
                }
                URect m = ModeRect();
                if (Focus(3, -1)) ring(new URect(m.x + dx, m.y, m.width, m.height));
                Label("RÈGLES", 224, Rin(0.26f));
                string[] labels = { "VIES", "CLASH ORB", "ARMES" }, helps = { "Par combattant", "La seule source des ultimes", "Elles tombent sur l'arène" };
                for (int i = 0; i < 3; ++i)
                {
                    float b = Rin(0.28f + 0.03f * i);
                    URect rr = RuleRowRect(i);
                    rr.x += 40.0f * (1.0f - b);
                    bool foc = Focus(i, -1);
                    if (Ui.Hovered(rr)) Rl.DrawRectangleRec(rr.x, rr.y, rr.width, rr.height, Rl.WithAlpha(Ui.kSilver, 0.04f * b));
                    Rl.DrawRectangleRec(rr.x, rr.yMax - 1, rr.width, 1, Rl.WithAlpha(kRim, 0.12f * b));
                    Ui.Big(labels[i], rr.x, rr.y + 4.66f, 24, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, b), 0.84f, 0.04f, 0.0f, Ui.kNight);
                    DrawText(helps[i], rr.x, rr.y + 28.82f, 12, Rl.WithAlpha(Ui.kMist, b), kB);
                    float vx = rr.xMax - 126, cy = rr.y + rr.height * 0.5f;
                    Color32 chev = Rl.WithAlpha(foc ? Ui.kSilver : Ui.kMist, b);
                    Ui.DrawIcon(Icon.ChevronL, V(vx + 16, cy), 16, chev, 2.0f);
                    Ui.DrawIcon(Icon.ChevronR, V(vx + 110, cy), 16, chev, 2.0f);
                    if (i == 0) Ui.Exo(st.stocks.ToString(), vx + 63 - Ui.ExoWidth(st.stocks.ToString(), 27) * 0.5f, cy + 10.77f, 27, Rl.WithAlpha(Rl.WHITE, b));
                    else
                    {
                        bool yes = i == 1 ? st.items : st.weapons;
                        string v = yes ? "OUI" : "NON";
                        Ui.Caps(v, vx + 63 - Ui.CapsWidth(v, 13, 0.12f) * 0.5f, cy, 13, 0.12f, Rl.WithAlpha(yes ? Ui.kSilver : Ui.kMist, b));
                    }
                    if (foc) ring(rr);
                }
            }
            else
            {
                Label("ENTRAÎNEMENT", 132, Rin(0.22f));
                float a = Rin(0.24f), y = 152;
                foreach (string l in MatchScreen.Wrap("Vies infinies, pas de minuteur. Le mannequin se règle dans le menu pause.", kSW, 18))
                {
                    DrawTextOutlined(l, kSX + 40.0f * (1.0f - a), y, 18, Rl.WithAlpha(Ui.kSilver, a), Ui.kInk, 2.0f);
                    y += 18 * 1.3f;
                }
            }

            // who plays: a human (on which device) or the computer (at which level), in which team
            Label("JOUEURS", RowsY - 20, Rin(0.37f));
            if (!training)
            {
                float a = Rin(0.37f);
                const string ia = "IA : niveaux 1 à 9, puis « 10 x2 »";
                DrawText(ia, kSX + kSW - TextWidth(ia, 11, kB) + 40.0f * (1.0f - a), RowsY - 22, 11, Rl.WithAlpha(Ui.kMist, a), kB);
            }
            for (int c = 0; c < kCols; ++c)
            {
                float a = Rin(0.4f + 0.03f * c), dx = 40.0f * (1.0f - a);
                URect rw = PlayerRowRect(c);
                var sl = slots[c];
                int type = training ? (c == 0 ? 1 : 2) : sl.type;
                float cy = rw.y + rw.height * 0.5f;
                string who = training && c == 1 ? "CIBLE" : $"J{c + 1}";
                Rl.DrawRectangleRec(rw.x + dx, cy - 13, TagW, 26, Rl.WithAlpha(Tint(c), a));
                Ui.Caps(who, rw.x + dx + (TagW - Ui.CapsWidth(who, 12, 0.08f)) * 0.5f, cy, 12, 0.08f, Rl.WithAlpha(Ui.kNight, a));
                URect f0 = SheetField(c, 0), f2 = SheetField(c, 2);
                f0.x += dx;
                f2.x += dx;
                Rl.DrawRectangleLinesEx(f0.x, f0.y, f0.width, f0.height, 1.0f, Rl.WithAlpha(kRim, 0.2f * a));
                if (training)  // you, and the dummy: nothing to choose here
                {
                    string v = c == 0 ? "VOUS" : "MANNEQUIN";
                    Ui.Caps(v, f0.x + (f0.width - Ui.CapsWidth(v, 10, 0.1f)) * 0.5f, cy, 10, 0.1f, Rl.WithAlpha(Ui.kMist, a));
                }
                else
                {
                    for (int k = 0; k < 3; ++k)  // HUMAIN, IA, nobody
                    {
                        URect g = ToggleSeg(f0, k);
                        bool chosen = type != 0 && type == kSegType[k];
                        if (chosen) Rl.DrawRectangleRec(g.x, g.y, g.width, g.height, Rl.WithAlpha(Ui.kSilver, a));
                        else if (Ui.Hovered(g)) Rl.DrawRectangleRec(g.x, g.y, g.width, g.height, Rl.WithAlpha(Ui.kSilver, 0.08f * a));
                        Color32 ink = Rl.WithAlpha(chosen ? Ui.kNight : Ui.kMist, a);
                        if (k < 2) Ui.Caps(kSegLabel[k], g.x + 10, cy, 10, 0.1f, ink);
                        else Rl.DrawRectangleRec(g.x + g.width * 0.5f - 6, cy - 1, 12, 2, ink);
                    }
                    if (Focus(c, 0)) ring(f0);
                }
                if (type == 0)  // a free card
                {
                    DrawText("START sur une manette", f2.x, cy - 1.21f * 6, 12, Rl.WithAlpha(Ui.kMist, a), kB);
                    continue;
                }
                if (training && c == 1)
                {
                    const string v = "RÉGLABLE EN PAUSE";
                    Rl.DrawRectangleLinesEx(f2.x, f2.y, f2.width, f2.height, 1.0f, Rl.WithAlpha(kRim, 0.12f * a));
                    Ui.Caps(v, f2.x + (f2.width - Ui.CapsWidth(v, 10, 0.12f)) * 0.5f, cy, 10, 0.12f, Rl.WithAlpha(Ui.kMist, a));
                }
                else  // its device (and which gamepad it is), or its level between two arrows
                {
                    bool foc = type == 2 && Focus(c, 2);
                    if (type == 2) Rl.DrawRectangleLinesEx(f2.x, f2.y, f2.width, f2.height, 1.0f, Rl.WithAlpha(kRim, 0.2f * a));
                    Color32 chev = Rl.WithAlpha(foc ? Ui.kSilver : Ui.kMist, a);
                    if (type == 2) Ui.DrawIcon(Icon.ChevronL, V(f2.x + 16, cy), 14, chev, 2.0f);
                    if (type == 2) Ui.DrawIcon(Icon.ChevronR, V(f2.xMax - 16, cy), 14, chev, 2.0f);
                    bool plugged = type != 1 || Controls.DeviceAvailable(sl.device);
                    string sub = type != 1 ? null : !plugged ? "non branchée" : sl.device >= Controls.kPad1 ? Controls.PadModel(sl.device - Controls.kPad1) : null;
                    string v = type == 1 ? Controls.DeviceName(sl.device).ToUpperInvariant() : sl.level >= Fighter.kMaxCpuLevel ? "NIVEAU 10 X2" : "NIVEAU " + sl.level;
                    float mid = f2.x + f2.width * 0.5f, room = f2.width - 64, vs = 10.0f;
                    while (vs > 7.0f && Ui.CapsWidth(v, vs, 0.12f) > room) vs -= 0.5f;
                    Ui.Caps(v, mid - Ui.CapsWidth(v, vs, 0.12f) * 0.5f, sub != null ? cy - 6 : cy, vs, 0.12f, Rl.WithAlpha(Ui.kSilver, a));
                    if (sub != null)
                    {
                        float ss = 10.0f;
                        while (ss > 7.0f && TextWidth(sub, ss, kB) > room) ss -= 0.5f;
                        DrawText(sub, mid - TextWidth(sub, ss, kB) * 0.5f, cy + 1, ss, Rl.WithAlpha(plugged ? Ui.kMist : Ui.kSplitR, a), kB);
                    }
                    if (foc) ring(f2);
                }
                if (teams)
                {
                    URect f3 = SheetField(c, 3);
                    f3.x += dx;
                    Rl.DrawRectangleRec(f3.x, f3.y, f3.width, f3.height, Rl.WithAlpha(Tint(c), a));
                    string tn = TeamName(SlotTeam(c));
                    Ui.Caps(tn, f3.x + (f3.width - Ui.CapsWidth(tn, 10, 0.1f)) * 0.5f, cy, 10, 0.1f, Rl.WithAlpha(Ui.kNight, a));
                    if (Focus(c, 3)) ring(f3);
                }
            }

            // the foot: what the rules mean (or what is missing), and done
            {
                float a = Rin(0.48f), b = Rin(0.5f), ts = 13.0f;
                string tip = Tip();
                while (ts > 9.0f && TextWidth(tip, ts, kB) > kSW) ts -= 0.5f;
                DrawText(tip, kSX + 40.0f * (1.0f - a), 624, ts, Rl.WithAlpha(Ready ? Ui.kSilver : Ui.kSplitR, a), kB);
                URect vr = ValidateRect();
                vr.x += 40.0f * (1.0f - b);
                Color32 vc = Rl.WithAlpha(Ui.Hovered(vr) ? Rl.WHITE : Ui.kSilver, b);
                Rl.Quad(V(vr.x + 11, vr.y), V(vr.xMax, vr.y), V(vr.xMax - 11, vr.yMax), V(vr.x, vr.yMax), vc);
                float kw = Ui.PKeyWidth("ENTRÉE", PadButton.Start, 22), vw = Ui.CapsWidth("VALIDER", 16, 0.14f) + 2.24f;
                float x = vr.x + (vr.width - kw - 12 - vw) * 0.5f;
                InkKey("ENTRÉE", PadButton.Start, x, vr.y + 15, b);
                Ui.Caps("VALIDER", x + kw + 12, vr.y + 26, 16, 0.14f, Rl.WithAlpha(Ui.kNight, b));
            }
            Rl.PopMatrix();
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
            StageArt.DrawBackground(cur.theme, -40.0f + MathF.Sin(t * 0.045f) * 40.0f, -40.0f, true);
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
                float fs = 72.0f;
                while (Ui.BigWidth(name, fs, Ui.Face.Cond) > 470.0f) fs -= 1.0f;  // on one line: the plan needs the rest of the height
                Ui.Big(name, x, 112 + dy, fs, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0.0f, 0.0f, Ui.kNight);
                float y = 112 + dy + 0.84f * fs + 12;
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

        // The arena seen from far: x -700..700 (wider when a cliff stands further out), y -320..140 (feet on the ground at 0);
        // grounds cyan, thin platforms a white line, a moving one swinging over its dashed course; the legend under it.
        static void DrawMap(StageDef s, URect map, float t, float a, bool random)
        {
            Rl.DrawRectangleRec(map.x, map.y, map.width, map.height, Rl.WithAlpha(Ui.kNightUp, a));
            Rl.DrawRectangleLinesEx(map.x, map.y, map.width, map.height, 1.0f, Rl.WithAlpha(Ui.kSilver, 0.12f * a));
            float half = 700.0f;
            foreach (Platform p in s.platforms) half = MathF.Max(half, MathF.Max(-p.@base.x, p.@base.x + p.@base.w) + 20.0f);
            float Sx(float wx) => map.x + 10 + (wx + half) * 200.0f / half;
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
                        Rl.DrawRectangleRec(gx, gy, gw, MathF.Min(b.h * 130.0f / 460.0f, map.yMax - gy), Rl.WithAlpha(Ui.kBlue, 0.3f * a));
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
