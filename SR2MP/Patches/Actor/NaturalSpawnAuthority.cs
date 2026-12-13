using HarmonyLib;
using SR2MP.Components.Actor;
using SR2MP.Shared.Managers;

namespace SR2MP.Patches.Actor;

internal static class NaturalSpawnAuthority
{
    internal static bool CanSpawnWildActors()
        => CoopSaveManager.Role != "guest" || Main.Server.IsRunning;

    private const float GuestSpawnBuffer = 160f;

    internal static bool CanActivateSpawner(DirectedActorSpawner spawner)
    {
        if (CanSpawnWildActors()) return true;
        if (!Main.Client.IsJoined || !spawner || SystemContext.Instance.SceneLoader.IsSceneLoadInProgress)
            return false;

        // Never grant a guest permission using stale or missing peer positions.
        // Leave native spawn checks in control of whether the area is active.
        try
        {
            var transform = spawner.transform;
            return transform && PlayerManager.CanActivateGuestSpawner(transform.position,
                GuestSpawnBuffer + Mathf.Max(0, spawner.Radius), UnityEngine.Time.realtimeSinceStartup);
        }
        catch (Il2CppInterop.Runtime.Il2CppException ex) when
            (ex.Message.Contains("The component is not attached to any game object"))
        {
            // Unity can invoke the continuation while tearing down a spawner.
            return false;
        }
    }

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
    private static bool Prefix(DirectedActorSpawner __instance, ref bool __result)
    {
        if (NaturalSpawnAuthority.CanActivateSpawner(__instance)) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(DirectedActorSpawner), nameof(DirectedActorSpawner.CanContinueSpawning))]
internal static class WildActorSpawnContinuationAuthority
{
    private static bool Prefix(DirectedActorSpawner __instance, ref bool __result)
    {
        if (NaturalSpawnAuthority.CanActivateSpawner(__instance)) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(DirectedAnimalSpawner), nameof(DirectedAnimalSpawner.CanSpawn))]
internal static class WildAnimalSpawnAuthority
{
    private static bool Prefix(DirectedAnimalSpawner __instance, ref bool __result)
    {
        if (NaturalSpawnAuthority.CanActivateSpawner(__instance)) return true;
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
