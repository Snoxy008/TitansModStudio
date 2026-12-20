# Format des mods

Un mod est un dossier (ou un `.zip` de ce dossier). C'est le même format pour un mod installé dans le jeu (`BepInEx\TMS\mods\<id>`) et un mod de la bibliothèque (`library/mods/<id>`).

```
mon-mod/
├─ mod.json                          ← obligatoire
├─ preview.png                       ← image de la bibliothèque (carrée, facultative)
├─ content/
│  ├─ Characters/<Dossier>/character.json  + <atlas>/<sprite>.png
│  ├─ Skins/<Dossier>/skin.json            + <atlas>/<sprite>.png
│  └─ Accessories/<Dossier>/accessory.json + image.png
├─ src/*.cs                          ← code C# (source)
└─ bin/<id>.dll                      ← code compilé : ajouté par le mainteneur, jamais par l'auteur
```

## mod.json

```json
{
  "id": "pseudo.mon-mod",
  "name": "Mon mod",
  "version": "1.0.0",
  "author": "pseudo",
  "description": "Ce que fait le mod.",
  "tags": ["personnage", "accessoire"],
  "game": "Titans Tamer"
}
```

- `id` : 3 à 64 caractères (`a-z 0-9 . - _`). Il ne change jamais : c'est lui qui relie les mises à jour.
- `version` : `MAJEUR.MINEUR.CORRECTIF`. À augmenter à chaque publication.

## Personnage : `character.json`

```json
{ "name": "Séléné", "base": "Jinx", "age": "24", "breastSize": "", "crime": "…", "isNew": true, "renameInTexts": true }
```

- `base` : `Jinx`, `Raven` ou `Starfire` (corps, animations et voix).
- `age` : **obligatoire, 18 ou plus**. Un perso sans âge valide est refusé par le jeu et par la bibliothèque.
- Les sprites remplacés vont dans `<atlas>/<sprite>.png` : atlas `jinx`, `ravees` ou `stars`, avec le même nom que le sprite du jeu (ex : `jinx/head.png`). L'image est mise à la taille du sprite d'origine, en gardant le même cadrage.
- Le perso a sa propre sauvegarde.

## Skin : `skin.json`

```json
{ "name": "Tenue bleue", "description": "…", "enabled": true }
```

Mêmes fichiers `<atlas>/<sprite>.png` qu'un personnage, mais appliqués aux persos du jeu eux-mêmes.

## Accessoire : `accessory.json`

```json
{
  "name": "Barrette lunaire", "character": "*", "tab": "Accessories", "cost": 20,
  "image": "image.png", "attachTo": "head",
  "position": { "x": 3.6, "y": 3.84 }, "scale": 0.42, "rotation": -18, "pixelsPerUnit": 0,
  "sortLike": "Cat Ears", "sortingOrderOffset": 1, "lewdness": "Generic", "flipX": false
}
```

| Clé | Rôle |
|---|---|
| `character` | `*` (tous), `Jinx`, `Raven`, `Starfire`, ou le nom d'un perso custom |
| `tab` | Onglet du menu : `Hats`, `Accessories`, `Tops`, `Bottoms`, `Underwear`, `Toys` |
| `cost` | `0` = gratuit et possédé ; sinon il s'achète dans la boutique |
| `attachTo` | Objet du perso qu'il suit (nom ou fin de chemin, ex : `head`, `headMover/head`) |
| `position`, `scale`, `rotation` | Placement local, en unités du jeu (environ 61 pixels du sprite par unité) |
| `sortLike`, `sortingOrderOffset` | Ordre d'affichage : comme cet objet du jeu, +1 devant, -1 derrière |
| `lewdness` | Réaction du perso : `None`, `Generic`, `Lewd` |

## Code : `src/*.cs`

Une classe `[BepInPlugin("<id du mod>", "Nom", "1.0.0")]` qui hérite de `BaseUnityPlugin`. Voir [creer-un-mod.md](creer-un-mod.md). Dans une soumission, **aucune DLL n'est acceptée** : un mainteneur relit le source et le compile (`scripts\compiler-mod.cmd`), ce qui ajoute `bin/<id>.dll`.
