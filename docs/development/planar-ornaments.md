# Planar Ornament Extraction

English | [简体中文](planar-ornaments.zh-CN.md)

Open **Interastral Guide → Survival Index → Planar Ornament Extraction** or use `/activity planar`. Complete a Divergent Universe run and save it to a slot. Select the encounter, difficulty, save, party and number of claims. Enter the arena and attack the boss. The retry control starts another battle with the same selections. Leaving restores the original position and ordinary team. A Deep Immersifier also supports quick extraction from the guide.

## What the server uses

[PlanarOrnaments.json](../../Config/Custom/PlanarOrnaments.json) groups the 4.8.51 `RogueTournCocoonConfig` rows by encounter and difficulty. Equilibrium requirements are 1, 3, 4, 5 and 6. The game supplies the encounter's event and monster IDs. The server uses the boss placement at entrance 8070501, group 18, slot 200001. That placement is a server choice based on the available arena. Confirm its appearance on the client.

- The entry response contains a scene and a `LineupRelicRogue` team. The current-run response restores the encounter ID, difficulty, slot and claim count. Saved blessings appear in both the scene and the battle. The server can rename or delete an inactive archive. It does not expire a save solely because an older build stored its settlement time in both date fields.
- An ordinary win pays for up to six claims. Each consumes one Immersifier (33) or 40 Trailblaze Power. This implementation spends keys first, then power. Exchanging power for keys is also supported. Quick extraction uses only Deep Immersifiers (34). A loss, a quit or a duplicate result does not grant items or debit the player.
- Only spheres and link ropes from the displayed sets are eligible. The fixed 713xxx entries supply the rarity rolls. The credit range follows the existing relic farming model. No optional roll is synthesized for absent server pools. These rates and the choice of order for mixed costs need live comparison.
- The bonus uses row 30003 (module 1002601) before drawing on the shared Cavern and ornament limit of [Starlit Homecoming](player-return.md). Extra drops are separate and exclude Trailblaze EXP. The server validates resources and space, then writes the new relics, unique IDs, currency and affected counters in one transaction. If the bag fills mid-battle the player can still leave.

## Verification and saves

[Login and scene regression](../testing/login-scene-regression.md) reuses a completed DU archive, attacks the actual entity advertised for each encounter and difficulty, tries a stale result, a loss, a retry, a mixed-cost win, quick extraction and full storage, then checks the SQLite inventory and the restored arena. Client UI, party visuals, animation and live drop probabilities remain unverified.

Stop the server and back up the database, configuration, executable and matching cache before upgrading. The nullable `RogueTourn.Planar` column holds the temporary team and return position. Existing accounts start without a pending extraction. Restore the entire backup to roll back.
