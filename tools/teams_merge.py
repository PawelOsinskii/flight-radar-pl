"""Builds src/Api/Data/teams.json – clubs of Europe's top divisions with their stadiums.

Inputs (made by tools/teams_wikidata.py and tools/teams_fixtures.py, both from Wikidata, CC0):
  teams-raw.json  – clubs of the top division of every UEFA country, with the stadium's coordinates
  resolved.json   – teams from the fixture lists (Championship, cups, national teams) and the names those lists use
Run: python tools/teams_merge.py <folder with the inputs>
"""
import json, os, re, sys

src = sys.argv[1]
teams = json.load(open(os.path.join(src, 'teams-raw.json'), encoding='utf-8'))
res_path = os.path.join(src, 'resolved.json')
res = json.load(open(res_path, encoding='utf-8')) if os.path.exists(res_path) else {'extra': [], 'aliases': {}}

# names fixture lists use that no name matching can guess
MANUAL = {   # club name in teams-raw.json -> names used by fixture lists
    'Inter Milan': ['Internazionale', 'Inter'], 'Manchester United F.C.': ['Man Utd', 'Man United'], 'Manchester City F.C.': ['Man City'],
    'Nottingham Forest F.C.': ["Nott'm Forest"], 'Tottenham Hotspur F.C.': ['Spurs'], 'Atlético Madrid': ['Atleti', 'Atlético de Madrid'],
    'Borussia Dortmund': ['B. Dortmund', 'Dortmund'], 'FC Bayern Munich': ['Bayern München', 'FC Bayern', 'Bayern'],
    'Lille OSC': ['LOSC Lille', 'Lille'], 'S.L. Benfica': ['SL Benfica', 'Benfica'], 'Wolverhampton Wanderers F.C.': ['Wolves'],
    'Brighton & Hove Albion F.C.': ['Brighton'], 'Paris Saint-Germain FC': ['PSG', 'Paris'], 'Sporting CP': ['Sporting CP', 'Sporting'],
}

out, seen = [], set()
for t in teams + res.get('extra', []):
    if t['id'] in seen or t.get('lat') is None:
        continue
    seen.add(t['id'])
    city = t.get('city')
    if city and re.fullmatch(r'Q\d+', city):
        city = None
    aliases = sorted(set(res.get('aliases', {}).get(t['id'], []) + t.get('aliases', []) + MANUAL.get(t['name'], [])) - {t['name']})
    out.append({'id': t['id'], 'name': t['name'], 'country': t['country'], 'league': t['league'], 'venue': t.get('venue'),
                'city': city, 'lat': round(t['lat'], 5), 'lon': round(t['lon'], 5), **({'aliases': aliases} if aliases else {})})

out.sort(key=lambda t: (t['country'], t['name']))
dest = os.path.join(os.path.dirname(__file__), '..', 'src', 'Api', 'Data', 'teams.json')
with open(dest, 'w', encoding='utf-8', newline='\n') as f:
    f.write('[\n' + ',\n'.join(json.dumps(t, ensure_ascii=False) for t in out) + '\n]\n')
print(len(out), 'teams')
missing = set(MANUAL) - {t['name'] for t in out}
if missing: print('manual aliases for unknown clubs:', sorted(missing))
