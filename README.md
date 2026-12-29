# Clash Horizon

Un jeu de combat de plateforme en pixel art, de 1 à 4 joueurs. On ne vide pas une barre de vie : on fait monter le
pourcentage de dégâts de l'adversaire jusqu'à pouvoir l'éjecter de l'arène.

![Combat dans Abîme Lunaire](docs/captures/lunaire.jpg)

## Jouer

**[Télécharger la dernière version](https://github.com/grahamyoan9710-tech/test-claude/releases/latest)** (bêta), pour
Windows et Linux 64 bits. Rien à installer :

- **Windows** : prendre le fichier `windows.zip`, le décompresser, puis double-cliquer sur `ClashHorizon.exe`. Si
  Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires », puis « Exécuter quand
  même ».
- **Linux** : prendre le fichier `linux.zip`, le décompresser, puis lancer `ClashHorizon.x86_64`. S'il ne démarre pas :
  `chmod +x ClashHorizon.x86_64`.

Pour jouer en ligne avec un ami : **En ligne > Créer** donne un code de 6 signes, que l'ami tape dans **Rejoindre**. Il
faut la même version du jeu des deux côtés, mais pas de compte.

## Captures

| Menu | Créer un combat en ligne |
|---|---|
| ![Menu principal](docs/captures/menu.jpg) | ![Créer un combat en ligne](docs/captures/en_ligne.jpg) |
| **Citadelle de Givre** | **Toits Kurenai** |
| ![Citadelle de Givre](docs/captures/givre.jpg) | ![Toits Kurenai](docs/captures/kurenai.jpg) |

## Le jeu

- **2 combattants originaux** pour l'instant, chacun avec son art martial à mains nues et ses deux armes : Hakuen
  (karaté, nodachi et lame éveillée) et Fuyuri (aïkido, glaive et talismans). D'autres arrivent.
- **Les armes** tombent sur l'arène pendant le combat : on prend la sienne en restant dessus et en maintenant la
  touche Arme 1 seconde. Avec les deux, la touche Arme passe de l'une à l'autre.
- **Les techniques** : une par direction (neutre, côté, haut, bas), différentes à mains nues et avec chaque arme.
- **L'ultime** ne vient que de la **Clash Orb** : celui qui la brise peut lancer son ultime.
- **Les coups critiques** : toucher un adversaire qui vient de rater son attaque fait 1,5 fois plus de dégâts.
- **5 arènes** : Abîme Lunaire, Citadelle de Givre, Canyon Écarlate, Toits Kurenai et Monastère des Nuées.
- **Modes** : contre l'ordinateur (niveaux 1 à 10), Versus de 2 à 4 joueurs sur la même machine (chacun pour soi ou en
  équipes), Entraînement contre un mannequin, et En ligne à 1 contre 1.
- **Graphismes** : les résolutions de l'écran, vrai plein écran (`F11`), préréglages (Performance à Ultra), AMD FSR 1,
  FXAA ou SSAA ×2 ; les menus et les textes restent toujours nets.

## Commandes

Touches par défaut, modifiables dans **Paramètres > Commandes** :

| Action | Clavier 1 | Clavier 2 | Manette |
|---|---|---|---|
| Se déplacer | `Z` `Q` `S` `D` | Flèches | Stick gauche ou croix |
| Sauter | `Espace` | `;` | `X` |
| Attaque | `J` | `:` | `B` |
| Spéciale | `K` | `!` | `A` |
| Bouclier | `L` | `Maj droite` | `LT` / `RT` |
| Saisie | `I` | `Ctrl droit` | `LB` / `RB` |
| Attaque smash | `O` | `M` | Stick droit |
| Ultime | `U` | `ù` | `Back` |
| Arme | `E` | `,` | `Y` |
| Pause | `Échap` | `Échap` | `Start` |

Les touches sont celles d'un clavier AZERTY ; le jeu affiche les vraies touches de votre clavier. Les manettes sont
reconnues toutes seules (Xbox, PS4, PS5) : Paramètres > Commandes dessine la vôtre, chaque bouton relié à son action.
Sur une manette PlayStation ou Switch, les boutons sont aux mêmes places que sur la manette Xbox ci-dessus.

## Compiler

Le jeu est un projet Unity, dans `unity/`. Il faut Unity **6000.6.9f1**, pas une autre version. Sous Linux :

```bash
scripts/unity_test.sh             # les tests
scripts/unity_build.sh linux      # le jeu, dans unity/Builds/Linux
scripts/unity_build.sh windows    # le jeu, dans unity/Builds/Windows
```

Ces scripts copient d'abord les images et les sons de `assets/` dans le projet Unity. L'ancienne version du jeu, en C++
avec raylib, reste dans `src/`, mais elle n'avance plus.

## Crédits

- Combattants et armes en pixel art générés avec PixelLab ; effets faits dans Blender ; bruitages générés avec
  ElevenLabs.
- Polices Archivo, Inter et Exo 2 : SIL Open Font License 1.1 (`assets/fonts/`).
- Base de manettes SDL_GameControllerDB : licence zlib (`assets/gamecontrollerdb-LICENSE.txt`).
