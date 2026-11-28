# Developer-Console

A mod for The Long Dark that makes Hinterland's built-in developer console accessible in-game.

Works with The Long Dark **2.60** (Unity 6) and MelonLoader **0.7.3**, in the survival game and in both Wintermute story builds.
Forked from https://github.com/FINDarkside/TLD-Developer-Console.

## Using the console

- Press **F1** to open or close the developer console
- `help` lists all commands, `search X` lists the commands containing `X`
- **TAB** auto-completes a command, and the arguments of some commands such as `gear_add` and `scene`

Commands added by this mod on top of Hinterland's own:

| Command | What it does |
| --- | --- |
| `scene_name` | Prints the name of the active scene |
| `scene_list` | Lists all scenes known to the game (base game and installed DLC) |
| `parameter_list <command>` | Lists the auto-complete parameters registered for a command |
| `pos` | Prints the player position |
| `tp x z` or `tp x y z` | Teleports the player; with two coordinates the ground height is found automatically |
| `gear_list` | Lists all gear names |
| `gear_search <text>` | Lists gear names containing `text` |

Useful built-in commands: `gear_add coal 50` adds items, `map_reveal` reveals the current region map, `map_enablegps true` shows your position on the map (see below).

### GPS arrow on the map

Hinterland's `map_enablegps true` is meant to show your position and heading on the region map, but since game version 2.5x the arrow's sprite is missing from its atlas and nothing appears. This mod repairs that: with GPS enabled a green arrow tracks you on the current region's map while you are outdoors. It is hidden indoors, on the world map, and while another region's map is shown. `map_enablegps false` turns it off; the setting is not saved between game sessions. In builds where the game's own arrow still works (Wintermute episodes 1 to 4) the repair stays inactive.

## Installing MelonLoader

**You need to install MelonLoader three times.** The Long Dark is three separate games in one Steam install: the survival game (`TheLongDark\`), Wintermute Episode 5 (`TheLongDark\tld_dlc\episode5\`) and Wintermute Episodes 1 to 4 (`TheLongDark\tld_dlc\wintermute\`). Each has its own `tld.exe`, and MelonLoader only hooks the executable it is installed next to. So repeat the steps below for every folder you want the console in, each time with its own `Mods` folder and its own copy of `DeveloperConsole.dll`. Installing into the main folder alone gives you the console in survival mode only. See "The three game builds" below for details.

1. Download the official installer from https://github.com/LavaGang/MelonLoader/releases/latest, run it, and point it at the game's `tld.exe` (`...\Steam\steamapps\common\TheLongDark\tld.exe`). Use version 0.7.3 or newer; older MelonLoader versions do not support Unity 6.
2. Launch the game once and wait for the main menu. A MelonLoader console window opens next to the game. On this first launch MelonLoader downloads Cpp2IL and the Unity dependencies and generates the game's interop assemblies into `MelonLoader\Il2CppAssemblies`, which takes a minute or two and needs an internet connection. This repeats automatically after every game update.
3. Create a `Mods` folder in the game directory if it does not exist (MelonLoader creates it on first launch) and copy `DeveloperConsole.dll` from this repository or the releases page into it.

### Quirks worth knowing

- **No MelonLoader console window appears and the game just starts normally.** The `version.dll` proxy the installer put into the game folder was not picked up. This happens when another overlay (the Steam overlay, NVIDIA App, ...) loads the real Windows `version.dll` into the game first, so Windows skips the proxy. Rename `version.dll` in the game folder to **`winhttp.dll`** and launch again; MelonLoader supports both names. Re-running the MelonLoader installer puts `version.dll` back, so repeat the rename after that.
- **.NET runtime.** MelonLoader runs mods on .NET 6. If only a newer .NET is installed, MelonLoader downloads the .NET 6 runtime by itself on first launch; this shows up as "Failed to initialize a .NET domain" followed by a download in the log and is harmless.
- **Logs.** `MelonLoader\Latest.log` in the game folder shows what loaded and any mod errors. `[DeveloperConsole] Developer console ready, press F1 to toggle it.` means this mod is working. The console's own output is also written to `Mods\DeveloperConsole.log`.
- **Mods are per build.** MelonLoader only hooks the executable it sits next to. The Wintermute story episodes are separate games with their own `tld.exe` (see below) and need their own MelonLoader install.

## The three game builds

Since the Unity 6 update the install contains three separate games. The main game starts the other two as separate processes when you pick a story episode:

| Folder | What it is | Game version |
| --- | --- | --- |
| `TheLongDark\` | Survival mode and the main menu | 2.60 |
| `TheLongDark\tld_dlc\episode5\` | Wintermute Episode 5 | 2.56 |
| `TheLongDark\tld_dlc\wintermute\` | Wintermute Episodes 1 to 4 | 2.25 |

To have the console in the story episodes, install MelonLoader into `tld_dlc\episode5` and `tld_dlc\wintermute` as well, so three installs in total: either run the installer against each folder's `tld.exe`, or copy the `MelonLoader` folder (without its `Il2CppAssemblies`, `Logs` and `Latest.log`) together with the `winhttp.dll` proxy from the main game folder. Then put `DeveloperConsole.dll` into that folder's `Mods`. Each build generates its own interop assemblies on its first launch, so expect the same one-off wait.

Normally the story builds can only be started from the main game. Starting `tld_dlc\episode5\tld.exe` directly makes it ask Steam to relaunch the app, and Steam starts the main game instead. To launch a story build directly, copy `steam_appid.txt` from the main game folder next to that build's `tld.exe`. Steam must be running.

The episodes 1 to 4 build is an older codebase without the Addressables system. The console works there, but `scene_list`, scene-name auto-completion, `gear_list` and `gear_search` report that they are not available in that build, and the GPS arrow repair stays inactive because the build's own arrow still works.

## Building

Requires a .NET SDK (6.0 or newer). The mod targets .NET 6 because that is what MelonLoader runs Il2Cpp mods on.

```
dotnet build DeveloperConsole/DeveloperConsole.csproj -c Release
```

By default this compiles against the `REDcat.Modding.TLD.Il2CppAssemblies` NuGet package for game version 2.60, so it works on CI and on a machine without the game.

To compile against the assemblies of your own installed game instead (always an exact match for the game and MelonLoader version you have), point `TLD_GAME_DIR` at the game folder before building, for example:

```
set TLD_GAME_DIR=C:\Program Files (x86)\Steam\steamapps\common\TheLongDark
dotnet build DeveloperConsole/DeveloperConsole.csproj -c Release
```

The output is `DeveloperConsole/bin/Release/net6.0/DeveloperConsole.dll`. The same mod DLL works in all three game builds.

## Authors

- FINDarkside, zeobviouslyfakeacc, ds5678: original mod
- vaska94: update for The Long Dark 2.60 / Unity 6 / MelonLoader 0.7, Wintermute story-build support, GPS arrow repair
- The GPS arrow repair is ported from the MIT-licensed "DeveloperConsole GPS Repair 0.4.0-beta" companion mod, see `THIRD-PARTY-NOTICES.md`

## Changelog

### 1.7.1
- Works in the Wintermute story builds too: the console prefab is loaded from Resources where the build has no Addressables, features that need the scene catalog report that instead of failing, and the GPS arrow repair only activates when the game's own arrow sprite is actually broken.
- Console commands report errors in the console instead of throwing into the game.

### 1.7.0
- Restored the player arrow shown by `map_enablegps`, whose sprite the game lost in 2.5x. Ported from the MIT-licensed "DeveloperConsole GPS Repair 0.4.0-beta" companion mod, see `THIRD-PARTY-NOTICES.md`.

### 1.6.0
- Updated for The Long Dark 2.60 (Unity 6) and MelonLoader 0.7.x.
- The game removed the `BootUpdate` class this mod hooked to create the console, which made the mod fail to load since 2.5x. The console is now created from MelonLoader's scene callbacks once the first scene has loaded.
- Scene-name auto-completion for the `scene` command is refreshed as the game's content catalogs load, so DLC scenes are included.
- The build no longer depends on the discontinued `ds5678` assembly package; see Building.

### 1.5.2
- Fixed for game version 2.44.
