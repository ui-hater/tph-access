using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TphAccess
{
    [BepInPlugin("tph.access", "Two Point Hospital Access", "1.1.0")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;
        public static ConfigEntry<bool> LogSpeech;
        public static ConfigEntry<bool> TestDriver;
        public static ConfigEntry<bool> ReadTooltips;
        public static ConfigEntry<bool> ReadCoordinates;
        public static ConfigEntry<bool> Controller;
        public static string Folder;

        private void Awake()
        {
            Log = Logger;
            Folder = Path.GetDirectoryName(Info.Location);
            LogSpeech = Config.Bind("Debug", "LogSpeech", false, "Write everything that is spoken to the BepInEx log.");
            TestDriver = Config.Bind("Debug", "TestDriver", false, "Read test key presses from testkeys.txt in the plugin folder. Leave this off.");
            ReadTooltips = Config.Bind("Speech", "ReadTooltips", true, "Read tooltips after the label of a menu item.");
            ReadCoordinates = Config.Bind("Speech", "ReadCoordinates", true, "Read tile coordinates while moving around the hospital.");
            Controller = Config.Bind("Input", "Controller", true, "Use a connected game controller.");
            Speech.Init(Folder);
            var harmony = new Harmony("tph.access");
            foreach (Type type in typeof(Plugin).Assembly.GetTypes())
            {
                if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e) { Log.LogError("Patch " + type.Name + " failed: " + e); }
            }
            Speech.Say(L.T("Two Point Hospital Access loaded. Press F1 for help.", "Two Point Hospital Access geladen. F1 für Hilfe."));
        }
    }

    /// <summary>Per-frame entry point, called right before the game's own App.Update.</summary>
    public static class Mod
    {
        public static App App;
        public static bool Enabled = true;
        private static string _lastError;
        private static int _testIndex = -1;
        private static float _testWait;

        public static Level Level => App?.Level;
        public static bool MapVisible => App != null && App.Metagame != null && App.MetagameMap != null && App.MetagameMap.IsVisible;
        public static bool OpeningVisible => App != null && App.OpeningScreen != null && App.OpeningScreen.IsVisible;
        public static bool LevelReady => Level != null && !App.IsLoading && !MapVisible && !OpeningVisible && Level.HUD != null && Level.CursorManager != null && !Loading;
        public static bool Loading => App != null && App.LoadSaveProgressScreen != null && App.LoadSaveProgressScreen.IsVisible;
        /// <summary>True when the arrow keys control the tile cursor rather than a menu.</summary>
        public static bool WorldMode => Enabled && LevelReady && !Ui.Active;

        public static void Tick(App app)
        {
            App = app;
            if (app == null) return;
            try
            {
                if (Plugin.TestDriver.Value) RunTestDriver();
                if (Keys.Ctrl && Keys.Down(KeyCode.F12))
                {
                    Enabled = !Enabled;
                    Speech.Say(L.T("Accessibility mod ", "Barrierefreiheits-Mod ") + L.OnOff(Enabled));
                    if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = !Enabled;
                }
                if (!Enabled) return;
                if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
                Pad.Tick();
                Announcer.Tick();
                bool menu = Ui.Active;
                Ui.Tick();
                Keys.Blocked = menu;
                try { World.Tick(); } finally { Keys.Blocked = false; }
                if (!Ui.EditingText && !Ui.BindingKey) Global();
            }
            catch (Exception e)
            {
                string text = e.ToString();
                if (text != _lastError) { _lastError = text; Plugin.Log.LogError(text); }
            }
        }

        private static void Global()
        {
            if (Pad.Commands) Ui.ShowCommands();
            else if (Keys.Down(KeyCode.F1)) Ui.ShowHelp();
            else if (Keys.Down(KeyCode.F2)) Announcer.Status();
            else if (Keys.Down(KeyCode.F3)) Announcer.Objectives();
            else if (Keys.Down(KeyCode.F4)) Speech.History(Keys.Shift ? 1 : -1);
            else if (Keys.Down(KeyCode.F5)) Speech.Repeat();
            else if (Keys.Down(KeyCode.F6)) Ui.Toggle();
            else if (Keys.Ctrl && Keys.Down(KeyCode.S))
            {
                if (!LevelReady) { Speech.Say(L.T("Nothing to save here", "Hier gibt es nichts zu speichern")); return; }
                App.QuickSaveDeferred();
                Speech.Say(L.T("Saving", "Speichert"));
            }
        }

        private static void RunTestDriver()
        {
            Application.runInBackground = true;
            if (Time.unscaledTime < _testWait) return;
            string path = Path.Combine(Plugin.Folder, "testkeys.txt");
            _testWait = Time.unscaledTime + 0.15f;
            if (!File.Exists(path)) return;
            string[] lines;
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new StreamReader(f)) lines = r.ReadToEnd().Split(new[] { (char)10 }, StringSplitOptions.RemoveEmptyEntries);
            }
            catch (IOException) { return; }
            if (_testIndex < 0) _testIndex = 0;
            if (_testIndex >= lines.Length) return;
            string line = lines[_testIndex++].Trim();
            if (line.Length == 0 || line[0] == '#') return;
            Plugin.Log.LogInfo("KEY " + line);
            _testWait = Time.unscaledTime + 0.35f;
            if (line.StartsWith("wait ")) { _testWait = Time.unscaledTime + float.Parse(line.Substring(5), System.Globalization.CultureInfo.InvariantCulture); return; }
            if (line.StartsWith("shot ")) { ScreenCapture.CaptureScreenshot(Path.Combine(Plugin.Folder, line.Substring(5))); return; }
            if (line == "dump") { Ui.Dump(); return; }
            var keys = new List<KeyCode>();
            foreach (string part in line.Split('+'))
            {
                string name = part == "Ctrl" ? "LeftControl" : part == "Shift" ? "LeftShift" : part;
                if (Enum.TryParse(name, true, out KeyCode k)) keys.Add(k); else Plugin.Log.LogWarning("Unknown key " + part);
            }
            Keys.Inject(keys);
        }
    }

}
