using March7thHoney.Data.Custom;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.StarRoads;

public partial class StarRoadsManager
{
    /// <summary>
    ///     CCNIIHDHMED fills the membership of a region already present in the enter snapshot.
    ///     A map with no such regions has a valid empty report. A sector is not a region id.
    /// </summary>
    public Retcode ReportRegions(IReadOnlyList<OHIKAJIKPKC> rows)
    {
        if (!EnsureGalaxy() || rows.Count > _state.OAIAANOMPNO.Count) return InvalidRequest;
        if (rows.Count == 0) return Retcode.RetSucc;
        var seen = new HashSet<uint>();
        var updates = new List<(EEGEGBIGCFA Region, OHIKAJIKPKC Row)>();
        foreach (var row in rows)
        {
            var region = _state.OAIAANOMPNO.FirstOrDefault(entry => entry.LJHKNKFLGDE == row.LJHKNKFLGDE);
            if (region == null || !seen.Add(row.LJHKNKFLGDE) ||
                row.PAJFLDNOOAG.Count > _state.OHJNMOFKFDN.Count ||
                row.PAJFLDNOOAG.Distinct().Count() != row.PAJFLDNOOAG.Count ||
                row.PAJFLDNOOAG.Any(id => FindPlanet(id) == null)) return InvalidRequest;
            updates.Add((region, row));
        }

        foreach (var (region, row) in updates)
        {
            region.PAJFLDNOOAG.Clear();
            region.PAJFLDNOOAG.AddRange(row.PAJFLDNOOAG);
        }
        Save();
        return Retcode.RetSucc;
    }

    private static bool HasUniqueBodies(KECBBHAAKPE map)
    {
        var ids = new HashSet<uint>();
        return map.OHJNMOFKFDN.All(p => p.LOBPHAPPNNP > 0 && ids.Add(p.LOBPHAPPNNP)) &&
               map.CEKAMOBDOFO.All(p => p.LOBPHAPPNNP > 0 && ids.Add(p.LOBPHAPPNNP)) &&
               map.FAJOJDFNGIB.All(p => p.LOBPHAPPNNP > 0 && ids.Add(p.LOBPHAPPNNP));
    }

    /// <summary>
    ///     A snapshot attached to an operation can predate a purchase, an upgrade or a link change. Import
    ///     the client's routing, while keeping positions, explored levels, paid structures and effects on
    ///     the server. Mutations are committed only after the operation has also passed its checks.
    /// </summary>
    private bool TryReadMap(KECBBHAAKPE? uploaded, out KECBBHAAKPE candidate)
    {
        candidate = _state.Clone();
        if (uploaded == null) return true;
        if (uploaded.KMLMHJHDMCN != _state.KMLMHJHDMCN || !HasUniqueBodies(uploaded)) return false;

        var planets = candidate.OHJNMOFKFDN.ToDictionary(p => p.LOBPHAPPNNP);
        var facilities = candidate.FAJOJDFNGIB.ToDictionary(p => p.LOBPHAPPNNP);
        var projects = candidate.CEKAMOBDOFO.ToDictionary(p => p.LOBPHAPPNNP);
        foreach (var incoming in uploaded.OHJNMOFKFDN)
        {
            if (!planets.TryGetValue(incoming.LOBPHAPPNNP, out var planet) ||
                incoming.NKLDHONMBMP != planet.NKLDHONMBMP) return false;
            planet.CJEDDGANILI ??= new HODLNFBHGCM();
            planet.CJEDDGANILI.BAGDGBMOLJC = incoming.CJEDDGANILI?.BAGDGBMOLJC?.Clone();
        }
        foreach (var incoming in uploaded.CEKAMOBDOFO)
            if (!projects.TryGetValue(incoming.LOBPHAPPNNP, out var project) ||
                incoming.NKLDHONMBMP != project.NKLDHONMBMP) return false;
        foreach (var incoming in uploaded.FAJOJDFNGIB)
        {
            // A newly predicted structure has no authoritative id yet. A demolished one can still be
            // present in a previous upload. Neither is a source of income on the current server map.
            if (!facilities.TryGetValue(incoming.LOBPHAPPNNP, out var satellite)) continue;
            if (incoming.NKLDHONMBMP != satellite.NKLDHONMBMP) return false;
            satellite.CJEDDGANILI ??= new HODLNFBHGCM();
            satellite.CJEDDGANILI.BAGDGBMOLJC = incoming.CJEDDGANILI?.BAGDGBMOLJC?.Clone();
        }

        return true;
    }

    // Only a body in the same connected component can receive an export. A stale trade path is
    // discarded after an unlink. Keep the remaining allocation within the configured production.
    private bool TryCommitMap(KECBBHAAKPE candidate)
    {
        var parent = new Dictionary<uint, uint>();
        uint Root(uint id)
        {
            var current = id;
            while (parent.TryGetValue(current, out var next)) current = next;
            if (current != id) parent[id] = current;
            return current;
        }

        foreach (var link in candidate.BKMFGDPMOBO)
        {
            var from = Root(link.CJJNMMNOOGO);
            var to = Root(link.DGIKKNNLMLL);
            if (from != to) parent[to] = from;
        }

        foreach (var planet in candidate.OHJNMOFKFDN)
        {
            if (planet.CJEDDGANILI?.BAGDGBMOLJC is not { } trade) continue;
            if (GetLevel(planet) == 0)
            {
                planet.CJEDDGANILI.BAGDGBMOLJC = null;
                continue;
            }
            if (!ValidateTrade(planet.LOBPHAPPNNP, GetBase(planet), trade)) return false;
        }
        foreach (var satellite in candidate.FAJOJDFNGIB)
        {
            if (satellite.CJEDDGANILI?.BAGDGBMOLJC is not { } trade) continue;
            if (!IsOwned(satellite))
            {
                satellite.CJEDDGANILI.BAGDGBMOLJC = null;
                continue;
            }
            if (!ValidateTrade(satellite.LOBPHAPPNNP, Config.GetBase(satellite.NKLDHONMBMP, 0, 0), trade))
                return false;
        }

        _state = candidate;
        return true;

        bool ValidateTrade(uint source, StarRoadsBaseLevelConfig? level, CKOEJAIMAJF trade)
        {
            var available = level?.Outputs.ToDictionary(pair => pair.Key, pair => (long)pair.Value) ?? [];
            foreach (var effect in ActiveEffects(StarRoadsEffectType.StarIncreaseOutputResource, source))
                available[effect.Param1] = available.GetValueOrDefault(effect.Param1) + effect.Param2;
            foreach (var effect in ActiveEffects(StarRoadsEffectType.StarConvertResourceType, source))
                if (available.Remove(effect.Param1, out var output))
                    available[effect.Param2] = available.GetValueOrDefault(effect.Param2) + output;

            for (var i = trade.JGMNKJIEHDM.Count - 1; i >= 0; i--)
            {
                var flow = trade.JGMNKJIEHDM[i];
                if (flow.HCDEOKNIGKG < 0) return false;
                if (flow.DFAMFODHMAH == source || Root(flow.DFAMFODHMAH) != Root(source))
                    trade.JGMNKJIEHDM.RemoveAt(i);
            }

            foreach (var flow in trade.JGMNKJIEHDM.Concat(trade.IABFEOLJGIL))
            {
                if (flow.HCDEOKNIGKG < 0 || flow.HCDEOKNIGKG > available.GetValueOrDefault(flow.IHEJDFKAAKH))
                    return false;
                available[flow.IHEJDFKAAKH] = available.GetValueOrDefault(flow.IHEJDFKAAKH) - flow.HCDEOKNIGKG;
            }

            return true;
        }
    }
}
