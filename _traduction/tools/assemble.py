# usage: assemble.py en2.json uniq.json frdir outdir
import json,os,re,sys,glob,shutil
from xml.sax.saxutils import escape
en=json.load(open(sys.argv[1])); uniq=json.load(open(sys.argv[2])); FR=sys.argv[3]; OUT=sys.argv[4]
SKIP={'2798478679'}
tr={}
for f in sorted(glob.glob(os.path.join(FR,'*.txt'))):
    for line in open(f,encoding='utf-8'):
        line=line.rstrip('\n')
        if not line or line.startswith('#') or '\t' not in line: continue
        i,t=line.split('\t',1)
        if i.strip().isdigit(): tr[uniq[int(i)]]=t.replace('\\n','\n')
PH=re.compile(r'\{[^}]*\}|\[[A-Za-z_]+\]|<[^>]+>|&\w+;|%\w')
bad=[]
for e,f in tr.items():
    if sorted(PH.findall(e))!=sorted(PH.findall(f)): bad.append((e,f))
def val(s):
    # keep inline markup that came from xml children; escape bare & and <
    if '<' in s and re.search(r'</?\w', s): return s.replace('&','&amp;').replace('&amp;amp;','&amp;')
    return escape(s)
if os.path.isdir(OUT): shutil.rmtree(OUT)
os.makedirs(os.path.join(OUT,'About'))
lf=[]; deps=[]; ntr=0; names=[]
for mid,m in sorted(en.items(), key=lambda x:x[1]['name'].lower()):
    if mid in SKIP: continue
    miss=set(m['missing']); wrote=False
    base=os.path.join(OUT,'Mods',mid,'Languages','French')
    for grp,sub in (('keyed','Keyed'),('definj','DefInjected')):
        for f,d in m[grp].items():
            items=[(k,tr[v]) for k,v in d.items() if k in miss and v in tr]
            if not items: continue
            p=os.path.join(base,sub,f); os.makedirs(os.path.dirname(p),exist_ok=True)
            with open(p,'w',encoding='utf-8') as fh:
                fh.write('<?xml version="1.0" encoding="utf-8"?>\n<LanguageData>\n')
                for k,t in items: fh.write('  <%s>%s</%s>\n'%(k,val(t),k)); ntr+=1
                fh.write('</LanguageData>\n')
            wrote=True
    if wrote:
        lf.append((m['packageId'].lower(),'Mods/%s'%mid,m['name'])); deps.append(m['packageId']); names.append(m['name'])
vers=['1.5','1.6','1.7']
with open(os.path.join(OUT,'LoadFolders.xml'),'w',encoding='utf-8') as fh:
    fh.write('<?xml version="1.0" encoding="utf-8"?>\n<loadFolders>\n')
    for v in vers:
        fh.write('  <v%s>\n    <li>/</li>\n'%v)
        for pid,path,n in lf: fh.write('    <li IfModActive="%s">%s</li> <!-- %s -->\n'%(escape(pid),path,escape(n).replace('--','-')))
        fh.write('  </v%s>\n'%v)
    fh.write('</loadFolders>\n')
desc='Traduction française des mods suivants (chaque traduction ne se charge que si le mod est actif) :\n\n'+'\n'.join('- '+n for n in names)
with open(os.path.join(OUT,'About','About.xml'),'w',encoding='utf-8') as fh:
    fh.write('<?xml version="1.0" encoding="utf-8"?>\n<ModMetaData>\n  <name>Traduction FR - Mes mods</name>\n  <author>Menhuis</author>\n  <packageId>Menhuis.TraductionFR.MesMods</packageId>\n  <supportedVersions>\n')
    for v in vers: fh.write('    <li>%s</li>\n'%v)
    fh.write('  </supportedVersions>\n  <description>%s</description>\n  <loadAfter>\n'%escape(desc))
    for d in deps: fh.write('    <li>%s</li>\n'%escape(d))
    fh.write('  </loadAfter>\n</ModMetaData>\n')
print('traduits: %d/%d uniques, %d entrees, %d mods, placeholders suspects: %d'%(len(tr),len(uniq),ntr,len(lf),len(bad)))
for e,f in bad[:40]: print('  EN:',e[:120],'\n  FR:',f[:120])
