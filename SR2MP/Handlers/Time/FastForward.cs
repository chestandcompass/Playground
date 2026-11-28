using System.Net;
using SR2MP.Handlers.Internal;
using SR2MP.Packets.Utils;
using SR2MP.Packets.World;

namespace SR2MP.Handlers.Time;

[PacketHandler((byte)PacketType.FastForward)]
internal sealed class BaseFastForwardHandler : BasePacketHandler<FastForwardPacket>
{
    protected override bool Handle(FastForwardPacket packet, IPEndPoint? _)
    {
        // Only the host can advance shared time; client requests are ignored.
        if (IsServerSide) return false;
        var timeDirector = SceneContext.Instance.TimeDirector;
        
        if (packet.Time <= timeDirector._worldModel.worldTime)
            return true;

        var previous = HandlingPacket;
        var previousHostTime = GuestRespawn.ApplyingHostTime;
        try
        {
            HandlingPacket = true;
            GuestRespawn.ApplyingHostTime = true;
            timeDirector.FastForwardTo(packet.Time);
        }
        finally
        {
            GuestRespawn.ApplyingHostTime = previousHostTime;
            HandlingPacket = previous;
        }
        return true;
    }
}
