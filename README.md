# Capital Racing Game (Unity 6 URP)

Arcade street racing game built in **Unity 6 (`6000.3.26f1`, URP)** featuring real **1:1 Abuja GIS geography** along the **Abuja City Gate ↔ Umaru Musa Yar'Adua Expressway (Airport Road) ↔ Bill Clinton Drive Roundabout U-Turn** corridor (`~57.5 km` divided dual-carriageway out-and-back circuit).

## Key Features
- **Real 1:1 GIS World** (`Assets/Resources/AbujaData/`):
  - Mapzen Terrarium 30 m DEM elevation grid (`abuja_dem.bytes`, `384 × 256` float32).
  - Color-matched Esri World Imagery satellite orthophoto (`abuja_satellite.jpg`, `4096 × 2048`).
  - OSRM-routed divided expressway centerline, road-cleared OSM buildings, hero landmarks, checkpoints, sprints, and `ExG` satellite-guided savanna trees (`abuja_gis_data.json`).
- **URP PBR Surfaces**:
  - Terrain with native URP `_DetailAlbedoMap` + Sobel `_DetailNormalMap` for crisp close-range ground detail.
  - Asphalt highway with Sobel `_BumpMap` + `_MetallicGlossMap` wet-track/tire-groove specular reflections.
  - Batched `UInt32` buildings and savanna trees for lightweight rendering.
- **Landmarks & Atmosphere**:
  - Abuja City Gate, MKO Abiola National Stadium, Kukwaba & Galadimawa flyovers, Lugbe FHA Plaza, Trademore / Voice of Nigeria mast, Centenary City Twin Towers, Bill Clinton Drive Airport Roundabout U-turn arch, Nnamdi Azikiwe International Airport ATC tower & approach airliner.
  - Under-bridge graffiti murals (`Assets/Resources/Graffiti/`), dynamic business billboard ads (`Assets/Resources/Billboards/`), Abuja radio, live driver chat & voice callouts, nitro/shockwave stunts, and cruising traffic.
- **Optimized Satellite GPS Minimap**:
  - Isolated nested `Canvas` layers (`MapStaticLayer` + `MapDynamicDotsLayer`) with heading-aligned divided-highway progress tracking so racing near the median never jumps to the opposite carriageway.

## Controls
- **W / A / S / D** or **Arrow Keys**: Drive & steer
- **Space**: Drift (builds Nitro)
- **Shift**: Nitro Boost | **X** or **2× Shift**: Purple Shockwave
- **B**: Teleport to Airport Road landmarks & flyovers
- **M**: Toggle fullscreen satellite GPS map
- **C**: Switch camera (Chase / First-Person)
- **Q**: Cycle radio station | **P**: Cycle car livery | **N**: Cycle time of day | **L**: Toggle headlights
- **Y**: Driver text chat | **V / T**: Push-to-talk radio | **R**: Restart | **Esc**: Pause

## Opening & Building
1. Open the project folder in **Unity 6 (`6000.3.26f1`)** with URP and Android Build Support installed.
2. Open `Assets/Scenes/SampleScene.unity` and press **Play**.
3. To build binaries: use the top menu **Capital Racing Game → Configure Android Settings / Build Android APK / Build Windows EXE**.
