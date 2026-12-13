using HarmonyLib;
using SR2MP.Components.Actor;
using SR2MP.Shared.Managers;

namespace SR2MP.Patches.Actor;

internal static class NaturalSpawnAuthority
{
    internal static bool CanSpawnWildActors()
        => CoopSaveManager.Role != "guest" || Main.Server.IsRunning;

    internal static bool CanProduce(Component source)
    {
        if (!CoopSaveManager.Enabled) return true;
        var actor = source.GetComponent<NetworkActor>();
        return actor != null ? actor.LocallyOwned : CanSpawnWildActors();
    }
}

[HarmonyPatch(typeof(DirectedActorSpawner), nameof(DirectedActorSpawner.CanSpawn))]
internal static class WildActorSpawnAuthority
{
    private static bool Prefix(ref bool __result)
    {
        if (NaturalSpawnAuthority.CanSpawnWildActors()) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(DirectedActorSpawner), nameof(DirectedActorSpawner.CanContinueSpawning))]
internal static class WildActorSpawnContinuationAuthority
{
    private static bool Prefix(ref bool __result)
    {
        if (NaturalSpawnAuthority.CanSpawnWildActors()) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(DirectedAnimalSpawner), nameof(DirectedAnimalSpawner.CanSpawn))]
internal static class WildAnimalSpawnAuthority
{
    private static bool Prefix(ref bool __result)
    {
        if (NaturalSpawnAuthority.CanSpawnWildActors()) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(Reproduce), nameof(Reproduce.ShouldReproduce))]
internal static class ChickenBreedingAuthority
{
    private static bool Prefix(Reproduce __instance, ref bool __result)
    {
        if (NaturalSpawnAuthority.CanProduce(__instance)) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(SlimeEat), nameof(SlimeEat.Produce))]
internal static class SlimeProductionAuthority
{
    private static bool Prefix(SlimeEat __instance) => NaturalSpawnAuthority.CanProduce(__instance);
}
