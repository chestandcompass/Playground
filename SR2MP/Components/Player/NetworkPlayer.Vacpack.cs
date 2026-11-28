using HarmonyLib;
using Il2CppMonomiPark.SlimeRancher.Player.PlayerItems;

namespace SR2MP.Components.Player;

internal partial class NetworkPlayer
{
    private VacuumItem? localVac;
    private byte shotSerial;
    private int lastShot = -1;
    private float vacBlend, shotKick, coilAngle;
    private Transform? vacCoil;
    private Quaternion coilRest;

    private void SetupVacpackAnimation()
    {
        // The held model is below the right hand; ignore the spare menu prop.
        vacCoil = rightHand.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "bone_vac_coil");
        if (vacCoil != null) coilRest = vacCoil.localRotation;
    }
    private byte ReadVacState()
    {
        if (localVac == null || !localVac.isActiveAndEnabled) return (byte)(shotSerial << 2);
        return (byte)((shotSerial << 2) | ((int)localVac._vacMode & 3));
    }

    internal static void RecordShot(VacuumItem item)
    {
        if (!GameHelpers.inGame) return;
        var player = SceneContext.Instance.Player.GetComponent<NetworkPlayer>();
        if (player != null && player.IsLocal && player.localVac != null && player.localVac.Pointer == item.Pointer)
            player.shotSerial = (byte)((player.shotSerial + 1) & 63);
    }

    private void AnimateVacpack()
    {
        var fresh = model != null && UnityEngine.Time.realtimeSinceStartup - model.LastVacUpdate < 1f
            && IsInLocalSceneGroup() && !model.OnlineGadgetMode;
        var state = fresh ? model!.VacState : (byte)0;
        var serial = state >> 2;
        if (fresh && lastShot >= 0 && serial != lastShot) shotKick = 1;
        lastShot = fresh ? serial : -1;
        vacBlend = Mathf.MoveTowards(vacBlend, (state & 3) == 2 ? 1 : 0, UnityEngine.Time.deltaTime * 8f);
        shotKick = Mathf.MoveTowards(shotKick, 0, UnityEngine.Time.deltaTime * 6f);
        coilAngle = vacBlend > .001f ? Mathf.Repeat(coilAngle + vacBlend * UnityEngine.Time.deltaTime * 540f, 360f)
            : Mathf.MoveTowardsAngle(coilAngle, 0, UnityEngine.Time.deltaTime * 540f);
        if (vacCoil != null) vacCoil.localRotation = coilRest * Quaternion.Euler(0, 0, coilAngle);
    }
    internal void VacpackSmoke(SR2MP.Client.Models.RemotePlayer player)
    {
        if (!MenuSmokeTest.Enabled) throw new InvalidOperationException("Developer test only.");
        void Check(bool ok, string text)
        {
            if (!ok) throw new InvalidOperationException("VACPACK SMOKE FAILED: " + text);
            SrLogger.LogMessage("VACPACK SMOKE PASS: " + text);
        }
        Check(hasAnimationController && rightHand != null && vacCoil != null, "held Vacpack animation bones are cached on the remote model");
        using var writer = SR2MP.Packets.Utils.PacketWriter.Borrow();
        writer.WritePacket(new SR2MP.Packets.Player.PlayerUpdatePacket {
            PlayerId = player.PlayerId, Position = player.Position, SceneGroup = player.SceneGroup, VacState = 254 });
        using var reader = SR2MP.Packets.Utils.PacketReader.Borrow(writer.ToSpan().ToArray());
        new SR2MP.Handlers.Player.PlayerUpdateHandler().Handle(reader);
        Check(player.VacState == 254 && UnityEngine.Time.realtimeSinceStartup - player.LastVacUpdate < 1,
            "movement packet preserves suction mode and short-shot counter through the real handler");
        AnimateVacpack();
        Check(vacBlend > 0, "received suction starts the remote animation");
        player.VacState = 2; // counter wraps from 63 to 0
        AnimateVacpack();
        Check(shotKick > 0, "a short shot and wrapped counter produce remote recoil");
        player.LastVacUpdate = UnityEngine.Time.realtimeSinceStartup - 2;
        for (var n = 0; n < 100; n++) AnimateVacpack();
        Check(vacBlend == 0 && shotKick == 0, "stale state stops suction and recoil");
        var local = SceneContext.Instance.Player.GetComponent<NetworkPlayer>();
        var old = local.shotSerial;
        local.localVac!.ShootEffect(0);
        Check(local.shotSerial == ((old + 1) & 63), "native local shot increments the transmitted counter");
    }

}

[HarmonyPatch(typeof(VacuumItem), nameof(VacuumItem.ShootEffect))]
internal static class VacpackShotAnimationPatch
{
    private static void Postfix(VacuumItem __instance)
    {
        NetworkPlayer.RecordShot(__instance);
    }
}
