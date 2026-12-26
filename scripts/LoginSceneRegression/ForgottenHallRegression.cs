using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;

internal static class ForgottenHallRegression
{
    // Feed the entity IDs actually published over KCP back to SceneCastSkill, never a synthetic
    // StageWin. A logged-in client cannot target an entity that is present only in server memory.
    public static async Task Run(KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        if (!GameData.ChallengeConfigData.ContainsKey(5801))
        {
            Console.WriteLine("SKIP 5.0 Forgotten Hall requires ChallengeMazeConfig group 1039.");
            return;
        }
        var player = new PlayerInstance(60816);
        await player.InitializeAsync();
        var roster = player.AvatarManager ?? throw new InvalidOperationException("Missing avatar manager.");
        foreach (var id in new[] { 1001, 1002, 1003, 1004 })
            if (roster.GetFormalAvatar(id) == null) await roster.AddAvatar(id, false, false);
        var connection = new ProbeConnection(peer) { Player = player };
        player.Connection = connection;
        var avatars = new uint[] { 1001, 1002, 1003 };
        player.Data.Level = 70;
        player.Data.WorldLevel = 6;
        uint previousTarget = 0;
        async Task<List<(ushort Id, byte[] Body)>> Send(int id, IMessage request)
        {
            var handler = HandlerManager.GetHandler(id) ?? throw new InvalidDataException($"Missing command {id}");
            return await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
        }
        static SceneInfo? Entered(List<(ushort Id, byte[] Body)> frames) => frames
            .Where(f => f.Id == CmdIds.EnterSceneByServerScNotify)
            .Select(f => EnterSceneByServerScNotify.Parser.ParseFrom(f.Body).Scene).LastOrDefault();
        async Task<SceneInfo?> Fight(SceneInfo? scene, int id, int half, int expectedGroup, int npcId, int eventId)
        {
            var tag = $"Forgotten Hall {id} node {half}";
            var entities = scene?.EntityGroupList.SelectMany(g => g.EntityList).ToList() ?? [];
            var monster = entities.FirstOrDefault(e => e.NpcMonster != null);
            var leader = entities.FirstOrDefault(e => e.EntityId == scene?.LeaderEntityId);
            var group = player.SceneInstance?.FloorInfo?.Groups.GetValueOrDefault(expectedGroup);
            var model = GameData.NpcMonsterDataData.GetValueOrDefault(npcId);
            check($"{tag} publishes the configured actor (floor {scene?.FloorId}, group {expectedGroup}, " +
                $"load {group?.LoadSide}, npc {npcId}/{monster?.NpcMonster?.MonsterId}, event {eventId}/{monster?.NpcMonster?.EventId})",
                scene?.FloorId == 30150003 && leader != null && monster is { EntityId: > 0, InstId: 200001 } &&
                monster.GroupId == expectedGroup && monster.NpcMonster.MonsterId == npcId &&
                monster.NpcMonster.EventId == eventId && entities.Count(e => e.NpcMonster != null) == 1 && model != null);
            if (scene == null || monster == null || leader == null) return null;
            check($"{tag} does not recycle a just-removed monster entity on the same floor",
                previousTarget == 0 || monster.EntityId != previousTarget);
            if (previousTarget != 0 && (id == 5801 || id == 5813))
            {
                var staleFrames = await Send(CmdIds.SceneCastSkillCsReq, new SceneCastSkillCsReq
                {
                    AttackedByEntityId = leader.EntityId, CastEntityId = 899,
                    AssistMonsterEntityIdList = { previousTarget }, HitTargetEntityIdList = { previousTarget },
                    SkillExtraTags = { SkillExtraTag.SceneCastSkillProjectileHit }
                });
                var stale = SceneCastSkillScRsp.Parser.ParseFrom(staleFrames.Single(f => f.Id == CmdIds.SceneCastSkillScRsp).Body);
                check($"{tag} ignores a delayed hit against the previous node",
                    stale.BattleInfo == null && player.BattleInstance == null);
            }
            previousTarget = monster.EntityId;
            check($"{tag} only the active half owns a monster group",
                !scene.EntityGroupList.Any(g => g.GroupId is 14 or 15 && g.GroupId != expectedGroup));
            var a = leader.Motion.Pos;
            var b = monster.Motion.Pos;
            var distance = Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));
            check($"{tag} spawns in the arena near the target ({a.X},{a.Y},{a.Z} to {b.X},{b.Y},{b.Z})",
                distance is > 0 and < 30000 && Math.Abs(a.Y - b.Y) < 3000);
            // The client moves its own groups with the ship they belong to and leaves server positions alone, so an
            // authored position puts the enemy 2 km away from the arena (carrier 3, formation 0).
            check($"{tag} stands on the ship of the current formation",
                scene.FloorId != 30150003 || (b.X, b.Y, b.Z) == (1805526, -21321, 10) && a.X == 1787526);
            var cast = await Send(CmdIds.SceneCastSkillCsReq, new SceneCastSkillCsReq
            {
                AttackedByEntityId = leader.EntityId, CastEntityId = 900,
                AssistMonsterEntityIdList = { monster.EntityId },
                SkillExtraTags = { SkillExtraTag.SceneCastSkillProjectileHit, SkillExtraTag.SceneCastSkillProjectileLifetimeFinish }
            });
            var reply = SceneCastSkillScRsp.Parser.ParseFrom(cast.Single(f => f.Id == CmdIds.SceneCastSkillScRsp).Body);
            var battle = reply.BattleInfo;
            check($"{tag} attacks the visible entity and enters its battle (stage {battle?.StageId}, retcode {reply.Retcode})",
                reply.Retcode == 0 && battle != null && battle.StageId == eventId &&
                battle.MonsterWaveList.Any(wave => wave.MonsterList.Count > 0) && battle.BattleAvatarList.Count > 0);
            if (battle == null) return null;
            if (id == 5801 && half == 1)
            {
                var rejected = await Restart();
                check("restart cannot displace an active Forgotten Hall battle", rejected.Retcode == (uint)Retcode.RetInBattleNow &&
                    rejected.Scene == null && player.BattleInstance != null);
            }
            return Entered(await Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
            {
                EndStatus = BattleEndStatus.BattleEndWin, StageId = battle.StageId, BattleId = battle.BattleId,
                Stt = new BattleStatistics { RoundCnt = 1 }
            }));
        }

        async Task<RestartChallengePhaseScRsp> Restart()
        {
            var frames = await Send(CmdIds.RestartChallengePhaseCsReq, new RestartChallengePhaseCsReq());
            check("the phase reply is the only source of the new scene", Entered(frames) == null);
            return RestartChallengePhaseScRsp.Parser.ParseFrom(
                frames.Single(f => f.Id == CmdIds.RestartChallengePhaseScRsp).Body);
        }

        try
        {
            var inactive = await Restart();
            check("restart outside Forgotten Hall rejects without creating an arena",
                inactive.Retcode == (uint)Retcode.RetChallengeNotDoing && inactive.Scene == null);
            var missions = player.MissionManager ?? throw new InvalidOperationException("Missing missions.");
            missions.Data.EnableMissionOverride = true;
            player.Data.Level = 21;
            var parlor = await player.TryEnterScene(1000001, 0, false);
            await capture(async () =>
            {
                await missions.AcceptMainMission(4010105);
                await missions.AcceptMainMission(4010134);
            });
            check("Fleeting Lights starts with Pom-Pom's message and the hidden unlock listener",
                parlor.Success && player.MessageManager?.GetMessageSectionData(1150900)?.Status ==
                MessageSectionStatus.MessageSectionDoing && missions.GetSubMissionStatus(401013401) == MissionPhaseEnum.Accept);
            await Send(CmdIds.FinishSectionIdCsReq, new FinishSectionIdCsReq { SectionId = 1150900 });
            async Task Talk(uint id)
            {
                check($"Fleeting Lights reaches {id} in the Parlor Car",
                    player.SceneInstance?.FloorId == 10000000 && missions.GetSubMissionStatus((int)id) == MissionPhaseEnum.Accept);
                await Send(CmdIds.FinishTalkMissionCsReq,
                    new FinishTalkMissionCsReq { TalkStr = $"Mission_{id}", SubMissionId = id });
            }
            await Talk(401010503);
            await Talk(401010504);
            await Talk(401010505);
            var mapFrames = await Send(CmdIds.GetSceneMapInfoCsReq, new GetSceneMapInfoCsReq
                { SceneIdentifiers = { new SceneIdentifier { FloorId = 10000000 } } });
            var map = GetSceneMapInfoScRsp.Parser.ParseFrom(mapFrames.Single(f => f.Id == CmdIds.GetSceneMapInfoScRsp).Body);
            check("the map contains the mirror group before the final guide interaction",
                map.SceneMapInfo.Single().MazeGroupList.Any(group => group.GroupId == 47));
            await Send(CmdIds.FinishTalkMissionCsReq,
                new FinishTalkMissionCsReq { TalkStr = "Mission_401010506", SubMissionId = 401010503 });
            check("an old conversation cannot trigger the shared mirror unlock",
                missions.GetMainMissionStatus(4010134) == MissionPhaseEnum.Accept);
            await Send(CmdIds.FinishTalkMissionCsReq,
                new FinishTalkMissionCsReq { TalkStr = "Mission_401010506", SubMissionId = 401013401 });
            check("the hidden unlock cannot be reported in place of the mirror",
                missions.GetMainMissionStatus(4010134) == MissionPhaseEnum.Accept);
            await Talk(401010506);
            check("the mirror opens the hidden Forgotten Hall gate and requests a first clear",
                missions.GetMainMissionStatus(4010134) == MissionPhaseEnum.Finish &&
                missions.GetSubMissionStatus(401010507) == MissionPhaseEnum.Accept);
            var returning = new PlayerInstance(60846);
            await returning.InitializeAsync();
            var saved = returning.MissionManager ?? throw new InvalidOperationException("Missing returning missions.");
            saved.Data.EnableMissionOverride = true;
            saved.Data.SetMainMissionStatus(4010134, MissionPhaseEnum.Accept);
            saved.Data.SetSubMissionStatus(401013401, MissionPhaseEnum.Accept);
            saved.Data.SetSubMissionStatus(401010506, MissionPhaseEnum.Finish);
            await saved.HandleFinishType(MissionFinishTypeEnum.Talk);
            check("a save with a completed mirror dialogue recovers its pending gate",
                saved.GetMainMissionStatus(4010134) == MissionPhaseEnum.Finish);
            var menuFrames = await Send(CmdIds.GetChallengeCsReq, new GetChallengeCsReq());
            var menu = GetChallengeScRsp.Parser.ParseFrom(menuFrames.Single(f => f.Id == CmdIds.GetChallengeScRsp).Body);
            check("the mirror advertises the permanent and current Memory groups",
                menu.ChallengeGroupList.Any(g => g.GroupId == 100) && menu.ChallengeGroupList.Any(g => g.GroupId == 1039));
            foreach (var id in new[] { 1, 6, 11, 21, 26 })
            {
                var config = GameData.ChallengeConfigData[id];
                var req = new StartChallengeCsReq { ChallengeId = (uint)id };
                req.FirstLineup.Add(avatars[0]);
                if (config.StageNum > 1) req.SecondLineup.Add(avatars[1]);
                var packets = await Send(CmdIds.StartChallengeCsReq, req);
                var entry = StartChallengeScRsp.Parser.ParseFrom(packets.Single(f => f.Id == CmdIds.StartChallengeScRsp).Body);
                var actual = entry.Scene?.EntityGroupList.SelectMany(g => g.EntityList)
                    .Where(e => e.NpcMonster != null).Select(e => (int)e.NpcMonster.EventId).Order().ToArray() ?? [];
                check($"permanent Forgotten Hall {id} provides all configured enemies in the start response",
                    entry.Retcode == 0 && actual.Length > 0 && actual.SequenceEqual(
                        config.ChallengeMonsters1.Values.SelectMany(list => list).Select(m => m.EventId).Order()));
                if (id != 1) continue;
                var guideScene = entry.Scene ?? throw new InvalidDataException("The mirror did not send a scene.");
                var guideMonster = guideScene.EntityGroupList.SelectMany(g => g.EntityList).First(e => e.NpcMonster != null);
                var attack = await Send(CmdIds.SceneCastSkillCsReq, new SceneCastSkillCsReq
                {
                    AttackedByEntityId = guideScene.LeaderEntityId, AssistMonsterEntityIdList = { guideMonster.EntityId },
                    SkillExtraTags = { SkillExtraTag.SceneCastSkillProjectileHit }
                });
                var guideBattle = SceneCastSkillScRsp.Parser.ParseFrom(
                    attack.Single(f => f.Id == CmdIds.SceneCastSkillScRsp).Body).BattleInfo;
                check("the introductory monster opens the first battle", guideBattle?.StageId == 30001011);
                if (guideBattle != null)
                    await Send(CmdIds.PVEBattleResultCsReq, new PVEBattleResultCsReq
                    {
                        EndStatus = BattleEndStatus.BattleEndWin, StageId = guideBattle.StageId,
                        BattleId = guideBattle.BattleId, Stt = new BattleStatistics { RoundCnt = 1 }
                    });
                await Send(CmdIds.LeaveChallengeCsReq, new LeaveChallengeCsReq());
                await Talk(401010508);
                await Talk(401010509);
                check("one Forgotten Hall clear and the closing talks finish Fleeting Lights",
                    missions.GetMainMissionStatus(4010105) == MissionPhaseEnum.Finish);
                player.Data.Level = 70;
                missions.Data.EnableMissionOverride = false;
            }
            foreach (var id in Enumerable.Range(5801, 12))
            {
                var row = GameData.ChallengeConfigData[id];
                var start = new StartChallengeCsReq { ChallengeId = (uint)id };
                start.AvatarLineupFirst.Add(new AvatarIdentifier { Id = avatars[0] });
                start.AvatarLineupSecond.Add(new AvatarIdentifier { Id = avatars[1] });
                var frames = await Send(CmdIds.StartChallengeCsReq, start);
                var reply = StartChallengeScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.StartChallengeScRsp).Body);
                check($"Forgotten Hall {id} supplies one scene to the challenge callback",
                    reply.Retcode == 0 && reply.Scene != null && Entered(frames) == null);
                var initial = reply.Scene;
                if (id == 5801)
                {
                    previousTarget = initial?.EntityGroupList.SelectMany(g => g.EntityList)
                        .FirstOrDefault(e => e.NpcMonster != null)?.EntityId ?? 0;
                    var restarted = await Restart();
                    check("a phase retry recreates the attackable first half", restarted.Retcode == 0 &&
                        restarted.Scene?.EntityGroupList.Any(g => g.GroupId == 14 && g.EntityList.Any(e => e.NpcMonster != null)) == true);
                    initial = restarted.Scene;
                }
                var second = await Fight(initial, id, 1, 14, row.ChallengeMonsters1[14].Single().NpcMonsterId,
                    30129011 + (id - 5801) * 10);
                if (id == 5801 && second != null)
                {
                    previousTarget = second.EntityGroupList.SelectMany(g => g.EntityList)
                        .First(e => e.NpcMonster != null).EntityId;
                    var restarted = await Restart();
                    check("the second half restarts with the first half's result intact",
                        restarted.Retcode == 0 && player.ChallengeManager?.ChallengeInstance?.Data.Memory is
                            { CurrentStage: 2 } memory && memory.RoundsLeft == row.ChallengeCountDown - 1);
                    second = restarted.Scene;
                }
                if (second != null)
                    await Fight(second, id, 2, 15, row.ChallengeMonsters2[15].Single().NpcMonsterId, 30129012 + (id - 5801) * 10);
                else check($"Forgotten Hall {id} publishes a second arena", false);
            }

            var finished = await Restart();
            check("a finished Forgotten Hall cannot reopen the final battle by phase retry",
                finished.Retcode == (uint)Retcode.RetChallengeNotDoing && finished.Scene == null);
            var request = new StartChallengeTierceCsReq { ChallengeId = 5813 };
            foreach (var avatar in avatars)
                request.StageInfoList.Add(new ChallengeTierceStageLineupInfo { Lineup = { new AvatarIdentifier { Id = avatar } } });
            var first = await Send(CmdIds.StartChallengeTierceCsReq, request);
            var arena = StartChallengeTierceScRsp.Parser.ParseFrom(first.Single(f => f.Id == CmdIds.StartChallengeTierceScRsp).Body).Scene;
            int[] ids = [6024010, 5014030, 5024010];
            for (var node = 0; node < ids.Length; node++)
            {
                if (node > 0)
                {
                    var frames = await Send(CmdIds.StartNextChallengeTierceCsReq, new StartNextChallengeTierceCsReq());
                    arena = StartNextChallengeTierceScRsp.Parser.ParseFrom(frames.Single(f => f.Id == CmdIds.StartNextChallengeTierceScRsp).Body).Scene;
                }
                await Fight(arena, 5813, node + 1, node == 0 ? 14 : 15, ids[node], 30129121 + node);
            }
            var restart = await Send(CmdIds.RestartChallengeTierceCsReq, new RestartChallengeTierceCsReq());
            var last = RestartChallengeTierceScRsp.Parser.ParseFrom(restart.Single(f => f.Id == CmdIds.RestartChallengeTierceScRsp).Body);
            check("the three-node retry sends a populated final arena directly in the reply",
                last.Retcode == 0 && last.GFACJIPNIAN != null && Entered(restart) == null);
            if (last.GFACJIPNIAN != null) await Fight(last.GFACJIPNIAN, 5813, 3, 15, ids[2], 30129123);
        }
        finally { player.Connection = null; }
    }
}
