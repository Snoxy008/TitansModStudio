# Développement

## Prérequis

- Windows, [.NET SDK 8](https://dotnet.microsoft.com/download) (compile aussi les projets .NET Framework 4.8), Node.js (pour récupérer l'éditeur Monaco), Python 3 (outils de la bibliothèque), [GitHub CLI](https://cli.github.com/) pour publier.
- **Titans Tamer installé** pour compiler le runtime : il référence les DLL du jeu, qui ne sont jamais dans le dépôt. Indique le dossier avec `TITANS_TAMER_DIR` (ou clone le dépôt dans le dossier du jeu).

## Projets

| Dossier | Cible | Rôle |
|---|---|---|
| `src/Runtime/ModManager` | netstandard2.1 | Bouton MODS en jeu, paquets, réglages, bandeau de mise à jour |
| `src/Runtime/CustomContent` | netstandard2.1 | Persos, skins, accessoires ; export des modèles (`--cc-export-all`) |
| `src/Runtime/ModManagerPatcher` | netstandard2.1 | Range les mods désactivés avant leur chargement |
| `src/Studio` | net48 + WebView2 | L'application. `Host/` = moteur C# (fichiers, Roslyn, GitHub), `web/` = interface |
| `src/Installer` | net48 | Installeur, mise à jour (`--update`) et désinstallation (`--uninstall`) |

## Lancer le Studio en développement

```powershell
cd src/Studio
npm install                 # puis copie node_modules/monaco-editor/min/vs dans web/vendor/monaco/vs
dotnet build -c Release
bin/Release/TitansModStudio.exe --devtools
```

`--capture <dossier> "#/route" ...` fait des captures de l'interface sans afficher la fenêtre (tests).

## Publier une version

1. Augmente `<Version>` dans `src/Studio/TitansModStudio.csproj` et `src/Installer/Installer.csproj`.
2. `scripts\release.cmd -Publish` : compile tout, crée `TitansModStudio.zip` et `TitansModStudio-Setup.exe`, puis la release GitHub `vX.Y.Z`.

Les Studios installés voient la nouvelle version à leur prochain lancement, et le jeu affiche un bandeau.

Contenu de `TitansModStudio.zip` : `studio/` (l'application, avec l'installeur pour les mises à jour), `runtime/plugins` et `runtime/patchers` (copiés dans `BepInEx`), `version.txt`.

## La bibliothèque

- `library/mods/<id>/` : les mods en source. Chaque push sur `main` lance **Bibliothèque** (`.github/workflows/library.yml`), qui vérifie les mods, crée les paquets et publie `index.json` + les `.zip` dans la release `library`.
- Soumissions par issue (`submission.yml`) : le robot vérifie le `.zip` joint et répond. Pour publier, un mainteneur ajoute le label **`approuvé`** : le mod est copié dans `library/mods`, commité, puis la bibliothèque est reconstruite.
- Labels utilisés : `soumission`, `vérifié`, `à corriger`, `approuvé`.
- En local : `python tools/tms.py validate <dossier|zip> --markdown`, `python tools/tms.py build`.

Avant d'approuver, relis **le contenu** (règles de CONTRIBUTING.md, en particulier : 18 ans et plus, pas d'images explicites) et **tout le code** (`src/`), même quand le robot ne signale rien.
