using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TH20;
using TH20.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TphAccess
{
    public class UiItem
    {
        public GameObject Go;
        public Component Control;          // Selectable or pointer handler; null for plain text
        public string Text = "";
        public List<UiItem> Cells;         // set for rows
        public Action Activate;            // virtual items (career map pins)
        public Func<string> Describe;
        public Rect Rect;
        public bool IsRow => Cells != null;
    }

    public class UiPanel
    {
        public Transform Root;
        public MenuBase Menu;
        public bool Passive;
        public Func<List<UiItem>> Virtual;
        public string Name;
        public int Key = -1;           // identifies virtual panels
        public int Id => Root != null ? Root.GetInstanceID() : Key;
        public bool Alive => Virtual != null || (Root != null && Root.gameObject.activeInHierarchy && (Menu == null || (!Menu.IsClosing() && !Menu.IsClosed())));
    }

    /// <summary>Generic keyboard navigator for every menu in the game.</summary>
    public static class Ui
    {
        public static bool Active { get; private set; } = true;
        public static bool EditingText;

        private static List<UiPanel> _panels = new List<UiPanel>();
        private static readonly HashSet<int> Known = new HashSet<int>();
        private static readonly List<int> OpenOrder = new List<int>();
        private static UiPanel _panel;
        private static List<UiItem> _items = new List<UiItem>();
        private static int _index;
        private static int _cell = -1;
        private static float _nextPoll;
        private static float _announceAt = -1f;
        private static bool _announceQueued;
        private static float _recheckAt = -1f;
        private static string _recheckText;
        private static bool _browsing;     // user opened menus with F6
        private static bool _waitStart;
        private static GameObject _hover;
        private static Component _field;

        private static readonly HashSet<string> PassiveMenus = new HashSet<string>
        {
            "HubMenu", "TimeAndStatsMenu", "GeneralNotificationMenu", "AdvisorMenu", "StaffHeldMenu", "RoomItemPlaceInfoMenu",
            "SlideInNotificationMenu", "CinematicBarsMenu", "PickUpItemMenu", "HoverMenuCharacter", "HoverMenuRoomItem", "HoverMenuRoom",
            "MetagameButtonsMenu", "MetagameSandboxButtons", "CollaborativeSidebarMenu", "MessagesMenu", "ObjectivesMenu", "ObjectiveMenu", "FoundationStatusMenu"
        };

        // ---- Panels ----------------------------------------------------------------------------
        public static bool BindingKey => Mod.App?.PreferencesScreen != null && Mod.App.PreferencesScreen._pollingInputAction != null;

        private static bool Shown(Component c) => c != null && c.gameObject.activeInHierarchy;

        private static UiPanel Simple(Component c, string name) => new UiPanel { Root = c.transform, Name = name };

        private static List<UiPanel> FindPanels()
        {
            var list = new List<UiPanel>();
            App app = Mod.App;
            if (app == null || Mod.Loading) return list;
            if (_help != null) { list.Add(_help); return list; }
            if (Shown(app.MessageBox)) { list.Add(Simple(app.MessageBox, L.T("Message", "Meldung"))); return list; }
            if (Shown(app.BackupSave)) { list.Add(Simple(app.BackupSave, L.T("Backup save", "Sicherung"))); return list; }
            if (Shown(app.PreferencesScreen)) { list.Add(Simple(app.PreferencesScreen, L.T("Settings", "Einstellungen"))); return list; }

            if (Mod.OpeningVisible)
            {
                foreach (MenuBase m in app.OpeningScreen.GetComponentsInChildren<MenuBase>(false)) AddMenu(list, m);
                if (!_waitStart) list.Add(Simple(app.OpeningScreen, L.T("Main menu", "Hauptmenü")));
                return list;
            }

            HUD hud = Mod.MapVisible ? app.MetagameMap.HUD : app.Level?.HUD;
            if (hud == null || hud.MenusTransform == null) return list;
            if (Mod.MapVisible)
                list.Add(new UiPanel { Virtual = MapPins, Name = L.T("Hospitals on the map", "Krankenhäuser auf der Karte") });
            int fullscreenFrom = -1;
            foreach (MenuBase m in hud.MenusTransform.GetComponentsInChildren<MenuBase>(false))
            {
                if (!AddMenu(list, m)) continue;
                if (m.FullScreenMenu && !list[list.Count - 1].Passive) fullscreenFrom = list.Count - 1;
            }
            // Menus drawn below a full screen menu cannot be used.
            if (fullscreenFrom > 0) list.RemoveRange(0, fullscreenFrom);
            return list;
        }

        private static bool AddMenu(List<UiPanel> list, MenuBase m)
        {
            if (m.IsClosed() || m.IsClosing()) return false;
            if (list.Any(p => p.Root != null && m.transform != p.Root && m.transform.IsChildOf(p.Root))) return false;
            string type = m.GetType().Name;
            if (type.StartsWith("Hover") || type == "CinematicBarsMenu" || type == "PickUpItemMenu") return false;
            list.Add(new UiPanel { Root = m.transform, Menu = m, Passive = PassiveMenus.Contains(type), Name = PanelName(m, type) });
            return true;
        }

        private static string PanelName(MenuBase m, string type)
        {
            if (m is StaffMenu) return L.T("Staff list", "Personalliste");
            if (m is PatientsMenu2) return L.T("Patient list", "Patientenliste");
            if (m is IllnessesMenu2) return L.T("Illness list", "Krankheitsliste");
            if (m is OverviewMenu) return L.T("Overview", "Übersicht");
            if (m is SelectMenuBase) return L.T("Actions", "Aktionen");
            foreach (TMP_Text t in m.GetComponentsInChildren<TMP_Text>(false))
            {
                string n = t.name.ToLowerInvariant();
                if ((n.Contains("title") || n.Contains("header")) && t.text.Length < 60 && Speech.Clean(t.text).Length > 0) return Speech.Clean(t.text);
            }
            return Pretty(type.Replace("Menu2", "").Replace("Menu", "").Replace("UI", ""));
        }

        public static string Pretty(string name)
        {
            name = Regex.Replace(name, @"\(Clone\)|\(\d+\)|[_\-]", " ");
            name = Regex.Replace(name, @"(?<=[a-z])(?=[A-Z])", " ");
            name = Regex.Replace(name, @"\b(Button|Btn|Prefab|GUI|UI|Image|Icon|Container|Panel|Toggle|Slider)\b", " ", RegexOptions.IgnoreCase);
            name = Regex.Replace(name, @"\s+", " ").Trim();
            return name;
        }

        private static List<UiItem> MapPins()
        {
            var list = new List<UiItem>();
            MetagameMapUI map = Mod.App.MetagameMap.MapUI;
            if (map == null || map._mapPins == null || !map._pinsEnabled) return list;
            foreach (MapPin pin in map._mapPins)
            {
                if (pin == null || !pin.gameObject.activeInHierarchy || !pin.IsPinUnlocked() || !pin.IsPinShowing()) continue;
                MapPin p = pin;
                list.Add(new UiItem
                {
                    Go = pin.gameObject,
                    Text = Announcer.Safe(() => PinLabel(p)),
                    Activate = () =>
                    {
                        if (map._selectedPin != null && map._selectedPin != p) map._selectedPin.OnUnselected();
                        map._selectedPin = p;
                        map._cameraLogic.TrackObject(p.transform);
                        p.OnSelected();
                    }
                });
            }
            return list;
        }

        private static string PinLabel(MapPin pin)
        {
            if (pin is MapPinHospital h)
            {
                var parts = new List<string> { h.LevelConfig.GetDisplayName() };
                MetagameHospitalRecord r = h._hospitalRecord;
                if (r != null) parts.Add(r.TotalStars() + L.T(" of 3 stars", " von 3 Sternen"));
                if (!h.LevelConfig.IsPlayable(Mod.App.Metagame) && (r == null || !r.IsPlayable())) parts.Add(L.T("locked", "gesperrt"));
                else if (r != null && !r.HasPlayed()) parts.Add(L.T("new", "neu"));
                if (h.IsPlayingThisLevel()) parts.Add(L.T("current hospital", "aktuelles Krankenhaus"));
                return Announcer.Join(parts.ToArray());
            }
            if (pin is MapPinUnlockMe u) return Announcer.Join(u.GUIName.Translation, u.GUIDescription.Translation);
            if (pin is MapPinSandbox s) return L.T("Sandbox hospital ", "Sandbox-Krankenhaus ") + Pretty(s.name);
            return Pretty(pin.name);
        }

        // ---- Item collection ---------------------------------------------------------------------
        private static readonly Regex RowType = new Regex(@"(Row\w?|ListItem|MenuItem|Item)$", RegexOptions.Compiled);

        private static bool IsRowComponent(MonoBehaviour b)
        {
            if (b == null) return false;
            Type t = b.GetType();
            if (t.Namespace == null || !t.Namespace.StartsWith("TH20")) return false;
            string n = t.Name;
            return RowType.IsMatch(n) || n.StartsWith("IllnessesMenu2Row") || n.StartsWith("PatientsMenu2Row") || n == "SandboxDependencyEntry" || n == "LeaderboardRowElement";
        }

        private static Component FindControl(GameObject go)
        {
            foreach (MonoBehaviour b in go.GetComponents<MonoBehaviour>())
            {
                if (b == null || !b.enabled) continue;
                if (b is Scrollbar || b is ScrollRect) continue;
                if (b is Selectable) return b;
                if (b is IPointerDownHandler || b is IPointerClickHandler)
                {
                    string n = b.GetType().Name;
                    if (n == "DraggablePanel" || n == "TrainingMenu" || n == "UIMapCoordinateRetrieverTool" || n.StartsWith("ItemsControl") || n == "RolodexControl") continue;
                    if (b is StarIcons s && s._promoteStar == null) continue;
                    return b;
                }
            }
            return null;
        }

        private class Node
        {
            public List<UiItem> Items = new List<UiItem>();
            public Rect Rect;
            public bool HasControls;
        }

        private static Rect ScreenRect(Transform t)
        {
            var rt = t as RectTransform;
            if (rt == null) return new Rect(0, 0, 0, 0);
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Canvas canvas = t.GetComponentInParent<Canvas>();
            Camera cam = canvas == null ? null : canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera ?? Camera.main;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Rect Union(Rect a, Rect b)
        {
            if (a.width <= 0 && a.height <= 0) return b;
            if (b.width <= 0 && b.height <= 0) return a;
            return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
        }

        private static string OwnText(GameObject go, out bool any)
        {
            any = false;
            TMP_Text t = go.GetComponent<TMP_Text>();
            if (t != null && t.enabled && t.color.a > 0.05f) { any = true; return Speech.Clean(Sprites(t.text)); }
            Text u = go.GetComponent<Text>();
            if (u != null && u.enabled && u.color.a > 0.05f) { any = true; return Speech.Clean(u.text); }
            return "";
        }

        private static string Sprites(string s) => s == null ? "" : Regex.Replace(s, "<sprite[^>]*name=\"?([\\w ]+)\"?[^>]*>", " $1 ");

        private static bool Before(Rect a, Rect b)
        {
            float tol = Mathf.Min(a.height, b.height) * 0.4f;
            if (a.yMin >= b.yMax - tol) return true;
            if (b.yMin >= a.yMax - tol) return false;
            return a.xMin < b.xMin - 1f;
        }

        private static Node Collect(Transform t, bool inScroll, bool inRow, HashSet<Transform> skip)
        {
            var node = new Node();
            GameObject go = t.gameObject;
            if (!go.activeInHierarchy || (skip != null && skip.Contains(t))) return node;
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group != null && group.enabled && group.alpha < 0.05f) return node;
            Canvas canvas = go.GetComponent<Canvas>();
            if (canvas != null && !canvas.enabled) return node;
            if (t.lossyScale.x == 0f || t.lossyScale.y == 0f) return node;
            if (FilteredOut(t)) return node;
            if (go.GetComponent<ScrollRect>() != null) inScroll = true;

            string own = OwnText(go, out _);
            Component control = FindControl(go);
            bool row = !inRow && go.GetComponent<MenuBase>() == null && IsRow(go);
            if (row) return CollectRow(t, inScroll, skip);

            var children = new List<Node>();
            for (int i = 0; i < t.childCount; i++)
            {
                Node c = Collect(t.GetChild(i), inScroll, inRow, skip);
                if (c.Items.Count == 0) continue;
                int at = children.Count;
                if (t.GetComponent<Table>() == null && !SortedByHierarchy(t))
                    while (at > 0 && Before(c.Rect, children[at - 1].Rect)) at--;
                children.Insert(at, c);
            }

            if (control != null)
            {
                Rect r = ScreenRect(t);
                if (go.name == "EditTitleButtonText") return node;
                if (!inScroll && !OnScreen(r)) return node;
                var texts = new List<string> { own };
                var item = new UiItem { Go = go, Control = control, Rect = r };
                node.Items.Add(item);
                bool plain = !(control is TMP_InputField || control is InputField || control is TMP_Dropdown || control is Dropdown);
                foreach (Node c in children)
                    foreach (UiItem i in c.Items)
                        if (i.Control == null && !i.IsRow) { if (plain && i.Text.Length > 0) texts.Add(i.Text); }
                        else node.Items.Add(i);
                item.Text = Announcer.Join(texts.Distinct().ToArray());
                node.Rect = r;
                node.HasControls = true;
                return node;
            }

            ProgressBarMaskable bar = go.GetComponent<ProgressBarMaskable>();
            if (bar != null && children.All(c => c.Items.All(i => !i.Text.Contains("%"))))
                own = Announcer.Join(own, Announcer.Percent(bar.Progress));
            StarIcons stars = go.GetComponent<StarIcons>();
            if (stars != null) own = Announcer.Join(own, StarText(stars));
            bool hasTip = go.GetComponent<TooltipSpawner>() != null;
            if (own.Length > 0 || (hasTip && children.Sum(c => c.Items.Count) <= 1))
            {
                Rect r = ScreenRect(t);
                if (inScroll || OnScreen(r))
                {
                    var self = new UiItem { Go = go, Text = own, Rect = r };
                    if (hasTip && children.Count == 1 && !children[0].HasControls)
                    {
                        self.Text = Announcer.Join(own, children[0].Items[0].Text);
                        children.Clear();
                    }
                    node.Items.Add(self);
                    node.Rect = r;
                }
            }
            foreach (Node c in children)
            {
                node.Items.AddRange(c.Items);
                node.Rect = Union(node.Rect, c.Rect);
                node.HasControls |= c.HasControls;
            }
            // Join small groups of plain texts ("Balance" + "$5,000") into one item.
            if (!inRow && !node.HasControls && node.Items.Count > 1 && node.Items.Count <= 4 && node.Items.All(i => !i.IsRow && i.Text.Length > 0) && node.Items.Sum(i => i.Text.Length) < 160 && node.Items.Count(i => i.Go.GetComponent<TooltipSpawner>() != null) <= 1)
            {
                UiItem tip = node.Items.FirstOrDefault(i => i.Go.GetComponent<TooltipSpawner>() != null);
                node.Items = new List<UiItem> { new UiItem { Go = (tip ?? node.Items[0]).Go, Text = Announcer.Join(node.Items.Select(i => i.Text).ToArray()), Rect = node.Rect } };
            }
            return node;
        }

        private static bool SortedByHierarchy(Transform t) => t.GetComponent<LayoutGroup>() != null && !(t.GetComponent<HorizontalOrVerticalLayoutGroup>()?.reverseArrangement ?? false);

        private static bool OnScreen(Rect r) => r.xMax > 1f && r.yMax > 1f && r.xMin < Screen.width - 1f && r.yMin < Screen.height - 1f;

        private static bool FilteredOut(Transform t)
        {
            if (t.parent == null || t.parent.parent == null) return false;
            Table table = t.parent.GetComponentInParent<Table>();
            if (table == null || table.Rows != t.parent) return false;
            int i = t.GetSiblingIndex();
            return table._filteredState != null && i < table._filteredState.Length && table._filteredState[i] < 0;
        }

        private static bool IsRow(GameObject go)
        {
            foreach (MonoBehaviour b in go.GetComponents<MonoBehaviour>())
                if (IsRowComponent(b))
                {
                    int nested = 0;
                    foreach (MonoBehaviour c in go.GetComponentsInChildren<MonoBehaviour>(false))
                        if (c != null && c.gameObject != go && IsRowComponent(c)) nested++;
                    return nested < 2;
                }
            return false;
        }

        private static Node CollectRow(Transform t, bool inScroll, HashSet<Transform> skip)
        {
            var node = new Node { Rect = ScreenRect(t) };
            if (!inScroll && !OnScreen(node.Rect)) return node;
            string[] headers = Headers(t);
            var cells = new List<UiItem>();
            Component self = FindControl(t.gameObject);
            for (int i = 0; i < t.childCount; i++)
            {
                Node c = Collect(t.GetChild(i), true, true, skip);
                if (headers != null && i < headers.Length && headers[i].Length > 0 && i > 0)
                    foreach (UiItem x in c.Items) { string h = headers[i]; x.Text = x.Text.Length > 0 ? h + ": " + x.Text : ""; x.Describe = () => h; }
                cells.AddRange(c.Items);
            }
            if (headers == null)
            {
                var sorted = new List<UiItem>();
                foreach (UiItem c in cells)
                {
                    int at = sorted.Count;
                    while (at > 0 && Before(c.Rect, sorted[at - 1].Rect)) at--;
                    sorted.Insert(at, c);
                }
                cells = sorted;
            }
            if (cells.Count == 0 && self == null) return node;
            var item = new UiItem { Go = t.gameObject, Control = self, Cells = cells, Rect = node.Rect };
            string summary = Announcer.Safe(() => RowSummary(t.gameObject));
            if (summary.Length > 0) item.Text = summary;
            else
            {
                item.Text = Announcer.Join(cells.Where(c => c.Control == null || !(c.Control is Selectable s) || c.Text.Length > 0).Select(CellSummary).ToArray());
            item.Text = Announcer.Join(item.Text, Announcer.Safe(() => RowExtra(t.gameObject)));
            }
            node.Items.Add(item);
            node.HasControls = true;
            return node;
        }

        /// <summary>People lists use icons and bars; build their text from the person instead.</summary>
        private static string RowSummary(GameObject go)
        {
            NotificationMenuListItem note = go.GetComponent<NotificationMenuListItem>();
            if (note != null && note._messages.Count > 0)
            {
                NotificationMessage last = note._messages[note._messages.Count - 1];
                string text = Speech.Clean(Announcer.Safe(last.GetTooltipText));
                return note._messages.Count > 1 ? text + ", " + note._messages.Count + L.T(" messages", " Meldungen") : text;
            }
            string happy = L.T("happiness ", "Zufriedenheit ");
            PatientsMenu2Row patient = go.GetComponent<PatientsMenu2Row>();
            if (patient != null && patient.Patient != null)
            {
                Patient p = patient.Patient;
                bool known = patient.ShouldShowIllnessTooltip();
                return Announcer.Join(p.Name, Speech.Clean(p.GetStatusText()),
                    known ? p.Illness.Name.Translation : L.T("diagnosis ", "Diagnose ") + Mathf.RoundToInt(p.DiagnosisCertainty) + "%",
                    happy + World.Attr(p.Happiness), L.T("health ", "Gesundheit ") + World.Attr(p.Health));
            }
            StaffMenuRowBase row = go.GetComponent<StaffMenuRowBase>();
            if (row == null || row.Staff == null) return "";
            Staff s = row.Staff;
            var parts = new List<string> { s.NameWithTitle, (s.Rank + 1) + (s.Rank == 0 ? L.T(" star", " Stern") : L.T(" stars", " Sterne")) };
            if (row is StaffMenuJobAssignRow jobs)
            {
                parts.Add(jobs.JobsAssigned + L.T(" jobs allowed", " Aufgaben erlaubt"));
                return Announcer.Join(parts.ToArray());
            }
            if (row is StaffMenuPayReviewRow)
            {
                parts.Add(StringUtils.FormatCurrency(s.GetSalary()));
                if (!StaffMenuPayReviewRow.IsStaffSatisfied(s)) parts.Add(L.T("wants more pay", "möchte mehr Gehalt"));
                parts.Add(happy + World.Attr(s.Happiness));
                return Announcer.Join(parts.ToArray());
            }
            parts.Add(Speech.Clean(s.GetStatusText()));
            parts.Add(happy + World.Attr(s.Happiness));
            parts.Add(L.T("energy ", "Energie ") + World.Attr(s.Energy));
            foreach (QualificationSlot q in s.Qualifications) parts.Add(q.Definition.NameLocalised.Translation);
            return Announcer.Join(parts.ToArray());
        }

        /// <summary>State the game shows only through icons and colours.</summary>
        private static string RowExtra(GameObject go)
        {
            var parts = new List<string>();
            RibbonItemRow item = go.GetComponent<RibbonItemRow>();
            RibbonRoomRow room = go.GetComponent<RibbonRoomRow>();
            RibbonHireRow hire = go.GetComponent<RibbonHireRow>();
            string locked = L.T("locked", "gesperrt"), required = L.T("required", "erforderlich"), money = L.T("not enough money", "nicht genug Geld");
            if (item != null)
            {
                if (item.IsRequired) parts.Add(required);
                if (item.CurrentMode == RibbonItemRow.Mode.Locked) parts.Add(locked);
                else if (item.CurrentMode == RibbonItemRow.Mode.Inactive || item.CurrentMode == RibbonItemRow.Mode.Banned) parts.Add(L.T("unavailable", "nicht verfügbar"));
                if (!item.Affordable) parts.Add(item.CurrentMode == RibbonItemRow.Mode.Locked ? L.T("not enough Kudosh", "nicht genug Kudosh") : money);
            }
            if (room != null)
            {
                if (room.IsRequired) parts.Add(required);
                if (room.CurrentMode == RibbonRoomRow.Mode.Locked) parts.Add(locked);
                else if (room.CurrentMode == RibbonRoomRow.Mode.LockedAffordable) parts.Add(L.T("can be unlocked", "kann freigeschaltet werden"));
                else if (room.CurrentMode == RibbonRoomRow.Mode.Inactive) parts.Add(L.T("unavailable", "nicht verfügbar"));
                if (!room.Affordable) parts.Add(money);
            }
            if (hire != null && hire.JobApplicant != null)
            {
                JobApplicant a = hire.JobApplicant;
                foreach (QualificationSlot q in a.Qualifications) parts.Add(q.Definition.NameLocalised.Translation);
                if (a.Traits != null) parts.Add(a.Traits.GetShortName(a.Sex));
            }
            return Announcer.Join(parts.ToArray());
        }

        private static string CellSummary(UiItem c)
        {
            string state = c.Control is Toggle || c.Control is Slider ? State(c) : "";
            return Announcer.Join(c.Text, state);
        }

        private static float Centre(Transform t) => t is RectTransform r ? r.TransformPoint(r.rect.center).x : t.position.x;

        /// <summary>Headings of a table row's cells, matched by horizontal position.</summary>
        private static string[] Headers(Transform row)
        {
            Table table = row.GetComponentInParent<Table>();
            if (table == null || table.Rows != row.parent || table.ColumnHeaders == null || row.GetComponent<RibbonHireRow>() != null) return null;
            var heads = new List<KeyValuePair<float, string>>();
            foreach (Transform h in table.ColumnHeaders)
            {
                if (!h.gameObject.activeInHierarchy) continue;
                TMP_Text text = h.GetComponentsInChildren<TMP_Text>(false).FirstOrDefault(t => t.text.Length > 0);
                string s = text != null ? Speech.Clean(text.text) : StaticTip(h.gameObject);
                float x = text != null ? text.transform.TransformPoint(text.textBounds.center).x : Centre(h);
                if (s.Length > 0) heads.Add(new KeyValuePair<float, string>(x, s));
            }
            var result = new string[row.childCount];
            for (int i = 0; i < result.Length; i++)
            {
                float x = Centre(row.GetChild(i));
                result[i] = heads.OrderBy(h => Mathf.Abs(h.Key - x)).Select(h => h.Value).FirstOrDefault() ?? "";
            }
            return result;
        }

        private static string StarText(StarIcons s)
        {
            int full = s._starImages.Count(i => i.sprite == s._starFullSprite);
            return full + "/" + s._starImages.Length + L.T(" stars", " Sterne") + (s._promoteStar != null ? L.T(", ready for promotion", ", bereit zur Beförderung") : "");
        }

        // ---- Labels --------------------------------------------------------------------------------
        private static string StaticTip(GameObject go)
        {
            TooltipSpawner t = go.GetComponent<TooltipSpawner>() ?? go.GetComponentInChildren<TooltipSpawner>(false);
            if (t == null) return "";
            string s = t.TooltipLocText;
            return Speech.Clean(string.IsNullOrEmpty(s) ? t.TooltipText : s);
        }

        private static GameObject _tipHolder;

        public static string Tip(GameObject go)
        {
            TooltipSpawner t = go.GetComponent<TooltipSpawner>();
            if (t == null) foreach (TooltipSpawner c in go.GetComponentsInChildren<TooltipSpawner>(false)) { t = c; break; }
            if (t == null && go.transform.parent != null && go.transform.parent.GetComponent<Selectable>() == null) t = go.transform.parent.GetComponent<TooltipSpawner>();
            if (t == null) return "";
            string fixedText = StaticTip(t.gameObject);
            try
            {
                if (t._shouldShowFunc != null && !t._shouldShowFunc()) return "";
                if (t._dataProvider == null || t._prefab == null) return fixedText;
                if (_tipHolder == null) { _tipHolder = new GameObject("TphAccessTips"); _tipHolder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(_tipHolder); }
                GameObject inst = UnityEngine.Object.Instantiate(t._prefab, _tipHolder.transform);
                try
                {
                    Tooltip tip = inst.GetComponent<Tooltip>();
                    if (tip != null) t._dataProvider(tip);
                    var texts = new List<string>();
                    foreach (TMP_Text x in inst.GetComponentsInChildren<TMP_Text>(true))
                        if (HiddenChain(x.transform, inst.transform) == false) texts.Add(Sprites(x.text));
                    string s = Announcer.Join(texts.ToArray());
                    return s.Length > 0 ? s : fixedText;
                }
                finally { UnityEngine.Object.Destroy(inst); }
            }
            catch (Exception e) { Plugin.Log.LogDebug("Tooltip: " + e.Message); return fixedText; }
        }

        private static bool HiddenChain(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent) if (!t.gameObject.activeSelf) return true;
            return false;
        }

        private static string State(UiItem i)
        {
            Component c = i.Control;
            if (c == null) return "";
            var parts = new List<string>();
            switch (c)
            {
                case Toggle t: parts.Add(t.isOn ? L.T("checked", "aktiviert") : L.T("not checked", "nicht aktiviert")); break;
                case Slider s: parts.Add(s.wholeNumbers ? s.value.ToString("0") : Announcer.Percent(Mathf.InverseLerp(s.minValue, s.maxValue, s.value))); break;
                case TMP_Dropdown d: parts.Add(d.options.Count > d.value && d.value >= 0 ? d.options[d.value].text : ""); break;
                case Dropdown d: parts.Add(d.options.Count > d.value && d.value >= 0 ? d.options[d.value].text : ""); break;
                case TMP_InputField f: parts.Add(f.text.Length > 0 ? f.text : L.T("empty", "leer")); break;
                case InputField f: parts.Add(f.text.Length > 0 ? f.text : L.T("empty", "leer")); break;
                case StarIcons s: parts.Add(StarText(s)); break;
            }
            ButtonAnimator a = i.Go.GetComponent<ButtonAnimator>() ?? i.Go.GetComponentInChildren<ButtonAnimator>(false);
            PanelItemToggleButton p = i.Go.GetComponentInChildren<PanelItemToggleButton>(false);
            if (p != null && p.IsDown) parts.Add(L.T("selected", "ausgewählt"));
            else if (a != null && a.CurrentState == ButtonAnimator.State.Selected) parts.Add(L.T("selected", "ausgewählt"));
            if ((c is Selectable x && !x.IsInteractable()) || (a != null && a.CurrentState == ButtonAnimator.State.Unselectable)) parts.Add(L.T("unavailable", "nicht verfügbar"));
            return Announcer.Join(parts.ToArray());
        }

        private static string Role(UiItem i)
        {
            switch (i.Control)
            {
                case null: return "";
                case Toggle _: return L.T("check box", "Kontrollkästchen");
                case Slider _: return L.T("slider", "Schieberegler");
                case TMP_Dropdown _: case Dropdown _: return L.T("choice", "Auswahl");
                case TMP_InputField _: case InputField _: return L.T("edit", "Eingabefeld");
                case ColumnSortButton _: return L.T("sort button", "Sortierschalter");
                default: return i.IsRow ? "" : L.T("button", "Schalter");
            }
        }

        private static string Label(UiItem i)
        {
            if ((i.Control is TMP_InputField || i.Control is InputField) && i.Go.GetComponentInParent<InspectorMenu>() != null) return L.T("Name", "Name");
            string known = KnownNumber(i);
            if (known != null) return known + ": " + i.Text;
            if (i.Text.Any(char.IsLetter)) return i.Text;
            if (i.Text.Any(char.IsDigit))
            {
                // A bare number next to an icon: say what it is.
                string what = i.Go == null || i.IsRow ? "" : StaticTip(i.Go);
                if (what.Length == 0 && i.Go != null && !i.IsRow) what = Pretty(Regex.Replace(i.Go.name, "(?i)text|label|value|TMP|TextMeshPro", ""));
                return what.Length > 0 && what.Length < 40 ? what + ": " + i.Text : i.Text;
            }
            string tip = i.Go != null ? Tip(i.Go) : "";
            if (tip.Length > 0) return Announcer.Join(i.Describe?.Invoke(), tip);
            // Settings rows keep the caption next to the control.
            if (i.Control is Toggle || i.Control is Slider || i.Control is TMP_Dropdown || i.Control is Dropdown || i.Control is TMP_InputField || i.Control is InputField)
            {
                string caption = Caption(i.Go.transform);
                if (caption.Length > 0) return caption;
            }
            return Announcer.Join(i.Describe?.Invoke(), i.Go != null ? Pretty(i.Go.name) : "");
        }

        private static string HireHint(UiItem i)
        {
            bool applicant = i.IsRow && i.Go != null && i.Go.GetComponent<RibbonHireRow>()?.JobApplicant != null && State(i).Length > 0;
            return applicant ? L.T("press Enter again to hire", "noch einmal Eingabe stellt ein") : "";
        }

        /// <summary>Numbers whose object names or placeholder tooltips say nothing useful.</summary>
        private static string KnownNumber(UiItem i)
        {
            if (i.Go == null || i.IsRow || !i.Text.Any(char.IsDigit) || i.Text.Any(char.IsLetter)) return null;
            if (i.Go.name == "Balance Row") return L.T("Balance", "Kontostand");
            if (i.Go.name == "Employeed Count") return L.T("Employed", "Angestellt");
            if (i.Go.name == "TextMeshPro Text" && i.Go.GetComponentInParent<TimeAndStatsMenu>() != null) return "Kudosh";
            return null;
        }

        private static string Caption(Transform t)
        {
            for (int up = 0; up < 3 && t.parent != null; up++, t = t.parent)
                foreach (TMP_Text x in t.parent.GetComponentsInChildren<TMP_Text>(false))
                    if (!x.transform.IsChildOf(t) && x.text.Length > 0 && x.GetComponentInParent<Selectable>() == null) return Speech.Clean(x.text);
            return "";
        }

        private static string Speakable(UiItem i, bool tip)
        {
            string label = Label(i);
            string text = Announcer.Join(label, i.IsRow ? "" : State(i), i.Activate != null ? "" : Role(i));
            if (tip && Plugin.ReadTooltips.Value && i.Go != null && i.Activate == null && !i.IsRow)
            {
                string t = Tip(i.Go);
                if (t.Length > 0 && !label.Contains(t) && !t.Equals(label)) text = Announcer.Join(text, t);
            }
            return text;
        }

        // ---- Navigation ------------------------------------------------------------------------------
        private static UiItem Current => _items.Count == 0 ? null : _items[Mathf.Clamp(_index, 0, _items.Count - 1)];
        private static UiItem CurrentCell => Current != null && Current.IsRow && _cell >= 0 && _cell < Current.Cells.Count ? Current.Cells[_cell] : null;
        private static UiItem Target => CurrentCell ?? Current;

        /// <summary>Settings show a caption before each control; the control already speaks it.</summary>
        private static List<UiItem> WithoutCaptions(List<UiItem> items)
        {
            var result = new List<UiItem>();
            for (int n = 0; n < items.Count; n++)
            {
                UiItem i = items[n], next = n + 1 < items.Count ? items[n + 1] : null;
                bool field = next != null && (next.Control is Toggle || next.Control is Slider || next.Control is TMP_Dropdown || next.Control is Dropdown);
                if (i.Control == null && !i.IsRow && field && i.Text.Length > 0 && Label(next) == i.Text) continue;
                // Empty button slots and placeholders.
                if (!i.IsRow && i.Activate == null && i.Go != null && !i.Text.Any(char.IsLetterOrDigit))
                {
                    string label = Label(i);
                    if (label.Length == 0 || Regex.IsMatch(label, @"^Holder ?\d*$")) continue;
                    if (i.Go.name == "Button" && i.Control is Selectable s && !s.IsInteractable() && Tip(i.Go).Length == 0) continue;
                }
                result.Add(i);
            }
            return result;
        }

        private static void Refresh()
        {
            GameObject go = Current?.Go, cell = CurrentCell?.Go;
            if (_panel == null) { _items = new List<UiItem>(); return; }
            if (_panel.Virtual != null) _items = _panel.Virtual();
            else
            {
                var skip = new HashSet<Transform>();
                foreach (UiPanel p in _panels) if (p != _panel && p.Root != null && p.Root != _panel.Root && p.Root.IsChildOf(_panel.Root)) skip.Add(p.Root);
                _items = WithoutCaptions(Collect(_panel.Root, false, false, skip).Items);
            }
            if (go != null)
            {
                int i = _items.FindIndex(x => x.Go == go);
                if (i >= 0) _index = i;
            }
            _index = _items.Count == 0 ? 0 : Mathf.Clamp(_index, 0, _items.Count - 1);
            if (Current == null || !Current.IsRow) _cell = -1;
            else if (cell != null) _cell = Current.Cells.FindIndex(x => x.Go == cell);
        }

        private static void Focus(bool interrupt = true, string prefix = "")
        {
            UiItem i = Current;
            if (i == null) { Speech.Say(Announcer.Join(prefix, L.T("empty", "leer")), interrupt); return; }
            Hover(Target);
            ScrollTo(i);
            string position = (_index + 1) + "/" + _items.Count;
            Speech.Say(Announcer.Join(prefix, Speakable(Target, true), _cell >= 0 ? "" : position), interrupt);
        }

        private static PointerEventData Pointer(GameObject go, PointerEventData.InputButton button)
        {
            Vector2 pos = go.transform is RectTransform ? ScreenRect(go.transform).center : Vector2.zero;
            return new PointerEventData(EventSystem.current)
            {
                button = button, position = pos, pressPosition = pos, pointerEnter = go, pointerPress = go, rawPointerPress = go, clickCount = 1, eligibleForClick = true,
                pointerCurrentRaycast = new RaycastResult { gameObject = go, screenPosition = pos }, pointerPressRaycast = new RaycastResult { gameObject = go, screenPosition = pos }
            };
        }

        private static void Hover(UiItem i)
        {
            GameObject go = i != null && i.Activate == null && i.Control != null ? i.Go : null;
            if (go == _hover) return;
            if (_hover != null) ExecuteEvents.Execute(_hover, Pointer(_hover, PointerEventData.InputButton.Left), ExecuteEvents.pointerExitHandler);
            _hover = go;
            if (go != null) ExecuteEvents.Execute(go, Pointer(go, PointerEventData.InputButton.Left), ExecuteEvents.pointerEnterHandler);
        }

        private static void ScrollTo(UiItem i)
        {
            if (i.Go == null || i.Activate != null) return;
            ScrollRect s = i.Go.GetComponentInParent<ScrollRect>();
            if (s == null || s.content == null) return;
            RectTransform view = s.viewport != null ? s.viewport : (RectTransform)s.transform;
            Rect v = ScreenRect(view), r = ScreenRect(i.Go.transform), c = ScreenRect(s.content);
            if (s.vertical && c.height > v.height && (r.yMin < v.yMin || r.yMax > v.yMax))
                s.verticalNormalizedPosition = Mathf.Clamp01((r.center.y - c.yMin - v.height / 2) / (c.height - v.height));
            if (s.horizontal && c.width > v.width && (r.xMin < v.xMin || r.xMax > v.xMax))
                s.horizontalNormalizedPosition = Mathf.Clamp01((r.center.x - c.xMin - v.width / 2) / (c.width - v.width));
        }

        private static void Click(UiItem i, PointerEventData.InputButton button)
        {
            if (i.Activate != null) { i.Activate(); return; }
            RibbonHireRow hire = i.IsRow && i.Go != null ? i.Go.GetComponent<RibbonHireRow>() : null;
            if (hire != null && hire.JobApplicant != null && State(i).Length > 0)
            {
                // Second Enter on the chosen applicant presses the Hire button of the details pane.
                Refresh();
                UiItem h = _items.LastOrDefault(x => x.Control is DynamicButton && x.Go.name == "Hire Button");
                if (h != null) { Click(h, button); return; }
            }
            if (i.IsRow && i.Control == null)
            {
                UiItem first = i.Cells.FirstOrDefault(c => c.Control != null && !(c.Control is Slider) && !(c.Control is StarIcons));
                if (first == null) { Speech.Say(L.T("Nothing to activate", "Nichts zu aktivieren")); return; }
                i = first;
            }
            if (i.Control == null)
            {
                // Plain text inside something clickable, e.g. a notification.
                GameObject h = ExecuteEvents.GetEventHandler<IPointerClickHandler>(i.Go) ?? ExecuteEvents.GetEventHandler<IPointerDownHandler>(i.Go);
                if (h == null || _panel?.Root == null || h.transform == _panel.Root || !h.transform.IsChildOf(_panel.Root) || h.GetComponent<ScrollRect>() != null) { Speech.Say(L.T("Not a button", "Kein Schalter")); return; }
                i = new UiItem { Go = h, Control = FindControl(h) };
                if (i.Control == null) return;
            }
            if (i.Control is Selectable s && !s.IsInteractable())
            {
                Speech.Say(Announcer.Join(L.T("Unavailable", "Nicht verfügbar"), Tip(i.Go)));
                return;
            }
            if (i.Control is TMP_InputField || i.Control is InputField) { StartEdit(i.Control); return; }
            if (i.Control is TMP_Dropdown || i.Control is Dropdown) { Speech.Say(L.T("Use left and right to change", "Mit links und rechts ändern")); return; }
            GameObject go = i.Go;
            if (i.Control is StarIcons star && star._promoteStar != null) { PointerEventData d = Pointer(go, button); d.pointerEnter = star._promoteStar.gameObject; ExecuteEvents.Execute(go, d, ExecuteEvents.pointerDownHandler); }
            else
            {
                PointerEventData data = Pointer(go, button);
                ExecuteEvents.Execute(go, data, ExecuteEvents.pointerDownHandler);
                if (go != null) ExecuteEvents.Execute(go, data, ExecuteEvents.pointerUpHandler);
                if (go != null) ExecuteEvents.Execute(go, data, ExecuteEvents.pointerClickHandler);
            }
            _recheckText = null;
            _recheckAt = Time.unscaledTime + 0.3f;
        }

        private static bool Adjust(UiItem i, int dir)
        {
            switch (i?.Control)
            {
                case Slider s when s.IsInteractable():
                    s.value += dir * (s.wholeNumbers ? Mathf.Max(1f, Mathf.Round((s.maxValue - s.minValue) / 50f)) : (s.maxValue - s.minValue) / 20f);
                    break;
                case TMP_Dropdown d when d.IsInteractable(): d.value = Mathf.Clamp(d.value + dir, 0, d.options.Count - 1); break;
                case Dropdown d when d.IsInteractable(): d.value = Mathf.Clamp(d.value + dir, 0, d.options.Count - 1); break;
                case Toggle t when t.IsInteractable(): t.isOn = dir > 0; break;
                default: return false;
            }
            Speech.Say(State(i));
            return true;
        }

        // ---- Text fields -------------------------------------------------------------------------------
        private static void StartEdit(Component field)
        {
            _field = field;
            EditingText = true;
            if (field is TMP_InputField t) { t.Select(); t.ActivateInputField(); }
            else if (field is InputField u) { u.Select(); u.ActivateInputField(); }
            Speech.Say(L.T("Editing. Type text, Enter to finish. ", "Bearbeiten. Text eingeben, Eingabe zum Beenden. ") + FieldText());
        }

        private static string FieldText() => _field is TMP_InputField t ? t.text : _field is InputField u ? u.text : "";

        private static void TickEdit()
        {
            bool focused = _field != null && _field.gameObject.activeInHierarchy;
            if (focused && (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.DownArrow))) Speech.Say(FieldText().Length > 0 ? FieldText() : L.T("empty", "leer"));
            if (focused && !Keys.Enter && !Keys.Down(KeyCode.Escape) && !Keys.Down(KeyCode.Tab)) return;
            VInput.EscapeConsumed = Time.frameCount;
            string text = FieldText();
            if (focused)
            {
                if (_field is TMP_InputField t) t.DeactivateInputField(); else if (_field is InputField u) u.DeactivateInputField();
                if (EventSystem.current != null && !EventSystem.current.alreadySelecting) EventSystem.current.SetSelectedGameObject(null);
            }
            EditingText = false;
            _field = null;
            Speech.Say(L.T("Done: ", "Fertig: ") + text);
        }

        // ---- Help list ----
        private static UiPanel _help;
        private static UiPanel _beforeHelp;
        private static bool _helpFromWorld;

        private static int _indexBeforeHelp, _cellBeforeHelp;

        public static void ShowHelp()
        {
            ShowList(Help.Lines().Select(t => new UiItem { Text = t, Activate = () => Speech.Say(t) }).ToList(), L.T("Help", "Hilfe"), L.T("Help. Up and down to read, Escape to close", "Hilfe. Hoch und runter zum Lesen, Escape zum Schließen"));
        }

        /// <summary>Start on the controller: everything that has no button of its own.</summary>
        public static void ShowCommands()
        {
            string name = L.T("Commands", "Befehle");
            ShowList(Help.Commands().Select(c => new UiItem { Text = c.Key, Activate = () => { CloseHelp(false); Pad.Queue(c.Value); } }).ToList(), name, name);
        }

        private static void ShowList(List<UiItem> lines, string name, string intro)
        {
            if (_help != null) { CloseHelp(); return; }
            _indexBeforeHelp = _index;
            _cellBeforeHelp = _cell;
            _helpFromWorld = !Active;
            _beforeHelp = _panel;
            _help = new UiPanel { Virtual = () => lines, Name = name, Key = -2 };
            Active = true;
            _announceAt = -1f;
            SetPanel(_help);
            Refresh();
            Focus(true, intro);
        }

        private static void CloseHelp(bool say = true)
        {
            _help = null;
            _panels = FindPanels();
            if (_helpFromWorld && Mod.LevelReady) { EnterWorld(say); return; }
            UiPanel before = _panels.FirstOrDefault(p => _beforeHelp != null && p.Id == _beforeHelp.Id);
            if (!say && before != null)
            {
                // The command speaks for itself; stay on the same item.
                SetPanel(before);
                _index = _indexBeforeHelp;
                _cell = _cellBeforeHelp;
                Refresh();
                return;
            }
            SetPanel(before ?? TopWindow() ?? _panels.FirstOrDefault());
            AnnouncePanel(0f);
        }

        // ---- Modes ---------------------------------------------------------------------------------------
        public static void Toggle()
        {
            if (_help != null) { CloseHelp(); return; }
            if (Active && Mod.LevelReady) { EnterWorld(true); return; }
            if (Active) return;
            Active = true;
            _browsing = true;
            _panels = FindPanels();
            // Prefer an open window, otherwise the main toolbar.
            SetPanel(TopWindow() ?? _panels.FirstOrDefault(p => p.Menu is HubMenu) ?? _panels.FirstOrDefault());
            AnnouncePanel(0f);
        }

        public static void EnterWorld(bool say)
        {
            if (!Mod.LevelReady) return;
            Hover(null);
            bool was = Active;
            Active = false;
            _browsing = false;
            _panel = null;
            _announceAt = -1f;
            _recheckAt = -1f;
            if (say && was) World.OnEnter();
        }

        /// <summary>Opens a panel by menu type, used by hotkeys and when a build tool is put away.</summary>
        public static bool FocusMenu<T>() where T : MenuBase
        {
            _panels = FindPanels();
            UiPanel p = _panels.LastOrDefault(x => x.Menu is T);
            if (p == null) return false;
            Active = true;
            _browsing = p.Passive;
            SetPanel(p);
            AnnouncePanel(0.05f);
            return true;
        }

        private static void SetPanel(UiPanel p)
        {
            _panel = p;
            _index = 0;
            _cell = -1;
            _items = new List<UiItem>();
        }

        private static UiPanel TopWindow()
        {
            UiPanel best = null;
            int order = -1;
            foreach (UiPanel p in _panels)
            {
                if (p.Passive || p.Virtual != null) continue;
                int o = OpenOrder.IndexOf(p.Id);
                if (o > order) { order = o; best = p; }
            }
            return best;
        }

        private static int _lastCount, _announceTries;
        private static bool _touched;     // the user moved before the window was announced

        private static void AnnouncePanel(float delay, bool queued = false) { _lastCount = -1; _announceTries = 0; _touched = false; _announceAt = Time.unscaledTime + delay; _announceQueued = queued; }

        private static void SpeakPanel()
        {
            Refresh();
            if (_panel == null) return;
            // Windows slide in and fill up over several frames; wait until the content is stable.
            if (_items.Count != _lastCount && _announceTries++ < 12) { _lastCount = _items.Count; _announceAt = Time.unscaledTime + 0.15f; return; }
            if (!_touched) { _index = 0; _cell = -1; }
            // Read leading text of a window, then the first control.
            string intro = "";
            if (!_panel.Passive && _panel.Virtual == null)
            {
                int first = _items.FindIndex(i => i.Control != null || i.IsRow);
                int data = _items.FindIndex(i => i.IsRow && i.Go.GetComponentInParent<Table>() != null);
                if (data >= 0 && !(_panel.Menu is RibbonMenu)) first = _index = data;
                else if (first > 0 && first <= 12)
                {
                    intro = Announcer.Join(_items.Take(first).Select(i => i.Text).Where(t => t != _panel.Name).ToArray());
                    _index = first;
                }
            }
            if (_panel.Menu is InboxMenu)
            {
                UiItem body = _items.Where(i => i.Control == null && !i.IsRow).OrderByDescending(i => i.Text.Length).FirstOrDefault();
                if (body != null) intro = Announcer.Join(intro, body.Text);
            }
            Focus(!_announceQueued, Announcer.Join(_panel.Name, intro));
        }

        private static void Poll()
        {
            if (_help != null) return;
            _panels = FindPanels();
            UiPanel opened = null;
            var ids = new HashSet<int>();
            foreach (UiPanel p in _panels)
            {
                ids.Add(p.Id);
                if (Known.Add(p.Id))
                {
                    OpenOrder.Remove(p.Id);
                    OpenOrder.Add(p.Id);
                    if (!p.Passive) opened = p;
                }
            }
            Known.RemoveWhere(id => !ids.Contains(id));
            OpenOrder.RemoveAll(id => !ids.Contains(id));

            if (opened != null && !(Mod.LevelReady && World.ToolActive && !(opened.Menu is NotificationMessageUI) && opened.Menu != null))
            {
                bool wasMap = opened.Virtual != null;
                Active = true;
                _browsing = false;
                SetPanel(opened);
                AnnouncePanel(wasMap ? 0.6f : 0.35f, true);
                return;
            }
            if (!Active) return;
            if (_panel != null && _panels.Any(p => p.Id == _panel.Id)) { _panel = _panels.First(p => p.Id == _panel.Id); return; }

            // The focused panel went away.
            bool had = _panel != null;
            UiPanel next = TopWindow();
            if (next == null && Mod.LevelReady) { EnterWorld(had); return; }
            next = next ?? _panels.FirstOrDefault(p => p.Virtual != null) ?? _panels.FirstOrDefault();
            if (next == null) { _panel = null; return; }
            SetPanel(next);
            AnnouncePanel(0.2f, true);
        }

        public static void Tick()
        {
            TickStart();
            if (Time.unscaledTime >= _nextPoll) { _nextPoll = Time.unscaledTime + 0.1f; Poll(); }
            if (BindingKey) return;
            if (EditingText) { TickEdit(); return; }
            // Rename buttons put the cursor into a text field themselves.
            GameObject focus = Mod.Enabled && EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focus != null)
            {
                TMP_InputField t = focus.GetComponent<TMP_InputField>();
                InputField u = focus.GetComponent<InputField>();
                if (t != null && t.isFocused || u != null && u.isFocused) { StartEdit(t != null ? (Component)t : u); return; }
            }
            if (!Active && _help == null) { EscapeFromWorld(); return; }
            if (_waitStart || _panel == null) return;

            if (_announceAt >= 0f && Time.unscaledTime >= _announceAt) { _announceAt = -1f; SpeakPanel(); }
            if (_recheckAt >= 0f && Time.unscaledTime >= _recheckAt)
            {
                _recheckAt = -1f;
                if (_panel.Alive && _announceAt < 0f)
                {
                    GameObject before = Target?.Go;
                    Refresh();
                    if (Target != null) Speech.Say(Target.Go == before ? Announcer.Join(Label(Target), State(Target), HireHint(Target)) : Speakable(Target, false), false);
                }
            }
            HandleKeys();
        }

        private static void TickStart()
        {
            bool wait = Mod.OpeningVisible && Mod.App.OpeningScreen._onPressAScreen && !Mod.App.MessageBox.IsVisible && !Mod.Loading;
            if (wait && !_waitStart) Speech.Say(L.T("Two Point Hospital. Press Enter to start.", "Two Point Hospital. Eingabe drücken, um zu starten."), false);
            if (!wait && _waitStart) Known.Clear();
            _waitStart = wait;
            if (wait && (Keys.Enter || Keys.Down(KeyCode.Space))) VInput.Button(74);
        }

        private static void HandleKeys()
        {
            if (Keys.Down(KeyCode.Escape)) { Escape(); return; }
            if (Keys.Repeat(KeyCode.DownArrow)) Move(1);
            else if (Keys.Repeat(KeyCode.UpArrow)) Move(-1);
            else if (Keys.Repeat(KeyCode.PageDown)) Move(10);
            else if (Keys.Repeat(KeyCode.PageUp)) Move(-10);
            else if (Keys.Down(KeyCode.Home)) { Refresh(); _index = 0; _cell = -1; Focus(); }
            else if (Keys.Down(KeyCode.End)) { Refresh(); _index = Mathf.Max(0, _items.Count - 1); _cell = -1; Focus(); }
            else if (Keys.Repeat(KeyCode.RightArrow)) Side(1);
            else if (Keys.Repeat(KeyCode.LeftArrow)) Side(-1);
            else if (Keys.Down(KeyCode.Tab)) NextPanel(Keys.Shift ? -1 : 1);
            else if (Keys.Enter)
            {
                Refresh();
                if (Target != null) Click(Target, Keys.Shift ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left);
            }
            else if (Keys.Down(KeyCode.Space))
            {
                Refresh();
                if (Keys.Ctrl) { if (Target != null) Speech.Say(Speakable(Target, true)); }
                else if (Target?.Control is Toggle) Click(Target, PointerEventData.InputButton.Left);
                else if (Mod.LevelReady) World.TogglePause();
            }
            else if (!Keys.Ctrl && !Keys.Alt) Letters();
        }

        private static void Move(int d)
        {
            _touched = true;
            Refresh();
            _cell = -1;
            int n = Mathf.Clamp(_index + d, 0, Mathf.Max(0, _items.Count - 1));
            if (n == _index && _items.Count > 0) { Focus(true, d > 0 ? L.T("End", "Ende") : L.T("Start", "Anfang")); return; }
            _index = n;
            Focus();
        }

        private static void Side(int d)
        {
            Refresh();
            UiItem i = Current;
            if (i == null) return;
            if (!i.IsRow || Keys.Shift)
            {
                UiItem target = Target;
                if (Keys.Shift && _cell < 0 && i.IsRow) target = i.Cells.FirstOrDefault(c => c.Control is Slider || c.Control is TMP_Dropdown || c.Control is Dropdown) ?? target;
                if (!Adjust(target, d)) Focus();
                return;
            }
            if (i.Cells.Count == 0) { Focus(); return; }
            _cell = Mathf.Clamp(_cell + d, 0, i.Cells.Count - 1);
            Focus();
        }

        private static void NextPanel(int d)
        {
            _panels = FindPanels();
            var usable = _panels.Where(p => p.Virtual != null || HasContent(p)).ToList();
            if (usable.Count == 0) return;
            int i = usable.FindIndex(p => p.Id == _panel.Id);
            i = ((i + d) % usable.Count + usable.Count) % usable.Count;
            SetPanel(usable[i]);
            Refresh();
            Focus(true, _panel.Name);
        }

        private static bool HasContent(UiPanel p)
        {
            var skip = new HashSet<Transform>();
            foreach (UiPanel o in _panels) if (o != p && o.Root != null && o.Root != p.Root && o.Root.IsChildOf(p.Root)) skip.Add(o.Root);
            return Collect(p.Root, false, false, skip).Items.Count > 0;
        }

        private static void Letters()
        {
            for (KeyCode k = KeyCode.A; k <= KeyCode.Z; k++)
            {
                if (!Keys.Down(k)) continue;
                char c = (char)('a' + (k - KeyCode.A));
                Refresh();
                for (int n = 1; n <= _items.Count; n++)
                {
                    int i = (_index + n) % _items.Count;
                    string t = _items[i].Text.Length > 0 ? _items[i].Text : Label(_items[i]);
                    if (t.Length > 0 && char.ToLowerInvariant(t[0]) == c) { _index = i; _cell = -1; Focus(); return; }
                }
                Speech.Say(L.T("No item with ", "Kein Eintrag mit ") + c);
                return;
            }
        }

        private static void Escape()
        {
            App app = Mod.App;
            if (_help != null) { VInput.EscapeConsumed = Time.frameCount; CloseHelp(); return; }
            if (Shown(app.MessageBox))
            {
                VInput.EscapeConsumed = Time.frameCount;
                Button b = app.MessageBox._cancelButton.gameObject.activeInHierarchy ? app.MessageBox._cancelButton : app.MessageBox._acknowledgeButton;
                b.onClick.Invoke();
                return;
            }
            PreferencesScreen prefs = app.PreferencesScreen;
            if (Shown(prefs))
            {
                VInput.EscapeConsumed = Time.frameCount;
                if (Shown(prefs._undoResolutionChangesButton)) prefs._undoResolutionChangesButton.onClick.Invoke();
                else if (Shown(prefs._playlistBackButton)) prefs._playlistBackButton.onClick.Invoke();
                else prefs._closeButton.onClick.Invoke();
                return;
            }
            if (Mod.OpeningVisible)
            {
                Refresh();
                Button close = _panel.Root.GetComponentsInChildren<Button>(false).FirstOrDefault(b => Regex.IsMatch(b.name, "close|back|cancel", RegexOptions.IgnoreCase));
                DynamicButton close2 = _panel.Root.GetComponentsInChildren<DynamicButton>(false).FirstOrDefault(b => Regex.IsMatch(b.name, "close|back|cancel", RegexOptions.IgnoreCase));
                if (close != null) { VInput.EscapeConsumed = Time.frameCount; close.onClick.Invoke(); }
                else if (close2 != null) { VInput.EscapeConsumed = Time.frameCount; close2.onPrimaryDown.Invoke(); }
                return;
            }
            if (Mod.LevelReady && (_panel.Passive || _browsing))
            {
                VInput.EscapeConsumed = Time.frameCount;
                EnterWorld(true);
                return;
            }
            CloseMenu(_panel.Menu);
        }

        /// <summary>Closes exactly this menu. Menus with their own Escape support do it through the patched InputManager.</summary>
        private static bool CloseMenu(MenuBase m)
        {
            if (m == null || m is PauseMenu) return false;
            if (m is NotificationMessageUI n && n._message != null)
            {
                // The game would also close the menu below the message.
                VInput.EscapeConsumed = Time.frameCount;
                n.CloseMessage(n._message.Definition.DefaultChoice);
                return true;
            }
            if (m.AllowEscapeCloseMenu) return false;
            DynamicButton b = m is InspectorMenu i ? i._closeButton : m._closeMenuButton;
            if (b == null || !b.gameObject.activeInHierarchy) b = m.GetComponentsInChildren<DynamicButton>(false).FirstOrDefault(x => Regex.IsMatch(x.name, "^close ?button", RegexOptions.IgnoreCase));
            if (b == null) return false;
            VInput.EscapeConsumed = Time.frameCount;
            b.onPrimaryDown.Invoke();
            return true;
        }

        /// <summary>Escape in the hospital view closes a menu that was left open with F6 before it opens the pause menu.</summary>
        private static void EscapeFromWorld()
        {
            if (!Mod.LevelReady || World.ToolActive || !Keys.Down(KeyCode.Escape)) return;
            MenuBase m = FindPanels().LastOrDefault(p => !p.Passive && p.Menu != null)?.Menu;
            if (m == null || m is PauseMenu) return;
            if (CloseMenu(m) || m.AllowEscapeCloseMenu) Speech.Say(L.T("Closed ", "Geschlossen: ") + PanelName(m, m.GetType().Name));
        }

        public static void Dump()
        {
            Plugin.Log.LogInfo("DUMP active=" + Active + " panel=" + (_panel?.Name ?? "none") + " mode=" + World.ModeName);
            foreach (UiPanel p in FindPanels())
            {
                List<UiItem> items;
                if (p.Virtual != null) items = p.Virtual();
                else items = WithoutCaptions(Collect(p.Root, false, false, null).Items);
                Plugin.Log.LogInfo("  PANEL " + p.Name + " [" + (p.Menu != null ? p.Menu.GetType().Name : "-") + "] passive=" + p.Passive + " items=" + items.Count);
                foreach (UiItem i in items.Take(60))
                    Plugin.Log.LogInfo("    " + (i.IsRow ? "ROW(" + i.Cells.Count + ") " : "") + Speakable(i, false) + "  <" + i.Go.name + ">");
            }
        }
    }
}
