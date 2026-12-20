<div align="center">

<img src="src/Studio/web/logo.png" width="96" alt="">

# Titans Mod Studio

**Créer, installer et partager des mods pour Titans Tamer.**
Persos, skins, accessoires et code C# dans une seule application, avec une bibliothèque communautaire de mods vérifiés.

[**⬇ Télécharger l'installeur**](https://github.com/Snoxy008/TitansModStudio/releases/latest/download/TitansModStudio-Setup.exe) · [Bibliothèque](library/) · [Documentation](docs/) · [Signaler un bug](https://github.com/Snoxy008/TitansModStudio/issues/new?template=bug.yml)

</div>

![Accueil du Studio](docs/images/accueil.png)

## Ce que ça fait

| | |
|---|---|
| 🧑‍🎨 **Éditeur de personnages** | Un nouveau perso basé sur Jinx, Raven ou Starfire, avec son nom, sa fiche, son apparence et sa propre sauvegarde. Aperçu du perso en entier, recoloration en direct, import d'images (le fond uni est retiré tout seul). |
| 👕 **Skins** | Remplace ou recolore n'importe quel morceau des persos du jeu. |
| 💎 **Accessoires** | Chapeaux, bijoux, lunettes… à placer **à la souris** sur le perso. Ils apparaissent dans le menu des accessoires et dans la boutique du jeu. |
| 💻 **Code C#** | Éditeur de code de type VS Code (Monaco) avec l'autocomplétion des classes du jeu, de Unity, de BepInEx et de Harmony. La compilation est intégrée : pas besoin de Visual Studio ni du SDK .NET. |
| 📚 **Bibliothèque** | Mods de la communauté, **vérifiés avant publication** (robot + relecture humaine). Installation et mises à jour en un clic. |
| 🔄 **Toujours à jour** | L'installeur prend la dernière version, le Studio vérifie les mises à jour à chaque lancement, et le jeu affiche un bandeau quand une nouvelle version existe. |
| 🎮 **Dans le jeu** | Bouton **MODS** dans le menu principal (ou F10) pour activer, désactiver et régler chaque mod. |

![Bibliothèque](docs/images/bibliotheque.png)

## Installation

1. Télécharge [**TitansModStudio-Setup.exe**](https://github.com/Snoxy008/TitansModStudio/releases/latest/download/TitansModStudio-Setup.exe) et lance-le.
2. Il trouve le jeu tout seul (sinon, indique le dossier qui contient `Titans Tamer.exe`).
3. C'est tout : il installe BepInEx s'il manque, les plugins de Titans Mod Studio dans le jeu, et le Studio (sans droits administrateur).

Pour désinstaller : *Paramètres Windows › Applications › Titans Mod Studio*. Tes mods et tes projets sont conservés.

> Windows 10 ou 11 requis. Le Studio utilise .NET Framework 4.8 et Microsoft Edge WebView2, déjà présents sur Windows à jour.

## Publier un mod

Dans le Studio : **Créer › ton mod › Tester et publier › Soumettre à la bibliothèque**. Le Studio crée le paquet et ouvre le formulaire GitHub. Le robot vérifie le mod et répond en quelques minutes. Un mainteneur relit ensuite le contenu (et le code s'il y en a) avant de l'ajouter à la bibliothèque. Les règles sont dans [CONTRIBUTING.md](CONTRIBUTING.md).

## Pour les développeurs

```
src/Runtime/     plugins BepInEx chargés par le jeu (gestionnaire de mods, contenu perso, patcher)
src/Studio/      l'application : moteur C# (Host/) + interface HTML/CSS/JS (web/)
src/Installer/   installeur et programme de mise à jour (un seul petit .exe)
library/mods/    la bibliothèque : un dossier par mod, en source
tools/tms.py     vérification des mods, construction de l'index, import des soumissions
scripts/         fabrication et publication d'une version
```

- `dotnet build src/Studio -c Release`, puis lancer `src/Studio/bin/Release/TitansModStudio.exe` (`--devtools` ouvre les outils de développement).
- Le runtime se compile contre les DLL du jeu, qui ne sont pas dans le dépôt. Il faut Titans Tamer installé : variable `TITANS_TAMER_DIR`, ou dépôt cloné dans le dossier du jeu.
- `scripts\release.cmd` construit une version ; `scripts\release.cmd -Publish` la publie sur GitHub.

Détails : [docs/developpement.md](docs/developpement.md).

## Licence

[MIT](LICENSE). Outil non officiel : le dépôt ne contient aucun fichier du jeu, qui reste la propriété de ses auteurs.
