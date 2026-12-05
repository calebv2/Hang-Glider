# Hang Glider 1.1.8

An updated Hang Glider mod for A Township Tale. Original mod and flight implementation by MrDuckTheFifth; model, crafting, material persistence and storage updates by ATT.

Version 1.1.8 snaps the compact glider into the backpack bubble at ATT's stored size. If the item gets displaced while the slot still holds it, the glider returns to the slot's snap point. While stored, its rigidbody has collision detection disabled. Grabbing it from the slot restores its previous collision setting.

## Install

Update the server and each PC client to 1.1.8. Stop the server and close ATT on the clients. Copy the contents of the package's Server folder into the server game directory and the contents of Client into each PC game directory. Replace the previous `Mods/HangGlider.dll` and restart.

Requires SyncLib 1.1.1 with its shared workbench crafting API on server and client. Keep your existing working SyncLib installation. The model is embedded in the glider DLL; the Unity project is for editing only.

Dedicated servers build the compound collider from the same airframe profile as the client prefab. Both load the published workbench pattern. The visual bundle is embedded for PC clients.

The original SyncLib owner and item registration key are preserved. Existing server-assigned item IDs are reused. Do not delete `modHashIds.json` or your world saves.

## Use

Hold the control bar with both of your hands while falling to glide. Releasing either hand ends flight. One hand can carry the glider without activating flight. Stored items in backpack slots and shelf bubbles cannot activate flight.

During a crossing, `HANG_GLIDER_PILOT_RETAINED` in the server log means the server deferred a streaming unload for the pilot. If a held glider is removed, `HANG_GLIDER_HELD_REMOVED` records the entity ID and ATT's unload flag. On the client, `localHand=True` identifies a removal involving that player's own hand.

The log records storage entry, the first pose correction per stay, and removal under `HANG_GLIDER_STORAGE_DOCK`, `HANG_GLIDER_STORAGE_CORRECTED`, and `HANG_GLIDER_STORAGE_UNDOCK`.

The model has a shaped four-panel canvas sail, swept wooden spars, control frame, sewn seams, bound joints, bracing ropes and leather grips. The incorrect Bag tag and the old secondary rigidbody are removed. Native docking controls stored position and physics.

## Crafting

Spawn and learn `ATT_HangGliderRecipe`, then use the learned recipe in the normal crafting book and workbench workflow. The server writes the assigned item/page/recipe IDs to `UserData/HangGlider/crafting-prefabs.txt`.

1. Add four individual **Sticks #61674** for the frame.
2. Add four individual **Thin Cloth Medium Squares #34570** for the sail.
3. Add two individual **Rope Clumps #43836** for the rigging.
4. Take the completed glider from the bench.

There are no hammering stages. Assembly previews are reduced to fit the workbench; the resulting glider has its full size.

Native material variants are accepted without a named material restriction. Each of the four timber assemblies, four canvas panels and two rope assemblies retains the material of its own consumed ingredient. Materials are saved on the finished item and sent to observers, including players who join later. Decorative seams, leather grips and metal fittings keep their authored finishes. Admin-spawned and pre-existing uncrafted gliders use the default finish. Custom paint systems that store color outside ATT's PhysicalMaterial system have not been verified.

## Source and Unity model

The source package has `src` and `Unity` side by side. Open `Unity` with Unity **2020.3.23f1**. Open `Assets/HangGlider/HangGlider_Preview.unity`, or choose **Hang Glider > Open preview**.

Edit `Assets/HangGlider/HangGlider.prefab`. Choose **Hang Glider > Export edited prefab** to export your saved prefab without regenerating its geometry. **Rebuild model and preview** recreates the default model and overwrites generated asset edits.

The bundle contains geometry, textures, lighting shaders and collision only. Runtime Workshop and native components are configured by `Core.PrepareWorkshop` and SyncLib. Editor game DLLs are not required.

Build the mod from PowerShell:

```powershell
.\src\Build-Windows.ps1 -GamePath 'C:\Path\To\A Township Tale' -SyncLibPath 'C:\Path\To\SyncLib.dll'
```

The output is `src/bin/HangGlider.dll`. `src/Dependencies/ATT-Workshop-Utilities.dll` is a compiler reference; SyncLib supplies the runtime Workshop assembly.

After exporting visual edits, rebuild the DLL and run `ValidateGlider.Run` in Unity with `HANG_GLIDER_GAME` set to the game directory. Both registration paths load the published `Workbench/v1` geometry from `src/Builds/hang-glider-workbench.bin`. For work on a future recipe version, **Hang Glider > Export proposed workbench geometry** writes a candidate to `outputs/proposed-workbench.bin`.

Recipe definitions are C# in `Runtime/GliderCrafting.cs`. The shared SyncLib API creates the native recipe, learnable page and book integration. ATT handles ingredient placement, consumption, progress and result spawning. The scoped result hook snapshots native assembly materials before the project is cleared. Keep released recipe keys and geometry stable for saved pages and projects.

## Verification

Built against the installed ATT managed assemblies. Checks cover native save framing/load/delegates, network material payloads and server authority, scoped spawn callbacks and installed finalizer cleanup on a native station failure, compiled two-hand/dock/owner gates, and original registration identity. Unity checks load the shipped bundle, inspect physics and grips, exercise the production workbench layout and apply ten distinct synthetic native material colors/textures to their finished sections.

Unity drops both templates onto a triangle-mesh floor with the handle, nose, tail, each wingtip and the inverted sail toward the surface. It also tests a banked release on a 12-degree slope, native storage collider disabling and restoration, and workbench fingerprint compatibility.

The streaming regression checks use native ATT components in Unity to exercise crossing an area boundary with two hands, observer visibility, release, docking, real destruction and restoring a grip during a fall. Live multiplayer crafting, moving backpack and shelf behavior, and cross-map headset flight still need an in-game test.


