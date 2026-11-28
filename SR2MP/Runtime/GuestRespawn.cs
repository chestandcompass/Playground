using HarmonyLib;
using Il2CppMonomiPark.SlimeRancher.Event;
using Il2CppMonomiPark.SlimeRancher.UI;
using Il2CppMonomiPark.SlimeRancher.UI.RanchHouse;
using SR2MP.Shared.Managers;

namespace SR2MP.Runtime;

internal static class GuestRespawn
{
    private static bool respawning;
    internal static bool TestGuest;
    internal static bool IsGuest => CoopSaveManager.Role == "guest" || (MenuSmokeTest.Enabled && TestGuest);
    internal static bool ApplyingHostTime;
    internal static bool IsRespawning => respawning;

    internal static void Reset() { respawning = false; ApplyingHostTime = false; }

    internal static void Respawn(PlayerDeathHandler handler)
    {
        if (respawning) return;
        respawning = true;
        var deadFlag = handler._isPlayerDead;
        try
        {
            if (deadFlag != null) deadFlag.Value = true;
            SceneContext.Instance.PlayerState.Ammo.Clear();
            CoopSaveManager.SavePlayer();
            // Use the game's native recovery and spawn location, without the
            // ranch-house sleep selection or a local fast-forward request.
            handler.ResetPlayer(true, (Action)(() =>
            {
                try
                {
                    SceneContext.Instance.PlayerState.Ammo.Clear();
                    CoopSaveManager.SavePlayer();
                }
                finally
                {
                    if (deadFlag != null) deadFlag.Value = false;
                    respawning = false;
                }
            }));
        }
        catch (Exception ex)
        {
            respawning = false;
            if (deadFlag != null) deadFlag.Value = false;
            SrLogger.LogError("Guest respawn failed: " + ex);
            if (Main.Client.IsConnected)
            {
                SessionGuard.Failure("Could not respawn. Rejoin to continue.");
                Main.Client.Disconnect();
            }
        }
    }
}

[HarmonyPatch(typeof(PlayerDeathHandler), nameof(PlayerDeathHandler.OnDeath))]
internal static class GuestDeathPatch
{
    internal static bool Prefix(PlayerDeathHandler __instance)
    {
        if (!GuestRespawn.IsGuest) return true;
        if (Main.Client.IsJoined || (MenuSmokeTest.Enabled && GuestRespawn.TestGuest)) GuestRespawn.Respawn(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(RanchHouseViewModel), MethodType.Constructor, new[] { typeof(IEventDirector), typeof(Il2CppSystem.Collections.Generic.IReadOnlyList<RanchHouseMenuItemDataBase>) })]
internal static class GuestSleepMenuPatch
{
    internal static void Postfix(RanchHouseViewModel __instance)
    {
        if (!GuestRespawn.IsGuest) return;
        for (var i = __instance._items.Count - 1; i >= 0; i--)
        {
            var sleep = __instance._items[i]._data.TryCast<RanchHouseSleepItemData>();
            if (sleep != null && sleep.SleepType != RanchHouseSleepType.NONE) __instance._items.RemoveAt(i);
        }
    }
}

[HarmonyPatch(typeof(RanchHouseUI), nameof(RanchHouseUI.Sleep))]
internal static class GuestSleepActionPatch
{
    internal static bool Prefix(RanchHouseSleepType type)
        => !GuestRespawn.IsGuest || type == RanchHouseSleepType.NONE;
}
