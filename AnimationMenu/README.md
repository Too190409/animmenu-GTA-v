# Animation Menu (GTA V Story Mode)

C# ScriptHookVDotNet 3 + LemonUI (Story Mode / Legacy).

## Requirements
- GTA V Legacy
- ScriptHookV + ScriptHookVDotNet 3
- LemonUI SHVDN3 DLL (put `LemonUI.SHVDN3.dll` beside the script DLL, or install it in your SHVDN scripts environment)

## Install
1. Build `AnimationMenu.csproj` with the .NET Framework 4.8 targeting pack. Put `ScriptHookVDotNet3.dll` and `LemonUI.SHVDN3.dll` in the project `lib/` folder before building.
2. Copy `AnimationMenu.dll` into `GTA V/scripts/` (the ScriptHookVDotNet script folder).
3. Copy the supplied `Data/` and `Config/` folders into `GTA V/scripts/AnimationMenu/`.
3. Ensure ScriptHookVDotNet 3 is installed.
4. Edit `Config/AnimationMenu.ini`; defaults: F5 opens menu, X stops animation.

## Controls
- F5: open/close menu
- X: stop current animation
- In LemonUI: arrows/Enter/Backspace; controller navigation is provided by LemonUI.

## NPC shared emotes
Use `Shared Emotes > Play with nearest NPC`. The script finds the nearest valid pedestrian in range and starts the paired animation on the NPC. This is best-effort: some shared entries are designed around two human network players, attachment offsets, or special synchronization and may not line up perfectly with a local Story Mode ped. NPCs may refuse tasks while in combat, driving, or scripted scenes.

## Data
`Data/animations.json` is generated from the supplied AnimationList.lua. CustomDP tables in AnimationListCustom.lua are empty in the supplied file, so no custom entries were added. Add custom entries to the corresponding CustomDP table and regenerate with `tools/convert.py`.

The explicit adult shared-emote entries (including the `sex*`/`erp*` group) are intentionally omitted. The supplied database contributes 471 regular emotes, 507 prop emotes, 226 shared emotes, 122 dances, 97 animal emotes, 129 walkstyles, 30 expressions, and 8 exit animations. Some entries may use DLC/build-specific animation dictionaries and may not exist on every game build.
