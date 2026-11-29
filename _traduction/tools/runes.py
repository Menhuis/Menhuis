import re,sys,glob
N={"bulwark":"rempart","devastation":"dévastation","evasion":"esquive","flame":"flamme","fortitude":"robustesse","frost":"givre","fury":"furie","havoc":"ravage","precision":"précision","regeneration":"régénération","resistance":"résistance","sharpness":"tranchant","swiftness":"célérité","thunder":"tonnerre","vampirism":"vampirisme","vitality":"vitalité","warding":"protection"}
D={"A blazing rune stone that quickens the hand of its bearer.":"Une pierre runique ardente qui accélère la main de son porteur.",
"A calm, focused rune stone that steadies aim at range.":"Une pierre runique calme et concentrée qui stabilise la visée à distance.",
"A calming rune stone that protects the mind.":"Une pierre runique apaisante qui protège l'esprit.",
"A crackling rune stone of lightning that can briefly paralyze a struck foe.":"Une pierre runique crépitante d'éclairs qui peut brièvement paralyser l'ennemi touché.",
"A dark crimson rune stone that drains life from struck foes.":"Une pierre runique pourpre sombre qui draine la vie des ennemis touchés.",
"A dense rune stone that absorbs incoming damage.":"Une pierre runique dense qui absorbe les dégâts reçus.",
"A freezing rune stone that chills struck enemies.":"Une pierre runique glaciale qui refroidit les ennemis touchés.",
"A keen rune stone that hones edges to cut through the toughest armor.":"Une pierre runique acérée qui affûte les lames pour trancher les armures les plus résistantes.",
"A light rune stone that enhances agility.":"Une pierre runique légère qui améliore l'agilité.",
"A massive protective rune that reduces all damage taken.":"Une rune protectrice massive qui réduit tous les dégâts subis.",
"A pulsating green rune stone that hastens wound healing.":"Une pierre runique verte et pulsante qui accélère la guérison des blessures.",
"A sturdy rune stone that reinforces armor durability.":"Une pierre runique solide qui renforce la durabilité de l'armure.",
"A swift rune stone that makes the wearer lighter on their feet.":"Une pierre runique vive qui rend son porteur plus léger sur ses pieds.",
"A violent rune stone that channels destructive force outward.":"Une pierre runique violente qui projette une force destructrice vers l'extérieur.",
"A volatile rune stone that amplifies ranged projectile damage.":"Une pierre runique instable qui amplifie les dégâts des projectiles.",
"A warm rune stone that bolsters defenses against disease.":"Une pierre runique chaude qui renforce les défenses contre les maladies.",
"An incandescent rune stone that wreaths strikes in scorching fire.":"Une pierre runique incandescente qui enveloppe les coups d'un feu brûlant."}
for f in sys.argv[1:]:
    for l in open(f):
        l=l.rstrip('\n')
        if '\t' not in l: continue
        i,t=l.split('\t',1)
        m=re.fullmatch(r'([Rr])une of (\w+)( (?:I|II|III|IV|V))?',t)
        if m and m.group(2).lower() in N:
            print(f"{i}\t{'R' if m.group(1)=='R' else 'r'}une de {N[m.group(2).lower()]}{m.group(3) or ''}"); continue
        m=re.fullmatch(r'craft rune of (\w+)( (?:I|II|III|IV|V))',t)
        if m and m.group(1).lower() in N: print(f"{i}\tfabriquer une rune de {N[m.group(1).lower()]}{m.group(2)}"); continue
        m=re.fullmatch(r'Crafting rune of (\w+)( (?:I|II|III|IV|V))\.',t)
        if m and m.group(1).lower() in N: print(f"{i}\tFabrique une rune de {N[m.group(1).lower()]}{m.group(2)}."); continue
        m=re.fullmatch(r'Inscribe a Rank ([IVX]+) Rune of (\w+) for socketing into (weapons|armors?)\.',t)
        if m and m.group(2).lower() in N: print(f"{i}\tGraver une rune de {N[m.group(2).lower()]} de rang {m.group(1)} à sertir dans {'les armes' if m.group(3)=='weapons' else 'les armures'}."); continue
        m=re.fullmatch(r'(.+?) Rank ([IVX]+) rune - apply to (a weapon|armor) at a Runic Station\.',t)
        if m and m.group(1) in D:
            tgt="une arme" if m.group(3)=="a weapon" else "une armure"
            print(f"{i}\t{D[m.group(1)]} Rune de rang {m.group(2)} — à appliquer sur {tgt} à une station runique.")
