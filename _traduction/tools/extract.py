import os, re, sys, json, copy
from lxml import etree
ROOT = sys.argv[1]; OUT = sys.argv[2]
P = etree.XMLParser(recover=True, remove_comments=True, resolve_entities=False, huge_tree=True)
FIELDS = set("""label labelShort labelNoun labelPlural labelFemale labelMale labelFemalePlural labelMalePlural
description descriptionShort jobString reportString gerundLabel verb deathMessage pawnLabel pawnsPlural
leaderTitle fixedName letterLabel letterText baseInspectLine customLabel beginLetter beginLetterLabel
recoveryMessage discoverLetterText discoverLetterLabel labelTendedWell labelTended labelTendedWellInner
labelTendedInner labelSolidTendedWell destroyedLabel destroyedOutLabel permanentLabel instantlyPermanentLabel
labelNounPretty successMessage failMessage inspectString overrideLabel labelSocial chargeNoun
offMessage onMessage letterTitle titleShort title titleFemale titleShortFemale baseDesc
descOverride ingestCommandString ingestReportString ingestReportStringEat useLabel useDuration
pawnSingular pawnsPluralLabel tooltip helpText gizmoLabel gizmoDesc commandLabel commandDesc
labelKey inspectorLabel adjective labelMechanoids labelAnimals approachOrderString approachingReportString
formatString formatStringUnfinalized labelInBrackets meleeDamageLabel missingDesc
customLetterLabel customLetterText rejectInputMessage onMapInstruction""".split())
SKIP_CONTAINERS = {"rulePack","rulesStrings","rulesFiles","rulesRaw","include","nameMaker","nameGenerator",
 "graphicData","texPath","modExtensions"}  # modExtensions kept? skip for safety
def vkey(n):
    m = re.fullmatch(r'v?(\d+)\.(\d+)', n)
    return (int(m.group(1)), int(m.group(2))) if m else None
def ci(d, name):
    if not os.path.isdir(d): return None
    for f in os.listdir(d):
        if f.lower()==name.lower(): return os.path.join(d,f)
    return None
def load_folders(mod):
    lf = ci(mod, "LoadFolders.xml") or ci(mod,"LoadFolder.xml")
    out = []
    if lf:
        t = etree.parse(lf, P).getroot()
        vers = []
        if t is not None:
            for v in t:
                if not isinstance(v.tag,str): continue
                k = vkey(v.tag)
                if k and k <= (1,7): vers.append((k,v))
        vers.sort(key=lambda x:x[0], reverse=True)
        for k,v in vers[:2]:
            for li in v:
                p = (li.text or "").strip().strip("/\\")
                full = mod if p in ("","/") else os.path.join(mod, p.replace("\\","/"))
                if os.path.isdir(full) and full not in out: out.append(full)
        if out: return out
    out=[mod]
    c = ci(mod,"Common")
    if c: out.append(c)
    vs = sorted([(vkey(f),f) for f in os.listdir(mod) if vkey(f) and vkey(f)<=(1,7) and os.path.isdir(os.path.join(mod,f))], reverse=True)
    for k,f in vs[:2]:
        out.append(os.path.join(mod,f))
    return out
def walk_xml(d):
    for r,_,fs in os.walk(d):
        for f in sorted(fs):
            if f.lower().endswith(".xml"): yield os.path.join(r,f)
def inner(e):
    s = (e.text or "")
    for c in e: s += etree.tostring(c, encoding="unicode", with_tail=True)
    return s
def has_letters(s): return bool(re.search(r'[A-Za-z]', s or ""))
def merge(parent, child):
    res = copy.deepcopy(parent)
    for a,v in child.attrib.items(): res.set(a,v)
    if child.get("Inherit","").lower()=="false":
        return copy.deepcopy(child)
    cch = [c for c in child if isinstance(c.tag,str)]
    if not cch:
        res.text = child.text
        for c in list(res): res.remove(c)
        return res
    if all(c.tag=="li" for c in cch) and all((c.tag=="li") for c in res if isinstance(c.tag,str)):
        for c in cch: res.append(copy.deepcopy(c))
        return res
    for c in cch:
        ex = [r for r in res if r.tag==c.tag]
        if ex and len([x for x in c if isinstance(x.tag,str)])>0:
            res.replace(ex[0], merge(ex[0], c))
        elif ex:
            res.replace(ex[0], copy.deepcopy(c))
        else:
            res.append(copy.deepcopy(c))
    return res
def collect(e, path, out, extra=frozenset()):
    for c in e:
        if not isinstance(c.tag,str) or c.tag in SKIP_CONTAINERS: continue
        kids = [x for x in c if isinstance(x.tag,str)]
        if c.tag=="li":
            pass
        name = c.tag
        if kids:
            if all(k.tag=="li" for k in kids):
                for i,k in enumerate(kids):
                    kk = [x for x in k if isinstance(x.tag,str)]
                    if kk: collect(k, path+[name,str(i)], out, extra)
            else:
                collect(c, path+[name], out, extra)
        elif (name in FIELDS or name in extra) and has_letters(c.text) and not re.search(r'[/\\]\w', c.text.strip()[:3]):
            out.append((".".join(path+[name]), c.text.strip()))
mods = {}
for mid in sorted(os.listdir(ROOT)):
    mod = os.path.join(ROOT, mid)
    ab = ci(ci(mod,"About") or "", "About.xml") if ci(mod,"About") else None
    if not ab: continue
    a = etree.parse(ab, P).getroot()
    name = (a.findtext("name") or mid).strip(); pid = (a.findtext("packageId") or "").strip()
    folders = load_folders(mod)
    keyed = {}; definj = {}; defs = []; named = {}
    for f in folders:
        lang = ci(f,"Languages"); eng = ci(lang,"English") if lang else None
        if eng:
            for sub in ("Keyed","DefInjected"):
                sd = ci(eng, sub)
                if not sd: continue
                for x in walk_xml(sd):
                    rel = os.path.relpath(x, sd)
                    t = etree.parse(x, P).getroot()
                    if t is None: continue
                    items = [(c.tag, inner(c).strip()) for c in t if isinstance(c.tag,str) and has_letters(inner(c))]
                    tgt = keyed if sub=="Keyed" else definj
                    d = tgt.setdefault(rel, {})
                    for k,v in items: d[k]=v
        dd = ci(f,"Defs")
        if dd:
            for x in walk_xml(dd):
                t = etree.parse(x, P).getroot()
                if t is None: continue
                for e in t:
                    if not isinstance(e.tag,str): continue
                    defs.append((x,e))
                    if e.get("Name"): named[e.get("Name")] = e
    def resolve(e, depth=0):
        p = e.get("ParentName")
        if p and p in named and depth<20:
            return merge(resolve(named[p], depth+1), e)
        return e
    for x,e in defs:
        if e.get("Abstract","").lower()=="true": continue
        dn = e.findtext("defName")
        if not dn: continue
        r = resolve(e)
        out=[]; collect(r, [dn.strip()], out, frozenset({'text','name','summary'}) if e.tag=='ScenarioDef' else frozenset())
        if not out: continue
        dtype = e.tag.split(".")[-1]
        fn = dtype + "/" + os.path.basename(x)
        d = definj.setdefault(fn, {})
        for k,v in out:
            if k.endswith(".defName"): continue
            d[k]=v
    keyed = {k:v for k,v in keyed.items() if v}; definj={k:v for k,v in definj.items() if v}
    if keyed or definj:
        mods[mid] = dict(name=name, packageId=pid, folders=[os.path.relpath(f,ROOT) for f in folders], keyed=keyed, definj=definj)
json.dump(mods, open(OUT,"w"), ensure_ascii=False, indent=1)
