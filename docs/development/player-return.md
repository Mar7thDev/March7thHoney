# Starlit Homecoming

English | [简体中文](player-return.zh-CN.md)

## Entering the event

Sign in on a returning account and open the **Starlit Homecoming** icon on the phone or exploration HUD. Open **Returners' Benefits → Returners' Presents** for the welcome gift, or **Three-Day Check-In** for login rewards. The 4.8.51 export gives the icon function ID `55` and red dot `PlayerReturnV2Entrance`. The login module requests return data automatically. Scheduling module `1020201` makes period 32 available but does not qualify everyone. The old seven-day panel `1001901` stays off the schedule.

The account must have reached Trailblaze Level 10, completed **Long Wait for the Blade's Edge** on Jarilo-VI (`1010403`), been away for at least 14 days and last participated at least 40 days ago. These conditions come from the client participation text and `ActivityPanel` row 10019. The server checks the actual saved story completion even if missions are disabled. A new account or an account with no previous activity time cannot qualify.

The server reads the previous `LastActiveTime` before login initialization replaces it. It measures inactivity on the same real UTC clock as logout. The personal window runs for 21 daily reset periods, including the first day. The server uses the account calendar and configured daily reset hour for the event, with 04:00 as the client default. Logging in again within one period never adds another day. Skipped days advance the event clock without granting check-ins.

## What to try

- Claim the gift once. Its fixed packages are `160005` and `160007`. Check-ins pay `160111`, `160112` and `160113`. Day two also unlocks a **Memo-Keeping Light Casket** choice. Select the Light Cone immediately or return later. The server validates the choice against `ItemUseData` for `300018`, then saves the selected equipment, balances and all receipts in one transaction. An invalid choice, missing package or full Light Cone inventory leaves the entire request retryable.
- Select a pair of return trial characters and edit the dedicated team. Only the selected group and owned characters can join that team. Switching groups or expiry removes the old trial team and restores the previous regular team if needed. The trial characters never become owned characters and cannot generate support credits for a friend.
- Spend Trailblaze Power. The group 7 quests `7000023–7000025` track 120, 240 and 360 Power. The exported quest rewards point to empty package `100` and the period has no `KeyPointID` rows. This version has no legacy point tiers to claim.
- Claim Nameless Honor missions. Their EXP increases by 50% until the next Monday reset following expiry. This applies to both quest claim paths when the pass tables are available. Direct EXP grants retain their original amounts.
- Clear or sweep a Calyx. Version events consume their double drops first, even within one sweep. The return allowance is 42 Calyx claims and a separate allowance of four for Caverns of Corrosion and Planar Ornaments. A defeat or empty bonus roll leaves the allowance untouched.
- After an absence of at least 90 days, the extra Stellar Jade track starts with Fuel package `160008`. The thresholds at 100, 300, 700 and 1,600 award 100, 200, 400 and 900 Stellar Jade. A claim collects the currently eligible tiers once. The export defines the thresholds and prizes. It does not list every eligible source. The server counts positive inventory and fixed reward grants, excluding the return awards themselves. Direct balance changes and restored balances do not add progress.

## Protocol and verification

| Operation | Request → reply | Detail |
| --- | --- | --- |
| Login query | `4503 → 4542` | Field 2 carries the session, field 13 the elapsed day. Session fields 15, 8, 9 and 1 carry the period, login count, signed days and optional days. |
| Gift and check-in | `4546 → 4595`, `4501 → 4516` | Each check-in entry uses field 5 for the day, field 3 for the selected reward and field 10 for the fixed or optional claim type. |
| Trial team | `4545 → 4511`, `711 → 768`, `775 → 800` | The first request selects a group. The client then supplies team slots with type 9 and the special avatar IDs. The return team provider defaults to index 1000. Session fields 1306 and 315 restore availability and the selection. |
| Personal double drops | `4688 → 4660` | The general drop query also receives the return rows. Updates carry both remaining and consumed counts. |
| Extra Stellar Jade | `4571 → 4583` | `4505` reports progress. Session fields 1372 and 948 carry the amount and claimed tier count. |

Run [LoginSceneRegression](../testing/login-scene-regression.md) with matching resources. The fixture uses in-memory network packets and temporary SQLite records.

```sh
dotnet run --project scripts/LoginSceneRegression/LoginSceneRegression.csproj -c Release -- --resource-version 4.8.51 --resource-cache artifacts/resources-4.8.51/Resource.4.8.51.story.bin --resources artifacts/resources-4.8.51/Resources
```

Check the phone icon, choice dialog, avatar appearance, battle controls and notifications in a matching client. The local export does not specify the offline-day formula for additional Fuel Vouchers. Only the fixed packages are granted. The external questionnaire, invitation website and older custom Relic offers are outside this period's verified server flow.

## Deployment and rollback

The server creates the `PlayerReturn` table on startup. It stores the personal window, claims, bonus usage, selected group and previous team. The dedicated team uses the existing lineup dictionary. Earlier accounts start with no return record. Before upgrading, stop the server and back up the program, activity schedule and database together. To roll back, stop the server and restore all three from that backup. Restoring only the claims could cause duplicate grants or leave a trial team active.
