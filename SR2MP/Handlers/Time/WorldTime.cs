using System.Net;
using SR2MP.Handlers.Internal;
using SR2MP.Packets.Utils;
using SR2MP.Packets.World;

namespace SR2MP.Handlers.Time;

[PacketHandler((byte)PacketType.WorldTime, HandlerType.Client)]
internal sealed class WorldTimeHandler : BasePacketHandler<WorldTimePacket>
{
    private float nextClockDiagnostic;

    protected override bool Handle(WorldTimePacket packet, IPEndPoint? _)
    {
        if (IsInRanchHouse || !double.IsFinite(packet.Time))
            return false;

        var worldModel = SceneContext.Instance.TimeDirector._worldModel;
        
        if (!Main.Client.HasHostClock || packet.Time > worldModel.worldTime)
        {
            var now = UnityEngine.Time.realtimeSinceStartup;
            if (packet.Time - worldModel.worldTime >= 60 && now >= nextClockDiagnostic)
            {
                nextClockDiagnostic = now + 5;
                SrLogger.LogMessage($"Guest clock correction: local={worldModel.worldTime:F2}, host={packet.Time:F2}.");
            }
            worldModel.worldTime = packet.Time;
            Main.Client.HasHostClock = true;
        }

        return false;
    }
}
