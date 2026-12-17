# Harbor Bay

An original open-world action game for mobile (iOS and Android), built in Unity with C#.

You play two original characters in **Harbor Bay**, a fictional sunny coastal city full of neon. This repository contains the **vertical slice**: one district (Neon Downtown, with its beachfront and port), driving, shooting, a wanted system with escalating police, one full story mission, and touch controls.

The whole slice is built from code when you press Play: the city, cars, people, UI and even the music. There are no art or audio files to import, so the project opens and runs straight away. Replace the generated placeholders with real models and sounds as production continues.

---

## 1. Open and play

1. Install **Unity 2022.3 LTS** (Unity 6 also works) with the **Android Build Support** and/or **iOS Build Support** modules.
2. In Unity Hub, click **Add → Add project from disk** and select this repository folder.
3. Open it. On first load the editor runs **Harbor Bay → Set Up Project** automatically. This creates `Assets/HarborBay/Scenes/Main.unity`, adds it to Build Settings and applies the mobile player settings.
   - If the console says *Active Input Handling set to 'Both'*, restart the editor once.
4. Press **Play**.

### Controls

| Action | Touch | Keyboard / mouse (editor) |
|---|---|---|
| Move / steer | Left side: floating joystick | WASD / arrows |
| Look | Drag on the right side (or drag from FIRE while shooting) | Hold right mouse button |
| Shoot | FIRE | Left mouse button |
| Jump / climb a ledge | JUMP | Space |
| Sprint | RUN | Left Shift |
| Enter / exit vehicle | CAR | F |
| Take cover | COVER | C |
| Special ability | SKILL | Q |
| Weapon wheel | GUNS | Tab |
| Switch character | SWAP | X |
| Gas / brake / handbrake (in vehicle) | GAS / BRAKE / DRIFT | W / S / Space |
| Next radio station | RADIO | R |
| Pause menu | II | Esc / P |

In **Pause → Settings** you can turn on tilt steering, change look sensitivity, button size and opacity, graphics preset and volume, and use **Edit button layout** to drag every button wherever you want. The layout is saved.

### The vertical slice, step by step

1. You start in Palm Park as **Marisol Vega**. The pink marker and GPS route lead to the Sunset Lot.
2. Walk into the marker to start **Mission 1: Hot Cargo**.
3. Get in the orange **Sunset GT** and drive to the Coral Cinema.
4. It's a setup: you get **2 wanted stars** and the police chase you. Break line of sight to lose them.
5. Deliver the cargo to **Dock 7** at the port for $2,500. The game then autosaves.

Elsewhere in the district: 12 hidden **Sun Tokens** ($100 each), parked cars and police cruisers to take, a shop, outfits, a buyable safehouse, and Dex Okafor to switch to.

---

## 2. Project structure

```
Assets/HarborBay/
├── Editor/
│   └── HarborBaySetup.cs        One-click project setup (scene, build settings, player settings)
├── Resources/
│   ├── HB_Lit.mat               Base Standard material (keeps the shader in builds)
│   └── HB_Emissive.mat          Base emissive material for neon
├── Scenes/Main.unity            Created by the setup script
└── Scripts/
    ├── Core/
    │   ├── GameManager.cs        Builds the slice; protagonists, money, abilities, pause, death/arrest, autosave
    │   │                         (also contains GameBootstrap, which starts the game in any scene)
    │   ├── GameSettings.cs       Saved settings + GraphicsManager (Low/Medium/High presets)
    │   ├── SaveSystem.cs         JSON save slots (autosave + 3 manual)
    │   ├── Health.cs             Damage, armor, death events for every character and vehicle
    │   ├── MaterialLibrary.cs    Cached materials, neon-and-sunset palette, generated UI textures
    │   └── Util.cs               Helpers, global events (gunshots, toasts)
    ├── Input/
    │   └── MobileInput.cs        Multi-touch joystick, context buttons, look-drag, layout editor, keyboard fallback
    ├── Player/
    │   ├── PlayerController.cs   Run, sprint, jump, ledge climb, swim, cover, shooting, enter/exit vehicles
    │   └── CharacterProfile.cs   The two protagonists: backstories, storylines, abilities, outfits
    ├── Camera/
    │   └── ThirdPersonCamera.cs  Orbit/shoulder camera, chase view in vehicles, wall collision
    ├── Vehicles/
    │   └── VehicleController.cs  Arcade car physics (raycast suspension), damage, explosions, sinking
    ├── Combat/
    │   ├── WeaponController.cs   Fists, pistol, SMG, shotgun; aim assist; reloads
    │   └── WeaponFx.cs           Pooled hitscan, tracers, explosions
    ├── AI/
    │   ├── Traffic.cs            Lane-following traffic drivers + pooled TrafficManager
    │   └── Pedestrians.cs        Sidewalk walkers that flee, dodge and react + pooled manager
    ├── Wanted/
    │   ├── WantedSystem.cs       Heat → 1–5 stars, escalation, line-of-sight evasion, arrests
    │   └── Police.cs             Police cruiser AI (A* pursuit, ramming, shooting) and helicopter
    ├── World/
    │   ├── CityGenerator.cs      District generation, road graph, A* pathfinding, streaming chunks
    │   └── WorldEnvironment.cs   Day/night cycle and dynamic weather (clouds, rain, storms)
    ├── Missions/
    │   ├── MissionManager.cs     10-mission campaign, start markers, objectives, pass/fail
    │   └── HotCargoMission.cs    Mission 1 + Sun Token collectibles
    ├── Audio/
    │   ├── ProceduralAudio.cs    Synthesized sound effects and 4 original radio stations
    │   └── AudioManager.cs       Pooled one-shots + in-car RadioSystem
    └── UI/
        ├── HUD.cs                Minimap with GPS route, health, money, stars, objectives, weapon wheel
        └── PauseMenu.cs          Map (tap for waypoint), Missions, Crew, Shop, Settings, Save/Load
```

---

## 3. What's in the slice

**World**
- **Neon Downtown**: a 7×7 block street grid with neon towers, lit windows, rooftop signs and plazas. Special blocks include Palm Park, the Sunset Lot, Coral Cinema, the police station, Bayside General hospital and the Palm Court safehouse.
- A beachfront hotel strip, boardwalk, a sloped beach you can swim off, and the port with containers, cranes and Dock 7.
- The Marsh (west) and Airport (north) districts are fenced off and marked *coming soon* on the map.
- Day/night cycle: one day lasts 12 real minutes. The neon glows brighter at night and the sky shifts through sunset pinks.
- Weather: clear, cloudy, rain and storms with lightning. Rain lowers tyre grip.

**Characters**

You can switch between the two protagonists with SWAP, but not during a mission, while wanted, or while driving.
- **Marisol Vega**: an ex-getaway driver. Her ability, **Nitro Rush**, gives a speed and grip boost in a car, or a sprint burst on foot.
- **Dex Okafor**: an ex-security contractor framed by his firm. His ability, **Steady Aim**, slows time for 5 seconds.

**Gameplay**
- On foot: run, sprint, jump, climb ledges up to 2.7 m, swim, take cover (65% less damage), punch or shoot with aim assist.
- Driving: arcade physics, handbrake drifts, collision damage, explosions and cars that sink in water. You can steal parked cars or carjack traffic.
- Wanted level:
  - Crimes need witnesses and build up "heat".
  - Each star adds a police car and makes them faster and more accurate.
  - At 1 star the police try to arrest you; from 2 stars they shoot; from 4 stars a helicopter joins.
  - Stay out of their sight until the timer runs out to lose them.
- Traffic follows lanes, picks random turns, brakes for obstacles, honks and panics at gunfire.
- Pedestrians walk the blocks, cross streets, dodge cars and flee from violence.
- Money comes from missions and collectibles. The shop sells weapons (SMG, shotgun), body armor, three engine upgrades, outfits, and a safehouse that becomes your respawn point.
- Saving: an autosave after missions and every 2 minutes (when it's safe), plus 3 manual save slots.

**Audio**

All sound is original and synthesized in code:
- Effects: gunshots, engine, sirens, horn, explosions, thunder.
- Four radio stations: *Neon Tide 98.1* (synthwave), *Harbor Heat 104.7* (beach house), *Marsh Static 88.3* (lo-fi) and *Low Sun FM 91.5* (ambient).

---

## 4. Performance on mid-range phones

| | Low | Medium | High |
|---|---|---|---|
| Target FPS | 30 | 30 | 60 |
| Shadows | Off | Hard, 60 m | Soft, 110 m |
| Render scale | 70% | 85% | 100% |
| Draw distance | 260 m | 360 m | 480 m |
| Traffic / pedestrians | 6 / 8 | 10 / 14 | 14 / 20 |

- **World streaming**: each city block, the beachfront and the port is its own chunk. Only chunks near the player are enabled.
- **LOD**: every building has an LODGroup that culls it once it is tiny on screen.
- **Batching**: chunks are statically batched, and materials share a small palette with GPU instancing turned on.
- **Pooling**: traffic, pedestrians, police, tracers and sound sources are all reused instead of created and destroyed.
- **Occlusion culling**: Unity's baked occlusion culling only works on geometry that exists in the editor. While the city is generated at runtime, streaming, fog and LOD do that job. When a district is turned into a hand-built scene, bake occlusion for it in **Window → Rendering → Occlusion Culling**.

The default preset is Low on devices with less than 3 GB of RAM, and Medium otherwise.

---

## 5. Build and run on a phone

### Android

1. Install the **Android Build Support** module in Unity Hub (it includes the SDK, NDK and OpenJDK).
2. **File → Build Settings → Android → Switch Platform.**
3. Check that `Assets/HarborBay/Scenes/Main.unity` is in the scene list. If it isn't, run **Harbor Bay → Set Up Project**.
4. In **Player Settings**, set your own **Package Name**. The default is `com.yourstudio.harborbay`. The setup script already chose IL2CPP, ARM64, minimum API 23 and landscape.
5. On the phone, turn on **Developer options → USB debugging** and plug it in.
6. Click **Build And Run**. To make a Play Store build, tick **Build App Bundle (Google Play)** and set up a keystore under **Publishing Settings**.

### iOS (needs a Mac with Xcode)

1. Install the **iOS Build Support** module.
2. **File → Build Settings → iOS → Switch Platform**, then **Build**. This creates an Xcode project.
3. Open `Unity-iPhone.xcodeproj` in Xcode.
4. Under **Signing & Capabilities**, choose your Apple Developer team and a unique bundle identifier.
5. Plug in your iPhone, select it as the run target, and press **Run**.
6. For TestFlight or the App Store, use **Product → Archive**, then **Distribute App**.

---

## 6. Roadmap: expanding district by district

1. **Art pass on Neon Downtown**: replace the primitive placeholders with modular low-poly building kits, character models with animations (Mecanim), vehicle models and a water shader. Keep the generator as a layout tool, or move to hand-built scenes and bake occlusion.
2. **Marsh district**: airboats and boats (a buoyancy version of `VehicleController`), missions 4 and 8, the Marsh Static radio station's home.
3. **Airport district**: the helicopter (a flight controller variant), missions 6 and 10.
4. **Vehicles**: motorbikes (a narrow, faster `VehicleController` setup with lean visuals) and a player-flyable helicopter.
5. **Side activities**: street races (checkpoint missions built on `Mission`), taxi jobs (random pickup and drop-off between road nodes) and more collectibles.
6. **Missions 2–10**: each one is a `Mission` subclass registered in `MissionManager.BuildCampaign()`. Their titles, descriptions and rewards are already written.
7. **UI**: move from IMGUI to UGUI or UI Toolkit, and add safe-area handling for notches.
8. **Audio**: commission the soundtrack and radio stations. To swap them in, assign recorded clips in `ProceduralAudio`.

---

## 7. Notes and status

- The scripts compile against the Unity 2021.3 engine reference assemblies and the 2021.1 editor reference assemblies. The game has **not been run** in the Unity editor or on a device yet, so expect tuning and bug fixes on first play: driving feel, police aggression, UI sizes.
- Everything is original: the city, characters, brands, music and missions. Nothing is copied from an existing game.
- The browser playtest's cars are free models from **KayKit City Builder Bits** by Kay Lousberg (kaylousberg.com), released under CC0 (public domain). The source files and licence are in `WebPlaytest/models/kaykit-cars/`.
- The playtest's people use the rigged, animated mannequin from the **Universal Animation Library** by Quaternius (quaternius.com), released under CC0. Its clothes, hair, faces and accessories are made in code. The trimmed model and licence are in `WebPlaytest/models/quaternius-mannequin/`. Everything else in the playtest is built in code.
