using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Scene;

public class PacketUpdateGroupPropertyScRsp : BasePacket
{
    public PacketUpdateGroupPropertyScRsp(Retcode code) : base(CmdIds.UpdateGroupPropertyScRsp)
    {
        var proto = new UpdateGroupPropertyScRsp
        {
            Retcode = (uint)code
        };

        SetData(proto);
    }

    public PacketUpdateGroupPropertyScRsp(GroupPropertyRefreshData data, UpdateGroupPropertyCsReq req) : base(
        CmdIds.UpdateGroupPropertyScRsp)
    {
        var proto = new UpdateGroupPropertyScRsp
        {
            DimensionId = req.DimensionId,
            FloorId = req.FloorId,
            GroupId = (uint)data.GroupId,
            PropertyName = data.PropertyName,
            OldValue = data.OldValue,
            NewValue = data.NewValue
        };

        SetData(proto);
    }

    /// <summary>
    ///     Reply to a request that names several properties. HFOLEJLDEAK carries one result per requested property:
    ///     group IMNGBHHAKAN, name HMELFPDPCFC, old value DHPDILNLIPC, new value KHBBNDBJAFK. The client
    ///     (BOBAFKMFHBP.MHMPGAPONEK in the 4.8.51 dump) rejects a different count or value.
    /// </summary>
    public PacketUpdateGroupPropertyScRsp(IEnumerable<GroupPropertyRefreshData> results, UpdateGroupPropertyCsReq req)
        : base(CmdIds.UpdateGroupPropertyScRsp)
    {
        var proto = new UpdateGroupPropertyScRsp { DimensionId = req.DimensionId, FloorId = req.FloorId };
        proto.HFOLEJLDEAK.AddRange(results.Select(result => new LLEHNCPCMHJ
        {
            IMNGBHHAKAN = (uint)result.GroupId,
            HMELFPDPCFC = result.PropertyName,
            DHPDILNLIPC = result.OldValue,
            KHBBNDBJAFK = result.NewValue
        }));

        SetData(proto);
    }
}

