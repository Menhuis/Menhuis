import os,sys,json,re
from lxml import etree
ROOT=sys.argv[1]; en=json.load(open(sys.argv[2]))
P=etree.XMLParser(recover=True,remove_comments=True)
# map packageId -> french key set from [Fr] mods and in-mod French folders
def fr_keys(moddir):
    ks=set()
    for r,ds,fs in os.walk(moddir):
        if re.search(r'Languages/French[^/]*', r.replace("\\","/")):
            for f in fs:
                if f.lower().endswith(".xml"):
                    t=etree.parse(os.path.join(r,f),P).getroot()
                    if t is not None:
                        for c in t:
                            if isinstance(c.tag,str): ks.add(c.tag)
    return ks
frmap={}
for mid in os.listdir(ROOT):
    ab=os.path.join(ROOT,mid,"About","About.xml")
    if not os.path.exists(ab): continue
    a=etree.parse(ab,P).getroot()
    ks=fr_keys(os.path.join(ROOT,mid))
    if not ks: continue
    name=a.findtext("name") or ""
    if "[Fr]" in name:
        for li in a.iter("li"):
            if li.text: frmap.setdefault(li.text.strip().lower(),set()).update(ks)
        for d in a.iter("packageId"):
            if d.text: frmap.setdefault(d.text.strip().lower(),set()).update(ks)
    pid=(a.findtext("packageId") or "").strip().lower()
    frmap.setdefault(pid,set()).update(ks)
tot=0; rows=[]
for mid,m in en.items():
    allk={}
    for f,d in list(m["keyed"].items())+list(m["definj"].items()): allk.update(d)
    fk=frmap.get(m["packageId"].lower(),set())
    missing={k:v for k,v in allk.items() if k not in fk}
    words=sum(len(v.split()) for v in missing.values())
    rows.append((words,len(missing),len(allk),mid,m["name"]))
    m["missing"]=sorted(missing)
rows.sort(reverse=True)
for r in rows: print("%6d mots %5d/%5d  %s %s"%r)
print("TOTAL mots manquants", sum(r[0] for r in rows), "chaines", sum(r[1] for r in rows))
json.dump(en,open(sys.argv[3],"w"),ensure_ascii=False)
