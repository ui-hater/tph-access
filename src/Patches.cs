using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TH20;
using UnityEngine;

namespace TphAccess
{
    [HarmonyPatch(typeof(MainScript), "Update")]
    internal static class PatchTick
    {
        private static void Prefix(MainScript __instance) { Mod.Tick(__instance._app); }
    }

    // ---- Input -------------------------------------------------------------------------------
    [HarmonyPatch(typeof(InputManager), nameof(InputManager.Update))]
    internal static class PatchInputUpdate
    {
        private static void Postfix(InputManager __instance)
        {
            if (!Mod.Enabled) return;
            __instance.IsMouseOverGui = !Mod.WorldMode;
            __instance._currentlyDraggingScrollbar = false;
        }
    }

    [HarmonyPatch(typeof(InputManager), nameof(InputManager.Flush))]
    internal static class PatchFlush
    {
        private static void Postfix() { for (int i = 0; i < 3; i++) VInput.ClearQuick(i); }
    }

    [HarmonyPatch]
    internal static class PatchMouse
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "GetMouseUp", "GetMouseDown", "GetMouse", "GetMouseQuick", "GetMouseQuickOnScene", "GetMouseUpOnScene", "GetMouseDownOnScene", "GetMouseOnScene", "GetMouseDrag", "GetMouseDragOnScene" })
                yield return AccessTools.Method(typeof(InputManager), name);
        }

        private static bool Prefix(MethodBase __originalMethod, MouseButton mouseButton, ref bool __result)
        {
            if (!Mod.Enabled) return true;
            int b = (int)mouseButton;
            switch (__originalMethod.Name)
            {
                case "GetMouseDown": case "GetMouseDownOnScene": __result = VInput.IsPress(b); break;
                case "GetMouseUp": case "GetMouseUpOnScene": __result = VInput.IsRelease(b); break;
                case "GetMouseQuick": case "GetMouseQuickOnScene": __result = VInput.IsQuick(b); break;
                default: __result = false; break;
            }
            return false;
        }
    }

    [HarmonyPatch]
    internal static class PatchKeys
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "GetKey", "GetKeyDown", "GetKeyUp" }) yield return AccessTools.Method(typeof(InputManager), name);
        }

        private static bool Prefix(MethodBase __originalMethod, KeyCode key, ref bool __result)
        {
            if (!Mod.Enabled) return true;
            __result = key == KeyCode.Escape && __originalMethod.Name == "GetKeyDown" && VInput.EscapeConsumed != Time.frameCount && Keys.Down(KeyCode.Escape);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class PatchButtons
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "GetButton", "GetButtonDown", "GetButtonUp" }) yield return AccessTools.Method(typeof(InputManager), name);
        }

        private static bool Prefix(MethodBase __originalMethod, int action, ref bool __result)
        {
            if (!Mod.Enabled) return true;
            switch (__originalMethod.Name)
            {
                case "GetButtonDown": __result = VInput.IsButton(action); break;
                case "GetButtonUp": __result = VInput.IsButtonUp(action); break;
                default: __result = VInput.IsButtonHeld(action); break;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(InputManager), nameof(InputManager.GetAxis))]
    internal static class PatchAxis
    {
        private static bool Prefix(ref float __result) { if (!Mod.Enabled) return true; __result = 0f; return false; }
    }

    [HarmonyPatch(typeof(InputManager), nameof(InputManager.GetMouseWheel))]
    internal static class PatchWheel
    {
        private static bool Prefix(ref float __result) { if (!Mod.Enabled) return true; __result = 0f; return false; }
    }

    [HarmonyPatch(typeof(InputManager), nameof(InputManager.GetMousePos))]
    internal static class PatchMousePos
    {
        private static bool Prefix(ref Vector2 __result)
        {
            if (!Mod.Enabled) return true;
            Camera cam = Camera.main;
            if (Mod.WorldMode && cam != null) __result = cam.WorldToScreenPoint(World.Pos);
            else __result = new Vector2(-1f, -1f);
            return false;
        }
    }

    [HarmonyPatch(typeof(InputManager), nameof(InputManager.GetMousePosNormalised))]
    internal static class PatchMousePosN
    {
        private static bool Prefix(ref Vector2 __result) { if (!Mod.Enabled) return true; __result = new Vector2(0.5f, 0.5f); return false; }
    }

    [HarmonyPatch(typeof(InputManager), nameof(InputManager.SetCursorPos))]
    internal static class PatchSetCursor
    {
        private static bool Prefix() => !Mod.Enabled;
    }

    // ---- Cursor ------------------------------------------------------------------------------
    [HarmonyPatch(typeof(CursorManager), "UpdateCursorPosition")]
    internal static class PatchCursorPosition
    {
        private static bool Prefix(CursorManager __instance)
        {
            if (!Mod.Enabled) return true;
            __instance._worldLastPosition = __instance._worldPosition;
            __instance._worldPosition = World.Pos;
            __instance._gridPosition = World.Pos.ToGridCoord();
            __instance._worldPositionSmoothed = __instance._gridPosition.ToWorldPosition();
            if (__instance._visualisation != null) __instance._visualisation.transform.position = __instance._worldPositionSmoothed;
            if (Camera.main != null) __instance._screenPosition = Camera.main.WorldToScreenPoint(World.Pos);
            return false;
        }
    }

    [HarmonyPatch(typeof(CursorSelect), "GetSelection")]
    internal static class PatchSelection
    {
        private static bool Prefix(ref ICursorSelectable __result) { if (!Mod.Enabled) return true; __result = World.Selected; return false; }
    }

    [HarmonyPatch(typeof(CursorSelectionHelpers), nameof(CursorSelectionHelpers.GetCharacterAtCursor))]
    internal static class PatchCharAtCursor
    {
        private static bool Prefix(ref Character __result) { if (!Mod.Enabled) return true; __result = World.Selected as Character; return false; }
    }

    [HarmonyPatch(typeof(CursorSelectionHelpers), nameof(CursorSelectionHelpers.GetItem))]
    internal static class PatchItemAtCursor
    {
        private static bool Prefix(ref RoomItem __result) { if (!Mod.Enabled) return true; __result = World.Selected as RoomItem; return false; }
    }

    [HarmonyPatch(typeof(CursorSelectionHelpers), nameof(CursorSelectionHelpers.GetMonoBeast))]
    internal static class PatchBeastAtCursor
    {
        private static bool Prefix(ref MonoBeast __result) { if (!Mod.Enabled) return true; __result = World.Selected as MonoBeast; return false; }
    }

    [HarmonyPatch(typeof(CursorRoomBuild), "GetSelectedItem")]
    internal static class PatchBuildItem
    {
        private static bool Prefix(ref RoomItem __result)
        {
            if (!Mod.Enabled) return true;
            __result = Build.ItemWanted;
            return false;
        }
    }

    /// <summary>NVDA users press Ctrl to silence speech; the game flips add/subtract while it is held.</summary>
    [HarmonyPatch(typeof(CursorRoomBuild), nameof(CursorRoomBuild.CursorUpdate))]
    internal static class PatchBuildCtrl
    {
        private static bool GetKey(KeyCode key) => !Mod.Enabled && Input.GetKey(key);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            MethodInfo from = AccessTools.Method(typeof(Input), nameof(Input.GetKey), new[] { typeof(KeyCode) });
            MethodInfo to = AccessTools.Method(typeof(PatchBuildCtrl), nameof(GetKey));
            foreach (CodeInstruction c in code)
            {
                if (c.Calls(from)) c.operand = to;
                yield return c;
            }
        }
    }

    [HarmonyPatch(typeof(CursorRoomItem), nameof(CursorRoomItem.CursorUpdate))]
    internal static class PatchItemUpdate
    {
        // The original accumulates mouse deltas; follow the tile cursor exactly instead.
        private static void Prefix(CursorRoomItem __instance)
        {
            if (Mod.Enabled) __instance._cursorWorldPosition = World.Pos - __instance._cursorManager.WorldPositionDelta;
        }
    }

    [HarmonyPatch(typeof(CursorRoomItem), "PlaceItem")]
    internal static class PatchPlaceItem
    {
        private static void Prefix(CursorRoomItem __instance, out string __state) { __state = __instance._roomItem?.LocalisedName; }
        private static void Postfix(string __state) { if (Mod.Enabled) Build.OnItemPlaced(__state); }
    }

    [HarmonyPatch(typeof(TopDownCameraLogic), "UpdateTransform")]
    internal static class PatchCamera
    {
        private static void Prefix(TopDownCameraLogic __instance)
        {
            if (Mod.WorldMode && __instance == Mod.Level.CameraLogic)
            {
                __instance._trackedObject = null;
                __instance._targetFocalPoint = new Vector3(World.Pos.x, __instance._targetFocalPoint.y, World.Pos.z);
            }
        }
    }

    // ---- Career map --------------------------------------------------------------------------
    [HarmonyPatch(typeof(MetagameMapUI), "FindClosestPin")]
    internal static class PatchPins
    {
        private static bool Prefix(ref MapPin __result) { if (!Mod.Enabled) return true; __result = null; return false; }
    }

    // ---- Announcements -----------------------------------------------------------------------
    [HarmonyPatch(typeof(Notifications), nameof(Notifications.Send))]
    internal static class PatchNotification
    {
        private static void Postfix(NotificationMessage message)
        {
            if (!Mod.Enabled || message.Definition._showImmediately) return;
            string tip = null, title = null;
            try { title = message.GetTitleText(); tip = message.GetTooltipText(); } catch { }
            Speech.Announce(L.T("Notification: ", "Benachrichtigung: ") + (tip == title ? title : Announcer.Join(title, tip)));
        }
    }

    [HarmonyPatch(typeof(AdvisorMenu), nameof(AdvisorMenu.ShowAdvisorMessage))]
    internal static class PatchAdvisor
    {
        private static void Prefix(AdvisorMenu __instance, out bool __state) { __state = __instance.IsShowingMessage; }
        private static void Postfix(AdvisorMenu __instance, bool __state)
        {
            if (Mod.Enabled && !__state && __instance.IsShowingMessage) Speech.Announce(L.T("Advisor: ", "Berater: ") + __instance._advisorMessageText.text);
        }
    }

    [HarmonyPatch(typeof(Objective), nameof(Objective.Start))]
    internal static class PatchObjectiveStart
    {
        private static void Postfix(Objective __instance)
        {
            if (Mod.Enabled && __instance.IsVisible) Announcer.ObjectiveStarted(__instance);
        }
    }

    [HarmonyPatch(typeof(Objective), nameof(Objective.Finish))]
    internal static class PatchObjectiveFinish
    {
        private static void Postfix(Objective __instance)
        {
            if (!Mod.Enabled || !__instance.IsVisible) return;
            string result = __instance.CompletionResult.ToString().Contains("Fail") ? L.T("Objective failed: ", "Ziel fehlgeschlagen: ") : L.T("Objective finished: ", "Ziel abgeschlossen: ");
            Speech.Announce(result + Announcer.Safe(__instance.GetTitleText));
        }
    }

    [HarmonyPatch(typeof(Objective), nameof(Objective.ReportSubGoalCompleted))]
    internal static class PatchSubGoal
    {
        private static void Postfix(Objective __instance, ObjectiveSubGoal subGoal)
        {
            if (Mod.Enabled && subGoal.Definition != null && subGoal.Definition.DisplayOnHUD) Speech.Announce(L.T("Goal done: ", "Teilziel erledigt: ") + Announcer.GoalText(__instance, subGoal));
        }
    }

    [HarmonyPatch(typeof(SlideInNotificationMenu), "OnMonthCompleted")]
    internal static class PatchMonth
    {
        private static void Postfix(LevelStatsDatabase.MonthStats monthStats)
        {
            if (!Mod.Enabled) return;
            int net = monthStats.Revenue - monthStats.RegularExpenses;
            Speech.Announce(L.T("Month end: income ", "Monatsende: Einnahmen ") + StringUtils.FormatCurrency(monthStats.Revenue) + L.T(", expenses ", ", Ausgaben ") + StringUtils.FormatCurrency(monthStats.RegularExpenses) + L.T(", net ", ", netto ") + StringUtils.FormatCurrency(net));
        }
    }

    [HarmonyPatch(typeof(WorldState), nameof(WorldState.BuildRoom))]
    internal static class PatchRoomBuilt
    {
        private static void Postfix(Room newRoom, int cost)
        {
            if (Mod.Enabled && !newRoom.Definition.IsHospitalOrBay && !newRoom.Definition.IsHospitalUnbuilt) Speech.Announce(newRoom.GetRoomName() + L.T(" built for ", " gebaut für ") + StringUtils.FormatCurrency(cost));
        }
    }
}
