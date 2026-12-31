# Roadmap

Un sprint = une version que Abriel-FR peut lancer et essayer. Son retour ajuste la suite.

**Où on en est :** conception terminée, sprints 1 à 5 terminés et validés par Abriel-FR. Avant le sprint 6, 9 pièces d'armure hors set sont en cours de dessin.

## Vue d'ensemble

| Sprint | À la fin, tu peux… | État |
| --- | --- | --- |
| 0. Conception | lire toutes les règles du jeu | ✅ Terminé |
| 1. Il marche | voir le pet marcher sur ta barre des tâches et tes fenêtres | ✅ Terminé |
| 2. Il s'installe | le laisser tourner toute la journée sans qu'il gêne | ✅ Terminé |
| 3. Premier combat | le voir battre un glitch et l'aider d'un clic | ✅ Terminé |
| 4. Il progresse | le retrouver plus fort chaque jour | ✅ Terminé |
| 5. Direction artistique | découvrir le vrai look du jeu : pet, ennemis, équipement et menu | ✅ Terminé |
| 6. Butin | l'équiper et voir son armure changer | À faire |
| 7. Variété | voir plusieurs styles de combat, armes et sets | À faire |
| 8. Décors | attraper un objet et le lancer sur un ennemi | À faire |
| 9. Événements | l'aider à atteindre une zone avec tes fenêtres | À faire |
| 10. Marchand et raretés | acheter, vendre et chasser les objets uniques | À faire |
| 11. Assistant | recevoir tes notifications Windows par le pet | À faire |

Le jeu devient jouable au sprint 3 et son contenu de départ est complet au sprint 10.

## Détail des sprints

Seul le sprint en cours est vraiment détaillé. Les autres sont précisés au moment de les commencer.

### Sprint 1 : Il marche

- [x] Pet en version simple : silhouette ramassée et visière, sans détails (le vrai dessin vient au sprint 5)
- [x] Animations : repos, marche, chute
- [x] Marche sur la barre des tâches
- [x] Marche sur le sommet des fenêtres, sans jamais entrer dedans
- [x] Chute sans dégâts si la fenêtre disparaît
- [x] Les clics passent à travers, sauf sur le pet
- [x] Mesure de la RAM, du CPU et du GPU sur le PC de Abriel-FR

**Résultat mesuré** (Ryzen 5 3600, RTX 3060, écran 3840 × 1080, `tools/measure.ps1`, 12 secondes par mesure) :

| Dessin par | Action | RAM privée | CPU (% d'un cœur) | GPU |
| --- | --- | --- | --- | --- |
| Processeur (choisi) | Repos | 21 Mo | 0,9 % | 0 % |
| Processeur (choisi) | Marche | 22 Mo | 2,9 % | 0 % |
| Carte graphique | Repos | 31 Mo | 5,3 % | 0,1 % |
| Carte graphique | Marche | 29 Mo | 4,7 % | 0,2 % |

En comptant les bibliothèques partagées avec Windows, la RAM est d'environ 80 Mo.

**Décision (30/12/2026) :** garder WPF, avec le dessin par le processeur. Les repères (moins de 100 Mo de RAM, moins de 2 % d'un cœur au repos) sont tenus.

Ajouté pour pouvoir l'essayer : attraper le pet à la souris et le déposer, et clic droit puis « Quit » pour le fermer.

### Sprint 2 : Il s'installe

- [x] Pause automatique en plein écran : le pet se cache pendant un jeu, une vidéo ou une présentation
- [x] Il se tient quand la fenêtre bouge lentement (fait au sprint 1)
- [x] Expressions de la visière et bulles d'emotes
- [x] Premier lancement : nom du pet, écran, sons (coupés, et sans effet pour le moment), démarrage avec Windows
- [x] Icône près de l'horloge : pause et réglages
- [x] Sauvegarde des réglages et de la position

**Résultat mesuré** (même PC, `tools/measure.ps1`) :

| Action | RAM privée | CPU (% d'un cœur) | GPU |
| --- | --- | --- | --- |
| Repos | 21 Mo | 1,0 % | 0 % |
| Marche | 23 Mo | 3 à 4 % | 0 % |
| Pause | 15 Mo | 0 % | 0 % |

Mesurées en même temps, les versions des sprints 1 et 2 consomment autant en marche (3,5 %). Après l'ouverture des réglages, la RAM monte à environ 31 Mo jusqu'au prochain lancement.

Pas encore vérifié : plusieurs écrans, car le PC n'en a qu'un, et la pause pendant un vrai jeu.

Ajouté : un clic sur le pet lui fait plaisir (un cœur), en attendant la page de stats du sprint 4.

### Sprint 3 : Premier combat

- [x] Premier glitch, qui apparaît toutes les 1 à 3 minutes, parfois par deux (40 secondes à 1 minute depuis le sprint 4)
- [x] Lame et coup rapide, combat de 5 à 15 secondes
- [x] Clic sur l'ennemi = un coup du pet, avec effet d'impact
- [x] Défaite sans perte, redémarrage plus rapide si on l'aide

**Règles choisies :** sans aide, le pet gagne entre 80 et 93 % de ses combats, en 8 secondes environ. Après 15 secondes, les glitchs s'en vont. Après une défaite, chaque clic sur le pet fait gagner 15 secondes sur les 2 à 3 minutes d'attente, et la barre de sa visière montre où il en est. Tous ces nombres sont dans `CombatTuning.cs`.

**Résultat mesuré** (même PC, `tools/measure.ps1`, 24 secondes, les quatre en même temps) :

| Action | RAM privée | CPU (% d'un cœur) | GPU |
| --- | --- | --- | --- |
| Repos | 23 Mo | 1,2 % | 0 % |
| Marche | 26 Mo | 2,6 % | 0 % |
| Combats sans arrêt | 23 à 32 Mo | 3,7 % | 0 % |
| Pause | 15 Mo | 0 % | 0 % |

La RAM ne monte pas de combat en combat (vérifié pendant une minute de combats sans arrêt).

**Retour de Abriel-FR :** le glitch est un peu fort, le pet perd souvent. L'équilibrage est prévu au sprint 10.

Pour voir des combats sans attendre : option `--fight`, et `--lose` pour voir une défaite (voir le README).

### Sprint 4 : Il progresse

- [x] Niveaux et 5 stats : PV, attaque, défense, vitesse, chance
- [x] Page de stats en cliquant sur le pet, ou par le menu du clic droit
- [x] Page de stats déplaçable à la souris, qui se rouvre au même endroit (demande de Abriel-FR)
- [x] Ennemis plus dangereux avec les niveaux
- [x] Petite progression quand le PC est éteint
- [x] Sauvegarde qui résiste à une coupure de courant pendant l'écriture, avant d'y mettre les niveaux

**Règles choisies :**

- Un glitch arrive 40 secondes à 1 minute après la fin du combat précédent, au lieu de 1 à 3 minutes : Abriel-FR trouvait le rythme trop lent.
- Un glitch seul rapporte 6 XP, un glitch en duo 4 XP, même si le combat est perdu ensuite. Il n'y a pas de niveau maximum.
- À 8 heures d'utilisation par jour, une simulation atteint le niveau 30 en 3 à 4 semaines.
- Les PV et les dégâts des glitchs suivent le niveau du pet, et les duos deviennent un peu plus fréquents. Sans aide, le pet gagne entre 80 et 93 % de ses combats aux niveaux 1, 10, 30 et 60 en simulation, toujours en moins de 15 secondes.
- PC éteint, en veille ou pet en pause : 60 XP par heure, environ un quart du rythme normal, avec 8 heures comptées au maximum. Le résumé s'affiche après une heure d'absence.
- La chance est affichée et monte, mais elle ne sert à rien avant le butin du sprint 6.
- La sauvegarde est écrite après chaque combat gagné, avec une copie de la précédente. Si elle est abîmée, le jeu reprend la copie.
- Les nombres sont dans `CombatTuning.cs` et `Progress.cs`. La force du clic a maintenant son propre réglage (`ClickPower`), encore à 1.

**Résultat mesuré** (même PC, `tools/measure.ps1`, 24 secondes, versions des sprints 3 et 4 en même temps) :

| Action | RAM privée, sprint 3 | RAM privée, sprint 4 | CPU, sprint 3 | CPU, sprint 4 | GPU |
| --- | --- | --- | --- | --- | --- |
| Repos | 23 Mo | 23 Mo | 1,4 % | 1,2 % | 0 % |
| Marche | 26 Mo | 25 Mo | 3,4 % | 3,3 % | 0 % |
| Combats sans arrêt | 27 Mo | 27 à 30 Mo | 4,1 à 5,5 % | 4,6 à 5,2 % | 0 % |

Le sprint 4 ne coûte donc rien de plus. Les deux versions dépassent les 3,7 % notés au sprint 3, car davantage de pets tournaient pendant la mesure. Ouvrir la page de stats ajoute 4 à 8 Mo.

Pas testé : une vraie coupure de courant. Les tests simulent une sauvegarde abîmée ou à moitié écrite.

### Sprint 5 : Direction artistique

Placé avant le butin, car l'équipement visible dépend du style final.

**Méthode :** chaque élément est modélisé en 3D dans Blender, puis transformé en images que le jeu affiche. Abriel-FR valide les éléments un par un, avant l'intégration dans le jeu.

- [x] Personnage : « Sentinelle », avec visière noire et yeux lumineux à 4 expressions
- [x] Armures : 4 sets, soit le set de base (blanc, d'après la Sentinelle), récupération, militaire et prototype avancé
- [x] Armes : 20 armes, soit 5 types (lame, canon, poings, grande hache à deux mains, paire de dagues) pour chacun des 4 sets
- [x] Effets de combat
- [x] Ennemis, avec un léger effet glitch : drone, araignée, fauve, gros costaud simiesque, méduse « plug and play » et bipède
- [x] Petits décors : 21 objets, soit 7 par lieu (décharge, ruelle néon et laboratoire)
- [x] Réactions du pet : coup reçu et défaite
- [x] Mouvements sur les fenêtres : saut, montée en s'accrochant au bord, tenue, chute, pet attrapé à la souris
- [x] Compétences des modules : bouclier (Barrier), soin (Nano Repair), onde de choc (Shockwave), rayon (Rail Beam) et salve de missiles (Missile Swarm)
- [x] Maquette du menu et de l'inventaire
- [x] Intégration dans le jeu : pet de 150 pixels de haut, vitesse de marche accordée à cette taille, consommation mesurée
- [x] Essai par Abriel-FR : validé le 31/12/2026

**Dans le jeu :** le pet avec le set de base et l'épée, ses réactions, ses mouvements sur les fenêtres et les six ennemis. Les autres armures et armes, les compétences, les décors et le menu arrivent avec leurs sprints (6 à 8).

**Consommation :** les images restent compressées dans le programme et une seule est lue à la fois. Le jeu les donne directement à Windows, et ne redessine rien quand l'image ne change pas.

| Situation | RAM | Processeur (un cœur) | Carte graphique |
| --- | --- | --- | --- |
| Repos | 14 Mo | 0,4 à 0,8 % | 0 % |
| Marche | 14 Mo | 1 à 1,6 % | 0 % |
| Combats sans arrêt | 20 Mo | 1,7 à 2,2 % | 0 % |
| En pause | 7 Mo | 0 % | 0 % |

### Sprint 6 : Butin

- [ ] Avant l'intégration des armes et armures, dessiner 9 pièces d'armure hors set, volontairement dépareillées : 3 têtes, 3 torses et 3 jambes. Elles ajoutent du hasard au butin
- [ ] Fouille de trésors
- [ ] 5 emplacements : arme, casque, torse, jambes, module
- [ ] Raretés Commun à Légendaire
- [ ] Set de base : le pet commence avec l'armure blanche et l'épée, et les autres armes blanches se trouvent en butin
- [ ] Set de récupération, visible sur le pet, et bonus de set complet
- [ ] Module : un bonus de stat, puis une compétence au sprint 7
- [ ] Inventaire de 20 places, équipement automatique ; une pièce équipée par le joueur se verrouille
- [ ] Recyclage : ferraille pour Commun et Rare, noyaux pour Très rare et Légendaire
- [ ] Amélioration de l'équipement, jusqu'à +5

### Sprint 7 : Variété

- [ ] Coup chargé, esquive avec contre, attaque spéciale par arme
- [ ] Canon, poings, grande hache à deux mains et paire de dagues
- [ ] Compétences des modules : chaque module en donne une au hasard parmi les 5, qui se redéclenche après un délai. L'effet et le délai sont meilleurs selon la rareté, et les chiffres se règlent en jouant
- [ ] Sets militaire et prototype avancé
- [ ] Nouveaux glitchs avec leurs propres attaques

### Sprint 8 : Décors

- [ ] Petits objets destructibles, qui donnent de la ferraille
- [ ] Objets à attraper et à lancer : environ 3 coups du pet, et l'ennemi est étourdi
- [ ] Décors qui changent par paliers de niveau, avec les 3 lieux du sprint 5

### Sprint 9 : Événements

- [ ] Déclenchement toutes les 20 à 40 minutes, sans perte si ignoré
- [ ] Escalier de fenêtres
- [ ] Vague d'ennemis
- [ ] Pet coincé
- [ ] Coffre à rythme
- [ ] Glitch voleur

### Sprint 10 : Marchand et raretés

- [ ] Crédits et marchand ambulant
- [ ] 5 objets uniques, un par type d'arme, à dessiner
- [ ] Capacités à débloquer avec les noyaux, dont la marche sous les fenêtres
- [ ] Équilibrage : premier set en 2 à 3 jours, tout le contenu en 3 à 4 semaines
- [ ] Équilibrage des combats : comprendre pourquoi Abriel-FR voit le pet perdre souvent, alors que les simulations du sprint 3 donnaient 80 à 93 % de victoires
- [ ] Ennemis plus faibles après une défaite, le temps que le pet progresse
- [ ] Équilibrage du clic : Abriel-FR le trouve un peu trop fort (aujourd'hui, un clic vaut un coup du pet)

### Sprint 11 : Assistant

- [ ] Lecture des notifications Windows (demande une application signée)
- [ ] Annonce des mails, rendez-vous et messages système
- [ ] Réactions du pet selon la notification

## Backlog

Idées et demandes pas encore placées dans un sprint. On ajoute ici, on trie entre deux sprints.

- Nouveaux sets d'équipement après les 4 premiers
- Images plus grandes pour les écrans réglés au-dessus de 100 % : celles de 150 pixels y sont agrandies, donc un peu floues
- Sources 3D (scripts Blender) à ranger dans le dépôt : elles sont seulement sur le PC de Abriel-FR
- Sons du jeu (coupés par défaut)
- Diffusion publique éventuelle

## Mise à jour

- **Nouvelle idée :** une ligne dans le backlog.
- **Pendant un sprint :** cocher ce qui est livré.
- **Fin de sprint :** Abriel-FR essaie, on note ses retours, on met à jour « Où on en est » et on détaille le sprint suivant.
- **Livraison :** chaque sprint validé donne une release GitHub avec le `.exe`, version `0.<sprint>.0`. Dans la pull request de fin de sprint, changer `<Version>` et `RELEASE_NOTES.md` : le reste est automatique (voir « Release » dans le `README.md`). Une version à essayer avant validation se termine par `-beta.1`.
