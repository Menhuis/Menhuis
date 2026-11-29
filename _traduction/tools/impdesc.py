import sys,re,glob
NM={"trinity":"trinité","ghatly":"macabre","celerity":"de célérité","scrutiny":"d'examen","versatility":"de polyvalence","mastery":"de maîtrise",
"calamity":"de calamité","lethality":"de létalité","mortality":"de mortalité","prosperity":"de prospérité","haste":"de hâte","cat eye":"œil de chat",
"ghost":"fantôme","destruction":"de destruction","amber":"ambre","genius":"de génie","golden rabbit":"lapin doré","data":"de données","havoc":"de ravage",
"x-hyper":"X-Hyper","x-perception":"X-Perception","x-ironskin":"X-Ironskin","x-violence":"X-Violence"}
EN={
"Enhances the user's mobility, resistance to trauma and capacity to learn.":"Améliore la mobilité de l'utilisateur, sa résistance aux traumatismes et sa capacité d'apprentissage.",
"Enhances the user's mobility, capacity to learn and resistance to physical trauma.":"Améliore la mobilité de l'utilisateur, sa capacité d'apprentissage et sa résistance aux traumatismes physiques.",
"Enhances the user's mobility.":"Améliore la mobilité de l'utilisateur.",
"Enhances the user's capacity to learn, the user's resistance to trauma and general speed.":"Améliore la capacité d'apprentissage de l'utilisateur, sa résistance aux traumatismes et sa vitesse générale.",
"Enhances the user's capacity to learn, the user's combat skills, general speed and social skills.":"Améliore la capacité d'apprentissage de l'utilisateur, ses compétences de combat, sa vitesse générale et ses compétences sociales.",
"Enhances the user's capacity to learn significantly, along with improved regulations of emotion.":"Améliore nettement la capacité d'apprentissage de l'utilisateur, ainsi que la régulation de ses émotions.",
"Enhances the user's combat skills.":"Améliore les compétences de combat de l'utilisateur.",
"Enhances the user's capacity to learn and combat skills.":"Améliore la capacité d'apprentissage de l'utilisateur et ses compétences de combat.",
"Enhances the user's social skills significantly.":"Améliore nettement les compétences sociales de l'utilisateur.",
"Enhances the user's speed and social skills significantly.":"Améliore nettement la vitesse et les compétences sociales de l'utilisateur.",
"Enhances the user's level of sight, capacity to learn and emotional regulations.":"Améliore la vue de l'utilisateur, sa capacité d'apprentissage et la régulation de ses émotions.",
"Enhances the user's resistance to physical trauma.":"Améliore la résistance de l'utilisateur aux traumatismes physiques.",
}
SER={"Epic":"de la série Épique","Limited Edition":"de la série Édition limitée","Elite":"de la série Élite"}
P2="It is crafted by a worldhopper known only as AdminPwn. Survivors who were able to afford these high class implants paid in a currency known as credits. The implants allowed elite survivors to face up against even some of the most dangerous N-4 variants that plagued the inner city when utilized with other implants that enhance the body."
F2="Il est fabriqué par un voyageur entre les mondes connu seulement sous le nom d'AdminPwn. Les survivants qui pouvaient s'offrir ces implants haut de gamme les payaient dans une monnaie appelée crédits. Combinés à d'autres implants d'amélioration corporelle, ils permettaient aux survivants d'élite d'affronter même certaines des variantes N-4 les plus dangereuses qui infestaient la ville intérieure."
X2="It is part of the X Series of implants. It is crafted by wasteland engineers and surviving Secronom scientists using available modern technology and junkyard materials in order to provide a cheap physical enhancement for survivors who could not afford the higher end implants."
XF="Il fait partie des implants de la série X. Il est fabriqué par des ingénieurs des terres désolées et des scientifiques survivants de Secronom, avec la technologie moderne disponible et des matériaux de récupération, pour offrir une amélioration physique bon marché aux survivants qui ne pouvaient pas s'offrir les implants haut de gamme."
done=set()
for f in glob.glob(sys.argv[1]+'/fr/*.txt'):
    if 'zz_impdesc' in f: continue
    for l in open(f): done.add(l.split('\t')[0])
for l in open(sys.argv[2]):
    i,t=l.rstrip('\n').split('\t',1)
    if i in done: continue
    m=re.fullmatch(r"The ([\w -]+?) implant\. (Enhances[^.]*\.)\\n\\n(.*)",t)
    if not m or m.group(1).lower() not in NM or m.group(2) not in EN: continue
    head="L'implant "+NM[m.group(1).lower()]+". "+EN[m.group(2)]
    rest=m.group(3)
    if rest==X2: print(i+'\t'+head+'\\n\\n'+XF); continue
    m2=re.fullmatch(r"It is part of the (.+?) Series of implants\. (.*)",rest)
    if m2 and m2.group(1) in SER and m2.group(2)==P2:
        print(i+'\t'+head+'\\n\\nIl fait partie des implants '+SER[m2.group(1)]+'. '+F2)
    else: sys.stderr.write('?? '+i+'\n')
