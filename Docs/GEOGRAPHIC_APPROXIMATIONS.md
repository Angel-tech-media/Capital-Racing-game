# PROJECT: ABUJA RUSH — Geographic Approximations & Bounding Box Audit

## Section 4 Bounding Box Audit (`8.98..9.13 N, 7.24..7.56 E`)

| Required Location | Real Approx. Coordinates (Lat, Lon) | Inside `8.98..9.13 N, 7.24..7.56 E`? | Notes |
| --- | --- | --- | --- |
| Nnamdi Azikiwe Int'l Airport (Terminal) | `9.0065, 7.2702` | **YES** | Terminal & northern runway inside box |
| Airport Road (Umaru Musa Yar'Adua Expwy) | `8.938..9.035 N, 7.246..7.456 E` | **PARTIAL — SOUTHERN SECTION EXCLUDED** | `South: 8.98` cuts off ~4.5 km of southern Airport Road (Trademore, Centenary City, Sauka, and the Bill Clinton Drive interchange at `8.9657, 7.2469`). **Recommendation for Stage 4: lower South boundary to `8.93`**. |
| Central Area (National Mosque / CBD) | `9.0604, 7.4892` | **YES** | Fully inside box |
| Maitama | `9.0882, 7.4934` | **YES** | Fully inside box |
| Jabi (Jabi Lake) | `9.0680, 7.4240` | **YES** | Fully inside box |
| Aso Rock | `9.0833, 7.5356` | **YES** | Fully inside box |

## Current Stage 1 Approximations
1. **Arcade Distance Compression (`1:5` scale)**: The existing Airport Road corridor currently uses `WORLD_SCALE = 0.20` (`ELEV_SCALE = 0.35`) so the full City Gate ↔ Bill Clinton Drive ↔ Airport Terminal Roundabout ↔ City Gate loop plays as a punchy `13.62 km` arcade circuit instead of `~71.9 km`. Full `1:1` metre backups are preserved in the agent scratch folder for Stage 4 track switching.
2. **Road Widths & Carriageway Separation**: Roads keep full `1:1` arcade widths (`19.6 m` paved deck + shoulders) and opposite carriageways are pushed to `>= 21.9 m` center separation so shoulders never overlap after compression.
3. **Building Footprints & Heights**: Footprints come from real OSM ways filtered `>= 22 m` from road edges; missing heights are estimated by corridor district type (commercial/mixed residential along Airport Road).
4. **Landmarks**: Existing Abuja City Gate, MKO Abiola National Stadium, Kukwaba/Galadimawa flyovers, Lugbe Plaza, Voice of Nigeria tower, Centenary City towers, and Airport Terminal/Tower are procedural approximations awaiting Stage 4 reference photos in `Assets/References/`.
5. **Vehicles**: The player supercar (`Zuma GT-R`) and rival vehicles are original procedural meshes with no third-party trademarks or copyrighted body shapes.
