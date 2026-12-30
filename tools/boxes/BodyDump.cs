// Which drawing each fighter shows at every tick of every state and move (BodyBoxes.Key), for body_boxes.py. It needs the
// game to run without Unity: compile it with the shim's files (project files, unity_shim/), in place of its Program.cs.
//   dotnet run -c Release -p:Repo=/path/to/test-claude -- /path/to/test-claude frames.tsv
using System;
using System.IO;
using System.Reflection;
using ClashHorizon.Core;
using ClashHorizon.Game;
using UnityEngine;

static class BodyDump
{
    const BindingFlags kAny = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    static object Art(string name, params object[] a) => typeof(FighterArt).GetMethod(name, kAny).Invoke(null, a);

    static void Main(string[] a)
    {
        Resources.Root = a[0] + "/assets";
        using var o = new StreamWriter(a[1]);
        for (int who = 0; who < 3; ++who)
            for (int slot = -1; slot < 2; ++slot)
                for (int key = 0; key < BodyBoxes.kKeys; ++key) Dump(o, who, slot, key);
    }

    static void Dump(StreamWriter o, int who, int slot, int key)
    {
        var cfg = new MatchConfig { items = false, weapons = false };
        cfg.slots[0] = new MatchConfig.Slot(true, who, true, 5);
        cfg.slots[1] = new MatchConfig.Slot(true, (who + 1) % 3, true, 5);
        var m = new Match(cfg) { frame = 1000 };
        Fighter f = m.fighters[0];
        if (slot >= 0) m.EquipWeapon(f, slot);
        f.facing = 1;
        int extra = key - MoveId.MOVE_COUNT - (int)FState.Respawn - 1, ticks = 1;
        bool move = key < MoveId.MOVE_COUNT;
        FState s = move ? FState.Attack : extra < 0 ? (FState)(key - MoveId.MOVE_COUNT) : extra < 2 ? FState.Air : FState.Hitstun;
        if (s == FState.Dead || (move && !f.MoveDef(key).Exists())) return;
        MoveDef md = move ? f.MoveDef(key) : null;
        f.state = s; f.move = move ? key : -1; f.tumble = extra == 0; f.vel.y = extra == 1 ? -5 : 5;
        f.grounded = move ? !(key >= MoveId.NAir && key <= MoveId.DAir) && !md.helplessAfter : s != FState.Air && s != FState.AirDodge && s != FState.Helpless && extra != 2;
        // How long each picture runs (a loop: 40 ticks, one average box for them all).
        ticks = move ? md.duration : s switch
        {
            FState.JumpSquat => f.def.jumpSquat, FState.Landing => 6, FState.Roll => 28, FState.SpotDodge => 24, FState.AirDodge => 34,
            FState.Hitstun => extra == 2 ? 1 : 14, FState.Knockdown => 11, FState.GetUp => 22, FState.LedgeClimb => 18,
            FState.Crouch or FState.Shield or FState.ShieldStun => 6, FState.Run => 60, _ => extra == 1 ? 21 : 40
        };
        f.timer = ticks;
        for (int t = 0; t < ticks; ++t)
        {
            f.stateFrame = f.moveFrame = t;
            f.pos.x = t * 6.0f;  // the walk and the run follow the ground covered
            Pose p = Pose.ComputePose(f, m, t / 60.0f);
            if (p.sheet < 0) return;
            object sheet = Art("Ok", f.def, p.sheet);
            bool loop = !move && FighterArt.Loops(f.def, p.sheet) || s == FState.Run;
            o.WriteLine(string.Join('\t', f.def.id, slot, key, t, FighterArt.SheetName(p.sheet), Art("SheetFrame", sheet, p), loop ? 1 : 0,
                                    (int)f.def.width, (int)f.def.height, FormattableString.Invariant($"{p.sheetOffset.y:0.##}")));
        }
    }
}
