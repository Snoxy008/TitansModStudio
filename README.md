<div align="center">

<img src="docs/images/logo.png" width="96" alt="">

# Titans Mod Studio

**Un bouton MODS dans Titans Tamer, et une bibliothèque de mods vérifiés.**

[**⬇ Télécharger l'installeur**](https://github.com/Snoxy008/TitansModStudio/releases/latest/download/TitansModStudio-Setup.exe) · [Bibliothèque](library/mods) · [Créer un mod](docs/creer-un-mod.md) · [Signaler un bug](https://github.com/Snoxy008/TitansModStudio/issues/new?template=bug.yml)

</div>

## Ce que ça ajoute au jeu

- **Un bouton MODS** dans le menu principal (et la touche F10 partout) :
  - **Installés** : active, désactive et règle chaque mod (curseurs, touches, cases à cocher générés tout seuls).
  - **Bibliothèque** : les mods publiés par la communauté, relus avant publication. Installation et mises à jour en un clic.
- **Mises à jour** : à chaque lancement, le jeu vérifie s'il existe une nouvelle version. Si oui, un bandeau propose de l'installer ; le jeu redémarre tout seul.
- **Nouveaux personnages, skins et accessoires** à partir de simples PNG et JSON ([format](docs/format-des-mods.md)).
- **Mods en code C#** (plugins BepInEx avec Harmony).

## Installation

1. Télécharge [**TitansModStudio-Setup.exe**](https://github.com/Snoxy008/TitansModStudio/releases/latest/download/TitansModStudio-Setup.exe) et lance-le.
2. Il trouve le jeu (sinon, choisis le dossier qui contient `Titans Tamer.exe`).
3. Il installe dans le dossier du jeu : BepInEx s'il manque, puis le gestionnaire de mods. Pas de droits administrateur, rien d'installé ailleurs.

Pour désinstaller : *Paramètres Windows › Applications › Titans Mod Studio*. BepInEx et les mods installés restent dans le jeu.

## Publier un mod

Voir [CONTRIBUTING.md](CONTRIBUTING.md) : on prépare un dossier (`mod.json` + images ou code), on le zippe et on le joint à une issue. Un robot le vérifie, puis un mainteneur le relit avant publication.

## Développement

```
src/Runtime/     plugins BepInEx : gestionnaire de mods (bouton MODS, bibliothèque, mises à jour),
                 contenu perso (persos, skins, accessoires), patcher
src/Installer/   installeur (un seul petit .exe)
library/mods/    la bibliothèque, un dossier par mod
tools/tms.py     vérification des mods, index de la bibliothèque, import des soumissions
scripts/         version, compilation et approbation des mods en code
```

Détails : [docs/developpement.md](docs/developpement.md).

## Licence

[MIT](LICENSE). Outil non officiel : le dépôt ne contient aucun fichier du jeu, qui reste la propriété de ses auteurs.
