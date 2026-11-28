using System.Collections;
using System.Net;
using Il2CppMonomiPark.SlimeRancher.Event;
using Il2CppMonomiPark.SlimeRancher.UI;
using Il2CppMonomiPark.SlimeRancher.UI.RanchHouse;
using SR2MP.Handlers.Time;
using SR2MP.Packets.Utils;
using SR2MP.Packets.World;

namespace SR2MP.Runtime;

internal static class GuestRespawnSmoke
{
    internal static IEnumerator Run()
    {
        if (!MenuSmokeTest.Enabled || !Main.Server.IsRunning || Main.Server.GetClientCount != 0)
            throw new InvalidOperationException("Use an isolated host test without peers.");
        void Check(bool ok, string text)
        {
            if (!ok) throw new InvalidOperationException("GUEST RESPAWN FAILED: " + text);
            SrLogger.LogMessage("GUEST RESPAWN PASS: " + text);
        }
        var time = SceneContext.Instance.TimeDirector;
        var before = time._worldModel.worldTime;
        using (var writer = PacketWriter.Borrow())
        {
            writer.WritePacket(new FastForwardPacket { Time = before + 3600 });
            using var reader = PacketReader.Borrow(writer.ToSpan().ToArray());
            var serverHandler = new BaseFastForwardHandler { IsServerSide = true };
            serverHandler.Handle(reader, new IPEndPoint(IPAddress.Loopback, 12345));
            Check(time._worldModel.worldTime == before, "host ignores a guest fast-forward packet");
        }
        var saved = GuestPlayerProfile.Capture();
        var sleep = ScriptableObject.CreateInstance<RanchHouseSleepItemData>();
        var close = ScriptableObject.CreateInstance<RanchHouseCloseItemData>();
        sleep._sleepType = RanchHouseSleepType.FOR_HOURS;
        sleep._timeValue = 6;
        var items = new Il2CppSystem.Collections.Generic.List<RanchHouseMenuItemDataBase>();
        items.Add(sleep); items.Add(close);
        var director = SceneContext.Instance.eventDirector.Cast<IEventDirector>();
        var nativeItems = items.Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<RanchHouseMenuItemDataBase>>();
        var hostMenu = new RanchHouseViewModel(director, nativeItems);
        Check(hostMenu._items.Count == 2, "host retains the native sleep menu");
        GuestRespawn.TestGuest = true;
        try
        {
            var guestMenu = new RanchHouseViewModel(director, nativeItems);
            Check(guestMenu._items.Count == 1 && guestMenu._items[0]._data.TryCast<RanchHouseCloseItemData>() != null,
                "guest sleep entries are removed while the exit entry remains");
            time.FastForwardTo(before + 7200);
            Check(time._worldModel.worldTime == before, "guest local time advancement is blocked");
            var type = ActorManager.ActorTypes.Values.First(t => t != null && t.name.Contains("Plort"));
            var ammo = SceneContext.Instance.PlayerState.Ammo;
            ammo.Slots[0]._id = type; ammo.Slots[0].Count = 3;
            var handler = SceneContext.Instance.Player.GetComponent<PlayerDeathHandler>();
            handler.OnDeath(handler._killOnTrigger, null, "Playground isolated respawn check");
            var deadline = Time.realtimeSinceStartup + 30;
            while (GuestRespawn.IsRespawning && Time.realtimeSinceStartup < deadline) yield return null;
            Check(!GuestRespawn.IsRespawning && GameHelpers.inGame, "native respawn completes without a sleep choice");
            Check(SceneContext.Instance.PlayerState.Ammo.Slots.ToArray().All(s => s.Count == 0), "respawn leaves every Vacpack slot empty");
            Check(SceneContext.Instance.PlayerState.GetCurrHealth() > 0, "native respawn restores living health");
            Check(!Resources.FindObjectsOfTypeAll<RanchHouseUI>().Any(ui => ui.gameObject.activeInHierarchy), "death does not open the ranch sleep screen");
        }
        finally
        {
            GuestRespawn.TestGuest = false;
            GuestRespawn.Reset();
            if (GameHelpers.inGame) GuestPlayerProfile.Restore(saved);
            Object.Destroy(sleep); Object.Destroy(close);
        }
    }
}
