# LASTBLOOM : document de conception (état actuel)

Ce document décrit le jeu tel qu'il est maintenant. Le détail des décisions et de leur historique est dans `DECISIONS.md`, les chiffres d'équilibrage dans `BALANCE.md`, la correspondance code / noms affichés dans `GLOSSARY.md`. Les noms ci-dessous sont les noms affichés.

## 1. Pitch

Un puzzle de pose de pièces (façon 1010! / Block Blast) construit comme un roguelike de deckbuilding (façon Balatro) : on pose des *seeds* (graines) sur un jardin, on récolte des lignes, on enchaîne les groupes de même couleur, et chaque pose inflige des dégâts à des nuisibles. Entre deux manches, on passe à la boutique pour améliorer sa build. Ton : jardin cartoon chaleureux, « The last garden still blooms, at the edge of ruin. »

Plateformes : iPad / tablette (cible principale, tactile), navigateur WebGL, desktop. L'interface est entièrement construite à l'exécution.

## 2. Boucle de jeu

1. **Run** : 12 manches (Act 1 : manches 1 à 8, Act 2 : 9 à 12 ; un boss aux manches 4, 8 et 12). Les ennemis de chaque manche sont tirés au hasard à chaque run parmi des rosters de difficulté voisine (les boss dans des listes de boss), sans jamais répéter un roster ; les PV et le budget de chaque manche restent ceux de la courbe. Victoire après la manche 12 ; « Keep Growing » prolonge en mode Endless.
2. **Manche** : on dispose d'un nombre limité de graines (budget). On pose des graines de la main sur la grille. Chaque pose marque des points et inflige des dégâts au nuisible visé (par défaut celui de devant, voir §4). On peut aussi utiliser un outil de jardin avant de poser, et quand un nuisible tombe alors que la manche continue, une carte de **boost** s'ouvre (voir §4b). La manche est gagnée quand tous les ennemis sont vaincus, perdue quand le budget ou les coups possibles sont épuisés.
3. **Fin de manche** : à la fin de chaque manche sauf la dernière, une carte de **pacte** (2 pactes tirés au hasard, à swiper à gauche ou à droite) s'ouvre avant la boutique ; toutes les 3 manches (3, 6, 9…), l'événement « Something happens » prend sa place (une seule carte par ouverture de boutique).
4. **Boutique** entre les manches (voir §6), puis manche suivante.
5. **Fin de run** : écran de victoire ou de défaite ; les déblocages (objets, challenges, niveaux de difficulté) sont décrits dans `PROGRESSION.md`.

## 3. Plateau et pièces

- **Grille** 6×6 (5×5 en Greenhouse). Une case s'appelle une *plot* ; une tuile posée, un *sprout*.
- **Seeds** : 8 formes de 1 à 4 cases (pion, dominos, trominos, carré, trois tétrominos), rotation possible, de 4 couleurs : Poppy, Iris, Sunflower, Fern (2 seulement en Orchard). Le *Joker* prend la couleur utile et porte des tile upgrades ordinaires, comme n'importe quelle graine (sauf celles qui exigent une vraie couleur ou recolorent la graine : Tinted, Chameleon, Dominant, Heritage).
- **Seed Bag** (le deck) : 10 graines au minimum ; on en pioche une **main de 3** (4 avec un fertilizer). Un *Shuffle* limité renouvelle la main. Si aucune graine de la main ne peut être posée et plus de Shuffle, le run se termine.
- **Harvest** : une ligne ou colonne pleine est récoltée (les tuiles disparaissent). Plusieurs lignes d'une même pose valent de plus en plus (3, 6, 9 points par case). Vider toute la grille double le score de la pose.
- **Plots spéciales** : dorées (bonus fixe), zones de multiplicateur, teintées, verrouillées, gelées, empoisonnées (effets des ennemis et de la météo).
- **Tile upgrades (sprouts enchantés)** : une tuile d'une graine peut porter une amélioration (89 : bonus de points, de Mult, de Pollen, effets de voisinage, de ligne, de combat…). Une graine peut en porter une par tuile.

## 4. Score et dégâts

- Chaque pose produit un total de **points (chips) × Mult**. Les groupes de même couleur connectés rapportent un bonus par case ; les lignes récoltées, les plots dorées et les tile upgrades ajoutent des points ; les fertilizers ajoutent surtout du **Mult** (additif, ou multiplicatif ×2, ×3…). Les points se convertissent en Mult à raison de 12 points pour 1 Mult quand un effet est exprimé en Mult.
- Le score de la pose est infligé comme **dégâts** au nuisible **visé** : toucher un nuisible dans la bande du haut le désigne (carte dorée derrière lui, réticule rouge dessiné à la main autour de lui) ; sans cible, ou quand la cible meurt, c'est le premier vivant (« de devant »). Les surplus passent au suivant selon les effets. Un score négatif soigne la cible choisie.
- **Mastery** : chaque forme et chaque couleur a un niveau qui renforce les graines correspondantes ; les upgrades et packs de Mastery les font monter.

## 4b. Outils de jardin et boosts (choix en manche)

- **Outils de jardin** : un ceinturon de **2 emplacements**, outils à usage unique, utilisables en manche avant de poser une graine (pas pendant qu'une carte attend une réponse) : *Shears* (coupe une tuile, sans score ; ni tuile verrouillée ni Bastion), *Trowel* (déplace une tuile vers un plot vide), *Watering Can* (change une graine de la main), *Scarecrow* (les nuisibles sautent leur prochain Shuffle). Obtenus par le **Tool Pack** du Workshop ou le boost Toolbox ; sauvegardés. Le Watering Can et la Trowel sont animés (vol depuis le ceinturon ; gouttes et échange, ou arc de la tuile vers son nouveau plot) ; l'infobulle de chaque outil dit ce qu'il fait (appui sur l'outil).
- **Boosts** : quand un nuisible tombe et que la manche continue, carte de 3 parmi Sunburst (+4 Mult sur les 4 prochaines graines), Rooted (+1 Mult sur toutes les graines de la manche), Windfall (+3 graines), Second Wind (+1 Shuffle), Pollen Burst (+6 Pollen), Toolbox (un outil, si le ceinturon a de la place). Que des avantages ; pas de pose tant que la carte attend.
- **Pactes** : 22 pactes, effets fixes, sans hasard, sur la manche suivante (graines, Mult, Pollen, Shuffles, outils, météo contre des PV d'ennemis en plus ou en moins) ; la liste complète est dans le wiki (page « Choices in a round »).
- Les cartes (pacte, boost, événement) passent par le même écran de carte ; elles sont actives dans le jeu, désactivées par défaut dans les tests et le simulateur.

## 5. Ennemis, météo, challenges

- **Ennemis** (16) : Withered Stalk (base), Bramble, Blightmoth, Rotbloom, Crow, Creeping Root, Root Leech, Inkcap, … chacun avec un rôle (Baseline, Creator, Reactor, Boss) et un effet sur le plateau ou la main (verrous, poison, vol de Pollen, soin à chaque ligne, couleur ou forme détestée…). Les PV augmentent à partir du round 9.
- **Météo** (10 météos de base et 13 variantes thématiques qui jouent comme une base) : tirée par manche, jamais deux fois la même d'affilée, manche 1 toujours dégagée. Pluie et Soleil visent une couleur ; les autres changent les scores, le Pollen, la grille ou la main. Les challenges thématiques ont leurs variantes (neige, lampes de serre, chat…).
- **Challenges** : Spring (didacticiel, par défaut), Winter (sac réduit, budgets serrés), Summer (météo dure ×1,5, Locust Swarm), Autumn (les fertilizers fanent après 4 manches, plus de Pollen, Rotgrub), Orchard (2 couleurs seulement, Fruitworm), Greenhouse (grille 5×5, Whitefly, météo de serre). Chacun a un ennemi résident, une signature et **ses propres ennemis** : Winter (verrous, voleurs et glace, jamais de blight), Summer (blight et ennemis des fertilizers, jamais de verrou), Autumn (verrous et blight plus doux, ennemis qui rongent les fertilizers, pas de voleur), Orchard (pas de Color Hater, plus de boucliers et de verrous), Greenhouse (blight plutôt que verrous, qui étoufferaient une grille 5×5).
- **Pledges** : une fois Spring gagné au moins une fois, quatre engagements facultatifs (No Shuffle, No Reroll, Lean Bag : 14 graines maximum, Minimalist : 2 fertilizers maximum) se cochent avant la run. L'écran de fin dit lesquels ont été tenus ; le Core ne leur attache aucune récompense chiffrée. Un événement peut briser Minimalist ou Lean Bag.

## 6. Économie et boutique

- **Pollen** : la monnaie. Gagné par les groupes de couleur, les lignes récoltées, les graines inutilisées, certaines météos et la fin de manche en Autumn. Plus aucun fertilizer n'en produit : ceux qui le faisaient ont été retirés (voir DECISIONS).
- **Fertilizers** (modificateurs, 133) : jusqu'à **4 actifs**, rangés dans le panneau Fertilizers ; chacun a un prix, une catégorie (Couleurs, Voisinage, Connexions, Formes, Destruction, Weather, Enemies, Tempo, Upgrades, Seed Bag, Wild, Flat, Synergy ; l'ancienne catégorie fourre-tout « Roguelike / Run » a été découpée) et une rareté (Common, Uncommon, Rare, Legendary, d'après le prix) et un niveau améliorable. On peut les vendre ou les réordonner.
- **La boutique** montre deux étagères :
  - **Blister** (3 emplacements) : fertilizers et tile upgrades à l'achat direct. Seul le Blister se re-tire contre du Pollen (Reroll).
  - **Workshop** (4 emplacements) : deux packs ou services tirés parmi six (Seed, Sprout, Fertilizer, Mastery, Transplant, Tool), le Compost et la Forge.
    - *Seed Pack* : 3 graines améliorées, on en garde 1 ; chaque graine a 12 % de chances d'être une *Wild Seed* (un Joker de forme aléatoire avec une tile upgrade ordinaire).
    - *Wild Pack* (rare : 12 % des visites, jamais deux) : 3 Wild Seeds, chacune avec son trait de combat, on en garde 1. Prix 6.
    - *Sprout Pack* : 5 tile upgrades au choix, puis 3 graines à enchanter parmi 8.
    - *Fertilizer Pack* : 3 fertilizers, on en garde 1 gratuitement.
    - *Mastery Pack* : 3 masteries, on en garde 1.
    - *Transplant* : déplace une tile upgrade d'une graine vers une autre (on choisit l'upgrade, puis la graine qui la reçoit) ; proposé seulement si une graine porte une upgrade déplaçable. 
    - *Tool Pack* (3 Pollen) : 3 outils de jardin, on en garde 1 ; pas proposé si le ceinturon (2 outils) est plein. Il occupe une des deux places de packs.
    - *Compost* : retire une graine du sac pour l'alléger (prix qui remonte dans la visite, remis à zéro à chaque manche).
    - *Forge* : 3 tile upgrades au choix, puis 3 graines à enchanter parmi 8.
- Chaque achat de la visite renchérit les autres de 50 %. Les objets du Workshop restent achetables mais plus chers à chaque fois. Les choix (packs, Forge, Compost) se font sur les mêmes étagères que la boutique, avec leurs animations (vol vers l'enclume, effritement du Compost, vol du fertilizer vers son emplacement, célébration d'une mastery).
- **Première manche raccourcie** : toujours 20 graines (`FirstRoundBudget`, quel que soit le challenge ou le niveau), ennemis à moitié PV, et une prime de 30 Pollen à la fin (« First round bonus », `FirstRoundPollenBonus`) en plus de 1 Pollen par graine inutilisée.
- **Événements « Something happens »** : après chaque 3e manche réussie (3, 6, 9…), jamais après la dernière manche hors Endless, la boutique s'ouvre sur une carte d'événement (à la place du pacte des autres manches) (24 cartes, 3 options chacune, issues parfois tirées au sort : Pollen, fertilizer gagné, perdu ou amélioré, graines du sac, Joker, effet sur la manche suivante). La boutique reste verrouillée tant que la carte n'est pas résolue ; une option inabordable est grisée.
- **Skip** : abandonner un achat en cours fait perdre le Pollen dépensé.

## 7. Méta et sauvegarde

- **Fin de manche et de run** : un résumé s'affiche entre la manche et la boutique ; l'écran de fin liste les records de la run (plus grosse pose, Mult maximal, plus gros groupe, lignes récoltées, fertilizer le plus déclenché…).
- **Collection** : fertilizers, upgrades, ennemis, météos, graines découvertes ; une barre de progression.
- **Sauvegarde** : « Save & quit » écrit la run telle qu'elle était au début de la manche (ou à l'ouverture de la boutique) ; « Continue » du menu principal la reprend (le sélecteur de challenge n'a plus de bouton de reprise). Une nouvelle partie demande confirmation avant d'écraser la sauvegarde. Les anciens identifiants retirés (par exemple les Glow de couleur) sont convertis à la reprise.

## 8. Interface et sensations

- Colonne de gauche : score (points × Mult), panneau Fertilizers, Seed Bag, Menu, sur une planche de bois ; colonne de droite : la main, sur la même planche ; au centre la grille. En haut, la bande des ennemis et la météo. En haut à droite, pendant la manche, une petite carte (`ActiveEffectsView`) donne le pacte ou l'événement en cours, ses effets sur la manche et les boosts pris depuis ; cachée quand rien n'agit. La carte du score n'affiche plus de récapitulatif rouge du Mult.
- **Tactile** : un doigt, une pièce sélectionnée puis posée par glisser ; infobulles ouvertes par un appui (et refermées par un appui ailleurs) ; aucun effet de survol ; cibles d'au moins 56 unités.
- **Retours** : popups de score, animations de récolte, de déracinement, d'effritement, de vol des fertilizers ; sons ; mouvement réduit désactive les animations décoratives.
- **Vie au repos** : décor animé, créatures et particules propres à chaque challenge, scintillements sur le plateau, un reflet qui traverse le jardin après 8 secondes sans pose, Sprig (la mascotte) au menu principal et dans le tutoriel.
- **Menu principal** : Play, Collection, Settings, Exit (pas d'Exit en navigateur), logo animé. Le sélecteur de challenge affiche une carte par saison avec sa bannière colorée.

## 9. Outils et qualité

- Core testable sans Unity (`Tools/Headless/Tests`), simulateur d'équilibrage (`Tools/Headless/RunSim`), audits de contenu et de glyphes (`Tools/qa`), scénarios WebGL (`Tools/qa/web`).
- Rapports QA datés dans `docs/qa/`.
