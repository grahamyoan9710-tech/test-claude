using System;
using ClashHorizon.Core;
using UnityEngine;
using Rect = UnityEngine.Rect;
using static ClashHorizon.Game.Common;

namespace ClashHorizon.Game
{
    // screen_gallery.cpp, PERSONNAGES on the main menu: the fighters on plates; the chosen one live on a card of his
    // colour, his number huge behind; his sheet: style, weapons, transformation, skills.
    public sealed class GalleryScreen
    {
        readonly int count;
        public int sel;
        int frames, shownSel = -1, changedAt;

        public GalleryScreen(int count, int sel = 0) { this.count = count; this.sel = Math.Clamp(sel, 0, count - 1); }

        static Rect Plate(int i) => new Rect(44, 116 + i * 82, 310, 68);

        // true: back to the main menu
        public bool Update(Controls.MenuNav nav)
        {
            ++frames;
            int before = sel;
            if (nav.up) sel = (sel + count - 1) % count;
            if (nav.down) sel = (sel + 1) % count;
            for (int i = 0; i < count; ++i)
                if (Ui.Hovered(Plate(i)) && (Ui.MouseMoved || Ui.MousePressed)) sel = i;
            if (sel != before) Audio.Play(Sfx.MenuMove);
            if (nav.back) Audio.Play(Sfx.MenuBack);
            return nav.back;
        }

        public void Draw(float t)
        {
            const FontKind D = FontKind.Display, B = FontKind.Body;
            var r = Roster.All();
            CharacterDef d = r[sel];
            var (art, style) = MatchScreen.Fiche(d);
            if (sel != shownSel) (shownSel, changedAt) = (sel, frames);  // the card and the sheet slide in again
            float Ease(float from, float delay, float len)
            {
                float u = Math.Clamp((frames - from - delay) / len, 0.0f, 1.0f);
                return 1.0f - (1.0f - u) * (1.0f - u) * (1.0f - u);
            }
            Ui.StageBackdrop(0, t, 0.55f);  // shortcut: the menu backdrop setting is not ported, so arena 0; read it with the settings
            Ui.Dusk(0.78f);
            Ui.Header("PERSONNAGES");

            for (int i = 0; i < count; ++i)  // a rounded plate each, the chosen one cream
            {
                bool on = i == sel;
                Rect p = Plate(i);
                p.x -= 28 * (1 - Ease(0, 3 + i * 2.4f, 27));
                Color32 f = on ? Ui.kCream : Ui.Hovered(p) ? new Color32(46, 43, 94, 255) : new Color32(36, 34, 79, 235);
                Ui.RoundRect(p, 16, f, f);
                if (!on) Ui.RoundLines(p, 16, 1.0f, Rl.WithAlpha(Ui.kCream, 0.1f));
                var face = new Vector2(p.x + 38, p.y + p.height * 0.5f);
                Rl.DrawCircleV(face, 26, on ? Ui.kInk : Rl.WithAlpha(Ui.kCream, 0.25f));
                Rl.DrawCircleV(face, 24, MixColor(Ui.AuraColor(r[i].hero), Ui.kNavy, 0.55f));
                Ui.DrawArtDisc(r[i], face, 24);
                string nick = Nick(r[i]);
                float ns = 14;
                while (ns > 9 && TextWidth(nick, ns, D) > p.width - 90) ns -= 0.5f;
                DrawText(nick, p.x + 76, CapsY(p.y + 26, ns, D), ns, on ? Ui.kInk : Ui.kCream, D);
                DrawText($"N° {r[i].id.Substring(1)} · {MatchScreen.Fiche(r[i]).art}", p.x + 76, CapsY(p.y + 46, 12, B), 12,
                         on ? Rl.WithAlpha(Ui.kInk, 0.7f) : Ui.kMuted, B);
                if (on) Ui.Rim(p, 16, t);
            }

            // the fighter, live, on a card of his colour, his number huge and faint behind
            Color32 ac = Ui.AuraColor(d.hero);
            float cin = Ease(changedAt, 0, 30);
            var card = new Rect(384 + 30 * (1 - cin), 104, 392, 548);
            Ui.RoundRect(card, 22, MixColor(ac, Ui.kDeep, 0.45f), Ui.kDeep);
            Ui.RoundLines(card, 22, 1.0f, Rl.WithAlpha(Ui.kCream, 0.14f));
            string num = d.id.Substring(1);
            Rl.BeginScissorMode((int)card.x, (int)card.y, (int)card.width, (int)card.height);
            DrawText(num, card.xMax - 20 - TextWidth(num, 220, D), CapsY(card.y + 110, 220, D), 220, Rl.WithAlpha(ac, 0.14f * cin), D);
            Ui.Glow(new Vector2(card.x + 196, 460), 230, Rl.WithAlpha(ac, 0.35f * cin));
            Rl.EndScissorMode();
            Rl.DrawEllipse(new Vector2(card.x + 196, 612), 80, 12, Rl.WithAlpha(Rl.BLACK, 0.45f));
            var pose = new Pose();  // shortcut: the idle clip only, no procedural rest pose, as in the pause
            if (FighterArt.HasSheet(d.hero, FighterArt.kSheetIdle)) { pose.sheet = FighterArt.kSheetIdle; pose.sheetT = t; }
            FighterArt.DrawCharacter(d, pose, new Vec2(card.x + 196, 610), 1, 330.0f * 1.1f / d.height, 1.0f, Rl.WHITE, 0.0f, t);

            // his sheet: style, weapons, transformation, skills
            float sn = Ease(changedAt, 4, 30);
            var sheet = new Rect(804 + 30 * (1 - sn), 104, 432, 548);
            var fill = new Color32(33, 31, 72, 235);
            Ui.RoundRect(sheet, 20, fill, fill);
            Ui.RoundLines(sheet, 20, 1.0f, Rl.WithAlpha(Ui.kCream, 0.1f));
            float x = sheet.x + 28, y = sheet.y + 26;
            string name = Nick(d);
            float size = 30;
            while (size > 16 && TextWidth(name, size, D) > sheet.width - 56) size -= 1;
            DrawText(name, x, CapsY(y + 18, size, D), size, Ui.kCream, D);
            DrawText($"N° {num} · {art}" + (style == "" ? "" : " · " + style), x, CapsY(y + 52, 14, B), 14, Ui.kSoft, B);
            Rl.DrawRectangleRec(x, y + 72, 40, 2, Ui.kCream);
            Rl.DrawCircleV(new Vector2(x + 44, y + 73), 3, Ui.kBlue);
            y += 100;
            Ui.Label("ARMES", x, y, 11, 0.16f, Ui.kBlue);
            for (int s = 0; s < 2; ++s)
            {
                float wy = y + 18 + s * 56;
                var c = new Vector2(x + 22, wy + 22);
                Rl.DrawCircleV(c, 23, Rl.WithAlpha(Ui.kCream, 0.16f));
                Rl.DrawCircleV(c, 22, MixColor(ac, Ui.kNavyDeep, 0.6f));
                Render.DrawWeaponIcon(d, s, c, 32.0f);
                DrawText($"{(s == 0 ? "A" : "B")} · {d.weapons[s].name.ToUpperInvariant()}", x + 58, CapsY(wy + 14, 13, D), 13, Ui.kCream, D);
                DrawText(d.weapons[s].desc, x + 58, CapsY(wy + 34, 13, B), 13, Ui.kMuted, B);
            }
            y += 140;
            Ui.Label("TRANSFORMATION", x, y, 11, 0.16f, Ui.kBlue);
            DrawText(d.forms.Count == 0 ? "Aucune" : "T" + num, x + 150, CapsY(y, 14, B), 14, Ui.kCream, B);
            y += 34;
            Ui.Label("COMPÉTENCES", x, y, 11, 0.16f, Ui.kBlue);
            string[] dirs = { "Neutre", "Côté", "Haut", "Bas" };
            for (int k = 0; k < 4; ++k)
            {
                float ry = y + 26 + k * 27;
                DrawText(dirs[k], x, CapsY(ry, 13, B), 13, Ui.kMuted, B);
                DrawText(d.moves[MoveId.NSpecial + k].name, x + 80, CapsY(ry, 15, B), 15, Ui.kCream, B);
            }
            float uy = y + 26 + 4 * 27 + 4;
            DrawText("Ultime", x, CapsY(uy, 13, B), 13, Ui.kMuted, B);
            DrawText(d.moves[MoveId.FinalSmash].name.ToUpperInvariant(), x + 80, CapsY(uy, 14, D), 14, Ui.kBlue, D);

            // shortcut: HAUT/BAS shows its key even with a pad, PadButton has no d-pad glyph yet
            Ui.Footer(("HAUT/BAS", Controls.PadButton.None, "Choisir"), ("ÉCHAP", Controls.PadButton.B, "Retour"));
        }
    }
}
