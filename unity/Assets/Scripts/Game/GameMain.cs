using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ClashHorizon.Core;
using UnityEngine;

namespace ClashHorizon.Game
{
    // The game's only MonoBehaviour (app.cpp and main.cpp): the frame loop, the screens, --shot.
    // A plain launch loads (the loading screen), opens the title, then the main menu; JOUER, VERSUS and ENTRAÎNEMENT go through the character and arena selects.
    public class GameMain : MonoBehaviour
    {
        const int kShipped = 3;  // Unity ships only Hakuen (0), Fuyuri (1) and Shiden (2)
        int quitAfter = -1, frames, tab, stage = -1, humans, pauseAt = -1;
        int recFrom, recTo = -1, recEvery = 1, ultShow = -2, weaponShow = -1;  // --record, --ult, --weapon
        string recDir;
        char skillShow;
        float skillGap = 300.0f;
        bool uncapped, teams;  // --uncapped, --teams (this run only, never saved)
        OnlineFight online;  // the connection to the other player, from the online menu to the results
        OnlineScreen room;
        bool demo;
        double benchTime;  // --uncapped: the fight's real frame rate and game speed, printed at the end
        int benchFrames, benchSteps;
        string screen = "";
        float time, stepClock;
        int[] fighters = { 0, 1 };
        SlotSetup[] slots;  // app.cpp slots_: the select's four cards, kept between visits
        bool picked;  // the fight's cards are the select's, not --fighters'
        LoadingScreen loading;
        TitleScreen title;
        MainMenuScreen main;
        CharSelectScreen css;
        StageSelectScreen pick;
        bool training, debugFlag;  // --training (the select screen's), --debug: the hitboxes shown
        MatchScreen match;
        ResultsScreen results;
        VersusScreen vs;
        GalleryScreen gallery;
        SettingsScreen options;
        bool optionsFromMatch;  // the settings opened from the pause: back to the paused fight
        readonly List<(int frame, string path)> shots = new List<(int frame, string path)>();
        RenderTexture rt;  // the frame, in raylib's raw bytes (Linear: no sRGB conversion on write)
        RenderTexture snap;  // the last frame of the screen being left (the blade's halves)
        Action leaving;  // the screen being left, drawn live under the wipe until its swap (app.cpp keeps screen_ until enterScreen)
        int wipeAt = -1;  // the transition's frame; input waits for it to end
        Ui.WipeKind wipe;
        (Color32 fill, Color32 deep) wipeA, wipeB;

        static int Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;  // atoi

        // Full screen at the screen's own size: Screen.fullScreen alone kept the window's size, stretched (blurry menus).
        public static void SetFullscreen(bool on)
        {
            if (on) Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
            else Screen.SetResolution(Rl.kScreenW, Rl.kScreenH, FullScreenMode.Windowed);
        }

        void Awake()
        {
            Cursor.visible = false;  // the game draws its own arrow (Ui.DrawCursors)
            if (Screen.fullScreen && Array.FindIndex(Screen.resolutions, r => r.width == Screen.width && r.height == Screen.height) < 0)
                SetFullscreen(true);  // a stretched window size saved by 16.4
            var args = Environment.GetCommandLineArgs();
            int host = 0;
            string join = null, profile = null;
            bool relay = false;
            for (int i = 1; i < args.Length; ++i)
            {
                string a = args[i];
                if (a == "--screen" && i + 1 < args.Length) screen = args[++i];
                else if (a == "--tab" && i + 1 < args.Length) tab = Int(args[++i]);
                else if (a == "--quit-after" && i + 1 < args.Length) quitAfter = Int(args[++i]);
                else if (a == "--shot" && i + 2 < args.Length) { shots.Add((Int(args[i + 1]), args[i + 2])); i += 2; }
                else if (a == "--demo") (screen, demo) = ("match", true);
                else if (a == "--host") host = i + 1 < args.Length && Int(args[i + 1]) > 0 ? Int(args[++i]) : UdpLink.kPort;
                else if (a == "--join" && i + 1 < args.Length) join = args[++i];
                else if (a == "--relay") relay = true;
                else if (a == "--profile" && i + 1 < args.Length) profile = args[++i];  // a second copy on the same PC
                else if (a == "--fighters" && i + 1 < args.Length) fighters = Array.ConvertAll(args[++i].Split(','), Int);
                else if (a == "--stage" && i + 1 < args.Length) stage = Int(args[++i]);
                else if (a == "--pause-at" && i + 1 < args.Length) pauseAt = Int(args[++i]);
                else if (a == "--record" && i + 4 < args.Length)
                {
                    (recFrom, recTo, recEvery, recDir) = (Int(args[i + 1]), Int(args[i + 2]), Math.Max(1, Int(args[i + 3])), args[i + 4]);
                    i += 4;
                }
                else if (a == "--uncapped") uncapped = true;
                else if (a == "--teams") teams = true;
                else if (a == "--training") training = true;
                else if (a == "--debug") debugFlag = true;
                else if (a == "--pad-glyphs" && i + 1 < args.Length)
                    Controls.ForcePrompts(args[++i] == "ps" ? Controls.PadFamily.PlayStation : args[i] == "switch" ? Controls.PadFamily.Nintendo : Controls.PadFamily.Xbox);
                else if (a == "--ult" && i + 1 < args.Length) ultShow = Int(args[++i]);
                else if (a == "--weapon" && i + 1 < args.Length) weaponShow = Int(args[++i]);
                else if (a == "--skill" && i + 1 < args.Length) skillShow = args[++i][0];
                else if (a == "--gap" && i + 1 < args.Length) skillGap = Int(args[++i]);  // how far the foe stands
            }
            if (recDir != null) Directory.CreateDirectory(recDir);
            if (host > 0 || join != null) screen = "online";
            if (screen == "") screen = "loading";
            Audio.Init(gameObject);
            Settings.Load();
            Settings.Current.Apply();
            slots = new[]
            {
                new SlotSetup { type = 1, device = Controls.kKeyboard1, character = fighters[0] },
                new SlotSetup { type = 2, device = Controls.kKeyboard2, character = fighters[Math.Min(1, fighters.Length - 1)], level = Settings.Current.cpuLevel },
                new SlotSetup { device = Controls.kPad1 }, new SlotSetup { device = Controls.kPad1 + 1 },
            };
            for (int i = 2; i < fighters.Length && i < 4; ++i)  // --fighters 0,1,0: CPUs on the third and fourth cards too
                (slots[i].type, slots[i].character, slots[i].level) = (2, fighters[i], Settings.Current.cpuLevel);
            if (uncapped) (QualitySettings.vSyncCount, Application.targetFrameRate) = (0, -1);
            if (screen == "online")  // --host [PORT] or --join ADDRESS[:PORT] straight to a fight's room; with --relay, --host or --join CODE
            {
                var to = (join ?? "").Split(':');
                if (!relay && host > 0) online = OnlineFight.Host(UdpLink.Host(host), OnlineScreen.Rules(stage), fighters[0], Application.version);
                else if (!relay && join != null) online = OnlineFight.Join(UdpLink.Join(to[0], to.Length > 1 ? Int(to[1]) : UdpLink.kPort), fighters[0], Application.version);
                room = new OnlineScreen(fighters[0], stage, kShipped, online, null, demo);
                if (relay && join != null) room.Join(join, profile);
                else if (relay) room.Create(profile);
                else if (tab == 1) room.OpenJoin();  // --screen online --tab 1, for a shot
            }
            if (screen == "match")  // --demo: the shows are the first fight's only
            {
                NewMatch();
                if (ultShow >= -1) match.ShowUltimate(ultShow);
                if (weaponShow >= 0) match.ShowWeapon(weaponShow);
                if (skillShow != 0) match.ShowSkill(skillShow, skillGap);
            }
            if (screen == "loading") loading = new LoadingScreen(kShipped);
            if (screen == "title") title = new TitleScreen();
            if (screen == "menu") main = Menu();
            if (screen == "css") OpenCss();
            if (screen == "css" && tab == 1) css.OpenRules();  // --tab 1: « Règles & mode » open, for a shot
            if (screen == "versus") StartFight();
            if (screen == "gallery") gallery = new GalleryScreen(kShipped, tab);
            if (screen == "settings") options = new SettingsScreen(slots, true, tab);
            if (screen == "stage") pick = new StageSelectScreen(Math.Max(stage, 0), false);
            if (screen == "results")  // --screen results: a whole CPU fight played out, then its results
            {
                humans = 1;
                NewMatch();
                for (int k = 0; k < 216000 && match.Update(false) != MatchScreen.Result.Finished; ++k) { }
                results = new ResultsScreen(match);
                match = null;
            }
            FitFrame();
        }

        // The frame at the window's size (letterboxed to 16:9), drawn as 1280 × 720: stretching a 720p frame blurred it (the fight's own size is
        // Graphismes', Rl.BeginWorld). Recordings stay 1280 × 720; a --shot is the window's.
        void FitFrame()
        {
            var v = Rl.Viewport();
            int w = recTo >= 0 ? Rl.kScreenW : (int)v.width, h = recTo >= 0 ? Rl.kScreenH : (int)v.height;
            if (rt != null && rt.width == w && rt.height == h) return;
            if (rt != null) Destroy(rt);
            if (snap != null) Destroy(snap);
            snap = null;
            rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        }

        void Update()
        {
            ++frames;  // like frames_ in app.cpp: quit at the end of frame quitAfter
            time += 1.0f / 60.0f;
            Controls.UpdatePads();
            Ui.NewFrame(match == null || match.Paused);
            if (css == null && options == null) CharSelectScreen.Claim(slots, false, training);  // these two do it themselves
            if (frames == pauseAt && match != null) match.ForcePause();
            if (UnityEngine.InputSystem.Keyboard.current is { } kb && kb.f11Key.wasPressedThisFrame) SetFullscreen(!Screen.fullScreen);
            string from = Now();
            var left = match?.Match;
            Action drawFrom = Screens();
            bool blocked = wipeAt >= 0;
            if (blocked && ++wipeAt >= Ui.WipeFrames(wipe)) wipeAt = -1;
            if (blocked || vs != null) online?.Listen();
            if (blocked) { }
            else if (loading != null)
            {
                if (loading.Update(Controls.ReadMenuNav().confirm)) (loading, title) = (null, new TitleScreen());
            }
            else if (title != null)
            {
                var r = title.Update(Controls.ReadMenuNav());
                if (r == TitleScreen.Result.Quit) Application.Quit();
                if (r == TitleScreen.Result.Menu) (title, main) = (null, Menu());
            }
            else if (main != null)
            {
                var nav = Controls.ReadMenuNav();
                int item = main.Update(nav);
                if (item == MainMenuScreen.kQuit) Application.Quit();
                else if (item == MainMenuScreen.kOnline) (main, room) = (null, new OnlineScreen(slots[0].character, stage, kShipped));
                else if (item == MainMenuScreen.kFighters) (main, gallery) = (null, new GalleryScreen(kShipped));
                else if (item == MainMenuScreen.kOptions) (main, options) = (null, new SettingsScreen(slots, true));
                else if (item >= 0)  // JOUER, VERSUS, ENTRAÎNEMENT; ARÈNES trains in the arena it shows
                {
                    training = item == MainMenuScreen.kTraining || item == MainMenuScreen.kArenas;
                    main = null;
                    if (nav.device >= 0) CharSelectScreen.AssignDevice(slots, 0, slots[0].device);  // card 1 is a player (Claim gave them their device)
                    if (item == MainMenuScreen.kArenas) pick = new StageSelectScreen(Math.Max(stage, 0), true);
                    else OpenCss();
                }
            }
            else if (options != null)
            {
                if (options.Update(Controls.ReadMenuNav(options.Typing)))
                {
                    options = null;
                    if (optionsFromMatch) match.SetHitboxes(Settings.Current.showHitboxes);
                    else main = Menu(MainMenuScreen.kOptions);
                    optionsFromMatch = false;
                }
            }
            else if (gallery != null)
            {
                if (gallery.Update(Controls.ReadMenuNav())) (gallery, main) = (null, Menu(MainMenuScreen.kFighters));
            }
            else if (css != null)
            {
                var r = css.Update(Controls.ReadMenuNav());
                if (r == CharSelectScreen.Result.Back) (css, main) = (null, Menu());
                if (r == CharSelectScreen.Result.Next) (picked, css, pick) = (true, null, new StageSelectScreen(Math.Max(stage, 0), false));
            }
            else if (pick != null)
            {
                var r = pick.Update(Controls.ReadMenuNav());
                if (r == StageSelectScreen.Result.Back)
                {
                    if (pick.browse) main = Menu(MainMenuScreen.kArenas);
                    else OpenCss();
                    pick = null;
                }
                if (r == StageSelectScreen.Result.Go)
                {
                    stage = pick.Chosen();
                    pick = null;
                    StartFight();
                }
            }
            else if (room != null)
            {
                bool back = room.Update(Controls.ReadMenuNav(room.Typing));
                (online, stage, slots[0].character) = (room.Online, room.Stage, room.Character);
                if (back) (room, main) = (null, Menu(MainMenuScreen.kOnline));
            }
            else if (vs != null) { if (vs.Update(online != null ? default : Controls.ReadMenuNav())) vs = null; }  // online, both watch it whole
            else if (match != null) StepMatch();
            else if (results != null)
            {
                online?.Update(default);
                if (demo && online != null && results.Frames == 300) online.Ready = true;
                int b = results.Update(Controls.ReadMenuNav());
                if (b >= 0)  // rematch, other fighters, next arena, main menu
                {
                    if (b == 2) stage = ((stage < 0 ? 1 : stage) + 1) % Stage.List().Count;
                    results = null;
                    if (b == 3) { LeaveOnline(); main = Menu(); }
                    else if (online != null)
                    {
                        if (online.Port == 0) online.Rules.stage = stage < 0 ? 1 : stage;
                        room = new OnlineScreen(slots[0].character, stage, kShipped, online);
                    }
                    else if (b == 1) OpenCss();
                    else StartFight();
                }
            }
            if (match == null && online?.State == OnlineFight.Status.Playing)  // both are ready
            {
                (room, results, match) = (null, null, new MatchScreen(online, demo, debugFlag));
                vs = new VersusScreen(match.Match);
            }
            string to = Now();
            if (to != from && from != "loading") { leaving = drawFrom; StartWipe(from, to, left); }
            FxArt.NewFrame();
            FitFrame();
            Rl.BeginTextureMode(rt);
            Rl.ClearBackground(Rl.BLACK);
            Rl.BeginBlendMode(Rl.Blend.Frame);
            (wipeAt >= 0 && wipeAt < Ui.WipeSwap(wipe) ? leaving : Screens())();
            if (screen == "anim") ScreenPoses.DrawAnimSheet(Math.Max(0, tab), time);
            if (Settings.Current.showFps)
                Common.DrawTextOutlined($"{(int)(1.0f / Time.smoothDeltaTime + 0.5f)} FPS", 10, 8, 16, new Color32(150, 255, 150, 255), Rl.BLACK);
            if (wipeAt >= 0) Ui.Wipe(wipe, wipeAt, snap, wipeA, wipeB);
            Ui.DrawCursors(slots);
            Rl.EndTextureMode();
            foreach (var (frame, path) in shots)
                if (frame == frames) SaveFrame(path);
            if (recDir != null && frames >= recFrom && frames <= recTo && (frames - recFrom) % recEvery == 0)
                SaveFrame(Path.Combine(recDir, $"f_{frames:D5}.png"));
            if (uncapped && match != null && benchSteps > 0) { benchTime += Time.unscaledDeltaTime; ++benchFrames; }
            if (quitAfter > 0 && frames >= quitAfter) Application.Quit();
        }

        Action Screens()  // draws the screens open now, even after they are closed
        {
            var (l, t, mn, g, c, p, o, v, m, r, n) = (loading, title, main, gallery, css, pick, options, vs, match, results, room);
            return () =>
            {
                l?.Draw(time);
                t?.Draw();
                mn?.Draw(time);
                g?.Draw(time);
                c?.Draw(time);
                p?.Draw(time);
                if (o != null) o.Draw();
                else if (v != null) v.Draw(time);
                else if (m != null) m.Draw();
                r?.Draw(time);
                n?.Draw(time);
            };
        }

        string Now() => loading != null ? "loading" : title != null ? "title" : main != null ? "menu" : options != null ? "settings"
                        : room != null ? "online" : gallery != null ? "gallery" : css != null ? "css" : pick != null ? "stage" : vs != null ? "versus"
                        : match != null ? "match" : results != null ? "results" : "";

        // app.cpp goTo: the blade cuts into the VS, the choc opens a fight (the first two fighters' colours), a brush closes it
        // (the winner's) and wipes between the menus (Hakuen's).
        void StartWipe(string from, string to, Match left)
        {
            wipe = to == "versus" ? Ui.WipeKind.Cut : to == "match" && from != "settings" ? Ui.WipeKind.Flash
                   : from == "match" && to == "results" ? Ui.WipeKind.Game : Ui.WipeKind.Horizon;
            (wipeA, wipeB) = (Ui.Flood(Hero.H01), Ui.Flood(Hero.H02));
            if (wipe == Ui.WipeKind.Flash && match.Match.fighters.Count >= 2)
                (wipeA, wipeB) = (Ui.Flood(match.Match.fighters[0].def.hero), Ui.Flood(match.Match.fighters[1].def.hero));
            if (wipe == Ui.WipeKind.Game && left != null && left.winner >= 0)
                wipeA = Ui.Flood(left.fighters[left.cfg.teams ? left.Ranking()[0] : left.winner].def.hero);
            if (snap == null) snap = new RenderTexture(rt.descriptor);
            Graphics.CopyTexture(rt, snap);
            wipeAt = 0;
        }

        static MainMenuScreen Menu(int sel = 0)  // each visit features the next arena behind the quiet screens
        {
            Settings.Current.menuBg = (Settings.Current.menuBg + 1) % 3;
            Settings.Save();
            return new MainMenuScreen(sel);
        }

        void NewMatch()
        {
            var cfg = picked ? SlotConfig() : DemoConfig(fighters, stage, humans);
            (cfg.training, cfg.teams) = (training, (teams || picked && Settings.Current.teams) && !training);  // --teams, or the select's mode
            match = new MatchScreen(cfg, debugFlag);
        }
        void StartFight()  // a fight shows who fights whom first
        {
            NewMatch();
            if (!training) vs = new VersusScreen(match.Match);
        }
        void OpenCss() => css = new CharSelectScreen(slots, training, kShipped);  // it edits the slots in place

        // app.cpp startMatch: the select's cards; training is card 1 against a dummy; each player's device drives their port
        MatchConfig SlotConfig()
        {
            var st = Settings.Current;
            var cfg = new MatchConfig { stage = stage >= 0 ? stage % Stage.List().Count : 1, stocks = st.stocks, items = st.items && !training, weapons = st.weapons };
            for (int i = 0; i < 4; ++i)
            {
                int type = training ? (i == 0 ? 1 : i == 1 ? 2 : 0) : slots[i].type;
                int c = slots[i].character;
                Controls.Bind(i, type == 1 ? slots[i].device : -1);
                if (type != 0) cfg.slots[i] = new MatchConfig.Slot(true, c >= kShipped ? UnityEngine.Random.Range(0, kShipped) : c, type == 2, training ? st.cpuLevel : slots[i].level,
                                                                      CharSelectScreen.TeamOf(slots, i));
            }
            return cfg;
        }

        // main.cpp --demo: CPUs fight with the shipped fighters, on the old demo's stage 1 unless --stage.
        // The first `humans` slots are players; their CPU opponents get the settings' level, the rules are the settings'.
        public static MatchConfig DemoConfig(int[] fighters, int stage, int humans = 0)
        {
            var st = Settings.Current;
            var cfg = new MatchConfig { stage = stage >= 0 ? stage % Stage.List().Count : 1, stocks = st.stocks, items = st.items, weapons = st.weapons };
            for (int i = 0; i < 4 && i < fighters.Length; ++i)
            {
                int f = fighters[i] == kShipped ? UnityEngine.Random.Range(0, kShipped) : Math.Clamp(fighters[i], 0, kShipped - 1);  // kShipped: the select's dice, drawn each match
                cfg.slots[i] = new MatchConfig.Slot(true, f, i >= humans, humans > 0 ? st.cpuLevel : 9 - i, i / 2);
            }
            return cfg;
        }

        // app.cpp: 60 steps per second of real time whatever the frame rate (up to 8 a frame); --shot and --record step once a frame
        void StepMatch()
        {
            int steps = 1;
            if (shots.Count == 0 && recDir == null && !match.Paused)  // the pause runs once a frame, the step clock waits
            {
                float dt = Math.Min(Time.unscaledDeltaTime, 0.25f);
                if (Math.Abs(dt - 1.0f / 60.0f) < 0.002f) dt = 1.0f / 60.0f;  // a 60 Hz frame is exactly one step: no judder
                stepClock += dt * 60.0f;
                steps = Math.Min((int)(stepClock + 1e-3f), 8);
                stepClock = Math.Min(stepClock - steps, 1.0f);
            }
            for (int k = 0; k < steps; ++k)
            {
                var r = match.Update(k > 0);
                ++benchSteps;
                if (r == MatchScreen.Result.Finished)
                {
                    online?.Rest();
                    results = new ResultsScreen(match, online);
                    match = null;
                    break;
                }
                if (r == MatchScreen.Result.Quit)
                {
                    if (online == null) main = Menu();
                    else
                    {
                        bool mine = online.State == OnlineFight.Status.Playing;  // this player quits; otherwise the other one is gone
                        if (mine) LeaveOnline();
                        room = new OnlineScreen(slots[0].character, stage, kShipped, online, mine ? null : match);
                    }
                    match = null;
                    break;
                }
                if (r == MatchScreen.Result.Options)
                {
                    (options, optionsFromMatch) = (new SettingsScreen(slots, false), true);
                    break;
                }
                if (match.Paused) break;
            }
        }

        void OnGUI() => Rl.Show(rt);

        void LeaveOnline()
        {
            online?.Leave();
            online = null;
        }

        void OnApplicationQuit()
        {
            LeaveOnline();
            if (uncapped && benchTime > 0.0)
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "bench: {0} frames in {1:F2} s = {2:F1} FPS, {3:F1} game steps/s, render {4}x{5} -> {6}x{7}",
                                        benchFrames, benchTime, benchFrames / benchTime, benchSteps / benchTime, rt.width, rt.height, Screen.width, Screen.height));
        }

        void SaveFrame(string path)
        {
            var keep = RenderTexture.active;
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
            img.ReadPixels(new UnityEngine.Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = keep;
            File.WriteAllBytes(path, img.EncodeToPNG());
            Destroy(img);
        }
    }
}
