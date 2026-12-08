using System;
using ClashHorizon.Core;
using UnityEngine;
using static ClashHorizon.Game.Common;
using URect = UnityEngine.Rect;

namespace ClashHorizon.Game
{
    // The match setup: both fighters, one or two players, the arena, then the fight.
    // shortcut: one screen instead of the old title, main menu, character and arena selects; the real ones come after the playable zip.
    public sealed class MenuScreen
    {
        public enum Result { Stay, Fight, Quit }
        static readonly string[] kRows = { "JOUEUR 1", "JOUEUR 2", "MODE", "ARÈNE", "COMBAT !", "QUITTER" };
        public readonly int[] fighters;
        public int stage, humans, sel = 4;
        readonly int shipped;

        public MenuScreen(int[] fighters, int stage, int humans, int shipped)
        {
            this.fighters = fighters;
            this.stage = stage < 0 ? 1 : stage;
            this.humans = Math.Max(1, humans);
            this.shipped = shipped;
        }

        static URect RowRect(int i) => new URect(440, 250 + i * 62, 400, 52);

        void Change(int row, int d)
        {
            if (row < 2) fighters[row] = (fighters[row] + d + shipped) % shipped;
            else if (row == 2) humans = 3 - humans;
            else if (row == 3) stage = (stage + d + Stage.List().Count) % Stage.List().Count;
            else return;
            Audio.Play(Sfx.MenuMove, 0.6f);
        }

        public Result Update(Controls.MenuNav nav)
        {
            int old = sel;
            if (nav.up) sel = (sel + kRows.Length - 1) % kRows.Length;
            if (nav.down) sel = (sel + 1) % kRows.Length;
            if (sel != old) Audio.Play(Sfx.MenuMove, 0.6f);
            if (nav.left) Change(sel, -1);
            if (nav.right) Change(sel, 1);
            for (int i = 0; i < kRows.Length; ++i)
            {
                var r = RowRect(i);
                if (Ui.MouseMoved && Ui.Hovered(r)) sel = i;
                if (!Ui.Clicked(r)) continue;
                sel = i;
                if (i < 4) Change(i, Ui.MousePos.x < r.center.x ? -1 : 1);  // the left half goes back, the right one on
                else nav.confirm = true;
            }
            if (!nav.confirm && !nav.start) return Result.Stay;
            if (sel == 5) { Audio.Play(Sfx.MenuBack); return Result.Quit; }
            if (sel < 4 && !nav.start) { sel++; Audio.Play(Sfx.MenuMove, 0.6f); return Result.Stay; }  // confirm walks down to the fight
            Audio.Play(Sfx.MenuSelect);
            return Result.Fight;
        }

        string Value(int row) => row switch
        {
            0 or 1 => Roster.All()[fighters[row]].name.ToUpperInvariant(),
            2 => humans == 1 ? "1 JOUEUR CONTRE CPU" : "2 JOUEURS",
            3 => Stage.List()[stage].name.ToUpperInvariant(),
            _ => ""
        };

        public void Draw(float t)
        {
            Rl.DrawRectangle(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);
            string title = "CLASH HORIZON";
            DrawTextOutlined(title, 640 - TextWidth(title, 64, FontKind.Title) / 2, 90, 64, Ui.kSilver, Ui.kNight);
            for (int p = 0; p < 2; ++p)
            {
                CharacterDef d = Roster.All()[fighters[p]];
                float x = p == 0 ? 230 : 1050;
                Ui.DrawArtDisc(d, new Vector2(x, 380), 130);
                Ui.Caps(d.name.ToUpperInvariant(), x - Ui.TrackedWidth(d.name.ToUpperInvariant(), 20, 0.12f) / 2, 545, 20, 0.12f, Ui.kSilver);
                string who = p == 1 && humans == 1 ? "CPU" : $"J{p + 1}";
                Ui.Caps(who, x - Ui.TrackedWidth(who, 14, 0.12f) / 2, 575, 14, 0.12f, Ui.kMist);
            }
            for (int i = 0; i < kRows.Length; ++i)
            {
                var r = RowRect(i);
                bool hot = sel == i;
                Color32 tc = hot ? Rl.WHITE : Ui.kSilver;
                if (i == 4)
                {
                    Rl.Quad(new Vector2(r.x + 12, r.y), new Vector2(r.xMax, r.y), new Vector2(r.xMax - 12, r.yMax), new Vector2(r.x, r.yMax),
                            hot ? Rl.WHITE : Ui.kSilver);
                    tc = Ui.kNight;
                }
                else
                {
                    if (hot) Rl.DrawRectangleRec(r.x, r.y, r.width, r.height, Rl.WithAlpha(Ui.kSilver, 0.08f));
                    Rl.DrawRectangleLinesEx(r.x, r.y, r.width, r.height, 1, Rl.WithAlpha(Ui.kSilver, hot ? 1.0f : 0.2f));
                }
                Ui.Caps(kRows[i], r.x + 20, r.center.y, 12, 0.12f, i == 4 ? tc : Ui.kMist);
                string v = Value(i);
                if (v == "") continue;
                float w = Ui.TrackedWidth(v, 14, 0.08f);
                Ui.Caps(v, r.xMax - 40 - w, r.center.y, 14, 0.08f, tc);
                if (hot && i < 4)
                {
                    Ui.ArrowTri(new Vector2(r.xMax - 52 - w, r.center.y), 6, -1, tc);
                    Ui.ArrowTri(new Vector2(r.xMax - 24, r.center.y), 6, 1, tc);
                }
            }
        }
    }
}
