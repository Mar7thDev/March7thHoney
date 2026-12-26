using Google.Protobuf;
using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.Generated;
using March7thHoney.Database.StarRoads;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Game.Activity.StarRoads;
using March7thHoney.GameServer.Game.Mission;
using March7thHoney.GameServer.Game.Player;
using March7thHoney.GameServer.Server.Packet;
using March7thHoney.Kcp;
using March7thHoney.Kcp.KcpSharp;
using March7thHoney.Proto;
using March7thHoney.Util;
using MemoryPack;
using Microsoft.Data.Sqlite;
using Newtonsoft.Json;

internal static class StarRoadsRegression
{
    public static async Task Run(string repository, string scratch, KcpConversation peer, Action<string, bool> check,
        Func<Func<Task>, Task<List<(ushort Id, byte[] Body)>>> capture)
    {
        var previousConfig = GameData.StarRoadsConfig;
        var previousSchedule = GameData.ActivityConfig;
        var previousQuests = ConfigManager.Config.ServerOption.EnableQuest;
        Directory.CreateDirectory(Path.Combine(scratch, "Custom"));
        File.Copy(Path.Combine(repository, "Config/Custom/StarRoads.json"),
            Path.Combine(scratch, "Custom/StarRoads.json"), overwrite: true);
        var config = ResourceManager.LoadCustomFile<StarRoadsConfig>("StarRoads", "StarRoads")
                     ?? throw new InvalidOperationException("Missing StarRoads config");
        var player = new PlayerInstance(60833);
        try
        {
            GameData.StarRoadsConfig = config;
            GameData.ActivityConfig = JsonConvert.DeserializeObject<ActivityConfig>(
                File.ReadAllText(Path.Combine(repository, "Config/Custom/ActivityConfig.json"))) ?? new ActivityConfig();
            ConfigManager.Config.ServerOption.EnableQuest = true;
            await player.InitializeAsync();
            var connection = new ProbeConnection(peer) { Player = player };
            player.Connection = connection;
            var manager = player.GetComponent<StarRoadsManager>();
            var data = manager.Data;
            var quests = player.QuestManager ?? throw new InvalidOperationException("Missing quest manager");
            List<(ushort Id, byte[] Body)> frames = [];

            async Task<T> Send<T>(int command, IMessage request, int response, MessageParser<T> parser) where T : IMessage<T>
            {
                var handler = HandlerManager.GetHandler(command) ?? throw new InvalidOperationException($"Missing {command}");
                frames = await capture(() => handler.OnHandle(connection, [], request.ToByteArray()));
                return parser.ParseFrom(frames.Single(frame => frame.Id == response).Body);
            }
            IEnumerable<LFPJEHMINAN> Changes() => frames.Where(f => f.Id == CmdIds.KJLLMHOLADK)
                .SelectMany(f => KJLLMHOLADK.Parser.ParseFrom(f.Body).DGNGMJMPFGK);
            Task<GOKKFPGPKDG> Query() => Send(CmdIds.DMCKCLKIIGP, new DMCKCLKIIGP(), CmdIds.GOKKFPGPKDG,
                GOKKFPGPKDG.Parser);
            Task<FBIENCBGMEF> Enter(uint id) => Send(CmdIds.OBNPEOEALHL, new OBNPEOEALHL { KMLMHJHDMCN = id },
                CmdIds.FBIENCBGMEF, FBIENCBGMEF.Parser);
            Task<GDLPGNCAGDC> Story(uint id, params uint[] picks) => Send(CmdIds.JMCDPBJAHHH,
                new JMCDPBJAHHH { LNAHJENGELA = id, KFNMIEMBJGD = { picks } }, CmdIds.GDLPGNCAGDC, GDLPGNCAGDC.Parser);
            Task<POCLKBGHLOH> Guide(uint id) => Send(CmdIds.HKLIMLPHHGN, new HKLIMLPHHGN { JGPJHGGMFAF = id },
                CmdIds.POCLKBGHLOH, POCLKBGHLOH.Parser);
            Task<GBKLLIGAOOP> Read(uint chapter, uint sequence) => Send(CmdIds.OKDJDLGIJPO,
                new OKDJDLGIJPO { KMLMHJHDMCN = chapter, EMIAIOMOLPO = sequence }, CmdIds.GBKLLIGAOOP,
                GBKLLIGAOOP.Parser);
            Task<CDAANAPGCGC> Buy(uint id) => Send(CmdIds.HDBMBOCDFMP, new HDBMBOCDFMP { BPLEMGODFNP = id },
                CmdIds.CDAANAPGCGC, CDAANAPGCGC.Parser);
            Task<ALMJNJMNGBN> Sync(KECBBHAAKPE map) => Send(CmdIds.HICHPBJNNGL,
                new HICHPBJNNGL { JBMJPJEKNGN = map }, CmdIds.ALMJNJMNGBN, ALMJNJMNGBN.Parser);
            Task<NFDDCAGEGJP> Link(uint from, uint to, KECBBHAAKPE map) => Send(CmdIds.EKBCHDHEBPK,
                new EKBCHDHEBPK
                {
                    NCKLLHBKJCE = EABKHOGPIPF.Egfcfcbhjjp, JBMJPJEKNGN = map,
                    AGAJIPJKBFF = new IEHCMOANOPB { CJJNMMNOOGO = from, DGIKKNNLMLL = to }
                }, CmdIds.NFDDCAGEGJP, NFDDCAGEGJP.Parser);
            Task<TakeQuestRewardScRsp> Claim(uint id) => Send(CmdIds.TakeQuestRewardCsReq,
                new EMHALMBFHKG { ODJIJFJCHHB = { id } }, CmdIds.TakeQuestRewardScRsp, TakeQuestRewardScRsp.Parser);

            Task<AEGOHPHIEIE> Satellite(uint type, int x, int y, uint removeId = 0) =>
                Send(CmdIds.EGBMDHNPKFC, new EGBMDHNPKFC
                {
                    NCKLLHBKJCE = removeId == 0 ? BABBPHKLEAF.Akjabinegdj : BABBPHKLEAF.Ajnhjbnlkaj,
                    LOBPHAPPNNP = removeId, NKLDHONMBMP = type,
                    PECPBEOHOJC = new LAFIJDKDDON { GAOAMKBNDPN = x, EBJKJAGJGPK = y },
                    JBMJPJEKNGN = CurrentMap()
                }, CmdIds.AEGOHPHIEIE, AEGOHPHIEIE.Parser);
            Task<GNPFLJDAOLC> Slot(uint planet, uint slot, uint building, bool remove = false) =>
                Send(CmdIds.EOGDFDDOMFB, new EOGDFDDOMFB
                {
                    NCKLLHBKJCE = remove ? EMHKNAACFKC.Ajnhjbnlkaj : EMHKNAACFKC.Akjabinegdj,
                    LOBPHAPPNNP = planet, NPHAJEKCBKF = slot, OMFGAABELHE = building, JBMJPJEKNGN = CurrentMap()
                }, CmdIds.GNPFLJDAOLC, GNPFLJDAOLC.Parser);
            Task<NLHJOEEBFKG> Research(uint id) => Send(CmdIds.GBAEBIHKFJO,
                new GBAEBIHKFJO { GHMHMKINNEJ = id }, CmdIds.NLHJOEEBFKG, NLHJOEEBFKG.Parser);
            Task<EEAPCMCIJNM> Challenge(uint sector) => Send(CmdIds.GHINAINALKH,
                new GHINAINALKH { BPLEMGODFNP = sector }, CmdIds.EEAPCMCIJNM, EEAPCMCIJNM.Parser);
            Task<IDGHKAIDFHD> Day() => Send(CmdIds.GOFKLLABLBH, new GOFKLLABLBH(), CmdIds.IDGHKAIDFHD,
                IDGHKAIDFHD.Parser);
            KECBBHAAKPE CurrentMap() => KECBBHAAKPE.Parser.ParseFrom(data.Galaxies[data.LastPlayedGalaxyId].State);
            static void Ship(KECBBHAAKPE map, uint source, uint target, uint resource, int count)
            {
                var owner = map.OHJNMOFKFDN.FirstOrDefault(row => row.LOBPHAPPNNP == source)?.CJEDDGANILI ??
                            map.FAJOJDFNGIB.First(row => row.LOBPHAPPNNP == source).CJEDDGANILI;
                owner.BAGDGBMOLJC ??= new CKOEJAIMAJF();
                owner.BAGDGBMOLJC.JGMNKJIEHDM.Add(new IGCKMJICPKN
                    { DFAMFODHMAH = target, IHEJDFKAAKH = resource, HCDEOKNIGKG = count });
            }

            async Task<bool> Connect(params (uint From, uint To)[] pairs)
            {
                foreach (var (from, to) in pairs)
                    if ((await Link(from, to, CurrentMap())).JKCOAIGJMMM != 0) return false;
                return true;
            }

            async Task<bool> AdvanceWeeks(int weeks)
            {
                var day = HandlerManager.GetHandler(CmdIds.GOFKLLABLBH) ??
                          throw new InvalidOperationException("Missing StarRoads day handler");
                for (var week = 0; week < weeks; week++)
                {
                    var received = await capture(async () =>
                    {
                        for (var i = 0; i < config.StepsPerRound; i++) await day.OnHandle(connection, [], []);
                    });
                    var replies = received.Where(frame => frame.Id == CmdIds.IDGHKAIDFHD).ToList();
                    if (replies.Count != config.StepsPerRound ||
                        replies.Any(frame => IDGHKAIDFHD.Parser.ParseFrom(frame.Body).JKCOAIGJMMM != 0)) return false;
                }
                return true;
            }

            async Task<bool> SupplyDistricts(params uint[] sectors)
            {
                var district = config.GetGalaxy(1003) ?? throw new InvalidOperationException("Missing election map");
                var targets = district.Instances.Where(body => body.LikeSlots > 0 &&
                    district.Sectors.Any(area => sectors.Contains(area.Id) && area.Contains(body.X, body.Y))).ToList();
                var connected = CurrentMap().OHJNMOFKFDN.Where(p => p.CJEDDGANILI.AAGKEBFHLMC > 0)
                    .Select(p => p.LOBPHAPPNNP).ToHashSet();
                targets.RemoveAll(node => connected.Contains(node.Id));
                while (targets.Count > 0)
                {
                    var pair = (from source in district.Instances where connected.Contains(source.Id)
                                from goal in targets
                                let dx = source.X - goal.X
                                let dy = source.Y - goal.Y
                                orderby dx * dx + dy * dy
                                select (source.Id, Goal: goal)).First();
                    if (!await Connect((pair.Id, pair.Goal.Id))) return false;
                    connected.Add(pair.Goal.Id);
                    targets.Remove(pair.Goal);
                }

                var sectorMap = CurrentMap();
                var supplyByResource = new Dictionary<uint, List<uint>>();
                var demand = new List<(uint Target, uint Resource)>();
                foreach (var node in sectorMap.OHJNMOFKFDN.Where(p => connected.Contains(p.LOBPHAPPNNP)))
                {
                    var level = config.GetBase(node.NKLDHONMBMP, node.CJEDDGANILI.GCIDABGHIHN, node.CJEDDGANILI.AAGKEBFHLMC);
                    if (level == null) return false;
                    node.CJEDDGANILI.BAGDGBMOLJC = new CKOEJAIMAJF();
                    foreach (var (resource, count) in level.Outputs)
                    {
                        if (!supplyByResource.TryGetValue(resource, out var stock)) supplyByResource[resource] = stock = [];
                        for (var i = 0; i < count; i++) stock.Add(node.LOBPHAPPNNP);
                    }
                    foreach (var (resource, count) in level.Inputs)
                        for (var i = 0; i < count; i++) demand.Add((node.LOBPHAPPNNP, resource));
                }

                foreach (var (target, resource) in demand)
                {
                    if (!supplyByResource.TryGetValue(resource, out var stock)) return false;
                    var index = stock.FindIndex(source => source != target);
                    if (index < 0) return false;
                    Ship(sectorMap, stock[index], target, resource, 1);
                    stock.RemoveAt(index);
                }
                return (await Sync(sectorMap)).JKCOAIGJMMM == 0;
            }

            await CheckSaveCompatibility(check);
            var schedule = await Send(CmdIds.GetActivityScheduleConfigCsReq, new GetActivityScheduleConfigCsReq(),
                CmdIds.GetActivityScheduleConfigScRsp, GetActivityScheduleConfigScRsp.Parser);
            check("Cosmos in a Box exposes both modules on panel 50171",
                new uint[] { 5017101, 5017102 }.All(id => schedule.ScheduleData.Any(row =>
                    row.ActivityId == id && row.PanelId == 50171)));
            check("the conditional dialogue roots are present although they have no DialogueSequence rows",
                config.Sequences.Any(row => row.Id == 10013500 && row.Branches.Count == 2) &&
                config.Sequences.Any(row => row.Id == 10071700 && row.Branches.Count == 3));
            check("all released outer quest rules are registered using the client enum values",
                config.ActivityQuests.Select(row => row.Type).Distinct()
                    .All(type => MissionManager.FinishTypeHandlers.ContainsKey((MissionFinishTypeEnum)type)));
            var activeSchedule = GameData.ActivityConfig;
            GameData.ActivityConfig = new ActivityConfig
            {
                ScheduleData = activeSchedule.ScheduleData.Where(x => x.PanelId != 50171).ToList()
            };
            player.Data.Level = 21;
            check("unrelated modules cannot open Cosmos in a Box",
                (await Enter(1010)).JKCOAIGJMMM != 0 && data.Galaxies.Count == 0);
            GameData.ActivityConfig = activeSchedule;
            player.Data.Level = 20;
            check("a locked panel cannot create a galaxy", (await Enter(1010)).JKCOAIGJMMM != 0);
            player.Data.Level = 21;
            var map = await Query();
            check("the panel at level 21 offers the tutorial before the guide mission and locks its successor",
                map.LFIEMKOCMLI.Any(row => row.KMLMHJHDMCN == 1010 && (int)row.FFEPLIHOFLA == 3) &&
                map.LFIEMKOCMLI.Any(row => row.KMLMHJHDMCN == 1008 && (int)row.FFEPLIHOFLA == 2) &&
                (await Enter(1008)).JKCOAIGJMMM != 0);

            var tutorial = await Enter(1010);
            var galaxy = tutorial.CDOOEKCFFPD ?? throw new InvalidOperationException("No tutorial galaxy");
            var record = data.Galaxies[1010];
            check("the tutorial supplies its opening story and initial map before pushing changes",
                tutorial.JEMPFGDENCA && galaxy.EJLICIFFDKA.Any(s => s is { LNAHJENGELA: 101001, CIHFGJDCHIA: false }) &&
                galaxy.JBMJPJEKNGN.OHJNMOFKFDN.Count == 25 &&
                frames.FindIndex(f => f.Id == CmdIds.FBIENCBGMEF) < frames.FindIndex(f => f.Id == CmdIds.KJLLMHOLADK));
            check("untriggered stories, unknown guides and guides from another galaxy are refused",
                (await Story(101002, 1)).JKCOAIGJMMM != 0 && (await Guide(uint.MaxValue)).JKCOAIGJMMM != 0 &&
                (await Guide(10070001)).JKCOAIGJMMM != 0 && (await Guide(10100001)).JKCOAIGJMMM != 0);
            check("missing, invalid and surplus story options leave the tutorial open",
                (await Story(101001, 2)).JKCOAIGJMMM != 0 && (await Story(101001, 3)).JKCOAIGJMMM != 0 &&
                (await Story(101001, 1, 2)).JKCOAIGJMMM != 0 && !record.Stories[101001]);
            check("a complete option path unlocks both the dialogue guide and its level graph",
                (await Story(101001, 2, 3)).JKCOAIGJMMM == 0 && record.Stories[101001] &&
                (await Guide(10100001)).JKCOAIGJMMM == 0 && (await Guide(101001)).JKCOAIGJMMM == 0 &&
                (await Guide(10100001)).JKCOAIGJMMM == 0 && record.FinishedGuides.Count(x => x == 10100001) == 1);

            var emptyRegionReport = await Send(CmdIds.CCNIIHDHMED, new CCNIIHDHMED(), CmdIds.DMCDBDEEPOA,
                DMCDBDEEPOA.Parser);
            var wrongRegion = await Send(CmdIds.CCNIIHDHMED,
                new CCNIIHDHMED { LJJMANCNKJF = { new OHIKAJIKPKC { LJHKNKFLGDE = 9999, PAJFLDNOOAG = { 1010001 } } } },
                CmdIds.DMCDBDEEPOA, DMCDBDEEPOA.Parser);
            check("only regions from the enter snapshot accept membership reports",
                emptyRegionReport.JKCOAIGJMMM == 0 && wrongRegion.JKCOAIGJMMM != 0);
            var wrongLeave = await Send(CmdIds.ANHKPCNKIAM, new ANHKPCNKIAM { KMLMHJHDMCN = 1008 },
                CmdIds.NOCPMHPDIPL, NOCPMHPDIPL.Parser);
            check("a delayed leave of another galaxy cannot close the tutorial", wrongLeave.JKCOAIGJMMM != 0);

            var clean = galaxy.JBMJPJEKNGN.Clone();
            var stale = clean.Clone();
            stale.KMLMHJHDMCN = 1008;
            var before = record.State.ToArray();
            check("a map from another galaxy returns an error without replacing the active save",
                (await Sync(stale)).JKCOAIGJMMM != 0 && record.State.SequenceEqual(before));
            var invalid = clean.Clone();
            invalid.OHJNMOFKFDN.Add(invalid.OHJNMOFKFDN[0].Clone());
            check("duplicate bodies in a map are rejected before they enter the save",
                (await Sync(invalid)).JKCOAIGJMMM != 0 && record.State.SequenceEqual(before));
            if (!record.State.SequenceEqual(before)) return;
            check("a self-link cannot count toward exploration",
                (await Link(1010001, 1010001, clean)).JKCOAIGJMMM != 0 && record.State.SequenceEqual(before));

            // Always connect the closest outstanding planet to the growing network.
            var reached = new HashSet<uint> { 1010001 };
            var network = clean;
            var accepted = true;
            while (reached.Count < clean.OHJNMOFKFDN.Count)
            {
                var link = (from source in clean.OHJNMOFKFDN
                            where reached.Contains(source.LOBPHAPPNNP)
                            from target in clean.OHJNMOFKFDN
                            where !reached.Contains(target.LOBPHAPPNNP)
                            let dx = source.PECPBEOHOJC.GAOAMKBNDPN - target.PECPBEOHOJC.GAOAMKBNDPN
                            let dy = source.PECPBEOHOJC.EBJKJAGJGPK - target.PECPBEOHOJC.EBJKJAGJGPK
                            orderby dx * dx + dy * dy
                            select (From: source.LOBPHAPPNNP, To: target.LOBPHAPPNNP)).First();
                var linked = await Link(link.From, link.To, network);
                accepted &= linked.JKCOAIGJMMM == 0 && Changes().Any(change => change.OCIMOABNKLM);
                if (!accepted) break;
                reached.Add(link.To);
                network = KECBBHAAKPE.Parser.ParseFrom(record.State);
            }
            check("connecting the tutorial settles the last stage and unlocks the next galaxy",
                accepted && record.IsFinished && record.FinishedStage == 3 &&
                Changes().Any(c => c.NJDCPJPFLOJ?.KMLMHJHDMCN == 1008) &&
                frames.Count(f => f.Id == CmdIds.GIFCIIODCMP) == 1);
            if (!accepted || !record.IsFinished) return;
            var balance = record.Coins;
            var existing = network.BKMFGDPMOBO[0];
            check("a replayed link neither charges twice nor reopens settlement",
                (await Link(existing.CJJNMMNOOGO, existing.DGIKKNNLMLL, network)).JKCOAIGJMMM == 0 &&
                record.Coins == balance && frames.All(f => f.Id != CmdIds.GIFCIIODCMP));
            check("stale trade sync cannot discard earned links or exploration",
                (await Sync(clean)).JKCOAIGJMMM == 0 &&
                KECBBHAAKPE.Parser.ParseFrom(record.State).BKMFGDPMOBO.Count == 24);

            var production = CurrentMap();
            Ship(production, 1010001, 1010023, 2, 1);
            var supply = await Sync(production);
            var upgraded = CurrentMap();
            var buildTarget = upgraded.OHJNMOFKFDN.Single(x => x.LOBPHAPPNNP == 1010023);
            buildTarget.CJEDDGANILI.GCIDABGHIHN = 71;
            buildTarget.CJEDDGANILI.AAGKEBFHLMC = 2;
            var choose = new JHBFGEBAEEA
            {
                NCKLLHBKJCE = PONMLMCGLOP.Oopjcbaikma, NIGOLPFEKHB = 71, LOBPHAPPNNP = 1010023,
                JBMJPJEKNGN = upgraded
            };
            var chosen = await Send(CmdIds.JHBFGEBAEEA, choose, CmdIds.LNEGOJFLIHE, LNEGOJFLIHE.Parser);
            check("a supplied planet develops into the configured base and exposes its first slot",
                supply.JKCOAIGJMMM == 0 && chosen is { JKCOAIGJMMM: 0, PEDFLGGDHDP.AAGKEBFHLMC: 2 });
            check("a foreign planet upgrade or out-of-range slot cannot change the map",
                (await Slot(1010023, 1, 300001)).JKCOAIGJMMM != 0 &&
                (await Slot(1010001, 0, 300001)).JKCOAIGJMMM != 0);
            var slotBudget = record.Coins;
            var built = await Slot(1010023, 0, 300001);
            check("a facility change with the source, planet and slot precedes its reply",
                built.JKCOAIGJMMM == 0 && Changes().Any(c => c.KFDCECFMFLF?.IFOOEPKGGAG is
                    { BNEFLBPCPOI: 1010023, GMPNLIFPGEO: 0, FLIEDGKFNOL: 300001 } effect &&
                    (int)effect.NFMKOFNEKLA == 12) &&
                frames.FindIndex(f => f.Id == CmdIds.KJLLMHOLADK) < frames.FindIndex(f => f.Id == CmdIds.GNPFLJDAOLC));
            check("replaying and then dismantling a facility charges once and removes its effect",
                (await Slot(1010023, 0, 300001)).JKCOAIGJMMM == 0 && record.Coins == slotBudget - 20 &&
                (await Slot(1010023, 0, 300001, true)).JKCOAIGJMMM == 0 &&
                CurrentMap().AGMDLHDNBGK.All(x => x.FLIEDGKFNOL != 300001) &&
                data.BuiltFacilities.GetValueOrDefault(300001u) == 1 && quests.GetQuestProgress(8009013) == 1);
            var satelliteBudget = record.Coins;
            var repeater = await Satellite(1201, 286, 470);
            check("a repeated satellite request returns the same body and cannot double debit",
                repeater.JKCOAIGJMMM == 0 && (await Satellite(1201, 286, 470)).NCEEEKABNIA.LOBPHAPPNNP ==
                repeater.NCEEEKABNIA.LOBPHAPPNNP && record.Coins == satelliteBudget - 15 &&
                data.BuiltSatellites.GetValueOrDefault(1201u) == 1);
            check("the satellite can be removed without losing its lifetime quest progress",
                (await Satellite(1201, 286, 470, repeater.NCEEEKABNIA.LOBPHAPPNNP)).JKCOAIGJMMM == 0 &&
                CurrentMap().FAJOJDFNGIB.Count == 0 && quests.GetQuestProgress(8009011) == 1);

            var builtCount = data.BuiltSatellites.GetValueOrDefault(1201u);
            check("building outside the map does not consume money or count another structure",
                (await Satellite(1201, int.MaxValue, 0)).JKCOAIGJMMM != 0 &&
                data.BuiltSatellites.GetValueOrDefault(1201u) == builtCount && record.Coins == satelliteBudget - 15);
            for (var i = 0; i < 7; i++)
            {
                var relay = await Satellite(1201, 300 + i * 10, 480);
                if (relay.JKCOAIGJMMM != 0) break;
                await Satellite(1201, 300 + i * 10, 480, relay.NCEEEKABNIA.LOBPHAPPNNP);
            }
            check("the lifetime build quest can finish after dismantling each relay",
                quests.GetQuestStatus(8009011) == QuestStatus.QuestFinish &&
                data.BuiltSatellites.GetValueOrDefault(1201u) == 8);

            var next = (await Enter(1008)).CDOOEKCFFPD;
            check("the next galaxy starts its own guide and sends its own map",
                next?.KMLMHJHDMCN == 1008 && (await Guide(10080001)).JKCOAIGJMMM == 0);
            if (next == null) return;
            var network2 = next.JBMJPJEKNGN;
            var stage = data.Galaxies[1008];
            var arrival = await Link(1008001, 1008048, network2);
            check("a link to the destination advances the first stage", arrival.JKCOAIGJMMM == 0 && stage.FinishedStage == 1);
            var initial = stage.Coins;
            check("buying the same marked satellite twice pays the map cost once",
                (await Buy(100800001)).JKCOAIGJMMM == 0 && (await Buy(100800001)).JKCOAIGJMMM == 0 &&
                stage.Coins == initial - 10 && stage.BoughtSatellites.GetValueOrDefault(1224u) == 1);
            var held = stage.Coins;
            stage.Coins = 0;
            check("an unaffordable satellite cannot finish a purchase quest", (await Buy(100800005)).JKCOAIGJMMM != 0 &&
                stage.BoughtSatellites.GetValueOrDefault(1224u) == 1);
            stage.Coins = held;
            await Buy(100800005);
            await Buy(100800006);
            await Buy(100800010);
            check("satellite purchases settle 1008 and finish the normal reward quest",
                stage.IsFinished && quests.GetQuestStatus(8009001) == QuestStatus.QuestFinish &&
                frames.Any(f => f.Id == CmdIds.GIFCIIODCMP));
            var jade = player.Data.Hcoin;
            var paid = await Claim(8009001);
            check("the ordinary quest claim credits the galaxy reward once",
                paid.Retcode == 0 && paid.SuccQuestIdList.Contains(8009001) && player.Data.Hcoin == jade + 100 &&
                (await Claim(8009001)).Retcode != 0 && player.Data.Hcoin == jade + 100);

            check("a fiction checkpoint cannot name a sequence in another chapter",
                (await Read(1001, 100201)).JKCOAIGJMMM != 0 && !data.FictionCheckpoints.ContainsKey(1001));
            check("the reachable fiction branch and ending survive a refresh",
                (await Read(1001, 100105)).JKCOAIGJMMM == 0 && (await Read(1001, 100107)).JKCOAIGJMMM == 0 &&
                (await Query()).DOKLGOGMKGF.Any(x => x is { KMLMHJHDMCN: 1001, EMIAIOMOLPO: 100107 }));
            check("an orphan sequence cannot replace a saved ending",
                (await Read(1001, 100103)).JKCOAIGJMMM != 0 && data.FictionCheckpoints[1001] == 100107);

            await Enter(1001);
            var harbor = data.Galaxies[1001];
            var supplied = await Connect((1013001, 1013002), (1013002, 1013006),
                (1013002, 1013007), (1013002, 1013034), (1013034, 1013037));
            var meals = CurrentMap();
            Ship(meals, 1013002, 1013006, 3, 2);
            Ship(meals, 1013034, 1013006, 3, 2);
            Ship(meals, 1013007, 1013006, 1, 2);
            Ship(meals, 1013037, 1013006, 1, 2);
            check("the port receives its two resources through the linked production network",
                supplied && harbor.FinishedStage == 1 && (await Sync(meals)).JKCOAIGJMMM == 0 && harbor.IsFinished &&
                harbor.Quests.GetValueOrDefault(8000140u)?.IsFinished == true);
            if (!harbor.IsFinished) return;
            check("a conditional root requires the client branch index and records the exact dialogue path",
                (await Story(100135, 2, 1)).JKCOAIGJMMM != 0 && (await Story(100135, 1, 1)).JKCOAIGJMMM == 0 &&
                harbor.StoryReports[100135].SequenceIds.SequenceEqual(new uint[] { 10013500, 10013502 }) &&
                harbor.StoryReports[100135].Choices.SequenceEqual(new uint[] { 1, 1 }) &&
                (await Story(100135, 1, 2)).JKCOAIGJMMM != 0);
            var badExport = CurrentMap();
            Ship(badExport, 1013002, 1013006, 3, int.MaxValue);
            var goodSave = harbor.State.ToArray();
            check("reporting more than the source produces cannot alter a settled map or inflate weekly income",
                (await Sync(badExport)).JKCOAIGJMMM != 0 && harbor.State.SequenceEqual(goodSave));

            var water = (await Enter(1007)).CDOOEKCFFPD;
            if (water == null) throw new InvalidOperationException("Port completion did not unlock the water galaxy");
            var waterRecord = data.Galaxies[1007];
            var polluted = water.JBMJPJEKNGN.OHJNMOFKFDN.Single(x => x.LOBPHAPPNNP == 1007039);
            check("the pollution sector marks only affected planets on entry",
                polluted.PGDMPAIIIFJ?.DGGFGAGCEAB != null && water.JBMJPJEKNGN.OHJNMOFKFDN
                    .Single(x => x.LOBPHAPPNNP == 1007057).PGDMPAIIIFJ?.DGGFGAGCEAB == null);
            var sources = water.JBMJPJEKNGN.OHJNMOFKFDN.ToDictionary(x => x.LOBPHAPPNNP, x => x.PECPBEOHOJC);
            foreach (var satellite in water.JBMJPJEKNGN.FAJOJDFNGIB) sources[satellite.LOBPHAPPNNP] = satellite.PECPBEOHOJC;
            var waterReached = new HashSet<uint> { 1007057 };
            while (waterReached.Count < sources.Count)
            {
                var edge = (from source in sources where waterReached.Contains(source.Key)
                            from target in sources where !waterReached.Contains(target.Key)
                            let dx = source.Value.GAOAMKBNDPN - target.Value.GAOAMKBNDPN
                            let dy = source.Value.EBJKJAGJGPK - target.Value.EBJKJAGJGPK
                            orderby dx * dx + dy * dy
                            select (source.Key, target.Key)).First();
                if (!await Connect(edge)) throw new InvalidOperationException($"Failed to link water map edge {edge}");
                waterReached.Add(edge.Item2);
            }

            check("a direct connection restores the linked purifier in the planet snapshot",
                await Connect((100700005, 1007039)) &&
                CurrentMap().OHJNMOFKFDN.Single(p => p.LOBPHAPPNNP == 1007039)
                    .PGDMPAIIIFJ?.DGGFGAGCEAB?.ALNHBIOJODI == 100700005);
            var waterMap = CurrentMap();
            Ship(waterMap, 1007057, 1007066, 2, 1);
            await Sync(waterMap);
            var distributor = await Satellite(1210, 691, 1680);
            check("the resource objective permits a water distributor", distributor.JKCOAIGJMMM == 0);
            if (distributor.JKCOAIGJMMM != 0) return;
            await Connect((1007057, distributor.NCEEEKABNIA.LOBPHAPPNNP));
            waterMap = CurrentMap();
            var customers = new Queue<uint>(waterMap.OHJNMOFKFDN.Where(p =>
                config.GetBase(p.NKLDHONMBMP, p.CJEDDGANILI.GCIDABGHIHN, 1)?.Inputs.ContainsKey(4) == true)
                .Select(p => p.LOBPHAPPNNP));
            var delivered = 0;
            var producers = waterMap.OHJNMOFKFDN.Select(p => (p.LOBPHAPPNNP, p.NKLDHONMBMP, Level: 1u))
                .Concat(waterMap.FAJOJDFNGIB.Select(p => (p.LOBPHAPPNNP, p.NKLDHONMBMP, Level: 0u)));
            foreach (var body in producers)
            foreach (var (resource, count) in config.GetBase(body.NKLDHONMBMP, 0, body.Level)?.Outputs ?? [])
                if (resource is 4 or 10)
                    for (var i = 0; i < count && delivered < 26; i++, delivered++)
                        Ship(waterMap, body.LOBPHAPPNNP, customers.Dequeue(), resource, 1);
            check("water and solvent are counted together at the authored destinations",
                delivered == 26 && (await Sync(waterMap)).JKCOAIGJMMM == 0 && waterRecord.IsFinished &&
                CurrentMap().ENPBCDAHJCG is { } supplyTotals && supplyTotals.LIFOGMDIOOF + supplyTotals.EHOIIGEJHCM == 26);
            if (!waterRecord.IsFinished) return;
            check("the water story takes the fallback branch when both optional targets were missed",
                (await Story(100717, 3, 2)).JKCOAIGJMMM == 0 &&
                waterRecord.StoryReports[100717].SequenceIds.Contains(10071703));
            var inspiration = data.SkillPoints;
            check("a one-time story award can pay for a tech whose galaxy was completed",
                (await Story(100718, 1)).JKCOAIGJMMM == 0 && data.SkillPoints == inspiration + 1 &&
                (await Research(100101)).JKCOAIGJMMM == 0 && (await Research(100101)).JKCOAIGJMMM == 0 &&
                data.SkillPoints == inspiration && data.Techs.Count(id => id == 100101) == 1 &&
                quests.GetQuestProgress(8009023) == 1);

            check("completed galaxy and construction quests also advance the regular milestone reward",
                quests.GetQuestStatus(8009091) == QuestStatus.QuestFinish &&
                (await Claim(8009091)).SuccQuestIdList.Contains(8009091) &&
                (await Claim(8009091)).Retcode != 0 && quests.GetQuestStatus(8009091) == QuestStatus.QuestClose);

            await Enter(1003);
            var voteRecord = data.Galaxies[1003];
            var districts = await Connect((1004001, 1004003), (1004001, 1004125), (1004003, 1004004),
                (1004003, 1004126), (1004125, 1004131));
            var election = CurrentMap();
            Ship(election, 1004001, 1004003, 2, 1);
            Ship(election, 1004001, 1004125, 2, 1);
            Ship(election, 1004003, 1004004, 6, 1);
            Ship(election, 1004003, 1004126, 6, 1);
            Ship(election, 1004125, 1004131, 4, 1);
            check("satisfying a majority in the starting electoral district advances its stage",
                districts && (await Sync(election)).JKCOAIGJMMM == 0 && voteRecord.FinishedStage == 1 &&
                CurrentMap().GEOAGBJAKOP.Any(row => row.OCIJMEDJKNF == 100380000 && (int)row.JCHFCNFHCMM == 1));
            // The initial story and first commission fund the next districts. Weekly trade covers the
            // remaining links and the live bases. All operations use the same requests the panel sends.
            var opening = await Story(103700, 1, 1);
            var firstDistricts = await SupplyDistricts(100380000, 100380001, 100380002);
            var incomePaid = await AdvanceWeeks(7);
            var outerDistricts = await SupplyDistricts(100380003, 100380005, 100380006);
            check("election trade funds the outer districts and unlocks live bases",
                opening.JKCOAIGJMMM == 0 && firstDistricts && incomePaid && outerDistricts &&
                voteRecord.Quests.GetValueOrDefault(8000303u)?.IsFinished == true);
            var broadcasting = true;
            foreach (var planetId in new uint[] { 1004011, 1004024, 1004045, 1004309, 1004361, 1004337 })
            {
                var session = CurrentMap();
                var anchor = session.OHJNMOFKFDN.Single(p => p.LOBPHAPPNNP == planetId);
                var station = await Send(CmdIds.EGBMDHNPKFC, new EGBMDHNPKFC
                {
                    NCKLLHBKJCE = BABBPHKLEAF.Akjabinegdj,
                    NKLDHONMBMP = 1203,
                    PECPBEOHOJC = anchor.PECPBEOHOJC.Clone(),
                    PGOOCHNOKBH = new MMGAOIMGNDK { DJBFBNGBGAK = planetId },
                    JBMJPJEKNGN = session
                }, CmdIds.AEGOHPHIEIE, AEGOHPHIEIE.Parser);
                broadcasting &= station.JKCOAIGJMMM == 0;
            }
            check($"holding the required districts settles the election (stage {voteRecord.FinishedStage}, " +
                $"income {voteRecord.HighestIncome}, coins {voteRecord.Coins})",
                broadcasting && voteRecord.IsFinished && voteRecord.FinishedStage == 2 &&
                quests.GetQuestStatus(8009006) == QuestStatus.QuestFinish);

            check("fiction loops can revisit the choice and reach the terminal sequence",
                (await Read(1002, 100207)).JKCOAIGJMMM == 0 && (await Read(1002, 100206)).JKCOAIGJMMM == 0 &&
                (await Read(1002, 100213)).JKCOAIGJMMM == 0 && (await Read(1002, 0)).JKCOAIGJMMM == 0 &&
                !data.FictionCheckpoints.ContainsKey(1002) && data.FictionEndings.GetValueOrDefault(1002u) == 100213);

            var beastEntry = await Enter(1005);
            var beast = data.Galaxies[1005];
            check("the beast map receives its starting fleet from ThemeResources without counting it as production",
                beastEntry.CDOOEKCFFPD.LAKAKKBEEPC.Any(row => row.GMPGDEINODK == 12 && row.FOJDEJPDKEJ == 5) &&
                beast.Fleet == 5 && beast.FleetBuilt == 0);
            var coins = beast.Coins;
            check("a story grants its configured effect only once",
                (await Story(100509, 1)).JKCOAIGJMMM == 0 && beast.Coins == coins + 100 &&
                (await Story(100509, 1)).JKCOAIGJMMM == 0 && beast.Coins == coins + 100);
            if (beast.Fleet == 5)
            {
                check("a won sector deducts only the enemy strength and ignores a replay",
                    (await Challenge(100580004)).JKCOAIGJMMM == 0 && beast.Fleet == 2 &&
                    (await Challenge(100580004)).JKCOAIGJMMM == 0 && beast.Fleet == 2 && beast.FinishedStage == 1);
                var shipLocked = await Satellite(1213, 3950, 2570);
                var recruitment = await Connect((1005001, 100500716));
                var ship = await Satellite(1213, 3950, 2570);
                check("a ship prerequisite shared with an absent officer is counted without claiming a commission",
                    shipLocked.JKCOAIGJMMM != 0 && recruitment && !beast.Officers.ContainsKey(100518) &&
                    beast.Quests.GetValueOrDefault(8000521u)?.IsFinished == true && ship.JKCOAIGJMMM == 0);
                for (var day = 0; day < 7; day++) await Day();
                check("one week produces a plane from the reached craftsman within the command ship range",
                    ship.JKCOAIGJMMM == 0 && beast.Steps == 7 && beast.Fleet == 3 && beast.FleetBuilt == 1);

                var extraCrew = await Connect((1005001, 100500755), (1005001, 100500394));
                var funds = await Story(100524, 1);
                var productivity = await Story(100522, 1);
                var secondShip = await Satellite(1213, 4100, 900);
                var produced = await AdvanceWeeks(1);
                check("a second command ship and the story production bonus fill the original fleet port",
                    extraCrew && funds.JKCOAIGJMMM == 0 && productivity.JKCOAIGJMMM == 0 &&
                    secondShip.JKCOAIGJMMM == 0 && produced && beast.Fleet == 10);

                var sector = await Challenge(100580003);
                var resources = await Story(100511, 1);
                var invalidPort = await Satellite(1214, 10, 10);
                var ports = true;
                for (var n = 0; n < 14; n++)
                {
                    var angle = 2 * Math.PI * n / 14;
                    var port = await Satellite(1214, 3300 + (int)(350 * Math.Cos(angle)),
                        2200 + (int)(350 * Math.Sin(angle)));
                    ports &= port.JKCOAIGJMMM == 0;
                }
                check($"the unlocked fleet ports respect the build area and cost (coins {beast.Coins})",
                    sector.JKCOAIGJMMM == 0 && resources.JKCOAIGJMMM == 0 && invalidPort.JKCOAIGJMMM != 0 && ports);
                if (ports)
                {
                    foreach (var (sectorId, strength) in new (uint, int)[]
                             { (100580002, 25), (100580005, 42), (100580007, 88), (100580009, 148) })
                    {
                        var weeks = Math.Max(0, (strength - beast.Fleet + 6) / 7);
                        if (!await AdvanceWeeks(weeks) || beast.Fleet < strength ||
                            (await Challenge(sectorId)).JKCOAIGJMMM != 0) break;
                    }
                }
                check($"the last successful fleet attack settles the galaxy (stage {beast.FinishedStage}, fleet {beast.Fleet})",
                    beast.IsFinished && beast.FinishedStage == 3 && frames.Any(f => f.Id == CmdIds.GIFCIIODCMP) &&
                    quests.GetQuestStatus(8009005) == QuestStatus.QuestFinish);
            }
            var leaveBalance = beast.Coins;
            await Send(CmdIds.ANHKPCNKIAM, new ANHKPCNKIAM { KMLMHJHDMCN = 1005 }, CmdIds.NOCPMHPDIPL,
                NOCPMHPDIPL.Parser);
            var priorSteps = beast.Steps;
            check("a late end-day packet cannot resume an explicitly closed map",
                (await Day()).JKCOAIGJMMM != 0 && beast.Steps == priorSteps);
            check("re-entering the galaxy restores read stories without replaying their effects",
                (await Enter(1005)) is { JEMPFGDENCA: false } resumed &&
                resumed.CDOOEKCFFPD.EJLICIFFDKA.Any(x => x is { LNAHJENGELA: 100509, CIHFGJDCHIA: true }) &&
                data.Galaxies[1005].Coins == leaveBalance);
            DatabaseHelper.Instance?.SaveDatabase();
            await using var db = new SqliteConnection($"Data Source={Path.Combine(scratch, "regression.db")}");
            await db.OpenAsync();
            var stored = EntityStores.Map[typeof(PlayerStarRoadsData)].LoadAll(db).OfType<PlayerStarRoadsData>()
                .Single(row => row.Uid == player.Uid);
            check("the database preserves galaxy stages, story progress, links, guides and fiction checkpoints",
                stored.Galaxies[1010].IsFinished && stored.Galaxies[1008].IsFinished &&
                stored.Galaxies[1010].FinishedGuides.Contains(101001) && stored.Galaxies[1005].Stories[100509] &&
                KECBBHAAKPE.Parser.ParseFrom(stored.Galaxies[1010].State).BKMFGDPMOBO.Count == 24 &&
                stored.FictionCheckpoints[1001] == 100107 && stored.FictionEndings[1002] == 100213 &&
                stored.Galaxies[1001].StoryReports[100135].ResultId == 10013501 &&
                stored.Galaxies[1007].StoryReports[100717].Choices.SequenceEqual(new uint[] { 3, 2 }));
        }
        finally
        {
            player.Connection = null;
            ConfigManager.Config.ServerOption.EnableQuest = previousQuests;
            GameData.ActivityConfig = previousSchedule;
            GameData.StarRoadsConfig = previousConfig;
        }
    }

    private static async Task CheckSaveCompatibility(Action<string, bool> check)
    {
        // StoryReports is the last member. An empty dictionary occupies the trailing collection header.
        var current = MemoryPackSerializer.Serialize(new StarRoadsGalaxyRecord
        {
            GalaxyId = 1010, Coins = 43, Stories = { [101001] = true }, FinishedGuides = [10100001]
        });
        var legacy = current[..^sizeof(int)];
        legacy[0]--;
        var loaded = MemoryPackSerializer.Deserialize<StarRoadsGalaxyRecord>(legacy);
        check("an older galaxy keeps its story flags and receives an empty report dictionary",
            loaded is { Coins: 43, StoryReports.Count: 0 } && loaded.Stories[101001] &&
            loaded.FinishedGuides.Contains(10100001));

        await using var db = new SqliteConnection("Data Source=:memory:");
        await db.OpenAsync();
        await using var old = db.CreateCommand();
        old.CommandText = """
            CREATE TABLE PlayerStarRoads (Uid INTEGER PRIMARY KEY, Galaxies BLOB, LastPlayedGalaxyId INTEGER,
              SkillPoints INTEGER, Techs BLOB, FictionCheckpoints BLOB, BuiltSatellites BLOB,
              BuiltFacilities BLOB, CoinsEarned INTEGER);
            INSERT INTO PlayerStarRoads (Uid, LastPlayedGalaxyId, SkillPoints, CoinsEarned, FictionCheckpoints)
              VALUES (60833, 1010, 9, 40, $bookmarks);
            """;
        old.Parameters.AddWithValue("$bookmarks", MemoryPackSerializer.Serialize(
            new Dictionary<uint, uint> { [1001] = 100105 }));
        await old.ExecuteNonQueryAsync();
        var store = EntityStores.Map[typeof(PlayerStarRoadsData)];
        store.EnsureTable(db);
        store.EnsureTable(db);
        var row = store.LoadAll(db).OfType<PlayerStarRoadsData>().Single();
        check("the previous database schema retains its bookmark and skill balance after reopening",
            row.FictionCheckpoints[1001] == 100105 && row.FictionEndings.Count == 0 &&
            row.SkillPoints == 9 && row.CoinsEarned == 40);
    }
}
