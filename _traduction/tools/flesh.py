import re,sys,glob
P={"arm":("bras","m"),"hand":("main","f"),"finger":("doigt","m"),"toe":("orteil","m"),"foot":("pied","m"),"leg":("jambe","f"),"heart":("cœur","m"),"lung":("poumon","m"),"kidney":("rein","m"),"liver":("foie","m"),"eye":("œil","m"),"ear":("oreille","f"),"nose":("nez","m"),"jaw":("mâchoire","f"),"stomach":("estomac","m"),"tongue":("langue","f"),"spine":("colonne vertébrale","f")}
SUF=" Il peut être installé sans danger chez les colons suivant une idéoreligion de façonnage de chair, mais provoquera des infections par rejet chez les autres."
SUFf=SUF.replace("Il peut être installé","Elle peut être installée")
def adj(g): return "façonné" if g=="m" else "façonnée"
def art(n,g):
    if n[0] in "aeiouœ": return "un " if g=="m" else "une "
    return "un " if g=="m" else "une "
for f in sys.argv[1:]:
    for l in open(f):
        l=l.rstrip('\n')
        if '\t' not in l: continue
        i,t=l.split('\t',1)
        m=re.fullmatch(r'fleshcrafted (\w+)',t)
        if m and m.group(1) in P:
            n,g=P[m.group(1)]; print(f"{i}\t{n} {adj(g)}"); continue
        m=re.fullmatch(r'A biological human (\w+), fleshcrafted from a corpse\. This can be.*',t)
        if m and m.group(1) in P:
            n,g=P[m.group(1)]; print(f"{i}\t{'Un' if g=='m' else 'Une'} {n} humain biologique{'' if g=='m' else 'e'}, {adj(g)} à partir d'un cadavre.{SUF if g=='m' else SUFf}".replace("humain biologiquee","humaine biologique")); continue
        m=re.fullmatch(r'install fleshcrafted (\w+)',t)
        if m and m.group(1) in P:
            n,g=P[m.group(1)]; print(f"{i}\tinstaller {art(n,g)}{n} {adj(g)}"); continue
        m=re.fullmatch(r'Install a fleshcrafted (\w+)\. This can be.*',t)
        if m and m.group(1) in P:
            n,g=P[m.group(1)]; print(f"{i}\tInstaller {art(n,g)}{n} {adj(g)}.{SUF if g=='m' else SUFf}"); continue
        m=re.fullmatch(r'a fleshcrafted (\w+)',t)
        if m and m.group(1) in P:
            n,g=P[m.group(1)]; print(f"{i}\t{art(n,g)}{n} {adj(g)}"); continue
        m=re.fullmatch(r'An installed fleshcrafted (\w+)\.',t)
        if m and m.group(1) in P:
            n,g=P[m.group(1)]; print(f"{i}\t{'Un' if g=='m' else 'Une'} {n} {adj(g)} installé{'' if g=='m' else 'e'}."); continue
        m=re.fullmatch(r'Installing fleshcrafted (\w+)\.',t)
        if m and m.group(1) in P:
            n,g=P[m.group(1)]; print(f"{i}\tInstalle {art(n,g)}{n} {adj(g)}."); continue
