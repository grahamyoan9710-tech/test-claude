using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ClashHorizon.Core;
using Unity.Services.Relay;
using UnityEngine;
using UnityEngine.InputSystem;
using static ClashHorizon.Game.Common;
using PadButton = ClashHorizon.Game.Controls.PadButton;
using Rect = UnityEngine.Rect;

namespace ClashHorizon.Game
{
    // « En ligne » (mockup approved by yoyo on Dec 27): create a fight or join one with its code, wait, get ready; and what is
    // shown when the other player is gone. GameMain starts the fight as soon as Online plays.
    public sealed class OnlineScreen
    {
        enum Page { Create, Join, Room, Over }
        const string kSigns = "6789BCDFGHJKLMNPQRTW";  // the signs of Unity Relay's codes
        const int kCode = 6;
        const FontKind B = FontKind.Body;
        static readonly string[] kYesNo = { "OUI", "NON" };
        static readonly (string title, string sub)[] kRows =
        {
            ("Arène", "Là où vous vous battez"), ("Vies", "Par combattant"), ("Clash Orb", "La seule source des ultimes"), ("Armes", "Elles tombent sur l'arène"),
        };
        static readonly Rect kClose = new Rect(1200, 40, 40, 40), kGo = new Rect(548, 600, 692, 52), kReady = new Rect(440, 594, 360, 52), kReturn = new Rect(56, 540, 380, 52);

        public OnlineFight Online { get; private set; }  // null: not connected yet
        public int Stage { get; private set; }
        public int Character { get; private set; }
        public bool Typing => page == Page.Join;  // the letters are the code's
        readonly int shipped;
        readonly bool auto;        // --demo: ready at once
        MatchScreen lost;  // the fight that stopped, behind « Connexion perdue »
        Page page;
        Task<RelayLink> opening;
        string profile;
        readonly char[] code = new char[kCode];
        string myCode, error;
        int frames, since, row, at, copied = -1000, waited;
        bool friendReady;

        public OnlineScreen(int character, int stage, int shipped, OnlineFight online = null, MatchScreen lost = null, bool auto = false)
        {
            (Character, Stage, this.shipped, Online, this.lost, this.auto) = (Math.Min(character, shipped - 1), stage >= 0 ? stage % Core.Stage.List().Count : 1, shipped, online, lost, auto);
            page = online == null ? Page.Create : Gone(online.State) ? Page.Over : Page.Room;
            if (online != null && lost == null) online.Ready = auto;
            Audio.SetMusic(1);
        }

        static bool Gone(OnlineFight.Status s) => s != OnlineFight.Status.Connecting && s != OnlineFight.Status.Room && s != OnlineFight.Status.Playing;

        // The host's settings and arena, and a new seed.
        public static MatchConfig Rules(int stage)
        {
            var st = Settings.Current;
            return new MatchConfig
            {
                stage = stage >= 0 ? stage % Core.Stage.List().Count : 1, stocks = st.stocks, items = st.items, weapons = st.weapons,
                seed = (uint)UnityEngine.Random.Range(1, int.MaxValue),
            };
        }

        void Open(Page p)
        {
            (page, since, error) = (p, frames, null);
            Controls.TakeTyped();
        }

        public void OpenJoin() => Open(Page.Join);
        public void Create(string profile = null)
        {
            Settings.Save();
            Open(Page.Room);
            (myCode, opening) = (null, RelayLink.Host(this.profile = profile ?? this.profile));
        }

        public void Join(string with, string profile = null)
        {
            if (page != Page.Join) Open(Page.Join);
            with.ToUpperInvariant().CopyTo(0, code, 0, Math.Min(kCode, with.Length));
            (error, waited, opening) = (null, 0, RelayLink.Join(new string(code), this.profile = profile ?? this.profile));
        }

        // Back out of the connection, whatever its state.
        void Drop()
        {
            if (opening != null) Close(opening);
            Online?.Leave();
            (opening, Online) = (null, null);
        }
        static async void Close(Task<RelayLink> t)  // cancelled before it was there
        {
            try { (await t).Dispose(); }
            catch (Exception) { }  // it had failed
        }

        void Fail(Page p, string why)
        {
            Drop();
            if (page != p) Open(p);
            error = why;
            Audio.Play(Sfx.MenuBack);
        }

        static string Explain(Exception e) =>
            e is RelayServiceException { Reason: RelayExceptionReason.JoinCodeNotFound or RelayExceptionReason.AllocationNotFound or RelayExceptionReason.EntityNotFound
                                                 or RelayExceptionReason.InvalidRequest or RelayExceptionReason.InvalidArgument }
                ? "Aucun combat avec ce code. Vérifie-le avec ton ami." : "Pas de réponse du service en ligne. Vérifie ta connexion, puis réessaie.";

        void Connect()
        {
            if (opening != null && opening.IsCompleted)
            {
                var (t, host) = (opening, page == Page.Room);
                opening = null;
                if (t.IsCompletedSuccessfully)
                {
                    myCode = t.Result.Code;
                    Online = host ? OnlineFight.Host(t.Result, Rules(Stage), Character, Application.version) : OnlineFight.Join(t.Result, Character, Application.version);
                    Online.Ready = auto;
                    Debug.Log("online: connected to the relay, code " + (myCode ?? new string(code)));
                }
                else
                {
                    var e = t.Exception?.GetBaseException();
                    Debug.LogException(e);
                    Fail(host ? Page.Create : Page.Join, Explain(e));
                }
            }
            if (Online == null || page == Page.Over) return;
            var was = Online.State;
            Online.Update(default);
            var now = Online.State;
            if (was == OnlineFight.Status.Connecting && now == OnlineFight.Status.Room) Audio.Play(Sfx.MenuSelect);
            if (Online.OtherReady && !friendReady) Audio.Play(Sfx.MenuMove, 0.7f);
            friendReady = Online.OtherReady;
            if (page == Page.Join)
            {
                if (now == OnlineFight.Status.OtherVersion) Fail(Page.Join, "Ton ami n'a pas la même version du jeu. Prenez tous les deux la dernière.");
                else if (now == OnlineFight.Status.Connecting && ++waited > 900) Fail(Page.Join, "Ton ami ne répond pas. Demande-lui de créer un nouveau combat.");
                else if (now == OnlineFight.Status.Room) Open(Page.Room);
                else if (Gone(now)) Open(Page.Over);
            }
            else if (Gone(now)) Open(Page.Over);
        }

        // true: back to the main menu
        public bool Update(Controls.MenuNav nav)
        {
            ++frames;
            Connect();
            bool ok = nav.confirm || nav.start;
            if (page == Page.Join && (opening != null || Online != null))  // on its way
            {
                if (nav.back) { Drop(); Audio.Play(Sfx.MenuBack); }
                return false;
            }
            switch (page)
            {
                case Page.Create: UpdateCreate(nav, ok); break;
                case Page.Join: UpdateJoin(nav, ok); break;
                case Page.Room: UpdateRoom(nav, ok); break;
                case Page.Over:
                    if (ok || nav.back || Ui.Clicked(kReturn)) Leave();
                    return false;
            }
            if (page == Page.Room && nav.back) Leave();
            else if ((page == Page.Create || page == Page.Join) && since != frames && (nav.back || Ui.Clicked(kClose)))
            {
                Drop();
                Settings.Save();
                Audio.Play(Sfx.MenuBack);
                return true;
            }
            return false;
        }

        void Leave()
        {
            Drop();
            lost = null;
            Open(Page.Create);
            Audio.Play(Sfx.MenuBack);
        }

        static Rect TabRect(int i, int sel) => new Rect(56, i <= sel ? 196 + i * 88 : 302, 420, i == sel ? 68 : 58);

        void UpdateTabs()
        {
            int tab = page == Page.Join ? 1 : 0, to = tab;
            if (Keyboard.current is { } kb && kb.tabKey.wasPressedThisFrame || Controls.PadAnyPressed(PadButton.LB) || Controls.PadAnyPressed(PadButton.RB)) to = 1 - tab;
            for (int i = 0; i < 2; ++i) if (Ui.Clicked(TabRect(i, tab))) to = i;
            if (to == tab) return;
            Drop();
            Open(to == 1 ? Page.Join : Page.Create);
            Audio.Play(Sfx.MenuMove, 0.7f);
        }

        void UpdateCreate(Controls.MenuNav nav, bool ok)
        {
            int before = row;
            if (nav.up) row = (row + 3) % 4;
            if (nav.down) row = (row + 1) % 4;
            if (nav.left || nav.right) Change(row, nav.left ? -1 : 1);
            for (int r = 0; r < 4; ++r)
            {
                float cy = SettingsScreen.RowCy(r);
                if (Ui.Hovered(SettingsScreen.RowRect(r)) && Ui.MouseMoved) row = r;
                if (r < 2 && Ui.Clicked(SettingsScreen.SelPrev(Value(r), cy))) Change(r, -1);
                else if (r < 2 && Ui.Clicked(SettingsScreen.SelNext(Value(r), cy))) Change(r, 1);
                for (int k = 0; r >= 2 && k < 2; ++k)
                    if (Ui.Clicked(SettingsScreen.TogSeg(kYesNo, cy, k)) && Yes(r) != (k == 0)) Change(r, 1);
            }
            if (row != before) Audio.Play(Sfx.MenuMove, 0.6f);
            if (ok || Ui.Clicked(kGo)) { Audio.Play(Sfx.MenuSelect); Create(); }
            else UpdateTabs();
        }

        static bool Yes(int r) => r == 2 ? Settings.Current.items : Settings.Current.weapons;
        string Value(int r) => r == 0 ? Core.Stage.List()[Stage].name.ToUpperInvariant() : Settings.Current.stocks.ToString();

        void Change(int r, int d)
        {
            var s = Settings.Current;
            int n = Core.Stage.List().Count;
            if (r == 0) Stage = (Stage + n + d) % n;
            if (r == 1) s.stocks = 1 + (s.stocks + 4 + d) % 5;
            if (r == 2) s.items = !s.items;
            if (r == 3) s.weapons = !s.weapons;
            Audio.Play(Sfx.MenuMove, 0.8f);
        }

        static Rect Cell(int i) => new Rect(548 + i * 108, 170, 96, 120);
        bool Full => Array.IndexOf(code, '\0') < 0;

        void UpdateJoin(Controls.MenuNav nav, bool ok)
        {
            var kb = Keyboard.current;
            string typed = Controls.TakeTyped();
            if (kb != null && kb.ctrlKey.isPressed && kb.vKey.wasPressedThisFrame) (typed, at) = (GUIUtility.systemCopyBuffer ?? "", 0);
            bool changed = false;
            foreach (char c in typed.ToUpperInvariant())
            {
                int digit = "-È_Ç".IndexOf(c);  // the 6, 7, 8 and 9 keys of a French keyboard without Shift
                char sign = digit >= 0 ? (char)('6' + digit) : c;
                if (kSigns.IndexOf(sign) < 0) continue;
                code[at] = sign;
                at = Math.Min(at + 1, kCode - 1);
                changed = true;
            }
            if (kb != null && kb.backspaceKey.wasPressedThisFrame)
            {
                if (code[at] == '\0' && at > 0) --at;
                code[at] = '\0';
                changed = true;
            }
            if (nav.up || nav.down)  // a pad turns the sign
            {
                int i = code[at] == '\0' ? (nav.up ? -1 : 0) : kSigns.IndexOf(code[at]);
                code[at] = kSigns[(i + kSigns.Length + (nav.up ? 1 : -1)) % kSigns.Length];
                changed = true;
            }
            int was = at;
            if (nav.left) at = Math.Max(0, at - 1);
            if (nav.right) at = Math.Min(kCode - 1, at + 1);
            for (int i = 0; i < kCode; ++i) if (Ui.Clicked(Cell(i))) at = i;
            if (changed) error = null;
            if (changed || at != was) Audio.Play(Sfx.MenuMove, 0.6f);
            if (ok || Ui.Clicked(kGo))
            {
                Audio.Play(Full ? Sfx.MenuSelect : Sfx.MenuBack);
                if (Full) Join(new string(code));
            }
            else UpdateTabs();
        }

        void UpdateRoom(Controls.MenuNav nav, bool ok)
        {
            var kb = Keyboard.current;
            if (Online == null || Online.State == OnlineFight.Status.Connecting)
            {
                if (myCode != null && (kb != null && kb.cKey.wasPressedThisFrame || Controls.PadAnyPressed(PadButton.X) || Ui.Clicked(new Rect(432, 236, 520, 190))))
                {
                    (GUIUtility.systemCopyBuffer, copied) = (myCode, frames);
                    Audio.Play(Sfx.MenuSelect);
                }
                return;
            }
            bool next = nav.right || kb != null && kb.pKey.wasPressedThisFrame || Controls.PadAnyPressed(PadButton.X);
            if (!Online.Ready && (next || nav.left))
            {
                Online.Character = Character = (Character + shipped + (next ? 1 : -1)) % shipped;
                Audio.Play(Sfx.MenuMove, 0.8f);
            }
            if (since != frames && (ok || Ui.Clicked(kReady)))
            {
                Online.Ready = !Online.Ready;
                Audio.Play(Online.Ready ? Sfx.MenuSelect : Sfx.MenuBack);
            }
        }

        // ---- Drawing ----
        static Vector2 V(float x, float y) => new Vector2(x, y);
        float In(float delay, float len = 0.34f) => Ui.Seg((frames - since) / 60.0f, delay, delay + len);

        // The silver button leaning like the blade, its key inside.
        static void Button(Rect r, string text, bool dim, float a = 1.0f)
        {
            Color32 ink = Rl.WithAlpha(Ui.kNight, a);
            Rl.Quad(V(r.x + 11, r.y), V(r.xMax, r.y), V(r.xMax - 11, r.yMax), V(r.x, r.yMax), Rl.WithAlpha(dim ? new Color32(58, 65, 92, 255) : Ui.Hovered(r) ? new Color32(255, 255, 255, 255) : Ui.kSilver, a));
            bool pad = Controls.PadPrompts();
            float kw = pad ? Ui.PadGlyphWidth(PadButton.A, 26, Controls.PromptFamily()) : Ui.CapsWidth("ENTRÉE", 9, 0.1f) + 17, tw = Ui.CapsWidth(text, 17, 0.12f);
            float x = r.x + (r.width - kw - 14 - tw) * 0.5f, cy = r.center.y;
            if (pad) Ui.PadGlyph(PadButton.A, x, cy - 13, 26, Controls.PromptFamily());
            else
            {
                Rl.DrawRectangleLinesEx(x, cy - 11, kw, 22, 1, ink);
                Ui.Caps("ENTRÉE", x + 8, cy, 9, 0.1f, ink);
            }
            Ui.Caps(text, x + kw + 14, cy, 17, 0.12f, ink);
        }

        static float Hint(string key, PadButton b, string label, float x, float y, float a = 1.0f)
        {
            x += Ui.PKey(key, b, x, y, 24, false, a) + 8;
            DrawText(label, x, CapsY(y + 12, 12, B), 12, Rl.WithAlpha(Ui.kMist, a), B);
            return x + TextWidth(label, 12, B) + 22;
        }

        public void Draw(float t)
        {
            Rl.DrawRectangleRec(0, 0, Rl.kScreenW, Rl.kScreenH, Ui.kNight);
            if (page == Page.Room) DrawRoom(t);
            else if (page == Page.Over) DrawOver();
            else DrawForm();
        }

        void DrawForm()
        {
            int tab = page == Page.Join ? 1 : 0;
            float T = frames / 60.0f, ddx = 620.0f * (1.0f - Ui.Seg(T, 0.0f, 0.45f)), l = Ui.Seg(T, 0.05f, 0.4f), lx = 56 - 48 * (1 - l);
            Ui.Lean(498 + ddx, 1700 + ddx, Ui.kNightUp);
            Ui.Lean(495 + ddx, 499 + ddx, Ui.kSilver);
            Ui.Caps("CLASH HORIZON", lx, 45.9f, 11, 0.18f, Rl.WithAlpha(Ui.kMist, l));
            Ui.Caps("EN LIGNE", lx, 66.9f, 11, 0.18f, Rl.WithAlpha(Ui.kBlue, l));
            for (int i = 0; i < 2; ++i)
            {
                var r = TabRect(i, tab);
                string name = i == 0 ? "CRÉER" : "REJOINDRE";
                if (i != tab) { Ui.BigHollow(name, lx, r.y, 66, Ui.Face.Cond, 1.5f, Rl.WithAlpha(Ui.Hovered(r) ? Ui.kSilver : Ui.kMist, l)); continue; }
                Rl.Quad(V(32, r.y), V(42, r.y), V(28, r.y + 66), V(18, r.y + 66), Rl.WithAlpha(Ui.kBlue, l));
                Ui.Big(name, lx, r.y, 80, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, l), 0.84f, 0, 0, Ui.kNight);
            }
            float hx = Hint("TAB", PadButton.LB, "Onglet", lx, 622, l);
            Hint("↑ ↓", PadButton.None, "Choisir", hx, 622, l);
            hx = Hint("ÉCHAP", PadButton.B, "Retour", lx, 656, l);
            Hint("← →", PadButton.None, "Changer", hx, 656, l);

            float a = In(0.1f), x = 548 + 40 * (1 - a);
            Ui.Caps(tab == 0 ? "CRÉER UN COMBAT" : "REJOINDRE UN COMBAT", x, 49.9f, 11, 0.18f, Rl.WithAlpha(Ui.kBlue, a));
            DrawText(tab == 0 ? "Tu reçois un code de 6 signes. Ton ami le tape, et vous vous battez." : "Tape le code que ton ami t'a envoyé.", x, 64, 16, Rl.WithAlpha(Ui.kSilver, a), B);
            if (Ui.Hovered(kClose)) Rl.DrawRectangleRec(kClose.x, kClose.y, kClose.width, kClose.height, Rl.WithAlpha(Ui.kSilver, 0.1f));
            SettingsScreen.Hair(kClose, 1.0f);
            Ui.DrawIcon(Icon.Close, kClose.center, 18, Ui.kSilver, 1.8f);
            Rl.PushMatrix(Matrix4x4.Translate(new Vector3(40.0f * (1.0f - a), 0, 0)));
            float ey = tab == 0 ? 470 : 366;
            if (tab == 0)
            {
                for (int r = 0; r < 4; ++r)
                {
                    float cy = SettingsScreen.RowCy(r);
                    SettingsScreen.RowBack(SettingsScreen.RowRect(r), kRows[r].title, kRows[r].sub, r == row, a);
                    if (r < 2) SettingsScreen.Select(Value(r), cy, a);
                    else SettingsScreen.Toggle(kYesNo, Yes(r) ? 0 : 1, cy, a);
                }
                DrawText("Sans compte : ton ami a juste besoin du code.", 548, 566, 13, Rl.WithAlpha(Ui.kMist, a), B);
            }
            else
            {
                for (int i = 0; i < kCode; ++i)
                {
                    var c = Cell(i);
                    bool on = i == at && opening == null && Online == null;
                    Rl.DrawRectangleRec(c.x, c.y, c.width, c.height, Rl.WithAlpha(Ui.kSilver, 0.05f * a));
                    if (on) Rl.DrawRectangleLinesEx(c.x, c.y, c.width, c.height, 2, Rl.WithAlpha(Ui.kBlue, a));
                    else SettingsScreen.Hair(c, a);
                    string sign = code[i].ToString();
                    if (code[i] != '\0') Ui.Big(sign, c.center.x - Ui.BigWidth(sign, 96, Ui.Face.Cond) * 0.5f, c.y + 20, 96, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0, 0, Ui.kNight);
                    else if (on && frames % 60 < 36) Rl.DrawRectangleRec(c.center.x - 2, c.y + 28, 4, 64, Rl.WithAlpha(Ui.kBlue, a));
                }
                DrawText(Controls.PadPrompts() ? "↑ ↓ change le signe, → passe au suivant." : "Tape-le au clavier, ou CTRL + V pour le coller.", 548, 306, 13, Rl.WithAlpha(Ui.kMist, a), B);
            }
            if (error != null)
            {
                Ui.Caps(tab == 0 ? "IMPOSSIBLE DE CRÉER LE COMBAT" : "IMPOSSIBLE DE REJOINDRE", 548, ey, 11, 0.18f, Rl.WithAlpha(Ui.kRed, a));
                DrawText(error, 548, ey + 18, 14, Rl.WithAlpha(Ui.kSilver, a), B);
            }
            bool busy = tab == 1 && (opening != null || Online != null);
            Button(kGo, tab == 0 ? "CRÉER LE COMBAT" : busy ? "CONNEXION…" : "REJOINDRE", tab == 1 && (busy || !Full), a);
            Rl.PopMatrix();
        }

        static void Tag(string text, float x, float y, Color32 back, Color32 ink, bool right = false)
        {
            float w = Ui.CapsWidth(text, 12, 0.2f) + 20.4f;
            if (right) x -= w;
            Rl.DrawRectangleRec(x, y, w, 24, back);
            Ui.Caps(text, x + 9, y + 12, 12, 0.2f, ink);
        }

        // One player's half: their fighter's colour, name and art; J1 (the host) on the left as in the fight.
        void Side(int port, int character, bool me, bool ready, float t, float a)
        {
            bool L = port == 0;
            var d = Roster.All()[Math.Clamp(character, 0, shipped - 1)];
            var (fill, deep) = Ui.Flood(d.hero);
            float ox = (L ? -700 : 700) * (1 - a);
            Ui.Lean(L ? -400 + ox : 873 + ox, L ? 560 + ox : 1700 + ox, fill);
            Ui.Lean(L ? 560 + ox : 793 + ox, L ? 640 + ox : 873 + ox, deep);
            string nick = Nick(d), first = nick.Split(' ')[0];
            float ww = Ui.BigWidth(nick + " ", 300, Ui.Face.Cond), off = t / 34.0f % 1.0f * 3.0f * ww;
            Ui.BigClip(L ? 640 + ox : 793 + ox, L);
            for (int k = 0; k < 6; ++k)
            {
                Ui.BigHollow(nick + " ", k * ww - off + ox, 28, 300, Ui.Face.Cond, 2.0f, Rl.WithAlpha(Ui.kNight, 0.18f));
                Ui.BigHollow(nick + " ", (k - 3) * ww + off + ox, 300, 300, Ui.Face.Cond, 2.0f, Rl.WithAlpha(Ui.kNight, 0.18f));
            }
            Ui.BigClipOff();
            FighterArt.ClipInfo(d, FighterArt.kSheetIdle, out _, out float fw, out _, out _);
            TitleScreen.Figure(d, t, (L ? 60 : 1244 - fw * 4) + ox, 728, 4, !L);
            Tag($"J{port + 1} · {(me ? "TOI" : "TON AMI")}", (L ? 36 : 1244) + ox, 30, Ui.kNight, PortColor(port), !L);
            var (art, style) = MatchScreen.Fiche(d);
            string sub = art + " · " + style;
            float w = MathF.Max(Ui.BigWidth(first, 84, Ui.Face.Cond), TextWidth(sub, 13, B)) + 60, x = (L ? 36 : 1244 - w) + ox;
            Tag(ready ? "PRÊT" : "CHOISIT…", L ? x : x + 22, 538, ready ? Ui.kSilver : Ui.kNight, ready ? Ui.kNight : Ui.kMist);
            if (L) Rl.Quad(V(x, 568), V(x + w, 568), V(x + w - 22, 678), V(x, 678), Ui.kNight);
            else Rl.Quad(V(x + 22, 568), V(x + w, 568), V(x + w, 678), V(x, 678), Ui.kNight);
            Ui.Big(first, x + (L ? 16 : 34), 578, 84, Ui.Face.Cond, Rl.WHITE, 0.84f, 0, 0, Ui.kNight);
            DrawText(sub, x + (L ? 16 : 34), 653, 13, Ui.kMist, B);
        }

        void DrawRoom(float t)
        {
            float a = In(0.0f, 0.4f);
            bool alone = Online == null || Online.State == OnlineFight.Status.Connecting;
            int me = Online?.Port ?? 0;
            Side(me, Character, true, Online != null && Online.Ready, t, a);
            if (alone) Ui.Lean(873, 1700, Ui.kNightUp);
            else Side(1 - me, Online.Other, false, Online.OtherReady, t, a);
            Ui.Lean(640, 793, Ui.kNight);
            Ui.Lean(637, 641, Ui.kSilver);
            Ui.Lean(792, 796, Ui.kSilver);
            if (alone)
            {
                Ui.BigHollow("?", 1010, 40, 230, Ui.Face.Cond, 2, Rl.WithAlpha(Ui.kMist, 0.35f));
                Ui.Caps("EN ATTENTE DE TON AMI", 850, 480, 12, 0.18f, Ui.kMist);
                DrawText("Il doit choisir EN LIGNE, puis REJOINDRE.", 850, 498, 13, Ui.kMist, B);
                Rl.Quad(V(472, 236), V(952, 236), V(912, 426), V(432, 426), Ui.kNight);
                Rl.Quad(V(472, 236), V(952, 236), V(951, 240), V(471, 240), Ui.kBlue);
                Ui.Caps("TON CODE", 490, 266, 11, 0.18f, Ui.kBlue);
                string shown = myCode ?? (opening != null ? "……" : "DIRECT");
                float em = 132;
                while (Ui.BigWidth(shown, em, Ui.Face.Cond, 0.08f) > 424) em -= 2;
                Ui.Big(shown, 484, 282 + 0.42f * (132 - em), em, Ui.Face.Cond, Rl.WHITE, 0.84f, 0.08f, 0, Ui.kNight);
                if (myCode != null)
                {
                    float x = Hint("C", PadButton.X, frames - copied < 120 ? "Copié !" : "Copier", 486, 392);
                    DrawText("Envoie-le à ton ami", x + 14, CapsY(404, 12, B), 12, Ui.kMist, B);
                }
                Hint("ÉCHAP", PadButton.B, "Annuler", 1010, 672);
                return;
            }
            Ui.Big("VS", 716.5f - Ui.BigWidth("VS", 150, Ui.Face.Cond) * 0.5f - 44, 200, 150, Ui.Face.Cond, Rl.WHITE, 0.84f, 0, 10, Ui.kNight);
            Rl.DrawRectangleRec(516, 372, 300, 104, Ui.kNight);
            int ping = Online.Ping, bars = ping < 90 ? 4 : ping < 160 ? 2 : 1;
            for (int i = 0; i < 4; ++i) Rl.DrawRectangleRec(544 + i * 8, 407 - 4 * i, 5, 4 + 4 * i, i < bars ? Ui.kBlue : Rl.WithAlpha(Ui.kSilver, 0.2f));
            Ui.Caps(bars == 4 ? "CONNEXION BONNE" : bars == 2 ? "CONNEXION MOYENNE" : "CONNEXION FAIBLE", 588, 396, 12, 0.1f, Ui.kSilver);
            string ms = ping == 0 ? "…" : ping + " ms";
            Ui.Exo(ms, 544, 446, 26, Ui.kSilver);
            DrawText("aller-retour", 552 + Ui.ExoWidth(ms, 26), 431, 12.5f, Ui.kMist, B);
            var rules = Online.Rules;
            DrawText(Core.Stage.List()[rules.stage].name + $" · {rules.stocks} vie{(rules.stocks > 1 ? "s" : "")}" + (rules.items ? " · Orbe" : "") + (rules.weapons ? " · Armes" : ""), 544, 454, 12, Ui.kMist, B);
            Button(kReady, Online.Ready ? "EN ATTENTE…" : "PRÊT", Online.Ready);
            Rl.DrawRectangleRec(440, 656, 349, 40, Ui.kNight);
            Hint("ÉCHAP", PadButton.B, "Quitter", Hint("P", PadButton.X, "Changer de perso", 456, 664), 664);
        }

        void DrawOver()
        {
            lost?.Draw();
            Rl.DrawRectangleRec(0, 0, Rl.kScreenW, Rl.kScreenH, Rl.WithAlpha(Ui.kNight, 0.78f));
            float a = In(0.0f, 0.3f), h = 124 * a;
            Rl.DrawRectangleRec(0, 360 - h, Rl.kScreenW, 2 * h, Ui.Flood(Hero.H01).fill);
            Rl.DrawRectangleRec(0, 356 - h, Rl.kScreenW, 4, Ui.kSilver);
            Rl.DrawRectangleRec(0, 360 + h, Rl.kScreenW, 4, Ui.kSilver);
            var (title, why) = Online?.State switch
            {
                OnlineFight.Status.Left => ("TON AMI EST PARTI", lost != null ? "Il a quitté le combat." : "Il a quitté la partie."),
                OnlineFight.Status.Desync => ("COMBAT DÉCALÉ", "Vos deux jeux ne montraient plus le même combat."),
                _ => ("CONNEXION PERDUE", "Ton ami ne répond plus depuis 5 secondes."),
            };
            Color32 ink = Rl.WithAlpha(Ui.kNight, a);
            Ui.Caps(lost != null ? "COMBAT ARRÊTÉ" : "EN LIGNE", 56, 270, 13, 0.18f, ink);
            Ui.Big(title, 54, 286, 132, Ui.Face.Cond, Rl.WithAlpha(Rl.WHITE, a), 0.84f, 0, 0, Ui.kNight);
            DrawText(why + (lost != null ? " Ce combat ne compte pour personne." : ""), 56, 416, 16, ink, B);
            Button(kReturn, "RETOUR EN LIGNE", false, a);
        }
    }
}
