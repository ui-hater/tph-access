using System.Collections.Generic;
using UnityEngine;

namespace TphAccess
{
    /// <summary>Real keyboard plus keys from the controller and from the optional test driver.</summary>
    public static class Keys
    {
        private static readonly HashSet<KeyCode> InjectedDown = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> InjectedMods = new HashSet<KeyCode>();
        private static int _injectedFrame = -1;
        private static readonly Dictionary<KeyCode, float> Next = new Dictionary<KeyCode, float>();

        public static void Inject(IEnumerable<KeyCode> keys)
        {
            InjectedDown.Clear(); InjectedMods.Clear();
            _injectedFrame = Time.frameCount;
            foreach (KeyCode k in keys)
                if (k == KeyCode.LeftShift || k == KeyCode.LeftControl || k == KeyCode.LeftAlt) InjectedMods.Add(k);
                else InjectedDown.Add(k);
        }

        private static bool Injected(KeyCode k) => _injectedFrame == Time.frameCount && (InjectedDown.Contains(k) || InjectedMods.Contains(k));
        /// <summary>True while the hospital view runs in a frame whose keys already went to a menu.</summary>
        public static bool Blocked;

        public static bool Down(KeyCode k) => !Blocked && (Input.GetKeyDown(k) || Pad.Down(k) || Injected(k));
        public static bool Held(KeyCode k) => Input.GetKey(k) || Pad.Held(k) || Injected(k);
        public static bool Shift => Held(KeyCode.LeftShift) || Held(KeyCode.RightShift);
        // AltGr reports Ctrl+Alt on many European layouts, so it is not treated as Ctrl.
        public static bool Ctrl => (Held(KeyCode.LeftControl) || Held(KeyCode.RightControl)) && !Input.GetKey(KeyCode.AltGr);
        public static bool Alt => Held(KeyCode.LeftAlt);
        public static bool Enter => Down(KeyCode.Return) || Down(KeyCode.KeypadEnter);

        public static bool Repeat(KeyCode k)
        {
            float now = Time.unscaledTime;
            if (Down(k)) { Next[k] = now + 0.45f; return true; }
            if ((Input.GetKey(k) || Pad.Held(k)) && Next.TryGetValue(k, out float t) && now >= t) { Next[k] = now + 0.09f; return true; }
            return false;
        }
    }

    /// <summary>One-frame virtual mouse and Rewired events fed into the game's InputManager.</summary>
    public static class VInput
    {
        private static readonly int[] MouseDown = { -1, -1, -1 };
        private static readonly int[] MouseUp = { -1, -1, -1 };
        private static readonly int[] MouseQuick = { -1, -1, -1 };
        private static readonly Dictionary<int, int> BtnDown = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> BtnUp = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> BtnHeld = new Dictionary<int, int>();
        public static int EscapeConsumed = -1;
        public static int PickItemFrame = -1;

        public static void Press(int mouse) { MouseDown[mouse] = Time.frameCount; }
        public static void Release(int mouse) { MouseUp[mouse] = Time.frameCount; }
        public static void Quick(int mouse) { MouseQuick[mouse] = Time.frameCount; }
        public static void Button(int action) { BtnDown[action] = Time.frameCount; }
        public static void ButtonUp(int action) { BtnUp[action] = Time.frameCount; }
        public static void ButtonHold(int action) { BtnHeld[action] = Time.frameCount; }

        public static void ClearQuick(int m) { MouseQuick[m] = -1; }
        public static bool IsPress(int m) => MouseDown[m] == Time.frameCount;
        public static bool IsRelease(int m) => MouseUp[m] == Time.frameCount;
        public static bool IsQuick(int m) => MouseQuick[m] == Time.frameCount;
        public static bool IsButton(int a) => BtnDown.TryGetValue(a, out int f) && f == Time.frameCount;
        public static bool IsButtonUp(int a) => BtnUp.TryGetValue(a, out int f) && f == Time.frameCount;
        public static bool IsButtonHeld(int a) => BtnHeld.TryGetValue(a, out int f) && f == Time.frameCount;
    }
}
