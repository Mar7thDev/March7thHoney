using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Scene;

public sealed class PacketWorldUnlockScRsp : BasePacket
{
    public PacketWorldUnlockScRsp(uint worldId, Retcode code) : base(CmdIds.WorldUnlockScRsp)
    {
        SetData(new WorldUnlockScRsp { CFDCEEMIOCO = worldId, Retcode = (uint)code });
    }
}
