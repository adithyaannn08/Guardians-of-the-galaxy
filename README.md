# Driftwake

## v0.5

The asteroid chase preview plays before the menu. Select **← Skip** or let it finish to fade into the menu. **Multiplayer** opens the Relay host and join options.

In solo practice choose Easy, Normal or Hard and a role. Difficulty changes crew reaction times, accuracy and incoming pressure. The other stations use automated controls. Pilot uses Raccony, Navigator uses Jackety, Draxx uses Baldy and Sprout uses Woody.

Draxx uses mouse look and camera relative movement inside the cabin. Outside, mouse movement rotates the view around the ship. Cabin collision checks include the small repairer’s height and overhead obstacles. Enemy shots hit the ship hull and can cause interior faults.

## v0.4 controls and characters

Select **Solo practice**, then choose Pilot, Navigator, Draxx or Sprout. Press **Tab** during solo flight to switch roles. Pilot and Navigator controls appear on their HUDs. Draxx can turn through a full circle with the mouse. Sprout sees the four keys for a nearby electrical fault and the current key is highlighted.

The imported character models use Woody for Pilot, Jackety for Navigator, Baldy for Draxx and Raccony for Sprout. They use idle and walk clips, with the shoot clip on Baldy while firing. The cabin includes collision boxes for the walls, ceiling and chairs. Use **Driftwake > Validate Crew Animations** to check imported clips after rebuilding scenes.

A four-role co-op survival game for Windows and Unity. The crew flies one ship through a fast asteroid chase, fights rear attackers, and keeps the deck systems working while the hull takes damage. The host runs the simulation and the other players send role inputs.

## v0.1 chase

Crimson ships close to the aft hull and fire rapidly. Gold ships zigzag in X, Y, and Z while attacking. Emerald ships arrive in four-ship formations when a wave has room. Waves contain 1–10 ships and the next wave arrives after the previous one is defeated. Draxx fires rearward while attached to the hull by a rope; the old walkway over the boosters is gone. The game uses the repository's procedural galaxy sky and 12 deep-brown background rocks. MicroAVL lights add volume to the engine glow and cabin fixtures. The HUD shows wave and kill counts, and the loss screen shows time, kills, and repairs.

## Audio and hull warning

The supplied audio files are in `Assets/Driftwake/Resources/DriftwakeAudio`. The menu and flight themes play in their respective states. During flight, hull below 20% switches to the warning track and pulses red cabin lights. At 20% or above, the normal theme resumes and the warning lights turn off. The game over track plays on loss.

Gunfire, reload, impacts, enemy fire, ship ambience, fires, and electrical faults use the supplied effects. Build Windows with **Driftwake > Build Windows Player**.

## Cockpit mouse look

From either cockpit seat, move the mouse to look around. Press **C** to look straight ahead again. Press **Esc** to open the menu and release the cursor. Mouse look stays local to your camera and leaves the pilot and navigator flight controls unchanged.

[Watch the cockpit mouse-look demo](Preview/Cockpit%20Look/Driftwake%20-%20Cockpit%20Mouse%20Look.mp4). The video uses scripted mouse inputs in four connected Unity editor instances.

## Earlier cockpit showcase

See [the 11.5-second capture](Preview/Driftwake%20-%20Four%20Player%20Simulation.mp4) for the left-seat pilot, right-seat navigator, tethered gunner, and Sprout deck cameras. It uses scripted input in four connected Unity editor instances. The opening and closing exterior shots show the entire hull. This capture predates the chase controls and aft plasma fire below.

## Setup

1. Install **Unity 6.7 LTS (6000.7.1f1)** through Unity Hub. Open the folder containing `Assets`, `Packages`, and `ProjectSettings`. The manifest requests URP, Input System, Netcode for GameObjects, Multiplayer Services, Multiplayer Play Mode, and glTFast.
2. Let Unity restore packages and import the ship and asteroid GLBs. Open **Window > General > Console** and check for errors.
3. In **Window > Package Manager > My Assets**, import **MicroAVL [URP] - Volumetric Lights**, **plasma Shader**, and **The Toby Foliage Engine / Light** from your Unity library. Their Asset Store source files are not included in the source bundle. The builder has visual fallbacks if they are missing; importing all three restores the intended lighting, beams, and rock surfaces.
4. Choose **Driftwake > Build Scenes**. This generates and opens `Assets/Driftwake/Generated/Driftwake.unity`, adds it to the build, and creates the crew, enemy, lighting, and URP assets. If Unity asks to restart for the new Input System, restart and reopen the scene. No Inspector references need to be assigned.
5. Enter Play Mode and choose **Solo practice**. Use **Tab** to take over each role. Idle stations use basic automation.
6. For a standalone game, select **Driftwake > Build Windows Player**. The executable is `Builds/Windows/Driftwake.exe`. Keep it beside its data folder and DLLs.

The generation menu can be rerun after source asset changes. To replace a crew model, open that role’s generated prefab and put the replacement under `ModelSlot`. Rerunning the builder regenerates the default prefabs.

## Source bundle

`Releases/driftwake-v0.1-source.zip` contains the original v0.1 Unity project source: `Assets/Driftwake` with C# gameplay and editor scripts, shaders, generated scene and prefabs, and the imported GLBs; `Packages`; `ProjectSettings`; and this README. Open the current Git repository folder in Unity Hub with **6000.7.1f1** for the Cloud-linked source, import the three owned Asset Store packages in step 3, then run **Driftwake > Build Scenes** and **Driftwake > Build Windows Player**. The source bundle excludes Unity caches, Windows build output, and the raw Asset Store packages.

## Hosting

| Mode | Host | Crew |
| --- | --- | --- |
| LAN | Select **Host LAN**. Default UDP port is **7777**. | Enter the host’s LAN IPv4 address and same port, then select **Join LAN**. Use `127.0.0.1` for instances on the host machine. |
| Relay | Use the Cloud-linked project on `main` (Unity Cloud project `4cd3ff9b-f6bd-45db-a862-7b09b8afd9e6`). Select **Host Relay** and copy the code. | Run a build linked to the same Unity Cloud project. Enter the host’s code and select **Join Relay**. |

The linked Unity Cloud project is **Driftwake** in the **adithyankbinilkumar** organization, using the **production** environment. Authentication signs players in anonymously when they host or join through Relay. No external identity provider is required for this flow. The Unity Dashboard has [project settings](https://cloud.unity.com/organizations/13470020636029/projects/4cd3ff9b-f6bd-45db-a862-7b09b8afd9e6/settings), [Authentication](https://cloud.unity.com/organizations/13470020636029/projects/4cd3ff9b-f6bd-45db-a862-7b09b8afd9e6/player-authentication/identity-providers), and [Relay](https://cloud.unity.com/organizations/13470020636029/projects/4cd3ff9b-f6bd-45db-a862-7b09b8afd9e6/environments/cbc42cf8-93fb-40b4-a96a-70b378d6629d/relay/overview). Teammates who need Dashboard configuration access must be added to the organization by its owner. The original `driftwake-v0.1` release executable was built before this Cloud link; build a new player from the current source for Relay testing.

Pick distinct roles in the lobby, then have the host select **Launch**. Each disconnected player’s slot is reserved while the host stays online. Use **Disconnect** and rejoin from the same running game instance to reclaim the slot. Reopening the app creates a new identity. Ending the host session ends the run. If a Windows Firewall prompt appears for LAN on a trusted private network, allow private-network access.

## Controls

**F11** toggles borderless fullscreen and windowed mode in the Windows player. The game starts in a resizable window.

Sprout uses Woody’s original procedural bark, growth-ring and leaf textures. The generated PNGs are in `Assets/Driftwake/Textures`. To regenerate them, run `python Tools/generate_woody_textures.py` with NumPy and Pillow installed, then choose **Driftwake > Build Scenes**.

| Role | Controls |
| --- | --- |
| **Pilot** | Left cockpit seat. **A/D** dodge horizontally. Hold **W** to raise the shared throttle. **Shift** boosts. |
| **Navigator** | Right cockpit seat. **Up/Down** dodge vertically. Hold **S** to lower the shared throttle. |
| **Draxx** | Mouse aims the aft gun. Hold **left click** to fire plasma, **R** reloads. **A/D** walk the tether points, **S** returns to center, and **F** transfers at the airlock. |
| **Sprout** | Mouse look, **WASD** move, **Space** hop. Get near a fire and hold **E** to use the extinguisher. For wires, press the **Q/E** sequence shown on the HUD. Take the low side passages to get around the middle of the cabin. |
| All roles | **1/2/3** send asteroid, repair, and target pings. **Esc** opens or closes the session menu. **Tab** cycles roles in solo practice. |

Fires spread and slowly damage the hull. Fire and wires also degrade engines, gyros, or weapon cooling. Repairs recover a small amount of hull. When hull reaches zero, the results show survival time, kills, and repairs. The host can restart with the same crew.

## Four-player Multiplayer Play Mode check

1. Generate the scene, save, and open **Window > Play Mode > Scenarios**. Select the included **Driftwake LAN** scenario in the Play dropdown. If it needs to be recreated, add a scenario, enable the Editor instance, and add three **Additional Editor Instances** with the **+** button.
2. Enter Play Mode for the scenario and wait for the three additional editor instances to load. In the main editor, select **Host LAN**, then **Pilot**. In each virtual player set `127.0.0.1` and port `7777`, select **Join LAN**, and choose **Navigator**, **Draxx**, and **Sprout**. Launch from the host.
3. Raise throttle with the pilot and lower it with the navigator. Use both dodge axes and check that both cockpit views show the same inbound rocks. Verify that Draxx fires aft, overheats, reloads, walks the tether points, and transfers through the airlock. Verify the minimap tracks the interior crew and faults. Destroy all ships in a wave and check that another wave appears, never exceeding ten ships. Check crimson closing, gold zigzagging, and emerald four-ship formations.
4. As Sprout, try a service passage, jump, extinguish a fire, reconnect wires, and watch the exterior feed. On all views verify hull, system losses, asteroid dodges, and repairs agree. Disconnect one client and rejoin from the same virtual instance to check role reservation.
5. Let the ship take damage until hull drops to zero, verify the summary on all four views, and restart from the host. Inspect each Console. To test Relay separately, repeat steps 2–5 using **Host Relay** and **Join Relay** with the displayed code.
6. On the target laptop, profile a Windows build during a dense asteroid run using **Window > Analysis > Profiler**. Check CPU and GPU frame times against the 16.7 ms budget at the resolution you plan to play. Virtual editor players add overhead, so use the Windows build for the performance target.

## Assets

The exterior and enemy ships came from commit 74212fe of the requested repository. The interior and asteroid field came from commit 9038074. The new interior is the upstream material-batched version with 20 meshes and 16,186 triangles. The original used 356 meshes and 159,968 triangles. The scene builder restores the pilot, navigator, and airlock markers from the original coordinates. In the cockpit, both stations share a live view of exterior space through the canopy. Pilot A/D commands dodge horizontally, while Navigator Up/Down commands dodge vertically. [Ship source](https://github.com/adithyaannn08/Guardians-of-the-galaxy/tree/9038074ad1e47b0666bb15de67f3fc939c6d43eb)

Asteroid Field (100 x medium-Poly) by Sereib is licensed under CC BY 4.0. Its imported GLB remains in the project as a source asset; the v0.1 scene uses a sparse, brown backdrop built from the rocky pack instead of the full field. [Original model](https://sketchfab.com/3d-models/asteroid-field-100-x-medium-poly-2dc6d949b60a4128a86d5c34f53b136c) · [License](https://creativecommons.org/licenses/by/4.0/)

The generated crew and effects are original primitives, procedural meshes, and synthesized sound effects. The hull is centered in the flight space while the host shifts nearby objects around it. The separate interior is placed out of the exterior cameras’ range and linked through the same network state. There is no film audio, dialogue, or logo.




The moving collision hazards use Asteroids Pack (rocky version) by SebastianSosnowski, licensed under CC BY 4.0. Driftwake resizes the textures, normalizes individual meshes, and pools their instances. The background field is decorative. [Original rocky pack](https://sketchfab.com/3d-models/asteroids-pack-rocky-version-adde1ecf129e4509be8af61b84bafa85) · [License](https://creativecommons.org/licenses/by/4.0/)

The enemy models are imported from the requested repository. Their movement, firing, hit detection, wave selection, and kill counts run on the host. Visual enemy models are pooled on each client. The original space shader was ported to URP for the skybox. MicroAVL is loaded from the account's Asset Store library for engine and cabin volume lights.

## Earlier validation

- Unity 6000.7.1f1 imported all five GLBs and generated the scene. The imported pilot and navigator anchors are at X = -1.42 and +1.42. The airlock is aft at Z = -6.42 in cabin coordinates. Both engine markers are aft at Z = -3.91 in hull coordinates.
- The solo Play Mode smoke test reached the first enemy wave and random fault and checked hull loss. The automated four-editor LAN scenario checked distinct role selection, shared flight and weapon state, Sprout movement, Sprout's reserved role after reconnect, and host restart after hull loss.
- The batch Multiplayer Play Mode runner logged a Unity `CloneEditorRunNode.StopPlayer` exception while stopping the virtual editors after the gameplay checks. In the linked Unity Editor, **Host Relay** successfully signed in and returned a join code. Relay joining from a second machine, manual play feel and cabin route coverage, and the 60 fps target still need the interactive checks above.
- The Windows x64 player built successfully into `Builds/Windows` and passed a Direct3D 11 startup check. Keep the full folder together when launching or copying it.






## Chase shaders

- Draxx uses the cyan Shader Graph preset and emissive core from [plasma Shader](https://assetstore.unity.com/packages/vfx/shaders/plasma-shader-328840).
- The pooled rocky asteroids use the URP mesh shader from [The Toby Foliage Engine / Light](https://assetstore.unity.com/packages/vfx/shaders/the-toby-foliage-engine-light-282901), with albedo and normals from the GitHub model. The demos and terrain assets are excluded.
- Hold the same throttle setting to maintain forward speed. Inbound rocks cross the flight path at a fixed trajectory, so timed horizontal and vertical dodges are effective. Both seats receive time-to-impact warnings.

## Chase validation

The earlier four-editor LAN check confirmed that the pilot raised throttle, the navigator braked, both dodge axes moved the ship, Draxx spawned rear-facing plasma, and the crew cleared an inbound asteroid. The host restarted after hull loss. A separate reconnect attempt triggered an exception in Unity Transport and needs a fresh check before relying on reconnect in the chase build.
The updated Windows player built successfully and ran the solo chase. The standalone cockpit displayed live time-to-impact and dodge-direction warnings.

