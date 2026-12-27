"""Builds the Stage 4 full-Abuja offline dataset from downloaded Copernicus GLO-30 DEM,
OpenStreetMap Overpass tiles, and Google Open Buildings v3 CSV.
Outputs (offline, zero runtime downloads):
  - Assets/Resources/AbujaData/abuja_city_dem.bytes   (512x320 float32 relative meters, 1 Unity unit = 1m)
  - Assets/Resources/AbujaData/abuja_city_full.json   (context roads, water, parks, districts, landmarks, buildings)
Attribution: (c) OpenStreetMap contributors, Copernicus DEM GLO-30, Google Open Buildings v3.
"""
import csv, glob, json, math, os
import numpy as np
import tifffile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
TERRAIN_DIR = os.path.join(ROOT, 'Assets', 'Data', 'Terrain')
MAP_DIR = os.path.join(ROOT, 'Assets', 'Data', 'Map')
BLD_CSV = os.path.join(ROOT, 'Assets', 'Data', 'Buildings', 'open_buildings_abuja.csv')
OUT_DIR = os.path.join(ROOT, 'Assets', 'Resources', 'AbujaData')

SOUTH, WEST, NORTH, EAST = 8.93, 7.24, 9.13, 7.56
LON0, LAT0 = 7.45653, 9.03541  # City Gate origin (0, 0)
EARTH_M_PER_DEG_LAT = 110574.0
EARTH_M_PER_DEG_LON = 111320.0 * math.cos(math.radians(LAT0))
DEM_W, DEM_H = 512, 320

def to_xz(lon, lat):
    return (lon - LON0) * EARTH_M_PER_DEG_LON, (lat - LAT0) * EARTH_M_PER_DEG_LAT

def sample_cog(tif_path, lons, lats):
    with tifffile.TiffFile(tif_path) as tif:
        page = tif.pages[0]
        arr = page.asarray().astype(np.float32)
        tie = page.tags['ModelTiepointTag'].value
        scale = page.tags['ModelPixelScaleTag'].value
        lon0, lat0 = float(tie[3]), float(tie[4])
        dx, dy = float(scale[0]), float(scale[1])
        h, w = arr.shape
        px = np.clip((lons - lon0) / dx, 0, w - 1.001)
        py = np.clip((lat0 - lats) / dy, 0, h - 1.001)
        ix = np.floor(px).astype(np.int32)
        iy = np.floor(py).astype(np.int32)
        fx = px - ix; fy = py - iy
        v00 = arr[iy, ix]; v10 = arr[iy, ix + 1]
        v01 = arr[iy + 1, ix]; v11 = arr[iy + 1, ix + 1]
        return (v00 * (1 - fx) * (1 - fy) + v10 * fx * (1 - fy) +
                v01 * (1 - fx) * fy + v11 * fx * fy)

def build_dem():
    print('Baking Copernicus GLO-30 DEM...', flush=True)
    lons = np.linspace(WEST, EAST, DEM_W, dtype=np.float64)
    lats = np.linspace(SOUTH, NORTH, DEM_H, dtype=np.float64)
    grid_lon, grid_lat = np.meshgrid(lons, lats)  # shape (DEM_H, DEM_W)

    n08 = os.path.join(TERRAIN_DIR, 'N08E007.tif')
    n09 = os.path.join(TERRAIN_DIR, 'N09E007.tif')
    elev = np.zeros_like(grid_lon, dtype=np.float32)
    mask08 = grid_lat < 9.0
    if np.any(mask08):
        elev[mask08] = sample_cog(n08, grid_lon[mask08], grid_lat[mask08])
    if np.any(~mask08):
        elev[~mask08] = sample_cog(n09, grid_lon[~mask08], grid_lat[~mask08])

    origin_elev = float(sample_cog(n09, np.array([LON0]), np.array([LAT0]))[0])
    rel = (elev - origin_elev).astype(np.float32)
    rel.tofile(os.path.join(OUT_DIR, 'abuja_city_dem.bytes'))
    print(f'  DEM origin={origin_elev:.2f}m ASL, rel range=[{rel.min():.1f}m, +{rel.max():.1f}m]', flush=True)
    return origin_elev, rel

def parse_wkt_bbox(wkt):
    # Fast parse POLYGON((lon lat, ...)) -> center, sx, sz, yaw
    i = wkt.find('((')
    j = wkt.rfind('))')
    if i < 0 or j <= i:
        return None
    pts = []
    for tok in wkt[i + 2:j].split(','):
        parts = tok.strip().split()
        if len(parts) >= 2:
            try:
                pts.append(to_xz(float(parts[0]), float(parts[1])))
            except Exception:
                pass
    if len(pts) < 3:
        return None
    xs = [p[0] for p in pts]; zs = [p[1] for p in pts]
    sx = max(4.0, min(90.0, max(xs) - min(xs)))
    sz = max(4.0, min(90.0, max(zs) - min(zs)))
    dx = pts[1][0] - pts[0][0]; dz = pts[1][1] - pts[0][1]
    yaw = math.degrees(math.atan2(dx, dz)) if (dx * dx + dz * dz) > 0.25 else 0.0
    return round(sx, 1), round(sz, 1), round(yaw, 1)

def district_height_and_style(lon, lat, area_m2):
    # Section 4 district-based height & style estimation
    if 9.045 <= lat <= 9.075 and 7.47 <= lon <= 7.515:   # Central Area / Gov
        return min(78.0, max(14.0, 18.0 + math.sqrt(area_m2) * 0.75)), 1
    if 9.070 <= lat <= 9.108 and 7.47 <= lon <= 7.515:   # Maitama villas/estates
        return min(18.0, max(6.0, 6.5 + math.sqrt(area_m2) * 0.22)), 2
    if 9.055 <= lat <= 9.085 and 7.405 <= lon <= 7.450:  # Jabi commercial/hotels
        return min(42.0, max(10.0, 12.0 + math.sqrt(area_m2) * 0.45)), 3
    return min(26.0, max(6.5, 7.0 + math.sqrt(area_m2) * 0.30)), 0

def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    origin_elev, _ = build_dem()

    # 1. Major OSM roads across full Abuja (motorway, trunk, primary, secondary)
    roads = []
    seen_roads = set()
    for path in sorted(glob.glob(os.path.join(MAP_DIR, 'osm_roads_*.json'))):
        data = json.load(open(path, encoding='utf-8'))
        for el in data.get('elements', []):
            if el.get('type') != 'way' or el['id'] in seen_roads:
                continue
            tags = el.get('tags', {})
            hw = tags.get('highway', '')
            if hw not in ('motorway', 'trunk', 'primary', 'secondary', 'motorway_link', 'trunk_link', 'primary_link'):
                continue
            geom = el.get('geometry', [])
            if len(geom) < 2:
                continue
            seen_roads.add(el['id'])
            # Subsample long ways cleanly
            step = max(1, len(geom) // 24)
            pts = geom[::step]
            if pts[-1] != geom[-1]:
                pts.append(geom[-1])
            xs = []; zs = []
            for p in pts:
                x, z = to_xz(p['lon'], p['lat'])
                xs.append(round(x, 1)); zs.append(round(z, 1))
            roads.append({
                'id': el['id'],
                'name': tags.get('name', ''),
                'hw': hw,
                'xs': xs,
                'zs': zs
            })
            if len(roads) >= 4500:
                break

    # 2. Sample real buildings (OSM named/major first, then Open Buildings major footprints up to 3500 total)
    buildings = []
    seen_bld = set()
    for path in sorted(glob.glob(os.path.join(MAP_DIR, 'osm_buildings_*.json'))):
        data = json.load(open(path, encoding='utf-8'))
        for el in data.get('elements', []):
            if el.get('type') != 'way' or el['id'] in seen_bld:
                continue
            geom = el.get('geometry', [])
            if len(geom) < 3:
                continue
            seen_bld.add(el['id'])
            tags = el.get('tags', {})
            cx = sum(p['lon'] for p in geom) / len(geom)
            cz = sum(p['lat'] for p in geom) / len(geom)
            if not (SOUTH <= cz <= NORTH and WEST <= cx <= EAST):
                continue
            x, z = to_xz(cx, cz)
            pxs = [to_xz(p['lon'], p['lat'])[0] for p in geom]
            pzs = [to_xz(p['lon'], p['lat'])[1] for p in geom]
            sx = max(6.0, min(95.0, max(pxs) - min(pxs)))
            sz = max(6.0, min(95.0, max(pzs) - min(pzs)))
            area = sx * sz
            if area < 120.0 and 'name' not in tags:
                continue
            h_str = tags.get('height', '')
            levels = tags.get('building:levels', '')
            h, style = district_height_and_style(cx, cz, area)
            try:
                if h_str:
                    h = float(h_str.replace('m', '').strip())
                elif levels:
                    h = float(levels) * 3.6
            except Exception:
                pass
            dx = pxs[1] - pxs[0]; dz = pzs[1] - pzs[0]
            yaw = math.degrees(math.atan2(dx, dz)) if (dx * dx + dz * dz) > 0.25 else 0.0
            buildings.append({
                'x': round(x, 1), 'z': round(z, 1),
                'sx': round(sx, 1), 'sz': round(sz, 1),
                'yaw': round(yaw, 1), 'h': round(h, 1),
                'style': style
            })
            if len(buildings) >= 2200:
                break

    if os.path.exists(BLD_CSV) and len(buildings) < 3800:
        with open(BLD_CSV, encoding='utf-8') as f:
            reader = csv.DictReader(f)
            stride = 0
            for row in reader:
                stride += 1
                if stride % 18 != 0:
                    continue
                area = float(row.get('area_in_meters', 0) or 0)
                if area < 180.0:
                    continue
                lat = float(row['latitude']); lon = float(row['longitude'])
                parsed = parse_wkt_bbox(row.get('geometry', ''))
                if parsed is None:
                    continue
                sx, sz, yaw = parsed
                x, z = to_xz(lon, lat)
                h, style = district_height_and_style(lon, lat, area)
                buildings.append({
                    'x': round(x, 1), 'z': round(z, 1),
                    'sx': sx, 'sz': sz, 'yaw': yaw, 'h': round(h, 1), 'style': style
                })
                if len(buildings) >= 3800:
                    break

    # 3. Parks & Water polygons
    water_polys = []
    for path in sorted(glob.glob(os.path.join(MAP_DIR, 'osm_water_*.json'))):
        data = json.load(open(path, encoding='utf-8'))
        for el in data.get('elements', []):
            geom = el.get('geometry', [])
            if el.get('type') == 'way' and el.get('tags', {}).get('natural') == 'water' and len(geom) >= 4:
                step = max(1, len(geom) // 24)
                pts = [to_xz(p['lon'], p['lat']) for p in geom[::step]]
                water_polys.append({'name': el.get('tags', {}).get('name', ''), 'xs': [round(p[0], 1) for p in pts], 'zs': [round(p[1], 1) for p in pts]})
                if len(water_polys) >= 40:
                    break

    # 4. Real 1:1 Abuja landmarks (Section 6 + Districts)
    landmarks = [
        {'id': 'CityGate', 'name': 'ABUJA CITY GATE', 'lat': 9.03541, 'lon': 7.45653},
        {'id': 'NationalMosque', 'name': 'ABUJA NATIONAL MOSQUE', 'lat': 9.06040, 'lon': 7.48920},
        {'id': 'NationalChristianCentre', 'name': 'NATIONAL CHRISTIAN CENTRE', 'lat': 9.05460, 'lon': 7.49320},
        {'id': 'MillenniumTower', 'name': 'MILLENNIUM TOWER', 'lat': 9.05760, 'lon': 7.49260},
        {'id': 'AsoRock', 'name': 'ASO ROCK MONOLITH', 'lat': 9.08330, 'lon': 7.53560},
        {'id': 'JabiLake', 'name': 'JABI LAKE WATERFRONT', 'lat': 9.06800, 'lon': 7.42400},
        {'id': 'CentralArea', 'name': 'CENTRAL AREA', 'lat': 9.05785, 'lon': 7.49508},
        {'id': 'Maitama', 'name': 'MAITAMA DISTRICT', 'lat': 9.08820, 'lon': 7.49340},
        {'id': 'AirportTerminal', 'name': "NNAMDI AZIKIWE INT'L AIRPORT", 'lat': 9.00650, 'lon': 7.27020},
    ]
    for lm in landmarks:
        x, z = to_xz(lm['lon'], lm['lat'])
        lm['x'] = round(x, 1); lm['z'] = round(z, 1)

    min_x, min_z = to_xz(WEST, SOUTH)
    max_x, max_z = to_xz(EAST, NORTH)
    manifest = {
        'minX': round(min_x, 1), 'maxX': round(max_x, 1),
        'minZ': round(min_z, 1), 'maxZ': round(max_z, 1),
        'demWidth': DEM_W, 'demHeight': DEM_H,
        'originElevationMeters': round(origin_elev, 2),
        'attribution': '(c) OpenStreetMap contributors | Copernicus DEM GLO-30 | Google Open Buildings v3',
        'roads': roads,
        'buildings': buildings,
        'water': water_polys,
        'landmarks': landmarks,
    }
    out_json = os.path.join(OUT_DIR, 'abuja_city_full.json')
    with open(out_json, 'w', encoding='utf-8') as f:
        json.dump(manifest, f)
    print(f'DONE Stage 4 full city: {len(roads)} roads, {len(buildings)} buildings, {len(water_polys)} water bodies -> {out_json}')

if __name__ == '__main__':
    main()
