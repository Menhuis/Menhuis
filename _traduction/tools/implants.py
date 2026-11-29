import sys,re
# nom anglais -> (nom français, genre)
N={
"MOTL implant":("implant MOTL","m"),"V.O.I.D. implant":("implant V.O.I.D.","m"),"amber implant":("implant ambre","m"),
"calamity implant":("implant de calamité","m"),"cat eye implant":("implant œil de chat","m"),"celerity implant":("implant de célérité","m"),
"data implant":("implant de données","m"),"dawn implant":("implant Dawn","m"),"destruction implant":("implant de destruction","m"),
"devil's implant":("implant du diable","m"),"genius implant":("implant de génie","m"),"ghastly implant":("implant macabre","m"),
"ghost implant":("implant fantôme","m"),"golden rabbit implant":("implant lapin doré","m"),"haste implant":("implant de hâte","m"),
"havoc implant":("implant de ravage","m"),"lethality implant":("implant de létalité","m"),"mastery implant":("implant de maîtrise","m"),
"mortality implant":("implant de mortalité","m"),"nerotonin-2b serum":("sérum de Nérotonine-2b","m"),"nerotonin-2b virus":("virus Nérotonine-2b","m"),
"nerotonin-4b serum":("sérum de Nérotonine-4b","m"),"nerotonin-V serum":("sérum de Nérotonine-V","m"),"prosperity implant":("implant de prospérité","m"),
"scrutiny implant":("implant d'examen","m"),"super seducer implant":("implant super séducteur","m"),"trinity implant":("implant trinité","m"),
"ultra boost implant":("implant Ultra Boost","m"),"versatility implant":("implant de polyvalence","m"),"voidtech AI implant":("implant IA Voidtech","m"),
"voidtech arm":("bras Voidtech","m"),"voidtech ear":("oreille Voidtech","f"),"voidtech eye":("œil Voidtech","m"),"voidtech half-cycler":("demi-cycleur Voidtech","m"),
"voidtech heart":("cœur Voidtech","m"),"voidtech kidney":("rein Voidtech","m"),"voidtech leg":("jambe Voidtech","f"),"voidtech liver":("foie Voidtech","m"),
"voidtech lung":("poumon Voidtech","m"),"voidtech nose":("nez Voidtech","m"),"voidtech spine":("colonne vertébrale Voidtech","f"),"voidtech stomach":("estomac Voidtech","m"),
"volatile implant":("implant volatil","m"),"x-dusk implant":("implant X-Dusk","m"),"x-hyper implant":("implant X-Hyper","m"),
"x-ironskin implant":("implant X-Ironskin","m"),"x-perception implant":("implant X-Perception","m"),"x-violence implant":("implant X-Violence","m"),
}
L={k.lower():v for k,v in N.items()}
def un(v): return ('une ' if v[1]=='f' else 'un ')+v[0]
def le(v):
    n=v[0]
    if n[0] in 'aeiouéœAEIOUÉ': return "l'"+n
    return ('la ' if v[1]=='f' else 'le ')+n
def du(v):
    n=v[0]
    if n[0] in 'aeiouéœAEIOUÉ': return "de l'"+n
    return ('de la ' if v[1]=='f' else 'du ')+n
pats=[
 (r'install (?:an? )?(.+)', lambda v:'installer '+un(v)),
 (r'remove (?:an? )?(.+)', lambda v:'retirer '+le(v)),
 (r'Install (?:an? )?(.+)\.', lambda v:'Installer '+un(v)+'.'),
 (r'Remove (?:an? )?(.+)\.', lambda v:'Retirer '+le(v)+'.'),
 (r'Installing (?:an? )?(.+)\.', lambda v:'Installation '+du(v)+'.'),
 (r'Removing (?:an? )?(.+)\.', lambda v:'Retrait '+du(v)+'.'),
 (r'An installed (.+)\.', lambda v:('Une ' if v[1]=='f' else 'Un ')+v[0]+(' installée.' if v[1]=='f' else ' installé.')),
 (r'an? (.+)', lambda v:un(v)),
 (r'(.+)', lambda v:v[0]),
]
done=set()
import glob
for f in glob.glob(sys.argv[1]+'/fr/*.txt'):
    if f.endswith('zz_implants.txt'): continue
    for l in open(f): done.add(l.split('\t')[0])
for l in open(sys.argv[2]):
    i,t=l.rstrip('\n').split('\t',1)
    if i in done: continue
    for p,fn in pats:
        m=re.fullmatch(p,t)
        if m and m.group(1).lower() in L:
            print(i+'\t'+fn(L[m.group(1).lower()])); break
