using System;
using HarmonyLib;

namespace TNRD.Zeepkist.GTR.Patching.Patches;

[HarmonyPatch(typeof(Instellingen), nameof(Instellingen.SaveWaarden))]
internal static class Instellingen_SaveWaarden
{
    internal static event Action Saved;

    private static void Postfix() => Saved?.Invoke();
}
