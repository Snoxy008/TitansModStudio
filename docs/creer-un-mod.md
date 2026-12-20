# Créer un mod

Un mod est un dossier avec un `mod.json`, posé dans `BepInEx\TMS\mods\<id>\` du jeu. Il est chargé au lancement du jeu et apparaît dans le menu **MODS**.

## 1. Le dossier

```
BepInEx\TMS\mods\pseudo.mon-mod\
├─ mod.json
├─ preview.png              (facultatif, carré, pour la bibliothèque)
└─ content\Characters | Skins | Accessories\…
```

`mod.json` :

```json
{ "id": "pseudo.mon-mod", "name": "Mon mod", "version": "1.0.0", "author": "pseudo", "description": "Ce que fait le mod.", "tags": ["accessoire"] }
```

Le détail de chaque type est dans [format-des-mods.md](format-des-mods.md).

## 2. Les modèles des sprites

Pour redessiner un morceau de perso, pars de l'image d'origine pour garder le même cadrage. Dans le jeu, la touche **F11** exporte en PNG tous les sprites de l'écran affiché dans `BepInEx\TMS\export\<scène>\`. Le fichier `hierarchy.txt` y liste aussi les parties du corps, à utiliser dans `attachTo` pour les accessoires.

Exemple de skin : copie `export\TitansJinx\jinx\prisonTop.png` dans `content\Skins\MaTenue\jinx\prisonTop.png`, modifie-le dans ton logiciel de dessin, et ajoute un `skin.json`.

## 3. Tester

Lance le jeu, ouvre **MODS** : ton mod est dans *Installés*. Si quelque chose ne marche pas, regarde `BepInEx\LogOutput.log`.

## 4. Du code

Le code d'un mod se met dans `src\*.cs`. Pour le tester chez toi, compile-le en plugin BepInEx (netstandard2.1, références vers les DLL du jeu : le plus simple est de partir de [src/Runtime/GameSpeed](../src/Runtime/GameSpeed)) et copie la DLL dans `BepInEx\plugins\TMS\<id>.dll`.

Dans la bibliothèque, seul le code source est envoyé. Un mainteneur le relit, puis le compile lui-même avant de le publier.

### Le plugin

```csharp
using BepInEx;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("pseudo.mon-mod", "Mon mod", "1.0.0")]
public class Plugin : BaseUnityPlugin
{
    private void Awake()
    {
        new Harmony("pseudo.mon-mod").PatchAll();   // applique les [HarmonyPatch] du mod
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8)) Logger.LogInfo("F8 !");
    }
}
```

> ⚠️ **Unity 6.5** : BepInEx charge les plugins très tôt. **Pas de `Start()` ni de coroutine** dans un plugin, sinon le jeu plante. `Awake()` ne sert qu'à la config et à Harmony ; le reste va dans `Update()`, `OnGUI()` ou des patchs.

### Modifier le jeu avec Harmony

```csharp
[HarmonyPatch(typeof(TitansMoneyCalculator), "calcMoneyMade")]
internal static class PlusDArgent
{
    private static void Postfix(ref int __result) => __result *= 2;
}
```

- `Prefix` s'exécute avant la méthode (retourner `false` l'empêche de s'exécuter), `Postfix` après.
- `__instance` = l'objet, `__result` = la valeur renvoyée, `___champ` = un champ privé.
- `Traverse.Create(obj).Field("champ").GetValue<T>()` pour lire un champ privé ailleurs.


### Réglages dans le menu MODS

```csharp
internal static ConfigEntry<float> Multiplicateur;
// dans Awake :
Multiplicateur = Config.Bind("Général", "Multiplicateur", 2f,
    new ConfigDescription("Combien de fois plus d'argent", new AcceptableValueRange<float>(0.5f, 10f)));
```

Chaque réglage apparaît automatiquement dans le menu **MODS** du jeu (curseur, case à cocher, touche…).

### Exemples

[`library/mods/exemples.vitesse-du-jeu`](../library/mods/exemples.vitesse-du-jeu) et [`library/mods/exemples.reglages-titans`](../library/mods/exemples.reglages-titans).
