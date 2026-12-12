using HarmonyLib;
using Il2CppMonomiPark.SlimeRancher.UI.Map;
using SR2MP.Packets.World;

namespace SR2MP.Patches.Map;

[HarmonyPatch(typeof(MapNodeActivator), nameof(MapNodeActivator.Activate))]
internal static class OnMapUnlocked
{
    public static bool Prefix(MapNodeActivator __instance)
    {
        if (!Main.Client.IsConnected || Main.Server.IsRunning)
            return true;

        var node = __instance._fogRevealEvent.DataKey;
        var events = SceneContext.Instance.eventDirector._model.table;
        return !events.TryGetValue(MapEventKey, out var unlocked) || !unlocked.ContainsKey(node);
    }

    public static void Postfix(MapNodeActivator __instance, bool __runOriginal)
    {
        if (!__runOriginal)
            return;

        var packet = new MapUnlockPacket
        {
            // NodeID = __instance._fogRevealEvent._dataKey,
            NodeID =__instance._fogRevealEvent.DataKey
        };

        Main.SendToAllOrServer(packet);
    }
}
