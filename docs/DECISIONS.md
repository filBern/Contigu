# Décisions d'implémentation notables

Journal historique des choix de conception et de leurs raisons (déplacé hors du README).


- **Évaluation de fin de manche** : écart volontaire par rapport à la spec
  3.4 initiale, sur demande explicite — la manche se termine dès que le
  quota est atteint (succès immédiat, peu importe le budget de pièces
  restant), pas seulement quand le budget est épuisé. L'échec reste évalué
  au budget épuisé sans avoir atteint le quota, **ou** dès que la main
  devient injouable (aucune des 3 pièces en main ne rentre nulle part sur la
  grille — `GridManager.HasAnyValidPlacement`), ce qui évite un
  soft-lock si le joueur se retrouve coincé avant d'épuiser son budget.
- **Bonus de groupe connecté ("mot Scrabble")** : à chaque pose, le groupe de
  cases connectées de même couleur que la pièce touche est entièrement
  recalculé — chaque case du groupe rapporte `GroupBonusPerCell` (1 pt), pas
  seulement les cases nouvellement posées. Poser un carré de 4 cases seul
  rapporte donc 4 pts ; y coller ensuite un autre bloc qui porte le groupe à
  8 cases rapporte 8 pts *pour cette seconde pose* (le groupe entier est
  "rejoué", comme on rescore un mot entier au Scrabble en l'allongeant).
  - **Joker** : rejoint le groupe de la couleur réelle à laquelle il touche,
    mais un groupe scoré ne contient jamais qu'**une seule** couleur réelle
    à la fois — un joker ne "ponte" jamais deux couleurs différentes en un
    seul groupe. **Bug corrigé** : une version antérieure laissait un joker
    faire transitivement le pont entre deux couleurs incompatibles (ex.
    vert-joker-bleu comptait comme un seul groupe de 3, alors que vert et
    bleu ne sont pas la même couleur) — signalé par le joueur, corrigé dans
    `GridManager.FindConnectedGroup` (la première couleur réelle rencontrée
    devient l'"ancre" du groupe ; toute autre couleur réelle qui la
    contredit, même atteinte via un joker, est exclue). Concrètement :
    vert puis joker collé au vert forment bien un groupe de 2 ; poser
    ensuite une 3e couleur collée à ce même joker ne rejoint PAS le vert —
    elle forme son propre groupe de 2 avec le joker (le joker "change de
    camp" selon la pose qui le touche).
    ⚠️ Effet de bord sur les modificateurs : un groupe scoré ne pouvant
    plus jamais mélanger deux couleurs réelles, **Prisme**, **Tricolore** et
    **Complémentaire** (qui comptaient les couleurs distinctes *dans le
    groupe*) ont été redéfinis pour compter les couleurs distinctes
    *touchant la pose* (elle-même + ses 4 voisins directs) à la place —
    sinon leur condition serait devenue impossible à atteindre. **Puriste**
    n'a pas eu besoin d'être changé, mais sa branche "groupe non-monochrome"
    (`return 0` dans `ApplyPuriste`) n'est plus atteignable en jeu normal
    depuis ce correctif — un groupe est maintenant *toujours* monochrome (à
    l'exception d'un groupe 100% joker, toujours vacuously monochrome), donc
    Puriste rapporte désormais son bonus à chaque fois qu'il est actif sur
    un groupe d'au moins 2 cases avec une couleur réelle. Laissé tel quel
    (le bonus reste réel et scalé sur la taille du groupe), mais signalé ici
    si un rééquilibrage est voulu plus tard.
  - **Cases teintées** : chaque case teintée dont la couleur matche, présente
    n'importe où dans le groupe, contribue son propre ×2 — deux cases
    teintées dans le même combo se combinent en ×4, trois en ×8, etc. Une
    zone multiplicatrice reste elle basée sur la présence (une seule case
    suffit pour son ×2, peu importe combien il y en a dans le groupe), et se
    multiplie avec le facteur teinté.
  - **Case dorée** : bonus fixe (+18) indépendant, calculé à part et
    simplement additionné (jamais multiplié par le groupe). Elle se
    redéclenche à chaque fois que son groupe est recompté (pas seulement à
    la pose initiale) — puisque tout le groupe est rejoué à chaque
    extension, la case dorée qui en fait partie l'est aussi.
  Couvert par des tests.
  ⚠️ Les quotas des manches (300→2500) n'ont pas été retouchés depuis ce
  changement — ils étaient calibrés pour l'ancien système où une pose isolée
  ne rapportait rien ; à rebalancer après playtesting si les manches
  deviennent trop faciles.
- **Draft de fin de manche : 1 choix parmi 3, pools Banque/Grille mélangés**
  (spec 5.2) — un pick de banque et un pick de grille sont garantis dans les
  3 options offertes (le 3e est tiré au hasard parmi le reste), le joueur en
  choisit un seul. Une version antérieure de ce prototype avait
  temporairement scindé ceci en deux picks indépendants (1 pièce + 1
  grille) ; revenu en arrière sur demande explicite pour laisser la place au
  système de modificateurs ci-dessous à la place.
- **Modificateurs persistants ("Joker" façon Balatro)** : extension du même
  écran de fin de manche, sur demande explicite — juste après avoir choisi
  son amélioration (pièce/grille), le joueur choisit en plus **1
  modificateur parmi 3**, tiré sans remise du catalogue (`ModifierCatalog`).
  Les modificateurs sont permanents pour le reste du run (jusqu'à
  **5 actifs simultanément** — `RunManager.MaxActiveModifiers`) ; en choisir
  un 6e force le joueur à en retirer un immédiatement avant que la manche
  suivante démarre (`RunManager.State` passe par
  `AwaitingModifierPick` puis, si besoin, `AwaitingModifierRemoval`). Ils
  sont affichés en permanence dans un panneau à gauche de l'écran
  (`ModifierPanelView`) et chaque bonus qu'ils déclenchent apparaît comme un
  `ScoreEvent` de type `Modifier` (popup violet) au même titre que les
  bonus de groupe/dorés/lignes. Chaque `ScoreEvent` de type `Modifier`
  porte aussi `TriggeringModifier` (quel modificateur l'a produit) —
  `GameBootstrap` s'en sert pour faire un petit effet (flash + pulse) sur
  le nom du modificateur concerné dans le panneau de gauche à chaque fois
  qu'il rapporte des points (`ModifierPanelView.Pulse`), pas seulement la
  première fois.
  - Catalogue livré (16 sur la quarantaine d'idées brainstormées, en deux
    passes) — choisis parce que calculables avec les données déjà
    disponibles dans `GridManager.PlacePiece` sans refonte plus profonde :
    **Prisme** / **Tricolore** / **Complémentaire** (couleurs du groupe),
    **Chaîne** / **Méga-chaîne** (taille de groupe), **Forteresse** /
    **Prisonnier** / **Carrefour** (voisinage 8 cases / 4 cases / 4 cases
    encerclée par ≥2 couleurs différentes de la sienne — les voisins qui
    partagent la couleur de la case elle-même ne comptent pas), **Îlot**
    (case isolée, l'inverse de Chaîne), **Couronne**
    (cases en bordure de grille), **Trou dans la grille** (cases adjacentes
    à une case verrouillée), **Architecte** (pièce 2x2), **Puriste** (groupe
    monochrome, adaptation au niveau du *groupe* plutôt que de la *ligne*
    pour éviter une refonte de `CheckAndClearLines`), **Collectionneur**
    (couleurs distinctes parmi les cases effacées), **Maçon** (pose sans
    aucune ligne/colonne complétée) et **Démolisseur** (bonus par ligne
    quand ≥2 lignes/colonnes se complètent en même temps).
    ⚠️ Quelques noms de la liste originale (Complémentaire, Maçon,
    Démolisseur) n'avaient qu'un nom + catégorie à implémenter, pas la règle
    détaillée d'origine — leur condition exacte est donc une interprétation
    de ce prototype, documentée directement dans `ModifierCatalog`.
    *Dernier espace* a été remplacé par **Carrefour** : tel que décrit
    ("remplir complètement la grille"), il est structurellement
    inatteignable — dès qu'une ligne/colonne se complète elle se vide
    aussitôt (`CheckAndClearLines`), donc la grille ne peut jamais être
    100% pleine en jeu normal.
  - Non livrés (backlog futur) : les modificateurs de ligne (Arc-en-ciel,
    Alternance, Symétrie, Palindrome, Gradient, Sans doublon, Bloc,
    Monochrome-ligne — nécessitent une refonte de `CheckAndClearLines` pour
    exposer la forme d'une ligne avant son clear), les modificateurs de
    voisinage restants (Cœur de pierre, Cercle chromatique, Diagonale
    verrouillée, Dernier espace), les modificateurs de destruction restants
    (Overkill, Cascade, Réaction en chaîne, Combo parfait, Nettoyage,
    Récolte — nécessitent de suivre un historique de poses/clears d'une
    manche à l'autre), et le reste des idées couleurs/roguelike (Monochrome,
    Contraste, Dégradé, Chaos coloré, Emmitouflée, Chromatique, Jardinier).
- **Positionnement des cases dorées/teintées/multiplicatrices** : choisi
  aléatoirement parmi les cases libres au moment du pick (comme le prototype
  HTML de référence), plutôt que par sélection manuelle du joueur — point
  explicitement laissé ouvert par la spec (section 5.4) et tranché en faveur
  de la version simple pour rester dans le budget de ce prototype.
- **Nombre de cases affectées par un upgrade de grille : 1 au lieu de
  3** (dorées et multiplicatrices) **/ 2** (teintées) — nerf explicite,
  3 cases dorées/multiplicatrices ou 2 teintées d'un coup était bien trop
  puissant vu que leur bonus se redéclenche à chaque repassage du groupe.
  `UpgradeSystem.GoldenCellsCount` / `TintedCellsCount` /
  `MultiplierZoneCount` valent maintenant tous 1.
- **Combo en cours affiché en gros entre la grille et la main** : pendant
  qu'une pose déroule sa cascade de popups (groupe, doré, modificateurs,
  clears de ligne), un indicateur "Combo: +N" en gros texte violet
  (`ComboView`, composant dédié plutôt qu'inséré dans `HudView`) additionne
  en direct tous les points de CETTE pose au fur et à mesure qu'ils
  s'affichent, séparément du score de manche — pour que le joueur voie
  clairement combien un seul coup vient de rapporter. D'abord placé dans
  la barre du HUD tout en haut, déplacé sur demande explicite (trop
  discret là-haut) dans l'espace sous la grille — la main a depuis
  déménagé à droite de la grille (voir plus bas), mais ce même espace
  sous la grille, maintenant entre elle et la barre "pieces restantes",
  reste l'endroit où l'œil du joueur est déjà pendant qu'il joue.
- **Nouvelle main** : une main de 3 n'est retirée que lorsque les 3 pièces
  précédentes ont été posées (spec 4.2, comportement du prototype HTML).
- **Rotation aléatoire des pièces** : sur demande explicite — chaque pièce
  qui arrive dans la main obtient une orientation aléatoire parmi les 4
  quarts de tour (`PieceRotation`, 0°/90°/180°/270°), tirée au moment de la
  pioche (`DeckManager.DrawNewHand` → `HandRotations`, en parallèle de
  `Hand`), pas figée sur le type de pièce dans le deck — la même pièce
  peut donc ressortir dans une orientation différente une prochaine fois.
  Le joueur ne peut pas faire pivoter une pièce lui-même, il joue
  l'orientation telle que distribuée. `PieceShapeCatalog.GetRotated`
  précalcule les 4 rotations de chacune des 10 formes (rotation pure,
  jamais un miroir — le S-tetromino ne devient jamais un Z) ; le slot de
  main (`HandView`), la prévisualisation au survol de la grille et la pose
  réelle (`RunManager.PlacePiece`) utilisent tous la même forme pivotée,
  donc ce qui est affiché correspond exactement à ce qui sera posé.
- **Interface entièrement en anglais** : sur demande explicite, tout le
  texte affiché au joueur (HUD, statuts, écrans de draft/modificateurs,
  écrans de fin, noms de pièces/couleurs dans `VisualDefaults`, noms et
  descriptions des upgrades/modificateurs dans `UpgradeCatalog`/
  `ModifierCatalog`) est en anglais. Les commentaires de code, eux, restent
  tels quels (majoritairement en français, comme le reste de ce document)
  puisqu'ils ne font pas partie du jeu tel que vu par le joueur. Le popup
  de score d'un clear de ligne/colonne a aussi perdu son mot indicatif
  ("+12 ligne" → "+12"), sur demande explicite.
- **Palette v1 (8 couleurs fournies)** : `#372e4d` `#5f699c` `#65aed6`
  `#a4ebcc` `#effae6` `#f0b38d` `#b56d7f` `#614363`, appliquée à
  `UITheme` (chrome) et `VisualDefaults` (pièces/grille). Avec 8 couleurs
  pour ~20 rôles UI, plusieurs rôles réutilisent délibérément le même hex
  — sans risque là où les deux rôles ne se superposent jamais directement
  (ex. le fond d'un bouton et une tuile de pièce). Deux décisions à noter :
  - `TextMuted` réutilise le hex de `TextPrimary` (`#effae6`) réduit à
    68% d'alpha plutôt qu'un hex distinct — un hex plat pour "muted"
    serait tombé exactement sur `PanelLight`/`ButtonIdle` (`#5f699c`),
    rendant le texte secondaire invisible sur une carte ou un bouton de
    cette couleur.
  - Les 4 couleurs de pièces prennent les 4 teintes les plus saturées de
    la palette (une chacune) ; Joker prend la teinte moyenne restante
    (`#5f699c`) pour un rendu délibérément plus sobre, cohérent avec son
    rôle de "wildcard" face aux 4 couleurs vives.
- **Icônes d'accessibilité daltonisme + textures de tuile** : petites
  icônes par couleur de pièce (feu de camp Coral, étoile Joker, feuille
  Lime, goutte Teal, fleur Violet) affichées au centre de chaque case
  remplie de la grille, en plus du remplissage de couleur, pour ne jamais
  dépendre de la couleur seule. `VisualDefaults.GetColorIcon` retourne
  `null` et `GridCellView` cache simplement le badge pour toute couleur
  sans icône (le mécanisme reste en place au cas où une future couleur
  arriverait sans sprite tout de suite).
  `gold-tile.png`/`DisabledTile.png` remplacent aussi le remplissage plat
  des cases dorées (badge coin) et verrouillées (texture X) quand la
  sprite est disponible, avec le même repli sur l'ancienne couleur plate
  sinon. Les fichiers vivent dans `Assets/Resources/Icons/` (et non
  `Assets/Sprites/`) car toute l'UI de ce projet est construite par code
  sans référence d'asset câblée dans l'éditeur — `Resources.Load<Sprite>`
  au runtime est donc le seul point d'accroche disponible.
- **Cartes/panneau de modificateurs : texte remplacé par un badge +
  tooltip au survol** : le nom/la description en texte plein sur les
  cartes de draft et le panneau latéral restaient peu lisibles même après
  contours + fonds redéfinis (voir plus haut) — `UITheme.Modifier`
  (`#b56d7f`) et `UITheme.PanelLight` (`#5f699c`) restent trop proches en
  luminosité pour être vraiment nets ensemble, contour ou pas. À la
  place : chaque modificateur montre un badge carré coloré par
  `ModifierCategory` (Couleurs/Voisinage/Connexions/Destruction/
  Roguelike, chacune une couleur de la palette v1) avec une abréviation à
  2 lettres (ex. `PR` pour Prism, `MC` pour Mega Chain — voir
  `ModifierVisualDefaults`), et le nom + la description complète
  n'apparaissent que dans un tooltip flottant (`TooltipView`, un seul
  instancié par `GameBootstrap` et partagé par toutes les cartes/lignes)
  au survol du badge (`ModifierBadgeView`, `IPointerEnterHandler`/
  `IPointerExitHandler`). Aucun art par-modificateur n'existe encore —
  `ModifierVisualDefaults` documente comment un futur sprite par icône
  s'insérerait au même endroit que l'abréviation, sur le même principe de
  repli que `VisualDefaults.GetColorIcon` (Coral) plus haut.
- **Texture de case remplie** (`fill-tile-piece.png`, dans
  `Assets/Resources/Tiles/`) : une 3e couche insérée entre le
  remplissage plat de couleur (`Background`) et le badge de couleur
  (`_badgeColorIcon`) — un cadre/bevel neutre (non teinté) qui donne à
  chaque case remplie un aspect "bloc" plutôt qu'un simple rectangle
  plat, quelle que soit la couleur de la pièce. Visible uniquement sur
  une case réellement remplie et non verrouillée
  (`VisualDefaults.FillTileSprite`, même repli que golden/locked tile si
  jamais le sprite venait à manquer). Le nouvel enfant `FillTile` est
  construit juste avant les badges dans `GridView.CreateCell` pour
  garder le bon ordre d'empilement (Background → FillTile → badges).
- **Fix : un même modificateur pouvait être obtenu deux fois dans la
  même run** — `RunManager.RollModifierDraftOptions` tirait ses 3
  options depuis `ModifierCatalog.All` en entier (16 entrées), sans
  exclure les modificateurs déjà dans `ActiveModifiers` ; rien
  n'empêchait donc de se refaire proposer, puis reprendre, un
  modificateur déjà actif. La méthode filtre maintenant le catalogue
  aux seuls modificateurs pas encore possédés avant de tirer les 3
  options — chaque modificateur ne peut plus être actif qu'une seule
  fois par run. Test de régression :
  `RollModifierDraftOptions_NeverOffersAModifierAlreadyActive`.
- **Fix : les slots de main restaient cliquables pendant l'animation de
  placement** — `OnCellClicked` bloquait déjà les clics sur la GRILLE
  pendant `_isPlayingPlacementSequence`, mais rien n'empêchait de
  sélectionner un AUTRE slot de main pendant ce temps. `HandView` a
  maintenant `SetInteractable(bool)` : désactive `Button.interactable`
  sur les 3 slots (bloque le clic) et grise leur fond en le mélangeant
  vers `UITheme.Background` (même traitement "recede into the void" que
  les cases verrouillées — voir `VisualDefaults.LockedColor`).
  `GameBootstrap` l'appelle avec `false` juste avant de lancer
  `PlayPlacementSequence` et avec `true` juste après qu'elle se termine.
- **Icône de couleur dans le preview du slot de main + le survol
  vert/rouge sur la grille** : sur demande explicite, le même badge
  d'accessibilité daltonisme utilisé sur les cases remplies apparaît
  maintenant à deux autres endroits où seule la couleur plate indiquait
  la couleur de la pièce :
  - `HandView.BuildShapePreview` superpose l'icône sur chaque carré
    rempli du preview de pièce dans le slot de main.
  - `GridView`/`GridCellView` : `SetSelectedShape` accepte maintenant
    la couleur de la pièce sélectionnée (`GameBootstrap` la passe
    depuis `PieceToken.Color`) et la propage jusqu'à
    `GridCellView.SetHoverTint`, qui affiche le badge d'icône par-dessus
    la teinte verte/rouge de survol — un aperçu exact de ce que
    `ApplyState` afficherait si la case était vraiment remplie.
    `ClearHover` (qui rappelle `ApplyState` sur chaque case relâchée)
    réinitialise l'icône automatiquement, sans code de nettoyage
    séparé. Comme pour les cases remplies, l'icône est simplement
    absente pour une couleur qui n'en a pas encore (Coral).
- **Retiré le nom de forme + couleur en texte des slots de main** :
  devenu redondant maintenant que le preview affiche déjà l'icône de
  couleur sur chaque case. Le conteneur de preview (`HandView`) est
  agrandi (90x68 → 100x110) et recentré sur tout le slot pour occuper
  l'espace libéré par le label retiré.
- **Marqueur rouge plus visible pour un placement invalide au survol** :
  la teinte rouge translucide seule sur le fond était trop discrète.
  `GridCellView` a maintenant un `_invalidMarker` dédié — un petit
  carré plein (`UITheme.Danger`, 20px, contour sombre) centré sur
  chaque case du survol dès que `GridManager.CanPlace` retourne faux,
  au lieu de l'aperçu de l'icône de couleur (qui suggérerait à tort que
  la pièce peut atterrir là). `SetHoverTint` prend maintenant un
  paramètre `isValid` explicite plutôt que de déduire la validité de la
  couleur de la teinte. Purement décoratif et jamais lié à l'état réel
  d'une case : `ApplyState` le cache systématiquement, donc
  `ClearHover` le réinitialise sans code de nettoyage séparé (même
  principe que l'icône de couleur en survol ci-dessus).
- **Réorganisation du HUD** (sur demande explicite) :
  - `HudView` remplace ses 5 textes (round, quota, score de manche,
    pièces restantes, score total) par 2 barres de progression, chacune
    une `Image` en `Type.Filled` (`FillMethod.Horizontal`) avec un
    texte centré par-dessus. La barre du haut (`UITheme.Success`,
    verte) affiche `score de manche / quota` — remplace l'ancien
    "Quota X / Y" texte. La barre du bas (`UITheme.ButtonSelected`,
    bleue — délibérément une couleur différente de celle du haut) est
    nouvelle : `remainingPieces / budget` avec le texte "Remaining
    pieces: N", ancrée au bord inférieur de l'écran. Le round actuel et
    le score total du run ont été retirés de l'affichage permanent
    (spec demandée : ne garder que ce qui concerne la manche en cours).
    `HudView.SetScores` a perdu son paramètre `totalScore` en
    conséquence (et tout le suivi `displayedTotalScore` /
    `totalScoreBefore` dans `GameBootstrap`, devenu mort).
  - Les 3 slots de main (`HandView`) passent d'un `HorizontalLayoutGroup`
    à un `VerticalLayoutGroup` — empilés à la verticale à droite de la
    grille (calé sur son centre vertical) plutôt qu'en rangée sous elle.
  - `ComboView` reste sous la grille (maintenant qu'il n'y a plus de
    main en dessous) mais recalé pour tenir dans l'espace entre le bas
    de la grille et la nouvelle barre "pieces restantes".
  - `ModifierPanelView` (panneau de gauche) : `PanelWidth` 190→230
    (plus large), hauteur du panneau 640→460 (moins long — 5 lignes de
    modificateurs max ne remplissaient qu'une fraction des 640 d'avant),
    décalage horizontal 10→40 (plus vers la droite). Toute cette
    repositionnement se fait dans `GameBootstrap.BuildUI`, avec les
    calculs en commentaire pour que les futurs ajustements de mise en
    page restent faciles à suivre.
- **Itération sur le HUD** (sur demande explicite) :
  - Les 2 barres de progression prennent maintenant toute la largeur de
    l'écran et sont collées à leur bord (haut/bas) sans marge ni
    contour — `HudView.BuildBar` ancre chaque barre en `(0, edgeY)` à
    `(1, edgeY)` (stretch horizontal complet) avec `anchoredPosition`
    à zéro (aucun décalage par rapport au bord), et le contour noir
    (`Outline`) qui cerclait le fond a été retiré ; le remplissage
    (`Fill`) colle aussi maintenant exactement au bord du fond (plus
    d'insertion de 3px) pour une barre bien continue.
  - La grille est repassée au centre exact de l'écran (ancrée/pivot
    `(0.5, 0.5)`, `anchoredPosition = Vector2.zero`) au lieu d'être
    calée en haut — elle paraissait décentrée vers le haut une fois les
    barres du HUD retirées du flux normal (elles flottent par-dessus
    plutôt que de pousser le contenu). La position de la main (calée
    sur le centre vertical de la grille) et du combo (entre le bas de
    la grille et la barre du bas) ont été recalculées en conséquence.
  - Barres doublées d'épaisseur (`BarHeight` 34→68) et le contour noir
    sur le texte des barres retiré (sur demande explicite). Le texte du
    statut (au-dessus de la grille) et la position du combo ont été
    redécalés pour tenir compte de la barre du haut/bas maintenant deux
    fois plus épaisse.
  - **Fix : la barre ne fonctionnait pas visuellement** — le fond de la
    barre (`UITheme.Panel`, `#614363`) était trop proche en luminosité
    du fond de l'écran (`UITheme.Background`, `#372e4d`), et sans
    contour (retiré juste avant) la portion non remplie se fondait dans
    l'écran : la barre ne se lisait pas comme un conteneur avec un
    remplissage, juste comme une tache de couleur. Le fond passe à
    `UITheme.PanelLight` (`#5f699c`), nettement plus clair, pour un
    contraste net avec l'écran sans avoir besoin de contour. Le texte
    double aussi de taille (16→32), et la barre du bas affiche
    maintenant `piècesRestantes / piècesInitiales` (même format
    "X / Y" que la barre du haut) plutôt que la phrase "Remaining
    pieces: N" — `piècesInitiales` est `RunManager.CurrentBudget`, déjà
    disponible en paramètre de `HudView.UpdatePieces`.
  - **Fix : la barre ne représentait toujours pas vraiment le ratio**
    (retour explicite après le fix précédent) — `Image.Type.Filled`
    (fillAmount/fillMethod/fillOrigin sur un `Image` sans sprite)
    dépend de détails de rendu (mesh/shader) impossibles à vérifier
    visuellement dans ce bac à sable sans éditeur Unity. Remplacé par
    une approche 100% mise en page : le rectangle `Fill` est un `Image`
    tout simple (`Type.Simple`) dont le bord droit est piloté
    directement par `anchorMax.x` (`HudView.SetRatio`), qui redimensionne
    le rectangle proportionnellement à la largeur du parent — un pur
    calcul d'ancrage RectTransform, garanti de fonctionner
    indépendamment du rendu du shader de remplissage.
- **Fix : l'écran "Too many modifiers!" débordait de l'écran** —
  `ModifierDraftView._cardsContainer` utilisait un
  `HorizontalLayoutGroup`, mettant TOUTES les cartes sur une seule
  rangée. Ça passait pour l'écran de draft (toujours 3 cartes, 640px),
  mais l'écran de retrait peut afficher jusqu'à
  `MaxActiveModifiers + 1 = 6` cartes, soit 1300px sur une seule
  rangée — bien plus large que l'écran. Remplacé par un
  `GridLayoutGroup` à 2 colonnes fixes (`FixedColumnCount`), qui donne
  un bloc 2×2 pour le draft et 2×3 pour le retrait (demandé
  explicitement) au lieu d'une rangée qui déborde. Comme
  `GridLayoutGroup` pilote directement la taille de chaque carte via
  son propre `cellSize`, le `LayoutElement`/`sizeDelta` que chaque
  carte devait fixer elle-même pour un `HorizontalLayoutGroup` est
  devenu inutile et a été retiré.
- **Refonte des upgrades de tuile (Golden/Tinted/Multiplier) : de la
  case de grille à la pièce enchantée** (demande explicite — l'ancien
  système "tague une case vide aléatoire de la grille pour toujours"
  "feelait nul") :
  - Nouveau modèle : l'upgrade tague maintenant une case précise à
    l'intérieur d'une pièce du deck plutôt qu'une case fixe de la
    grille — dans l'esprit de "mets une tuile dorée sur une tuile
    aléatoire, pour 3 tétrominos". L'effet se déclenche une seule fois,
    au moment où cette pièce précise est posée.
  - `PieceTrait` (nouveau, `Core/Pieces/PieceTrait.cs`) : struct
    `{ PieceTraitKind Kind, int LocalCellIndex, PieceColor? TintedColor }`.
    `LocalCellIndex` indexe dans la liste `Cells` de la forme de BASE
    (`Deg0`) de la pièce — comme `PieceShapeCatalog.GetRotated` applique
    la rotation case par case en conservant l'ordre (`rotated[i]`
    correspond toujours à `baseCells[i]`), ce même index reste valide
    quelle que soit la rotation réellement distribuée à la pièce.
  - `PieceToken` gagne un champ optionnel `Trait` (+ `WithTrait(...)`) ;
    comme les tokens sont des `readonly struct` copiés par valeur, un
    trait posé sur une entrée du deck (`DeckManager._deck`, la source
    de vérité) se propage naturellement à la main/pioche seulement au
    prochain reshuffle — c'est voulu, cohérent avec "permanent pour
    toute la run" sans bookkeeping supplémentaire.
  - `DeckManager.TagGoldenTokensRandom` / `TagTintedTokensRandom` /
    `TagMultiplierTokensRandom` : taguent N tokens distincts du deck
    (en préférant les tokens pas encore tagués, avec repli sur
    n'importe quel token si pas assez de candidats libres), chacun sur
    une case locale aléatoire de sa propre forme.
    `UpgradeSystem.Apply` appelle maintenant ces méthodes au lieu des
    anciennes `GridManager.ApplyGoldenCellsRandom` / `ApplyTintedCellsRandom`
    / `ApplyMultiplierCellsRandom` (retirées, devenues mortes — avec
    leur méthode privée `PickRandomUnmodifiedCells`). Comme plus aucun
    cas de `UpgradeSystem.Apply` n'a besoin de `GridManager`, son
    paramètre `grid` (devenu inutile) a été retiré de la signature.
  - `RunManager.PlacePiece` traduit le trait de la pièce posée en un
    flag `Cell.IsGolden` / `IsTinted` / `IsMultiplierZone` juste avant
    d'appeler `Grid.PlacePiece` (réutilise tout le moteur de score
    existant), puis le retire aussitôt après — contrairement à l'ancien
    système, le flag sur la case de grille est maintenant transitoire
    (un seul déclenchement, au placement), pas un modificateur
    permanent de la grille.
  - Ajout d'un badge visuel sur la tuile enchantée : dans l'aperçu de
    la main (`HandView.BuildShapePreview`) et dans le survol
    vert/rouge de la grille (`GridView`/`GridCellView.SetHoverTint`),
    la case correspondant à `LocalCellIndex` affiche le même badge
    (sprite doré / couleur teintée / contour multiplicateur) qu'une
    case réellement dorée/teintée/multiplicatrice sur la grille.
  - Textes des 3 upgrades (`UpgradeCatalog`) mis à jour pour refléter
    le nouveau fonctionnement ("Enchants 1 random piece in the deck...").
  - Tests : nouveaux tests dans `DeckManagerTests` (tag exact count,
    index de case valide, préférence pour les tokens non tagués, repli
    quand il n'y en a plus assez) et `RunManagerTests` (le trait produit
    bien le bonus de score attendu sur ce placement, puis la case de
    grille redevient non-modifiée juste après) ; tests réécrits dans
    `UpgradeSystemTests` (vérifient le tag sur le deck, plus la case de
    grille) et `GridManagerTests` (méthode retirée).
  - **Ajustement (sur demande explicite)** : chaque upgrade enchante
    maintenant 3 pièces distinctes du deck au lieu d'une seule
    (`UpgradeSystem.GoldenCellsCount`/`TintedCellsCount`/`MultiplierZoneCount`
    passés de 1 à 3) — l'ancien 1 datait du réglage d'équilibrage de
    l'ancien système "case de grille permanente" et ne s'appliquait
    plus vraiment à la nouvelle sémantique "enchantement à usage
    unique par pièce".
- **4 nouveaux upgrades de pièce enchantée** (`BlastTile`/`MultiplierBeacon`/
  `MirrorTile`/`Seeder`, sur demande explicite — brainstorm initial fourni
  dans la conversation) + **tooltip au survol du badge d'enchantement** :
  - `PieceTraitKind` gagne 4 nouvelles valeurs : `Blast`, `Beacon`,
    `Mirror`, `Seeder`.
  - **Blast Tile** — au placement, la case enchantée ET ses 4 voisines
    orthogonales marquent `IsGolden` (jusqu'à 5 cases dorées d'un coup
    si les voisines sont déjà remplies et rejoignent le même groupe).
    Contrairement à Beacon (voir plus bas), le marquage des voisines ne
    vérifie PAS `IsFilled` au préalable — une voisine vide reste
    inoffensive puisqu'une case vide ne peut jamais entrer dans
    `groupCells`.
  - **Multiplier Beacon** — au placement, la case enchantée ET toutes
    les cases DÉJÀ remplies de sa ligne/colonne marquent
    `IsMultiplierZone`. Ça n'avait aucun effet utile tant que
    `GridManager.ComputeGroupMultiplier` ne comptait le facteur
    multiplicateur qu'une seule fois par groupe (peu importe le nombre
    de cases marquées) — comportement changé pour empiler chaque case
    marquée (x2, x4, x8...), exactement comme Tinted le fait déjà.
    Ça change aussi (légèrement) l'upgrade de base "Multiplier Zone" :
    si 2 pièces taguées Multiplier finissent par atterrir dans le même
    groupe scoré, leurs x2 s'empilent maintenant au lieu de plafonner à
    un seul x2 — cohérent avec Tinted, mais un changement d'équilibrage
    à noter.
  - **Mirror Tile** — le bonus de groupe de la case enchantée est
    dupliqué sur la case symétriquement opposée dans le groupe scoré
    (réflexion à travers le centre de la bounding box du groupe), si
    elle existe. Ne pose AUCUN flag de case avant le placement — calculé
    APRÈS `Grid.PlacePiece` (dans `RunManager.ApplyMirrorBonus`) à
    partir des `ScoreEvent` de type `Group` déjà renvoyés (toutes les
    cases d'un même groupe reçoivent le même montant par case, donc
    n'importe quel événement `Group` donne directement le montant à
    dupliquer). Nouveau champ `PlacementResult.TraitBonus` (inclus dans
    `TotalScore`) + nouveau `ScoreEventType.Trait` pour que ce bonus
    apparaisse comme son propre popup dans la séquence de feedback.
  - **Seeder** — comme Golden, mais le flag `IsGolden` n'est PAS retiré
    après le score : la case reste dorée en permanence sur la grille
    pour le reste de la run (seule trait qui n'entre pas dans la liste
    `transientCells` nettoyée après coup par `RunManager`).
  - `RunManager.ApplyTokenTrait` retravaillé pour renvoyer une LISTE de
    cases transitoires (au lieu d'une seule) — Blast/Beacon touchent
    plusieurs cases, Seeder n'en nettoie aucune, Mirror n'en pose aucune.
  - `PieceTraitVisualDefaults` (nouveau, `Data/`) : nom + description +
    couleur de badge par `PieceTraitKind`, même esprit que
    `ModifierVisualDefaults` (pas d'art dédié pour l'instant — juste un
    chip coloré + tooltip). Golden/Blast/Seeder partagent la couleur
    dorée existante (ils marquent tous `IsGolden`), Multiplier/Beacon
    partagent le bleu multiplicateur — le badge seul ne les distingue
    plus, d'où le tooltip.
  - **Tooltip au survol** (demande explicite) : `TraitBadgeView` (nouveau,
    même patron que `ModifierBadgeView`) affiche le `TooltipView` déjà
    partagé au survol d'un badge d'enchantement dans un slot de main,
    avec le nom + l'effet complet du trait. Comme le badge est un petit
    carré niché dans un slot qui est lui-même un `Button` (sélection de
    la pièce), `TraitBadgeView` intercepte aussi le clic et le relaie
    manuellement (`ExecuteEvents.Execute(...pointerClickHandler)`) vers
    le `Button` du slot — sinon cliquer précisément sur le badge
    n'aurait plus sélectionné la pièce. Scope volontairement limité au
    badge de la main (une pièce y est stable, "survolable" ; le badge
    de preview au survol de la grille est trop transitoire pour un
    second niveau de survol imbriqué).
  - `UpgradeCatalog`/`UpgradeId` gagnent 4 entrées (`BlastTile`,
    `MultiplierBeacon`, `MirrorTile`, `Seeder`), toutes dans le pool
    Grid, `RequiresSubChoice = false` (même chemin de draft simple que
    les 3 upgrades existants).
  - Tests : nouveaux tests d'intégration dans `RunManagerTests` pour
    chacun des 4 nouveaux traits (dont un test de stacking pour Beacon
    et un test vérifiant que Seeder ne nettoie pas son flag), nouveau
    test de stacking multiplicatif dans `GridManagerTests`
    (`PlacePiece_TwoMultiplierZoneCellsInSameGroup_CombineMultiplicatively`),
    plus les tests `Apply_*`/`Tag*` habituels dans `UpgradeSystemTests`/
    `DeckManagerTests`.
- **Raccourci debug éditeur-only pour tester les upgrades plus vite**
  (sur demande explicite) : touche **F9** force la fin instantanée de la
  manche en cours (`RunManager.DebugForceRoundComplete` — met
  `RoundScore` à `CurrentQuota` puis relance l'évaluation normale de fin
  de manche), déclenchant le draft d'upgrade tout de suite au lieu de
  devoir vraiment jouer une manche complète. Le raccourci clavier
  (`GameBootstrap.Update`) est entièrement dans un bloc `#if
  UNITY_EDITOR` — absent des builds réels. `DebugForceRoundComplete`
  lui-même reste en C# pur (pas de dépendance UnityEditor) donc reste
  disponible aux tests ; ne fait rien si la run n'est pas `InProgress`
  (évite de perturber un draft déjà en cours si on spam la touche).
- **Le picker de type de pièce (Retirer/Dupliquer/Recolorer) montre
  maintenant un aperçu visuel de la forme au lieu du texte "Forme /
  Couleur"** (sur demande explicite, plus clair) :
  - Nouveau `ShapePreviewFactory` (Presentation) : factorise le rendu
    grille-de-carrés + icône couleur + badge d'enchantement partagé
    par `HandView` (main du joueur, forme tournée) et `DraftView`
    (ligne de la liste de types, forme de base non tournée).
    `HandView.BuildShapePreview` délègue maintenant entièrement à ce
    factory (code dupliqué retiré).
  - Chaque ligne du picker (`DraftView.BuildTypeRow`) montre l'aperçu
    de la forme/couleur + un badge d'enchantement si AU MOINS une
    copie de ce type dans le deck est enchantée
    (`DraftView.FindRepresentativeTrait` — les upgrades Retirer/
    Dupliquer/Recolorer opèrent sur un TYPE, pas un token précis, donc
    on ne peut montrer qu'un échantillon représentatif, pas garantir
    quelle copie exacte serait touchée) + le compte "xN" à droite.
  - Le badge d'enchantement se redimensionne maintenant proportionnellement
    à la taille de la case plutôt qu'une taille fixe de 14px — sur
    l'aperçu compact du picker (case ~15px), un badge fixe de 14px
    aurait quasiment recouvert toute la case.
  - Même tooltip au survol que dans la main (réutilise `TraitBadgeView`),
    avec le même relais de clic vers le bouton de la ligne.
- **Fix d'équilibrage : la tuile dorée de Seeder redevient normale à la
  fin de la manche** (sur demande explicite — permanente pour toute la
  run était jugée beaucoup trop forte). `Cell.ResetForNewRound()`
  efface maintenant `IsGolden`/`IsTinted`/`IsMultiplierZone` en plus du
  remplissage/verrouillage (avant, ces 3 flags n'étaient jamais touchés
  par un reset de manche — un reliquat de l'ancien système où
  Golden/Tinted/Multiplier taguaient une case de grille en
  permanence). Puisque Seeder est la SEULE source d'un flag qui
  survit à son propre placement (tous les autres traits se nettoient
  dans le même placement), ce changement revient exactement à "Seeder
  dure jusqu'à la fin de la manche, pas toute la run", sans toucher au
  reste du système.
  - Tests : réécriture de `GridManagerTests.ResetForNewRound_...` pour
    vérifier que les 3 flags sont bien effacés (au lieu de l'inverse) ;
    nouveau test `RunManagerTests.PlacePiece_SeederTrait_ClearsOnceTheRoundItWasSetInEnds`
    (utilise le nouveau raccourci `DebugForceRoundComplete` pour sauter
    directement à la manche suivante) ; les 2 tests qui simulaient
    plusieurs manches d'affilée en dorant toute la grille UNE SEULE
    FOIS avant leur boucle (`ApplyModifierPick_RequiresRemoval_...`,
    `RollModifierDraftOptions_NeverOffersAModifierAlreadyActive`) ont
    dû être ajustés — `PlayRoundToAwaitingDraft` redore maintenant
    toute la grille à CHAQUE appel plutôt qu'une fois par l'appelant,
    sinon les manches 2+ n'auraient plus eu de bonus doré du tout.
- **Fix : la main se réinitialisait à 3 pièces aléatoires en changeant de
  manche** (bug rapporté en jeu normal, pas via F9). Racine du problème :
  `RunManager.PlacePiece` appelait `DeckManager.PlayFromHand` (qui
  redessine automatiquement dès que la main tombe à 0) AVANT d'évaluer
  si la manche se terminait. Quand le placement qui vidait la main
  était AUSSI celui qui faisait atteindre le quota, la main était
  redessinée immédiatement — avant même que l'écran de draft
  n'apparaisse — donnant l'impression que "chaque nouvelle manche
  démarre avec 3 pièces fraîches" alors que ce tirage appartenait en
  réalité à la fin de l'ancienne manche.
  - `DeckManager.PlayFromHand` gagne un paramètre optionnel
    `refillIfEmpty = true` (défaut inchangé, donc rétro-compatible avec
    tous les appels existants/tests) : `refillIfEmpty: false` retire la
    pièce sans redessiner, laissant l'appelant décider quand tirer.
  - `RunManager.PlacePiece` appelle maintenant `PlayFromHand(handIndex,
    refillIfEmpty: false)`, évalue la fin de manche, PUIS ne redessine
    immédiatement que si la manche continue (`State == InProgress`) —
    sinon le tirage est différé.
  - `RunManager.StartRound()` gagne un filet de sécurité (`if
    (Deck.Hand.Count == 0) Deck.DrawNewHand();`) qui effectue ce tirage
    différé exactement au moment où la nouvelle manche démarre pour de
    vrai — pas avant.
  - Effet de bord positif : `HasAnyHandPlacement()` (détection de
    plateau bloqué) évalue maintenant la vraie main restante au moment
    du placement au lieu d'une main déjà re-tirée par erreur.
  - Tests : nouveau `DeckManagerTests.PlayFromHand_WithRefillIfEmptyFalse_LeavesHandEmptyInstead`
    et nouveau `RunManagerTests.PlacePiece_DefersHandRefill_WhenTheEmptyingPlacementAlsoEndsTheRound`
    (scénario construit : 2 pièces jouées normalement, puis la grille
    est remplie/dorée autour d'une poche 3×3 pour garantir qu'un seul
    placement de la 3e pièce vide la main ET dépasse le quota de la
    manche 1 — vérifie que la main reste à 0 jusqu'à l'avancement réel
    de manche).
- **Fix : régression — défaite immédiate après avoir placé 3 pièces**
  (introduite par le fix précédent). `EvaluateRoundEnd`'s détection de
  plateau bloqué (`HasAnyHandPlacement`) lisait `Deck.Hand` juste après
  `PlayFromHand` — auparavant toujours repeuplée à 3 avant cet appel,
  mais depuis le fix du tirage différé, la main reste maintenant à 0
  pièce exactement le temps de cet appel quand la manche continue.
  `HasAnyHandPlacement` sur une liste vide retourne `false`
  ("aucune pièce ne peut être placée" par absence de pièces à
  vérifier), ce que `!HasAnyHandPlacement()` interprétait à tort comme
  "plateau bloqué" → défaite immédiate à chaque 3e pièce jouée. Fix :
  `EvaluateRoundEnd` ignore maintenant complètement ce test quand la
  main est vide (`Deck.Hand.Count > 0 && !HasAnyHandPlacement()`) — une
  main vide n'a simplement rien à évaluer, elle n'est jamais "bloquée"
  par définition ; le tirage qui suit juste après redonne une vraie
  main que le PROCHAIN placement vérifiera normalement. Nouveau test
  `RunManagerTests.PlacePiece_DoesNotTriggerDefeat_WhenTheHandMerelyEmptiesMidRound`.
- **16 modificateurs supplémentaires** (deuxième lot, sur demande explicite —
  le catalogue passe de 16 à 32 entrées, `ModifierCatalog.All`). Piochés dans
  la même grande liste de brainstorm que le premier lot (voir plus haut) ;
  comme pour Complémentaire/Maçon/Démolisseur déjà notés, la plupart de ces
  16 noms n'avaient qu'un nom + catégorie à partir desquels travailler, pas la
  règle détaillée d'origine — leur condition exacte ci-dessous est
  l'interprétation de ce prototype, documentée directement dans
  `ModifierCatalog` et `ScoringConstants`.
  - **8 modificateurs de voisinage/couleurs/roguelike calculables sans
    refonte** (évalués en pré-clear comme le premier lot) : **Cœur de
    Pierre** (bonus par case du groupe totalement encerclée — chacun de ses
    8 voisins est rempli, verrouillé, OU hors grille — une version de
    Forteresse qui n'exclut plus les coins/bords), **Cercle Chromatique**
    (bonus par case dont les 4 voisins cardinaux, tous remplis, montrent
    ensemble les 4 couleurs de base), **Diagonale Verrouillée** (version
    diagonale de Trou dans la Grille — case adjacente en diagonale à une
    case verrouillée), **Monochrome** (variante plus stricte de Puriste :
    bonus PAR CASE au lieu d'un pourcentage, mais exige ZÉRO joker dans le
    groupe au lieu de simplement les ignorer), **Contraste** (bonus par
    case posée ayant au moins un voisin orthogonal rempli d'une couleur
    différente), **Dégradé** ("Momentum" en anglais pour éviter la
    confusion avec le Gradient de ligne ci-dessous — bonus quand le groupe
    scoré par CE placement est strictement plus grand que celui du
    placement précédent, dans la même manche ; nécessite un petit état
    supplémentaire, `GridManager._lastGroupSize`, remis à `null` par
    `ResetForNewRound`), **Emmitouflée** (bonus par case dont les 4 voisins
    DIAGONAUX — pas cardinaux — sont tous remplis) et **Jardinier** (bonus
    par case du groupe adjacente orthogonalement à une case dorée/teintée/
    multiplicatrice — fonctionne aussi bien avec l'enchantement d'une pièce
    tout juste posée qu'avec une case Semeur restée dorée depuis plus tôt
    dans la manche).
  - **8 modificateurs de ligne, le "backlog futur" du premier lot,
    maintenant livrés** : nécessitaient d'exposer la séquence de couleurs
    ordonnée de chaque ligne/colonne complétée AVANT qu'elle ne soit
    effacée — `GridManager.CheckAndClearLines` retourne maintenant aussi
    `ClearInfo.ClearedLines` (une entrée par ligne/colonne complétée par CE
    placement, avec sa séquence de couleurs pré-clear, cases verrouillées
    exclues), évalués en post-clear (`ApplyPostClearModifiers`, comme
    Collectionneur/Maçon/Démolisseur). **Arc-en-ciel** (ligne contenant les
    4 couleurs de base), **Alternance** (exactement 2 couleurs qui
    alternent strictement sur toute la ligne — un joker casse le motif),
    **Symétrie** (seul modificateur qui compare DEUX lignes différentes
    entre elles plutôt qu'une ligne à elle-même : bonus si la ligne
    miroir — rangée y ↔ rangée 7-y, colonne x ↔ colonne 7-x — se complète
    AUSSI dans ce même placement avec un motif de couleurs identique),
    **Palindrome** (la ligne se lit pareil dans les deux sens), **Gradient**
    (aucune paire de cases adjacentes ne partage sa couleur — condition plus
    large que Alternance, qui plafonne en plus à exactement 2 couleurs),
    **Sans Doublon** (chaque couleur apparaît au plus une fois — avec
    seulement 5 valeurs de couleur possibles, dont Joker, une ligne pleine
    de 8 cases ne peut jamais qualifier ; n'est atteignable que quand des
    cases verrouillées (manche boss) réduisent la ligne à moins de 6 cases
    réelles) et **Bloc** (la ligne n'est faite que de blocs contigus d'au
    moins 2 cases de la même couleur — aucune case isolée).
  - Toujours pas livrés : les modificateurs de destruction restants
    (Overkill, Cascade, Réaction en chaîne, Combo parfait, Nettoyage,
    Récolte — nécessiteraient de suivre un historique de poses/clears
    d'une manche à l'autre, refonte plus profonde que celle faite ici) et
    Dernier Espace (toujours structurellement inatteignable, voir plus
    haut).
  - Nouveaux badges 2 lettres (`ModifierVisualDefaults.Abbreviations`) :
    CP/CC/DV/MO/CN/DG/EM/JA/AC/AL/SY/PA/GR/SD/BL/ML — vérifiés uniques par
    rapport aux 16 du premier lot.
  - Tests : `GridManagerModifierTests` gagne 2 tests (fire / ne fire pas)
    par modificateur (sauf quelques cas combinés dans un seul test, comme
    pour le premier lot), y compris un test dédié pour la remise à zéro de
    `_lastGroupSize` de Dégradé à `ResetForNewRound`, et un test Symétrie
    qui complète 2 rangées miroir en un seul placement (domino vertical) via
    `ShapeId.DomV`.
- **7 upgrades de tuiles supplémentaires + système de rareté** (sur demande
  explicite — brainstorm fourni par l'utilisateur, 7 idées retenues sur les
  7 proposées). `PieceTraitKind` passe de 7 à 14 valeurs (2 lots), tout comme
  `UpgradeId`/`UpgradeCatalog.GridPool`.
  - **Catalyseur** (`Catalyst`) — bonus par case déjà présente sur la grille
    avant ce placement, fusionnée dans le groupe scoré (taille du groupe
    moins le nombre de cases propres à la pièce) — récompense de jouer DANS
    une structure existante plutôt qu'isolément.
  - **Foreuse** (`Driller`) — gros bonus plat, mais uniquement si la case
    enchantée est adjacente (orthogonalement) à une case verrouillée (manche
    boss) ; rien sinon.
  - **Jumelle** (`Twin`) — comme Miroir, mais duplique la part de bonus de
    groupe de la case enchantée sur TOUTES les autres cases du groupe scoré,
    pas seulement sur une case symétrique — scale sans limite avec la taille
    du groupe (d'où sa rareté "Rare").
  - **Détonateur** (`Detonator`) — si ce placement complète au moins une
    ligne/colonne, double le bonus de clear de ligne ENTIER de ce placement
    (pas seulement celui d'une case précise).
  - **Caméléon** (`Chameleon`) — si la case enchantée a un voisin
    orthogonal déjà rempli, la pièce ENTIÈRE se recolore pour matcher cette
    couleur avant le scoring (au lieu de garder sa propre couleur), fusionnant
    ainsi dans un groupe existant. Contrairement aux autres traits, ce n'est
    pas un bonus de score mais une mutation de la couleur de placement —
    résolue par `RunManager` AVANT d'appeler `GridManager.PlacePiece` (scan
    fixe gauche/droite/bas/haut du premier voisin rempli, repli sur la
    couleur propre de la pièce si aucun voisin n'est rempli).
  - **Étincelle** (`Spark`) — bonus croissant avec le nombre de poses
    consécutives sans clear de ligne/colonne cette manche (remis à zéro dès
    qu'un clear survient). Nécessite un nouveau compteur round-scoped,
    `GridManager.PlacementsSinceLastClear` (mis à jour en fin de
    `PlacePiece`, remis à zéro par `ResetForNewRound`) — lu par `RunManager`
    AVANT d'appeler `Grid.PlacePiece` pour ce placement précis, pour que le
    clear éventuel de CE placement ne remette pas à zéro le streak contre
    lequel il score.
  - **Vide** (`Void`) — en plus de scorer normalement, efface aussitôt une
    case aléatoire déjà remplie ailleurs sur la grille (jamais parmi les
    cases de ce placement) — premier trait "utilitaire/risque" du jeu, sans
    aucun bonus de score propre : libère de l'espace, au risque de défaire
    un combo en cours de construction. Nouvelle primitive
    `GridManager.ClearRandomFilledCell` (même patron que `LockRandomCells`),
    invoquée par `RunManager` après le retour de `Grid.PlacePiece`.
  - Aucun de ces 7 traits ne tamponne de flag sur `Cell` (contrairement à
    Golden/Tinted/Multiplier/Blast/Beacon/Seeder) : ils sont soit résolus
    AVANT `Grid.PlacePiece` (Caméléon, en changeant la couleur du placement),
    soit calculés APRÈS coup à partir du `PlacementResult`/de l'état de la
    grille (les 6 autres) — même patron que Miroir déjà établi au premier
    lot, factorisé dans `RunManager.ApplyPostPlacementTraitBonus` (dispatcher
    unique) + `AddTraitBonus`/`GetGroupShare` (aides partagées).
  - **Rareté des upgrades** (`UpgradeRarity` — Common/Uncommon/Rare),
    portée volontairement limitée aux **upgrades** (`UpgradeDefinition`,
    pools Banque + Grille/tuiles confondus) et PAS aux modificateurs
    (`ModifierDefinition`), qui restent tirés uniformément — l'utilisateur a
    demandé "un système de rareté pour les upgrades" juste après une
    discussion sur les upgrades de tuiles, pas sur les modificateurs.
    - Affecte maintenant la pondération du tirage de fin de manche
      (`UpgradeSystem.RollDraft` → `PickWeighted`, poids 8/4/2 pour
      Common/Uncommon/Rare, soit Common 4x plus probable que Rare) — avant,
      chaque pool était tiré uniformément. `UpgradeSystem.PickDistinct`
      (utilisé par les modificateurs) reste inchangé, toujours uniforme.
    - Affichée avec le "type" de l'upgrade (Banque vs Grille, relabellisé
      côté joueur en "Piece Upgrade"/"Tile Upgrade" — `UpgradeVisualDefaults.
      GetPoolLabel`) sur une ligne colorée sous le nom : directement visible
      sur les cartes de draft (`DraftView.BuildCard`, carte agrandie
      210→234px de haut pour lui faire de la place) et, pour un trait de
      tuile, dans son tooltip au survol (`TraitBadgeView`, puisqu'un
      `PieceTrait` ne porte pas de référence vers l'`UpgradeDefinition` qui
      l'a créé — sa rareté est donc dupliquée dans
      `PieceTraitVisualDefaults.GetRarity`, à tenir manuellement synchronisée
      avec `UpgradeCatalog`, même limitation déjà acceptée pour
      Name/Description).
    - `TooltipView.Show` gagne un sous-titre optionnel (`subtitle`,
      `subtitleColor`) — s'il est omis (cas des badges de modificateurs,
      inchangés), la description remonte occuper l'espace laissé libre.
  - Tests : `DeckManagerTests`/`UpgradeSystemTests` gagnent un test par
    nouvel upgrade (tag en deck) + un test statistique
    (`RollDraft_OverManySeeds_PicksCommonRarityUpgradesMoreOftenThanRare`,
    500 seeds) vérifiant que Common sort plus souvent que Rare ;
    `RunManagerTests` gagne 2 tests par trait (fire / ne fire pas, ou un
    scénario dédié pour Caméléon/Étincelle) ; `GridManagerTests` gagne des
    tests directs pour `PlacementsSinceLastClear` et
    `ClearRandomFilledCell` (y compris la garantie qu'une case verrouillée
    n'est jamais choisie, même si elle se retrouvait remplie).
- **14 modificateurs "basiques" supplémentaires : 1 par couleur + 1 par
  forme** (sur demande explicite — "il manque beaucoup de modifiers
  basique: points doublé pour une couleur, un upgrade par couleur. Idem
  pour les formes de tuiles"). Catalogue 32→46 entrées. Contrairement aux
  deux premiers lots, aucun n'a nécessité de nouvel état ou de nouvelle
  donnée — les deux sont calculables directement depuis les paramètres déjà
  reçus par `GridManager.ApplyPreClearModifiers` (`shape` et `placedCells`).
  - **4 modificateurs "Dévotion"** (`DevotionCoral`/`Teal`/`Violet`/`Lime`,
    catégorie `Couleurs`) — double intégralement (100%, pas les 50% de
    Puriste) le bonus de groupe de CE placement quand la couleur propre de
    la pièce posée correspond. Une seule case suffit à vérifier (toutes
    les cases d'un même placement partagent forcément la même couleur).
  - **10 modificateurs "Spécialiste"** (`FormeSingle`/`FormeDomH`/.../
    `FormeSTetro`, un par valeur de `ShapeId`), même mécanique (double le
    bonus de groupe à 100%) mais sur la FORME de la pièce posée plutôt que
    sa couleur. Nouvelle catégorie dédiée `ModifierCategory.Formes` (aucune
    des 5 catégories existantes ne correspondait) — accent couleur
    `#614363`, dernière teinte de la palette v1 encore inutilisée.
  - Tests : un test dédié fire/ne-fire-pas pour `DevotionCoral` et
    `FormeSq2` (vérifie explicitement le doublement à 100%, pas 50%), plus
    un test en boucle par lot (`DevotionModifiers_...`/`FormeModifiers_...`)
    qui vérifie qu'AUCUN des 4 (ou 10) ne se déclenche pour une couleur/
    forme différente de la sienne.
- **Drag-and-drop des pièces de la main** (sur demande explicite, retour de
  playtesting — "les gens auraient voulu drag and drop les tuiles au lieu
  de toggle"). Le clic (sélectionner puis cliquer une case) reste
  fonctionnel en parallèle plutôt que d'être retiré : Unity ne déclenche
  `OnBeginDrag` qu'une fois le pointeur passé le seuil de drag de
  l'`EventSystem`, donc un simple tap continue de résoudre comme un clic
  normal (`Button.onClick`) sans code supplémentaire pour les distinguer.
  - Nouveau `HandSlotDragHandler` (implémente `IBeginDragHandler`/
    `IDragHandler`/`IEndDragHandler`), un par slot de main, qui délègue à
    `HandView` : `BeginSlotDrag` sélectionne le slot exactement comme un
    clic (réutilise `OnSlotClicked`, donc l'événement `SlotSelected`
    existant et tout ce qui en dépend côté `GameBootstrap`/`GridView` ne
    change pas), puis affiche un "ghost" (aperçu flottant de la pièce,
    construit via `ShapePreviewFactory`, alpha 0.85, `CanvasGroup.
    blocksRaycasts = false` pour ne jamais voler le raycast de drop destiné
    à la grille en dessous) qui suit le pointeur.
  - `GridCellView` gagne `IDropHandler.OnDrop`, qui appelle simplement
    `OnCellClicked(X, Y)` — exactement le même chemin qu'un clic sur la
    case, donc toute la logique de placement/animation/erreur existante
    est réutilisée telle quelle, sans duplication.
  - L'aperçu de survol case-par-case (vert/rouge, déjà géré par
    `GridView.OnCellHoverEnter`/`OnCellHoverExit` via `IPointerEnterHandler`
    / `IPointerExitHandler` sur chaque `GridCellView`) fonctionne sans
    modification pendant un drag : dans le pipeline d'événements standard
    d'uGUI, le survol (hover) d'un AUTRE objet continue d'être évalué
    indépendamment de l'objet en cours de drag — aucune détection de case
    par raycast manuel n'a été nécessaire.
  - Ordre d'événements uGUI exploité : au relâchement du pointeur, `OnDrop`
    (sur la case ciblée) se déclenche TOUJOURS avant `OnEndDrag` (sur le
    slot source) — donc au moment où `HandView.EndSlotDrag` masque le
    ghost, le placement (succès ou échec) a déjà été entièrement traité.
  - Relâcher en dehors de toute case ne place rien (pas de `IDropHandler`
    sous le pointeur) : le ghost disparaît et la pièce reste sélectionnée,
    exactement comme après un clic simple — pas de logique d'annulation
    distincte nécessaire.
  - Texte de statut (`GameBootstrap`) mis à jour pour mentionner les deux
    méthodes ("Select or drag a piece onto the grid." / "Drag onto the
    grid, or click a tile, to place: ...").
- **Fix : lisibilité des textes de description** (bordure par-lettre
  retirée + taille 12→14 + gras) sur le tooltip partagé (`TooltipView`,
  modificateurs + traits de tuile) et les cartes de draft d'upgrade
  (`DraftView`).
- **Mirror Tile simplifiée** (sur demande explicite — "je ne comprend pas
  l'upgrade mirror, elle est trop compliqué à comprendre"). L'ancienne
  règle ("duplique le bonus de la case enchantée sur la case
  symétriquement opposée dans le groupe, calculée par réflexion à travers
  le centre de la boîte englobante du groupe — si une telle case existe")
  demandait de visualiser un calcul géométrique abstrait pour savoir si/où
  l'effet allait se déclencher. Remplacée par une règle simple à énoncer
  en une phrase : duplique le bonus sur **une case aléatoire parmi les
  autres cases du groupe scoré** — se déclenche systématiquement dès que
  le groupe a au moins 2 cases (même condition que Twin Tile), au lieu de
  ne fonctionner que pour des formes de groupe symétriques par rapport à
  la case enchantée.
  - `RunManager.ApplyMirrorBonus` passe de `static` à instance (a besoin
    de `_rng`) ; collecte les positions des autres cases du groupe (via
    les `ScoreEvent` de type `Group`, en excluant la case du trait
    elle-même) et pioche une cible au hasard parmi elles avec
    `_rng.Next(...)`.
  - Rareté rétrogradée de Rare à Uncommon (`UpgradeCatalog.MirrorTile`,
    `PieceTraitVisualDefaults.GetRarity`) — l'effet se déclenche
    désormais beaucoup plus fiablement qu'avant (quasi tout le temps au
    lieu de seulement sur des formes symétriques), donc moins "rare" en
    pratique, même s'il reste plus faible que Twin Tile (une seule case
    dupliquée au lieu de toutes).
  - Descriptions de Mirror Tile ET Twin Tile mises à jour (Twin se
    définissait par contraste avec le "partenaire symétrique" de Mirror —
    désormais par contraste avec sa cible aléatoire).
  - Tests : `RunManagerTests.PlacePiece_MirrorTrait_DuplicatesGroupBonusOntoSymmetricPartner`
    remplacé par 3 tests — cible déterministe quand une seule autre case
    existe, aucun déclenchement si le groupe ne contient que la pièce
    posée, et vérification (sur plusieurs graines RNG) que la cible
    choisie reste toujours une case du groupe. `UpgradeSystemTests`'s
    test statistique de pondération par rareté compare maintenant
    `GoldenCells` (Common) à `VoidTile` (Rare, resté inchangé) plutôt
    qu'à `MirrorTile` (désormais Uncommon).
- **Scoring "à la Balatro" pour le multiplicateur de groupe** (sur demande
  explicite — "j'aimerais qu'on mette x2 à la fin comme dans le calcule de
  balatro... les score seront certe plus gros, mais plus satisfaisant,
  surtout avec les golden tiles et row clear"). Changement de portée
  volontairement contenu au multiplicateur de groupe existant (Tinted
  Tile / Multiplier Zone / Multiplier Beacon) — tous les autres bonus
  "doublants" (Puriste, Devotion, Twin, Détonateur, etc.) restent des
  montants additifs totalement indépendants, inchangés.
  - Avant : le multiplicateur était appliqué case par case, gonflant
    directement `GroupBonus`, et ne touchait ni le bonus golden ni le
    bonus de clear de ligne/colonne.
  - Après : `PlacementResult.GroupBonus` redevient la simple somme non
    multipliée (cases × `ScoringConstants.GroupBonusPerCell`). Le nouveau
    champ `PlacementResult.GroupMultiplier` (calculé par
    `GridManager.ComputeGroupMultiplier`, logique de stacking inchangée)
    est appliqué UNE SEULE FOIS, à la toute fin, sur la somme complète du
    placement : `TotalScore = (GroupBonus + GoldenBonus + LineClearScore)
    * GroupMultiplier + ModifierBonus + TraitBonus`. Les bonus golden et
    de clear de ligne sont donc désormais eux aussi multipliés, ce qui
    était explicitement le but ("surtout avec les golden tiles et row
    clear").
  - Descriptions de Tinted Tile et Multiplier Tile mises à jour pour
    refléter que l'effet double "l'ENTIER du score du placement (groupe,
    golden et clear de ligne ensemble)" plutôt que "le bonus de groupe".
  - Présentation : comme les popups individuels par `ScoreEvent` portent
    maintenant des montants non multipliés, une étape finale a été
    ajoutée à `GameBootstrap.PlayPlacementSequence` (après la boucle de
    clear de ligne) qui affiche un popup "xN" au centre de la grille,
    déclenche `ComboView.Pulse()` (nouveau, même pattern de bounce
    d'échelle que `GridCellView.Pulse()`), puis rattrape le score HUD
    affiché avec le surplus manquant (`(GroupBonus + GoldenBonus +
    LineClearScore) * (GroupMultiplier - 1)`) — sans cette étape, le
    score animé à l'écran aurait fini plus bas que le score réel
    (`RunManager` ajoute déjà le `TotalScore` complet, déjà multiplié, au
    score de la manche).
  - Tests : les 6 tests de `GridManagerTests` sur Tinted/Multiplier Zone
    (seul(e), stacké, mauvaise couleur, combiné) et le test Beacon de
    `RunManagerTests` réécrits pour vérifier séparément `GroupBonus` (non
    multiplié), `GroupMultiplier` et `TotalScore` plutôt qu'un seul
    `GroupBonus` déjà multiplié. Nouveau test
    `PlacePiece_GroupMultiplier_AlsoAppliesToGoldenAndLineClearBonuses`
    qui remplit une ligne complète avec une case Multiplier Zone et une
    case golden dans le groupe, et vérifie que `TotalScore` reflète bien
    `(GroupBonus + GoldenBonus + LineClearScore) * 2`.
- **Fix : ghost du drag-and-drop trop chargé** (sur demande explicite —
  le carré bleu-mauve de fond faisait doublon avec le halo vert/rouge
  déjà affiché par `GridView` sur les cases survolées, et restait visible
  même par-dessus un emplacement valide).
  - `HandView.BuildDragGhost` construit maintenant le ghost avec
    `UIFactory.CreateUIObject` au lieu de `CreatePanel` — plus aucun
    `Image` de fond, seul l'aperçu de la pièce (`ShapePreviewFactory`)
    reste visible.
  - Nouvel évènement `GridView.HoverValidityChanged` (fired dans
    `OnCellHoverEnter`/`OnCellHoverExit`, indépendant du drag comme le
    reste du hover) câblé dans `GameBootstrap` vers
    `HandView.SetHoveringValidDrop` : pendant un drag, l'alpha du ghost
    (`CanvasGroup`) tombe à 0 dès que la case survolée accepterait la
    pièce, et remonte à `DragGhostAlpha` sinon — le halo vert/rouge de la
    grille reste alors seul visible à l'endroit exact où la pièce
    tomberait.
- **Habillage avec le pack d'assets "Colorful UI"** (sur demande explicite,
  asset pack ajouté par l'utilisateur sous `Assets/Resources/Colorful_UI/`).
  Nouvelle classe `Presentation.UISprites` : mêmes lazy-`Resources.Load`
  mis en cache que `UIFactory.DefaultFont()`, une propriété par sprite
  plutôt que de répéter le chemin `Resources` à chaque site d'appel.
  Nouveau `UIFactory.CreateSlicedImage` (Image 9-sliced, `color` neutre
  blanc) à côté de `CreatePanel` (couleur plate) pour construire ces
  panneaux/cartes à partir d'un sprite plutôt que d'une couleur.
  - Les deux barres de progression du HUD (`HudView`) partagent maintenant
    `slider/progress_bar (1).png` comme fond ; la barre de score utilise
    `slider/blueBarFill.png` et la barre de tuiles restantes
    `slider/purpleBarFill.png` comme remplissage — remplace les
    rectangles de couleur plate (`UITheme.PanelLight`/`Success`/
    `ButtonSelected`).
  - Le panneau des modifiers actifs (`ModifierPanelView`) utilise
    `gameUI/panel_bg.png` comme fond, et chaque ligne de modifier
    `gameUI/card_bg_2.png` — l'`Outline` noir de chaque ligne a été
    retiré, l'art de la carte portant déjà son propre contour/ombre.
  - Le fond de chaque slot de la main (`HandView`) utilise
    `gameUI/card_bg_3.png`.
  - `UIFactory.DefaultFont()` charge maintenant `font/Digitalt.ttf` (avec
    repli sur `LegacyRuntime.ttf` si le pack n'est pas présent dans le
    checkout) — comme c'est la seule fonction qui crée des `Text` dans
    tout le projet (`UIFactory.CreateText`, utilisée partout), la police
    change globalement sans toucher aux appelants.
  - `spriteBorder` (9-slice) réglé à la main dans le `.meta` de chacun de
    ces 6 sprites (0 par défaut à l'import) — les barres et remplissages
    (forme "pilule") ont un bord réglé sur les 4 côtés pour garder leurs
    bouts arrondis sous étirement horizontal ET vertical, les panneaux/
    cartes un bord adapté à leurs coins arrondis. Non vérifié visuellement
    dans l'éditeur Unity (indisponible dans cet environnement) — à ajuster
    au besoin via le Sprite Editor si un bord semble mal calé.
- **Fix : texte flou + retrait du gras/des bordures de texte** (sur
  constat que le nouveau texte semblait flou une fois `Digitalt.ttf` en
  place, + demande explicite de retirer le gras et les bordures des
  textes). Cause probable : le composant `Outline` d'Unity (utilisé sur
  la plupart des labels pour rester lisible sur un fond de couleur
  variable) fonctionne en dupliquant le maillage du texte, décalé de
  1-2px dans 4 directions, pour simuler un contour — combiné à
  l'anti-aliasing d'un texte déjà petit, ces copies légèrement décalées
  se chevauchent et donnent un rendu flou/baveux, d'autant plus visible
  que `Digitalt.ttf` ne fournit qu'une seule graisse : `FontStyle.Bold`
  dessus est un gras synthétique (Unity ne fait pas de vrai synthetic-bold
  sur les polices dynamiques), qui ajoute encore du flou sans gagner de
  contraste. Les deux étaient déjà présents sur beaucoup de labels avant
  le changement de police (Arial encaissait mieux ce traitement) — le
  nouveau look "pilule/carte" du pack Colorful UI ne les rendait plus
  nécessaires de toute façon (les fonds sont maintenant des panneaux
  dessinés, pas des couleurs plates changeant sous le texte).
  - `FontStyle.Bold`/`BoldAndItalic` retiré de tous les `Text` du jeu
    (HUD, tooltip, cartes de draft, panneau de modifiers, badges,
    popups de score, texte d'effet sur les tuiles, combo) — le sous-titre
    de rareté (`DraftView`) et le sous-titre du tooltip
    (`TooltipView`) gardent `FontStyle.Italic` seul (le style italique
    n'est pas concerné par le problème, seul le gras l'était).
  - Le composant `Outline` retiré de tous les `Text` (mêmes emplacements)
    — les méthodes `AddTextOutline`/`AddOutline` désormais inutilisées
    supprimées dans `ModifierPanelView`, `ModifierDraftView` et
    `TooltipView`. `FeedbackLayer.AnimatePopup` simplifié en conséquence
    (n'anime plus une couleur d'outline en parallèle du fade du texte).
  - Les `Outline` sur des éléments non-textuels (badges de trait/
    modifier, panneau du tooltip, carte de la modifier draft, marqueur
    "case invalide") sont hors scope de cette demande et restent
    inchangés — seules les bordures DE TEXTE ont été retirées.
- **Suite de l'habillage Colorful UI + fix du curseur de placement** (sur
  demande explicite).
  - Bouton "Choose" (`DraftView` et `ModifierDraftView`, ce dernier
    partagé avec le mode "Remove") : fond
    `button/emptyButtons/blueButton.png`. Bouton "Cancel" (les deux
    écrans de sous-choix dans `DraftView`) : fond `gameUI/red_btn.png`.
    Nouvelle surcharge `UIFactory.CreateButton(..., Sprite bgSprite, ...)`
    à côté de celle par couleur plate, les deux déléguant maintenant à un
    `FinishButton` privé commun (bouton + label) pour éviter la
    duplication.
  - Fond des cartes de choix d'upgrade (`DraftView.BuildCard`) :
    `gameUI/card_bg_3.png` — même sprite que les slots de la main
    (exposé séparément en tant que `UISprites.UpgradeCardBackground`,
    plutôt que de réutiliser `HandSlotBackground` directement, pour que
    chaque site d'appel garde un nom qui documente son propre usage).
  - Bannière `gameUI/Union.png` ajoutée derrière le nom de l'upgrade sur
    chaque carte de draft — vu sa forme de ruban à pointes (pas un simple
    rectangle arrondi), le `spriteBorder` du `.meta` lui donne une marge
    horizontale généreuse (28px) pour ne pas écraser les pointes en
    9-slice.
  - **Fix : curseur excentré lors du placement.** Les formes de pièce
    stockent toujours leur cellule d'origine en bas-à-gauche de leur
    boîte englobante (`PieceShapeCatalog`) ; comme la case survolée/
    cliquée servait directement de cette origine, la pièce apparaissait
    décalée en haut-à-droite du curseur au lieu d'être centrée dessus.
    Nouvelle méthode `GridView.GetPlacementOrigin(x, y)` qui décale la
    case par la moitié (arrondie vers le bas) de la largeur/hauteur de la
    boîte englobante de la forme sélectionnée — utilisée identiquement
    par l'aperçu de survol (`OnCellHoverEnter`) ET par le placement réel
    (`OnCellClicked`), pour que l'aperçu affiché corresponde toujours
    exactement à ce qui sera posé.
  - Texte "Modifiers" du panneau de modifiers actifs (`ModifierPanelView`)
    doublé (15→30) et repositionné légèrement plus haut (`anchoredPosition`
    -10→-6) ; la liste des lignes en dessous (`_rowsContainer`) décalée en
    conséquence (-40→-62) pour ne pas chevaucher le titre agrandi.
- **Nouvelle passe sur le panneau de modifiers et les cartes de draft
  d'upgrade** (sur demande explicite, avec un screenshot de référence
  pour le premier point — non reçu côté outils, ajusté au jugé).
  - Texte "Modifiers" remonté encore un peu plus (`anchoredPosition`
    -6→-2, aussi proche du bord haut du panneau que l'art le permet sans
    sortir de la bande d'en-tête de `panel_bg.png`) ; la liste des lignes
    suit (-62→-58).
  - Cartes de draft d'upgrade (`DraftView.BuildCard`, PAS les cartes de
    modifiers dans `ModifierDraftView`, vocabulaire distinct dans le
    jeu) 25% plus grandes — nouvelle constante `CardScale = 1.25f`,
    `CardWidth`/`CardHeight` passent de 200x234 à 250x292.5, et chaque
    autre décalage/taille en pixels à l'intérieur de `BuildCard`
    (bannière du nom, rareté, description, bouton Choose) multiplié par
    le même facteur pour garder une mise en page proportionnelle plutôt
    que de tasser les mêmes marges dans une carte plus grande. Les
    tailles de police du nom/de la rareté ne changent PAS (non demandé).
  - Texte de description : couleur passée de `UITheme.TextMuted` à noir
    plein (`Color.black`).
  - Texte du bouton "Choose" (sur les cartes d'upgrade) : taille 14→21
    (+50%).
- **Fix : lisibilité de la ligne rareté/type sur les cartes d'upgrade**
  (sur demande explicite avec screenshot — "les textes d'upgrades ... difficile
  à lire ... color theory, la grosseur"). Cause : `UpgradeVisualDefaults.
  GetRarityColor` (Common = `#effae6` quasi-blanc, Rare = `#f0b38d` pêche
  pâle) a été conçu pour les fonds SOMBRES où il est utilisé ailleurs
  (panneau du tooltip, badge de trait) — sur le fond lavande clair de
  `card_bg_3.png` (`DraftView.BuildCard`), ces teintes pâles sur fond
  clair devenaient quasiment invisibles (Uncommon, en bleu moyen
  `#65aed6`, restait le seul à peu près lisible des trois).
  - Nouveau `UpgradeVisualDefaults.GetRarityColorOnLight` : mêmes trois
    teintes (gris-ardoise pour Common, bleu pour Uncommon, orange pour
    Rare) mais assombries/saturées pour contraster sur fond clair au
    lieu de fond sombre — même famille de teinte donc la rareté reste
    reconnaissable au premier coup d'œil dans les deux contextes, seule
    la clarté change selon le fond. `GetRarityColor` (fonds sombres)
    reste inchangée et toujours utilisée par `TraitBadgeView` pour le
    tooltip.
  - `DraftView.BuildCard` utilise maintenant `GetRarityColorOnLight` pour
    la ligne rareté/type, avec une taille de police augmentée (12→14) et
    une boîte légèrement plus haute (16→20 avant mise à l'échelle
    `CardScale`) ; le nom de l'upgrade sur la bannière passe aussi de
    16 à 18 pour renforcer la hiérarchie visuelle de la carte. La
    description reste inchangée (déjà en noir plein sur fond clair,
    contraste déjà optimal) pour ne pas risquer un débordement sur le
    bouton "Choose" en dessous avec les descriptions les plus longues.
- **Nouvelle passe de lisibilité sur les cartes d'upgrade + effet de clic
  sur les boutons** (sur demande explicite).
  - Nom de l'upgrade (bannière) : 18→27 (+50%). Ligne rareté/type :
    14→21 (+50%). Les deux décalés/agrandis pour ne pas se chevaucher
    (bannière 40→46 avant `CardScale`, boîte de la ligne rareté 20→30).
  - Description : 14→15, plus une bonne partie du "flou" ressenti vient
    probablement du texte redevenu petit par rapport aux éléments
    voisins désormais bien plus grands — `CardHeight` gagne +30px fixes
    (en plus du `CardScale` existant) pour laisser à la description
    assez de place même dans le pire cas (~190 caractères, la
    description la plus longue du jeu) sans chevaucher le bouton
    "Choose" en dessous.
  - **Fix : effet de survol/clic manquant sur TOUS les boutons** (pas
    seulement Choose/Cancel — c'est la même fonction partagée). Cause :
    `Selectable`/`Button` assigne normalement son `targetGraphic` tout
    seul via `Reset()`, mais Unity n'appelle `Reset()` que pour les
    composants ajoutés depuis l'Inspector — comme tout ce jeu est
    construit par script (`AddComponent`), `targetGraphic` restait
    `null` sur tous les boutons du jeu et la transition de couleur
    (survol/pression, déjà configurée dans `FinishButton`) ne s'est en
    fait jamais affichée. `UIFactory.FinishButton` assigne maintenant
    `btn.targetGraphic` explicitement.
  - En plus de ce fix, nouveau `ButtonPunchEffect` (même technique de
    scale-bounce que `GridCellView.Pulse()`/`ComboView.Pulse()`) —
    petit "squish" au clic, ajouté automatiquement par
    `UIFactory.FinishButton` à tous les boutons du jeu pour un retour
    tactile plus net que la seule teinte de couleur.
- **Retrait des upgrades/modifiers liés aux locked cells (boss round),
  retrait de Symétrie, buff de Color Wheel, preview visuelle pour les
  Specialist** (sur demande explicite).
  - **Driller Tile** (upgrade de tuile) retiré entièrement : `UpgradeId`,
    `UpgradeDefinition`, `UpgradeSystem` (compteur + case `Apply`),
    `PieceTraitKind.Driller`, `DeckManager.TagDrillerTokensRandom`,
    `RunManager` (case de dispatch, `ApplyDrillerBonus` + ses deux
    helpers de détection de case verrouillée), `PieceTraitVisualDefaults`
    (nom/description/rareté/couleur de badge), `ScoringConstants.
    DrillerBonus`, et les tests associés (`DeckManagerTests`,
    `UpgradeSystemTests`, `RunManagerTests`). Raison : "trop abstrait
    trop longtemps pour le joueur" — le joueur porte cette pièce
    enchantée potentiellement plusieurs manches avant qu'une manche boss
    (avec des cases verrouillées) ne la rende pertinente.
  - **Trou dans la Grille, Cœur de Pierre, Diagonale Verrouillée, Sans
    Doublon** (4 modifiers) retirés entièrement — mêmes raisons : leur
    condition de déclenchement dépend des cases verrouillées des manches
    boss (Sans Doublon n'a pas de check de verrouillage dans son code,
    mais est structurellement quasi impossible à déclencher en dehors
    d'une manche boss — seulement 5 couleurs possibles pour une ligne de
    8 cases). `ModifierId`, `ModifierDefinition` (+ `All[]`),
    `GridManager` (cases de dispatch + méthodes `Apply*`/helpers
    associées : `IsAdjacentToLockedCell`, `IsFullyBoxedIn`,
    `IsDiagonallyAdjacentToLockedCell`, `HasNoDuplicateColor`),
    `ScoringConstants`, `ModifierVisualDefaults` (abréviations), et les
    tests associés (`GridManagerModifierTests`) tous retirés/nettoyés.
  - **Symétrie** (modifier) retiré entièrement — jugée peu claire et
    difficile ("je n'aime plus ... trop compliqué à comprendre" pattern
    déjà vu pour Mirror Tile). Même nettoyage : `ModifierId`,
    `ModifierDefinition`, `GridManager.ApplySymetrie` + son helper
    `ColorsMatch`, `ScoringConstants.SymetrieBonusPerLine`,
    `ModifierVisualDefaults`, tests.
  - **Color Wheel** (`CercleChromatique`) : bonus par cellule 18→35 (sur
    demande explicite — très difficile à déclencher, il faut que les 4
    voisins cardinaux soient remplis ET montrent les 4 couleurs de base
    à la fois).
  - **Fix : les modifiers "...Specialist" (Forme\*) montrent maintenant
    un aperçu de la forme en carrés noirs au lieu d'un nom de
    domino/tromino/tétromino** (sur demande explicite — "je n'aime pas
    qu'on ait les nom des tetromino"). Nouveau
    `ShapePreviewFactory.BuildMono(container, shape, color)` — variante
    simplifiée de `Build` (pas de couleur de pièce/icône/badge de trait,
    juste la silhouette de la forme en un carré plein par cellule).
    Nouveau `ModifierVisualDefaults.GetSpecialistShape(ModifierId)` —
    associe chacun des 10 modifiers Forme\* à son `ShapeId`.
    `ModifierBadgeFactory.Create` construit maintenant ce mini-aperçu à
    la place de l'abréviation 2-lettres sur le badge, uniquement pour
    ces 10 modifiers (les autres gardent l'abréviation textuelle
    inchangée). Le nom complet ("L-Tetromino Specialist", etc.) reste
    affiché dans le tooltip au survol — seul le badge, l'élément visible
    en permanence dans le panneau/les cartes de draft, ne montre plus le
    nom du polyomino.
- **Joker piece à forme aléatoire + descriptions d'upgrades de tuile
  raccourcies** (sur demande explicite).
  - `DeckManager.AddJoker` prenait toujours `ShapeId.Single` en dur ;
    prend maintenant un `IRandomProvider` et pioche uniformément parmi
    les 10 formes (`InitialDeckFactory.ShapeOrder`, rendu `public` pour
    être réutilisé ici plutôt que de dupliquer la liste des formes).
    `UpgradeSystem.Apply` lui passe son `_rng` existant. Description de
    l'upgrade "Joker piece" mise à jour ("random shape" plutôt que
    "single"). Tests : `AddJoker_AddsSingleJokerToken` remplacé par
    `AddJoker_AddsAJokerColoredTokenOfSomeShape` (ne vérifie plus la
    forme) + nouveau `AddJoker_OverManySeeds_PicksMoreThanJustSingleShape`
    (statistique sur 100 graines, vérifie que plus d'une forme sort).
  - Les 13 upgrades de tuile ("Golden Cells", "Tinted Cells", etc.)
    avaient toutes la même intro verbeuse répétée ("Enchants 3 random
    pieces in the deck: one tile on each ..."), jugée trop longue.
    Remplacée par un gabarit court et uniforme : "3 pieces get a tile
    that ...", qui garde l'information essentielle (3 pièces affectées,
    une tuile enchantée chacune) sans la répéter en toutes lettres à
    chaque fois — le reste du texte (l'effet propre à chaque upgrade)
    est inchangé dans le fond, juste débarrassé du superflu.
- **Fix : texte flou dans les descriptions d'upgrade — tentative #1
  (annulée)** : diagnostic initial via la fiche du pack de polices
  (`Digitalt_spec.pdf`) — `Digitalt.ttf` est une police d'affichage très
  grasse/épaisse conçue pour des titres courts en gros caractères, pas
  pour du texte de paragraphe ; à 14-15pt ses traits épais mangent
  l'espace entre les lettres. Première tentative : basculer les textes
  de description sur la police standard d'Unity (`UIFactory.BodyFont()`
  + `CreateBodyText`). **Annulée sur demande explicite** ("je ne veux
  pas la font de unity, je veux celle que je t'ai donné") — `BodyFont`/
  `CreateBodyText` retirés, `DraftView`/`TooltipView` repassés sur
  `CreateText` (`Digitalt` partout, y compris les descriptions).
  - **Tentative #2 (en place)** : garder `Digitalt` partout, mais
    attaquer le flou par les réglages d'import/rendu plutôt que par un
    changement de police :
    - `Digitalt.ttf.meta`/`Digitalt.otf.meta` : `fontRenderingMode`
      0 (Smooth) → 1 (Hinted) — force les contours des glyphes à
      s'aligner sur la grille de pixels au lieu d'un antialiasing pur,
      normalement plus net à petite taille pour une police grasse.
      `characterPadding` 1 → 2 — marge un peu plus généreuse autour de
      chaque glyphe dans l'atlas de la police, pour éviter tout
      débordement/bavure entre glyphes voisins à petite taille.
    - `GameBootstrap.BuildCanvas` : `canvas.pixelPerfect = true` — avec
      `CanvasScaler.ScaleWithScreenSize`, le facteur d'échelle réel n'est
      généralement pas un nombre entier, ce qui laisse le texte à des
      positions sous-pixel (flou d'antialiasing, plus visible sur les
      traits épais de Digitalt) ; `pixelPerfect` arrondit la position de
      rendu de chaque élément UI au pixel le plus proche.
    - Non vérifié visuellement (pas d'éditeur Unity dans cet
      environnement) — ces trois réglages sont les leviers standards pour
      ce symptôme sans changer la police elle-même ; si le flou persiste
      après ça, la cause est probablement la graisse/le style de la
      police elle-même (un seul poids disponible dans le pack, pas de
      variante plus fine à utiliser à la place).
- **New Run button skinné + cap de 5 modifiers retiré (illimité) +
  panneau de modifiers en grille 2 colonnes sans fond + 9 nouveaux
  modifiers (slots de main / taille de pièce / couleur)** (sur demande
  explicite, un seul message groupant les trois).
  - **Bouton "New Run"** : `EndScreenView` utilisait encore
    `UITheme.ButtonSelected` (couleur plate) au lieu du sprite du pack
    "Colorful UI" comme le bouton "Choose" du draft. Remplacé par
    `UISprites.ChooseButtonBackground`, même pattern que les boutons
    Choose/Cancel déjà skinnés plus tôt dans la session.
  - **Cap de modifiers retiré** : `RunManager.MaxActiveModifiers` (5)
    supprimé entièrement, avec tout le flux de retrait forcé qu'il
    déclenchait — `RunState.AwaitingModifierRemoval`,
    `RunManager.RemoveModifierAndAdvance`,
    `ModifierDraftView.ShowRemoval`/`ModifierRemoved`/`_isRemovalMode`,
    et le branchement correspondant dans `GameBootstrap.OnModifierPicked`/
    `OnModifierRemoved`. `ApplyModifierPick` ajoute maintenant le
    modifier et avance directement au tour suivant, sans jamais
    redemander de retrait — le nombre de modifiers actifs n'a plus de
    plafond. Tests : `ApplyModifierPick_RequiresRemoval_WhenPushing...`
    remplacé par `ApplyModifierPick_NeverRequiresRemoval_ModifierCount...`
    (vérifie 7 picks d'affilée, au-delà de l'ancien cap de 5, sans jamais
    passer par un état de retrait).
  - **Panneau de modifiers (`ModifierPanelView`)** : le fond
    9-slice par ligne (`UISprites.ModifierCardBackground`, désormais
    inutilisé et retiré de `UISprites`) est retiré — chaque modifier
    n'affiche plus que son badge (icône + abréviation/aperçu de forme).
    Layout passé de `VerticalLayoutGroup` (1 colonne) à
    `GridLayoutGroup` 2 colonnes (`constraintCount = 2`), même pattern
    que `ModifierDraftView`. Le panneau recalcule sa propre hauteur à
    chaque `Refresh` (`HeaderHeight + lignes×badge + espacements +
    padding`) pour rester ajusté au contenu quel que soit le nombre de
    modifiers actifs (désormais illimité).
  - **Fix : le titre "MODIFIERS" changeait de hauteur à l'écran selon le
    nombre de modifiers actifs** (rapporté avec captures d'écran à 1, 3
    et 5 modifiers). Cause : `_root` était ancré/pivoté au CENTRE
    vertical (`anchorMin/Max = (0, 0.5)`, `pivot = (0, 0.5)`) — un
    pivot centré fait grandir le panneau symétriquement dans les deux
    directions quand `sizeDelta.y` change, donc le bord haut (et le
    header qui y est ancré) se déplaçait de la moitié du delta de
    hauteur à chaque changement du nombre de modifiers. Fix : ancrage/
    pivot déplacés au HAUT (`(0, 1)`), avec un `anchoredPosition`
    équivalent à l'ancien centrage vertical (hauteur fixe 460 d'avant
    ce lot) — le panneau ne grandit plus que vers le bas, le bord haut
    (et donc le header) reste maintenant à une position écran
    constante quel que soit le nombre de modifiers.
  - **Fix #2 (cause réelle) : fond du panneau remplacé, "Modifiers" sur
    sa propre bannière** — le fix d'ancrage ci-dessus n'était qu'une
    partie du problème ; la vraie cause, signalée avec des captures
    montrant le titre à des hauteurs différentes selon le nombre de
    modifiers, c'est qu'on étirait une image 9-slice (`panel_bg.png`)
    dont l'art contient une bande d'en-tête bleue distincte "cuite"
    dans ses bordures 9-slice — cette bande se comprime/étire de façon
    visible quand la hauteur totale du panneau change, faisant bouger
    le texte par-dessus. Remplacé par le même principe que les cartes
    d'upgrade : fond du panneau = `card_bg_2.png` (une carte plate sans
    bande spéciale, s'étire proprement à n'importe quelle hauteur —
    `UISprites.ModifierPanelBackground` remplace `panel_bg` par
    `card_bg_2`) + le titre "Modifiers" posé sur sa propre bannière
    `Union.png` (nouveau `UISprites.ModifierHeaderBanner`, même sprite
    que `UpgradeNameBanner` mais propriété séparée par convention —
    même pattern que le nom d'une carte d'upgrade dans
    `DraftView.BuildCard`). La bannière a une taille fixe indépendante
    du panneau, donc son rendu ne varie plus jamais avec le nombre de
    modifiers actifs.
  - **Fix #3 : coins blancs de la carte visibles aux deux angles
    supérieurs de la bannière** (capture d'écran à l'appui) — la
    bannière `Union` avait une marge (`PanelWidth - 16`, décalée de 8px
    depuis le haut), même pattern que la bannière de nom d'upgrade dans
    `DraftView`. Mais les coins arrondis du haut de `card_bg_2` sont
    plus larges que sa bordure 9-slice du haut (seulement 6px), donc un
    encart de 8px ne suffisait pas à les couvrir — ils dépassaient de
    chaque côté de la bannière, visibles comme deux formes blanches
    arrondies. Fix : bannière posée à ras du bord (`anchoredPosition
    (0, 0)`, largeur = `PanelWidth` pleine, sans marge) pour couvrir
    entièrement le haut de la carte, coins compris.
  - **Fix #4 (abandon de la bannière) : "Modifiers" en texte plat, dans
    la couleur de fond du jeu** (sur demande explicite — "on essaye
    autre chose") — après le fix #3, la bannière `Union` couvrait bien
    les coins mais l'approche restait fragile (dépendante d'un
    alignement précis entre deux sprites différents). Remplacée par du
    texte simple directement sur la carte `card_bg_2`, coloré avec
    `UITheme.Background` (`#372e4d`, la couleur de fond du jeu) plutôt
    que `TextPrimary` — plus besoin d'aligner une bannière du tout.
    `UISprites.ModifierHeaderBanner` retiré (propriété plus utilisée).
    Le fichier `Union.png` lui-même N'A PAS été supprimé du dépôt —
    `UISprites.UpgradeNameBanner` s'en sert encore pour le nom des
    cartes d'upgrade dans `DraftView`, le retirer casserait cette
    fonctionnalité distincte.
  - **Fix #5 : "Modifiers" en blanc, collé au tout haut de la boîte**
    (sur demande explicite) — couleur passée de `UITheme.Background`
    (sombre, choisie pour le fix #4) à `Color.white` (blanc pur,
    pas `TextPrimary` qui est crème `#effae6`), et `anchoredPosition`
    remis à `(0, 0)` (au lieu de `(0, -8)`) pour que le texte touche
    directement le bord haut du panneau plutôt que d'en être décalé.
  - **Fix #6 : texte blanc invisible sur la carte quasi-blanche**
    ("le texte est disparu", capture d'écran à l'appui) — le fix #5 a
    rendu le titre littéralement illisible : blanc sur `card_bg_2`
    (elle-même quasi blanche) = zéro contraste. Fix : petite barre
    plate (un simple `UIFactory.CreatePanel`, pas un sprite 9-slice)
    dans la couleur de fond du jeu (`UITheme.Background`) posée à ras
    du bord haut et sur toute la largeur, DERRIÈRE le texte blanc —
    donne le contraste nécessaire tout en couvrant les coins arrondis
    de la carte par-dessus (des coins DROITS n'ont besoin d'aucun
    alignement avec les coins arrondis de la carte en dessous,
    contrairement aux tentatives précédentes avec la bannière `Union`,
    donc ce problème-là ne peut plus revenir). Pas d'`Outline`/contour
    de texte ajouté (respecte la demande explicite antérieure de
    retirer bold/outline de tous les textes) — le contraste vient
    entièrement de la barre derrière, pas du texte lui-même.
  - **Fix #7 : barre retirée, titre flotte au-dessus de la carte** (sur
    demande explicite — "retire la barre... on va le monter en haut de
    card_bg_2.png") — `HeaderBar` retiré entièrement ; le texte
    "Modifiers" est maintenant ancré au bord haut de la carte avec un
    pivot BAS et un petit décalage positif (`anchoredPosition (0, 6)`,
    `pivot (0.5, 0)`), donc il se dessine juste AU-DESSUS de la carte,
    par-dessus le fond sombre du jeu lui-même — le blanc y est
    parfaitement lisible sans aucun élément supplémentaire. `HeaderHeight`
    (58, l'espace réservé pour le header À L'INTÉRIEUR de la carte)
    remplacé par `TopPadding` (16, symétrique à `BottomPadding`) —
    les badges commencent maintenant juste sous le bord haut de la
    carte plutôt que sous un bandeau qui n'existe plus.
  - **Fix #8 : carte déformée/dédoublée à 0 modifier actif** (capture
    d'écran à l'appui — "comme si deux images se superposent") — avec
    zéro modifier, `TopPadding + BottomPadding` seul ne donne que 32 de
    hauteur, à peine au-dessus des bordures 9-slice de `card_bg_2`
    elle-même (24 bas + 6 haut = 30) : il ne reste presque plus de
    place pour la portion étirable du milieu, et les morceaux de
    bordure haut/bas se chevauchent visuellement (le "dédoublement"
    observé). Nouvelle constante `MinPanelHeight` (64) — la hauteur du
    panneau (calculée dans `Build` ET dans chaque `Refresh`) ne
    descend plus jamais en dessous, quel que soit le nombre de
    modifiers actifs.
  - **Refonte finale : retour à `panel_bg.png`, texte dans le bandeau
    d'en-tête, hauteur STATIQUE pour 10 modifiers (2x5)** (sur demande
    explicite — "pour éviter les problèmes on va faire autrement").
    Après une longue série de fixes (#1 à #8) tous liés d'une manière
    ou d'une autre au fait que le panneau changeait de hauteur à
    l'exécution, la cause commune est éliminée à la racine : le
    panneau utilise maintenant une taille FIXE, calculée une fois à la
    compilation (`PanelHeight = HeaderHeight + 5×BadgeSize +
    4×BadgeSpacing + BottomPadding`, pour 2 colonnes × 5 lignes = 10
    badges) et jamais modifiée dans `Refresh`. Ça permet de:
    - Remettre `panel_bg.png` comme fond (`UISprites.ModifierPanelBackground`
      repasse de `card_bg_2` à `panel_bg`) — sa bande d'en-tête bleue
      "cuite" dans les bordures 9-slice, la cause du tout premier bug
      de cette série, ne pose plus problème puisqu'elle n'a plus jamais
      besoin de s'étirer/se comprimer à l'exécution.
    - Remettre le texte "Modifiers" directement DANS cette bande
      d'en-tête (`UITheme.TextPrimary`, `TextAnchor.UpperCenter`,
      `anchoredPosition (0, -4)`) — le design d'origine, avant toute
      cette série de fixes, qui fonctionnait très bien tant que le
      panneau ne changeait pas de taille.
    - Ancrage remis au CENTRE vertical (`anchorMin/Max (0, 0.5)`,
      pivot `(0, 0.5)`) — safe maintenant que la taille ne change
      plus jamais, le bug de centre-pivot du tout premier fix (#1)
      ne peut plus se reproduire non plus.
    Les modifiers actifs restent illimités (`RunManager` n'a toujours
    aucun plafond) — au-delà de 10, la grille continue simplement de
    s'étendre par-delà la zone visible de la carte plutôt que de
    redimensionner le panneau.
  - **9 nouveaux modifiers (4ème lot)** — "slot de main, taille de
    pièce, bonus par couleur" demandés sans valeurs numériques précises ;
    interprétation de ce projet, documentée ici et dans le code :
    - **Slot 1/2/3 Loyalty** (`SlotUn`/`SlotDeux`/`SlotTrois`) : double
      le bonus de groupe de ce placement quand la pièce jouée vient du
      slot de main correspondant (0/1/2). Seul cas parmi tous les
      modifiers où `GridManager.PlacePiece` ne peut PAS évaluer
      lui-même l'effet — il ignore totalement de quel slot vient une
      pièce, seul `RunManager.PlacePiece(handIndex, x, y)` le sait.
      Résolu après coup dans `RunManager` (nouvelle
      `ApplyHandSlotModifierBonus`), même pattern déjà utilisé pour les
      `PieceTrait` du 2ème lot (Mirror/Catalyst/etc.) via
      `ApplyPostPlacementTraitBonus`.
    - **Large Format** (`GrandFormat`) : +8 pts par cellule placée
      quand la pièce jouée a au moins 3 cellules (récompense les
      pièces moyennes/grosses : tromino et tétromino).
    - **Off-Size** (`HorsNorme`) : +12 pts flat quand la pièce jouée
      n'a PAS exactement 3 cellules (récompense les tailles extrêmes —
      1, 2 ou 4 cellules — plutôt que la taille "moyenne").
      Interprétation du texte source ambigu ("point bonus lorsqu'il y a
      plus qu'un exactement un certain nombre de tuile ... point bonus
      lorsqu'il y a moins ou plus qu'un certain nombre de tuile") comme
      une paire complémentaire autour d'un seuil à 3 cellules.
    - **Coral/Teal/Violet/Lime Glow** (`EclatCoral`/`EclatTeal`/
      `EclatViolet`/`EclatLime`) : +4 pts par cellule du groupe quand la
      couleur de ce placement correspond — contrairement à
      "Devotion" (double intégralement le bonus de groupe), un bonus
      plat par tuile, plus proche du "bonus par tuile d'une certaine
      couleur" demandé littéralement. Un groupe étant toujours
      monochrome (`FindConnectedGroup`), ça revient à
      `groupCells.Count × 4` dès que la couleur correspond.
    - Fichiers touchés pour ce 4ème lot, suivant la checklist standard :
      `ModifierId`, `ModifierDefinition` (+ `All[]`),
      `GridManager` (dispatch pré-clear + `ApplyGrandFormat`/
      `ApplyHorsNorme`/`ApplyEclat`), `RunManager`
      (`ApplyHandSlotModifierBonus`), `ScoringConstants`,
      `ModifierVisualDefaults` (abréviations), tests
      (`GridManagerModifierTests` pour les 6 modifiers évaluables par
      `GridManager`, `RunManagerTests` pour les 3 modifiers de slot qui
      ne le sont pas).
- **3 upgrades visuels de feedback** (sur demande explicite, un seul
  message groupant les trois) :
  - **Popup de points d'un modifier affiché sur son icône, pas sur une
    tuile** — `GameBootstrap.PlayPlacementSequence` ancrait tous les
    popups "+X" (y compris ceux des modifiers) sur la case de la
    grille via `GridView.GetCellTransform`. Nouveau
    `ModifierPanelView.GetBadgeTransform(ModifierId)` (parcourt les
    listes parallèles `_rowIds`/`_rowBadges` déjà utilisées par
    `Pulse`) — pour un `ScoreEvent` de type `Modifier`, le popup et la
    pulsation de cellule (`GridView.PulseCell`) sont remplacés par une
    ancre sur le badge du modifier dans le panneau latéral (avec repli
    sur la case si le badge est introuvable, par prudence). Les
    événements Golden/Group/Trait ne changent pas — seuls ceux
    provoqués par un modifier actif changent d'ancre.
  - **Nombre d'utilisations d'un modifier dans son tooltip** —
    `RunManager` garde maintenant un `Dictionary<ModifierId, int>`
    (`_modifierUsageCounts`), incrémenté par une nouvelle
    `CountModifierUsage(placement)` appelée en toute fin de
    `PlacePiece` (après le bonus des modifiers de `GridManager` ET
    celui des modifiers de slot ajouté après coup — elle relit donc la
    liste finale de `ScoreEvents`, peu importe qui a produit chaque
    entrée) : chaque `ScoreEvent` de type `Modifier` compte comme une
    "utilisation". Nouveau `RunManager.GetModifierUsageCount(id)`.
    Exposé jusqu'au tooltip via un délégué optionnel
    `System.Func<ModifierId, int>` enfilé à travers
    `ModifierPanelView.Build` → `ModifierBadgeFactory.Create` →
    `ModifierBadgeView.Init` — interrogé À CHAQUE survol (pas mis en
    cache à la construction du badge, puisque le compte change à
    chaque placement) et affiché comme sous-titre du tooltip ("Used Nx
    this run"), en réutilisant le slot `subtitle` déjà existant de
    `TooltipView.Show`. Seul `ModifierPanelView` (modifiers déjà
    actifs) passe ce délégué ; `ModifierDraftView` (modifiers pas
    encore choisis) laisse le paramètre à `null`, donc aucun sous-titre
    ne s'affiche là. `GameBootstrap` passe une LAMBDA
    (`id => _run.GetModifierUsageCount(id)`), pas la méthode liée
    `_run.GetModifierUsageCount` directement — `_run` est réaffecté au
    restart mais `ModifierPanelView` n'est jamais reconstruit (juste
    `Refresh`), donc un délégué lié à l'ancienne instance aurait
    continué d'interroger un run abandonné pour toujours.
  - **Highlight du groupe complet lors du survol d'un emplacement
    valide** — jusqu'ici, survoler une case avec une pièce en main ne
    prévisualisait que l'empreinte de la pièce elle-même
    (`GridView.OnCellHoverEnter`/`SetHoverTint`), pas le reste du
    groupe connecté qu'elle rejoindrait. Nouveau
    `GridManager.PreviewGroup(shape, color, x, y)` : réutilise
    TEL QUEL le flood-fill privé `TryVisitGroupNeighbor` déjà employé
    par `FindConnectedGroup`/`PlacePiece`, mais amorcé avec les
    cellules de la pièce elle-même pré-ajoutées à `visited`/`stack`
    COMME SI elles étaient déjà remplies — sans jamais toucher l'état
    réel de la grille (aucune mutation), donc utilisable en pur
    aperçu pendant que le joueur choisit encore où déposer. Côté
    présentation : `GridView.OnCellHoverEnter` appelle `PreviewGroup`
    uniquement quand le placement est valide, puis surligne toutes les
    cases du groupe résultant qui NE font PAS partie de l'empreinte de
    la pièce elle-même (celles-ci gardent leur propre highlight
    vert/rouge existant). Tests : `GridManagerTests` (`PreviewGroup_*`,
    y compris une vérification explicite qu'aucune mutation de grille
    ne se produit).
  - **Fix : highlight de groupe invisible + popup de modifier invisible**
    (rapporté juste après coup, sans capture d'écran cette fois) :
    - **Highlight de groupe** : la première implémentation utilisait un
      lerp de couleur statique (`GridCellView.SetGroupPreviewHighlight`,
      0.35 vers `UITheme.HoverValid`) — trop subtil pour être remarqué
      contre la couleur déjà saturée d'une case remplie ("je ne vois
      aucun highlight... essaye de les faire pulser un peu au lieu").
      Remplacé par un simple appel à `GridCellView.Pulse()` (le même
      rebond d'échelle déjà utilisé pour le feedback de score) sur
      chaque case du groupe prévisualisé — `SetGroupPreviewHighlight`
      et la liste `_groupPreviewCells` qu'il fallait réinitialiser dans
      `ClearHover` sont retirés entièrement, `Pulse()` se réinitialisant
      déjà tout seul.
    - **Popup de modifier invisible** : le popup de points ET son
      animation vers le haut fonctionnaient déjà (voir plus haut) —
      mais `FeedbackLayer` est construit AVANT `ModifierPanelView` dans
      `GameBootstrap.BuildUI`, et en uGUI un sibling construit plus tôt
      se dessine EN DESSOUS d'un sibling construit plus tard. Le popup
      apparaissait donc bien sur le badge du modifier, mais caché
      derrière le fond opaque du panneau de modifiers, invisible.
      `FeedbackLayer.SpawnPopup` appelle maintenant
      `_root.SetAsLastSibling()` avant de créer chaque popup — même
      fix déjà en place pour `TooltipView`, pour la même raison
      (toujours au-dessus de tout le reste à l'écran).
- **La ou les tuiles qui ont produit les points d'un modifier pulsent
  maintenant en même temps que son icône** (sur demande explicite —
  "j'aime où on s'en va"). Depuis le déplacement du popup de points sur
  le badge (voir plus haut), `PlayPlacementSequence` n'appelait plus
  `GridView.PulseCell` du tout pour un `ScoreEvent` de type `Modifier`
  — seul le badge pulsait. Remis en place : la case correspondant à
  `scoreEvent.Position` pulse maintenant TOUJOURS (comme pour Golden/
  Group/Trait), en plus du badge pour un événement de type `Modifier`,
  pas à sa place. Les modifiers par-cellule (Forteresse, Carrefour,
  Prisonnier, etc.) génèrent déjà un `ScoreEvent` séparé par case
  qualifiante — donc chacune pulse à son tour au fil de la séquence,
  sans changement supplémentaire nécessaire ; les modifiers à bonus
  plat (Prisme, Devotion, etc.) n'ont qu'une seule case représentative
  (`placedCells[0]`) à faire pulser.
- **Le combo accélère à chaque ajout** (sur demande explicite — "pour
  que le joueur n'ait pas trop à attendre lors d'un gros combo").
  `PlayPlacementSequence` attendait un délai FIXE (`ScoreEventStaggerSeconds`
  = 0.22s, `LineClearStaggerSeconds` = 0.14s) entre chaque popup — un
  gros combo (beaucoup de cellules de groupe + lignes complétées +
  modifiers) prenait donc un temps qui grandissait linéairement avec sa
  taille. Nouvelle variable locale `staggerSpeed` (démarre à 1, multipliée
  par `ComboSpeedupFactor` après CHAQUE ajout au combo — que ce soit un
  événement de score, une cellule de ligne effacée, ou le rattrapage du
  multiplicateur final) : le délai réel de chaque étape est
  `délaiDeBase × staggerSpeed`, borné en dessous par `MinStaggerSeconds`
  pour qu'une très longue chaîne garde un minimum de rythme perceptible
  plutôt que de s'effondrer en un dump instantané. Une seule variable
  partagée entre les deux boucles (score events puis lignes effacées)
  plutôt qu'une par boucle — le combo accélère comme UNE séquence
  continue, pas deux qui repartiraient chacune à pleine vitesse.
  `ComboSpeedupFactor` = 0.9 (10% plus vite par ajout) jugé trop rapide
  sur premier essai — ramené à 0.97 (3% par ajout), et
  `MinStaggerSeconds` remonté de 0.03s à 0.1s en même temps (sur
  explicite demande — "10% c'est trop rapide, faisons 3% et floored
  plus haut").
- **Les slots de main ne se décalent plus quand on joue une pièce** (sur
  demande explicite — "laisse la slot 1 vide au lieu de transférer la
  slot 2 et 3 vers la slot 1 et 2"). `DeckManager._hand` était un
  `List<PieceToken>` qui RÉTRÉCISSAIT à chaque `PlayFromHand`
  (`_hand.RemoveAt(handIndex)`) — retirer l'index 0 décalait
  automatiquement les pièces des slots 1/2 vers 0/1 (comportement natif
  de `List.RemoveAt`), une main pleine ne se remplissant qu'une fois
  totalement vide. Au-delà de contredire la demande explicite, ça
  minait aussi la clarté des modifiers "Slot N Loyalty" (4ème lot,
  `SlotUn`/`SlotDeux`/`SlotTrois`) — l'identité "slot" d'une pièce
  n'était pas stable tant que la main n'était pas complètement vide.
  - `DeckManager._hand` devient `List<PieceToken?>` — TOUJOURS
    exactement `HandSize` (3) entrées ; un slot vide vaut `null` plutôt
    que d'être retiré de la liste. Nouvelle
    `DeckManager.IsHandFullyEmpty()` (remplace les anciens tests sur
    `Hand.Count == 0`). `PlayFromHand` fait maintenant
    `_hand[handIndex] = null;` (aucun décalage) et ne redistribue une
    main fraîche que quand `IsHandFullyEmpty()` est vrai. `DrawNewHand`
    laisse aussi chaque slot restant à `null` (plutôt que de
    raccourcir la liste) si jamais la pioche venait à s'épuiser en
    cours de tirage.
  - `Hand` est maintenant `IReadOnlyList<PieceToken?>` — répercuté
    partout où un appelant lisait directement `Hand[i]`/`Hand.Count` :
    `RunManager.PlacePiece` (vérifie `.HasValue` avant de déréférencer
    via `.Value`), `RunManager.HasAnyHandPlacement`/`EvaluateRoundEnd`
    (ignore les slots vides plutôt que de planter dessus),
    `GameBootstrap` (mêmes vérifications), et `HandView` — qui, en
    réalité, construisait DÉJÀ ses 3 emplacements de slot comme des
    objets fixes et indépendants (`_slotBackgrounds[3]`,
    `_previewContainers[3]`) en basculant juste leur contenu visible
    via `i < Hand.Count` : il a suffi de remplacer ce test par
    `Hand[i].HasValue` pour que l'UI affiche déjà correctement un slot
    vide à sa vraie position, sans aucun autre changement visuel.
  - Tests : `DeckManagerTests` (nouveaux
    `PlayFromHand_LeavesThatSlotEmpty_WithoutShiftingTheOthers`,
    réécriture de `PlayFromHand_OnlyRefillsWhenHandFullyEmpty`/
    `..._WithRefillIfEmptyFalse_...`/`Draw_IsWithoutReplacement_...`,
    nouveau helper `AllSlotsFilled`). `RunManagerTests` — la plupart des
    tests plaçaient une pièce via `Deck.Hand[0]` en supposant qu'il y
    en aurait toujours une là après un `PlayFromHand` précédent ; trois
    nouveaux helpers (`FirstOccupiedHandSlot`, `AllHandSlotsFilled`, et
    `ChurnUntilHandMatches` qui renvoie maintenant l'INDEX du slot
    trouvé au lieu de rien, en alternant les slots 0/1/2 plutôt que de
    ne rejouer que le slot 0) portent cette adaptation à travers la
    quinzaine de tests concernés, chacun utilisant maintenant l'index
    réel du slot occupé/trouvé plutôt que de supposer `0`.
- **Badge d'origine des upgrades de tuile + vue de deck en jeu** (sur
  demande explicite — "j'aimerais qu'on montre les upgrades des tuiles
  lorsqu'elles sont sur la grille, ça aide à keep track de son deck.
  Aussi ça me prendrait un input in game pour afficher son deck").
  - `Cell.OriginTrait` (nouveau champ `PieceTrait?`) : marque, purement
    cosmétique, du trait ayant enchanté cette case, posée par
    `RunManager.ApplyTokenTrait` pour TOUS les traits (y compris ceux
    du 2ème lot — Mirror/Catalyst/Twin/Detonator/Chameleon/Spark/Void —
    qui ne posent aucun des drapeaux Golden/Tinted/MultiplierZone).
    Contrairement à ces drapeaux (effacés juste après le score de la
    pose par `ClearTokenTraitCells`, sauf Seeder), `OriginTrait` n'est
    jamais dans la liste `transientCells` qu'on efface — il survit donc
    au score ET aux effacements de ligne (`GridManager.CheckAndClearLines`
    ne touche déjà pas Golden/Tinted/MultiplierZone), pour rester le
    seul indice visuel durable du trait posé. Remis à `null` seulement
    à la fin de la manche (`Cell.ResetForNewRound`), comme le reste.
  - `GridCellView` : 4ème badge (coin haut-droit, seul coin encore
    libre — Golden est haut-gauche, le badge spécial Tinted/Multiplier
    bas-droite, l'icône couleur et le marqueur invalide au centre),
    coloré via `PieceTraitVisualDefaults.GetBadgeColor` et portant un
    `TraitBadgeView` pour le tooltip au survol — même composant déjà
    utilisé par les badges de trait des pièces en main
    (`ShapePreviewFactory.BuildTraitBadge`). `GridView`/`GameBootstrap`
    doivent donc maintenant construire le `TooltipView` AVANT le
    `GridView` (et pas seulement avant `HandView` comme avant), et le
    lui passer en paramètre de `Build`.
  - `DeckView` (nouvelle vue) : montre la composition complète du deck
    persistant (`DeckManager.GetDeckComposition`), une ligne par
    combo forme/couleur avec son décompte et un badge de trait
    représentatif — même approche que la liste de types de
    `DraftView` (Retirer/Dupliquer/Recolorer), réutilisée telle quelle
    mais sans bouton ni flux de sous-choix puisque cette vue est
    purement informative. Basculée par la touche **Tab**
    (`GameBootstrap.Update`, toujours actif — contrairement au
    raccourci de debug F9 qui reste réservé à l'éditeur).
- **Bug corrigé : les tiles Tinted ne matchaient presque jamais** (sur
  signalement explicite du joueur — "les tinted tiles sont vraiment
  chiantes, il se peut qu'elle serve a rien parfois"). La description
  affichée en draft (`UpgradeDefinition.TintedCells`) a toujours promis
  "doubles the placement's ENTIRE score if it lands as **the piece's
  own color**", mais l'implémentation (`DeckManager.TagTintedTokensRandom`)
  tirait la couleur cible au hasard, **indépendamment** de la couleur
  réelle (fixe) de la pièce — un bug d'implémentation, pas un choix de
  design : la couleur d'une pièce ne change jamais d'elle-même, donc
  dans l'écrasante majorité des cas (toutes les couleurs sauf une sur
  ~7-8) la tuile ne pouvait plus JAMAIS matcher pour le reste de la
  partie, pas juste "parfois". `TagTintedTokensRandom` cible maintenant
  toujours la couleur propre du token — la tuile matche donc
  systématiquement. Les tokens Joker sont exclus de la sélection
  (nouveau paramètre `eligible` sur `TagRandomTokens`, partagé par tous
  les `Tag*TokensRandom`) : une cellule Joker posée garde `FilledColor
  = PieceColor.Joker` telle quelle en mémoire (jamais résolue vers la
  couleur d'un voisin, voir `GridManager.PlacePiece`), donc aucune
  TintedColor non-Joker ne pourrait jamais la matcher — l'enchantement
  serait resté mort de la même façon. Texte de tooltip
  (`PieceTraitVisualDefaults.GetDescription`) mis à jour en conséquence.
- **Différenciation Tinted Tile / Multiplier Zone** (sur remarque
  explicite du joueur, juste après le correctif ci-dessus : "A ce
  moment elle a le même effet que MultiplierZone, il faudrait trouver
  une manière de les différencier"). Une fois Tinted garanti de
  toujours matcher, les deux traits doublaient tous les deux
  intégralement le score de la pose (`(GroupBonus + GoldenBonus +
  LineClearScore) * multiplicateur`) — Tinted (Common) devenait donc
  une version strictement moins chère de Multiplier Zone (Uncommon),
  sans aucune différence mécanique. Le multiplicateur est maintenant
  scindé en deux sur `PlacementResult` : `GroupMultiplier` (inchangé,
  cumule Tinted ET Multiplier Zone) s'applique seulement à `GroupBonus
  + GoldenBonus` ; un nouveau `LineClearMultiplier` — qui ne compte
  QUE les cellules Multiplier Zone, jamais Tinted — s'applique
  seulement à `LineClearScore`. `Multiplier Zone` reste donc "double
  tout, bonus de ligne inclus" (portée large, rareté Uncommon) tandis
  que `Tinted Tile` devient "double le groupe et le golden, mais
  jamais le bonus de ligne" (portée plus étroite, rareté Common) —
  toujours garanti de se déclencher, juste plus faible. Aucun test
  existant n'a dû changer (`LineClearScore` valait 0 dans tous les cas
  déjà couverts, donc `TotalScore` reste identique) ; deux nouveaux
  tests (`GridManagerTests`) posent une ligne complète avec une
  cellule Tinted d'un côté et Multiplier Zone de l'autre pour figer la
  différence. Le popup de rattrapage du multiplicateur
  (`GameBootstrap.PlayPlacementSequence`) recalcule maintenant
  `multipliedExtra` à partir des deux facteurs séparément au lieu d'un
  seul `GroupMultiplier` global.
- **Ghost overlay sur le slot de main sélectionné + dé-sélection au
  re-clic** (sur demande explicite — "Il faut rajouter un ghost
  overlay quand on click sur un slot pour savoir qu'on l'a d'actif.
  Aussi si on re-click sur le même slot, on devrait dé-selectionner la
  slot"). Le seul signal "sélectionné" existant (`UpdateSelectionVisuals`
  teinte le SPRITE DE FOND du slot) est posé DERRIÈRE l'aperçu de la
  pièce — facile à manquer une fois que les couleurs de la pièce
  couvrent la majorité du slot. `HandView.Build` ajoute maintenant une
  Image supplémentaire par slot (`SelectionOverlay`, même sprite
  9-slice `HandSlotBackground` que le fond, teinté `UITheme.
  ButtonSelected` à 55% d'opacité), posée en DERNIER enfant du slot
  (donc au-dessus de l'aperçu) et `raycastTarget = false` (ne doit
  jamais avaler le clic destiné au Button du slot) — activée seulement
  sur le slot actuellement sélectionné, dans `UpdateSelectionVisuals`.
  Pour le re-clic : `HandView.OnSlotClicked` vérifie maintenant si
  `idx == _selectedIndex` et appelle `ClearSelection()` + un nouvel
  événement `SelectionCleared` (au lieu de re-sélectionner
  silencieusement le même slot) ; `GameBootstrap` s'y abonne pour vider
  l'aperçu de la grille (`_gridView.SetSelectedShape(null)`), comme
  après une pose réussie. La logique de sélection elle-même est
  extraite dans un nouveau `SelectSlot(idx)` privé (sans le test de
  toggle) — nécessaire parce que `BeginSlotDrag` appelait auparavant
  `OnSlotClicked` pour sélectionner le slot au début d'un drag ; avec
  le toggle en place, démarrer un drag sur un slot DÉJÀ sélectionné
  l'aurait dé-sélectionné par erreur au lieu de le garder actif pour le
  drop. `BeginSlotDrag` appelle maintenant `SelectSlot` directement, en
  contournant le toggle.
- **Le "ghost" suit maintenant le curseur en click-select, pas
  seulement en drag-and-drop + opacité liée à la validité** (sur
  demande explicite — "Lorsque je récupère une pièce d'une des slots,
  j'ai une tuile avec mon curseur seulement lors du drag and drop,
  j'aimerais que ce soit le cas pour les deux. Aussi j'aimerais que
  cette tuile là soit en 50% d'opacité lorsque le placement n'est pas
  règlementaire et 100% lorsque la position est valide"). Avant, le
  ghost (`HandView._dragGhost`) n'était montré/déplacé que pendant un
  drag actif (`BeginSlotDrag`/`DragSlot`/`EndSlotDrag`, via
  `HandSlotDragHandler`) ; un simple clic sélectionnait la pièce sans
  aucun aperçu suivant le curseur. Sa visibilité est maintenant purement
  fonction de la SÉLECTION (`HandView._selectedIndex >= 0`), plus de la
  présence d'un drag : `SelectSlot` (appelé aussi bien par
  `OnSlotClicked` que par `BeginSlotDrag`) affiche le ghost via le
  nouveau `ShowCursorGhost`, et un nouveau `Update()` le fait suivre
  `Input.mousePosition` à chaque frame tant qu'une pièce est
  sélectionnée — plus besoin d'un drag actif pour ça.
  `DragSlot`/`OnDrag` reste branché (et met toujours à jour la
  position depuis `eventData.position`) uniquement pour éviter un
  retard d'une frame pendant un drag réel — Update() ferait
  sensiblement la même chose de toute façon. `EndSlotDrag` ne cache
  plus le ghost inconditionnellement (il ne fait plus rien) : un drop
  raté doit laisser la pièce sélectionnée ET son ghost visible, prêts à
  retenter, au lieu de tout effacer silencieusement. Opacité :
  `CursorGhostValidAlpha` / `CursorGhostInvalidAlpha` remplacent
  l'ancien `DragGhostAlpha = 0.85f` — `SetHoveringValidDrop` (toujours
  branché sur `GridView.HoverValidityChanged`, qui se déclenche pareil
  qu'on soit en train de driver ou juste survoler en ayant cliqué)
  choisit maintenant directement entre les deux. Champ
  `_hoveringValidDrop` supprimé au passage (jamais lu nulle part, mort
  depuis le départ). `BeginSlotDrag` perd son paramètre
  `PointerEventData` (plus utilisé, la position initiale du ghost vient
  maintenant de `Input.mousePosition` dans `ShowCursorGhost`) —
  `HandSlotDragHandler.OnBeginDrag` mis à jour en conséquence.
  - **Clarification immédiate** : le premier jet mettait
    `CursorGhostValidAlpha = 1f` (opaque sur une position valide,
    fondu à 50% sinon), mais le joueur voulait dire autre chose par
    "100% d'opacité sur une position valide" — le preview DÉJÀ
    parfaitement aligné sur la grille (`GridCellView.SetHoverTint`,
    icône couleur sur chaque case du footprint), pas le ghost lui-même
    qui ne fait que suivre le curseur brut sans jamais vraiment
    s'aligner sur les cases. `CursorGhostValidAlpha` repassé à `0f`
    (le ghost redevient invisible sur une position valide, comme
    avant `DragGhostAlpha`) — seul `CursorGhostInvalidAlpha = 0.5f`
    (au lieu de l'ancien 0.85f) reste du changement précédent.
- **Preview de pièce à taille réelle** (sur signalement explicite —
  "J'ai un problème avec la single cell, le preview dans la slot et le
  ghost ne sont pas à taille réelle, j'aimerais que ce le soit").
  `ShapePreviewFactory.Build`/`BuildMono` calculaient la taille d'une
  case en divisant simplement la boîte du conteneur par le nombre de
  colonnes/lignes de la pièce (`Mathf.Min(container.sizeDelta.x / cols,
  container.sizeDelta.y / rows)`) — sans aucun plafond. Pour une pièce
  à 2+ cellules ça reste proche de la vraie taille de case (54px), mais
  pour **Single** (1x1), ça remplissait toute la boîte de preview
  (100x110 dans un slot de main ou le ghost) : ~100px, presque le
  double de la vraie taille de case sur la grille. Nouveau
  `VisualDefaults.GridCellSize = 54f` (Data ne pouvant pas dépendre de
  Presentation, la constante vit côté Data — même valeur que
  `GameBootstrap.CellSize`, qui la référence maintenant au lieu de
  dupliquer le littéral `54f`) sert de plafond supplémentaire dans le
  `Mathf.Min` des deux méthodes : une pièce qui a déjà besoin de plus
  de place garde exactement le même rendu qu'avant, seule une pièce qui
  aurait autrement été étirée AU-DELÀ de la vraie taille de case est
  maintenant bridée à 54px, peu importe la taille de sa boîte de
  preview.
- **Bug corrigé : les upgrades de tuile survivaient à leur propre
  destruction** (sur signalement explicite — "On oublie de détruire
  les tile upgrade, lorsque celles-ci sont détruite avec des line
  clear ou autre"). `GridManager` avait deux endroits qui vident une
  case (`CheckAndClearLines` pour un line clear, et
  `ClearRandomFilledCell` pour le trait "Void Tile") — tous les deux
  ne remettaient à zéro que `IsFilled`/`FilledColor`, en oubliant
  `IsGolden`/`IsTinted`/`IsMultiplierZone`/`OriginTrait`. Résultat : une
  case enchantée (notamment "Seeder", golden pour le reste de la manche
  tant qu'elle reste remplie) gardait son enchantement même une fois
  vidée — si une pièce complètement différente atterrissait ensuite sur
  cette même case, elle héritait injustement du bonus (golden, tinted,
  multiplicateur) d'un enchantement qui ne lui appartenait pas.
  Nouveau `Cell.ClearFill()` — centralise le vidage d'une case (tout
  sauf `IsLocked`, propriété de la manche boss et non de ce qui la
  remplit) et remet À LA FOIS `IsFilled`/`FilledColor` ET les 4 champs
  d'enchantement à zéro — appelé aux deux endroits ci-dessus à la place
  du couple `IsFilled = false; FilledColor = null;` répété
  manuellement. Nouveaux tests (`GridManagerTests`) : compléter une
  ligne contenant des cases Golden/Tinted/MultiplierZone/OriginTrait
  vide bien les 4 (et une pièce non-liée posée ensuite au même endroit
  ne score plus de bonus golden fantôme) ; `ClearRandomFilledCell` fait
  pareil sur la case qu'il vide.
- **Bug corrigé : impasse non détectée après un redraw de main
  complète** (sur signalement explicite, avec capture d'écran d'une
  grille bloquée — "Je suis dans une impasse... je ne peux pas jouer
  de tuile et pourtant je n'ai pas perdu"). `RunManager.EvaluateRoundEnd`
  saute volontairement sa vérification d'impasse quand la main est
  complètement VIDE (rien à évaluer) — mais `PlacePiece` tire
  IMMÉDIATEMENT une toute nouvelle main de 3 pièces juste après (`Deck.
  DrawNewHand()`) sans jamais revérifier si CETTE nouvelle main a ne
  serait-ce qu'un seul emplacement légal sur le plateau. Une grille
  devenue injouable pile au moment où la main se vidait passait donc
  inaperçue indéfiniment : le joueur se retrouvait avec 3 pièces qu'il
  ne pourra jamais poser, l'état restant `InProgress` pour toujours.
  Même bug (plus rare) dans `StartRound` : le tirage de la toute
  première main d'une manche boss (grille très verrouillée) n'était
  pas non plus revérifié. `EvaluateRoundEnd()` est maintenant rappelé
  juste après chaque `DrawNewHand()` (dans `PlacePiece` ET dans
  `StartRound`) — la garde "main vide → on saute la vérif" ne
  s'applique plus puisque la main venant d'être tirée n'est justement
  plus vide. Nouveau test (`RunManagerTests`) qui construit une grille
  entièrement verrouillée sauf l'empreinte exacte de la dernière pièce
  en main, purge du deck (via `RemoveOneOfType`, en respectant
  `DeckManager.MinDeckSize`) toute forme qui pourrait encore rentrer
  dans le trou que cette pose va rouvrir en complétant ses lignes/
  colonnes (vérification géométrique générique — testée à chaque
  rotation, pas de seed codé en dur), puis confirme que `State`
  bascule bien sur `RunDefeat` dès cette pose plutôt que de rester
  `InProgress` avec une main fraîche injouable.
- **Bastion Tile (upgrade de tuile "locked cell")** (sur demande
  explicite — "Locked cell upgraded. N'est pas cleared mais fait quand
  même les points cleared"). Nouveau `PieceTraitKind.Bastion` : une
  fois la pièce enchantée posée, sa case se verrouille en place pour
  le reste de la manche au lieu d'être vidée par un line clear, mais
  continue à rapporter le bonus de line clear à chaque fois que sa
  ligne/colonne se complète — exactement comme si elle avait été
  vidée, sauf qu'elle ne l'est jamais. Contrairement à la plupart des
  traits (stampés puis nettoyés dans la même pose via
  `ClearTokenTraitCells`), Bastion ne peut pas se verrouiller AVANT
  l'appel à `Grid.PlacePiece` : `CanPlace` la rejetterait comme une
  case déjà verrouillée. `RunManager.ApplyBastionEffect` s'exécute
  donc APRÈS que la pose a été résolue (comme "Void Tile"), et vérifie
  d'abord que la case est bien toujours remplie — si le line clear de
  cette pose même l'a déjà vidée avant qu'on ait pu la verrouiller,
  rien à faire cette fois-ci.
  - Côté `GridManager` : nouveau `Cell.IsBastion`, inclus dans
    `HasAnyModifier`. `CheckAndClearLines` (via le nouveau helper
    `CollectLineCell`) distingue maintenant une case verrouillée
    ordinaire (jamais ajoutée à `cellsToClear`, jamais comptée) d'une
    case Bastion verrouillée (jamais ajoutée à `cellsToClear` non
    plus, mais ajoutée à un nouveau `ClearInfo.BastionBonusCells`).
    `PlacePiece` ajoute ce compte au `LineClearScore` au même tarif
    que `ClearedCells` (`ScoringConstants.LineClearBonusPerCell`) et
    émet un nouveau `ScoreEventType.Bastion` par case (au lieu de
    `LineClear`, pour que la présentation ne tente pas de l'animer
    comme vidée — voir plus bas).
  - Côté présentation (`GameBootstrap`) : les événements `Bastion`
    passent par la boucle normale des popups (pulse + "+N", couleur
    `UITheme.Success`) mais ne touchent jamais `GridView.ClearCellVisual`
    (réservé à `ClearedCells`), donc la case reste visuellement remplie.
    `GridCellView.ApplyState` distinguait jusqu'ici "verrouillé" et
    "rempli" comme mutuellement exclusifs (une case boss verrouillée
    n'était jamais aussi remplie) ; nouveau `renderAsLockedObstacle =
    cell.IsLocked && !cell.IsBastion` pour qu'une case Bastion se
    rende comme une case normale remplie (couleur, fill tile, icône
    couleur, badge d'origine) plutôt que comme l'obstacle gris/pattern
    d'une case verrouillée classique.
  - `UpgradeId.BastionTile` (pool Grid, rareté Uncommon — entre les
    upgrades Common et les plus puissants comme Void/Beacon/Twin) +
    `DeckManager.TagBastionTokensRandom` + wiring `UpgradeSystem`/
    `PieceTraitVisualDefaults`, même schéma que tous les autres
    upgrades de tuile.
  - Nouveaux tests : `GridManagerTests` (une case Bastion verrouillée
    manuellement survit à un line clear tout en rapportant le bonus,
    `LockRandomCells`/nouveau `LockFreeCellsAndCheckClears` n'y
    touchent jamais puisqu'ils ne ciblent que des cases libres),
    `RunManagerTests` (flux complet via `DeckManager.TagBastionTokensRandom`
    — la case se verrouille à la pose, survit à un line clear déclenché
    par une pose complètement différente ailleurs sur le plateau).
- **Kamikaze Tile (upgrade de tuile destructrice)** (sur demande
  explicite — "Clear les 8 cell autour. +6 points par tuile détruite
  sauf tuile kamikaze posé à l'instant"). Nouveau
  `PieceTraitKind.Kamikaze` : à la pose, détruit (vide, via
  `Cell.ClearFill()`) chacune des 8 cases environnantes (voisinage de
  Moore) qui sont remplies et non verrouillées, et rapporte
  `ScoringConstants.KamikazeBonusPerDestroyedCell` (6) par case
  effectivement détruite. Comme "Void Tile", les propres cases de
  cette pose sont exclues de la destruction (même convention "on ne
  détruit jamais ce qu'on vient tout juste de poser") — géré dans
  `RunManager.ApplyKamikazeEffect`, résolu après coup comme Bastion
  (les deux rejoignent la liste des traits "second/troisième lot" qui
  ne stampent rien avant `Grid.PlacePiece`). `UpgradeId.KamikazeTile`
  (pool Grid, rareté Rare comme Void Tile — effet destructeur puissant)
  + `DeckManager.TagKamikazeTokensRandom` + wiring habituel. Nouveaux
  tests (`RunManagerTests`) : les 8 voisins remplis d'une case
  enchantée sont bien détruits et rapportent le bonus attendu ; une
  pièce à 2 cases (Domino H) dont l'autre case tombe dans le rayon de
  destruction de la case enchantée survit toujours, peu importe
  laquelle des deux cases a été tirée au sort par l'upgrade.
- **Refonte de la manche boss : verrouillage progressif au lieu d'un
  bloc fixe au démarrage** (sur demande explicite — "le boss est
  beaucoup trop difficile, on va faire autre chose. Chaque 3 pièce
  joué (après avoir compté les bonus), le boss va lock 2 nouvelle
  tuile dans un emplacement de la grille qui est libre. Il va falloir
  valider pour clear line si jamais ça permet de clear line").
  L'ancien verrouillage de 14 cases dès `StartRound` (avant même la
  première pose de la manche) est supprimé ; `RunConfig
  .BossLockedCellCount` disparaît au profit de deux nouvelles
  constantes, `BossLockPiecesInterval` (3) et `BossLockCellsPerInterval`
  (2). Pendant la manche boss, une fois tous les
  `RunConfig.BossLockPiecesInterval` pièces jouées, `RunManager
  .ApplyBossLockTick` verrouille 2 cases vides de plus — le plateau se
  resserre donc progressivement sur toute la manche plutôt que d'un
  coup, et le score de CETTE pose est déjà entièrement compté avant
  que le verrouillage n'intervienne ("après avoir compté les bonus").
  - Nouveau `GridManager.LockFreeCellsAndCheckClears` : ne choisit ses
    candidats QUE parmi les cases encore vides et non verrouillées
    (jamais une case que le joueur a réellement remplie — "un
    emplacement de la grille qui est libre"), puis revalide
    immédiatement pour un clear via le même `CheckAndClearLines` que
    pour une vraie pose ("il va falloir valider pour clear line si
    jamais ça permet de clear line") : si verrouiller la toute
    dernière case vide d'une ligne/colonne la complète, elle se vide
    et rapporte son score exactement comme d'habitude, y compris pour
    les cases Bastion. Retourne un nouveau `BossLockOutcome` (cases
    verrouillées, cases vidées, score, événements) — `LockRandomCells`
    (utilisée ailleurs pour d'anciens tests) filtre désormais aussi
    les cases déjà remplies par cohérence, même si son seul site
    d'appel restant s'exécute toujours sur un plateau tout juste
    remis à zéro.
  - `RunManager.PlacePiece` compte les pièces jouées cette manche
    (`CurrentBudget - PiecesRemainingThisRound`) et déclenche le tick
    tous les `BossLockPiecesInterval`, ajoutant son éventuel score au
    round/total AVANT `EvaluateRoundEnd()` (une victoire ou une
    impasse déclenchée par le verrouillage lui-même est donc bien
    détectée immédiatement). Nouveau `PlacementOutcome.BossLockedCells`
    pour que la présentation sache quand rafraîchir la grille
    (`GameBootstrap` appelle `GridView.Refresh()` seulement quand ce
    tick a effectivement eu lieu) ; texte de statut de la manche boss
    mis à jour pour décrire le nouveau mécanisme au lieu de l'ancien
    nombre fixe.
  - Nouveaux tests : `GridManagerTests` (`LockFreeCellsAndCheckClears`
    ne verrouille jamais une case remplie ; verrouiller la toute
    dernière case vide du plateau complète et vide effectivement ses
    lignes/colonnes), `RunManagerTests` (une manche boss démarre sans
    aucune case verrouillée, et exactement 2 nouvelles apparaissent
    pile après le 3e placement, pas avant — le run est avancé
    jusqu'à la manche boss via `DebugForceRoundComplete` en boucle
    plutôt qu'en jouant réellement 7 manches complètes).
- **8 nouveaux modificateurs** (sur demande explicite, conçus par
  Claude faute de liste fournie — brainstorm libre suivant les mêmes
  familles que les lots précédents, en évitant tout ce qui a déjà été
  retiré pour être "peu clair" comme Symétrie ou lié aux cases
  verrouillées comme Diagonale Verrouillée) :
  - **Diagonal** (`Diagonale`, Voisinage) : +5 pts par case du groupe
    posée sur l'une des deux diagonales principales du plateau
    (`x == y` ou `x + y == Size - 1`).
  - **Nest** (`Nid`, Voisinage) : +3 pts par case du groupe dont
    EXACTEMENT 3 des 4 voisins cardinaux sont remplis — variante plus
    accessible de Forteresse/Prisonnier (qui exigent respectivement 8
    et 4 voisins remplis).
  - **Solitaire** (`Solitaire`, Connexions) : +12 pts quand le groupe
    obtenu par cette pose est entièrement la pièce elle-même (aucune
    case préexistante fusionnée dedans) ET fait plus d'une case —
    l'inverse de Catalyst Tile (qui récompense au contraire la fusion
    avec l'existant) ; le cas à 1 case reste le pré carré d'Îlot.
  - **Open Space** (`EspaceLibre`, Roguelike) : +15 pts tant que le
    plateau entier compte au plus 16 cases remplies (25%) une fois la
    pose résolue — récompense un jeu qui garde le plateau dégagé,
    inspiré directement de "bonus si le plateau est à moins de X% de
    remplissage".
  - **Burst** (`Rafale`, Destruction) : +20 pts quand cette pose
    complète une ligne ET que la pose immédiatement précédente cette
    manche en avait déjà complété une — deux clears d'affilée,
    inspiré directement de "bonus pour enchaîner 2 clears sur 2
    placements consécutifs". Réutilise le compteur de streak déjà
    suivi pour Spark Tile (`GridManager.PlacementsSinceLastClear`,
    capturé avant que cette pose ne le mette à jour) plutôt que
    d'ajouter un nouveau champ : un streak de 0 juste avant cette pose
    veut dire que la précédente a cleared — sauf sur la toute première
    pose de la manche, où le streak commence aussi à 0 sans qu'il y ait
    eu de pose précédente (`previousGroupSize.HasValue` sert à
    distinguer les deux cas).
  - **Small Format** (`PetitFormat`, Roguelike) : +5 pts par case
    posée quand la pièce fait au plus 2 cases — le pendant "petit
    format" de Grand Format (qui récompense l'inverse, ≥3 cases).
  - **Freshness** (`Fraicheur`, Couleurs) : +10 pts quand la couleur
    de cette pose n'est encore nulle part ailleurs sur le plateau —
    un vrai "nouvel arrivant", distinct des Devotion/Éclat (qui visent
    toujours une couleur fixe précise) et de Prisme/Tricolore/
    Complémentaire (qui mesurent la diversité autour de la pose, pas
    sur tout le plateau).
  - Wiring complet (`ModifierId`, `ModifierCatalog`, `ModifierVisualDefaults`
    — abréviations `DI`/`NI`/`SO`/`IM`/`SL`/`RA`/`PF`/`FR`) + tests
    dédiés par modificateur dans `GridManagerModifierTests` (11 tests,
    y compris les cas négatifs pour Nid/Solitaire/Rafale).
- **11 modificateurs de plus, d'un brainstorm fourni cette fois par
  l'utilisateur (14 idées au départ)** — 3 écartées avant implémentation :
  - **Équilibriste** retirée sur demande explicite ("je ne le trouve pas
    bon finalement") après une question de clarification sur ce que
    "chaque côté de la pièce" voulait dire pour une forme non
    rectangulaire.
  - **Longue série** (+1 pt par pose consécutive sans line clear)
    retirée sur demande explicite — trop proche du trait de pièce
    "Spark Tile" déjà existant (même idée de streak sans clear), une
    fois la question posée sur la coexistence des deux.
  - **Solitaire** (+X pts si aucune case de la pièce ne touche une case
    de même couleur) retirée par Claude sans même demander : c'est
    exactement ce que fait déjà le modificateur `Solitaire` ajouté
    juste avant dans ce même lot (mêmes règles de fusion de groupe que
    `FindConnectedGroup`), jusqu'au nom identique.
  - Les 11 restantes, avec les décisions prises pour les points encore
    ambigus dans le texte original (jamais posées comme question,
    documentées ici à la place — même convention que Complémentaire/
    Maçon/Démolisseur en tout début de projet) :
  - **Bridge** (`Pont`, Connexions) : "+X pts pour chaque groupe que
    cette pièce relie à un autre groupe" — interprété comme :
    +15 pts par groupe préexistant fusionné AU-DELÀ du premier (relier
    2 groupes score une fois, 3 groupes deux fois). Nouveau
    `GridManager.CountDistinctPreExistingGroupsTouched` : flood-fill
    depuis chaque voisin de la pièce en excluant les propres cases de
    la pièce (`TryCountNeighborGroup`/`FloodVisitExcludingPiece`, même
    règle de compatibilité couleur/joker que `FindConnectedGroup`),
    pour compter combien de composantes DISTINCTES et déjà existantes
    touchent la pièce — chacune n'est comptée qu'une fois même si
    plusieurs cases de la pièce la touchent.
  - **Encirclement** (`Encerclement`, Voisinage) : +6 pts par case du
    groupe dont les 8 voisins sont tous remplis OU hors de la grille
    (contrairement à Forteresse, qui n'accorde jamais aucun crédit à
    une case de bord/coin — hors-grille échoue toujours son test).
    Choix (jamais posé en question, tranché directement) : 8 directions
    (Moore), pas 4 — "encerclé" au sens propre implique tous les côtés,
    cohérent avec la convention déjà établie par Forteresse.
  - **Sealer** (`Boucher`, Voisinage) : +10 pts par case préexistante
    que CETTE pose fait devenir "encerclée" (voir Encirclement).
    Optimisation clé : toute case déjà remplie voisine d'une case de
    cette pièce ne pouvait PAS être encerclée avant cette pose (ce
    voisin précis était encore vide) — donc si elle qualifie
    maintenant, cette pose vient forcément de la sceller ; pas besoin
    de comparer avant/après.
  - **Big Family** (`GrosseFamille`, Couleurs) : +15 pts quand la
    couleur de cette pose forme EXACTEMENT un seul groupe connecté sur
    tout le plateau — aucune autre case de cette couleur nulle part
    ailleurs.
  - **Repetition** (Roguelike) : +10 pts quand cette pièce a la même
    FORME que la pose immédiatement précédente cette manche. Nouveau
    `GridManager._lastPlacedShapeId`, même pattern que `_lastGroupSize`
    pour Dégradé (capturé avant d'être écrasé, remis à zéro par
    `ResetForNewRound`).
  - **Color Switch** (`AlternancePieces`, Couleurs) : "+X pts si la
    couleur de cette pièce est différente de celle de la pièce
    précédente" — renommé (le nom `Alternance` existe déjà pour le
    modificateur de PATTERN DE LIGNE : 2 couleurs qui alternent sur
    toute une ligne complétée). Même pattern que Repetition, nouveau
    `GridManager._lastPlacedColor`.
  - **Combo** (Destruction) : x2 sur le score TOTAL de cette pose si la
    pose immédiatement précédente cette manche a complété une ligne.
    Seul modificateur qui soit un vrai MULTIPLICATEUR plutôt qu'un
    bonus plat/par-case (sur demande explicite, après une question sur
    l'architecture) — nouveau `PlacementResult.ComboMultiplier`,
    appliqué en dernier dans `TotalScore` (après `GroupMultiplier` et
    `LineClearMultiplier`, qui ne portent chacun que sur une partie du
    score). Réutilise le même signal "la pose précédente a-t-elle
    cleared ?" que Rafale plutôt que de dupliquer le tracking. Stack
    en x4/x8/... si tenu plusieurs fois, même convention que
    `GroupMultiplier`. Côté présentation (`GameBootstrap`), un nouveau
    popup "COMBO x2" rattrape le score affiché après le rattrapage
    existant de `GroupMultiplier`/`LineClearMultiplier`, en
    multipliant tout ce qui a déjà été affiché pour cette pose.
  - **Precision** (Voisinage) : +5 pts par case posée quand CHAQUE
    case de la pièce touche au moins une case préexistante remplie
    (orthogonal seulement, comme le reste du projet).
  - **Overcrowding** (`Surpopulation`, Voisinage) : même chose que
    Precision mais avec un seuil de 2 voisins préexistants minimum par
    case — variante plus stricte, du coup mieux payée (+8/case).
  - **Minimalist** (`Minimaliste`, Voisinage) : +12 pts quand
    l'ENSEMBLE de l'empreinte de la pièce ne touche qu'UNE SEULE case
    préexistante distincte, au total (pas par case) — le juste milieu
    entre Îlot (zéro voisin, groupe isolé) et Precision (un ou plus,
    vérifié par case).
  - **Wildcard** (`Joker`, Roguelike) : "Les Jokers comptent comme la
    couleur qui maximise le bonus de cette pose." Portée décidée
    directement (jamais posée en question) : seulement Devotion (x4
    couleurs) et Éclat (x4 couleurs) — les deux familles où "la couleur
    de cette pose" détermine directement un bonus ; Prisme/Puriste/
    Monochrome/Cercle Chromatique etc., qui ont chacun leur propre
    logique Joker déjà intentionnelle (Puriste les ignore, Monochrome
    les interdit complètement), restent inchangés. N'altère jamais la
    vraie couleur stockée sur la case (`Cell.FilledColor` reste
    `PieceColor.Joker`, donc `FindConnectedGroup` continue à le traiter
    comme un joker pour les poses futures) : `ApplyColorDevotion`/
    `ApplyEclat` sont passés de méthodes lisant `FilledColor`
    directement à des méthodes statiques recevant une couleur déjà
    résolue (`ResolveJokerColorForModifiers`, calculée une fois en
    tête d'`ApplyPreClearModifiers`), qui ne change quoi que ce soit
    que si "Joker" est effectivement tenu.
  - Tests dédiés par modificateur (19 tests au total, y compris les cas
    négatifs) dans `GridManagerModifierTests`.
- **"Lueur" — monnaie façon Balatro, boutique entre les manches, refonte
  complète de la progression méta** (sur demande explicite — "j'aimerais
  qu'on ait un shot avec une currency comme Balatro. Mais il faut penser
  a une manière unique de le représenter et de l'implémenter"). L'ancien
  système (draft de 3 upgrades → pick 1 → draft de 3 modifiers → pick 1,
  gratuit, une seule fois par manche) est entièrement retiré — remplacé
  par une vraie boutique où le joueur achète ce qu'il veut avec une
  monnaie accumulée pendant la partie.
  - **Concept retenu pour la monnaie** (discuté et confirmé avec
    l'utilisateur avant l'implémentation) : contrairement au score, qui
    récompense surtout les gros groupes monochromes (Chaîne/Éclat/le
    bonus de groupe), la Lueur récompense la DIVERSITÉ de couleur d'une
    ligne/colonne complétée — +1 pt pour 1 couleur, +3 pour 2, +6 pour
    3, +10 pour 4 (toutes les couleurs de base à la fois), une
    progression disproportionnée pour que compléter une ligne
    arc-en-ciel se sente comme un jackpot plutôt qu'un simple bonus
    linéaire (`EconomyConstants.LueurByDistinctColors`). Crée une vraie
    tension stratégique avec le score (qui pousse plutôt vers le
    monochrome) sans dupliquer aucun modificateur existant. Calculée
    dans `GridManager.ComputeLueurEarned`, qui réutilise directement
    `ClearedLine.Colors` — la même donnée déjà exposée pour les 8
    modificateurs de pattern de ligne (Arc-en-ciel, Alternance, ...),
    donc aucun nouveau suivi d'état nécessaire côté grille. Exposée via
    `PlacementResult.LueurEarned`, accumulée dans `RunManager.Lueur`
    (persiste pour TOUTE la partie, comme `TotalScore` — jamais remise
    à zéro entre les manches, sur confirmation explicite). Le
    verrouillage du boss (`GridManager.LockFreeCellsAndCheckClears`) en
    rapporte aussi s'il complète une ligne par lui-même, pour rester
    cohérent avec le reste du système de clear.
  - **La boutique** (`RunState.AwaitingShop`, remplace `AwaitingDraft`/
    `AwaitingModifierPick`) : 5 emplacements simultanés — 3 modifiers
    (affichés précisément, "les modifiers sont précis, pas de type") et
    2 upgrades (mystère : seul le `UpgradePool` — Bank ou Grid — est
    visible avant achat, "tout ce que tu sais c'est l'upgrade se situe
    dans quel UpgradePool"). Le joueur achète autant d'emplacements
    qu'il peut se permettre, dans n'importe quel ordre — plus de choix
    forcé "1 parmi 3". Un bouton "Rafraîchir" (nom retenu après
    discussion — l'utilisateur cherchait mieux que "reset") re-tire
    tous les emplacements encore NON vendus contre de la Lueur (un
    emplacement déjà acheté ne change jamais), même prix croissant que
    les achats. Prix croissants à chaque achat de la visite (emplacement
    OU rafraîchissement, sur demande explicite — "prix qui montent à
    chaque achat"), `EconomyConstants.ShopPriceEscalationPerPurchase`
    (+50% par achat déjà fait cette visite), remis à zéro à chaque
    nouvelle ouverture de boutique.
    - Nouveau `Core/Economy/` : `EconomyConstants` (tous les prix/
      valeurs de Lueur, séparé de `ScoringConstants` qui reste focalisé
      sur le score d'une pose) et `ShopSlot` (un emplacement — modifier
      précis OU upgrade mystère avec son `UpgradeDefinition` caché
      jusqu'à l'achat).
    - `RunManager` : `Lueur`, `ShopModifierSlots`/`ShopUpgradeSlots`,
      `GetModifierSlotPrice`/`GetUpgradeSlotPrice`/`GetRerollPrice`,
      `BuyModifierSlot`/`BuyUpgradeSlot`/`RerollShop`/`LeaveShop`.
      `PendingUpgrade`/`PendingUpgradeTileCandidates` suivent un achat
      d'upgrade qui a encore besoin d'un choix de suivi (voir plus bas)
      — tant qu'un achat est en attente, rien d'autre n'est utilisable
      dans la boutique (pas de nouvel achat, pas de rafraîchissement,
      pas de sortie).
  - **Cap de modificateurs : 10** (`EconomyConstants.MaxActiveModifiers`,
    sur demande explicite). Le cap de 5 avait déjà été retiré plus tôt
    dans le projet (uncapped) quand un seul modificateur gratuit par
    manche rendait ça inoffensif ; maintenant que la Lueur permet d'en
    acheter plusieurs par visite sur toute une partie, un plafond
    redevient nécessaire. `BuyModifierSlot` refuse l'achat une fois le
    cap atteint (bouton grisé "Full (10)" côté boutique) plutôt que
    d'exiger un retrait.
  - **Upgrades mystère + choix de tuile** (sur demande explicite) :
    acheter un emplacement d'upgrade révèle immédiatement quel upgrade
    précis se cachait dedans (déjà tiré au sort — pondéré par rareté,
    `UpgradeSystem.RollFromPool` — au moment où l'emplacement a été
    généré, jamais au moment de l'achat) :
    - **Pool Bank** (Retirer/Dupliquer/Recolorer/Joker) : passe par le
      même flux de sous-choix qu'avant (type de pièce, puis couleur
      cible pour Recolorer) — `DraftView`, largement simplifiée (elle
      ne dessine plus les 3 cartes de l'ancien draft, seulement ce
      sous-choix, ouvert directement via `ShowForPendingUpgrade`).
      Joker (sans sous-choix) s'applique immédiatement à l'achat.
    - **Pool Grid** (upgrade de tuile) : au lieu de taguer 3 pièces du
      deck au hasard comme avant, le joueur voit maintenant 5 pièces
      candidates (`EconomyConstants.ShopTileCandidateCount`, nouveau
      `DeckManager.GetCandidateTokenIndices` — même règle de sélection
      que l'ancien tirage aléatoire : préfère les pièces pas encore
      enchantées) et en choisit 3
      (`EconomyConstants.ShopTileChoiceCount`, nouveau
      `DeckManager.TagSpecificTokens`) — nouvelle vue dédiée
      `TileChoiceView`. Le nombre choisi (3) reste identique à l'ancien
      tirage aléatoire pour ne pas changer l'équilibrage, seul le
      hasard devient un choix.
    - `UpgradeSystem` largement réduit : `Apply` ne gère plus que les 4
      upgrades Bank (les 15 upgrades Grid ne passent plus jamais par
      là) ; `RollDraft`/`PickDistinct`/`UpgradeDraft` (classe) et les 15
      constantes `XCount` individuelles supprimés entièrement (plus
      besoin, `ShopTileChoiceCount` unique suffit puisqu'elles valaient
      toutes 3). Nouveaux `RollFromPool`, `GetCandidateTilesFor`,
      `ApplyToChosenTiles`, `TraitKindFor` (table de correspondance
      UpgradeId → PieceTraitKind).
  - **Présentation** : nouvelles `ShopView` (les 5 emplacements + solde
    de Lueur + rafraîchir + bouton "Next round"), `TileChoiceView` (les
    5 candidats, sélection multiple avec confirmation à exactement 3) ;
    `DraftView` réduite au sous-choix seul ; `ModifierDraftView`
    supprimée entièrement (les modifiers ne se piochent plus, ils
    s'achètent). `HudView` affiche désormais la Lueur en permanence
    (coin haut-droit). `GameBootstrap` entièrement rebranché sur le
    nouveau flux (`OnModifierBuyRequested`/`OnUpgradeBuyRequested`/
    `OnRerollRequested`/`OnLeaveShopRequested`/`OnSubChoiceConfirmed`/
    `OnTileChoiceConfirmed`).
  - **Aides de test** : `RunManager.DebugGrantModifier`/
    `DebugGrantLueur` (jamais reliées à un raccourci en jeu, contrairement
    à `DebugForceRoundComplete` qui a F9 — elles n'existent que pour les
    tests EditMode, qui ont maintenant besoin de contourner le tirage
    aléatoire de la boutique et le coût en Lueur pour rester
    déterministes) documentées comme telles. Tests réécrits en
    conséquence dans `RunManagerTests`/`UpgradeSystemTests` (recherche
    de seed bornée, même technique que le test de plateau bloqué, pour
    les scénarios où un emplacement précis doit être Bank ou Grid) plus
    les nouveaux tests dédiés à la boutique (achat, prix croissants,
    rafraîchissement, cap de modificateurs, flux upgrade mystère
    complet) et à la Lueur (`GridManagerTests`).
- **Boutique Lueur — suite de retours de gameplay** (sur demandes
  explicites successives) :
  - Prix de base rééquilibrés (une manche moyenne rapportait ~15 Lueur,
    insuffisant pour acheter quoi que ce soit aux prix d'origine) :
    modifier 20→8, upgrade Bank/Grid 25/40→3 chacun, reroll 15→5
    (`EconomyConstants`).
  - Révélation d'un upgrade d'emplacement mystère : affiche désormais
    nom, rareté+pool et description (`UpgradeCardFactory`, partagée par
    les 3 points de révélation) au lieu d'un simple nom ou de rien du
    tout — sur demande explicite ("il faut pouvoir comprendre
    l'upgrade, on peut réutiliser le visuel qu'on avait avant").
    `DraftView` (sous-choix Bank) et `TileChoiceView` (choix de tuiles
    Grid) l'affichent en en-tête fixe ; nouvelle `UpgradeRevealView`
    pour Joker, le seul cas qui s'appliquait déjà sans jamais rien
    montrer au joueur. Le premier essai réutilisait littéralement la
    carte visuelle bordée de l'ancien draft (bannière de nom, fond
    illustré, hauteur fixe de 234px) mais elle débordait en haut de
    l'écran par-dessus le reste de la boutique — remplacée sur demande
    explicite ("c'est trop gros comme écran, au lieu d'une carte on va
    juste mettre la description en texte blanc") par du texte blanc
    simple sans fond ni bannière, dont la hauteur réelle est calculée
    via `Text.cachedTextGenerator` plutôt que fixée à l'avance.
  - Modificateur "Imminent" retiré entièrement (sur demande explicite) :
    `ModifierId`, `ModifierDefinition`, hook de scoring dans
    `GridManager` (plus les deux méthodes utilitaires de ligne/colonne
    qui n'étaient utilisées que par lui), abréviation d'icône et test
    dédié.
  - Le sélecteur de type de pièce du sous-choix Bank (Retirer/
    Dupliquer/Recolorer) listait tous les types distincts du deck à la
    fois, sans limite — sur demande explicite ("il faut seulement en
    afficher 5"), plafonné à `EconomyConstants.ShopTileCandidateCount`
    comme le choix de tuiles Grid l'était déjà. Nouveau
    `DeckManager.GetCandidateTypes` (même principe que
    `GetCandidateTokenIndices` mais par TYPE plutôt que par jeton
    individuel, puisque ces upgrades agissent sur un type entier) et
    `UpgradeSystem.GetCandidateTypesFor` (filtre en plus Retirer aux
    types que le deck peut encore réellement retirer, via
    `DeckManager.CanRemove`) ; nouveau
    `RunManager.PendingUpgradeTypeCandidates`, tiré une seule fois à
    l'achat et réutilisé tel quel pour toute la durée du sous-choix
    (y compris l'étape couleur de Recolorer, qui n'en a pas besoin
    elle-même). Tests dans `UpgradeSystemTests`/`RunManagerTests`.
  - Titre du nom d'upgrade flou dans la révélation : c'était
    `FontStyle.Bold` sur la police Digitalt (qui n'a pas de vraie
    graisse grasse, donc Unity la simule en redessinant une copie
    décalée — d'où le flou plutôt qu'un vrai gras) — retiré, la taille
    seule porte l'emphase. Les 3 lignes de la révélation (nom,
    rareté+pool, description) sont passées à 1.5x leur taille (sur
    demande explicite) ; la largeur reste fixe pour que la description
    passe sur plus de lignes plutôt que de s'élargir ("le texte de la
    description ne soit pas trop large"). `UpgradeCardFactory.Build`
    positionne désormais ses lignes à la main (plus de
    VerticalLayoutGroup/ContentSizeFitter, qui ne se résolvent qu'au
    prochain passage de layout) pour renvoyer la hauteur réelle du bloc
    de façon synchrone ; `DraftView`/`TileChoiceView` placent le
    titre/la liste en dessous à partir de cette hauteur mesurée plutôt
    qu'un offset fixe deviné.
  - Raccourci éditeur F10 (`UNITY_EDITOR`, même garde que F9) : accorde
    100 Lueur instantanément (sur demande explicite), pour tester la
    boutique sans passer par un vrai clear de ligne.
  - Choix de tuiles Grid — 3 retouches sur demandes explicites
    successives : (1) les descriptions des 15 upgrades Grid ne
    mentionnent plus "3 pieces" (le nombre est un détail de la
    boutique — `EconomyConstants.ShopTileChoiceCount` — pas une
    propriété de l'upgrade elle-même) ; (2) le titre "Choose 3 of 5
    pieces" devient "Select 3 pieces" ; (3) chaque candidat n'affiche
    plus qu'un preview de pièce agrandi (plus de nom en texte), les 5
    côte à côte horizontalement au lieu d'empilés verticalement — en
    plus de prendre beaucoup moins de place à l'écran. Sélectionner un
    candidat fait maintenant apparaître PROGRESSIVEMENT (fondu, ~0.35s)
    un aperçu du vrai badge de trait que l'upgrade donnerait sur ce
    preview, au lieu d'un simple surlignage générique, pour que le
    joueur voie concrètement ce que choisir cette pièce va faire (sur
    demande explicite : "animer le fait qu'on améliore une tuile").
    `ShapePreviewFactory.Build` renvoie maintenant le RectTransform du
    badge qu'il construit (pour permettre ce fondu) ;
    `UpgradeSystem.TraitKindFor` rendue publique pour que la
    Présentation puisse prévisualiser quel trait un upgrade Grid donne
    avant qu'il soit réellement appliqué.
  - Bug signalé : désélectionner une pièce dans `TileChoiceView`
    pendant qu'on survole son badge de trait laissait le tooltip
    affiché — `RebuildPreview` détruit le badge au clic sans jamais
    déclencher `OnPointerExit`. Corrigé à la source dans
    `TraitBadgeView.OnDestroy` (même `Hide()` inconditionnel que
    `OnPointerExit`), donc valable pour n'importe quel badge détruit
    pendant qu'il est survolé, pas seulement ce cas précis.
  - Bug signalé : la popup "You got:" (Joker) se retrouvait mal
    positionnée depuis les changements de hauteur du texte de
    révélation, cachant les emplacements de la boutique derrière elle.
    Cause : `UpgradeCardFactory.Build` ancre son conteneur renvoyé en
    (0.5, 1) (haut-centre) de son parent — ça ne marche que si le
    pivot du parent est LUI AUSSI (0.5, 1) ; celui d'`UpgradeRevealView`
    était resté à (0.5, 0.5), donc avec sa taille par défaut arbitraire
    (100x100, jamais fixée) la carte se retrouvait décalée de 50
    unités sans rapport avec le contenu réel. `DraftView`/
    `TileChoiceView` avaient déjà le bon pivot, d'où le bug limité à
    cette seule vue. Corrigé, et `UpgradeRevealView` a reçu au passage
    le même layout mesuré/centré que `TileChoiceView.LayoutBlock`.
  - **Reroll** (sur demande explicite) : ne touchait auparavant que
    les emplacements encore invendus ("on retire les modifiers et
    upgrades restantes dans la lueur") — un emplacement déjà acheté
    restait marqué "SOLD" pour le reste de la visite. Changé sur
    retour explicite ("mes upgrades et modifiers que j'ai acheté sont
    encore marqué sold, il faut que j'aie tout de disponible") :
    `RerollShop` retire maintenant la garde `!Purchased` et retire les
    5 emplacements systématiquement. Ça ne reprend rien de déjà
    accordé — acheter un emplacement applique déjà le modifier/upgrade
    de façon permanente ; le reroll ne remplace que l'OFFRE affichée
    dans cet emplacement. Test `RerollShop_OnlyReplacesStillUnsoldSlots`
    renommé/réécrit en `RerollShop_ReplacesEverySlot_IncludingAlreadyPurchasedOnes`.
  - **Sous-choix Bank (Retirer/Dupliquer/Recolorer/Joker) — refonte
    complète sur demandes explicites groupées** :
    - Le sélecteur de type (`DraftView.ShowTypeChoice`) n'affiche plus
      que le preview de la pièce (plus de nom/compteur), les
      candidats côte à côte horizontalement — même traitement que
      `TileChoiceView`. Sélection exclusive (un seul type nécessaire,
      style bouton radio) suivie d'un bouton Confirm plutôt qu'un
      effet immédiat au clic ("il faut un confirm au lieu d'un
      immediate effect").
    - **Retirer** : la mention "(floor of 10)" retirée de la
      description ; Confirm déclenche un fondu de sortie (~0.4s) sur
      le preview de la pièce choisie avant de résoudre l'upgrade, pour
      montrer qu'elle quitte le deck.
    - **Dupliquer** : Confirm fait apparaître en fondu (~0.4s) une
      copie de la pièce choisie juste à côté, pour montrer l'ajout,
      avant de résoudre l'upgrade — purement visuel, c'est toujours
      `DeckManager.DuplicateOfType` (déclenché par `ResolveUpgradeSubChoice`
      une fois le fondu terminé) qui ajoute la vraie copie.
    - **Recolorer** : Confirm au premier écran avance simplement vers
      le choix de couleur (pas encore un effet, il manque toujours la
      couleur cible) ; le second écran (choix de couleur) reste
      inchangé.
    - **Joker** : `UpgradeRevealView` affiche maintenant un preview de
      la pièce réellement ajoutée (forme + couleur Joker) sous la
      carte de révélation, plutôt que la description seule. Nouveau
      `DeckManager.AddJoker` renvoie la forme tirée ;
      `UpgradeSystem.ApplyJoker` (remplace le cas Joker dans `Apply`,
      qui ne le gère plus) et `RunManager.LastJokerShapeAdded`
      exposent cette forme jusqu'à la Présentation.
    - Tests : `UpgradeSystemTests` (`ApplyJoker_...`,
      `Apply_JokerPiece_ReturnsFalse_...`),
      `RunManagerTests.BuyUpgradeSlot_Joker_AppliesImmediately_AndSurfacesTheShapeAdded`.
- **Refonte du calcul de la Lueur + animation dédiée** (sur demande
  explicite) :
  - Nouvelle formule : "chaque groupe d'une couleur sur la ligne = 2
    points" (`EconomyConstants.LueurPerColorGroup`), remplace l'ancien
    barème indexé sur le nombre de couleurs DISTINCTES
    (`LueurByDistinctColors`, supprimé). Un "groupe" est une suite
    contiguë de cellules de même couleur au sein d'une ligne clearée —
    même notion que `GridManager.IsAllBlocksOfAtLeastTwo` (le
    modificateur Bloc), pas juste "cette couleur est présente" :
    une ligne monochrome de 8 cases = 1 groupe (2 Lueur) ; une ligne où
    chaque case diffère de sa voisine = 8 groupes (16 Lueur, le
    maximum) ; 3 couleurs mais 4 séquences (ex.
    Coral,Coral,Teal,Teal,Teal,Lime,Lime,Coral) = 4 groupes (8 Lueur),
    pas 3. Les Joker n'ont jamais gagné de Lueur (inchangé), mais une
    suite de Joker coupe quand même la contiguïté entre les groupes de
    part et d'autre au lieu de les fusionner.
  - Nouveau `GridManager.ComputeLueurGroups` (remplace
    `ComputeLueurEarned`) renvoie la liste détaillée des groupes
    (`LueurGroup` : cellules + montant), pas juste le total — nécessaire
    pour l'animation ci-dessous. `PlacementResult.LueurGroups` expose
    cette liste ; `LueurEarned` reste la somme, inchangé pour
    `RunManager.Lueur`.
  - **Animation** (sur demande explicite : "je veux que les points se
    comptent au début du décompte du score", "chaque groupe pulse un a
    la fois", "les points lueur soient progressif et non d'un coup",
    "les points lueur partent du milieu du groupe... et aillent vers
    le texte du score de lueur") : dans
    `GameBootstrap.PlayPlacementSequence`, une nouvelle boucle sur
    `placement.LueurGroups` joue EN PREMIER, avant la cascade de score
    existante. Pour chaque groupe : pulse toutes ses cellules
    d'un coup, calcule le centre du groupe (moyenne des positions
    monde des cellules), fait voler un popup "+N" de ce centre vers le
    label Lueur du HUD (nouveau
    `FeedbackLayer.SpawnFlyingPopup` — accélération plutôt que le
    flottement linéaire de `SpawnPopup`, fondu seulement dans les 30%
    finaux du trajet), puis avance l'affichage du Lueur du HUD
    (nouveau `HudView.SetLueur`, même principe que `SetScores` pour le
    score) — un groupe à la fois, avec une pause entre chaque. Le HUD
    est ramené à sa valeur AVANT la pose juste après `Refresh` (comme
    `SetScores(roundScoreBefore, ...)` le fait déjà pour le score) pour
    que la boucle ait vraiment quelque chose à animer.
  - Tests réécrits dans `GridManagerTests` : ligne monochrome (1
    groupe), ligne alternée (8 groupes), plusieurs séquences de la
    même couleur (compte les séquences, pas les couleurs distinctes),
    séquence de Joker (aucun gain mais coupe la contiguïté).
- **Badges des 4 modificateurs "Glow" (Coral/Teal/Violet/Lime Glow)** :
  montrent maintenant une tuile de leur propre couleur au lieu de leur
  code à 2 lettres opaque (EC/ET/EV/EL) — sur demande explicite
  ("on peut mettre l'icon d'une simple tuile comme icon de modifier,
  ce sera rapidement clair"). Même mécanisme que les badges Forme*
  (`ModifierVisualDefaults.GetSpecialistShape`) : nouveau
  `GetGlowColor` dans `ModifierBadgeFactory.Create`, une tuile Single
  de la bonne couleur via `ShapePreviewFactory.Build` au lieu du label
  texte. Partagé par `ShopView` et `ModifierPanelView` (les deux
  passent par `ModifierBadgeFactory`), donc aucun câblage
  supplémentaire nécessaire. Les 4 modificateurs "Devotion"
  (Coral/Teal/Violet/Lime Devotion) sont une famille différente, non
  concernée — gardent leur code à 2 lettres (OC/OT/OV/OL).
- **Lueur : "par groupe" → "par couleur"** (sur demande explicite,
  revient sur le tout dernier changement) : `GridManager.ComputeLueurGroups`
  groupe maintenant les cellules d'une ligne clearée par COULEUR
  DISTINCTE (toutes les cellules de cette couleur dans la ligne,
  adjacentes ou non), plutôt que par suite contiguë. Une couleur
  éclatée en plusieurs segments non-adjacents ne paie donc plus qu'une
  fois — ex. Coral,Coral,Teal,Teal,Teal,Lime,Lime,Coral (Coral en 2
  segments) : 3 groupes/6 Lueur maintenant, contre 4 groupes/8 Lueur
  avec la formule "par groupe" juste précédente. Une ligne monochrome
  reste 1 groupe (2 Lueur) ; une ligne touchant les 4 couleurs de base
  reste 4 groupes (8 Lueur), que ce soit en segments contigus ou
  éparpillés. `EconomyConstants.LueurPerColorGroup` (toujours 2) et la
  structure `LueurGroup` (toujours utilisée par l'animation —
  `GameBootstrap.PlayPlacementSequence` n'a pas eu besoin de changer,
  la logique de pulse/vol de popup par groupe ne suppose pas la
  contiguïté) sont inchangés dans leur rôle, seul le découpage change.
  Tests réécrits dans `GridManagerTests`.
- **Score de clear de ligne : 12 → 6 points par tuile**
  (`ScoringConstants.LineClearBonusPerCell`, sur demande explicite).
- **Fix : le badge d'upgrade de tuile n'apparaissait jamais sur la
  grille** (sur demande explicite — "j'aimerais qu'on affiche les
  upgrades des tuiles lorsque celles-ci sont sur la grille et que
  lorsque ces tuiles sont cleared, on clear aussi les upgrades
  nécessaire"). La fonctionnalité elle-même existait déjà entièrement
  côté Core (`Cell.OriginTrait`, effacé par `ClearFill`) et Presentation
  (badge en coin de `GridCellView`) — clarifié avec le joueur via
  question directe ("le badge n'apparaît pas du tout en jeu") avant de
  chercher plus loin, ce qui a permis de trouver le vrai bug plutôt que
  de re-livrer une fonctionnalité déjà présente. Cause réelle : les
  upgrades de boutique qui taguent des tuiles existantes
  (`DeckManager.TagSpecificTokens`/`TagRandomTokens`, utilisés par les
  upgrades Bastion/Kamikaze/Golden/Tinted/etc.) ne modifiaient que
  `_deck`, la liste persistante — or `PieceToken` est un `struct`
  immuable, donc taguer l'entrée dans `_deck` ne se répercutait jamais
  sur la copie de ce même jeton déjà présente dans `_drawPile` ou en
  main (`_hand`), contrairement au pattern déjà établi par
  `RemoveOneOfType`/`RecolorOneOfType` qui synchronisent toujours les
  deux. Comme `_drawPile` n'est re-tiré de `_deck` qu'en cas de
  réapprovisionnement (pas à chaque manche) et que la boutique peut
  s'ouvrir alors qu'il reste encore des pièces en main
  (`RunState.AwaitingShop` se déclenche dès que le quota est atteint,
  sans attendre que la main soit vide), une tuile taguée en boutique
  pouvait rester invisible pendant plusieurs manches. Fix : nouvelle
  méthode privée `DeckManager.SyncTagIntoLiveCopy` qui recherche la
  copie vivante correspondante (par forme+couleur+trait d'origine)
  d'abord dans `_drawPile` puis dans `_hand` et la remplace par la
  version taguée ; appelée depuis `TagRandomTokens` et
  `TagSpecificTokens`. Nouveaux tests dans `DeckManagerTests` :
  `TagSpecificTokens_SyncsTheTagIntoLiveHandAndDrawPileCopies_NotJustDeck`
  et `TagRandomTokens_AlsoSyncsTheTagIntoTheHand_NotJustDeck`.
- **Fix : le badge d'upgrade de tuile n'apparaissait TOUJOURS pas** après
  le fix ci-dessus (retour explicite : "Les badges ne s'affichent
  toujours pas"). Cause réelle, cette fois côté rendu pur : dans
  `GridView.CreateCell`, le badge colorblind `BadgeColorIcon` (icône de
  54x54 sans aucun pixel transparent, affiché à 48x48 centré sur la
  cellule) était construit APRÈS les 3 badges de coin
  (`BadgeGolden`/`BadgeTraitOrigin`/`BadgeSpecial`, 16x16 chacun) — en
  UI Unity, un enfant construit plus tard s'affiche PAR-DESSUS les
  précédents, donc ce badge plein et opaque recouvrait entièrement les
  trois autres dès qu'une cellule était remplie d'une couleur ayant une
  icône (les 5 couleurs en ont une). Ce bug préexistait déjà pour
  Golden/Special avant même l'ajout du badge d'origine de trait, mais
  passait inaperçu car ces deux-là ont un texte de secours redondant
  (`EffectLabel`, "+18"/"x2"/"x4", construit en tout dernier donc
  toujours visible) — le badge d'origine de trait, lui, n'a aucun texte
  de secours, ce qui en a fait le premier cas où la perte est
  réellement remarquée par le joueur. Fix : `BadgeColorIcon` est
  maintenant construit en premier (juste après `FillTile`), avant les 3
  badges de coin, qui s'affichent donc désormais correctement par-dessus
  lui. Purement un changement d'ordre de construction dans `GridView.cs`
  (aucun test EditMode possible pour de l'ordre de rendu uGUI — à
  vérifier visuellement en jeu).
- **Badge d'upgrade de tuile : position incohérente + destruction trop
  tôt au clear de ligne** (retour explicite : "dans la slot le badge
  est en haut a gauche, dans le preview de position valide sur la
  grille il est en bas a droite et lorsqu'il est déposé il devient en
  haut a droite. Il faut que ce soit uniform" + "lorsqu'on clear une
  ligne, le badge doit se détruire en même temps que sa tuile, pas au
  début du décomptage de point").
  - Position : les 3 endroits où ce badge apparaît utilisaient chacun un
    coin différent — la pièce en main (`ShapePreviewFactory.BuildTraitBadge`,
    codé en dur en haut-à-gauche), le preview de survol sur la grille
    (`GridCellView.SetHoverTint`, qui réutilisait `_badgeGolden`
    haut-gauche ou `_badgeSpecial` bas-droite selon le type de trait) et
    la tuile réellement posée (`_badgeTraitOrigin`, haut-droite —
    voir GridCellView.ApplyState). Uniformisé sur haut-droite partout :
    `BuildTraitBadge` ancré en `(1,1)`/pivot `(1,1)` comme
    `_badgeTraitOrigin`, et `SetHoverTint` affiche désormais lui aussi
    `_badgeTraitOrigin` (avec sa couleur de rareté) au lieu de
    golden/special — ce qui simplifie au passage la logique de preview
    (plus besoin de distinguer les traits "golden sprite" des autres) ;
    `PieceTraitVisualDefaults.UsesGoldenSprite`, devenu inutilisé,
    supprimé.
  - Timing au clear : `GridCellView.ApplyState` lisait `cell.OriginTrait`
    directement, qui est déjà remis à `null` par `Cell.ClearFill()` dans
    `GridManager.CheckAndClearLines` — AVANT même que la présentation ne
    commence à jouer l'animation de score (`GridView.RefreshHoldingClearedCells`
    tient la ligne visuellement remplie avec `fillColorOverride`
    pendant que le score s'anime, mais ne recevait aucun équivalent
    pour le trait, donc le badge disparaissait au tout début du
    décompte plutôt qu'au moment où `ClearCellVisual` vide vraiment
    cette cellule). Même principe que `ClearedCellColors` : nouveau
    `PlacementResult.ClearedCellTraits` (parallèle à `ClearedCells`,
    capturé dans `GridManager.CheckAndClearLines` juste avant
    `cell.ClearFill()`), propagé par `GridView.RefreshHoldingClearedCells`
    (nouveau paramètre) jusqu'à `GridCellView.ApplyState` (nouveau
    paramètre `originTraitOverride`, suivant la même convention que
    `fillColorOverride` : actif seulement pendant le "hold"). Nouveau
    test `GridManagerTests.PlacePiece_ClearedCellTraits_CapturesEachClearedCellsOriginTraitBeforeWipingIt`.
- **Score de clear de ligne : retour de 6 à 12 points par tuile**
  (`ScoringConstants.LineClearBonusPerCell`, sur demande explicite —
  revient sur le changement précédent "passons de 12 à 6 points par
  tuile").
- **Fix : NullReferenceException dans `TraitBadgeView.OnPointerEnter`**
  (crash report avec stack trace). Cause : en unifiant la position du
  badge de trait sur le coin haut-droite (voir point précédent),
  `GridCellView.SetHoverTint` a été changé pour activer
  `_badgeTraitOrigin` (qui porte le composant `TraitBadgeView`) pendant
  le preview de survol, mais sans jamais appeler `Init()` dessus — seul
  `ApplyState` le fait, une fois le trait réellement posé. Si le
  curseur reste sur ce coin pendant le survol d'un preview, Unity
  déclenche `OnPointerEnter` sur un `TraitBadgeView` dont `_tooltip` est
  encore `null`. Sur demande explicite ("il ne faut pas changer le
  design, probablement juste rajouter une validation") : simple garde
  `if (_tooltip == null) return;` ajoutée en tête de `OnPointerEnter`
  et `OnPointerExit`, sans toucher au comportement du preview lui-même
  (le survol ne montre toujours pas de tooltip, exactement comme avant
  ce point précédent).
- **Joker et Chameleon Tile rejoignent le groupe qui rapporte le plus de
  points** (sur demande explicite : "lorsqu'un joker est posé, il
  devrait être jumelé avec le groupe faisant le plus de points, idem
  pour une tuile caméléon"). Avant, les deux se contentaient du premier
  voisin réel trouvé selon un ordre de balayage fixe (gauche, droite,
  bas, haut) :
  - **Joker** : `GridManager.FindConnectedGroup`/`PreviewGroup` ne
    verrouillaient plus dynamiquement leur couleur d'ancrage sur la
    première couleur réelle rencontrée pendant le flood-fill (ordre
    arbitraire dépendant du DFS) — désormais, quand la cellule de
    départ est Joker, `FindCandidateAnchorColors` explore d'abord tout
    l'amas de cellules Joker transitivement connectées et recense
    CHAQUE couleur réelle distincte à sa frontière, puis
    `ResolveBestJokerGroup` fait un flood-fill séparé pour chaque
    candidate (ancrage fixé dès le départ, plus de verrouillage
    dynamique) et garde celui dont le score estimé
    (`EstimateGroupScore` : bonus de groupe + bonus doré, multiplié
    comme `PlacePiece` le ferait réellement) est le plus élevé. Sans
    aucune couleur réelle atteignable, comportement inchangé (l'amas de
    Joker forme son propre groupe). `FindConnectedGroup` (placement
    réel) et `PreviewGroup` (aperçu au survol, utilisé par `GridView`)
    partagent maintenant la même logique via un nouveau
    `FloodFillGroup` commun, donc l'aperçu au survol montre déjà le
    groupe qui sera réellement choisi.
  - **Chameleon Tile** : `RunManager.ResolveChameleonColor` recense
    maintenant les couleurs réelles distinctes parmi les 4 voisins
    orthogonaux de la cellule enchantée (au lieu de s'arrêter à la
    première), puis compare leur score via le nouveau
    `GridManager.PreviewGroupScore(shape, couleur, x, y)` (wrapper
    public autour de `PreviewGroup` + `EstimateGroupScore`, pour ne pas
    exposer directement le helper de score privé de GridManager) et
    choisit la couleur qui rapporterait le plus. Comportement de repli
    inchangé si aucun voisin n'est encore rempli (garde sa propre
    couleur).
  - Nouveaux tests :
    `GridManagerTests.PlacePiece_JokerJoinsWhicheverAdjacentGroupScoresTheMost`
    et
    `RunManagerTests.PlacePiece_ChameleonTrait_PicksTheNeighborColorThatScoresTheMost`
    (voisin de gauche = petit groupe isolé, premier dans l'ancien ordre
    de balayage ; voisin de droite = groupe de 3 cellules déjà
    connectées — les deux vérifient que le résultat rejoint bien le
    plus gros groupe, pas le premier trouvé).
- **24 modifiers convertis de bonus fixe (+X pts) vers multiplicateur
  (xN)** (sur demande explicite : "j'aimerais qu'on utilise plus de
  multiplicateur dans les modifiers, peut-être en changer pour changer
  de point vers multiplicateur" — question de suivi sur l'ampleur
  répondue "une bonne partie" avec "remplace entièrement" plutôt que
  cumuler bonus+multiplicateur). Choix des 24 (sur ~45 additifs) :
  uniquement les bonus CONDITIONNELS ONE-SHOT (au plus une fois par
  pose, ou une fois par LIGNE cleared) — Prisme, Architecte, Puriste,
  Tricolore, Complémentaire, Îlot, Maçon, Démolisseur, Dégradé,
  Solitaire, Espace Libre, Rafale, Pont, Grosse Famille, Repetition,
  Alternance des pièces, Minimaliste, et les 6 modifiers "par ligne"
  (Arc-en-ciel, Alternance, Palindrome, Gradient, Bloc, Monochrome
  Ligne). Gardés en +X pts : tout ce qui scale déjà avec la taille du
  groupe/de la pièce (Forteresse, Prisonnier, Couronne, Carrefour,
  Contraste, Emmitouflée, Jardinier, Cercle Chromatique, Monochrome,
  Collectionneur, Diagonale, Nid, Encerclement, Boucher, Éclat x4,
  Grand/Petit/Hors-Norme Format, Precision, Surpopulation,
  Chaîne/Méga-chaîne) — un multiplicateur qui grossirait avec le
  nombre de cellules aurait un plafond totalement imprévisible.
  Facteurs : xN mostly = x2 (même convention que Devotion/Forme/Slot
  qui doublent déjà), x3 pour les plus rares/puissants (Prisme, Rafale,
  Puriste — qui était "+50% des points du groupe", devient un x3 propre
  plutôt qu'un ×1.5 cousu à la main).
  - Nouveau `PlacementResult.ModifierMultiplier` (parallèle à
    `GroupMultiplier`/`LineClearMultiplier`/`ComboMultiplier`, stacke
    multiplicativement comme eux) ; `TotalScore` refactorisé en
    `Chips * Mult` (nouvelles propriétés `Chips`/`Mult`, exactement le
    split Balatro "score de base" / "multiplicateur final" —
    prépare le prochain point sur l'affichage façon Balatro).
  - `GridManager.ApplyPreClearModifiers`/`ApplyPostClearModifiers`
    renvoient maintenant aussi un `out int modifierMultiplier` (stack
    multiplicatif de chaque modifier converti qui a fait mouche cette
    pose), en plus du bonus additif existant (`total`) pour les
    modifiers non-convertis. Les 24 méthodes `ApplyXxx` correspondantes
    renvoient désormais un FACTEUR (1 = no-op, N = déclenché) au lieu
    d'un bonus (0 = no-op, N = déclenché) ; `ApplyPerLineBonus` (les 6
    modifiers de ligne) renommée `ApplyPerLineMultiplier` avec la même
    logique.
  - Nouveau `ScoreEventType.ModifierMultiplier` (Amount = le facteur,
    pas des points) pour que la présentation distingue un événement
    "+X points" d'un événement "×N".
  - `GameBootstrap.PlayPlacementSequence` : chaque événement
    `ModifierMultiplier` pulse le badge du modifier concerné avec un
    popup "xN" immédiat (feedback par-modifier, comme avant pour les
    bonus fixes), mais son montant n'est PAS ajouté directement au
    score affiché (ce serait faux : c'est un facteur, pas des points) —
    un unique rattrapage combiné après la boucle (même mécanique que
    les rattrapages `GroupMultiplier`/`ComboMultiplier` déjà en place)
    applique `placement.ModifierMultiplier` sur tout le sous-total
    affiché jusque-là.
  - Fix collatéral découvert en cours de route :
    `RunManager.CountModifierUsage` (stat "utilisé N fois" du tooltip)
    ne comptait que les événements `ScoreEventType.Modifier` — les 24
    modifiers convertis auraient donc arrêté d'incrémenter ce compteur
    silencieusement. Corrigé pour compter aussi
    `ScoreEventType.ModifierMultiplier`. Nouveau test
    `RunManagerTests.GetModifierUsageCount_AlsoIncrements_ForAModifierMultiplierEvent`.
  - Descriptions des 24 modifiers dans `ModifierCatalog` réécrites de
    "+X pts" vers "xN multiplier".
  - Tests : les ~45 assertions de `GridManagerModifierTests` touchant
    ces 24 modifiers réécrites (`ModifierBonus`→`ModifierMultiplier`,
    valeurs attendues recalculées), y compris les tests "ne se
    déclenche pas" qui vérifiaient auparavant `ModifierBonus == 0` —
    une assertion devenue vide de sens pour un modifier qui n'écrit
    plus jamais dans `ModifierBonus`, corrigée en
    `ModifierMultiplier == 1`.
- **Objectifs de score (`RunConfig.Quotas`) : progression exponentielle**
  (sur demande explicite, en accompagnement direct du point précédent —
  "je te laisse faire monter les objectifs de points en exponentiels").
  L'ancienne progression (300, 450, 650, 900, 1200, 1550, 1950, 2500)
  était grosso modo quadratique (écarts croissant arithmétiquement :
  +150, +200, +250...) — remplacée par une vraie progression
  géométrique (~x1,7 par manche) : 300, 500, 850, 1450, 2450, 4150,
  7050, 12000. Nécessaire maintenant que plusieurs des 24 modifiers
  convertis en multiplicateur peuvent s'empiler sur une même pose
  (multiplicativement avec `GroupMultiplier`/`ComboMultiplier` en plus)
  et faire largement exploser les anciens objectifs de fin de run.
- **Décompte du score façon Balatro (chips bleus x multiplicateur
  rouge)** (sur demande explicite, avec capture d'écran de Balatro à
  l'appui — "le bleu est le score et le rouge le multiplicateur").
  - Nouvelles propriétés `PlacementResult.Chips`/`.Mult`, qui
    reprennent exactement le split Balatro "score de base" /
    "multiplicateur" : `Chips` = tout ce qui est additif (groupe, doré,
    ligne clearée, bonus des modifiers non-convertis, trait), avec les
    facteurs PAR-CELLULE (`GroupMultiplier`/`LineClearMultiplier`,
    Tinted/Multiplier Zone) déjà appliqués dedans ; `Mult` =
    `ModifierMultiplier * ComboMultiplier`, les deux seuls facteurs qui
    s'appliquent à TOUTE la pose. `TotalScore` devient simplement
    `Chips * Mult`.
  - `ComboView` (l'ancien simple texte "Combo: +N" entre la grille et
    la main) refondu en deux pastilles arrondies côte à côte — bleue
    pour les chips, rouge pour le multiplicateur — en réutilisant les
    sprites de bouton déjà présents dans le pack "Colorful UI"
    (`blueButton`/`red_btn`, via `UISprites.ChooseButtonBackground`/
    `CancelButtonBackground`) plutôt que de dessiner un nouvel élément
    d'art. `Show(int chips, int mult)` remplace l'ancien `Show(int
    amount)` ; nouveau `PulseMult()` qui ne fait rebondir QUE la
    pastille rouge (distinct de `Pulse()` sur tout le bloc), pour que
    le moment où le multiplicateur augmente se voie clairement,
    séparément d'un simple gain de chips.
  - `GameBootstrap.PlayPlacementSequence` reconstruit `chipsTotal`/
    `multTotal` progressivement pendant toute la séquence (au lieu
    d'un seul total agrégé "Combo" comme avant) : chaque `ScoreEvent`
    (hors `LineClear`/`ModifierMultiplier`, déjà traités à part) et
    chaque cellule de ligne clearée alimentent `chipsTotal` ; le
    rattrapage `GroupMultiplier`/`LineClearMultiplier` alimente aussi
    `chipsTotal` (ces facteurs vivent côté Chips dans le split Core,
    pas côté Mult) ; les rattrapages `ModifierMultiplier` et Combo
    alimentent `multTotal` et déclenchent `PulseMult()`. Invariant
    vérifié à la main : `chipsTotal * multTotal` égale toujours le
    sous-total déjà affiché à chaque étape, exactement comme `Chips *
    Mult == TotalScore` côté Core.
- **Coloration des mots "points"/"multiplicateur" dans les descriptions**
  (sur demande explicite : "à chaque fois que le mot point apparait
  dans les description, que le mot soit bleu et idem pour le rouge et
  le multiplicateur"). Nouveau `DescriptionTextFormatter.Colorize`
  (Presentation) : découpe la description mot par mot (pas de regex,
  cohérent avec le reste du projet) et entoure chaque occurrence de
  "pts"/"pt"/"point"/"points" d'un tag `<color=#65AED6>` (bleu,
  `UITheme.ButtonSelected`) et chaque occurrence de
  "multiplier"/"multipliers" ou du facteur littéral lui-même
  ("x2", "x3"...) d'un `<color=#B56D7F>` (rouge, `UITheme.Danger`) —
  mêmes couleurs que les nouvelles pastilles chips/mult de `ComboView`
  ci-dessus, pour une convention bleu=score/rouge=multiplicateur
  cohérente dans tout le jeu. Repose sur le support rich-text natif du
  composant `Text` d'Unity (`<color>`, actif par défaut, jamais
  désactivé dans `UIFactory`), donc aucun changement de rendu requis.
  Reconnaît uniquement les mots littéraux, pas tous les synonymes
  ("doubles", "+18 flat" restent non colorés) — une interprétation
  volontairement littérale de la demande.
  - Branché aux 3 seuls endroits de tout le projet qui affichent une
    description telle quelle : `ModifierBadgeView` (tooltip de
    modifier), `TraitBadgeView` (tooltip de trait de pièce) et
    `UpgradeCardFactory` (carte d'upgrade, partagée par la boutique, le
    choix de tuiles et la révélation Joker).
- **`ComboView` (suite) : pulse séparé sur chips/mult + total du
  placement affiché au-dessus** (sur demande explicite : "faisons
  pulse le texte pour point et mult lorsque ceux-ci sont augmenté" +
  "on peut rajouter en dessous ou en haut de ces deux chiffres le
  score total du placement").
  - `ComboView.Pulse()` (rebond sur tout le bloc) supprimée —
    remplacée entièrement par `PulseChips()`/`PulseMult()`, chacune ne
    faisant rebondir QUE sa propre pastille. `PulseChips()` est
    maintenant appelée à chaque fois que `chipsTotal` augmente
    réellement dans `GameBootstrap.PlayPlacementSequence` (boucle des
    `ScoreEvent`, boucle des cellules de ligne clearée, et le
    rattrapage `GroupMultiplier`/`LineClearMultiplier`, qui vit côté
    chips — voir le point précédent), au même titre que `PulseMult()`
    était déjà appelée aux rattrapages `ModifierMultiplier`/Combo.
  - Nouveau texte `TotalText` au-dessus de la rangée chips/mult,
    affichant `chips * mult` (le score total de la pose en cours,
    identique à ce que `HudView` finira par refléter dans le score de
    manche cumulé une fois la séquence terminée) — mis à jour à chaque
    appel de `Show(chips, mult)`, donc suit exactement le même rythme
    progressif que les deux pastilles. `ComboView.Build` réorganisé en
    `VerticalLayoutGroup` (total en haut, rangée chips×mult en bas) au
    lieu du simple `HorizontalLayoutGroup` d'avant.
- **Chameleon Tile recolore aussi son entrée dans le deck** (idée du
  joueur : "si une pièce est recolorée, elle est recolorée dans le deck
  aussi (on garde l'upgrade sur la pièce recolorée)"). Jusqu'ici, la
  couleur dynamiquement résolue par Chameleon (voir le point plus haut
  sur le choix du groupe le plus payant) ne s'appliquait qu'à LA POSE —
  le jeton d'origine dans `_deck` gardait sa couleur de départ pour
  toujours, donc à chaque nouveau tirage de ce même jeton, Chameleon
  repartait de zéro sans "mémoire" de la dernière couleur adoptée.
  - Nouveau `DeckManager.RecolorHandToken(int handIndex, PieceColor
    newColor)` : recolore le jeton de CET emplacement de main précis
    (pas de recherche par shape/couleur ambiguë comme
    `RecolorOneOfType`, qui en plus perd le trait) et propage le même
    changement vers l'entrée correspondante dans `_deck` — trait
    conservé intact. `RunManager.PlacePiece` l'appelle juste après
    `ResolveChameleonColor`, uniquement quand la couleur résolue
    diffère réellement de la couleur d'origine du jeton (aucun-op si
    Chameleon garde sa propre couleur faute de voisin).
  - Résultat : la prochaine fois que ce même jeton est retiré du deck
    et posé sans voisin rempli à côté, il prend par défaut la DERNIÈRE
    couleur qu'il a effectivement adoptée plutôt que sa couleur de
    départ — Chameleon continue bien sûr de préférer un voisin rempli
    quand il y en a un.
  - Nouveaux tests : `DeckManagerTests.RecolorHandToken_UpdatesTheHandSlotAndItsOwnDeckEntry_KeepingTrait`,
    `DeckManagerTests.RecolorHandToken_NoOp_WhenSlotIsEmpty`, et
    `RunManagerTests.PlacePiece_ChameleonTrait_AlsoRecolorsItsOwnDeckEntry_KeepingItsTrait`.
- **Badges des 4 modificateurs "Devotion" (Coral/Teal/Violet/Lime
  Devotion)** : montrent maintenant eux aussi une tuile de leur propre
  couleur, au lieu de leur code à 2 lettres opaque (OC/OT/OV/OL) — sur
  demande explicite ("Violet devotion manque le preview single piece comme
  icon de modifier"). Une entrée précédente de ce journal disait
  Devotion "non concerné" par ce traitement — corrigé ici : Devotion et
  Glow/Éclat sont en fait la même sorte de modificateur "par couleur" et
  se lisent exactement pareil (une vraie tuile colorée plutôt qu'un code
  opaque), donc `ModifierVisualDefaults.GlowColors`/`GetGlowColor` ont été
  renommés en `ColorTileColors`/`GetColorTileColor` et étendus avec les 4
  entrées Devotion en plus des 4 Éclat existantes.
  `ModifierBadgeFactory.Create` appelle `GetColorTileColor` au lieu de
  l'ancien `GetGlowColor`. Les abréviations OC/OT/OV/OL restent définies
  dans `Abbreviations` mais ne sont plus utilisées pour ces 4 IDs
  (même précédent que EC/ET/EV/EL, gardées comme donnée de repli
  inoffensive).
- **3 modificateurs progressifs** (demande explicite : "Il manque
  d'upgrade progressif (+5 ou x1 pour chaque pièce d'un même type de
  suite, +10 ou x2 pour la 2e de suite, etc...) (x1 par modifiers possédé)
  (x0.1 par tuile sur la grille) On peut soit adapter des modifiers déjà
  présent ou en faire des nouveaux") — jusqu'ici, chaque modificateur
  avait une force FIXE (toujours xN, ou toujours +X pts). Ces 3
  modificateurs scalent plutôt avec un compteur qui grandit pendant la
  partie, sur le même modèle multiplicateur (xN) que la conversion
  Balatro de cette session :
  - **Répétition (adaptée)** : n'était qu'un x2 plat quand la pièce posée
    avait la même forme que la précédente. Devient progressive :
    `GridManager` garde maintenant `_repetitionStreak`, la longueur de la
    série de poses consécutives de même forme (this-round), mise à jour à
    CHAQUE pose (que Répétition soit possédée ou non, comme
    `_lastPlacedShapeId`/`_lastGroupSize`). Le multiplicateur devient
    directement cette longueur : x1 (aucun bonus) à la 1ère pose d'une
    série, x2 à la 2e forme identique d'affilée, x3 à la 3e, etc. — sans
    plafond, comme les autres modificateurs "stacking" du jeu (Démolisseur,
    Arc-en-ciel...). L'ancienne constante `ScoringConstants.RepetitionMultiplier`
    (toujours 2) a été retirée, la valeur venant maintenant directement du
    compteur.
  - **Synergie (nouveau, `x1 par modifiers possédé`)** : xN où N est le
    nombre TOTAL de modificateurs actuellement possédés (elle-même
    incluse, et chaque copie compte séparément si le joueur en possède
    plusieurs exemplaires — comme "posséder 2x le même modificateur
    double son effet" déjà établi pour les autres). Lue directement depuis
    `activeModifiers.Count` dans `GridManager.ApplyPreClearModifiers`
    (déjà disponible, aucun nouvel état à tracker) — récompense
    directement le fait d'accumuler des modificateurs, effet roguelike
    "boule de neige" volontaire.
  - **Densité (nouveau, `x0.1 par tuile sur la grille`)** : xN où N est le
    nombre de cases remplies sur la grille (après la pose et ses clears
    éventuels) divisé par 10, arrondi à l'entier inférieur — donc
    mathématiquement identique à "+0.1x par tuile" mais en gardant un
    multiplicateur entier plutôt que d'introduire des fractions dans tout
    le système de score (`PlacementResult.ModifierMultiplier`,
    `ScoreEvent.Amount`, l'affichage "xN" du pill mult, etc. sont tous des
    `int`). Opposé thématique d'Espace Libre (qui récompense un plateau
    presque vide) — réutilise le même scan `AllPositions()`/`IsFilled`.
    Ne se déclenche pas tant que moins de 10 cases sont remplies.
  - Les 3 sont catégorie Roguelike, enregistrés dans
    `ModifierCatalog.All` (donc piochables normalement dans le draft, rien
    d'autre à câbler). Nouveaux tests :
    `GridManagerModifierTests.Repetition_MultiplierGrowsWithConsecutiveSameShapePlacements`,
    `.Synergie_MultipliesByTheTotalNumberOfModifiersHeld`,
    `.Densite_MultiplierGrowsWithHowManyCellsAreFilledOnTheBoard`.
- **Slot N Loyalty (SlotUn/Deux/Trois) : "tout doubler" au lieu de
  "doubler le group bonus"** (demande explicite : "Les slots loyalty
  modifier au lieu de double group placement, on va tout doubler") —
  jusqu'ici, `RunManager.ApplyHandSlotModifierBonus` doublait
  spécifiquement `PlacementResult.GroupBonus` en le rajoutant une 2e fois
  dans `ModifierBonus` (un event `ScoreEventType.Modifier`). Devient un
  vrai x2 sur le score ENTIER de la pose : la méthode multiplie
  maintenant directement `placement.ModifierMultiplier` (le même champ
  que les modificateurs xN de GridManager utilisent) et émet un event
  `ScoreEventType.ModifierMultiplier` à la place — donc `Chips * Mult`
  double bien tout (bonus de groupe, golden, ligne clearée, bonus des
  AUTRES modificateurs...), pas seulement le bonus de groupe. Le garde-fou
  `placement.GroupBonus <= 0` a aussi été retiré : ça n'a plus de sens de
  conditionner un doublement "de tout" sur la valeur d'UNE seule
  composante. Nouvelle constante `ScoringConstants.SlotLoyaltyMultiplier`
  (2) remplace l'ancien doublement implicite. Tests mis à jour dans
  `RunManagerTests.cs` (`SlotUn_MultipliesEntireScore_WhenPlacingFromHandSlotZero`,
  `AssertSlotFiresOnlyForHandIndex`) pour vérifier `ModifierMultiplier`
  au lieu de `ModifierBonus`.
- **Gradient devient un modificateur PERMANENT** (demande explicite :
  "Gradiant modifier est tellement difficile a faire que je pense que ça
  devrait plus être genre: Ajoute x1 a ton multiplier pour toutes les
  round a chaque fois que tu réussi a accomplir le modifier. Ne se reset
  jamais.") — jusqu'ici, Gradient était un des 6 modificateurs "de ligne"
  génériques (`ApplyPerLineMultiplier`) : xN par ligne clearée qualifiante
  (aucune paire de cases adjacentes de la même couleur), remis à zéro à
  chaque pose comme ses 5 cousins (Arc-en-ciel, Alternance, Palindrome,
  Bloc, Monochrome-ligne).
  - Gradient sort de ce mécanisme partagé et obtient sa propre méthode
    `GridManager.ApplyGradient`, adossée à un nouveau compteur d'instance
    `_gradientPermanentBonus` (int) — **jamais remis à zéro**, y compris
    par `ResetForNewRound` (délibérément exclu, contrairement à TOUS les
    autres compteurs de la classe). Chaque ligne clearée qui satisfait la
    condition de Gradient l'incrémente de +1, pour toujours (+2 si 2
    lignes qualifiantes clearent en même temps, etc.).
  - Le multiplicateur retourné à CHAQUE pose (même celles qui ne clearent
    aucune ligne) est désormais `1 + _gradientPermanentBonus` — donc x1
    tant que Gradient n'a jamais encore été accompli ce run, x2 dès le
    tout premier succès (appliqué immédiatement, sur cette même pose), x3
    au 2e succès (potentiellement plusieurs runs/manches plus tard), etc.,
    sans jamais redescendre.
  - `GridManager` crée une seule instance de `GridManager` par run (dans
    le constructeur de `RunManager`), donc "ne se reset jamais" veut
    concrètement dire : survit à `ResetForNewRound` (changement de
    manche) mais repart bien de 0 sur un tout nouveau run (New Run crée
    un nouveau `RunManager`/`GridManager`).
  - Ancienne constante `ScoringConstants.GradientMultiplierPerLine`
    (toujours 2) retirée, plus aucun besoin d'une valeur fixe par ligne
    puisque le pas est toujours de +1 par construction ("ajoute x1").
  - Nouveau test `GridManagerModifierTests.Gradient_PermanentlyGrowsAndNeverResets_EvenAcrossRounds`
    couvrant : no-op avant le premier succès, application immédiate à la
    pose qui vient de déclencher Gradient, application à une pose
    suivante qui ne cleare rien du tout, et survie à `ResetForNewRound`.
- **Icons des 9 premiers modificateurs** (le joueur a déposé les PNG
  lui-même : "J'ai fait un icon pour les 9 premier modifiers, je les ai
  nommé par leur nom dans le dossier
  Assets/Resources/Icons/Modifiers") — Prisme, Chaîne, Méga-chaîne,
  Forteresse, Prisonnier, Architecte, Puriste, Collectionneur et
  Tricolore montrent maintenant leur propre icône au lieu du chip
  coloré + abréviation à 2 lettres, chaque PNG étant nommé d'après le
  `Name` anglais du modificateur sans espace (ex. "Mega Chain" →
  `MegaChain.png`).
  - Nouveau `ModifierVisualDefaults.Icons`/`GetIcon(ModifierId)` : même
    mécanisme lazy-au-démarrage que `VisualDefaults.IconMap`
    (`Resources.Load<Sprite>("Icons/Modifiers/...")`, `null` = pas encore
    d'icône pour ce modificateur plutôt qu'une exception) — exactement le
    point d'extension que le commentaire de classe annonçait déjà
    ("Swapping in real per-modifier art later only needs a sprite lookup
    added alongside GetAbbreviation").
  - `ModifierBadgeFactory.Create` vérifie `GetIcon` EN PREMIER, avant les
    2 exceptions existantes (silhouette Forme*, tuile colorée
    Éclat/Devotion) et avant le fallback abréviation — donc une icône
    réelle gagne toujours quand elle existe. Même cadrage que les autres
    previews (80% de la taille du badge, centré).
  - Les ~60 autres modificateurs n'ont pas encore d'art et continuent de
    montrer leur chip/abréviation comme avant — ajouter une icône plus
    tard ne demande qu'une entrée de plus dans `Icons`.
- **`TooltipView` : ne cache plus jamais l'icône survolée + hauteur
  dynamique** (demande explicite : "Le tooltip est dans le chemin et
  moche. Je propose qu'il ne soit jamais pas dessus l'icon qu'on est en
  train d'essayer de comprendre. Aussi, j'aimerais que la hauteur du
  tooltip soit dynamique pour qu'il 'fit' avec la longueur du texte") —
  deux problèmes distincts, corrigés ensemble dans `TooltipView.cs` :
  - **Recouvrement** : `PositionNear` décalait le panneau d'une simple
    marge fixe (16px) depuis le CENTRE de l'icône survolée (badge
    `anchor.position`) — pour une icône de ~40-56px, ce décalage plaçait
    le coin du tooltip encore À L'INTÉRIEUR de l'icône. Le calcul tient
    maintenant compte de la taille réelle de l'ancre (`anchor.rect`) : le
    tooltip démarre entièrement à DROITE de l'icône (bord droit de
    l'icône + marge), et bascule à GAUCHE si la place manque à droite —
    pour ne jamais se faire repousser par-dessus l'icône par l'ancien
    clamp de bord d'écran.
  - **Hauteur dynamique** : la hauteur du panneau (et de la zone de
    description) n'est plus la constante fixe `Height = 150f` mais
    calculée à chaque `Show()` via `Text.preferredHeight` de la
    description — `UIFactory.CreateText` met déjà `horizontalOverflow =
    Wrap` sur tout texte créé, donc `preferredHeight` reflète le
    wrapping réel à la largeur fixe du panneau (300px). La largeur reste
    fixe (seule la hauteur devait "fit"), et est réglée une seule fois
    au `Build()` pour que le tout premier `Show()` mesure déjà avec la
    bonne largeur.
- **Cartes de modificateurs du shop : nom + description sur la carte,
  fond coloré retiré** (demande explicite : "dans le shop, les 'cartes'
  de modifiers on peut rajouter le nom en haut de l'icon et sa
  description sous son icon. Peux-tu enlever le carré coloré derrière
  l'icon aussi?") — jusqu'ici une carte modificateur du shop ne montrait
  que le badge (chip coloré + icône/abréviation) et le bouton Acheter ;
  nom et description n'apparaissaient que dans le tooltip au survol.
  - `ModifierBadgeFactory.Create` gagne un paramètre optionnel
    `showBackground = true` : à `false`, ni le chip category-coloré ni
    son contour ne sont créés — seule l'icône/silhouette/tuile/
    abréviation brute reste. Les autres appelants (panneau latéral
    persistant) ne passent pas ce paramètre et gardent leur chip coloré
    inchangé.
  - `ShopView.BuildModifierCard` ajoute un label `Name` (16pt) juste
    au-dessus de l'icône et un label `Desc` (12pt, coloré via
    `DescriptionTextFormatter.Colorize` comme partout ailleurs) juste en
    dessous, et appelle `ModifierBadgeFactory.Create(..., showBackground:
    false)`.
  - **Hauteur de carte dynamique en 2 passes** (même philosophie que le
    fix du tooltip juste au-dessus, et même technique que
    `UpgradeCardFactory.PreferredHeight` déjà utilisée ailleurs dans le
    projet) : les descriptions vont de ~30 à ~210 caractères selon le
    modificateur (ex. Répétition/Gradient, les 2 plus récents, sont les
    plus longues), donc une hauteur fixe aurait soit gâché de l'espace
    soit fait déborder le texte par-dessus le bouton Acheter. Passe 1 :
    `BuildModifierCard` construit chaque carte et mesure la hauteur
    naturelle (wrappée) de SA propre description sans dépendre de l'ordre
    d'exécution. Passe 2 : `BuildModifierCards` applique la plus grande
    hauteur trouvée à TOUTES les cartes de la rangée (et à leur zone de
    description), pour que le bouton Acheter reste toujours à la même
    hauteur peu importe quels 3 modificateurs sont actuellement proposés.
  - Les cartes d'upgrade (mystery box) ne sont pas concernées — elles
    gardent leur `CardHeight` fixe existante (elles n'ont ni nom ni
    description avant achat).
- **2 corrections suite au screenshot des nouvelles cartes de shop**
  (demande explicite : "Il y a des overlaps entre modifiers et
  upgrades" + "Dans le modifier Repetition XN devrait être en rouge.
  Normalement X et N collé ne devrait pas arriver dans un mot normal,
  on peut créer une règle pour toutes les description. Aussi le N
  devrais être en minuscule") :
  - **Overlap modifiers/upgrades** : la section "Upgrades" avait un Y
    fixe (`-344f`) calculé pour l'ancienne hauteur fixe des cartes
    modificateur (200px) — une fois les cartes rendues dynamiques (voir
    entrée précédente), une description longue (ex. Répétition, la plus
    longue du catalogue) pousse la rangée bien plus bas que ça, et la
    section Upgrades se retrouvait recouverte. `ShopView.Refresh`
    récupère maintenant la hauteur réelle retournée par
    `BuildModifierCards` et repositionne `_upgradeSectionLabel`/
    `_upgradeCardsContainer` juste en dessous à chaque refresh, au lieu
    d'un offset figé.
  - **"xN" non coloré + minuscule** : `DescriptionTextFormatter.
    IsMultiplierFactor` ne reconnaissait que "x" + chiffres ("x2", "x3"...)
    comme token de multiplicateur, pas le placeholder "xN" utilisé dans
    les 4 descriptions progressives (Répétition, Gradient, Synergie,
    Densité). Étendu pour aussi reconnaître "x" + exactement "n" — sur
    l'observation du joueur que "x" collé à une lettre n'arrive jamais
    dans un mot anglais normal, donc sans risque de faux positif. En
    parallèle, les 4 descriptions concernées remplacent tous leurs "N"
    (dans "xN" et dans "where N is...") par un "n" minuscule.
- **5 nouveaux modificateurs qui rapportent de la Lueur** (demande
  explicite : "Maintenant il faut ajouter quelques modifiers qui
  rapportent des lueur. Tu peux t'inspirer des modifiers qu'on a déjà et
  les adapter en version bonus lueur") — jusqu'ici, la Lueur (monnaie du
  shop) ne venait QUE de `GridManager.ComputeLueurGroups` (diversité de
  couleur dans une ligne clearée), aucun modificateur n'y touchait.
  Chacun des 5 nouveaux est adapté d'un modificateur SCORE existant :
  même condition de déclenchement exacte (mêmes prédicats/logique
  réutilisés tel quel), mais rapportant de la Lueur au lieu de points/un
  multiplicateur.
  - **Rainbow Glow** (`ArcEnCielLueur`, adapté d'Arc-en-ciel) : +6 Lueur
    par ligne/colonne clearée contenant les 4 couleurs de base, stacking.
  - **Glowing Alternation** (`AlternanceLueur`, adapté d'Alternance) : +4
    Lueur par ligne/colonne clearée alternant entre exactement 2 couleurs.
  - **Radiant Line** (`MonochromeLigneLueur`, adapté de Monochrome Ligne) :
    +4 Lueur par ligne/colonne clearée entièrement d'une seule couleur —
    le seul des 5 à récompenser l'INVERSE de ce que la Lueur favorise
    normalement (une ligne monochrome ne vaut que peu de Lueur de base),
    en contre-jeu délibéré.
  - **Glowing Collector** (`CollectionneurLueur`, adapté de Collectionneur) :
    +2 Lueur par couleur distincte parmi les cases clearées par cette pose.
  - **Golden Repetition** (`RepetitionLueur`, adapté de Repetition) : +5
    Lueur flat quand cette pièce a la même forme que la pose précédente
    — contrairement à son homologue score (devenu progressif plus tôt
    cette session), celui-ci reste volontairement plat.
  - Architecture : nouveau champ `PlacementResult.ModifierLueurBonus`
    (distinct de `LueurEarned`, dont le contrat "toujours exactement la
    somme de LueurGroups" reste vrai) et nouveau
    `ScoreEventType.LueurBonus`. `ApplyPreClearModifiers`/
    `ApplyPostClearModifiers` gagnent un `out int lueurBonus` en plus du
    `out int modifierMultiplier` existant. Nouveaux
    `GridManager.ApplyPerLineLueur` (pendant Lueur de
    `ApplyPerLineMultiplier`, mêmes prédicats réutilisés) et
    `ApplyCollectionneurLueur`/`ApplyRepetitionLueur`. `RunManager.PlacePiece`
    crédite `Lueur += placement.LueurEarned + placement.ModifierLueurBonus`
    (au lieu de juste `LueurEarned`), et `CountModifierUsage` compte
    aussi les events `LueurBonus` pour le tooltip "used N times".
  - Présentation : `GameBootstrap.PlayPlacementSequence` gère
    `ScoreEventType.LueurBonus` comme les autres events de modificateur
    (pulse du badge) mais fait voler le popup "+N" vers le label Lueur du
    HUD au lieu de l'ajouter au score — réutilise exactement le visuel
    déjà utilisé par la boucle `LueurGroups` existante
    (`FeedbackLayer.SpawnFlyingPopup`).
  - `DescriptionTextFormatter` colore maintenant aussi le mot "Lueur" en
    doré (`VisualDefaults.GoldenColor`), même logique que
    points=bleu/multiplicateur=rouge.
  - Nouveaux tests : 7 dans `GridManagerModifierTests.cs` (un par
    modificateur + 2 cas "ne se déclenche pas") et
    `RunManagerTests.RepetitionLueur_CreditsTheRunsLueurAndCountsAsUsed`
    (régression de bout en bout : `RunManager.Lueur` ET
    `GetModifierUsageCount` réagissent bien au nouveau type d'event, même
    piège que celui déjà rencontré avec `ModifierMultiplier`).
- **9 nouveaux modificateurs + conversion Dévotion/Forme\* en +pts/+mult**
  (demande explicite, en un seul message : "On peut rajouter 3
  modifiers: +1 mult, +2 mult et +4 mult (sans prérequis). Tous les
  modifiers par rapport à la couleur de pièce ou type de pièce doivent
  une version +pts et une version +mult. Il faut aussi un modifier +1
  mult chaque modifier possédé. Il faut un modifier qui copy le modifier
  précédemment acheté. Il faut aussi un modifier +5 mult avec une chance
  sur 5 de perdre le modifier a la fin de la round. Un modifier +0.1
  mult pour chaque upgraded card dans notre deck (starting at one). Un
  modifier +100pts, réduit de 5 a chaque coup. Un modifier +1 points par
  pièce dans le deck").
  - **Un vrai pool "+Mult" additif, à la Balatro** : jusqu'ici, tout
    modificateur "xN" du jeu était un facteur MULTIPLICATIF
    (`PlacementResult.ModifierMultiplier`). "+1 mult" (avec un "+", pas
    un "x", contrairement à toute la convention établie cette session)
    demandait un mécanisme différent — un nouveau champ
    `PlacementResult.AdditiveMultBonus` et `ScoreEventType.MultBonus`,
    avec `Mult = (1 + AdditiveMultBonus) * ModifierMultiplier *
    ComboMultiplier` (au lieu de juste `ModifierMultiplier *
    ComboMultiplier`) — le pool additif s'applique AVANT tout multiplicateur
    "xN", comme dans Balatro. Trois nouveaux modificateurs plats sans
    prérequis : **Mult +1** (`MultUn`), **Mult +2** (`MultDeux`), **Mult
    +4** (`MultQuatre`).
  - **Dévotion/Forme\* convertis en vrai xN** : Dévotion (par couleur) et
    les 10 "Forme\*" (par type de pièce) ajoutaient jusqu'ici un bonus
    ADDITIF égal au bonus de groupe (`ApplyColorDevotion`/
    `ApplyShapeSpecialist`). Convertis en un vrai multiplicateur x2
    (`ApplyColorDevotionMultiplier`/`ApplyShapeSpecialistMultiplier`, via
    `ScoreEventType.ModifierMultiplier`) pour satisfaire "chaque modifier
    couleur/type doit avoir +pts ET +mult" — Éclat restait déjà la
    version +pts pour les couleurs ; 10 nouveaux **Forme\*Points** (ex.
    "Sq2 Glow") ajoutés comme version +pts pour les formes, calqués sur
    `ApplyEclat` (`cellules du groupe × constante`), partageant le même
    aperçu de silhouette spécialiste que leur jumeau multiplicatif.
    Effet de bord découvert en cours de route : l'heuristique de
    résolution de couleur du Joker (`ResolveJokerColorForModifiers`)
    comparait Dévotion à Éclat via `score += groupBonus`, une hypothèse
    devenue fausse une fois Dévotion multiplicatif — corrigé en
    `score += groupBonus * (DevotionMultiplier - 1)`, mathématiquement
    identique tant que le multiplicateur vaut 2 (donc aucun changement
    de comportement réel, juste une formule qui reste correcte si la
    constante change un jour).
  - **Solidarité** (`Solidarite`) : +1 Mult (additif) par modificateur
    actuellement possédé (lui-même inclus, chaque copie comptant
    séparément) — jumeau additif de Synergie, même comptage.
  - **Mimic** (`Copieur`) : n'est jamais lui-même un modificateur actif —
    résolu entièrement au moment de l'ACHAT (`RunManager.BuyModifierSlot`) :
    acheter Mimic ajoute une copie du DERNIER modificateur réellement
    acheté (`_lastPurchasedModifierId`, mis à jour uniquement par un
    achat réel, jamais par Mimic lui-même — acheter plusieurs Mimic
    d'affilée copie donc tous la même cible au lieu de se copier entre
    eux). Ne fait rien (mais coûte quand même la Lueur, et marque
    l'emplacement comme vendu) si rien n'a encore été acheté ce run.
  - **Mult Risqué** (`MultCinqRisque`) : +5 Mult (additif), avec 1 chance
    sur 5 de perdre CETTE copie à la fin de chaque manche où le score
    atteint le quota (`RunManager.ApplyMultCinqRisqueLossChance`, appelé
    au tout début de `EvaluateRoundEnd`, avant la bifurcation
    victoire/shop) — chaque copie possédée est roulée indépendamment.
  - **Cartes Enchantées** (`CartesEnchantees`) : +0.1 Mult par carte
    upgradée du deck, en partant de 1. Pour éviter d'introduire du
    `float` dans tout le pipeline de score (qui aurait dû se propager
    jusqu'à `PlacementResult.TotalScore`, `RunManager.RoundScore`/
    `TotalScore`, `ComboView`...), implémenté par division entière
    `(1 + nombre de cartes upgradées) / 10` — identique mathématiquement
    à "+0.1 par carte en partant de 1", même technique que Densité plus
    tôt cette session.
  - **Multitude** (`Multitude`) : +1 point flat par carte dans le deck
    (`Deck.DeckCount`, deck complet de 24 cartes en général, pas juste la
    main).
  - Architecture pour Cartes Enchantées/Multitude : résolues après coup
    dans un nouveau `RunManager.ApplyDeckStateModifierBonuses`, puisque
    `GridManager` n'a pas accès au `Deck` — même pattern que
    `ApplyHandSlotModifierBonus` déjà existant. Boucle sur tous les
    modificateurs actifs, donc posséder l'un ou l'autre en double (via
    Mimic) stack normalement.
  - **Épuisement** (`Epuisement`) : +100 points flat, qui diminue de 5 à
    chaque pose (plancher à 0) — contrairement au compteur PERMANENT de
    Gradient, celui-ci est réinitialisé à 100 au début de CHAQUE manche
    (`GridManager.ResetForNewRound`), donc une nouvelle "salve" à chaque
    fois.
  - Nouveaux tests : dans `GridManagerModifierTests.cs` pour MultUn/
    Deux/Quatre (stacking additif), les 10 Forme\*Points, Solidarité, et
    Épuisement (décroissance, plancher à 0, reset par manche) ; dans
    `RunManagerTests.cs` pour Mimic (copie, no-op initial, chaînage),
    Mult Risqué (perte/survie déterministe via deux `IRandomProvider`
    factices toujours-0/jamais-0, injectés directement dans le
    constructeur de `RunManager` plutôt que de dépendre d'une seed
    porte-bonheur), Cartes Enchantées (paliers de 10 cartes upgradées) et
    Multitude (stacking via Mimic). Les tests existants de Dévotion/
    Forme\* (`GridManagerModifierTests.cs`) mis à jour pour vérifier
    `ModifierMultiplier` au lieu de `ModifierBonus`, suite à leur
    conversion en xN.
- **Tooltip retiré du shop, nouveau modifier Expérience, et affichage de
  l'état progressif des modifiers incrémentaux** (demande explicite, en
  un seul message : "Pas besoin du tooltip sur les modifiers qu'on peut
  acheter dans le shop, seulement dans notre liste de modifiers
  possédé. Il faut un modifier +0.1 mult pour chaque carte spéciale
  joué (commence a 1). Tous les modifiers avec des bonus incrémentaux,
  il faut afficher dans le tooltip l'état progressif du modifier (ex:
  Currently x2.3)").
  - **Tooltip retiré des cartes du shop** : `ModifierBadgeFactory.Create`
    gagne un paramètre `attachTooltip` (défaut `true`) — quand `false`,
    le composant `ModifierBadgeView` (le seul point d'attache du hover
    dans toute la codebase) n'est simplement jamais ajouté au badge.
    `ShopView.BuildModifierCard` passe maintenant `attachTooltip: false`
    — les cartes affichent déjà leur nom/description en texte statique,
    donc le tooltip y était redondant ; seul le panneau des modifiers
    possédés (badges sans texte propre) le garde.
  - **Expérience** (`Experience`) : +0.1 Mult par carte spéciale (avec
    un trait) JOUÉE ce run, en partant de 1 — le pendant "jouée" de
    Cartes Enchantées ("actuellement dans le deck"). Nouveau compteur
    `RunManager._specialPiecesPlayedCount`, permanent pour tout le run
    (jamais reset — même raisonnement que le compteur de Gradient,
    puisqu'il dépend du deck/de la main, pas de l'état de la grille),
    incrémenté dans `PlacePiece` dès que `token.Trait.HasValue`. Même
    astuce de division entière que Cartes Enchantées
    (`(1 + compteur) / 10`) pour éviter le `float` dans le pipeline de
    score ; résolu dans le même `ApplyDeckStateModifierBonuses`.
  - **État progressif dans le tooltip** : chaque modifier dont le bonus
    change au fil de la partie (Gradient, Répétition, Synergie,
    Densité, Épuisement, Solidarité, Multitude, Cartes Enchantées,
    Expérience) affiche maintenant une ligne "Currently ..." dans son
    tooltip, calculée en direct à chaque survol (pas figée à la
    création du badge). Nouveau `RunManager.GetProgressiveModifierStateText(ModifierId)`,
    qui retourne `null` pour tout modifier non-progressif (la grande
    majorité), et sinon un texte formaté selon le type de bonus : "xN"
    pour un multiplicateur entier (Gradient/Répétition via 2 nouveaux
    getters `GridManager.GradientCurrentMultiplier`/
    `RepetitionCurrentMultiplier`, Synergie/Densité recalculés
    directement, Densité via un nouveau `GridManager.FilledCellCount`),
    "+N pts" pour un bonus de points (Épuisement via un nouveau
    `GridManager.EpuisementCurrentBonus`, Multitude), "+N Mult" pour
    Solidarité, et pour Cartes Enchantées/Expérience — les deux
    modifiers "+0.1 Mult" — la valeur CONCEPTUELLE continue avec une
    décimale (ex : "Currently x2.3" pour 13 cartes upgradées, l'exemple
    exact de la demande), même si le bonus réellement appliqué au score
    reste l'entier obtenu par division entière (le `.1` est un pur
    affichage, jamais réinjecté dans le calcul de score) — formaté avec
    `CultureInfo.InvariantCulture` pour éviter une virgule décimale sous
    une locale système française. La nouvelle ligne s'ajoute à la
    description du tooltip (qui s'auto-dimensionne déjà) plutôt qu'au
    sous-titre "Used Nx this run" (hauteur fixe). `DescriptionTextFormatter.IsMultiplierFactor`
    étendu pour reconnaître aussi un facteur décimal ("x2.3", un seul
    "." entouré de chiffres) et le colorer en rouge comme tout "xN".
  - Nouveaux tests : `GridManagerModifierTests.cs` pour les 4 nouveaux
    getters (`GradientCurrentMultiplier`, `RepetitionCurrentMultiplier`,
    `EpuisementCurrentBonus`, `FilledCellCount`) ; `RunManagerTests.cs`
    pour Expérience (paliers de cartes spéciales jouées) et pour
    `GetProgressiveModifierStateText` sur chacun des 9 modifiers
    progressifs plus le cas `null`.
- **Popups de Mult venant des modifiers en rouge, pas bleu** (demande
  explicite : "Les mult ajouté au score qui proviennent des modifiers
  devrait être rouge au lieu de bleu") — dans `GameBootstrap.PlayPlacementSequence`,
  les 4 popups qui affichent un bonus de Mult provenant spécifiquement
  d'un modifier (badge "xN" pour un `ScoreEventType.ModifierMultiplier`,
  badge "+N" pour un `ScoreEventType.MultBonus`, et leurs 2 catch-ups de
  score combinés "+N Mult"/"xN") passent de `UITheme.ButtonSelected`
  (bleu, la couleur des points) à `UITheme.Danger` (rouge, la même
  couleur que le mot "multiplier" dans les descriptions — voir
  `DescriptionTextFormatter`). Le popup "xN" de
  GroupMultiplier/LineClearMultiplier (case dorée / zone multiplicateur
  — un effet de TUILE, pas un modifier acheté) reste bleu, hors du
  périmètre de la demande.
- **Prix des modifiers variable selon rareté/puissance (4 à 10)**
  (demande explicite : "à force de jouer, il faudrait que les
  modifiers ne soient pas tous le même prix, en fonction de leur
  rareté et de leur puissance (entre 4 et 10)") — jusqu'ici, TOUS les
  ~95 modifiers coûtaient le même prix de base fixe
  (`EconomyConstants.ModifierShopBasePrice = 8`, maintenant retiré).
  Nouveau `ModifierPricing.GetPrice(ModifierId)` : une table exhaustive
  (switch couvrant les 95 IDs) plutôt qu'un 5e paramètre sur les ~95
  appels de constructeur `ModifierDefinition` existants — garde le
  pricing comme un souci autonome, facile à re-régler séparément.
  Chaque prix est une note de jugement de design (4-5 = déclenchement
  facile/courant avec un gain modeste ; 6-7 = x2 solide sous une
  condition assez courante, ou un gros bonus plat sous une plus dure ;
  8 = multiplicateurs x3, multiplicateurs de ligne qui stack, ou effet
  inconditionnel fort ; 9-10 = les plus rares/puissants — effets
  permanents (Gradient), conditions extrêmement dures à gros gain
  (Cercle Chromatique), et les pièces moteur les plus fortes sur toute
  la durée du run (Synergie, Copieur, Mult +4)). `RunManager.GetModifierSlotPrice`
  utilise maintenant ce prix comme base, avec la même escalade par
  achat qu'avant (`ComputePrice`) — exactement le même pattern que
  `GetUpgradeSlotPrice` fait déjà varier son prix de base selon le pool
  (Bank/Grid). Comme le switch de `ModifierPricing` ne peut pas être
  vérifié exhaustif par le compilateur C#, un nouveau test
  (`ModifierPricingTests.GetPrice_CoversEveryCatalogEntry_WithAValidPrice`)
  vérifie que chaque entrée de `ModifierCatalog.All` a un prix dans
  [4, 10] — un modifier qui manquerait son propre cas tomberait sur un
  `default` sentinelle (-1), hors intervalle, faisant échouer le test
  plutôt que de silencieusement réutiliser le prix d'un autre modifier.
- **Fix : popup de points d'un modifier apparaissait en rouge au lieu
  de bleu** (signalé explicitement : "Je viens d'avoir +100 pts du
  dwelding et le texte est apparu rouge, il devrait être bleu étant
  donné que c'est par rapport au points et non au mult. Les mult
  rester rouge") — dans `GameBootstrap.PlayPlacementSequence`, la
  branche générique gérant tout `ScoreEventType.Modifier` (un bonus de
  POINTS par définition — `PlacementResult.ModifierBonus`, ex.
  Épuisement, Forteresse, Multitude...) utilisait `UITheme.Modifier`,
  une couleur qui se trouvait être EXACTEMENT la même que
  `UITheme.Danger` (`#b56d7f`, le rouge du Mult) — un oubli du fix
  précédent, qui n'avait touché que les branches `ModifierMultiplier`/
  `MultBonus` dédiées plus haut dans la même boucle. Changé pour
  `UITheme.ButtonSelected` (le bleu des points, même couleur que
  `PointsColorHex` dans `DescriptionTextFormatter`). `UITheme.Modifier`
  (devenu sans utilisation ailleurs dans la codebase) supprimé plutôt
  que laissé mort.
- **Fix : Épuisement (Dwindling) rendu permanent pour tout le run,
  au lieu de se réinitialiser chaque manche** (signalé explicitement :
  "Dwelding upgrade ne descend pas sous 95, il devrait descendre de 5 a
  chaque pièce joué") — deux causes possibles identifiées et corrigées :
  1. **La vraie cause probable** : `GridManager.ResetForNewRound`
     remettait `_epuisementValue` à 100 au début de CHAQUE manche (un
     choix de design ajouté de mon propre chef lors de son
     implémentation, jamais demandé explicitement). Si une manche ne
     tient qu'une ou deux poses avant d'atteindre le quota — plausible
     avec ce modifier actif, qui donne un gros bonus de points tôt —
     le joueur ne voit jamais la valeur descendre sous ~90-95 avant
     qu'elle ne soit remise à 100. La formulation de la demande ("à
     chaque pièce joué", sans exception de manche) ne laissait aucune
     place à un reset : `_epuisementValue` est maintenant PERMANENT
     pour tout le run, exactement comme le compteur de Gradient (plus
     de ligne de reset dans `ResetForNewRound`). Tests, descriptions et
     commentaires mis à jour en conséquence (`GridManagerModifierTests.cs`,
     `ModifierDefinition.Epuisement`, `ScoringConstants.EpuisementStartingBonus`).
  2. **Un vrai bug latent, corrigé en même temps** : le tooltip d'un
     modifier (la ligne "Currently ...", voir l'entrée précédente sur
     l'état progressif) n'était rafraîchi qu'au moment où le curseur
     ENTRAIT dans le badge (`ModifierBadgeView.OnPointerEnter`), jamais
     pendant qu'il restait affiché — si le joueur gardait la souris
     immobile sur le badge en jouant, le texte affiché restait figé sur
     la valeur lue à l'entrée. `ModifierBadgeView` garde maintenant un
     flag `_hovering` et un `Update()` qui re-pousse le contenu du
     tooltip (nom, description, sous-titre "Used Nx", ligne
     progressive) à chaque frame tant que le curseur reste dessus — la
     même correction bénéficie aussi au compteur "Used Nx this run",
     sujet à la même staleness.
- **"Remove a piece" rendue plus rare, et calcul en vrai float pour les
  modifiers progressifs** (demande explicite, en un seul message :
  "L'upgrade ''remove a piece'' est beaucoup trop fréquente et surtout
  chiante en début de partie. Les upgrade progressive, on doit
  multiplier comme si c'était un float au lieu d'arrondir a la baisse.
  On arrondit le score total de la pièce posé par la suite").
  - **Remove a piece moins fréquente** : rareté passée de `Common` à
    `Rare` dans `UpgradeCatalog` — un facteur 4x sur son poids de tirage
    (`UpgradeRarityUtility.GetDraftWeight` : Common=8, Rare=2), donc
    dans le pool Bank (RemovePiece/DuplicatePiece/JokerPiece/RecolorPiece)
    sa probabilité tombe d'environ 28.6% à environ 9.1% à chaque tirage
    d'upgrade Bank. Nouveau test statistique
    (`UpgradeSystemTests.RollFromPool_OverManySeeds_PicksRemovePieceFarLessOftenThanDuplicatePiece`)
    sur le même modèle que le test existant pour Common vs Rare.
  - **Calcul en float pour les modifiers progressifs** : jusqu'ici,
    Densité (`filled/10`) et les deux modifiers "+0.1 Mult" (Cartes
    Enchantées, Expérience, `(1+count)/10`) utilisaient une division
    ENTIÈRE, perdant la partie fractionnaire à chaque calcul — un choix
    délibéré (documenté à l'époque) pour éviter d'introduire du `float`
    dans le pipeline de score. Le joueur a maintenant explicitement
    demandé l'inverse : garder la précision complète tout du long, et
    n'arrondir qu'une seule fois, à la toute fin, sur le score total de
    la pièce posée.
    - `PlacementResult` gagne deux nouveaux champs `float` :
      `ProgressiveMultiplier` (le facteur fractionnaire réel de
      Densité, ex. x2.3 pour 23 cases remplies au lieu de x2) et
      `ProgressiveAdditiveMult` (la contribution fractionnaire réelle
      de Cartes Enchantées/Expérience au pool "+Mult", ex. +0.9 pour 9
      cartes au lieu d'être arrondi à 0). Gardés SÉPARÉS de
      `ModifierMultiplier`/`AdditiveMultBonus` (restés `int`) pour que
      ces champs restent des comptes entiers propres pour leurs propres
      lecteurs/tests existants (Devotion, Puriste, MultUn/Deux/Quatre,
      Solidarité...) — ils se multiplient/additionnent séparément dans
      le calcul final.
    - `PlacementResult.Mult` est maintenant un `float` (calculé comme
      `(1 + AdditiveMultBonus + ProgressiveAdditiveMult) *
      ModifierMultiplier * ComboMultiplier * ProgressiveMultiplier`) et
      `TotalScore` arrondit UNE SEULE FOIS, à la toute fin
      (`Mathf.RoundToInt(Chips * Mult)`) — jamais avant.
    - `GridManager.ApplyDensite` retourne maintenant un `float` (plus
      un `int` arrondi vers le bas) et alimente
      `PlacementResult.ProgressiveMultiplier` au lieu de
      `ModifierMultiplier`. `RunManager.ApplyDeckStateModifierBonuses`
      calcule la vraie fraction pour Cartes Enchantées/Expérience et
      l'ajoute à `ProgressiveAdditiveMult`. Le popup individuel de
      chaque modifier (badge "xN"/"+N") continue d'afficher un nombre
      entier arrondi — seul le calcul final a besoin de la pleine
      précision.
    - Présentation : `GameBootstrap.PlayPlacementSequence` fusionne
      `ProgressiveAdditiveMult`/`ProgressiveMultiplier` dans les 2
      catch-up existants (`AdditiveMultBonus` et `ModifierMultiplier`)
      plutôt que d'ajouter de nouveaux moments séparés, `multTotal`
      devient `float`, et un filet de sécurité resynchronise
      `displayedRoundScore` sur `placement.TotalScore` juste après le
      catch-up Combo pour absorber toute dérive d'arrondi intermédiaire
      (un no-op dans l'immense majorité des cas, sans modifier
      progressif). `ComboView.Show` accepte maintenant `float mult` et
      affiche un nombre entier propre quand la valeur est (presque)
      un entier, sinon une décimale (ex. "2.3") — même logique
      d'affichage conditionnel réutilisée dans le tooltip
      (`RunManager.GetProgressiveModifierStateText`, dont Densité
      affiche maintenant aussi la vraie valeur fractionnaire au lieu
      de l'ancien floor).
    - Nouveaux tests : `GridManagerModifierTests.cs`
      (`Densite_UsesTheTrueFractionalMultiplier_NotFlooredToTheNearestStep`,
      `TotalScore_UsesTheTrueFractionalMult_InsteadOfFlooringItBeforeMultiplyingByChips`
      — démontre concrètement round(2×2.3)=5 contre l'ancien floor(2.3)×2=4) ;
      `RunManagerTests.cs` (les tests Cartes Enchantées/Expérience
      réécrits pour vérifier `ProgressiveAdditiveMult` au lieu de
      `AdditiveMultBonus`, y compris le cas sous le seuil de 10 qui
      donnait 0 avant et donne maintenant 0.9 en entier).
- **Fix : baseline de Cartes Enchantées/Expérience mal affichée, et
  popup de score en int au lieu de float** (signalé explicitement :
  "Pour le modifier Enchented Cards tu as oublié la baseline de 1 et
  non de 0. Aussi le pop up de score qui apparait est un int et non un
  float donc au lieu de voir +1.3 je vois +1 malgré le fait que le
  mult est bien augmenté de 1.3").
  - **Baseline mal affichée** : `RunManager.GetProgressiveModifierStateText`
    affichait Cartes Enchantées/Expérience avec le préfixe "x" (ex.
    "Currently x0.1" à 0 carte upgradée) — un reste de l'ANCIENNE
    formule d'affichage (`1 + 0.1*count`, qui donnait bien x1.0 à la
    baseline) datant d'avant le passage au calcul en vrai float
    (formule réelle : `(1+count)/10`, qui donne 0.1 à la baseline, pas
    1.0). Afficher 0.1 avec un "x" se lisait comme un NERF ("multiplie
    le score par 0.1") au lieu du bonus que c'est réellement — ces deux
    modifiers contribuent au MÊME pool additif "+Mult" que Solidarité/
    MultUn (voir `PlacementResult.ProgressiveAdditiveMult`), pas un
    multiplicateur à eux. Corrigé pour utiliser le même style "+N Mult"
    que Solidarité (`"Currently +0.1 Mult"`, `"Currently +2.3 Mult"`
    pour 22 cartes upgradées, etc.) — le "baseline de 1" reste exactement
    où il était (dans le compte de cartes, `(1+count)/10`), le bug était
    uniquement dans le PRÉFIXE d'affichage ("x" au lieu de "+... Mult"),
    pas dans le calcul de score lui-même (resté correct).
  - **Popup de score en int** : `ScoreEvent` gagne un nouveau champ
    optionnel `float? PreciseAmount`, rempli uniquement pour les events
    `MultBonus` de Cartes Enchantées/Expérience (`Amount` reste un
    `int` arrondi, toujours utilisé pour la comptabilité chips/usage).
    Le popup individuel sur le badge du modifier
    (`GameBootstrap.PlayPlacementSequence`) utilise maintenant
    `PreciseAmount` quand il est présent, affichant "+1.3" au lieu de
    "+1" arrondi. Retiré au passage le garde-fou qui sautait l'event
    entièrement quand la valeur arrondie tombait à 0 (en dessous de
    ~5 cartes) — puisque le popup affiche maintenant la vraie valeur,
    même "+0.1" est significatif et vaut la peine d'être montré (bonus
    secondaire : le compteur "Used Nx this run" de ces deux modifiers
    est maintenant plus précis, il ne sous-comptait plus les poses à
    faible valeur).
  - Nouveaux tests : `RunManagerTests.cs`
    (`GetProgressiveModifierStateText_CartesEnchantees_ShowsItsAdditiveContributionWithABaselineOfOne`/
    `..._Experience_...` réécrits avec les vraies valeurs de la formule
    `(1+count)/10` et le nouveau préfixe "+... Mult" ;
    `CartesEnchantees_ScoreEventCarriesThePreciseFractionalAmount_NotJustTheRoundedInt`
    vérifie que `Amount` reste arrondi mais que `PreciseAmount` porte
    la vraie valeur, ex. 1.2 pour 12 cartes upgradées).
- **Fix : popup "total mult" retiré du centre de l'écran** (signalé
  explicitement : "Je vois en plein milieu de l'écran un pop du total
  mult apparaitre. Il n'est pas nécessaire et peut être enlevé") —
  dans `GameBootstrap.PlayPlacementSequence`, les deux catch-ups
  "AdditiveMultBonus/ProgressiveAdditiveMult" ("+N Mult") et
  "ModifierMultiplier/ProgressiveMultiplier" ("xN") affichaient chacun
  un popup au centre de la grille en plus du popup déjà affiché sur le
  badge de chaque modifier individuel — redondant avec ces badges et
  avec la pastille Mult de `ComboView` qui reflète déjà la valeur en
  direct. Les deux `_feedbackLayer.SpawnPopup(...)` correspondants
  (et leurs `centerAnchor`/`additiveCenterAnchor` devenus inutiles)
  retirés ; tout le reste du catch-up (mise à jour de `multTotal`,
  `displayedRoundScore`, `_comboView.Show`/`PulseMult`) reste
  inchangé, donc le score et la pastille Mult continuent de se mettre
  à jour correctement. Le popup "COMBO xN" (vert) et le popup de
  GroupMultiplier/LineClearMultiplier (case dorée/zone multiplicateur,
  bleu) restent inchangés — ce sont des effets distincts, hors du
  périmètre de la demande.
- **Synergie xN → +N, et scoring de groupe rendu progressif contre le
  clear de ligne** (demande explicite : "Le modifier synerge, on devrait
  faire +N au lieu de xN (additionner des mult au lieu de multiplier. On
  va changer la manière de faire des points aussi, en ce moment clear des
  ligne est beaucoup plus payant que de faire des groupes. Donc on va
  descendre le nombre de points par tuile à 3 lorsqu'on clear une ligne.
  En échange la manière de compter les points pour les groupes seront,
  plus tu fais un gros groupe, plus ça fait de points, la première tuile
  fait 1 point, la 2e fait 2 points, la 3e fait 3 points, etc.").
  - **Synergie devient additif** : convertie de `ModifierMultiplier`
    ("xN" où N = nombre total de modifiers détenus) vers
    `AdditiveMultBonus` ("+N Mult") — devient donc le jumeau exact de
    Solidarité (`GridManager.ApplySynergie`, même signature/logique que
    `ApplySolidarite`, seul le nom du champ retourné change de
    `multiplier *=` à `additiveMult +=` dans le switch d'
    `ApplyPreClearModifiers`). Prix inchangé (8 Lueur) puisque c'est
    désormais le même effet que Solidarité au même prix.
    `RunManager.GetProgressiveModifierStateText` affiche maintenant
    "Currently +3 Mult" au lieu de "Currently x3".
  - **`LineClearBonusPerCell` : 12 → 3** (`ScoringConstants`) — descendu
    sur demande explicite pour rééquilibrer contre le nouveau scoring de
    groupe progressif ci-dessous, qui rendait le clear de ligne bien plus
    payant que les groupes jusqu'ici.
  - **Scoring de groupe devient progressif (triangulaire)** au lieu de
    plat : la Nième case scorée du groupe (1-indexée, dans l'ordre de
    parcours du flood-fill `GridManager.FindConnectedGroup`/
    `FloodFillGroup`) rapporte maintenant `N × GroupBonusPerCell` au lieu
    d'un flat `GroupBonusPerCell` par case — un groupe complet de N cases
    rapporte donc le nombre triangulaire `N×(N+1)/2 × GroupBonusPerCell`
    plutôt que `N × GroupBonusPerCell`, ce qui croît plus vite que la
    taille du groupe au lieu de linéairement. `GroupBonusPerCell` reste à
    1, mais s'interprète maintenant comme un "pas" (step) plutôt qu'un
    montant plat par case. Comme pour le bonus de groupe existant, TOUT
    le groupe est rejoué à chaque pose qui l'agrandit (voir "Bonus de
    groupe connecté" plus haut) — donc un gros groupe déjà formé
    rapporte disproportionnellement plus à chaque fois qu'on le touche
    à nouveau, pas seulement une fois. `GridManager.EstimateGroupScore`
    (heuristique de résolution du Joker) suit la même formule
    progressive pour rester cohérente avec le scoring réel.
    - **Effet de bord sur Miroir/Jumeau/Catalyseur** : ces traits de
      pièce enchantée (`RunManager.ApplyMirrorBonus`/`ApplyTwinBonus`/
      `ApplyCatalystBonus`, via `GetGroupShare`) supposaient jusqu'ici
      que toutes les cases d'un groupe scoré rapportaient le même
      montant plat, donc n'importe quel event `Group` du placement
      suffisait à lire "la" part de la case enchantée. Cette hypothèse
      ne tient plus avec le scoring progressif (chaque case a maintenant
      un montant différent selon son rang de parcours) — `GetGroupShare`
      prend maintenant explicitement la position de la case enchantée en
      paramètre et va chercher SON event précis au lieu d'un event
      quelconque du groupe.
    - **Invariant utilisé pour ne PAS changer certains tests** : le
      flood-fill (`FloodFillGroup`) utilise une pile (LIFO), initialisée
      avec `placedCells[0]` — cette case est donc TOUJOURS dépilée et
      ajoutée au groupe en premier, c.-à-d. toujours à l'index 0 du
      groupe résultant, peu importe la taille ou la forme du groupe. Sa
      propre part de bonus de groupe est donc toujours exactement
      `1 × GroupBonusPerCell`, quelle que soit la taille du groupe final
      — c'est pourquoi les tests Miroir/Jumeau existants (dont la case à
      effet est justement `placedCells[0]`, une pièce Single) n'ont eu
      besoin d'aucun changement de valeur, seulement de commentaires mis
      à jour.
  - Nouveaux tests/tests réécrits : un helper privé
    `ExpectedGroupBonus(int cellCount)` (nombre triangulaire) ajouté à
    `GridManagerTests.cs`, `GridManagerModifierTests.cs` et
    `RunManagerTests.cs`, remplaçant les anciennes assertions
    `cellCount * GroupBonusPerCell` ; `Synergie_AddsMultEqualToTheTotalNumberOfModifiersHeld`
    (renommé depuis `..._MultipliesBy...`) vérifie `AdditiveMultBonus` au
    lieu de `ModifierMultiplier` ;
    `PlacePiece_ScoreEvents_OneGroupEntryPerCellInTheMergedGroup` vérifie
    maintenant le multiset des montants (1, 2, 3 × GroupBonusPerCell) au
    lieu d'un montant unique partagé, puisque l'ordre exact de parcours
    du flood-fill n'est pas garanti.
- **Retrait complet du modifier Synergie** (demande explicite : "On peut
  retirer le modifier Synergie") — supprimé plutôt que désactivé, sur
  toute la chaîne : `ModifierId.Synergie` (enum), sa
  `ModifierDefinition` et son entrée dans `ModifierCatalog.All`, son
  prix dans `ModifierPricing`, son abréviation `"SY"` dans
  `ModifierVisualDefaults`, son `case` de scoring et sa méthode
  `GridManager.ApplySynergie`, et son `case` d'affichage progressif
  dans `RunManager.GetProgressiveModifierStateText` — n'apparaît donc
  plus nulle part : ni en draft, ni en shop, ni chez un run existant qui
  en aurait déjà une copie (elle disparaît simplement de la liste de
  modifiers actifs, `ActiveModifiers` étant une `List<ModifierId>`
  quelconque plutôt qu'indexée sur l'enum). Les tests qui la
  couvraient (`Synergie_AddsMultEqualToTheTotalNumberOfModifiersHeld`
  dans `GridManagerModifierTests.cs`,
  `GetProgressiveModifierStateText_Synergie_ReflectsTotalModifiersHeld`
  dans `RunManagerTests.cs`) sont retirés — la couverture de son
  ancienne mécanique "+N Mult scalant avec le nombre de modifiers
  détenus" reste assurée par les tests équivalents de Solidarité
  (`Solidarite_AddsMultEqualToTotalModifierCountHeld`,
  `GetProgressiveModifierStateText_Solidarite_ReflectsTotalModifiersHeld`),
  qui avait exactement la même mécanique depuis la conversion xN→+N
  ci-dessus.
- **Retrait complet du modifier Puriste** (demande explicite : "Purist
  can be removed, it's way too strong") — x3 sur tout le score dès que
  le groupe scoré est monochrome (jokers ignorés) était jugé trop fort
  pour sa condition de déclenchement peu restrictive. Retiré plutôt que
  désactivé, sur toute la chaîne, même traitement que Synergie
  ci-dessus : `ModifierId.Puriste` (enum), sa `ModifierDefinition` et
  son entrée dans `ModifierCatalog.All`, son prix dans
  `ModifierPricing`, son abréviation `"PU"` et son icône dans
  `ModifierVisualDefaults`, son `case` de scoring et sa méthode
  `GridManager.ApplyPuriste`, et sa constante
  `ScoringConstants.PuristeMultiplier` — n'apparaît donc plus nulle
  part. Les commentaires qui le citaient comme point de comparaison
  (Monochrome — "stricter than Puriste" —, `IsMonochromeLine`, la liste
  des modifiers xN dans `PlacementResult`/`GameBootstrap`) ont été mis à
  jour pour ne plus le mentionner. Deux tests dédiés supprimés
  (`Puriste_AppliesItsMultiplier_WhenGroupIsMonochromeExcludingJokers`,
  `Puriste_Fires_ForAnAllJokerGroup`) ; deux tests qui le combinaient
  avec Architecte pour vérifier le stacking multiplicatif et le tagging
  par `TriggeringModifier` (`MultipleActiveModifiers_StackTheirMultipliersMultiplicatively`,
  `ScoreEvents_TagEachModifierEventWithItsTriggeringModifierId`) ont été
  réécrits avec d'autres modifiers pour préserver la même couverture :
  le premier utilise maintenant deux copies d'Architecte (prouve le
  stacking sans dépendre d'un second modifier précis) ; le second
  utilise Architecte + Minimaliste (un cas où deux modifiers xN
  différents, de même valeur x2, se déclenchent sur la même pose — donc
  ne peuvent plus être distingués par `Amount` comme avant, distingués
  à la place par l'ordre d'apparition des events, qui suit l'ordre de
  `activeModifiers`).
- **Fix : le tooltip de Repetition affichait un multiplicateur en retard
  d'une pose** (signalé explicitement : "Repitition modifier devrait
  commencer à 1 au lieu de 0", précisé ensuite : "j'obtiens 2 lorsque je
  pose ma 3e répétition, probablement parce qu'on ajoute une itération
  après avoir compté les points et non avant"). Investigation : le score
  RÉELLEMENT appliqué à chaque pose était déjà correct (1re pose de
  suite = x1 (aucun bonus, pas encore de série), 2e = x2, 3e = x3 —
  confirmé par le test existant `Repetition_MultiplierGrowsWithConsecutiveSameShapePlacements`
  et en retraçant `GridManager.PlacePiece` : `_repetitionStreak` est
  bien incrémenté AVANT le calcul du multiplicateur, pas après). Le vrai
  bug était dans `GridManager.RepetitionCurrentMultiplier` — lu par le
  tooltip progressif (`RunManager.GetProgressiveModifierStateText`) —
  dont le commentaire disait déjà qu'il devait prévisualiser "le
  multiplicateur que la PROCHAINE pose appliquerait si elle continue la
  série", mais qui retournait en réalité `_repetitionStreak` tel quel,
  c'est-à-dire ce que la DERNIÈRE pose venait d'appliquer — en retard
  d'une pose par rapport à ce que quelqu'un vérifiant le tooltip juste
  avant de reposer la même forme s'attend à voir (d'où la séquence
  observée x1, x1, x2 au lieu de x1, x2, x3 en consultant le tooltip
  avant chacune des 3 premières poses). Corrigé en `_repetitionStreak +
  1` (toujours ≥ 1 tout seul, plus besoin du floor explicite `< 2 ? 1`).
  Test réécrit et renommé
  (`RepetitionCurrentMultiplier_PreviewsWhatTheNextConsecutivePlacementWouldApply`,
  remplace `..._TracksTheAppliedModifierMultiplier_AndFloorsAtOne` dont
  les assertions verrouillaient l'ancien comportement bugué) pour
  vérifier explicitement la prévisualisation : après la 1re pose (elle-
  même à x1), le tooltip doit déjà annoncer x2 pour la suivante ; après
  la 2e pose (x2 appliqué), il doit annoncer x3.
- **Fix : badges de modifiers qui deviennent progressivement blancs à
  l'usage, et popup de Copieur sur le mauvais badge** (signalé
  explicitement : "J'ai des modifiers qui deviennent progressivement
  plus blanc a force d'être utilisé... Aussi le modifier qui copie un
  autre, le texte de bonus est sur le modifier copié et non la copie
  créé").
  - **Badges qui blanchissent** : `ModifierPanelView.PulseBadge` (le
    flash blanc joué à chaque fois qu'un modifier score) lisait
    `badge.color` comme "couleur de base" à restaurer en fin d'anim —
    mais un modifier qui score PLUSIEURS fois sur une seule pose (ex. un
    bonus par case avec plusieurs cases qualifiées, comme Forteresse/
    Carrefour) déclenche `Pulse(id)` une fois par event, et si la
    précédente coroutine de pulse tournait ENCORE sur le même badge
    (`PulseDuration` = 0.5s, souvent plus long que le délai entre 2
    events de la cascade), la nouvelle coroutine capturait `badge.color`
    en PLEIN MILIEU du lerp précédent (déjà partiellement blanchi) comme
    étant sa propre "couleur de base" — et la restaurait telle quelle à
    la fin, un peu plus blanche qu'avant. Chaque pulse qui chevauche le
    précédent pousse donc la couleur un peu plus vers le blanc,
    PERMANENTMENT, d'où le blanchiment progressif observé au fil des
    parties. Corrigé en stockant la VRAIE couleur de base de chaque
    badge une seule fois à sa création (`_rowBaseColors`, jamais
    relue depuis `.color` ensuite) et en arrêtant explicitement toute
    coroutine de pulse déjà en cours sur ce badge avant d'en démarrer
    une nouvelle (`_rowPulseCoroutines`), pour qu'au plus une seule
    anime la couleur d'un badge à la fois.
  - **Popup de Copieur sur le mauvais badge** : Copieur ("Mimic") ne
    crée pas un modifier distinct — acheter Copieur ajoute simplement
    une DEUXIÈME COPIE du même `ModifierId` que le dernier modifier
    réellement acheté (`RunManager.BuyModifierSlot`). Le même id peut
    donc occuper 2 positions (ou plus) dans `activeModifiers`.
    `ModifierPanelView.GetBadgeTransform(id)` retournait toujours le
    PREMIER badge trouvé avec cet id (son propre commentaire supposait
    à tort "chaque modifier ne peut être actif qu'une fois par run") —
    donc le popup de score de la copie créée par Copieur s'affichait
    systématiquement sur le badge de l'ORIGINAL, jamais sur le sien.
    Corrigé en ajoutant `ScoreEvent.TriggeringModifierIndex` — la
    position exacte du modifier déclencheur dans `activeModifiers`
    (celle que la boucle `GridManager.ApplyPreClearModifiers`/
    `ApplyPostClearModifiers` utilisait déjà pour l'itérer,
    maintenant aussi transmise à `GridManager.TagNewEvents`) — et en
    faisant transiter cet index jusqu'à
    `ModifierPanelView.GetBadgeTransform(id, occurrenceIndex)`, qui
    peut désormais cibler exactement la bonne rangée (les rangées du
    panneau sont construites depuis la MÊME liste `activeModifiers`
    dans le MÊME ordre, donc l'index correspond directement) plutôt que
    toujours la première occurrence, avec un repli sur l'ancien
    comportement (premier match) si l'index ne correspond pas (ex. un
    `Refresh` survenu entre-temps).
  - Nouveau test :
    `ScoreEvents_DuplicateModifierCopies_AreTaggedWithTheirOwnDistinctIndex`
    (`GridManagerModifierTests.cs`) vérifie que 2 copies de Solidarite
    produisent bien 2 events `MultBonus` avec `TriggeringModifierIndex`
    0 et 1 respectivement, et non le même index pour les deux.
- **Fond des cartes du shop remplacé par card_bg_3 teinté plus foncé**
  (demande explicite : "Pour le background des ''cartes'' dans le shop
  j'aimerais qu'on utilise Assets/Resources/Colorful_UI/colorful/
  sprites/gameUI/card_bg_3.png teinté en plus foncé") — les cartes de
  modifier et d'upgrade du shop (`ShopView.BuildModifierCard`/
  `BuildUpgradeCard`) utilisaient un simple panneau de couleur plate
  (`UIFactory.CreatePanel(..., UITheme.PanelLight)`), remplacé par
  `UIFactory.CreateSlicedImage(..., UISprites.CardBackground)` (le
  sprite 9-slice `card_bg_3`, même art déjà utilisé pour le fond des
  emplacements de main — voir `HandView`) avec `card.color =
  UITheme.Panel` en teinte multiplicative — `Panel` (#614363) étant
  déjà la variante plus foncée de `PanelLight` (#5f699c) dans la
  palette existante, pas besoin d'inventer une nouvelle couleur.
  `UISprites.HandSlotBackground` renommé en `UISprites.CardBackground`
  (même sprite `card_bg_3`, maintenant partagé entre la main et le
  shop plutôt que nommé pour un seul de ses deux usages) et ses 2
  usages dans `HandView.cs` mis à jour en conséquence.
- **Baseline de pointage en bullet points + rappel Tab pour le deck**
  (demande explicite : "Dans la section rouge du screenshot, à droite
  de l'écran j'aimerais un texte bullet point avec la baseline du
  pointage" + "Il faut une mention tab to open piece deck ou quelque
  chose du genre quelque part dans l'écran ET dans le shop"). Ajouté
  dans l'espace vide sous le readout Lueur (`HudView.BuildScoringBaseline`,
  statique, construit une seule fois — ces valeurs ne changent jamais en
  cours de run) : groupe (progressif : 1re case 1 pt, 2e 2 pts, 3e
  3 pts...), clear de ligne/colonne (3 pts/case), case dorée (+18 pts),
  et un rappel "Tab: view piece deck". Le même rappel Tab est aussi
  ajouté dans `ShopView` (coin bas-gauche, sous le bouton Reroll) —
  la vue du deck reste accessible via Tab même par-dessus le shop
  (aucun garde d'état dans `GameBootstrap.Update`), donc l'overlay
  du shop avait besoin de son propre rappel plutôt que de compter sur
  celui de l'écran principal, invisible une fois le shop ouvert
  par-dessus. Texte passé par `DescriptionTextFormatter.Colorize`
  (chaque ligne colorée séparément puis rejointes par "\n", plutôt que
  tout le bloc multi-lignes d'un coup, pour éviter que le caractère de
  saut de ligne ne se retrouve collé à un mot et casse la
  correspondance exacte "pts" que le formatter cherche).
- **Texte de statut "Select or drag a piece onto the grid." : pulse
  lent + taille augmentée** (demande explicite : "j'aimerais qu'il
  pulse lentement et qu'il soit légèrement plus gros") — taille de
  police 16 → 19, et une oscillation continue d'échelle en sinusoïde
  (±5%, période ~4s, `GameBootstrap.PulseStatusText`) plutôt qu'un
  flash ponctuel comme `ModifierPanelView.Pulse` (qui réagit à un
  événement précis, pas adapté à un effet permanent). Le texte de
  statut affiche plusieurs messages différents selon le contexte
  (pièce sélectionnée, placement invalide, début de manche...) — le
  pulse ne devait viser QUE ce message d'attente par défaut, pas les
  autres (un pulse constant sur "Invalid placement there." aurait
  nui à sa lisibilité). Toutes les affectations directes de
  `_statusText.text` remplacées par un nouveau point d'entrée unique,
  `GameBootstrap.SetStatusText(text)`, qui démarre le pulse quand le
  texte est exactement le message d'attente par défaut (extrait dans
  la constante `IdleStatusMessage`, pour comparer par référence de
  contenu plutôt que dupliquer le literal à 6 endroits) et l'arrête
  (en réinitialisant l'échelle à 1) pour tout autre message.
- **Refonte graphique de la grille et des tuiles** (demande explicite :
  "une empty tile ressemble a card_bg_3.png... j'aimerais une petite
  margin entre chaque tuile... les 4 types de tuiles deviennent rouge,
  bleu, vert et jaune... le preview de chaque tuile est card_bg_3.png
  teinté de la couleur correspondante").
  - **Nouveau sprite partagé** : `VisualDefaults.TileSprite` charge le
    même art `card_bg_3` déjà utilisé pour les emplacements de main et
    les cartes du shop (chargé séparément ici plutôt que référencé
    depuis `Presentation.UISprites.CardBackground`, puisque `Data` ne
    doit pas dépendre de `Presentation`) — 9-sliced (`spriteBorder`
    14px déjà configuré sur l'asset). Utilisé par `GridCellView.ApplyState`
    pour une case vide (couleur naturelle non teintée, blanc) ET une
    case remplie (teintée avec la couleur de la pièce), et par
    `ShapePreviewFactory.Build` pour chaque case REMPLIE d'un preview
    de pièce (main, fantôme de drag, lignes de draft/deck/tile-choice,
    badges de modifier par couleur) — un seul point d'entrée partagé
    par toute case "remplie" affichée n'importe où dans le jeu, comme
    le documentait déjà le commentaire de la factory ("same look as a
    filled grid cell"). L'ancien overlay `FillTileSprite` (bordure/
    bevel neutre par-dessus le flat fill) n'est plus utilisé que si
    `TileSprite` échoue à charger — son rôle ("donner un look de bloc
    distinct") est maintenant rempli par la bordure de la carte
    elle-même. Golden/Locked restent inchangés (hors du périmètre de
    la demande).
  - **Marge entre les tuiles** : `GridView`'s `spacing` de la
    `GridLayoutGroup` passé de 3f à 6f — à peine visible en tant que
    marge à l'ancienne valeur maintenant que chaque case a sa propre
    forme de carte au lieu d'un carré de couleur plate collé à ses
    voisins. `Background.type` mis à `Image.Type.Sliced` à la création
    de chaque cellule (`GridView.CreateCell`) pour que la bordure
    arrondie du sprite reste nette plutôt que d'être étirée.
  - **4 couleurs de pièce → rouge/bleu/vert/jaune** :
    `VisualDefaults.ColorMap` change de valeurs RGB (l'ancienne palette
    8-couleurs du jeu → `#e74c3c`/`#3498db`/`#2ecc71`/`#f1c40f`), et
    `ColorNames` change en conséquence ("Red"/"Blue"/"Green"/"Yellow")
    pour que le texte affiché (tooltips, statut de pose) corresponde à
    ce qui est réellement montré. Les identifiants internes de l'enum
    `PieceColor` (Coral/Teal/Violet/Lime) restent INCHANGÉS — les
    renommer aurait fait onduler le changement à travers ~100 ids de
    modifiers (`DevotionCoral`, `EclatTeal`, ...) pour un changement
    purement cosmétique ; seules leur couleur rendue et leur nom
    affiché changent. Correspondance choisie par la teinte la plus
    proche de chaque ancienne couleur (Coral orangé → Red, Teal bleuté
    → Blue, Lime verdâtre → Green), Violet restant seul → Yellow par
    élimination. Joker garde sa propre teinte ardoise neutre
    (`#5f699c`, déjà utilisée pour le chrome de l'UI) pour son
    caractère "wildcard" délibérément distinct des 4 couleurs vives.
    Icônes daltonisme (`VisualDefaults.IconMap`, `Icons/Coral` etc.)
    non touchées — hors du périmètre de la demande, qui portait sur la
    couleur de fond des tuiles, pas sur ces pictogrammes séparés.
- **Suite immédiate : les icônes daltonisme par couleur, finalement
  retirées** (demande explicite : "pour les filled piece tile je veux
  seulement card_bg_3.png teinté par la bonne couleur pour remplacer
  les icons qui se trouvent dans ce folder Assets/Resources/Icons") —
  revient sur le "hors du périmètre" de l'entrée précédente : le badge
  daltonisme (`_badgeColorIcon` dans `GridCellView`/`GridView`, et son
  équivalent dans `ShapePreviewFactory.Build`) qui se superposait au
  centre de chaque tuile remplie (chargé depuis `Icons/Coral.png`,
  `Teal.png`, `Violet.png`, `Lime.png`, `Joker.png` via
  `VisualDefaults.IconMap`/`GetColorIcon`) est entièrement retiré — la
  carte teintée `TileSprite` est désormais la SEULE façon de reconnaître
  la couleur d'une tuile remplie. `VisualDefaults.IconMap`/`GetColorIcon`
  supprimés ; `GridCellView.Init` perd son paramètre `badgeColorIcon` ;
  `SetHoverTint` perd son paramètre `previewColor` (qui ne servait plus
  qu'à afficher cette icône en aperçu de survol — le tinte vert/rouge
  de validité reste l'unique retour visuel au survol, la couleur réelle
  de la pièce n'apparaissant qu'une fois posée) ; les 5 fichiers PNG
  devenus orphelins supprimés du dépôt (`GoldenTile.png`/`LockedTile.png`/
  le dossier `Modifiers` non touchés, hors périmètre — états de case
  distincts, pas des icônes de couleur de pièce).
- **Suite : les noms/descriptions de modifiers qui citaient encore
  Coral/Teal/Violet/Lime** (demande explicite : "Dans les upgrades et
  modifiers il faut changer les mots pour remplacer Coral par Red,
  idem pour les autres") — `VisualDefaults.GetColorName` retournait
  déjà "Red"/"Blue"/"Yellow"/"Green" depuis le commit précédent, mais
  9 `ModifierDefinition` en dur dans leur propre texte (Name et/ou
  Description) échappaient à cette table : `Complementaire`
  ("touches a complementary color pair (Coral/Violet or Teal/Lime)"
  → "(Red/Yellow or Blue/Green)", en vérifiant contre la vraie logique
  de paires dans `GridManager.ComplementaryPairs` : (Coral,Violet) et
  (Teal,Lime)) ; les 4 Devotion ("Coral/Teal/Violet/Lime Devotion",
  "...placing a Coral/Teal/Violet/Lime piece" → "Red/Blue/Yellow/Green
  Devotion" etc.) ; les 4 Éclat (même chose, "...Glow"). Aucune
  description d'upgrade (`Assets/Scripts/Core/Upgrades/`) ne citait de
  nom de couleur en dur — rien à changer là. Les identifiants internes
  (`ModifierId.DevotionCoral`, `EclatTeal`, etc.) restent inchangés,
  même raisonnement que pour l'enum `PieceColor` lui-même.
- **Question du joueur : qu'est-ce qui a été fait pour Joker ?** — rien
  de changé côté couleur : Joker garde sa teinte ardoise d'origine
  (`#5f699c`, toujours dans `VisualDefaults.ColorMap`, voir la décision
  "4 couleurs de pièce → rouge/bleu/vert/jaune" plus haut), délibérément
  distincte des 4 couleurs vives pour son caractère "wildcard". Son
  icône daltonisme (`Icons/Joker.png`) a bien été supprimée, mais dans
  le même geste que les 4 autres (Coral/Teal/Violet/Lime) — la carte
  teintée est désormais la seule façon de reconnaître N'IMPORTE quelle
  couleur de tuile remplie, Joker inclus, pas un traitement spécifique
  à Joker.
- **Total de Lueur déplacé sous le texte de statut, agrandi, pulse à
  chaque augmentation** (demande explicite : "j'aimerais qu'il soit
  sous le texte Drag or click, qu'il soit un peu plus gros et qu'il
  pulse chaque fois qu'il augmente. N'oublie pas que les texte
  d'incrémentation se dirige vers son nouvel emplacement, pas
  l'ancien") — `HudView`'s readout Lueur passe du coin haut-droit (taille
  18, ancré à droite) à centré juste sous le texte de statut de
  `GameBootstrap` ("Select or drag a piece onto the grid.", ancré à
  y=-80, 26px de haut — position documentée en dur dans la nouvelle
  constante `HudView.LueurLabelY`, même précédent de "constante
  documentée référençant un nombre magique d'une autre classe" que
  `BarHeight`), taille 22, centré. Le bloc de baseline de pointage
  (`BuildScoringBaseline`) remonte prendre l'ancienne place du Lueur
  (juste sous la barre du haut) pour ne pas laisser un trou vide.
  `HudView.SetLueur` compare la nouvelle valeur à la dernière connue
  (`_lastLueur`) et déclenche un pulse d'échelle (1 → x1.3 → 1, 0.25s)
  à chaque VRAIE augmentation — y compris chaque étape intermédiaire du
  rattrapage progressif (un groupe de Lueur à la fois), pas seulement
  la valeur finale — jamais sur une baisse (dépense en shop) ni une
  valeur inchangée. Pulse arrêté explicitement avant d'en redémarrer un
  si une coroutine tournait déjà (même précaution défensive que le fix
  du blanchiment des badges de modifier). Comme `LueurLabelTransform`
  (la cible des popups volants "+N" vers Lueur, dans
  `GameBootstrap.PlayPlacementSequence`) retourne toujours le
  RectTransform ACTUEL de ce même label, aucun changement séparé n'était
  nécessaire pour que ces popups visent le nouvel emplacement — ils le
  font automatiquement dès que le label lui-même a été repositionné.
- **Ajout d'une mention sur comment gagner/dépenser la Lueur** (demande
  explicite : "Il manque aussi une mention sur comment on gagne des
  points de lueur et à quoi ça sert") — 2 nouveaux bullets dans le même
  bloc `HudView.BuildScoringBaseline` : "Line/column clear: +2 Lueur
  per distinct color in it" (la vraie règle de base, voir
  `EconomyConstants.LueurPerColorGroup` — 2 Lueur par couleur non-Joker
  distincte dans la ligne/colonne clearée, JAMAIS par run contigu, donc
  une ligne monochrome = 2 Lueur, une ligne touchant les 4 couleurs =
  8 Lueur, ce qui récompense le mélange de couleurs plutôt que le
  monochrome contrairement au score classique) et "Lueur: spend it in
  the shop on modifiers/upgrades" (à quoi ça sert). Bloc élargi
  (260x160 → 280x200) pour les 2 lignes en plus.
- **Nouvelle couleur pour Joker** (demande explicite : "il se blend
  vraiment trop avec un fond gris, peux être noir ou une autre couleur
  vraiment éloigné des autres") — explication du blend : la teinte
  d'origine de Joker (#5f699c) est très exactement le même hex que
  `UITheme.PanelLight`/`ButtonIdle`, la couleur de chrome utilisée pour
  quasi tous les panneaux/boutons gris-violet de l'UI, donc une tuile
  Joker se fondait presque littéralement dans n'importe quel fond gris
  de l'interface derrière elle. Changée pour un quasi-noir (`#1b1b1b`)
  — distinct en teinte ET en luminosité des 4 couleurs vives, de tous
  les gris/violets de l'ancienne palette v1, et (contrairement à un
  blanc/très clair qui aurait semblé) de la couleur naturelle pâle,
  presque blanche, de `TileSprite` pour une case vide — un Joker trop
  clair se serait confondu avec "case vide" plutôt que de lire comme
  "wildcard".
- **Suite : le noir ne fonctionnait pas mieux, essai d'une 3e couleur**
  (demande explicite : "Essaye une autre couleur, finalement le noir
  ne fonctionne pas mieux") — le quasi-noir se fondait presque aussi
  mal que l'ancienne teinte ardoise, vu la quantité de chrome/contours
  sombres déjà présents un peu partout dans l'UI (fond `UITheme.
  Background` #372e4d, contours noirs sur presque tous les badges).
  Changé pour un violet vif (`#9b59b6`) — la seule teinte primaire/
  secondaire qu'aucune des 4 couleurs de pièce (rouge/jaune/vert/bleu)
  ni les violets ternes de l'ancienne palette v1 (#372e4d/#614363/
  #5f699c, tous bien plus sombres/désaturés) n'approche, et surtout,
  contrairement au noir ou au blanc, une couleur qu'aucun fond sombre
  de l'UI ni la carte pâle d'une case vide ne pourraient jamais
  confondre avec du "neutre".
- **Placement plus permissif : accroche vers l'emplacement valide le
  plus proche** (demande explicite, avec screenshot : "je suis
  tellement proche de pouvoir le déposer, il faudrait être plus
  permissif sur l'emplacement du curseur et que si le joueur est
  proche de pouvoir déposer, on le lui propose") — jusqu'ici,
  `GridView.GetPlacementOrigin` centrait la pièce EXACTEMENT sur la
  case survolée (décalée de la moitié de sa boîte englobante) et
  s'arrêtait là : si cet emplacement précis ne convenait pas (case
  occupée/verrouillée sur son chemin, ou bord de grille), tout
  l'aperçu (et le clic/drop qui suit) restait invalide même si UNE
  case de décalage suffisait à le faire rentrer. Ajout d'un repli :
  quand l'emplacement centré sur le curseur ne convient pas,
  `FindNearestValidOrigin` cherche dans un rayon de 2 cases autour
  (distance euclidienne, jusqu'à ~2.8 cases en diagonale) le point le
  plus proche où la pièce rentre réellement, et l'utilise à la place —
  sinon (rien de valide dans ce rayon), retombe sur l'ancien
  comportement (aperçu rouge "ne rentre pas ici"). Un seul point de
  changement : `GetPlacementOrigin` est déjà appelée à l'identique par
  l'aperçu au survol ET par le clic/drop de placement (comme le disait
  déjà son commentaire — "so what's previewed is exactly what gets
  placed"), donc l'aperçu (vert/rouge, pulse du groupe prévisualisé) et
  le placement réel restent automatiquement synchronisés sans logique
  dupliquée.
- **Fix : le survol/clic des boutons du shop n'affichait aucune nuance
  visuelle** (demande explicite : "ajoute une nuance visuelle pour le
  hover et le click (ou pressed) pour les boutons") — en creusant, ce
  n'était pas un manque, c'était un bug déjà présent dans
  `UIFactory.FinishButton` (l'infra PARTAGÉE par tous les boutons du
  jeu, pas seulement ceux du shop) : `highlightedColor` valait
  `(1.15,1.15,1.15)`, cherchant à ÉCLAIRCIR au survol — mais un canal
  de couleur d'un `Image` UI non-HDR ne peut pas dépasser 1, et tous
  les boutons habillés d'un sprite (Buy/Reroll/Leave du shop, et en
  fait la quasi-totalité des boutons du jeu) partent d'une teinte
  blanche pure (`Color.white`, voir `CreateSlicedImage`) — 1.15×1
  se re-clampait donc exactement à blanc, sans AUCUN changement visible
  au survol. Seul `pressedColor` (0.85, un assombrissement) avait un
  effet, et assez léger. Corrigé en faisant plutôt ASSOMBRIR les deux
  états depuis la teinte normale (`highlightedColor` → 0.88,
  `pressedColor` → 0.7, plus prononcé pour rester distinct du survol)
  — visible sur n'importe quelle teinte de base, jamais de clipping
  possible puisqu'on ne dépasse plus jamais 1. Un seul point de
  correction (`UIFactory.FinishButton`) bénéficie à tous les boutons du
  jeu, le shop étant juste l'endroit où le problème avait été
  remarqué.
- **Texte des boutons 50% plus gros, partout** (demande explicite :
  "Le texte sur tous les bouton peut être 50% plus gros") — même
  `UIFactory.FinishButton` (point de passage unique pour les ~15
  endroits du jeu qui créent un bouton) multiplie maintenant le
  `fontSize` reçu par 1.5 (`Mathf.RoundToInt`) avant de construire le
  label, plutôt que de modifier chacun de ces ~15 appels un par un —
  reste proportionnel si un futur appel demande un bouton plus petit/
  grand qu'un autre. Aucune taille de bouton (largeur/hauteur) n'a été
  changée ; le `Text` reste en `HorizontalWrapMode.Wrap` +
  `VerticalWrapMode.Overflow` (déjà le cas dans `CreateText`), donc un
  label plus long à 1.5x se met à la ligne ou déborde proprement plutôt
  que d'être tronqué — vérifié que tous les boutons existants ont une
  marge confortable (le plus serré, les boutons "Buy (N)" du shop à
  36px de haut, passe de 14 à 21pt, encore large marge).
- **Compteur de Lueur 2x plus gros** (demande explicite : "Le compteur
  de lueur devrait être 2x plus gros") — `HudView`'s `_lueurLabel`
  passe de taille 22 (déjà doublée depuis 18 dans une demande
  précédente) à 44, boîte élargie (300x30 → 450x48). Le rectangle
  entre le texte de statut (bas à y=-106) et le sommet de la grille
  (y≈-163, calculé depuis `8×GridCellSize + 7×spacing = 474`, centré
  sur un canvas de 800 de haut) ne laisse que ~83px de marge — l'écart
  entre le texte de statut et le Lueur resserré de 10 à 2px pour que la
  boîte de 48px de haut ne morde pas sur le plateau (marge restante
  ~7px). Le pulse déclenché à chaque augmentation (voir décision
  précédente) reste un facteur d'échelle multiplicatif (x1.3), donc
  fonctionne identiquement peu importe la taille de base du texte.
- **Slots de la main assombris + sélection sans "grey out" du preview**
  (demande explicite : "Les slots non sélectionné sont difficile a voir
  leur pièce, met les plus foncé. Idem pour lorsqu'ils sont sélectionné.
  J'aimerais qu'on grey out pas le preview dans la slot lorsqu'elle est
  sélectionné") — `HandView.UpdateSelectionVisuals` teintait un slot
  occupé-mais-pas-sélectionné en `UITheme.ButtonIdle` (#5f699c) et un
  slot sélectionné en `UITheme.ButtonSelected` (#65aed6), deux teintes
  toutes deux plus CLAIRES que le fond `UITheme.Panel` (#614363) des
  slots vides, et assez proches en teinte de la couleur Blue des pièces
  (#3498db) pour qu'une pièce bleue s'y fonde presque (voir la capture
  envoyée). Les trois états (vide / occupé / sélectionné) utilisent
  maintenant tous le même fond assombri `UITheme.Panel`. Séparément, la
  sélection était indiquée par un `selectionOverlay` — un film
  translucide (55% alpha) couvrant tout le slot, PAR-DESSUS le preview
  de la pièce (choix délibéré d'une itération précédente : une teinte
  seulement sur le fond, derrière le preview, passait inaperçue une
  fois le slot rempli par les couleurs de la pièce) — ce qui grisait
  justement le preview au moment où le joueur sélectionne sa pièce.
  D'abord remplacé par un cadre (même sprite 9-sliced avec
  `fillCenter = false`, ne dessinant que la bordure sliced et laissant
  le centre — là où vit le preview — transparent), puis ce cadre a lui
  aussi été retiré sur demande explicite suivante ("j'aime pas le
  cadre de sélection, peux-tu le retirer et juste mettre légèrement
  plus clair") : `_selectionOverlays` et le GameObject `SelectionOverlay`
  sont supprimés entièrement, et la sélection est maintenant indiquée
  par le fond du slot lui-même, légèrement éclairci
  (`Color.Lerp(UITheme.Panel, Color.white, 0.25f)`) au lieu du ton
  `UITheme.Panel` de base — aucun élément séparé dessiné par-dessus le
  preview, donc plus aucun risque de le griser, quelle que soit la
  forme de l'indicateur.
- **Pointage des modifiers par ordre d'index, réorganisable** (demande
  explicite : "j'aimerais que leur pointage se fasse par ordre d'index.
  Le premier acheté est le premier index et ainsi de suite. Par contre
  je veux qu'on puisse les réorganiser avec un drag and drop OU avec un
  tap (tap 2 modifiers pour les inter changer de position). L'ordre est
  important parce que le joueur va vouloir mettre les x après les +
  pour maximiser les points. Il va falloir les numéroter visuellement
  aussi" — puis, en clarification suite à une question sur les 7
  modifiers "+Mult" existants : "Ce que je veux dire c'est que si le
  joueur a 3 modifiers qui donne du mult (x2, +2, +5) l'ordre dans
  lequel le joueur les place va changer le calcul... 1(par défaut) x2
  +2 +5 est moins grand que 1(par défaut) +2 +5 x2 puisque chaque
  calcule est fait de gauche à droite et non selon la priorité des
  opérations PEDMAS"). Un changement bien plus profond qu'il n'y
  paraît : avant cette demande, `PlacementResult.Mult` combinait tous
  les modifiers `+Mult` dans un total sommé (`AdditiveMultBonus`/
  `ProgressiveAdditiveMult`) et tous les modifiers `xN` dans un total
  multiplié (`ModifierMultiplier`/`ComboMultiplier`/
  `ProgressiveMultiplier`), puis combinait les deux `(1 + somme) *
  produit` — une somme et un produit sont chacun commutatifs, donc ce
  calcul était mathématiquement INDÉPENDANT de l'ordre des modifiers
  actifs, peu importe comment le joueur les arrangeait. Pour que
  l'ordre compte vraiment, `PlacementResult.Mult` calcule maintenant un
  total UNIQUE, en partant de 1, en appliquant chaque modifier de Mult
  strictement de gauche à droite selon sa position dans
  `RunManager.ActiveModifiers` (un `+N Mult` additionne, un `xN`
  multiplie) — exactement l'exemple donné par le joueur.
  Heureusement, chaque `ScoreEvent` de type `ModifierMultiplier`/
  `MultBonus` portait déjà son propre `TriggeringModifierIndex` (la
  position exacte du modifier qui l'a produit dans la liste — ajouté
  dans une tâche antérieure pour que les popups de score sachent sur
  quel badge s'ancrer quand Copieur duplique un modifier), donc au lieu
  de réécrire tout le pipeline de scoring, `Mult` trie simplement les
  événements de Mult de ce placement par `TriggeringModifierIndex` et
  les replie un par un. Deux ajustements pour que CHAQUE modifier de
  Mult porte bien son propre index : "Combo" (`GridManager.
  ComputeComboMultiplier`) n'émettait auparavant AUCUN `ScoreEvent` (son
  facteur x2 était appliqué directement à la toute fin, hors-liste) —
  il en émet maintenant un, comme tous les autres ; et les 3 bonus
  résolus après-coup dans `RunManager` (Slot Loyalty, Cartes
  Enchantées, Experience — qui ont besoin d'état que GridManager ne
  connaît pas, comme le contenu du deck) ne stampaient jamais
  `TriggeringModifierIndex` sur leur propre événement (un bug pré-
  existant, invisible tant que l'ordre ne comptait pas) — corrigé en
  leur passant l'index réel du modifier dans `_activeModifiers`.
  Densité gagne aussi son `PreciseAmount` (comme Cartes Enchantées/
  Experience déjà) pour ne pas perdre sa précision flottante en
  passant par le nouveau pli d'événements plutôt que par
  `ProgressiveMultiplier` directement. Les anciens champs agrégés
  (`AdditiveMultBonus`, `ModifierMultiplier`, `ComboMultiplier`,
  `ProgressiveMultiplier`, `ProgressiveAdditiveMult`) restent calculés
  exactement comme avant (toujours lus par la suite de tests existante
  et par le tooltip progressif) — seul `Mult` ne s'appuie plus dessus.
  Côté animation (`GameBootstrap.PlayPlacementSequence`), les 3
  rattrapages séparés (pool additif, produit des `xN`, Combo) sont
  remplacés par UN seul passage ordonné qui flashe le popup et applique
  le bond de score de chaque modifier de Mult un par un, dans le même
  ordre que le calcul réel — Combo garde son callout central "COMBO
  xN" distinct, mais n'a plus son propre rattrapage de score séparé,
  vu qu'il n'est plus qu'un `ModifierMultiplier` de plus dans la boucle
  unifiée.
  Réorganisation : `RunManager.SwapModifiers(a, b)` (échange 2
  positions — le geste "tap 2 modifiers") et `RunManager.
  MoveModifier(from, to)` (réinsertion avec décalage — le geste drag-
  and-drop) mutent directement `_activeModifiers`. Côté
  `ModifierPanelView`, chaque badge affiche maintenant son numéro de
  position (coin supérieur gauche, sur demande explicite : "il va
  falloir les numéroter visuellement aussi") et un nouveau
  `ModifierBadgeDragHandler` (même patron que `HandSlotDragHandler`)
  route tap et drag vers le panneau : un premier tap arme un badge (le
  même langage visuel qu'une slot de main sélectionnée — légèrement
  éclairci, jamais un cadre, sur la demande explicite précédente
  rejetant les cadres de sélection), un second tap sur un AUTRE badge
  déclenche l'échange puis désarme ; un drag relâché sur un autre badge
  déclenche le déplacement. Le panneau se bloque
  (`ModifierPanelView.SetInteractable(false)`) pendant l'animation de
  score, même principe que `HandView.SetInteractable`, pour qu'un
  réarrangement ne vienne pas reconstruire les badges alors que la
  séquence de score est justement en train de lire leurs positions
  (`GetBadgeTransform`/`Pulse`).
- **Pointage du groupe en ordre de lecture** (demande explicite : "Il y
  a un drôle d'ordre de pointage des tuiles j'ai l'impression qu'on
  passe au travers des pièces mais j'aimerais qu'on le fasse pas ordre
  de lecture (gauche à droite en partant d'en haut)") — `GridManager.
  FloodFillGroup` (qui calcule le groupe connecté re-scoré à chaque
  pose, voir la scoring progressive N-ième-cellule de `PlacePiece`)
  utilise une pile (DFS) : l'ordre de visite zigzague à travers la
  forme plutôt que de la balayer proprement, exactement le symptôme
  rapporté. Un `.Sort()` est ajouté juste avant le `return` de
  `FloodFillGroup` — le seul point de passage commun à `FindConnectedGroup`
  (une vraie pose) ET `PreviewGroup` (le survol) — qui trie les cellules
  du groupe en ordre de lecture réel : y décroissant d'abord (le HAUT de
  l'écran — voir `GridView.Build`, où y augmente vers le haut), puis x
  croissant (gauche à droite) à l'intérieur d'une même rangée. Purement
  cosmétique : le bonus de groupe est une somme des mêmes valeurs
  (1..N × GroupBonusPerCell) peu importe quelle cellule précise reçoit
  quelle valeur, et chaque bonus de modifier par-cellule qui parcourt
  `groupCells` fait de même — donc le score total d'une pose ne change
  jamais, seul l'ordre d'affichage (et donc l'ordre du pop-up/pulse
  progressif dans `GameBootstrap`) change. Un nouveau test
  (`PlacePiece_GroupScoreEvents_FollowReadingOrder_TopRowFirstThenLeftToRight`)
  construit un groupe en zigzag délibérément terminé par le coin
  supérieur-droit (pour que le DFS parte du MAUVAIS bout) et vérifie
  que l'ordre final est bien le tri explicite, pas un hasard de
  traversée.
- **Passe de curation : famille Forme (20 -> 6 modifiers), sur demande
  explicite** — question ouverte "que me propose tu pour faire passer
  le jeu à un state supérieur ?", réponse honnête : ~40% du catalogue
  (36 sur ~93 modifiers) appartenait à des "familles" répétant le même
  mécanisme avec une variable différente, et le pire cas de loin était
  la famille Forme (10 formes précises × 2 versions Specialist/Glow =
  20 modifiers quasi-identiques pour un axe assez mineur comparé à la
  couleur), qui diluait le pool du shop (`RunManager.RollModifierSlot`
  exclut déjà les modifiers possédés — avec 20 quasi-clones, un reroll
  avait une grosse chance de proposer "encore un autre spécialiste de
  forme"). Confirmé par le joueur : "Oui, 20 -> 6 par taille". Les 10
  `ModifierId.FormeX` (xN si la pièce posée a EXACTEMENT cette forme)
  et leurs 10 `FormeXPoints` ("+pts" équivalent) sont retirés, remplacés
  par 3 paliers de TAILLE (nombre de cellules de la pièce plutôt que sa
  forme précise) × 2 mécaniques : `FormatPetitSpecialiste`/`FormatPetitGlow`
  (<=2 cellules : Single, Domino H/V), `FormatMoyenSpecialiste`/
  `FormatMoyenGlow` (exactement 3 : les 3 Trominos), `FormatGrandSpecialiste`/
  `FormatGrandGlow` (>=4 cellules : Carré, L/T/S-Tétromino) — mêmes
  valeurs `ScoringConstants.FormeSpecialistMultiplier`/
  `FormeGlowBonusPerCell` (x2 / +4pts) que les 20 modifiers remplacés,
  donc une pure réduction du nombre de modifiers, pas un rééquilibrage
  numérique cité comme limite honnête ("je ne peux pas vérifier
  l'équilibrage numérique sans playtester — je n'ai pas d'environnement
  Unity pour jouer réellement"). Seule exception délibérée : le PRIX
  (`ModifierPricing`) est ajusté à la hausse par rapport aux anciens
  modifiers par-forme (5/4 -> 6-7/5-6) parce qu'un palier de taille
  couvre 3-4 formes sur 10 à la fois et déclenche donc 3-4x plus
  souvent — un fait structurel calculable (pas un jugement subjectif de
  puissance), aligné sur le tarif de Devotion/Éclat qui déclenchent à
  fréquence comparable (~1 pose sur 4). `GridManager.
  ApplyShapeSpecialistMultiplier`/`ApplyShapeGlow` (comparaison de
  `ShapeId` exact) deviennent `ApplyFormatSpecialistMultiplier`/
  `ApplyFormatGlow` (comparaison d'une plage `[minCells, maxCells]` sur
  `shape.Cells.Count`), réutilisés par les 3 paliers au lieu d'une
  fonction par forme. Aucun aperçu de silhouette pour ces nouveaux
  badges (`ModifierVisualDefaults.GetSpecialistShape`, qui montrait la
  forme ciblée, est supprimé avec son seul appelant dans
  `ModifierBadgeFactory` — un palier de taille couvre plusieurs formes,
  aucune silhouette unique ne le représenterait honnêtement) : ils
  retombent sur l'abréviation à 2 lettres (F1/F2/F3, G1/G2/G3).
- **CI minimale : compiler le projet + tests EditMode à chaque push**
  (demande explicite : "j'aimerais qu'on assess la dette technique" ->
  "Fait celui que tu trouve le plus important") — l'évaluation a fait
  ressortir un risque plus grave que la taille de `GridManager.cs` :
  zéro vérification automatisée du code Presentation, jamais. Le
  `.asmdef` des tests (`Assets/Scripts/Tests/EditMode/
  Contigu.Tests.EditMode.asmdef`) ne référence QUE `Contigu.Core` —
  tout `Assets/Scripts/Presentation/*.cs` (~4700 lignes, 27 fichiers,
  0 test) n'a jamais été compilé par Unity pendant toute cette session ;
  le seul filet a été un compteur d'accolades/parenthèses en Python
  (voir les tâches précédentes), qui détecte un déséquilibre brut mais
  aucune vraie erreur de type, de signature ou de `using` manquant.
  `.github/workflows/unity-ci.yml` ajouté : `game-ci/unity-test-runner`
  fait tourner la suite EditMode sur chaque push/PR vers `main` — Unity
  doit compiler AVEC SUCCÈS les 3 assemblies (Core/Data/Presentation)
  avant de pouvoir exécuter le moindre test, donc un échec de
  compilation dans Presentation fait maintenant échouer la CI bruyamment
  au lieu de dormir silencieusement dans le repo. Version Unity
  (2022.3.62f3) lue depuis `ProjectSettings/ProjectVersion.txt` pour que
  le workflow matche exactement l'éditeur du projet.

  Mise en route mouvementée, entièrement côté compte Unity du joueur
  (rien de tout ça n'était un problème de code) : mot de passe absent
  (compte connecté par SSO, sans mot de passe à donner à la CI) ->
  mot de passe ajouté, mais siège Unity Personal jamais réellement
  activé côté serveur (RESTRICTED_SEAT) -> activation manuelle via
  Unity Hub -> nouvelle tentative où même le mot de passe n'était plus
  accepté (avait changé entre-temps) -> remis à jour -> **premier run
  réel : compile tout le projet ET exécute les 318 tests EditMode avec
  succès**. Au passage, ce tout premier run a immédiatement justifié
  la démarche en trouvant 2 bugs pré-existants dans les tests
  eux-mêmes, invisibles depuis toujours faute d'avoir jamais tourné
  (voir l'entrée suivante). Dernier accroc, cette fois un vrai défaut
  du workflow : `game-ci/unity-test-runner` poste son propre check run
  "Test Results" via l'API GitHub après les tests, ce qui exige la
  permission `checks: write` — absente du `GITHUB_TOKEN` par défaut de
  ce repo, donc le tout premier run à 318/318 passants s'est quand même
  affiché comme échoué (403 Resource not accessible by integration).
  Corrigé en ajoutant un bloc `permissions: { contents: read, checks:
  write }` explicite au workflow.

- **2 bugs de tests pré-existants trouvés au premier run réel de la
  CI** — invisibles jusqu'ici faute d'avoir jamais compilé/exécuté la
  suite EditMode (voir l'entrée CI ci-dessus). `GridManagerModifierTests.
  TotalScore_UsesTheTrueFractionalMult_InsteadOfFlooringItBeforeMultiplyingByChips`
  attendait `Chips == 2` pour un groupe de 2 cellules alors que le
  scoring de groupe est progressif partout ailleurs dans la suite
  (1ère cellule=1pt, 2e=2pts, donc 1+2=3, pas 2) — mauvaise valeur
  attendue dans le test, corrigée à 3 (et `TotalScore` à 7 en
  conséquence). `RunManagerTests.
  PlacePiece_KamikazeTrait_NeverDestroysThisPlacementsOwnCells`
  codait en dur les cellules d'atterrissage de la pièce comme si elle
  était toujours posée à l'horizontale, alors que chaque pièce en main
  tire une rotation initiale ALÉATOIRE (`DeckManager.RandomRotation`)
  — ne tenait que pour 2 des 4 rotations possibles d'un domino, donc
  flaky selon la graine ; corrigé en calculant la vraie forme tournée,
  même patron que les autres tests de ce fichier utilisant
  `ChurnUntilHandMatches`. Les 318 tests EditMode passent maintenant
  sur la CI.
- **Dette technique #1 : les deux gros switch de `GridManager.cs`
  remplacés par des dictionnaires de dispatch** (demande explicite :
  "j'aimerais qu'on assess la dette technique" -> "Fait celui que tu
  trouve le plus important" -> "Dès que tu as terminé on passe à la
  dette technique", repris juste après la CI ci-dessus). L'audit avait
  identifié `ApplyPreClearModifiers` (56 cases, ~240 lignes) et
  `ApplyPostClearModifiers` (16 cases, ~90 lignes) comme le point le
  plus dangereux du fichier : chaque nouveau modifier ajoute un `case`
  de plus dans une fonction déjà énorme, et rien ne garantit qu'un
  `ModifierId` ne soit pas oublié dans un des deux switch (silencieux :
  `default: bonus = 0;` ne compile pas en erreur). Remplacés par
  `BuildPreClearEffects()`/`BuildPostClearEffects()`, deux méthodes
  construisant chacune un `Dictionary<ModifierId, ...Effect>` — une
  entrée par modifier, une ligne par entrée, appelant la fonction
  `ApplyXxx` déjà existante sans en changer le corps. Les deux
  dictionnaires sont des champs D'INSTANCE (`_preClearEffects`/
  `_postClearEffects`, construits dans le constructeur), pas `static`,
  parce que la plupart des `ApplyXxx` sont des méthodes d'instance qui
  lisent l'état de la grille via `_cells`. Deux petites classes de
  contexte (`PreClearModifierContext`/`PostClearModifierContext`)
  portent les paramètres partagés (cellules du groupe/de la pose,
  events, couleur...) ainsi que les accumulateurs que les anciens
  switch construisaient au fil de l'itération (`Multiplier`/`Lueur`/
  `AdditiveMult` côté pre-clear, `Multiplier`/`Lueur`/
  `ProgressiveMultiplier` côté post-clear) — un seul objet construit
  par pose et réutilisé pour chaque modifier actif, plutôt que de
  faire transiter 9 paramètres à travers 56 petites lambdas. Portée
  volontairement limitée à ces deux switch : les quelques dizaines de
  lignes de gestion de modifiers dans `RunManager.cs`
  (`ApplyHandSlotModifierBonus`/`ApplyDeckStateModifierBonuses`, pour
  SlotUn/Deux/Trois + CartesEnchantées/Multitude/Expérience) et
  `ComputeComboMultiplier` (un seul `if` sur un seul modifier) sont
  trop petits pour justifier la même conversion. Aucune fonction
  `ApplyXxx` individuelle n'est modifiée — seul le mécanisme de
  routage change — pour limiter le risque de régression à une pure
  erreur de retranscription, que les 318 tests EditMode de la CI
  (mise en place juste avant, voir l'entrée précédente) vérifient
  immédiatement à chaque push.
- **Méta-progression légère : historique de stats entre les runs, sans
  impact gameplay** (demande explicite : "Enchaînons sur la meta
  progression", après avoir présenté 3 options de portées très
  différentes — monnaie méta + déblocages de gameplay, cosmétiques
  uniquement, ou un simple suivi de stats — le joueur a choisi la
  dernière, la plus légère et sans risque d'équilibrage). Avant cette
  entrée, le jeu n'avait AUCUNE persistance : zéro `PlayerPrefs`,
  zéro fichier de sauvegarde nulle part dans le repo — chaque run
  repartait de zéro et rien ne survivait à un redémarrage. Ajout de
  `MetaStats` (4 compteurs : parties jouées, victoires, meilleur
  score, meilleur round atteint) et `MetaStatsRecorder.RecordRunOutcome`,
  une fonction pure qui plie le résultat d'un run dans les totaux
  (`Core/Meta/`, testée par `MetaStatsRecorderTests`, 6 tests) — sans
  aucun I/O, même raison que `SystemRandomProvider` reste du
  `System.Random` pur plutôt que quelque chose de spécifique à Unity.
  La persistance réelle (`MetaStatsFileStore`, JSON via
  `Application.persistentDataPath`/`JsonUtility`, l'emplacement standard
  Unity qui survit à un rebuild) vit côté `Presentation` et pas dans
  `Core`, pour que `Core` reste garanti sans effet de bord disque —
  seule l'interface `IMetaStatsStore` y est définie, même schéma que
  `IRandomProvider`/`SystemRandomProvider`. Lue une fois au lancement
  (`GameBootstrap.Awake`), mise à jour et sauvegardée immédiatement à
  chaque victoire/défaite (`RecordRunOutcome`, avant même d'afficher
  l'écran de fin — pas d'attente d'une fermeture propre, qui n'est pas
  garantie en WebGL). Affichée sur `EndScreenView`, le seul écran qui
  existe déjà entre deux runs (le jeu n'a pas de menu principal, il
  démarre directement dans un run) : meilleur score (avec un "new
  record!" en surbrillance `Success` s'il est battu), meilleur round
  atteint sur 8, nombre de runs joués, nombre de victoires. Une
  sauvegarde manquante ou corrompue (fichier absent au premier
  lancement, ou édité/tronqué à la main) retombe silencieusement sur
  des stats à zéro plutôt que de planter — le seul `try/catch` de toute
  cette fonctionnalité, volontairement à la frontière disque/joueur, là
  où le reste du code évite les gardes défensives sur de l'état interne
  garanti par construction.
- **Mode daltonien activable (touche C), off par défaut** (demande
  explicite : "accessibilité daltonisme" ; puis, une fois pointé qu'un
  système équivalent avait déjà existé et avait été explicitement
  retiré — voir la note historique dans `VisualDefaults.TileSprite` :
  "je veux seulement card_bg_3.png teinté... pour remplacer les
  icons" — nouvelle question ouverte tranchée par "Mode daltonien
  activable (toggle, off par défaut)"). Toute la lisibilité du plateau
  repose sur 4 couleurs de pièce, et une bonne partie des modifiers
  sont littéralement "par couleur" (Devotion/Éclat ×4) — sans rien
  d'autre pour les distinguer, un joueur daltonien perd une partie du
  jeu. Contrairement à l'ancien système (badge permanent, supprimé
  pour son rendu jugé encombrant), celui-ci est un réglage opt-in
  (`Presentation.ColorblindMode`, persisté via `PlayerPrefs`, touche
  `C`) : le rendu par défaut (card_bg_3.png teintée) ne change pas du
  tout tant que personne n'active le mode. Premier jet en lettres
  (R/B/Y/G/J), tout de suite corrigé sur retour explicite : "j'aimerais
  qu'on ne réutilise pas les icon que j'avais fait, j'aimerais plus
  que tu fasse des petites formes géométrique noir au milieu de la
  tuile un peu comme un jeu de carte" — remplacé par
  `ColorblindShapeFactory`, 5 silhouettes noires générées à la volée
  (cercle/carré/triangle/losange pour Coral/Teal/Violet/Lime, une
  croix pour Joker) : chaque forme est dessinée pixel par pixel dans
  un `Texture2D` au premier appel puis mise en cache (blanc
  opaque/transparent, teinté noir par l'`Image` qui l'affiche), donc
  rien ici ne réutilise le moindre fichier d'icône — tout est fabriqué
  en code, à la différence de l'ancien système par sprites supprimé.
  Une fois activé, chaque endroit du jeu qui affiche une couleur de
  pièce superpose sa forme : la grille elle-même
  (`GridCellView`/`GridView`, nouvelle image centrée, créée avant
  `InvalidMarker` dans la hiérarchie pour qu'un survol invalide
  continue à se voir clairement par-dessus) ET, en un seul endroit
  partagé, toutes les autres previews de pièce du jeu — main, shop,
  draft, choix de tuile, vue du deck, et même les badges de modifier
  par couleur — puisqu'elles passent toutes par
  `ShapePreviewFactory.Build`. Basculé en direct sans attendre un
  refresh sans rapport : `ColorblindMode.Changed` déclenche
  `RefreshAll()` plus un refresh ciblé du shop/deck-view si l'un des
  deux est ouvert au moment du bascule.
- **Écran "How to Play" (touche H), affiché automatiquement au tout
  premier lancement** (demande explicite, choisie parmi les 2 pistes
  restantes de l'assessment "que me propose tu pour faire passer le
  jeu à un state supérieur" — tutoriel vs. seed de run — via "On
  enchaîne sur laquelle ?" → "Tutoriel / écran de règles"). Vérifié
  avant d'écrire une ligne de code : zéro trace de "Tutorial"/"Help"/
  "Onboarding" nulle part dans le repo — un nouveau joueur était lâché
  directement round 1 sans aucune explication du scoring par groupe,
  de la Lueur, du shop ou du round boss. `TutorialView` (nouveau,
  même patron plein-écran que `EndScreenView`/`DeckView`) couvre en 6
  sections courtes (Goal/Placing pieces/Line and column clears/Lueur
  and the shop/Boss round/Defeat) tout ce qu'un joueur a besoin de
  savoir avant sa première pose, réutilise
  `DescriptionTextFormatter.Colorize` pour garder la même convention
  visuelle que le reste du jeu (points en bleu, mult en rouge, Lueur
  en or). Affiché une seule fois automatiquement — un flag
  `PlayerPrefs` (`TutorialSeen`, même patron que `ColorblindMode`)
  marqué dès la décision de l'afficher plutôt qu'à la fermeture, pour
  qu'il ne puisse jamais se redéclencher même si l'overlay est fermé
  autrement — puis réaccessible à tout moment via la touche `H`, même
  raison "toujours disponible, pas seulement dans l'éditeur" que
  `Tab`/`C`.
- **Fond d'écran dynamique : 4 taches de couleur douces qui dérivent
  lentement** (demande explicite : "je veux que le fond d'écran
  dynamique, qui bouge un peu, un peu comme pour le jeu WordPlay" —
  recherche rapide faute de référence visuelle précise en main : les
  fonds de jeux de mots façon "WordPlay" utilisent typiquement des
  taches de gradient doux en mouvement lent plutôt qu'un fond plat).
  Jusqu'ici le fond entier était un simple panneau plat
  `UITheme.Background` (#372e4d). `AnimatedBackgroundView` (nouveau)
  s'intercale entre ce panneau plat et `MainRoot` dans
  `GameBootstrap.BuildCanvas` — au-dessus du fond plat, en-dessous de
  tout élément d'UI réel, donc les taches ne se voient QUE dans
  l'espace négatif autour de la grille/HUD/main, jamais par-dessus.
  Chaque tache est le même sprite cercle-flou partagé
  (`BackgroundBlobFactory`, un dégradé radial "smoothstep" généré au
  runtime dans un petit `Texture2D`, même approche que
  `ColorblindShapeFactory` — aucun asset chargé), teinté avec une des
  4 couleurs de pièce du jeu à faible opacité (0.16) pour rester de
  l'ambiance plutôt que de concurrencer le contraste du premier plan.
  Le mouvement est une simple boucle sinus/cosinus par tache (période,
  amplitude et phase propres à chacune, pour qu'elles ne bougent
  jamais en synchronisation) — aucun asset d'animation, juste
  `Time.time` lu chaque frame dans `Update()`, et la boucle ne
  redémarre jamais visiblement puisqu'un sinus/cosinus n'a pas de fin.
- **Bug : texte flou sur les titres de section du tutoriel** (retour
  explicite : "Tu as du texte flou (bold) dans le screen du tuto").
  Root cause : les balises `<b>` du nouvel écran `TutorialView`, sur
  une police d'affichage ("Digitalt", la police "Colorful UI" utilisée
  partout) qui n'a pas de véritable graisse grasse — Unity simule le
  gras en redessinant le glyphe deux fois avec un léger décalage, ce
  qui donne un rendu flou/dédoublé, particulièrement visible sur les
  traits déjà épais de Digitalt (voir le commentaire `pixelPerfect`
  dans `GameBootstrap.BuildCanvas`, qui documentait déjà ce risque).
  Tout le reste du projet évitait `<b>` pour cette même raison — un
  oubli localisé à ce nouvel écran. Corrigé en remplaçant les titres
  de section par du texte simple en majuscules.
- **Titres de section du tutoriel agrandis** (retour explicite : "Les
  secondary title devraient être plus gros") — les majuscules seules
  (correction précédente) ne suffisaient pas à créer assez de
  hiérarchie visuelle. Passés à `<size=24>` (contre 17 pour le corps)
  — une vraie balise de redimensionnement, sans le risque de flou de
  `<b>` puisqu'il n'y a rien à faire semblant de simuler. Au passage,
  restructuré `TutorialView.BuildRulesText` en paires explicites
  (titre, corps) plutôt qu'un tableau de lignes mêlées : un titre avec
  sa propre balise `<size=>` en tête ne doit PAS repasser par
  `DescriptionTextFormatter.Colorize`, sinon la balise collée au
  premier mot ("LUEUR AND THE SHOP") empêche la reconnaissance du
  mot-clé qu'elle est censée mettre en couleur.
- **Fond d'écran repensé : formes géométriques nettes plutôt que des
  taches douces** (retour explicite après avoir vu le premier jet en
  jeu : "Je n'aime pas le background, j'aimerais quelque chose de plus
  geometrique qui joue avec les grosseurs et positions de shapes et
  qui est légèrement plus clair que le plain background qu'il y avait
  avant. On garde le plain background aussi comme base"). Le panneau
  plat `UITheme.Background` reste la base, comme demandé — seul le
  contenu d'`AnimatedBackgroundView` change. `BackgroundBlobFactory`
  (le dégradé radial "smoothstep" flou) est supprimé, remplacé par
  `BackgroundShapeFactory` : réutilise directement
  `ColorblindShapeFactory.IsInsideShape` (rendue `internal` pour
  l'occasion) — les mêmes tests géométriques cercle/carré/triangle/
  losange que le mode daltonien, où `PieceColor` sert uniquement de
  sélecteur de FORME, sa vraie signification de couleur de pièce n'a
  aucun rapport ici — mais dans un `Texture2D` bien plus grand (256 au
  lieu de 32) : les badges du mode daltonien ne s'affichent jamais
  au-delà de 20-45px, où 32 suffit largement, alors qu'une forme de
  fond s'étire jusqu'à 150-500px, où une source de 32px aurait rendu
  flou/pixelisé au lieu des arêtes nettes demandées. 8 formes (contre
  4 taches avant), tailles variées de 120 à 320px, positions étalées
  dans les marges autour de la colonne centrale (grille/HUD/main) —
  "joue avec les grosseurs et positions" — chacune teintée d'une
  SEULE nuance ton-sur-ton légèrement plus claire que le fond plat
  (`Color.Lerp(UITheme.Background, Color.white, 0.16)`, alpha 0.5,
  au lieu des 4 couleurs de pièce du premier jet) pour rester sobre.
  Dérive toujours en boucle sinus/cosinus (même mécanisme qu'avant),
  avec en plus une lente rotation propre à chaque forme pour renforcer
  le côté géométrique.
- **Bug : carré vide visible dans les previews de pièce (ex. L-tromino)**
  (retour explicite, capture à l'appui : "Pour ces pièces la plus le
  plus grand L j'aimerais qu'on ait pas le carré en haut a gauche plus
  clair, il peut être invisible"). `ShapePreviewFactory.Build` donnait
  à chaque case VIDE de la boîte englobante d'une forme (un L-tromino
  n'occupe que 3 des 4 cases de son carré 2x2) un placeholder
  translucide (`Color(1,1,1,0.05)`) plutôt que rien — censé être
  quasi invisible, mais visiblement pas assez une fois superposé au
  fond d'un panneau/carte qui n'est déjà pas noir pur (shop, draft,
  main). Corrigé en ne dessinant tout simplement RIEN pour une case
  non occupée par la forme, au lieu d'un placeholder à peine
  transparent.
- **Meta-progression avec de vrais challenges (déblocables) : boss et
  états de départ différents** (demande explicite : "Meta progression
  avec différents challenge qui offrent différents boss et état de
  depart" — relance en fait l'option "monnaie méta + déblocages de
  gameplay" écartée au tout début au profit du simple suivi de stats ;
  confirmé "Débloqués progressivement" pour le mode de déverrouillage,
  et le contenu proposé — Marathon/Chaos — accepté tel quel comme
  point de départ). Le plus gros morceau de cette session après le
  système de modifiers lui-même.

  **Monnaie "Stars"** : `MetaStats` gagne `Stars`/`MarathonUnlocked`/
  `ChaosUnlocked` (champs plats plutôt qu'une collection générique —
  seulement 3 challenges, et `JsonUtility` sérialise mal les
  `HashSet`/`Dictionary`) et `IsUnlocked(ChallengeId)`. Gagnée en
  jouant : +1 Star par round RÉELLEMENT nettoyé avant la défaite (pas
  le round atteint, celui-là n'a jamais été validé), +2 Stars bonus
  pour une victoire complète — calculé dans
  `MetaStatsRecorder.RecordRunOutcome` à partir des MÊMES paramètres
  qu'avant (`roundReached`/`victory`), sans changer sa signature ni
  les 6 tests déjà en place. Dépensée via la nouvelle
  `MetaStatsRecorder.TryUnlockChallenge` (fold pur, même convention
  que `RecordRunOutcome` : jamais de mutation, Classic ou un challenge
  déjà débloqué réussit sans rien débiter).

  **`ChallengeDefinition`/`ChallengeCatalog`** (Core/Run) : tout ce
  qu'un challenge peut faire varier (rounds/quotas/budgets de pièces,
  et si/comment le boss verrouille des cases), Classic étant
  construit à partir des valeurs de `RunConfig` (source unique,
  aucune duplication) plutôt qu'une deuxième copie des mêmes
  nombres :
  - **Classic** (toujours débloqué) : inchangé, boss actif seulement
    au dernier round.
  - **Marathon** (5 Stars) : deck de départ plus petit (16 pièces au
    lieu de 24 — `InitialDeckFactory.BuildMarathon`, refactorisé pour
    partager sa boucle de construction avec `Build()`, chaque forme
    garde au moins 1 exemplaire), budgets de pièces resserrés chaque
    round, quotas réduits d'~15% pour compenser.
  - **Chaos** (10 Stars) : même deck/quotas/budgets que Classic — seul
    le boss change, actif dès le round 1 (`BossActiveEveryRound`) mais
    à un rythme plus doux (1 case verrouillée toutes les 5 pièces, au
    lieu de 2 toutes les 3 pour Classic).

  **`RunManager`** : le constructeur prend maintenant un
  `ChallengeDefinition challenge = null` optionnel, par défaut
  `ChallengeCatalog.Classic` — choix délibéré pour que les ~100 appels
  existants à `new RunManager(rng)` dans toute la suite de tests
  n'aient RIEN à changer. Chaque lecture de `RunConfig.X` à l'intérieur
  de la classe (Quotas/PieceBudgets/BossLockPiecesInterval/
  BossLockCellsPerInterval, et `IsBossRound` qui devient `_challenge.
  BossActiveEveryRound || CurrentRoundIndex == _challenge.
  BossRoundIndex`) est remplacée par une lecture du challenge stocké
  plutôt que de la classe statique.

  **`ChallengeSelectView`** (nouveau) : le tout premier vrai écran de
  menu du jeu — jusqu'ici `GameBootstrap.Awake` lançait directement un
  run Classic. Une carte par challenge (nom, description, coût/état de
  déblocage, solde de Stars affiché) ; cliquer sur un challenge
  verrouillé mais abordable le débloque ET lance le run dans le même
  clic (pas d'étape de confirmation séparée — dépenser des Stars ici
  n'est jamais une erreur dont il faut protéger le joueur, ça n'achète
  jamais qu'un accès permanent). Affiché à CHAQUE lancement et à
  chaque "New Run" (pas seulement le premier jamais) : le bouton "New
  Run" de l'écran de fin ne relance plus directement le même challenge,
  il repasse par ce picker — `GameBootstrap.OnRestartRequested`/
  `OnChallengeChosen`/`StartNewRun` (logique de rebind extraite de
  l'ancien `OnRestartRequested` en une méthode partagée). Le tutoriel
  (premier lancement uniquement) s'affiche maintenant APRÈS qu'un
  challenge soit choisi plutôt qu'avant, pour rester logique dans
  l'ordre de l'écran.
- **Cartes du picker de challenge trop claires + cheat de debug pour
  les unlocks** (retour explicite, capture à l'appui : "Le background
  des cartes challenge devrait être plus foncé. Aussi il me faut un
  cheat pour les unlock"). Les cartes utilisaient `UISprites.
  CardBackground` avec son tint blanc par défaut (lavande pâle, trop
  clair contre l'overlay sombre) — corrigé avec `card.color =
  UITheme.Panel`, le même tint que `ShopView` applique déjà à ses
  propres cartes pour la même raison ("card_bg_3 tinted darker" y
  était déjà documenté comme demande explicite passée). Touche `F11`
  ajoutée (éditeur uniquement, même patron que F9/F10) :
  `DebugGrantStarsShortcut` accorde 100 Stars instantanément et
  sauvegarde tout de suite, pour tester Marathon/Chaos sans devoir
  farmer des runs réels au préalable.
- **`DeckView` refondu : groupé par couleur, cartes plus étroites**
  (retour explicite, capture à l'appui : "L'écran du deck est vraiment
  chaotique, j'aimerais que les pièces soient filtered par couleur et
  qu'elles prennent moins de largeur chacune"). Root cause du chaos :
  `DeckManager.GetDeckComposition()` renvoie un `Dictionary`, dont
  l'ordre d'itération n'est pas garanti et, en pratique, mélangeait
  les formes de toutes les couleurs dans un désordre imprévisible,
  affichées dans une seule grille 3 colonnes à cartes larges de 300px
  (beaucoup trop pour un simple aperçu de forme + "xN"). Remplacé par
  une section par couleur (Coral/Teal/Violet/Lime/Joker, dans cet
  ordre fixe, une section sautée si vide), chaque section : un label
  teinté de sa propre couleur ("CORAL" en rouge, etc. — la
  catégorisation se lit d'un coup d'œil sans même lire le mot), puis
  une grille de cartes compactes (140px de large au lieu de 300px,
  6 colonnes au lieu de 3) qui s'enroule sur autant de lignes que
  nécessaire. Positionnement manuel section par section (plus de
  `GridLayoutGroup`) puisque la hauteur de chaque section dépend du
  nombre de formes distinctes que cette couleur a réellement dans le
  deck — même curseur Y courant que `ShopView` utilise déjà pour ses
  propres cartes à hauteur variable. Les formes, à l'intérieur d'une
  couleur, suivent l'ordre fixe `InitialDeckFactory.ShapeOrder` déjà
  réutilisé ailleurs, plutôt que l'ordre imprévisible du dictionnaire.
- **Bug : contenu du deck plaqué à gauche au lieu d'être centré**
  (retour explicite, capture à l'appui : "Est-ce que tu peux centrer
  les éléments ?"). Root cause : chaque section démarrait à x=0 dans
  un conteneur large de 920px prévu pour les 6 colonnes au maximum —
  avec moins de colonnes réellement utilisées (ex. seulement 4 types
  par couleur pour un deck Marathon), le bloc entier restait collé au
  bord gauche du conteneur au lieu de se centrer à l'écran, même si le
  conteneur lui-même était bien centré. Corrigé en calculant un décalage
  horizontal PARTAGÉ par toutes les sections, basé sur la section qui a
  le plus de types distincts (plafonné à 6 colonnes) : les colonnes
  restent alignées entre les sections tout en centrant le bloc entier.
- **Deck de départ (Classic) : couverture complète 40 pièces (10 formes
  x 4 couleurs) au lieu de 24 incomplètes** (repéré grâce à la
  nouvelle vue groupée par couleur du deck : "Il manque des pièces
  dans le deck non? Single tile green, etc." — root cause tracée et
  confirmée avant de toucher au code : `InitialDeckFactory.Build()`
  faisait tourner un curseur de couleur À TRAVERS toutes les formes
  d'affilée plutôt que par forme, et la plupart des formes n'avaient
  que 2-3 exemplaires — pas un multiple de 4 — donc certaines formes
  ne pouvaient structurellement jamais atteindre les 4 couleurs, ex.
  Single (3 exemplaires) n'obtenait jamais Vert. Confirmé par retour
  explicite : "J'aimerais que toutes les couleurs aient toutes les
  formes". `Build()` simplifié en une double boucle directe (10 formes
  x 4 couleurs, un exemplaire de chaque, sans curseur ni table de
  copies) — 40 pièces de départ au lieu de 24, aucune combinaison
  forme/couleur absente. Le deck plus petit de Marathon
  (`BuildMarathon`, 16 pièces) n'est PAS touché : rester volontairement
  incomplet fait partie de ce qui rend ce challenge plus difficile.
  Nouveau test `InitialDeckFactory_Build_HasExactlyOneCopyOfEveryShapeColorCombination`
  vérifiant les 40 combinaisons une par une.
- **Écran du deck : fusion des paires d'orientation** (retour explicite,
  capture à l'appui avec deux paires de cartes encerclées : "On peut
  donc retirer les doublons dans l'écran de deck"). Le domino
  horizontal/vertical (`DomH`/`DomV`) et la ligne de 3
  horizontale/verticale (`TriIH`/`TriIV`) sont la même pièce simplement
  pivotée à 90° — avec la couverture complète des 40 pièces, chaque
  couleur affiche maintenant systématiquement les deux orientations
  séparément, ce qui se lit comme des doublons dans ce résumé en
  lecture seule. `DeckView.CollectTypesForColor` fusionne désormais
  chaque paire d'orientation en une seule ligne par couleur (icône de
  la forme représentative, compte combiné des deux orientations) via
  une table `OrientationDuplicateOf`. C'est purement un regroupement
  d'affichage : le deck réel, le picker de `DraftView` et le gameplay
  ne sont pas touchés — les deux orientations restent des pièces
  piochables séparément.
- **Bug CI (introduit sans demande explicite, corrigé en poussant le
  correctif du point précédent) : 3 tests `RunManagerTests` liés au
  Lueur devenus faux (`BuyModifierSlot_Succeeds_...`,
  `BuyModifierSlot_Fails_WhenLueurIsInsufficient`,
  `RerollShop_Fails_WhenLueurIsInsufficient`)**. Root cause tracée par
  deux exécutions CI identiques (mêmes 3 tests, mêmes valeurs "Expected:
  0, But was: 6" — donc bien un bug déterministe reproductible, pas une
  instabilité d'ordre des tests ni un flake d'infrastructure) : ces
  tests supposaient implicitement que `PlayRoundToAwaitingShop` (qui
  remplit toute la grille en cases dorées pour atteindre le quota
  rapidement) ne gagnait jamais de Lueur en cours de route avec la
  seed=1 fixe — hypothèse valable pour l'ancien deck 24 pièces mais
  cassée silencieusement par le passage à 40 pièces (point précédent) :
  la séquence de pioche change avec la composition du deck, et cette
  fois une ligne se complète avant le quota, générant 6 Lueur. Corrigé
  en ajoutant `RunManager.DebugSetLueur(int)` (miroir de
  `DebugGrantLueur` déjà existant) et en l'appelant juste après
  `PlayRoundToAwaitingShop` dans ces 3 tests pour fixer une base connue
  à 0 avant d'asserter — rend ces tests robustes à tout futur changement
  du deck de départ ou du shuffle, au lieu de dépendre d'un effet de
  bord incident.
- **DomV et TriIV supprimés en tant que `ShapeId` distincts, plutôt que
  simplement fusionnés dans l'affichage du point précédent** (retour
  explicite : "J'aimerais vraiment que les deux versions soulignées ne
  soit qu'un seul et qu'il n'y ait qu'une seule version entre
  horizontal et verticale"). Vérifié avant de coder : chaque pièce
  reçoit déjà une `PieceRotation` aléatoire au tirage (voir
  `PieceRotation`), et `PieceShapeCatalog.GetRotated` fait tourner
  `DomH`/`TriIH` de 90° pour produire EXACTEMENT les cellules de base
  de `DomV`/`TriIV` — deux tests (`GetRotated_RotatingADomino90Degrees_
  ProducesTheOtherDominosShape`, `GetRotated_RotatingAHorizontalTromino
  90Degrees_ProducesTheVerticalTrominosShape`) existaient déjà
  précisément pour le prouver. `DomV`/`TriIV` étaient donc de vrais
  doublons de données, pas seulement des doublons visuels dans l'écran
  du deck. Le deck de départ passe de 40 à 32 pièces (8 formes x 4
  couleurs) et celui de Marathon de 16 à 13 (`InitialDeckFactory`,
  `ShapeId`, `PieceShapeCatalog`, `VisualDefaults`). La fusion
  d'affichage du point précédent (`DeckView.OrientationDuplicateOf`)
  est redevenue inutile et a été retirée — il n'y a plus qu'une seule
  ligne par forme par construction. Tous les tests qui référençaient
  `DomV`/`TriIV` directement ou supposaient une composition de deck à
  seed fixe (ex. `PlacePiece_TriggersDefeat_...` avec seed=7) ont été
  mis à jour en retraçant le tirage déterministe (`/tmp/
  dotnet_random_sim.py`, ré-exécuté avec le nouveau deck à 32 pièces).
- **Bouton Shuffle (10 par run) + défaite conditionnée aux shuffles
  restants** (demande explicite : "un bouton shuffle qui permet de
  shuffle les 3 slots de pièce au hasard. Le joueur a droit à 10
  shuffle. Il va falloir tweak la condition de défaite pour valider si
  le joueur ne peut plus jouer de pièce ET qu'il n'a plus de shuffle
  en banque"). `RunManager.ShufflesRemaining` (init à
  `RunConfig.StartingShuffleCount = 10`) est une ressource par RUN
  comme le Lueur — jamais réinitialisée entre les manches par
  `StartRound`. `RunManager.ShuffleHand()` dépense une charge et
  rappelle simplement `Deck.DrawNewHand()` (déjà utilisé partout
  ailleurs pour redistribuer une main de 3), puis relance
  `EvaluateRoundEnd()` immédiatement — si la nouvelle main est encore
  injouable ET que c'était la dernière charge, la défaite est confirmée
  tout de suite plutôt que d'attendre un placement qui ne pourra
  jamais arriver. La condition de défaite "main bloquée" dans
  `EvaluateRoundEnd` gagne donc un troisième critère :
  `!Deck.IsHandFullyEmpty() && !HasAnyHandPlacement() &&
  ShufflesRemaining <= 0` (le budget de pièces épuisé reste un critère
  de défaite séparé et inchangé — ce n'est pas la même situation).
  Bouton ajouté sous les 3 slots de main dans `HandView`
  (même groupe de layout, sprite bleu "Choose" plutôt que rouge
  "Cancel" puisque c'est une action positive), désactivé pendant
  l'animation d'un placement et une fois à 0 charge ou hors du round.
- **Bug : impossible de déposer une pièce quand le curseur est dans
  l'espace entre deux cases** (retour explicite : "lorsque j'ai une
  pièce sélectionné et que mon curseur est entre deux ou plus case de
  la grille, je ne peux pas déposer de pièce malgré que je suis a un
  ou deux pixel de la case"). Root cause : chaque case n'a d'événements
  pointeur (survol/clic/drop) que dans les limites exactes de sa propre
  image — le petit espacement de 6px entre cases (`GridView`'s
  `spacing`) n'est couvert par AUCUNE case, donc un clic/drop qui tombe
  pile dans cet espace ne touche rien du tout et échoue silencieusement.
  Corrigé en ajoutant une image invisible plein-cadre directement sur
  le conteneur de la grille (`GridGapCatcher`, nouveau fichier) —
  puisqu'un enfant gagne toujours le raycast sur son parent quand le
  curseur est précisément sur lui, ça ne capte QUE les événements
  qu'aucune case n'a reçus (donc exactement l'espace entre les cases),
  et résout la case la plus proche via `GridView.NearestCell` (chaque
  case possède un "slot" de largeur cellSize+spacing, donc la moitié de
  chaque espace revient naturellement à la case adjacente). Réutilise
  le même chemin de placement qu'un clic précis sur une case — aucun
  changement au comportement existant quand le curseur est déjà
  exactement sur une case.
- **Bug : les blocs du groupe prévisualisé re-pulsent à chaque frame de
  mouvement de souris, même sans changement de position valide**
  (retour explicite : "Dès que je bouge légèrement la souris, même si
  la position de la pièce n'a pas bougé, les group bloc pulse a chaque
  frame que je bouge ma souris, ils ne devrait pulse que lorsque la
  potentielle position valide change"). Root cause : régression
  introduite par le correctif précédent (`GridGapCatcher`) — son
  `OnPointerMove` rappelle `OnCellHoverEnter` à CHAQUE mouvement de
  souris dans l'espace entre les cases, et cette méthode refaisait
  inconditionnellement tout le travail (tint + `Pulse()` sur tout le
  groupe prévisualisé) même quand l'origine de placement résolue était
  identique à la précédente. Corrigé en mémorisant la dernière origine
  réellement affichée (`GridView._lastHoverOrigin`) et en sortant tôt
  si elle n'a pas changé — ne refait le travail que lorsque
  `GetPlacementOrigin` retourne une case différente. Réinitialisé
  explicitement dans `SetSelectedShape`/`OnCellHoverExit`/`Rebind` pour
  qu'une nouvelle sélection ou un ré-survol de la même case après être
  sorti de la grille rejoue bien l'animation.
- **Upgrade "Random Modifier" dans le shop** (demande explicite :
  "Dans la section upgrade du shop j'aimerais qu'on rajoute random
  modifier dans la liste de possibilité d'apparaitre. 3 lueurs de base
  pareil, c'est un gamble"). Nouvel `UpgradeId.RandomModifier`, pool
  Bank (hérite automatiquement du même prix de base que les 3 autres
  upgrades Bank — `EconomyConstants.BankUpgradeShopBasePrice = 3` —
  sans code spécifique), sans sous-choix comme Joker : s'applique
  immédiatement à l'achat via `RunManager.GrantRandomModifier`, qui
  pioche un modifier uniformément au hasard parmi ceux que le joueur
  ne possède pas déjà (même logique d'exclusion que `RollModifierSlot`,
  sans son exclusion "déjà proposé cette visite" qui n'a pas de sens
  ici puisque rien n'est proposé à l'achat séparément) et respecte le
  plafond `MaxActiveModifiers` — si le joueur est déjà au plafond, le
  gamble échoue (aucun modifier accordé) mais le Lueur dépensé n'est
  pas remboursé. `RunManager.BuyUpgradeSlot` avait un commentaire
  explicite affirmant que Joker était "the only Bank-pool upgrade left
  with RequiresSubChoice false" — devenu faux avec ce deuxième
  upgrade sans sous-choix, donc la branche a dû être corrigée pour
  distinguer les deux au lieu d'appliquer Joker inconditionnellement.
  `UpgradeRevealView` gagne `ShowModifierGrant` (réutilise exactement
  la même mise en page que `Show`, juste le texte du modifier accordé
  à la place de l'aperçu de pièce) pour révéler quel modifier a été
  obtenu.
- **Random Modifier trop rare : rareté Uncommon -> Common** (retour
  explicite : "Après plus d'une dizaine de reroll je n'ai jamais eu de
  random modifier"). Vérifié avant de coder — pas de bug de câblage
  (bien présent dans `UpgradeCatalog.BankPool`), juste de la malchance
  plausible : le shop pioche d'abord 50/50 entre pool Bank/Grid avant
  de pondérer par rareté à l'intérieur du pool choisi, donc en
  Uncommon (poids 4 sur 26 dans les 5 entrées Bank), la chance par slot
  d'upgrade n'était que ~7.7%, avec ~15% de chance de ne jamais le voir
  sur 12 rerolls (2 slots chacun) — confirmé par calcul avant de
  changer quoi que ce soit. Le joueur a confirmé vouloir que ce soit
  plus fréquent malgré tout : passé en Common (même poids que
  Duplicate/Joker), ~13.3% par slot, ~4% de chance de ne jamais le
  voir sur 12 rerolls.
- **Toujours introuvable après le passage en Common (retour explicite :
  "Encore une fois je ne les ai pas vu en plus d'une vingtaine")** —
  vérifié en simulant fidèlement l'algorithme de tirage en Python :
  avec Common, ~13.3% par slot, la chance de ne jamais le voir sur
  20+ rerolls tombe sous 0.5%, donc statistiquement très suspect.
  Relecture complète du code de `BuyUpgradeSlot`/`GrantRandomModifier`/
  `OnUpgradeBuyRequested` sans trouver de bug logique. Point clé
  découvert en creusant `ShopView.BuildUpgradeCard` : le shop est une
  "boîte mystère" volontaire — la carte d'un upgrade Bank affiche
  toujours le libellé générique "Piece Upgrade", jamais le nom précis,
  même une fois achetée (le reveal se fait seulement après achat, via
  `UpgradeRevealView`) — donc rerolliser en lisant les cartes ne
  montrera jamais "Random Modifier" par design. Le joueur a confirmé
  avoir aussi essayé d'acheter des Piece Upgrade sans jamais l'obtenir
  au reveal, ce qui reste statistiquement improbable si le code est
  correct. Faute de pouvoir reproduire/observer directement (pas
  d'accès à Unity dans cet environnement), ajout d'un raccourci debug
  éditeur-seulement F8 (`RunManager.DebugTriggerRandomModifierGrant`,
  même précédent que F9/F10/F11) qui déclenche directement l'octroi +
  le reveal sans dépendre du tirage du shop, pour isoler si le
  problème est dans le pipeline achat/reveal ou juste la malchance/
  malentendu sur le système de boîte mystère.
- **F8 confirmé fonctionnel par le joueur, mais toujours jamais vu
  après presque 20 achats réels** — F8 contourne complètement
  `BuyUpgradeSlot` (appelle `GrantRandomModifier` directement), donc
  son succès ne prouve pas que le VRAI bouton "Buy" du shop route
  correctement vers ce code. Ajout d'un second raccourci debug F7
  (`RunManager.DebugForceUpgradeSlotToRandomModifier`) qui force un
  vrai slot du shop à être Random Modifier (sans toucher au tirage
  aléatoire) pour que le joueur puisse cliquer sur le vrai bouton
  "Buy" et vérifier si `BuyUpgradeSlot` lui-même a un bug de
  branchement. Nouveau test
  `DebugForceUpgradeSlotToRandomModifier_ThenBuyUpgradeSlot_GrantsA
  Modifier_ThroughTheRealPurchasePath` exerce exactement ce chemin
  (contrairement aux tests F8 précédents) — passe en local, ce qui
  suggère que le code d'achat réel est correct, mais seul un test en
  jeu via F7 peut confirmer avec certitude côté joueur.
- **F7 confirmé fonctionnel par le joueur (achat réel -> reveal a bien
  montré Random Modifier)** — preuve que tout le pipeline (tirage,
  achat, octroi, reveal) est correct de bout en bout ; les rapports
  répétés de "jamais vu" étaient de la vraie malchance statistique.
  Demande explicite malgré tout : "Met une probabilité vraiment forte
  juste pour valider". Poids porté à 100 (contre 2/4/8 pour le reste du
  pool Bank) via un cas spécial dans `UpgradeSystem.PickWeighted`
  (nouvelle méthode `GetWeight`, plutôt que de toucher au système de
  rareté partagé qui affecterait aussi Duplicate/Joker/etc.) — gagne
  maintenant ~82% des tirages du pool Bank, ~41% de n'importe quel
  slot d'upgrade. Vérifié par simulation Python (2000 essais) que ça
  ne casse pas `RollFromPool_OverManySeeds_PicksRemovePieceFarLessOften
  ThanDuplicatePiece` (le ratio relatif Duplicate/Remove reste
  inchangé, juste dilué par le même facteur) : 0 échec simulé.
- **Confirmation organique par le joueur** (poids boosté validé : "j'ai
  réussi a en avoir, organiquement") — mais la carte du shop affichait
  encore "Piece upgrade" avant l'achat, le label générique du mystery
  box (voir plus haut, `ShopView.BuildUpgradeCard`). Demande explicite :
  "je veux que ce soit marqué random modifier, garde les odds élevé le
  temps de valider". Random Modifier est donc la seule exception au
  mystery box (`ShopSlot.HiddenUpgrade` — déjà résolu au tirage mais
  jusqu'ici jamais lu par la présentation) : `BuildUpgradeCard` affiche
  désormais "Random modifier" à la place du label de pool générique dès
  que `slot.HiddenUpgrade.Id == UpgradeId.RandomModifier`, sans toucher
  au reste du système mystery box (Retirer/Dupliquer/Recolorer/Joker
  restent masqués comme avant). Le poids à 100 reste en place le temps
  que la validation continue.
- **Validation terminée** ("Ok, tu peux redescendre les odds, tout est
  bon") — le cas spécial `GetWeight` (poids 100) est retiré de
  `UpgradeSystem.PickWeighted`, qui revient à peser chaque entrée
  uniquement par `UpgradeRarityUtility.GetDraftWeight(rarity)` comme
  avant, sans branche dédiée à Random Modifier. Sa rareté reste Common
  (décision permanente confirmée plus tôt dans cette session, distincte
  du boost temporaire). Le label "Random modifier" sur la carte du shop
  (voir juste au-dessus) n'était pas concerné par cette demande et reste
  en place.
- **Random Modifier reveal redessiné comme une carte du shop** — demande
  explicite après avoir vu l'écran en jeu (voir capture d'écran) : "le
  visuel du random modifier earned screen est pas excellent, tu peux
  afficher comme une carte du shop". Le modifier octroyé apparaissait
  jusqu'ici en texte brut non stylé (`grantedModifier.Name + "\n" +
  grantedModifier.Description`), débordant même du cadre prévu pour les
  descriptions longues. Extrait la construction visuelle d'une carte
  modifier (nom, badge sans fond, description) de `ShopView.
  BuildModifierCard` vers une nouvelle classe partagée
  `ModifierCardFactory` (fond + contour restent la responsabilité de
  l'appelant, puisque seul le shop a besoin d'un bouton d'achat
  dessus) — `ShopView` l'utilise maintenant pour ses propres cartes
  (comportement inchangé, valeurs identiques), et `UpgradeRevealView.
  ShowModifierGrant` construit une vraie carte (fond `CardBackground`
  teinté + contour, comme dans le shop) avec ce même factory. La carte
  ayant une hauteur variable (contrairement au preview de pièce fixe
  96×96 pour Joker), `UpgradeRevealView.ShowInternal` calcule
  maintenant sa mise en page verticale à partir de la hauteur réelle du
  preview plutôt que d'une constante fixe.
- **Trois ajustements rapides sur le reveal Random Modifier et le
  bouton Shuffle** (demande explicite, 3 points en une seule fois) :
  1. *"On peut retirer la section Common - Piece upgrade dans les
     random modifier et grossir la carte modifier dans cet écran là"*
     — `UpgradeCardFactory.Build` gagne un paramètre `showRarity`
     (`true` par défaut, inchangé pour Joker/Draft/TileChoice) ;
     `UpgradeRevealView.ShowModifierGrant` passe `false` pour ne plus
     afficher la ligne "Common · Piece upgrade" (l'upgrade elle-même
     n'a plus besoin d'être détaillée puisque la carte du modifier
     octroyé, juste en dessous, dit déjà tout). `ModifierCardFactory.
     BuildContents`/`TotalHeight` gagnent des paramètres optionnels
     (badgeSize/nameHeight/nameFontSize/descFontSize, défauts =
     valeurs du shop, donc `ShopView` inchangé) ; `UpgradeRevealView`
     les utilise pour agrandir la carte du modifier octroyé (260px de
     large contre 190 dans le shop, badge 130 contre 90, texte plus
     gros) puisque cet écran n'affiche jamais qu'une seule carte à la
     fois — toute la place gagnée par le retrait de la ligne de rareté
     va à elle.
  2. *"On peut augmenter un peu les chances d'avoir un random
     modifier"* — réintroduit un cas spécial `GetWeight` dans
     `UpgradeSystem.PickWeighted`, cette fois modéré (poids 12 au lieu
     de son propre poids Common de 8, contre le boost x12.5 à 100 de
     validation qui a depuis été retiré) : fait passer ses chances
     d'environ 13,3% à environ 17,6% par slot d'upgrade (confirmé par
     simulation Python, 200 000 tirages).
  3. *"On peut réduire le texte de shuffle un peu, il prend 2 lignes
     au lieu d'une"* — taille de police du bouton Shuffle réduite de
     18 à 14 dans `HandView.BuildShuffleButton`, pour que "Shuffle
     (10)" tienne sur une seule ligne dans les 120px de large du
     bouton.
- **Badge de compte pour le bouton Shuffle** — demande explicite de
  suivi : *"Au lieu d'avoir (10) pour le shuffle, j'aimerais qu'on
  utilise Assets/Resources/Colorful_UI/colorful/sprites/slider/Ellipse
  19.png en haut à droite du bouton et qu'on mette le nombre de
  shuffle restant au milieu"*. Le bouton affiche maintenant juste
  "Shuffle" en texte statique (retour à 16px, plus besoin de la
  réduction de police du point précédent) ; un petit badge rond
  (nouveau `UISprites.CountBadge`, chargé depuis
  `Colorful_UI/colorful/sprites/slider/Ellipse 19`) est ancré au coin
  supérieur droit du bouton (26×26, centré sur le coin), avec le
  nombre de shuffles restants affiché dessus en texte (mis à jour dans
  `HandView.SetShuffleState`, qui ne construit plus la chaîne "Shuffle
  (N)" mais se contente de mettre à jour ce label du badge). Badge et
  label ont `raycastTarget = false` — assis à moitié en dehors des
  bornes du bouton à son coin, ils intercepteraient sinon les clics
  destinés au `Button` en dessous.
- **Position du badge ajustée** ("Encore plus en haut à droite", suite
  à une capture d'écran montrant le badge encore surtout à l'intérieur
  du bouton) — `anchoredPosition` du badge passe de
  `(-ShuffleBadgeSize*0.5, -ShuffleBadgeSize*0.5)` (centré pile sur le
  coin, mais visuellement surtout à l'intérieur vu l'arrondi du
  bouton) à `(+ShuffleBadgeSize*0.35, +ShuffleBadgeSize*0.35)` — il
  dépasse maintenant nettement au-delà du coin plutôt que d'être
  presque entièrement contenu dans les bords du bouton.
- **Position du badge re-ajustée** ("Un peu moins en haut à droite",
  suite à une capture d'écran en jeu montrant le badge complètement
  détaché du bouton, flottant avec un espace visible) —
  `anchoredPosition` repasse de `(+ShuffleBadgeSize*0.35, ...*0.35)`
  (trop loin, l'ajustement précédent était allé trop fort) à
  `(+ShuffleBadgeSize*0.12, ...*0.12)`, un compromis entre les deux
  itérations précédentes : toujours débordant du coin, mais collé
  contre le bouton au lieu de flotter à côté.
- **Position du badge, 3e ajustement** ("Encore un peu plus proche") —
  `anchoredPosition` passe de `(+ShuffleBadgeSize*0.12, ...*0.12)` à
  `Vector2.zero` (centré pile sur le coin, straddle classique : moitié
  dedans, moitié dehors) — dernier cran de rapprochement après les
  deux allers-retours précédents.
- **VFX de destruction/clear de tuile** — demande explicite : "J'aimerais
  un petit vfx lorsqu'on clear une tile ou qu'on la détruit". Ajoute
  `GridCellView.PlayClearBurst(Color)`, une petite explosion radiale de
  6 carrés qui s'écartent du centre en s'estompant et en rétrécissant
  sur ~0.32s (même convention que `Pulse()` : coroutine autonome sur le
  `MonoBehaviour` de la cellule, sans DOTween ni sprite dédié — aucun
  asset "explosion"/"burst" n'existe dans le pack Colorful UI, donc
  effet purement programmatique via des `Image` blanches teintées),
  exposée par `GridView.PlayClearBurst(x, y, color)`.
  - **Clear de ligne/colonne** : appelé dans la boucle de
    `GameBootstrap.PlayPlacementSequence` qui gérait déjà
    `PulseCell`/`ClearCellVisual` par cellule, teinté avec la couleur
    de la cellule juste avant qu'elle se vide (`ClearedCellColors`).
  - **Destruction par trait (Void Tile / Kamikaze Tile)** : aucune
    infrastructure n'existait pour ça — `ApplyVoidEffect`/
    `ApplyKamikazeEffect` (RunManager) effaçaient directement la
    cellule dans Grid sans jamais faire remonter l'info à la
    présentation. Ajoute `PlacementResult.DestroyedCells`/
    `DestroyedCellColors` (même convention "populé par RunManager, pas
    GridManager" que `TraitBonus`), peuplés via un nouveau helper
    `RunManager.AddDestroyedCell` (même pattern que `AddTraitBonus`).
    `GridManager.ClearRandomFilledCell` gagne une surcharge avec un
    paramètre `out PieceColor? clearedColor` (l'ancienne signature à 2
    arguments reste intacte pour ne pas casser les 3 tests
    `GridManagerTests` existants). `GameBootstrap` tient maintenant ces
    cellules visuellement remplies (`RefreshHoldingClearedCells`
    élargi pour fusionner `ClearedCells` + `DestroyedCells`) jusqu'à
    leur propre passage dans `PlayPlacementSequence`, où elles jouent
    le même burst puis se vident — sans popup de score dédié (le bonus
    Kamikaze est déjà affiché comme un seul `ScoreEvent.Trait` sur la
    cellule enchantée, pas par cellule détruite). 4 nouveaux tests dans
    `RunManagerTests` (`PlacePiece_VoidTrait_...`,
    `PlacePiece_KamikazeTrait_...`) vérifient que
    `DestroyedCells`/`DestroyedCellColors` sont bien peuplés et que la
    cellule est réellement vidée dans `Grid`.
- **Main menu : titre "CONTIGU" en tuiles colorées, hover = recolore**
  — demande explicite : "On va écrire le nom du jeu Contigu. Écrit
  avec des tuiles rempli de couleur random a chaque fois. J'aimerais
  que lorsqu'un hover sur une tuile, on change sa couleur de manière
  random (une des trois autres couleur)". Nouveau `MainMenuView`,
  maintenant le tout premier écran affiché au lancement (avant
  `ChallengeSelectView`, qui n'apparaît plus qu'après avoir cliqué
  "Jouer") — pas de fond opaque à lui, l'`AnimatedBackgroundView`
  existant (déjà construit derrière tout le canvas) reste visible
  derrière le titre, exactement comme partout ailleurs.
  - `TitleTileFont` définit une police point-matrix 5×7 simple pour
    les 7 lettres distinctes de CONTIGU (C/O/N/T/I/G/U), en dur sous
    forme de grilles de chaînes `"#"`/`"."` par lettre.
    `MainMenuView.BuildTitle` instancie une tuile (même sprite/
    apparence `VisualDefaults.TileSprite` que les vraies cases de
    grille) pour chaque case remplie de chaque lettre, lettres
    espacées d'une colonne vide, le tout centré à l'écran.
  - `TitleTileView` (un composant par tuile) tire une couleur
    initiale aléatoire parmi les 4 vraies couleurs du plateau (Coral/
    Teal/Violet/Lime — Joker exclu, ce n'est pas une couleur de tuile
    peignable) au moment de la construction, et sur `OnPointerEnter`
    (hover), retire une couleur aléatoire PARMI LES 3 AUTRES (boucle
    `do/while` qui rejette si le tirage retombe sur la couleur
    actuelle) — satisfait exactement "une des trois autres couleur".
  - Bouton "Jouer" sous le titre : `MainMenuView.PlayClicked` →
    `GameBootstrap.OnMainMenuPlayClicked` cache le menu et affiche
    `ChallengeSelectView` exactement comme avant (aucun changement à
    ce qui se passait déjà après ce point).
- **Menu Settings : volume (Master/Music/SFX) + checkbox daltonisme**
  — demande explicite : "un menu settings pour gérer le volume de
  musique, de sfx, général et une checkbox pour daltonisme". Avant
  d'écrire une seule ligne, vérifié par grep sur tout le projet qu'il
  n'existe **aucun système audio du tout** (aucun `AudioSource`/
  `AudioClip`/`AudioMixer`, aucun fichier son, aucun mixer) — Contigu
  est un jeu entièrement silencieux aujourd'hui. Plutôt que de refuser
  la demande ou d'inventer un faux pipeline audio, le menu est quand
  même construit en entier : c'est la bonne UI, prête à brancher un
  vrai système audio plus tard, avec une seule limite honnête décrite
  ci-dessous.
  - Nouveau `VolumeSettings` (classe statique, même pattern
    PlayerPrefs-et-charge-une-fois que `ColorblindMode`) persiste
    `MasterVolume`/`MusicVolume`/`SfxVolume` (floats 0-1, défaut 1) et
    expose un event `Changed`. Nommé `VolumeSettings` plutôt que
    `AudioSettings` pour éviter toute collision avec la vraie classe
    statique `UnityEngine.AudioSettings`.
  - **Master Volume est le seul des trois à faire quelque chose
    d'audible dès maintenant** : `GameBootstrap.ApplyVolumeSettings`
    l'applique à `AudioListener.volume` (qui atténue TOUTE la scène,
    même sans le moindre clip chargé) à chaque changement, plus une
    fois au lancement. Music/SFX n'ont pas de bus séparé sans
    `AudioMixer` pour les recevoir — ils sont donc bien persistés et
    prêts à l'emploi, mais n'ont aucun effet audible pour l'instant
    (documenté en détail dans le commentaire de `VolumeSettings`).
  - Nouveau `SettingsView` (overlay plein écran, même pattern Build/
    Show/Hide que `TutorialView`/`ChallengeSelectView`), avec 3
    rangées volume + une rangée checkbox, toutes alignées sur la même
    grille à 3 colonnes (label/contrôle/valeur). Les 3 sliders sont de
    vrais `UnityEngine.UI.Slider` (les premiers du projet — toutes les
    barres du HUD existantes sont des fill-rects codés à la main,
    jamais draggables) construits à partir des sprites Colorful UI
    existants (`UISprites.BarTrack` + 3 fills de couleurs différentes
    + un handle rond `Ellipse 20`) ; la checkbox daltonisme est un
    simple bouton carré (aucun sprite de coche dans le pack Colorful
    UI) teinté + un "X" littéral quand coché, branché directement sur
    `ColorblindMode.Toggle()` — exactement le même état que la
    touche C, pas un état séparé.
  - Ouvert via la touche **Échap** (`SettingsView.Toggle()`), même
    convention "toujours accessible, pas juste en éditeur" que Tab/C/H
    — mention ajoutée aux deux endroits où les autres raccourcis sont
    déjà documentés (`HudView`'s bullet-point baseline, la ligne de
    fermeture de `TutorialView`).
- **Pulse au hover sur les tuiles du titre du main menu** — demande
  explicite de suivi : "j'aimerais rajouter le petit pulse on hover
  dans le nom dans le menu". `TitleTileView` gagne exactement le même
  pulse (constantes/coroutine identiques : 0.28s, pic d'échelle 1.18,
  40% montée / 60% descente) que `GridCellView.Pulse` — déclenché dans
  `OnPointerEnter` juste après le retint de couleur, sur la même
  logique stop-et-relance qu'un pulse re-déclenché en cours d'animation
  (survoler rapidement plusieurs fois relance proprement sans jamais
  laisser l'échelle bloquée hors de 1).
- **Icône losange au lieu du texte "Lueur:"** — demande explicite après
  avoir vu les maquettes de la page Itch : "au lieu de marquer Lueur:
  dans le jeu tu peux retirer Lueur et mettre le petit losange orange
  comme dans ton screenshot 4" (le mockup `gameplay.png`, qui affichait
  un losange doré suivi du nombre). Aucun sprite gemme/losange
  n'existant dans le pack Colorful UI, l'icône est un simple carré
  (`Image` uni) teinté `VisualDefaults.GoldenColor` et pivoté à 45°.
  Appliqué aux deux endroits qui affichaient ce texte : `HudView`
  (readout principal, 44pt) et `ShopView` (sous-titre du shop, 20pt).
  Dans les deux cas, icône + nombre vivent dans un même conteneur
  `HorizontalLayoutGroup` + `ContentSizeFitter` (même pattern que le
  conteneur de la main dans `HandView`) plutôt qu'un décalage fixe,
  pour que la paire reste centrée peu importe le nombre de chiffres.
  `HudView.LueurLabelTransform` (la cible des popups Lueur volants)
  pointe maintenant vers ce conteneur plutôt que vers le seul texte, et
  `PulseLueurRoutine` anime le conteneur entier — icône et nombre
  pulsent ensemble comme une seule unité visuelle.
- **Nouveau style de bouton — pilule plate, partout** — demande
  explicite après avoir vu les maquettes de la page Itch : "j'aime
  vraiment beaucoup la version des boutons que tu as fait, peux-tu les
  uploader dans le git et remplacer mes boutons existent". Les
  maquettes utilisaient un simple bouton "pilule" (couleur plate +
  léger bandeau plus sombre en bas, via `box-shadow: inset`) très
  différent du sprite `blueButton.png`/`red_btn.png` du pack Colorful
  UI (bevel 3D, reflet brillant). Génère deux nouveaux sprites 9-slice
  via Python/Pillow (`make_button_sprites.py`, pas commité — script
  jetable de génération, comme pour les mockups Itch) :
  `Assets/Resources/Icons/pill_button_blue.png` (teinte
  `UITheme.ButtonSelected` #65aed6) et `pill_button_danger.png`
  (`UITheme.Danger` #b56d7f), chacun 160×48, bordures gauche/droite de
  24px (stadium complet à hauteur pleine, `spriteBorder: {24,0,24,0}`
  dans le `.meta`) — nouveaux assets du projet plutôt que d'écraser les
  fichiers du pack vendored, même convention que `GoldenTile.png`/
  `LockedTile.png` déjà dans ce dossier. Hauteur canvas choisie (48)
  pour rester proche de la plupart des boutons réels du jeu (32-56px)
  et minimiser la distorsion elliptique des coins arrondis qu'un
  redimensionnement vertical important provoquerait (aucune bordure
  haut/bas définie, donc toute la texture s'étire verticalement d'un
  seul bloc). Bordure 24px vérifiée sûre même pour le plus petit bouton
  du jeu (les pilules de combo à 84px de large dans `ComboView`).
  `UISprites.ChooseButtonBackground`/`CancelButtonBackground` pointent
  maintenant vers ces nouveaux fichiers au lieu du pack Colorful UI —
  **aucun site d'appel n'a eu besoin d'être modifié** (15 boutons à
  travers 12 fichiers changent d'apparence automatiquement, la couleur
  étant déjà cuite dans le sprite exactement comme avant).
- **Carousel de modificateur de départ** — demande explicite : "j'aimerais
  qu'au départ d'une run, il y ait un carousel qui choisissent un
  modifier au hasard, comme pour dicter une stratégie initiale que le
  joueur devra utiliser". Nouvelle méthode `RunManager.GrantStartingModifier()`
  qui pioche un modificateur uniformément au hasard dans tout le
  catalogue (aucune exclusion "déjà possédé" nécessaire, une run neuve
  n'en tient aucun) et l'ajoute directement à `ActiveModifiers` —
  volontairement **pas** appelée depuis le constructeur de `RunManager`
  (elle est appelée explicitement par `GameBootstrap.StartNewRun`, juste
  avant `RefreshAll`), pour que chaque test existant qui suppose une run
  fraîche à 0 modificateur continue de passer sans y toucher. Ne met pas
  à jour `_lastPurchasedModifierId` non plus : ce modificateur est offert
  gratuitement, pas acheté, donc le tout premier achat de Copieur en shop
  n'a toujours rien à copier — comportement inchangé, vérifié par un
  nouveau test dédié.

  Côté présentation, `ModifierCarouselView` (calqué sur le pattern
  overlay bloquant de `UpgradeRevealView`) affiche un bandeau ("reel")
  horizontal de badges de modificateurs (`ModifierBadgeFactory`, 22 au
  total) qui défile sous un cadre fixe doré, ralentit avec un easing
  cubique (comme toutes les autres animations "juice" du jeu, mais sur
  une durée bien plus longue — 2.4s — pour vraiment se lire comme un
  vrai spin) et s'arrête exactement sur le dernier badge : celui du
  modificateur réellement accordé par `GrantStartingModifier` (le tirage
  Core est déjà résolu avant même que le spin ne commence — le suspense
  est purement visuel, comme toutes les autres reveal de ce jeu). Une
  fois arrêté, la carte complète du modificateur (nom/icône/description)
  s'affiche en dessous via le même `ModifierCardFactory.BuildContents`
  que `UpgradeRevealView.ShowModifierGrant` utilise déjà pour la reveal
  "Random Modifier" du shop — même langage visuel entre les deux gains
  de modificateur aléatoire du jeu. Affiché une fois à chaque début de
  run (`StartNewRun`, donc autant pour la toute première run que pour
  chaque "New Run" suivant), jamais pour la run jetable construite dans
  `Awake` (jamais réellement jouée). L'affichage de `TutorialView` au
  tout premier lancement est différé jusqu'à la fermeture du carousel
  (`OnModifierCarouselDismissed`) plutôt que montré en même temps,
  puisque les deux sont des overlays plein écran bloquants qui se
  seraient sinon superposés.
- **Main menu dans sa propre scène** — demande explicite après avoir
  testé le menu : "j'aurais aimé qu'il soit dans une scene a part".
  Auparavant `MainMenuView` était construit à l'intérieur de la même
  scène que le reste du jeu (`Assets/Scenes/Main.unity`, via
  `GameBootstrap`) et simplement affiché/masqué comme un overlay parmi
  tous les autres. Nouvelle scène `Assets/Scenes/MainMenu.unity`
  (Caméra + AudioListener identiques à `Main.unity`, plus un unique
  GameObject "MainMenuBootstrap") et son propre script
  `MainMenuBootstrap.cs`, qui reproduit exactement le setup
  Canvas/CanvasScaler/EventSystem/`AnimatedBackgroundView` de
  `GameBootstrap.BuildCanvas` pour que la transition entre les deux
  scènes soit invisible. Son bouton "Jouer" appelle maintenant
  `SceneManager.LoadScene("Main")` plutôt que de simplement masquer
  `MainMenuView` et révéler `ChallengeSelectView` dans la même scène.
  `GameBootstrap` n'a donc plus de référence à `MainMenuView` du tout :
  son `Awake()` montre directement `ChallengeSelectView`, exactement
  comme le faisait avant `OnMainMenuPlayClicked` (méthode supprimée).
  Les deux scènes sont enregistrées dans
  `ProjectSettings/EditorBuildSettings.asset` (`MainMenu.unity` en
  premier, `Main.unity` en second) pour qu'un vrai build démarre bien
  sur le menu.
- **Titre du menu en deux blocs d'épaisseur** — demande explicite dans
  le même message : "que le titre soit en deux blocs d'épaisseur".
  `MainMenuView.BuildTitle` faisait correspondre une tuile à chaque
  cellule remplie de la police matricielle 5×7 de `TitleTileFont`. Le
  nouveau `const int Thickness = 2` fait qu'une cellule remplie devient
  maintenant un cluster de `Thickness x Thickness` tuiles (un simple
  agrandissement "nearest-neighbor" du bitmap de la police, pas un
  redessin des lettres) : chaque trait qui faisait 1 tuile d'épaisseur
  en fait maintenant 2, sans toucher à `TitleTileFont`. Chaque tuile du
  cluster reste indépendante (sa propre couleur aléatoire au départ,
  son propre hover-recolor via `TitleTileView`) — même interactivité
  qu'avant, juste plus de tuiles, plus petites à l'échelle du logo
  entier. Effet de bord assumé : le logo entier double aussi de taille
  (largeur et hauteur), ce qui se justifie bien pour un écran-titre sans
  autre élément de HUD à côté. Décalage vertical du titre ajusté de 60 à
  110 pour garder le même espacement au-dessus du bouton "Jouer" une
  fois le titre deux fois plus haut.
- **Corrections sur `ModifierCarouselView`** — retours explicites après
  capture d'écran du carousel de modificateur de départ : "Modificateur
  de depart est en francais, pas en anglais, il n'est pas centré" puis
  "il devrait y avoir des modifier après pour vraiment montrer le
  random". Trois bugs distincts, tous corrigés :
  1. Titre traduit en anglais ("Starting modifier") — convention du
     projet, le texte in-game reste en anglais même si la conversation
     se fait en français.
  2. Le badge gagnant était placé au tout dernier index du reel
     (`ReelLength - 1`), et `SpinRoutine`'s `endX` alignait ce dernier
     badge sur `x = 0`, c'est-à-dire le bord GAUCHE du viewport — pas
     son centre, où se trouve le cadre doré. Le badge gagnant
     apparaissait donc collé au bord gauche du panneau violet au lieu
     d'être centré (la capture d'écran le montrait clairement à moitié
     coupé par le masque). Corrigé : `endX = ReelWidth / 2f -
     WinningIndex * BadgeSpacing`, qui tient compte de l'écart entre le
     bord gauche du viewport (où le reel est ancré) et son centre (où
     est le cadre).
  3. Le cadre doré lui-même ne s'affichait jamais du tout — il était
     construit comme un `Outline` posé sur une `Image` de couleur
     `Color.clear`. L'effet `Outline`/`Shadow` d'Unity multiplie
     l'alpha de sa propre couleur par l'alpha du Graphic de base ; à
     alpha 0 sur ce dernier, le résultat est un alpha 0 dans tous les
     cas, donc rien ne se dessine — piège Unity déjà connu et déjà
     évité ailleurs dans le projet (`ModifierBadgeFactory` n'ajoute son
     propre `Outline` que quand `showBackground` est vrai, jamais sur
     un badge à fond `Color.clear`). Remplacé par
     `BuildHighlightFrame` : 4 barres pleines (haut/bas/gauche/droite)
     qui forment un cadre creux, sans dépendre du tout de l'effet
     `Outline`.
  4. Le badge gagnant se trouvait aussi être le tout dernier élément du
     reel, donc une fois le spin arrêté, plus rien ne défilait après —
     ça se lisait comme mis en scène plutôt que vraiment aléatoire.
     Nouveau `WinningIndex = ReelLength - 6` : le gagnant est maintenant
     placé quelques crans avant la fin du reel (pas le tout dernier),
     laissant une poignée de badges de remplissage visibles après lui
     une fois le spin arrêté.
- **Titre du menu : moins de tuiles, plus grandes ; boutons Settings et
  Exit manquants** — retour explicite après capture d'écran du menu
  principal : "Divize par deux le nombre de petit carré dans le titre
  mais multiplie par deux la taille des tuiles. D'ailleurs il manque le
  bouton pour les settings et le bouton Exit". Deux changements
  indépendants :
  1. `MainMenuView` : `Thickness` (le cluster de tuiles par cellule de
     police introduit pour "deux blocs d'épaisseur") repasse de 2 à 1,
     et `TileSize` double de 14 à 28 — moitié moins de tuiles, chacune
     deux fois plus grande, au lieu de 4x plus de tuiles à la taille
     d'origine. Le mécanisme `Thickness` reste en place (fonctionne
     correctement à 1, juste une boucle interne qui ne fait plus qu'une
     itération) plutôt que d'être retiré, au cas où l'épaisseur soit
     retouchée à nouveau plus tard. Décalages verticaux du titre/bouton
     "Jouer" réajustés pour la nouvelle hauteur du logo (208 au lieu de
     222) et pour faire de la place aux deux nouveaux boutons en
     dessous.
  2. Le menu principal vivant maintenant dans sa propre scène
     (`MainMenuBootstrap`, voir plus haut), il n'avait plus aucun moyen
     d'ouvrir les réglages (avant, seulement via Échap, et uniquement
     dans la scène de jeu) ni de quitter le jeu. `MainMenuView` gagne
     deux nouveaux boutons ("Settings", "Exit", sous "Jouer") et deux
     nouveaux événements (`SettingsClicked`, `ExitClicked`) — `MainMenuView`
     reste responsable uniquement des events, exactement comme
     `PlayClicked` déjà géré par `MainMenuBootstrap`.
     `MainMenuBootstrap` construit sa propre instance de `SettingsView`
     (un overlay autonome, sans état propre au-delà des classes statiques
     `VolumeSettings`/`ColorblindMode` déjà persistées via PlayerPrefs —
     donc sûr d'en construire une seconde instance dans cette scène en
     plus de celle de `GameBootstrap`) et l'ouvre/ferme au clic sur
     "Settings" (`SettingsView.Toggle()`), et appelle
     `Application.Quit()` au clic sur "Exit" (avec le
     `UnityEditor.EditorApplication.isPlaying = false` habituel sous
     `#if UNITY_EDITOR`, `Application.Quit()` seul étant un no-op dans
     l'Éditeur).
- **Ordre de construction Settings/menu inversé** — retour explicite
  après capture d'écran de l'overlay Settings ouvert par-dessus le menu
  principal : "Il faut hide certains éléments du menu lorsqu'on est
  dans les settings". La capture montrait les boutons "Jouer"/
  "Settings"/"Exit" du menu principal parfaitement visibles (et donc
  cliquables) PAR-DESSUS l'overlay Settings, au lieu d'être cachés
  derrière. Cause : dans `MainMenuBootstrap.Awake`, `_settingsView`
  était construit AVANT `_mainMenuView` — en uGUI, un sibling construit
  plus tard se dessine par-dessus les précédents, donc les boutons du
  menu (construits après) rendaient bien au-dessus de l'overlay
  Settings (construit avant), l'inverse de ce qu'il fallait. Corrigé en
  inversant l'ordre (menu d'abord, Settings ensuite) — exactement
  l'ordre déjà utilisé dans `GameBootstrap` pour la même raison. Aucun
  changement nécessaire côté opacité du fond de `SettingsView`
  (`Color(0,0,0,0.88f)`, la même semi-transparence que tous les autres
  overlays du jeu) : le vrai bug était l'ordre des siblings, pas le fond
  lui-même.
- **Le badge du modificateur de départ apparaissait dans le panneau
  avant la fin du carousel** — retour explicite, confirmé par capture
  d'écran montrant le badge "AP" déjà visible dans le panneau
  "MODIFIERS" à gauche pendant que le carousel affichait encore sa
  reveal (avant même de cliquer OK) : "le starting modifier apparait
  avant même qu'il soit sélectionné dans le caroussel, il ne doit
  apparaitre qu'après". Cause : `GameBootstrap.StartNewRun` appelait
  `RunManager.GrantStartingModifier()` (qui ajoute le modificateur à
  `ActiveModifiers` immédiatement, côté Core) AVANT `RefreshAll()` —
  qui rafraîchit entre autres `ModifierPanelView` avec l'état courant
  de `ActiveModifiers`, déjà mis à jour à ce moment-là. Corrigé en
  inversant l'ordre : `RefreshAll()` tourne maintenant avant le grant
  (le panneau reflète donc l'état vide d'avant-grant), et un nouveau
  `_modifierPanelView.Refresh(_run.ActiveModifiers)` dans
  `OnModifierCarouselDismissed` ne rafraîchit le panneau qu'une fois le
  carousel fermé (clic sur OK) — le badge n'apparaît dans la liste
  qu'après la reveal, jamais pendant.
- **Bloc du carousel de modificateur pas centré verticalement** —
  retour explicite avec capture d'écran montrant le bloc titre/reel/
  carte/OK clairement décalé vers le bas de l'écran, pas centré.
  Cause : `LayoutTitleAndViewport` ne centrait que le titre + le
  viewport du reel (`TitleHeight + BlockSpacing + ReelHeight`) sur
  `CanvasHeight`, sans tenir compte de la carte de reveal ni du bouton
  OK — `LayoutCardAndOk` les empilait ensuite simplement en dessous,
  sans jamais recalculer le centrage pour le bloc complet. Comme la
  hauteur de la carte varie selon la longueur de la description du
  modificateur (`ModifierCardFactory.TotalHeight`), le bloc entier
  finissait toujours décalé sous le vrai centre, d'autant plus que la
  carte est haute. Remplacé par `LayoutFullBlock(cardHeight)`,
  appelée depuis `RevealCard` une fois que `cardHeight` est enfin
  connu : elle recalcule le centrage sur la hauteur totale réelle
  (titre + reel + carte + OK, espacements inclus) et repositionne les
  quatre éléments d'un coup. `LayoutTitleAndViewport` reste utilisée
  telle quelle pendant le spin (avant que la carte n'existe), où
  centrer juste titre+reel est correct puisque rien d'autre n'est
  encore affiché à ce moment-là.
- **La carte de reveal du carousel défile en même temps que le reel**
  — demande explicite après capture d'écran, puis clarification une
  fois le premier essai posté dans le mauvais endroit : "l'endroit ou
  on affiche le starting modifier j'aimerais qu'il fasse défiler les
  modifiers du caroussel en même temps, c'est possible?", puis "Je
  parlais de faire afficher le modifier dans le rectangle sous le
  carrousel pas dans la liste. La liste doit être hidden en
  attendant". Premier essai (revert complet) : un événement
  `ModifierCarouselView.ReelPassed` relié à un nouveau
  `ModifierPanelView.ShowSpinPlaceholder`, montrant le badge courant du
  reel dans la liste "MODIFIERS" à gauche — pas ce qui était demandé,
  et contraire au fix précédent qui gardait justement cette liste vide
  jusqu'à la fermeture du carousel. Retiré entièrement (événement,
  méthode, câblage dans `GameBootstrap`).

  Implémentation correcte : la carte "SMALL FORMAT / PF / ..." déjà
  affichée sous le reel une fois le spin arrêté se met maintenant à
  jour en TEMPS RÉEL pendant tout le spin, pas seulement à la toute
  fin. `RevealCard` (qui ne construisait la carte qu'une fois, à
  l'arrêt) devient `UpdateCard(ModifierId)`, appelable à répétition —
  elle détruit/reconstruit le contenu de la carte et relance
  `LayoutFullBlock` à chaque appel, puisque la hauteur de la carte
  varie selon la description du modificateur affiché. `SpinRoutine`
  l'appelle à chaque fois que l'index actuellement centré sous le cadre
  doré change (même calcul que `endX`, résolu dans l'autre sens :
  position → index), donc la carte montre toujours exactement le même
  modificateur que celui qui défile visuellement dans le reel juste
  au-dessus, jamais un tirage indépendant. Le bouton OK, lui, reste
  masqué jusqu'à l'arrêt réel du spin (pour ne pas pouvoir fermer en
  plein spin) ; un appel `UpdateCard(granted)` de sécurité juste après
  le snap final de position garantit que la carte affiche exactement le
  bon modificateur même en cas de dérive flottante en fin de coroutine.
  `LayoutTitleAndViewport` (qui ne centrait que titre+reel avant que la
  carte n'existe) est devenue du code mort une fois la carte visible
  dès le tout premier tick du spin — supprimée, `LayoutFullBlock`
  couvrant maintenant tous les cas dès `Show()`.
- **Icône Lueur au lieu du texte "Buy" dans le shop** — demande
  explicite : "au lieu d'afficher Buy, met l'icon de lueuer". Le
  bouton d'achat affichait "Buy (123)" en texte brut ; `BuildBuyButton`
  laisse maintenant le label natif du bouton vide et ajoute un
  conteneur "Price" (`HorizontalLayoutGroup` + `ContentSizeFitter`,
  exactement le même motif que le losange doré + nombre déjà utilisé
  pour le sous-titre Lueur du shop et le HUD) centré sur le bouton :
  losange orange tourné à 45° (`VisualDefaults.GoldenColor`) suivi du
  prix, en `UITheme.TextPrimary` à la même taille que l'ancien texte du
  bouton. "Sold" reste du texte brut une fois acheté (plus de prix à
  afficher). Icône et texte du prix en `raycastTarget = false` pour ne
  jamais interférer avec le clic du bouton parent.
- **Highlight de la ligne/colonne qui serait cleared en hover** —
  demande explicite : "Lorsqu'on a une pièce dans nos mains et que la
  potentielle position pourrait Line clear, j'aimerais qu'on fasse un
  highlight de la ligne qui serait cleared". Nouvelle méthode Core
  `GridManager.PreviewClearedLineCells(shape, anchorX, anchorY)` — même
  esprit que `PreviewGroup` (aperçu pur, sans muter l'état de la
  grille) : réutilise exactement la même règle de complétion que
  `CheckAndClearLines` (`IsRowComplete`/`IsColumnComplete`, via deux
  nouvelles variantes `...WithFootprint` qui traitent en plus les
  cellules de la pièce hypothétique comme remplies) pour dire quelles
  lignes/colonnes complèteraient si la pièce survolée était posée là.
  Un highlight séparé plutôt que de réutiliser le tint vert/rouge de
  `SetHoverTint` : la plupart des cellules d'une ligne qui clear sont
  déjà remplies avec leur vraie couleur, teinter par-dessus aurait
  brouillé cette couleur pour rien. `GridCellView` gagne un nouveau
  calque `LineClearOverlay` (construit au-dessus de Background/FillTile
  mais sous tous les badges pour qu'ils restent lisibles) et
  `SetLineClearPreview(bool)` pour le montrer/cacher ; réinitialisé à
  chaque vrai `ApplyState`, comme `InvalidMarker`. `GridView` collecte
  les cellules touchées dans une nouvelle liste
  `_lineClearPreviewCells` (distincte de `_hoveredFootprint`, puisque
  la ligne complète déborde largement du footprint de la pièce) et les
  réinitialise dans `ClearHover`. 4 nouveaux tests EditMode pour
  `PreviewClearedLineCells` (plateau vide, ligne qui compléterait sans
  muter la grille, ligne qui reste incomplète, ligne ET colonne qui
  complètent en même temps).

  Suivi immédiat, demande explicite : "Au lieu de highlight la tuile
  au complet, est-ce qu'on peut highlight seulement le contour".
  `LineClearOverlay` était au départ un carré translucide doré plein
  cellule (`VisualDefaults.GoldenColor` à 45% d'alpha) — remplacé par
  `GridView.BuildLineClearBorder` : 4 fines barres (3px, ancrées sur
  chaque bord de la cellule plutôt que dimensionnées en dur, donc
  toujours parfaitement calées quelle que soit la taille réelle de la
  cellule) formant un contour creux, exactement le même principe que
  le cadre doré de `ModifierCarouselView` (voir `BuildHighlightFrame`,
  plus haut) — pas un composant `Outline` d'Unity, pour la même raison
  déjà documentée là-bas : son effet multiplie sa propre couleur par
  l'alpha du Graphic de base, donc rien ne s'affiche s'il n'y a pas de
  remplissage plein sous-jacent. `_lineClearOverlay` change de type
  (`Image` → `GameObject`, un simple conteneur autour des 4 barres) ;
  `SetLineClearPreview`/`ApplyState` togglent maintenant ce conteneur
  entier plutôt qu'une seule Image.

- **Reskin complet de la DA (couleurs + contours)** : sur demande explicite,
  à partir d'une capture d'écran de référence (une appli "Journal de bord"
  sans rapport avec le jeu, donnée uniquement comme référence de style —
  "est-ce que tu es en mesure de changer la DA du jeu pour ce screenshot?
  Je parle des couleurs, mais ne touche pas aux 4 couleurs de tuiles"),
  suivi d'un "Les deux" confirmant qu'il fallait à la fois reprendre la
  palette ET les contours noirs épais façon bande dessinée de la
  référence. Les 4 couleurs de pièces (`Data.VisualDefaults.ColorMap` —
  Coral/Teal/Violet/Lime, ainsi que Joker) sont restées intouchées comme
  demandé ; seule la palette de chrome UI (`Presentation.UITheme`) et
  quelques couleurs d'accent adjacentes dans `VisualDefaults`
  (`GoldenColor`, `LockedColor`) ont changé.
  - Palette exacte extraite au pixel près de la capture via Pillow
    (`Image.crop(...).getcolors(...)` triée par fréquence, pas à l'œil) :
    `#12304a` (fond navy), `#fff7e8` (cartes/panneaux/boutons crème),
    `#13212e` (texte/contours quasi-noir), `#ffc53d` (moutarde, bouton
    principal), `#ff6b57` (corail, bouton secondaire/danger).
  - Problème de contraste découvert en cours de route : l'ancienne palette
    n'avait qu'un seul rôle `TextPrimary` (clair) car toutes les surfaces
    (fond violet, panneaux violets, boutons bleus) étaient sombres à
    moyennes. La nouvelle palette inverse ça — panneaux/boutons
    maintenant clairs (texte sombre nécessaire), mais le fond de page
    `Background` reste navy (texte clair nécessaire). `TextPrimary` a
    donc basculé vers le sombre (`#13212e`, cohérent avec la référence où
    le texte est sombre presque partout — sur cartes crème, sur boutons
    moutarde, même sur l'onglet corail), et deux nouveaux rôles
    `TextOnBackground`/`TextMutedOnBackground` (clairs) ont été ajoutés
    pour la minorité de texte posé directement sur le fond navy nu ou sur
    les fonds semi-transparents noirs (`0,0,0,0.88`) des 7 overlays du
    jeu (Settings, Tutorial, ModifierCarousel, TileChoice, DraftView
    sub-choice, ChallengeSelect, UpgradeReveal) — appliqué titre par
    titre/label par label à chaque vue concernée.
  - Contours épais "comic" : nouveau `UIFactory.AddThickOutline(Image,
    Color, float thickness = 3f)`, qui réutilise le composant `Outline`
    natif d'Unity (la même technique 4-copies-en-diagonale déjà utilisée
    pour les petits badges du jeu, juste avec une épaisseur plus grande),
    valide ici car chaque cible (boutons, cartes) est une Image opaque de
    taille fixe — contrairement au cadre du carrousel ou au contour de
    line-clear ci-dessus, qui avaient besoin d'un contour fait main
    justement parce que `Outline` ne fonctionne pas sur un Graphic
    transparent. Câblé une seule fois dans `UIFactory.FinishButton`, donc
    tous les ~20 boutons du jeu héritent du contour automatiquement sans
    toucher chaque site d'appel ; ajouté explicitement en plus sur les
    principales cartes/panneaux (cartes du shop, carte de challenge,
    panneau de modificateurs, viewport + carte de reveal du carrousel,
    carte de l'UpgradeRevealView, slots de la main, panneau du tooltip),
    en remplaçant au passage plusieurs contours fins codés à la main
    (`Outline` noir à 90% d'alpha, épaisseur 2) qui existaient déjà à
    certains de ces endroits pour rester cohérent avec la nouvelle DA.
  - `AnimatedBackgroundView` (les formes géométriques qui dérivent en
    arrière-plan) n'a nécessité aucun changement : sa teinte est déjà
    dérivée dynamiquement de `UITheme.Background` (`Color.Lerp` vers du
    blanc), donc elle suit la nouvelle couleur de fond automatiquement.

- **Suite du reskin (round 2) : police, panneau de modificateurs, progress
  bars** : sur capture d'écran du jeu après le premier passage du reskin
  ci-dessus, 3 demandes explicites — "Retire les border sur les textes",
  "refaire l'asset de la liste de modifiers toi même avec la bonne palette
  de couleur et des formes géometrique", "idem pour les deux progress bar".
  - Le "contour" sur le texte n'était pas un composant `Outline` (un seul
    site en avait un, `ModifierPanelView`'s index badge, sans rapport avec
    ce qui se voyait partout) mais la police "Digitalt" du pack "Colorful
    UI" elle-même : ses glyphes sont dessinés avec un trait très épais et
    uniforme, qui passait inaperçu sur l'ancienne palette sombre mais
    ressort comme un contour non désiré sur les nouveaux fonds clairs.
    Confirmé en zoomant au pixel près (Pillow) sur "0 / 300", "MODIFIERS"
    et le badge "M4" de la capture fournie. Le pack ne contient aucune
    autre police ; `UIFactory.DefaultFont()` bascule donc sur la police
    intégrée d'Unity (`LegacyRuntime.ttf`) au lieu de charger Digitalt.
  - Panneau des modificateurs (`ModifierPanelView`) et les deux barres de
    progression du HUD (`HudView.BuildBar`) utilisaient encore des sprites
    du pack "Colorful UI" (`panel_bg` cyan, `progress_bar (1)` + ses fills
    bleu/violet) — ces sprites gardent leurs propres couleurs peu importe
    la palette de `UITheme`, puisque `CreateSlicedImage` les affiche à
    teinte blanche (donc "pas de teinte du tout"), ce qui expliquait
    pourquoi ces 3 éléments étaient restés visuellement à l'ancienne DA
    malgré le reskin précédent. Les trois sont maintenant construits comme
    de simples rectangles plats (déjà le vocabulaire "formes géométriques"
    utilisé pour `AnimatedBackgroundView`) dans la palette `UITheme`, avec
    le même contour épais que le reste de la DA : le panneau devient un
    rectangle crème avec un bandeau d'en-tête moutarde (`UITheme.
    ButtonSelected`) portant "Modifiers", et chaque barre devient un
    rectangle-piste crème avec un rectangle-fill par-dessus (moutarde pour
    le score, menthe `UITheme.Success` pour les pièces restantes) —
    remplace aussi la forme "pilule arrondie" par un rectangle net, plus
    cohérent avec des barres qui touchent déjà les bords de l'écran à
    plat. Le texte de ces deux barres repasse en sombre (`TextPrimary`)
    puisqu'il repose maintenant sur un fond clair au lieu du sprite violet
    foncé d'origine. `UISprites.ModifierPanelBackground` (devenu inutilisé)
    est supprimé ; `BarTrack`/`ScoreBarFill`/`PiecesBarFill` sont conservés
    puisque `SettingsView` s'en sert encore pour ses sliders de volume.

- **Suite du reskin (round 3) : ajustements après capture d'écran du
  panneau de modificateurs reconstruit** : sur nouvelle capture, 2 demandes
  explicites — "la liste de modifiers devrait être légèrement plus bas, il
  y a un petit overlap" et "Peux tu mettre un petit losange sous le
  chiffre avec le modifier" — plus une 3e sur le HUD, "Le losange de lueur
  est legerement trop gros" (une 4e remarque, "Tu n'utilise plus la font
  spéciale qu'on utilisait avant", est restée sans action : c'est le
  changement de police du round précédent qui a réglé le problème de
  bordure sur le texte, donc un constat plutôt qu'une nouvelle demande).
  - `ModifierPanelView` posait ses 2 colonnes de badges directement collées
    au bandeau d'en-tête (`_rowsContainer` décalé d'exactement
    `HeaderHeight`, sans marge) — leurs contours épais respectifs se
    touchaient. Nouvelle constante `HeaderRowGap` (12px) insérée entre les
    deux, `PanelHeight` recalculée en conséquence pour que le panneau
    garde la bonne hauteur totale.
  - Le petit numéro d'ordre en haut à gauche de chaque badge (position
    dans la liste, utilisée pour l'ordre de scoring) avait son propre
    `Outline` texte pour rester lisible peu importe la couleur du badge
    dessous — remplacé par un petit losange moutarde (`VisualDefaults.
    GoldenColor`, même carré-pivoté-45° que l'icône Lueur du HUD) derrière
    le chiffre, plus cohérent avec le reste de la DA (plus aucune bordure
    de texte nulle part) et reprenant le même motif "losange" déjà associé
    à Lueur ailleurs dans l'écran.
  - Icône losange de Lueur (`HudView`) réduite de 22px à 18px (badge de
    layout 34→28) pour rester proportionnée au chiffre à côté.

- **Retour sur la police (round 4)** : correction explicite après le
  changement de police du round 2 — "La font est la Assets/Resources/
  Colorful_UI/colorful/font". `UIFactory.DefaultFont()` recharge donc
  "Digitalt" (au lieu de la police intégrée d'Unity utilisée entre-temps).
  Le pack ne contenant qu'un seul fichier de police (`Digitalt.otf`/
  `.ttf`, confirmé par un listing complet du dossier), l'épaisseur de
  trait qui donnait l'impression d'une "bordure" sur le texte fait partie
  intégrante de son dessin — ce n'était pas un composant `Outline` séparé
  qu'on pouvait simplement retirer en gardant la police. Documenté tel
  quel dans le code (`UIFactory.DefaultFont`) pour que ce compromis reste
  visible si le sujet revient.

- **Losange derrière les popups de score + texte du combo en beige
  (round 5)** : 2 demandes explicites — "mettre un petit losange derrière
  les pop up de score avec la couleur un peu beige du background de la
  liste de modifiers" et "les textes de scores en bas de la grille soit de
  la couleur beige parlé plus haut", confirmée par une capture montrant le
  total "10" de `ComboView` presque illisible (texte sombre sur le fond
  navy nu).
  - `FeedbackLayer.SpawnPopup` (le "+N" qui flotte sur une case au
    scoring) enveloppe maintenant son texte dans un petit conteneur
    partagé avec un losange `UITheme.Panel` (même motif carré-pivoté-45°
    que l'icône Lueur/le badge d'index des modificateurs) derrière —
    `AnimatePopup` anime la position du conteneur et l'alpha du losange en
    même temps que celui du texte, pour qu'ils apparaissent/disparaissent
    ensemble. `SpawnFlyingPopup` (les popups Lueur, qui volent vers le HUD)
    n'est pas concerné — seuls les "pop up de score" au sens strict
    (chips/mult/golden/line-clear, via `SpawnPopup`) le sont.
  - `ComboView`'s `_totalText` (le total chips×mult) et le label "x" entre
    les deux pastilles utilisaient `UITheme.TextPrimary` (sombre) alors
    qu'ils flottent directement sur le fond navy nu du canvas (`ComboView`
    n'a pas de panneau propre derrière lui, contrairement à la plupart du
    texte déjà passé en revue lors des rounds précédents) — passés à
    `UITheme.Panel` (beige). Les textes des 2 pastilles elles-mêmes
    (`_chipsText`/`_multText`, en blanc sur fond bleu/rouge saturé)
    restent inchangés, déjà suffisamment lisibles.

- **Ajustements de taille (round 6)** : 2 demandes explicites — "Le
  losange de popups de score est trop gros, réduit le" et "Le texte de
  combo total devrait être 50% plus gros et quelques pixel plus bas".
  - `FeedbackLayer.SpawnPopup`'s diamond passe de 40px à 26px.
  - `ComboView._totalText` passe de 30 à 45 (police 50% plus grosse,
    `totalLayout.preferredHeight` réajusté 36→54 en conséquence) ; un
    padding top de 6px sur le `VerticalLayoutGroup` du root le décale
    légèrement plus bas dans son bloc.

- **Disabled state des boutons (round 7)** : "Les disabled states de
  boutons dans le shop ne sont pas beau, est-ce que tu peux l'améliorer",
  confirmé par une capture montrant le bouton "Buy" désactivé (fonds
  insuffisants) en gris-bleu terne et boueux à côté des boutons actifs
  cyan vif. Cause : `UIFactory.FinishButton`'s `colors.disabledColor`
  était blanc à 40% d'alpha — un `Selectable` en `ColorTint` REMPLACE la
  couleur du `targetGraphic` par cette valeur (il ne la multiplie pas
  avec la couleur normale), donc le bouton devenait semi-transparent et
  se mélangeait avec tout ce qu'il y avait derrière (carte crème, overlay
  sombre...), un résultat différent et boueux selon le contexte au lieu
  d'un état "désactivé" propre et prévisible. Remplacé par un gris neutre
  **opaque** (`0.62, 0.62, 0.62, 1`) — un seul changement dans
  `FinishButton`, donc corrige automatiquement tous les boutons
  désactivés du jeu (pas seulement le shop), cohérent avec le contour
  épais (qui reste net puisque l'alpha du graphique reste à 1) et avec le
  texte/icône par-dessus (le label sombre `UITheme.TextPrimary` et
  l'icône losange dorée du prix restent lisibles sur un gris moyen).

- **Gap ComboView (round 8)** : "Réduit la distance entre le total combo
  et la ligne avec mult", visible sur capture juste après le passage à
  une police 50% plus grosse (round 6). Cause : `ComboView.Build`'s
  `VerticalLayoutGroup` n'activait jamais `childControlWidth`/
  `childControlHeight` (`false` par défaut pour un composant ajouté par
  script) — le `ContentSizeFitter` du root calculait sa hauteur totale à
  partir du `LayoutElement.preferredHeight` de chaque enfant (54 pour
  `_totalText` depuis le round 6), mais le groupe positionnait en réalité
  chaque enfant selon la taille RÉELLE (non contrôlée) de son propre
  RectTransform — un écart qui ne se voyait pas trop tant que
  `preferredHeight` restait petit (36), mais qui est devenu un grand vide
  visible une fois monté à 54. Fixé en activant `childControlWidth`/
  `childControlHeight` sur le `VerticalLayoutGroup`, pour que la taille
  réellement appliquée aux enfants corresponde à celle utilisée pour le
  calcul du `ContentSizeFitter`.

- **Overlap ComboView / barre du bas (round 9)** : "Il y a un overlap là
  (cercle rouge) avec mult et addition de combo", capture à l'appui
  montrant les pastilles chips/mult chevauchant la barre verte des pièces
  restantes en bas d'écran. En corrigeant le gap interne au round
  précédent, la hauteur totale du bloc `ComboView` (padding + total +
  spacing + rangée de pastilles) est passée à 110px — plus grande que les
  105.5px de marge disponible entre le bas de la grille et le haut de la
  barre du bas (voir le commentaire de `comboRect` dans
  `GameBootstrap.BuildUI`), donc le bloc débordait des deux côtés de cette
  marge peu importe où on le centrait. Réduit `TotalRowSpacing` (4→3),
  `totalLayout.preferredHeight` (54→48, encore largement assez pour des
  chiffres à 45pt qui n'ont pas de jambages) et le padding du haut (6→3) —
  nouvelle hauteur totale 100px, avec ~2.75px de marge de chaque côté.

- **Position + pulse du ComboView (round 10)** : "Remonte le encore un
  peu et réduit son pulse de moitié". Padding du haut retrimé 3→2px
  (hauteur totale 99px, ~3.25px de marge de chaque côté au centre exact
  de la marge de 105.5px) puis `comboRect.anchoredPosition.y` remonté de
  120.75 à 123.25 (dans le budget des 3.25px de marge, sans toucher le
  bas de la grille) — gain net côté barre du bas : ~2.75px → ~5.75px de
  marge. `ComboView.PulsePeakScale` (l'agrandissement du "pulse" quand
  chips/mult augmentent) passe de 1.4 à 1.2 — le dépassement au-dessus de
  1x (+0.4) est divisé par 2 (+0.2).

- **Texte trop sombre du header du shop (round 11)** : "''The lueur shop''
  text is way too dark, choose another color from the palette". Cause :
  l'audit texte-sur-fond-sombre du premier round de reskin cherchait
  spécifiquement `new Color(0f, 0f, 0f, 0.88f)` (l'alpha des 7 overlays
  d'origine) — `ShopView` et `DeckView` utilisent un alpha légèrement
  différent (0.82) pour leur propre overlay, donc n'avaient jamais été
  repérés par ce grep et gardaient `UITheme.TextPrimary`/`TextMuted`
  (sombres) sur un fond sombre. Trouvé en listant TOUTES les variantes
  `new Color(0f, 0f, 0f, 0.XXf)` du dossier plutôt qu'une seule valeur
  fixe. Corrigés vers `TextOnBackground`/`TextMutedOnBackground` :
  `ShopView`'s "The Lueur Shop" header, ses labels de section "Modifiers"/
  "Upgrades", son hint "Tab: view piece deck", et `DeckView`'s header
  "Your Deck" + son compteur total — le texte À L'INTÉRIEUR des cartes
  (claires, `UITheme.Panel`/`ButtonIdle`) de ces deux vues reste en
  `TextPrimary`/`TextMuted` sombre, déjà correct.

- **Budget de pièces inutilisé converti en Lueur** : problème de balance
  signalé explicitement — "si le joueur a des trop bon modifiers trop tôt
  dans la game, il n'a pas assez de temps pour récolter des lueurs", avec
  la solution donnée directement : "Chaque tuile non utilisé dans une
  round est +1 lueur", plus une animation demandée explicitement ("une
  animation de +1 lueur qui part de la progress bar d'en bas vers le
  compteur de lueur tout en faisant descendre de compteur de tuile
  restante").
  - Core (`RunManager.EvaluateRoundEnd`) : dès qu'une manche se termine
    par quota atteint (avant la branche victoire/shop), `Lueur +=
    PiecesRemainingThisRound` — chaque pièce du budget non jouée vaut
    donc exactement +1 Lueur. Suit la même convention que tout le reste
    du scoring dans ce projet : le Core calcule l'état final
    INSTANTANÉMENT (`Lueur` contient déjà le bonus), la Presentation se
    charge seule de rejouer une révélation progressive. Nouveau champ
    `LastRoundEndLueurBonus` (lu une seule fois par la Presentation,
    remis à 0 dans `StartRound`) retient le montant du bonus pour que la
    séquence d'animation sache combien de "+1" jouer.
  - Presentation (`GameBootstrap.PlayRoundEndLueurBonusSequence`,
    nouvelle coroutine appelée par `HandleStateTransition` avant
    `_shopView.Show` quand `LastRoundEndLueurBonus > 0`) : boucle une
    fois par pièce inutilisée — décrémente la barre du bas
    (`HudView.SetPieces`, méthode rendue publique, ex-`UpdatePieces`),
    fait voler un popup "+1" depuis la barre du bas (nouveau
    `HudView.PiecesBarTransform`) vers le compteur de Lueur en réutilisant
    `FeedbackLayer.SpawnFlyingPopup` (même mécanisme que les popups Lueur
    de groupe en cours de manche), puis incrémente l'affichage de Lueur
    (`SetLueur`, qui pulse déjà tout seul). Le shop n'ouvre qu'une fois la
    séquence terminée. Testé (`RunManagerTests.
    EvaluateRoundEnd_ConvertsUnusedPieceBudgetIntoLueur_WhenQuotaReached`).

- **Écran "Choose your challenge" en carousel** : 2 demandes explicites —
  "j'aimerais qu'on fasse un caroussel avec les challenges au cas ou je
  finis par en avoir plusieurs avec 2 boutons pour aller vers le
  challenge de gauche et pour celui de droite", et "le texte Locked n'est
  pas lisible en jaune". `ChallengeSelectView` construisait avant une
  carte par entrée de `ChallengeCatalog.All`, alignées côte à côte sur une
  largeur fixe — qui se serait resserrée à chaque nouveau challenge
  ajouté. Réécrit en carousel à une seule carte : les éléments d'UI
  (nom/description/statut/bouton Play) sont construits UNE fois et
  rebranchés sur l'entrée courante (`ShowChallengeAt`/`RefreshCurrentCard`)
  plutôt qu'un tableau de cartes — la largeur de l'écran ne dépend donc
  plus jamais du nombre de challenges. Deux boutons flèche ("<"/">",
  `UITheme.PanelLight` + le contour épais habituel) de part et d'autre de
  la carte font défiler l'index avec retour en boucle aux extrémités (vu
  le cadre "carousel" explicite de la demande) ; un petit label "N / M"
  sous la carte indique la position. Le texte "Locked" passe de
  `VisualDefaults.GoldenColor` (jaune, faible contraste sur la carte
  crème claire — lisait bien seulement sur le fond sombre du header
  "Stars") à `UITheme.Danger` (corail, déjà utilisé ailleurs dans la DA
  pour signaler "bloqué/invalide").

- **Ghost de la main resté coincé pendant la nouvelle séquence de fin de
  manche** : bug rapporté explicitement juste après l'ajout de
  `PlayRoundEndLueurBonusSequence` — "Tu ne devrais pas être en mesure de
  sélectionner de tuile pendant cette co-routine là, j'ai été capable et
  maintenant le ghost overlay est stuck sur mon curseur". Cause : cette
  nouvelle coroutine ne touchait ni `_isPlayingPlacementSequence` ni
  `HandView.SetInteractable`, alors que `PlayPlacementSequence` (qui
  s'exécute juste avant) réactive déjà la main à sa toute fin, avant
  d'appeler `HandleStateTransition` — la main restait donc pleinement
  interactive pendant les 1-2 secondes de cette nouvelle animation,
  laissant le joueur sélectionner une pièce (et faire apparaître son
  "ghost" suivant le curseur, voir `HandView.BuildDragGhost`) que rien ne
  venait ensuite cacher, ni l'ouverture du shop juste après. Fixé en
  reprenant exactement le même verrouillage que `PlayPlacementSequence`
  (`_isPlayingPlacementSequence = true` + `HandView.SetInteractable(false)`
  + `ModifierPanelView.SetInteractable(false)` en début de coroutine,
  restaurés à la fin juste avant `_shopView.Show`) — `StartCoroutine`
  exécute le code avant le premier `yield` de façon synchrone dans la même
  frame, donc il n'y a aucune fenêtre où la main redevient interactive
  entre la fin de `PlayPlacementSequence` et le début de celle-ci.

- **Vente de modifiers + Random Modifier bloqué à plein** : 3 demandes
  explicites — "Le joueur devrait pouvoir ''sell modifier'' lorsqu'il
  hover dessus + un input que tu peux choisir", "si le joueur a un random
  modifier comme upgrade et qu'il est full il ne devrait pas pouvoir
  l'acheter", et "Le prix de vente d'un modifier est prix initial-1".
  - `RunManager.SellModifier(index, out refundedLueur)` : retire le
    modifier à `index` dans `ActiveModifiers` et rembourse
    `ModifierPricing.GetPrice(id) - 1` — le prix BASE du catalogue, pas
    le prix escaladé qu'un achat réel en boutique aurait pu coûter, et le
    même montant peu importe comment le modifier a été obtenu (acheté,
    copié via Copieur, ou le modifier de départ gratuit).
  - Input choisi : **X** (touche libre, lit naturellement "retirer/jeter"
    dans la plupart des jeux), toujours actif comme Tab/C/H/Esc — voir
    `GameBootstrap.Update`/`TrySellHoveredModifier`, ajouté aussi à la
    liste de rappels de `HudView.BuildScoringBaseline`. Le survol est
    suivi via `ModifierBadgeDragHandler` (déjà attaché à chaque badge du
    panneau persistant pour le drag/tap-swap), qui implémente maintenant
    aussi `IPointerEnterHandler`/`IPointerExitHandler` et remonte l'index
    survolé à `ModifierPanelView` (`HoveredRowIndex`, `-1` quand le
    panneau est bloqué mid-animation — même verrou que le reste). La
    vente fait voler le remboursement depuis le badge vers le compteur de
    Lueur, comme tout autre gain de Lueur.
  - `RunManager.BuyUpgradeSlot` : l'upgrade "Random Modifier" refusait
    déjà d'accorder un modifier une fois plein (`GrantRandomModifier`
    retourne null), mais l'achat lui-même passait quand même et facturait
    la Lueur pour rien — l'achat échoue maintenant complètement dans ce
    cas précis (seule exception au cap parmi les upgrades, qui l'ignorent
    normalement). `ShopView` reflète l'état à l'écran : bouton grisé,
    label "Full (N)" au lieu du prix, même traitement que les slots de
    modifiers déjà pleins.
  - Testé (`RunManagerTests.SellModifier_RemovesItAndRefundsBasePriceMinusOne`,
    `SellModifier_Fails_ForAnOutOfRangeIndex`, et l'ancien test
    `BuyUpgradeSlot_RandomModifier_GrantsNothing_WhenAlreadyAtTheModifierCap`
    réécrit en `..._Fails_WhenAlreadyAtTheModifierCap` pour refléter le
    nouveau comportement).

- **Reveal du Random Modifier réutilise le carousel de début de run** :
  "Pour l'upgrade random modifier, j'aimerais qu'on utilise l'animation
  carousel comme en début de run" (au lieu de la carte statique que
  `UpgradeRevealView.ShowModifierGrant` affichait). `ModifierCarouselView`
  (déjà utilisée pour le modifier de départ gratuit — voir
  `RunManager.GrantStartingModifier`) était câblée avec un titre "Starting
  modifier" en dur ; `Show` prend maintenant un paramètre `title` optionnel
  (défaut inchangé, donc le site d'appel de début de run n'a rien à
  changer) pour distinguer les deux contextes à l'écran — le nouveau site
  d'appel (achat réel dans `GameBootstrap.OnUpgradeBuyClicked`, plus le
  raccourci debug F8 `DebugTriggerRandomModifierShortcut` qui teste le
  même pipeline) passe "Random modifier". `UpgradeRevealView.
  ShowModifierGrant` devenait alors du code mort (plus aucun appelant) —
  supprimée avec les constantes qu'elle utilisait seule, et `ShowInternal`
  simplifiée (paramètre `showUpgradeRarity` retiré, son seul appelant
  restant — le reveal Joker — passait toujours `true`) ; `UpgradeRevealView`
  ne gère donc plus que Joker désormais, `ModifierCarouselView` gère les
  deux reveals de modifier (départ de run et achat en boutique).

- **Animation d'ajout/retrait dans la liste de modifiers** : "Lorsqu'un
  modifier est ajouter ou retiré de la liste il faut une animation" —
  `ModifierPanelView.Refresh` détruisait et reconstruisait tous les badges
  d'un coup sans transition à chaque appel, y compris pour un simple
  réordonnancement (swap/drag).
  - `Refresh` compare maintenant la liste juste avant et juste après (un
    matching multiset glouton par VALEUR, pas par position — c'est ce qui
    fait qu'un réordonnancement ne compte jamais comme un ajout/retrait,
    et qui gère correctement les ids dupliqués via Copieur) pour savoir
    précisément quelles rangées sont de vraies nouvelles entrées et
    lesquelles disparaissent réellement, par opposition à celles qui
    restent ou bougent juste de position.
  - Un badge nouvellement ajouté apparaît avec un léger effet de rebond
    (même forme que le pulse de score existant — `PulsePeakScale` — mais
    partant de 0 au lieu de 1).
  - Un badge retiré rétrécit et s'estompe sur place au lieu de disparaître
    instantanément : reparenté sur `_root` (avec `worldPositionStays:
    true`, donc sans recalcul de coordonnées) pour jouer son animation
    par-dessus la grille déjà reconstruite, pendant que
    `GridLayoutGroup` peut réorganiser librement les badges restants
    en dessous. Un `CanvasGroup` fait disparaître tout le badge (icône,
    losange d'index, texte compris, pas seulement son image de fond) en
    un seul fondu et bloque le survol/clic/drag pendant l'animation,
    puisqu'il n'existe déjà plus dans `_rowIds`/`_rowBadges` — un clic
    dessus résoudrait contre un index maintenant sans rapport dans la
    liste reconstruite.

- **Le Random Modifier apparaissait avant le carousel, pas après** : "Le
  nouveau random modifier devrait apparaitre dans la liste après avoir
  appuyé sur OK" — même bug que celui déjà corrigé pour le modifier de
  départ ("le starting modifier apparait avant même qu'il soit
  sélectionné dans le caroussel"), réintroduit en réutilisant le carousel
  pour Random Modifier (round précédent) : `OnUpgradeBuyRequested`
  appelait `RefreshAll()` (qui rafraîchit `ModifierPanelView` avec
  `_run.ActiveModifiers`, DÉJÀ à jour puisque `RunManager.BuyUpgradeSlot`
  vient de l'accorder) avant même d'ouvrir le carousel, contrairement au
  flux de début de run qui rafraîchit délibérément AVANT l'octroi puis
  seulement à nouveau au dismiss (`OnModifierCarouselDismissed`).
  `RefreshAll` prend maintenant un paramètre optionnel
  `refreshModifierPanel` (défaut `true`, donc tous les autres appels sont
  inchangés) ; `OnUpgradeBuyRequested` le passe à `false` précisément
  quand un Random Modifier va être révélé via le carousel, laissant
  `OnModifierCarouselDismissed` (déjà partagé entre les deux contextes)
  rafraîchir le panneau une fois le joueur sur OK — ce qui, avec
  l'animation d'ajout du round précédent, fait maintenant pop le nouveau
  badge au bon moment plutôt que de le faire surgir prématurément.

- **Pulse de Lueur trop intense** : "Le pulse de lueur est vraiment trop
  intense" — `HudView.LueurPulsePeakScale` (le grossissement du
  losange+chiffre à chaque gain) réduit de 1.3 à 1.15, même ampleur de
  dépassement (+0.15) que le pop d'ajout de `ModifierPanelView`, pour
  rester cohérent avec l'intensité des autres micro-animations du jeu.

- **Le carousel bougeait pendant le spin** : "Lors du carousel j'aimerais
  que le caroussel ne bouge pas horizontalement que ce soit le rectangle
  sous le caroussel bouge en hauteur en fonction" — `UpdateCard`
  (rappelée à chaque fois que le badge centré sous le highlight change,
  donc plusieurs fois par spin) appelait `LayoutFullBlock`, qui
  recentrait TOUT le bloc (titre + viewport/reel + carte + bouton OK)
  autour de la hauteur totale, laquelle varie avec la longueur de la
  description du modifier actuellement affiché dans la carte — le titre
  et le reel se déplaçaient donc verticalement à chaque changement de
  badge pendant le spin, alors que seule la carte en dessous devrait
  réagir à sa propre hauteur.
  - `LayoutFullBlock` est remplacée par `LayoutFixedPart`, appelée une
    seule fois depuis `Show()` (avant de lancer la coroutine de spin) :
    elle positionne le titre et le viewport une bonne fois pour toutes,
    en utilisant comme référence de hauteur la carte du modifier VRAIMENT
    gagnant (mesurée à l'avance hors-écran par `MeasureCardHeight`, qui
    construit puis détruit immédiatement une carte de mesure), et
    mémorise dans `_fixedCardTopY` le Y juste sous le viewport.
  - `UpdateCard` ne repositionne plus que `_cardContainer` (ancré à
    `_fixedCardTopY`, fixe) et `_okRect` (juste en dessous, à
    `_fixedCardTopY - cardHeight - BlockSpacing`, variable selon la carte
    du moment) — le titre et le viewport/reel restent donc parfaitement
    immobiles pour toute la durée du spin, seule la carte grandit ou
    rétrécit sur place selon le badge affiché.

- **Pulse de Lueur encore trop intense** : "Le pulse de lueur est encore
  beaucoup trop intense" — malgré un premier passage l'ayant déjà réduit
  de 1.3x à 1.15x (voir plus haut), toujours signalé comme beaucoup trop
  intense. `HudView.LueurPulsePeakScale` réduit à nouveau, de 1.15 à
  1.07 (dépassement +0.07 au lieu de +0.15, soit à nouveau moitié moins),
  pour un effet à peine perceptible plutôt qu'un "pop" visible.

- **Aucun feedback visuel pendant le drag d'un modifier** : "Lorsque je
  drag un modifier, j'aimerais que potentiel position devrait se
  refléter" — `ModifierBadgeDragHandler.OnDrag` ne fait rien (le badge
  glissé ne suit même pas le curseur, seule sa transparence change via
  `DraggingAlpha`), et rien n'indiquait où il atterrirait tant que le
  joueur ne relâchait pas exactement au-dessus d'un autre badge
  (`OnDrop` → `MoveRequested` → `RunManager.MoveModifier`, une vraie
  réinsertion qui décale tout ce qui est entre l'ancienne et la nouvelle
  position).
  - Réutilise le suivi de survol déjà en place pour le raccourci "sell"
    (`OnBadgeHoverEnter`/`OnBadgeHoverExit`, `_hoveredRowIndex`) : tant
    qu'un drag est en cours (`_draggingRowIndex >= 0`), survoler un AUTRE
    badge le teinte maintenant en or (`_dropTargetRowIndex`,
    `DropTargetTintAmount = 0.5`) — reflétant en direct la rangée où le
    modifier glissé atterrirait si on le relâchait maintenant.
  - `RestingColor` (déjà utilisée pour la teinte "sélectionné" en
    tap-tap) gère maintenant aussi cette teinte or, avec la même logique
    de restauration via `ApplyRestingColor` au survol suivant/à la fin du
    drag — y compris si le drag se termine hors de tout badge valide
    (`OnBadgeEndDrag` nettoie l'aperçu orphelin dans ce cas), ou si le
    drop aboutit réellement (`Refresh`, déjà appelée après tout
    `MoveRequested`/`SwapRequested`, réinitialise `_dropTargetRowIndex`
    avec le reste de l'état de rangée).

- **Pulse de Lueur toujours trop intense, et glitchait** : "Le pulse de
  lueur est encore trop intense et il semble pulse plus qu'une fois
  d'affilé comme un glitch" — après deux réductions successives de
  `LueurPulsePeakScale`, encore signalé trop intense, avec en plus un
  effet de scintillement en rafale. La vraie cause du scintillement :
  `PulseLueur` faisait un `StopCoroutine` puis relançait
  systématiquement `PulseLueurRoutine` à chaque appel de `SetLueur`, or
  celui-ci est appelé une fois par +1/groupe pendant une séquence de gain
  échelonnée (ex. `PlayRoundEndLueurBonusSequence`, toutes les 0.1s) —
  plus rapide que `LueurPulseDuration` (0.25s). Chaque relance interrompait
  donc l'animation en plein vol et repartait de zéro (la formule de
  `PulseLueurRoutine` recommence toujours à l'échelle 1 quand `p = 0`),
  ce qui faisait visuellement redescendre puis remonter l'échelle à
  répétition au lieu d'un seul pulse fluide.
  - `PulseLueur` ignore maintenant complètement une nouvelle demande tant
    qu'un pulse est déjà en cours, au lieu de l'interrompre pour en
    relancer un — le texte du compteur continue de se mettre à jour à
    chaque appel de `SetLueur` de toute façon, seul le pulse visuel est
    maintenant un seul pulse fluide par rafale de gains plutôt qu'un par
    incrément.
  - `LueurPulsePeakScale` réduit une troisième fois, de 1.07 à 1.04 (par
    précaution, bien que la majorité de l'intensité perçue restante
    venait probablement du glitch de relance ci-dessus).

- **Le pulse de Lueur bougeait en position au lieu de juste grossir** :
  "Le pulse de lueur j'aimerais qu'il pulse en grosseur de texte, pas en
  position. Il semble aller vers le bas" — `PulseLueurRoutine` animait
  `_lueurContainer.localScale` (le conteneur du losange ET du chiffre
  ensemble), or ce conteneur a un pivot HAUT (`pivot.y = 1`, nécessaire
  pour son ancrage sous le texte de statut — voir `Build`) : en grossir
  l'échelle autour de ce pivot déplaçait son bord bas (donc tout son
  contenu, losange compris) vers le bas puis le refaisait remonter à
  chaque pulse, ce qui se lisait comme une position qui bouge plutôt
  qu'un simple agrandissement sur place.
  - La routine cible maintenant `_lueurLabel.rectTransform` (juste le
    chiffre, pas le losange) au lieu de `_lueurContainer` — son pivot par
    défaut est centré (0.5, 0.5), donc il grossit/rétrécit symétriquement
    sur place sans dérive de position, et comme
    `HorizontalLayoutGroup.childControlWidth/Height` sont à `false` par
    défaut (le conteneur ne contrôle pas la taille de ses enfants), animer
    l'échelle du chiffre ne redéclenche pas de recalcul de mise en page
    qui viendrait perturber sa position.

- **Retrait complet du pulse de Lueur** : "Enlève le pulse complètement
  sur l'effet lueur en haut de la grille" — après plusieurs passages à
  essayer de corriger son intensité, sa position et un glitch de relance
  (voir les trois entrées précédentes), toujours pas satisfaisant :
  retiré entièrement plutôt que retenté une nouvième fois. `SetLueur` ne
  fait plus que mettre à jour le texte du chiffre ; `PulseLueur`,
  `PulseLueurRoutine`, `_lastLueur`, `_lueurPulseCoroutine` et les
  constantes `LueurPulseDuration`/`LueurPulsePeakScale`/
  `LueurPulsePeakFraction` sont supprimés (plus aucun appelant), ainsi
  que le `using System.Collections;` du fichier (plus aucune coroutine
  dans `HudView` désormais).

- **Nouvel upgrade de shop : Random Piece** : "J'aimerais rajouter un
  type d'upgrade dans le shop: random piece. Propose 5 choix de pièces
  et le joueur en sélectionne une. Chaque pièce a un pourcentage de
  chance d'être upgradé avec une tuile spéciale (vois, mult, etc)" —
  nouvel `UpgradeId.RandomPiece` (Bank pool, comme Joker/Dupliquer, prix
  identique aux autres upgrades Bank). Contrairement aux 3 autres
  sous-choix Bank existants (Retirer/Dupliquer/Recolorer), qui portent
  sur un TYPE déjà présent dans le deck (`UpgradeSystem.
  GetCandidateTypesFor`), les 5 candidats ici sont des pièces fraîchement
  tirées qui n'existent pas encore dans le deck — chacune indépendamment
  a `EconomyConstants.RandomPieceTraitChancePercent` (25%) de chance de
  porter déjà une tuile spéciale (golden/mult/void/etc), tirée avec la
  même pondération par rareté qu'un vrai upgrade Grid
  (`UpgradeSystem.RollFromPool(UpgradePool.Grid)`) plutôt qu'uniformément
  — pour qu'une tuile rare (ex: Seeder) reste proportionnellement rare
  ici aussi.
  - `UpgradeSystem.GetCandidatePiecesFor` construit les 5 `PieceToken`
    candidats (forme + couleur aléatoires parmi les 4 couleurs de base,
    jamais Joker — c'est le rôle de Joker Piece) ; `RunManager` les
    expose via un nouveau `PendingUpgradePieceCandidates` (parallèle à
    `PendingUpgradeTypeCandidates`, mais de `PieceToken` plutôt que de
    tuples (Shape, Color), puisque ces pièces n'ont pas d'index de deck)
    et `ResolveUpgradePieceChoice(int)` ajoute exactement le candidat
    choisi (trait compris) via un nouveau `DeckManager.
    AddPreparedToken`, public spécifiquement pour ce cas (tous les
    autres chemins d'ajout de pièce construisent un token NU puis le
    taguent séparément).
  - Nouvelle vue `PieceChoiceView` (calquée sur `TileChoiceView` — même
    bloc carte/titre/previews/Confirm mesuré et centré verticalement)
    mais plus simple sur deux points : les candidats sont des
    `PieceToken` complets fournis directement par Core (pas d'index de
    deck à résoudre), et leur trait éventuel est déjà tiré donc montré
    tel quel — pas de prévisualisation progressive au clic comme le
    fait `TileChoiceView` pour un upgrade Grid classique.

- **Nouvel upgrade de shop : Modifier Upgrade** : "J'aimerais rajouter un
  type d'upgrade dans le shop: Modifier upgrade, ce serait pour upgrader
  un modifier que le joueur possède." La question posée en retour —
  "upgrader" veut dire quoi concrètement, sachant qu'aucun modifier n'a
  de valeur numérique générique modifiable (chacun a sa propre logique
  codée en dur dans `GridManager`) — a été tranchée pour un système de
  niveaux générique plutôt qu'une simple duplication ou qu'un passage à
  la version supérieure d'une famille existante (Mult +1→+2→+4 etc.,
  qui n'existe que pour une poignée de modifiers sur ~95).
  - **Stockage** : `RunManager._activeModifiers` reste un simple
    `List<ModifierId>` (inchangé) — un changement de type aurait cassé
    les ~150 sites de `GridManagerModifierTests` qui construisent
    `List<ModifierId>` directement, plus plusieurs asserts d'égalité de
    collection dans `RunManagerTests`. Le niveau vit dans une liste
    parallèle `_modifierLevels` (même index = même emplacement), avec
    deux nouvelles méthodes privées `AddActiveModifier`/
    `RemoveActiveModifierAt` comme SEULS points d'ajout/retrait — tous
    les appels existants (`BuyModifierSlot`, Copieur, `GrantRandomModifier`,
    `GrantStartingModifier`, `SellModifier`, la perte de MultCinqRisque)
    passent maintenant par là, pour qu'un niveau ne puisse jamais être
    oublié ou fuiter vers le mauvais modifier après une suppression.
    `SwapModifiers`/`MoveModifier` déplacent maintenant aussi le niveau
    EN MÊME TEMPS que le modifier — le niveau appartient à la copie
    précise achetée, pas à la position dans la liste.
  - **Application au scoring, sans toucher aux ~50 méthodes `Apply*`** :
    `GridManager.ApplyPreClearModifiers`/`ApplyPostClearModifiers`
    (les deux seules boucles génériques qui dispatchent vers chaque
    modifier actif) prennent un nouveau paramètre optionnel
    `modifierLevels` (donc `PlacePiece` aussi, en paramètre optionnel de
    fin — les ~150 tests existants qui ne le passent pas continuent de
    compiler et de se comporter EXACTEMENT comme avant, niveau 1 partout).
    `PlacementResult.Mult` est déjà entièrement dérivé de `ScoreEvents`
    (les anciens champs agrégés `ModifierMultiplier`/`AdditiveMultBonus`/
    etc. ne pilotent plus le score réel, juste un rollup affiché
    ailleurs) — donc `TagNewEvents` (déjà le point générique qui tague
    chaque événement fraîchement ajouté avec son modifier d'origine)
    prend maintenant aussi un facteur d'échelle et multiplie `Amount`/
    `PreciseAmount` de CHAQUE événement, quel que soit son type (flat,
    xN, +Mult ou Lueur) — un seul endroit générique. `ScoreEvent.Amount`
    n'est donc plus `readonly`. Pour les bonus plats et la Lueur
    (dont le VRAI total vient de `ModifierBonus`/`ModifierLueurBonus`,
    pas des events), la contribution PROPRE à ce modifier est aussi
    mise à l'échelle au même point : un `before`/`after` autour de
    l'appel à `effect(ctx)` isole le delta de CE modifier sans toucher
    aux contributions déjà accumulées par les autres. Les 4 modifiers
    résolus dans `RunManager` plutôt que `GridManager` (Slot Loyalty,
    Enchanted Cards, Multitude, Experience — `ApplyHandSlotModifierBonus`/
    `ApplyDeckStateModifierBonuses`) sont mis à l'échelle directement à
    leur propre site de construction d'événement, `RunManager` possédant
    déjà `_modifierLevels`.
  - **Formule** : `ModifierLevelUtility.LevelToFactor` — +50% par niveau
    au-dessus de 1 (niveau 2 = x1.5, niveau 3 = x2, ...), linéaire plutôt
    que composé pour éviter une inflation incontrôlée si le joueur
    empile plusieurs achats sur le même modifier. Une seule constante à
    retoucher si le playtesting réclame une courbe plus douce ou plus
    forte.
  - **Achat** : `UpgradeId.ModifierUpgrade` (Bank pool, rareté
    Uncommon) — un TROISIÈME type de sous-choix Bank, distinct de
    Retirer/Dupliquer/Recolorer (choisir un TYPE du deck) et de Random
    Piece (choisir parmi des candidats fraîchement tirés) : ses
    candidats sont directement `RunManager.ActiveModifiers` lui-même
    (tout modifier possédé est éligible), donc pas de nouvelle liste
    `Pending*Candidates` à peupler — juste
    `ResolveModifierUpgradeChoice(int slotIndex)`. Refusé d'emblée si le
    joueur ne possède encore aucun modifier (même précédent que Random
    Modifier respectant le cap de modifiers).
  - **UI** : `ModifierPanelView` affiche maintenant un petit badge
    "LvN" (coin bas-droit, motif similaire au losange d'index en
    haut-gauche) sur toute rangée dont le niveau dépasse 1 — nouveau
    paramètre optionnel `levelProvider` sur `Build`, interrogé par
    INDEX (pas par id, un même id peut occuper plusieurs rangées via
    Copieur à des niveaux différents). Nouvelle vue
    `ModifierUpgradeChoiceView` (même bloc carte/titre/Confirm mesuré
    que `PieceChoiceView`/`TileChoiceView`, mais un picker en GRILLE
    multi-lignes plutôt qu'une rangée fixe de 5, puisque le nombre de
    modifiers possédés varie jusqu'à `EconomyConstants.MaxActiveModifiers`)
    pour choisir lequel upgrader.
  - `ShopView` affiche "None owned" (bouton désactivé) sur une carte
    Modifier Upgrade quand le joueur ne possède encore rien — même
    mécanique d'affichage que "Full (N)" pour Random Modifier au cap.
- **Grille réduite à 6x6** : sur demande explicite — « Au lieu d'une grille de
  8x8, peux tu faire 6x6. Ça sera plus dense, plus rapidement complexe » —
  `GridManager.Size` passe de 8 à 6. C'est le seul changement nécessaire côté
  Core/Presentation : `GridView` et le reste de la couche Presentation sont
  entièrement paramétriques sur cette constante (aucune coordonnée d'écran ou
  de layout n'est codée en dur ailleurs que les deux offsets ci-dessous).
  Délibérément laissés INCHANGÉS : `RunConfig.Quotas`/`PieceBudgets`,
  `RunConfig.BossLockPiecesInterval`/`BossLockCellsPerInterval`,
  `ScoringConstants.EspaceLibreMaxFilledCells` (constante fixe, pas
  recalculée dynamiquement), la taille du deck initial et
  `DeckManager.MinDeckSize` — c'est précisément en gardant ces budgets tels
  quels qu'une grille plus petite se remplit plus vite et complexifie la
  partie plus tôt, exactement l'effet demandé, sans qu'il soit nécessaire de
  compenser artificiellement la difficulté.
  - Toute la suite de tests EditMode (`GridManagerTests`,
    `GridManagerModifierTests`, `RunManagerTests`) a été auditée et corrigée
    pour dériver ses bornes de boucle et coordonnées de bord depuis
    `GridManager.Size` plutôt que des littéraux `6`/`7`/`8` — y compris
    plusieurs cas où un ancien littéral coïncidait numériquement avec la
    nouvelle taille mais avait un sens complètement différent (ex. une
    boucle de remplissage bornée à `6` voulant dire « strictement moins que
    l'ancienne largeur de 8 » se serait mise à remplir toute la rangée et à
    déclencher un clear non désiré une fois `Size` passé à 6).
  - Deux offsets pixel fixes dans `GameBootstrap.cs` (position X du panneau
    de main, position Y du popup de combo) étaient dérivés à la main de
    l'ancien footprint de grille 453px (8 cases + espacement) ; recalculés
    pour le nouveau footprint 354px (6 cases + espacement) selon la même
    formule commentée sur place.
- **Tooltip des modifiers progressifs ignorait le niveau du slot** : sur
  rapport de bug explicite ("Enchanted cards modifier on dirait que le max
  est 1.0") — `RunManager.GetProgressiveModifierStateText` calculait
  toujours sa valeur affichée ("Currently +X Mult") au niveau 1, jamais mise
  à l'échelle par le facteur de niveau du slot ("Modifier Upgrade" du shop),
  contrairement au score RÉELLEMENT appliqué en jeu qui, lui, multipliait
  déjà correctement par ce facteur. Pour Enchanted Cards, dont la formule
  brute ((1+cartes upgradées)/10) ne dépasse +1.0 Mult qu'au-delà de 9
  cartes upgradées en main, ça se lisait exactement comme un plafond dur
  même quand le modifier était réellement upgradé et scorait plus. Fix :
  `GetProgressiveModifierStateText` prend maintenant un `index` optionnel
  (l'index du slot dans `ActiveModifiers`, -1 par défaut pour ne rien casser
  côté tests/appelants existants) et multiplie chaque cas du switch par le
  facteur de niveau de ce slot quand il est fourni ; `ModifierPanelView`
  connaît déjà l'index de chaque rangée (même raison que son `levelProvider`
  existant : Copieur peut faire occuper le même id à plusieurs rangées, à
  des niveaux différents), donc il suffisait de le relayer jusqu'au tooltip
  au lieu de ne passer que l'id.
- **Boutons du shop pas rafraîchis après avoir vendu un modifier** : sur
  rapport de bug explicite ("Lorsqu'on a 10 modifiers et qu'on en vend un
  dans le shop, le statut des boutons n'est pas a jour, ça m'indique
  toujours full") — vendre un modifier via le survol + X pendant que le
  shop est ouvert ne rafraîchissait que `ModifierPanelView` et le HUD, jamais
  `ShopView` lui-même ; ses boutons "Full (N)" (Random Modifier, Modifier
  Upgrade) ne relisent `ActiveModifiers.Count` qu'au Build/Refresh, donc ils
  restaient bloqués sur "Full" même une fois repassé sous le cap. Fix :
  `TrySellHoveredModifier` appelle maintenant `_shopView.Refresh(_run)` en
  plus, uniquement quand `_run.State == RunState.AwaitingShop` (le shop
  n'existe pas visuellement en dehors de cet état).
- **Courbe de quotas accélérée + cap de modifiers réduit à 8** : sur demande
  explicite ("Le jeu est beaucoup trop facile, je finis avec 50% de pièces
  restantes à chaque round... on peut garder le 300 points de base mais il
  faudrait que ce soit plus difficile, plus exponentiel peut être. Et
  réduire à 8 la quantité de modifiers"). `RunConfig.Quotas` passe d'une
  progression géométrique à ratio CONSTANT (~x1.7/round) à une progression
  qui ACCÉLÈRE (ratio grimpant de ~x1.83 à ~x2.15 d'une manche à l'autre) :
  `{300, 550, 1050, 2000, 4000, 8200, 17200, 37000}` au lieu de `{300, 500,
  850, 1450, 2450, 4150, 7050, 12000}`. La manche 1 reste volontairement à
  300 (demande explicite) — c'est la seule manche sans encore aucun
  modifier/upgrade, donc ce n'est pas elle qui posait problème.
  `EconomyConstants.MaxActiveModifiers` passe de 10 à 8 en parallèle (le
  stacking de modifiers étant justement ce qui faisait dépasser l'ancienne
  courbe de quotas trop facilement) ; `ModifierPanelView` (grille 2
  colonnes, dimensionnée statiquement pour éviter les anciens bugs de
  9-slice au redimensionnement) suit : 5 rangées (2x5=10) → 4 rangées
  (2x4=8), pour rester pile à la taille du nouveau cap.
  - **Détour en cours de route** : un premier essai à cette même valeur de
    manche 5 (4000) a été rattrapé par la CI — `PlayRoundToAwaitingShop`
    (le helper de test derrière la plupart des tests shop/modifiers) fait
    un plateau tout doré sans AUCUN modifier avec une seed FIXE, et
    n'atteignait plus le quota dans le budget de pièces. Diagnostiqué au
    départ comme un vrai signal d'équilibrage (si même ce "meilleur cas"
    n'y arrive pas, un joueur malchanceux non plus) et donc dialé en
    arrière à `{300, 525, 925, 1650, 2900, 6200, 14500, 38000}` — mais
    dialer en arrière à 2900 échouait ENCORE, révélant que c'était en fait
    un artefact de la seed fixe (une main précise, pas une question
    d'équilibrage général) et non un plafond réel. Le vrai fix était dans
    le test lui-même : `PlayRoundToAwaitingShop` fast-forward maintenant
    via `DebugForceRoundComplete` (même mécanisme qu'`AdvanceToRound`) dès
    que la dernière pièce du budget ou le dernier shuffle risquerait de
    déclencher les chemins de défaite de `EvaluateRoundEnd` — ce helper n'a
    jamais eu besoin d'atteindre le quota par une vraie pose, seulement
    d'amener le run en `AwaitingShop` de façon déterministe. Une fois ce
    filet de sécurité en place, la courbe de quotas a pu revenir à sa
    valeur voulue ci-dessus sans dépendre du hasard d'une seed de test.
- **Refonte du shop : sections "Blister" + "Casino"** : sur demande
  explicite ("Au lieu d'une section modifiers et d'une section upgrade,
  j'aimerais qu'on ait une section 'blister'... mélanger modifiers et
  upgrades dans un sac et en tirer 3 au hasard. Puis la section 'casino'
  avec ce que l'on a déjà comme section upgrade... le bouton reroll ne
  reroll pas la section 'blister'"). Les 2 anciennes sections (modifiers
  toujours visibles / upgrades en mystery-box) deviennent :
  - **Blister** (`RunManager.ShopBlisterSlots`, `EconomyConstants.
    ShopBlisterSlotCount = 3`) : chaque slot tire un modifier OU un
    upgrade depuis UN SEUL sac pondéré à plat (`RollBlisterSlot`) —
    chaque modifier disponible avec le même poids que la rareté "Common"
    (8), chaque upgrade éligible avec son propre poids de rareté (voir
    `UpgradeRarityUtility`). Avec ~70 modifiers pour ~21 upgrades au
    catalogue, un slot tombe sur un modifier environ 3 fois sur 4 — un
    vrai sac partagé plutôt qu'un 50/50 artificiel (clarifié
    explicitement avec l'utilisateur avant l'implémentation, vu l'ampleur
    du chantier). Toujours affiché intégralement (nom + description),
    modifier ou upgrade — jamais un mystère, contrairement à Casino. Un
    upgrade dont le prérequis n'est pas rempli (Modifier Upgrade sans
    aucun modifier possédé, Random Modifier déjà au cap) est exclu du sac
    entièrement : contrairement à Casino, une carte Blister révèle son
    identité exacte, donc une carte visiblement inachetable lirait comme
    un bug plutôt qu'un choix de design.
  - **Casino** (`RunManager.ShopUpgradeSlots`, inchangé mécaniquement) :
    exactement l'ancien système d'upgrade mystery-box — seul l'
    `UpgradePool` (Bank/Grid) est visible avant achat.
  - `RerollShop` ne rafraîchit plus QUE Casino — Blister montre déjà son
    contenu exact, donc le reroller serait un genre d'achat différent
    ("payer pour voir 3 items exacts différents") jamais demandé.
  - Achat unifié : `BuyModifierSlot`/`BuyUpgradeSlot` fusionnent
    conceptuellement en `BuyBlisterSlot` (dispatch sur `ShopSlot.Kind`,
    partage `ApplyPurchasedUpgrade` — nouvelle méthode extraite de
    l'ancien `BuyUpgradeSlot` — avec Casino pour la résolution d'un achat
    d'upgrade, y compris les sous-choix Retirer/Dupliquer/Recolorer/
    Random Piece/Modifier Upgrade) ; `BuyUpgradeSlot` (Casino) reste
    séparé et inchangé dans son comportement.
  - Nouveau helper debug `DebugForceBlisterSlotToModifier` (même esprit
    que `DebugForceUpgradeSlotToRandomModifier` déjà existant) : comme
    Blister ne peut plus être rerollé une fois ouvert, un test qui doit
    acheter un modifier PRÉCIS via le vrai chemin d'achat (pour exercer
    Copieur par exemple) ne peut plus le faire en rerollant jusqu'à ce
    qu'il apparaisse — corrigé en forçant directement le slot.
  - Card UI (`ShopView.cs`) : la rangée Blister mélange maintenant des
    cartes modifier (inchangées, `ModifierCardFactory`) et des cartes
    upgrade révélées (nouvelles, nom + swatch coloré par rareté montrant
    le pool "Piece Upgrade"/"Tile Upgrade" à la place d'une icône +
    description réelle) dans la MÊME rangée à hauteur uniforme (2 passes,
    comme avant). Casino garde sa carte mystery-box "?" inchangée.
- **Tooltip des modifiers : description mise à jour au niveau** : sur
  demande explicite ("il faut mettre a jour la description dans le
  tooltip pour qu'il reflete le bon bonus") — la description STATIQUE
  d'un modifier (`ModifierDefinition.Description`) reste un texte figé
  aux nombres de base (niveau 1) : ré-écrire dynamiquement des nombres
  dans du texte libre par modifier aurait été fragile (risque de
  confondre un nombre-condition avec un nombre-récompense dans la même
  phrase, ex. "x3 multiplier if this placement touches 3 distinct
  colors" — seul le premier "3" doit être mis à l'échelle). Fix : une
  nouvelle ligne générique "Level N — xF effect" s'ajoute au tooltip de
  tout modifier au niveau > 1 (sauf les 8 modifiers "progressifs" —
  Gradient, Repetition, Densite, etc. — qui ont déjà leur propre ligne
  "Currently ..." level-aware, pour éviter de répéter la même info deux
  fois). `ModifierBadgeView`/`ModifierBadgeFactory`/`ModifierPanelView`
  relaient un nouveau `levelStateProvider`, même mécanisme que le
  `progressiveStateProvider` déjà threadé par index de slot.
- **Upgrades trop rares dans le Blister** : sur rapport explicite, juste
  après la mise en ligne de la refonte ci-dessus ("Il faudrait qu'on
  ajoute des upgrades ou qu'on bump up un peu les odds parce qu'ils
  n'apparaissent vraiment pas assez souvent dans la section blister") —
  avec ~70 modifiers pour ~21 upgrades au catalogue, un sac parfaitement
  plat (poids 8 par item) donnait environ 15-16% de chances d'upgrade par
  slot. Nouvelle constante `EconomyConstants.BlisterUpgradeWeightMultiplier
  = 3`, appliquée uniquement au poids de rareté des upgrades dans
  `RollBlisterSlot` (jamais au poids des modifiers, ni à la pondération
  séparée de Casino) — fait monter ça à environ 35-40% par slot, sans
  avoir à inventer de nouveau contenu d'upgrade. Un seul bouton à tourner
  si ce n'est toujours pas assez.
- **Density : `+n Mult` additif au lieu de `xn` multiplicatif** : sur
  demande explicite ("Density modifier devrait +n mult au lieu de xn mult
  ET devrait être un float au lieu d'un int") — `GridManager.ApplyDensite`
  ne produit plus un `ScoreEventType.ModifierMultiplier` (`xn`, avec un
  plancher `Mathf.Max(1f, ...)` qui masquait un plateau presque vide) mais
  un `ScoreEventType.MultBonus` (`+n`), rejoignant ainsi le même pool
  additif que Cartes Enchantées/Experience/Solidarité — sans le plancher
  à 1, puisqu'un plateau vraiment vide contribue correctement `+0 Mult`
  (jamais un multiplicateur `x0` qui aurait annulé le score). Le champ
  dédié `PlacementResult.ProgressiveMultiplier` (float, init à 1f) est
  supprimé, sa valeur fusionnée dans `PlacementResult.ProgressiveAdditiveMult`
  (float, déjà partagé par les deux autres) ; `GridManager`'s
  `PostClearModifierContext.ProgressiveMultiplier` devient
  `ProgressiveAdditiveMult` (accumulé par `+=` plutôt que `*=`). Le
  tooltip ("Currently ...") de Density passe de `"x" + ...` à
  `"+" + ... + " Mult"`, même phrasé que les deux autres modifiers
  additifs progressifs.
- **Écran de fin de partie : texte du sous-titre/stats illisible** : sur
  rapport explicite avec capture d'écran ("The end game text is hard to
  read, make it bigger and a lighter color") — le sous-titre ("Quota not
  reached — total score: ...") et la ligne de stats meta ("Best score:
  ...") utilisaient `UITheme.TextMuted`, une couleur bleu marine foncé à
  68% d'opacité pensée pour du texte SUR les panneaux crème clairs, alors
  qu'`EndScreenView` les affiche directement sur son overlay quasi-noir
  (`new Color(0.04f, 0.04f, 0.06f, 0.95f)`) — d'où un texte quasiment
  invisible, contrairement au titre ("Defeat — Round N") qui reste
  lisible car recoloré explicitement en `Success`/`Danger` dans
  `ShowVictory`/`ShowDefeat`. Remplacé par `UITheme.TextOnBackground`/
  `TextMutedOnBackground` (déjà réservées pour "le texte assis
  directement sur le fond sans panneau dessous" — voir leur doc dans
  `UITheme.cs`), et les tailles augmentées (sous-titre 22→28, stats
  16→20).
- **Void Tile : score maintenant +10 pour la tuile brisée** : sur demande
  explicite ("Le void tile, quand elle est triggered dans la grille,
  faire +10 pour la tuile brisé") — Void Tile détruisait déjà une tuile
  déjà remplie ailleurs sur la grille en la plaçant, mais c'était pure
  risk/utility, "no score of its own". Nouvelle constante
  `ScoringConstants.VoidBonusPerDestroyedCell = 10`, appliquée dans
  `RunManager.ApplyVoidEffect` via le même `AddTraitBonus` que les autres
  bonus de trait (positionné sur la tuile détruite) — no-op si rien
  d'éligible n'est détruit, même convention que Kamikaze Tile (qui score
  déjà +6 par tuile détruite). Tooltip in-game et description du shop
  mis à jour pour refléter le bonus.
- **Tooltip d'upgrade de tuile resté ouvert après un clear** : sur rapport
  explicite ("Lorsqu'une tuile est cleared pendant qu'on hover sur son
  upgrade, le tooltip devrait être hidden") — `GridCellView.ApplyState`
  désactive le badge d'origine (`_badgeTraitOrigin.gameObject.
  SetActive(false)`) dès que `Cell.OriginTrait` se vide (un line/column
  clear, ou une destruction Void/Kamikaze), ce qui ne déclenche PAS
  `OnPointerExit` sur `TraitBadgeView` — contrairement au cas déjà géré
  par son `OnDestroy` (même souci, mais pour un badge carrément détruit
  plutôt que simplement désactivé). Nouveau `TraitBadgeView.OnDisable`,
  même `Hide()` inconditionnel que `OnDestroy`.
- **Boss round : locks trop agressifs depuis le passage en 6x6** : sur
  rapport explicite ("Le boss ajoute trop de tuile maintenant qu'on est
  rendu en 6x6") — `RunConfig.BossLockCellsPerInterval` (2 cellules
  verrouillées tous les `BossLockPiecesInterval` = 3 pièces jouées)
  n'avait jamais été retouché lors du redimensionnement de la grille de
  8x8 à 6x6. Sur le boss round de Classic (budget de 22 pièces), ça
  verrouillait 14 cellules au total — ~22% d'une grille 8x8 (64
  cellules) mais ~39% de la grille 6x6 actuelle (36 cellules), bien plus
  agressif que prévu. Réduit à 1 cellule par intervalle (7 cellules au
  total sur le boss round de Classic, ~19% — proche de la proportion
  d'origine). Affecte aussi Marathon (mêmes constantes RunConfig) ; Chaos
  n'est pas touché (utilise déjà 1 cellule/intervalle, à son propre
  rythme de 5 pièces). Texte du tutoriel et description en jeu (déjà
  dynamique dans `GameBootstrap`) mis à jour en conséquence.
- **Kamikaze Tile détruit maintenant aussi ses propres tuiles** : sur
  demande explicite ("The kamikaze tile shouldn't exclude it's own
  tiles") — `RunManager.ApplyKamikazeEffect` excluait jusqu'ici les
  AUTRES cellules de ce même placement (même convention "protect what
  was just placed" que Void Tile) via un `ContainsCell(placement.
  PlacedCells, pos)`. Retiré : si la tuile enchantée fait partie d'une
  pièce à plusieurs cellules, ses voisines Moore peuvent maintenant
  inclure les autres cellules de cette même pièce tout juste posée (la
  tuile enchantée elle-même reste toujours à l'abri, puisqu'elle est le
  centre de la recherche 8-voisins, jamais l'une des 8 voisines). Le
  helper `ContainsCell`, devenu inutilisé, a été supprimé. Textes
  in-game/shop et tests mis à jour en conséquence.
- **Descriptions d'upgrades et modifiers raccourcies** : sur demande
  explicite ("Toutes les descriptions d'upgrades et modifiers sont
  beaucoup trop longues, ça devient chiant a lire a la longue, peux-tu
  les réduires") — les ~70 descriptions de `ModifierCatalog`, les ~22 de
  `UpgradeCatalog`, et les 15 descriptions in-game de tuiles enchantées
  (`PieceTraitVisualDefaults.GetDescription`, plus verbeuses encore —
  chacune répétait "When this piece is placed, this tile...") ont été
  réécrites plus courtes, même mécanique et mêmes chiffres. "multiplier"
  contracté en "Mult" partout dans les modifiers (toujours colorié en
  rouge par `DescriptionTextFormatter`, qui matche "mult" sans égard à
  la casse), pour matcher le phrasé déjà utilisé par les modifiers +Mult
  plus récents. Aucun test n'asserte sur le texte exact des
  descriptions ; seul le contenu des chaînes change, pas la structure
  des catalogues.
- **Dwindling détruit une fois son bonus tombé à 0** : sur demande
  explicite ("Dwilding modifier devrait être détruit lorsqu'il est
  rendu a 0") — son bonus (`GridManager.EpuisementCurrentBonus`) était
  déjà permanent et plafonné à 0 pour le reste du run, mais restait
  assis dans un slot de modifier pour toujours, complètement inutile.
  Nouveau `RunManager.RemoveDepletedEpuisement`, appelé après chaque
  placement : dès que le bonus tombe à 0, le modifier est retiré de
  `ActiveModifiers` (libérant le slot), via le même `RemoveActiveModifierAt`
  que Risky Mult (MultCinqRisque) utilise déjà pour sa propre perte de
  fin de round. `_activeModifiers` ne peut jamais contenir plus d'une
  copie de Dwindling (le shop exclut déjà les modifiers déjà possédés),
  donc `IndexOf` est sans ambiguïté.
- **Solidarity trop puissant : bonus réduit de moitié** : sur rapport
  explicite ("Solidarity modifier est vraiment beaucoup trop puissant")
  — le modifier donnait +1 Mult PAR modifier possédé (lui-même inclus),
  sans aucune condition : chaque achat de modifier, peu importe lequel,
  le rendait passivement plus fort, gratuitement, jusqu'à +8 Mult à
  pleine capacité (`EconomyConstants.MaxActiveModifiers` = 8) sans setup
  propre — plus fort que MultQuatre (+4 fixe) dès 5 modifiers possédés.
  Nouvelle constante `ScoringConstants.SolidariteModifierCountDivisor =
  2` : le bonus est maintenant le nombre de modifiers possédés divisé
  par 2 (arrondi vers le bas) — +4 Mult à pleine capacité au lieu de +8,
  garde son identité "récompense la collection" sans dominer les autres
  modifiers +Mult fixes.
- **Intégration audio : P1 (boucle de jeu) + P3 (UI générale)** : le
  joueur a ajouté les fichiers `Assets/Resources/SFX/*` correspondant à
  la liste de SFX à trouver donnée plus tôt dans la session ("J'ai
  ajouté les P1 et P3 dans le dossier SFX que j'ai commited") — cette
  entrée câble ces clips au jeu, jusque-là complètement silencieux.
  Nouveau `SfxManager` (classe statique, sans MonoBehaviour propre à
  construire — crée paresseusement un unique GameObject caché
  `DontDestroyOnLoad` au premier appel, donc utilisable aussi bien
  depuis `GameBootstrap` que `MainMenuBootstrap`, deux scènes
  distinctes) : deux `AudioSource` (un pour les one-shots via
  `PlayOneShot`, un pour la musique en boucle), volume appliqué depuis
  `VolumeSettings.SfxVolume`/`MusicVolume` (Master reste géré séparément
  via `AudioListener.volume`, déjà en place). `PlayComboTick` rejoue
  `Score.wav` avec un pitch qui monte à chaque cran sur TOUTE la cascade
  d'un placement (points ET rattrapage de Mult) plutôt que de repartir à
  chaque section — une seule mécanique couvre à la fois "Score d'un
  groupe" et "Incrément de combo" de la liste, avec le carré technique
  demandé (légère randomisation de pitch sur les sons fréquents).
  Câblé : ramasser une pièce (`HandView.SlotSelected`, drag ET clic),
  poser une pièce valide/invalide, clear de ligne/colonne (un seul
  whoosh pour tout le clear, pas par tuile), gain de Lueur, shuffle de
  la main, survol/clic de bouton (centralisé dans `ButtonPunchEffect`,
  déjà attaché à tous les boutons), navigation du carousel de
  challenges, ouverture/fermeture des overlays Deck/Tutorial/Challenge
  Select, et la musique de fond au lancement. P2 (shop/modifiers/
  victoire/défaite) n'a pas encore de clips — à faire une fois
  ajoutés.
- **Ajustements audio suite aux premiers tests** : trois retours
  explicites après le câblage initial des SFX —
  - *"Le son de score doit avoir plus de variation over time,
    légèrement"* : `PlayComboTick` ajoute maintenant un petit jitter
    aléatoire (`ComboPitchJitter = 0.02`) par-dessus sa rampe de pitch
    déjà montante, au lieu d'une progression parfaitement déterministe.
  - *"Le whoosh doit être plus long"* : `Whoosh.wav` s'est avéré être un
    clip source très court (~125ms). Sans nouvel outil audio disponible
    dans cet environnement (pas de ffmpeg/sox/numpy/librosa) pour faire
    un vrai time-stretch préservant le pitch, `SfxManager.Play` joue
    maintenant `LineClear`/`Overlay` à un pitch de base réduit
    (`WhooshPitch = 0.5`), ce qui ralentit aussi la lecture et double
    grossièrement sa durée perçue (~250ms) — un vrai fix demanderait un
    fichier source effectivement plus long.
  - *"La musique doit être 75% plus faible"* : nouvelle constante
    `MusicVolumeScale = 0.25`, appliquée par-dessus le slider Music des
    settings plutôt que de changer sa plage 0-1 par défaut.
- **CarouselTick sur le carousel de modifiers (reveal au démarrage /
  Random Modifier)** : sur demande explicite ("Le tick du carousel doit
  être trigger chaque fois qu'un modifier arrive au centre du
  carousel") — `ModifierCarouselView.SpinRoutine` détectait déjà quel
  badge est actuellement centré sous le cadre en surbrillance
  (`centeredIndex != lastShownIndex`, qui déclenche déjà `UpdateCard`) ;
  le même point d'accroche joue maintenant aussi `SfxId.CarouselTick`,
  un tick par badge qui passe sous le cadre, ralentissant naturellement
  avec la décélération ease-out du spin.
- **Whoosh déclenché par tuile, et plus rapide** : sur demande explicite
  ("Le whoosh doit être plus rapide mais être trigger chaque fois qu'une
  tuile est cleared ou détruite") — remplace le "un seul whoosh pour
  tout le clear" de l'intégration initiale. `GameBootstrap.
  PlayPlacementSequence` joue maintenant `SfxId.LineClear` une fois par
  cellule dans la boucle `ClearedCells` ET dans la boucle
  `DestroyedCells` (Void/Kamikaze — n'avait aucun son jusqu'ici).
  Puisqu'il peut maintenant s'empiler plusieurs fois de suite, son pitch
  est séparé de celui d'`Overlay` (qui garde le pitch plus lent/plus
  long demandé plus tôt, un seul déclenchement à la fois donc pas de
  souci d'empilement) : nouvelle constante `LineClearPitch = 1.25`
  (raccourcit `Whoosh.wav` à ~100ms) contre `OverlayPitch = 0.5`
  (~250ms) conservée séparément.
- **Son de Lueur manquant sur le bonus de fin de round** : sur rapport
  explicite ("Il manque le bruit de lueur a la fin d'une round lorsqu'on
  récupère de la currency") — `GameBootstrap.
  PlayRoundEndLueurBonusSequence` (le "+1" qui vole de la barre de
  pièces vers le compteur de Lueur pour chaque pièce non utilisée
  quand un round se termine avant d'épuiser son budget) n'avait jamais
  été câblé lors de l'intégration initiale des SFX — seuls les deux
  autres points de gain de Lueur (`LueurGroups` et l'événement
  `LueurBonus` dans `PlayPlacementSequence`) l'étaient. Ajouté
  `SfxManager.Play(SfxId.LueurGain)` dans sa boucle, une fois par pièce
  convertie.
- **Compteur de Lueur du shop déplacé à droite et agrandi** : sur
  rapport explicite avec capture d'écran, cerclant l'espace vide à
  droite de l'écran ("Dans le shop, le compteur de lueur devrait être à
  droite en gros pour qu'il soit clairement identifiable") —
  `ShopView`'s `lueurContainer` (icône losange + nombre, sans préfixe
  texte, même convention que partout ailleurs) était ancré en haut au
  centre, sous le header, à une taille de police de 20 — bien plus
  petit que le même losange de `HudView` (44). Déplacé en haut à droite
  (`anchorMin/Max = (1,1)`) et agrandi à 56 (icône 28px, plus grosse
  que celle du HUD) — le shop est le seul écran où le joueur dépense
  réellement cette monnaie, elle mérite d'y être le nombre le plus
  visible à l'écran plutôt qu'un petit readout sous le titre.
- **Prix du reroll découplé des achats de slots** : sur demande explicite
  ("Les reroll devraient augmenter de prix seulement lorsqu'on reroll")
  — `GetRerollPrice`/`GetBlisterSlotPrice`/`GetUpgradeSlotPrice`
  partageaient tous le même compteur `_purchasesThisVisit`, donc acheter
  un modifier ou un upgrade faisait AUSSI grimper le prix du reroll (et
  inversement, rerollait faisait grimper le prix des slots). Nouveau
  compteur séparé `_rerollsThisVisit`, incrémenté uniquement par
  `RerollShop` et lu uniquement par `GetRerollPrice` — chaque action
  n'escalade maintenant que sa propre ligne de prix, complètement
  découplées dans les deux sens.
- **Boss round encore trop difficile : verrouillage et quota du round 8
  encore réduits** : sur rapport explicite ("Le boss est beaucoup trop
  difficile"), après avoir déjà réduit le rythme de verrouillage plus
  tôt dans la session — question de clarification posée, réponse :
  "le verrouillage de cases (encore)" ET "le quota du round 8". Deux
  changements :
  - `RunConfig.BossLockPiecesInterval` élargi de 3 à 5 (déjà au minimum
    utile de 1 cellule par intervalle, donc l'intervalle était le seul
    levier restant) — même rythme que Chaos maintenant (voir
    `ChallengeCatalog.Chaos`, dont le commentaire différencie
    maintenant les deux uniquement par NOMBRE DE ROUNDS actifs, plus
    par rythme). Sur le boss round de Classic (budget de 22 pièces) :
    ~4 cellules verrouillées au total (~11% du plateau) au lieu de ~7
    (~19%).
  - `RunConfig.Quotas[7]` (round 8) réduit de 37000 à 33000 — c'était le
    bond round-sur-round le plus abrupt de toute la courbe (x2.15,
    contre x2.10 pour le bond du round 7), sur le SEUL round qui cumule
    aussi un budget de pièces réduit (22 contre 28) ET le verrouillage
    du boss. Ramené à ~x1.92, sous le ratio du round 7 plutôt qu'au
    dessus.
- **Compteur de Lueur du shop : centré verticalement, encore agrandi,
  pulse doucement** : sur demande explicite, juste après avoir vu le
  premier passage en place ("Le nombre de lueur doit être plus gros et
  centré verticalement dans le shop. Il devrait aussi aussi pulse en
  grosseur un peu tranquillement pour le mettre en valeur") — ancré
  maintenant au milieu du bord droit (`anchorMin/Max = (1, 0.5)`) au
  lieu du coin haut-droit, police 84 (icône 40px) au lieu de 56, et
  nouveau `ShopView.PulseLueurLabel` : même technique de wobble
  sinusoïdal que `GameBootstrap.PulseStatusText`, démarré/arrêté par
  `Show`/`Hide` pour ne pas tourner inutilement quand le shop est
  fermé.
- **Round affiché sur la barre de score** : sur demande explicite ("Il
  faut mettre a quelle round on est rendu sur le nombre total a
  réussir") — la barre de score en haut de l'écran affichait seulement
  "roundScore / quota" (ex: "300 / 300"), sans indiquer à quelle round
  on est rendu, alors que l'affichage du round avait été retiré lors
  d'une refonte précédente ("Replaces the old text-only readout...").
  Nouveau `HudView.SetRound(roundNumber, roundCount)`, appelé une fois
  par `Refresh` (le round ne change jamais au milieu de la cascade de
  popups que `SetScores` anime), et lu par `SetScores` pour préfixer le
  label : "Round 3/8  —  1050 / 2000".
- **Compteur de Lueur du shop décalé vers la gauche** : sur demande
  explicite ("Le compteur de lueur dans le shop devrait être un peu
  plus a gauche") — était collé au bord droit (`-40f` depuis l'ancre
  droite) ; décalé à `-160f`.
- **Le losange doré réservé à la Lueur** : sur rapport explicite ("A
  plusieurs endroits pour le pointage et pour les modifiers on utilise
  des losanges jaune alors que ça devrait être réservé a la currency
  (lueur)") — audit de chaque élément tourné à 45° (`Quaternion.Euler(0,
  0, 45)`) dans tout le projet : 2 usages légitimes (l'icône Lueur de
  `HudView`/`ShopView`, et le prix en Lueur du bouton d'achat) et 2
  usages à corriger :
  - `FeedbackLayer.SpawnPopup` : le fond derrière chaque popup de score
    ("pointage") reprenait la même rotation en losange (couleur beige,
    pas dorée, mais même motif visuel réutilisé) — dérotationné en
    simple carré.
  - `ModifierPanelView` : les badges "index" (numéro de position) et
    "level" (Lv2, Lv3...) sur chaque badge de modifier utilisaient EN
    PLUS la couleur dorée elle-même (`VisualDefaults.GoldenColor`) —
    dérotationnés en carrés ET recolorés en `UITheme.Success` (menthe),
    clairement distincts de la Lueur sur les deux plans (forme et
    couleur). Le losange tourné doré redevient exclusif à l'icône Lueur.
- **Le mot "Lueur" remplacé par le symbole losange dans les descriptions** :
  sur demande explicite ("Changer le mot lueur dans les description de
  modifiers et upgrades pour le symbole losange jaune") — les 5
  descriptions de modifiers mentionnant "Lueur" (`ArcEnCielLueur`,
  `AlternanceLueur`, `MonochromeLigneLueur`, `CollectionneurLueur`,
  `RepetitionLueur`) remplacent maintenant le mot par le glyphe ◆
  (U+25C6), déjà encapsulé dans sa propre balise `<color=#F0B38D>` (la
  même couleur dorée que l'icône Lueur du HUD/shop) directement dans la
  chaîne de description. Aucune description d'upgrade ne mentionnait le
  mot. `DescriptionTextFormatter` : la règle de colorisation du mot
  "lueur" devient morte (le mot n'apparaît plus nulle part) et a été
  retirée.
- **Le symbole losange grossi de 50% dans les descriptions** : sur
  demande explicite ("Grossis de 50% le symbole lueur dans les
  descriptions") — le glyphe ◆ n'est plus pré-coloré directement dans
  les 5 chaînes de `ModifierDefinition` ; `DescriptionTextFormatter.
  Colorize` prend maintenant la taille de police de base du contexte
  appelant en paramètre, détecte lui-même le glyphe et l'enveloppe
  dans `<size=X><color=#F0B38D>◆</color></size>` avec `X = taille de
  base × 1.5`, pour rester 50% plus gros que le texte environnant peu
  importe où la description s'affiche (tooltip, carte de shop, carte
  d'upgrade...). Les 11 appels de `Colorize` dans le projet passent
  maintenant chacun leur propre taille de police de base.
- **Popups de points des tuiles-upgrades passés du beige au noir** : sur
  rapport explicite ("Le +10 point popup de la void tile est en beige,
  il devrait être en noir... tous les textes pop up de points de tous
  les upgrades tiles ont le même problème") — `GameBootstrap`'s
  `ScoreEventType.Trait` branch utilisait `UITheme.PanelLight` (le beige
  clair `#fff7e8` des panneaux), quasi invisible sur le plateau ; retiré
  pour que tout événement Trait (Void, Mirror, Seeder, Detonator,
  Chameleon, Spark, Kamikaze) retombe sur le même `UITheme.TextPrimary`
  quasi-noir que chaque popup de points ordinaire.
- **La tuile Kamikaze se détruit maintenant elle-même aussi** : sur
  demande explicite ("L'upgrade kamikaze devrait détruire sa propre
  tuile aussi, pas juste les 8 autour") — `RunManager.ApplyKamikazeEffect`
  détruisait les 8 tuiles voisines (Moore) mais épargnait toujours la
  tuile enchantée elle-même (le centre de la recherche) ; elle est
  maintenant aussi détruite, avec le même bonus
  `ScoringConstants.KamikazeBonusPerDestroyedCell` par tuile que chaque
  autre tuile détruite.
- **Le X du boss n'apparaît plus avant le décompte des points** : sur
  rapport explicite ("Les X du boss devrait apparaitre après avoir
  calculé tous les points de la pièce posé, pas avant de comptabiliser
  les points") — le verrouillage du round boss (voir
  `RunManager.ApplyBossLockTick`) tourne de façon synchrone dans Core
  dès `PlacePiece`, donc `Cell.IsLocked` était déjà vrai au moment où
  `GameBootstrap` appelait `_gridView.RefreshHoldingClearedCells(...)`
  juste après — un redessin complet de la grille qui affichait le "X"
  instantanément, bien avant que `PlayPlacementSequence` ait fini
  d'animer les popups de score (son propre `_gridView.Refresh()` en
  toute fin de séquence ne faisait donc plus rien de neuf). `GridView.
  RefreshHoldingClearedCells` prend maintenant un paramètre optionnel
  `deferredLockCells` : les cases qu'il contient sont laissées
  intactes lors de ce premier redessin (donc encore vides à l'écran),
  et ne sont révélées qu'au `Refresh()` de fin de séquence, comme le
  reste. `GameBootstrap` lui passe `outcome.BossLockedCells`.
- **9 modifiers multiplicatifs convertis en Mult additif** : sur
  discussion ("Le joueur est vraiment trop encouragé de prendre que les
  modifiers qui jouent avec le mult, il devrait y avoir moins" →
  "converting some multiplicative sources to additive") — `PlacementResult.Mult`
  plie chaque `ScoreEvent` de gauche à droite : un `ModifierMultiplier`
  MULTIPLIE le total, un `MultBonus` l'ADDITIONNE ; ~26 modifiers
  utilisaient le premier, ce qui compose de façon exponentielle d'un
  modifier à l'autre. Les 9 dont la condition se déclenche de façon
  quasi garantie à CHAQUE pose — donc celles qui empilaient le plus
  systématiquement — passent au second :
  - `DevotionCoral/Teal/Violet/Lime` (Red/Blue/Yellow/Green Devotion) :
    `x2 Mult` sur la couleur → `+3 Mult` (`ScoringConstants.
    DevotionBonus`, event `MultBonus`, `ApplyColorDevotionBonus` dans
    `GridManager`). Le tie-break `ResolveJokerColorForModifiers` (quelle
    couleur choisir pour une pièce Joker) est ajusté en conséquence
    (`groupBonus * DevotionBonus` au lieu de `groupBonus *
    (DevotionMultiplier - 1)`).
  - `SlotUn/Deux/Trois` (Slot 1/2/3 Loyalty) : `x2 Mult sur TOUT le
    score` → `+3 Mult` (`ScoringConstants.SlotLoyaltyBonus`,
    `RunManager.ApplyHandSlotModifierBonus`).
  - `Macon` (Mason) : `x2 Mult` si aucune ligne complétée → `+2 Mult`
    (`ScoringConstants.MaconBonus`, `ApplyMaconBonus`). A nécessité
    d'ajouter un champ `AdditiveMult` à `GridManager.
    PostClearModifierContext` (jusqu'ici seul le `PreClearModifierContext`
    en avait un) et un nouveau paramètre `out int additiveMultBonus` sur
    `ApplyPostClearModifiers`, Maçon étant le premier modifier additif
    évalué après le clear des lignes.
  - `AlternancePieces` (Color Switch) : `x2 Mult` si couleur différente
    de la précédente → `+2 Mult` (`ScoringConstants.
    AlternancePiecesBonus`).

  Les modifiers plus rares/situationnels (Prisme, Rafale, Combo, la
  famille de line-clear stacking, Architecte, Format* Specialist, etc.)
  restent multiplicatifs — ce sont les moments de gros payoff qu'on
  veut garder. Tests mis à jour dans `GridManagerModifierTests.cs` et
  `RunManagerTests.cs` pour lire `AdditiveMultBonus` au lieu de
  `ModifierMultiplier` sur ces 9 modifiers.
- **"Piece Mastery", un nouvel upgrade (redo corrigé)** : sur rapport
  explicite ("Nooooooooooon, les modifiers mastery que tu as créé
  devaient être des upgrades, pas des modifiers") — les 8 modifiers
  "Mastery" du commit précédent ont été entièrement retirés (`git
  revert`) puis reconstruits comme un seul upgrade Bank-pool, suivant
  le flow exact demandé :
  1. Achat dans le shop (`UpgradeId.PieceMastery`, sans sous-choix,
     même famille que Joker/Random Modifier).
  2. `RunManager.GrantShapeMastery` choisit une forme au hasard parmi
     les 8 (`ShapeId`) et incrémente son niveau (`_shapeMasteryLevels`,
     `Dictionary<ShapeId,int>`, défaut niveau 1 = aucun bonus) —
     jamais de plafond, une forme déjà bien avancée peut continuer à
     monter indéfiniment.
  3. `ShapeCarouselView` (nouveau fichier, clone de
     `ModifierCarouselView` adapté aux formes) montre un carrousel qui
     défile parmi les 8 formes, coloriées en gris uni
     (`ShapePreviewFactory.BuildMono`, déjà utilisé pour les badges
     Format* Specialist — "la couleur importe peu") au lieu de la
     couleur réelle de la pièce, et s'arrête sur celle déjà tirée par
     `GrantShapeMastery`.
  4. `RunManager.ApplyShapeMasteryBonus` (appelé dans `PlacePiece`,
     même pattern post-hoc que `ApplyHandSlotModifierBonus`) ajoute
     `niveau - 1` points bruts (`PlacementResult.ShapeMasteryBonus`,
     nouvel event `ScoreEventType.ShapeMastery`) chaque fois qu'une
     pièce de cette forme EXACTE est posée — niveau 2 = +1 pt, niveau 3
     = +2 pts, conforme à l'exemple donné.

  Nouveau helper de debug `DebugTriggerShapeMasteryGrant` (même
  raison que `DebugTriggerRandomModifierGrant` : tester le pipeline
  achat/octroi/reveal sans dépendre du roll du shop). Tests dans
  `RunManagerTests.cs` couvrant l'achat réel, le défaut niveau 1, le
  non-plafonnement (invariant : N achats = N niveaux distribués au
  total, peu importe la forme), et le bonus de score réel sur une
  pose.
- **"Color Mastery", le sibling exact de Piece Mastery** : sur demande
  explicite ("Il faudrait faire la même chose avec les couleurs") —
  même mécanique complète, calquée mot pour mot sur Piece Mastery mais
  indexée par `PieceColor` au lieu de `ShapeId` :
  `UpgradeId.ColorMastery` (Bank pool, sans sous-choix),
  `RunManager.GrantColorMastery` (tire une des 4 couleurs de base via
  `PieceColorUtility.BaseColors` — jamais Joker — et incrémente son
  niveau dans `_colorMasteryLevels`, sans plafond), `ColorCarouselView`
  (nouveau fichier, clone de `ShapeCarouselView`) et
  `RunManager.ApplyColorMasteryBonus` (`niveau - 1` points, nouvel
  event `ScoreEventType.ColorMastery` / `PlacementResult.
  ColorMasteryBonus`, vérifié sur la couleur RÉELLEMENT posée —
  `placementColor`, après résolution Chameleon le cas échéant). Seule
  différence de présentation notable : contrairement au carrousel de
  formes (grisé, "la couleur importe peu"), le carrousel de couleurs
  montre chaque candidat dans sa VRAIE couleur sur une tuile carrée
  neutre (`ShapePreviewFactory.Build` avec la forme `Sq2`) — ici c'est
  la couleur qui est l'axe pertinent. Une pièce Joker (dont la couleur
  de remplissage reste `PieceColor.Joker`) ne reçoit jamais ce bonus,
  par simplicité — contrairement à Devotion, aucune résolution
  "meilleure couleur possible" n'est appliquée ici. Mêmes 5 tests
  miroirs ajoutés dans `RunManagerTests.cs` (achat réel, défaut niveau
  1, non-plafonnement, bonus de score réel, absence de bonus sur une
  couleur jamais montée).
- **Titre/niveau flous sur les cartes Mastery, corrigé** : sur rapport
  explicite ("Les titre et level pour les cartes de mastery sont flou
  a cause du blur") — `ShapeCarouselView`/`ColorCarouselView`
  appliquaient `FontStyle.Bold` sur ces deux textes ; la police
  Digitalt n'a pas de vraie graisse grasse, donc Unity la simule en
  redessinant une copie décalée, ce qui donne cet effet flou plutôt
  que gras — exactement le même bug déjà documenté (et évité) dans
  `UpgradeCardFactory` ("No FontStyle.Bold here... used nowhere else
  in the codebase" — vrai jusqu'à ces deux nouveaux fichiers). Retiré
  des deux ; la taille seule porte l'emphase, même convention que
  partout ailleurs dans le jeu.
- **Bonus Mastery par tuile plutôt que par pièce, corrigé** : sur
  rapport explicite ("J'ai seulement eu un point bonus pour la pièce
  au lieu d'un point bonus pour chaque tuile. Chaque tuile devient
  niveau 2. Donc chaque fois que cette tuile est comptabilisé on fait
  +1") — Piece Mastery et Color Mastery appliquaient leur bonus comme
  un montant fixe une seule fois par placement (calculé après coup
  dans `RunManager`, sans jamais toucher au `Cell` lui-même), ce qui
  sous-comptait toute pièce de plus d'une tuile et ne se redéclenchait
  jamais sur un placement ultérieur qui ne faisait que regrossir le
  même groupe. Refait pour suivre exactement le même patron que les
  tuiles dorées "Seeder" : deux nouveaux champs persistants
  `Cell.ShapeMasteryBonus`/`Cell.ColorMasteryBonus`, tamponnés sur
  chaque tuile de la pièce (une nouvelle méthode
  `RunManager.StampMasteryBonuses`, appelée avant
  `GridManager.PlacePiece`) plutôt que calculés après coup ; la boucle
  de score par groupe dans `GridManager.PlacePiece` les relit
  désormais tuile par tuile, exactement comme `Cell.IsGolden`, donc
  chaque tuile Mastery recompte sa propre valeur à chaque fois que son
  groupe est re-marqué — y compris bien après le placement qui l'a
  montée de niveau. Deux nouveaux tests dans `GridManagerTests.cs`
  vérifient qu'une pièce à 2 tuiles compte bien +2 (pas +1) et que ce
  bonus se redéclenche sur un placement ultérieur qui fait juste
  grossir le même groupe ; les tests existants de `RunManagerTests.cs`
  corrigés pour tenir compte du nombre de tuiles de la pièce testée.
- **Nouveau visuel de bouton fourni par le joueur** : sur demande
  explicite ("J'ai ajouté 160x48 [...] peux-tu remplacer les boutons
  existants? Il est blanc, tu peux le recolorier a bon escient") —
  l'asset `Assets/Resources/Buttons/160x48.png` (rectangle arrondi
  blanc ~132x40, rayon de coin ~18px) remplace la forme des deux
  sprites de fond de bouton (`pill_button_blue.png`/
  `pill_button_danger.png`, chargés par `UISprites`), qui pilotent TOUS
  les boutons du jeu (Play, Buy, Confirm, Reroll, etc.) puisqu'ils
  passent tous par `UIFactory.CreateButton`. Recoloré par une simple
  multiplication par pixel (valeur de gris × couleur cible), ce qui
  préserve la bande d'ombre du bas proportionnellement dans les deux
  teintes (bleu #65AED6 pour l'action positive, rouge/danger #B56D7F
  pour l'action négative) sans la redessiner à la main. Bordure
  9-slice ajustée à 18/0/18/0 (au lieu de 24/0/24/0) pour matcher le
  nouveau rayon de coin, plus petit que l'ancien sprite. L'asset brut
  fourni est supprimé du dépôt une fois replié dans les deux variantes
  colorées, qui sont les seules que le code charge réellement.
- **Retrait du contour sur les boutons** : sur demande explicite
  ("Peux-tu retirer le contour sur les boutons, ça fait très peu
  quali") — `UIFactory.FinishButton` n'appelle plus `AddThickOutline`,
  ce qui retire le contour noir épais "comic" de TOUS les boutons du
  jeu d'un coup (ils passent tous par cette même méthode). Les autres
  éléments (cartes du shop, panneaux, badges, slots de main, etc.) qui
  appellent `AddThickOutline` directement de leur côté gardent leur
  contour — seul celui des boutons est retiré.
- **Boutons pixelisés, corrigé** : sur rapport explicite ("Je trouve
  que les boutons font très pixelisé les images") — les deux sprites
  de fond de bouton importent en filtrage Point (comme tous les autres
  sprites de `Icons/`), ce qui échantillonne leurs coins arrondis
  anti-crénelés au pixel le plus proche plutôt qu'en lissant entre
  deux pixels ; ça donnait un escalier bien visible sur le coin, que
  l'épais contour noir retiré à l'étape précédente cachait jusque-là.
  Passé en filtrage Bilinéaire pour ces deux sprites uniquement (les
  autres sprites du dossier, en vrai pixel art, gardent leur filtrage
  Point d'origine).
- **Mastery devient son propre type d'upgrade** : sur demande
  explicite ("J'aimerais qu'on sépare les mastery upgrades des pieces
  upgrades pour qu'elles soient leur propre type") — Piece Mastery et
  Color Mastery n'étaient que 2 entrées de plus dans le pool Bank
  (partageant son étiquette "Piece Upgrade" avec Remove/Duplicate/
  Joker/Recolor/Random Piece/Random Modifier/Modifier Upgrade).
  Nouveau `UpgradePool.Mastery` + `UpgradeCatalog.MasteryPool`,
  étiquette "Mastery Upgrade" propre (`UpgradeVisualDefaults.
  GetPoolLabel`), et ses propres chances au tirage d'un slot Casino du
  shop plutôt que d'être noyé dans le reste du pool Bank — demandé en
  retour : 40% Mastery / 40% Piece Upgrade / 20% Tile Upgrade (au lieu
  de 75% Bank incluant Mastery / 25% Grid), voir `RunManager.
  RollUpgradeSlot`/`EconomyConstants.MasteryUpgradePoolChancePercent`.
  Corrigé au passage un doublon de texte pré-existant sur les cartes
  mystère du shop ("Piece Upgrade upgrade").
  Au passage, CI était rouge depuis le dernier push direct du joueur
  (rareté de `RemovePiece` remontée de Rare à Common) : le test
  statistique qui vérifiait que `RemovePiece` apparaissait BEAUCOUP
  moins souvent que `DuplicatePiece` n'avait plus de sens une fois les
  deux à la même rareté — remplacé par un test qui vérifie qu'elles
  apparaissent maintenant à un taux comparable.
- **Modifier (Random Modifier/Modifier Upgrade) devient aussi son
  propre type** : sur demande explicite ("L'upgrade 'upgrade
  modifier' devrait être dans le type random modifier"), suivie d'une
  plainte de fréquence ("le type random modifier arrive un peu trop
  souvent comme upgrade") — même traitement que Mastery juste avant :
  nouveau `UpgradePool.Modifier` + `UpgradeCatalog.ModifierPool`,
  étiquette "Modifier Upgrade" propre, et ses propres chances au
  tirage d'un slot Casino — 10% Modifier / 35% Mastery / 35% Piece
  Upgrade / 20% Tile Upgrade (choix confirmé par le joueur, coupant
  d'un coup la part globale de Random Modifier). Retiré au passage le
  bonus de poids +12 que Random Modifier avait dans
  `UpgradeSystem.GetWeight` — il n'en a plus besoin maintenant qu'il
  n'est plus noyé parmi 7 autres items Bank, et partage un simple
  50/50 Uncommon avec Modifier Upgrade dans son propre petit pool.
  Corrigé au passage un commentaire de `RunManager.
  ApplyPurchasedUpgrade` resté obsolète depuis le split Mastery
  (citait encore `UpgradeCatalog.BankPool` pour Piece/Color Mastery).
- **Rééquilibrage des % du shop Casino** : sur demande explicite ("10%
  Modifier / 40% Mastery / 40% Piece Upgrade / 10% Tile Upgrade") —
  Tile Upgrade cède 10 points (20% → 10%) pour ramener Mastery et
  Piece Upgrade à 40% chacun à parts égales, Modifier restant à 10%.
  Simple changement des 4 constantes dans `EconomyConstants.cs`.
- **Cartes de pièces 30% plus petites + descriptions raccourcies** :
  sur demande explicite ("Pour les upgrades qui montrent 5 pièces,
  met les carte de piece 30% plus petit. Aussi pas besoin de la
  description complete... Idem pour duplicate piece ou remove
  piece"). Les deux vues qui montrent 5 cartes de pièce sélectionnables
  — `PieceChoiceView` (Random Piece, candidats fraîchement tirés) et
  `DraftView` (Retirer/Dupliquer/Recolorer, types déjà dans le deck) —
  ont leurs constantes de taille réduites de 30% (`CellSize` 160→112,
  `PreviewCellSize` 140→98, `PreviewSize` 116→81 dans les deux). Les
  descriptions de `RemovePiece`/`DuplicatePiece`/`RandomPiece` dans
  `UpgradeDefinition.cs` sont raccourcies à "Choose 1 piece to
  remove/duplicate/add..." — le picker à 5 cartes montre déjà
  visuellement ce qu'il y a à choisir, la description répétait juste
  la même chose en plus long.
- **Écran Retirer/Dupliquer/Recolorer pas centré verticalement,
  corrigé** : sur rapport explicite ("Il faut ajuster la position
  vertial de tout au centre de l'écran"), confirmé "trop haut (colle
  vers le haut de l'écran)" — `DraftView` (le picker de type de pièce
  pour Retirer/Dupliquer/Recolorer) plaçait sa carte à une position
  FIXE (`cardTopY = -20f`, collée en haut de l'écran) au lieu de
  centrer le bloc comme le font déjà `PieceChoiceView`/`TileChoiceView`
  — contrairement à `PieceChoiceView` (qui, lui, était déjà bien
  centré) c'est bien `DraftView` qui avait ce bug, pas la réduction de
  30% des cartes en elle-même. Passé au même calcul "mesurer tout,
  centrer le bloc entier" que les deux autres vues.
- **Cartes de tiles (TileChoiceView) rapetissées pour matcher les
  pieces** : sur rapport explicite ("Les tiles upgrades 5 tiles
  preview sont plus gros que sur les pieces upgrades, il faudrait les
  rapetisser un peu") — `TileChoiceView` (le picker à 5 tuiles pour
  les upgrades Grid-pool comme Golden Cells/Tinted Cells/etc.) gardait
  encore ses tailles d'origine (`CellSize` 140, `PreviewSize` 116) de
  avant la réduction de 30% appliquée aux vues de pièces. Alignées sur
  les mêmes valeurs que `DraftView` (140→98, 116→81) pour que les deux
  types de picker à 5 cartes se ressemblent.
- **Niveau de Mastery affiché sous chaque pièce du picker Retirer/
  Dupliquer/Recolorer** : sur demande explicite ("Remove a piece, il
  faudrait mettre le level de la pièce sous son preview pour avoir une
  meilleur idée de ce qu'on remove") — `DraftView.BuildTypePreviewCell`
  affiche maintenant "Lv. N" sous chaque candidat, même formule et
  même style que `PieceChoiceView` (niveau couleur + niveau forme - 1).
  Affiché pour Dupliquer/Recolorer aussi puisqu'ils partagent cette
  même fonction de construction de carte et que l'info est tout aussi
  pertinente pour eux — un label nom/compte avait été explicitement
  refusé ici par le passé, mais ce n'était pas ce qu'on demandait
  cette fois. `ShowForPendingUpgrade` prend maintenant un `RunManager`
  en plus pour calculer ce niveau ; `PreviewCellSize` remonté à 112
  (la taille de carte de `PieceChoiceView`) pour laisser la place au
  label — `PreviewSize` (le glyphe lui-même) reste à 81, aligné avec
  `TileChoiceView`.
- **Mode Endless après la victoire** : sur demande explicite ("Après 8
  rounds, on garde l'écran de victoire, mais j'aimerais que le joueur
  ait l'option d'aller en endless mode, toujours avec un boss chaque 4
  rounds, pour continuer sa run ou de retourner au menu") — l'écran de
  victoire garde son bouton "New Run" et gagne un bouton "Continue
  (Endless)". Nouveau `RunManager.IsEndless` + `ContinueEndless()` :
  rouvre le shop de la ronde 8 exactement comme n'importe quelle fin
  de ronde normale (plutôt que de sauter direct à la ronde 9), puisque
  la seule raison pour laquelle ce shop était sauté était que la run
  allait se terminer — ce qui n'est plus vrai une fois ce bouton
  cliqué. `CurrentQuota`/`CurrentBudget` lisent maintenant au-delà du
  tableau Quotas/PieceBudgets du challenge une fois en Endless : le
  quota continue de grimper avec le même ratio que les 2 dernières
  rondes programmées (Classic : 33000/17200 ≈ x1.92, appliqué en
  boucle), et le budget de pièces répète en boucle les 4 dernières
  entrées programmées (Classic : 28/28/28/22) — ce qui garde
  naturellement un boss toutes les 4 rondes en Endless aussi, puisque
  `IsBossRound`/`RunConfig.BossRoundInterval` n'ont jamais dépendu de
  la taille du tableau. Corrigé au passage deux affichages "X/8" qui
  auraient semblé casser un plafond qui n'existe plus une fois en
  Endless (le HUD en jeu et le récap de fin de run). Pour éviter de
  compter une même run deux fois dans les statistiques meta si elle
  finit par perdre en Endless (`MetaStatsRecorder.
  RecordEndlessExtension`, distinct de `RecordRunOutcome`) : la
  victoire initiale paie déjà TotalRunsPlayed/TotalVictories/le bonus
  de victoire, donc la défaite éventuelle en Endless ne paie plus que
  les étoiles des rondes *additionnelles* effectivement passées.
- **Système d'ennemis / autobattling (vertical slice)** : sur demande
  explicite ("Je veux faire un shift du jeu pour ne pas simplement
  être un simple puzzle mais ajouter un petit peu d'autobattling"),
  d'après un GDD étendu fourni par le joueur (nouvelle section "07
  Enemy System & Combat"). Nouveau namespace `Contigu.Core.Enemies` :
  `EnemyId`/`EnemyDefinition`/`EnemyCatalog` (3 ennemis construits
  pour cette première passe : Basic, Locker, Poisoner — Heavy Locker/
  Plague/Thief/Reclaimer/Leech restent à faire), `EnemyInstance`
  (HP courant, état propre à Locker/Poisoner) et `EncounterCatalog`
  (quel(s) ennemi(s) pour quelle ronde — pour l'instant seulement les
  rondes 1 à 4 de Classic : Basic, Locker, Poisoner, puis Locker+
  Poisoner en ronde 4 à la place d'un vrai boss). Décisions de design
  confirmées explicitement par le joueur avant le code : les dégâts
  = le score du placement (pas de nouvelle stat d'attaque), tuer
  tous les ennemis d'une ronde remplace la quota comme condition de
  victoire ("il n'y a plus de quota"), et l'Endless (hors scope ici)
  scalerait par plus d'ennemis simultanés plutôt que par du HP. Le
  refill de main par vague ("quand les 3 slots sont vides, un Shuffle
  gratuit remplit la main") existait déjà tel quel dans
  `DeckManager.PlayFromHand` — rien à changer là, seulement router les
  2 points d'appel de `Deck.DrawNewHand` qui sont de VRAIS Shuffles
  déclenchés PENDANT la ronde (le refill après un placement, et un
  Shuffle manuel) à travers un nouveau `RunManager.DrawFreshHand` qui
  résout d'abord l'effet "On Shuffle" de chaque ennemi vivant (Locker
  déplace son verrou de case — réutilise
  `GridManager.LockFreeCellsAndCheckClears` — ; Poisoner empoisonne
  une case déjà remplie, cumulatif, via un nouveau `Cell.IsPoisoned`).
  Le 3e point d'appel (la main de DÉPART d'une ronde, dans
  `StartRound`, quand la main héritée de la ronde précédente était
  déjà vide) reste un `Deck.DrawNewHand` tout simple exprès — sinon un
  ennemi pouvait parfois déclencher son effet avant même que le
  joueur ait posé une seule pièce contre lui, selon que la main se
  soit vidée exactement à la fin de la ronde précédente ou pas ; un
  test existant (`MultCinqRisque_GivesFlatAdditiveMultBonus_
  LikeMultUn`) est tombé en CI exactement sur ce cas de figure
  (Locker verrouillait (0,0) avant le `PlacePiece(0, 0, 0)` du test).
  Un placement qui rescore un groupe à travers une case empoisonnée
  compte négatif pour cette case précise (`RunManager.
  ApplyPoisonScoreRule`, même squelette que `ApplyCursedColorScoreRule`
  pour le boss "Cursed Color" mais qui inverse le signe au lieu de
  retirer l'événement) — assez pour littéralement soigner l'ennemi si
  le score net du placement devient négatif. `EvaluateRoundEnd`
  bascule sur "tous les ennemis morts" au lieu de "quota atteinte"
  uniquement quand `RunManager.HasActiveEncounter` est vrai ; partout
  ailleurs (rondes 5 à 8, Endless, Marathon, Chaos) la quota continue
  de gouverner exactement comme avant. `DebugForceRoundComplete` (le
  raccourci utilisé par ~70 tests EditMode préexistants pour sauter
  une ronde) tue maintenant aussi tous les ennemis d'un coup en plus
  de fixer RoundScore à la quota, pour rester compatible avec cette
  suite de tests existante sans la réécrire. Volontairement scope à
  Core seulement pour cette passe (le HUD/la Presentation n'affichent
  pas encore les ennemis/leur HP/le poison/le verrou — prochaine étape
  logique avant que ce soit vraiment jouable en Unity).
- **Système d'ennemis — affichage en jeu** : suite directe de l'item
  précédent, sur demande explicite ("Le HUD/la Presentation n'affichent
  pas encore les ennemis, leur HP, le poison ou le verrou ... C'est la
  suite logique avant que ce soit vraiment jouable"). La barre de
  score en haut du HUD se transforme pendant un round de combat
  (`HudView.SetEncounter`, appelé depuis `Refresh` quand `RunManager.
  HasActiveEncounter` est vrai) : elle affiche le nom et le HP de
  l'ennemi actuellement visé (celui qui encaisse les dégâts en premier
  — voir `RunManager.ApplyDamageToEncounter`) au lieu du score/quota,
  remplie en rouge danger (`UITheme.Danger`) plutôt qu'en or, avec un
  "(+N in queue)" si un 2e ennemi encore vivant attend derrière (ronde
  4 : Locker+Poisoner). Un nouveau drapeau interne `_isEncounterMode`
  rend `SetScores` muet pendant ce temps, pour que les nombreux appels
  "progressifs" existants de `GameBootstrap.PlayPlacementSequence`
  (pensés pour la barre de quota) n'écrasent pas l'affichage ennemi —
  volontairement pas d'animation progressive du HP pendant la séquence
  de score pour cette passe, juste la valeur finale affichée dès le
  début. Le texte de statut (`GameBootstrap.GetCurrentRoundStatus`)
  liste aussi les ennemis de la ronde ("Enemy encounter: Locker,
  Poisoner", avec "(defeated)" une fois morts). Sur la grille, le
  verrou de Locker réutilise tel quel le visuel de case verrouillée
  déjà existant (`Cell.IsLocked`, rien à faire) ; un nouveau badge
  coin bas-gauche (le seul des 4 coins encore libre) affiche
  `Cell.IsPoisoned` en rouge danger, même pattern que le badge golden
  existant (`GridCellView`/`GridView`).
- **Système d'ennemis — 3 ajustements** : sur demande explicite ("Il
  n'y a pas de tooltip pour la tile empoisonné, il en faut un" /
  "LA locked cell ne peut être dans une cleared line" / "Enleve la
  progress bar pour le quota. Au lieu met une petite image en haut
  pour chaque ennemi de gauche a droite pour la priorité").
  1. Nouveau `PoisonBadgeView` (même pattern que `TraitBadgeView`) :
     survoler le badge de poison affiche le `TooltipView` partagé
     avec son explication, au lieu de rester muet.
  2. `RunManager.ResolveLockerShuffleEffect` verrouille maintenant via
     `GridManager.LockRandomCells` (verrou simple, sans re-vérifier
     les lignes) au lieu de `LockFreeCellsAndCheckClears` — le verrou
     de Locker ne peut donc plus jamais compléter et clear une ligne
     tout seul ; ce comportement reste spécifique à l'ancien effet de
     boss ProgressiveCellLock (`ApplyBossLockTick`), pas à cet ennemi.
  3. `HudView` cache complètement la barre de score pendant un round
     de combat (au lieu de la détourner pour afficher le HP) et montre
     à la place une rangée de jusqu'à 3 petites icônes carrées, une
     par ennemi de `RunManager.CurrentEncounter`, dans l'ordre gauche
     à droite = ordre de priorité (le plus à gauche encaisse toujours
     les dégâts en premier — voir `ApplyDamageToEncounter`). Chaque
     icône garde sa teinte propre (Locker en bleu clair, Poisoner en
     rouge danger) et son propre texte "HP actuel/max" ; un ennemi mort
     garde sa place dans la rangée mais devient gris quasi-transparent
     plutôt que de disparaître, pour que l'ordre/le compte ne bouge
     jamais visuellement.
- **Bande d'ennemis + HP sous l'icône** : sur demande explicite
  ("Peux-tu ajouter une bande en haut de l'écran avec une couleur
  clair pour mettre les ennemies à l'intérieur. Aussi il faut ajouter
  la vie d'un ennemi sous lui"). `HudView.BuildEnemyBand` remplace
  l'ancienne rangée flottante par un vrai bandeau (`UITheme.PanelLight`,
  même hauteur que l'ancienne barre de quota pour garder le même
  espacement avec le texte de statut) qui s'affiche/se cache avec elle.
  Chaque icône d'ennemi est maintenant dans son propre "slot" (icône +
  label HP empilés verticalement via un `LayoutElement` de taille
  fixe) au lieu d'avoir le texte HP superposé par-dessus l'icône —
  le HP se lit maintenant juste en dessous, jamais sur l'icône elle-même.
- **Dégâts différés en fin de calcul + drain combo→dégâts, bandeau
  d'ennemi plus bas, tooltip d'effet au survol** : sur demande
  explicite ("Lorsqu'on compte le pointage du combo d'une pièce, il
  faut faire les dégâts seulement à la fin du calcule et j'aimerais
  qu'on attende 1 seconde avant de commencer une animation où on
  descend le pointage du combo pour le transférer en dégâts
  progressif. Aussi l'ennemi est trop haut. Il faut aussi pouvoir
  hover sur l'ennemi pour avoir plus de détails sur ce qu'il fait
  comme effet lorsqu'on shuffle").
  1. `GameBootstrap.OnCellClicked` capture maintenant le HP de l'ennemi
     ciblé (le premier vivant, voir `ApplyDamageToEncounter`) avant et
     après `RunManager.PlacePiece`, et tient son affichage (`HudView.
     SetEnemyHpDisplay`) à la valeur d'avant pendant toute la cascade
     de score existante — exactement comme `roundScoreBefore`/
     `lueurBefore` le font déjà pour le score et la Lueur. Une fois la
     cascade et le force-sync du total terminés, `PlayPlacementSequence`
     attend 1 seconde (`WaitForSeconds(1f)`) puis lance une nouvelle
     coroutine `DrainComboIntoDamage` qui fait descendre en lockstep,
     sur 0.6s, le total du combo (`ComboView.SetTotal`, nouvelle
     méthode qui ne touche pas aux pastilles chips/mult déjà figées)
     vers 0 et le HP affiché de l'ennemi vers sa valeur finale — le
     score "se transfère" visuellement en dégâts. Sauté entièrement
     si le total est ≤ 0 (un placement entièrement scoré à travers du
     poison soigne l'ennemi au lieu de lui faire mal — rien à "drainer").
  2. `HudView.EnemyBandHeight` passe de `BarHeight` (68) à `BarHeight +
     EnemyIconTopPadding` (82, nouvelle constante = 14) et chaque icône
     est maintenant décalée de `EnemyIconTopPadding` vers le bas dans
     son slot au lieu d'être collée en haut — l'ennemi n'est plus
     plaqué contre le tout haut de l'écran. Le décalage vertical fixe
     du texte de statut dans `GameBootstrap.BuildUI` dérive maintenant
     directement de `HudView.EnemyBandHeight` plutôt que d'être une
     valeur en dur (-80), pour que les deux ne puissent plus jamais
     diverger.
  3. Nouveau `Presentation.EnemyIconView` (même patron que
     `PoisonBadgeView`/`TraitBadgeView`, mais sans forwarding de clic,
     l'icône ne chevauchant rien de cliquable) : affiche le
     `TooltipView` partagé avec le nom et la nouvelle description
     d'effet de l'ennemi (`EnemyDefinition.Description`, ajoutée et
     renseignée pour Basic/Locker/Poisoner dans `EnemyCatalog`) au
     survol. `HudView.BuildEnemyBand` ajoute ce composant à chaque
     icône et `SetEncounter` l'initialise à chaque refresh ; la
     construction de `TooltipView` dans `GameBootstrap.BuildUI` est
     déplacée avant celle de `HudView` (au lieu d'après) pour pouvoir
     la lui passer.
- **Carte du combo clampée à l'écran** : sur rapport explicite ("Dependant
  de la resolution le pointage du combo est un peu hors ecran"), sur un
  ratio d'écran étroit/portrait la carte du combo (positionnée au milieu
  de l'espace entre le bord de la grille et le bord de l'écran) pouvait
  être plus large que cet espace et dépasser hors de l'écran. `GameBootstrap.
  BuildUI` force maintenant un rebuild de layout de `comboRect` AVANT de
  calculer sa position (au lieu d'après), pour connaître sa largeur réelle,
  puis clampe `sidePanelCenterX` (partagé avec le readout Lueur et, en
  négatif, `ModifierPanelView`, plus étroit) pour que le bord droit de la
  carte ne dépasse jamais le bord de l'écran, quitte à se rapprocher un peu
  plus de la grille que le centrage parfait ne le voudrait.
- **L'icône d'ennemi ne devient "morte" qu'une fois le drain terminé** : sur
  rapport explicite ("Les ennemies deviennent mort avant l'animation de
  dégât, il faut vraiment attendre que l'ennemi soit rendu à 0hp"), même si
  le label HP restait bien tenu à sa valeur d'avant pendant la cascade (voir
  bullet précédent), `HudView.SetEncounter` lisait `EnemyInstance.IsDead`
  en direct sur le modèle — déjà vrai dès `RunManager.PlacePiece` — donc la
  teinte grise "mort" de l'icône apparaissait instantanément, avant même le
  délai d'1s et l'animation de drain. `HudView.SetEnemyHpDisplay` prend
  maintenant `EnemyId identity` et `bool isDead` explicites (au lieu de lire
  le modèle) pour retenir la teinte "vivant" tout au long du hold et du
  drain, et ne bascule la teinte à "mort" que sur la toute dernière frame de
  `GameBootstrap.DrainComboIntoDamage`, une fois le HP affiché réellement
  descendu à 0.
- **Le Shuffle manuel ne rafraîchissait pas la grille** : sur rapport
  explicite ("j'ai fait un shuffle avant d'avoir 0 slots rempli et les
  ennemies n'ont pas trigger leur effet. C'est pas à chaque 3 pièce joué
  forcement") — l'effet de Shuffle de Locker/Poisoner se déclenchait bel et
  bien dans le modèle (`RunManager.ShuffleHand` appelle déjà `DrawFreshHand`
  → `ResolveEnemyShuffleEffects`, peu importe si la main était pleine ou
  vide), mais `GameBootstrap.OnShuffleRequested` ne rafraîchissait que la
  main (`_handView.Refresh()`), jamais la grille — le nouveau verrou de
  Locker ou la nouvelle tuile empoisonnée de Poisoner ne s'affichaient donc
  jamais après un clic sur le bouton Shuffle, seulement après un refill
  automatique de fin de main (où `_gridView.RefreshHoldingClearedCells`
  tourne déjà). Ajout d'un `_gridView.Refresh()` après un shuffle manuel
  réussi.
- **Carte du combo toujours hors écran en Full HD** : sur rapport explicite,
  après le premier clampage ("En full HD resolution, la box de combo est
  toujours hors écran a droite") — un ratio large (FHD = 16:9) devrait
  pourtant largement avoir la place nécessaire avec le clamp déjà en place.
  La cause réelle : `GameBootstrap.BuildUI` lisait `mainRoot.rect.width`
  pour connaître la largeur du canvas, mais ce `RectTransform` n'est garanti
  correct qu'une fois que le `CanvasScaler` a appliqué son facteur
  d'échelle — pas forcément déjà fait au moment où ce `Build` tourne — donc
  cette lecture pouvait renvoyer une largeur bien plus PETITE que la vraie,
  sous-clampant `sidePanelCenterX` et laissant la carte dépasser le vrai
  bord (large) de l'écran une fois le canvas réellement calé. Remplacé par
  un calcul direct depuis `Screen.width`/`Screen.height` (même formule que
  le `CanvasScaler`, match-height sur la référence de 800 — voir
  `BuildCanvas`), fiable dès la première frame, indépendant du timing du
  `CanvasScaler`.
- **Effets de tuiles différés jusqu'à l'ennemi à 0hp, shuffle/effets
  d'ennemi différés, poison affecte aussi les modifiers (ex. Contrast),
  poison survit au clear jusqu'au prochain shuffle (roaming comme
  Locker), +3/-3 sur une tuile clear empoisonnée, fade out de l'ennemi
  à 0hp** : sur demandes explicites successives :
  1. *"Les effets de tuiles s'effacent avant que l'ennemi soit rendu a
     0hp dans le HUD ce qui est confusing"* — `GameBootstrap.
     PlayPlacementSequence` compte maintenant les points des tuiles
     clear/détruites PENDANT la cascade de score comme avant, mais ne
     les vide plus visuellement (burst + `ClearCellVisual`, nouveau
     `PlayTileClearBursts`) qu'une fois le drain de dégâts (et son
     éventuel fade out) terminé, via un nouveau `deferTileClear`
     (actif seulement si un ennemi encaisse vraiment des dégâts
     positifs ce placement — un round sans combat garde l'ancien
     timing immédiat).
  2. *"Il faut attendre la fin de décompte de point avant de faire
     l'action de shuffle et les effets des ennemies qui vont avec"* —
     `RunManager.PlacePiece` continue d'exécuter le refill de main et
     les effets de Shuffle des ennemis de façon synchrone (changer ce
     timing côté Core aurait cassé un grand nombre de tests existants
     qui dépendent du refill immédiat), mais `GameBootstrap.
     OnCellClicked` capture maintenant un snapshot de chaque cellule
     verrouillée/empoisonnée avant/après le placement et les tient
     cachées (`GridView.RefreshHoldingClearedCells`'s
     `deferredLockCells`, déjà utilisé pour le boss) ainsi que la main
     elle-même (nouveau `HandView.RefreshHoldingEmpty`) jusqu'à la
     toute fin de la séquence — le joueur ne voit donc le nouveau
     verrou/poison ni la nouvelle main qu'une fois son placement
     entièrement résolu.
  3. *"Valider pour les poison tiles, si un modifier utilise cette
     case là spécifiquement c'est négatif aussi. Exemple pour le
     modifier contrast, si la tuile adjacente d'une autre couleur est
     négative"* — nouveau `ScoreEvent.ReferencedPosition` (en plus de
     `Position`), renseigné par `GridManager.ApplyContraste` avec la
     cellule contrastante qui a déclenché le bonus ;
     `RunManager.ApplyPoisonScoreRule` bascule maintenant un événement
     en négatif si `Position` OU `ReferencedPosition` est empoisonné.
  4. *"Lorsqu'une poison tile est cleared, elle doit rester présente
     sur la grille. Pas la tuile, seulement l'effet poison jusqu'au
     prochain shuffle. Les poison tiles doivent être retiré lors d'un
     shuffle pour mieux être replacé aléatoirement, comme pour les
     locked cell. Idem pour le +3 de cleared cell, il doit faire -3"*
     — `Cell.ClearFill` ne réinitialise plus `IsPoisoned` (seul
     `ResetForNewRound` le fait, en début de round) ; `RunManager.
     ResolvePoisonerShuffleEffect` relâche maintenant SES cellules
     empoisonnées avant d'en choisir une nouvelle, exactement comme
     `ResolveLockerShuffleEffect` (plus d'accumulation : une seule
     tuile empoisonnée à la fois). Le +3 par tuile clear était déjà
     correctement inversé en -3 côté Core (`ApplyPoisonScoreRule`
     couvrait déjà `ScoreEventType.LineClear`) mais `GameBootstrap`
     affichait un "+3" codé en dur peu importe le signe réel — la
     boucle de score des `ClearedCells` lit maintenant le montant signé
     réel dans `placement.ScoreEvents`. Au passage, le popup générique
     de la cascade de score (tous types confondus) affichait aussi
     toujours "+" devant un montant négatif ("+-12") — corrigé pour
     afficher le signe réel en rouge (`UITheme.Danger`).
  5. *"Lorsqu'un ennemi se rend a 0HP, attends 0.25 secondes puis fait
     une animation de fade out"* — nouveau `HudView.FadeOutEnemySlot`,
     appelé par `GameBootstrap.DrainComboIntoDamage` après un délai de
     0.25s une fois le HP affiché réellement descendu à 0.
     `HudView.SetEncounter` ne retouche plus la teinte/couleur d'un
     ennemi déjà mort (pour ne pas annuler le fade out au prochain
     `Refresh` déclenché par le placement suivant).
- **Une ligne contenant une locked cell de Locker ne peut plus être clear**
  : sur rapport explicite ("Tu ne devrais pas pouvoir clear une ligne qui
  contient une locked cell"). `GridManager.IsRowComplete`/`IsColumnComplete`
  ignoraient purement et simplement toute cellule `IsLocked` pour décider
  si une ligne était complète — un comportement voulu pour le verrou du
  boss (`ProgressiveCellLock`/`LockFreeCellsAndCheckClears`, conçu pour
  laisser une ligne se compléter autour de son verrou) et pour une tuile
  Bastion (`IsBastion`, conçue pour continuer à faire gagner le bonus de
  clear sans jamais se vider), mais ça permettait aussi, par effet de bord,
  de clear une ligne complète autour du verrou de l'ennemi Locker — vidant
  l'obstacle de tout son intérêt. Nouveau `Cell.IsLineClearObstacle`,
  posé/retiré uniquement par `RunManager.ResolveLockerShuffleEffect`/
  `CleanUpDefeatedEnemy` en même temps que `IsLocked` : une cellule avec ce
  drapeau n'est plus ignorée dans `IsRowComplete`/`IsColumnComplete` (elle
  tombe dans la vérification `IsFilled` normale, qu'elle ne peut jamais
  passer puisque `CanPlace` refuse déjà d'y poser une pièce) — toute la
  ligne/colonne qui la contient ne peut donc plus jamais se compléter tant
  que ce verrou précis est là. Le verrou du boss et Bastion restent
  inchangés (aucun des deux ne pose ce nouveau drapeau).
- **Tuile empoisonnée clear trop tôt / doit garder son état visuel** : sur
  rapport explicite ("Lorsqu'une ligne est cleared avec une tuile
  empoisonné, la tuile empoisonné est présentement supprimé trop tôt
  visuellement, elle doit se supprimé en même temps que les autres dans le
  bon ordre. D'ailleurs il faut garder le state empoisonné visuellement
  aussi"). La vraie cause : `GameBootstrap.OnCellClicked` construisait
  `deferredRevealCells` en concaténant les DEUX snapshots complets
  (avant/après placement) de chaque cellule verrouillée/empoisonnée, au
  lieu de leur différence symétrique — n'importe quelle cellule
  empoisonnée AVANT ce placement ET toujours empoisonnée APRÈS (le cas
  normal d'une tuile empoisonnée qui se fait clear ce tour-ci, sans
  rapport avec un éventuel refill de main) se retrouvait donc à tort dans
  `deferredRevealCells`. `GridView.RefreshHoldingClearedCells` ignore
  complètement toute cellule présente dans `deferredLockCells` — cette
  tuile ne recevait donc JAMAIS son traitement normal "tenue remplie avec
  sa couleur d'avant clear", restant plutôt affichée telle que
  `GridView.ClearHover` (déclenché juste avant par
  `_gridView.SetSelectedShape(null)`) l'avait déjà dessinée — son vrai
  état (vide, mais badge poison visible puisqu'il persiste maintenant
  après `ClearFill`) — jusqu'au refresh final. `deferredRevealCells` ne
  contient maintenant que les cellules dont le statut a VRAIMENT changé
  (différence symétrique avant/après), donc une tuile empoisonnée qui se
  fait clear suit exactement le même traitement que ses voisines (tenue
  avec son badge poison, puis vidée au même moment, dans le même ordre,
  par `PlayTileClearBursts`).
- **Bonus de palier (Piece/Color Mastery) invisible quand négatif** : sur
  rapport explicite ("Les points bonus de level d'une pièce doivent aussi
  être comptabilisé négativement lorsqu'une de ses tuiles est empoisonné")
  — `RunManager.ApplyPoisonScoreRule` couvrait déjà `ScoreEventType.
  ShapeMastery`/`ColorMastery` et recalculait correctement l'agrégat en
  négatif, mais `GameBootstrap`'s popup de bonus de palier faisait
  `if (masteryBonus <= 0) { continue; }` — un bonus négatif (ou nul)
  n'était donc jamais affiché ni compté dans le score progressif affiché.
  Changé pour `== 0` et affiche maintenant le vrai montant signé en rouge
  quand négatif, même pattern que les autres popups de score déjà
  corrigés pour le poison.
- **Le highlight de prévisualisation de clear ignorait aussi le verrou de
  Locker** : rapport de suivi, après confirmation que le vrai clear était
  bien bloqué ("En fait je ne peux pas line break mais j'ai toujours le
  highlight de line clear avant de deposer une pièce"). `GridManager.
  PreviewClearedLineCells` (le highlight doré au survol) a son propre
  couple `IsRowCompleteWithFootprint`/`IsColumnCompleteWithFootprint`,
  séparé de `IsRowComplete`/`IsColumnComplete`, qui avait le même bug
  "ignore toute cellule verrouillée" — pas couvert par le premier fix. Même
  correctif appliqué : une cellule `IsLineClearObstacle` n'est plus
  ignorée. Nouveau test `Locker_LockedCellAlsoBlocksTheLineClearPreviewHighlight`.
- **Pièce injouable → message + pulse du bouton Shuffle** : sur demande
  explicite ("Can't place piece error message (on empêche le joueur de
  perdre son temps a essayer de trouver un endroit a placer la piece). On
  devrait mettre en valeur le shuffle button en même temps (slow pulse)").
  `GameBootstrap.OnHandSlotSelected` vérifie maintenant immédiatement
  `GridManager.HasAnyValidPlacement` pour la pièce sélectionnée ; si elle
  n'a nulle part où aller, affiche "This piece can't be placed anywhere —
  try shuffling your hand." au lieu du prompt habituel et démarre un pulse
  lent (nouveau `HandView.SetShufflePulsing`, même "breathing" sinusoïdal
  que le pulse du texte de statut idle) sur le bouton Shuffle. Le pulse
  s'arrête dès que la sélection change/se vide, après un shuffle, un
  placement réussi, ou une transition de state (victoire/défaite/shop).
- **Bouton New Run centré en cas de défaite** : sur demande explicite ("Si
  on a perdu la partie, le bouton new run doit être centré
  horizontalement"). `EndScreenView` positionnait "New Run" à +120 en X
  pour s'asseoir à côté du bouton "Continue (Endless)" — correct sur
  Victoire, mais le bouton Continue est caché sur Défaite
  (`_continueButton.gameObject.SetActive(false)`) sans que New Run soit
  repositionné, le laissant décentré vers la droite tout seul.
  `ShowDefeat` le recentre maintenant à 0 ; `ShowVictory` le replace à
  +120 (le même bouton est réutilisé entre les deux écrans).
- **Niveau des pièces manquant à l'écran de choix de tuile upgrade** : sur
  demande explicite ("Golden cell et mirror tile upgrade il manque le lvl
  des pièces"). `TileChoiceView` (l'écran "Select N pieces" où on choisit
  quelles pièces du deck reçoivent une tuile upgrade Grid-pool fraîchement
  achetée — Golden, Tinted, Multiplier, Blast, Beacon, Mirror, Seeder,
  Catalyst, Twin ou Detonator) n'affichait aucun niveau de palier sur ses
  cartes candidates, contrairement à `DraftView`/`DeckView`/
  `PieceChoiceView`/`HandView`, qui montrent toutes un "Lv. X" — rendant
  difficile de savoir quelle copie (parmi plusieurs du même type)
  enchanter en priorité. `TileChoiceView.Show` prend maintenant aussi le
  `RunManager` courant et chaque carte candidate affiche son propre
  "Lv. X" (`GetColorMasteryLevel` + `GetShapeMasteryLevel` - 1), même
  calcul et même layout "espace réservé en bas" que partout ailleurs.
- **Pièce injouable : plus récupérable, vibration courte, message plus
  gros** : sur demande explicite ("Lorsqu'une pièce ne peut pas être
  joué, j'aimerais qu'elle ne puisse pas être récupéré. Qu'on lui fasse
  une animation de vibration courte et que le message qu'on ne peut pas
  la poser soit plus gros"). `HandView.SelectSlot` (point d'entrée commun
  au clic ET au début d'un drag) vérifie maintenant `GridManager.
  HasAnyValidPlacement` AVANT de sélectionner quoi que ce soit — une
  pièce sans emplacement valide ne devient jamais sélectionnée/
  déplaçable : elle joue juste une courte vibration décroissante sur
  place (nouveau `HandView.ShakeSlot`, protégé contre le chevauchement
  si on reclique pendant l'animation) et un nouvel événement
  `SlotUnplayable` prévient `GameBootstrap`, qui affiche le message
  d'avertissement avec une taille de police plus grande (nouveau
  paramètre `emphasize` sur `SetStatusText`, 27 au lieu de 19) et
  déclenche toujours le pulse du bouton Shuffle.
- **5 nouveaux ennemis + boss (suite du vertical slice)** : sur demande
  explicite ("Ajoutons de nouveaux ennemies et boss"), en reprenant le
  GDD fourni par le joueur (section "07 Enemy System & Combat") pour
  construire les 5 ennemis qui restaient en commentaire depuis la
  première passe — réponses explicites du joueur avant le code :
  source des mécaniques = "Je te redonne le GDD" (pas d'invention),
  scope = "Les 5 d'un coup", format boss = "Un seul ennemi costaud".
  `EnemyId`/`EnemyCatalog` : `HeavyLocker` (Creator/Boss, 1200 HP,
  réutilise tel quel le verrou roaming de `Locker` — le GDD dit "locks
  1 grid case", même vocabulaire que `Locker`, donc une case de grille
  et pas un slot de main), `Plague` (Creator/Boss, 1800 HP, réutilise
  le poison roaming de `Poisoner` généralisé à `count` cases — 5 au
  lieu de 1), `Thief` (Creator/Boss, 1000 HP, vole 1 pièce aléatoire de
  la main à chaque Shuffle — nouveau `DeckManager.StealRandomHandTile`,
  la pièce part au FOND de la pioche, le deck ne rétrécit jamais),
  `Reclaimer` (Reactor/Boss, 1100 HP, consomme TOUTES les cases
  empoisonnées de la grille à chaque Shuffle et se soigne de 1 HP par
  case consommée — nouveau `EnemyInstance.Heal`/`RemovePoisonedCell`)
  et `Leech` (Reactor seul, pas Boss, 600 HP, se soigne quand le joueur
  clear une ligne — nouveau `PlacementResult.ClearedLineCount` distinct
  du `LineClearCellCount` existant qui compte les CASES pas les
  lignes, nouveau `ScoringConstants.LeechHealPerLineClear` = 15, hook
  dans `RunManager.PlacePiece`). Nouvelle valeur `EnemyRole.Reactor`
  (le GDD tague certains ennemis "Creator/Boss" ou "Reactor/Boss" —
  choix pris de toujours privilégier le tag Boss quand le GDD en donne
  deux). `RunManager.ResolveEnemyShuffleEffects` reste l'unique point
  de résolution pour les effets basés sur la grille (Locker/
  HeavyLocker/Poisoner/Plague/Reclaimer, dans l'ordre d'encounter —
  c'est ce qui fait marcher naturellement l'interaction "Order-based"
  du GDD entre Poisoner et Reclaimer, sans cas spécial : Poisoner avant
  Reclaimer le nourrit avec du poison frais, Reclaimer avant Poisoner
  n'a rien à manger encore) ; Thief est résolu séparément, APRÈS
  `Deck.DrawNewHand()` plutôt qu'avant comme tous les autres effets,
  puisqu'il doit voler dans la main qui vient d'être distribuée.
  `EncounterCatalog` complète maintenant les rondes 5 à 8 de Classic :
  ronde 5 = Poisoner+Reclaimer, ronde 6 = Reclaimer+Poisoner (ordre
  inversé, pour enseigner l'interaction dans les deux sens), ronde 7 =
  Thief+Leech (l'exemple de progression du GDD cite exactement cette
  paire), ronde 8 (2e ronde boss de Classic) = Heavy Locker seul — le
  candidat Boss le plus autonome des 4 parmi Heavy Locker/Plague/Thief/
  Reclaimer, choix personnel non explicitement confirmé par le joueur
  au-delà de ses 3 réponses ci-dessus. Plague n'est pour l'instant
  planifié dans aucune ronde (testé directement via un nouveau
  `RunManager.DebugSetEncounter`) — reste disponible pour une future
  ronde/Endless. Nouveaux tints `HudView.EnemyIconColor` pour les 5
  (bleu/rouge plus saturés pour les versions Boss de Locker/Poisoner,
  or pour Thief, vert pour Reclaimer, violet pour Leech).
- **Tuile empoisonnée cleared toujours retirée trop tôt visuellement
  (cas résiduel)** : sur rapport explicite ("On a toujours le même
  problème de tuile empoisonné cleared qui se fait retirer visuellement
  trop tôt"), malgré le fix précédent du même nom. La vraie cause
  restante : `GridView.RefreshHoldingClearedCells` vérifiait
  `deferredLockCells` AVANT le "held fill" de ce placement — une
  cellule qui est à la FOIS dans `heldCells` (ce placement vient de la
  clear) ET dans `deferredRevealCells` (son statut poison/lock a AUSSI
  changé ce même tick, via le Shuffle qu'un auto-refill de main
  déclenche en plein milieu de `RunManager.PlacePiece` — très courant,
  puisque ça arrive à chaque 3e pièce jouée, et Poisoner fait toujours
  rouler son poison vers une nouvelle case à CE Shuffle, qu'il ait ou
  non un rapport avec ce placement) se faisait donc entièrement
  `continue`-er — ZÉRO traitement, ni normal ni "tenue remplie" —
  restant figée sur le dessin périmé de `ClearHover` au lieu de jouer
  son burst de clear comme ses voisines. La boucle de
  `RefreshHoldingClearedCells` vérifie maintenant le "held fill"
  EN PREMIER (il a toujours priorité, qu'il y ait aussi un
  `deferredRevealCells` ou pas) — seule une cellule purement différée
  (jamais touchée par CE placement) reste sautée jusqu'au `Refresh()`
  final.
- **Redesign Reclaimer + tuiles empoisonnées** : sur demande explicite.
  Reclaimer ("Chaque points négatifs triggered par une tuile empoisonné,
  l'ennemi reclaimer récupère en point de vie ce montant là") perd
  entièrement son ancien effet On-Shuffle (consommer les tuiles
  empoisonnées de la grille — et sa dépendance à l'ordre d'encounter
  avec Poisoner qui allait avec, désormais sans objet) : `RunManager.
  ApplyPoisonScoreRule` retourne maintenant le montant total retourné
  négatif par le poison sur ce placement, et un nouveau `RunManager.
  HealReclaimer` soigne chaque Reclaimer vivant de ce montant — réactif
  à chaque pose, plus du tout au Shuffle. `ResolveReclaimerShuffleEffect`
  et son helper `RemovePoisonFromOwner` sont supprimés (code mort).
  Tuiles empoisonnées, deux changements : (1) "Toutes les tuiles peuvent
  être empoisonné, pas juste les tuiles rempli" — `ResolvePoisonerShuffleEffect`
  (Poisoner ET Plague) ne filtre plus sur `Cell.IsFilled`, n'importe
  quelle case non-empoisonnée est une cible valide, posée comme un piège
  pour une pièce future. (2) "Si une tuile empoisonnée est triggered,
  une de ses 4 tuile adjacente est contaminée. Toutes les tuiles
  supplémentaires sont aussi effacé on shuffle" — nouveau
  `RunManager.ContaminateAdjacentCell`, appelé depuis
  `ApplyPoisonScoreRule` pour chaque position empoisonnée distincte dont
  un score event vient d'être flippé négatif ce placement : empoisonne
  1 voisin orthogonal au hasard (pas déjà empoisonné), ajouté à la liste
  `PoisonedCells` du MÊME propriétaire (nouveau `RunManager.
  FindPoisonOwner`) — la boucle "libère tout puis repose N cases"
  déjà existante dans `ResolvePoisonerShuffleEffect` efface donc déjà
  gratuitement toute la contamination accumulée au prochain Shuffle,
  sans changement de code supplémentaire là. Corrigé au passage, trouvé
  en implémentant ceci : `GetPoisonedPositionsSnapshot` filtrait sur
  `EnemyId.Poisoner` uniquement — les tuiles empoisonnées par Plague (ou
  par contamination sur une instance Plague) n'étaient donc jamais vues
  par `ApplyPoisonScoreRule` du tout ; lit maintenant `PoisonedCells` de
  CHAQUE ennemi, sans filtre. `EncounterCatalog`'s rondes 5/6 (Poisoner+
  Reclaimer, puis inversé) gardent leur duo thématique mais leurs
  commentaires n'affirment plus une dépendance à l'ordre désormais
  fausse. Tests réécrits dans `EnemyEncounterTests.cs` : les deux
  anciens tests Reclaimer (consommation au Shuffle, dépendance d'ordre)
  remplacés par un test de soin réactif par montant exact et un test
  confirmant l'absence totale d'effet On-Shuffle ; nouveau
  `RunManager.DebugSetEncounter` déjà existant réutilisé. Nouveaux tests
  pour le ciblage de case vide et la contamination (spread + effacement
  au Shuffle suivant) ; les deux tests Poisoner qui dépendaient de
  l'ancien filtre `IsFilled` pour rester déterministes utilisent
  maintenant un nouveau helper `PoisonEveryCellExcept` qui empoisonne
  toutes les autres cases pour isoler une cible unique.
- **Effet visuel manquant pour le vol de Thief + contamination révélée
  trop tôt** : sur demande explicite ("Thief manque un effet visuel
  pour indiquer qu'il vole une pièce et donc il réduit ton deck de 1 a
  chaque shuffle jusqu'à ce qu'il meurt" + "Lorsqu'une tuile empoisonné
  est triggered, on attend la fin du comptage de point avant de la
  faire reproduire a une tuile adjacente"). Pour Thief : contrairement
  aux effets de Locker/Poisoner (basés sur la grille, découverts par
  `GameBootstrap.SnapshotEnemyEffectCells`), le vol de Thief ne touche
  que la main — rien à diff. Nouveau `RunManager.ThiefStoleOnLastShuffle`
  (mis à jour dans `DrawFreshHand`, `ResolveThiefShuffleEffect` retourne
  maintenant un bool), lu par un nouveau `GameBootstrap.
  PlayThiefStealEffect` (popup "Stole a piece!" sur l'icône de Thief via
  un nouveau `HudView.GetEnemyIconTransform`, + le son PickUpPiece) —
  appelé immédiatement après un Shuffle manuel, ou différé jusqu'à la
  toute fin de `PlayPlacementSequence` (après `_handView.Refresh()`)
  quand le vol vient de l'auto-refill déclenché par un placement, pour
  rester synchronisé avec le reste des effets différés. Pour la
  contamination : sa cause réelle n'était PAS le timing de
  `ApplyPoisonScoreRule` lui-même (déjà appelé au bon moment dans
  `RunManager.PlacePiece`, et déjà couvert par le même avant/après diff
  que Locker/Poisoner via `SnapshotEnemyEffectCells`, qui lit
  `enemy.PoisonedCells` sans distinction) mais `GridView.ClearHover` :
  `GameBootstrap.OnCellClicked` appelait `_gridView.SetSelectedShape(null)`
  juste après le placement, dont `ClearHover` redessine directement
  depuis l'état LIVE de la grille chaque cellule de l'empreinte de hover
  — presque toujours les cases que CE placement vient de poser — avant
  même que `RefreshHoldingClearedCells` (qui respecte le différé) ait pu
  s'exécuter. Si la contamination retombait justement sur une de ces
  cases (très probable : la pièce qui triggered le poison est presque
  toujours adjacente à lui), son badge apparaissait donc instantanément.
  Nouveau `GridView.ClearSelectionStateOnly` : même reset d'état que
  `SetSelectedShape(null)`, mais SANS le redessin par cellule de
  `ClearHover` — utilisé à la place dans `OnCellClicked`, puisque
  `RefreshHoldingClearedCells`, juste après, redessine de toute façon
  toute la grille avec le bon traitement différé.
- **Contraste du texte "Level" sur la carte de reveal mastery, montant
  aléatoire pour les upgrades mastery, total par couleur dans l'écran
  de deck** : trois demandes explicites. (1) "Pour les upgrades
  mastery, le text level nb jaune n'est pas lisible" — `ShapeCarouselView.
  UpdateCard`/`ColorCarouselView.UpdateCard` peignaient leur ligne
  "Level N" en `VisualDefaults.GoldenColor` (jaune vif, #ffc53d) sur le
  fond de carte `UITheme.Panel` (crème très clair, #fff7e8) — quasiment
  invisible, les deux étant presque blancs. Changé pour `UITheme.
  TextPrimary`, la même couleur sombre déjà utilisée pour le Name/Desc
  juste en-dessous sur cette même carte ; le cadre doré du reveal porte
  déjà le thème "spécial" sans que le texte ait besoin de le répéter.
  (2) "Pour les upgrades mastery j'aimerais qu'on donne aléatoirement
  1, 2 ou 3 niveau" — `RunManager.GrantShapeMastery`/`GrantColorMastery`
  montaient toujours exactement +1 ; nouveau `EconomyConstants.
  MasteryUpgradeMaxLevelGain = 3`, et chaque achat monte maintenant de
  1 à 3 niveaux au hasard (`1 + _rng.Next(MasteryUpgradeMaxLevelGain)`).
  La carte de reveal affiche déjà le niveau RÉSULTANT (lu après le
  grant), donc rien à changer côté présentation pour que le vrai
  montant s'affiche. Tests réécrits dans `RunManagerTests.cs` : les
  deux tests qui vérifiaient "toujours exactement +1" acceptent
  maintenant une plage [niveau+1, niveau+3] ; les deux tests
  d'invariant de comptage (50 grants) vérifient une plage de total au
  lieu d'une égalité stricte. (3) "Dans l'écran de deck j'aimerais
  savoir combien de pièce il y a de cette couleur" — chaque carte de
  `DeckView` affichait déjà son propre "xN" par (forme, couleur), mais
  rien ne sommait ces comptes par couleur nulle part à l'écran.
  `DeckView.BuildColorSectionHeader` prend maintenant aussi le total de
  cette couleur (sommé dans `RebuildRows` sur tous les types de la
  section) et l'affiche directement dans l'en-tête, ex. "CORAL (14)".
- **Redesign de l'affichage du bonus de mastery pour éviter la
  confusion avec le poison** : sur demande explicite ("Les tuiles
  empoisonnés sont problématique pour la manière qu'on vois les points
  apparaitre, si la tuile empoisonné est la première a être
  comptabilisé, le bonus de level apparait en positif sur cette pièce,
  ce qui est confusing. Je te propose que chaque lvl soit ajouté à la
  base de pointage de la tuile"). La vraie cause : `GameBootstrap.
  PlayPlacementSequence` sortait les events `ShapeMastery`/
  `ColorMastery` de la boucle par-cellule et les affichait comme UN
  SEUL popup agrégé pour tout le placement, épinglé à la position du
  PREMIER event mastery rencontré — si cette cellule-là était
  empoisonnée mais que le total agrégé restait positif grâce aux
  AUTRES cellules du placement, le "+N" atterrissait en plein sur une
  tuile empoisonnée, donnant l'impression qu'elle avait gagné des
  points alors que sa propre contribution était négative. Chaque
  cellule n'a qu'un seul niveau de mastery figé par pièce (`Cell.
  ShapeMasteryBonus`/`ColorMasteryBonus`, estampillé au moment du
  placement), donc un groupe connecté formé de plusieurs pièces posées
  à des moments différents peut avoir des montants de mastery
  différents cellule par cellule — exactement ce que montre l'exemple
  du joueur ("+1, +3 (parce que +2 et +1 de level), +3, +6 (parce que
  +4 et +2 de lvl), +5"). Nouveau dictionnaire `masteryByPosition`
  (sommé une fois au début de la séquence) ; les events `ShapeMastery`/
  `ColorMastery` ne produisent plus leur propre popup du tout — leur
  montant est maintenant ajouté directement au popup `Group` de LEUR
  PROPRE cellule. Comme `RunManager.ApplyPoisonScoreRule` flippe déjà
  chaque event indépendamment (Group ET ShapeMastery ET ColorMastery
  d'une même cellule empoisonnée sont CHACUN déjà négatifs avant que
  Presentation les voie), le montant combiné par cellule a toujours un
  signe cohérent — jamais de +N affiché sur une tuile empoisonnée. Le
  score total du placement (Core, `PlacementResult.TotalScore`) est
  inchangé ; seule la façon de répartir son affichage entre les popups
  change.
- **Locked cell affichée trop tôt sur une ligne en train de clear**
  : sur rapport explicite ("J'ai line break a ma dernière slot de
  disponible et j'ai une locked cell qui est apparu sur cette même
  ligne avant même que la ligne soit disparu visuellement. Aucun
  problème de calcule"). En posant sa dernière pièce de la main ET
  complétant une ligne, l'auto-refill déclenche un Shuffle qui peut
  déplacer le verrou de Locker — or les cases de la ligne qu'on vient
  juste de clear sont redevenues vides EN CORE avant ce Shuffle,
  donc elles sont des cibles valides pour le nouveau verrou. La vraie
  cause : `GridCellView.ApplyState` vérifiait `cell.IsLocked`
  AVANT de vérifier `fillColorOverride` — le "held fill" que
  `GridView.RefreshHoldingClearedCells` utilise pour garder une ligne
  qui vient d'être complétée visuellement intacte pendant la cascade
  de score, en attendant son burst de clear (voir `ClearCellVisual`).
  Résultat : dès que le verrou retombait sur une case de cette ligne,
  son obstacle "X" s'affichait instantanément, par-dessus une tuile
  encore censée paraître remplie — brisant l'illusion avant même que
  la ligne ait fini sa propre animation de clear. `renderAsLockedObstacle`
  exclut maintenant aussi le cas où `fillColorOverride` est fourni —
  l'état réel (verrouillé, vide) ne s'affiche plus que lors du vrai
  reveal (`ClearCellVisual`/`Refresh()` final), jamais pendant la tenue
  "encore remplie".
- **Redesign "Remove a piece" → "Replace a piece"** : sur demande
  explicite ("Les upgrades 'remove' sont vraiment chiante, peux-tu la
  changer pour un replace?"), avec le choix du joueur clarifié par
  question ("Échanger contre une pièce déjà dans le deck" — pas de
  nouvelle pièce introduite, juste rebalancer les proportions du deck
  actuel). Retirer un type rétrécissait le deck en permanence, ce qui
  pouvait backfire — `UpgradeId.RemovePiece` renommé `ReplacePiece`,
  nouveau `DeckManager.ReplaceOneOfType(removeShape, removeColor,
  addShape, addColor)` qui retire 1 copie d'un type ET ajoute 1 copie
  d'un AUTRE type déjà présent dans le deck, dans la même opération —
  le compte net ne change jamais, donc plus aucun souci avec
  `MinDeckSize` (`CanRemove`/`RemoveOneOfType` restent inchangés,
  toujours utilisés comme utilitaires généraux ailleurs). Nouveau
  sous-choix en 2 étapes dans `DraftView` (même pattern que Recolorer,
  qui enchaîne déjà un 2e écran après le premier) : étape 1 choisit le
  type à retirer (`ShowTypeChoice`, candidats sans plus aucun filtre de
  plancher — nouveau), fade-out de sa preview (même effet visuel que
  l'ancien Remove), puis étape 2 (`ShowReplacementTypeChoice`, même
  grille réutilisée avec un titre différent) choisit le type EXISTANT
  à dupliquer à la place — nouveau `UpgradeSystem.
  GetReplacementCandidateTypesFor`, qui exclut le type qu'on vient de
  choisir de retirer (pour ne jamais proposer le no-op "remplacer X par
  X"), avec un fallback qui le réincluent si le deck n'a plus qu'un
  seul type. `UpgradeSubChoice` gagne deux champs `AddShape`/
  `AddColor` pour porter ce second choix jusqu'à `UpgradeSystem.Apply`.
  Tests : `DeckManagerTests`/`UpgradeSystemTests` réécrits pour le
  nouveau comportement (plus de test "exclut si au plancher" — devenu
  "n'exclut JAMAIS, même au plancher" — et nouveaux tests pour
  `ReplaceOneOfType`/`GetReplacementCandidateTypesFor`, incluant le cas
  dégénéré à un seul type).
- **Basics ajoutés aux rounds, ordre Reclaimer corrigé, et Reclaimer qui
  grossit** : sur demande explicite ("Le jeu est beaucoup trop facile, je
  ne perd jamais, peux-tu ajouter des basics enemies dans les niveaux. Ça
  va aider le joueur a se sentir plus puissant au lieu. Aussi, la round
  avec le reclaimer, il doit se trouver après l'empoisonneur. Aussi
  j'aimerais ajouter pour le reclaimer que s'il est heal ET qu'il est
  full health, il augmente son max health et son health pour devenir
  plus fort. Il faudra donc tuer l'empoisoneur sans trop heal le
  reclaimer"). Trois changements : (1) `EncounterCatalog` ajoute
  `EnemyId.Basic` à la fin des rounds 2, 3, 4, 6 et 7 (jamais en
  premier — plus de HP total à vider sans déranger le ciblage du front
  (`RunManager.ApplyDamageToEncounter`) ni les index déjà utilisés par
  les tests existants ; Round1 et Round8 ("un seul ennemi costaud")
  restent intacts) ; (2) Round6 réordonné pour mettre `Poisoner` avant
  `Reclaimer` (bug : c'était inversé) ; (3) nouveau
  `EnemyInstance.CurrentMaxHp`, un plafond de HP par instance (jamais la
  `EnemyDefinition` statique et partagée — la muter affecterait toutes
  les copies de cet ennemi, dans toutes les rounds, dans tous les runs)
  et nouvelle méthode `EnemyInstance.HealOrGrow`, volontairement séparée
  du `Heal` générique (Leech et le soin-via-dégâts-négatifs restent sur
  l'ancien comportement) : si l'ennemi est déjà à son plafond quand ce
  soin arrive, le plafond ET le HP actuel augmentent tous les deux du
  montant du soin, au lieu d'être gaspillé. `RunManager.HealReclaimer`
  appelle maintenant `HealOrGrow` au lieu de `Heal` — combiné au
  réordonnancement du Round6, tuer le Poisoner avant qu'il ne fasse
  trop grossir le Reclaimer devient une vraie tension stratégique.
  Affichages HP (`GameBootstrap`/`HudView`) et `DebugDefeatAllEnemies`
  mis à jour pour lire `CurrentMaxHp` au lieu de `Definition.MaxHp`.
  Tests : `EncounterCatalog_AllEightClassicRounds_HaveAnEncounter` et le
  test du Round4 boss réécrits pour les nouveaux comptes/Basic, et
  nouveaux tests dédiés pour `HealOrGrow` (grossit si déjà plein, sinon
  se comporte comme l'ancien `Heal`).
- **Sell value dans le tooltip des modifiers** : sur demande explicite
  ("J'aimerais qu'on ajoute la sell value d'un modifier en haut a
  droite de son tooltip"). Nouveau label dans `TooltipView` (coin
  haut-droit, même ligne que le nom, en doré comme partout ailleurs où
  la Lueur s'affiche), affiché seulement quand `Show()` reçoit une
  valeur (`sellValue`, optionnelle) — le nom du modifier réduit sa
  largeur pour lui laisser la place, sans toucher aux autres appelants
  (enemy/trait/poison tooltips) qui n'en passent jamais. `ModifierBadgeView`
  calcule cette valeur avec exactement la même formule que
  `RunManager.SellModifier` (`ModifierPricing.GetPrice(id) - 1`), mais
  seulement quand son nouveau flag `showSellValue` est vrai — threadé
  depuis `ModifierBadgeFactory.Create` jusqu'à `ModifierPanelView`
  (le panneau des modifiers possédés, les seuls réellement vendables) ;
  les badges du draft/upgrade choice et des cartes du shop n'activent
  jamais ce flag, puisque ces modifiers-là ne sont pas encore possédés.
- **Ordre d'évènements animé pour le Shuffle (manuel et automatique)** :
  sur demande explicite ("Lors d'un shuffle manuel ou automatique,
  voici l'ordre des évènements que je veux: Animation de fade out des
  pièces dans les slots si shuffle manuel / Animation de fade out de
  tous les malus sur l'écran / Animation de fade in des pièces dans
  les slots / Animation de fade in des malus des ennemies"). Les deux
  chemins (bouton Shuffle manuel dans `GameBootstrap.
  PlayManualShuffleSequence`, et le refill automatique d'une
  placement qui vide la main, dans `PlayPlacementSequence`'s
  `handWasAboutToAutoRefill` branch) suivent maintenant le même ordre
  animé au lieu d'un `Refresh()` instantané — le chemin automatique
  saute seulement la toute première étape (la main est déjà montrée
  vide depuis `HandView.RefreshHoldingEmpty`, bien avant ce point).
  "Malus" = tout debuff placé par un ennemi actuellement affiché sur
  la grille (l'obstacle verrouillé de Locker, le badge de poison de
  Poisoner) — fade en un seul coup grille-entière (nouveau
  `GridView.FadeMalus`/`GridCellView.SetMalusAlpha`, qui ne touchent
  QUE ces visuels-là sur chaque tuile, jamais son fill/background
  normal), pas une diff cellule par cellule, puisque la demande vise
  TOUS les malus, pas seulement ceux qu'un effet On-Shuffle de
  Locker/Poisoner a réellement déplacés. Les pièces des slots de main
  (nouveau `HandView.FadeSlotPieces`/`SetSlotPiecesAlpha`, sur un
  `CanvasGroup` par slot qui n'enveloppe QUE l'aperçu de la pièce, pas
  le fond/niveau/lock de la slot) fade de la même façon. Chaque
  `Refresh()` entre les deux fades force l'alpha à 0 dans la MÊME
  frame (avant tout `yield`) pour éviter un flash à pleine opacité le
  temps qu'un fade-in démarre.
- **Fade un élément à la fois (pas les 3 en même temps)** : sur
  demande explicite ("Les fade in et fade out doivent se faire un
  élément a la fois, exemple un slot a la fois et non les 3 a la
  fois"), suivi direct du point précédent. `HandView.FadeSlotPieces`
  et `GridView.FadeMalus` fadaient jusqu'ici les 3 slots/toutes les
  cases malus ensemble, via un seul Lerp partagé — réécrits pour
  fader chaque slot/case l'un après l'autre (`yield return` en
  boucle sur une nouvelle coroutine par élément,
  `FadeOneSlot`/`FadeOneCellMalus`), chacun sa propre durée complète
  plutôt qu'une seule durée partagée par le groupe entier. `GridView.
  FadeMalus` capture d'abord la liste des cases actuellement malus
  (nouveau `GridCellView.IsShowingMalus`) avant de les fader une à
  une, pour ne jamais boucler sur des cases qui n'ont rien à montrer.
  `ShuffleFadeDuration` (dans `GameBootstrap`) réduit de 0.2s à 0.12s
  puisqu'il s'applique maintenant PAR élément et non plus pour tout
  le groupe à la fois — sinon 3 slots en séquence auraient pris 3x
  plus de temps qu'avant.
- **Fix : le popup du vol du Thief sortait de l'écran par le haut** :
  bug report explicite ("L'animation du thief doit aller vers le bas
  de l'ennemi, pas le haut sinon la pièce montré sort de l'écran par
  le haut"). `FeedbackLayer.SpawnPopup`/`AnimatePopup` ne flottaient
  que vers le HAUT (+60 unités) — correct pour tous les autres
  appelants (cases de la grille, centre d'un combo/multiplicateur),
  mais l'ancre du popup de vol du Thief (`GameBootstrap.
  PlayThiefStealEffect`, sur l'icône de Thief dans la bande d'ennemis
  du HUD, déjà tout en haut de l'écran) poussait le texte hors-écran.
  Nouveau paramètre optionnel `floatDown` sur `SpawnPopup` (faux par
  défaut, donc chaque autre appelant garde son comportement exact) —
  le popup du Thief seul passe `floatDown: true` pour flotter vers le
  bas de son icône à la place.
- **Fix : la tuile qui va être empoisonnée devenait grisâtre avant le
  décompte des points** : bug report explicite ("Lorsque je dépose
  une pièce avant un shuffle ou qu'une tuile empoisonné se décuple la
  tuile qui va être empoisonné devient grisâtre avant même que les
  points commencent a etre compté"). `GridView.
  RefreshHoldingClearedCells` tenait une cellule "deferred" (dont le
  lock/poison vient tout juste d'être appliqué en Core par l'auto-
  refill de cette même pose, mais qui ne doit pas encore se révéler à
  l'écran) complètement intouchée — en pariant que ce genre de
  cellule était toujours vide avant ET après (vrai pour un lock
  périodique de boss, mais PAS pour la contamination du poison, qui
  peut justement tomber sur une des cases que CETTE pose vient tout
  juste de remplir). Une case ainsi "deferred" restait donc figée sur
  son dernier rendu — le survol vert/rouge de prévisualisation d'avant
  le clic (`GridCellView.SetHoverTint`, jamais réinitialisé par
  `ClearSelectionStateOnly`, volontairement, pour ne pas révéler le
  poison trop tôt) — jusqu'à la révélation finale en fin de séquence,
  d'où le "grisâtre" prématuré. Fix : nouveau paramètre
  `suppressMalus` sur `GridCellView.ApplyState` qui dessine l'état de
  remplissage RÉEL et actuel de la cellule (donc la pièce qu'on vient
  de poser s'affiche tout de suite, écrasant le survol figé) tout en
  cachant seulement son obstacle verrouillé/badge de poison —
  `RefreshHoldingClearedCells` l'utilise maintenant au lieu de ne rien
  dessiner du tout pour chaque cellule deferred.
- **Fix : les locked/poisoned cells relâchées disparaissaient trop
  tôt, sans fade** : bug report explicite ("Les locked cells sont
  enlevé visuellement trop tôt. Ça doit se faire après le décompte
  des points, après l'animation de fade out des pièces dans les
  slots si shuffle manuel. N'oublie pas de les fade out aussi" + "Idem
  pour les cell empoisonné"). Quand un lock/poison est RELÂCHÉ (le
  Shuffle de Locker/Poisoner le déplace ailleurs, OU l'ennemi qui le
  possédait meurt des dégâts de CETTE même pose — voir
  `RunManager.CleanUpDefeatedEnemy`, qui ne passe par AUCUN Shuffle),
  la cellule montrait instantanément son vrai état déverrouillé/
  dépoisonné dès le retour de `PlacePiece`, bien avant le décompte des
  points — et sans jamais fader, puisque `PlayPlacementSequence` ne
  revisitait la grille avec fade que si la main s'était auto-rechargée
  (`handWasAboutToAutoRefill`), jamais pour une relâche causée par la
  mort d'un ennemi seule. `GameBootstrap.SnapshotEnemyEffectCells`
  retourne maintenant deux listes séparées (locked/poisoned) au lieu
  d'une seule combinée, pour distinguer un lock/poison GAGNÉ (reste
  cachée, `suppressMalus`, comportement inchangé) d'un lock/poison
  RELÂCHÉ (nouveaux `forceShowLocked`/`forceShowPoisoned` sur
  `GridCellView.ApplyState` — continue de s'afficher COMME SI encore
  verrouillée/empoisonnée, et reste donc correctement signalée à
  `GridView.FadeMalus` pour fader avec le reste). `PlayPlacementSequence`
  applique maintenant la séquence fade-out-malus/refresh/fade-in-malus
  dès qu'il y a un changement deferred (`hasDeferredGridChange`), pas
  seulement quand la main se recharge — le fade des pièces de main ne
  joue que si la main s'est vraiment rechargée.
- **Popup de heal pour Leech** : sur demande explicite ("Pour
  l'ennemi Leech, peux-tu faire une animation de heal +15 lorsqu'il
  se fait heal?"). `OnCellClicked` capture le HP de Leech avant la
  pose et calcule le gain RÉEL après (`EnemyInstance.Heal` plafonne à
  `CurrentMaxHp`, donc le gain peut être inférieur aux +15 habituels
  si Leech était déjà presque plein) ; nouveau `PlayLeechHealEffect`
  affiche un popup "+N" (vert, `UITheme.Success`) sur l'icône de
  Leech — `floatDown: true` pour la même raison que le popup de vol du
  Thief (l'icône est tout en haut du HUD). Déclenché depuis
  `PlayTileClearBursts` (appelée une seule fois par pose, peu importe
  le chemin `deferTileClear`), juste au moment où la ligne qui cause
  le heal se vide visuellement — le même lien causal que chaque autre
  popup par cellule de cette méthode. Nouveau `FindAliveEnemyIndex`,
  un helper générique réutilisable pour retrouver l'index d'un ennemi
  vivant par `EnemyId` dans l'encounter courant.
- **Redesign des 8 rounds Classic : escalade d'ennemis, Basic en tête,
  fin du boss solo HeavyLocker** : sur demande explicite ("Le boss
  heavy locker je le trouve pas extraordinaire, on devrait juste
  faire des niveaux avec de plus en plus d'ennemis avec des
  combinaisons différentes. Peut-être mettre des basic enemi en début
  de file pour laisser le temps aux autre d'instaurer des malus").
  `EncounterCatalog` réécrit en entier : Basic passe maintenant en
  PREMIÈRE position de chaque round à partir du round 2 (au lieu
  d'être ajouté en dernier) — `RunManager.ApplyDamageToEncounter`
  cible toujours le premier ennemi VIVANT, donc Basic absorbe les
  premiers dégâts, laissant aux ennemis derrière lui (Locker/Poisoner/
  etc.) quelques Shuffles pour installer leurs effets avant que le
  joueur puisse les toucher. Le nombre d'ennemis augmente round après
  round (1→2→2→3→3→4→4→5) plutôt que d'avoir un seul boss à grosse vie
  qui porte un round seul — le round 8 (la finale) remplace le
  HeavyLocker solo par un vrai gauntlet à 5 ennemis (Basic, Heavy
  Locker, Poisoner, Thief, Leech), qui réutilise HeavyLocker sans le
  faire porter le round seul. L'ordre Poisoner-avant-Reclaimer est
  préservé aux rounds 5/6 (toujours nécessaire pour la tension du
  grow — voir `EnemyInstance.HealOrGrow`). Fix nécessaire découvert en
  implémentant : `HudView.MaxEnemyIcons` était à 3 (jamais dépassé par
  l'ancienne table) — monté à 5, puisque les rounds 6/7/8 en ont
  maintenant besoin de 4-5 ; la rangée d'icônes (HorizontalLayoutGroup
  + ContentSizeFitter) s'adapte déjà automatiquement au nombre de
  slots, donc seul le plafond avait besoin de changer. Tous les tests
  de `EnemyEncounterTests.cs` qui indexaient `CurrentEncounter[0]`
  pour "l'ennemi principal" d'un round via `AdvanceToRound` ont été
  corrigés pour les nouveaux index (Basic est maintenant systématiquement
  l'index 0 dans ces rounds) ; les tests qui construisent leur
  encounter directement via `DebugSetEncounter` (Reclaimer, Plague)
  restent inchangés, puisqu'ils ne passent jamais par `EncounterCatalog`.
- **Cap de modifiers actifs réduit à 4** : sur demande explicite
  ("Change le nombre maximum de modifiers a 4"). `EconomyConstants.
  MaxActiveModifiers` passe de 8 à 4 — tout le reste (RunManager, le
  shop, `ModifierUpgradeChoiceView`, les tests) lit déjà cette
  constante symboliquement, donc rien d'autre n'avait besoin de
  changer côté logique. `ModifierPanelView`'s panneau à hauteur
  STATIQUE (choisie ainsi après plusieurs essais de resize dynamique
  qui avaient chacun leur propre glitch de rendu 9-slice) était
  explicitement dimensionné pour "exactement MaxActiveModifiers"
  (2 colonnes × 4 lignes) — `DisplayRows` réduit à 2 (2×2 = 4) pour
  garder cet invariant exact plutôt que de laisser 2 lignes vides en
  permanence.
- **Retrait du starting modifier** : sur demande explicite ("Retire
  le starting modifier"). Supprimé `RunManager.GrantStartingModifier`/
  `StartingModifier` en entier — ce freebie donnait un modifier
  aléatoire gratuit au tout début de chaque run, révélé via le
  caroussel (`GameBootstrap.StartNewRun`). Le caroussel
  (`ModifierCarouselView`) reste en place puisqu'il est aussi réutilisé
  par l'upgrade shop "Random Modifier" — seul l'appel de début de run
  disparaît, `Show`'s paramètre `title` (son défaut "Starting modifier"
  n'avait plus de sens) devient maintenant obligatoire. Le tutoriel,
  auparavant différé jusqu'à la fermeture du caroussel de départ pour
  éviter d'empiler deux overlays bloquants, s'affiche maintenant
  directement dans `OnChallengeChosen` — `_showTutorialAfterCarousel`
  et sa logique dans `OnModifierCarouselDismissed` supprimés, devenus
  inutiles. Les 3 tests `GrantStartingModifier_*` dans
  `RunManagerTests.cs` retirés.
- **Ajustements des rounds 6 et 7** : sur demande explicite ("round
  6, remplace le locker par un autre poisoner et met le avant le
  reclaimer" / "round 7, met le locket devant le thief"). Round6
  devient `{ Basic, Poisoner, Poisoner, Reclaimer }` — le Locker est
  retiré et remplacé par un second Poisoner, placé avant Reclaimer
  (comme le premier), doublant la pression de poison avant lui au
  lieu d'ajouter un mécanisme de lock sans lien. Round7 devient
  `{ Basic, Locker, Thief, Leech }` — le Locker passe devant Thief/
  Leech au lieu d'être en dernier. Le Core gère déjà nativement deux
  instances du même `EnemyId` dans un encounter (chaque `EnemyInstance`
  garde son propre `PoisonedCells`/`LockedCell`, et
  `ResolveEnemyShuffleEffects`/`FindPoisonOwner` itèrent par instance,
  pas par EnemyId), donc aucun changement de Core n'était nécessaire
  au-delà du tableau lui-même. Tests mis à jour pour les nouveaux
  index dans `EnemyEncounterTests.cs`.
- **+50% de HP sur tous les ennemis** : sur demande explicite
  ("Augmente de 50% les HP des ennemis (tous)"). Chaque `MaxHp` dans
  `EnemyCatalog` augmenté de 50% : Basic 150→225, Locker 400→600,
  Poisoner 700→1050, Heavy Locker 1200→1800, Plague 1800→2700, Thief
  1000→1500, Reclaimer 1100→1650, Leech 600→900. Tous les tests lisent
  déjà ces valeurs symboliquement (`Definition.MaxHp`/`EnemyCatalog.X.
  MaxHp`), donc seul le catalogue avait besoin de changer ; un
  commentaire obsolète dans `EnemyEncounterTests.cs` ("Basic (150 HP)")
  mis à jour.
- **Nouveaux boss Color Hater / Shape Hater** : sur demande explicite
  ("J'aimerais rajouter un boss: Color hater. Tous les points
  effectué par une certaine couleur sont annulé. Idem pour les
  shapes, il faut un Shape hater. Il ne peut pas y avoir plus d'un de
  chaque par round"). `Color Hater` réutilise directement le mécanisme
  existant de l'ancien système de boss à quota ("Cursed Color",
  `RunManager.ApplyCursedColorScoreRule`) : à son apparition
  (`BuildEncounter`), il tire une couleur de base au hasard
  (`EnemyInstance.HatedColor`), et chaque placement annule tout
  événement de score touchant une case de cette couleur. `Shape Hater`
  est son miroir exact, mais aucune mémoire par-case de la FORME
  d'origine n'existait dans le Core (seule `Cell.FilledColor` existait,
  pas d'équivalent pour la shape) — ajout de `Cell.FilledShapeId`,
  propagé partout où `FilledColor` l'était déjà (`GridManager.PlacePiece`/
  `ClearInfo`/`CheckAndClearLines`/`ClearRandomFilledCell`,
  `PlacementResult.ClearedCellShapes`/`DestroyedCellShapes`,
  `RunManager.AddDestroyedCell`/`ApplyKamikazeEffect`/`ApplyVoidEffect`),
  pour que `RunManager.ApplyShapeHaterScoreRule`/`IsPositionShape`
  (nouveaux, miroirs exacts de `ApplyCursedColorScoreRule`/
  `IsPositionColor`) puissent annuler les points d'une case même
  rescorée par un placement ultérieur sans lien, exactement comme
  Color Hater le fait déjà pour la couleur. Les deux effets sont
  appliqués ensemble par `RunManager.ApplyHaterScoreRules`, câblé dans
  `PlacePiece` avant le calcul de `RoundScore`/`TotalScore` (même point
  que `BossCursedColor`, puisque les deux systèmes de boss ne tournent
  jamais en même temps). `EnemyCatalog` leur donne 1500 HP chacun
  (même palier que Thief) et le tooltip du HUD
  (`HudView.SetEncounter`/`HaterDescription`) affiche la couleur/forme
  précise tirée au sort via `VisualDefaults.GetColorName`/
  `GetShapeName`, plutôt qu'un texte générique "au hasard". La
  contrainte "jamais plus d'un de chaque par round" est une règle
  d'auteur pour `EncounterCatalog` à respecter plus tard — ces deux
  ennemis ne sont pas encore assignés à un round précis. Tests ajoutés
  dans `EnemyEncounterTests.cs` (`ColorHater_CancelsAllPointsForItsHatedColor...`/
  `ShapeHater_CancelsAllPointsForItsHatedShape...`) via le nouvel
  helper de debug `DebugSetEncounter` déjà existant.
- **15 rounds, retrait du endless mode** : sur demande explicite ("Est-ce
  que tu peux faire 15 rounds une fois que les CI sont verte? On enleve
  le endless mode aussi. Je te fais confiance sur l'enchainement des
  enemy encounters" / "Fait un cleanup du code pour retirer ce qui n'est
  plus nécessaire"). `RunConfig.RoundCount` passe de 8 à 15, `Quotas`/
  `PieceBudgets` étendus (Classic/Chaos directement, Marathon avec ses
  propres valeurs réduites ~15-20%, même convention que les 8 premiers
  rounds). `EncounterCatalog` gagne un "Act 2" (Round9-15) entièrement
  nouveau — enchaînement laissé à ma discrétion : Round9 débute Plague
  (jamais utilisé avant), Round10/11 débutent Color Hater/Shape Hater
  (chacun seul dans son round, jamais les deux même type ensemble),
  Round12 double la pression de poison (Poisoner+Plague devant
  Reclaimer, même convention que Round5/6), Round13 combine les deux
  Haters (toujours un seul de chaque, respecte la contrainte), Round14
  ramène HeavyLocker, et Round15 est la vraie finale (6 ennemis : Basic,
  HeavyLocker, ColorHater, ShapeHater, Thief, Leech — tout ce qui a été
  introduit depuis Round8). `HudView.MaxEnemyIcons` monté de 5 à 6 pour
  ce roster. Le endless mode est retiré en entier : `RunManager.
  IsEndless`/`ContinueEndless`/`ComputeEndlessQuota`/
  `ComputeEndlessBudget` supprimés (`CurrentQuota`/`CurrentBudget`
  redeviennent une simple lecture d'array), `EndScreenView` perd son
  bouton "Continue (Endless)" (Victory a maintenant le même bouton
  "New Run" centré que Defeat), `GameBootstrap` perd
  `OnContinueEndlessRequested`/`RecordEndlessDefeat`/
  `_metaStatsRoundsCreditedThisRun`, `MetaStatsRecorder.
  RecordEndlessExtension` supprimé. Tests Endless retirés dans
  `RunManagerTests.cs`/`MetaStatsRecorderTests.cs`; `EnemyEncounterTests.cs`
  étendu pour couvrir les 7 nouveaux rounds.
- **Pièces Joker spéciales : 5 upgrades de combat** : sur demande
  explicite ("J'aimerais rajouter quelque chose de complexe au jeu.
  J'aimerais que toutes les pièces jokers soient particulières avec
  tuiles upgradé, mais des upgrades qui affectent directement la
  manière de se battre : bombe : divize équitablement les dégâts sur
  tous les ennemies présent ; Range : attaque le dernier ennemi en
  liste ; Trouve moi au moins 3 autres type d'upgrade réservé aux
  jokers. Sachant que pour représenter visuellement, chaque tuile
  aura l'upgrade mais l'upgrade sera trigger une seule fois"). En
  plus de Bombe/Range, j'ai proposé et implémenté 3 upgrades
  supplémentaires : **Éclat** (dégâts au premier ennemi, le surplus
  "overkill" cascade sur le suivant), **Précision** (cible toujours
  l'ennemi vivant avec le moins de PV, peu importe l'ordre) et
  **Sangsue** (dégâts normaux au premier ennemi + convertit 25% des
  dégâts en Lueur bonus). 5 nouveaux `PieceTraitKind` (Bombe/Range/
  Eclat/Precision/Sangsue) réservés aux Jokers — jamais offerts par
  la boutique de tuiles (`UpgradeSystem.TraitKindFor` ne les mappe à
  aucun `UpgradeId`). `DeckManager.AddJoker` tire désormais aussi un
  de ces 5 types au hasard (en plus de la forme), toujours exactement
  un par Joker, jamais aucun — `RunManager.LastJokerCombatKindAdded`
  le surface au même titre que `LastJokerShapeAdded` pour la reprise
  (`UpgradeRevealView`). Le comportement wildcard existant des Jokers
  (couleur joker pour le scoring) reste intact — l'upgrade de combat
  s'ajoute, ne remplace rien. Dans `RunManager.PlacePiece`, le bloc
  `HasActiveEncounter` route maintenant vers
  `ApplyJokerCombatDamage` (nouveau) quand la pièce jouée est un
  Joker, au lieu du `ApplyDamageToEncounter` par défaut (premier
  ennemi vivant) — chaque type a sa propre méthode
  (`ApplyBombeDamage`/`ApplyRangeDamage`/`ApplyEclatDamage`/
  `ApplyPrecisionDamage`/`ApplySangsueDamage`). Représentation
  visuelle : "chaque tuile aura l'upgrade mais l'upgrade sera trigger
  une seule fois" — `RunManager.ApplyTokenTrait` stamp maintenant
  `Cell.OriginTrait` sur TOUTES les cases de la pièce (pas seulement
  la case enchantée) quand le trait est un type de combat Joker, et
  `ShapePreviewFactory.Build` badge chaque case de l'aperçu (main,
  deck, boutique de reprise) de la même façon — mais l'effet de
  combat lui-même ne se déclenche qu'une seule fois par placement,
  peu importe le nombre de cases de la pièce, puisqu'il est résolu
  une seule fois dans `PlacePiece` à partir du score final de tout le
  placement. Tooltip du badge adapté (`TraitBadgeView`) pour afficher
  "Joker-exclusive" plutôt qu'une rareté/pool de boutique qui
  n'existe pas pour ces types. Côté présentation, l'animation de
  "drain" du combo vers les PV de l'ennemi (`GameBootstrap.
  DrainComboIntoDamage`) ne supposait qu'une seule cible (le premier
  ennemi vivant) — généralisée via `FindDamagedEnemyIndices`/
  `DrainSecondaryEnemyHits` pour cibler correctement Range (dernier),
  Précision (le plus faible), et animer Bombe/Éclat sur plusieurs
  ennemis à la fois sans jamais montrer un ennemi "mort" avant que
  son animation de PV n'ait vraiment atteint 0. Tests ajoutés dans
  `EnemyEncounterTests.cs` (un par type de combat) et
  `DeckManagerTests.cs`/`UpgradeSystemTests.cs`/`RunManagerTests.cs`
  (le tirage aléatoire du type de combat).
- **Fix : tooltip d'un ennemi mort + re-centrage de la bande** : sur
  rapport de bug explicite ("Il y a une feature qui me semble être
  un bug, lorsqu'un ennemi meurt, on peut toujours hover par dessus
  pour afficher son tooltip, j'aimerais qu'il soit détruit et que
  les ennemis se recentre dans l'ecran"). `HudView.FadeOutEnemySlot`
  désactive maintenant réellement le slot (`SetActive(false)`) une
  fois son fade-out terminé, au lieu de le laisser actif à alpha 0
  comme avant — un `GameObject` inactif ne peut plus déclencher les
  événements de pointeur dont `EnemyIconView` a besoin pour son
  tooltip, et `HorizontalLayoutGroup` exclut automatiquement un
  enfant inactif de son calcul de mise en page, donc les ennemis
  encore vivants se recentrent tout seuls dans la bande. Nouveau
  champ `HudView._enemySlotRevealedDead` (par slot) pour empêcher
  `SetEncounter` (appelé après CHAQUE placement) de réactiver un
  slot dont la mort vient d'être révélée visuellement — sans ça, le
  prochain `Refresh()` aurait immédiatement annulé la désactivation,
  puisque `EnemyInstance.IsDead` est déjà vrai côté Core bien avant
  que l'animation de dégâts n'ait fini de descendre à 0. Ce drapeau
  se remet à zéro dès qu'un nouveau round démarre (détecté par
  comparaison de référence sur la liste d'encounter, puisque
  `BuildEncounter` construit une toute nouvelle liste à chaque
  round).
- **Nettoyage de dette technique** : sur demande explicite ("Enlève
  le code mort"), suite à un audit complet du projet. Supprimé
  `RunManager.IsColorCursed` (méthode publique sans aucun appelant —
  `GameBootstrap` et les tests lisent directement
  `BossCursedColor.HasValue`/`.Value`). Supprimé les 4 fichiers
  ScriptableObject jamais branchés `PieceColorSO.cs`,
  `PieceShapeSO.cs`, `PieceColorDatabase.cs`, `PieceShapeDatabase.cs`
  (aucun asset `.asset` de ce type n'existe dans le projet, et rien
  ne permet de les assigner sur `GameBootstrap`) et corrigé le
  commentaire de doc obsolète de `VisualDefaults.cs` qui prétendait
  encore qu'une telle database pouvait overrider ces valeurs.
- **2 nouveaux modifiers de parité de groupe** : sur demande
  explicite ("On pourrait rajouter des modifiers par rapport a la
  grosseur des group cell (pair vs impair)"). `Pair`/`Impair`
  ajoutés à `ModifierId`/`ModifierCatalog` — même forme qu'
  Architecte/Îlot (xN Mult, condition booléenne à usage unique, pas
  un bonus par case) : x2 Mult quand le groupe scoré par ce placement
  a un nombre de cases pair (`Pair`) ou impair (`Impair`). Implémenté
  dans `GridManager.ApplyParitePaire`/`ApplyPariteImpaire`, branché
  dans `BuildPreClearEffects` comme tout autre modifier. Prix de
  boutique 5 chacun (`ModifierPricing`, x2 fiable ~1 fois sur 2).
  Tests ajoutés dans `GridManagerModifierTests.cs`.
- **Buff des modifiers "+pts" (hors Mult)** : sur demande explicite
  ("Les modifiers qui ajoute des pts combo (pas les mult) sont pas
  très bon comparé aux mult, on pourrait les upgrade un peu"). Toute
  constante `ScoringConstants` derrière un modifier à bonus de points
  plat/par-case (Chaîne, Méga-chaîne, Forteresse, Prisonnier,
  Collectionneur, Couronne, Carrefour, Cercle Chromatique,
  Monochrome, Contraste, Emmitouflée, Jardinier, Grand Format, Hors
  Norme, Éclat x4, Diagonale, Nid, Petit Format, Encerclement,
  Boucher, Precision, Surpopulation, Format*Glow x3, Épuisement,
  Multitude) relevée d'environ 50 % — les modifiers purement +Mult
  (Devotion, MultUn/Deux/Quatre, Solidarité, etc.) et les modifiers
  de Lueur ne sont pas concernés, puisque la demande ciblait
  spécifiquement les points "combo" face aux multiplicateurs. Les
  descriptions de `ModifierCatalog` mises à jour avec les nouvelles
  valeurs ; les tests référencent déjà les constantes symboliquement
  donc n'ont pas eu besoin d'être changés.
- **Ennemis +100 % de PV** : sur demande explicite ("Augmente de
  100% les pH des ennemis"). Tous les `MaxHp` d'`EnemyCatalog`
  doublés (ex. Basic 225->450, Plague 2700->5400), par-dessus le
  +50 % déjà appliqué une fois précédemment — aucun changement de
  mécanique, uniquement la valeur brute de PV de chaque ennemi.
- **Retrigger des upgrades de combat Joker** : sur demande explicite
  ("Pour les jokers, s'ils sont retrigger plus tard dans une pièce
  jouée, son effet aussi est retrigger"). Jusqu'ici, l'effet de
  combat (Bombe/Range/Éclat/Précision/Sangsue) d'une pièce Joker ne
  se déclenchait qu'une seule fois, au moment même de son placement
  — si son groupe était agrandi plus tard par une pièce différente
  (rescoring complet du groupe, même logique que les cases dorées),
  l'effet ne se redéclenchait pas. Nouveau champ
  `PlacementResult.GroupCells` (toutes les cases du groupe scoré,
  pas juste celles posées ce tour-ci, exposé par
  `GridManager.PlacePiece`) scanné par la nouvelle
  `RunManager.ApplyJokerCombatOrDefaultDamage` : chaque type de
  combat trouvé sur n'importe quelle case du groupe (même une case
  posée lors d'un tour précédent) redéclenche son effet avec le
  score de CE placement — dédupliqué par type (une pièce Joker
  badge déjà toutes ses propres cases du même type, donc un seul
  déclenchement par type même si plusieurs de ses cases sont dans le
  groupe). `GameBootstrap.FindDamagedEnemyIndices` mis à jour en
  parallèle (nouvelle `FindPriorityCombatKind`, via
  `GridManager.PreviewGroup`) pour que l'animation de dégâts cible
  les bons ennemis même quand le retrigger vient d'une pièce plus
  ancienne. Nouveau test
  `JokerCombatTrait_RetriggersWhenALaterPlacementMergesIntoItsStampedGroup`
  dans `EnemyEncounterTests.cs`.
- **Boss Leech : heal 250/ligne + grandit déjà plein** : sur demande
  explicite ("Pour le boss leech, il doit se heal de 250 a chaque
  line break + il devient de plus en plus fort s'il est déjà full,
  son max HP augmente aussi"). `ScoringConstants.LeechHealPerLineClear`
  relevé de 15 à 250. `RunManager.HealLeech` utilise maintenant
  `EnemyInstance.HealOrGrow` (déjà utilisé par Reclaimer) au lieu du
  simple `Heal` — un heal qui arrive alors que Leech est déjà à PV
  max augmente son plafond (`CurrentMaxHp`) au lieu d'être gâché.
  Nouveau test `Leech_HealingWhileAlreadyFull_GrowsItsMaxHp`.
- **3 modifiers de synergie** : suite à une discussion sur le fait
  que la boutique "paraît peu professionnelle et peu variée d'une
  partie à l'autre" et que les Jokers "amènent de la nouveauté" —
  3 pistes proposées (synergies entre modifiers, synergies
  combat Joker ↔ deck, thèmes de run) ont mené à la demande
  explicite "Je veux juste le 1 et le 2 finalement, pour le 4 on
  peut le garder pour des challenges différents" (les thèmes de run
  restent une idée pour plus tard, pour un mode Marathon/Chaos dédié
  par exemple).
  - **Paire Devotion/Éclat** (axe 1) : tenir le Devotion ET l'Éclat
    d'une même couleur ajoute un petit bonus +Mult supplémentaire
    (`ScoringConstants.DevotionEclatPairBonus`) en plus du bonus de
    Devotion, vérifié uniquement côté Devotion
    (`GridManager.ApplyDevotionEclatPairBonus`) pour ne jamais être
    compté deux fois — Éclat continue de scorer ses propres points
    indépendamment. Aucun nouveau modifier, juste une règle entre 2
    modifiers déjà existants.
  - **Polyvalence** (axe 1, nouveau modifier) : +1 Mult par
    catégorie de modifier DISTINCTE possédée (`ModifierCategory` —
    Couleurs/Voisinage/Connexions/Destruction/Roguelike/Formes),
    jusqu'à +6 — récompense la diversité du build plutôt que
    d'empiler toujours la même famille.
  - **Renfort Joker** (axe 2, nouveau modifier) : +25% de dégâts sur
    tout placement qui déclenche un trait de combat Joker (Bombe/
    Range/Éclat/Précision/Sangsue) — n'a AUCUN effet sur un
    placement ordinaire, pour forcer un vrai "build around" avec les
    Jokers plutôt qu'un bonus gratuit. Branché dans
    `RunManager.ApplyJokerCombatOrDefaultDamage`, juste après la
    détection du type de combat (donc profite aussi du retrigger
    ci-dessus).
  - **Arsenal** (axe 2, nouveau modifier) : +1 Mult par type de
    combat Joker DISTINCT actuellement dans le deck (jusqu'à +5,
    `RunManager.CountDistinctCombatKindsInDeck`) — récompense
    collectionner plusieurs types de Jokers plutôt que toujours le
    même.
  - Tests ajoutés dans `GridManagerModifierTests.cs` (paire Devotion/
    Éclat, Polyvalence), `RunManagerTests.cs` (Arsenal) et
    `EnemyEncounterTests.cs` (Renfort Joker).
- **4 modifiers de synergie supplémentaires** : sur demande explicite
  ("As-tu d'autres bonnes idée comme ça?" -> "Fait les toutes"),
  suite à 4 nouvelles pistes proposées.
  - **Collection Chromatique** (le "trio" couleur, adapté en
    pratique puisqu'il n'existe pas de 3e modifier par couleur pour
    l'instant) : +2 Mult par couleur pour laquelle Devotion ET Éclat
    sont TOUS LES DEUX possédés, jusqu'à +8 à une couverture
    complète des 4 couleurs.
  - **Cadence** (synergie Pair/Impair ↔ Format) : x2 Mult quand ce
    placement respecte à LA FOIS une condition de parité possédée
    (Pair/Impair) ET un palier Format Specialiste possédé (Petit/
    Moyen/Grand), au même moment — relie 2 familles de modifiers
    déjà existantes qui s'ignoraient.
  - **Écho** (le "catalyseur" : copie le modifier à sa gauche) :
    rejoue l'effet du modifier immédiatement à sa gauche dans
    l'ordre des modifiers possédés, comme si on en possédait une 2e
    copie, pour ce placement seulement. Nouveau champ
    `PreClearModifierContext.CurrentIndex` (position du modifier en
    cours dans la liste, mis à jour à chaque itération de
    `ApplyPreClearModifiers`) pour qu'Écho retrouve son voisin de
    gauche. Ne chaîne jamais sur un autre Écho (sinon récursion
    infinie garantie, puisque l'appel imbriqué ne fait jamais
    avancer `CurrentIndex`) — testé explicitement par
    `Echo_DoesNotChainIntoAnotherEcho`.
  - **Siphon** (généralisation de Sangsue à tous les types de
    combat) : convertit 15 % des dégâts de N'IMPORTE QUEL trait de
    combat Joker (pas seulement Sangsue) en Lueur bonus — se
    cumule indépendamment avec Sangsue si les deux sont possédés en
    même temps.
  - Tests ajoutés dans `GridManagerModifierTests.cs` (Collection
    Chromatique, Cadence, Écho) et `EnemyEncounterTests.cs`
    (Siphon).
- **Refonte des commentaires de code** : sur demande explicite
  ("J'aimerais que tu fasse une refonte des commentaires dans le
  code pour être plus concis et professionnel"). Les commentaires du
  code (`Assets/Scripts/Core`, `Data`, `Presentation` — 90 fichiers)
  citaient souvent les demandes verbatim, l'historique des valeurs
  changées, les alternatives essayées et rejetées. Tout ça est
  retiré : il ne reste que des notes techniques courtes (1-3 lignes)
  sur un invariant ou un piège réellement non évident ; un
  commentaire qui ne faisait que répéter ce que le code dit déjà
  est supprimé. ~3484 lignes de commentaires retirées au total
  (~14 %), zéro ligne de code touchée — vérifié indépendamment en
  comparant le code dépouillé de ses commentaires avant/après sur
  chaque fichier. Cet historique de décisions reste uniquement ici,
  dans le README.
- **PV des ennemis -25 %** : sur demande explicite ("réduit de 25%
  la vie des ennemis"). Tous les `MaxHp` d'`EnemyCatalog` réduits
  d'un quart (ex. Basic 450->338, Plague 5400->4050) — aucun
  changement de mécanique, uniquement la valeur brute de PV de
  chaque ennemi.
- **2 correctifs sur la liste d'ennemis** : sur demande explicite
  ("Ils disparaissent en haut de l'écran dépendamment de la
  résolution de l'écran" + "Il semble y avoir un square gris par
  dessus l'ennemi de gauche, peux-tu l'enlever").
  - Le "carré gris" était `HudView.EnemyIconColor` : `Basic`,
    `ColorHater` et `ShapeHater` n'avaient aucun `case` dédié dans
    le switch par identité et retombaient sur `default:
    UITheme.TextMuted` — une couleur de TEXTE translucide
    (`#13212e` à 68 % d'opacité), jamais prévue comme teinte
    d'icône, qui donne un carré gris plaqué sur la case cream de la
    bande. Basic étant l'ennemi du round 1 (donc quasi toujours
    présent, et souvent le plus à gauche), c'est lui qu'on voit
    concerné le plus souvent. Les 3 ont maintenant leur propre
    teinte (gris neutre opaque, orange, sarcelle).
  - Chaque case de la bande d'ennemis (`EnemySlot`) n'avait pas de
    `sizeDelta` explicite — son `RectTransform` gardait la taille
    implicite (0,0) que Unity donne par défaut à un objet fraîchement
    créé, puisque `HorizontalLayoutGroup.childControlHeight/Width`
    est à `false` sur la rangée (rien d'autre ne fixait cette
    taille). L'icône et le label sous l'ennemi sont ancrés par
    rapport à ce rect — dépendre d'un rect de taille implicite plutôt
    que d'une taille posée explicitement est le genre de chose qui
    peut se comporter différemment selon le facteur d'échelle du
    `CanvasScaler` (donc selon la résolution d'écran). `EnemySlot`
    reçoit maintenant la même taille explicite que son
    `LayoutElement` préférée.

- **Texte de description plus lisible dans l'écran de choix de challenge**
  (demande explicite : « Dans l'écran challenge, le texte de la description
  des challenges est trop petit »). `ChallengeSelectView._descriptionLabel`
  passe de 14 à 17 pt — toujours dans le même encadré de carte (252x150),
  les descriptions les plus longues du catalogue continuent d'y tenir.

- **Sprites des ennemis branchés dans la bande d'ennemis** (demande
  explicite : « Dans le dossier Enemies dans Resources, j'ai ajouté le
  sprite pour chaque enemy, ils sont dans le bon ordre bien que mal
  nommé »). Les 10 PNG de `Assets/Resources/Enemies/` (nommés
  `pixellab-...-<timestamp>.png`) ont été renommés dans l'ordre d'`EnemyId`
  (Basic, Locker, Poisoner, HeavyLocker, Plague, Thief, Reclaimer, Leech,
  ColorHater, ShapeHater), triés par leur timestamp croissant dans le nom de
  fichier. `HudView` charge maintenant chaque portrait via
  `Resources.Load<Sprite>("Enemies/" + identity)` (mis en cache par
  identité) et l'assigne à l'icône de la case dans `SetEncounter`, au lieu
  du simple aplat de couleur par identité précédent. `EnemyIconColor` ne
  gère plus que la teinte grise "mort" — l'identité se voit maintenant dans
  l'art du sprite plutôt que dans une teinte plaquée dessus.

- **Sprites d'ennemis flous corrigés** (demande explicite : « Les enemies
  sont en pixel art 32x32 et semblent floue »). Leur `TextureImporter`
  utilisait `filterMode: 1` (Bilinear), qui adoucit les contours nets du
  pixel art en l'agrandissant jusqu'à la taille d'icône de 44x44 de la
  bande d'ennemis — même filtrage que `GoldenTile`/`LockedTile`
  utilisaient avant d'être corrigés pour la même raison. Les 10 `.meta`
  de `Assets/Resources/Enemies/` passent à `filterMode: 0` (Point, pas de
  filtrage), ce qui garde chaque pixel net à l'agrandissement. Supprimé
  au passage un `.meta` orphelin (`16-bit pixel art, chunky bloc….png.meta`,
  sans PNG correspondant) resté du commit `UpdateBasicEnemy`.

- **Animations hurt/pulse sur les icônes d'ennemis** (demande explicite :
  « Fait une animation de hurt rouge et shrink lorsqu'un ennemi prend des
  dégats ET une animation de pulse lorsque son effet est joué »).
  `HudView` gagne deux méthodes publiques, chacune démarrant une coroutine
  sur l'icône de la case visée (une seule à la fois par case —
  `StartEnemyIconEffect` arrête et remplace celle déjà en cours plutôt que
  de les empiler) :
  - `PlayEnemyHurtEffect` : flash rouge (overlay semi-transparent posé
    sur l'icône, jusqu'à 55 % d'opacité) + shrink (échelle 1 -> 0.82 ->
    1) sur 0.25 s. Appelé une fois par coup, pas à chaque frame du drain
    de dégâts, dans `GameBootstrap.DrainComboIntoDamage` (cible
    principale) et `DrainSecondaryEnemyHits` (cibles Bombe/Éclat).
  - `PlayEnemyEffectPulse` : même scale-pulse (1 -> 1.22 -> 1 sur 0.3 s)
    que `GridCellView.Pulse` utilise déjà pour les cases qui scorent.
    Déclenché dans `GameBootstrap.PulseShuffleEffectEnemies` pour chaque
    Locker/Heavy Locker/Poisoner/Plague vivant à chaque Shuffle (manuel
    ou auto-remplissage — leur effet On-Shuffle se joue
    inconditionnellement sur chaque instance vivante), dans
    `PlayThiefStealEffect` quand Thief vole réellement une pièce, et dans
    `PlayLeechHealEffect` quand Leech se soigne sur un line clear.
  Une case réutilisée par un nouvel encounter ou qui commence son
  `FadeOutEnemySlot` réinitialise l'échelle/l'overlay et arrête la
  coroutine en cours, pour ne jamais laisser une icône bloquée
  rapetissée/rougie après un changement de round ou une mort.

- **Border bizarre autour des ennemies corrigée** (demande explicite :
  « On dirait qu'il y a a une border autour des ennemies »). `AddThickOutline`
  était posé directement sur l'`Image` du sprite — le composant `Outline`
  d'Unity duplique la forme alpha du Graphic qu'il décore, donc sur un
  sprite pixel art (silhouette de personnage, pas un carré plein) ça
  dessinait un contour épais qui épouse les contours du personnage au lieu
  d'un simple cadre carré. `BuildEnemyBand` sépare maintenant chaque case
  en un panneau `EnemyIconBackground` opaque de taille fixe (44x44, qui
  porte l'outline) et le sprite lui-même en enfant, étiré en plein sur ce
  fond sans son propre outline — le cadre redevient un carré net, et le
  pulse/hurt (scale sur `icon.rectTransform`) anime seulement l'art à
  l'intérieur du cadre fixe.

- **Contour noir retiré, icône agrandie** (demande explicite : « Retire le
  contour noir et aggrandi un peu l'ennemi un peu »). Le cadre carré
  n'était plus plaqué sur le sprite (voir juste au-dessus) mais restait
  visible comme une boîte autour du portrait — toujours indésirable, donc
  l'appel `AddThickOutline(iconBackground, ...)` est retiré complètement ;
  `EnemyIconBackground` reste un simple panneau plein sans contour.
  `EnemyIconSize` passe de 44 à 54 — `EnemyIconBackground`, le sprite et
  le label HP en dessous (tous dérivés de cette constante) grandissent
  ensemble, toujours bien dans les 76 de large d'`EnemySlotWidth`.

- **Bande d'ennemis agrandie** (demande explicite : « aggrandi la surface
  d'affichage d'ennemi et les aggrandi les ennemies en conséquences »).
  `EnemyIconSize` 54 -> 72, `EnemyIconTopPadding` 18 (était 14),
  `EnemySlotWidth` 76 -> 100 (la rangée de 6 cases reste centrée, large
  de 650 avec l'espacement — tient dans la largeur de canvas à 1280 de
  référence). `EnemyBandHeight` ne dérive plus de `BarHeight` (le bandeau
  qu'elle remplace n'a plus besoin de garder le même gabarit qu'une barre
  de score plate) mais directement de `EnemyIconTopPadding + EnemyIconSize
  + 26`, et la hauteur de chaque `EnemySlot` en dérive à son tour
  (`EnemyBandHeight - 2`) plutôt que son propre calcul séparé — les deux
  grandissent toujours ensemble. Le label HP passe de 13 à 16pt pour
  rester proportionné au portrait agrandi. `GameBootstrap`'s status text
  (ancré sous `HudView.EnemyBandHeight`) suit automatiquement.

- **Transition de couleur pour l'upgrade Chameleon Tile** (demande
  explicite : « Pour l'upgrade cameleon, j'aimerais qu'on fasse une
  transition d'une couleur vers une autre sur la grille »). Avant ce
  changement, `RunManager.ResolveChameleonColor` recolorait toute la
  pièce AVANT que `GridManager.PlacePiece` ne remplisse les cases, donc
  la grille affichait directement la couleur finale — l'effet de
  l'upgrade (matcher la couleur d'un voisin) était invisible, la pièce
  semblait juste avoir été jouée dans sa couleur d'origine du deck.
  - `PlacementOutcome` gagne un `PieceColor? ChameleonOriginalColor`
    (même convention que `BossLockedCells` : une info annexe pour la
    Présentation). `RunManager.PlacePiece` le peuple avec la couleur
    d'origine du token quand `ResolveChameleonColor` a effectivement
    changé la couleur (reste `null` sinon, ex. pas de voisin rempli).
  - `GridView.PlayChameleonColorTransition(cells, from, to)` force les
    cases concernées à `from` (elles affichaient déjà `to`, posé par
    `RefreshHoldingClearedCells`/`ApplyState` avant que cette coroutine
    ne démarre — mais tout ça arrive de façon synchrone dans la même
    frame, donc rien n'est jamais affiché à l'écran) puis anime un lerp
    `Background.color` vers `to` sur 0.4s.
  - `GameBootstrap.PlayPlacementSequence` joue cette transition en tout
    premier, avant les pulses Lueur/score — comme ça le groupe se
    pulse/score déjà dans sa couleur finale au lieu de montrer un
    flash de l'ancienne couleur au milieu de l'animation.

- **La propagation du poison n'efface plus toutes les tuiles empoisonnées**
  (demande explicite : « En ce moment, lorsqu'une tuile empoisonné se
  propage, au lieu de tout faire disparaitre puis réaparaitre les tuiles
  empoisonné, seulement faire apparaitre la nouvelle tuile empoisonné
  après le décompte des points »). La contamination
  (`RunManager.ContaminateAdjacentCell`, appelée depuis
  `ApplyPoisonScoreRule` pendant le score) réutilise déjà le mécanisme de
  "cases différées" prévu pour les déplacements de Locker/Poisoner au
  Shuffle (`deferredNewMalusCells`/`deferredReleasedLockedCells`/
  `deferredReleasedPoisonedCells` dans `GameBootstrap.OnCellClicked`) —
  mais la révélation en fin de séquence appelait `GridView.FadeMalus`,
  qui fait un fondu global sur TOUTES les cases malus actuellement
  affichées (`IsShowingMalus()` sur toute la grille), pas seulement
  celles que ce placement a changées. D'où l'impression que chaque case
  empoisonnée existante clignotait à chaque propagation.
  - `GridView` gagne `FadeMalusForCells`/`SetMalusAlphaForCells`, les
    équivalents ciblés de `FadeMalus`/`SetMalusAlpha` — ils ne touchent
    que la liste de cases donnée, en parallèle, au lieu d'itérer tout le
    plateau.
  - `GameBootstrap.PlayPlacementSequence` (branches
    `handWasAboutToAutoRefill` et `hasDeferredGridChange`) utilise
    maintenant ces versions ciblées : seules les cases effectivement
    libérées (fondu 1->0) puis les nouvelles (fondu 0->1 après le
    `GridView.Refresh()` qui les révèle) animent — chaque case
    empoisonnée/verrouillée déjà affichée avant ce placement reste
    inchangée à l'écran du début à la fin.

- **VFX d'explosion rouge quand un effet d'ennemi disparaît à sa mort**
  (demande explicite : « Lorsqu'on supprime un effet d'un ennemi sur le
  board parce qu'il est mort (pas a cause d'un shuffle). Ajoute un vfx
  d'explosion rouge. Fait la même chose sur le sprite de l'ennemi
  lorsqu'il meurt »).
  - `RunManager` distingue maintenant une case lock/poison libérée par
    une mort d'une libérée par un déplacement au Shuffle
    (`ResolveLockerShuffleEffect`/`ResolvePoisonerShuffleEffect`) :
    `CleanUpDefeatedEnemy` enregistre chaque case qu'il libère dans le
    nouveau champ privé `_deathReleasedCellsThisPlacement` (vidé au
    début de chaque `PlacePiece`, suivant le même motif que
    `ThiefStoleOnLastShuffle`), exposé sur `PlacementOutcome` via
    `DeathReleasedCells`.
  - `GameBootstrap.PlayPlacementSequence` retire ces cases de la liste
    qui fait l'objet du fondu normal (`shuffleReleasedCells`) et joue à
    la place `GridView.PlayClearBurst(x, y, UITheme.Danger)` — déjà
    utilisé ailleurs pour les cases qui se vident en ligne complétée,
    réutilisé tel quel ici (contenu réutilisable, aucune nouvelle VFX
    à écrire côté grille).
  - `HudView.FadeOutEnemySlot` (le fondu de l'icône d'un ennemi mort)
    joue maintenant `PlayDeathExplosion` en parallèle du fondu —
    exactement le même burst radial de carrés en expansion/transparence
    que `GridCellView.ClearBurstRoutine`, réimplémenté sur le
    `Transform` de l'icône (pas une case de grille, donc pas
    réutilisable tel quel) en rouge (`UITheme.Danger`), sur la même
    durée (0.3s) que le fondu pour que les deux se terminent ensemble.

- **Animation de la pièce volée par Thief** (demande explicite : « Le boss
  qui te vole une piece, j'aimerais une animation qui amene la piece vers
  le boss ou du moins une animation sur la piece qui l'indique »). Le vol
  de Thief se résout dans `RunManager.DrawFreshHand`, APRÈS que
  `Deck.DrawNewHand()` ait déjà distribué la nouvelle main — la pièce
  volée est donc une des pièces fraîchement tirées, jamais vue par le
  joueur avant le vol, et par le moment où la Présentation affiche la
  main, la case est déjà vide. Impossible d'animer « la vraie pièce qui
  s'envole de la main » puisqu'il n'y a plus rien dans la main à ce
  moment — il fallait capturer la pièce au moment même du vol.
  - `DeckManager.StealRandomHandTile` gagne 3 paramètres `out` (index,
    `PieceToken`, `PieceRotation` de la case volée) en plus de son
    `bool` existant.
  - `RunManager` expose `ThiefStolenHandIndex`/`ThiefStolenToken`/
    `ThiefStolenRotation` (même convention que `ThiefStoleOnLastShuffle`
    déjà existant), peuplés dans `ResolveThiefShuffleEffect`.
  - `HandView.GetSlotPreviewTransform(index)` expose le `RectTransform`
    fixe d'une case de main (stable même vide, grâce au refactor "cases
    de main à position fixe" — voir tâche #40 du README) pour servir
    d'ancre de départ même après que la case ait déjà été vidée.
  - `FeedbackLayer.SpawnFlyingPiece(fromWorldPosition, toAnchor, shape,
    color)` — nouveau sibling de `SpawnFlyingPopup` (même courbe de vol
    accélérée + fondu sur les derniers 30%), mais anime un vrai aperçu
    de pièce (`ShapePreviewFactory.Build`, sans trait/tooltip — un pur
    visuel non interactif) au lieu d'un texte.
  - `GameBootstrap.PlayThiefStealEffect` anime maintenant cette pièce
    fantôme de la case de main (déjà vide) vers l'icône de Thief, en
    plus du popup "Stole a piece!" et du pulse déjà en place.

- **3 ajouts de juice/lisibilité** (demande explicite : « Quel feed-back
  visuel peut on ajouter pour du juice ou pour mieux comprendre le
  gameplay? » → « Les 3 sont intéressants », en réponse à trois pistes
  proposées : squash-and-stretch à l'atterrissage d'une pièce, screen
  shake sur un gros combo/kill de boss, alerte visuelle pièces
  restantes basses).
  - **Squash-and-stretch à l'atterrissage** : `GridCellView` gagne
    `PlayLandingSquash` (aplatit en largeur à l'impact, léger
    overshoot dans l'autre sens, puis se stabilise — contrairement au
    scale-up uniforme de `Pulse`). Les deux partagent maintenant un
    seul champ `_scaleCoroutine` (renommé depuis `_pulseCoroutine`)
    puisqu'ils animent tous les deux `localScale` sur la même case —
    démarrer l'un arrête l'autre au lieu de se battre image par image.
    `GridView.PlayLandingSquash(cells)` l'applique à
    `outcome.Placement.PlacedCells`, appelé dans `OnCellClicked` juste
    après `RefreshHoldingClearedCells`, la même frame où la pièce
    devient visible.
  - **Screen shake sur gros moment** : `GridView.PlayShake(duration,
    magnitude)` fait trembler uniquement le conteneur de la grille
    (`_container.anchoredPosition`, un `Random.insideUnitCircle`
    amorti plutôt qu'un sinus — un rattle 2D lit mieux comme un impact
    que le shake 1D déjà utilisé par `HandView.ShakeSlot`), jamais le
    HUD/la main entière pour qu'ils restent cliquables. Déclenché dans
    `GameBootstrap` : à côté du callout "COMBO xN" existant quand
    `ComboMultiplier >= 4` (au moins deux modificateurs Combo
    empilés), et dans `DrainComboIntoDamage`/`DrainSecondaryEnemyHits`
    quand l'ennemi qui vient de mourir a `Role == EnemyRole.Boss`.
  - **Alerte pièces restantes basses** : `HudView.SetPieces` teinte la
    barre de pièces en `UITheme.Danger` (au lieu de `Success`) et fait
    respirer son label (même technique que
    `HandView.SetShufflePulsing`) dès que le ratio restant tombe à
    20% du budget du round ou moins — le joueur n'a plus à calculer
    lui-même s'il approche de la défaite par manque de pièces.

- **3 ajouts de juice dans le shop** (demande explicite : « As-tu
  d'autres idées? Ça peut aussi être dans le shop » → « Fait les 3 »,
  en réponse à trois pistes proposées : shake "pas assez de Lueur" sur
  une carte, pop d'achat, flip sur le Reroll).
  - **Shake "pas assez de Lueur"** : avant ce changement, un bouton
    d'achat trop cher était simplement désactivé par Unity
    (`Button.interactable = false`) — le cliquer ne faisait
    strictement rien, aucun signal que l'achat a été refusé plutôt
    qu'ignoré. `ShopView.BuildBuyButton` sépare maintenant
    `canInteract` (vendu/plein/pending — les raisons qui bloquent
    vraiment l'achat, bouton grisé comme avant) de `affordable`
    (assez de Lueur) : le bouton reste cliquable tant que
    `canInteract` est vrai même si `affordable` est faux, et son
    `onClick` fait `ShakeCard` (même technique que
    `HandView.ShakeSlot`) au lieu d'appeler `onClick()`. Le prix et
    son icône diamant passent en rouge (`UITheme.Danger`) comme
    repère visuel, puisque le bouton n'est plus grisé pour cette
    raison précise.
  - **Pop d'achat** : `ShopView.PlayPurchasePop` — un scale-up
    overshoot (1 -> 1.4 -> 1) sur le readout de Lueur, qui met en
    pause le wobble ambiant `PulseLueurLabel` (les deux animent le
    même `localScale`) puis le reprend. Joué juste après un achat
    réussi (`OnBlisterBuyRequested`/`OnUpgradeBuyRequested`), puisque
    `ShopView.Refresh` détruit et reconstruit les cartes de façon
    synchrone juste après — impossible d'animer la carte achetée
    elle-même avant sa destruction, donc le pop vise plutôt le
    readout de Lueur qui, lui, survit au Refresh.
  - **Flip sur le Reroll** : `ShopView.PlayRerollFlip` — scale Y du
    conteneur Casino de 0 à un léger overshoot puis 1, jouée après
    `Refresh()` sur les NOUVELLES cartes déjà construites (même
    contrainte de timing que le pop d'achat — rien à animer AVANT la
    destruction des anciennes), lisible comme les cartes qui
    "basculent" en place plutôt qu'un simple refresh instantané.

- **3 ajouts de juice au menu principal** (demande explicite : « Le
  menu principale est plutôt fade. Que me conseil tu? » → trois
  pistes proposées (cascade d'entrée sur les tuiles du titre, cycle de
  couleur ambiant, hover plus marqué sur les boutons) → « Oui fait les
  3 »).
  - **Cascade d'entrée sur le titre** : `TitleTileView.PlayEntrance`
    — chaque tuile de "CONTIGU" démarre invisible/réduite à 0, puis
    pop avec le même overshoot-puis-stabilise que `Pulse`, décalée
    par `MainMenuView` selon sa colonne (`TitleCascadeDelayPerColumn`
    = 0.015s/colonne, ~41 colonnes au total) pour lire comme une vague
    gauche-à-droite plutôt que toutes les tuiles qui apparaissent
    d'un coup. Piège découvert en implémentant : `MainMenuView.Build`
    appelle `_root.gameObject.SetActive(false)` juste après avoir
    construit les tuiles — une coroutine Unity démarrée sur un
    GameObject qui devient inactif est arrêtée net, pas mise en pause,
    donc jouer l'entrée pendant `BuildTitle` les aurait toutes tuées
    avant le premier frame. Les tuiles + délais sont donc stockés
    (`_titleTiles`) et l'entrée est déclenchée depuis `Show()` à la
    place, une fois la hiérarchie réellement active.
  - **Cycle de couleur ambiant** : une fois son entrée terminée,
    chaque tuile démarre `AmbientRecolorLoop` — un recolor+pulse
    identique au survol, à un intervalle aléatoire (3 à 8s,
    désynchronisé par tuile donc jamais perçu comme une boucle) tant
    que le menu reste affiché, pour que l'écran ne soit jamais
    complètement figé même sans interaction.
  - **Hover plus marqué sur les boutons** : nouveau composant
    `MainMenuButtonHover` (scale 1 -> 1.06 sur
    `OnPointerEnter`/`OnPointerExit`), ajouté aux 3 boutons du menu
    seulement — pas globalement dans
    `UIFactory.FinishButton`/`ButtonPunchEffect` (déjà partagé par
    tous les boutons du jeu pour la teinte au survol et le punch au
    clic), puisque certains boutons ailleurs pilotent déjà en continu
    leur propre `localScale` (ex. le pulse du bouton Shuffle dans
    `HandView`) et un hover global se battrait avec eux pour la même
    valeur.

- **3 ajouts de juice sur les combos et les dégâts** (demande
  explicite : « Encore 3 autres idées, peut être plus sur les combos
  et les dégâts sur un ou plusieurs ennemis » → trois pistes
  proposées (popup "-X" qui vole du combo vers la cible, ligne
  d'impact sur un retarget Range/Précision, popup "-X" par ennemi sur
  une frappe Bombe/Éclat) → « Oui fait les 3 »).
  - **Popup "-X" du combo vers la cible** : avant ce changement,
    `DrainComboIntoDamage` faisait juste baisser la vie par un lerp
    silencieux — le montant réel encaissé n'était jamais affiché.
    `ComboView` expose maintenant `TotalTransform` (ancre du readout
    de total) et `GameBootstrap.DrainComboIntoDamage` calcule
    `hpBefore - hpAfter` et l'envoie via le `FeedbackLayer.
    SpawnFlyingPopup` déjà existant, du total de combo vers l'icône
    de l'ennemi, dès le début du drain.
  - **Ligne d'impact sur un retarget** : `FeedbackLayer.
    SpawnImpactLine(from, to, color)` — un trait fin qui s'étire
    entre deux points du monde et s'efface en 0.25s (rotation calculée
    via `Mathf.Atan2`), nouveau primitif de dessin dans le projet (rien
    de comparable n'existait). `GameBootstrap.FindDamagedEnemyIndices`
    expose maintenant le `PieceTraitKind` de ciblage via un paramètre
    `out`, remonté jusqu'à `DrainComboIntoDamage` (`isRetargetHit`,
    vrai pour Range/Précision seulement — Bombe/Éclat touchent déjà
    tout le monde, une seule ligne ne représenterait pas bien leur
    étalement). La ligne part du centre de la grille vers l'icône de
    l'ennemi réellement touché.
  - **Popup "-X" par ennemi sur Bombe/Éclat** :
    `DrainSecondaryEnemyHits` calcule `HpBefore - HpAfter` pour
    chaque cible et affiche un `SpawnPopup` (pas un vol — plusieurs
    ennemis se partagent le même coup, donc pas de source commune
    évidente d'où faire voler un seul popup) localement sur chacune,
    en plus du flash rouge déjà existant.

- **Texte rouge de soustraction agrandi + pulse à la sélection d'une
  pièce** (deux demandes explicites : « Le texte rouge de
  soustraction devrait être 2x plus gros, il n'est pas assez visible »
  et « Lorsqu'un slot est sélectionné (hold ou drag) on fait un léger
  pulse sur la pièce dans le slot »).
  - `FeedbackLayer.SpawnPopup`/`SpawnFlyingPopup` gagnent un paramètre
    `fontSize` optionnel (défaut inchangé : 22/20 — maintenant exposés
    en `public const DefaultPopupFontSize`/`DefaultFlyingPopupFontSize`
    pour que les appelants puissent s'y référer sans dupliquer le
    nombre magique), avec le backdrop/conteneur mis à l'échelle en
    proportion pour qu'un texte plus gros ne soit jamais rogné.
    `GameBootstrap` passe maintenant le double (`SubtractionPopupFontSize`
    = 44, `SubtractionFlyingPopupFontSize` = 40) sur les 4 popups qui
    affichent une vraie soustraction en rouge : le score par case
    empoisonnée (les deux boucles, popup normal et popup de ligne
    complétée), le "-X" de dégâts qui vole du combo vers la cible, et
    le "-X" par ennemi sur Bombe/Éclat.
  - `HandView.SelectSlot` (point de passage commun au clic simple ET
    au début d'un drag — `BeginSlotDrag` l'appelle aussi) joue
    maintenant `PulseSelectedPiece` : un scale-up léger (1 -> 1.1 -> 1
    sur 0.22s, pic plus bas que le 1.18 habituel de
    `GridCellView.Pulse` pour rester discret) sur `_previewContainers[idx]`
    seul — le visuel de la pièce, pas tout le chrome de la case
    (fond, label de niveau) — donc sans toucher
    `UpdateSelectionVisuals`'s propre teinte de fond déjà existante.

- **Retrait animé des blisters achetés dans le shop** (demande explicite :
  « Dans le shop, lorsqu'un blister est acheté, au lieu de le laisser
  visible, fait une animation pour le retirer visuellement du shop, puis
  recentre les blister restants »). Auparavant une carte Blister achetée
  restait affichée indéfiniment avec un bouton "Sold" désactivé.
  - `ShopView.PlayBlisterRemoval(index, onComplete)` retrouve la carte
    `"BlisterSlot_" + index` déjà présente dans `_blisterCardsContainer`
    et joue `BlisterRemoveRoutine` : un rétrécissement + fondu (0.25s,
    via un `CanvasGroup` ajouté à la volée) de cette carte précise, avant
    d'appeler `onComplete`.
  - `ShopView.BuildBlisterCards` ignore désormais tout slot
    `Purchased` lors de la reconstruction de la rangée — la carte
    n'est donc plus jamais recréée une fois achetée, et comme la
    rangée reste centrée (pivot 0.5, `ContentSizeFitter`), les cartes
    restantes se recentrent automatiquement dès que la ligne se
    reconstruit sans elle.
  - `GameBootstrap.OnBlisterBuyRequested` appelle maintenant
    `PlayBlisterRemoval` juste après l'achat, et ne déclenche la suite
    (révélation d'upgrade ou simple `Refresh`) que dans son callback —
    donc jamais pendant que l'animation de retrait est encore en cours.

- **Pulse du titre du main menu deux fois plus fréquent** (demande
  explicite : « Dans le main menu, divize par deux le temps entre les
  pulse du titre dans le main menu »).
  - `TitleTileView.AmbientRecolorLoop` attend un délai aléatoire entre
    `AmbientMinInterval`/`AmbientMaxInterval` avant de rejouer
    `RecolorAndPulse` (recoloration + `PulseRoutine`) sur chaque tuile du
    titre "CONTIGU" — ces deux constantes passent de 3s/8s à 1.5s/4s,
    divisant par deux l'intervalle moyen entre deux pulses sans toucher à
    la durée du pulse lui-même (`PulseDuration`) ni à l'entrée en jeu
    initiale (`EntranceDuration`).

- **Dégât ennemi : cercle volant sans texte, dégâts révélés à l'arrivée**
  (demande explicite : « Le texte de dégat rouge, j'aimerais qu'on le
  change seulement pour un petit cercle rouge sans texte et ce n'est que
  lorsque le cercle atteint l'ennemi qu'on affiche les dégats sur
  l'ennemi pour 1 seconde. Ajoute un pulse in and out »). S'applique au
  seul popup qui volait réellement d'un point à un autre (combo → ennemi
  via `DrainComboIntoDamage`) — le "-X" de Bombe/Éclat sur chaque ennemi
  (`DrainSecondaryEnemyHits`) apparaît déjà directement sur sa cible sans
  survol, donc hors sujet ici.
  - `FeedbackLayer.SpawnFlyingDamageOrb` remplace l'appel à
    `SpawnFlyingPopup` sur ce site : un petit cercle plein (sprite
    `UISprites.CountBadge`, 20px, teinté `UITheme.Danger`) vole du combo
    vers l'icône de l'ennemi (même courbe d'accélération que
    `AnimateFlyingPopup`) sans aucun texte.
  - À l'arrivée, le cercle est détruit et `AnimateDamageReveal` fait
    apparaître le texte "-X" à la position de l'ennemi pendant
    `DamageRevealDuration` = 1 seconde, avec un pulse in (scale 0 ->
    1.3 -> 1 sur les 20% premiers du temps d'affichage) suivi d'un
    plateau stable puis d'un pulse out symétrique (1 -> 1.3 -> 0 sur les
    20% derniers) plutôt qu'un simple fondu.

- **Retrait du clignotement automatique des tuiles du titre** (demande
  explicite : « Enleve le clignotement automatique des tuiles dans le
  main menu, garde seulement les clignotement manuelle par le joueur »).
  - `TitleTileView` perd entièrement `AmbientRecolorLoop` ainsi que les
    constantes `AmbientMinInterval`/`AmbientMaxInterval` et le champ
    `_ambientCoroutine` qui le pilotaient — `EntranceRoutine` ne le
    relance plus une fois l'entrée en jeu terminée.
  - `OnPointerEnter` (survol du joueur) reste le seul déclencheur de
    `RecolorAndPulse`/`PulseRoutine` : chaque tuile ne recolore et ne
    pulse plus que lorsqu'elle est effectivement survolée, plus jamais
    de son propre chef.

- **Retrait du carré rouge sur l'ennemi touché + shrink synchronisé avec
  l'affichage des dégâts** (demande explicite : « Retire le carré rouge
  sur l'ennemi qui prend des dégats. D'ailleurs le petit shrink qu'on
  lui fait devrait être seulement au moment ou on affiche les dégats
  qu'il prend »).
  - `HudView` supprime entièrement le `HurtOverlay` (le panneau rouge
    transparent posé sur chaque icône d'ennemi) : plus de champ
    `_enemyIconHurtOverlays`, plus de construction dans `BuildEnemyBand`,
    plus de manipulation d'alpha dans `HurtEffectRoutine`/
    `ResetEnemyIconEffect`, et la constante `HurtEffectPeakOverlayAlpha`
    disparaît avec. Seul le léger shrink (`HurtEffectShrinkScale`)
    subsiste.
  - `FeedbackLayer.SpawnFlyingDamageOrb` gagne un callback optionnel
    `onArrival`, invoqué au moment précis où le cercle volant atteint
    l'ennemi (juste avant que `AnimateDamageReveal` fasse apparaître le
    "-X") plutôt qu'au lancer.
  - `GameBootstrap.DrainComboIntoDamage` ne joue plus
    `HudView.PlayEnemyHurtEffect` immédiatement : il la passe en
    `onArrival` du cercle volant, donc le shrink de l'icône ne se
    déclenche plus qu'au moment exact où les dégâts s'affichent.
    `DrainSecondaryEnemyHits` (Bombe/Éclat, pas de vol) déplace le même
    appel juste à côté de son propre popup "-X", dans le `if (damage >
    0)`, pour la même raison.

- **La barre de vie ne descend qu'une fois les dégâts affichés** (demande
  explicite : « Commence a réduite les HP des ennemis seulement lorsque
  les dégats de l'ennemi sont affiché visuellement »). Avant ce
  changement, la barre de vie et le total du combo commençaient déjà à
  descendre pendant que le cercle volant était encore en vol
  (`GameBootstrap.DrainComboIntoDamage`), avant même que le "-X" soit
  visible sur l'ennemi.
  - `DrainComboIntoDamage` attend désormais un drapeau `damageShown`
    (mis à `true` dans le même callback `onArrival` que
    `PlayEnemyHurtEffect`, voir plus haut) avant de démarrer la boucle
    qui fait descendre `_comboView.SetTotal`/`_hudView.SetEnemyHpDisplay`
    — tant que le cercle est encore en vol, la barre de vie et le combo
    restent figés à leur valeur d'avant le coup.
  - `DrainSecondaryEnemyHits` (Bombe/Éclat) n'a pas besoin de ce
    changement : son "-X" apparaît déjà instantanément sur l'ennemi (pas
    de vol), donc `SetEnemyHpDisplay` s'y produisait déjà au même instant.

- **Délai avant l'envoi des dégâts réduit de moitié** (demande explicite :
  « Il y a un délai d'une seconde entre la fin du calcule de point et
  d'envoyer les dégats a l'ennemi, réduit le de moitié »). C'est la pause
  qui laisse le joueur lire le total du combo une fois figé, juste avant
  que `DrainComboIntoDamage` ne commence à le transférer en dégâts.
  - La constante `PostComboReadDelaySeconds` (nouvelle, remplace le
    littéral `1f` passé à `WaitForSeconds` juste avant l'appel à
    `DrainComboIntoDamage`/`DrainSecondaryEnemyHits`) passe de 1s à 0.5s.

- **Cercle volant avant qu'un effet d'ennemi n'apparaisse sur la grille**
  (demande explicite : « Lorsqu'un ennemi a un effet sur la grille. Fait
  une animation de cercle qui part de l'ennemi vers la tuile affecté,
  c'est seulement après que le d'animation pour faire apparaitre l'effet
  qu'il est lancé, pas avant »). S'applique au verrou de Locker/
  HeavyLocker et au poison de Poisoner/Plague — les deux effets de grille
  qu'un ennemi peut poser sur une case précise.
  - `FeedbackLayer.SpawnFlyingEffectCircle` (nouveau) vole un petit
    cercle plein — même courbe d'accélération que
    `SpawnFlyingDamageOrb`, sans texte — depuis une position de départ
    vers une case, puis invoque un callback `onArrival` une fois arrivé
    (ou immédiatement si l'ancre est nulle).
  - `GameBootstrap.PlayEnemyGridEffectCircles` (nouveau) parcourt
    `_run.CurrentEncounter`, trouve pour chaque ennemi vivant possédant
    `LockedCell`/`PoisonedCells` celles qui figurent dans la liste de
    cases à révéler, fait voler un cercle de son icône vers chaque case
    concernée (bleu clair `UITheme.LightBlue` pour un verrou, rouge
    `UITheme.Danger` pour du poison), et attend que tous les cercles
    soient arrivés avant de rendre la main à l'appelant.
  - Les trois endroits qui révèlent un nouvel effet de grille attendent
    désormais `PlayEnemyGridEffectCircles` juste avant leur
    `FadeMalus(ForCells)` de révélation : `PlayManualShuffleSequence`
    (sur toutes les cases actuellement verrouillées/empoisonnées, puisque
    chaque Shuffle manuel réattribue l'effet de chaque ennemi même sur la
    même case) et les deux branches de `PlayPlacementSequence`
    (`handWasAboutToAutoRefill` et `hasDeferredGridChange`, scopées à
    `deferredNewMalusCells`). Une case verrouillée par un boss (sans
    ennemi propriétaire) n'a simplement pas de cercle et apparaît en même
    temps que les autres une fois celles-ci arrivées.

- **Rééquilibrage des HP d'ennemis** (demande explicite : « Réduit le
  basic a 250 points et le poisoner a 750 points, adapt les autres en
  fonction, j'arrive rarement a passer la 2e round »).
  - `EnemyCatalog.Basic`/`Poisoner` passent d'abord de 338/1575 à
    250/750, avec les autres ennemis adaptés par interpolation linéaire
    entre ces deux ancres. Correction immédiate du joueur (« Je me suis
    trompé, je voulais parler du locker qui soit 750, pas le poisoner ») :
    les deux ancres deviennent `Basic` 250 et `Locker` 750 (recalculées
    depuis les valeurs d'origine 338/900, pas depuis la première passe),
    avec `Poisoner` traité comme "les autres" cette fois.
  - Nouvelle interpolation (`newHp = a·oldHp + b`, a ≈ 0.890, b ≈
    -50.77) appliquée à tous les ennemis sauf Basic/Locker, arrondie au
    25 le plus proche : `Poisoner` 1575→1350, `HeavyLocker` 2700→2350,
    `Plague` 4050→3550, `Thief` 2250→1950, `Reclaimer` 2475→2150,
    `Leech` 1350→1150, `ColorHater`/`ShapeHater` 2250→1950 chacun.
  - Cette interpolation préserve toujours exactement l'ordre relatif
    d'origine entre tous les ennemis (`Basic < Locker < Leech <
    Poisoner < Thief = ColorHater = ShapeHater < Reclaimer <
    HeavyLocker < Plague`), en coupant plus fort les ennemis déjà les
    plus costauds.

- **La tuile ne passe plus "grise" avant que le cercle n'atteigne la
  case** (demande explicite : « Je voudrais que la tuile impacté par un
  effet ne soit pas greyed out pendant l'animation du cercle qui se
  dirige de l'ennemi vers sa tuile impacté »). Bug introduit par le
  cercle volant lui-même : dès que le modèle (verrou/poison) était à
  jour, un `GridView.Refresh()` tout court basculait déjà la case
  touchée sur son apparence d'obstacle verrouillé (juste à alpha 0, donc
  invisible — mais son ancien remplissage coloré avait déjà disparu),
  bien avant que le cercle ait fini de voler vers elle ; résultat : la
  case semblait vide/grise pendant tout le vol au lieu de garder son
  ancienne apparence.
  - Les trois endroits concernés (`PlayManualShuffleSequence` et les
    deux branches de `PlayPlacementSequence`) appellent désormais
    `GridView.RefreshHoldingClearedCells(..., suppressedCells)` (déjà
    utilisé ailleurs pour "tenir" l'apparence d'une case) au lieu d'un
    `Refresh()` nu, pour les cases concernées par le futur
    verrou/poison — elles gardent leur apparence précédente pendant que
    tout le reste du plateau se resynchronise normalement.
  - Ce n'est qu'une fois `PlayEnemyGridEffectCircles` terminé (le cercle
    a atterri) qu'un vrai `Refresh()` bascule enfin ces cases sur leur
    apparence réelle de verrou/poison (toujours à alpha 0), juste avant
    le fondu d'apparition (`FadeMalus(ForCells)`).

- **Même bug, repéré par le joueur lors d'un line clear** (deux messages
  successifs : « Lorsqu'une tuile empoisonné se répend. La 2e tuile
  apparait avant même que l'animation de cercle commence » puis « Idem
  pour les tuiles locked. Le problème survient surtout lors de line
  break »). Un deuxième endroit, raté par le correctif précédent, avait
  le même défaut : `PlayTileClearBursts` vide visuellement chaque case
  d'une ligne/colonne qui se complète via `GridView.ClearCellVisual`, qui
  rendait sans suppression l'état réel du modèle. Or la cible de la
  contamination du poison (`RunManager.ContaminateAdjacentCell` pioche un
  voisin orthogonal, souvent dans la même ligne/colonne) ou un verrou qui
  vient d'atterrir sur une case par ailleurs effacée ce tour-ci se
  trouvent très souvent être une de ces cases mêmes — leur badge
  apparaissait donc instantanément dès le burst de clear, bien avant que
  `PlayEnemyGridEffectCircles` n'ait même commencé à voler, plus loin
  dans la séquence.
  - `GridView.ClearCellVisual`/`RefreshCell` gagnent un paramètre
    `suppressMalus` (répercuté jusqu'à `GridCellView.ApplyState`, déjà
    utilisé ailleurs pour ce même effet).
  - `GameBootstrap.PlayTileClearBursts` reçoit maintenant
    `deferredNewMalusCells` (qui contient aussi bien les nouveaux
    verrous que les nouveaux poisons, boss-locks compris) et passe
    `suppressMalus: true` pour toute case effacée qui s'y trouve — elle
    reste vide/plate le temps du burst, comme toute case juste clear,
    au lieu de révéler son futur verrou/poison en avance.

- **Effets des ennemis joués un à la fois** (demande explicite : «
  J'aimerais qu'on fasse les effets des ennemis un a la fois, ils se
  passe trop de chose en simultané »). Avant ce changement, `PulseShuffleEffectEnemies`
  pulsait l'icône de TOUS les ennemis à effet de grille (Locker/
  HeavyLocker/Poisoner/Plague) d'un coup, puis `PlayEnemyGridEffectCircles`
  faisait voler TOUS leurs cercles en parallèle et révélait toutes leurs
  cases ensemble en une seule fois — plusieurs ennemis actifs en même
  temps donnaient donc une bouillie visuelle.
  - `GridView.RefreshSuppressingCells(stillSuppressedCells)` (nouveau) :
    identique à un `Refresh()` complet, sauf que les cases de la liste
    donnée restent suppressées (`suppressMalus`) pendant que le reste du
    plateau se redessine normalement — permet de révéler les cases d'UN
    seul ennemi pendant que celles d'un autre, pas encore traité,
    restent cachées.
  - `GameBootstrap.PlayEnemyEffectsSequentially` (remplace
    `PulseShuffleEffectEnemies` + `PlayEnemyGridEffectCircles`) : pour
    chaque ennemi vivant (dans l'ordre de la rencontre) qui possède au
    moins une case dans la liste donnée, pulse son icône, fait voler
    son/ses cercle(s), attend l'atterrissage, puis révèle et fait
    fondre en apparence SEULEMENT ses propres cases
    (`RefreshSuppressingCells` + `SetMalusAlphaForCells` +
    `FadeMalusForCells`), avant de passer à l'ennemi suivant après une
    courte pause (`SequentialEnemyEffectGapSeconds` = 0.15s). Une case
    sans ennemi propriétaire (verrou de boss) est révélée en groupe à la
    toute fin, faute d'icône d'où faire partir un cercle.
  - Les trois endroits concernés (`PlayManualShuffleSequence` et les
    deux branches de `PlayPlacementSequence`) appellent désormais cette
    unique méthode séquentielle à la place de l'ancien duo
    pulse-tout-puis-vole-tout.

- **Animation séquentielle des ennemis accélérée** (demande explicite :
  « L'animation successive des effets des ennemis doivent être plus
  vite »).
  - `FeedbackLayer` gagne une constante `EnemyEffectCircleFlightDuration`
    (0.3s) séparée de `DamageOrbFlightDuration` (0.5s, inchangée pour le
    cercle de dégâts) — le cercle d'effet de grille vole maintenant plus
    vite spécifiquement, puisqu'il se rejoue une fois par ennemi dans la
    chaîne séquentielle.
  - `GameBootstrap.SequentialEnemyEffectGapSeconds` (la pause entre deux
    ennemis) passe de 0.15s à 0.06s.

- **Boutons du main menu recolorés avec les couleurs du jeu** (suite à
  une question exploratoire : « Je trouve le menu très fade au niveau
  des couleur a comparé au jeu. Que peut-on faire pour le rendre plus
  attrayant? », puis confirmé : « J'aime toutes les idées en fait »).
  - `MainMenuView.Build` teinte désormais le bouton Play avec
    `VisualDefaults.GetColor(PieceColor.Lime)` (vert) et Settings avec
    `PieceColor.Teal` (bleu) — deux des mêmes couleurs que le titre
    "CONTIGU" lui-même cycle (voir `TitleTileView.Colors`) — au lieu du
    bleu pâle générique des autres boutons "Choose" du jeu. Exit garde
    son rouge/rose danger habituel : ce n'est pas une couleur de pièce,
    c'est le bouton dont le rôle est de se lire comme "quitter", donc il
    reste volontairement distinct de Play/Settings plutôt que de
    rejoindre leur palette.
  - Les trois boutons gagnent aussi un contour épais "bande dessinée"
    (`UIFactory.AddThickOutline`, déjà utilisé partout ailleurs pour les
    cartes/badges mais volontairement absent des boutons en général —
    voir le commentaire de `UIFactory.FinishButton`) pour plus de
    présence visuelle.
  - Le fond animé partagé (`AnimatedBackgroundView`) n'a pas été touché
    puisqu'il est réutilisé sur tous les écrans du jeu, pas seulement le
    main menu.

- **Titre remonté + boutons agrandis de 50%** (demande explicite : «
  Monte le titre plus haut ET grossis les boutons d'au moins 50%. Adapte
  leur position en fonction »).
  - `MainMenuView.Build` : le titre "CONTIGU" remonte de Y=130 à Y=190.
  - Les trois boutons Play/Settings/Exit passent de 220×56 à 330×84
    (exactement ×1.5) et leur `fontSize` de 22 à 33 (même ratio) pour
    rester proportionnés.
  - Les positions Y sont recalculées en conséquence : Play -60→-6,
    Settings -136→-110, Exit -212→-214 — l'écart visuel entre les bords
    des boutons (20px) et avec le bas du titre reste cohérent malgré les
    boutons plus grands, tout en restant largement dans les ±400 unités
    verticales du Canvas (résolution de référence 1280×800, mise à
    l'échelle sur la hauteur).

- **Animation de transition en tuiles entre le menu et la partie**
  (demande explicite : « J'aimerais une animation de transition entre le
  menu et le jeu. Quelque chose avec les tuiles »). Avant ce changement,
  "Play" appelait `SceneManager.LoadScene` directement — une coupure
  sèche vers la scène de jeu.
  - `MainMenuTransitionView` (nouveau) construit une grille de tuiles
    carrées pleine largeur/hauteur (même sprite `VisualDefaults.TileSprite`
    que les tuiles du titre, mosaïque pseudo-aléatoire des 4 couleurs du
    jeu) par-dessus tout le reste, chacune démarrant à l'échelle 0. La
    grille est construite au clic sur Play (pas à l'`Awake` de la scène)
    pour que la taille réelle du Canvas — variable selon l'aspect-ratio
    de l'écran, puisque le `CanvasScaler` ne cale que sur la hauteur —
    soit déjà stabilisée.
  - Chaque tuile reçoit un délai proportionnel à sa distance au coin
    supérieur gauche (balayage diagonal sur `SweepDuration` = 0.45s),
    puis joue le même pop-in en overshoot que `TitleTileView.PlayEntrance`
    (0 → 1.25 → 1 sur `PopDuration` = 0.22s). Une fois l'écran entièrement
    couvert, une courte pause (`HoldDuration` = 0.15s) laisse le temps
    au joueur de percevoir l'écran plein avant le changement de scène.
  - `MainMenuBootstrap.OnPlayClicked` appelle désormais
    `MainMenuTransitionView.PlayCoverSweep(canvasRect, onCovered)` et ne
    déclenche `SceneManager.LoadScene` que dans son callback `onCovered`
    — un drapeau `_isTransitioning` empêche un double-clic de relancer
    une deuxième balayage en parallèle.

- **L'animation continue à l'arrivée dans la partie, en balayant vers le
  coin supérieur droit** (demande explicite : « Il faudrait faire
  l'animation inverse comme pour continuer l'animation vers en haut a
  droite lorsque la scene du jeu apparait »). Auparavant la mosaïque qui
  couvrait l'écran disparaissait avec le changement de scène (détruite
  avec tout le reste de la scène du main menu) — le joueur retombait
  directement sur le plateau déjà affiché, sans aucune transition de
  sortie.
  - `MainMenuTransitionView` est reconstruit pour vivre sur son propre
    `Canvas` autonome (`sortingOrder` = 1000, au-dessus de tout), pas en
    enfant du canvas d'une des deux scènes — un enfant du canvas de la
    scène du menu serait détruit avec elle au moment du
    `SceneManager.LoadScene`. `PlayCoverSweep` devient une méthode
    statique qui crée cet objet lui-même ; une fois l'écran couvert, il
    s'auto-marque `DontDestroyOnLoad` et s'enregistre dans
    `MainMenuTransitionView.PendingReveal` avant d'appeler le callback
    qui charge la scène de jeu.
  - Chaque tuile reçoit maintenant un second délai, `UncoverDelay` : une
    projection de sa position sur la diagonale "vers le coin supérieur
    droit" (col - row), normalisée entre le coin inférieur gauche (délai
    minimal, disparaît en premier) et le coin supérieur droit (délai
    maximal, disparaît en dernier) — plutôt qu'un simple rembobinage du
    balayage d'entrée, la masse de tuiles semble se retirer vers le coin
    supérieur droit. Chaque tuile rejoue la même courbe overshoot que
    l'apparition, mais inversée (1 → 1.25 → 0 au lieu de 0 → 1.25 → 1).
  - `GameBootstrap.Awake` vérifie `MainMenuTransitionView.PendingReveal`
    une fois toute sa propre UI construite et prête (tout à la fin de
    `Awake`) ; si une mosaïque a survécu depuis le menu, il appelle
    `PlayUncoverSweep`, qui détruit l'objet une fois la dernière tuile
    disparue.

- **Le carousel des challenges attend la fin de l'animation** (demande
  explicite : « Attend la fin de cette animation avant d'afficher le
  carousel des challenges »). Avant ce changement,
  `_challengeSelectView.Show(_metaStats)` se déclenchait immédiatement
  dans `Awake`, avant même `PlayUncoverSweep` — son entrée animée se
  jouait donc déjà terminée, cachée sous les tuiles, et le joueur ne
  voyait plus qu'un carousel figé une fois l'écran découvert.
  - `GameBootstrap.Awake` : quand `PendingReveal` n'est pas nul,
    `_challengeSelectView.Show(_metaStats)` passe désormais en callback
    de complétion de `PlayUncoverSweep` au lieu d'être appelé
    directement — le carousel n'apparaît donc qu'une fois la dernière
    tuile disparue, et sa propre animation d'entrée se joue pour de bon,
    visible par le joueur. Quand `PendingReveal` est nul (scène ouverte
    autrement, par ex. directement dans l'éditeur), `Show` reste appelé
    immédiatement comme avant.

- **Progress bar d'ennemis, indicateur de round, et aperçu du prochain
  combat dans le shop** (demande explicite : « Ajoute une petite
  progress bar au dessus des sprite d'ennemis / Ajoute en haut a gauche
  du jeu quel round sur combien le joueur est rendu / Dans le shop,
  monte un peu le nombre de lueur que le joueur possède et en dessous
  dans une box met la liste des ennemis que le joueur affrontera a la
  prochaine round comme dans l'écran de jeu avec hp et sprite »).
  - `HudView.BuildEnemyBand` construit maintenant, au-dessus de chaque
    portrait d'ennemi, une petite barre de vie plate (fond
    `EnemyHpBarBg` + remplissage `EnemyHpBarFill`, même construction
    track+fill que les barres de score/pièces via `BuildBar`) dans le
    padding déjà existant au-dessus de l'icône — `EnemyIconTopPadding`
    (18) n'a donc pas besoin de changer, il se décompose simplement en
    `EnemyHpBarTopMargin` (4) + `EnemyHpBarHeight` (8) + 6 d'espace
    avant l'icône. `SetEncounter` et `SetEnemyHpDisplay` appellent
    `SetRatio` sur son `RectTransform` de remplissage en plus de mettre
    à jour le texte HP, et `FadeOutEnemySlot` fait maintenant disparaître
    son fond et son remplissage en fondu en même temps que l'icône et le
    label, au lieu de laisser la barre de vie visible après la mort de
    l'ennemi.
  - Un nouveau chip "Round X/Y" toujours visible est ajouté en haut à
    gauche de l'écran via `HudView.BuildRoundChip`, construit après
    `BuildEnemyBand` (donc rendu par-dessus la barre de score ou la
    bande d'ennemis, peu importe laquelle est active). Avant ce
    changement, le numéro de round n'était affiché que dans le label de
    la barre de score elle-même, qui disparaît entièrement pendant un
    combat (`_isEncounterMode` cache alors toute la barre) — le joueur
    perdait donc totalement de vue où il en était dans le run pendant
    les combats. `SetRound` met maintenant aussi à jour le texte de ce
    chip, en plus des champs `_roundNumber`/`_roundCount` déjà
    consommés par `SetScores`.
  - `RunManager` gagne une nouvelle propriété en lecture seule,
    `UpcomingEncounterIds`, qui lit directement
    `EncounterCatalog.GetEncounter(_challenge.Id, CurrentRoundIndex + 1)`
    — un appel pur, sans RNG (le tirage aléatoire propre à Color/Shape
    Hater n'intervient que plus tard, dans `BuildEncounter`), donc sans
    risque de perturber le flux de hasard du run en le lisant par
    avance pendant que le shop est ouvert. Elle renvoie une liste vide
    si le round suivant n'a pas d'encounter authored (round de quota
    classique) ou n'existe pas (dernier round du run) : `CurrentRoundIndex`
    ne s'incrémente que dans `LeaveShop`/`AdvanceRound`, donc pendant que
    le shop est ouvert il nomme encore le round qui vient de se
    terminer, un cran derrière celui qu'on prévisualise ici.
  - Dans `ShopView`, le conteneur `_lueurContainer` (le nombre de Lueur
    en haut à droite) est remonté (`anchoredPosition.y` de `0` à `120`)
    pour laisser la place, juste en dessous, à une nouvelle box
    `UpcomingEncounterBox` ("Prochain combat") : une rangée d'icônes
    d'ennemis construite dans `BuildUpcomingEncounterPreview`, appelée
    depuis `Refresh`, à partir de `run.UpcomingEncounterIds`. Chaque
    icône réutilise le même sprite que la bande d'ennemis de
    `HudView` (`HudView.EnemyIconSprite`, rendue `internal` plutôt que
    `private` pour ce partage) et affiche `maxHp + "/" + maxHp` via
    `EnemyCatalog.Get(id).MaxHp` plutôt qu'un HP courant — aucun
    `EnemyInstance` n'existe encore pour un round pas encore construit.
    La box entière se cache quand `UpcomingEncounterIds` est vide
    (dernier round du run, ou round de quota sans encounter).

- **Alignement de la box "Prochain combat", tooltips d'ennemis, et bannière
  "Next round"** (demande explicite : « La box avec les ennemis dans le
  shop devrait être aligné horizontalement avec le centre des lueurs.
  Aussi il devrait y avoir un tooltip pour chaque ennemi pour expliquer
  ce qu'ils font, leur nom et leur HP. Ajoute un rectangle rouge en haut
  de la box de la même largeur avec écrit Next round. »).
  - `_lueurContainer` (le nombre de Lueur) passe d'un pivot `(1, 0.5)`
    (bord droit fixe, le centre du contenu dérivait donc selon le
    nombre de chiffres affichés) à un pivot `(0.5, 0.5)` centré sur une
    nouvelle constante `UpcomingBoxCenterX` (-225) — son centre reste
    désormais fixe peu importe la largeur du texte. `_upcomingEncounterBox`
    reprend ce même `UpcomingBoxCenterX` comme `anchoredPosition.x` (avec
    pivot `(0.5, 1)`), alignant ainsi son centre horizontal exactement
    sur celui du nombre de Lueur au-dessus.
  - Chaque icône d'ennemi de la box (`BuildUpcomingEncounterPreview`)
    reçoit maintenant un composant `EnemyIconView` — le même composant
    qui gère déjà le tooltip au survol dans `HudView.BuildEnemyBand` —
    initialisé avec le nom et la description de l'ennemi
    (`EnemyCatalog.Get`) suivis de son PV de base (`def.MaxHp`), puisqu'à
    ce stade aucun `EnemyInstance` n'existe encore pour calculer un PV
    courant différent du plein PV déjà affiché sous l'icône.
  - Un nouveau bandeau rouge (`UITheme.Danger`) `NextRoundBanner` est
    ajouté tout en haut de la box, étiré sur toute sa largeur
    (`anchorMin/anchorMax` horizontal `0`→`1`) avec le texte "Next
    round", à la place de l'ancien titre texte simple "Prochain
    combat" — la hauteur de la box (`UpcomingBannerHeight` = 26)
    remplace l'ancienne `UpcomingTitleHeight`, et la rangée d'icônes
    est repoussée d'autant plus bas pour ne pas chevaucher le bandeau.

- **Box "Prochain combat" de la même taille que la box des modifiers,
  et à la même hauteur** (demande explicite : « La box et le texte des
  ennemis dans le shop devrait être de la même grosseur que la boite
  des modifiers. Aussi a la même hauteur »).
  - `UpcomingBoxWidth`, `UpcomingIconSize`, `UpcomingBannerHeight` et
    `UpcomingBoxTopPadding` référencent désormais directement
    `CardWidth`/`ModifierCardFactory.BadgeSize`/`ModifierCardFactory.
    NameHeight`/`ModifierCardFactory.TopPadding` plutôt que leurs
    propres valeurs arbitraires (260/44/26/12) — la box et l'icône de
    chaque ennemi ont donc exactement la même largeur et la même taille
    que celles d'une carte Blister (modifier). Le texte HP de chaque
    ennemi passe à `UpcomingHpFontSize` (12), le même corps que la
    description d'une carte modifier (`ModifierCardFactory.
    DescFontSize`), et le texte du bandeau "Next round" passe à 16,
    le même corps que le nom d'un modifier.
  - Puisque la largeur de la box correspond maintenant à une seule
    carte (190, bien plus étroite que l'ancienne largeur de 260 pensée
    pour plusieurs icônes côte à côte), `_upcomingEncounterRow` passe
    d'un `HorizontalLayoutGroup` à un `VerticalLayoutGroup` : chaque
    ennemi occupe sa propre rangée (icône + HP) au lieu de s'aligner
    côte à côte, et `BuildUpcomingEncounterPreview` calcule la hauteur
    totale de la box à chaque `Refresh` à partir du nombre d'ennemis du
    prochain round, plutôt qu'une hauteur fixe pour un seul.
  - `_upcomingEncounterBox.anchoredPosition.y` passe de `60` à
    `ModifierCardsTopY` (la même constante que `_blisterCardsContainer`
    utilise déjà pour son propre haut) : la box d'ennemis et la rangée
    de cartes Blister démarrent donc exactement à la même hauteur.

- **Encerclement compte aussi les cellules locked** (demande explicite :
  « Encirclement devrait aussi prendre en compte les locked cells »).
  `GridManager.AreAllNeighborsFilledOrOffGrid` (le test partagé par
  Encerclement et Boucher/Sealer) ne considérait un voisin comme
  "entourant" que s'il était rempli (`IsFilled`) ou hors grille — une
  cellule verrouillée mais vide (`IsLocked`, posée par exemple par
  Locker ou Heavy Locker) comptait donc comme une case manquante et
  empêchait le bonus de se déclencher, alors qu'elle bloque déjà une
  ligne/colonne de se compléter exactement comme une case remplie (voir
  le commentaire de `Cell.IsLocked`). La condition qui échoue le check
  est désormais `!neighbor.IsFilled && !neighbor.IsLocked` au lieu de
  `!neighbor.IsFilled` seul — un voisin verrouillé compte maintenant
  comme "entourant" lui aussi, pour Encerclement comme pour Boucher.

- **Box "Next round" du shop : corrige son mauvais positionnement et
  l'aligne sur la taille du panneau MODIFIERS** (demande explicite :
  « La box next round est vraiment mal centré et pas la même grosseur
  que MODIFIERS » — avec capture d'écran montrant la box tout en bas à
  droite, loin sous les cartes Blister).
  - Bug trouvé dans le commit précédent : `_upcomingEncounterBox`
    utilisait un ancrage `(1, 0.5)` (milieu-droite) alors que
    `_blisterCardsContainer`, dont on voulait pourtant copier le
    `anchoredPosition.y` (`ModifierCardsTopY`), utilise un ancrage
    `(0.5, 1)` (haut). Le même nombre `-124` n'a pas le même sens dans
    ces deux systèmes de référence (décalage depuis le milieu de
    l'écran vs. depuis le haut) — d'où la box qui se retrouvait bien
    plus bas que prévu, écrasée contre le bas de l'écran. L'ancrage
    passe à `(1, 1)` (haut-droite), le même système de référence que
    la rangée Blister, donc `ModifierCardsTopY` aligne maintenant
    vraiment les deux à la même hauteur.
  - `ModifierPanelView.PanelWidth`/`HeaderHeight`/`HeaderRowGap`
    passent de `private` à `internal` pour que `ShopView` puisse les
    référencer directement plutôt que dupliquer ses propres valeurs :
    `UpcomingBoxWidth` (230), `UpcomingBannerHeight` (58) et
    `UpcomingBoxTopPadding` (12) sont désormais exactement les mêmes
    dimensions que le panneau "MODIFIERS" à gauche de l'écran, au lieu
    de copier la taille d'une carte Blister comme dans le commit
    précédent.

- **La box "Next round" toujours pas à la bonne hauteur : fixe sa
  taille et son centrage sur ceux du panneau MODIFIERS** (demande
  explicite : « Toujours pas a la bonne hauteur », avec capture
  d'écran annotée montrant le haut et le bas du panneau MODIFIERS
  reliés par des lignes rouges jusqu'à la box, qui ne les atteignait
  ni en haut ni en bas).
  - Le commit précédent gardait un ancrage haut-droite
    (`anchorMin/anchorMax = (1,1)`) avec une hauteur recalculée à
    chaque `Refresh` selon le nombre d'ennemis — ça ne pouvait pas
    donner le même haut ET le même bas que `ModifierPanelView`, qui
    est centré verticalement (`anchorMin/anchorMax = (0.5,0.5)`,
    `pivot = (0.5,0.5)`, `anchoredPosition = (horizontalCenterX, 0)`)
    avec une hauteur fixe (`PanelHeight`). `_upcomingEncounterBox`
    reprend maintenant exactement cette même recette — ancre et pivot
    `(0.5,0.5)` à droite plutôt qu'en haut, `anchoredPosition.y = 0`,
    et une largeur/hauteur fixes (`UpcomingBoxWidth`/`UpcomingBoxHeight`
    = `ModifierPanelView.PanelWidth`/`PanelHeight`, ce dernier passé en
    `internal`) — les deux boxes partagent donc le même centre vertical
    et la même hauteur, donc le même haut et le même bas.
  - `BuildUpcomingEncounterPreview` ne redimensionne plus la box à
    chaque `Refresh` (elle garde maintenant une taille fixe, comme
    `ModifierPanelView` qui réserve toujours la place pour son nombre
    maximal de slots même avec 0 modifiers actifs) ; un `RectMask2D`
    est ajouté sur la box pour que les rounds à beaucoup d'ennemis
    (jusqu'à 6) soient simplement rognés au lieu de déborder sous la
    box.

- **Remonte le compteur de Lueur au-dessus de la box** (demande
  explicite : « Il ne reste plus qu'a monter le compteur de lueur en
  haut de la box »). Maintenant que la box est centrée verticalement à
  une hauteur fixe (voir ci-dessus), son bord supérieur se trouve à
  `UpcomingBoxTopY` (la moitié de sa hauteur) au-dessus du centre de
  l'écran — l'ancien `anchoredPosition.y` fixe de `120` pour
  `_lueurContainer` pouvait donc se retrouver sous ce bord et chevaucher
  la box selon sa hauteur. `_lueurContainer.anchoredPosition.y` passe à
  `UpcomingBoxTopY + LueurAboveBoxClearance` (une marge de 70 pour la
  propre hauteur dynamique du readout Lueur, voir
  `ContentSizeFitter`/`HorizontalLayoutGroup`, plus un espace visible) —
  le nombre de Lueur reste donc toujours clairement au-dessus de la
  box, peu importe sa hauteur fixe.

- **Fait rentrer tous les ennemis dans la box, même pour les rounds à
  plus de 2** (demande explicite : « Assure toi de faire rentrer tous
  les ennemis dans la box, il en manque quand il y en a plus de 2 »).
  Depuis que la box a une hauteur fixe (voir ci-dessus), un
  `RectMask2D` rognait silencieusement tout ennemi qui dépassait —
  correct pour 1-2 ennemis (toujours à taille pleine), mais les rounds
  à 3+ ennemis (voir `EncounterCatalog`, jusqu'à 6 au round 15)
  perdaient les derniers de la liste.
  - `BuildUpcomingEncounterPreview` calcule maintenant la hauteur de
    contenu réellement disponible dans la box (`UpcomingBoxHeight`
    moins le bandeau, le padding du haut et du bas) et en déduit un
    facteur d'échelle `scale` à partir du nombre d'ennemis réel de la
    prochaine round — `scale = 1` (taille pleine, comportement inchangé)
    tant que tous les ennemis tiennent déjà à `UpcomingIconSize`
    (90px) ; en dessous, l'icône, le texte HP et sa police rétrécissent
    tous ensemble, proportionnellement, jusqu'à un plancher
    (`UpcomingMinIconSize` = 24px pour l'icône, police min 8, hauteur
    de label min 10) pour rester lisibles même au round 15.
  - `ModifierPanelView.BottomPadding` passe à `internal` (même
    traitement que `PanelWidth`/`HeaderHeight`/`HeaderRowGap`/
    `PanelHeight` plus tôt) pour que ce calcul de hauteur disponible
    utilise la vraie valeur du panneau MODIFIERS plutôt qu'un nombre
    dupliqué.

- **Groupe les ennemis par deux horizontalement au-delà de 2** (demande
  explicite : « Lorsqu'il y en a plus de 2, met les ennemi par groupe de
  deux horizontalement »). `_upcomingEncounterRow` passait d'un
  `VerticalLayoutGroup` (une colonne, les ennemis s'empilaient
  verticalement et rétrécissaient de plus en plus avec le nombre) à un
  `GridLayoutGroup` — même technique que la grille de badges de
  `ModifierPanelView`.
  - `BuildUpcomingEncounterPreview` choisit `columns = 1` tant que
    `count <= 2` (comportement inchangé, toujours en pile verticale) et
    `columns = 2` au-delà — le nombre de `rows` nécessaires baisse donc
    de moitié par rapport à l'ancien calcul par `count`, ce qui laisse
    beaucoup plus de hauteur disponible par rangée et donc des icônes
    bien plus grandes pour un même nombre d'ennemis (round à 4 ennemis :
    2 rangées de 2 au lieu de 4 rangées de 1).
  - `GridLayoutGroup.constraintCount`/`cellSize`/`spacing` sont
    recalculés à chaque `Refresh` à partir de ce nombre de colonnes et
    de la largeur de cellule qui en découle (`cellWidth`), au lieu des
    anciens `LayoutElement`/`ContentSizeFitter` par slot du
    `VerticalLayoutGroup`.

- **Le carousel de challenges apparaît un peu plus tôt et en fondu**
  (demande explicite : « L'écran de challenge devrait s'afficher
  légèment plus tôt et en fade in »).
  - `MainMenuTransitionView.PlayUncoverSweep` prend maintenant deux
    callbacks : `onNearlyRevealed`, qui se déclenche désormais
    `EarlyRevealOffset` (0.18s) avant que la toute dernière tuile du
    balayage ne disparaisse (au lieu d'attendre la fin complète), et
    `onRevealed`, toujours appelé à la toute fin juste avant
    `Destroy(gameObject)`. `GameBootstrap.Awake` passe désormais
    `_challengeSelectView.Show` à `onNearlyRevealed` plutôt qu'à l'ancien
    callback unique — le carousel démarre donc sa propre entrée pendant
    que les toutes dernières tuiles (celles près du coin supérieur
    droit, voir `UncoverDelay`) finissent de se retirer, plutôt
    qu'après coup.
  - `ChallengeSelectView` gagne un `CanvasGroup` sur son overlay
    racine : `Show` met son alpha à 0 puis lance `FadeInRoutine`
    (nouvelle coroutine, `FadeInDuration` = 0.3s) qui le ramène
    linéairement à 1, au lieu d'apparaître instantanément via
    `SetActive(true)` seul — nécessaire maintenant que `Show` peut se
    déclencher pendant que l'écran n'est pas encore tout à fait
    découvert, pour que l'écran ne "saute" pas brutalement par-dessus
    les dernières tuiles qui disparaissent encore.

- **Corrige un soft-lock possible quand la dernière pièce de la main est
  jouée** (retour de playtest, cité textuellement : « Le jeu a brisé
  deux fois ou le joueur a posé la dernière tuile de sa main rien ne
  s'est passé, pas de décompte de point, pas de shuffle. Mais j'ai pas
  de contexte »).
  - Cause trouvée par audit (pas de repro exact fourni) :
    `GameBootstrap.PlayPlacementSequence` est une longue coroutine
    (450+ lignes) qui enchaîne de nombreuses phases d'animation
    (cascade de score, dégâts, line clears, reveal de la nouvelle
    main...). Avant ce correctif, si une étape quelconque levait une
    exception en cours de route — un cas limite non prévu — le reste
    de la coroutine ne s'exécutait jamais : `_isPlayingPlacementSequence`
    restait bloqué à `true` pour toujours (bloquant silencieusement
    tout nouveau clic, voir `OnCellClicked`'s garde en haut), et si la
    pièce jouée était la dernière de la main (`handWasAboutToAutoRefill`),
    l'alpha de la main (mise à 0 pour préparer le fade-in du prochain
    tirage) restait aussi bloqué à 0 pour toujours — main invisible,
    aucun score affiché au-delà de ce qui s'était déjà joué avant le
    crash, aucune main suivante révélée. Exactement les symptômes
    décrits : "rien ne s'est passé, pas de décompte de point, pas de
    shuffle".
  - Le corps entier de `PlayPlacementSequence` est maintenant enveloppé
    dans un `try`/`finally` (le contenu interne n'est pas ré-indenté,
    pour garder le diff de ce correctif revue-able plutôt que de
    toucher ~450 lignes d'une séquence déjà longue) : le `finally`
    remet systématiquement l'alpha de la main à 1, rappelle
    `_handView.Refresh()`, relâche `_isPlayingPlacementSequence`,
    réactive les boutons/`HandView`/`ModifierPanelView`, et appelle
    `HandleStateTransition` — que la séquence se soit terminée
    normalement ou qu'une étape ait levé une exception en cours de
    route. Le pire cas possible devient donc une animation tronquée au
    lieu d'un jeu complètement figé.

- **Retrait de l'upgrade Tinted Cells du pool, et ajout de Venom Tile**
  (retours de playtest, cités textuellement : « Tinted vs multiplyier
  tile, c'est pas clair. Retire les upgrades tinted » et « Une tile
  upgrade qui empoisonne l'ennemi (qui fait 10% de dégat de max hp »).
  - `TintedCells` est retiré de `UpgradeDefinition.All` et `GridPool` —
    elle ne peut donc plus être tirée au shop ni en draft. Sa
    définition (et le `PieceTraitKind.Tinted`/`Cell.IsTinted` sous-
    jacent) reste en place plutôt que d'être arrachée entièrement du
    moteur, puisqu'elle est toujours référencée directement par son nom
    dans `UpgradeSystemTests`/`GridManagerTests` ; un commentaire sur sa
    définition explique pourquoi elle est retirée (confusion avec
    Multiplier Zone, qui double aussi le score mais sur tout le
    placement plutôt que juste le groupe).
  - Nouvelle tile upgrade `VenomTile` ("Venom Tile", pool Grid,
    rareté Uncommon) : un nouveau `PieceTraitKind.Venom`, mappé comme
    toutes les autres tile upgrades via `UpgradeSystem.TraitKindFor`
    (aucun branchement spécial requis ailleurs — `GetCandidateTilesFor`/
    `ApplyToChosenTiles` fonctionnent déjà génériquement pour n'importe
    quel trait). Quand la tuile enchantée est posée, `RunManager.
    ApplyVenomEffect` inflige à l'ennemi en première position un dégât
    direct égal à `ScoringConstants.VenomDamagePercentOfMaxHp` (10%) de
    son PROPRE PV max actuel — indépendant du score de ce placement
    (contrairement à `ApplyDamageToEncounter`, qui prend un dégât déjà
    calculé, ce nouveau calcul doit d'abord identifier la cible pour
    lire son `CurrentMaxHp`). Comme ce n'est pas un trait Joker exclusif
    (voir `PieceTrait.IsJokerCombatKind`), ce dégât s'ajoute à celui
    d'un coup de score ordinaire plutôt que de le remplacer.
  - `PieceTraitVisualDefaults` gagne un nom/description/rareté/couleur
    de badge (vert, `#5f9f5f`) pour `PieceTraitKind.Venom`, et un
    nouveau test (`VenomTile_DealsExtraDamageEqualToTenPercentOfTargetsMaxHp_OnTopOfOrdinaryScoreDamage`)
    couvre le mécanisme dans `EnemyEncounterTests`.

- **Nouveau modifier : un 4e emplacement de main** (retour de playtest,
  cité textuellement : « Ce serait cool un modifier qui rajoute une un
  4e slot »).
  - `DeckManager.HandSize` (3) reste la taille de base inchangée pour
    tout le monde ; un nouveau `DeckManager.MaxHandSize` (4) borne une
    nouvelle méthode `SetEffectiveHandSize`, qui fait grandir ou
    rétrécir `_hand`/`_handRotations` d'exactement un emplacement. La
    quasi-totalité du reste de `DeckManager` (`IsHandFullyEmpty`,
    `PlayFromHand`, `StealRandomHandTile`, etc.) itérait déjà sur
    `_hand.Count` plutôt que sur la constante `HandSize`, donc une
    seule vraie boucle (`DrawNewHand`) avait besoin d'être corrigée
    pour redistribuer dans tous les emplacements actifs, pas
    seulement les 3 premiers.
  - Nouveau `ModifierId.QuatriemeEmplacement` ("Fourth Slot", prix 9,
    le plus cher avec Mult +4/Écho — un effet structurel permanent).
    Contrairement à tout autre modifier, qui ne fait QUE lire l'état
    au moment du score, celui-ci agit directement sur `DeckManager` :
    `RunManager.AddActiveModifier`/`RemoveActiveModifierAt` (les deux
    seuls points d'entrée qui gèrent `_activeModifiers`, d'après leurs
    propres commentaires) appellent `Deck.SetEffectiveHandSize` dès
    que ce modifier est gagné ou vendu — le nouvel emplacement
    apparaît immédiatement, sans attendre la prochaine main. À la
    vente, s'il reste occupé, son jeton retourne au fond de la pioche
    plutôt que d'être perdu (même convention que le vol de Thief). Les
    quelques vérifications de borne `handIndex >= DeckManager.HandSize`
    codées en dur (`RunManager.PlacePiece`, le verrou de boss,
    `GameBootstrap`) passent à `Deck.Hand.Count`, la taille effective
    réelle, pour ne pas rejeter à tort une pose depuis le 4e
    emplacement.
  - `HandView` construit maintenant toujours `DeckManager.MaxHandSize`
    emplacements (même approche que la bande d'ennemis de `HudView` :
    construire le maximum, masquer le reste) ; une nouvelle
    `UpdateHandSizeLayout`, appelée à chaque `Refresh`/
    `RefreshHoldingEmpty`, active/désactive chaque emplacement selon
    `Deck.Hand.Count` et redimensionne la boîte de main et sa rangée
    en conséquence — un no-op pour tout joueur qui n'achète jamais ce
    modifier, donc aucun changement visuel pour le cas par défaut.
  - Deux nouveaux tests dans `RunManagerTests`
    (`QuatriemeEmplacement_GrowsTheHandByOneSlotImmediately_AndThePieceIsPlayable`/
    `QuatriemeEmplacement_Sold_ShrinksTheHandBackAndReturnsItsTokenToTheDeck`)
    couvrent le gain immédiat, la jouabilité réelle du 4e emplacement,
    et la récupération du jeton à la vente.

- **Plague gèle des cases au début de chaque round, retirables
  uniquement en complétant leur ligne** (retour de playtest, cité
  textuellement : « Boss qui en début de round, ajoute une ou
  plusieurs Frozen tile que la seule manière de retirer c'est en line
  break. Sinon aucune pièce peut être ajouté dessus »). Appliqué à
  Plague, un boss déjà existant, plutôt qu'à un nouvel ennemi sans
  sprite (et pas à HeavyLocker : ses propres tests sur son verrou
  mobile vérifient un nombre exact de cellules verrouillées que ce
  mécanisme aurait cassé).
  - Nouveau `Cell.IsFrozen`, toujours accompagné de `IsLocked = true`
    (bloque la pose dessus, réutilise la vérification `CanPlace`
    existante) mais SANS `IsLineClearObstacle` — contrairement au
    verrou mobile de Locker, qui empêche sa ligne de se compléter,
    une case Frozen est déjà ignorée par le calcul `IsRowComplete`/
    `IsColumnComplete` existant (`cell.IsLocked && !cell.
    IsLineClearObstacle` → sautée), donc sa ligne PEUT se compléter
    autour d'elle.
  - `GridManager.CollectLineCell` gagne une 3e branche : contrairement
    à une case Bastion (qui se préserve) ou à un verrou
    ProgressiveCellLock classique (qui reste bloqué pour toujours),
    une case Frozen est réellement effacée ET déverrouillée dès que sa
    ligne se complète — son seul et unique moyen de retrait.
  - Nouveau `GridManager.FreezeRandomCells`, même structure que
    `LockRandomCells` existant. `RunManager.ApplyPlagueRoundStartFreeze`
    (appelé depuis `StartRound`, juste après la construction de
    l'encounter) gèle 2 cases vides à chaque round où Plague est en
    vie — avant même la première pose du joueur. Aucun ajout visuel
    nécessaire : `GridCellView.ApplyState` rend déjà toute case
    `IsLocked` avec le même badge générique, donc une case Frozen
    s'affiche automatiquement comme verrouillée.
  - Deux nouveaux tests dans `EnemyEncounterTests`
    (`Plague_FreezesTwoCellsAtRoundStart_LockedAndFrozenTogether`/
    `Plague_FrozenCell_OnlyClearsWhenItsOwnLineCompletes`) couvrent le
    gel au début du round et la suppression exclusivement via un line
    clear.

- **Ajustements Frozen tile : confirmation qu'un Shuffle ne les affecte
  pas, et 3 cases gelées au lieu de 2** (demande explicite : « Juste
  pour m'assurer, la frozen tile n'est pas reset après un shuffle, et
  l'ennemi devrait en freeze 3 au départ »). Vérifié par lecture de
  code : `RunManager.ShuffleHand`/`ResolveEnemyShuffleEffects` ne
  touchent jamais `Cell.IsFrozen`/`IsLocked` — pour Plague, le Shuffle
  ne fait que reroller ses 5 cases empoisonnées
  (`ResolvePoisonerShuffleEffect`), un mécanisme entièrement séparé ;
  les cases gelées au début du round restent donc gelées jusqu'à ce
  que leur ligne se complète, peu importe le nombre de Shuffle
  utilisés entre-temps — déjà le comportement correct, aucun changement
  de code nécessaire pour cette partie. `RunManager.
  PlagueFreezeCellCount` passe de 2 à 3.

- **Reclaimer ne peut plus être one-shot : bouclier sur son premier
  coup** (retour de playtest, cité textuellement : « Boss qui ne prend
  pas de dégât avant... ou tant que ... n'est pas vrai. C'est une
  bonne idée pour ne pas pouvoir one shot »). Appliqué à Reclaimer, un
  boss déjà existant.
  - Nouveau `EnemyInstance.HasShield`, mis à `true` uniquement pour
    Reclaimer dans `RunManager.BuildEncounter` (donc seulement pour un
    vrai round, pas via `DebugSetEncounter`, pour ne pas perturber les
    tests existants qui construisent Reclaimer directement). `EnemyInstance.
    ApplyDamage` absorbe entièrement le premier coup qui lui ferait
    perdre des PV (`damage > 0`, donc jamais un soin), quelle que soit
    sa taille, puis se consomme — chaque coup suivant retire des PV
    normalement.
  - Nouveau test `Reclaimer_ShieldAbsorbsTheFirstHitOutright_ThenBehavesNormally`
    dans `EnemyEncounterTests`, atteint via une vraie progression de
    round (`AdvanceToRound`) puisque le bouclier n'est accordé que
    dans `BuildEncounter`.

- **Thief a un 2e stage façon Soulslike sous 50% PV : vole 2 pièces au
  lieu d'une** (retour de playtest, cité textuellement : « Boss avec
  plusieurs stages comme dans un RPG Soulslike qui force le joueur a
  jouer différemment »). Appliqué à Thief, un boss déjà existant.
  - `RunManager.ResolveThiefShuffleEffect` calcule maintenant
    `stealCount` (1, ou `ThiefEnragedStealCount` = 2 si
    `CurrentHp * 2 <= CurrentMaxHp`) et appelle `Deck.
    StealRandomHandTile` ce nombre de fois au lieu d'une seule — même
    simplification déjà acceptée pour plusieurs Thief vivants à la
    fois : seul le dernier vol est gardé pour l'animation de
    présentation.
  - Nouveau test `Thief_EnragesBelowHalfHp_StealsTwoPerShuffleInstead_OfOne`
    dans `EnemyEncounterTests` — endommage Thief à exactement la
    moitié de ses PV avant un Shuffle et vérifie que 2 des 3
    emplacements de main se vident au lieu d'un seul.

- **Nouvelle tile upgrade grid rare : "Permanent Bonus Square", une
  case du plateau boostée pour toujours, comme au Scrabble** (dernier
  retour de playtest de la liste, cité textuellement : « Permanent
  debuff or buff on tile comme au scrabble. Grid upgrade rare »).
  Contrairement à toutes les autres tile upgrades existantes
  (`GoldenCells`, `VenomTile`, etc.), qui enchantent une PIÈCE du deck
  (et sont donc choisies parmi des pièces candidates à l'achat), celle-
  ci est une propriété de la POSITION sur le plateau elle-même —
  aucun `PieceTraitKind` ne lui correspond.
  - Nouveau `Cell.IsPermanentMultiplier` : contrairement à
    `IsMultiplierZone` (remis à `false` par `ClearFill`/
    `ResetForNewRound`), ce flag n'est JAMAIS réinitialisé — il
    s'applique à toute pièce qui finit par marquer des points à
    travers cette case, pour le reste du run entier, qu'elle soit
    vidée, reremplie, ou qu'un nouveau round commence entre-temps.
    `GridManager.ComputeGroupMultiplier`/`ComputeLineClearMultiplier`
    le comptent exactement comme `IsMultiplierZone` (x2, cumulable
    avec lui si une pièce y stacke aussi un Multiplier Zone/Beacon
    temporaire).
  - Comme `RunManager.ApplyPurchasedUpgrade` route AUTOMATIQUEMENT tout
    achat du pool Grid vers le choix habituel "quelle pièce du deck
    enchanter", ce nouvel upgrade est spécifiquement court-circuité
    AVANT cette règle générique et s'applique instantanément à l'achat
    (nouveau `RunManager.ApplyPermanentBonusSquare`/`GridManager.
    MarkRandomPermanentBonusSquare`, qui choisit une case vide/
    déverrouillée au hasard).
  - Corrige un vrai risque de crash découvert en marge : `UpgradeSystem.
    GetCandidatePiecesFor` (utilisé par "Random Piece") appelait
    `TraitKindFor(id).Value` sur un `Nullable<PieceTraitKind>` en
    supposant que "chaque entrée du pool Grid a un trait correspondant"
    — plus vrai depuis ce nouvel upgrade. Redirigé vers une re-tentative
    bornée (jusqu'à 10 essais) qui re-tire dans le pool Grid plutôt que
    de planter sur un trait `null`.
  - `GridCellView` affiche le même badge que `IsMultiplierZone`, même
    sur une case VIDE (contrairement à tous les autres badges de cette
    méthode) — c'est une propriété de la case elle-même, pas de la
    pièce qui l'occupe actuellement. Aucune nouvelle ressource visuelle
    nécessaire.
  - Trois nouveaux tests couvrent le mécanisme :
    `BuyUpgradeSlot_PermanentBonusSquare_AppliesImmediately_MarkingOneBoardCellForever`
    (RunManagerTests),
    `PlacePiece_GroupContainingPermanentMultiplier_SetsGroupMultiplierToTwo`
    et
    `PermanentMultiplier_SurvivesClearFillAndResetForNewRound_UnlikeMultiplierZone`
    (GridManagerTests).

Ceci couvre l'intégralité des retours de playtest de cette liste.

- **Bombe : vérifie bien la mort de chaque ennemi touché, et anime
  maintenant un cercle depuis la boîte de combo vers chacun** (bug
  report, cité textuellement : « Avec les jokers bombes, il faut
  vérifier chaque ennemi touché s'il est mort après qu'il soit touché.
  D'ailleurs il faut faire l'animation de cercle de la boite de combo
  vers chacun des ennemi touché »). Audit du Core : `RunManager.
  ApplyBombeDamage`/`ApplyEclatDamage` vérifiaient déjà correctement
  `enemy.ApplyDamage(...)` et appelaient `CleanUpDefeatedEnemy` pour
  CHAQUE ennemi touché individuellement — le vrai manque était côté
  présentation.
  - `GameBootstrap.DrainSecondaryEnemyHits` (les cibles 2+ de
    Bombe/Éclat, au-delà de la cible principale déjà gérée par
    `DrainComboIntoDamage`) affichait jusqu'ici un simple popup "-X"
    instantané, sans vol ("no flight" — unlike the primary target").
    Chaque cible secondaire touchée reçoit maintenant son propre
    cercle volant depuis `_comboView.TotalTransform.position`
    (`FeedbackLayer.SpawnFlyingDamageOrb`, même visuel que la cible
    principale), un par un dans l'ordre (comme
    `PlayEnemyEffectsSequentially` ailleurs dans le code, pour que
    plusieurs ennemis touchés à la fois restent lisibles).
  - La vérification de mort (`isDead`) et le fade-out ne se
    déclenchent plus qu'une fois le cercle de CET ennemi précisément
    arrivé (`onArrival`), et non plus avant ou tous en même temps —
    exactement la demande explicite de vérifier chaque ennemi après
    qu'il soit touché.

- **Identité et lore : le chemin de l'alchimiste qui cultive son
  jardin au bord de la ruine** (demande citée textuellement :
  « J'aimerais maintenant donner une identité au jeu et potentiellement
  un petit lore. As-tu des idées? », puis « Oublie l'aspect des lueur
  dans tes idées, on pourra très bien le renommer plus tard. Laisse
  aller ta créativité », puis « Je trouve le chemin de l'alchimiste qui
  fait son jardin au bord de la ruine vraiment bien! Qu'est-ce qu'il
  faudrait pour faire ce pivot? », puis l'autorisation explicite
  « Start with title, intro, and enemy flavor », avec le titre choisi
  parmi les options proposées : « LASTBLOOM »). Première tranche du
  pivot — le reste (renommage des ~70 modificateurs/~20 améliorations,
  des couleurs de pièces) n'a pas été demandé et n'a pas été touché.
  - **Titre** : `TitleTileFont` est une police procédurale de glyphes
    5×7 en pointillés (`'#'`/`'.'`), pas une image — `MainMenuView`
    épelle le titre avec les mêmes tuiles carrées colorées que le
    gameplay. Ça veut dire qu'un nouveau titre ne nécessite aucune
    nouvelle ressource d'art, seulement de nouvelles données de
    glyphe : 5 lettres manquantes (L, A, S, B, M) ont été ajoutées au
    dictionnaire `Glyphs` dans le même style que les 7 lettres
    existantes (C, O, N, T, I, G, U). `MainMenuView.Title` passe de
    `"CONTIGU"` à `"LASTBLOOM"` — le calcul du délai de cascade par
    colonne (`TitleCascadeDelayPerColumn`) dépend déjà dynamiquement de
    la longueur du titre via `BuildTitle`, donc seul le commentaire
    obsolète mentionnant "CONTIGU" et un compte de colonnes figé a été
    mis à jour.
  - **Intro** : un court sous-titre a été ajouté sous le titre dans
    `MainMenuView.Build` (« The last garden still blooms, at the edge
    of ruin. »), posant la prémisse avant même que le joueur ne voie
    une grille.
  - **Flavor des ennemis** : les 10 `EnemyDefinition` de
    `EnemyCatalog` ont un nouveau `Name`/`Description` dans le thème
    jardin-en-décomposition, sans toucher `Id`, `Role` ni `MaxHp` (le
    mécanisme reste identique) : Basic → Withered Stalk, Locker →
    Bramble, Poisoner → Blightspore, HeavyLocker → Deadroot, Plague →
    Rotbloom, Thief → Crow, Reclaimer → Creeping Vine, Leech → Root
    Leech, ColorHater → Invasive Bloom, ShapeHater → Invasive Weed.
    Vérifié qu'aucun test n'est couplé à l'ancien texte de `Name`/
    `Description` (seuls `MaxHp` et les références statiques comme
    `EnemyCatalog.Basic` sont utilisés dans les tests), et que
    `HudView.HaterDescription` construit déjà sa propre phrase pour
    Color Hater/Shape Hater indépendamment du texte du catalogue.

- **Renommer les couleurs et les upgrades pour qu'ils soient plus
  représentatifs** (demande citée textuellement : « Let's rename color
  into something more representative. Color can be changed as long as
  they are different from each another. Do the upgrades as well »).
  - **Couleurs affichées** : `VisualDefaults.ColorNames` passe de
    Red/Blue/Yellow/Green à **Ember/Frost/Gold/Moss** — toujours 4
    couleurs bien distinctes les unes des autres, et les 4 teintes
    réelles (`ColorMap`, inchangées) restent cohérentes avec leur
    nouveau nom (Ember = rougeâtre, Frost = bleuté, Gold = jaune, Moss
    = verdâtre). L'enum `PieceColor` sous-jacent (`Coral`/`Teal`/
    `Violet`/`Lime`) reste INCHANGÉ (décision déjà documentée dans
    `VisualDefaults` : le renommer ferait boule de neige à travers
    ~100 ids de modificateurs comme `DevotionCoral`/`EclatTeal`), seul
    le nom AFFICHÉ au joueur change — `HudView.HaterDescription`
    (Color Hater) lit déjà `GetColorName` dynamiquement, donc aucun
    changement nécessaire là.
  - **Modificateurs de couleur** : les 8 modificateurs Devotion/Glow
    (`DevotionCoral`/`Teal`/`Violet`/`Lime`, `EclatCoral`/`Teal`/
    `Violet`/`Lime`) ont leur `Name`/`Description` mis à jour pour
    suivre : "Red Devotion" → "Ember Devotion", "Blue Glow" → "Frost
    Glow", etc. (8 entrées, mécanique inchangée).
  - **Upgrades** : les noms génériques/instructionnels du pool Bank
    sont renommés pour coller à l'identité alchimiste-jardin (mécanique
    et `Description` inchangées) : "Replace a piece" → **Transmute a
    Seed**, "Duplicate a piece" → **Propagate a Cutting**, "Joker
    piece" → **Wild Seed**, "Recolor a piece" → **Rebloom a Seed**,
    "Random Piece" → **Fresh Sprout**, "Random Modifier" →
    **Alchemical Boon** (y compris le label spécial de la mystery box
    dans `ShopView`, mis à jour en même temps pour rester cohérent
    avec le nom révélé). Les noms déjà évocateurs du pool Grid/Mastery
    (Catalyst Tile, Seeder, Kamikaze Tile, Bastion Tile, ...) collent
    déjà bien au thème et n'ont pas été touchés, de même que "Modifier
    Upgrade" dont le nom coïncide intentionnellement avec le label de
    son pool (`UpgradeVisualDefaults.GetPoolLabel`) — le renommer
    aurait cassé cette coïncidence voulue.
  - Vérifié qu'aucun test n'est couplé au texte de `Name`/`Description`
    des upgrades ou des modificateurs (seuls les identifiants C# comme
    `UpgradeCatalog.TintedCells` ou `ModifierId.DevotionCoral` sont
    utilisés dans les tests).

- **Continue la transition : suite du renommage dans les
  modificateurs** (demande citée textuellement : « Continue la
  transition »).
  - **Bug corrigé en passant** : `Complementaire` décrivait encore ses
    paires de couleurs avec les anciens noms affichés (« Red/Yellow or
    Blue/Green ») après le renommage des couleurs ci-dessus — texte
    devenu incohérent avec `VisualDefaults.ColorNames`. Corrigé en
    « Ember/Gold or Frost/Moss » (les paires réelles dans
    `GridManager.ComplementaryPairs` restent (Coral,Violet) et
    (Teal,Lime), donc toujours exactes). Recherche exhaustive
    (`grep` sur tous les `.cs` hors tests) confirmant qu'aucune autre
    description codée en dur ne référençait encore Red/Blue/Yellow/
    Green.
  - **11 modificateurs génériques/numériques renommés** pour coller
    au thème, mécanique et `Description` inchangées : la famille
    "Format" devient un vocabulaire de croissance cohérent — "Small
    Format" → **Seedling**, "Large Format" → **Overgrowth**,
    "Off-Size" → **Mutant Growth**, et pareil pour leurs variantes
    Specialist/Glow (Formes pool) : "Small/Medium/Large Format
    Specialist" → **Seedling/Sapling/Overgrowth Specialist**,
    "Small/Medium/Large Format Glow" → **Seedling/Sapling/Overgrowth
    Glow**. "Even"/"Odd" (Pair/Impair) → **Waxing**/**Waning** (phases
    de lune, thème alchimiste).
  - Le reste des ~70 modificateurs (Prism, Chain, Fortress, Architect,
    Gardener, Rainbow, Mason, Wildcard, Echo, Siphon, etc.) collait
    déjà bien à l'identité ou est un libellé purement utilitaire dont
    la clarté prime sur le thème (Mult +1/+2/+4) — laissés inchangés
    pour ne pas introduire de régression de lisibilité sans bénéfice
    réel.
  - Mêmes vérifications que d'habitude : balance parenthèses/accolades
    OK sur `ModifierDefinition.cs`, aucun test couplé au texte
    `Name`/`Description` (seuls les identifiants C# comme
    `ModifierId.GrandFormat` sont utilisés dans les tests).

- **« Fait les modifiers »** : finit le passage de thème sur le reste
  du catalogue (demande citée textuellement). 21 modificateurs
  supplémentaires renommés, mécanique et `Description` inchangées
  partout (sauf correction de bug notée plus bas) :
  - Collector → **Hoarder** (et son variant Lueur, "Glowing Collector"
    → **Glowing Hoarder**, pour garder la racine commune), Tricolor →
    **Triad Bloom**, Complementary → **Companion Bloom**, Color Wheel
    → **Alchemist's Wheel**, Monochrome → **Ashbound** (et "Monochrome
    Line" → **Ashbound Line**, même logique de racine partagée),
    Contrast → **Dissonant Bloom**, Open Space → **Fallow Ground**,
    Freshness → **New Growth**, Big Family → **Thriving Colony**,
    Color Switch → **Changeling Bloom**, Overcrowding → **Thicket**,
    Minimalist → **Lone Bloom**, Density → **Root Density**, Risky
    Mult → **Volatile Brew**, Enchanted Cards → **Enchanted Seeds**,
    Experience → **Seasoned Growth**, Combat Boost → **Battle Tonic**,
    Color Collection → **Chromatic Hoard**.
  - **Bug trouvé en passant** : `Polyvalence` était resté en français
    non traduit dans son propre champ `Name` (un oubli antérieur au
    pivot — tous les autres modificateurs ont un `Name` anglais même
    quand leur identifiant C# est français). Corrigé en **Hardy
    Growth**, cohérent avec le reste du thème.
  - Laissés inchangés : les noms déjà parfaitement à leur place
    (Fortress, Gardener, Cocooned, Rainbow, Sealer, Dwindling, Echo,
    Siphon, Mimic, Palindrome, Gradient, ...), les paires partageant
    une racine avec leur variant Lueur quand la renommer aurait cassé
    le lien visuel (Alternation/Glowing Alternation, Repetition/Golden
    Repetition), les libellés purement numériques/fonctionnels où la
    clarté prime (Mult +1/+2/+4, Slot 1/2/3 Loyalty, Fourth Slot), et
    Combo — terme déjà utilisé ailleurs dans le jeu pour le combo
    meter du HUD, donc volontairement pas retouché ici.
  - Vérifié : balance parenthèses/accolades OK, aucun test couplé au
    texte `Name` des 21 modificateurs renommés (recherche `grep`
    dédiée sur `Assets/Scripts/Tests`, aucun résultat).

## Ambiance par challenge (scenery + particules)

- Chaque challenge a son monde visuel (`Presentation/ChallengeAmbiance.cs`) : un décor plein écran (`Resources/Backgrounds/<Spring|Winter|Summer|Autumn|Orchard|Greenhouse>.png`, généré par `Design/Backgrounds/generate_backgrounds.py`, tons sur tons pour ne pas gêner la lecture), la teinte des pétales/feuilles/lucioles lentes du fond partagé (`AnimatedBackgroundView.ApplyTheme`) et ses propres créatures/particules (`AmbientLifeView.SetChallenge`) : Spring nuit fleurie avec papillons, Winter neige sous une aurore, Summer crépuscule brûlant (grains de lumière, abeilles), Autumn feuilles d'érable sous la lune des moissons, Orchard soirée de fruits mûrs (abeilles, grains de lumière, feuilles vertes et dorées), Greenhouse gouttes de condensation sous verre. La météo ajoute toujours ses particules par-dessus.
- Le décor est appliqué au lancement d'un run (`GameBootstrap.ApplyChallengeAmbiance`) avec un fondu enchaîné ; le menu principal garde l'ambiance d'origine.
- Cohérence des saisons : rien ne tombe hors saison. Winter n'a ni feuilles ni pétales ni lucioles (flocons doux, givre, le vent porte de la neige) ; Autumn n'a que des feuilles (le vent porte des érables) et quelques braises ; Summer garde fleurs et pollen mais ses rares feuilles sont paille ; Orchard (fruits mûrs sur les arbres) n'a plus de pétales ; Greenhouse n'a ni feuilles d'automne ni pétales (spores et plantes), moitié de lucioles. Voir `ChallengeAmbiance` (`FallingStyle`, `DecorStyle`, `FireflyFraction`, `BaseLeaves`, `WindParticle`).

- **Shop : le Casino laisse place au Workshop (packs + services)** : sur demande ("je n'aime plus le randomness du casino… plus fun pour un deck builder"), choix « mélange packs + services ». Quatre slots : 2 packs (Seed/Sprout/Fertilizer/Mastery), Compost (retire une graine, prix croissant, conservé au reroll), Forge (tile upgrade visible). `UpgradePool.Workshop`, `RunManager.Workshop.cs`, `PackChoiceView`, 6 icônes de panneau, `ShopSlot.Payload`. Non vérifié dans Unity (compilation seulement) ; 590 tests headless verts.

- **Plusieurs tile upgrades sur une même graine** : sur demande, une graine peut porter une tile upgrade par tuile (`PieceToken.Trait` + `ExtraTraits`, `Traits`, `WithAddedTrait`, `UsesCell`). Poser une upgrade choisit une tuile libre au hasard ; si toutes les tuiles de la graine ont déjà la leur, la nouvelle remplace celle de la tuile tirée. Au placement, chaque upgrade de la graine se déclenche (`RunManager.PlacePiece` boucle sur `tokenTraits`) ; les tuiles déjà posées comptaient déjà chacune leur upgrade (`CollectPersistentTraits`). Les candidates du choix de graine préfèrent les graines sans upgrade, puis celles avec une tuile libre. L'affichage (main, aperçu, tuile de survol, sac, choix) montre un badge par tuile améliorée. Tests : 593 verts ; non vérifié dans Unity.


- **Retrait de Sangsue (Sap Drain)** — demande explicite « Remove Sap drain
  joker ». Le trait de combat Joker Sangsue (enum, pool de `AddJoker`,
  `ApplySangsueDamage`, `SangsueLueurFraction`, badge, test) est supprimé : il
  reste 4 types de combat (Bombe/Range/Éclat/Précision), donc Arsenal plafonne
  à +4. Siphon ne mentionne plus Sangsue et reste inchangé.

- **Retrait des quatre fertilizers « Glow » de couleur (Poppy/Iris/Sunflower/Fern Glow)** — demande explicite : les Devotion font déjà la même chose (+Mult sur une couleur). Les `ModifierId.Eclat*` restent dans l'enum (les ids sont sauvegardés en entiers) mais ne sont plus dans le catalogue : jamais proposés, jamais comptés. Le bonus de paire Devotion+Glow disparaît ; Chromatic Hoard devient « +2 Mult par couleur dont tu as le Devotion » ; Wildcard ne compare plus que les Devotion. Les Glow de format (Seedling/Sapling/Overgrowth) et Rainbow Glow restent.

- **Écrans de choix de la boutique sur étagères (nettoyage)** : tous les choix (packs, Forge, Compost, types de graine pour Propagate/Replace/Recolor) passent par `ShelfStage` : mêmes étagères et mêmes tablettes que la boutique, pièces posées sur l'étagère avec une tuile d'air entre elles, la rangée seule sur l'étagère du haut. Survol = la pièce se soulève ; sélection = elle monte plus haut et une barre dorée s'allume (`ShelfCellFeedback`), plus de case teintée. Rien de tout cela au toucher (`pointerId >= 0`). Largeur des étagères = distance réelle mesurée entre les deux tablettes. `DraftView` (ancien écran noir) est supprimé ; `PieceBox` ne garde que le dimensionnement et la création des cases. Compost : la hausse de prix ne dure que le temps d'une visite. Seed upgrades et Sprout Pack proposent 8 graines.

- **Tile upgrades : plus de choix, sans guidage** — demande : « on récupère des upgrades sans se poser de questions », puis « je n'aime pas l'idée qu'on boost et qu'on guide le joueur ». Le Sprout Pack révèle 5 upgrades au lieu de 3 (`SproutPackChoiceCount`) ; à l'achat, la Forge propose 1 upgrade parmi 3 (celle de l'étagère + 2 autres, `ForgeChoiceCount`) avant le choix des graines. Tirage purement pondéré par rareté : aucun biais vers la build, aucune étiquette ni étoile de synergie (une première version avec tags de synergie, tirage favorisé et étoile a été écrite puis retirée). Prix inchangés (Forge 4, Sprout Pack 5).

- **Forge : l'enclume seule, les upgrades se choisissent après l'achat** — la Forge n'affiche plus l'upgrade tirée sur l'étagère (c'est un choix, pas un objet fixe). À l'achat : 3 tile upgrades tirées au hasard (`ForgeChoiceCount`), on en garde 1, puis on choisit 3 graines. Le champ `ShopSlot.Payload`/`ForForge` disparaît ; une ancienne sauvegarde dont la Forge portait une upgrade se recharge en Forge simple.

- **Venom Sprout : 1 % des PV max de TOUS les ennemis vivants (2026-11-01)**
  - Trop fort à 10 % sur l'ennemi de tête. Désormais `VenomDamagePercentOfMaxHp = 1` appliqué à chaque ennemi vivant (minimum 1 dégât). Présentation : un popup « Venom -N » par ennemi, enchaînés rapidement.

- **Mimic Sprout : nouvelle tile upgrade (Grid, Rare) (2026-11-01)**
  - Demande de l'auteur : « Mimic — copie tous les voisins orthogonaux du groupe ». Interprétation retenue : le Mimic **rejoue l'upgrade complet** (effet, pas seulement les points) de chaque voisin orthogonal appartenant au groupe marqué, comme s'il le portait sur sa propre case (`RunManager.ApplyMimicUpgrades`, avant Amplifier/Echo).
  - Jamais copiés : un autre Mimic, Amplifier, Echo et les traits de combat du Joker (pas de récursion). Les upgrades à drapeau de cellule (Golden, Tinted, Multiplier, Blast, Beacon) ne se copient pas : ils n'agissent que sur leur propre case.
  - Ajoutés en fin d'enum (`PieceTraitKind.Mimic`, `UpgradeId.MimicTile`) : ids sauvegardés. Le test de reprise de sauvegarde utilisait l'id 76 comme « inconnu » : remplacé par 200.

- **Les Jokers reviennent via le Seed Pack et le Wild Pack (2026-11-02)**
  - Constat : le seul accès aux Jokers (« Wild Seed », pool Bank du Casino) avait disparu avec le remplacement du Casino par l'Atelier : plus aucun Joker en partie normale.
  - Seed Pack : chaque graine révélée a 12 % de chances (`SeedPackWildSeedChancePercent`) d'être une Wild Seed (Joker, forme aléatoire, un trait de combat tiré, visible avant le choix).
  - Wild Pack (nouveau, Atelier, Rare, prix 6) : 3 Wild Seeds distinctes, on en garde 1. Il remplace un des deux emplacements de pack avec 12 % de chances par visite (`WildPackChancePercent`), jamais les deux. `UpgradeId.WildPack` ajouté en fin d'enum.

- **12 manches et rosters aléatoires (2026-11-03)**
  - Demande : runs trop longues (≈ 1 h à 1 h 30) et trop répétitives (mêmes ennemis, mêmes boss aux mêmes manches).
  - `RunConfig.RoundCount` passe de 15 à 12 pour tous les challenges. On coupe les 3 dernières manches de l'arc authored (les plus dures) au lieu de compresser l'arc : le simulateur (planner profondeur 2, 200 parties) donne 16,5 % de victoires coupé, contre 12 % à 15 manches et 5 % compressé. Les PV, budgets et quotas de chaque manche restent ceux de la courbe ; boss aux manches 4, 8 et 12.
  - `EncounterCatalog.RollSchedule` tire en début de run le roster de chaque manche : manche 1 toujours identique, boss tirés dans des listes (manche 4 : rosters 4, 5 ou 9 ; manche 8 : 7, 8, 10 ou 11 ; manche 12 : 12, 13 ou 14, numéros d'affichage), les autres parmi les rosters de difficulté voisine, sans répétition dans la run. Le programme est sauvegardé (ligne `roster=` du snapshot) ; une ancienne sauvegarde sans cette ligne joue l'ordre authored. Endless rejoue les rosters de l'Acte 2 (manches 9 à 12).
  - Les tests qui dépendent de l'ordre authored appellent `DebugUseAuthoredRosters()`.

- **Piggy Bank rare et chère (2026-11-04)**
  - L'étude de puissance (`docs/qa/etude-objets-2026-11-04.md`) montre Piggy Bank (+0,1 Mult par Pollen tenu) très au-dessus de tous les autres objets (+8,4 manches, 96 % de victoires pour le bot). Choix de l'auteur : le garder tel quel mais le rendre rare.
  - Prix 6 → 12 Pollen. Poids de tirage divisé par 4 (`EconomyConstants.ModifierDrawWeight`) dans le Blister et le Fertilizer Pack (≈ 5 % des runs au lieu de ≈ 20 %). Le test de prix admet 12 pour les fertilizers rares.

- **Retrait des 12 fertilizers de Pollen (2026-11-04)**
  - Rainbow Glow, Glowing Alternation, Radiant Line, Glowing Hoarder, Golden Repetition, Siphon, Pollinator, Honey, Nectar, Tithe, Rain Barrel, Granary : l'étude de puissance (`docs/qa/etude-objets-2026-11-04.md`) ne mesure aucun gain, et le Pollen est abondant (≈ 283 gagnés pour 111 dépensés). Décision de l'auteur : les enlever, les sauvegardes n'étant pas une contrainte à ce stade.
  - Retirés du catalogue, des prix, des abréviations, des icônes et du code de score (y compris le bonus de fin de manche de Rain Barrel/Granary et la conversion de Siphon). Les ids restent dans l'enum (`ModifierCatalog.IsRetired`) : une ancienne sauvegarde les saute à la reprise et une offre de boutique sauvegardée devient un emplacement vide. Le catalogue passe à 128 fertilizers. Piggy Bank, qui consomme le Pollen, reste.

- **Trois fertilizers et deux sprouts autour du Joker et des couleurs (2026-11-04)**
  - Idées de l'auteur. Fertilizers (Roguelike) : *Wild Cluster* (+0,5 Mult par Joker du groupe scoré, 6 Pollen), *Wild Reserve* (+0,1 Mult par Joker du sac, 5), *Wild Surge* (x2 Mult si le groupe scoré contient un Joker, 8). Implémentés comme fertilizers « d'état de run » (`RunManager.ApplyNewRunStateModifier`) ; un Joker déraciné par la pose compte encore.
  - Sprouts (Grid, Uncommon) : *Dominant Sprout* (la graine entière prend, pour de bon comme Chameleon, la couleur la plus présente sur le jardin) et *Heritage Sprout* (celle du sac). Égalité : la graine garde sa couleur ; rien à compter : idem. Jamais proposés pour un Joker (`GetCandidateTilesFor`) ni appliqués à un Joker. Ids ajoutés en fin d'enum (`PieceTraitKind` 101 et 102).

- **Crop Rotation, Scythe Sprout et Tally Sprout (2026-11-04)**
  - Idées de l'auteur. *Crop Rotation* (fertilizer, Formes, 6 Pollen) : +0,1 Mult cumulé à chaque pose dont la forme diffère de la précédente, dans la manche (compteur remis à zéro à chaque manche, la pose qui change la forme compte pour elle-même ; une pose de même forme n'ajoute rien et ne remet rien à zéro).
  - *Scythe Sprout* (Grid, Rare) : après le décompte, détruit tout le rang de sa tuile même s'il n'est pas plein (cases verrouillées ou gelées épargnées). Le rang compte comme une ligne cassée (`PlacementResult.ForcedLineBreaks`, ajouté au compteur de lignes de la manche) mais ne rapporte ni Pollen ni bonus de récolte. Un Mimic voisin peut le copier. Choix de conception : le rang, pas la colonne.
  - *Tally Sprout* (Grid, Uncommon) : +5 points par ligne récoltée dans la manche, y compris les lignes cassées et la récolte de la pose en cours.
  - Ids en fin d'enum : `ModifierId.CropRotation`, `PieceTraitKind.Scythe` = 103 et `Tally` = 104.

- **Scythe Sprout corrigé : rang ET colonne, avec les bonus habituels (2026-11-04)**
  - Réponses de l'auteur : Crop Rotation tel quel ; Scythe casse **le rang et la colonne** ; les lignes cassées donnent **les bonus de récolte habituels**.
  - Au lieu d'une destruction après coup, les lignes forcées passent par la vraie détection de lignes : `GridManager.SetForcedLines` les compte comme complètes dans `CheckAndClearLines` (après le décompte des groupes), donc points de récolte par case, Pollen par groupes de couleurs, multiplicateur de lignes multiples, fertilizers de récolte, soin de Leech, statistiques… s'appliquent normalement. Seule la graine plantée déclenche : un Scythe déjà sur le jardin ne rejoue pas, et un Mimic ne le copie pas. `PlacementResult.ForcedLineBreaks` est supprimé (les lignes forcées sont dans `ClearedLineCount`).

- **Fin des traits de combat du Joker (2026-11-05)**
  - Décision de l'auteur : les quatre traits de combat du Joker (Spore Burst, Long Reach, Overflow, Pruning) sont retirés ; un Joker porte désormais des tile upgrades ordinaires. Toute pose frappe l'ennemi de devant (`DamageTargetPredictor` ne prédit plus que ce cas).
  - `PieceTraitKind` : Bombe, Range, Eclat et Precision supprimés (Mimic = 100 explicite : aucun autre id ne bouge ; une ancienne sauvegarde les ignore). `PieceTrait.IsIncompatibleWithJoker` : un Joker ne reçoit pas Tinted, Chameleon, Dominant ni Heritage (il lui faudrait une vraie couleur, ou il deviendrait une graine ordinaire pour de bon) ; Forge, Sprout Pack, Seed Pack et Transplant le respectent.
  - Wild Seeds (Seed Pack 12 %, Wild Pack) : un Joker de forme aléatoire avec **une tile upgrade ordinaire** tirée comme celles d'un Seed Pack. `AddJoker` (achat « Wild Seed » de l'ancienne banque) ajoute un Joker sans upgrade.
  - Fertilizers retirés : *Battle Tonic* (RenfortJoker, +25 % de dégâts sur trait de combat) et *Arsenal* (+1 Mult par type de trait de combat), qui n'avaient plus d'objet. Ids conservés dans l'enum et dans `ModifierCatalog.IsRetired`.

- **Six Sprouts qui agissent sur les ennemis sans faire de dégâts (2026-11-06)**
  - Demande de l'auteur (liste proposée, choix 2-3-4-5-6-9). Trait ids 105 à 110, `UpgradeId` `SunbeamTile`…`CleanseTile`, tous dans le pool Grid.
  - **Sunbeam** (Uncommon) : quand il score, dégèle *toutes* les parcelles gelées. **Antidote** (Uncommon) : quand il score, soigne toutes les parcelles infectées et le fertilizer infecté (Blightmoth). Les deux recoupent Locksmith mais sont plus larges et ciblées.
  - **Lull** (Uncommon, nom changé : « Frost » prêtait à confusion avec les parcelles gelées) : à la pose, tous les ennemis vivants sautent le trick de leur *prochain* Shuffle, vol du Thief compris (`EnemyInstance.SkipNextShuffle`, consommé en fin de Shuffle ; `RunManager.LastShuffleLulled`).
  - **Dazzle** (Rare) : à la pose, tous les ennemis vivants perdent leur bouclier et leur haine de couleur/forme pour la manche (`EnemyInstance.Dazzled`). Appliqué avant les règles de haine et les dégâts de la même pose. Étendu à tous les ennemis (et pas seulement celui de devant) car les haters annulent les points quelle que soit leur position.
  - **Wilt** (Uncommon) : un tour où il score, rien ne soigne ni ne fait grossir les ennemis (un score négatif sur parcelle infectée ne soigne plus ; Leech et Reclaimer ne gagnent rien). « Tour » = la pose en cours, comme pour tous les effets « quand il score ».
  - **Cleanse** (Uncommon) : passif. À chaque Shuffle, *après* que les ennemis ont agi, chaque Cleanse sur la grille libère une parcelle verrouillée, gelée ou infectée au hasard (`RunManager.ResolveCleanseShuffle`, `LastShuffleCleansedPlots`).
  - Test fragile corrigé : `ShopBlisterSlots_NeverOffersAModifierAlreadyActive` perdait un run sur environ une graine sur six avant même ce changement (7 graines sur 40) ; le tirage change quand les pools changent, la graine est passée de 1 à 0.

- **Clone Sprout (2026-11-09)**
  - Idée de l'auteur : « faible pourcentage de créer une copie de la pièce, Rare ». Trait id 111, `CloneTile`, Rare, pool Grid.
  - À la pose, 25 % (`ScoringConstants.CloneChancePercent`, 10 % au départ) d'ajouter au Seed Bag une copie de la graine plantée, avec ses autres upgrades mais **sans Clone** (sinon les copies se multiplieraient seules). Ne joue qu'à la pose de la graine : une vieille tuile re-comptée ne relance pas le tirage (la graine d'origine n'est plus connue).
  - Interprétation : « copie de la pièce » = une graine de plus dans le sac, pas une tuile posée gratuitement sur la grille. À confirmer avec l'auteur.

- **Cinq Sprouts et trois fertilizers de plus (2026-11-09)**
  - Choix de l'auteur dans la deuxième liste de propositions. Traits 112 à 116 (`MirrorWard`, `Seedsack`, `Heirloom`, `Anchor`, `LateBloom`), fertilizers `GreenhouseLamp`, `SeedLibrary`, `TwinBloom`.
  - **Mirror Ward** (Rare) : une parcelle infectée adjacente à un Mirror Ward (déjà posé ou posé par la même pose) score normalement, ses points ne sont pas négatifs. Son bonus x2/teinte reste désactivé par l'infection.
  - **Seedsack** (Uncommon, variante de l'auteur) : si sa graine est la dernière de la main, le remplissage automatique ne déclenche pas les ennemis (ni leurs tricks de Shuffle, ni le vol du Thief, ni ne consomme un skip de Lull). Cleanse reste actif. Le Shuffle manuel n'est pas touché.
  - **Heirloom** (Rare) : si sa tuile est encore sur la grille quand la manche est gagnée, une copie simple (forme + couleur, sans upgrade) de sa graine rejoint le sac. Interprétation : ma proposition parlait d'« une graine de la main » ; j'ai préféré lier l'effet à la tuile, ce qui crée de la tension (il faut la protéger des récoltes).
  - **Anchor** (Uncommon) : sa tuile ne peut être ni recolorée, ni échangée, ni déplacée, ni brûlée (ennemis et météo : `GridManager.MovableFilledCells`). Recoupe un peu Aegis (qui libère et immunise la parcelle) mais protège la tuile et pas la parcelle.
  - **Late Bloom** (Rare, variante de l'auteur) : compteur par tuile ; à partir du 3e déclenchement, +1 Mult à chaque fois. Remis à zéro dès qu'une ligne est récoltée (n'importe laquelle) et au début de manche.
  - **Greenhouse Lamp** : +0,5 Mult par Shuffle restant, à chaque pose (0,1 était trop faible avec 3 ou 4 Shuffles).
  - **Seed Library** (« sans plafond ») : +0,5 Mult par forme différente dans le sac. Il n'y a que 8 formes et le sac de départ les contient toutes, donc c'est en pratique un +4 permanent tant qu'aucune forme ne disparaît du sac (Forge, Compost). À surveiller à l'équilibrage.
  - **Twin Bloom** (variante de l'auteur) : +1 Mult à la 2e graine de même couleur de suite, +2 à la 3e, etc., sans limite ; une autre couleur remet à zéro.

- **Progression par déblocages, Stars supprimées (2026-11-09)**
  - Décisions de l'auteur : objets (Sprouts et fertilizers) à débloquer par conditions de jeu comme Balatro, aucun achat ni hasard ; challenges débloqués en parallèle chacun avec sa condition ; niveaux de difficulté par challenge ; annonce des nouveautés sur l'écran de fin ; les **Stars sont supprimées complètement** ; **aucune migration** des anciennes sauvegardes (le jeu n'est pas sorti, `MetaStats.SaveVersion` 2, une autre version est ignorée) ; les ennemis propres à chaque challenge viendront plus tard.
  - Core : `UnlockCondition`/`UnlockMetric` (≈ 90 métriques mesurées par `RunManager.Unlocks.cs`), `UnlockCatalog` (25 Sprouts et 30 fertilizers de départ, 65 + 103 à débloquer, 5 challenges), `UnlockTracker`, `UnlockState` (texte sauvegardable), `DifficultyLevels`. Les pools de boutique, packs, Forge, Compost et Sprout Pack filtrent sur ce qui est débloqué (`RunManager.IsFertilizerAvailable/IsUpgradeAvailable`, `UpgradeSystem.Filter`). Sans état attaché (`AttachUnlocks`), tout est disponible : tests et simulateur ne changent pas.
  - **Plafond de 8 déblocages par run** : sans lui, une victoire débloquait environ la moitié du jeu d'un coup (les conditions « grande run » sont corrélées). L'excédent attend dans une file (`UnlockState.Queued`) et arrive au début des runs suivants.
  - **Seuils calibrés par simulation** : `RunSim --calibrate` mesure, pour chaque condition, la valeur atteinte par run ; chaque objet reçoit un palier (rareté ou prix) qui fixe la part de runs qui doit y arriver. Rythme mesuré avec un bot glouton et le noyau de départ seul (`--locked`) : 8 déblocages après 1 run, ~40 après 5, ~80 après 10, ~120 après 25. À régler avec de vrais joueurs.
  - Niveaux de difficulté (cumulatifs) : 2 PV ennemis +15 % ; 3 un Shuffle de moins ; 4 PV +15 % de plus et une graine de moins par manche ; 5 fertilizers +1 Pollen (`ChallengeDefinition.AtLevel`). Le niveau est sauvegardé avec la run (`RunSnapshot.Level`) et le meilleur niveau gagné par challenge dans `MetaStats.BestLevelWon`.
  - Les engagements (pledges) ne paient plus de Stars : ils sont affichés sur l'écran de fin (`RunManager.PledgesKept`).
  - **Test fragile noté** : un commit a été fait par erreur avec un test en échec (le plafond de 8 déblocages cassait `Tracker_UnlocksOnTheRightScope`) ; corrigé dans le commit suivant.

- **Ennemis propres à chaque challenge (2026-11-10)**
  - Demande de l'auteur : chaque challenge doit rencontrer des ennemis plus différents, sans verrouiller d'ennemis derrière la progression. Chaque challenge a une liste de **remplacements** (`ChallengeDefinition.EnemySwaps`, appliquée par `EncounterCatalog.GetEncounter` à tous les rosters sauf le Basic de tête, avant l'ennemi résident) : Spring inchangé ; **Winter** Poisoner→Locker, Plague→HeavyLocker, Blightmoth→Thief, Reclaimer→Leech (verrous, voleurs, glace, aucun blight) ; **Summer** Locker→Poisoner, HeavyLocker→Plague, Thief→Blightmoth, Leech→Reclaimer (blight et ennemis des fertilizers, aucun verrou) ; **Autumn** HeavyLocker→Locker, Plague→Poisoner, Thief→Blightmoth (plus doux, ennemis des fertilizers, pas de voleur) ; **Orchard** ColorHater→Reclaimer, Poisoner→Locker, Plague→HeavyLocker (avec 2 couleurs, un Color Hater annulerait la moitié de tout) ; **Greenhouse** Locker→Poisoner, HeavyLocker→Plague, Reclaimer→Blightmoth (les verrous étoufferaient 25 plots).
  - **Équilibrage par simulation** : les remplacements changeaient fortement la difficulté (Summer et Greenhouse bien plus durs, Orchard bien plus facile). Les `EnemyHpMultiplier` ont été recalés (bot glouton, 400 à 600 runs, manches franchies en moyenne comme avant) : Winter 1,85→2,6, Summer 1,7→1,4, Autumn 1,5→1,7, Orchard 3,4→4,8, Greenhouse 1,55→1,25. Ces valeurs viennent d'un bot : à reprendre avec de vrais joueurs.
  - **Bug trouvé par la simulation** : avec plusieurs Thieves (Winter en a jusqu'à trois par manche) la main pouvait être vidée par les vols ; sans Shuffle restant pour rendre les graines, la run restait bloquée (`InProgress`, aucune pose possible), un état qui existait déjà en Endless. Un Thief ne prend désormais jamais la dernière graine de la main (`RunManager.CountSeedsInHand`, test `SeveralEnragedThieves_NeverEmptyTheHand`).
  - Reste à faire : un boss de finale propre à chaque challenge (pas fait : les swaps et l'ennemi résident suffisent pour l'instant).

## 2026-11-10 — Fertilizer Upgrade : choix sur l'étagère de la boutique
- Le choix « Fertilizer Upgrade » n'a plus son overlay propre (`ModifierUpgradeChoiceView`, supprimé) : les fertilizers possédés se posent sur l'étagère de la boutique comme tous les autres choix (`ShelfChoiceView`), avec le décor, les tablettes, Confirm sous l'étagère et Skip. Tooltip = description, sous-titre « Level N → N+1 ».
- Présentation non vérifiée dans Unity (compilée par le CI seulement).

## 2026-11-10 — Fertilizers : Maturation (A)
- **Idée** : des fertilizers « en profondeur » sans copier les éditions de Balatro (foil/holo/negative) : un fertilizer **grandit** (Bourgeon → Fleur → Fruit) et se **récolte**. B (Racines : ordre et voisinage) viendra dans un second temps.
- **Règles** : un fertilizer gagne un cran à la fin de chaque manche gagnée où il a marqué au moins une fois (évènement de score rattaché à son slot). Crans : Fleur dès 2 (+0,25 d'effet), Fruit dès 3 (+0,5). À la fin de la manche suivante où il est Fruit, il est **récolté** : +8 Pollen, retour au Bourgeon, +0,10 d'effet **permanent** (cumulable **sans plafond**, décision de l'auteur), et son âge de flétrissement (Autumn) est remis à zéro. Cycle de 4 manches.
- **Chiffres** : facteur d'effet = 1 + 0,5 × (niveau − 1) + bonus de stade + 0,10 × récoltes (`FertilizerGrowth`, `RunManager.GetModifierLevelFactor`, `GridManager` via `modifierBonuses`).
- Le compteur suit le fertilizer (échange, déplacement) ; vendu/remplacé = remis à zéro. Sauvegarde : lignes `growth` et `harvests` du snapshot (tolérant à leur absence, sans changer la version).
- **Présentation** (non vérifiée dans Unity) : bande de croissance à 3 segments au pied de chaque sac, toujours visible (vert/rose/or), ligne dans l'infobulle. Le Pollen de récolte apparaît dans le résumé de manche (sources de fertilizers).
- À faire : recalibrer l'équilibre au simulateur (le bot range ses fertilizers dans l'ordre d'achat), puis B.

## 2026-11-10 — Fertilizers : Racines (B)
- **Sève** : un fertilizer Fleur donne +0,15 d'effet à son voisin de **droite**, un Fruit +0,30 (l'ordre des slots devient une chaîne, gauche → droite).
- **Résonance** : chaque voisin (gauche, droite) de la **même catégorie** donne +0,20 (jusqu'à 2 voisins, donc +0,40), sans plafond d'aucune sorte (décision de l'auteur).
- Ces bonus s'ajoutent au facteur d'effet avec le niveau, le stade et les récoltes (`RunManager.GetModifierTotalBonus`). `DebugDisableRoots` neutralise les racines pour les tests qui lisent les chiffres propres d'un fertilizer.
- Présentation (non vérifiée dans Unity) : pastille « +x » brune en haut à droite du sac, détail dans l'infobulle. Les voisins sont ceux de la liste (la grille 2×2 du panneau passe à la ligne : 2 et 3 sont voisins).
- À faire : recalibrer l'équilibre au simulateur (le bot range ses fertilizers dans l'ordre d'achat, ce qui sous-estime B).

## 2026-11-10 — Maturation : visuels des stades
- Trois médaillons (Bourgeon vert/pousse, Fleur rose/fleur, Fruit or/fruit rouge) et un halo doré, générés par `Design/Icons/generate_growth.py` (SVG dans `Design/Icons/growth`, PNG 256 px rendus avec Playwright dans `Assets/Resources/Icons/Growth`).
- Sur chaque sac : médaillon du stade en bas à gauche, bande de croissance à 3 segments à sa droite ; un Fruit a en plus un halo doré qui respire derrière le sac (`GrowthGlowPulse`, immobile en mouvement réduit). Récolte : popup « Harvest +8 » sur le sac et ligne d'état à l'ouverture de la boutique.
- Non vérifié dans Unity (compilé par le CI seulement).

## 2026-11-10 — Maturation : plus de bande, animation dans le résumé de manche
- La bande de croissance à 3 segments sous les sacs n'était pas claire : retirée. Sur le sac il reste le médaillon du stade (et le halo du Fruit).
- La progression se joue à la fin de la manche, sur le résumé : une section « Garden growth » sous les chiffres, une colonne par fertilizer (sac, médaillon du stade, 3 pastilles, libellé). Chaque colonne s'anime à tour de rôle : la pastille se remplit (+1), un changement de stade fait pivoter le médaillon (Bloom!, Fruit!), une récolte fait sauter le sac, monte « +8 » et repart en Bourgeon (Harvested!), un fertilizer qui n'a pas marqué reste grisé (Dormant). Mouvement réduit : état final affiché directement.
- Core : `RoundSummary.Growth` (liste de `GrowthStep` : avant, après, a marqué, récolté, récoltes). Non vérifié dans Unity.

## 2026-11-10 — Maturation : la boîte de gauche attend l'animation, transition d'icône
- Le panneau de gauche affichait déjà le nouveau stade (Core à jour dès la fin de manche) avant l'animation du résumé. `GameBootstrap` « retient » maintenant l'ancien état (`_growthHold`, copie de `LastGrowthSteps`) : médaillon, récoltes et pastille de sève restent ceux d'avant la manche, et chaque fertilizer passe à son nouveau stade au moment précis où le résumé le joue (`GrowthStepPlayed`), le reste à la fin ou si on passe (`GrowthFinished`). La popup « Harvest +8 » part avec la colonne qui le récolte.
- Dans le résumé, un changement de stade est une vraie transition : l'ancien médaillon rétrécit et s'efface, un anneau coloré flashe, le nouveau grossit avec dépassement (`SwapMedallion`) ; médaillon agrandi (40 px). Non vérifié dans Unity.

## 2026-11-10 — Maturation : tooltip du médaillon, carré noir du résumé
- Le médaillon de stade du résumé (haut droite du sac) a une infobulle (survol / appui) : nom du stade et progression (« Bloom (2/3) ») et la règle complète (croissance, bonus par stade, récolte). Le sac du panneau de gauche garde son infobulle habituelle, qui contient déjà la ligne de croissance.
- Correctif : un carré noir apparaissait derrière les sacs du résumé (l'alpha était écrit sur la couleur de l'image du badge, transparente par construction) ; l'atténuation « Dormant » passe par un `CanvasGroup`. Non vérifié dans Unity.

## 2026-11-10 — Équilibre après la Maturation et les Racines
- Mesure (planner profondeur 2, 400 parties, `Release`) : la Maturation, les Racines et le bot qui range ses fertilizers doublaient presque les victoires (Spring 12 → 26 %, Winter 12 → 23 %, Summer 6 → 19 %, Autumn 17 → 33 %, Orchard 9 → 17 %, Greenhouse 6 → 14 %). Le surplus vient des manches 4 et suivantes (les manches 1 à 3 sont inchangées : les fertilizers n'ont pas encore mûri).
- Réglage : un nouveau champ `ChallengeDefinition.LateHpMultiplier` multiplie les PV des ennemis dès la manche 4 (`ScoringConstants.LateHpFirstRoundIndex = 3`), au lieu d'alourdir le filtre du début avec `EnemyHpMultiplier`. Valeurs : Spring ×1,5, Winter ×1,7, Summer ×1,9, Autumn ×1,65, Orchard ×1,7, Greenhouse ×1,45.
- Vérification sur une autre graine (400 parties, avant → maintenant) : Spring 11,3 → 11,5 %, Winter 12,0 → 11,3 %, Summer 6,5 → 6,0 %, Autumn 16,8 → 17,5 %, Orchard 8,8 → 7,3 %, Greenhouse 6,0 → 6,0 %. `--check` : aucune erreur sur les 6 challenges.
- Limite : le bot range ses fertilizers au mieux pour les Racines (24 arrangements) ; un humain y arrivera plus ou moins bien. À re-régler avec de vrais joueurs.

## 2026-11-10 — Maturation : animation de récolte dans la boutique
- Quand on passe du résumé de manche à la boutique, chaque fertilizer récolté joue sa récolte sur son sac du panneau de gauche, l'un après l'autre : le sac s'écrase puis rebondit, un fruit en jaillit et monte en s'effaçant, des grains de Pollen et des petits fruits se dispersent autour, popup « Harvest +8 » (`FeedbackLayer.SpawnHarvestBurst`, `GameBootstrap.PlayShopHarvest`) et son de récolte. Tout reste sur place : rien ne vole vers le compteur de Pollen (décision de l'auteur pour les +Pollen). La popup de la colonne du résumé disparaît (le résumé garde son propre « +8 »).
- Mouvement réduit : popup, son et ligne d'état seulement. Non vérifié dans Unity.

## 2026-11-10 — Stades sur l'étagère « Fertilizer Upgrade »
- Les sacs de l'étagère de choix montrent le stade comme sur le panneau de gauche : médaillon (Bourgeon / Fleur / Fruit) en bas à gauche, halo doré qui respire pour un Fruit, et la ligne de croissance dans l'infobulle (stade, progression, récoltes). Le code du médaillon et de la ligne d'infobulle est partagé (`GrowthVisuals.AttachStage`, `GrowthVisuals.TooltipLine`). Non vérifié dans Unity.

## 2026-11-10 — Fruit mûr sur l'étagère de choix
- Sur l'étagère « Fertilizer Upgrade », un sac au stade Fruit (récolté à la fin de la prochaine manche) respire doucement (léger écrasement) et laisse monter de temps en temps un petit fruit et quelques grains de Pollen (`RipeFruitLoop`, `FeedbackLayer.SpawnRipePuff`). Aucune récolte réelle n'a lieu sur l'étagère : c'est un signal « mûr ». Mouvement réduit : immobile. Non vérifié dans Unity.

## 2026-11-10 — Racines : visuels
- Deux nouvelles icônes (`Design/Icons/generate_growth.py` → `Assets/Resources/Icons/Growth/Roots_Sap.png`, `Roots_Resonance.png`) : une goutte + flèche (sève) et deux anneaux liés (résonance).
- Dans le panneau des fertilizers, une pastille est posée à l'endroit où les Racines agissent, dans l'espace entre deux sacs voisins (`ModifierPanelView.BuildRootLinks`) : goutte-flèche teintée par le stade du donneur (rose pour une Fleur, or pour un Fruit) quand celui de gauche nourrit celui de droite, anneaux liés quand les deux sont de la même catégorie ; les deux sur la même paire sont superposées verticalement. Elles respirent doucement (`GrowthGlowPulse`, immobiles en mouvement réduit). Survol ou appui : infobulle qui dit qui donne quoi et de combien. La pastille « +x » reste sur le sac receveur.
- Les voisins sont ceux de la liste : dans la grille 2×2, la liaison entre le 2e et le 3e sac se place au centre de la grille. Non vérifié dans Unity.

## 2026-11-10 — Racines : visuels dans le résumé de manche
- Entre deux colonnes voisines de « Garden growth », les mêmes pastilles que sur le panneau : anneaux liés (résonance, toujours là quand les deux sont de la même catégorie) et goutte-flèche (sève), visible tant que le fertilizer de gauche est une Fleur ou un Fruit, teintée par son stade. Quand une colonne change de stade, sa pastille de sève apparaît, change de teinte et rebondit en même temps que le médaillon ; à la récolte elle disparaît. Infobulle sur chaque pastille. Non vérifié dans Unity.

## 2026-11-10 — Racines : la pastille suit les sacs
- Sur une capture, la pastille de sève apparaissait bien trop bas (placée une fois, en coordonnées du monde, avant que la mise en page du panneau ne se stabilise). Elle suit maintenant le milieu des deux sacs à chaque image (`RootLinkFollower`), ce qui tient aussi après un échange de sacs. Non vérifié dans Unity.

## 2026-11-10 — Tooltip de la croissance séparé de celui du fertilizer
- L'infobulle d'un fertilizer ne parle plus de sa croissance. Le médaillon de stade (Bourgeon / Fleur / Fruit) a sa propre infobulle : « Fruit (3/3) », la progression et les récoltes, puis la règle complète. Même chose sur le panneau de gauche et sur l'étagère « Fertilizer Upgrade » (`GrowthVisuals.AttachStage`), le résumé de manche l'avait déjà. Le médaillon reçoit le survol / l'appui ; l'appui long et le glisser qu'il ne traite pas remontent au sac (tap-échange et glisser-déposer inchangés). Non vérifié dans Unity.

## 2026-11-10 — Écran de choix : « Continue saved run » en bouton principal
- Quand une partie est sauvegardée, « Continue saved run » devient le bouton principal : grand, doré (comme Play), il se gonfle doucement (`AttentionPulse`, immobile en mouvement réduit). Le bouton de la carte passe en vert, plus petit, « New run » (et garde la confirmation « Replace save? »). Sans sauvegarde, rien ne change : Play garde la place principale.
- La description d'un challenge se réduit pour tenir dans sa boîte (elle recouvrait la ligne des engagements). Non vérifié dans Unity.

## 2026-11-11 — Tooltip des Racines séparé de celui du fertilizer
- L'infobulle d'un fertilizer ne contient plus les lignes « Roots : +x » (sève, résonance). La pastille brune « +x » en haut à droite du sac a la sienne : « Roots +0.3 », avec la part de la sève de gauche et celle de la résonance. Même principe que pour le médaillon de croissance : le survol / l'appui est pris par la pastille, le reste remonte au sac. Non vérifié dans Unity.

## 2026-11-11 — Le tooltip de croissance et celui des Racines apparaissent enfin
- Cause : `ModifierBadgeView` (le sac) réaffiche son infobulle à chaque image tant que le pointeur est dessus, et le pointeur sur le médaillon / la pastille compte comme étant encore sur le sac ; en plus Unity envoie l'« enter » à l'élément le plus profond d'abord, puis à ses parents, qui écrasaient donc celui de l'enfant. Correctif : `HoverTooltip.Active` (l'élément dont l'infobulle est affichée) ; le sac et la cellule de l'étagère s'effacent tant qu'un de leurs enfants la possède, et la reprennent quand le pointeur quitte l'enfant. Non vérifié dans Unity.

## 2026-11-11 — Tooltips de croissance et de Racines plus courts
- Croissance : titre « Fruit 3/3 », puis une ou deux lignes courtes (Bourgeon : « Grows each round it scores. » ; Fleur : « +0.25 effect. Fruit after one more round it scores. » ; Fruit : « +0.5 effect. Harvested at the end of the round: +8 Pollen. ») et, s'il y en a, « Harvested x2: +0.2 for good. ». La règle complète a disparu des infobulles. Racines : « Sap from the left: +0.3 » et « Same kind next to it x2: +0.4 », sans phrase d'introduction. Non vérifié dans Unity.

## 2026-11-11 — Tooltips : la croissance et les Racines disent de quoi elles parlent
- « +0.5 effect » ne disait pas en quoi. Les bonus sont maintenant en pourcentage de l'effet du fertilizer, dans son unité et sa couleur : « +50% Mult » (rouge), « +50% pts » (bleu), « +50% Pollen » (or). L'unité est lue dans la description du fertilizer (`DescriptionTextFormatter.EffectUnitOf` : une seule unité nommée, sinon « effect » en texte simple). Valable pour le médaillon de croissance, la pastille de Racines (« +30% ») et ses infobulles, les pastilles de liaison (la sève s'exprime dans l'unité du fertilizer qui la reçoit, la résonance en « effect » car les deux voisins peuvent compter autrement). Non vérifié dans Unity.

## 2026-11-11 — Écran de choix : deux défauts vus sur capture
- « Continue saved run » passait sur deux lignes dans le bouton doré : police 22 (réduite à l'ajustement automatique si besoin, 14 minimum), bouton de la largeur de la carte.
- La description d'un challenge recouvrait encore la ligne des engagements (l'ajustement de la police ne servait à rien : la boîte débordait sur la ligne). La carte passe de 480 à 520 de haut (`UITweaks.challengeCardHeight`, valeur par défaut et asset) et la boîte de description à 84, ce qui laisse 16 de marge sous elle. Non vérifié dans Unity.

## 2026-11-11 — Engagements : ON / OFF visible d'un coup d'œil
- Les puces d'engagement (No shuffle, No reroll, Lean bag, Minimalist) ne montraient pas leur état (une simple teinte, invisible sur le vert). Chaque puce a maintenant un interrupteur à gauche (piste + bouton qui glisse : sombre et à gauche = OFF, vert et à droite = ON) et change de corps : doré quand elle est active, bois quand elle ne l'est pas. Le libellé se réduit pour tenir à côté de l'interrupteur. Non vérifié dans Unity.

## 2026-11-11 — Engagements : l'interrupteur remplacé par une coche
- L'interrupteur (piste + bouton) était laid à l'écran. Remplacé par un état plus simple : une puce active est dorée avec un petit badge vert à coche (dessinée avec deux barres, sans glyphe) dans son coin ; une puce inactive garde son corps vert d'origine, assombri, avec un libellé estompé. Le libellé reprend toute la largeur de la puce. Non vérifié dans Unity.

## 2026-11-12 — Faux 3D (option A) : première passe
- Pistes étudiées pour la 3D : (A) faux 3D en 2D, (B) 3D réelle hybride, (C) jeu entièrement 3D. On commence par A ; B ne viendra qu'après un essai mesuré sur iPad (WebGL : mémoire, appels de rendu, modèles à produire pour les formes, couleurs et plus de cent fertilizers).
- **Tuiles et pièces** (`Design/Tiles/generate_tiles.py`, rendu avec Playwright, copies 128 px dans `Assets/Resources/Tiles`) : chaque tuile devient un bloc vu d'un peu au-dessus : face avant plus sombre (l'épaisseur), face du dessus biseautée avec un liseré clair en haut à gauche, terre en creux avec une ombre intérieure. L'emblème est inchangé (remonté de 4 px). Valable pour les parcelles (Empty, Golden, Frozen, Bonus) comme pour les pièces (une couleur par fleur, Joker).
- **Sacs de fertilizers et panneaux d'upgrades** : une ombre portée douce sous l'icône (`UIFactory.AddDropShadow`, composant `Shadow` à décalage vers le bas), sur le sac du panneau et de l'étagère, sur le panneau d'upgrade de la carte et celui des étagères. Aucun asset modifié.
- Non vérifié dans Unity : seule une planche des PNG a été regardée. À contrôler sur capture : la lèvre du bas des tuiles dans la grille (espacement, lecture des lignes), et l'ombre des icônes.

## 2026-11-12 — Faux 3D dans la boutique
- Étagères (`ShelfArt.Decorate`, partagé par la boutique et les étagères de choix) : un plateau vu d'un peu au-dessus : surface du dessus (14 de profondeur, derrière les objets), arête arrière sombre, liseré clair sur l'arête avant, bande sombre en dessous et ombre portée sur le mur en trois paliers. Les objets (sacs, panneaux, caisses, pot, enclume) ont une ombre de contact elliptique sur le bois (`ShelfArt.AddContactShadow`, la texture du halo doré teintée de noir).
- Cartes (panneau des fertilizers, « Coming up », plaques « Blister » / « Workshop », compteur de Pollen, carte de météo) : ombre portée vers le bas (`UIFactory.AddDropShadow`). L'auvent jette une ombre douce sur le mur du fond (trois bandes noires translucides).
- Non vérifié dans Unity : à juger sur capture (intensité des ombres, profondeur des étagères).

## 2026-11-12 — Faux 3D : les boutons
- Tout bouton construit par `UIFactory.FinishButton` reçoit `ButtonDepth` : une copie sombre du corps décalée de 4 vers le bas (l'épaisseur) et une ombre douce plus bas, par deux effets `Shadow` sur son image (aucun asset). À l'appui, le bouton descend de 2,5 et l'épaisseur se réduit à 1,5 (il s'enfonce sur sa base), au relâchement ou à la sortie du doigt il remonte. Un bouton désactivé ne s'enfonce pas ; les images transparentes n'ont pas d'ombre. Non vérifié dans Unity : épaisseur à juger sur petits boutons (flèches, niveaux, engagements), et si un bouton placé par une mise en page bouge mal à l'appui.

## 2026-11-12 — Tous les boutons deviennent des parcelles rectangulaires
- Nouvelle famille de corps de bouton (`Design/Buttons/generate_plot_buttons.py` → `Assets/Resources/Buttons/Plot/Plot{Green,Gold,Blue,Red,Wood}.png`, 9-slice 384×160, bordure 36, ppu 400) : un rectangle à coins arrondis, un lit coloré avec liseré clair, une terre sombre en creux où se pose le texte, comme les tuiles. `UISprites.Garden(nom)` renvoie désormais ces corps (les anciennes pilules en repli) : tous les boutons qui en dépendent changent sans qu'on les touche. L'épaisseur et l'enfoncement de `ButtonDepth` restent.
- Le texte est coloré dans la teinte claire de son lit (vert → vert tendre, or → jaune, bleu → bleu clair, rouge → corail, bois → crème), réduit automatiquement s'il ne tient pas (10 minimum). Quelques petites fleurs (4 PNG de 64 px : rouge, bleue, jaune, blanche) poussent de part et d'autre du texte (`PlotButtonDecor`), seulement sur un bouton assez large (≥ 150 × 36) ; elles restent derrière le texte et le libellé garde ses marges.
- Les boutons « couleur unie » (`CreateButton(…, Color, …)` : onglets de la Collection, « Unlock all (dev) ») passent aussi par la parcelle de bois. Les boutons illustrés du menu principal (`ButtonArt`) gardent leur dessin. Les puces d'engagement et le bouton Play/New run prennent la couleur de texte de leur état.
- Non vérifié dans Unity : lisibilité du texte sur la terre sombre, taille des fleurs, boutons étroits (flèches, niveaux), onglets de la Collection (leur teinte d'état se multiplie maintenant sur la parcelle).

## 2026-11-12 — Les boutons illustrés deviennent des parcelles aussi
- Les boutons « ronds » (Seed bag, Menu, Next round, Play, Settings, Exit, Close, Confirm, OK, Got it, Rules, Collection, New run…) portaient une illustration complète (corps en pilule, lettrage du titre, plantes) choisie d'après leur libellé (`ButtonArt.Find`). Ils passent maintenant par la parcelle rectangulaire comme tous les autres : `ButtonArt.UseIllustratedButtons = false` (le code et les images restent en place, on peut les rallumer). Ils prennent donc le texte coloré et les petites fleurs ; la taille du texte vient de la police demandée par l'appelant. Non vérifié dans Unity : le menu principal (grands boutons, plantes de l'illustration en moins) et les boutons de la boutique et de la main.

## 2026-11-12 — Écran de choix : carte plus large pour les boutons parcelles
- « No shuffle » passait sur deux lignes (les fleurs mangent 32 de marge de chaque côté du texte). La carte passe de 380 à 460 de large (`UITweaks.challengeCardWidth`, défaut et asset), les puces d'engagement de 170 à 210 : le texte d'une puce dispose d'environ 146 de large. Le bouton principal et « New run » suivent la largeur de la carte. Non vérifié dans Unity (flèches et boutons de niveau se recalent sur la nouvelle largeur).

## 2026-11-12 — Onglets de la Collection et textes forcés en blanc
- Capture : les onglets de la Collection étaient illisibles (texte sombre sur la terre sombre de la parcelle) et le premier passait sur deux lignes. Le texte d'un onglet prend maintenant la couleur de son état (or sur le corps doré pour l'onglet choisi, crème sur le bois pour les autres), les onglets passent de 260 à 310 de large (écart 320) et ne se teintent plus (le corps change : doré / bois). Les boutons « Show deck », « Menu » (colonne de gauche) et « Shuffle » ne forcent plus leur texte en blanc : ils gardent la couleur de leur parcelle. Non vérifié dans Unity.

## 2026-11-12 — Emplacements de la main et boîte des fertilizers : parcelles de bois ; Shuffle
- Les trois emplacements de la main (crème) et le panneau des fertilizers (crème) détonnaient à côté des tuiles et des boutons sombres. Ils prennent le corps « parcelle de bois » des boutons (lit de bois, terre sombre, `UISprites.Garden("Wood")`). L'état d'un emplacement se lit sur son lit : bois (repos, un peu plus clair au survol), or (sélectionné), rouge (verrouillé par le boss) ; son contour épais ajouté en plus disparaît (le sprite a le sien). Le texte d'aide du panneau vide passe en crème. « Coming up » et les autres cartes crème ne sont pas touchés.
- Le bouton Shuffle : le texte passait sur deux lignes et recouvrait l'icône (les marges des fleurs). `PlotButtonDecor.Suppress` retire les fleurs de ce bouton ; le libellé « SHUFFLE 10 » (une seule espace, police 20, sans retour à la ligne) occupe la place à droite de l'icône (52 à gauche, 12 à droite). Non vérifié dans Unity.

## 2026-11-12 — Terre plus claire pour les emplacements et la boîte des fertilizers
- La terre sombre des parcelles de bois (#3a2a1c) était trop sombre pour les emplacements de la main et le panneau des fertilizers. Trois variantes à terre plus claire dans `generate_plot_buttons.py` : `PlotWoodLight` (#8a6a47, repos et panneau), `PlotGoldLight` (#a8842f, emplacement sélectionné), `PlotRedLight` (#a65048, verrouillé). Les boutons gardent leur terre sombre (le texte coloré y reste lisible). Le texte du panneau vide repasse en brun foncé. Non vérifié dans Unity.

## 2026-11-12 — Carte de score et carte de météo de la colonne de gauche en parcelles
- La boîte du haut (manche, total, pastilles de points et de Mult) prend le même lit de bois à terre claire que la boîte des fertilizers (`PlotWoodLight`) ; la carte de météo aussi, mais son lit suit la météo (bois pour un ciel dégagé, rouge pour une météo dure, vert pour les autres : `PlotRedLight`, nouvelle `PlotGreenLight`, au lieu de la teinte sur crème) et son texte passe en crème (nom, effet). Le contour épais ajouté à la carte de météo disparaît (le sprite a le sien). La rangée de météo de « Coming up » (boutique) reste crème. Non vérifié dans Unity : lisibilité du texte coloré (Mult rouge, points bleus) sur la terre claire.

## 2026-11-12 — Terre beige pour les boîtes claires
- Encore plus clair, « presque un beige » : la terre des variantes claires passe à un beige (`PlotWoodLight` #d9c3a0, `PlotGoldLight` #ecd9a0, `PlotRedLight` #e3b4ab, `PlotGreenLight` #c5d9ab) ; le lit coloré les distingue toujours. Le texte de la carte de météo repasse en sombre (comme sur le crème), celui du panneau vide aussi. Les boutons gardent leur terre sombre. Non vérifié dans Unity.

## 2026-11-12 — Colonne des graines : plus de panneau « Seeds », emplacements plus grands
- Le panneau « Seeds » en haut de la colonne disparaît : sa hauteur (58) retourne aux emplacements, qui gagnent environ 15 chacun (une marge de 14 reste en haut). Le budget de taille d'une pièce dans un emplacement passe de « hauteur − 10 » à « hauteur − 24 » pour qu'elle reste dans la terre (la pièce en croix de 4 tuiles débordait sur le lit). Non vérifié dans Unity : à juger sur capture avec 3 et 4 emplacements.

## 2026-11-12 — Icône de météo sans cadre
- Le cadre sombre à contour épais autour de l'icône de météo disparaît (carte de la colonne de gauche et rangée de « Coming up » en boutique) : le cadre reste, invisible, comme élément qui pulse quand l'effet de la météo se déclenche, et l'icône (qui a déjà son propre carré arrondi) occupe toute sa place. Non vérifié dans Unity.

## 2026-11-12 — Icône de météo un peu plus petite
- Carte de la colonne de gauche : 64 → 54 (décalée de 12 du bord, textes à 76) ; rangée de « Coming up » : 56 → 48 (décalée de 10, textes à 66). Non vérifié dans Unity.

## 2026-11-12 — Compteur de graines restantes en parcelle
- La boîte « 30 / 30 » (fond sombre, texte blanc) ne s'accordait pas avec les emplacements au-dessus : elle prend le même lit de bois à terre beige (`PlotWoodLight`), le chiffre est en sombre (plus de contour clair), la piste de la barre est brun foncé et rentre dans la terre (marges recalées, barre de 16). La barre reste verte, rouge quand il reste peu de graines. Non vérifié dans Unity.

## 2026-11-12 — Numéros des emplacements et des fertilizers
- Les numéros (carrés menthe, texte sombre) détonnaient. Remplacés par un badge rond : lit doré, terre sombre, chiffre en lettrage doré, avec une petite ombre (`NumberBadge`, sprite `Buttons/Plot/SlotBadge.png` généré par `generate_plot_buttons.py`) : même recette que les boutons parcelles. Valable pour les trois emplacements de la main (30, coin haut gauche) et pour l'index des fertilizers du panneau (30, coin haut gauche du sac). Non vérifié dans Unity (seul le PNG a été vu).

## 2026-11-12 — Compteur de graines : lit vert
- La boîte « 30 / 30 » avait le même lit de bois que les emplacements au-dessus et se confondait avec eux : son lit passe au vert (`PlotGreenLight`, terre vert pâle), le chiffre reste sombre, la piste de la barre brun foncé. Non vérifié dans Unity.

## 2026-11-12 — Compteur de graines : trois états
- La boîte « 30 / 30 » (et sa barre) a trois versions selon la part de graines restantes : plus de 66 % : lit vert ; entre 33 % et 66 % : lit jaune (`PlotGoldLight`) ; moins de 33 % : lit rouge (`PlotRedLight`). La barre suit (vert, jaune, rouge). La respiration du chiffre reste réservée au dernier cinquième (≤ 20 %). Non vérifié dans Unity.

## 2026-11-12 — Boîte de Pollen en parcelle dorée
- La boîte de Pollen en haut à gauche (fond sombre, grand chiffre doré) prend le même traitement que les boîtes de la colonne de gauche : lit doré, terre or pâle (`PlotGoldLight`), chiffre en brun foncé (de l'or sur de l'or ne se lisait pas), contour épais retiré (le sprite a le sien), ombre portée gardée. Les effets de Pollen (halo, éclats, popups) restent ceux d'avant. Non vérifié dans Unity : les marges (26/32/12/12) tiennent peut-être mal avec le lit de bois (9 de chaque côté), et le halo doré a moins de contraste sur la terre claire.

## 2026-11-12 — Boîte « Coming up » en parcelle ; bouton « To the shop »
- La boîte « Coming up » (boutique) devient une parcelle à lit bleu et terre bleu pâle (`PlotBlueLight`, nouvelle variante) : le bleu dit « ce qui vient ». Sa rangée de météo prend, comme la carte de la colonne de gauche, le lit de la météo (`HudView.WeatherPlot` : bois, rouge, vert) et perd son contour épais. Le panneau de bois « Coming up » et les icônes d'ennemis restent.
- Sur le résumé de manche, « To the shop » passait sur deux lignes (police 24 × 1,5 dans 260 de large avec les marges des fleurs) : bouton de 340 et police 20. Non vérifié dans Unity.

## 2026-11-12 — Titres des boîtes et des étagères : plaques parcelles
- Les panneaux de bois suspendus (cordes, clous, liseré) de « Fertilizers » et « Coming up », et les plaques « Blister » / « Workshop », paraissaient datés à côté des parcelles. `ShopSign` fabrique maintenant des plaques-parcelles (`BuildPlaque`) : lit coloré autour d'une terre sombre, titre dans la teinte claire du lit, une petite fleur de chaque côté, ombre portée, non interactives. Fertilizers et les étagères : lit de bois (texte crème) ; Coming up : lit bleu (texte bleu clair, comme sa boîte). La plaque s'étire avec la largeur de sa boîte (avant : largeur figée au moment de la construction). Hauteur des plaques d'étagère 36 → 42. Non vérifié dans Unity.

## 2026-11-12 — « Coming up » : la météo sans carte, texte coloré lisible sur fond clair
- La carte de météo à l'intérieur de la boîte « Coming up » (une boîte dans une boîte) disparaît : l'icône, le nom et l'effet de la météo se posent directement sur la terre bleu pâle, séparés des ennemis par un trait fin (bleu foncé translucide).
- Le « +2 Pollen » jaune ne se lisait pas sur du vert pâle (ni sur du clair en général) : `DescriptionTextFormatter.ColorizeOnLight` utilise des teintes plus profondes (Pollen #A8680A, Mult #C03028, points #2C78AE) ; employé pour la description de la météo de « Coming up » et de la carte de la colonne de gauche (terre beige). Non vérifié dans Unity.

## 2026-11-12 — « Pollen » est l'icône de Pollen dans les effets de météo
- Dans la description d'une météo (carte de la colonne de gauche et « Coming up »), le mot « Pollen » est remplacé par l'icône de Pollen. Le `Text` classique d'uGUI ne sait pas dessiner d'image dans une ligne : `InlineIconLabel` remplace le mot par quatre espaces insécables et place l'icône là où le générateur de texte dit que ces espaces sont tombés (position et hauteur de ligne lues après la mise en page du cadre, recalculées si la taille du texte change). Si le générateur ne rend pas ce qu'on attend, le mot revient tel quel (jamais de trou dans le texte). Seules les descriptions de météo y passent pour l'instant. Non vérifié dans Unity : le calage de l'icône (position, taille) n'a jamais tourné.

## 2026-11-12 — Icône de Pollen en ligne : correction du calage
- Sur capture, le blanc de l'icône de Pollen restait vide : j'avais ajouté au calcul un point de référence (coin du cadre) qui n'existe pas pour ce générateur de texte : `Text` le configure avec le pivot du rectangle comme origine, ses coordonnées sont donc déjà locales une fois mises à l'échelle (`InlineIconLabel`). L'icône était posée hors du texte. Non vérifié dans Unity.

## 2026-11-12 — Icône de Pollen en ligne : bon caractère
- Sur capture, l'icône apparaissait avant « +2 » au lieu de se poser sur le blanc qui le suit : le tableau des caractères du générateur compte aussi les balises de texte enrichi (chaque balise est une entrée, à l'abscisse courante), alors que je l'indexais sans les balises. `InlineIconLabel` calcule maintenant les deux indices (avec et sans balises) et choisit selon la longueur du tableau (`characters.Count ≥ longueur du texte`). Non vérifié dans Unity.

## 2026-11-12 — Icône de Pollen en ligne 50 % plus grosse
- Taille de l'icône : 0,9 → 1,35 de la hauteur de ligne ; le blanc qu'elle occupe passe de quatre à six espaces insécables pour que le texte ne la touche pas. Non vérifié dans Unity.

## 2026-11-12 — « Pollen » devient l'icône dans les autres textes
- `InlineIconLabel` (déjà employé pour les effets de météo) est appliqué à l'étiquette de description de **toutes les infobulles** (`TooltipView` : fertilizers, sprouts, traits, tuiles, météo, croissance…), à la description des **cartes d'upgrade** (`UpgradeCardFactory`) et à celle des **cartes de fertilizer** (`ModifierCardFactory`). Une infobulle réaffiche son texte à chaque image tant qu'elle est survolée : `InlineIconLabel.Set` ne fait rien quand le texte n'a pas changé, pour que l'icône ne clignote pas. Pas appliqué : les textes courts de la boutique (prix), les puces « +Pollen » des popups (déjà une icône), le tutoriel. Non vérifié dans Unity : une infobulle calcule sa hauteur avec les blancs (six espaces insécables) à la place du mot.

## 2026-11-12 — Faux 3D : les ennemis
- Les portraits d'ennemis (`Assets/Resources/Enemies/*.png`, 17 fichiers dont Thief enragé) deviennent des blocs vus d'un peu au-dessus : `Design/Enemies/add_depth.py` enveloppe chaque SVG (écrit par `generate_enemies.py`, à lancer avant) dans une face avant plus sombre (l'épaisseur) sous la plaque réduite à 94 %, avec un liseré clair en haut à gauche ; rendu Playwright en 256 px. Une ombre portée douce (`UIFactory.AddDropShadow`) les pose sur le plateau, dans la bande d'ennemis du haut et dans « Coming up ». Seul le dessin de la plaque change, les créatures ne bougent pas. Non vérifié dans Unity (seule une planche de quatre portraits a été vue) : la hauteur de la lèvre peut faire paraître l'icône plus petite et décaler la barre de PV qui est dessous.

## 2026-11-12 — Faux 3D : upgrades, traits, boucliers
- `Design/extrude.py` refait 304 PNG avec une extrusion : l'icône rétrécit à 93 % et une copie assombrie de sa propre silhouette est empilée en six couches plus bas (5,5 % de la hauteur), ce qui donne une épaisseur à n'importe quel contour. Sources : les SVG de `Design/Icons/{traits,glyphs,upgrades}` et `Design/UI` ; sorties : `Assets/Resources/Icons/Traits` (badges de sprout sur les tuiles, 90), `UpgradeGlyphs` (carrés de sprout en boutique, 106), `Upgrades` (panneaux sur pieu, 106), `Shield.png` et `ShieldShard.png`. Les `.meta` ne changent pas. À relancer après `generate_traits.py`, `generate_icons.py` ou `generate_shield.py`.
- Les « boss » n'ont pas d'art propre : ce sont des ennemis comme les autres (les portraits, déjà en blocs) dont la manche porte un effet (cellules verrouillées, emplacement bloqué, couleur maudite) annoncé par une ligne d'état ; rien de plus à habiller. Non vérifié dans Unity (une planche de cinq icônes a été vue).

## 2026-11-12 — Plaques d'étagère : plus haut pour libérer les prix
- Sur capture, le libellé « FULL (4) » (prix) du sac central passait sous la plaque « Blister » : la plaque était passée de 36 à 42 de haut et son bord bas descendait de 6 de plus sur la rangée. Les plaques (Blister et Workshop) sont relevées de 16 (`PlaqueLift` 20 → 36). Non vérifié dans Unity : l'espace entre la plaque et la ligne « Every purchase makes the other prices rise… » est de l'ordre de 30.

## 2026-11-12 — Effet de météo trop long : le texte se réduit enfin
- Capture « Golden Hour » : la description (quatre lignes) sortait de la carte. Le texte de l'effet demandait une taille automatique (9 à 13) mais son débordement vertical était réglé sur « overflow » (`UIFactory.CreateText`), et dans ce cas l'ajustement ne réduit rien. Le débordement vertical de l'étiquette d'effet est mis sur `Truncate` (carte de la colonne de gauche et rangée de « Coming up ») : le texte rétrécit jusqu'à 9 pour tenir. Les autres étiquettes à taille automatique créées par `CreateText` ont peut-être le même défaut ; je ne les ai pas toutes revues. Non vérifié dans Unity.

## 2026-11-12 — Descriptions de météo raccourcies
- Golden Hour : « 2 empty plots turn golden for the round. » (la reprise de l'or à chaque récolte est implicite). Les autres descriptions sont raccourcies pour tenir dans la carte de météo sans réduire la police : phrases d'ambiance à quatre ou cinq mots (« The sprinklers come on. », « The cat got in again. »…) et mécaniques resserrées (Wind : « A free Shuffle at the start of the round. » ; Frost : « … start frozen. Harvest their line to break the ice. » ; Heatwave : « Each Shuffle burns away one planted tile (no points). » ; Hurricane : « Every N seeds, the storm moves M planted tiles. »). Les règles n'ont pas changé.

## 2026-11-12 — « Coming up » : de l'air entre les ennemis et le trait de séparation
- Capture (4 ennemis sur deux rangées) : la lèvre et l'ombre de la deuxième rangée touchaient le trait qui sépare la météo. La place réservée sous la dernière rangée passe de 6 à 20 (`UpcomingBox…`, calcul de la hauteur disponible) ; les icônes rétrécissent un peu quand il y a deux rangées. Non vérifié dans Unity.

## 2026-11-12 — Reroll : la monnaie en icône
- Le bouton « Reroll (5) » devient « Reroll [icône de Pollen] 5 » : la clé de texte est « Reroll Pollen {0} » et `InlineIconLabel` remplace le mot par l'icône. Non vérifié dans Unity (étiquette centrée dans un bouton à texte automatique, calage de l'icône pas encore vu sur ce cas).

## 2026-11-12 — Écran « Your Seed Bag » au nouveau style
- Le fond bleu uni devient le mur de planches de la boutique (`StallBackdrop`), le titre une plaque-parcelle de bois (`ShopSign.BuildPlaque`), le compteur de graines en crème. Chaque carte de forme passe de crème à bandeau de couleur à une parcelle dont le lit prend la couleur de la fleur (rouge pour Poppy, bleu pour Iris, or pour Sunflower, vert pour Fern, bois pour le Joker : `PlotRedLight`, `BlueLight`, `GoldLight`, `GreenLight`, `WoodLight`) avec une ombre portée ; l'aperçu de la pièce et les lignes « Lv. » et « x N » sont recalés dans la terre (9 de bois autour). Les titres de section gardent la couleur de leur fleur. Non vérifié dans Unity : lisibilité des titres de section sur les planches, taille des pièces dans des cartes plus étroites de 9 de chaque côté.

## 2026-11-12 — Reroll : l'icône après le prix
- « Reroll [icône] 5 » devient « Reroll 5 [icône] » (clé de texte « Reroll {0} Pollen »), comme les autres prix de la boutique. L'icône de Pollen se pose bien dans une étiquette centrée de bouton (capture). Non vérifié dans Unity pour la nouvelle place.

## 2026-11-12 — Écrans de victoire et de défaite au nouveau style
- Fond : le mur de planches de la boutique (opaque, plus le jardin assombri derrière), une grande parcelle de bois comme carte (ombre portée, plus de contour épais), les records sur une parcelle à terre beige, et le résultat sur une plaque dont le lit dit comment ça s'est passé : vert pour la victoire, rouge pour la défaite, le titre dans la teinte claire du lit (`EndScreenView.SetBanner`). Les boutons « New Run » et « Keep Growing » étaient déjà des parcelles. Non vérifié dans Unity : le texte clair de la carte (sous-titre, ligne de fertilizer, records cumulés) sur la terre sombre, et la bulle de Sprig en bas à gauche sur les planches.

## 2026-11-12 — Étiquette de prix : même hauteur avec ou sans icône
- Capture : « Full (4) » (sac central) était plus haut que les prix voisins. L'étiquette de prix se pose sur son bord bas et se dimensionne sur son contenu : sans icône de Pollen elle est plus courte, donc son texte monte. `LayoutElement.minHeight` = taille de l'icône + 4 sur l'étiquette : même hauteur pour tous (« Full », « Sold », prix). Non vérifié dans Unity.

## 2026-11-12 — Étiquette de prix : hauteur fixe (deuxième tentative)
- Le `minHeight` ajouté plus tôt n'a pas aligné « Full (4) » (capture : toujours ~18 plus haut). L'étiquette a maintenant une hauteur fixe (max(police × 1,35 ; icône) + 6) : plus de hauteur verticale pilotée par le contenu (`verticalFit` libre), `childForceExpandHeight` : le texte et l'icône sont centrés dans la même hauteur pour tous les prix, « Full » et « Sold » compris. La cause exacte du décalage n'a pas été reproduite (Unity ne tourne pas ici). Non vérifié dans Unity.

## 2026-11-12 — Étiquette de prix : plus de retour à la ligne
- Hypothèse la plus probable du décalage : « Full (4) » passait sur deux lignes (le `Text` des étiquettes était en `Wrap`) et l'étiquette, ancrée par son bord bas, montait. Le texte est maintenant en `Overflow` horizontal, sans retour à la ligne. Non vérifié dans Unity.

## 2026-11-12 — Menu : tout ancré depuis le haut
- Les curseurs étaient ancrés en haut et les boutons en bas : sur l'écran du shop, « How to play » chevauchait le curseur SFX et les deux boutons de réglage se chevauchaient. Tout est maintenant ancré en haut, en colonne (curseurs −140/−206/−272, How to play −330, réglages −400, Save & quit −470, Abandon −540, Reset −610 ; sans run : Reset −470), Resume reste en bas. Non vérifié dans Unity.

## 2026-11-12 — Menu : bouton « Back », Menu du shop recouvert
- Le menu passe au-dessus du bouton Menu du shop (tri 110 > 100), qui restait visible à côté ; « Resume » devient « Back ». Colonne resserrée (pas de ~60 sur un canvas de ~700 de haut) : Reset data chevauchait Back. Non vérifié dans Unity.

## 2026-11-12 — Faux 3D : logo du titre et Sprig
- `Design/extrude.py` couvre aussi `Characters` (4 Sprig) et `Title` (LastBloom) : même bloc extrudé que les icônes (art réduit de 7 %, copie sombre empilée dessous). Les PNG gardent leur taille et leurs `.meta`. Rendu vérifié sur PNG (Chromium), pas dans Unity (l'animation du logo et les étincelles ne sont pas revues).

## 2026-11-12 — Faux 3D : écran de choix de challenge
- Icônes de saison (`Icons/Challenges`, sans SVG source) extrudées par `Design/extrude_png.py` à partir des PNG d'origine gardés dans `Design/Icons/challenges/` (idempotent). Carte, bandeau et nom du challenge reçoivent une ombre portée (`UIFactory.AddDropShadow`). Boutons, flèches et pastilles de pledge étaient déjà des plots à relief. Icônes vérifiées en PNG ; la carte n'est pas vérifiée dans Unity.

## 2026-11-12 — Écran de choix de challenge : carte en bac de bois
- La carte passe sur `PlotWoodLight` (bac comme les autres boîtes, sans contour ajouté) et le bandeau devient un plot de la couleur de la saison (Spring/Greenhouse vert, Winter bleu, Summer/Autumn or, Orchard rouge), nom en teinte claire du plot, inset 14. Les icônes de saison, au contour sombre, se détachent moins sur le fond sombre du plot : à juger sur capture. Non vérifié dans Unity.
- Correction : une couleur de bandeau par challenge (Spring vert, Winter bleu, Summer or, Autumn bois, Orchard rouge, Greenhouse vert clair avec texte sombre).

## 2026-11-12 — Résumé de manche (écran de victoire de manche) en bacs de bois
- Carte `PlotWood` avec ombre portée, parchemin des chiffres et jardin de croissance en `PlotWoodLight` avec ombre (plus de contours ajoutés ; repli sur les anciennes couleurs si l'art manque). L'écran de fin de run avait déjà été converti. Non vérifié dans Unity (marges internes des bacs à juger).

## 2026-11-12 — Lean Bag : rappelé dans l'écran du sac de graines
- Retour joueur : partie lancée avec Lean Bag mais un sac de 32 graines, rien n'indiquait que le pledge était actif. C'est voulu (il ne se juge qu'à la victoire : au plus 14 graines), mais invisible en cours de run. L'écran du sac affiche maintenant « N seeds - Lean Bag pledge: win with 14 or fewer » quand le pledge est pris. Simple rappel de la règle choisie, pas un indice. Non vérifié dans Unity.

## 2026-11-13 — Collection : étal de bacs de bois
- Fond de planches de la boutique (`StallBackdrop`), titre en plaque (`ShopSign.BuildPlaque`), barre de progression cerclée avec ombre, chaque entrée en petit bac (`PlotWoodLight` découverte, `PlotWood` sombre à découvrir) avec ombre portée et icône ombrée ; repli sur l'ancien rendu si l'art manque. Onglets et bouton Close étaient déjà des plots. Non vérifié dans Unity (cellules de 58 px : à juger sur capture).

## 2026-11-13 — Case commune à une rangée et une colonne : les deux lignes comptent
- Avant : une case partagée gardait la valeur de la première ligne (+3). Maintenant elle gagne la valeur de chaque ligne qu'elle ferme (rangée +3 et colonne +6 = +9), en un seul popup. Règle des tutoriels mise à jour. Mesure du planner (profondeur 2, 400 parties, graine 1) : Spring 11,8 %, Winter 10,5 % (avant 11 et 12) ; les autres challenges sont en cours de mesure, voir la suite.

## 2026-11-13 — Résonance : dire la catégorie commune
- Retour joueur : Momentum et Seed Bank résonnent sans synergie apparente. Ils sont tous deux de la catégorie « Run » (Roguelike), fourre-tout d'effets sans rapport ; l'infobulle disait seulement « same kind ». Les infobulles (pastille Roots, lien de résonance, résumé de manche) nomment maintenant la catégorie (« both Run fertilizers (same category) »). La règle elle-même (même catégorie) n'est pas changée : à rediscuter si « Run » reste trop hétérogène. Non vérifié dans Unity.
- Mesure complète après la règle de la case commune (planner, profondeur 2, 400 parties, graine 1) : Spring 11,8 %, Winter 10,5 %, Summer 5,0 %, Autumn 18,8 %, Orchard 8,0 %, Greenhouse 4,5 % (avant : 11 / 12 / 6 / 17 / 8 / 6). Écarts dans le bruit : `LateHpMultiplier` inchangé.

## 2026-11-13 — Infobulles : bac de bois et pastilles
- `TooltipView` : fond `PlotWoodLight` avec son rebord (bande de titre rentrée de 8), ombre plus profonde, et `chips` (liste de `TooltipChip`) : des pastilles teintées en rangées sous le titre, qui remplacent le sous-titre quand elles sont données ; la ligne d'accent prend la couleur de la première.
- Fertilizers (`ModifierBadgeView`) : pastilles Catégorie (sa couleur), Cost N (or, prix de base de la boutique) et Used Nx (quand le compteur existe). Il n'y a pas de rareté pour les fertilizers (seulement la catégorie et le prix) : pas inventée. Les autres infobulles (sous-titre texte) gardent leur contenu, avec le nouveau fond. Non vérifié dans Unity.

## 2026-11-13 — Rareté des fertilizers
- Nouvelle rareté `ModifierRarity` (Common / Uncommon / Rare, affichée Wild / Cultivated / Heirloom comme les upgrades), **dérivée du prix de base** : ≤ 5 Common (46 fertilizers), 6-7 Uncommon (69), ≥ 8 Rare (18). Rareté et prix ne peuvent donc pas se contredire.
- Elle règle aussi le tirage (Blister et Fertilizer Pack) : poids 21 / 14 / 7 (`BlisterModifierWeight` passe de 16 à 21 pour garder un poids moyen ≈ 16, donc la même part de fertilizers dans le Blister) ; la Tirelire garde son poids spécial (quart du poids de base). Avant : tous au même poids sauf la Tirelire.
- Affichée en première pastille de l'infobulle (elle donne la couleur de la ligne d'accent), dans le sous-titre des infobulles de boutique et dans celui de la Collection. Non vérifié dans Unity. Équilibre à remesurer (voir suite).
- Correction (demande de l'auteur) : quatre rangs nommés **Common / Uncommon / Rare / Legendary** pour les fertilizers (les upgrades gardent Wild / Cultivated / Heirloom). Prix de base : ≤ 5 Common, 6-7 Uncommon, 8-9 Rare, ≥ 10 Legendary (Piggy Bank, Gradient, +4 Mult : couleur or). Poids de tirage 21 / 14 / 7 / 5 ; le cas spécial de la Tirelire disparaît (elle est Legendary). Test `ShopBlisterSlots_NeverOffersAModifierAlreadyActive` : graine 0 → 1 (le bot aveugle perdait avec la graine 0 après le changement des poids ; le test le prévoit).
- Infobulle des fertilizers (demande de l'auteur) : les pastilles « Cost N » et « Used Nx » sont retirées ; il reste Rareté et Catégorie.
- Mesure après la rareté (planner, profondeur 2, 400 parties, graine 1) : Spring 11,8 %, Winter 11,8 %, Summer 4,8 %, Autumn 19,3 %, Orchard 6,0 %, Greenhouse 6,3 % (avant : 11,8 / 10,5 / 5,0 / 18,8 / 8,0 / 4,5). Écarts dans le bruit (±4) : `LateHpMultiplier` inchangé.

## 2026-11-13 — La catégorie « Run » est découpée
- Les 62 fertilizers « Roguelike / Run » passent dans huit nouvelles catégories (membres ajoutés à `ModifierCategory`, `Roguelike` conservé mais plus utilisé) ou dans des existantes : **Weather** (7), **Enemies** (6), **Tempo** (9 : début/fin de manche, numéro de manche, graines ou Shuffles restants), **Upgrades** (7), **Seed Bag** (6 : sac et emplacements de main), **Wild** (4 : Joker), **Flat** (6 : Mult sans condition, Tirelire), **Synergy** (4 : lisent d'autres fertilizers) ; **Formes** reçoit 8 (taille/forme de la graine, pair/impair), **Couleurs** 2 (Hoarder, Ashbound), **Voisinage** 3 (Gardener, Fallow Ground, Root Density).
- Conséquences : la résonance (même catégorie voisine) devient plus rare ; Hardy Growth (+1 Mult par catégorie tenue) et les déblocages « tenir des fertilizers de 3 / 4 catégories » (Mimic, Hardy Growth) deviennent plus faciles (14 catégories au lieu de 6, mais 4 fertilizers tenus au plus). Équilibre remesuré (voir suite).
- Non fait : les icônes des sacs gardent la couleur d'attache de l'ancienne catégorie (`CAT` de `Design/Icons/generate_icons.py`), donc la couleur de la pastille de catégorie ne correspond plus au sac pour ces 62. À regénérer si l'écart gêne. Non vérifié dans Unity.

## 2026-11-13 — Infobulle des fertilizers : rareté dans le coin du titre
- La valeur de vente (« Sell +N (X) ») n'est plus affichée dans l'infobulle ; à sa place, la rareté dans une petite boîte colorée (couleur de la rareté, `TooltipView.Show(... badge:)`) au coin droit de la bande de titre, qui donne aussi sa couleur à la ligne d'accent. Reste en pastille sous le titre : la catégorie. Le paramètre `sellValue` du tooltip existe toujours (plus appelé). Non vérifié dans Unity.
- Mesure après le découpage de « Run » (planner, profondeur 2, 400 parties, graine 1) : Spring 10,5 %, Winter 10,3 %, Summer 3,8 %, Autumn 16,5 %, Orchard 4,5 %, Greenhouse 5,8 % (avant : 11,8 / 11,8 / 4,8 / 19,3 / 6,0 / 6,3). Les six baissent de 0,5 à 3 points (résonance plus rare) : dans le bruit, mais sens constant ; `LateHpMultiplier` inchangé pour l'instant.

## 2026-11-13 — Fiche de fertilizer partout (boutique, packs, Collection)
- `HoverTooltip.SetModifierCard(def, reason)` donne la même fiche qu'un fertilizer possédé : rareté en boîte colorée au coin du titre, catégorie en pastille, et (boutique) la raison d'un achat impossible (jardin plein, Pollen manquant) en pastille rouge à la place du sous-titre texte. Utilisée par les articles du Blister, le choix du Fertilizer Pack (`ChoiceEntry.Modifier`) et les entrées découvertes de la Collection. Non vérifié dans Unity (la raison, texte long, passe sur sa propre ligne).
- Pastilles de l'infobulle (catégorie, raison) : boîtes pleines de leur couleur avec contour, comme la boîte de rareté ; texte sombre sur une couleur claire, crème sur une sombre (`TooltipView.InkOn`). Non vérifié dans Unity.

## 2026-11-13 — Fiche d'upgrade (sprout) : mêmes boîtes que les fertilizers
- `HoverTooltip.SetUpgradeCard(def, reason)` : rareté (Wild / Cultivated / Heirloom) en boîte colorée au coin du titre, pool (Seed / Sprout / Mastery / Fertilizer Upgrade, `UpgradeVisualDefaults.GetPoolColor` : rouge, bleu, violet, ambre, vert Workshop) en boîte colorée sous le titre, raison d'achat impossible en boîte rouge. Utilisée par le Blister, les sources de choix (Forge, Sprout Pack), le choix d'un Sprout Pack et la Collection ; l'infobulle d'un sprout posé sur la grille (`TraitBadgeView`) passe `chips`/`badge` directement. Les cartes de tirage (`UpgradeCardFactory`) ne sont pas des infobulles : inchangées. Non vérifié dans Unity.
- Carte du « Random Fertilizer » (`ModifierCardFactory.BuildContents`) : rangée de deux boîtes colorées (rareté, catégorie) sous le nom ; `TotalHeight` compte la rangée (+30). Seul le carrousel de tirage utilise cette carte. Non vérifié dans Unity.

## 2026-11-13 — Réordonner les fertilizers comme les Jokers de Balatro
- Glisser un fertilizer (`ModifierPanelView`, `LiveDrag`) : il quitte la grille (`ignoreLayout`), grossit de 10 % (sauf mouvement réduit) et suit le curseur ; un trou (`DragGap`) montre où il atterrirait et les autres glissent de côté quand le curseur passe sur un autre emplacement (le plus proche centre de case), avec le son de carrousel ; au relâchement il se pose dans le trou (`MoveRequested(from, to)`), ou revient s'il n'a pas changé de place. Liens de Roots et infobulle masqués pendant le glissement. Le tap-tap (échange) reste ; l'ancien dépôt sur un autre badge (surbrillance or) n'est plus utilisé. Le seuil de glissement est celui d'Unity (≈ 10 px) : « maintenir le clic » suffit. Non vérifié dans Unity (positions d'une grille 2×2 recalculées à la volée : à essayer sur iPad).
- Correctif du glissement : `GetComponent<T>() ?? AddComponent<T>()` lève `MissingComponentException` dans l'éditeur (faux objet non nul). Remplacé par des tests `== null` explicites. À retenir : jamais `??` avec un composant ou un objet Unity.
- Fertilizer tenu (glissement) : halo doré (`Outline`) et ombre plus profonde, retirés au relâchement ; il s'incline jusqu'à 12° dans le sens du mouvement (`UpdateLiveTilt`, passe par `MotionSettings.Reduced` : pas d'inclinaison en mouvement réduit, halo et ombre restent car fixes). Non vérifié dans Unity (le halo est le contour du sac décalé : à juger).

## 2026-11-14 — Infobulles : ligne « With bonus »
- Infobulle d'un fertilizer possédé : quand la croissance ou les Roots ajoutent un bonus, une ligne « With bonus: +70% Mult » (unité colorée) donne l'effet total par rapport aux chiffres de base de la description : niveau + croissance + sève + résonance − 1 (`ModifierBadgeView` / `bonusLineProvider`, calculée dans `ModifierPanelView`). Affichée aussi quand un état progressif remplace la ligne de niveau. Pas de ligne sans bonus ni quand le fertilizer est flétri. Non vérifié dans Unity.

## 2026-11-14 — Infobulles : détails, glossaire, délai, structure commune
- **Détails** (`TooltipView.Show(details:)`) : l'état vivant (ligne de niveau, état progressif, « With bonus ») passe dans une section à part sous la description, derrière un filet, au lieu d'être collé au texte avec des sauts de ligne.
- **Glossaire** (`TooltipGlossary`) : si le texte d'une infobulle (description + détails) emploie Joker, Shuffle, Sprout, Blighted, Frozen ou « golden plot », leur définition d'une ligne (12 px, mot en couleur, 2 au plus) est ajoutée en pied, pour toutes les infobulles. Les mots très courants (Mult, group, seed) et Harvest (deux sens : ligne récoltée / Fruit récolté) en sont exclus. Définitions tirées du GDD et du code (valeur du plot doré : `ScoringConstants.GoldenCellBonus`).
- **Délai** : une infobulle survolée à la souris attend 0,15 s avant d'apparaître (texte déjà calé, panneau transparent) ; au tactile, tout de suite. Une infobulle déjà ouverte se met à jour sans délai. Le pop d'apparition passe par `MotionSettings.Reduced`.
- **Structure commune** : l'ennemi a une boîte de rôle au coin (Boss rouge, Creator ambre, Reactor violet, Basic vert) ; l'upgrade tenu en main a la même fiche que sur la grille (rareté en boîte, « Sprout Upgrade » en boîte). Les infobulles de plot/tuile spéciale, de Pollen et de croissance gardent leur format. Non vérifié dans Unity.

## 2026-11-14 — Badges des sprouts : médaillon de terre commun
- Retour joueur : les badges des tile upgrades (coin des tuiles) n'étaient plus cohérents (chaque pastille d'une couleur différente, plaquée sur des tuiles rouges, bleues, jaunes, vertes). `Design/Icons/generate_traits.py` : toutes les icônes (`Icons/Traits`, poison compris) partagent maintenant le même médaillon sombre « terre » (celui des plots vides), avec un anneau fin dans la couleur propre au sprout (éclairci si trop sombre) et le glyphe au centre ; extrusion refaite (`Design/extrude.py`). Les glyphes sont inchangés. Seuls les 90 PNG de `Icons/Traits` changent. Rendu vérifié sur PNG (fond rouge et bleu), pas dans Unity.
- Badges des sprouts, deuxième passe (« trop de noir autour ») : médaillon brun chaud (`#7a5636`, la terre des tuiles) au lieu du quasi-noir, liseré brun foncé fin (`#4a3220`, 4 au lieu de 5) au lieu du bleu nuit ; l'anneau garde la couleur du sprout. Les glyphes gardent leur contour bleu nuit, à l'intérieur. PNG regénérés avec `generate_traits.py` puis `extrude.py`. Vérifié sur PNG (fonds rouge, bleu, vert), pas dans Unity.
- Badges des sprouts, troisième passe : plus aucun contour extérieur (le médaillon n'a plus de trait), et l'extrusion des badges est brune (`extrude.py`, 4e valeur d'un jeu : `shade` 1,75) au lieu du noir. Les glyphes gardent leur contour bleu nuit intérieur. Rappel : lancer `generate_traits.py` depuis `Design/Icons` (il écrit dans `traits/` du dossier courant).
- Plus de contour sombre sur les glyphes : `Design/Icons/outline.py` (`strip_outline`) retire le trait bleu nuit des formes **pleines** (les traits qui sont le dessin — lignes, anneaux, `fill="none"` — restent). Appliqué aux badges des sprouts (`Icons/Traits`, 90 PNG) et aux glyphes de la boutique (`Icons/UpgradeGlyphs`, 106 PNG, via `generate_workshop.py`) ; extrusion brune (`shade` 1,75) pour les deux jeux. Twin a deux teintes (sinon les deux ronds fusionnent). Non touchés : sacs de fertilizers, caisses et objets de l'atelier (Workshop), signes des cartes. Lancer les générateurs depuis `Design/Icons`, puis `Design/extrude.py`. Rendu vérifié sur PNG, pas dans Unity.

## 2026-11-14 — Sacs de fertilizers : style jardin, sans contour sombre
- Nouveau `sack()` dans `Design/Icons/generate_icons.py` (l'ancien reste sous `classic_sack` pour les plaques mystère) : toile de jute dégradée avec ombrage (côté droit plus sombre, reflet à gauche, ourlet cousu), ficelle en relief, ombre au sol ; **aucun contour sombre**. L'étiquette est une plaque crème au liseré de **la couleur de la catégorie du jeu** (mêmes couleurs que les boîtes de catégorie des infobulles, lues dans `ModifierDefinition.cs` : la couleur du sac redevient cohérente après le découpage de « Run »), le motif dessiné dessus perd son contour (`outline.strip_outline`) et prend une ombre douce à la place ; la pastille d'effet (×2, +1…) n'a plus de contour noir non plus (liseré clair et ombre). Même silhouette qu'avant : les médaillons de croissance, les pastilles Roots et les positions restent valables.
- 133 PNG de `Assets/Resources/Icons/Fertilizers` regénérés (256 px). Les quatre `Eclat*` (fertilizers retirés) sont laissés tels quels ; les plaques mystère et les caisses de l'atelier ne changent pas. `check_icon_tags.py` passe (125 pastilles). Les motifs clairs (blanc, crème) sur la plaque crème ressortent moins : à juger en jeu. Rendu vérifié sur PNG, pas dans Unity.
- Retour (« trop réaliste, autre chose qu'un sachet ») : le fertilizer devient un **pot de fleurs** stylisé (`sack()` de `generate_icons.py` redessiné ; l'ancien `classic_sack` ne sert plus qu'aux plaques mystère) : pot en terre cuite en dégradés doux, jeune pousse à deux feuilles au sommet, bande de la **couleur de la catégorie** sous le bord, plaque crème au liseré de la même couleur sur la panse avec le motif (ombre douce, sans contour), pastille d'effet sans contour noir. Mêmes 133 PNG (`Icons/Fertilizers`, 256 px) regénérés ; les noms de fichiers (`GetSackIcon`) ne changent pas, ni le code. Silhouette plus haute et plus étroite que le sac : les médaillons de croissance et les pastilles Roots gardent leurs positions mais sont à revoir en jeu. Rendu vérifié sur PNG, pas dans Unity.

## 2026-11-14 — Boutique : upgrades en repères de jardin, objets de l'atelier adoucis
- **Upgrades du shop** : nouveau jeu `Icons/UpgradeMarkers/<UpgradeId>.png` (106, `UpgradeVisualDefaults.GetMarker`, repli sur le glyphe nu puis l'icône du panneau) : un **repère de jardin** (étiquette de bois sur un piquet, bande à la **couleur du pool** en haut, plaque crème au liseré du pool avec le motif, ombre douce, aucun contour sombre). Couleurs de pool = celles des boîtes des infobulles (Seed rouge, Sprout bleu, Mastery violet, Fertilizer ambre, Workshop vert). Utilisé par les articles du Blister, le choix d'un Sprout Pack, la source d'un choix d'upgrade (`ShelfStage`) et la Collection. Les glyphes nus (`UpgradeGlyphs`) restent pour les pièces où le motif se pose sur un objet (enclume de la Forge, caisse de pack).
- **Atelier** (`Icons/Workshop`, mêmes noms) : caisses de packs, seau de compost et enclume redessinés dans le même langage que les pots de fertilizers : dégradés et ombres douces, plus de contour sombre, bande et plaque à la couleur du pool.
- Générés par `Design/Icons/generate_workshop.py` (SVG dans `markers/` et `workshop/`), rendus en 256 px avec Chromium ; les `.meta` des 106 nouveaux PNG et du dossier ont de nouveaux guid. Rendu vérifié sur PNG, pas dans Unity (le repère est plus haut qu'un glyphe : la taille dans les cases est à juger, `upgradeGlyphScale` de `UITweaks`).

## 2026-11-14 — Fertilizers : l'icône seule
- Demande de l'auteur : plus de pot, aucun fond, aucun contour ; seulement l'icône du fertilizer et la pastille d'effet en bas à droite. `sack()` de `generate_icons.py` ne dessine plus que le motif (agrandi à ≈ 230 px de large, ombre douce, sans contour via `outline.strip_outline`) et la pastille (aligne à droite, sans contour noir). Pour que les icônes tiennent sur le fond brun du jeu, `outline.lighten_lines` passe en crème le texte et les traits seuls tracés à l'encre sombre (chaîne, « +2 »…) ; les formes pleines sombres (yeux, points des dés) gardent leur couleur. La couleur de la catégorie n'est plus sur l'icône (elle reste dans l'infobulle et sur les boîtes). 133 PNG regénérés sous les mêmes noms. Rendu vérifié sur PNG, pas dans Unity.
- Pastille d'effet retirée des icônes de fertilizers (demande de l'auteur) : `sack()` ne dessine que le motif, un peu plus grand (×2,5) et centré. La table `F` de `generate_icons.py` garde le texte de pastille (non dessiné) : `Tools/check_icon_tags.py` (dans le CI) continue de contrôler qu'il correspond aux descriptions ; à supprimer avec lui si on abandonne définitivement la pastille. 133 PNG regénérés. Non vérifié dans Unity.
- Icônes des Mult plats (Mult +1 / +2 / +4) : un simple chiffre ne faisait pas icône. Ce sont maintenant des fleurs rouges (le Mult est rouge) : une, deux ou quatre, avec une étincelle (`M['n1']`/`n2`/`n4` de `generate_icons.py`). Le nombre de fleurs dit le chiffre. 3 PNG regénérés (avec les 130 autres, identiques). Non vérifié dans Unity.
- Autres icônes de fertilizers qui ressemblaient à du texte (chiffre sur une tuile, « +1 », « ∞ ») : **Slot 1/2/3 Loyalty** et **Fourth Slot** deviennent une rangée de cases de main dont celle qui compte est allumée et porte une graine (la quatrième, avec une étincelle, pour Fourth Slot) ; **Grafter** une graine d'où sort une pousse ; **Hothouse** une serre vitrée avec deux pousses ; **Last Seed** une graine devant un drapeau à damier (First Seed garde le drapeau rouge). 7 PNG changent. Restent des chiffres dessinés dans Prime (le « $ » sur des pièces) et Volatile Brew (le « ? » dans la fiole), qui sont déjà de vrais dessins. Non vérifié dans Unity.
- Icônes de la Collection (onglet Sprouts) qui ressemblaient à du texte : badges de sprouts **Multiplier** (deux carrés superposés), **Pip** (une pièce d'or), **Miser** (une pile de pièces), **Gambler** (un dé) et **Perennial** (une pousse sous une flèche de cycle) redessinés dans `generate_traits.py` ; la **Multiplier Zone** (`u_mult`) devient une zone de neuf tuiles dont celle du milieu est allumée. Les 5 PNG de `Icons/Traits`, `UpgradeGlyphs` et `UpgradeMarkers` changent ; les panneaux des cartes de tirage (`Icons/Upgrades`) ne sont pas regénérés (ils gardent les anciennes pastilles). Les onglets Pests et Weather ne contiennent pas de chiffres ni de symboles : inchangés. Non vérifié dans Unity.

## 2026-11-14 — Plus de pastille « +15 % » sur les fertilizers
- La pastille Roots (rectangle brun « +15 % » au coin des fertilizers du panneau) est retirée à la demande de l'auteur. L'information reste dans l'infobulle du fertilizer (ligne « With bonus ») et dans les liens entre voisins (sève, résonance), qui ont chacun leur infobulle. Son propre infobulle « Roots + N % » disparaît avec elle. Non vérifié dans Unity.

## 2026-11-14 — Icônes des ennemis : la créature seule
- Même traitement que les fertilizers : plus de plaque en bloc, de cadre ni de contour sombre. `Design/Enemies/bare.py` (remplace `add_depth.py` pour le rendu des PNG) retire la plaque, son cadre et la teinte plein cadre du corbeau enragé, supprime les contours bleu nuit des formes pleines (`Icons/outline.py`) et les gros traits sombres posés sous les traits colorés (leur contour), puis ajoute un halo crème doux (pour que les ennemis sombres — corbeau, souche, Locker — se lisent sur un fond foncé) et une ombre douce dessous. 17 PNG de `Assets/Resources/Enemies` regénérés (256 px), donc la bande des ennemis, la boutique et l'onglet Pests de la Collection changent. `add_depth.py` et le dossier `3d/` ne servent plus. Non vérifié dans Unity (le halo est à juger sur le fond réel).
- Retour (« drôle de contraste qui rend les ennemis difficiles à lire ») : le halo crème posé sur tous les ennemis délavait les clairs (Basic, Poisoner) sur le bandeau bleu. `bare.py` mesure maintenant la luminance moyenne de chaque créature (premier rendu sans halo, seuil 0,42) : seuls les sombres (HeavyLocker, Locker, Plague, Reclaimer, Thief, ThiefEnraged) gardent le halo (opacité 0,7) ; les clairs n'ont que l'ombre douce. 17 PNG regénérés. Non vérifié dans Unity.
- Infobulle d'un sprout sur la grille et en main : la boîte « Sprout Upgrade » est retirée (implicite) ; il ne reste que la rareté au coin du titre (qui colore aussi la ligne sous le titre). Non vérifié dans Unity.
- Même retrait dans la boutique et la Collection : `HoverTooltip.SetUpgradeCard` n'ajoute plus la boîte de pool pour un sprout (pool Grid) ; les autres pools (Seed, Mastery, Fertilizer, Workshop) la gardent. Les cartes (upgrade et fertilizer) remplacent aussi le sous-titre texte (« Upgrade · Cultivated · Sprout »), qui réapparaissait quand il n'y avait plus de boîte ; la rareté colore la ligne sous le titre. Non vérifié dans Unity.
- La boîte de pool est retirée pour tous les upgrades (Seed, Mastery, Fertilizer, Workshop aussi) : il ne reste que la rareté au coin du titre et, si besoin, la raison d'un achat impossible. La couleur du pool reste sur le repère de l'article (bande en haut). `GetPoolColor` / `GetPoolLabel` ne servent plus aux infobulles. Non vérifié dans Unity.

## 2026-11-14 — Bandeau des ennemis : HP dans la barre, ennemi +25 %
- `HudView` : le texte des HP passe au milieu de sa barre (enfant du fond de la barre, police 14, contour) au lieu d'une ligne sous le portrait ; la barre passe de 8 à 18 de haut ; le portrait passe de 72 à 90 (+25 %). Comme la ligne sous le portrait disparaît, la hauteur du bandeau (`EnemyBandHeight`) ne grandit que de 6 (116 → 122) ; la position du texte d'état et de la zone de jeu en dérivent. Les petites icônes des ennemis à venir de la boutique ne changent pas. Non vérifié dans Unity (les HP à quatre chiffres tiennent-ils dans la barre de 90 ?).
- Badge des tile upgrades sur la grille (`GridView.CreateCell`) : collé au coin haut-droit de la case (décalage 0 au lieu de −3), et le contour noir ajouté par code (`Outline`) est retiré : le médaillon a sa propre forme. Le badge d'une graine de la main (`HandView`) n'est pas modifié. Non vérifié dans Unity (si la case a des coins arrondis, le médaillon peut paraître déborder : un décalage de 1 à 2 le corrigerait).
- Badge des tile upgrades sur les graines (main, aperçus ; `ShapePreviewFactory.BuildTraitBadge`) : même traitement que sur la grille : collé au coin (décalage 0 au lieu de −1) et sans contour noir ajouté (gardé seulement pour la pastille de couleur de repli quand l'icône manque). Non vérifié dans Unity.

## 2026-11-14 — Fertilizers : chacun est un sachet d'engrais, la rareté donne la couleur du sac
- Nouvelle direction visuelle voulue par l'auteur (références : sacs Scotts et Pur Gro) : chaque fertilizer ressemble à un **sachet d'engrais** en plastique, avec ses extrémités serties, des reflets, une plaque portant son **nom** (lu dans `ModifierDefinition.cs`), une fenêtre avec son motif et une bande à la couleur de sa catégorie (avec le nom de la catégorie sur un des modèles). `bag()` dans `Design/Icons/generate_icons.py` remplace le dessin « motif seul » (`sack()` l'appelle).
- **Couleur du sac = rareté** (calculée comme `ModifierRarityUtility`, d'après le prix de `ModifierPricing.cs`) : Common crème, Uncommon bleu, Rare orange, Legendary or.
- **Chaque sac a son propre dessin** : la forme de la plaque (rectangle, ellipse, ruban, écu), celle de la fenêtre (cercle, carré arrondi, hexagone, ovale) et le style de bande (bas, haut et bas, côtés) dépendent d'un hachage de l'id du fertilizer ; en plus du motif et du nom.
- 133 PNG regénérés (même noms). Le nom est trop petit pour être lu à la taille du jeu : il fait « texture » ; on reconnaît le fertilizer à son motif, sa couleur de sac (rareté) et sa bande (catégorie). Non vérifié dans Unity.
- Retour : plus aucun texte sur les sacs. La plaque du haut porte une petite pousse (logo de marque) à la place du nom, et la bande du bas n'écrit plus la catégorie (simple bande de couleur). Les sacs gardent leur dessin propre (plaque, fenêtre, bande) et la couleur de leur rareté. 133 PNG regénérés. Non vérifié dans Unity.
- Retour : la plaque du haut (avec la pousse) est retirée ; la fenêtre du motif prend sa place et grossit (rayon 50 → 68, motif ×1,16, centrée entre les sertis). Les variantes de forme de fenêtre et de bande restent. 133 PNG regénérés. Non vérifié dans Unity.

## 2026-11-15 — Tile upgrades : l'icône seule ; plus de pancartes dans le shop
- **Badges des sprouts** (`Icons/Traits`) : plus de médaillon ni d'anneau : le glyphe seul, sans contour, avec une ombre douce (`generate_traits.py` → `bare()`, rendu en 128 px par `Design/Icons/render_traits.py` ; ils ne passent plus par `extrude.py`). Sur la grille ils sont 25 % plus gros (`GridView` : 0,34 → 0,425 de la case, minimum 20 → 25), toujours collés au coin. Les glyphes qui reprenaient la pastille (`_trait_motif` dans `generate_icons.py`) prennent aussi le glyphe nu, donc les icônes du shop et de la Collection suivent. Les glyphes clairs (étoile, pièces) ressortent moins sur une tuile jaune : à juger en jeu.
- **Repères de jardin du shop retirés** (`UpgradeVisualDefaults.GetMarker`, `Icons/UpgradeMarkers`, `markers/` et leur générateur supprimés) : les upgrades du shop, des choix de pack et de la Collection reviennent à leur glyphe nu (`GetGlyph`, repli `GetIcon`), sans pancarte. Non vérifié dans Unity.
- Retour (« les upgrades sont minuscules dans le shop ») : les badges des sprouts sur les aperçus de graines (choix de pack, main : `ShapePreviewFactory`) étaient d'un tiers de la case (10-30) ; maintenant que l'icône est nue, ils passent à la moitié (16-40). Non vérifié dans Unity.

## 2026-11-15 — « Counts again every time this tile is scored » retiré
- Cette phrase, ajoutée à la fin de la description de tous les tile upgrades (`PieceTraitVisualDefaults.GetDescription`), est supprimée : c'est implicite (un sprout est permanent). Elle ne vivait qu'à cet endroit, donc elle disparaît partout (infobulle sur la grille, dans la main, preview de pose). Les descriptions de base ne changent pas, ni la règle. Non vérifié dans Unity.
- Les upgrades (glyphes) dans le shop — étagère du Blister et choix de pack (Sprout Pack) — sont dessinés **50 % plus gros** (`ShopView.UpgradeGlyphBoost` = 1,5 × `upgradeGlyphScale`) et **posés sur la planche** : l'image est descendue de la marge transparente sous son motif (`GlyphBottomMargin` 0,14 de la hauteur de l'image), donc le motif touche la planche au lieu de flotter. Un seul endroit (`ShopView.PlaceShopGlyph`) règle les deux. Non vérifié dans Unity (l'icône plus large peut frôler sa voisine ou l'étiquette de prix).
- **Cause réelle des glyphes minuscules** : les PNG de `UpgradeGlyphs` avaient une grande marge transparente (en moyenne 26 % sous le motif, 25 % au-dessus, 29 % de chaque côté, très variable), donc le motif n'occupait que ≈ 46 % de l'image. `Design/Icons/fit_glyphs.py` (à lancer après `extrude.py`) rogne chaque PNG sur son dessin et le remet à l'échelle de son carré (marges 10/10/6 px, motif posé sur le bord bas). Le ×1,5 provisoire (`UpgradeGlyphBoost`) est remplacé par `UpgradeGlyphFill` (0,84 de `upgradeGlyphScale`) : motif ≈ 70 % plus gros qu'avant sur l'étagère et dans le choix de pack, posé sur la planche.
- Conséquences : la **Collection** (onglet Sprouts) montre aussi les glyphes ≈ 2× plus gros, et le glyphe posé sur **l'enclume** de la Forge fait ≈ 50 % de plus (`AnvilGlyphSize` 0,46 → 0,35 de l'image, qui est maintenant remplie) ; celui de la caisse d'un pack passe de 0,30 à 0,20 (≈ +30 % visible). Les 106 PNG sont modifiés. Non vérifié dans Unity.
- Collection : plus de fond ni de contour autour des entrées (retour de l'auteur) : chaque entrée n'est plus que son icône sur les planches (la case reste un carré invisible qui porte l'infobulle), l'icône remplit sa case (marge 2 au lieu de 8) ; une entrée à découvrir montre sa silhouette sombre et atténuée avec son « ? » (ou « X » si verrouillée), en crème. Non vérifié dans Unity.

## 2026-11-15 — Icônes de météo : le pictogramme seul
- Même traitement que les fertilizers, les ennemis et les sprouts : plus de tuile colorée arrondie ni de contour sombre. Il n'y avait pas de SVG : `Design/Weather/` garde les PNG d'origine (128 px, tuiles) comme source, et `Design/Weather/bare_weather.py` les traite : retire l'anneau sombre de la tuile, fait croître le fond depuis ce qui touche l'anneau (il s'arrête aux contours sombres du pictogramme), pèle le contour extérieur du dessin, supprime les petits îlots résiduels et les bords du canevas, puis cadre le dessin dans son carré avec une ombre douce. Écrit `Assets/Resources/Icons/Weather/<Nom>.png`. **Aurora** (une scène de nuit : le fond sombre mangeait le dessin) est redessinée à la main (`Design/Weather/Aurora.svg`, rideaux et montagne).
- Imperfections connues : DiscoLights perd ses faisceaux (la boule reste) ; quelques petits traits sombres subsistent près de Heatwave, IndianSummer, VentFan et Thermostat ; les contours intérieurs (porte de FreezerLeak, pot de Compost) restent. L'onglet Weather de la Collection, la carte météo et le bandeau « Coming up » utilisent ces images. Non vérifié dans Unity.
- Icônes de météo **redessinées de zéro** (demande de l'auteur, le détourage des anciennes tuiles laissait des défauts) : `Design/Weather/generate_weather.py` dessine les 23 pictogrammes en SVG (`svg/`), dans le style jardin : formes pleines en dégradés doux, ombre douce sous tout le dessin, aucune tuile ni contour sombre (nuages, soleil, gouttes, flocons, feuille… avec les couleurs du jeu) ; `render_weather.js` (Playwright) les rend en 128 px dans `Assets/Resources/Icons/Weather/` (mêmes noms). Le détourage (`bare_weather.py`) et les PNG d'origine sont supprimés. Non vérifié dans Unity.

## 2026-11-15 — Sprig redessiné
- `Design/Characters/generate_sprig.py` réécrit (ancien script : navy outline + extrusion) : Sprig est une graine dodue en dégradé crème-ambre, avec reflet, ombrage à droite et ombre douce ; une pousse à deux feuilles dégradées (nervures claires) ; de grands yeux brillants (reflets blancs) et des joues roses floutées ; une salopette-bavette menthe avec une petite fleur en poche ; bras ronds avec mains, bottes brunes brillantes ; **aucun contour sombre**. Les quatre humeurs (Happy, Neutral, Sad avec sourcils et larme, Cheer yeux fermés et bras levés) gardent leurs noms de fichiers (`Sprig_<Mood>.png`, 256 px), donc le menu principal et les bulles de Sprig n'ont pas besoin de code. `Characters` sort de `extrude.py` (plus d'extrusion pour Sprig ; le logo du titre y reste). Non vérifié dans Unity.

## 2026-11-16 — Transition vers le style « cahier » (étape 1 : cadre de l'interface)
- Direction validée par l'auteur sur maquette : papier ligné, contour encre double et tremblé, remplissage « crayon de couleur » décalé, texte encre (police Patrick Hand déjà en place). Transition par étapes ; cette étape ne change que le **cadre** de l'interface.
- Nouvel outil `Design/Notebook/` (`ink.py` = traits tremblés, `generate_notebook.py` + `render.js`, lancés depuis ce dossier) : il réécrit, avec les **mêmes noms et tailles** que l'ancien art (donc aucune structure C# modifiée, les `.meta` et leurs bordures 9-slice restent), les corps de boutons `Plot*` (10 + `SlotBadge`), `Card`, `BarTrack`, `Fill*`, `CountBadge`, `SliderHandle`, `SlotGroup`, `BackgroundCombo`, la case vide `Tiles/Empty` et les 6 décors `Backgrounds/*` (papier teinté par challenge + doodles de la saison).
- C# : `UITheme.Background` devient le papier (#ecdfc3), `UITheme.Ink` ajouté, `TextOnBackground`/`TextMutedOnBackground` passent à l'encre, `PlotTextColor` renvoie l'encre pour tous les corps de bouton, l'en-tête d'infobulle prend l'encre.
- **Non vérifié dans Unity** (seul le CI compile). Risques connus : textes clairs codés en dur ailleurs sur d'anciens fonds sombres ; lucioles/pétales de `AnimatedBackgroundView` pensés pour un fond nuit (peu visibles sur papier) ; tuiles de pièces, icônes, ennemis, météo, Sprig, titre et sacs de fertilizers pas encore au nouveau style.
- Suite prévue : tuiles et pièces, icônes (fertilizers, upgrades, traits), ennemis et météo, Sprig et titre, puis ambiance animée.

## 2026-11-16 — Style « cahier », étape 2 : tuiles et pièces
- `Design/Notebook/generate_tiles.py` (+ `render.js jobs_tiles.json`) réécrit, à noms et tailles identiques, les tuiles de pièces `Tiles/Ember` (Poppy), `Frost` (Iris), `Gold` (Sunflower), `Moss` (Fern), `Joker`, les cases spéciales `Golden`, `Frozen`, `Bonus` (x2), `Icons/LockedTile`, `Icons/GoldenStar`, ainsi que les pétales de récolte (`Icons/Petals/*`) et les projectiles d'attaque (`Icons/Attacks/*`) : lit d'un crayon de la couleur de la pièce, contour encre, fleur dessinée à l'encre. Les pièces de la main et les aperçus utilisent les mêmes sprites.
- `GridCellView` : la case vide n'est plus assombrie (0,6 gris) : elle est déjà beige pâle, la tuile plantée ressort par sa couleur.
- Non vérifié dans Unity. Reste : icônes (fertilizers, upgrades, traits), ennemis, météo, Sprig, titre, ambiance animée.

## 2026-11-16 — Style « cahier », étape 3 : icônes
- `Design/Notebook/inkify.py` (lancé depuis ce dossier, puis `Design/Icons/fit_glyphs.py` pour les glyphes) repasse les SVG d'icônes existants (`Design/Icons/<set>/*.svg`) au style cahier : dégradés aplatis à leur couleur médiane, ombres portées retirées, dessin légèrement ondulé (déplacement basse fréquence) et entouré d'un contour encre épais (silhouette). Les PNG sont réécrits à leurs chemins actuels (mêmes noms/tailles, `.meta` intacts) : sacs de fertilizers (`Icons/Fertilizers`, 137), glyphes d'upgrades (`Icons/UpgradeGlyphs`, 106), badges de sprouts (`Icons/Traits`, 90), objets du Workshop (`Icons/Workshop`, 8).
- Choix : le contour encre revient (il fait le style cahier), contrairement à la consigne précédente « sans contour noir » qui visait l'ancien rendu 3D. À ajuster si l'auteur préfère sans.
- Non traités : `Icons/Growth` (effets de maturation, laissés tels quels), cartes `Icons/Upgrades` et `Mystery`, `Icons/Challenges`, `Icons/Modifiers`, ennemis, météo, Sprig, titre.
- Non vérifié dans Unity.

## 2026-11-16 — Style « cahier », étape 4 : ennemis, météo, Sprig
- Ennemis (17 portraits, `Enemies/*.png`) et météo (23 icônes, `Icons/Weather/*.png`) : `Design/Notebook/inkify.py enemies weather` repasse les SVG existants (`Design/Enemies/bare/`, `Design/Weather/svg/`) au style cahier (même méthode que les icônes). Mêmes noms et tailles.
- Sprig : `Design/Notebook/generate_sprig.py` redessine les 4 expressions (`Characters/Sprig_{Neutral,Happy,Sad,Cheer}.png`, 256 px) en encre fine + crayon, avec les couleurs de la mascotte. Défaut connu : le bras gauche est en partie caché derrière le corps dans certaines poses.
- Non vérifié dans Unity. Reste : écran titre, cartes `Icons/Upgrades`/`Mystery`, `Icons/Challenges`/`Modifiers`, `Icons/Growth`, ambiance animée (lucioles, pétales).

## 2026-11-16 — Style « cahier », étape 5 : écran titre et ambiance
- Logo `Title/LastBloom.png` (1080x300) : `Design/Notebook/generate_title.py`, lettrage Patrick Hand épaissi d'un contour encre, lettres aux 4 couleurs de fleurs, pousses au-dessus, trait de sol hachuré (remplace la planche de terre).
- Créatures et particules de l'ambiance (`Ambient/*.png`, 96 px : abeille, papillon, chat, flamme, feuille, érable, pétale, goutte, flocon, étincelle, grain de soleil) et fleurs des boutons (`Buttons/Plot/Flowers/*`) redessinées par `Design/Notebook/generate_ambient.py`.
- Code non modifié : les couches animées (`AnimatedBackgroundView`) restent des formes procédurales teintées (décor, pétales) et des lueurs (lucioles) ; sur le papier les lueurs sont discrètes. À juger dans un build ; si trop pâles, foncer `FireflyColor` ou les remplacer par l'étincelle encrée.
- Les boutons illustrés `Buttons/Full` sont retirés du jeu (`UseIllustratedButtons=false`), laissés tels quels. Non vérifié dans Unity.

## 2026-11-16 — Style « cahier », étape 6 : cartes d'upgrades et icônes restantes
- `Design/Notebook/inkify.py` étendu : `upgrades` (106 pancartes `Icons/Upgrades`), `mystery` (5), `growth` (badges de stade et de racines ; `Fruit_Glow` est une lueur, laissée telle quelle), `challenges` (6 icônes de challenge, sources PNG enveloppées dans un SVG pour passer par le même filtre).
- Limites : les icônes de `Growth` et de `Challenges` gardent leur gros contour bleu marine d'origine (il est dans l'image) sous le nouveau contour encre ; `Icons/Modifiers` (anciens modificateurs, quasi inutilisés) et `Pollen`/`GoldenTile` non repris. Les pancartes d'upgrades ne sont plus affichées dans la boutique (seuls les glyphes le sont). Non vérifié dans Unity.

## 2026-11-16 — Style « cahier » : correction de la lisibilité des textes
- Constat (capture de l'auteur) : le texte encre portait encore le contour sombre prévu pour du texte clair (Seed bag, Menu, Shuffle, PV des ennemis : des blobs), et des écrans plein cadre gardaient un fond sombre sous du texte devenu encre.
- Contours de texte : `UITheme.TextHalo` (halo papier) remplace `UITheme.Border` sur les textes encre (boutons lettrés, Combo, Seed bag, Menu, Shuffle, PV).
- Fonds : les écrans plein cadre (Collection, Deck, Fin de run, Boutique, choix de challenge, Menu/réglages, carrousels, tutoriel, révélation d'upgrade, guide de Sprig) passent au papier ; bande des ennemis et en-tête d'infobulle en beige ; boîte du total (ComboView) en crème.
- Textes clairs codés en dur passés à l'encre (Combo, carte d'upgrade, Collection, étiquettes de pledge, nom de challenge, étiquette d'effet de case, compte du deck). Non vérifié dans Unity.

## 2026-11-16 — Police manuscrite (Patrick Hand) partout
- `UIFactory.DefaultFont()` charge `Font/PatrickHand-Regular` (déjà utilisée pour les bulles de Sprig), avec repli sur Digitalt puis la police intégrée. `Tools/qa/glyph_audit.py` vérifie maintenant les glyphes de Patrick Hand : seul « → » manquait (sous-titre de montée de niveau), remplacé par « > ».
- Patrick Hand est plus fine et plus petite que Digitalt (pas de gras) : certaines tailles seront peut-être à augmenter après un test visuel. Non vérifié dans Unity.

## 2026-11-16 — Pledges : texte blanc sans halo
- Les puces de pledge (choix de challenge) sont vertes foncées quand elles sont désactivées : leur texte devient blanc, sans le halo papier (qui faisait un contour étrange). Activées (puce dorée pâle), le texte reste encre pour rester lisible. Non vérifié dans Unity.

## 2026-11-16 — Chiffres des pastilles d'emplacement en encre
- `NumberBadge` (pastille jaune numérotée des emplacements de main et de fertilizers) : chiffre noir/encre au lieu de crème, illisible sur le jaune crayon. Non vérifié dans Unity.

## 2026-11-16 — Étiquettes de prix lisibles sur le papier
- Prix en encre (`priceTextColor`), prix inabordable en rouge brique foncé, contour en halo papier (`priceTagOutline`) : l'or clair à contour sombre se perdait sur le fond beige. Valeurs changées dans `UITweaks.cs` et dans `Resources/UITweaks.asset` (l'asset prime à l'exécution). Non vérifié dans Unity.

## 2026-11-16 — Cadres plus « dessinés à la main »
- Constat (capture de la boîte « Coming up ») : les cadres faisaient propres et 3D. Les contours des sprites de cadre sont plus ondulés (`ink.py` : amplitude du tremblé ×2,5, segments plus courts), régénérés avec `generate_notebook.py` et `generate_tiles.py` (boutons, panneaux, barres, tuiles).
- Code : `UITheme.Border` passe de l'ardoise (#13212e) à l'encre (#2a2420) ; `ButtonDepth` n'a plus l'extrusion sombre ni l'ombre douce, seulement un léger décalage encre (0,45) sous le bouton. Non vérifié dans Unity.

## 2026-11-16 — Bouton Back sur le choix de challenge
- `ChallengeSelectView` : bouton « Back » (rouge) en haut à droite, symétrique de « Collection » ; l'événement `BackRequested` est relié à `OnMainMenuRequested` (même sortie que « Save and quit » : retour à la scène du menu principal, sans run en cours c'est un simple retour au titre). Non vérifié dans Unity.

## 2026-11-16 — Logo en flipbook (3 dessins)
- `Design/Notebook/generate_title.py` produit maintenant 3 dessins du logo (`Title/LastBloom`, `LastBloom_1`, `LastBloom_2`, `.meta` à guid neuf) : lettres légèrement décalées/inclinées, pousses et trait de sol qui bougent, ondulation du filtre différente.
- `LogoFlipbook` (nouveau, `MainMenuView.BuildLogo`) les alterne toutes les 0,14 s dans l'ordre 0-1-2-1, comme les vieux dessins animés ; figé sur le premier dessin avec « mouvement réduit » (`MotionSettings.Reduced`) ou si un dessin manque. Non vérifié dans Unity.

## 2026-11-16 — Sprig du menu en flipbook
- `generate_sprig.py` produit 3 dessins de Sprig content et de Sprig en fête (`Sprig_Happy`, `_1`, `_2` ; `Sprig_Cheer`, `_1`, `_2` ; `.meta` à guid neuf) : bras, pousse et jambes légèrement différents, tremblé différent. `MainMenuView` les alterne toutes les 0,14 s (0-1-2-1) selon la pose (content ou en fête) ; figé sur le premier dessin avec « mouvement réduit », ou si un dessin manque. Non vérifié dans Unity.

## 2026-11-16 — Ennemis en flipbook
- `inkify.py enemies --variants` écrit 2 dessins de plus par portrait (`Enemies/<Nom>_1.png`, `_2.png`, 34 fichiers, `.meta` à guid neuf) : même dessin, ondulation du contour différente et léger décalage/inclinaison (±1,5 px, ±1,8°).
- `SpriteFlipbook` (nouveau) est attaché aux portraits de la bande des ennemis (`HudView`) et de l'aperçu « Coming up » (`ShopView`) : il alterne le sprite avec ses frères `_1`/`_2` en 0-1-2-1 toutes les 0,14 s (phase aléatoire par portrait), sans que le code qui assigne le sprite de base change ; figé avec « mouvement réduit » ou sans frères. Non vérifié dans Unity. Non repris : portraits dans la Collection (statiques).

## 2026-11-16 — Écran de chargement WebGL en style cahier
- Le chargement du build WebGL (modèle Unity par défaut : fond sombre, logo Unity, barre grise) est restylé par `Assets/Editor/WebGLMobilePostprocess` (qui patche déjà `index.html` après chaque build) : papier ligné, logo LASTBLOOM manuscrit, Sprig qui alterne ses 3 dessins (CSS `steps`, 0,56 s), barre de progression « crayon » à contour encre, texte « Planting... » en Patrick Hand ; pied de page Unity masqué. Les images (`loading-logo.png`, `loading-sprig-0/1/2.png`) et la police sont copiées de `Assets/Resources` vers `TemplateData` du build.
- Aperçu rendu avec Playwright sur une page simulée ; le vrai build WebGL n'a pas été régénéré (Unity ne tourne pas ici) : à voir au prochain build. Le logo de démarrage Unity (écran de splash du lecteur) est un autre sujet (réglage de projet, licence).

## 2026-11-16 — Tuiles du balayage de transition (Tiles/Sweep) en style cahier
- Retour de l'auteur : le « loading screen » dont il parlait est le balayage de tuiles entre le menu et le jeu (`MainMenuTransitionView`, `Resources/Tiles/Sweep`). `Design/Notebook/generate_tiles.py` réécrit les 4 tuiles (Ember, Frost, Gold, Moss, 128 px) : fond plat de la couleur jusqu'au bord (aucun trou entre voisines), cadre encre tremblé en retrait, fleur dessinée à l'encre. Le chargement WebGL restylé juste avant (entrée précédente) reste en place. Non vérifié dans Unity.

## 2026-11-16 — Sacs de fertilizers redessinés (au lieu du filtre de silhouette)
- Retour de l'auteur : l'effet « dessiné à la main » des sacs (filtre d'ondulation + contour de silhouette d'`inkify.py`) était laid (bords déchiquetés). `Design/Notebook/generate_bags.py` redessine l'enveloppe du sac avec la bibliothèque d'encre (double trait propre, remplissage crayon par RARETÉ : crème / bleu / orange / or, extrémités serties à hachures, bande de la couleur de la catégorie, fenêtre crème de 4 formes selon la clé) autour du motif vectoriel existant (`generate_icons.py`, recoloré à l'encre et à peine ondulé). 133 sacs réécrits dans `Icons/Fertilizers` ; les autres (sans motif dans le générateur) restent tels quels. Non vérifié dans Unity.

## 2026-11-16 — Les 4 derniers sacs (Glow) au nouveau dessin
- `generate_bags.py` couvre aussi `EclatCoral/Teal/Violet/Lime` (Poppy/Iris/Sunflower/Fern Glow, sans entrée dans `generate_icons.F` : leurs anciens sacs de toile étaient faits à la main) : même sac, rareté Uncommon (bleu), motif d'étoile brillante de la couleur de la fleur. Les 137 sacs sont maintenant au même style. Non vérifié dans Unity.

## 2026-11-16 — Tous les textes +25 %
- `UITheme.TextScale = 1.25` et `UITheme.Scaled(int)` : `UIFactory.CreateText` multiplie toute taille de police par 1,25 (la police manuscrite est petite). Les tailles posées après coup (`fontSize =` et maxima de `resizeTextForBestFit` : boutons du choix de challenge, Seed bag/Menu, Shuffle, météo, `ShopSign`, statut, bulles de Sprig) passent par le même facteur ; la hauteur de l'étiquette de prix suit. Les minima de `bestFit` ne changent pas.
- Risque : des textes à hauteur fixe peuvent déborder ou se couper (descriptions, infobulles, boutons) ; non vérifié dans Unity. Pour revenir en arrière ou ajuster, changer la seule constante `TextScale`.

## 2026-11-16 — Descendantes des boutons
- Capture de l'auteur : les queues du « p » (Play) et du « g » (Settings) dépassaient du bas des boutons. Le texte des boutons à corps « plot » est relevé d'environ 5 px (marge basse de 10 px, haute de 0) ; la taille s'ajuste toujours automatiquement. Non vérifié dans Unity.

## 2026-11-16 — Description du choix de challenge qui déborde
- Capture de l'auteur : avec le texte +25 %, la description du challenge (5 lignes) chevauchait le niveau et les pledges. Cause : `CreateText` met `verticalOverflow = Overflow`, ce qui empêche l'ajustement automatique (`resizeTextForBestFit`) de réduire le texte à la hauteur de la boîte. Les libellés à ajustement automatique de hauteur fixe (description, noms/effets de météo du HUD et de la boutique) passent en `Truncate` pour que la réduction fonctionne. Non vérifié dans Unity ; si une description reste trop longue, elle sera réduite jusqu'à 12 px.

## 2026-11-16 — Description de météo plus grande
- Capture de l'auteur : la description de la météo (carte du HUD et rangée « Coming up » de la boutique) n'avait pas grossi. Les maxima de l'ajustement automatique passent à `Scaled(15)` (HUD) et `Scaled(14)` (boutique), avec `fontSize` de départ identique ; l'ajustement continue de réduire si le texte ne tient pas dans la boîte. Non vérifié dans Unity ; si le texte reste petit, c'est que la boîte (56 px au HUD, 52 px à la boutique) est trop basse : on l'agrandira.

## 2026-11-16 — Compteur de Pollen : boîte et icône
- Capture de l'auteur : la boîte du Pollen était trop grosse. Cause : le chiffre (84) était passé à 105 par `TextScale`, et la boîte épouse son contenu. La taille demandée est divisée par `TextScale` pour garder un chiffre de 84 px visuels comme avant.
- L'icône `Icons/Pollen.png` est redessinée (`Design/Notebook/generate_pollen.py`) : grain jaune crayon à six bosses, contour encre, reflet. Non vérifié dans Unity.

## 2026-11-16 — Planches latérales et bande des ennemis en style cahier
- Capture de l'auteur : les planches brunes de gauche et de droite et la bande des ennemis n'étaient pas « dessinées à la main ». Elles utilisaient le sprite `Card` (désormais crayon + contour encre) mais teinté brun foncé et entouré d'un contour Unity net, avec liseré et clous. `UITweaks.boardWood` passe à un blanc chaud (défaut et asset), les contours moteur, le liseré et les clous sont retirés (colonne de gauche et de droite) ; la bande des ennemis devient une image 9-slice du même sprite (au lieu d'un aplat + contour moteur). Non vérifié dans Unity.

## 2026-11-16 — Compteur de Pollen plus compact
- Capture de l'auteur : la boîte du Pollen restait trop grosse et mordait sur la planche de gauche. Chiffre ramené à 58 px visuels (au lieu de 84), largeur minimale 100 (au lieu de 150), icône 46 (au lieu de 54), marges et espacement réduits, plus d'ombre portée ; le chiffre passe à l'encre. Non vérifié dans Unity ; si encore trop grand, les valeurs sont toutes dans `HudView` (`LueurContainer`).

## 2026-11-19 — Bouclier du Reclaimer en linework, plus petit
- Retour de l'auteur : le bouclier de l'ennemi était trop gros et pas en linework. `Design/Notebook/generate_shield.py` redessine `Icons/Shield.png` (contour encre double, filet intérieur, pousse à l'encre, sans remplissage : l'ennemi reste visible dessous) et `Icons/ShieldShard.png` (éclat au trait). `HudView` : le bouclier fait ~24 px de moins que le portrait (marges +12 au lieu de -6). Non vérifié dans Unity.

## 2026-11-19 — Bouclier lisible sur les ennemis sombres
- Capture de l'auteur : sans remplissage, le bouclier se perdait sur un ennemi sombre. `generate_shield.py` ajoute un voile papier à 50 % et un halo papier épais sous le trait d'encre (bouclier et éclats) : toujours du linework, mais lisible sur fond sombre comme clair. Non vérifié dans Unity.

## 2026-11-19 — Bouclier en flipbook
- `generate_shield.py` produit 3 dessins du bouclier (`Icons/Shield`, `Shield_1`, `Shield_2`, `.meta` à guid neuf) : tremblé différent, léger décalage et inclinaison. `SpriteFlipbook.Attach` prend maintenant un dossier Resources (`"Enemies"` par défaut) : le bouclier de la bande des ennemis l'utilise avec `"Icons"` et alterne en 0-1-2-1 toutes les 0,14 s (figé avec « mouvement réduit »). Non vérifié dans Unity.

## 2026-11-19 — Badges d'upgrade sur les tuiles : contour épais
- Capture de l'auteur : les badges d'upgrade (icônes `Icons/Traits`, ~40 px à l'écran) manquaient de contraste avec les tuiles colorées (contour de 0,7 px, motifs crème sur crayon pâle). `inkify.py traits` utilise un contour d'encre épais (6 px sur 128, ~2 px à l'écran) pour ce jeu d'icônes seulement (option `thick`). Non vérifié dans Unity.

## 2026-11-19 — Bouton Shuffle (et tout bouton désactivé) trop sombre
- Capture de l'auteur : le bouton Shuffle apparaissait gris-bleu foncé. C'était l'état désactivé : la teinte 0,62 gris multipliée par le crayon bleu pastel donnait une ardoise sombre. `UIFactory` : `disabledColor` passe à 0,80 gris (opaque), donc tous les boutons désactivés restent pastel, simplement un peu ternis. Non vérifié dans Unity.

## 2026-11-19 — Contours moteur, ombres et animations (suite de la transition)
- `UIFactory.AddThickOutline` ne pose plus de contour moteur sur les sprites qui ont déjà leur contour dessiné à la main (`Plot*`, `Fill*`, `Card`, `BarTrack`, `SlotGroup`, `BackgroundCombo`, `CountBadge`, `SliderHandle`, `SlotBadge`) : fini le trait noir uniforme autour des boutons et cartes ; il reste sur les aplats et sprites sans contour.
- `UIFactory.AddDropShadow` : ombre « crayon » (encre à 70 % de l'alpha demandé, décalage réduit de moitié), au lieu du noir plus marqué.
- Flipbook : `SpriteFlipbook` est attaché au fond de chaque case de la grille (dossier `Tiles` : 2 dessins de plus pour Ember, Frost, Gold, Moss, Joker ; les cases vides ou spéciales n'ont pas de frères et restent fixes) et à chaque créature/particule d'ambiance (dossier `Ambient`, 22 dessins : abeille, papillon, chat, flamme, feuilles, pétale, goutte, flocon, étincelle, grain de soleil). Phase aléatoire par image pour que le plateau « bouille » sans clignoter en bloc. Générés par `generate_tiles.py` et `generate_ambient.py` (`.meta` à guid neuf).
- Non fait : effets de score (popups de chiffres), tuiles de transition. Non vérifié dans Unity ; `dotnet test` non relancé (Core inchangé).

## 2026-11-19 — Boutique : étagères et devanture à plat
- `ShelfArt` : l'étagère n'est plus une planche 3D (dessus clair, arête arrière, face éclairée, dessous sombre, trois marches d'ombre sur le mur) mais un dessus beige crayon avec un filet d'encre à l'avant ; l'ombre de contact des objets devient un ovale d'encre léger.
- `ShopView`/`StallBackdrop` : plus de planches verticales (le papier est le mur) ; auvent rayé corail/crème pastel avec un trait d'encre en bas au lieu du bord noir et des trois ombres portées. Non vérifié dans Unity.

## 2026-11-19 — Badge « empoisonné » plus grand
- Capture de l'auteur : la tête de mort verte sur une case empoisonnée (`GridView`, `BadgePoison`) était trop petite : 20 → 34 px (coin bas-gauche, marge 2 px). Non vérifié dans Unity.

## 2026-11-19 — Icône « empoisonné » redessinée à la main
- Retour de l'auteur : la tête de mort restait dans l'ancien style (vectoriel lisse, yeux marine). `Design/Notebook/generate_poison.py` la redessine (crâne vert crayon, contour encre épais tremblé, yeux/nez à l'encre, dents, reflet) dans `Icons/Traits/Poison.png` ; `inkify.py traits` ignore ce fichier pour ne pas l'écraser. Non vérifié dans Unity.

## 2026-11-19 — Autres marqueurs de la grille redessinés
- `Design/Notebook/generate_markers.py` : disques de stade de croissance (`Icons/Growth/Stage_Bud/Bloom/Fruit`), badges de racines (`Roots_Resonance`, `Roots_Sap`), éclat et flash de glace (`IceShard`, `IceFlash`) et croix rouge de placement invalide (`Icons/InvalidMark.png`, nouveau, `.meta` à guid neuf), tous dessinés à la main (crayon + contour encre épais). `GridView` : le marqueur invalide utilise la croix (38 px, sans contour moteur) au lieu du carré rouge plat, avec repli sur l'ancien. `inkify.py` ne traite plus `growth` (il écraserait ces dessins). Pas refaits : `Fruit_Glow` (lueur), `GoldenTile` (repli 32 px, remplacé par `GoldenStar`), cadre doré de ligne complète (barres fines, dans `GridView`). Non vérifié dans Unity.

## 2026-11-19 — Bug : +Mult des fertilizers arrondi au lieu d'être exact
- Rapport de l'auteur : Mason (+2 Mult) avec +30 % donnait +3 au lieu de +2,6. Cause : `GridManager.TagNewEvents` remet à l'échelle les événements d'un fertilizer (niveau + bonus de maturation/sève/résonance) et arrondissait `Amount` à l'entier ; `PlacementResult.Mult` lit `PreciseAmount ?? Amount`, donc l'arrondi comptait dans le total. Correction (Core) : un événement `MultBonus` additif sans `PreciseAmount` en reçoit un (valeur exacte × facteur) avant l'arrondi de `Amount`, donc +2 à ×1,3 vaut bien +2,6 dans le total et dans la bulle d'affichage. Les multiplicateurs `xN` ne changent pas (ils gardent l'arrondi actuel).
- Test ajouté (`Macon_WithAThirtyPercentBonus_AddsTwoPointSixMult_NotRoundedToThree`). `dotnet test` : 660 réussis. Effet d'équilibre : tous les +Mult additifs avec bonus sont désormais exacts (avant, arrondis, parfois au-dessus) ; une mesure du simulateur (400 parties) serait à refaire si l'équilibre semble bouger.

## 2026-11-19 — Le Mult n'est jamais arrondi (règle de l'auteur)
- Suite du bug Mason : « ça ne devrait jamais être arrondi ». Tous les événements de Mult gardent leur valeur exacte dans `PreciseAmount`, que le calcul de `PlacementResult.Mult` lit avant `Amount` : `TagNewEvents` (+Mult additifs **et** multiplicateurs xN remis à l'échelle par niveau/bonus ; avant, xN arrondissait), `AddRunStateMultBonus` (le drapeau `whole` arrondissait : il ne sert plus qu'à garder `AdditiveMultBonus`, champ agrégé entier lu par d'autres codes et les tests), `AddRunStateMultiplier` et Chasseur de tempête (xN exact). Les textes « Active : +N Mult » des fertilizers d'état de run utilisent `FormatMultDisplay` (entier si proche, sinon une décimale) au lieu de `RoundToInt`.
- Ce qui reste entier : `Amount` (affichage de secours), les points (chips) et le Pollen, qui n'étaient pas visés ; le score total est toujours arrondi une seule fois à la fin. `dotnet test` : 660 réussis. L'équilibre peut bouger légèrement (mesure du simulateur à refaire sur 400 parties si besoin).

## 2026-11-19 — Cadre d'aperçu de ligne complète lisible et dessiné
- Retour de l'auteur : le contour jaune d'aperçu d'une ligne qui va se compléter n'avait pas le style du reste et contrastait mal. `GridView.BuildLineClearBorder` utilise maintenant un cadre creux dessiné à la main (`Icons/LineClearFrame.png`, 9-slice, `Design/Notebook/generate_lineclear.py`) : trait d'encre extérieur + trait orange vif à l'intérieur, lisible sur le papier et sur toutes les couleurs de tuile. Les quatre barres dorées restent en repli si l'image manque. Non vérifié dans Unity.

## 2026-11-19 — Mesure d'équilibre après « le Mult n'est jamais arrondi »
- Planner profondeur 2, 400 parties, graine 1, par challenge : Spring 12,0 % (avant ≈ 10), Winter 13,8 % (≈ 10), Summer 3,5 % (≈ 4), Autumn 15,3 % (≈ 17), Orchard 5,5 % (≈ 5), Greenhouse 6,0 % (≈ 6) ; 0 partie bloquée. Les écarts restent dans le bruit (±4 points), sauf Winter (+3,8) à surveiller : aucune retouche d'équilibre. `CLAUDE.md` mis à jour.

## 2026-11-20 — Warden Sprout : protection tant que la tuile existe
- Retour de l'auteur : le texte promettait une immunité pour la manche, alors que l'effet voulu est « libère et immunise les 4 parcelles autour, jusqu'à ce que la tuile soit détruite ». Avant, `CleanseAndShield` posait `Cell.IsImmune` sur les 4 voisines pour le reste de la manche, même Warden détruit.
- Maintenant (Core) : Warden libère toujours les 4 parcelles à la pose (`CleanseAndShield(..., shield: false)`) mais ne pose plus `IsImmune` ; l'immunité est dérivée par `GridManager.IsPlotImmune(pos)` (la parcelle est immune elle-même — Aegis — ou une tuile remplie portant Warden occupe un voisin orthogonal). Elle cesse dès que la tuile est détruite (`ClearFill` efface la trait d'origine). Les effets ennemis (verrous, glace, poison, contamination) consultent `IsPlotImmune`. Aegis ne change pas (immunité de sa parcelle pour la manche).
- Textes : « …immune while it stays on the board. » (définition, infobulle, commentaire, `PROGRESSION.md`). Test ajouté (`Warden_ProtectsItsFourPlotsOnlyWhileItsTileIsOnTheBoard`), test existant adapté. `dotnet test` : 661 réussis.

## 2026-11-20 — Ordre des fertilizers rendu lisible (flèches de chaîne + textes)
- Question de l'auteur : comment expliquer l'effet du 2e fertilizer vers le 3e, la grille 2×2 le plaçant en dessous, pas « à droite » ? La sève passe de n à n+1 dans l'ordre des numéros ; « on its right » était faux au retour à la ligne. Textes : « feeds X, the next fertilizer (N) » (sève) et « follow each other in the order (a and b) » (résonance).
- Nouveau `ChainArrow` : une flèche pointillée dessinée à la main (`Icons/ChainLine.png` + `ChainHead.png`, `Design/Notebook/generate_chain.py`) relie chaque fertilizer au suivant (1 → 2 → 3 → 4), derrière les badges et les puces de Roots, recalculée à chaque image (échange, glisser) ; elle traverse en diagonale au retour à la ligne, ce qui montre que l'ordre, pas la position, compte. Masquée si les badges sont trop proches (< 18 px de trait). Reconstruite avec les liens de Roots (`BuildRootLinks`). Non vérifié dans Unity.

## 2026-11-24 — Transition « page tournée » entre la manche et la boutique
- Demande de l'auteur : la coupe était brusque entre le jeu et la boutique. Nouveau `PageTurn` : une feuille de papier au bord d'encre (et ombre portée) glisse depuis la droite et couvre l'écran (0,26 s), l'échange se fait dessous, puis elle sort par la gauche (0,3 s) ; les clics sont bloqués pendant ce temps ; avec « mouvement réduit », l'échange est immédiat. Vitesse suivant `GameSpeed.AnimationDelta`. Utilisée dans les deux sens : après le résumé de manche (`ShowRoundSummaryThenShop`, la boutique s'ouvre derrière la page) et en quittant la boutique (`OnLeaveShopRequested` : le Core passe à la manche tout de suite, la mise en place de l'affichage se fait derrière la page). L'entrée existante de la boutique (fondu et lumière chaude) continue derrière. Non vérifié dans Unity.

## 2026-11-24 — Page tournée plus riche ; objets de la boutique relevés
- Transition (retour de l'auteur : « trop plain ») : `PageTurn` envoie deux feuilles : une feuille verte de crayon (hachures, fleur) menée par Sprig qui court en tête (3 dessins, `SpriteFlipbook` dossier `Characters`), suivie 0,12 s plus tard d'une page de cahier (lignes, marge, doodles, bord d'encre ondulé) ; l'échange se fait sous la page, qui repart la première, la feuille verte ensuite. Art : `Icons/PageTurn_Green.png` et `PageTurn_Paper.png` (`Design/Notebook/generate_page.py`, `.meta` à guid neuf). Durées 0,3 s à l'aller, 0,34 s au départ. Repli en aplat si l'image manque.
- Boutique : les objets des étagères (Blister et Workshop) reposaient sur la face avant de la planche, donc trop bas. Le dessus de l'étagère (14 px) est maintenant au niveau de leurs pieds : étagère abaissée de 11 px (`+ 6` → `- 5`, aussi dans `_shelfLayout` pour que l'écran de choix suive). Non vérifié dans Unity.

## 2026-11-24 — Seed bag : un onglet par couleur
- Retour de l'auteur : le Seed bag devenait illisible avec les Jokers (5 sections empilées : les cartes tombaient à leur hauteur minimale et les mini-pièces à ~14 px). `DeckView` : une rangée d'onglets (un par couleur présente : Poppy, Iris, Sunflower, Fern, Joker, avec leur total, cibles ≥ 56) et une seule couleur affichée à la fois, en 4 colonnes de grandes cartes (jusqu'à 250×200, pièces de 46 px au lieu de 27, ~2 rangées) ; l'onglet choisi est mémorisé pendant la partie. Les en-têtes de section disparaissent (l'onglet les remplace). Non vérifié dans Unity.

## 2026-11-24 — Transition : gribouillis et fleurs qui remplissent l'écran, plus rapide
- Retour de l'auteur : encore trop lente ; idée de gribouillis et de fleurs qui remplissent progressivement l'écran. `PageTurn` (réécrit) : 45 images de `Icons/Doodles/Doodle_0..7` (spirale, zigzag, tourbillon, fleurs rose/jaune/bleue, étoile, feuille ; `Design/Notebook/generate_doodles.py`, `.meta` à guid neuf) apparaissent en vague de gauche à droite (rebond), le papier se remplit dessous ; l'échange a lieu écran couvert, puis la même vague les fait repartir. Durées : ~0,32 s pour couvrir, 0,02 s de pause, ~0,32 s pour découvrir (≈ 0,66 s au total, contre ≈ 1,0 s pour les feuilles). Les feuilles `PageTurn_Green/Paper` sont supprimées. Reste réglable (`WaveSeconds`, `PopSeconds`). Non vérifié dans Unity.

## 2026-11-24 — Transition : plus lente à l'apparition ; utilisée après le choix de challenge ; plus de balayage au menu
- `PageTurn` : vague 0,18 → 0,34 s et rebond 0,14 → 0,22 s (≈ 0,56 s pour couvrir, autant pour découvrir).
- La page tournée joue aussi après le choix d'un challenge (`OnChallengeChosen`) et après « Continue saved run » (`OnContinueRequested`) : la manche est installée derrière la page.
- Le balayage de tuiles entre le menu principal et l'écran de choix de challenge est retiré : « Play » charge directement la scène (`MainMenuBootstrap.OnPlayClicked`) et le sélecteur s'affiche tout de suite (`GameBootstrap`). `MainMenuTransitionView` et ses tuiles `Tiles/Sweep` restent dans le projet, plus appelés. Non vérifié dans Unity.

## 2026-11-24 — Menu → choix de challenge : aucune transition
- Retour de l'auteur : en cliquant sur Play, le menu disparaissait puis le sélecteur apparaissait en fondu, ce qui faisait une drôle de transition ; il ne doit y en avoir aucune. `ChallengeSelectView.Show(metaStats, instant)` : `instant` saute le fondu (alpha à 1 tout de suite) ; `GameBootstrap` l'utilise à l'ouverture de la scène de jeu. Les autres ouvertures (nouvelle partie après une fin de run, etc.) gardent leur fondu. Non vérifié dans Unity ; il peut rester un bref écran vide pendant le chargement de la scène elle-même, que le code ne peut pas masquer.

## 2026-11-24 — Onglet « Sunflower 8 » sur une seule ligne
- Capture de l'auteur : le libellé long de l'onglet Sunflower passait sur trois lignes et débordait. Libellés d'onglet sans retour à la ligne (`horizontalOverflow = Overflow`) et taille de départ 15 (au lieu de 18) avant le facteur de texte ; `bestFit` conserve un minimum de 10. Non vérifié dans Unity.

## 2026-11-24 — Onglets du Seed bag : « Nom - nombre »
- Demande de l'auteur : un tiret entre le nom de la couleur et le nombre (« Poppy - 8 »). Non vérifié dans Unity.

## 2026-11-25 — Plan « rendre le jeu plus rejouable » : ce qui est fait
- **Pourquoi j'ai marqué** : après le calcul du Mult d'une pose, un récapitulatif flotte au-dessus du total : « Mason +2.6 · Dew x2 » (chaque fertilizer qui s'est déclenché et ce qu'il a ajouté), via `FeedbackLayer.SpawnPopup` pour ne pas toucher à la mise en page de la colonne (la ligne d'état est masquée). `GameBootstrap.Placement`.
- **Un but après la victoire** : `UnlockState.NextGoals(n)` (Core, testé) liste les déblocages cumulatifs les plus avancés ; l'écran de fin (victoire et défaite) ajoute « Next: X - condition (valeur/seuil) | Y - … » à côté de « New in your collection ». 662 tests réussis.
- Déjà en place (inchangé) : montée de pitch et accélération de la séquence de score (`PlayComboTick`, `ComboSpeedupFactor`) ; catégories colorées sur les sacs (bande), l'infobulle et la Collection.
- **Non fait** : Undo d'une pose (décision de conception encore ouverte, voir CLAUDE.md) et un pari par manche (nouvelle règle de jeu : à décider avec l'auteur).
- **Constat du simulateur** (planner, 400 parties, Spring) : 31 % des parties meurent en manche 2 et 31 % en manche 4 (Basic + Locker), alors que le taux de réussite des manches 5 à 12 est de 83-100 %. Ce n'est pas un manque de diversité : les fertilizers des victoires sont variés (GrandFormat, Multitude, Tourbillon, Matinal, Jardinier, Diagonale…, aucun ne domine), mais le Locker crée un mur très net. À arbitrer avec l'auteur.

## 2026-11-25 — « Quelque chose se produit » : les événements (première version)
- Demande de l'auteur : un pari entre les manches, appelé « événement » ; **toutes les 3 manches**, les événements peuvent **tout** toucher, et passer son chemin est **gratuit mais peut avoir de petits effets secondaires**.
- Core : `Events/RunEvent.cs` (effets, issues pondérées, options, `Describe()` qui écrit tout seul chaque coût et chaque probabilité), `Events/EventCatalog.cs` (8 événements, ids sauvegardés), `RunManager.Events.cs`. Effets : Pollen (±), fertilizer gagné/perdu/monté d'un niveau, graine Joker, graines retirées, **graines de la manche suivante** et **PV des ennemis de la manche suivante** (indexés par numéro de manche : ils expirent seuls). La dernière option est toujours « Walk on » : gratuite, avec parfois un petit effet (Pollen, graines ou PV ennemis seulement, vérifié par un test).
- Au passage en boutique, un événement est tiré (un que la run n'a pas encore vu ; tous revus, la liste repart) et **verrouille la boutique** (achats, reroll, départ) jusqu'à la réponse. Une option dont le coût est impossible est grisée (« Needs N Pollen ») ; un effet aléatoire qui ne peut pas s'appliquer ne fait rien. Sauvegarde : l'événement en attente, les événements vus et les effets de la manche suivante sont dans `RunSnapshot` (lignes optionnelles, anciennes sauvegardes lisibles).
- `RunManager.EventsEnabled` (faux par défaut : tests, simulateur et outils qui enchaînent les manches ne sont pas bloqués ; vrai dans le jeu via `BeginRun`). Simulateur : `--events` fait répondre le bot au hasard (aucun jeu malin, règle « pas de guidage »).
- Présentation (non vérifiée dans Unity) : `EventView` (carte sur papier, histoire, 3 options avec leurs chances, résultat puis Continue), ouverte après l'ouverture de la boutique (`ShowPendingEvent`), page tournée comme transition.
- Tests : 8 nouveaux (`EventTests`) ; `dotnet test` : 670 réussis. Mesure d'équilibre avec événements à venir.

## 2026-11-25 — Mesure d'équilibre avec événements (bot au hasard)
- Planner profondeur 2, 400 parties, graine 1, `--events` (le bot répond au hasard à chaque carte) : Spring 13,0 % (sans événements : 12,0 %), Winter 11,3 % (13,8 %) ; manches moyennes franchies 4,21 (4,13) et 3,81 (3,98). Écarts dans le bruit (±4 points) : les événements ne déséquilibrent pas le jeu en moyenne, avec une réponse aveugle. Un joueur qui choisit avec réflexion fera mieux ou moins bien selon les cartes ; non mesuré.

## 2026-11-25 — Fertilizers : des cartes à grande image au lieu de sacs
- Retour de l'auteur : les sacs étaient difficiles à identifier sans ouvrir l'infobulle (motif minuscule dans une petite fenêtre) ; il voulait quelque chose de complètement différent, toujours distinct des sprouts. `Design/Notebook/generate_cards.py` redessine les 137 icônes de `Icons/Fertilizers` (mêmes noms/tailles) en **cartes** : cadre = RARETÉ (crème / bleu / orange / or, éclats pour Legendary), grand motif dans un panneau crème (environ 65 % de l'icône contre 40 %), ruban en bas = couleur de la CATÉGORIE (trois points de couture, pas de texte). Les sprouts restent des glyphes nus : un cadre de carte désigne toujours un fertilizer. `generate_bags.py` reste pour mémoire. Non vérifié dans Unity (positions des pastilles de maturation, du niveau et des liens à revoir sur la nouvelle silhouette).

## 2026-11-25 — Mode « gribouillis » (scratch) de la bibliothèque d'encre ; cartes de fertilizers dedans
- Demande de l'auteur : un style encore plus gribouillé, « scratch ». `Design/Notebook/ink.py` : `D(seed, scratch=True)` triple le contour (trois passes de largeurs décroissantes et de tremblé croissant), augmente le décalage du crayon et ajoute des **hachures de crayon** (traits courts en diagonale, découpés à la forme, à 22 % d'opacité) dans chaque aplat. Option, désactivée par défaut : les autres ressources ne changent pas. `generate_cards.py` l'utilise (et l'ondulation du motif passe de 2,5 à 4) : les 137 cartes de fertilizers sont régénérées en gribouillis. Non vérifié dans Unity. Étendre le mode au reste (cadres, tuiles, icônes) demanderait de régénérer ces jeux d'images.

## 2026-11-25 — Premières manches trop longues : outils de mesure (valeurs à venir)
- Constat de l'auteur : les premières manches sont trop longues. Une manche finit quand les ennemis sont battus (pas au quota). Mesure du planner (Spring, 150 parties) : manche 1 = 16,9 poses en moyenne (5-23), manche 2 = 20,1, manche 3 = 16,9 (budget 24-28).
- Outils : le simulateur affiche « Placements in a cleared round » (moyenne, min-max par manche) ; `ScoringConstants.EarlyRoundHpFactors` (facteur de PV des manches 1-3, pour l'instant 1/1/1 : aucun changement de jeu) appliqué dans `EnemyHpScaleFor` ; option `--early a,b,c` pour essayer des valeurs. `dotnet test` : 670 réussis.

## 2026-11-25 — Manche 1 raccourcie (PV des ennemis ×0,5)
- Mesure (planner, Spring, 400 parties, graine 1), poses moyennes dans une manche franchie, manche 1 / 2 / 3 : réglage actuel 16,7 / 19,7 / 17,1 (victoires 12,8 %) ; PV ×0,5/0,7/0,85 → 9,6 / 18,4 / 16,3 (8,0 %) ; ×0,4/0,6/0,8 → 7,9 / 17,8 / 16,2 (10,3 %) ; ×0,5/0,85/1 → 9,6 / 19,2 / 17,4 (9,5 %) ; ×0,5/1/1 → 9,6 / 19,9 / 17,1 (9,0 %).
- Constat : réduire les PV ne raccourcit que la manche 1 (−43 %) ; les manches 2 et 4 restent longues parce que le Locker (verrous qui gênent la pose) les rallonge, pas les PV (31 % des parties y meurent déjà). Choix : `EarlyRoundHpFactors = { 0.5, 1, 1 }`, le plus simple et le plus efficace. Les victoires baissent d'environ 4 points (dans le bruit, mais à surveiller) : les parties arrivent plus nombreuses à la manche 4 sans avoir eu le temps de s'équiper.
- À décider avec l'auteur : le mur du Locker en manches 2 et 4 (longueur et mortalité). `dotnet test` : 670 réussis.

## 2026-11-25 — Budget de graines de la manche 1 : mesuré, inchangé
- Demande de l'auteur : adapter le nombre de graines de la manche 1 à la manche raccourcie (PV ×0,5). Mesure (planner, Spring, 400 parties, graine 1, `--budget1`) : budget 24 → victoires 9,0 %, Pollen gagné 341 ; 18 → 7,3 %, 294 ; 16 → 6,5 %, 292 ; 14 → 7,8 %, 293. La manche 1 dure 9,6 poses (max 15) dans tous les cas : le budget n'est qu'un plafond. Le réduire fait perdre du Pollen (chaque graine non utilisée en rapporte 1) et des victoires, sans raccourcir la manche. Décision : **budget de la manche 1 inchangé (24)**. Si l'auteur veut quand même un compteur plus bas, compenser le Pollen perdu (≈ −50) ailleurs.

## 2026-11-25 — Première manche : 20 graines (compteur 20 / 20) + prime de Pollen (réglage en cours)
- Demande de l'auteur : le compteur « 30 / 30 » de la manche 1 doit être 20. `RunConfig.FirstRoundBudget = 20` : `ChallengeDefinition.BudgetFor(0)` renvoie 20 pour tous les challenges (les manches suivantes gardent leur budget). La mesure précédente (`--budget1`) avait montré qu'un budget plus bas coûte ≈ 50 Pollen et ≈ 2 points de victoire (chaque graine inutilisée rapporte 1 Pollen) : prime `RunConfig.FirstRoundPollenBonus` (30 provisoirement, statique pour le simulateur, option `--r1pollen`) payée à la fin de la manche 1, affichée dans le résumé avec le Pollen de challenge. Test adapté. `dotnet test` : 670 réussis. La valeur de la prime sera fixée avec les mesures en cours.

## 2026-11-25 — Prime de Pollen de la manche 1 : 30 retenu
- Mesure (planner, Spring, 400 parties, graine 1, manche 1 à 20 graines et PV ×0,5) : prime 0 → victoires 7,8 % ; 20 → 10,8 % ; 35 → 13,5 % ; 50 → 13,8 %. Avant la série de changements (30 graines, PV ×1) : 12,8 %. **`FirstRoundPollenBonus = 30`** (entre 20 et 35) retrouve ≈ 12-13 %, avec une manche 1 de 9,6 poses au lieu de 16,7 et un compteur de 20. Aucune retouche de valeur.

## 2026-11-25 — La prime de la manche 1 a sa propre ligne
- Capture de l'auteur : le résumé de la manche 1 affichait « Season bonus +30 » alors que la manche n'a que 20 graines (la prime de compensation était fondue dans le Pollen de challenge). `RoundSummary.FirstRoundPollen` (nouveau) : ligne distincte « First round bonus » (« Season bonus » ne montre plus que le bonus propre du challenge). Test du résumé adapté ; `dotnet test` : 670 réussis. Le montant (30) n'est pas changé : voir la mesure ci-dessus ; à rediscuter avec l'auteur s'il le trouve incohérent.

## 2026-11-25 — Fin de manche : seul le compteur de graines se vide en « +1 »
- Retour de l'auteur : l'animation de « +1 » en fin de manche prêtait à confusion (elle comptait aussi la prime de la manche 1 et le bonus de saison : le compteur de graines descendait depuis un nombre qui n'était pas les graines restantes). `PlayRoundEndLueurBonusSequence` ne vide maintenant que les **graines inutilisées** (`PiecesRemainingThisRound`, un « +1 » chacune, le compteur va jusqu'à 0) ; le reste du bonus (« First round bonus », « Season bonus », Pollen de fertilizers) n'est plus animé là : il figure comme ligne du tableau récapitulatif, et le Pollen affiché saute à la valeur exacte au moment où le résumé s'ouvre. Sans graine restante, on passe directement au résumé. Non vérifié dans Unity.

## 2026-11-25 — Ruban des cartes = couleur exacte de la catégorie de l'infobulle
- Retour de l'auteur : la couleur du ruban des cartes de fertilizers ne correspondait pas à celle de la case de catégorie de l'infobulle (ex. Jardinier : ruban vert, case « Neighbors » bleue). `generate_cards.py` utilisait une ancienne palette pastel (`CAT`) ; il lit maintenant `CAT_COLORS` de `generate_icons.py`, qui reprend `ModifierVisualDefaults.CategoryColors` (Voisinage #65aed6, Couleurs #f0b38d, Connexions #a4ebcc, Destruction #b56d7f…). Les 137 cartes sont régénérées. Non vérifié dans Unity.

## 2026-11-25 — Le style « gribouillé » des cartes de fertilizers devient le style de tout le jeu
- Retour de l'auteur : les cartes de fertilizers ont exactement le style voulu ; le reste doit s'y adapter. `Design/Notebook/ink.py` : `D(seed, scratch=True, hatch=True)` — le mode gribouillis (contour en trois passes, crayon décalé, hachures de crayon) est maintenant **le défaut** ; les sprites étirés en 9-slice (boutons, cartes, barres) gardent le triple contour mais pas les hachures (elles s'étireraient). `inkify.py` : le filtre passe à trois contours déplacés de poids décroissant + une texture de crayon rayée dans les formes.
- Régénérés avec ce style : cadres, boutons, barres, badges, tuiles (+ images de flipbook, case vide, balayage), pétales et attaques, créatures d'ambiance, fleurs de boutons, Sprig (4 poses et leurs variantes), logo du titre (3 dessins), marqueurs (croissance, racines, glace, croix invalide, poison, pollen, bouclier ×3, cadre de ligne, flèches de chaîne), gribouillis de transition, décors de challenge ; via `inkify.py` : ennemis (+ variantes), météo, glyphes d'upgrades (re-ajustés), badges de sprouts, objets du Workshop, pancartes, cartes mystère, icônes de challenge.
- Boutique : nouvelles images `Icons/ShelfTop`, `ShelfFront` et `ShopAwning` (`generate_shop.py`) ; `ShelfArt.Decorate` et `BuildStallBackdrop` les utilisent (anciennes barres plates en repli).
- Non vérifié dans Unity. Restent en aplats de code : fonds d'écrans plein cadre, quelques panneaux construits en couleurs unies.

## 2026-11-25 — Menu principal refait (analyse des menus concurrents)
- Constat : quatre boutons égaux en rangée (aucune hiérarchie), pas de « Continue » (la reprise n'était proposée qu'après « Play »), aucune information de progression, un bouton Exit sans effet sur une page web ou un iPad, un Sprig purement décoratif. Comparaison faite de mémoire avec Balatro (liste courte, Play dominant, fond vivant), Slay the Spire/Peglin (Continue en tête), Block Blast (un gros bouton Play, meilleur score visible), Vampire Survivors (progression dès l'accueil).
- `MainMenuView` : une colonne sous le logo. Sans partie sauvegardée : **Play** (grand, or) au-dessus de **Collection**. Avec une partie : **Continue** (grand, vert, avec « Spring - round 4 » ou « shop after round N ») en tête, **New run** et **Collection** côte à côte dessous. Les réglages deviennent un engrenage en haut à droite (`Icons/Gear.png`, `Design/Notebook/generate_gear.py`). **Exit supprimé.** Une ligne de progression sous les boutons : meilleur score, nombre de parties, prochain déblocage (« Next: X 820/1500 », `UnlockState.NextGoals`). Un toucher sur Sprig le fait sauter et fêter tout de suite.
- « Continue » depuis le menu charge la scène de jeu avec `GameBootstrap.ContinueFromMenu` : la partie reprend directement (`ResumeSavedRun(animate: false)`), sans écran de choix ni transition. Les données du menu (`MetaStatsFileStore`, `RunSaveStore`) sont lues dans un `try` : une sauvegarde abîmée n'empêche pas le menu de s'ouvrir. Non vérifié dans Unity (code de présentation seulement).

## 2026-11-25 — Fond du menu animé : une page de cahier vivante
- Demande de l'auteur : animer le fond du menu. Nouveau `MenuDoodleLayer` (posé par `MainMenuBootstrap` entre le fond animé existant et le menu) : 16 gribouillis de crayon (`Icons/Doodles` : fleurs, spirale, zigzag, étoile, feuille) qui montent lentement, ondulent, tournent, pulsent et « bouillent » (saut de 1,5° toutes les 0,16 s, comme le flipbook du titre), à 50 % d'opacité derrière le logo et les boutons. Un **toucher sur la page vide** fait éclore une fleur (grandit, tourne, s'efface) avec cinq pétales qui s'éloignent ; les boutons gardent leurs touchers (la couche est derrière eux). Avec « mouvement réduit », les gribouillis restent immobiles et la fleur apparaît sans mouvement. Non vérifié dans Unity (code d'affichage).

## 2026-11-25 — Menu : corrections après la capture de l'auteur
- « New run » passait sur deux lignes et débordait du bouton (taille 33 ×1,25 dans un bouton de 200 px) : libellés des boutons secondaires sur une seule ligne (`horizontalOverflow = Overflow`), taille 22 avec une partie sauvegardée. Sur « Continue », le titre et la ligne « Spring - shop after round 1 » se chevauchaient : le titre est remonté (marge basse de 34 px) et le détail redescendu. Gribouillis du fond moins présents (opacité 38 % au lieu de 50 %, 60 à 120 px au lieu de 70 à 150). Non vérifié dans Unity.

## 2026-11-25 — Reprise dans la boutique : plus de résumé vide
- Bug (capture de l'auteur) : « Continue » sur une partie sauvegardée en boutique ouvrait d'abord un résumé « Round 0 cleared » avec des 0 partout, puis la boutique. Cause : la reprise passait par `HandleStateTransition(AwaitingShop)`, qui affiche le résumé de la manche, absent d'une partie reprise. `ResumeSavedRun` ouvre maintenant directement la boutique (et son événement en attente, s'il y en a un). Non vérifié dans Unity.

## 2026-11-25 — « Continue » depuis le menu : la boutique s'ouvrait décalée
- Bug (capture de l'auteur) : en reprenant une partie sauvegardée en boutique depuis le menu, la boutique s'ouvrait mal dimensionnée (panneaux latéraux coupés, contenu décalé) : elle était ouverte pendant la toute première image de la scène, avant la première mise en page du canvas. `GameBootstrap` affiche maintenant le sélecteur tout de suite (il couvre l'écran), puis `ResumeSavedRunAfterLayout` attend deux images et force la mise à jour des canvas avant de reprendre la partie. Non vérifié dans Unity.

## 2026-11-25 — Icône de Pollen : une boule de gribouillis animée
- Retour de l'auteur : l'icône (fleur à six bosses) ressemblait à un virus ; elle doit être une boule de gribouillis animée. `Design/Notebook/generate_pollen.py` dessine `Icons/Pollen.png` + `Pollen_1/_2` : une boule de crayon jaune remplie de boucles gribouillées (jaune foncé, clair), cernée d'encre repassée trois fois, un reflet. `SpriteFlipbook` (dossier `Icons`) alterne les trois dessins sur l'icône du compteur (`HudView`) et celle des étiquettes de prix (`ShopView`) ; les autres emplacements (texte, envolées de pollen) montrent le premier dessin. Non vérifié dans Unity.

## 2026-11-26 — SpriteFlipbook : IndexOutOfRangeException
- Erreur de l'auteur (`SpriteFlipbook.Update`, ligne 75 : `_frames[step]`). La cause exacte n'a pas pu être reproduite (le code ne produit un indice invalide que si le tableau de dessins n'a pas 3 éléments ou si l'horloge est négative) ; correction défensive : l'indice est calculé avec un modulo toujours positif, ramené à 0 s'il dépasse le tableau, et un dessin manquant (détruit) laisse l'image telle quelle. Un flipbook ne fait que décorer : au pire, il reste sur son premier dessin. Non vérifié dans Unity.

## 2026-11-26 — Icône de Pollen en ligne : jamais plus large que son vide
Le bouton « Reroll 5 » montrait l'icône qui chevauchait le chiffre (taille = 1,35 × la ligne, avec le texte agrandi de 25 %). Le vide laissé au texte passe à 5 espaces insécables et l'icône est plafonnée à la largeur de ce vide et à 1,1 × la hauteur de ligne. Non vérifié dans Unity.

## 2026-11-26 — Icône de Pollen animée dans le texte
Les icônes de Pollen intégrées au texte (bouton Reroll, tooltips, météo, cartes) reçoivent un `SpriteFlipbook` (dossier « Icons »), comme le compteur de Pollen. Mouvement réduit respecté. Non vérifié dans Unity.

## 2026-11-26 — Hurricane : la case d'arrivée reste vide jusqu'à l'atterrissage
Les cases d'arrivée n'étaient vidées qu'une fois (`ShowCellsAsEmpty`) : le moindre redessin pendant la séquence (score, lignes, etc.) les remontrait avant le vol. Elles passent par `HoldHiddenCells` (maintien à travers tous les redessins), levé case par case à l'atterrissage dans `PlayTileFlights`. Non vérifié dans Unity.

## 2026-11-26 — Mur du Locker (Bramble) : plus de graines aux manches 2 et 4
- Constat (planner, profondeur 2, 400 parties, graine 1, Spring) : réussite de la manche 2 = 66 %, de la manche 4 = 56 % (Basic + Locker, puis + Poisoner).
- Essais : minuterie du second verrou 6 → 9 graines (`EnemyTickInterval`) : 68 % / 55 %, aucun effet. PV de Bramble 600 → 450 : 71 % / 57 %, peu d'effet. Le goulot est le nombre de graines (les verrous empêchent les lignes), pas les PV.
- Retenu : `RunConfig.PieceBudgets` manche 2 : 28 → 32, manche 4 : 26 → 30. Réussite 74 % (manche 2) et 64 % (manche 4). Les verrous, PV et textes sont inchangés.
- Victoires du planner (400 parties) : Spring 15 %, Winter 12,5 %, Summer 7 %, Autumn 16 %, Orchard 8 %, Greenhouse 6,75 %. Spring et Summer montent un peu (bruit ±4 points) ; à surveiller, `LateHpMultiplier` reste le levier si on veut redescendre.
- `dotnet test` : 670 réussis.

## 2026-11-26 — Sprig sans bras ni jambes
Nouveau dessin (`Design/Notebook/generate_sprig.py`) : une graine dodue avec une pousse à deux feuilles, posée dans un petit monticule de terre ; l'expression passe par le visage, les feuilles (tombantes quand il est triste) et un saut avec écrasement/étirement (Cheer). Mêmes noms de fichiers (`Characters/Sprig_*`, Happy et Cheer en 3 dessins pour le flipbook). Non vérifié dans Unity (cadrage dans le menu, les bulles et le chargement à juger).

## 2026-11-26 — Sprig en pot de fleur
Le Sprig « graine » est remplacé par un pot de fleur en terre cuite (corps évasé, rebord, terre visible) avec la pousse à deux feuilles qui en sort et le visage sur le pot ; toujours sans bras ni jambes. Saut avec étirement pour Cheer, feuilles tombantes pour Sad. Mêmes fichiers `Characters/Sprig_*`. Non vérifié dans Unity.

## 2026-11-28 — Premières minutes : relecture du guide de Sprig et de la première boutique
- Relecture du guide de première partie (`BuildSprigGuide`) avec l'œil d'un joueur d'iPad : « Hover a pest » (pas de survol au tactile), « click » partout, aucune mention du budget de graines (alors qu'une manche se perd quand il tombe à zéro) ni de la formule points × Mult, et rien à l'arrivée dans la première boutique.
- Corrections : les textes passent par `MobileSetup.IsTouchDevice` (tap / click, « Tap a pest » / « Hover a pest », « Tap to continue » dans la bulle de Sprig, message de début de manche, message de sélection d'une graine) ; deux étapes ajoutées au guide (points × Mult, graines restantes) ; première boutique : une bulle de Sprig, une seule fois (`ShopTipPrefsKey`), sautée quand un événement ouvre la boutique. Non vérifié dans Unity (cibles des flèches du guide et durée des bulles à juger).
- Mesure (Spring, 400 parties, graine 1) : planner : manche 1 réussie à 100 %, manche 2 à 74 %. Joueur au hasard (proxy d'un débutant très faible) : manche 1 à 100 %, **manche 2 à 45 %**, manche 3 à 52 %, manche 4 à 22 %. Le premier mur d'un débutant est la manche 2 (Bramble). Pas de changement d'équilibre fait : à arbitrer avec l'auteur (Spring est le didacticiel).

## 2026-11-28 — Pas d'Undo
Décision de l'auteur : le jeu n'aura pas d'Undo d'une pose. Le point ouvert est retiré (voir `CLAUDE.md`).

## 2026-11-28 — Corrections de la passe QA (`docs/qa/QA-2026-11-28.md`)
- **Ordre du Mult des tuiles (M1)** : le +Mult d'une tile upgrade (`AddTileMult`) porte maintenant l'index -1 : il compte **avant tous les fertilizers**, quelle que soit leur place. Avant, il comptait après le fertilizer du slot 0 mais avant les autres (Keystone +5 avec Islet ×2 : 7 ou 12 selon le slot). Le tri des événements de Mult est stable (position d'émission en cas d'égalité), dans le Core et dans la popup de récapitulation.
- **Événements (m1, m2, m3, C1, C2, C3)** : seules les issues qui peuvent arriver sont affichées et tirées (`EventOptionOutcomes`, `DescribeEventOption`) : plus de « gain a random fertilizer » avec 4 emplacements pleins ni de niveau gagné sans fertilizer ; une option dont rien ne peut arriver est grisée, avec la raison écrite (`EventOptionBlockedReason`). « Swap a fertilizer » ne rend plus le fertilizer perdu (`_eventLostModifiers`). Pourcentages arrondis au plus grand reste (somme 100). Textes : « lose N random seeds », « a random Joker seed », plus de « lose 0 Pollen », singulier de « 1 fewer seed ».
- **Reprise (m5)** : une tile upgrade retirée du jeu dans une boutique sauvegardée devient un emplacement vide au lieu de planter `Continue`.
- **Niveau 4 (m4)** : « une graine de moins par manche » s'applique aussi à la manche 1 (19 au lieu de 20). `PieceBudgetBonus` du challenge reste ignoré en manche 1 (voulu : la manche 1 est courte pour tout le monde).
- **Pollen de fin de manche (m6)** : le compteur du jeu ne démarre plus augmenté du Pollen des récoltes de fertilizers (`RunManager.LastRoundGrowthPollen`), que la boutique annonce elle-même.
- **Texte tactile et guide (C4, C5, C6)** : « Press H » devient « Open Menu, then Rules » au tactile ; « Click again », « Show seed bag (Tab) », « Drag or click » passent par `MobileSetup.IsTouchDevice` ; les règles mentionnent la prime de première manche et les événements ; Sprig explique les événements la première fois (une fois, `EventTipPrefsKey`) ; un événement qui fait perdre le pledge Minimalist le dit une fois (`_pledgesNotedBroken`). Non vérifié dans Unity.
- Mesure (planner, 400 parties, graine 1) : inchangée (Spring 15,3 %, Winter 12,5 %, Summer 7,3 %, Autumn 16 %, Orchard 8 %, Greenhouse 6,8 %). `dotnet test` : 678 réussis (8 tests ajoutés). Fuzz `--check --events --endless` : propre.

## 2026-11-28 — Documentation remise à jour
- `GDD.md` : 133 fertilizers, 89 tile upgrades, plus de Stars (pledges listés en fin de run, sans récompense chiffrée), première manche raccourcie (20 graines, prime de 30 Pollen), événements « Something happens » toutes les 3 manches.
- `GLOSSARY.md` : ligne Stars remplacée. `BALANCE.md` : 12 rounds (plus 15), tableau des challenges recopié de `ChallengeCatalog` (`EnemyHpMultiplier`, `LateHpMultiplier`, graines en plus), `EarlyRoundHpFactors`, `FirstRoundBudget`, `FirstRoundPollenBonus`, fertilizers de Pollen retirés signalés, passes historiques marquées. `CLAUDE.md` : 678 tests, budgets des manches 2 et 4 (base 32 et 30, +6 en Spring = 38 et 36). Commentaire Stars de `Pledge.cs` corrigé. Wiki régénéré.

## 2026-11-28 — Fertilizer Pack : s'ouvre avec 4 fertilizers, mais on ne prend rien avant d'en vendre un
- Demande de l'auteur : le joueur peut ouvrir un Fertilizer Pack même avec ses 4 emplacements pleins ; il ne peut en prendre un qu'après avoir vendu un fertilizer.
- Core : le pack n'est plus filtré (`IsUpgradeEligible`) ni refusé à l'achat quand le jardin est plein. `ResolvePackModifierChoice` renvoie false **sans fermer le pack** tant que les 4 emplacements sont pleins (avant, il vidait le pack avant de refuser, et le Pollen était perdu). Test `FertilizerPack_CanBeOpenedWithAFullGarden_ButNothingIsTakenUntilOneIsSold` remplace `FertilizerPack_IsNotOffered_WhenTheGardenIsFull`.
- Présentation : l'étagère du Workshop n'affiche plus « Full » pour ce pack ; l'écran de choix dit « Your garden holds 4 fertilizers: sell one in the left panel, then pick one to keep » ; si on confirme quand même avec le jardin plein, un message le rappelle et le choix se rouvre. La vente se fait par le panneau Fertilizers, comme d'habitude. Non vérifié dans Unity (le panneau de gauche doit rester utilisable pendant le choix ; sinon il reste « Skip », qui ne rembourse pas).
- `dotnet test` : 678 réussis. Fuzz et simulateur : propres.

## 2026-11-29 — Choix en manche : cible, outils de jardin, boost par ennemi vaincu, pacte avant la boutique
Demande de l'auteur : plus de choix **à l'intérieur des manches** (pas seulement en boutique). Quatre ajouts :
1. **Choisir le nuisible qu'on frappe** : toucher un nuisible dans la bande du haut le désigne (carte dorée derrière lui) ; sinon le premier vivant (comportement d'avant). Il retombe sur le premier vivant quand la cible meurt. `RunManager.SetTargetEnemy` / `EffectiveTargetIndex`, utilisés par `ApplyDamageToEncounter` et `DamageTargetPredictor`. Un score négatif soigne la cible choisie.
2. **Outils de jardin** (`GardenTool`) : un ceinturon de 2 emplacements, outils à usage unique, utilisables en manche avant de poser une graine : **Shears** (couper une tuile, sans score, pas de tuile verrouillée ni Bastion), **Trowel** (déplacer une tuile vers un plot vide), **Watering Can** (changer une graine de la main), **Scarecrow** (les nuisibles sautent leur prochain Shuffle). Obtenus par le **Tool Pack** du Workshop (3 outils, on en garde 1, 3 Pollen, pas proposé si le ceinturon est plein) ou le boost Toolbox. Sauvegardés (`tools`). Icônes dessinées dans `Design/Notebook/generate_tools.py`.
3. **Boost quand un nuisible tombe et que la manche continue** (`BoostCatalog`) : carte de 3 parmi Sunburst (+4 Mult sur les 4 prochaines graines), Rooted (+1 Mult sur toutes les graines de la manche), Windfall (+3 graines), Second Wind (+1 Shuffle), Pollen Burst (+6 Pollen), Toolbox (un outil, si le ceinturon a de la place). Que des avantages : le choix est celui dont la manche a le plus besoin. Pas de pose possible tant que la carte attend. Le +Mult compte avant les fertilizers (index -1, comme le +Mult d'une tuile).
4. **Pacte avant la boutique** (`PactCatalog`) : à la fin de chaque manche sauf la dernière, une carte de 3 pactes tirés au hasard + « Decline » ; effets fixes, sans hasard, sur la **manche suivante** : Deep Roots (+4 graines, ennemis +25 % PV), Lean Season (−3 graines, ennemis −25 %), Quick Sale (+12 Pollen, ennemis +20 %), Fertile Bargain (6 Pollen, +3 Mult toute la manche), Thin Soil (−2 graines, +4 Mult), Extra Hands (+2 Shuffles, ennemis +15 %), Hard Bargain (+20 Pollen, ennemis +40 %). Les manches 3, 6, 9… gardent l'événement (une seule carte par ouverture de boutique). Sauvegardé (identifiant de la carte, `pactmult`).
- Les cartes (pacte, boost, événement) passent toutes par `EventView` / `RunManager.ResolveEvent` (`EventKind`) ; `EventsEnabled` et `BoostsEnabled` sont faux par défaut (tests, simulateur) et vrais dans le jeu.
- Conseils de Sprig, une fois chacun : viser un nuisible, premier outil, premier boost. Règles (`TutorialView`) mises à jour.
- **Équilibre** (planner, profondeur 2, 400 parties, graine 1, bot qui répond au hasard aux cartes et vise le premier nuisible) : avec les choix, les victoires montaient (Spring 17 %, Winter 14,8 %, Autumn 28 %, Orchard 12,3 %, Greenhouse 9 %). `LateHpMultiplier` relevé : Spring 1,5 → 1,6, Winter 1,7 → 2,0, Autumn 1,65 → 2,2, Orchard 1,7 → 1,82, Greenhouse 1,45 → 2,0 (Summer inchangé, 1,9). Résultat : **Spring 14,3 %, Winter 13,8 %, Summer 7,5 %, Autumn 18,8 %, Orchard 9,8 %, Greenhouse 6,3 %** (dans le bruit de ±4 points des cibles). Le Tool Pack occupe aussi une place du Workshop, ce qui explique à lui seul la baisse de Spring de 15,3 % à 10,5 % sans choix.
- Limite : le bot ne sait ni acheter ni utiliser les outils (sauf le Scarecrow) et ne vise pas intelligemment ; un humain en tirera davantage, surtout de la cible (tuer d'abord Bramble). À re-mesurer avec de vrais joueurs.
- `dotnet test` : 693 réussis (15 tests ajoutés, `RoundChoiceTests`). Non vérifié dans Unity : ceinturon d'outils (placement en bas du jardin), carte de boost en manche, marque de cible, Tool Pack sur l'étagère.

## 2026-11-29 — Pactes : Fertile Bargain à moitié du Pollen, Thin Soil à −5 graines
- Demande de l'auteur : Fertile Bargain (+3 Mult sur toute la manche) était trop puissant pour 6 Pollen. Il coûte maintenant **la moitié du Pollen tenu, arrondie au-dessus** (`EventEffectKind.PollenHalf`) ; non proposé sous 2 Pollen (la moitié ne coûterait presque rien). Thin Soil passe de −2 à **−5 graines** (toujours +4 Mult).
- **Bug corrigé** : l'identifiant d'une carte de pacte code ses trois pactes (`base + a*256 + b*16 + c`) ; avec la base 1000 il dépassait 2000 dès que le premier pacte était le 4e ou plus, et n'était plus reconnu à la reprise d'une sauvegarde (la boutique s'ouvrait sans pacte). Bases déplacées : pactes 10000, boosts 30000. Test `EveryPactCard_CanBeRestoredFromItsSavedId` (toutes les combinaisons).
- `dotnet test` : 695 réussis. Équilibre à re-mesurer (le pacte devient moins fort pour le bot qui les choisit au hasard).
- Mesure après ces changements (planner, 400 parties, graine 1, `--choices`) : **Spring 13,5 %, Winter 12,5 %, Summer 7,8 %, Autumn 16,3 %, Orchard 7,8 %, Greenhouse 6,8 %** : toutes sur leur cible, aucun réglage de PV supplémentaire.

## 2026-11-29 — Corrections de la passe QA sur les choix en manche (`docs/qa/QA-2026-11-29.md`)
- **Tool Pack** (majeur) : `OnPackOptionChosen` testait « fertilizers pleins » avant la branche du Tool Pack : un joueur à 4 fertilizers payait 3 Pollen puis voyait « sell one first ». La branche Tool Pack passe en premier.
- **Boost et Venom** : le nombre de nuisibles vivants se compte au début de la pose, avant les effets de tuile : un nuisible tué par Venom déclenche bien son boost.
- **Trowel et plots dorés par la météo** : même règle que `BlowTiles` (seul le doré propre à la tuile voyage ; un plot doré par la météo le reste).
- **Score** : `TotalScore` d'une pose, `RoundScore` et `TotalScore` saturent au lieu de passer en négatif (Endless très long).
- **Executioner Sprout** lit le nuisible visé (comme les dégâts), pas toujours le premier.
- **Core** : pas de changement de cible ni de Shuffle tant qu'une carte de boost attend.
- **Textes et interface** : Extra Hands dit « for the rest of the run » ; Fertile Bargain affiche son coût réel (« Pay 10 Pollen (half of your 20) ») ; la 3e option d'une carte de boost n'est plus dessinée comme l'option gratuite ; les cartes à 4 options (pacte) rétrécissent leurs boutons pour tenir dans la carte ; le Scarecrow dit quand il n'y a rien à effrayer.
- **Laissé** : Late Bloom (compte par plot) contourné par Shears/Trowel, Watering Can qui redonne parfois la même graine quand la pioche est vide, un outil armé qui « mange » le tap suivant (voulu), indication permanente de la cible (le conseil de Sprig suffit pour l'instant).
- `dotnet test` : 699 réussis (4 tests ajoutés). Fuzz `--check --choices` propre.

## 2026-11-29 — Le bouton Menu de la boutique s'efface derrière une carte
Capture de l'auteur : sur la carte du pacte (et des événements), le bouton Menu de la boutique (canvas au-dessus de tout, `sortingOrder` 100) restait affiché par-dessus la carte et recouvrait le bouton Decline. `ShopView.MenuHiddenWhen` couvre maintenant aussi `EventView.IsVisible` (comme pour l'écran du Seed Bag) : le bouton se replie tant qu'une carte est ouverte et revient ensuite. Non vérifié dans Unity.

## 2026-11-29 — Ceinturon d'outils : dans la marge droite
Capture de l'auteur : le ceinturon d'outils, posé en bas au centre, recouvrait la dernière rangée de la grille. Il passe en **colonne verticale dans la marge libre du bord droit**, à mi-hauteur (à côté de la colonne de la main) : `ToolBeltView` ancré à droite, cartes de 84 empilées, nom sous chacune. Non vérifié dans Unity (la marge doit rester libre sur les autres formats d'écran).

## 2026-11-29 — Tooltip des outils de jardin
Retour de l'auteur : les outils n'avaient pas de tooltip. Chaque carte du ceinturon porte un `HoverTooltip` (nom, effet, « Garden tool - one use »). Au survol sur ordinateur ; **au tactile**, armer un outil épingle son tooltip (« Tap the tool again to put it back ») jusqu'à ce qu'on l'utilise ou le range. Le **Scarecrow** s'utilise maintenant au **second** tap (le premier arme et montre l'effet), pour qu'on puisse le lire avant de le gaspiller. Le conseil de Sprig dit où trouver le ceinturon. Non vérifié dans Unity.

## 2026-11-29 — Marque de cible : un réticule dessiné au lieu d'une carte jaune
Retour de l'auteur : la carte dorée derrière le nuisible visé ne se lisait pas comme une cible. Remplacée par un **réticule** dessiné à la main (anneau d'encre, quatre pointes rouges, petits traits), en trois dessins qui tremblent comme le reste (`Design/Notebook/generate_target.py` → `Icons/TargetMark`, `_1`, `_2`, `SpriteFlipbook` dossier « Icons », mouvement réduit respecté). Il entoure le portrait, un peu plus grand que lui. Non vérifié dans Unity (taille et rognage dans la bande du haut à juger).

## 2026-11-29 — Plus de récapitulatif rouge du Mult
Retour de l'auteur : le texte rouge posé sur le score après chaque pose (« Root Density +0.4 · Waxing +2 »…) ne sert à rien et recouvre la carte du score. Le récapitulatif (`multExplanation`, ajouté le 2026-11-17 pour expliquer d'où vient le Mult) est retiré. Chaque fertilizer garde son petit « +N » / « xN » au-dessus de son propre badge. Non vérifié dans Unity.

## 2026-11-29 — Animation du Watering Can
Retour de l'auteur : l'usage du Watering Can n'avait aucune animation (la graine changeait d'un coup). Séquence : l'arrosoir **s'envole du ceinturon** (`FeedbackLayer.SpawnToolFlight`, arc, incliné à 35°) jusqu'au-dessus de l'emplacement, il **verse** (gouttes d'eau qui tombent, `SpawnWaterDrops`), la graine est échangée au milieu du versement (`UseWateringCan` appelé à ce moment, pas avant), puis l'emplacement **rebondit** (`HandView.PopSlot`, son SlotPop). La main est bloquée pendant la séquence. Mouvement réduit : échange immédiat, sans vol. Non vérifié dans Unity (durées, position au-dessus de l'emplacement et taille de l'arrosoir à juger).

## 2026-11-29 — Animation de la Trowel ; plus de « Continue saved run » dans le sélecteur de challenge
- **Trowel** : même traitement que le Watering Can. La truelle s'envole du ceinturon jusqu'à la tuile (arc, inclinée), puis la **tuile fait un arc** vers son nouveau plot (le vol du Hurricane, `GridView.PlayTileFlights`, 0,55 s) et atterrit avec une pulsation. Le déplacement n'est appliqué (`UseTrowel`) qu'à l'arrivée de la truelle ; le vérifie avant (`GridManager.CanMoveTile`) pour ne pas animer un coup impossible. La main est bloquée pendant la séquence ; mouvement réduit : déplacement immédiat. Non vérifié dans Unity.
- Demande de l'auteur : **« Continue saved run » est retiré du sélecteur de challenge** (« Continue » est déjà dans le menu principal). Le bouton, son événement (`ChallengeSelectView.ContinueRequested`) et son accentuation (le bouton Play devenait un petit « New run » vert) disparaissent : Play reste le bouton principal ; avec une sauvegarde il garde son libellé « New run » et sa confirmation « Replace save? ». Non vérifié dans Unity.

## 2026-11-29 — Catalogues triplés : 24 événements, 22 pactes
Demande de l'auteur (dans la table de données, pas à l'écran : une carte garde 3 options, ou 3 pactes + Decline) : au moins **tripler** le nombre de possibilités. **Événements** : 8 → **24** (`EventCatalog`, ids 9 à 24 : The Beekeeper, The Ginger Cat, The Toolshed, The Mushroom Ring, The Bumblebee Choir, The Garden Gnome, The Frost Warning, The Seed Peddler, The Scarecrow's Hat, The Wind Chime, The Molehill, The Rain Barrel, The Magpie, The Hedgehog Hotel, The Heirloom Chest, The Midnight Market). **Pactes** : 7 → **22** (Tool Trade, Wild Gamble, Compost Deal, Grafting, Lucky Find, Rented Land, Frugal Harvest, Heavy Rain, Early Frost, Long Day, Slow Burn, Nectar Run, Sharpened Tools, Seed Swap, Twin Bargain). L'identifiant d'une carte de pacte passe à 5 bits par pacte (`PactCatalog.IdFor`, base 100000 ; boosts 300000) pour accepter jusqu'à 31 pactes. Un effet « −1 Shuffle » n'est proposé que s'il reste un Shuffle. Tests : toutes les options de tous les événements et pactes se résolvent sans erreur (Pollen, sac, Shuffles jamais négatifs). Équilibre à re-mesurer (les nouveaux contenus changent ce que le bot tire au hasard).

## 2026-11-29 — Indicateur de l'effet en cours (coin haut droit)
Demande de l'auteur : un endroit pour voir quel pacte ou événement est en cours. Une petite carte en haut à droite pendant la manche (`ActiveEffectsView`) : le **nom** du pacte pris (ou le titre de l'événement) puis ses effets sur cette manche (« +4 seeds », « Enemies +25% HP », « +3 Mult on every seed »), et les **boosts** pris depuis (Sunburst avec les graines restantes, Rooted, Windfall). Cachée quand rien n'agit. Le nom est sauvegardé (`effectsrc`) pour survivre à « Save & quit ». Core : `RunManager.ActiveEffectLines`. Non vérifié dans Unity (place dans la bande du haut à juger).

## 2026-11-29 — LateHpMultiplier recalé pour les catalogues élargis
Avec 24 événements et 22 pactes (certains très généreux pour le bot qui répond au hasard : Slow Burn, Sharpened Tools…), les victoires montaient (Spring 17 %, Winter 16,5 %, Summer 11,3 %, Orchard 11,5 %, Greenhouse 5,0 %, Autumn 16 %). `LateHpMultiplier` : Spring 1,6 → **1,8**, Winter 2,0 → **2,4**, Summer 1,9 → **2,1**, Orchard 1,82 → **2,0**, Greenhouse 2,0 → **1,85**, Autumn 2,2 (inchangé). Mesure de contrôle dans `CLAUDE.md`.
- Mesure de contrôle (planner, 400 parties, graine 1, `--choices`) : **Spring 13,0 %, Winter 13,0 %, Summer 7,3 %, Autumn 16,0 %, Orchard 8,8 %, Greenhouse 6,8 %** : toutes sur leur cible.

## 2026-11-29 — Hébergement sur GitHub Pages
Demande de l'auteur : pouvoir héberger le jeu sur GitHub. Ajouts : le workflow manuel `.github/workflows/webgl-pages.yml` (build WebGL de production sur le runner Unity de GitHub, puis déploiement avec `actions/deploy-pages`), et `Assets/Editor/ReleaseWebGLBuild.cs` (comme `QaWebGLBuild` mais sans `BuildOptions.Development`). Les Player Settings contiennent le define `CONTIGU_DEBUG` pour WebGL (le pont de QA) : le workflow le retire de `ProjectSettings.asset` **sur le runner seulement** avant de construire, et échoue s'il en reste. La compression est désactivée (réglage du projet), ce que Pages sait servir. À faire une fois dans le dépôt : Settings → Pages → Source = « GitHub Actions ». Non exécuté (il faut les secrets Unity du dépôt) : le premier lancement dira si le runner et le chemin `build/WebGL` conviennent. Pages sur un dépôt privé demande un compte payant ; un dépôt public expose le code et les assets (vérifier la licence du pack `Colorful_UI`).

## 2026-11-29 — Build WebGL hebdomadaire
Demande de l'auteur : automatiser un build chaque semaine et le déposer sur GitHub. `webgl-pages.yml` a maintenant un déclencheur `schedule` (**lundi 6 h UTC**) en plus du lancement manuel. Un premier job (`changes`) saute le build s'il n'y a eu aucun commit dans les 7 derniers jours (minutes Unity économisées) ; le lancement manuel construit toujours. Le build met à jour le site GitHub Pages **et** reste archivé en zip sur une Release (`webgl-<numéro de run>`, pré-version, rattachée au commit construit) : le site ne garde que la dernière version, les Releases gardent l'historique. Réserves : un workflow planifié ne tourne que depuis la **branche par défaut** (le fichier doit y être fusionné) ; GitHub désactive les workflows planifiés après 60 jours sans activité du dépôt ; les Releases s'accumulent (à nettoyer à la main si besoin). Non exécuté : il faut les secrets Unity du dépôt.

## 2026-11-29 — Fusion hebdomadaire une heure avant le build
Demande de l'auteur : fusionner chaque semaine une heure avant l'upload du build. `.github/workflows/weekly-merge.yml` : **lundi 5 h UTC** (le build part à 6 h), il fusionne la branche indiquée par la variable de dépôt `WEEKLY_MERGE_SOURCE` (ou saisie à la main) dans la branche par défaut avec un commit de fusion, **puis vérifie le résultat fusionné** (pastilles d'icônes, tests EditMode, simulateur 500 parties) et ne pousse que si tout passe. Un conflit ou un test en échec arrête le job avec la raison ; la branche par défaut reste intacte. Rien de neuf dans la branche : rien n'est poussé, donc pas de commit, donc le build de 6 h saute la semaine. À faire une fois : fusionner ce fichier (et `webgl-pages.yml`) dans la branche par défaut (un workflow planifié ne tourne que depuis elle), créer la variable `WEEKLY_MERGE_SOURCE`, autoriser Actions à pousser si la branche est protégée. Les pushs faits avec le jeton Actions ne déclenchent pas d'autres workflows : le build de 6 h est planifié, donc non concerné. Non exécuté.

## 2026-12-02 — Agent `csharp-reviewer`
Demande de l'auteur : un agent de revue de code C# spécialisé. `.claude/agents/csharp-reviewer.md` : relit un diff, un fichier ou une fonctionnalité contre les conventions du projet (Core pur, ids sauvegardés décodables à la reprise, mouvement réduit, tactile), les bugs de logique, les coroutines qui laissent un drapeau bloqué, les allocations dans les boucles chaudes, l'usage d'uGUI et de .NET, les tests manquants. Il exécute `dotnet test` et des programmes jetables pour prouver ses constats, classe par gravité avec `fichier:ligne`, et ne modifie pas le code. Complète `compile-checker` (compilation) et `qa-tester` (comportement du jeu).

## 2026-12-02 — Corrections de la revue C# (outils, cibles, pactes)
- Cisailles et Truelle utilisables au toucher (tap sur la case → `GridView.TryToolTap`) ; un outil armé est annulé quand on choisit une graine ; l'état des outils est remis à zéro à chaque partie.
- Arrosoir avec pioche vide : le sac est remélangé. Truelle : le terrain doré (Glow) reste sous la tuile déplacée. Tool Pack avec ceinturon plein : message et réouverture.
- Texte d'un effet « Shuffles » négatif corrigé (« lose 1 Shuffle ») ; raisons de blocage de GrantTool ; Bourreau lit « the pest you aim at ».
- Animations : garde mouvement réduit, routines robustes à la fin de partie. Non vérifié dans Unity.
- Tests : 707 (pacte forcé, décodage pacte par pacte, boosts comparés à un témoin, Cisailles verrouillé/Bastion, Épouvantail sans nuisible, Arrosoir pioche vide, Truelle + terrain doré).

## 2026-12-07 — Réticule de cible 33 % plus rapide
- `SpriteFlipbook.Attach(..., speed)` : le réticule de cible boue à 1,33× (les autres dessins inchangés). Non vérifié dans Unity.

## 2026-12-07 — Cartes « swipe » façon Reign (événements, pactes, boosts)
- **Format unique** : une situation sur une carte, deux côtés (index 0 = gauche, 1 = droite). Chaque côté a au moins un **plus** (vert) et un **moins** (rouge), **sans hasard** (une seule issue par côté, plus de pourcentages), **sans sortie gratuite** (« Walk on » et « Decline » retirés). Test `EveryCard_IsAReignStyleChoice…`.
- 24 événements réécrits (mêmes ids, même thème), 22 pactes inchangés mais 2 par carte (jamais deux pactes payés en Pollen sur la même carte ; ids de l'ancien format : le 3e pacte est ignoré à la reprise), boosts : 2 cadeaux au lieu de 3, chacun avec un prix (HP +10 %/+15 % ou −1/−2 graines au tour suivant) ; Second Wind +2 Shuffles et Pollen Burst +9 pour compenser.
- Si aucun côté n'est possible (rare), le bouton « Let it pass » ferme la carte (`DismissBlockedEvent`) : jamais de blocage.
- Écran : carte à glisser (`SwipeCard`, un doigt, seuil 150) ; les deux côtés restent lisibles dessous et un tap sur un côté le choisit ; mouvement réduit = pas d'inclinaison ni de vol. **Non vérifié dans Unity.**
- Mesure après les cartes swipe (planner prof. 2, 400 parties, graine 1, `--choices`) : Spring 12,3 %, Winter 11,5 %, Summer 5,3 %, Autumn 16,3 %, Orchard 8,0 %, Greenhouse 5,3 % (avant : 13 / 13 / 7,3 / 16 / 8,8 / 6,8). Écart dans le bruit pour la plupart ; Summer et Greenhouse ≈ −2 points. Pas de réglage pour l'instant : les cartes sans « sortie gratuite » coûtent un peu plus au bot aléatoire que le joueur attentif.
- **Écran plus proche de Reign (2026-12-07)** : la situation au-dessus, une seule carte verticale au centre (Sprig, le jardin qui parle, + le titre en bas), des icônes en haut (Pollen, Seeds, Pests, Fertilizers, Mult, Tools) qui s'allument d'un point vert (gain) ou rouge (coût) selon le côté vers lequel la carte penche, et les mots du côté (nom + lignes + / −) qui apparaissent sur le haut de la carte pendant l'inclinaison. Deux boutons sous la carte prennent un côté pour un doigt qui ne glisse pas. Non vérifié dans Unity.
- Retraits demandés (2026-12-07) : la rangée d'icônes avec points et les deux boutons sous la carte sont supprimés (glisser seulement ; « Let it pass » reste pour une carte sans issue). Le texte du côté reste invisible au repos : son opacité passe par un `CanvasGroup` (les balises `<color>` du texte riche gardaient leur couleur opaque). Non vérifié dans Unity.
- Écran de résultat retiré (2026-12-07) : après le swipe, retour direct à la boutique (ou à la manche). Ce que la carte a fait (« You gain … ») est dit par la bulle de Sprig (5 s). Non vérifié dans Unity.
- **Variété visuelle des cartes (2026-12-07)** : 32 scènes dessinées au style cahier (`Design/Notebook/generate_scenes.py`, 3 dessins chacune pour le « bouillonnement » → `Resources/Scenes/`) : une par événement (24), cinq situations de pacte, trois cadeaux de boost. `EventDefinition.Art` nomme la scène. Papier de la carte teinté selon le type (événement / pacte lavande / boost vert) et quelques doodles autour. Non vérifié dans Unity.
- Bulle de Sprig (2026-12-07) : dessinée au-dessus du bouton Menu (tri 101 > 100) et son texte rétrécit au lieu d'être coupé (« Next round: +2 Mult on every… »). Non vérifié dans Unity.
- Plus de commentaire de Sprig après une carte (2026-12-07) : le retour est direct, sans texte de résultat.
- **Images itch.io au style cahier (2026-12-07)** : `Design/Itch/build_itch.js` refait (papier réglé des saisons, encre, tuiles et Sprig-pot du jeu, plus de fond bleu nuit), nouvelle image `08b-screenshot-cards.png` (cartes à swiper). Régénérées dans `Design/Itch/out/` et copiées dans `upload/`. Toujours des illustrations : les 04 et 05 sont à remplacer par de vraies captures du build avant de rendre la page publique.

## 2026-12-07 — Un événement par manche, plus de boost
- `RunConfig.EventRoundInterval` passe de 3 à 1 : la carte « Something happens » (24 événements) clôt **chaque manche** sauf la dernière. Les pactes ne sont plus tirés (le code et les 22 pactes restent, joués seulement par `DebugSetPendingEvent`).
- Les **boosts après un nuisible tué** sont retirés du jeu (`BoostsEnabled` reste faux en jeu et dans le simulateur ; le code et ses tests restent).
- Équilibre à remesurer (11 cartes d'événement par partie au lieu de ~4 événements et 7 pactes). Non vérifié dans Unity.
- Bouton Menu de la boutique (2026-12-07) : masqué dès qu'on quitte la boutique, avant l'animation de page (`ShopView.HideShopMenuNow`), car son tri (100) le laissait visible par-dessus. Non vérifié dans Unity.
- Mesure avec un événement par manche (planner prof. 2, 400 parties, graine 1, `--choices`) : Spring 12,5 %, Winter 8,5 %, Summer 6,3 %, Autumn 10,0 %, Orchard 6,5 %, Greenhouse 4,8 % (avant : 13 / 13 / 7,3 / 16 / 8,8 / 6,8). Winter et Autumn sortent du bruit (−4,5 et −6 points) : les boosts retirés valaient de la puissance, et le bot choisit les côtés au hasard. Pas de réglage fait.

## 2026-12-07 — Le réticule attend la mort du ravageur ciblé
Quand le ravageur visé meurt sur ce coup, le réticule reste sur lui jusqu'à la fin du décompte des points et du fondu de mort (`HudView.HoldTarget` / `ReleaseTarget`), puis passe au suivant. Libéré aussi dans le `finally` de la séquence de pose. Présentation seulement, non vérifié dans Unity.

## 2026-12-07 — Animations de la carte d'événement
Apparition : la page se fond et la carte tombe d'en haut avec un petit rebond (ease-out-back, 0,5 s) ; le swipe se déverrouille une fois posée. Sortie vers la boutique : le tour de page (`PageTurn`), la carte est retirée et la boutique mise à jour sous les gribouillis. Mouvement réduit : ni chute ni tour de page (affichage direct). Présentation seulement, non vérifié dans Unity.

## 2026-12-08 — Nom des objets de l'atelier dessiné dans l'icône
Le nom de chaque objet de l'atelier est écrit **dans l'image** (Patrick Hand, passé dans le même filtre d'encre que le dessin) : sur le bandeau de couleur des caisses, sur les douves du seau (Compost), à la craie sur le socle de l'enclume (Forge). Aucun texte ajouté dans Unity (la première version, un `Text` par-dessus, est retirée). Sources : `Design/Icons/generate_workshop.py` (+ `inkify.py` charge la police), `Design/Notebook/generate_tools.py` pour la caisse d'outils. Régénérer : `python3 Design/Icons/generate_workshop.py` puis `cd Design/Notebook && python3 inkify.py workshop`.

## 2026-12-08 — Ennemis redessinés à la main (style gribouillé)
Les 16 ravageurs (et le Crow enragé) sont refaits de zéro avec la même boîte à outils que les scènes (`Design/Notebook/ink.py`, trait d'encre double + crayon décalé), un dessin par créature avec du caractère : tige de blé fatiguée (Withered Stalk), boule d'épines qui guette (Bramble), champignon grincheux qui crache des spores (Blightspore), souche marcheuse aux yeux de braise (Deadroot), fleur pourrie à l'œil unique (Rotbloom), corbeau avec une graine volée dans le bec (Crow), liane enroulée à l'œil cyclope sous une bulle-bouclier (Creeping Vine), sangsue qui sort de terre (Root Leech), fleur aux pétales de toutes les couleurs (Invasive Bloom), bloc carré hérissé (Invasive Weed), papillon de nuit tacheté (Blightmoth), lutin de glace (Hoarfrost), criquet avec une pièce dans les mandibules (Locust Swarm), larve roulée dans une feuille (Rotgrub), pomme et ver souriant (Fruitworm), nuée de mouches blanches (Whitefly Cloud). 3 dessins par créature pour la ligne qui bouille (`<Id>.png`, `_1`, `_2`, 256 px). Source : `Design/Notebook/generate_enemies.py` (+ `render.js jobs_enemies.json`) ; remplace la chaîne `inkify.py enemies`. Même noms de fichiers, donc aucun `.meta` à changer. Non vérifié dans Unity (taille et lisibilité à la barre de vie).

## 2026-12-08 — Le réticule passe devant le portrait
Le réticule était dessiné sous le portrait du ravageur : les nouveaux dessins, plus larges, le cachaient en partie. Ordre dans la case : portrait, réticule, barre de vie. Non vérifié dans Unity.

## 2026-12-08 — Description du Crow raccourcie
Retrait de la phrase « Stolen seeds come back after a later Shuffle. » (description normale et version enragée) : le tooltip était trop long. La règle ne change pas.

## 2026-12-08 — Descriptions des ennemis raccourcies
Phrases superflues retirées ou condensées dans les tooltips : Withered Stalk (« Just absorbs damage »), Bramble (les remplacements de verrou), Blightspore et Rotbloom (texte de la corruption allégé), Deadroot (« lock removed when it dies »), Creeping Vine, Blightmoth (le déplacement de la corruption), Hoarfrost (« all thaw when it dies »), Locust Swarm (« up to 3 »). Les règles ne changent pas ; seul le texte affiché est plus court.

## 2026-12-08 — Fertilizer corrompu : le crâne seul
Un fertilizer corrompu (Blightmoth) n'a plus de voile vert : son image et son abréviation sont masquées et seul le crâne reste sur la carte. Présentation seulement, non vérifié dans Unity.
