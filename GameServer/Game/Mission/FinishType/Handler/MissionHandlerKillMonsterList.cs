using March7thHoney.Data.Config;
using March7thHoney.Data.Excel;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Game.Scene.Entity;

namespace March7thHoney.GameServer.Game.Mission.FinishType.Handler;

/// <summary>KillMonsterList: ParamInt1 is the group, ParamIntList the monster instance ids in it.</summary>
[MissionFinishType(MissionFinishTypeEnum.KillMonsterList)]
public class MissionHandlerKillMonsterList : MissionKillFinishTypeHandler
{
    protected override bool Matches(SubMissionInfo info, EntityMonster monster) =>
        (info.ParamInt1 <= 0 || monster.GroupId == info.ParamInt1) &&
        info.ParamIntList?.Contains(monster.InstId) == true;
}

/// <summary>KillMonsterGroupList: ParamIntList holds group ids; any monster of those groups counts.</summary>
[MissionFinishType(MissionFinishTypeEnum.KillMonsterGroupList)]
public class MissionHandlerKillMonsterGroupList : MissionKillFinishTypeHandler
{
    protected override bool Matches(SubMissionInfo info, EntityMonster monster) =>
        info.ParamIntList?.Contains(monster.GroupId) == true;

    // Monsters defeated before the step counted them (or before it was accepted) do not come back on their own.
    protected override bool NothingLeft(SubMissionInfo info, EntityMonster monster) =>
        info.ParamIntList is { Count: 1 } && !monster.Scene.Entities.Values.OfType<EntityMonster>()
            .Any(x => x != monster && x.IsAlive && !x.IsGmSpawned && x.GroupId == monster.GroupId);
}
