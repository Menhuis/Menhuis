import re,sys
def de(n): return ("d'" if n[0].lower() in "aeiouyéh" and not n.lower().startswith(("ha","he","hi","ho","hu")) else "de ")+n
out=[]
for f in sys.argv[1:]:
    for l in open(f):
        l=l.rstrip('\n')
        if '\t' not in l: continue
        i,t=l.split('\t',1)
        r=None
        m=re.fullmatch(r'(.+) rug',t)
        if m: r="tapis "+de(m.group(1))
        m=re.fullmatch(r'A small size rug made of (.+) leather\.',t)
        if m: r="Un petit tapis en cuir "+de(m.group(1))+"."
        m=re.fullmatch(r'A medium-sized rug made of (.+) leather\.',t)
        if m: r="Un tapis moyen en cuir "+de(m.group(1))+"."
        m=re.fullmatch(r'A large size floor covering made of (.+) leather\.',t)
        if m: r="Un grand revêtement de sol en cuir "+de(m.group(1))+"."
        m=re.fullmatch(r'(\S.*) egg',t)
        if m and len(m.group(1))<30: r="œuf "+de(m.group(1))
        m=re.fullmatch(r'(\S.*) egg \(unfert\.\)',t)
        if m: r="œuf "+de(m.group(1))+" (non féc.)"
        m=re.fullmatch(r'(\S.*) egg \(fert\.\)',t)
        if m: r="œuf "+de(m.group(1))+" (féc.)"
        m=re.fullmatch(r'(?:A fertilized|An?) (.+?) egg\. If all goes well, it should hatch into a baby (.+?)\. It can be eaten raw, but it\'s much better cooked\.',t)
        if m:
            b=m.group(2).replace(" or "," ou un bébé ")
            r="Un œuf "+de(m.group(1))+(" fécondé" if t.startswith("A fertilized") else "")+". Si tout se passe bien, il devrait éclore et donner un bébé "+b+". Il peut être mangé cru, mais il est bien meilleur cuit."
        m=re.fullmatch(r'An? unfertilized (.+?) egg\. It can be eaten raw, but it\'s much better cooked',t+('' if t.endswith('cooked') else ''))
        m=m or re.fullmatch(r'An? unfertilized (.+?) egg\. It can be eaten raw, but it\'s much better cooked\.?',t)
        if m: r="Un œuf "+de(m.group(1))+" non fécondé. Il peut être mangé cru, mais il est bien meilleur cuit."
        m=re.fullmatch(r'(.+) leather',t)
        if m and len(m.group(1))<30: r="cuir "+de(m.group(1))
        m=re.fullmatch(r'An assortment of leather, scales etc\. carved from an? (.+)\.',t)
        if m: r="Un assortiment de cuir, d'écailles, etc., prélevé sur un "+m.group(1)+"."
        if r: out.append(f"{i}\t{r}")
print("\n".join(out))
