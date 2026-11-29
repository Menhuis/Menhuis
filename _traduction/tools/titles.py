import re,sys,glob
P={
"Everything spent on the arm that swings. Strength with an edge put on it, and no second answer to anything.":"Tout investi dans le bras qui frappe. De la force avec un tranchant, et aucune autre réponse à quoi que ce soit.",
"The blade still argues back. They win more of those arguments than they lose now, which is new.":"La lame discute encore. Mais désormais, ils gagnent plus de ces disputes qu'ils n'en perdent, ce qui est nouveau.",
"No one has heard of them yet, and that is fair enough.":"Personne n'a encore entendu parler d'eux, et c'est bien normal.",
"The one people send for when it matters locally.":"Celui qu'on fait venir quand c'est important, dans la région.",
"Armour is a suggestion. What they hit stops being a problem in one motion, and anyone who has seen it knows to stand clear.":"L'armure n'est qu'une suggestion. Ce qu'ils frappent cesse d'être un problème en un seul geste, et quiconque l'a vu sait qu'il faut s'écarter.",
"The name travels now. It gets repeated by people who have never met them.":"Le nom voyage désormais. Il est répété par des gens qui ne les ont jamais rencontrés.",
"Fire finds nothing to hold on them. Flame that touches this one gutters out on its own, and they carry on with whatever they were doing rather than break off to beat at themselves. Heat still burns; they simply do not catch.":"Le feu ne trouve aucune prise sur eux. La flamme qui les touche s'éteint d'elle-même, et ils poursuivent ce qu'ils faisaient au lieu de s'interrompre pour l'étouffer. La chaleur brûle toujours ; simplement, ils ne s'enflamment pas.",
"Spoken of well beyond here, and not always kindly by those walking the same road.":"On en parle bien au-delà d'ici, et pas toujours en bien parmi ceux qui suivent la même voie.",
"Strength with no practical limit left. No guard holds, no weapon survives the parry, and nothing remains that a single swing does not settle.":"Une force qui n'a plus de limite réelle. Aucune garde ne tient, aucune arme ne survit à la parade, et il ne reste rien qu'un seul coup ne règle.",
"A name people grow up hearing. Those below look up, and those in the same art cannot quite share a roof with them.":"Un nom qu'on entend en grandissant. Ceux d'en dessous lèvent les yeux, et ceux du même art ont du mal à partager un toit avec eux.",
"Children are told about people like this. There is no one left above to look up to, and no one in the same art who can stand near them without feeling it.":"On raconte aux enfants des histoires sur des gens comme eux. Il ne reste personne au-dessus à admirer, et personne du même art ne peut se tenir près d'eux sans le ressentir.",
"Everything spent on the hand that steadies. Distance is not a disadvantage to them, it is where they would rather the fight happened.":"Tout investi dans la main qui stabilise. La distance n'est pas un désavantage pour eux, c'est là qu'ils préfèrent que le combat ait lieu.",
"The shot lands more often than not, and the ones that miss still teach them something.":"Le tir porte le plus souvent, et ceux qui manquent leur apprennent encore quelque chose.",
"They pick which part of a target they want and take it. Cover is a delay rather than a defence.":"Ils choisissent la partie de la cible qu'ils veulent et la prennent. Un abri n'est qu'un délai, pas une défense.",
"Range has stopped meaning anything. If they can see it, it is already decided, and most things never learn where the shot came from.":"La portée ne veut plus rien dire. S'ils peuvent le voir, c'est déjà décidé, et la plupart des cibles n'apprennent jamais d'où venait le tir.",
"Everything spent on the mind that shapes force. Where a swordsman trains an arm, this one trains understanding, and understanding does not tire.":"Tout investi dans l'esprit qui façonne la force. Là où un épéiste entraîne son bras, celui-ci entraîne sa compréhension, et la compréhension ne se fatigue pas.",
"The weave holds when they ask it to. Usually.":"La trame tient quand ils le lui demandent. En général.",
"They rewrite the conditions of a fight, and everyone else adapts to the new ones.":"Ils réécrivent les conditions d'un combat, et tous les autres s'adaptent aux nouvelles.",
"Their art no longer turns on its wielder: the great workings that drop lesser casters into a psychic coma leave them standing. Only the heat of an overdrawn mind can still bring them down.":"Leur art ne se retourne plus contre eux : les grands sorts qui plongent les lanceurs moindres dans un coma psychique les laissent debout. Seule la chaleur d'un esprit surmené peut encore les abattre.",
"Intellect at a scale that has stopped resembling study. What they know how to do to a place, they do, and the place gets no say in it.":"Un intellect d'une telle ampleur qu'il ne ressemble plus à de l'étude. Ce qu'ils savent faire à un lieu, ils le font, et le lieu n'a pas son mot à dire.",
"Everything spent on presence. A room rearranges itself around them, and they very rarely need to raise it.":"Tout investi dans la présence. Une pièce se réorganise autour d'eux, et ils ont très rarement besoin d'élever la voix.",
"People listen a little longer than they meant to.":"Les gens écoutent un peu plus longtemps qu'ils ne l'avaient prévu.",
"Rooms go their way. Negotiations end where they had decided they would end before anyone sat down.":"Les assemblées vont dans leur sens. Les négociations se terminent là où ils l'avaient décidé avant même que quiconque ne s'assoie.",
"They no longer persuade, they state, and the world reorganises. Refusing has stopped occurring to people.":"Ils ne persuadent plus, ils énoncent, et le monde se réorganise. L'idée de refuser ne vient plus à personne.",
}
def stat(p):
    m=re.fullmatch(r'\+(\d+)% move speed and melee dodge\.',p)
    if m: return f"+{m.group(1)} % de vitesse de déplacement et d'esquive au corps à corps."
    m=re.fullmatch(r'-(\d+)% aiming time\.',p)
    if m: return f"-{m.group(1)} % de temps de visée."
    m=re.fullmatch(r'\+(\d+)% armour, sharp and blunt\.',p)
    if m: return f"+{m.group(1)} % d'armure, tranchante et contondante."
    m=re.fullmatch(r'-(\d+)% mental break threshold, \+(\d+)% pain tolerance\.',p)
    if m: return f"-{m.group(1)} % de seuil de crise mentale, +{m.group(2)} % de tolérance à la douleur."
done=set()
for f in glob.glob(sys.argv[1]+'/fr/*.txt'):
    if f.endswith('zz_titles.txt'): continue
    for l in open(f): done.add(l.split('\t')[0])
miss=set()
for c in sorted(glob.glob(sys.argv[1]+'/chunks/b*.txt')):
    for l in open(c):
        i,_,t=l.rstrip('\n').partition('\t')
        if not i.isdigit() or i in done or '\\n\\n' not in t: continue
        ps=t.split('\\n\\n'); out=[]
        ok=True
        for p in ps:
            r=P.get(p) or stat(p)
            if not r: ok=False; miss.add(p); break
            out.append(r)
        if ok: print(i+'\t'+'\\n\\n'.join(out))
if miss: sys.stderr.write('MISSING:\n'+'\n'.join(sorted(miss))[:3000]+'\n')
