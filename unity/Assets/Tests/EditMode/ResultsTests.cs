using ClashHorizon.Core;
using ClashHorizon.Game;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace ClashHorizon.Tests
{
    public class ResultsTests
    {
        [Test]
        public void ResultsRowsFollowTheRankingAfterAFullFight()
        {
            var ms = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1));
            for (int k = 0; k < 216000 && ms.Update(false) != MatchScreen.Result.Finished; ++k) { }
            var rank = ms.Match.Ranking();
            var res = new ResultsScreen(ms);
            Assert.AreEqual(rank.Count, res.rows.Count);
            for (int i = 0; i < rank.Count; ++i) Assert.AreEqual(rank[i], res.rows[i].id);
            Assert.Greater(ms.FightFrames, 0);
            Assert.GreaterOrEqual(res.rows[0].bestHit, 0.0f);
            Assert.AreEqual(-1, res.Update(new Controls.MenuNav { confirm = true }));  // input waits 40 frames
        }

        // Two online menus on one machine: the guest changes fighter, both get ready, then the host leaves.
        [Test]
        public void Online_BothReadyStartsTheFight()
        {
            var link = UdpLink.Host(0);
            var host = new OnlineScreen(0, 3, 2, OnlineFight.Host(link, OnlineScreen.Rules(3), 0, "t"));
            var guest = new OnlineScreen(1, 0, 2, OnlineFight.Join(UdpLink.Join("127.0.0.1", link.LocalPort), 1, "t"));
            void Run(Controls.MenuNav h, Controls.MenuNav g)
            {
                for (int i = 0; i < 40; ++i)
                {
                    host.Update(i == 0 ? h : default);
                    guest.Update(i == 0 ? g : default);
                    System.Threading.Thread.Sleep(1);
                }
            }
            var ok = new Controls.MenuNav { confirm = true };
            Run(default, default);
            Assert.AreEqual((OnlineFight.Status.Room, 3), (guest.Online.State, guest.Online.Rules.stage));
            Run(default, new Controls.MenuNav { right = true });
            Run(default, ok);
            Assert.AreEqual((OnlineFight.Status.Room, true, 0), (host.Online.State, host.Online.OtherReady, host.Online.Other));
            Run(ok, default);
            Assert.AreEqual((OnlineFight.Status.Playing, OnlineFight.Status.Playing), (host.Online.State, guest.Online.State));
            host.Online.Leave();
            for (int i = 0; i < 40; ++i) guest.Update(default);
            Assert.AreEqual(OnlineFight.Status.Left, guest.Online.State);
            Assert.IsFalse(guest.Update(ok));  // « Retour en ligne »: the menu again, the connection closed
            Assert.IsNull(guest.Online);
            Assert.IsTrue(guest.Update(new Controls.MenuNav { back = true }));
        }

        [Test]
        public void Selects_CardsJoinAndPickThenTheArena()
        {
            var slots = new[]
            {
                new SlotSetup { type = 1, device = Controls.kKeyboard1 }, new SlotSetup { type = 2, device = Controls.kKeyboard2, character = 1 },
                new SlotSetup { device = Controls.kPad1 }, new SlotSetup { device = Controls.kPad1 + 1 },
            };
            var css = new CharSelectScreen(slots, false, 2);
            css.Steer(Controls.kKeyboard1, new Controls.MenuNav { right = true });  // J1's fighter: 0 -> 1
            Assert.AreEqual(1, slots[0].character);
            css.Steer(Controls.kKeyboard2, new Controls.MenuNav { confirm = true });  // the other keyboard joins: the CPU's card
            Assert.AreEqual((1, Controls.kKeyboard2), (slots[1].type, slots[1].device));
            css.Steer(Controls.kKeyboard2, new Controls.MenuNav { up = true });  // J2 to its plate
            css.Steer(Controls.kKeyboard2, new Controls.MenuNav { confirm = true });  // a player -> the CPU
            Assert.AreEqual(2, slots[1].type);
            bool teams = Settings.Current.teams;
            Settings.Current.teams = false;  // J2's last field is then the CPU's level
            css.Steer(Controls.kKeyboard2, new Controls.MenuNav { up = true });  // up to « Règles & mode »
            css.Steer(Controls.kKeyboard2, new Controls.MenuNav { confirm = true });  // opens the drawer
            for (int k = 0; k < 3; ++k) css.Update(new Controls.MenuNav { up = true });  // wraps past the free cards 4 and 3 to J2's last field
            css.Update(new Controls.MenuNav { right = true });
            Assert.AreEqual(System.Math.Min(Settings.Current.cpuLevel + 1, Fighter.kMaxCpuLevel), slots[1].level);
            Assert.AreEqual(CharSelectScreen.Result.Stay, css.Update(new Controls.MenuNav { back = true }));  // closes it, no more
            Settings.Current.teams = teams;
            Assert.AreEqual(CharSelectScreen.Result.Next, css.Update(new Controls.MenuNav { start = true }));
            CharSelectScreen.AssignDevice(slots, 1, Controls.kKeyboard1);  // card 1 takes card 2's old keyboard
            Assert.AreEqual((1, Controls.kKeyboard1, Controls.kKeyboard2), (slots[1].type, slots[1].device, slots[0].device));
            slots[1].type = 0;
            Assert.AreEqual(CharSelectScreen.Result.Stay, new CharSelectScreen(slots, false, 2).Update(new Controls.MenuNav { start = true }));
            Assert.AreEqual(CharSelectScreen.Result.Back, new CharSelectScreen(slots, false, 2).Update(new Controls.MenuNav { back = true }));
            var four = new[]
            {
                new SlotSetup { type = 1, device = Controls.kKeyboard1 }, new SlotSetup { type = 1, device = Controls.kKeyboard2 },
                new SlotSetup { device = Controls.kPad1 }, new SlotSetup { device = Controls.kPad1 + 1 },
            };
            var css4 = new CharSelectScreen(four, false, 2);
            css4.Steer(Controls.kPad1 + 1, new Controls.MenuNav { confirm = true });  // A alone does not join
            Assert.AreEqual(0, four[2].type);
            Assert.AreEqual(2, CharSelectScreen.Take(four, Controls.kPad1 + 1, true, true, false));  // START does, on the first free card
            css4.Steer(Controls.kPad1 + 1, new Controls.MenuNav { right = true });  // its fighter: 0 -> 1
            Assert.AreEqual((1, Controls.kPad1 + 1, 1), (four[2].type, four[2].device, four[2].character));

            var pick = new StageSelectScreen(Stage.List().Count - 1, false);
            pick.Update(new Controls.MenuNav { right = true });  // the last arena -> "?"
            Assert.IsTrue(pick.random);
            pick.Update(new Controls.MenuNav { right = true });  // wraps to the first
            Assert.AreEqual((false, 0), (pick.random, pick.stage));
            Assert.AreEqual(StageSelectScreen.Result.Go, pick.Update(new Controls.MenuNav { confirm = true }));
            Assert.AreEqual(0, pick.Chosen());
            foreach (var d in Roster.All()) Assert.That(CharSelectScreen.StatBars(d), Has.Length.EqualTo(5).And.All.InRange(1, 10));
        }

        [Test]
        public void Versus_SkipsOnlyAfter24FramesElseEndsOnItsOwn()
        {
            var m = new MatchScreen(GameMain.DemoConfig(new[] { 0, 1 }, 1)).Match;
            var vs = new VersusScreen(m);
            Assert.IsFalse(vs.Update(new Controls.MenuNav { confirm = true }));  // frame 1: too soon
            for (int f = 2; f < 25; ++f) Assert.IsFalse(vs.Update(default));
            Assert.IsTrue(vs.Update(new Controls.MenuNav { confirm = true }));  // frame 25
            var idle = new VersusScreen(m);
            for (int f = 1; f < VersusScreen.kFrames; ++f) Assert.IsFalse(idle.Update(default));
            Assert.IsTrue(idle.Update(default));
        }

        [Test]
        public void Devices_GoToThePlayerWhoPressesThem()
        {
            const int K1 = Controls.kKeyboard1, P1 = Controls.kPad1;
            var s = new[] { new SlotSetup { type = 1, device = K1 }, new SlotSetup { type = 2 }, new SlotSetup(), new SlotSetup() };
            Assert.AreEqual((0, P1), (CharSelectScreen.Take(s, P1, false, true, false), s[0].device));  // player 1: keyboard -> pad
            Assert.AreEqual((0, K1), (CharSelectScreen.Take(s, K1, false, true, false), s[0].device));  // and back
            Assert.AreEqual((1, P1), (CharSelectScreen.Take(s, P1, true, true, false), s[1].device));  // START: the next player, not player 1
            Assert.AreEqual((1, K1), (s[1].type, s[0].device));
            Assert.AreEqual(-1, CharSelectScreen.Take(s, P1, false, true, false));  // already player 2's
            Assert.AreEqual(-1, CharSelectScreen.Take(s, P1, true, true, false));
            Assert.AreEqual((0, P1 + 1), (CharSelectScreen.Take(s, P1 + 1, true, false, false), s[0].device));  // out of the select screen nobody joins
            s[2].type = s[3].type = 1;
            (s[2].device, s[3].device) = (P1 + 2, P1 + 3);
            Assert.AreEqual(-1, CharSelectScreen.Take(s, K1 + 1, true, true, false));  // four players: full
        }

        [Test]
        public void Settings_RoundTripAndClampBadLines()
        {
            var s = new Settings { masterVolume = 33, vsync = false, screenShake = 1, stocks = 5, items = false, cpuLevel = 9, tapJump = false, padStyle = 3,
                                  highQuality = false, upscale = 2, antiAlias = 2, sharpness = 80 };
            s.keys[1][3] = Key.B;
            s.pads[1][4, 1] = Controls.PadButton.Y;
            var back = Settings.FromText(s.ToText());
            Assert.AreEqual(s.ToText(), back.ToText());
            Assert.AreEqual(Key.B, back.keys[1][3]);
            Assert.AreEqual((Controls.PadButton.None, Controls.PadButton.Y), (back.pads[0][4, 1], back.pads[1][4, 1]));  // each player their own
            var bad = Settings.FromText("stocks=9\r\nmusic_volume=-4\nnope\nkb2.jump=99999\ncpu_level=x\nshow_fps = 1\npad.jump=40\npad2.jump=4\n");
            Assert.AreEqual(Key.Comma, bad.keys[1][4]);  // no such key: the default
            Assert.AreEqual(Controls.PadButton.Back, bad.pads[0][4, 0]);  // clamped
            Assert.AreEqual((Controls.PadButton.Y, Controls.PadButton.Back), (bad.pads[1][4, 0], bad.pads[3][4, 0]));  // pad.jump, up to 16.9: every player
            Assert.AreEqual(5, bad.stocks);
            Assert.AreEqual(0, bad.musicVolume);
            Assert.AreEqual(5, bad.cpuLevel);  // unreadable: the default
            Assert.IsTrue(bad.showFps);
        }

        [Test]
        public void Loading_CyclesTipsLoadsAllThenHolds()
        {
            var l = new LoadingScreen(2, 6);
            Assert.Greater(l.Count, 3);
            Assert.IsFalse(l.Update(true));
            Assert.AreEqual(0, l.tip);
            int f = 1;
            while (!l.Update(false)) Assert.Less(++f, 5000);
            Assert.AreEqual(l.Count, l.next);
            Assert.GreaterOrEqual(f, 30);  // « PRÊT » holds before the title
        }

        [Test]
        public void Gallery_WrapsBothWaysAndGoesBack()
        {
            var g = new GalleryScreen(2);
            Assert.IsFalse(g.Update(new Controls.MenuNav { up = true }));
            Assert.AreEqual(1, g.sel);
            g.Update(new Controls.MenuNav { down = true });
            Assert.AreEqual(0, g.sel);
            Assert.IsTrue(g.Update(new Controls.MenuNav { back = true }));
        }

        [Test]
        public void MainMenu_WalksToTrainingThenOnline()
        {
            Assert.AreEqual(TitleScreen.Result.Menu, new TitleScreen().Update(new Controls.MenuNav { confirm = true }));
            var main = new MainMenuScreen();
            main.Update(new Controls.MenuNav { down = true });
            main.Update(new Controls.MenuNav { down = true });
            Assert.AreEqual(MainMenuScreen.kTraining, main.Update(new Controls.MenuNav { confirm = true }));
            main.Update(new Controls.MenuNav { down = true });
            Assert.AreEqual(MainMenuScreen.kOnline, main.Update(new Controls.MenuNav { confirm = true }));
            main.Update(new Controls.MenuNav { back = true });
            Assert.AreEqual(MainMenuScreen.kQuit, main.sel);
        }
    }
}
