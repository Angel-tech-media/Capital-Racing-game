"""Downloads OpenStreetMap layers for the Abuja Rush bounding box via Overpass (with mirror fallback).
Output: Assets/Data/Map/osm_<layer>_<row>_<col>.json  (cached; re-run skips existing files)
(c) OpenStreetMap contributors, ODbL 1.0
"""
import json, os, sys, time, requests

SOUTH, WEST, NORTH, EAST = 8.93, 7.24, 9.13, 7.56   # South widened from 8.98 so southern Airport Road is covered
ROWS, COLS = 2, 3
OUT = os.path.join(os.path.dirname(__file__), '..', 'Assets', 'Data', 'Map')
SERVERS = [
    'https://overpass-api.de/api/interpreter',
    'https://overpass.kumi.systems/api/interpreter',
    'https://maps.mail.ru/osm/tools/overpass/api/interpreter',
]
HEADERS = {'User-Agent': 'CapitalRacingGame/1.0 (Abuja Rush importer)', 'Accept': '*/*'}

LAYERS = {
    'roads': 'way["highway"~"motorway|trunk|primary|secondary|tertiary|residential|unclassified|motorway_link|trunk_link|primary_link|secondary_link|service|living_street"]({b});',
    'junctions': 'node["highway"~"traffic_signals|stop|crossing|bus_stop|speed_camera"]({b});way["junction"="roundabout"]({b});way["bridge"]["highway"]({b});',
    'water': 'way["natural"="water"]({b});relation["natural"="water"]({b});way["waterway"~"river|stream|canal|drain"]({b});way["natural"="wetland"]({b});',
    'parks': 'way["leisure"~"park|garden|pitch|golf_course|recreation_ground"]({b});way["landuse"~"grass|forest|meadow|recreation_ground"]({b});way["natural"~"wood|scrub|grassland"]({b});',
    'landuse': 'way["landuse"~"residential|commercial|industrial|retail|military|institutional"]({b});way["amenity"~"university|school|hospital|place_of_worship"]({b});',
    'buildings': 'way["building"]({b});',
}

def tile_bbox(r, c):
    dlat = (NORTH - SOUTH) / ROWS
    dlon = (EAST - WEST) / COLS
    s = SOUTH + r * dlat
    w = WEST + c * dlon
    return s, w, s + dlat, w + dlon

def fetch(query):
    for attempt in range(3):
        for url in SERVERS:
            try:
                resp = requests.post(url, data={'data': query}, headers=HEADERS, timeout=240)
                if resp.status_code == 200 and resp.text.lstrip().startswith('{'):
                    return resp.json()
                print('  ', url, resp.status_code)
            except Exception as e:
                print('  ', url, 'ERR', e)
            time.sleep(3)
    return None

def main():
    os.makedirs(OUT, exist_ok=True)
    total = 0
    for layer, body in LAYERS.items():
        for r in range(ROWS):
            for c in range(COLS):
                path = os.path.join(OUT, f'osm_{layer}_{r}_{c}.json')
                if os.path.exists(path) and os.path.getsize(path) > 100:
                    continue
                s, w, n, e = tile_bbox(r, c)
                q = f'[out:json][timeout:200];({body.format(b=f"{s},{w},{n},{e}")});out geom;'
                print(f'{layer} tile {r},{c} ...', flush=True)
                data = fetch(q)
                if data is None:
                    print('  FAILED', layer, r, c)
                    continue
                with open(path, 'w', encoding='utf-8') as f:
                    json.dump(data, f)
                cnt = len(data.get('elements', []))
                total += cnt
                print('  elements:', cnt, flush=True)
    print('DONE total new elements', total)

if __name__ == '__main__':
    main()
