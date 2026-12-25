using System.Collections.Generic;
using TH20;
using UnityEngine;

namespace TphAccess
{
    /// <summary>F1 opens these lines as a list that is read with the arrow keys.</summary>
    public static class Help
    {
        private static void Add(List<string> l, string en, string de) { l.Add(L.T(en, de)); }

        public static List<string> Lines()
        {
            var l = new List<string>();
            if (Ui.Active)
            {
                Add(l, "Up and Down: previous and next item", "Hoch und Runter: voriger und nächster Eintrag");
                Add(l, "Enter: activate. Shift Enter: right click", "Eingabe: aktivieren. Umschalt Eingabe: Rechtsklick");
                Add(l, "Left and Right: move through the parts of a row, or change a slider or choice", "Links und Rechts: durch die Teile einer Zeile gehen oder Regler und Auswahl ändern");
                Add(l, "Shift Left and Shift Right: change a slider inside a row", "Umschalt Links und Rechts: Regler innerhalb einer Zeile ändern");
                Add(l, "Tab and Shift Tab: next and previous panel", "Tab und Umschalt Tab: nächster und voriger Bereich");
                Add(l, "Home, End, Page Up, Page Down: jump in the list", "Pos1, Ende, Bild hoch, Bild runter: in der Liste springen");
                Add(l, "Letters: jump to the next item starting with that letter", "Buchstaben: zum nächsten Eintrag mit diesem Buchstaben");
                Add(l, "Control Space: read the item again with its tooltip", "Strg Leertaste: Eintrag mit Hinweis erneut lesen");
                Add(l, "Escape: close the menu", "Escape: Menü schließen");
            }
            else switch (World.Mode)
            {
                case CursorRoomBuild _:
                    Add(l, "F: find a free place. Shift F: build the smallest room there", "F: freien Platz suchen. Umschalt F: dort den kleinsten Raum bauen");
                    Add(l, "Arrow keys: move. Enter: set the first corner, then Enter again on the opposite corner", "Pfeiltasten: bewegen. Eingabe: erste Ecke setzen, dann Eingabe an der gegenüberliegenden Ecke");
                    Add(l, "K: read size, cost and what is missing", "K: Größe, Kosten und Fehlendes lesen");
                    Add(l, "Control Enter: finish the room", "Strg Eingabe: Raum abschließen");
                    Add(l, "I: open the list of items for this room", "I: Gegenstände für diesen Raum öffnen");
                    Add(l, "Enter on an item: pick it up. Delete: remove it", "Eingabe auf einem Gegenstand: aufheben. Entfernen: entfernen");
                    Add(l, "X: switch between adding and removing tiles", "X: zwischen Felder hinzufügen und entfernen wechseln");
                    Add(l, "M: move the whole room", "M: ganzen Raum verschieben");
                    Add(l, "Escape: cancel", "Escape: abbrechen");
                    break;
                case CursorRoomItem _:
                    Add(l, "F: find the nearest place where it fits", "F: nächsten passenden Platz suchen");
                    Add(l, "Enter: place it", "Eingabe: platzieren");
                    Add(l, "Arrow keys: move one tile. Control arrows: small steps", "Pfeiltasten: ein Feld bewegen. Strg Pfeile: kleine Schritte");
                    Add(l, "R and Shift R: rotate", "R und Umschalt R: drehen");
                    Add(l, "K: read whether it fits here, and why not", "K: lesen, ob es hier passt und warum nicht");
                    Add(l, "Control Enter: finish the room", "Strg Eingabe: Raum abschließen");
                    Add(l, "Escape: put the item away", "Escape: Gegenstand weglegen");
                    break;
                case CursorRoomMove _:
                    Add(l, "Arrow keys: move. R: rotate. Enter: place. Escape: cancel", "Pfeiltasten: bewegen. R: drehen. Eingabe: platzieren. Escape: abbrechen");
                    break;
                case CursorStaffHeld _:
                    Add(l, "Page Up and Page Down: jump between rooms. Arrow keys: move", "Bild hoch und runter: zwischen Räumen springen. Pfeiltasten: bewegen");
                    Add(l, "Enter: put the staff member down here", "Eingabe: Mitarbeiter hier absetzen");
                    Add(l, "Escape: cancel", "Escape: abbrechen");
                    break;
                case CursorMovePatientToQueue _:
                    Add(l, "Go to a room of the same type and press Enter. Escape: cancel", "Zu einem gleichartigen Raum gehen und Eingabe drücken. Escape: abbrechen");
                    break;
                case CursorVaccinate _:
                    Add(l, "Page Up and Page Down: go through people. Enter: vaccinate. Escape: stop", "Bild hoch und runter: durch Personen gehen. Eingabe: impfen. Escape: beenden");
                    break;
                default:
                    Add(l, "B: build a room", "B: Raum bauen");
                    Add(l, "I: buy an item, for example the reception desk", "I: Gegenstand kaufen, zum Beispiel den Empfangstresen");
                    Add(l, "H: hire staff", "H: Personal einstellen");
                    Add(l, "F3: read the current objectives", "F3: aktuelle Ziele lesen");
                    Add(l, "F2: read money, date, reputation and people", "F2: Geld, Datum, Ruf und Personen lesen");
                    Add(l, "Arrow keys: move one tile. Control arrows: five tiles. Shift arrows: to the next room or object", "Pfeiltasten: ein Feld. Strg Pfeile: fünf Felder. Umschalt Pfeile: bis zum nächsten Raum oder Objekt");
                    Add(l, "Page Down and Page Up: go through rooms, staff, patients and so on. The cursor stays where it is. With Control: change the category", "Bild runter und hoch: durch Räume, Personal, Patienten und so weiter gehen. Der Cursor bleibt stehen. Mit Strg: Kategorie wechseln");
                    Add(l, "Home: move the cursor to the object chosen with Page Up or Page Down. Otherwise, or pressed again: back to the entrance", "Pos1: Cursor zum mit Bild hoch oder runter gewählten Objekt bewegen. Sonst oder beim zweiten Drücken: zurück zum Eingang");
                    Add(l, "Enter: open what is under the cursor. Tab: next thing on this tile", "Eingabe: öffnen, was unter dem Cursor ist. Tab: nächstes Objekt auf diesem Feld");
                    Add(l, "K: details. C: coordinates, walls and doors", "K: Details. C: Koordinaten, Wände und Türen");
                    Add(l, "G: pick up a staff member or item. Delete twice: sell an item. Delete on a room: sell it", "G: Mitarbeiter oder Gegenstand aufheben. Zweimal Entfernen: Gegenstand verkaufen. Entfernen auf einem Raum: Raum verkaufen");
                    Add(l, "S staff, P patients, L illnesses, O overview, N notifications", "S Personal, P Patienten, L Krankheiten, O Übersicht, N Benachrichtigungen");
                    Add(l, "Space: pause. Comma and period: slower and faster", "Leertaste: Pause. Komma und Punkt: langsamer und schneller");
                    Add(l, "V: turn and zoom the camera, only needed for the tutorial", "V: Kamera drehen und zoomen, nur für das Tutorial nötig");
                    Add(l, "Control S: save. Escape: pause menu", "Strg S: speichern. Escape: Pausenmenü");
                    break;
            }
            Add(l, "F6: switch between the hospital and all menu panels", "F6: zwischen Krankenhaus und allen Menübereichen wechseln");
            Add(l, "F4 and Shift F4: older and newer messages. F5: repeat", "F4 und Umschalt F4: ältere und neuere Meldungen. F5: wiederholen");
            Add(l, "Control F12: turn the mod off or on", "Strg F12: Mod aus- oder einschalten");
            if (Pad.Connected) ControllerLines(l);
            return l;
        }

        private static void ControllerLines(List<string> l)
        {
            Add(l, "Controller, with Xbox button names. Start: list of commands", "Controller, mit den Tastennamen der Xbox. Start: Liste der Befehle");
            Add(l, "D-pad or left stick: arrow keys. A: Enter. B: Escape. View: switch between hospital and menus", "Steuerkreuz oder linker Stick: Pfeiltasten. A: Eingabe. B: Escape. Ansicht-Taste: zwischen Krankenhaus und Menüs wechseln");
            Add(l, "Left trigger and X: repeat. Right trigger with left or right bumper: older or newer message", "Linker Trigger und X: wiederholen. Rechter Trigger mit linker oder rechter Schultertaste: ältere oder neuere Meldung");
            if (Ui.Active)
            {
                Add(l, "Bumpers: previous and next panel. X: read the item again. Y: pause, or switch a checkbox", "Schultertasten: voriger und nächster Bereich. X: Eintrag erneut lesen. Y: Pause oder Kontrollkästchen umschalten");
                Add(l, "Right stick up and down: jump ten items. Right stick left and right: change a slider inside a row", "Rechter Stick hoch und runter: zehn Einträge springen. Rechter Stick links und rechts: Regler innerhalb einer Zeile ändern");
                Add(l, "Press left stick: first item. Press right stick: last item. Right trigger and A: right click", "Linken Stick drücken: erster Eintrag. Rechten Stick drücken: letzter Eintrag. Rechter Trigger und A: Rechtsklick");
                return;
            }
            Add(l, "Right stick up: pause. Left and right: slower and faster. Down: money, date and people. Press right stick: coordinates", "Rechter Stick hoch: Pause. Links und rechts: langsamer und schneller. Runter: Geld, Datum und Personen. Rechten Stick drücken: Koordinaten");
            switch (World.Mode)
            {
                case CursorRoomBuild _:
                    Add(l, "Y: find a free place. Right trigger and Y: build the smallest room there. Left trigger and Y: items for this room", "Y: freien Platz suchen. Rechter Trigger und Y: dort den kleinsten Raum bauen. Linker Trigger und Y: Gegenstände für diesen Raum");
                    Add(l, "X: room status. Right trigger and X: remove an item. Left trigger and A: finish the room", "X: Stand des Raums. Rechter Trigger und X: Gegenstand entfernen. Linker Trigger und A: Raum abschließen");
                    break;
                case CursorRoomItem _:
                    Add(l, "Y: find a place. Bumpers: rotate. X: does it fit. Left trigger with D-pad: small steps. Left trigger and A: finish the room", "Y: Platz suchen. Schultertasten: drehen. X: passt es. Linker Trigger mit Steuerkreuz: kleine Schritte. Linker Trigger und A: Raum abschließen");
                    break;
                case CursorRoomMove _:
                    Add(l, "Bumpers: rotate. X: room status", "Schultertasten: drehen. X: Stand des Raums");
                    break;
                default:
                    Add(l, "Left trigger with D-pad: five tiles. Right trigger with D-pad: to the next room or object", "Linker Trigger mit Steuerkreuz: fünf Felder. Rechter Trigger mit Steuerkreuz: bis zum nächsten Raum oder Objekt");
                    Add(l, "Bumpers: go through objects. With left trigger: change the category. Press left stick: move the cursor to the chosen object, or to the entrance", "Schultertasten: durch Objekte gehen. Mit linkem Trigger: Kategorie wechseln. Linken Stick drücken: Cursor zum gewählten Objekt bewegen oder zum Eingang");
                    Add(l, "X: details. Y: next thing on this tile. Right trigger and X: pick up. Right trigger and Y: sell. Left trigger and Y: objectives", "X: Details. Y: nächstes Objekt auf diesem Feld. Rechter Trigger und X: aufheben. Rechter Trigger und Y: verkaufen. Linker Trigger und Y: Ziele");
                    break;
            }
        }

        // ---- Command list of the controller ----------------------------------------------------------
        private static void Cmd(List<KeyValuePair<string, KeyCode[]>> l, string en, string de, params KeyCode[] keys) { l.Add(new KeyValuePair<string, KeyCode[]>(L.T(en, de), keys)); }

        /// <summary>What can be done right now, with the keys that do it.</summary>
        public static List<KeyValuePair<string, KeyCode[]>> Commands()
        {
            var l = new List<KeyValuePair<string, KeyCode[]>>();
            if (Mod.WorldMode)
                switch (World.Mode)
                {
                    case CursorRoomBuild _:
                        Cmd(l, "Items for this room", "Gegenstände für diesen Raum", KeyCode.I);
                        Cmd(l, "Finish the room", "Raum abschließen", KeyCode.LeftControl, KeyCode.Return);
                        Cmd(l, "Find a free place", "Freien Platz suchen", KeyCode.F);
                        Cmd(l, "Build the smallest room at a free place", "Kleinsten Raum an einem freien Platz bauen", KeyCode.LeftShift, KeyCode.F);
                        Cmd(l, "Switch between adding and removing tiles", "Zwischen Felder hinzufügen und entfernen wechseln", KeyCode.X);
                        Cmd(l, "Move the whole room", "Ganzen Raum verschieben", KeyCode.M);
                        Cmd(l, "Remove the item here", "Gegenstand hier entfernen", KeyCode.Delete);
                        break;
                    case CursorRoomItem _:
                        Cmd(l, "Find a place", "Platz suchen", KeyCode.F);
                        Cmd(l, "Finish the room", "Raum abschließen", KeyCode.LeftControl, KeyCode.Return);
                        Cmd(l, "Item list", "Gegenstandsliste", KeyCode.I);
                        break;
                    case CursorSelect _:
                        Cmd(l, "Build a room", "Raum bauen", KeyCode.B);
                        Cmd(l, "Buy an item", "Gegenstand kaufen", KeyCode.I);
                        Cmd(l, "Hire staff", "Personal einstellen", KeyCode.H);
                        Cmd(l, "Staff", "Personal", KeyCode.S);
                        Cmd(l, "Patients", "Patienten", KeyCode.P);
                        Cmd(l, "Illnesses", "Krankheiten", KeyCode.L);
                        Cmd(l, "Overview", "Übersicht", KeyCode.O);
                        Cmd(l, "Notifications", "Benachrichtigungen", KeyCode.N);
                        Cmd(l, "Pick up", "Aufheben", KeyCode.G);
                        Cmd(l, "Move the camera, for the tutorial", "Kamera bewegen, für das Tutorial", KeyCode.V);
                        break;
                }
            Cmd(l, "Objectives", "Ziele", KeyCode.F3);
            Cmd(l, "Money, date, reputation and people", "Geld, Datum, Ruf und Personen", KeyCode.F2);
            if (Mod.LevelReady) Cmd(l, "Save", "Speichern", KeyCode.LeftControl, KeyCode.S);
            if (Mod.WorldMode && World.Mode is CursorSelect) Cmd(l, "Pause menu", "Pausenmenü", KeyCode.Escape);
            Cmd(l, "Help", "Hilfe", KeyCode.F1);
            return l;
        }
    }
}
