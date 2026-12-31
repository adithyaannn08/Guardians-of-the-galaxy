# Driftwake project context

- Unity 6.7 LTS, 6000.7.1f1. The manifest and lock are under `Packages/`.
- `Assets/Driftwake/Generated/Driftwake.unity` is the enabled startup scene. **Driftwake > Build Scenes** regenerates the scene, prefabs, and URP assets.
- `DriftwakeGame.cs` handles LAN, Relay, connection approval, role assignment, reconnect reservations, and lobby state. Its partial files handle the asteroid chase, rear plasma, interior, and presentation. The Pilot controls horizontal dodge and throttle up. The Navigator controls vertical dodge and throttle down.
- One in-scene NGO NetworkObject owns shared authoritative state. Crew visuals, asteroids, and plasma projectiles are local render objects driven by replicated state. Enemy prefabs are available to the team and have no active spawner in this scene. LAN needs no Cloud project. Relay requires Unity Services setup.
- The ship's exterior stays at the origin. The interior is authored separately at Z=480. Its collision uses layer 8. The scene generator aligns imported named anchors to positive Z forward and negative X port.
- glTFast imports the ship GLBs, the optimized cabin, and the textured asteroid backdrop. The cabin uses the upstream 20-mesh revision. The scene builder restores seat and airlock anchors from the previous model coordinates. The source clone is ignored by the project repository.
- The editor smoke command is `-batchmode -force-d3d11 -executeMethod Driftwake.Editor.DriftwakeSmoke.Run`. Pass the project path and a log path. Leave out `-quit` so Unity can enter Play Mode. The four-player test entry point is `Driftwake.Editor.DriftwakeMultiplayerSmoke.Run` with the same flags. It uses port 17877 and creates the Driftwake LAN scenario. The README also describes interactive testing and target-device profiling. The showcase uses the same four-editor scenario with scripted inputs, and captures each client view plus an exterior camera.




