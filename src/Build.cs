using System;
using System.Collections.Generic;
using System.Linq;
using TH20;
using UnityEngine;
using CursorMode = TH20.CursorMode;

namespace TphAccess
{
    /// <summary>Everything that happens while a build or placement tool is active.</summary>
    public static class Build
    {
        public static RoomItem ItemWanted;     // item the game should pick up in room build mode this frame
        private static float _speakAt = -1f;
        private static bool _placed;
        private static string _lastSpoken;
        private static GridCoord _freeStart, _freeEnd;
        private static bool _haveFree;

        private static Level Level => Mod.Level;
        private static BlueprintFloorPlan Plan => Level?.BuildingLogic?.CurrentBlueprintFloorPlan;

        public static void Reset() { _speakAt = -1f; ItemWanted = null; _haveFree = false; }

        public static bool InBlueprint(GridCoord c)
        {
            BlueprintFloorPlan p = Plan;
            if (p == null || p.TileCount == 0) return false;
            GridCoord l = c - p.Anchor;
            return p.ValidCoord(l) && p[l];
        }

        // ---- Mode announcements ----------------------------------------------------------------------
        public static void ModeStarted(CursorMode mode, CursorMode old)
        {
            _speakAt = -1f;
            switch (mode)
            {
                case CursorRoomBuild b:
                {
                    RoomDefinition d = b._blueprintFloorPlan.Definition;
                    if (b._blueprintFloorPlan.TileCount == 0)
                        Speech.Say(L.T("Build ", "Bauen: ") + d.GetLocalisedName() + L.T(", at least ", ", mindestens ") + d._minSizeX + L.T(" by ", " mal ") + d._minSizeY + L.T(". Enter sets the first corner. F finds a free place.", ". Eingabe setzt die erste Ecke. F sucht einen freien Platz."), false);
                    else World.After(0.25f, () => { if (World.Mode is CursorRoomBuild) Speech.Say(L.T("Room plan. ", "Raumplan. ") + Status(), false); });
                    break;
                }
                case CursorRoomItem i:
                {
                    RoomItem item = i._roomItem;
                    if (i._editMode == CursorRoomItem.EditMode.Existing) World.Pos = new Vector3(item.WorldPosition.x, 0f, item.WorldPosition.z);
                    else if (Plan != null && Plan.TileCount > 0 && !InBlueprint(World.Tile)) World.Pos = Centre(Plan);
                    Speech.Say(L.T("Placing ", "Platziere ") + Announcer.Join(item.LocalisedName, i._editMode == CursorRoomItem.EditMode.New && item.Cost > 0 ? StringUtils.FormatCurrency(item.Cost) : "", i._definition.PlaceOnWall ? L.T("goes on a wall", "kommt an eine Wand") : ""), false);
                    _speakAt = Time.unscaledTime + 0.6f;
                    _lastSpoken = null;
                    break;
                }
                case CursorRoomMove _: Speech.Say(L.T("Moving room. Arrows move, R rotates, Enter places.", "Raum verschieben. Pfeile bewegen, R dreht, Eingabe platziert."), false); break;
                case CursorStaffHeld s: Speech.Say(L.T("Holding ", "In der Hand: ") + s._staff.NameWithTitle + L.T(". Go to a room and press Enter.", ". Zu einem Raum gehen und Eingabe drücken."), false); break;
                case CursorMovePatientToQueue _: Speech.Say(L.T("Moving patient. Go to a room of the same type and press Enter.", "Patient verschieben. Zu einem gleichartigen Raum gehen und Eingabe drücken."), false); break;
                default: Speech.Say(Ui.Pretty(mode.GetType().Name.Replace("Cursor", "")), false); break;
            }
        }

        private static Vector3 Centre(FloorPlan p) => (p.Anchor + new GridCoord(p.Width() / 2, p.Height() / 2)).ToWorldPosition();

        public static void Tick()
        {
            if (_speakAt >= 0f && Time.unscaledTime >= _speakAt)
            {
                _speakAt = -1f;
                if (World.Mode is CursorRoomItem i) SpeakItem(i, false);
                else if (World.Mode is CursorRoomMove) Speech.Say(Plan != null && Plan.ValidFloorTiles ? L.T("fits", "passt") : L.T("does not fit", "passt nicht"), false);
            }
        }

        // ---- Items ------------------------------------------------------------------------------------
        private static bool Fits(CursorRoomItem m)
        {
            if (m._roomItem == null || !m._roomItem.IsValid) return false;
            return m.EditingBlueprintRoom() || m._invalidItems == null || m._invalidItems.Count == 0;
        }

        private static string Reason(CursorRoomItem m)
        {
            string r = m._roomItem.InvalidReasonDisplay;
            if (string.IsNullOrEmpty(r)) r = m._roomItem.InvalidReasonDebug;
            if (r != null && r.StartsWith("Invalid start location")) r = L.T("people could not reach it here", "hier nicht erreichbar");
            if (m._invalidItems != null && m._invalidItems.Count > 0) r = Announcer.Join(r, L.T("blocks ", "blockiert ") + string.Join(", ", m._invalidItems.Take(3).Select(i => i.LocalisedName).ToArray()));
            return r;
        }

        private static void SpeakItem(CursorRoomItem m, bool interrupt)
        {
            RoomItem i = m._roomItem;
            if (i == null) return;
            string wall = m._definition.PlaceOnWall ? L.T("facing ", "Richtung ") + World.DirName(Mathf.RoundToInt(i.Rotation / 90f)) + ", " + World.Coord(i.WorldPosition.ToGridCoord()) : "";
            string text = Announcer.Join(Fits(m) ? L.T("fits", "passt") : L.T("does not fit: ", "passt nicht: ") + Reason(m), wall);
            _lastSpoken = text;
            Speech.Say(text, interrupt);
        }

        public static void ItemMoved(bool fine)
        {
            string at = fine ? ((World.Pos.x / 2f) - Level.WorldState.Bounds.Min.X + 1).ToString("0.##") + " " + ((World.Pos.z / 2f) - Level.WorldState.Bounds.Min.Y + 1).ToString("0.##") : World.Describe(false);
            Speech.Say(at);
            _speakAt = Time.unscaledTime + 0.4f;
        }

        public static void OnItemPlaced(string name)
        {
            _placed = true;
            Speech.Say((name ?? "") + L.T(" placed", " platziert"));
            _speakAt = Time.unscaledTime + 0.7f;
        }

        private static void PlaceItem(CursorRoomItem m)
        {
            _placed = false;
            VInput.Button(10);
            World.Do(() => true);
            World.Do(() =>
            {
                if (!_placed && World.Mode == m) Speech.Say(L.T("Cannot place: ", "Platzieren nicht möglich: ") + Reason(m));
                return true;
            });
        }

        private static void Rotate(int dir)
        {
            if (World.Mode is CursorRoomItem m && m._definition.PlaceOnWall) { Speech.Say(L.T("Wall items turn with the wall", "Wandobjekte richten sich nach der Wand")); return; }
            VInput.Button(dir > 0 ? 16 : 17);
            World.Do(() => true);
            World.Do(() =>
            {
                if (World.Mode is CursorRoomItem i) Speech.Say(L.T("facing ", "Richtung ") + World.DirName(Mathf.RoundToInt(i._roomItem.Rotation / 90f)));
                else if (Plan != null) Speech.Say(L.T("rotated, ", "gedreht, ") + Plan.Width() + L.T(" by ", " mal ") + Plan.Height());
                _speakAt = Time.unscaledTime + 0.4f;
                return true;
            });
        }

        /// <summary>Tries tiles around the cursor, one per frame, until the game accepts the item.</summary>
        private static void FindItemSpot(CursorRoomItem m)
        {
            FloorPlan plan = Plan != null && Plan.TileCount > 0 ? Plan : World.RoomAt(World.Tile)?.FloorPlan ?? World.NearestHospital();
            if (plan == null) { Speech.Say(L.T("Go to a room first", "Gehen Sie zuerst zu einem Raum")); return; }
            Speech.Say(L.T("Searching", "Suche"));
            GridCoord from = World.Tile;
            Vector3 origin = World.Pos;
            var tiles = new List<GridCoord>();
            for (int x = 0; x < plan.Width(); x++)
                for (int y = 0; y < plan.Height(); y++)
                    if (plan[x, y]) tiles.Add(plan.Anchor + new GridCoord(x, y));
            tiles = tiles.OrderBy(t => (t.X - from.X) * (t.X - from.X) + (t.Y - from.Y) * (t.Y - from.Y)).ToList();
            bool wall = m._definition.PlaceOnWall;
            var candidates = new List<KeyValuePair<Vector3, int>>();
            bool started = false;
            if (wall)
            {
                Vector3[] sides = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
                foreach (GridCoord t in tiles)
                    foreach (Vector3 s in sides)
                    {
                        GridCoord n = (t.ToWorldPosition() + s * 2f).ToGridCoord() - plan.Anchor;
                        if (!plan.ValidCoord(n) || !plan[n]) candidates.Add(new KeyValuePair<Vector3, int>(t.ToWorldPosition() + s * 0.8f, 0));
                    }
            }
            else
                foreach (GridCoord t in tiles.Take(150))
                    for (int r = 0; r < 4; r++) candidates.Add(new KeyValuePair<Vector3, int>(t.ToWorldPosition(), r));
            int index = -1, wait = 0;
            World.Do(() =>
            {
                if (World.Mode != m || m._roomItem == null) return true;
                if (Keys.Down(KeyCode.Escape)) { VInput.EscapeConsumed = Time.frameCount; World.Pos = origin; Speech.Say(L.T("Search stopped", "Suche beendet")); return true; }
                if (started && wait-- > 0) { Settle(m); return false; }
                if (started && Fits(m))
                {
                    Speech.Say(L.T("Found, ", "Gefunden, ") + World.Relative2(from, World.Tile) + (wall ? "" : L.T(", facing ", ", Richtung ") + World.DirName(Mathf.RoundToInt(m._roomItem.Rotation / 90f))) + L.T(". Enter places.", ". Eingabe platziert."));
                    return true;
                }
                if (++index >= candidates.Count) { World.Pos = origin; Speech.Say(L.T("No place found in this room", "Kein Platz in diesem Raum gefunden")); return true; }
                started = true;
                World.Pos = candidates[index].Key;
                if (!wall) m._rotateControl.Rotation = candidates[index].Value * 90f;
                // The game checks access paths only once the item model has reached its target.
                wait = 2;
                return false;
            });
        }

        private static void Settle(CursorRoomItem m)
        {
            if (m._roomItem?.Visual != null) m._roomItem.Visual.UpdateFrom(m._roomItem, true, true, false, m._definition.GetEditLiftOffset(m._roomItem));
        }

        // ---- Rooms --------------------------------------------------------------------------------------
        public static string Status()
        {
            BlueprintFloorPlan p = Plan;
            if (p == null) return L.T("No room plan", "Kein Raumplan");
            if (p.TileCount == 0) return p.Definition.GetLocalisedName() + L.T(", no tiles yet, at least ", ", noch keine Felder, mindestens ") + p.Definition._minSizeX + L.T(" by ", " mal ") + p.Definition._minSizeY;
            bool isNew = Level.BuildingLogic.CurrentState == BuildingLogic.State.NewRoom;
            var parts = new List<string> { p.Definition.GetLocalisedName(), p.Width() + L.T(" by ", " mal ") + p.Height() };
            if (!p.ValidFloorTiles) parts.Add(L.T("some tiles are blocked", "einige Felder sind blockiert"));
            if (!p.ValidRoomSize) parts.Add(L.T("too small, at least ", "zu klein, mindestens ") + p.Definition._minSizeX + L.T(" by ", " mal ") + p.Definition._minSizeY);
            if (!p.ValidRequiredItems)
            {
                string names = string.Join(", ", p.RequiredItems.Select(r => { List<RoomItemDefinition> v = r.GetValidItems(Level.WorldState); return v.Count > 0 ? v[0].GetLocalisedName() : r.GroupName; }).ToArray());
                parts.Add(L.T("still needs ", "es fehlt noch ") + names);
            }
            if (!p.ValidRoomItems) parts.Add(L.T("badly placed: ", "falsch platziert: ") + string.Join(", ", p.InvalidItems.Select(i => i.LocalisedName + " " + World.Relative(i.WorldPosition.ToGridCoord())).ToArray()));
            if (!p.CanAfford) parts.Add(L.T("not enough money", "nicht genug Geld"));
            parts.Add(L.T("cost ", "Kosten ") + StringUtils.FormatCurrency(GameAlgorithms.CalculatePurchaseCostOfRoom(p, isNew)));
            if (p.CanBeBuilt) parts.Add(L.T("ready, Control Enter finishes", "fertig, Strg Eingabe schließt ab"));
            return Announcer.Join(parts.ToArray());
        }

        /// <summary>The game's verdict on the current rectangle, up to date one frame after the cursor moved.</summary>
        private static bool DragFits(CursorRoomBuild b)
        {
            return b._dragIsValid && (b._dragOperation == CursorRoomBuild.RoomAreaDragOperation.Subtract || b._dragFloorPlan.ValidFloorTiles);
        }

        /// <summary>Returns true if it has spoken itself.</summary>
        public static bool TileMoved()
        {
            if (World.Mode is CursorRoomBuild b && b._dragging)
            {
                GridCoord s = b._dragStartCoord, e = World.Tile;
                string size = (Mathf.Abs(e.X - s.X) + 1) + L.T(" by ", " mal ") + (Mathf.Abs(e.Y - s.Y) + 1);
                World.Do(() => true);
                World.Do(() => { if (b._dragging && World.Tile == e) Speech.Say(size + (DragFits(b) ? "" : L.T(", blocked", ", blockiert"))); return true; });
                return true;
            }
            if (World.Mode is CursorRoomBuild)
            {
                string text = World.Describe(false);
                Speech.Say(text + (Buildable(World.Tile) || InBlueprint(World.Tile) ? "" : L.T(", not buildable", ", nicht bebaubar")));
                return true;
            }
            if (World.Mode is CursorRoomMove) _speakAt = Time.unscaledTime + 0.45f;
            else if (World.Mode is CursorRoomItem) _speakAt = Time.unscaledTime + 0.45f;
            return false;
        }

        private static bool Buildable(GridCoord c)
        {
            Room r = Level.WorldState.GetRoomAtWorldCoord(c, true, false);
            if (r == null || !r.Definition.IsHospital) return false;
            HospitalMap map = Level.WorldState.GetHospitalMapAtWorldPosition(c);
            if (map == null) return false;
            GridCoord l = c - r.FloorPlan.Anchor;
            return r.FloorPlan.ValidCoord(l) && (r.FloorPlan.GetItemsAtCoord(l)?.Count ?? 0) == 0;
        }

        private static bool FreeRect(GridCoord a, int w, int h, int margin)
        {
            for (int x = -margin; x < w + margin; x++)
                for (int y = -margin; y < h + margin; y++)
                {
                    GridCoord c = a + new GridCoord(x, y);
                    bool inside = x >= 0 && y >= 0 && x < w && y < h;
                    if (inside) { if (!Buildable(c)) return false; }
                    else
                    {
                        Room r = Level.WorldState.GetRoomAtWorldCoord(c, true, false);
                        if (r != null && (!r.Definition.IsHospital || r.FloorPlan.Doors.Any(d => d.WorldPosition.ToGridCoord() == c))) return false;
                    }
                }
            return true;
        }

        private static bool FindFree(CursorRoomBuild b)
        {
            RoomDefinition d = b._blueprintFloorPlan.Definition;
            GridBounds bounds = Level.WorldState.Bounds;
            GridCoord from = World.Tile;
            var sizes = new List<GridCoord> { new GridCoord(d._minSizeX, d._minSizeY) };
            if (d._minSizeX != d._minSizeY) sizes.Add(new GridCoord(d._minSizeY, d._minSizeX));
            var starts = new List<GridCoord>();
            for (int x = bounds.Min.X; x <= bounds.Max.X; x++)
                for (int y = bounds.Min.Y; y <= bounds.Max.Y; y++) starts.Add(new GridCoord(x, y));
            starts = starts.Where(Buildable).OrderBy(c => (c.X - from.X) * (c.X - from.X) + (c.Y - from.Y) * (c.Y - from.Y)).ToList();
            for (int margin = 1; margin >= 0; margin--)
                foreach (GridCoord c in starts)
                    foreach (GridCoord s in sizes)
                        if (FreeRect(c, s.X, s.Y, margin)) { _freeStart = c; _freeEnd = c + new GridCoord(s.X - 1, s.Y - 1); return true; }
            return false;
        }

        private static void CancelDrag(CursorRoomBuild b)
        {
            b._blueprintFloorPlan.EndDrag();
            b._dragging = false;
            b._dragFloorPlanVisualisation.SetVisible(false);
        }

        private static void FindRoomSpot(CursorRoomBuild b, bool build)
        {
            if (b._dragging) CancelDrag(b);
            GridCoord from = World.Tile;
            if (!(build && _haveFree && from == _freeStart))
            {
                _haveFree = FindFree(b);
                if (!_haveFree) { Speech.Say(L.T("No free place of that size", "Kein freier Platz in dieser Größe")); return; }
                World.Pos = _freeStart.ToWorldPosition();
            }
            string size = (_freeEnd.X - _freeStart.X + 1) + L.T(" by ", " mal ") + (_freeEnd.Y - _freeStart.Y + 1);
            if (!build)
            {
                Speech.Say(L.T("Free place ", "Freier Platz ") + size + ", " + World.Relative2(from, _freeStart) + L.T(". You are at its south west corner. Shift F builds here.", ". Sie sind an der Südwestecke. Umschalt F baut hier."));
                return;
            }
            Speech.Say(L.T("Building ", "Baue ") + size);
            StartDrag();
            World.Do(() => { World.Pos = _freeEnd.ToWorldPosition(); return true; });
            World.Do(() => true);
            World.Do(() => { VInput.ButtonUp(10); return true; });
            SpeakStatusSoon();
        }

        private static void StartDrag() { ItemWanted = null; VInput.Button(10); World.Do(() => true); }

        private static void SpeakStatusSoon() { World.After(0.3f, () => { if (World.Mode is CursorRoomBuild) Speech.Say(Status(), false); }); }

        private static void Accept()
        {
            if (Plan == null) { Speech.Say(L.T("No room is being built", "Es wird kein Raum gebaut")); return; }
            if (World.Mode is CursorRoomItem)
            {
                VInput.Quick(1);
                World.Do(() => true);
                World.Do(() => true);
                World.Do(() => { FinishRoom(); return true; });
                return;
            }
            FinishRoom();
        }

        private static void FinishRoom()
        {
            BlueprintFloorPlan p = Plan;
            if (p == null) return;
            if (!p.CanBeBuilt) { Speech.Say(L.T("Cannot finish yet. ", "Noch nicht fertig. ") + Status()); return; }
            Level.BuildingLogic.TryAcceptRoomChanges();
        }

        // ---- Keys ----------------------------------------------------------------------------------------
        public static bool HandleKeys()
        {
            ItemWanted = null;
            if (!World.ToolActive) return false;
            bool enter = Keys.Enter;
            if (enter && Keys.Ctrl) { Accept(); return true; }
            switch (World.Mode)
            {
                case CursorRoomItem m:
                    if (enter) PlaceItem(m);
                    else if (Keys.Down(KeyCode.R)) Rotate(Keys.Shift ? -1 : 1);
                    else if (Keys.Down(KeyCode.F)) FindItemSpot(m);
                    else if (Keys.Down(KeyCode.K)) SpeakItem(m, true);
                    else if (Keys.Down(KeyCode.I)) Ui.FocusMenu<RibbonMenu>();
                    return true;
                case CursorRoomMove _:
                    if (enter)
                    {
                        if (Plan != null && !Plan.ValidFloorTiles) Speech.Say(L.T("does not fit", "passt nicht"));
                        else VInput.Button(10);
                    }
                    else if (Keys.Down(KeyCode.R)) Rotate(Keys.Shift ? -1 : 1);
                    else if (Keys.Down(KeyCode.K)) Speech.Say(Status());
                    return true;
                case CursorStaffHeld s:
                    if (enter)
                    {
                        Room r = Level.WorldState.GetRoomAtWorldCoord(World.Tile, true, false);
                        if (r != null && !RoomAlgorithms.CanReachAnyDoor(World.Pos, r.FloorPlan, Level))
                        {
                            // Furniture is in the way: use the nearest reachable tile of the same room.
                            GridCoord here = World.Tile;
                            FloorPlan fp = r.FloorPlan;
                            Vector3? best = Enumerable.Range(0, fp.Width()).SelectMany(x => Enumerable.Range(0, fp.Height()).Select(y => new GridCoord(x, y)))
                                .Where(c => fp[c]).Select(c => c + fp.Anchor)
                                .OrderBy(c => (c.X - here.X) * (c.X - here.X) + (c.Y - here.Y) * (c.Y - here.Y)).Take(60)
                                .Select(c => (Vector3?)c.ToWorldPosition()).FirstOrDefault(p => RoomAlgorithms.CanReachAnyDoor(p.Value, fp, Level));
                            if (best.HasValue) World.Pos = best.Value;
                        }
                        if (r == null || !RoomAlgorithms.CanReachAnyDoor(World.Pos, r.FloorPlan, Level)) { Speech.Say(L.T("Cannot put them down here", "Kann hier nicht abgesetzt werden")); return true; }
                        string text = s._staff.NameWithTitle + L.T(" put down in ", " abgesetzt in ") + World.RoomName(r);
                        VInput.Press(0);
                        World.Do(() => true);
                        World.Do(() => { Speech.Say(World.Mode == s ? L.T("Cannot put them down here", "Kann hier nicht abgesetzt werden") : text); return true; });
                    }
                    return true;
                case CursorMovePatientToQueue q:
                    if (enter)
                    {
                        VInput.Press(0);
                        World.Do(() => true);
                        World.Do(() => { Speech.Say(World.Mode == q ? L.T("Not a suitable room", "Kein passender Raum") : L.T("Patient moved", "Patient verschoben")); return true; });
                    }
                    return true;
                case CursorRoomBuild b:
                    RoomBuildKeys(b, enter);
                    return true;
                default:
                    if (enter) { VInput.Press(0); VInput.Button(10); World.Do(() => { VInput.Release(0); VInput.Quick(0); VInput.ButtonUp(10); return true; }); }
                    return true;
            }
        }

        private static void RoomBuildKeys(CursorRoomBuild b, bool enter)
        {
            bool subtract = b._dragOperation == CursorRoomBuild.RoomAreaDragOperation.Subtract;
            RoomItem here = b._blueprintFloorPlan.TileCount == 0 ? null : b._blueprintFloorPlan.Items.FirstOrDefault(i => i.IsSelectable() && i.WorldPosition.ToGridCoord() == World.Tile);
            if (enter)
            {
                if (b._dragging)
                {
                    if (!DragFits(b)) { Speech.Say(L.T("Blocked. Choose another corner, or Escape to start again.", "Blockiert. Andere Ecke wählen oder mit Escape neu beginnen.")); return; }
                    VInput.ButtonUp(10);
                    SpeakStatusSoon();
                }
                else if (here != null && !subtract && !b._blueprintFloorPlan.AutoFlowActive) { ItemWanted = here; VInput.Button(10); }
                else
                {
                    StartDrag();
                    World.Do(() =>
                    {
                        Speech.Say(World.Mode is CursorRoomBuild n && n._dragging ? L.T("First corner set. Move to the opposite corner.", "Erste Ecke gesetzt. Zur gegenüberliegenden Ecke gehen.") : L.T("Cannot build here", "Hier kann nicht gebaut werden"));
                        return true;
                    });
                }
            }
            else if (Keys.Down(KeyCode.Delete))
            {
                if (here != null && !subtract) { Speech.Say(here.LocalisedName + L.T(" removed", " entfernt")); ItemWanted = here; Level.BuildEvents.OnCursorDeleteObject?.Invoke(here); }
                else Speech.Say(L.T("No item here", "Hier ist kein Gegenstand"));
            }
            else if (Keys.Down(KeyCode.X))
            {
                Level.BuildingLogic.ChangeRoomBuildMode(subtract ? CursorRoomBuild.RoomAreaDragOperation.Add : CursorRoomBuild.RoomAreaDragOperation.Subtract);
                Speech.Say(subtract ? L.T("Adding tiles", "Felder hinzufügen") : L.T("Removing tiles", "Felder entfernen"));
            }
            else if (Keys.Down(KeyCode.M))
            {
                if (b._blueprintFloorPlan.TileCount == 0) Speech.Say(Status()); else Level.BuildEvents.OnMoveRoom?.Invoke();
            }
            else if (Keys.Down(KeyCode.F)) FindRoomSpot(b, Keys.Shift);
            else if (Keys.Down(KeyCode.K)) Speech.Say(Status());
            else if (Keys.Down(KeyCode.I)) { if (!Ui.FocusMenu<RibbonMenu>()) Speech.Say(L.T("Not available", "Nicht verfügbar")); }
        }

        public static void Escape()
        {
            switch (World.Mode)
            {
                case CursorRoomBuild b when b._dragging:
                    VInput.EscapeConsumed = Time.frameCount;
                    CancelDrag(b);
                    b._blueprintFloorPlan.Validate();
                    Speech.Say(L.T("Corner cleared", "Ecke verworfen"));
                    break;
                case CursorRoomItem _: case CursorRoomMove _: case CursorStaffHeld _: case CursorMovePatientToQueue _: case CursorVaccinate _:
                    VInput.EscapeConsumed = Time.frameCount;
                    VInput.Quick(1);
                    break;
                // Room build and select mode: the game handles Escape itself.
            }
        }
    }
}
