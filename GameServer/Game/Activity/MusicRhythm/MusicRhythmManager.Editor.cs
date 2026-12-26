using March7thHoney.Data;
using March7thHoney.Data.Custom;
using March7thHoney.Database;
using March7thHoney.Database.MusicRhythm;
using March7thHoney.Enums.Mission;
using March7thHoney.GameServer.Server.Packet.Send.Music;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Game.Activity.MusicRhythm;

public sealed partial class MusicRhythmManager
{
    private bool SongUnlocked(RhythmSongConfig song) => song.UnlockType switch
    {
        1 => Player.MissionManager?.GetMainMissionStatus(song.UnlockTypeParam) == MissionPhaseEnum.Finish,
        2 => AllLevelsAtLeast(3, song.UnlockTypeParam),
        3 => Finished(song.UnlockTypeParam),
        _ => false
    };

    private static MusicRhythmGroup ToProto(uint songId, RhythmEditorSettings settings)
    {
        // The client's editor uses #13 for the entry and #12 for a preset. Settings are opaque user data.
        var group = new MusicRhythmGroup { MusicGroupPhase = songId, MusicGroupId = settings.PresetId };
        group.BBINFDHMGII.AddRange(settings.TrackMasks);
        group.EOHMNCBOALC.AddRange(settings.Effects);
        return group;
    }

    public async ValueTask<MusicRhythmSaveSongConfigDataScRsp> Save(MusicRhythmSaveSongConfigDataCsReq request)
    {
        static MusicRhythmSaveSongConfigDataScRsp Reject(Retcode code) => new() { Retcode = (uint)code };
        if (!Open) return Reject(Retcode.RetCommonActivityNotOpen);
        if (request.BENAFNHLCEO is not { } input || Config.Song(input.MusicGroupPhase) is not { } song)
            return Reject(Retcode.RetReqParaInvalid);

        using var hold = DatabaseHelper.HoldFlush(Player.Uid);
        lock (_stateLock)
        {
            if (_applying) return Reject(Retcode.RetFail);
            if (!SongUnlocked(song)) return Reject(Retcode.RetMusicRhythmSongLocked);
            if (input.MusicGroupId != 0)
            {
                if (!song.PresetIDList.Contains(input.MusicGroupId) || input.BBINFDHMGII.Count != 0)
                    return Reject(Retcode.RetMusicRhythmSongLimited);
            }
            else
            {
                // The client stores one mask per track. GridCount is the number of entries in GridNumList.
                if (input.BBINFDHMGII.Count != song.TrackIDList.Count || song.GridCount is < 1 or > 31)
                    return Reject(Retcode.RetReqParaInvalid);
                for (var i = 0; i < input.BBINFDHMGII.Count; i++)
                {
                    var mask = input.BBINFDHMGII[i];
                    if (mask >= 1u << song.GridCount) return Reject(Retcode.RetReqParaInvalid);
                    if (mask != 0 && !Config.Tracks.Any(track =>
                            track.ID == song.TrackIDList[i] && Finished(track.UnlockSubMissionID)))
                        return Reject(Retcode.RetMusicRhythmTrackLocked);
                }
            }

            if (input.EOHMNCBOALC.Count != 0 && !Finished(song.SoundEffectUnlockSubMission))
                return Reject(Retcode.RetMusicRhythmSongSfxLocked);
            if (input.EOHMNCBOALC.Count > song.SoundEffectIDList.Count ||
                input.EOHMNCBOALC.Distinct().Count() != input.EOHMNCBOALC.Count ||
                input.EOHMNCBOALC.Any(id => !song.SoundEffectIDList.Contains(id)))
                return Reject(Retcode.RetReqParaInvalid);

            Data.Settings[song.ID] = new RhythmEditorSettings
            {
                PresetId = input.MusicGroupId,
                TrackMasks = input.MusicGroupId == 0 ? [.. input.BBINFDHMGII] :
                    Data.Settings.GetValueOrDefault(song.ID)?.TrackMasks ?? [],
                Effects = [.. input.EOHMNCBOALC]
            };
            Data.SelectedSongId = song.ID;
            _applying = true;
            DatabaseHelper.MarkDirty(Player.Uid);
        }

        try
        {
            if (Player.MissionManager is { } missions)
                await missions.HandleFinishType(MissionFinishTypeEnum.MusicRhythmSaveSongConfig,
                    new RhythmSettingsSaved(song.ID));
            // _OnMusicRhythmSaveSongConfigDataScRsp reads the selected id from field 9.
            return new MusicRhythmSaveSongConfigDataScRsp { EFEGLAOAJDA = song.ID, CurSongId = song.ID };
        }
        finally
        {
            lock (_stateLock) _applying = false;
        }
    }

    public async ValueTask OnSubMissionFinished(int subId)
    {
        if (subId <= 0 || !Open) return;
        var tracks = Config.Tracks.Where(track => track.UnlockSubMissionID == subId)
            .Select(track => (uint)track.ID).ToArray();
        if (tracks.Length > 0)
        {
            await Player.SendPacket(new PacketMusicRhythmUnlockTrackScNotify(tracks));
            if (Player.MissionManager is { } missions)
                await missions.HandleFinishType(MissionFinishTypeEnum.MusicRhythmUnlockTrackCnt,
                    new RhythmTracksUnlocked(Config.Tracks.Count(track => Finished(track.UnlockSubMissionID))));
        }

        await NotifySongs(Config.Songs.Where(song => song.UnlockType == 3 && song.UnlockTypeParam == subId)
            .Select(song => song.ID).ToArray());
        var effects = Config.Songs.Where(song => song.SoundEffectUnlockSubMission == subId)
            .Select(song => song.ID).ToArray();
        if (effects.Length > 0) await Player.SendPacket(new PacketMusicRhythmUnlockSongSfxScNotify(effects));
    }

    private async ValueTask NotifySongs(uint[] ids)
    {
        if (ids.Length == 0) return;
        var notify = new MusicRhythmUnlockSongNotify();
        notify.PHCHFKMHDMA.AddRange(ids);
        await Player.SendPacket(new PacketRhythmUpdate(CmdIds.MusicRhythmUnlockSongNotify, notify));
    }
}

public sealed record RhythmSettingsSaved(uint SongId);
public sealed record RhythmTracksUnlocked(int Count);
