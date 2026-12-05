# Hang Glider 1.1.8 for standalone Quest

## Install on the headset

1. Close A Township Tale. With LemonLoader installed, open `Android/data/com.Alta.ATownshipTale/files/MelonLoader/com.Alta.ATownshipTale/` on the headset.
2. Merge the ZIP’s `Mods` and `UserLibs` folders into that directory. The headset needs one copy each of `Mods/HangGlider.dll`, `Mods/SyncLib.dll`, `UserLibs/ATT Workshop Utilities.dll`, and `UserLibs/Newtonsoft.Json.dll`. Replace an older Hang Glider DLL, including version 1.1.4.
3. Start the game and join a server running Hang Glider 1.1.8 and SyncLib 1.1.1 with workbench support. The existing 1.1.8 server build supports this client. [PC and server download](https://github.com/calebv2/Hang-Glider/releases/download/v1.1.8/HangGlider-1.1.8-Install.zip)

Learn the `ATT_HangGliderRecipe` page and craft the glider from four sticks, four thin cloth medium squares, and two rope clumps. Equip the control bar with both hands while falling. Tilt it to steer and release either hand to end flight. To check storage, place the glider in a backpack bubble, carry the bag, and take it back out before flying.

## Build the Quest client

Use the .NET 8 SDK or a later SDK with .NET 8 targeting support. Download the Quest reference assemblies and extract the Quest release ZIP for its version of SyncLib and ATT Workshop Utilities. [Quest reference assemblies](https://github.com/TheRavenSeb/ATT-Quest-Modding-dlls/tree/65350baa889458dfe439f6b23f82e96fc63ec3fd/questdlls)

Run from the repository root in PowerShell, adjusting the three paths to your local copies.

```powershell
dotnet build Quest/HangGlider.csproj -c Release `
    '-p:QuestReferences=C:/ATT/questdlls' `
    '-p:QuestSyncLib=C:/ATT/Quest/Mods/SyncLib.dll' `
    '-p:QuestWorkshop=C:/ATT/Quest/UserLibs/ATT Workshop Utilities.dll'
```

The output is `Quest/bin/Release/net8.0/HangGlider.dll`. The project embeds the Android visual bundle and the same workbench geometry used by the server. To change the finished model, open the repository’s `Unity` project in Unity 2020.3.23f1 with Android Build Support, edit the HangGlider prefab, choose **Hang Glider → Export Quest bundle**, then rebuild the DLL.
