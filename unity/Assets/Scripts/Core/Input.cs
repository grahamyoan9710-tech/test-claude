namespace ClashHorizon.Core
{
    // src/core/input.hpp: device-independent controller state for one frame.
    // The keyboard, gamepads and the CPU all produce one of these.
    public struct InputState
    {
        public Vec2 stick;    // movement stick, each axis in [-1, 1], +y = down
        public Vec2 cstick;   // "smash stick": instant smash attacks / aerials in a direction
        public bool attack;
        public bool special;
        public bool jump;
        public bool shield;
        public bool grab;
        public bool smash;    // keyboard "smash" key: smash attack / aerial towards the stick (or forward)
        public bool ultimate; // unleashes the ultimate (final smash) once the ultimate meter is full
        public bool weapon;   // summons weapon A, then switches A <-> B
        public bool tapJump;  // pushing the stick up jumps (as in Smash Bros.)
        public bool digital;  // the stick is keys (keyboard): no gentle tilt, so up + attack a little after is an up tilt

        // Online: 6 bytes. Both players' fights use the unpacked value, so the sticks' rounding is the same for both.
        public ulong Pack()
        {
            ulong Axis(float v) => (byte)(sbyte)(MathUtil.Clampf(v, -1.0f, 1.0f) * 127.0f);
            ulong Bit(bool b, int at) => b ? 1UL << at : 0UL;
            return Axis(stick.x) | Axis(stick.y) << 8 | Axis(cstick.x) << 16 | Axis(cstick.y) << 24 |
                   Bit(attack, 32) | Bit(special, 33) | Bit(jump, 34) | Bit(shield, 35) | Bit(grab, 36) | Bit(smash, 37) |
                   Bit(ultimate, 38) | Bit(weapon, 39) | Bit(tapJump, 40) | Bit(digital, 41);
        }

        public static InputState Unpack(ulong v)
        {
            float Axis(int at) => MathUtil.Clampf((sbyte)(byte)(v >> at) / 127.0f, -1.0f, 1.0f);
            bool Bit(int at) => (v >> at & 1) != 0;
            return new InputState
            {
                stick = new Vec2(Axis(0), Axis(8)), cstick = new Vec2(Axis(16), Axis(24)), attack = Bit(32), special = Bit(33), jump = Bit(34),
                shield = Bit(35), grab = Bit(36), smash = Bit(37), ultimate = Bit(38), weapon = Bit(39), tapJump = Bit(40), digital = Bit(41),
            };
        }
    }
}
