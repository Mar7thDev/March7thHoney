using March7thHoney.Data;
using March7thHoney.Database.TreasureDungeon;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.TreasureDungeon;

public sealed partial class TreasureDungeonManager
{
    internal GetTreasureDungeonActivityDataScRsp Info()
    {
        var data = Data.Progress;
        var info = new GetTreasureDungeonActivityDataScRsp();
        foreach (var (id, rule) in Config.Dungeons.OrderBy(p => p.Key))
        {
            var stats = data.Groups.GetValueOrDefault(rule.Group);
            var run = data.Runs.GetValueOrDefault(id);
            info.NFEJLHOCFMC.Add(new DCMCLHJINBD
            {
                EICEKDBENKM = id, IsEntered = run != null, HasPassed = Passed(id),
                MIAFMBHCMOG = run?.Floor ?? 0, NKMNCCFFBAB = data.Floors.GetValueOrDefault(id),
                AttackAdd = (uint)(stats?.Attack ?? 0), DefenceAdd = (uint)(stats?.Defence ?? 0)
            });
        }
        return info;
    }

    private static PPONNIHFJAP Snapshot(TreasureProgress data, TreasureRun run, List<ENGHACADBKI> records)
    {
        var stats = data.Groups[Config.Dungeons[run.Id].Group];
        // TreasureDungeonLevel.Sync reads these three flags before replacing the team, items and buffs.
        var level = new PPONNIHFJAP
        {
            EICEKDBENKM = run.Id, MIAFMBHCMOG = run.Floor, MapId = run.Map,
            DIPLENNGJII = (uint)run.Explore, KJNKBKLCGHJ = (uint)run.Tiles.Count(IsEnemy),
            HCEGFNHMMOD = run.Actions,
            AttackAdd = (uint)stats.Attack, DefenceAdd = (uint)stats.Defence,
            IGJCGAGHDPP = true, NBNPGEAMFJP = true, MNEIFMEDFGC = true,
            HFLOPHNBKGN = { records }
        };
        for (var index = 0; index < run.Tiles.Count; index++)
        {
            var tile = run.Tiles[index];
            var rule = Config.Grids[tile.Rule];
            // Grid indices are zero-based. GridParam selects the actual stage, item or trial pickup
            // from the associated table. The UI looks it up by that ID even on a random tile.
            var grid = new IHBMPCIIGJD
            {
                GDNEHLEOMOM = (uint)index, OHCCEFIALGL = tile.Rule, EILBAOLILAM = tile.Param,
                DBMFBJCHNKN = tile.Open, BBBINMPJCGI = tile.Empty,
                CanInteract = CanInteract(run, index), IsLocked = IsLocked(run, index)
            };
            if (tile.Open && IsEnemy(tile))
            {
                if (rule.OnOpen > 0 && Config.GridBuffs.TryGetValue(rule.OnOpen, out var buff))
                    grid.BuffList.Add(new KMCCCOKIOFD
                    {
                        BuffId = rule.OnOpen, GDNEHLEOMOM = (uint)index,
                        JBGENFIKGGF = Stacks(run, index, buff), FBNBPPHOGLI = tile.Timer
                    });
                foreach (var other in Neighbors(index))
                {
                    var source = run.Tiles[other];
                    if (!source.Open || !IsEnemy(source)) continue;
                    var id = Config.Grids[source.Rule].OnOpen;
                    if (Config.GridBuffs.GetValueOrDefault(id)?.Type == "AuraAroundMazeBuff")
                        grid.BuffList.Add(new KMCCCOKIOFD
                            { BuffId = id, GDNEHLEOMOM = (uint)other, JBGENFIKGGF = 1 });
                }
            }
            level.IEDKELDFHLP.Add(grid);
        }

        foreach (var (id, count) in run.Items)
            if (count > 0) level.ItemList.Add(new NPPFFMBNGBP { ItemId = id, ItemCount = (uint)count });
        foreach (var (id, remaining) in run.Buffs)
            level.BuffList.Add(new JGNNOJEEBLP { BuffId = id, MODPKCCOAJL = (uint)remaining });
        foreach (var member in run.Members)
        {
            var type = member.Trial ? AvatarType.AvatarTrialType : AvatarType.AvatarFormalType;
            var row = new FFMOAGPPHGP
            {
                AvatarId = member.Id, AvatarType = (uint)type, Hp = (uint)member.Hp, KHJKDLNAMIP = (uint)member.Sp,
                SpBar = GameData.AvatarEnergy.ToSpBar(member.BaseId, member.Sp)
            };
            if (member.Trial) level.PBNEHHOBBFC.Add(row);
            else level.AvatarList.Add(row);
        }
        foreach (var id in run.Selected)
        {
            var member = run.Members.FirstOrDefault(row => row.Id == id);
            if (member is { Hp: > 0 })
                level.FDOILGLIFIB.Add(new JDLIPNFGEID
                {
                    AvatarId = id,
                    AvatarType = (uint)(member.Trial ? AvatarType.AvatarTrialType : AvatarType.AvatarFormalType)
                });
        }
        return level;
    }

    private static ENGHACADBKI Record(TreasureDungeonRecordType type, int value = 0, int index = 0) => new()
    {
        Type = type, LDMHLKGILOD = (uint)Math.Max(0, value), EGKLFMCHLCO = (uint)Math.Max(0, index)
    };
}
