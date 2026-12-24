using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace TphAccess
{
    /// <summary>Sends text to NVDA (speech and braille) and keeps a message history.</summary>
    public static class Speech
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);
        [DllImport("nvdaControllerClient")]
        private static extern int nvdaController_testIfRunning();
        [DllImport("nvdaControllerClient", CharSet = CharSet.Unicode)]
        private static extern int nvdaController_speakText(string text);
        [DllImport("nvdaControllerClient", CharSet = CharSet.Unicode)]
        private static extern int nvdaController_brailleMessage(string text);
        [DllImport("nvdaControllerClient")]
        private static extern int nvdaController_cancelSpeech();

        public static readonly List<string> Messages = new List<string>();
        private static bool _loaded;
        private static string _last = "";
        private static int _historyIndex;

        public static void Init(string folder)
        {
            string dll = Path.Combine(folder, "nvdaControllerClient.dll");
            _loaded = LoadLibrary(dll) != IntPtr.Zero;
            if (!_loaded) Plugin.Log.LogError("Could not load " + dll);
            else if (nvdaController_testIfRunning() != 0) Plugin.Log.LogWarning("NVDA is not running; speech starts as soon as it is.");
        }

        private static readonly Regex Tags = new Regex("<[^<>]*>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);
        private static readonly Regex Breaks = new Regex(@"\s*(\r?\n|\\n)+\s*", RegexOptions.Compiled);

        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = Regex.Replace(text, "<br\\s*/?>", "\n");
            text = Tags.Replace(text, "");
            text = Breaks.Replace(text.Trim(), ". ");
            text = Spaces.Replace(text, " ").Trim();
            return text.Replace(".. ", ". ").Replace(":. ", ": ").Replace("!. ", "! ").Replace("?. ", "? ").Replace(",. ", ", ");
        }

        public static void Say(string text, bool interrupt = true)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            _last = text;
            if (Plugin.LogSpeech.Value) Plugin.Log.LogInfo((interrupt ? "SAY " : "QUEUE ") + text);
            if (!_loaded) return;
            try
            {
                if (interrupt) nvdaController_cancelSpeech();
                nvdaController_speakText(text);
                nvdaController_brailleMessage(text);
            }
            catch (Exception e)
            {
                _loaded = false;
                Plugin.Log.LogError(e);
            }
        }

        /// <summary>Queued announcement that is also stored in the F4 history.</summary>
        public static void Announce(string text)
        {
            text = Clean(text);
            if (text.Length == 0) return;
            if (Messages.Count > 0 && Messages[Messages.Count - 1] == text) return;
            Messages.Add(text);
            if (Messages.Count > 100) Messages.RemoveAt(0);
            _historyIndex = Messages.Count;
            Say(text, false);
        }

        public static void History(int step)
        {
            if (Messages.Count == 0) { Say(L.T("No messages yet", "Noch keine Meldungen")); return; }
            _historyIndex = Math.Max(0, Math.Min(Messages.Count - 1, _historyIndex + step));
            Say((_historyIndex + 1) + "/" + Messages.Count + ": " + Messages[_historyIndex]);
        }

        public static void Repeat() { Say(_last); }
    }

    /// <summary>Mod strings follow the game's language: German if the game is German, otherwise English.</summary>
    public static class L
    {
        public static string T(string en, string de)
        {
            string code = null;
            try { code = I2.Loc.LocalizationManager.CurrentLanguageCode; } catch { }
            return code != null && code.StartsWith("de") ? de : en;
        }
        public static string OnOff(bool on) => on ? T("on", "ein") : T("off", "aus");
    }
}
