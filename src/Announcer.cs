using System;
using System.Collections.Generic;
using System.Text;
using TH20;
using UnityEngine;

namespace TphAccess
{
    public static class Announcer
    {
        private static bool _loading;
        private static bool _video;
        private static bool _map;
        private static Level _level;
        private static bool _levelAnnounced;

        public static string Safe(Func<string> f)
        {
            try { return f() ?? ""; } catch (Exception) { return ""; }
        }

        public static string Join(params string[] parts)
        {
            var sb = new StringBuilder();
            foreach (string p in parts)
            {
                string c = Speech.Clean(p);
                if (c.Length == 0) continue;
                if (sb.Length > 0) sb.Append(char.IsPunctuation(sb[sb.Length - 1]) ? " " : ", ");
                sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Percent(float value01) => Mathf.RoundToInt(value01 * 100f) + "%";

        public static void Tick()
        {
            bool loading = Mod.Loading;
            if (loading && !_loading) Speech.Say(L.T("Loading", "Lädt"), false);
            _loading = loading;

            bool video = Mod.App.FullScreenVideoMenu != null && Mod.App.FullScreenVideoMenu.IsPlaying;
            if (video && !_video) Speech.Say(L.T("Video playing. Escape to skip.", "Video läuft. Escape zum Überspringen."), false);
            _video = video;
            if (video && Mod.App.OpeningScreen != null && (Keys.Down(KeyCode.Escape) || Keys.Enter)) Mod.App.OpeningScreen._debugSkipPressedThisFrame = true;

            bool map = Mod.MapVisible && !Mod.OpeningVisible && !loading;
            if (map && !_map) Speech.Say(L.T("Career map", "Karrierekarte"), false);
            _map = map;

            if (Mod.Level != _level) { _level = Mod.Level; _levelAnnounced = false; }
            if (!_levelAnnounced && Mod.LevelReady)
            {
                _levelAnnounced = true;
                World.OnLevelStart();
                Speech.Announce(L.T("Hospital ", "Krankenhaus ") + Safe(() => _level.Config.GetDisplayName()) + L.T(" ready. F1 for help, F3 for objectives.", " bereit. F1 für Hilfe, F3 für Ziele."));
            }
        }

        public static void ObjectiveStarted(Objective o)
        {
            var parts = new List<string> { L.T("New objective: ", "Neues Ziel: ") + Safe(o.GetTitleText), Safe(o.GetDescriptionText) };
            foreach (ObjectiveSubGoal g in o.SubGoals)
                if (g.Definition != null && g.Definition.DisplayOnHUD) parts.Add(Safe(g.ProgressText));
            parts.Add(Hint(o));
            Speech.Announce(Join(parts.ToArray()));
        }

        /// <summary>The game explains its tutorial goals with the mouse; say which mod keys do the same.</summary>
        private static string Hint(Objective o)
        {
            foreach (ObjectiveSubGoal g in o.SubGoals)
            {
                switch (g.GetType().Name)
                {
                    case "SubGoalCameraMovement": return L.T("Keys: arrow keys move, V turns and zooms the camera.", "Tasten: Pfeiltasten bewegen, V dreht und zoomt die Kamera.");
                    case "SubGoalBuildReception": case "SubGoalBuildItem": case "SubGoalBuildItemScore": return L.T("Keys: I opens the item list. After choosing, F finds a place and Enter places it.", "Tasten: I öffnet die Gegenstände. Nach der Auswahl sucht F einen Platz und Eingabe platziert.");
                    case "SubGoalBuildRoom": case "SubGoalOpenRoom": case "SubGoalRoomCount": return L.T("Keys: B opens the room list. After choosing, F finds a place and Shift F builds there.", "Tasten: B öffnet die Raumliste. Nach der Auswahl sucht F einen Platz und Umschalt F baut dort.");
                    case "SubGoalHireStaff": return L.T("Keys: H opens hiring. After hiring, go to a room and press Enter to put them down.", "Tasten: H öffnet das Einstellen. Danach zu einem Raum gehen und mit Eingabe absetzen.");
                    case "SubGoalBuyPlots": return L.T("Keys: Control Page down until Plots, then Page down and Enter.", "Tasten: Strg Bild runter bis Grundstücke, dann Bild runter und Eingabe.");
                }
            }
            return "";
        }

        /// <summary>Progress such as "2 / 5"; camera goals and the like have none.</summary>
        public static string GoalText(Objective o, ObjectiveSubGoal g)
        {
            string goal = Speech.Clean(Safe(() => g.Definition.GoalText(o))), progress = Speech.Clean(Safe(g.ProgressText));
            if (goal.Length == 0 && g.Definition is SubGoalDefinitionCameraMovement) goal = L.T("move the camera, press V", "Kamera bewegen, V drücken");
            if (progress == goal || goal.Contains(progress)) return goal;
            return Join(goal, progress);
        }

        public static void Objectives()
        {
            if (Mod.Level == null) { Speech.Say(L.T("No hospital loaded", "Kein Krankenhaus geladen")); return; }
            var sb = new StringBuilder();
            foreach (LevelObjective o in Mod.Level.LevelScriptManager.ActiveObjectives)
            {
                if (!o.IsVisible) continue;
                sb.Append(Speech.Clean(Safe(o.GetTitleText))).Append(": ").Append(Speech.Clean(Safe(o.GetDescriptionText))).Append(" ");
                foreach (ObjectiveSubGoal g in o.SubGoals)
                {
                    if (g.Definition == null || !g.Definition.DisplayOnHUD) continue;
                    string goal = GoalText(o, g);
                    sb.Append(goal);
                    if (g.Completed() && !goal.Contains("Done") && !goal.Contains("Erledigt")) sb.Append(L.T(" (done)", " (erledigt)"));
                    sb.Append(". ");
                }
            }
            Speech.Say(sb.Length == 0 ? L.T("No active objectives", "Keine aktiven Ziele") : sb.ToString());
        }

        public static void Status()
        {
            Level l = Mod.Level;
            if (l == null) { Speech.Say(L.T("No hospital loaded", "Kein Krankenhaus geladen")); return; }
            string time = l.GameTime.IsPausedByUser ? L.T("paused", "pausiert") : L.T("speed ", "Tempo ") + (l.GameTime.TimeScaleIndex + 1);
            Speech.Say(Join(
                StringUtils.FormatCurrency(l.FinanceManager.Balance),
                Safe(() => (l.TimelineManager.Day + 1) + " " + GameDate.GetMonthShortName(l.TimelineManager.Month) + L.T(", year ", ", Jahr ") + (l.TimelineManager.Year + 1)),
                time,
                L.T("reputation ", "Ruf ") + Percent(l.ReputationTracker.OverallReputation),
                L.T("hospital level ", "Krankenhausstufe ") + l.PrestigeTracker.Level,
                l.CharacterManager.Patients.Count + L.T(" patients", " Patienten"),
                l.CharacterManager.StaffMembers.Count + L.T(" staff", " Mitarbeiter"),
                l.Notifications.NumOfMessages + L.T(" notifications", " Benachrichtigungen")));
        }
    }
}
