# Développement

## Prérequis

- Windows, [.NET SDK 8](https://dotnet.microsoft.com/download) (compile aussi l'installeur .NET Framework 4.8), Python 3 (outils de la bibliothèque), [GitHub CLI](https://cli.github.com/) pour publier.
- **Titans Tamer installé** pour compiler les plugins : ils référencent les DLL du jeu, qui ne sont jamais dans le dépôt. Indique le dossier avec `TITANS_TAMER_DIR` (ou clone le dépôt dans le dossier du jeu).

## Projets

| Dossier | Rôle |
|---|---|
| `src/Runtime/ModManager` | Bouton MODS, onglets Installés et Bibliothèque, réglages, mises à jour en jeu |
| `src/Runtime/CustomContent` | Persos, skins, accessoires ; export des sprites (F11, ou `--cc-export-all`) |
| `src/Runtime/ModManagerPatcher` | Range les mods désactivés avant leur chargement |
| `src/Runtime/GameSpeed`, `TitansTweaks` | Exemples de plugins (publiés dans la bibliothèque) |
| `src/Installer` | Installeur : BepInEx + plugins dans le dossier du jeu, désinstallation |

`dotnet build src/Runtime/ModManager -c Release` compile et copie le plugin dans le jeu (`-p:DeployToGame=false` pour ne rien copier).

Unity 6.5 : pas de `Start()` ni de coroutine lancée depuis `Awake()` dans un plugin, le jeu plante. Tests sans fenêtre : `"Titans Tamer.exe" -batchmode`.

## Publier une version

1. Augmente `<Version>` dans `src/Installer/Installer.csproj`.
2. `scripts\release.cmd -Publish` : compile, crée `TitansModStudio.zip` (`runtime/`, `version.txt`, l'installeur) et `TitansModStudio-Setup.exe`, puis la release GitHub `vX.Y.Z`.

Les jeux équipés voient la nouvelle version au lancement : un bandeau propose de l'installer, le menu MODS télécharge le paquet et un petit script remplace les fichiers une fois le jeu fermé, puis le relance.

## La bibliothèque

- `library/mods/<id>/` : les mods. Chaque push sur `main` lance **Bibliothèque** (`.github/workflows/library.yml`), qui vérifie les mods, crée les paquets et publie `index.json` + les `.zip` dans la release `library`. Le jeu lit cet index.
- Soumissions par issue (`submission.yml`) : le robot vérifie le `.zip` joint et répond. Mod sans code : label **`approuvé`** → publié automatiquement. Mod avec code : `scripts\approuver-mod.cmd <n°>` après relecture (le code est compilé avec `scripts\compiler-mod.cmd`).
- En local : `python tools/tms.py validate <dossier|zip> --markdown`, `python tools/tms.py build`.
