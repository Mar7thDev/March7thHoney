using March7thHoney.GameServer.Game.Player;
using March7thHoney.Kcp;
using March7thHoney.Proto;
using March7thHoney.Util;

namespace March7thHoney.GameServer.Server.Packet.Send.Player;

public class PacketGetBasicInfoScRsp : BasePacket
{
    public PacketGetBasicInfoScRsp(PlayerInstance player) : base(CmdIds.GetBasicInfoScRsp)
    {
        player.EnsureStaminaExchangeReset();
        var proto = new GetBasicInfoScRsp
        {
            CurDay = 1,
            // Trailblaze Power purchases already made in today's window; the refill dialog shows the remaining
            // steps from 8 minus this value.
            ExchangeTimes = (uint)player.Data.StaminaExchangeTimes,
            // Seconds, the same unit as StaminaInfoScNotify.next_recover_time and the client's clock. Dividing
            // the already-second value by 1000 used to send a 1970 timestamp, which read as "no recovery pending".
            NextRecoverTime = player.Data.NextStaminaRecover,
            GameplayBirthday = (uint)player.Data.Birthday,
            // PlayerModule._CmdGetBasicInfoScRsp reads a flag out of a nested setting sub-message without a null
            // check; the official capture ships those nested messages present and empty.
            PlayerSettingInfo = ProtoPresence.FillEmptySubMessages(player.Data.PrivacySettings.ToSettingProto()),
            Gender = (uint)player.Data.CurrentGender,
            // Seconds; the client adds HeroGenderChange_CD (ConstValueCommon, 86400) to show the cooldown.
            LastChangeGenderTime = player.Data.LastChangeGenderTime,
            // Story mode reports the gender as unset until the prompt (AvatarManager.IsHeroGenderPending).
            IsGenderSet = player.AvatarManager?.IsHeroGenderPending != true
        };

        SetData(proto);
    }
}
