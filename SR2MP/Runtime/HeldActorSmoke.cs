using Il2CppMonomiPark.SlimeRancher.Player.PlayerItems;
using SR2MP.Packets.Actor;
using SR2MP.Shared.Managers;

namespace SR2MP.Runtime;

internal static class HeldActorSmoke
{
    internal static void Run()
    {
        if (!MenuSmokeTest.Enabled || !Main.Server.IsRunning || Main.Server.GetClientCount != 0)
            throw new InvalidOperationException("Use an isolated host world without guests.");
        var model = ActorManager.Actors.Values.First(a => a != null && a.GetGameObject() != null && a.TryGetNetworkComponent(out _));
        model.TryGetNetworkComponent(out var actor);
        var obj = model.GetGameObject();
        var vac = SceneContext.Instance.Player.GetComponent<PlayerItemController>()._vacuumItem;
        var previousHeld = vac._held;
        var previousOwner = actor.CurrentOwnerId;
        var previousLocal = actor.LocallyOwned;
        try
        {
            vac._held = obj;
            actor.CurrentOwnerId = LocalID;
            actor.LocallyOwned = true;
            var request = new ActorTransferPacket { ActorId = model.actorId, OwnerId = "OTHER_TEST_OWNER" };
            if (!NetworkActorManager.RejectHostHeldTransfer(request) || vac._held != obj || actor.CurrentOwnerId != LocalID || !actor.LocallyOwned)
                throw new InvalidOperationException("A remote ownership claim released the host-held object.");
            if (!NetworkActorManager.IsHeldLocally(model.actorId.Value))
                throw new InvalidOperationException("Held actor movement protection is missing.");
            vac._held = null;
            if (NetworkActorManager.RejectHostHeldTransfer(request))
                throw new InvalidOperationException("Released object remained permanently locked.");
            SrLogger.LogMessage("HELD ACTOR PASS: host grip survives ownership claims; released objects remain transferable.");
        }
        finally
        {
            vac._held = previousHeld;
            actor.CurrentOwnerId = previousOwner;
            actor.LocallyOwned = previousLocal;
            NetworkActorManager.IsHeldLocally(0, true);
        }
    }
}
