# Coder un mod

Dans le Studio : **Créer › Nouveau mod › Code C#**, ou ajoute un fichier dans la section *Code* d'un mod existant.

## Le plugin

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

## Modifier le jeu avec Harmony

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

L'autocomplétion du Studio connaît toutes les classes du jeu (même leurs membres privés), de Unity, de BepInEx et de Harmony. Le bouton **Extraits** insère des modèles prêts à l'emploi.

## Réglages dans le menu MODS

```csharp
internal static ConfigEntry<float> Multiplicateur;
// dans Awake :
Multiplicateur = Config.Bind("Général", "Multiplicateur", 2f,
    new ConfigDescription("Combien de fois plus d'argent", new AcceptableValueRange<float>(0.5f, 10f)));
```

Chaque réglage apparaît automatiquement dans le menu **MODS** du jeu (curseur, case à cocher, touche…).

## Compiler et tester

- **Compiler** (F5) : erreurs et avertissements en bas, soulignés dans le code ; clique pour y aller.
- **Tester dans le jeu** : installe le mod (le code est compilé dans `BepInEx\plugins\TMS\<id>.dll`) et lance le jeu.
- Les logs sont dans `BepInEx\LogOutput.log` (*Paramètres › Journal du jeu*).

## Exemples

[`library/mods/exemples.vitesse-du-jeu`](../library/mods/exemples.vitesse-du-jeu) et [`library/mods/exemples.reglages-titans`](../library/mods/exemples.reglages-titans).
