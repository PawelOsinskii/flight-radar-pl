import json, sys, urllib.request, urllib.parse
def run(q):
    url = "https://query.wikidata.org/sparql?format=json&query=" + urllib.parse.quote(q)
    req = urllib.request.Request(url, headers={"User-Agent": "flight-radar-pl/1.0 (personal project; one-off data build)"})
    return json.load(urllib.request.urlopen(req, timeout=180))['results']['bindings']
