# Notes de projet pour Claude (LASTBLOOM, repo Contigu)

Garde ce fichier court : seulement ce qui change la façon de travailler. L'état du jeu est dans `docs/GDD.md`, les décisions dans `docs/DECISIONS.md`.

## Règles de travail
- Répondre en français, court, direct. Dire clairement quand un changement de présentation n'est **pas vérifié dans Unity** (Unity ne tourne pas dans l'environnement cloud).
- Toujours committer et pousser sur la branche de la session ; ne jamais créer de PR sans demande. Messages de commit terminés par les lignes d'attribution demandées par le harnais.
- Ne pas enchaîner un commit après un test en échec. Quand un test échoue, le dire avec la sortie.
- Ne pas guider ni « booster » le joueur (pas d'indices, pas de tirages favorisés) : décision explicite de l'auteur.
- Le jeu est testé sur iPad via des builds itch.io : le tactile prime (pas de survol, cibles ≥ 56, un doigt).

## Commandes
- Tests Core : `cd Tools/Headless/Tests && dotnet test` (≈ 701 tests). Ne pas enchaîner `dotnet test | grep && git commit` : le code de sortie est celui de grep, il faut lire le résultat avant de committer.
- Audits : `python3 Tools/qa/content_audit.py`, `python3 Tools/qa/glyph_audit.py`, `python3 Tools/check_icon_tags.py` (ce dernier est dans le CI).
- Simulateur : `cd Tools/Headless/RunSim && dotnet run -- --check --runs N --policy random|planner --seed S` (`PLAN_DEPTH=2`, `--challenge`, `--endless`, `--each`). Progression : `--locked` (rythme de déblocage d'un nouveau joueur), `--coverage`, `--calibrate --calibration-out f.csv` (voir `docs/PROGRESSION.md`).
- Art : SVG générés par les scripts de `Design/` ; PNG rendus avec Chromium/Playwright (`NODE_PATH=$(npm root -g) node …`). Tout nouvel asset ou `.cs` a besoin d'un `.meta` avec un nouveau guid.

## Conventions de code
- `Core` = logique pure (pas de MonoBehaviour), testée ; `Presentation` = uGUI construit à l'exécution ; ne pas oublier les `using` (`Contigu.Core`, `Contigu.Data`) : le code de présentation n'est compilé que par le CI Unity.
- Ids sauvegardés en entiers : ne jamais supprimer un membre d'enum (le retirer du catalogue et le convertir à la reprise, voir `ModifierCatalog.RetiredReplacement`).
- Mouvement réduit : toute animation décorative passe par `MotionSettings.Reduced`.
- Toute modification d'un texte ou chiffre de fertilizer : relancer `check_icon_tags.py` (pastille de l'icône).

## Points ouverts
- Undo d'une pose : **refusé par l'auteur** (2026-11-28), ne pas le proposer.
- Bug mobile du bouton Seed bag jamais élucidé (soupçon : le bouton Sell le recouvre).
- Build WebGL `QaBuild/` à régénérer pour rejouer `Tools/qa/web/flows.js`, puis une passe QA sur les nouveautés (résumé de manche, pledges, Transplant, sons, bulles de Sprig).
- Équilibre : victoires du planner (profondeur 2, 400 parties, graine 1, `--choices` : le bot répond aux cartes au hasard) ≈ Spring 12,5 %, Winter 8,5 %, Summer 6,3 %, Autumn 10,0 %, Orchard 6,5 %, Greenhouse 4,8 % (mesurées le 2026-12-07, avec un événement à deux côtés après chaque manche, sans pactes ni boosts ; avant : 13 / 13 / 7,3 / 16 / 8,8 / 6,8). Bruit à 400 parties ≈ ±2 points : Winter et Autumn sont nettement plus bas, pas de réglage fait. Sans `--choices`, le bot ne reçoit aucune carte.
