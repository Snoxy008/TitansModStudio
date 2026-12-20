# Contribuer

## Publier un mod dans la bibliothèque

1. Crée ton mod dans **Titans Mod Studio** et teste-le dans le jeu (*Tester dans le jeu*).
2. Onglet **Tester et publier** : corrige tout ce qui est en rouge.
3. **Soumettre à la bibliothèque** : le Studio crée le `.zip` et ouvre le formulaire GitHub. Glisse le fichier dans le champ « Fichier du mod » et envoie.
4. Le robot vérifie le mod et répond dans l'issue (label `vérifié` ou `à corriger`).
5. Un mainteneur relit le contenu et le code, puis ajoute le label `approuvé`. Le mod est alors ajouté à `library/mods` et publié automatiquement.

Pour une **mise à jour**, augmente la version (*Infos du mod › +1*) et soumets à nouveau avec le même identifiant. Seul l'auteur d'origine peut mettre à jour un identifiant.

Tu peux aussi ouvrir une pull request qui ajoute ou modifie `library/mods/<id>/` (même format qu'un projet du Studio).

## Règles

- **18 ans et plus** : tous les personnages doivent avoir 18 ans ou plus. Pas d'exception.
- **Pas de vraies personnes.** Pas de contenu haineux, harcelant ou illégal.
- **Pas d'images explicites** dans la bibliothèque : GitHub l'interdit (voir ses [règles d'utilisation](https://docs.github.com/fr/site-policy/acceptable-use-policies/github-acceptable-use-policies)). Les mods restent libres de modifier le jeu chez chacun, mais ce qui est hébergé ici doit respecter ces règles.
- **Ton contenu à toi** : pas d'atlas complets du jeu ni d'œuvres d'autres personnes. Modifier quelques morceaux d'un perso pour un skin, c'est ok.
- **Code lisible et honnête** : envoyé en source (`src/*.cs`), compilé chez le joueur. Pas de téléchargement, de programme lancé, de fichier supprimé ni rien de caché. Le robot signale les appels sensibles et un humain relit tout.
- Taille max : 8 Mo par fichier, 40 Mo par mod. Fichiers autorisés : `.json .png .jpg .cs .md .txt`.

## Format d'un mod

Voir [docs/format-des-mods.md](docs/format-des-mods.md).

## Contribuer au code du Studio

Bugs et idées dans les [issues](https://github.com/Snoxy008/TitansModStudio/issues). Les pull requests sont bienvenues : voir [docs/developpement.md](docs/developpement.md). Les workflows vérifient que le Studio et l'installeur compilent.
