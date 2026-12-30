using System.Collections.Generic;

namespace ClashHorizon.Core
{
    // The body that can be hit, as drawn at each tick of each move and state. The numbers (BodyBoxTable.cs) are measured on
    // the clips by tools/boxes/body_boxes.py: run it again when a clip or its line in sheets.txt changes.
    public static class BodyBoxes
    {
        const int kState = MoveId.MOVE_COUNT, kTumble = kState + (int)FState.Respawn + 1, kJump = kTumble + 1, kAirHurt = kTumble + 2;
        public const int kKeys = kTumble + 3;

        // What is drawn: a move, a state, or one of the pictures that share a state (as Pose.PickClip picks them).
        public static int Key(Fighter f)
        {
            if (f.state == FState.Attack && f.move >= 0) return f.move;
            if (f.state == FState.Air && f.tumble) return kTumble;
            if (f.state == FState.Air && f.vel.y < 0.0f) return kJump;
            if (f.state == FState.Hitstun && f.tumble && f.stateFrame > 10) return kTumble;
            if (f.state == FState.Hitstun && !f.grounded) return kAirHurt;
            return kState + (int)f.state;
        }

        // Per weapon (bare hands first) and key: a rectangle per tick, from her feet, facing right. Null: not measured.
        public static Rect[][] Of(string id)
        {
            if (!BodyBoxTable.rows.TryGetValue(id, out var rows)) return null;
            var body = new Rect[3 * kKeys][];
            foreach (short[] r in rows)  // key, then ticks, x, up, width, height for each drawing
            {
                var ticks = new List<Rect>();
                for (int i = 1; i < r.Length; i += 5)
                    for (int n = 0; n < r[i]; ++n) ticks.Add(new Rect(r[i + 1], -r[i + 2] - r[i + 4], r[i + 3], r[i + 4]));
                body[r[0]] = ticks.ToArray();
            }
            for (int i = kKeys; i < body.Length; ++i) body[i] ??= body[i % kKeys];  // a clip the weapon borrows from the bare hands
            return body;
        }
    }
}
