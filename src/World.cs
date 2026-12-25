using System;
using System.Collections.Generic;
using System.Linq;
using TH20;
using TH20.UI;
using UnityEngine;
using CursorMode = TH20.CursorMode;

namespace TphAccess
{
    /// <summary>Tile cursor for the hospital: moving, describing, selecting and jumping to things.</summary>
    public static class World
    {
        public static Vector3 Pos;
        private static ICursorSelectable _locked;
        private static ICursorSelectable _browsed;   // chosen with Page Up/Down, the cursor has not gone there yet
        private static Room _lastRoom;
        private static CursorMode _lastMode;
        private static readonly List<KeyValuePair<float, Action>> Later = new List<KeyValuePair<float, Action>>();
        private static readonly Queue<Func<bool>> Steps = new Queue<Func<bool>>();
        private static int _category;
        private static int _scan = -1;

        private static Level Level => Mod.Level;
        public static CursorManager Cursor => Level?.CursorManager;
        public static CursorMode Mode => Cursor?._mode;
        public static string ModeName => Mode == null ? "none" : Mode.GetType().Name;
        public static bool ToolActive => Mode != null && !(Mode is CursorSelect);
        public static GridCoord Tile => Pos.ToGridCoord();

        public static void Do(Func<bool> step) { Steps.Enqueue(step); }
        public static void After(float seconds, Action action) { Later.Add(new KeyValuePair<float, Action>(Time.unscaledTime + seconds, action)); }
        public static bool Busy => Steps.Count > 0;

        // ---- Life cycle ----------------------------------------------------------------------------
        public static void OnLevelStart()
        {
            _locked = null; _browsed = null; _lastRoom = null; _lastMode = null; _scan = -1;
            Steps.Clear(); Later.Clear();
            Pos = Entrance();
        }

        private static Vector3 Entrance()
        {
            foreach (Room r in Level.WorldState.AllRooms)
                if (r.Definition._type == RoomDefinition.Type.Reception) return RoomCentre(r);
            foreach (HospitalMap m in Level.WorldState.HospitalMaps)
                if (m.FloorPlan != null && m.FloorPlan.Doors.Count > 0) return Snap(m.MainEntranceWorldPosition);
            GridBounds b = Level.WorldState.Bounds;
            return b.Center.ToWorldPosition();
        }

        /// <summary>Used when the cursor stands outside every building.</summary>
        public static FloorPlan NearestHospital()
        {
            Room best = Level.WorldState.AllRooms.Where(r => r.Definition.IsHospital && r.FloorPlan != null)
                .OrderBy(r => (RoomCentre(r) - Pos).sqrMagnitude).FirstOrDefault();
            return best?.FloorPlan;
        }

        public static Vector3 Snap(Vector3 v) => v.ToGridCoord().ToWorldPosition();

        public static void OnEnter() { Speech.Say(Announcer.Join(L.T("Hospital", "Krankenhaus"), Describe(true))); }

        public static void Tick()
        {
            for (int i = Later.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < Later[i].Key) continue;
                Action a = Later[i].Value;
                Later.RemoveAt(i);
                if (Level != null) a();
            }
            if (!Mod.LevelReady) { Steps.Clear(); return; }
            if (Gone(_browsed)) _browsed = null;
            if (_locked is MonoBeast beast) { if (beast.HasBeenDestroyed()) _locked = null; else Pos = Snap(beast.Position); }
            else if (_locked is Character ch)
            {
                if (ch.HasBeenDestroyed() || ch.GameObject == null) _locked = null;
                else if (!ToolActive || Mode is CursorVaccinate) Pos = Snap(ch.Position);
            }
            else if (_locked is Entity e && e.HasBeenDestroyed()) _locked = null;

            if (Mode != _lastMode) ModeChanged(_lastMode);
            if (Steps.Count > 0)
            {
                // A menu opening while a sequence runs (e.g. a confirmation) stops it.
                if (Ui.Active) Steps.Clear();
                else { if (Steps.Peek()()) { if (Steps.Count > 0) Steps.Dequeue(); } return; }
            }
            if (!Mod.WorldMode) return;
            Build.Tick();
            HandleKeys();
        }

        private static void ModeChanged(CursorMode old)
        {
            CursorMode mode = Mode;
            _lastMode = mode;
            bool wasTool = old != null && !(old is CursorSelect);
            if (mode is CursorSelect || mode == null)
            {
                Build.Reset();
                if (!wasTool) return;
                RibbonMenu ribbon = Level.HUD.FindMenu<RibbonMenu>(false);
                if (ribbon != null && !ribbon.IsClosed() && !ribbon.IsClosing() && old is CursorRoomItem) { Ui.FocusMenu<RibbonMenu>(); return; }
                if (!(old is CursorStaffHeld) && !(old is CursorRoomBuild) && !Ui.Active) After(0.2f, () => { if (!ToolActive && !Ui.Active) Speech.Say(L.T("Tool put away", "Werkzeug weggelegt"), false); });
                return;
            }
            _browsed = null;
            if (!(mode is CursorVaccinate)) _locked = null;
            Ui.EnterWorld(false);
            Build.ModeStarted(mode, old);
        }

        // ---- Keys ------------------------------------------------------------------------------------
        private static readonly KeyCode[] Arrows = { KeyCode.UpArrow, KeyCode.RightArrow, KeyCode.DownArrow, KeyCode.LeftArrow };
        private static readonly GridCoord[] Dirs = { new GridCoord(0, 1), new GridCoord(1, 0), new GridCoord(0, -1), new GridCoord(-1, 0) };

        public static string DirName(int i)
        {
            switch (((i % 4) + 4) % 4)
            {
                case 0: return L.T("north", "Norden");
                case 1: return L.T("east", "Osten");
                case 2: return L.T("south", "Süden");
                default: return L.T("west", "Westen");
            }
        }

        private static void HandleKeys()
        {
            for (int i = 0; i < 4; i++)
                if (Keys.Repeat(Arrows[i])) { MoveDir(i); return; }

            if (Keys.Down(KeyCode.Escape)) { Build.Escape(); return; }
            if (Keys.Repeat(KeyCode.PageDown)) { if (Keys.Ctrl) Category(1); else Scan(1); return; }
            if (Keys.Repeat(KeyCode.PageUp)) { if (Keys.Ctrl) Category(-1); else Scan(-1); return; }
            if (Keys.Down(KeyCode.Home)) { GoHome(); return; }
            if (Keys.Down(KeyCode.Space)) { TogglePause(); return; }
            if (Keys.Down(KeyCode.Comma)) { Speed(-1); return; }
            if (Keys.Down(KeyCode.Period)) { Speed(1); return; }
            if (Keys.Down(KeyCode.C) && !Keys.Ctrl) { Speech.Say(Coordinates()); return; }
            if (Build.HandleKeys()) return;
            if (Keys.Ctrl || Keys.Alt) return;

            if (Keys.Down(KeyCode.B)) Hub(b => b._roomsButton);
            else if (Keys.Down(KeyCode.I)) Hub(b => b._itemsButton);
            else if (Keys.Down(KeyCode.H)) Hub(b => b._hireButton);
            else if (Keys.Down(KeyCode.S)) Hub(b => b._staffButton);
            else if (Keys.Down(KeyCode.P)) Hub(b => b._patientsButton);
            else if (Keys.Down(KeyCode.L)) Hub(b => b._illnessesButton);
            else if (Keys.Down(KeyCode.O)) Hub(b => b._businessOverviewMenu);
            else if (Keys.Down(KeyCode.N)) { if (!(HasNotes() ? Ui.FocusMenu<MessagesMenu>() : Ui.FocusMenu<GeneralNotificationMenu>())) Speech.Say(L.T("No notifications", "Keine Benachrichtigungen")); }
            else if (Keys.Down(KeyCode.V)) MoveCamera();
            else if (Keys.Down(KeyCode.K)) Speech.Say(Details(Selected));
            else if (Keys.Down(KeyCode.Tab)) CycleTile(Keys.Shift ? -1 : 1);
            else if (Keys.Enter) Select();
            else if (Keys.Down(KeyCode.G)) PickUp();
            else if (Keys.Down(KeyCode.F) || Keys.Down(KeyCode.R)) Speech.Say(L.T("Choose a room with B or an item with I first", "Zuerst mit B einen Raum oder mit I einen Gegenstand wählen"));
            else if (Keys.Down(KeyCode.Delete)) DeleteSelected();
        }

        private static void Hub(Func<HubMenuButtons, DynamicButton> pick)
        {
            HubMenu hub = Level.HUD.FindMenu<HubMenu>();
            DynamicButton b = hub != null && hub.HubMenuButtons != null ? pick(hub.HubMenuButtons) : null;
            if (b == null || !b.gameObject.activeInHierarchy || !b.IsInteractable()) { Speech.Say(L.T("Not available yet", "Noch nicht verfügbar")); return; }
            RibbonMenu open = Level.HUD.FindMenu<RibbonMenu>(false);
            bool wasOpen = open != null && !open.IsClosed() && !open.IsClosing();
            b.onPrimaryDown.Invoke();
            After(0.4f, () =>
            {
                if (Ui.Active || ToolActive) return;
                // Pressing the button of an open list closes it, so press again.
                if (wasOpen && !Ui.FocusMenu<RibbonMenu>()) b.onPrimaryDown.Invoke();
            });
        }

        public static void TogglePause()
        {
            Level.GameTime.TogglePause();
            Speech.Say(Level.GameTime.IsPausedByUser ? L.T("Paused", "Pausiert") : L.T("Running", "Läuft"));
        }

        private static void Speed(int d)
        {
            if (d > 0) Level.GameTime.IncreaseTimeScale(false); else Level.GameTime.DecreaseTimeScale(false);
            Speech.Say(L.T("Speed ", "Tempo ") + (Level.GameTime.TimeScaleIndex + 1));
        }

        private static void MoveCamera()
        {
            // The view follows the tile cursor, so tutorial steps about the camera are reported here.
            CameraEvents e = Level.CameraEvents;
            e.OnCameraPan?.Invoke(50f); e.OnCameraRotate?.Invoke(90f); e.OnCameraZoom?.Invoke(20f); e.OnCameraPitch?.Invoke(30f);
            Speech.Say(L.T("Camera moved, rotated and zoomed", "Kamera bewegt, gedreht und gezoomt"));
        }

        private static void Release() { _locked = null; _browsed = null; }

        private static bool Gone(ICursorSelectable o)
        {
            if (o is MonoBeast b) return b.HasBeenDestroyed();
            if (o is Character c) return c.HasBeenDestroyed() || c.GameObject == null;
            return o is Entity e && e.HasBeenDestroyed();
        }

        private static Vector3 PositionOf(ICursorSelectable o) => o is Character c ? c.Position : o is RoomItem i ? i.WorldPosition : o is MonoBeast mb ? mb.Position : RoomCentre((Room)o);

        /// <summary>Moves the cursor to the object chosen with Page Up or Page Down.</summary>
        private static bool GoToBrowsed()
        {
            if (_browsed == null) return false;
            _locked = _browsed;
            _browsed = null;
            Pos = Snap(PositionOf(_locked));
            _lastRoom = RoomAt(Tile);
            return true;
        }

        private static void GoHome()
        {
            if (!GoToBrowsed()) { Release(); Pos = Entrance(); Moved(); return; }
            Speech.Say(Announcer.Join(L.T("Moved to ", "Gegangen zu ") + NameOf(_locked), _locked is Room ? "" : RoomName(_lastRoom), Plugin.ReadCoordinates.Value ? Coord(Tile) : ""));
        }

        private static void MoveDir(int i)
        {
            Release();
            GridCoord d = Dirs[i];
            Vector3 dir = new Vector3(d.X, 0, d.Y);
            if (Mode is CursorRoomItem item)
            {
                float step = Keys.Ctrl ? Mathf.Max(0.25f, item._definition.GridSnap) : 2f;
                Pos = Clamp(Pos + dir * step);
                Build.ItemMoved(Keys.Ctrl);
                return;
            }
            GridCoord tile = Tile;
            if (Keys.Shift)
            {
                Room start = RoomAt(tile);
                bool startBlueprint = Build.InBlueprint(tile);
                string startItems = ItemKey(tile);
                for (int n = 0; n < 80; n++)
                {
                    GridCoord next = tile + d;
                    if (!GridBounds.IsInBounds(next, Level.WorldState.Bounds)) break;
                    tile = next;
                    string items = ItemKey(tile);
                    if (RoomAt(tile) != start || Build.InBlueprint(tile) != startBlueprint || (items.Length > 0 && items != startItems)) break;
                }
                Pos = tile.ToWorldPosition();
            }
            else Pos = Clamp(tile.ToWorldPosition() + dir * (Keys.Ctrl ? 10f : 2f));
            if (tile == Tile && !Keys.Shift) { Speech.Say(L.T("Edge of the map", "Kartenrand")); return; }
            Level.CameraEvents.OnCameraPan?.Invoke(4f);
            Moved();
        }

        private static Vector3 Clamp(Vector3 v)
        {
            GridBounds b = Level.WorldState.Bounds;
            Vector3 lo = b.Min.ToWorldPosition(), hi = b.Max.ToWorldPosition();
            return new Vector3(Mathf.Clamp(v.x, lo.x, hi.x), 0f, Mathf.Clamp(v.z, lo.z, hi.z));
        }

        private static void Moved()
        {
            Pos.y = 0f;
            if (Build.TileMoved()) return;
            Speech.Say(Describe(false));
        }

        // ---- Describing ----------------------------------------------------------------------------------
        public static Room RoomAt(GridCoord c) => Level.WorldState.GetRoomAtWorldCoord(c, true, true);

        public static string RoomName(Room r)
        {
            if (r == null) return L.T("Outside", "Draußen");
            HospitalMap map = r.FloorPlan?.HospitalMap;
            if (map != null && map.Plot != null && !map.Plot.Built && (r.Definition.IsHospitalOrBay || r.Definition.IsHospitalUnbuilt))
                return Announcer.Join(Announcer.Safe(() => map.Plot.Definition.NameLocalised.Translation), map.Plot.Building ? L.T("under construction", "im Bau") : L.T("plot for sale, ", "Grundstück zu verkaufen, ") + StringUtils.FormatCurrency(map.Plot.Definition.Cost));
            if (r.Definition.IsHospital) return L.T("Corridor", "Flur");
            return r.GetRoomName();
        }

        private static List<RoomItem> ItemsAt(GridCoord c)
        {
            var list = new List<RoomItem>();
            BlueprintFloorPlan bp = Level.BuildingLogic.CurrentBlueprintFloorPlan;
            if (bp != null && Build.InBlueprint(c)) Add(bp, c, list);
            else
            {
                Room r = RoomAt(c);
                if (r?.FloorPlan != null) Add(r.FloorPlan, c, list);
            }
            return list;
        }

        private static void Add(FloorPlan plan, GridCoord c, List<RoomItem> list)
        {
            foreach (RoomItem i in plan.Items)
                if (i.Definition.ItemType != RoomItemDefinition.Type.Window && i.Definition.ItemType != RoomItemDefinition.Type.Landscape && !list.Contains(i) && Covers(i, c)) list.Add(i);
        }

        private static bool Covers(RoomItem i, GridCoord c)
        {
            if (i.WorldPosition.ToGridCoord() == c) return true;
            if (i.Definition.PlaceOnWall || i.FloorPlan == null) return false;
            List<RoomItem> at = i.FloorPlan.ValidCoord(c - i.FloorPlan.Anchor) ? i.FloorPlan.GetItemsAtCoord(c - i.FloorPlan.Anchor) : null;
            return at != null && at.Contains(i);
        }

        private static string ItemKey(GridCoord c) => string.Join(",", ItemsAt(c).Select(i => i.ID.ToString()).ToArray());

        private static List<Character> PeopleAt(GridCoord c) => Level.CharacterManager.AllCharacters.Where(x => x.GameObject != null && x.IsSelectable() && x.Position.ToGridCoord() == c).ToList();

        /// <summary>Everything on the tile that can be selected, most specific first.</summary>
        private static List<ICursorSelectable> Objects(GridCoord c)
        {
            var list = new List<ICursorSelectable>();
            list.AddRange(PeopleAt(c).Cast<ICursorSelectable>());
            foreach (MonoBeast b in Level.MonoBeastManager.Beasts) if (b.IsSelectable() && b.Position.ToGridCoord() == c) list.Add(b);
            foreach (RoomItem i in ItemsAt(c)) if (i.IsSelectable()) list.Add(i);
            Room r = CursorSelectionHelpers.GetRoom(c, Level.WorldState);
            if (r != null) list.Add(r);
            else
            {
                HospitalMap plot = Level.WorldState.GetHospitalPlotAtWorldPosition(c);
                if (plot?.Room != null && !plot.Plot.Built && !plot.Plot.IsHidden()) list.Add(plot.Room);
            }
            return list;
        }

        public static ICursorSelectable Selected => _browsed ?? _locked ?? Objects(Tile).FirstOrDefault();

        public static string Describe(bool full)
        {
            GridCoord c = Tile;
            Room r = RoomAt(c);
            var parts = new List<string>();
            bool blueprint = Build.InBlueprint(c);
            if (full || r != _lastRoom || blueprint) parts.Add(blueprint ? L.T("Room being built", "Raum im Bau") : RoomName(r));
            _lastRoom = r;
            foreach (Character p in PeopleAt(c)) parts.Add(NameOf(p));
            List<RoomItem> items = ItemsAt(c);
            foreach (RoomItem i in items) parts.Add(i.LocalisedName + ItemFlags(i));
            if (parts.Count == 0) parts.Add(r == null && !blueprint ? L.T("outside", "draußen") : L.T("free", "frei"));
            if (Plugin.ReadCoordinates.Value) parts.Add(Coord(c));
            return Announcer.Join(parts.ToArray());
        }

        private static string ItemFlags(RoomItem i)
        {
            if (i.MaintenanceLevel != null && !i.IsFunctional()) return L.T(" (broken)", " (defekt)");
            return "";
        }

        public static string Coord(GridCoord c)
        {
            GridCoord min = Level.WorldState.Bounds.Min;
            return (c.X - min.X + 1) + " " + (c.Y - min.Y + 1);
        }

        private static string Coordinates()
        {
            GridCoord c = Tile;
            var parts = new List<string> { L.T("Column ", "Spalte ") + Coord(c).Replace(" ", L.T(", row ", ", Zeile ")), RoomName(RoomAt(c)) };
            Room r = RoomAt(c);
            FloorPlan plan = Build.InBlueprint(c) ? Level.BuildingLogic.CurrentBlueprintFloorPlan : r?.FloorPlan;
            for (int i = 0; i < 4; i++)
            {
                GridCoord n = c + Dirs[i];
                bool same = plan is BlueprintFloorPlan ? Build.InBlueprint(n) : RoomAt(n) == r;
                if (!same) parts.Add(L.T("wall ", "Wand ") + DirName(i));
            }
            if (plan != null)
                foreach (RoomItem d in plan.Doors)
                {
                    GridCoord at = d.WorldPosition.ToGridCoord();
                    if (!plan.Definition.IsHospital || Mathf.Abs(at.X - c.X) + Mathf.Abs(at.Y - c.Y) < 20) parts.Add(L.T("door ", "Tür ") + Relative(at));
                    if (parts.Count > 9) break;
                }
            return Announcer.Join(parts.ToArray());
        }

        public static string Relative(GridCoord to)
        {
            GridCoord c = Tile;
            int x = to.X - c.X, y = to.Y - c.Y;
            if (x == 0 && y == 0) return L.T("here", "hier");
            var parts = new List<string>();
            if (y != 0) parts.Add(Mathf.Abs(y) + " " + DirName(y > 0 ? 0 : 2));
            if (x != 0) parts.Add(Mathf.Abs(x) + " " + DirName(x > 0 ? 1 : 3));
            return string.Join(" ", parts.ToArray());
        }

        public static string Relative2(GridCoord from, GridCoord to)
        {
            Vector3 keep = Pos;
            Pos = from.ToWorldPosition();
            string s = Relative(to);
            Pos = keep;
            return s;
        }

        public static string NameOf(object o)
        {
            switch (o)
            {
                case Staff s: return Announcer.Join(s.NameWithTitle, Announcer.Safe(s.GetStatusText));
                case Patient p: return Announcer.Join(p.Name, L.T("patient", "Patient"), Announcer.Safe(p.GetStatusText));
                case Character c: return c.Name;
                case RoomItem i: return i.LocalisedName + ItemFlags(i);
                case Room r: return RoomName(r);
                case MonoBeast _: return L.T("Monobeast", "Monobiest");
                default: return "";
            }
        }

        public static string Details(ICursorSelectable o)
        {
            var parts = new List<string> { NameOf(o) };
            switch (o)
            {
                case Staff s:
                    parts.Add(L.T("rank ", "Rang ") + (s.Rank + 1));
                    parts.Add(L.T("energy ", "Energie ") + Attr(s.Energy));
                    parts.Add(L.T("happiness ", "Zufriedenheit ") + Attr(s.Happiness));
                    foreach (QualificationSlot q in s.Qualifications) parts.Add(Announcer.Safe(() => q.Definition.NameLocalised.Translation));
                    parts.Add(L.T("salary ", "Gehalt ") + StringUtils.FormatCurrency(s.GetSalary()));
                    if (s.IsReadyForPromotion) parts.Add(L.T("ready for promotion", "bereit zur Beförderung"));
                    if (s.RoomUsing != null) parts.Add(RoomName(s.RoomUsing));
                    break;
                case Patient p:
                    parts.Add(L.T("health ", "Gesundheit ") + Attr(p.Health));
                    parts.Add(L.T("happiness ", "Zufriedenheit ") + Attr(p.Happiness));
                    parts.Add(L.T("diagnosis ", "Diagnose ") + Mathf.RoundToInt(p.DiagnosisCertainty) + "%");
                    if (p.FullyDiagnosed()) parts.Add(Announcer.Safe(() => p.Illness.Name.Translation));
                    if (p.QueuingAtRoom != null) parts.Add(L.T("queuing for ", "wartet auf ") + RoomName(p.QueuingAtRoom));
                    break;
                case RoomItem i:
                    if (i.MaintenanceLevel != null) parts.Add(L.T("condition ", "Zustand ") + Attr(i.MaintenanceLevel));
                    parts.Add(L.T("facing ", "Richtung ") + DirName(Mathf.RoundToInt(i.Rotation / 90f)));
                    if (i.CanBeSold()) parts.Add(L.T("sells for ", "Verkaufswert ") + StringUtils.FormatCurrency(i.SellValue()));
                    break;
                case Room r when !r.Definition.IsHospitalOrBay && !r.Definition.IsHospitalUnbuilt:
                    parts.Add(r.IsOpen ? L.T("open", "geöffnet") : L.T("closed", "geschlossen"));
                    parts.Add(r.FloorPlan.Width() + L.T(" by ", " mal ") + r.FloorPlan.Height());
                    if (r.Definition._hasQueue) parts.Add(L.T("queue ", "Warteschlange ") + r.QueueLength);
                    var need = new List<StaffRequired>();
                    r.RemainingStaffRequired(need);
                    if (r.StaffWorkingInRoom.Count > 0) parts.Add(L.T("staff: ", "Personal: ") + string.Join(", ", r.StaffWorkingInRoom.Select(s => s.NameWithTitle).ToArray()));
                    if (need.Count > 0) parts.Add(L.T("needs ", "benötigt ") + Announcer.Safe(() => GameStringUtils.GetRequiredStaffText(need)));
                    if (r.GetMissingRequiredItem(out IRoomItemDefinition missing) && missing != null) parts.Add(L.T("missing ", "es fehlt ") + missing.GetLocalisedName());
                    parts.Add(L.T("prestige level ", "Prestigestufe ") + GameAlgorithms.CalculateRoomPrestige(r.FloorPlan).Level);
                    parts.Add(L.T("people inside: ", "Personen im Raum: ") + r.NumPeopleUsing());
                    break;
            }
            string s2 = Announcer.Join(parts.ToArray());
            return s2.Length > 0 ? s2 : Describe(true);
        }

        public static string Attr(AttributeFloat a) => a == null ? "?" : Mathf.RoundToInt(a.Value()) + "%";

        // ---- Actions -----------------------------------------------------------------------------------------
        private static void CycleTile(int d)
        {
            _browsed = null;
            List<ICursorSelectable> list = Objects(Tile);
            if (list.Count == 0) { Speech.Say(L.T("Nothing here", "Hier ist nichts")); return; }
            int i = _locked == null ? (d > 0 ? 0 : list.Count - 1) : ((list.IndexOf(_locked) + d) % list.Count + list.Count) % list.Count;
            _locked = list[i];
            Speech.Say(NameOf(_locked) + " " + (i + 1) + "/" + list.Count);
        }

        private static void Select()
        {
            ICursorSelectable o = Selected;
            if (o == null || !o.IsSelectable()) { Speech.Say(L.T("Nothing to open here", "Hier gibt es nichts zu öffnen")); return; }
            GoToBrowsed();
            Level.BuildEvents.OnCursorSelectObject?.Invoke(o);
            After(0.7f, () => { if (!Ui.Active && !ToolActive && !Ui.FocusMenu<InspectorMenu>()) Speech.Say(NameOf(o)); });
        }

        private static void PickUp()
        {
            GoToBrowsed();
            ICursorSelectable o = Selected;
            if (o is Room) o = Objects(Tile).FirstOrDefault(x => x is Staff || x is RoomItem);
            if (o == null || !(o is Staff || o is RoomItem) || !o.CanDragHoldSelect()) { Speech.Say(L.T("Nothing to pick up", "Nichts zum Aufheben")); return; }
            _locked = null;
            Level.BuildEvents.OnCursorDragSelect?.Invoke(o);
        }

        private static RoomItem _sellAsked;
        private static float _sellUntil;

        private static void DeleteSelected()
        {
            ICursorSelectable o = Selected;
            if (o is RoomItem i)
            {
                if (!i.CanBeSold()) { Speech.Say(L.T("Cannot be sold", "Kann nicht verkauft werden")); return; }
                // The game sells items at once and has no undo.
                if (_sellAsked != i || Time.unscaledTime > _sellUntil)
                {
                    _sellAsked = i; _sellUntil = Time.unscaledTime + 6f;
                    Speech.Say(L.T("Press Delete again to sell ", "Noch einmal Entfernen verkauft ") + i.LocalisedName + L.T(" for ", " für ") + StringUtils.FormatCurrency(i.SellValue()));
                    return;
                }
                _sellAsked = null;
                string text = i.LocalisedName + L.T(" sold for ", " verkauft für ") + StringUtils.FormatCurrency(i.SellValue());
                Release();
                Level.BuildEvents.OnCursorDeleteObject?.Invoke(o);
                Speech.Say(text);
            }
            else if (o is Room r && !r.Definition.IsHospitalOrBay && !r.Definition.IsHospitalUnbuilt) { Release(); Level.BuildEvents.OnCursorDeleteObject?.Invoke(o); }
            else Speech.Say(L.T("Nothing to sell", "Nichts zu verkaufen"));
        }

        // ---- Scanner --------------------------------------------------------------------------------------------
        private static readonly string[] CategoryEn = { "Rooms", "Staff", "Patients", "Items needing repair", "Corridor items", "Entrances", "Plots", "Monobeasts" };
        private static readonly string[] CategoryDe = { "Räume", "Personal", "Patienten", "Reparaturbedürftig", "Gegenstände im Flur", "Eingänge", "Grundstücke", "Monobiester" };

        private static List<ICursorSelectable> ScanList()
        {
            WorldState w = Level.WorldState;
            IEnumerable<ICursorSelectable> q;
            switch (_category)
            {
                case 0: q = w.AllRooms.Where(r => !r.Definition.IsHospitalOrBay && !r.Definition.IsHospitalUnbuilt).OrderBy(r => r.GetRoomName()).ThenBy(r => r.ID).Cast<ICursorSelectable>()
                    // Reception desks stand in the corridor but are staffed like rooms.
                    .Concat(w.AllRooms.Where(r => r.Definition.IsHospital).SelectMany(r => r.FloorPlan.Items).Where(i => i.GetComponent<RoomItemReceptionComponent>() != null).Cast<ICursorSelectable>()); break;
                case 1: q = Level.CharacterManager.StaffMembers.Where(s => s.GameObject != null).OrderBy(s => (int)s.Definition._type).ThenBy(s => s.ID).Cast<ICursorSelectable>(); break;
                case 2: q = Level.CharacterManager.Patients.Where(s => s.GameObject != null).OrderBy(s => s.ID).Cast<ICursorSelectable>(); break;
                case 3: q = w.AllRooms.SelectMany(r => r.FloorPlan.Items).Where(i => i.MaintenanceLevel != null && i.IsSelectable() && i.MaintenanceLevel.Value() < 50f).OrderBy(i => i.MaintenanceLevel.Value()).Cast<ICursorSelectable>(); break;
                case 4: q = w.AllRooms.Where(r => r.Definition.IsHospital).SelectMany(r => r.FloorPlan.Items).Where(i => i.IsSelectable() && i.Definition.ItemType != RoomItemDefinition.Type.Window && i.Definition.ItemType != RoomItemDefinition.Type.Landscape).OrderBy(i => i.LocalisedName).ThenBy(i => i.ID).Cast<ICursorSelectable>(); break;
                case 5: q = w.HospitalMaps.Where(m => m.FloorPlan != null).SelectMany(m => m.FloorPlan.Doors).Cast<ICursorSelectable>(); break;
                case 7: q = Level.MonoBeastManager.Beasts.Where(b => b.IsSelectable()).Cast<ICursorSelectable>(); break;
                default: q = w.HospitalPlots.Where(p => !p.Built && !p.IsHidden() && p.HospitalMap?.Room != null).Select(p => p.HospitalMap.Room).Cast<ICursorSelectable>(); break;
            }
            return q.ToList();
        }

        private static bool HasNotes() { MessagesMenu m = Level.HUD.FindMenu<MessagesMenu>(false); return m != null && m.GetNotificationCount() > 0; }

        private static void Category(int d)
        {
            // Skip empty categories.
            for (int n = 0; n < CategoryEn.Length; n++)
            {
                _category = ((_category + d) % CategoryEn.Length + CategoryEn.Length) % CategoryEn.Length;
                if (ScanList().Count > 0) break;
            }
            _scan = -1;
            _browsed = null;
            Speech.Say(L.T(CategoryEn[_category], CategoryDe[_category]) + ", " + ScanList().Count);
        }

        private static void Scan(int d)
        {
            // A held staff member can only go to a room.
            if (Mode is CursorStaffHeld && _category != 0) { _category = 0; _scan = -1; }
            List<ICursorSelectable> list = ScanList();
            if (list.Count == 0) { Speech.Say(L.T(CategoryEn[_category], CategoryDe[_category]) + L.T(": none", ": keine")); return; }
            _scan = _scan < 0 ? (d > 0 ? 0 : list.Count - 1) : ((_scan + d) % list.Count + list.Count) % list.Count;
            ICursorSelectable o = list[_scan];
            Vector3 target = PositionOf(o);
            string relative = Relative(target.ToGridCoord());
            if (ToolActive)
            {
                // With a tool or a person in hand the cursor goes there at once, ready for Enter.
                Pos = Snap(target);
                _locked = Mode is CursorVaccinate ? o : null;
                _lastRoom = RoomAt(Tile);
            }
            else _browsed = o;
            string extra = "";
            if (o is Room r)
            {
                if (r.Definition._hasQueue && r.QueueLength > 0) extra = L.T("queue ", "Warteschlange ") + r.QueueLength;
                if (!r.Definition.IsHospitalUnbuilt && !r.IsStaffed()) extra = Announcer.Join(extra, L.T("no staff", "kein Personal"));
            }
            Build.TileMoved();
            Speech.Say(Announcer.Join(NameOf(o), extra, relative, (_scan + 1) + "/" + list.Count));
        }

        public static Vector3 RoomCentre(Room r)
        {
            FloorPlan p = r.FloorPlan;
            GridCoord best = p.Anchor;
            float dist = float.MaxValue;
            float cx = (p.Width() - 1) / 2f, cy = (p.Height() - 1) / 2f;
            for (int x = 0; x < p.Width(); x++)
                for (int y = 0; y < p.Height(); y++)
                {
                    if (!p[x, y]) continue;
                    float d = (x - cx) * (x - cx) + (y - cy) * (y - cy) + ((p.GetItemsAtCoord(new GridCoord(x, y))?.Count ?? 0) > 0 ? 0.6f : 0f);
                    if (d < dist) { dist = d; best = p.Anchor + new GridCoord(x, y); }
                }
            return best.ToWorldPosition();
        }
    }
}
