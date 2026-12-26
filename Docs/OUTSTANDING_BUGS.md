# PROJECT: ABUJA RUSH — Outstanding Bugs & Known Limitations

## Active / Known Limitations (Stage 1)
1. **Map Scope**: Only the Airport Road corridor (City Gate ↔ Bill Clinton Drive ↔ Airport Terminal) is currently playable; Central Area Circuit, Maitama, Jabi Lake Circuit, and Aso Rock opening cinematic belong to Stages 2–4 and Stage 6.
2. **Bounding Box South Edge**: Specified `South: 8.98` excludes southern Airport Road (Trademore, Centenary City, Bill Clinton Dr interchange down to `8.938`). Adjust to `South: 8.93` before Stage 4 full-map Overpass import.
3. **Lighting / Rendering Techniques**: The 12 URP golden-hour post-rain rendering techniques (planar reflections, water caustics, palm translucency/SSS, full procedural noise normals, etc.) are scheduled for Stage 2.
4. **Game Modes & Free Roam**: Career/Quick Race/Drift Arena run on the current `RaceProgressTracker` system; third-person character exit/enter with car-door animations and click-to-teleport map belong to Stage 5.
5. **Legacy Folder Layout**: Existing runtime scripts remain in `Assets/New Folder/Scripts/` during Stage 1 to preserve scene GUID references; new modular systems live under `Assets/Scripts/` (`AbujaRush.*`).
6. **Audio TTS Voices**: Current radio voice WAVs use `edge-tts` neural voices for dev prototyping; review licensing or replace with recorded voice actors prior to commercial release.
7. **Unrelated Unity Auto-Diff**: `ProjectSettings/QualitySettings.asset` had a pre-existing Unity auto-reserialization diff prior to Stage 1; intentionally left unstaged.
8. **Non-Blocking Stadium Overlap Warnings (Pre-existing)**: During runtime world generation in Play Mode, `RaceWorldBuilder.CreateBuildingCube` logs warnings skipping 25 road-overlapping National Stadium grandstand/roof/floodlight segments (e.g., `StadiumGrandstand_17`, `StadiumTensileRoof_17`, `Stadium Floodlight Head 1`). Revisit stadium placement offset in Stage 4.
9. **Unity `6000.6.4f1` Not Installed**: `C:\Program Files\Unity\Hub\Editor\6000.6.4f1` lacks `Editor\Unity.exe`. Stage 1 runs and verifies cleanly on Unity `6000.3.26f1` (URP `17.3.0`).
10. **Pipeline CLI Probe Warning**: `unity status --until-ready` logs a harmless `'editor status'` error against Pipeline `0.8.0-exp.1` (which uses flat `editor_status`). Does not affect gameplay or compilation.
