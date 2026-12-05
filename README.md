# Hang Glider for A Township Tale

Craft a hang glider at the workbench and hold the control bar with both hands to glide while falling. Tilt the glider to steer. Releasing either hand ends flight. The glider fits in backpack slots and shelf bubbles.

## Installation

### PC and server

1. Install MelonLoader and SyncLib 1.1.1 with workbench crafting support on the server and every PC client. [Download SyncLib 1.1.1](https://github.com/calebv2/ATT-Unity-Start-Guide/releases/download/v0.1.0/SyncLib.dll)
2. Download the install ZIP from the [latest release](https://github.com/calebv2/Hang-Glider/releases/latest).
3. Stop the server and close the game. Copy `Server/Mods/HangGlider.dll` to the server's `Mods` folder and `Client/Mods/HangGlider.dll` to each player's `Mods` folder, replacing the previous version. Restart the server and clients.

### Standalone Quest

Install the Quest client on each headset that will use the glider. The server runs the PC/server build of Hang Glider 1.1.8 with SyncLib 1.1.1. The Quest ZIP includes the matching headset dependencies. [Download the Quest ZIP](https://github.com/calebv2/Hang-Glider/releases/download/v1.1.8/HangGlider-1.1.8-Quest.zip) · [Headset installation and build instructions](Quest/README.md)

## Crafting

Learn the `ATT_HangGliderRecipe` page and select it at a workbench. Add four sticks for the frame, four thin cloth medium squares for the sail, and two rope clumps for the rigging. Each section takes its finish from the ingredient used. The finished item's prefab name is `HangGlider`.

## Build and edit

Use Unity 2020.3.23f1 and a local PC installation of A Township Tale with MelonLoader and SyncLib. From the repository root, run the following in PowerShell.

```powershell
.\src\Build-Windows.ps1 -GamePath 'C:\Games\A Township Tale' -SyncLibPath 'C:\Games\A Township Tale\Mods\SyncLib.dll'
```

The build writes `src/bin/HangGlider.dll` for both client and server. To edit the model, open the `Unity` project and `Assets/HangGlider/HangGlider_Preview.unity`. Edit the prefab, choose **Hang Glider → Export edited prefab**, then rebuild the DLL. [Crafting and verification details](src/README.md)

Original Hang Glider mod and flight implementation by MrDuckTheFifth.
