using March7thHoney.Data.Avatar;
using March7thHoney.Kcp;
using March7thHoney.Proto;

namespace March7thHoney.GameServer.Server.Packet.Send.Avatar;

public class PacketGetPreAvatarGrowthInfoScRsp : BasePacket
{
    public PacketGetPreAvatarGrowthInfoScRsp() : base(CmdIds.GetPreAvatarGrowthInfoScRsp)
    {
        var proto = new GetPreAvatarGrowthInfoScRsp();
        foreach (var entry in PreAvatarGrowthTable.Entries)
        {
            // Field names follow the client's PreAvatarGrowthMaterialData properties; the obfuscated protocol
            // names are stable across versions while their field numbers change.
            proto.JLMMCNIMPOA.Add(new PreAvatarGrowthMaterialData
            {
                DLGCGJCKLCB = (uint)entry.PreAvatarId,
                BJFJHEJGFPM = (uint)entry.TemplateId,
                PPDAGPPKEJD = (uint)entry.SortIndex,
                Type = (uint)entry.ReleaseType,
                PGJKALFDFMA = (uint)entry.BaseType,
                CAHBPNLNKCC = (uint)entry.DamageType,
                IICANCHNIBB = (uint)entry.Rarity,
                BFEPBBLIOGP = (uint)entry.OuterSetId,
                DKEBMGFMCBH = (uint)entry.InnerSetId,
                PELFCMAHJGA = (uint)entry.PromotionMaterial,
                LNHKCMAPMLM = (uint)entry.BossMaterial,
                FDIJAFBCILL = (uint)entry.SkillMaterialSmall,
                OIFPBOCOALL = (uint)entry.SkillMaterialMedium,
                IEGOLHHOANB = (uint)entry.SkillMaterialLarge,
                JPGOACKIFFC = (uint)entry.WorldMaterialSmall,
                JOBMEJMFELF = (uint)entry.WorldMaterialMedium,
                JHLPBJCAIIF = (uint)entry.WorldMaterialLarge,
                AvatarIcon = entry.AvatarIcon,
                NOCPIJJBKCB = entry.MiniIcon,
                LACBKOCCFHL = entry.TeamIcon,
                NDJGLMCPFHK = entry.ShopIcon
            });
        }

        // PanelId (the schedule activity id) is left unset: the raw client tables carry no binding for it, and the
        // client only uses it for the release schedule label. Avatar ids that have no material/avatar rows in the
        // export are absent from PreAvatarGrowthTable rather than sent with invented values.
        SetData(proto);
    }
}
