# PROJECT: ABUJA RUSH — Data Licensing & Credits

## Attribution Statement (Displayed In-Game)
**© OpenStreetMap contributors**

## Active Offline Datasets

| Dataset | Purpose | Licence | Download / Bake Date | Geographic Coverage | Modifications Made | Attribution |
| --- | --- | --- | --- | --- | --- | --- |
| OpenStreetMap (via Overpass API & OSRM) | Real road centerline (City Gate ↔ Umaru Musa Yar'Adua Expwy ↔ Bill Clinton Dr ↔ Airport Terminal) & building footprints (`Assets/Resources/AbujaData/abuja_gis_data.json`) | ODbL 1.0 | 2026-10 to 2026-12 | Lon `7.228..7.476`, Lat `8.926..9.054` (Abuja Airport Road corridor) | Resampled to uniform spline, opposite carriageways separated (`>= 21.9 m`), `1:5` arcade compression (`13.62 km` loop), building clearance filtering (`>= 22 m` from road) | `© OpenStreetMap contributors` |
| Mapzen / AWS Terrain Tiles (Terrarium PNG, derived from SRTM/Copernicus-class 30m DEM) | Ground elevation heightfield (`Assets/Resources/AbujaData/abuja_dem.bytes`, `384×256` float32) | Public / CC-BY (tile provider dependent; Copernicus GLO-30 planned for Stage 4) | 2026-10 | Lon `7.228..7.476`, Lat `8.926..9.054` | Reprojected to local metres, origin zeroed at Abuja City Gate (`470.96 m` ASL), scaled `0.35×` for `1:5` arcade hills, carved along road spline | `Terrain Tiles (Mapzen / AWS Open Data)` |
| ArcGIS World Imagery / EOX Sentinel-2 Cloudless fallback | Ground terrain satellite backdrop & GPS radar map (`Assets/Resources/AbujaData/abuja_satellite.jpg`, `4096×2048`) | Esri / EOX s2cloudless (review commercial terms before store release) | 2026-10 | Lon `7.228..7.476`, Lat `8.926..9.054` | YCbCr tone matching + Gaussian low-frequency feathering across L-shaped acquisition seam (`x=1105, y=1400`) | `Sentinel-2 cloudless (EOX) / Esri World Imagery` |
| Procedural Vehicle & Environment Audio | Engine layers, tire screech, nitro, wind, UI SFX & neural TTS radio voice callouts (`Assets/Resources/Audio/`) | Project-original procedural DSP + Microsoft Edge Neural TTS dev voices | 2026-12-23 | N/A | Filtered through cockpit walkie-talkie DSP chain (`320–3500 Hz` bandpass) | Original (replace/verify TTS terms before commercial distribution) |

## Manual Offline Fallback Instructions (For Stage 4 Expansion)
If Overpass or DEM endpoints are unreachable during Stage 4 full-city generation:
1. **OpenStreetMap**: Download Abuja `.osm` or `.pbf` extract from Geofabrik (`nigeria-latest.osm.pbf`) or export bounding box `7.24, 8.93, 7.56, 9.13` via `https://www.openstreetmap.org/export` and save to `Assets/Data/Map/abuja_osm_manual.osm`.
2. **Copernicus DEM GLO-30**: Download 1°×1° GeoTIFF tiles covering `N08E007` and `N09E007` from Copernicus Data Space (`https://dataspace.copernicus.eu/`) and save to `Assets/Data/Terrain/`.
3. **Google Open Buildings (optional supplement)**: Download S2 cell tile CSV covering Abuja (`7.24..7.56 E, 8.93..9.13 N`) from `https://sites.research.google/open-buildings/` and save to `Assets/Data/Buildings/`.
