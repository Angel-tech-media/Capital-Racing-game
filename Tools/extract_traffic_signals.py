"""Extracts real OpenStreetMap highway=traffic_signals nodes from cached Overpass tiles
into Assets/Resources/AbujaData/abuja_traffic_signals.json (both 1:1 local meters and 1:5 corridor scale).
(c) OpenStreetMap contributors
"""
import glob, json, math, os

LON0, LAT0 = 7.45653, 9.03541
EARTH_M_PER_DEG_LAT = 110574.0
EARTH_M_PER_DEG_LON = 111320.0 * math.cos(math.radians(LAT0))
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
TILES = sorted(glob.glob(os.path.join(ROOT, 'Assets', 'Data', 'Map', 'osm_junctions_*.json')))
GIS_PATH = os.path.join(ROOT, 'Assets', 'Resources', 'AbujaData', 'abuja_gis_data.json')
OUT_PATH = os.path.join(ROOT, 'Assets', 'Resources', 'AbujaData', 'abuja_traffic_signals.json')

def to_xz(lon, lat):
    return (lon - LON0) * EARTH_M_PER_DEG_LON, (lat - LAT0) * EARTH_M_PER_DEG_LAT

def main():
    seen = {}
    for p in TILES:
        data = json.load(open(p, encoding='utf-8'))
        for el in data.get('elements', []):
            if el.get('type') == 'node' and el.get('tags', {}).get('highway') == 'traffic_signals':
                seen[el['id']] = (float(el['lon']), float(el['lat']))

    gis = json.load(open(GIS_PATH, encoding='utf-8'))
    compact = (gis['maxX'] - gis['minX']) < 10000.0
    scale = 0.20 if compact else 1.0
    rx, rz = gis['routeX'], gis['routeZ']

    signals = []
    for nid, (lon, lat) in sorted(seen.items()):
        x1, z1 = to_xz(lon, lat)
        xs, zs = x1 * scale, z1 * scale
        # Snap orientation to nearest route tangent if near active road, else 0 deg
        best_d2 = 1e18
        best_i = 0
        for i in range(len(rx)):
            dx = xs - rx[i]; dz = zs - rz[i]
            d2 = dx * dx + dz * dz
            if d2 < best_d2:
                best_d2 = d2; best_i = i
        i2 = (best_i + 1) % len(rx)
        tx = rx[i2] - rx[best_i]; tz = rz[i2] - rz[best_i]
        rot_y = math.degrees(math.atan2(tx, tz)) if (tx * tx + tz * tz) > 1e-4 else 0.0
        signals.append({
            'id': nid,
            'lon': round(lon, 6),
            'lat': round(lat, 6),
            'x': round(xs, 2),
            'z': round(zs, 2),
            'x1to1': round(x1, 2),
            'z1to1': round(z1, 2),
            'rotY': round(rot_y, 1),
            'nearActiveRoad': best_d2 <= (75.0 * 75.0)
        })

    out = {
        'count': len(signals),
        'nearRoadCount': sum(1 for s in signals if s['nearActiveRoad']),
        'attribution': '(c) OpenStreetMap contributors',
        'signals': signals
    }
    with open(OUT_PATH, 'w', encoding='utf-8') as f:
        json.dump(out, f, indent=2)
    print(f"Extracted {out['count']} OSM traffic signals ({out['nearRoadCount']} near active corridor) -> {OUT_PATH}")

if __name__ == '__main__':
    main()
