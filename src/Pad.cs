using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Rewired;
using TH20;
using UnityEngine;

namespace TphAccess
{
    /// <summary>Turns controller input into the mod's own keys, depending on what is active.</summary>
    public static class Pad
    {
        private enum B { Up, Down, Left, Right, A, B, X, Y, LB, RB, Back, Start, L3, R3, RUp, RDown, RLeft, RRight, Count }

        private static bool[] _now = new bool[(int)B.Count], _before = new bool[(int)B.Count];
        private static bool _lt, _rt;
        private static Vector2 _left, _right;
        private static readonly HashSet<KeyCode> DownKeys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> HeldKeys = new HashSet<KeyCode>();
        private static int _frame = -1;
        private static KeyCode[] _queued;
        private static bool _commands;

        public static bool Connected { get; private set; }

        public static bool Down(KeyCode k) => _frame == Time.frameCount && DownKeys.Contains(k);
        public static bool Held(KeyCode k) => _frame == Time.frameCount && HeldKeys.Contains(k);
        /// <summary>True in the frame in which Start was pressed.</summary>
        public static bool Commands => _frame == Time.frameCount && _commands;

        /// <summary>Presses these keys in the next frame, used by the command list.</summary>
        public static void Queue(KeyCode[] keys) { _queued = keys; }

        public static void Tick()
        {
            _frame = Time.frameCount;
            DownKeys.Clear(); HeldKeys.Clear();
            _commands = false;
            if (_queued != null) { Emit(_queued, true); _queued = null; }

            bool[] swap = _before; _before = _now; _now = swap;
            Array.Clear(_now, 0, _now.Length);
            _lt = _rt = false;
            _left = _right = Vector2.zero;
            bool connected = Plugin.Controller.Value && Read();
            if (connected != Connected)
            {
                Connected = connected;
                Speech.Say(connected ? L.T("Controller connected. Start opens the command list.", "Controller verbunden. Start öffnet die Befehlsliste.") : L.T("Controller disconnected", "Controller getrennt"), false);
            }
            if (!connected) return;
            Stick(_left, B.Up, B.Down, B.Left, B.Right);
            Stick(_right, B.RUp, B.RDown, B.RLeft, B.RRight);
            // While the game waits for a new key binding the controller must not press anything.
            if (Ui.BindingKey) return;
            for (B b = 0; b < B.Count; b++)
            {
                if (!_now[(int)b]) continue;
                bool pressed = !_before[(int)b];
                if (b == B.Start) _commands |= pressed;
                else Emit(Map(b), pressed);
            }
        }

        private static void Emit(KeyCode[] keys, bool pressed)
        {
            foreach (KeyCode k in keys)
            {
                HeldKeys.Add(k);
                if (pressed) DownKeys.Add(k);
            }
        }

        // ---- Mapping ---------------------------------------------------------------------------------
        private static KeyCode[] K(params KeyCode[] keys) => keys;
        private const KeyCode Shift = KeyCode.LeftShift, Ctrl = KeyCode.LeftControl;

        private static KeyCode[] Arrow(KeyCode k) => _rt ? K(Shift, k) : _lt ? K(Ctrl, k) : K(k);

        private static KeyCode[] Map(B b)
        {
            // The same everywhere.
            switch (b)
            {
                case B.Up: return Arrow(KeyCode.UpArrow);
                case B.Down: return Arrow(KeyCode.DownArrow);
                case B.Left: return Arrow(KeyCode.LeftArrow);
                case B.Right: return Arrow(KeyCode.RightArrow);
                case B.A: return _rt ? K(Shift, KeyCode.Return) : _lt ? K(Ctrl, KeyCode.Return) : K(KeyCode.Return);
                case B.B: return K(KeyCode.Escape);
                case B.Back: return K(KeyCode.F6);
                case B.L3: return K(KeyCode.Home);
                case B.X when _lt: return K(KeyCode.F5);
                case B.LB when _rt: return K(KeyCode.F4);
                case B.RB when _rt: return K(Shift, KeyCode.F4);
            }
            if (Ui.Active)
                switch (b)
                {
                    case B.X: return K(Ctrl, KeyCode.Space);
                    case B.Y: return K(KeyCode.Space);
                    case B.LB: return K(Shift, KeyCode.Tab);
                    case B.RB: return K(KeyCode.Tab);
                    case B.R3: return K(KeyCode.End);
                    case B.RUp: return K(KeyCode.PageUp);
                    case B.RDown: return K(KeyCode.PageDown);
                    case B.RLeft: return K(Shift, KeyCode.LeftArrow);
                    case B.RRight: return K(Shift, KeyCode.RightArrow);
                    default: return K();
                }
            bool room = World.Mode is CursorRoomBuild, item = World.Mode is CursorRoomItem, move = World.Mode is CursorRoomMove;
            switch (b)
            {
                case B.X: return _rt ? K(room ? KeyCode.Delete : KeyCode.G) : K(KeyCode.K);
                case B.Y:
                    if (room || item) return _lt ? K(KeyCode.I) : _rt && room ? K(Shift, KeyCode.F) : K(KeyCode.F);
                    return K(_lt ? KeyCode.F3 : _rt ? KeyCode.Delete : KeyCode.Tab);
                case B.LB: return item || move ? K(Shift, KeyCode.R) : _lt ? K(Ctrl, KeyCode.PageUp) : K(KeyCode.PageUp);
                case B.RB: return item || move ? K(KeyCode.R) : _lt ? K(Ctrl, KeyCode.PageDown) : K(KeyCode.PageDown);
                case B.R3: return K(KeyCode.C);
                case B.RUp: return K(KeyCode.Space);
                case B.RDown: return K(KeyCode.F2);
                case B.RLeft: return K(KeyCode.Comma);
                case B.RRight: return K(KeyCode.Period);
                default: return K();
            }
        }

        // ---- Reading ---------------------------------------------------------------------------------
        private static void Set(B b, bool on) { if (on) _now[(int)b] = true; }

        /// <summary>Four directions from a stick; a direction that is already held lets go later than it starts.</summary>
        private static void Stick(Vector2 v, B up, B down, B left, B right)
        {
            bool vertical = Mathf.Abs(v.y) >= Mathf.Abs(v.x);
            B b = vertical ? (v.y > 0 ? up : down) : (v.x > 0 ? right : left);
            float size = vertical ? Mathf.Abs(v.y) : Mathf.Abs(v.x);
            Set(b, size > (_before[(int)b] ? 0.4f : 0.6f));
        }

        private static void AddStick(ref Vector2 to, Vector2 v) { if (v.sqrMagnitude > to.sqrMagnitude) to = v; }

        private static bool Read() => ReadRewired() || ReadXInput();

        private static bool ReadRewired()
        {
            if (!ReInput.isReady) return false;
            bool any = false;
            foreach (Joystick j in ReInput.controllers.Joysticks)
            {
                IGamepadTemplate g = j.GetTemplate<IGamepadTemplate>();
                if (g == null) continue;
                any = true;
                Set(B.Up, g.dPad.up.value); Set(B.Down, g.dPad.down.value); Set(B.Left, g.dPad.left.value); Set(B.Right, g.dPad.right.value);
                Set(B.A, g.a.value); Set(B.B, g.b.value); Set(B.X, g.x.value); Set(B.Y, g.y.value);
                Set(B.LB, g.leftBumper.value); Set(B.RB, g.rightBumper.value);
                Set(B.Back, g.back.value); Set(B.Start, g.start.value);
                Set(B.L3, g.leftStick.press.value); Set(B.R3, g.rightStick.press.value);
                _lt |= g.leftTrigger.value > 0.4f; _rt |= g.rightTrigger.value > 0.4f;
                AddStick(ref _left, g.leftStick.value); AddStick(ref _right, g.rightStick.value);
            }
            return any;
        }

        // Xbox-compatible controllers the game's input library does not list.
        [StructLayout(LayoutKind.Sequential)]
        private struct XState { public uint Packet; public ushort Buttons; public byte Lt, Rt; public short Lx, Ly, Rx, Ry; }

        [DllImport("xinput1_4.dll")]
        private static extern uint XInputGetState(uint index, out XState state);

        private static int _slot = -1;
        private static float _nextSearch;
        private static bool _noXInput;

        private static bool ReadXInput()
        {
            if (_noXInput || !Application.isFocused) return Connected && _slot >= 0;
            XState s = default;
            try
            {
                if (_slot >= 0 && XInputGetState((uint)_slot, out s) != 0) _slot = -1;
                // Asking for empty slots is slow, so search only now and then.
                if (_slot < 0 && Time.unscaledTime >= _nextSearch)
                {
                    _nextSearch = Time.unscaledTime + 3f;
                    for (uint i = 0; i < 4 && _slot < 0; i++) if (XInputGetState(i, out s) == 0) _slot = (int)i;
                }
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { _noXInput = true; _slot = -1; }
            if (_slot < 0) return false;
            B[] bits = { B.Up, B.Down, B.Left, B.Right, B.Start, B.Back, B.L3, B.R3, B.LB, B.RB, B.Count, B.Count, B.A, B.B, B.X, B.Y };
            for (int i = 0; i < bits.Length; i++) if (bits[i] != B.Count) Set(bits[i], (s.Buttons & (1 << i)) != 0);
            _lt = s.Lt > 100; _rt = s.Rt > 100;
            _left = new Vector2(s.Lx, s.Ly) / 32767f; _right = new Vector2(s.Rx, s.Ry) / 32767f;
            return true;
        }
    }
}
