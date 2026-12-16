"""Step 2: teams of the fixture lists (fixturedownload.com feeds saved in fx/*.json) matched to clubs, or looked up on Wikidata
(Championship, cups, national teams) -> resolved.json.  Run after step 1:  python tools/teams_fixtures.py
"""
import json,glob,os,re,unicodedata,sys,time,urllib.request,urllib.parse
sys.stdout.reconfigure(encoding='utf-8')
UA={"User-Agent":"flight-radar-pl/1.0 (personal project; one-off data build)"}
teams=json.load(open('teams-raw.json',encoding='utf-8'))
LGC={'epl':'GB-ENG','championship':'GB-ENG','la-liga':'ES','serie-a':'IT','bundesliga':'DE','ligue-1':'FR','eredivisie':'NL','primeira-liga':'PT','scottish-premiership':'GB-SCT','super-lig':'TR'}
NAMES={'epl':'Premier League','championship':'Championship','la-liga':'La Liga','serie-a':'Serie A','bundesliga':'Bundesliga','ligue-1':'Ligue 1','eredivisie':'Eredivisie','primeira-liga':'Primeira Liga','scottish-premiership':'Scottish Premiership','super-lig':'Süper Lig'}
FILL=set("fc afc cf ac as ss ssc sc sv fk sk bk if ff cd ud rcd rc sd ca club calcio de del the football futbol united city a of spor kulubu jk fsv tsv vfb vfl tsg sl cp hsc ogc losc estac athletic kv krc rsc".split())
def words(s):
    s=unicodedata.normalize('NFKD',(s or '').replace('ł','l')).encode('ascii','ignore').decode().lower()
    return [w for w in re.split(r'[^a-z0-9]+',s) if w and w not in FILL and not re.match(r'^(18|19|20)\d\d$',w)]
def sim(a,b):
    x,y=words(a),words(b)
    if not x or not y: return 0
    h=0
    for w in x:
        if w in y: h+=1
        elif len(w)>=3 and any(len(v)>=3 and (v.startswith(w) or w.startswith(v)) for v in y): h+=0.8
    return h/min(len(x),len(y))
def match(name,venue,cc):
    best,top=None,0
    for t in teams:
        if cc and t['country']!=cc: continue
        s=sim(name,t['name'])
        if venue and t.get('venue'): s=max(s,0.9*sim(venue,t['venue'])+(0.1 if s>0 else 0))
        if s>top: top,best=s,t
    return best if top>=0.99 else None
def api(params):
    u="https://www.wikidata.org/w/api.php?format=json&"+urllib.parse.urlencode(params)
    for i in range(6):
        try: return json.load(urllib.request.urlopen(urllib.request.Request(u,headers=UA),timeout=60))
        except Exception as e: print('  wait',e); time.sleep(5*(i+1))
    raise SystemExit('api down')
def claim(ent,p):
    c=ent.get('claims',{}).get(p,[])
    return [x['mainsnak'].get('datavalue',{}).get('value') for x in c if x['mainsnak'].get('datavalue')]
CCODE={}  # wikidata country qid -> iso
def resolve(name,venue,national,cc):
    q = f"{name} national football team" if national else name
    d=api({'action':'wbsearchentities','language':'en','limit':10,'search':q,'type':'item'})
    cands=[x for x in d.get('search',[]) if ('national' in x.get('description','').lower() and 'football' in x.get('description','').lower() and 'women' not in x.get('description','').lower() and 'under' not in x.get('description','').lower()) ] if national else \
          [x for x in d.get('search',[]) if any(k in x.get('description','').lower() for k in ('football club','association football','soccer club','football team','sports club')) and 'women' not in x.get('description','').lower()]
    for c in cands[:3]:
        e=api({'action':'wbgetentities','ids':c['id'],'props':'claims|labels','languages':'en'})['entities'][c['id']]
        vids=[v['id'] for v in claim(e,'P115') if isinstance(v,dict)]
        for vid in vids[:2]:
            ve=api({'action':'wbgetentities','ids':vid,'props':'claims|labels','languages':'en'})['entities'][vid]
            co=claim(ve,'P625')
            if co:
                city=None
                return {'id':c['id'],'name':e.get('labels',{}).get('en',{}).get('value',name),'venue':ve.get('labels',{}).get('en',{}).get('value'),'lat':round(co[0]['latitude'],5),'lon':round(co[0]['longitude'],5),'country':cc}
        time.sleep(0.5)
    return None
extra=[]; aliases={}; unresolved=[]
seen=set()
for f in sorted(glob.glob('fx/*.json')):
    lg=os.path.basename(f)[:-5]
    d=json.load(open(f,encoding='utf-8'))
    venues={}
    for m in d: venues[m['HomeTeam']]=m['Location']
    for m in d: venues.setdefault(m['AwayTeam'],None)
    for name,venue in venues.items():
        if (lg if lg=='nations-league' else 'club',name) in seen: continue
        seen.add((lg if lg=='nations-league' else 'club',name))
        national= lg=='nations-league'
        cc=LGC.get(lg)
        t=None if national else match(name,venue,cc)
        if t:
            aliases.setdefault(t['id'],set()).add(name); continue
        r=resolve(name,venue,national,cc)
        time.sleep(1)
        if r:
            if any(x['id']==r['id'] for x in teams+extra):
                aliases.setdefault(r['id'],set()).add(name); continue
            r.update({'league': 'National team' if national else NAMES.get(lg,'Europe'), 'city':None})
            if r['country'] is None: r['country']='?'
            r['aliases']=[name]; extra.append(r); print('added',lg,name,'->',r['name'],'|',r['venue'])
        else: unresolved.append((lg,name)); print('UNRESOLVED',lg,name)
json.dump({'extra':extra,'aliases':{k:sorted(v) for k,v in aliases.items()},'unresolved':unresolved},open('resolved.json','w',encoding='utf-8'),ensure_ascii=False,indent=0)
print('extra',len(extra),'unresolved',len(unresolved))
