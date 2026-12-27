"""Streams the Google Open Buildings v3 tile '105' (2.5 GB gz) and keeps only footprints inside the Abuja bbox.
Output: Assets/Data/Buildings/open_buildings_abuja.csv  (latitude,longitude,area_in_meters,confidence,geometry)
Licence: CC BY-4.0 / ODbL (Google Research Open Buildings). Heights are NOT in v3 polygons -> estimated by district in importer.
"""
import csv, gzip, io, os, requests, sys

URL = 'https://storage.googleapis.com/open-buildings-data/v3/polygons_s2_level_4_gzip/105_buildings.csv.gz'
SOUTH, WEST, NORTH, EAST = 8.93, 7.24, 9.13, 7.56
OUT = os.path.join(os.path.dirname(__file__), '..', 'Assets', 'Data', 'Buildings', 'open_buildings_abuja.csv')
csv.field_size_limit(10**8)

def main():
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    kept = scanned = 0
    with requests.get(URL, stream=True, timeout=120, headers={'User-Agent': 'CapitalRacingGame/1.0'}) as r:
        r.raise_for_status()
        r.raw.decode_content = False
        gz = gzip.GzipFile(fileobj=r.raw)
        text = io.TextIOWrapper(gz, encoding='utf-8', newline='')
        reader = csv.reader(text)
        header = next(reader)
        with open(OUT, 'w', encoding='utf-8', newline='') as f:
            w = csv.writer(f)
            w.writerow(header[:5])
            for row in reader:
                scanned += 1
                try:
                    lat = float(row[0]); lon = float(row[1])
                except Exception:
                    continue
                if SOUTH <= lat <= NORTH and WEST <= lon <= EAST:
                    w.writerow(row[:5]); kept += 1
                if scanned % 2000000 == 0:
                    print(f'scanned {scanned:,} kept {kept:,}', flush=True)
                    f.flush()
    print(f'DONE scanned {scanned:,} kept {kept:,}')

if __name__ == '__main__':
    main()
