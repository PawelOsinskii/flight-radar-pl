"""Step 1: clubs of the top division of every UEFA country with their stadium (Wikidata, CC0) -> teams-raw.json.
Run in a work folder next to wd.py:  python tools/teams_wikidata.py
"""
import json, sys, collections
sys.path.insert(0,'.'); sys.stdout.reconfigure(encoding='utf-8')
from wd import run
L = {
 "Q210183":("AL","Kategoria Superiore"),"Q257282":("AD","Primera Divisió"),"Q237181":("AM","Armenian Premier League"),
 "Q219592":("AT","Austrian Bundesliga"),"Q326859":("AZ","Azerbaijan Premier League"),"Q244464":("BY","Belarusian Premier League"),
 "Q216022":("BE","Belgian Pro League"),"Q391006":("BA","Premier League of Bosnia and Herzegovina"),"Q12837728":("BG","Bulgarian First League"),
 "Q162604":("HR","Croatian Football League"),"Q155965":("CY","Cypriot First Division"),"Q217016":("CZ","Czech First League"),
 "Q204752":("DK","Danish Superliga"),"Q9448":("GB-ENG","Premier League"),"Q239738":("EE","Meistriliiga"),"Q739479":("FO","Faroe Islands Premier League"),
 "Q220875":("FI","Veikkausliiga"),"Q13394":("FR","Ligue 1"),"Q219007":("GE","Erovnuli Liga"),"Q82595":("DE","Bundesliga"),
 "Q1522963":("GI","Gibraltar National League"),"Q235114":("GR","Super League Greece"),"Q276085":("HU","Nemzeti Bajnokság I"),
 "Q210836":("IS","Besta deild karla"),"Q831202":("IE","League of Ireland Premier Division"),"Q477309":("IL","Israeli Premier League"),
 "Q15804":("IT","Serie A"),"Q326422":("KZ","Kazakhstan Premier League"),"Q978160":("XK","Football Superleague of Kosovo"),
 "Q308798":("LV","Latvian Higher League"),"Q245252":("LU","Luxembourg National Division"),"Q318480":("MT","Maltese Premier League"),
 "Q384531":("MD","Moldovan Super Liga"),"Q271271":("ME","Montenegrin First League"),"Q167541":("NL","Eredivisie"),
 "Q275189":("MK","Macedonian First League"),"Q277945":("GB-NIR","NIFL Premiership"),"Q201671":("NO","Eliteserien"),
 "Q44763":("PL","Ekstraklasa"),"Q182994":("PT","Primeira Liga"),"Q237753":("RO","Liga I"),"Q182165":("RU","Russian Premier League"),
 "Q387662":("SM","Campionato Sammarinese"),"Q14377162":("GB-SCT","Scottish Premiership"),"Q235307":("RS","Serbian SuperLiga"),
 "Q238113":("SK","Slovak First League"),"Q275005":("SI","Slovenian PrvaLiga"),"Q324867":("ES","La Liga"),"Q202243":("SE","Allsvenskan"),
 "Q202699":("CH","Swiss Super League"),"Q485568":("TR","Süper Lig"),"Q206073":("UA","Ukrainian Premier League"),"Q218555":("GB-WLS","Cymru Premier"),
}
vals = " ".join("wd:"+q for q in L)
rows = run("""SELECT ?club ?clubLabel ?league ?venueLabel ?vcoord ?hcoord ?cityLabel ?vcityLabel ?short ?dissolved WHERE {
  VALUES ?league { %s }
  ?club wdt:P118 ?league .
  ?club wdt:P31/wdt:P279* wd:Q476028 .
  OPTIONAL { ?club wdt:P576 ?dissolved }
  OPTIONAL { ?club wdt:P115 ?venue . ?venue wdt:P625 ?vcoord . OPTIONAL { ?venue wdt:P131 ?vcity } }
  OPTIONAL { ?club wdt:P159 ?city . OPTIONAL { ?city wdt:P625 ?hcoord } }
  OPTIONAL { ?club wdt:P1813 ?short . FILTER(LANG(?short)="en") }
  SERVICE wikibase:label { bd:serviceParam wikibase:language "en". }
}""" % vals)
print('rows', len(rows))
def pt(s):
    s=s[s.index('(')+1:s.index(')')].split(); return float(s[1]), float(s[0])
clubs={}
for r in rows:
    if 'dissolved' in r: continue
    q=r['club']['value'].split('/')[-1]
    lg=r['league']['value'].split('/')[-1]
    c=clubs.setdefault(q,{"id":q,"name":r['clubLabel']['value'],"leagues":set(),"venue":None,"lat":None,"lon":None,"city":None,"short":None})
    c['leagues'].add(lg)
    if 'vcoord' in r and c['lat'] is None:
        c['lat'],c['lon']=pt(r['vcoord']['value']); c['venue']=r.get('venueLabel',{}).get('value'); c['city']=r.get('vcityLabel',{}).get('value')
    if c['city'] is None and 'cityLabel' in r: c['city']=r['cityLabel']['value']
    if c['lat'] is None and 'hcoord' in r: c['lat'],c['lon']=pt(r['hcoord']['value']); c['hq']=True
    if 'short' in r and not c['short']: c['short']=r['short']['value']
out=[]
for c in clubs.values():
    if c['lat'] is None or c['name'].startswith('Q'): continue
    lg=sorted(c['leagues'])[0]
    cc,ln=L[lg]
    out.append({"id":c['id'],"name":c['name'],"short":c['short'],"country":cc,"league":ln,"venue":c['venue'],"city":c['city'],"lat":round(c['lat'],5),"lon":round(c['lon'],5)})
out.sort(key=lambda x:(x['country'],x['name']))
json.dump(out, open('teams-raw.json','w',encoding='utf-8'), ensure_ascii=False, indent=0)
cnt=collections.Counter(x['country'] for x in out)
print(len(out), dict(sorted(cnt.items())))
print('no venue', sum(1 for x in out if not x['venue']))
for x in out:
    if x['country'] in ('IT','PL','NL'): print(x['country'], x['name'], '|', x['venue'], '|', x['city'])
