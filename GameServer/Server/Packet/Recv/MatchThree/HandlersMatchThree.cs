using March7thHoney.GameServer.Game.Activity.MatchThree;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Recv.MatchThree;

[Opcode(CmdIds.MatchThreeGetDataCsReq)]
public sealed class HandlerMatchThreeGetData : PlayerHandler
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player)
    {
        await connection.SendPacket(BasePacket.Create(CmdIds.MatchThreeGetDataDataScRsp,
            player.GetComponent<MatchThreeManager>().Query()));
    }
}

[Opcode(CmdIds.MatchThreeLevelEndCsReq)]
public sealed class HandlerMatchThreeLevelEnd : Handler<MatchThreeLevelEndCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MatchThreeLevelEndCsReq req)
    {
        await player.GetComponent<MatchThreeManager>().FinishLevel((int)req.LevelId, (int)req.KKHPKMAHDMK);
        await connection.SendPacket(BasePacket.Create(CmdIds.MatchThreeLevelEndScRsp,
            new MatchThreeLevelEndScRsp { LevelId = req.LevelId, KKHPKMAHDMK = req.KKHPKMAHDMK }));
    }
}

[Opcode(CmdIds.MatchThreeSetBirdPosCsReq)]
public sealed class HandlerMatchThreeSetBirdPos : Handler<MatchThreeSetBirdPosCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MatchThreeSetBirdPosCsReq req)
    {
        await connection.SendPacket(BasePacket.Create(CmdIds.MatchThreeSetBirdPosScRsp,
            new MatchThreeSetBirdPosScRsp { HBONKLEOEEI = req.HBONKLEOEEI, Pos = req.Pos }));
        await player.GetComponent<MatchThreeManager>().PerchBird((int)req.HBONKLEOEEI, (int)req.Pos);
    }
}

[Opcode(CmdIds.MatchThreeV2LevelEndCsReq)]
public sealed class HandlerMatchThreeV2LevelEnd : Handler<MatchThreeV2LevelEndCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player, MatchThreeV2LevelEndCsReq req)
    {
        var passed = new HDKJPKPEJFO { LevelId = req.LevelId };
        passed.GKCABEGBOCG.AddRange(req.EEDLBJGGLKD);
        await connection.SendPacket(BasePacket.Create(CmdIds.MatchThreeV2LevelEndScRsp,
            new MatchThreeV2LevelEndScRsp { LevelId = req.LevelId, OEIBHLMDJKA = passed, DBDIGIEPMBB = new ItemList() }));
        await player.GetComponent<MatchThreeManager>().FinishV2Level((int)req.LevelId);
    }
}

[Opcode(CmdIds.MatchThreeV2SetBirdPosCsReq)]
public sealed class HandlerMatchThreeV2SetBirdPos : Handler<MatchThreeV2SetBirdPosCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        MatchThreeV2SetBirdPosCsReq req)
    {
        var displaced = player.GetComponent<MatchThreeManager>().PerchV2Bird((int)req.HBONKLEOEEI, (int)req.Pos);
        await connection.SendPacket(BasePacket.Create(CmdIds.MatchThreeV2SetBirdPosScRsp,
            new MatchThreeV2SetBirdPosScRsp
                { HBONKLEOEEI = req.HBONKLEOEEI, Pos = req.Pos, LIDGCJIKIEG = (uint)displaced }));
    }
}

// Prop upgrades cost an event currency the server does not track yet; answer so the client does not wait.
[Opcode(CmdIds.MatchThreeV2BattleItemLevelUpCsReq)]
public sealed class HandlerMatchThreeV2BattleItemLevelUp : Handler<MatchThreeV2BattleItemLevelUpCsReq>
{
    protected override async Task OnHandle(Connection connection, PlayerInstance player,
        MatchThreeV2BattleItemLevelUpCsReq req)
    {
        await connection.SendPacket(BasePacket.Create(CmdIds.MatchThreeV2BattleItemLevelUpScRsp,
            new MatchThreeV2BattleItemLevelUpScRsp
            {
                Retcode = (uint)Retcode.RetFail, IGOOJKMPMDC = req.IGOOJKMPMDC, FMEHKPKHGJA = req.FMEHKPKHGJA
            }));
    }
}
