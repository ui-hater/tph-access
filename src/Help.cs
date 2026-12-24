using System.Collections.Generic;
using TH20;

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
                    Add(l, "Page Down and Page Up: go through rooms, staff, patients and so on. With Control: change the category", "Bild runter und hoch: durch Räume, Personal, Patienten und so weiter gehen. Mit Strg: Kategorie wechseln");
                    Add(l, "Enter: open what is under the cursor. Tab: next thing on this tile", "Eingabe: öffnen, was unter dem Cursor ist. Tab: nächstes Objekt auf diesem Feld");
                    Add(l, "K: details. C: coordinates, walls and doors. Home: back to the entrance", "K: Details. C: Koordinaten, Wände und Türen. Pos1: zurück zum Eingang");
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
            return l;
        }
    }
}
