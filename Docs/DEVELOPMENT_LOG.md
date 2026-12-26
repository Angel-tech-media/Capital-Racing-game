# PROJECT: ABUJA RUSH — Development Log

## Stage 1: Playable Vehicle Prototype (Refinement of Existing App)
- **Date**: 2026-12-26
- **Decision**: Per user direction, refined and optimized the existing working project `C:\Users\UDSER\AbujaStreetRace` rather than rewriting working systems from scratch.
- **Restore Point**: Git tag `capital-racing-v1` (commit `07b7ebf`) created on `main` prior to Stage 1 refinements.
- **Engine Target**: Unity `6000.3.26f1` (URP `17.3.0`). Note: `6000.6.4f1` folder exists under Unity Hub but has no installed `Editor\Unity.exe` on disk (`TERMS_EDITOR_NOT_INSTALLED`), so Stage 1 stayed on the working `6000.3.26f1` editor.
- **Stage 1 Refinements Applied**:
  - Added modular `VehicleProfileSO` ScriptableObject (`Assets/Scripts/Vehicles/VehicleProfileSO.cs`) and Editor generator (`Assets/Editor/AbujaRushTools.cs`) creating 4 fictional Abuja Rush vehicles (`Zuma GT-R`, `Aso Apex V10`, `Jabi Stradale`, `Wuse Drift RS`) in `Assets/Data/Vehicles/`.
  - Upgraded `SupercarMeshBuilder.cs` with aerodynamic side mirrors (`SideMirrorHousing_L`, `SideMirrorHousing_R`), detailed cockpit interior (dashboard cowl, emissive digital telemetry cluster, racing driver seat & bolsters, animated `SteeringWheelPivot` rotating with steering input), and `cockpitCameraAnchor`.
  - Upgraded `PlayerCarController.cs` (all 25 serialized public fields preserved untouched; 34 total public lines in audit due to new read-only `CockpitCameraAnchor` property) with smooth dynamic suspension body pitch/roll/bump compression, gamepad axis input support alongside keyboard/touch, `ApplyVehicleProfile(VehicleProfileSO)` hook, and `CockpitCameraAnchor` accessor.
  - Upgraded `CameraFollow.cs` (all 12 serialized public fields preserved untouched) from 2 modes to 3 cinematic modes (`Chase`, `Cockpit`, `Hood/Bumper`) with steering/drift head-roll inside Cockpit View and mode popup feedback.
  - Added visible `"© OpenStreetMap contributors"` attribution to the Career Menu UI (`RaceProgressTracker.cs`).
  - Added Stage 1 documentation in `Docs/` (`DEVELOPMENT_LOG.md`, `DATA_LICENSING_AND_CREDITS.md`, `GEOGRAPHIC_APPROXIMATIONS.md`, `OUTSTANDING_BUGS.md`) and `Assets/References/README.txt`.
- **Verification (Unity `6000.3.26f1`, URP `17.3.0`)**:
  - **Compilation**: `recompile_status` -> `status: "completed"`, `failed: false`, `errors: []`, `compilationFailed: false`.
  - **Vehicle Profile Assets**: Generated and confirmed on disk in `Assets/Data/Vehicles/`: `Zuma_GTR.asset`, `Aso_Apex_V10.asset`, `Jabi_Stradale.asset`, `Wuse_Drift_RS.asset` (+ `.meta` files).
  - **BBox Audit (`AbujaRushTools.AuditAbujaBoundingBox()`)**: Airport Terminal, City Gate (North), Central Area (National Mosque), Maitama, Jabi Lake, and Aso Rock are `INSIDE`; Airport Rd / Bill Clinton Jn (South) (`8.9657, 7.2469`) is `EXCLUDED (recommend South: 8.93)`.
  - **Live Play Mode Verification (`SampleScene.unity`, `isDirty: false`)**:
    - `isPlaying=True`, `frameCount`: `12717` -> `13263` (+546 frames).
    - `AbujaCentralArea_Runtime=FOUND`, `OSM_Abuja_AirportGIS_V25_Flag=FOUND`.
    - `PlayerCarController=PlayerCar` at `(-13.88, 3.30, 17.54)`, grounded (`groundHit=True`, `distFromOrigin=2.66`, `carToGroundY=0.66`, `collider=GrandLoop_ContinuousRoadMesh`).
    - `CockpitCameraAnchor=CockpitCameraAnchor`, `SteeringWheelPivot=FOUND`, `SideMirrorHousing_L=FOUND`, `SideMirrorHousing_R=FOUND`.
    - `ApplyVehicleProfile`: `before=46`, `aso=52`, `zumaRestored=46`.
    - `CameraFollow`: `CameraModesCycle=0->1->2->0` (`Chase -> Cockpit -> Hood -> Chase`).
    - 0 new runtime/script console errors during Play Mode (`groundTruth.consoleErrors: 0`). Non-blocking warnings: `RaceWorldBuilder` skipping road-overlapping stadium segments and Unity AI Toolkit Account API timeout.
