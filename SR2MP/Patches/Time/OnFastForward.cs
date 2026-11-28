using HarmonyLib;
using SR2MP.Packets.World;
using SR2MP.Shared.Managers;

namespace SR2MP.Patches.Time;

[HarmonyPatch(typeof(TimeDirector), nameof(TimeDirector.FastForwardTo))]
internal static class OnFastForward
{
    public static bool Prefix(out bool __state)
    {
        __state = !GuestRespawn.IsGuest || GuestRespawn.ApplyingHostTime;
        return __state;
    }

    public static void Postfix(double fastForwardUntil, bool __state)
    {
        if (!__state) return;
        NetworkGardenManager.RestoreAfterTimeSkip();

        if (HandlingPacket)
            return;

        var packet = new FastForwardPacket
        {
            Time = fastForwardUntil
        };

        Main.SendToAllOrServer(packet);
    }
}
