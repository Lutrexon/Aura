# Aura Overlay (Unity)

Initial implementation for the Twitch aura overlay.

## What it does
- Creates a persistent runtime overlay after the scene loads.
- F1 toggles the panel without stopping chat collection.
- Connects to Twitch chat over the public IRC WebSocket endpoint using anonymous read-only chat access.
- Each chat message containing `+1000 аура` (case-insensitive) adds exactly **1** aura.
- Saves the total in PlayerPrefs.
- Shows milestone notifications at 1, 5, 10 and 25 aura.
- Default channel URL: `https://www.twitch.tv/popout/lui_trix/chat?popout=`; the field also accepts a channel name.

## Important testing notes
This is an initial implementation and has not been run in the Unity Editor in this environment. Verify compilation and runtime behavior in Unity 6.3. In particular, confirm `System.Net.WebSockets.ClientWebSocket` support for the target build platform. The current implementation is intended for platforms where Unity supports secure WebSockets; it is not a browser/WebGL implementation.

## Install
The script is under `Aura/Assets/Scripts/Aura/`. Open the Unity project and check the Console for compilation errors. The overlay is created automatically at runtime.
