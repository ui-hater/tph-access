# Two Point Hospital Access

Makes Two Point Hospital playable with the keyboard or a controller, and NVDA. The mod speaks through NVDA (speech and braille). It speaks German if the game is set to German, otherwise English.

Press F1 anywhere in the game for a list of the keys that work right now. Read it with the arrow keys and close it with Escape.

## Install

1. Close the game.
2. Open the game folder. In Steam: Two Point Hospital, Properties, Installed Files, Browse.
3. Extract everything from the zip into that folder, so that `winhttp.dll` is next to `TPH.exe`.
4. Start NVDA, then start the game from Steam. You hear "Two Point Hospital Access loaded".

To update, do the same again and replace the files. Tested with game version 1.30.0 on Windows, Steam version.

## Keys everywhere

- F1: help list
- F2: money, date, speed, reputation, people
- F3: current objectives
- F4, Shift+F4: older, newer messages
- F5: repeat the last speech
- F6: switch between the hospital and the menu panels
- Ctrl+S: save
- Ctrl+F12: turn the mod off or on

## Menus

- Up, Down: previous, next item
- Enter: activate. Shift+Enter: right click
- Left, Right: parts of a row, or change a slider or choice
- Shift+Left, Shift+Right: change a slider inside a row
- Tab, Shift+Tab: next, previous panel
- Home, End, Page Up, Page Down, letters: jump
- Ctrl+Space: read the item again
- Escape: close

## Hospital

- B rooms, I items, H hire, S staff, P patients, L illnesses, O overview, N notifications
- Arrows: one tile. Ctrl+arrows: five tiles. Shift+arrows: to the next room or object
- Page Up, Page Down: go through objects. The cursor stays where it is. With Ctrl: change category (rooms, staff, patients, repairs, corridor items, entrances, plots, monobeasts)
- Home: move the cursor to the object chosen with Page Up or Page Down. Otherwise, or pressed again: entrance
- Enter: open. Tab: next thing on this tile. K: details. C: coordinates, walls, doors
- G: pick up staff or an item. Delete twice: sell
- Space: pause. Comma, Period: slower, faster
- V: moves the camera, only needed for the tutorial
- Escape: pause menu

## Controller

Xbox button names; PlayStation and Switch controllers use the buttons in the same places. Press F1 for the controller keys that work right now.

Everywhere:

- Start: command list with everything that has no button of its own (build, buy, hire, lists, save, help)
- D-pad or left stick: arrow keys. A: Enter. B: Escape
- View: switch between the hospital and the menu panels
- Left trigger + X: repeat the last speech. Right trigger + bumpers: older, newer messages

Menus:

- Bumpers: previous, next panel. X: read the item again. Y: pause, or switch a checkbox
- Right stick: up and down jump ten items, left and right change a slider inside a row
- Press left stick, right stick: first, last item. Right trigger + A: right click

Hospital:

- Bumpers: go through objects. With left trigger: change category
- Press left stick: move the cursor to the chosen object, otherwise to the entrance
- Left trigger + D-pad: five tiles. Right trigger + D-pad: to the next room or object
- X: details. Y: next thing on this tile. Left trigger + Y: objectives. Press right stick: coordinates
- Right trigger + X: pick up. Right trigger + Y twice: sell an item
- Right stick: up pause, down status, left slower, right faster

Building and placing:

- Y: find a place. Bumpers: rotate an item. X: what is missing, or does it fit
- Right trigger + Y: build the smallest room. Left trigger + Y: item list. Right trigger + X: remove an item
- Left trigger + D-pad: small steps with an item. Left trigger + A: finish the room

Typing text still needs the keyboard. To turn controller support off, set `Controller` to false in the settings file.

## Building a room

1. Press B, choose a room, press Enter.
2. Press F to find a free place, then Shift+F to build the smallest room there. Or press Enter on one corner and Enter again on the opposite corner.
3. The game hands you the required items one after another, starting with the door. For each one, press F to find a place that fits, then Enter.
4. Press K to hear what is missing. Press Ctrl+Enter to finish.

While placing: R and Shift+R rotate, Ctrl+arrows move in small steps, Escape puts the item away.
While building: I opens more items, X switches between adding and removing tiles, M moves the room, Delete removes an item.

## Hiring

Press H, choose a type and an applicant, and hire. You then hold the person: go to a room (Page Down jumps between rooms) and press Enter.

## Files

The mod is in `BepInEx\plugins\TphAccess` inside the game folder. Settings are in `BepInEx\config\tph.access.cfg`.

To uninstall, delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and the `BepInEx` folder from the game folder. Saves are not affected.

## Building from source

Needs the .NET SDK, and BepInEx 5 in the game folder. Run `dotnet restore src/TphAccess.csproj` once, then `sh build.sh`, and copy `src/bin/Release/TphAccess.dll` to the plugin folder.

To make a release zip, run `bash package.sh`. Raise the version number in `src/Plugin.cs` first. The zip is written to `dist`.

## Included software

- BepInEx 5.4.23.6, LGPL 2.1, https://github.com/BepInEx/BepInEx
- NVDA controller client, license in `nvdaControllerClient-license.txt`

This is an unofficial mod, not made or supported by Two Point Studios or NV Access. It contains no game files.

## License

The mod's own code is under the MIT license, see `LICENSE`. The included software listed above keeps its own licenses.
