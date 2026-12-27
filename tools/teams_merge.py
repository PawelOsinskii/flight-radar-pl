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
    'Club Brugge K.V.': ['Club Brugge'], 'RCD Espanyol de Barcelona': ['RCD Espanyol de Barcelona', 'Espanyol'],
    'Deportivo de A Coruña': ['RC Deportivo', 'Deportivo'], 'ŠK Slovan Bratislava': ['S. Bratislava'], 'CS Universitatea Craiova': ['U. Craiova'],
    'Lincoln Red Imps F.C.': ['L. Red Imps'], "Hapoel Be'er Sheva F.C.": ['H. Beer-Sheva'],
}
# wrong guesses of the automatic matching (alias -> the club it was wrongly given to)
WRONG = {'Club Brugge': 'Cercle Brugge K.S.V.', 'RCD Espanyol de Barcelona': 'FC Barcelona', 'RC Deportivo': 'Deportivo Alavés',
         'Inter': "Inter Club d'Escaldes", 'Sporting CP': "Sporting Club d'Escaldes", 'Paris': 'Paris FC',
         'Paris Saint-Germain': 'Paris FC', 'Arsenal': 'FC Arsenal Dzerzhinsk', 'AEK Athens': 'AEK Larnaca F.C.',
         'Celtic': 'Donegal Celtic F.C.', 'Dundee United': 'Dundee F.C.'}
# teams found on Wikidata that are not what the fixture list means
DROP = {'Atlético Huila'}
# clubs of one country playing in another country's league
COUNTRY = {'Cardiff City F.C.': 'GB-WLS', 'Swansea City A.F.C.': 'GB-WLS', 'Wrexham A.F.C.': 'GB-WLS', 'FK Kauno Žalgiris': 'LT',
           'S.C.U. Torreense': 'PT', 'Académico de Viseu FC': 'PT', 'Erzurumspor': 'TR'}

out, seen = [], set()
for t in teams + res.get('extra', []):
    # national teams play at changing stadiums – their home matches are picked by city
    if t['id'] in seen or t.get('lat') is None or t['name'] in DROP or t.get('league') == 'National team':
        continue
    seen.add(t['id'])
    city = t.get('city')
    if city and re.fullmatch(r'Q\d+', city):
        city = None
    found = [a for a in res.get('aliases', {}).get(t['id'], []) + t.get('aliases', []) if WRONG.get(a) != t['name']]
    aliases = sorted(set(found + MANUAL.get(t['name'], [])) - {t['name']})
    out.append({'id': t['id'], 'name': t['name'], 'country': COUNTRY.get(t['name'], t['country']), 'league': t['league'], 'venue': t.get('venue'),
                'city': city, 'lat': round(t['lat'], 5), 'lon': round(t['lon'], 5), **({'aliases': aliases} if aliases else {})})

out.sort(key=lambda t: (t['country'], t['name']))
dest = os.path.join(os.path.dirname(__file__), '..', 'src', 'Api', 'Data', 'teams.json')
with open(dest, 'w', encoding='utf-8', newline='\n') as f:
    f.write('[\n' + ',\n'.join(json.dumps(t, ensure_ascii=False) for t in out) + '\n]\n')
print(len(out), 'teams')
missing = set(MANUAL) - {t['name'] for t in out}
if missing: print('manual aliases for unknown clubs:', sorted(missing))

import teams_correct   # clubs that no longer play, moved stadiums, Polish names (it works on the file just written)
