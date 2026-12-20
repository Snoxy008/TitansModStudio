# Contribuer

## Publier un mod dans la bibliothèque

1. Prépare ton mod (voir [docs/creer-un-mod.md](docs/creer-un-mod.md)) et teste-le dans le jeu.
2. Vérifie-le chez toi si tu as Python : `python tools/tms.py validate <dossier du mod> --markdown`.
3. Zippe le **contenu** du dossier (`mod.json` à la racine du .zip).
4. Ouvre une issue [**Soumettre un mod**](https://github.com/Snoxy008/TitansModStudio/issues/new?template=soumettre-un-mod.yml) et glisse le .zip dans le champ « Fichier du mod ».
5. Le robot vérifie le mod et répond dans l'issue (label `vérifié` ou `à corriger`).
6. Un mainteneur relit le contenu et le code, puis le publie. Le mod apparaît dans l'onglet **Bibliothèque** du menu MODS.

Pour une **mise à jour**, augmente `version` dans `mod.json` et soumets à nouveau avec le même `id`. Seul l'auteur d'origine peut mettre à jour un `id`.

## Règles

- **18 ans et plus** : tous les personnages doivent avoir 18 ans ou plus. Pas d'exception.
- **Pas de vraies personnes**, pas de contenu haineux, harcelant ou illégal.
- **Pas d'images explicites** dans la bibliothèque : GitHub l'interdit (voir ses [règles d'utilisation](https://docs.github.com/fr/site-policy/acceptable-use-policies/github-acceptable-use-policies)).
- **Ton contenu à toi** : pas de personnages d'autres œuvres, pas d'atlas complets du jeu, pas d'images d'autres artistes. Modifier quelques morceaux d'un perso du jeu pour un skin, c'est ok.
- **Code lisible et honnête**, envoyé en source (`src/*.cs`) : pas de téléchargement, de programme lancé, de fichier supprimé ni rien de caché. Le robot signale les appels sensibles ; un mainteneur relit tout et compile lui-même.
- Taille max : 8 Mo par fichier, 40 Mo par mod. Fichiers autorisés : `.json .png .jpg .cs .md .txt`.

## Pour les mainteneurs

- Mod **sans code** : vérifie le contenu, puis ajoute le label **`approuvé`** à l'issue. Il est publié automatiquement.
- Mod **avec code** : relis tout `src/`, puis lance `scripts\approuver-mod.cmd <numéro de l'issue>`. Le script compile le code avec ton jeu, range le mod dans `library/mods`, pousse et ferme l'issue.

## Contribuer au code

Bugs et idées dans les [issues](https://github.com/Snoxy008/TitansModStudio/issues), pull requests bienvenues : voir [docs/developpement.md](docs/developpement.md).
