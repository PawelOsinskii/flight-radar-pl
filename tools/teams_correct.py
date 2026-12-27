"""Lays the checked corrections (teams_corrections.json) over src/Api/Data/teams.json. May be run again at any time.

  exclude – clubs that no longer play or were entered twice, with the reason
  stadium – where a club plays now, when Wikidata still gives an old ground
  add     – clubs missing from the download
  polish  – names used in Polish (Wikidata labels), when they differ
Run: python tools/teams_correct.py
"""
import json, os

here = os.path.dirname(os.path.abspath(__file__))
path = os.path.join(here, '..', 'src', 'Api', 'Data', 'teams.json')
fix = json.load(open(os.path.join(here, 'teams_corrections.json'), encoding='utf-8'))
teams = {t['id']: t for t in json.load(open(path, encoding='utf-8')) if t['id'] not in fix['exclude']}
for t in fix['add']:
    teams[t['id']] = dict(t)
for q, (venue, lat, lon) in fix['stadium'].items():
    if q in teams:
        teams[q].update(venue=venue, lat=lat, lon=lon)
for q, name in fix['polish'].items():
    if q in teams:
        teams[q]['namePl'] = name
out = sorted(teams.values(), key=lambda t: (t['country'], t['name']))
with open(path, 'w', encoding='utf-8', newline='\n') as f:
    f.write('[\n' + ',\n'.join(json.dumps(t, ensure_ascii=False) for t in out) + '\n]\n')
print(len(out), 'teams after corrections')
