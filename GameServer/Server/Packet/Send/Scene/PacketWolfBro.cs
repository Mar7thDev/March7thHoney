using Google.Protobuf;
using March7thHoney.GameServer.Game.Scene;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Scene;

internal static class PacketWolfBro
{
    internal static BasePacket Reply(IMessage request, SceneInstance.BoardReply result)
    {
        var code = (uint)result.Code;
        var game = result.Game;
        return request switch
        {
            StartWolfBroGameCsReq => BasePacket.Create(CmdIds.StartWolfBroGameScRsp,
                new StartWolfBroGameScRsp { Retcode = code, GameData = game }),
            GetWolfBroGameDataCsReq => BasePacket.Create(CmdIds.GetWolfBroGameDataScRsp,
                new GetWolfBroGameDataScRsp { Retcode = code, GameData = game }),
            ArchiveWolfBroGameCsReq => BasePacket.Create(CmdIds.ArchiveWolfBroGameScRsp,
                new ArchiveWolfBroGameScRsp { Retcode = code, GameData = game }),
            RestoreWolfBroGameArchiveCsReq => BasePacket.Create(CmdIds.RestoreWolfBroGameArchiveScRsp,
                new RestoreWolfBroGameArchiveScRsp { Retcode = code, GameData = game }),
            QuitWolfBroGameCsReq => BasePacket.Create(CmdIds.QuitWolfBroGameScRsp,
                new QuitWolfBroGameScRsp { Retcode = code, GameData = game }),
            WolfBroGameActivateBulletCsReq => BasePacket.Create(CmdIds.WolfBroGameActivateBulletScRsp,
                new WolfBroGameActivateBulletScRsp { Retcode = code }),
            WolfBroGamePickupBulletCsReq => BasePacket.Create(CmdIds.WolfBroGamePickupBulletScRsp,
                new WolfBroGamePickupBulletScRsp { Retcode = code, GameData = game }),
            OKEFGCNNEKI => BasePacket.Create(CmdIds.WolfBroGameUseBulletScRsp,
                new WolfBroGameUseBulletScRsp { Retcode = code, GameData = game }),
            LBMFCJLHNAA => BasePacket.Create(CmdIds.WolfBroGameExplodeMonsterScRsp,
                new WolfBroGameExplodeMonsterScRsp { Retcode = code }),
            _ => throw new ArgumentOutOfRangeException(nameof(request))
        };
    }

    internal static BasePacket Notify(GGHOBPBFFOB game) => BasePacket.Create(CmdIds.WolfBroGameDataChangeScNotify,
        new WolfBroGameDataChangeScNotify { GameData = game });
}
