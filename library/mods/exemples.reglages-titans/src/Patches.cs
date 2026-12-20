using HarmonyLib;

namespace TitansTweaks
{
    // Argent gagné en fin de journée (DayCanvas appelle calcMoneyMade).
    [HarmonyPatch(typeof(TitansMoneyCalculator), nameof(TitansMoneyCalculator.calcMoneyMade))]
    internal static class MoneyPatch
    {
        private static void Postfix(ref int __result)
        {
            __result = (int)(__result * Plugin.MoneyMultiplier.Value + 0.5f);
        }
    }

    // Tous les gains de corruption passent par incCorruption(float).
    [HarmonyPatch(typeof(CorruptionManager), nameof(CorruptionManager.incCorruption), typeof(float))]
    internal static class CorruptionPatch
    {
        private static void Prefix(ref float inc)
        {
            if (inc > 0f) inc *= Plugin.CorruptionMultiplier.Value;
        }
    }

    // Gains d'amour (on ne touche pas aux valeurs négatives = baisse naturelle).
    [HarmonyPatch(typeof(LoveManager), nameof(LoveManager.incLove), typeof(float))]
    internal static class LovePatch
    {
        private static void Prefix(ref float inc)
        {
            if (inc > 0f) inc *= Plugin.LoveMultiplier.Value;
        }
    }

    // Durée du chrono de la journée.
    [HarmonyPatch(typeof(DayTimer), nameof(DayTimer.startCustomTime))]
    internal static class DayDurationPatch
    {
        private static void Prefix(ref float t)
        {
            t *= Plugin.DayDurationMultiplier.Value;
        }
    }
}
