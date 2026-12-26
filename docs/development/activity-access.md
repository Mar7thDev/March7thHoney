# Finding activities in the 4.8.51 client

English | [简体中文](activity-access.zh-CN.md)

The 5.0 protocol in this checkout targets **OSBETAWin4.8.51**. In the in-game command chat, use `/activity` for a read-only list and `/activity galaxy` for directions. A localized title also works. The list checks the player's level, story prerequisites, module schedule or early access where applicable. “View route” means directions are available. Individual stages can still have their own prerequisites.

## Where to start

| Command argument | Client route | What opens it |
| --- | --- | --- |
| `galaxy` | Travel Log → [Cosmos in a Box](star-roads.md) → tutorial galaxy | Trailblaze Level 21. Panel 50171 uses destination 6433 before and after the guide. |
| `journey` | Interastral Guide → Lightward → [Our Wondrous Journey](challenge-horiz.md) → follow the quest to the Anomaly Shelter | Equilibrium Trial III (4020103). Early access needs level 21. The normal story route follows main 1054804. |
| `ember` | Data Bank → Boss Handbook → [Ember Hunt](challenge-chief.md) | The handbook and the battle have separate gates. Combat needs Equilibrium 5. |
| `saucer` | [World 701](world-701.md) → launch port or the launch platforms on the world map | After 1054804, follow 1065000. See [saucer and shooter routes](flying-saucer.md). |
| `return` | Phone → [Starlit Homecoming](player-return.md) → Benefits | Level 10, mission 1010403, at least 14 days away and at least 40 days since the previous event. |
| `version` | Version rewards in the shop | Term 1 follows module 5014801. See the claim rules below. |
| `boost` | Travel Log → [Coda Amplification](coda-amplification.md) | Complete 1000510. Panel 50170 belongs to the client. |
| `hall` | Pom-Pom’s message → Fleeting Lights → mirror in the Parlor Car → Forgotten Hall | Level 21. The mirror dialogue also unlocks mission 4010134. Return to the car after the first battle to finish the guide. |
| `planar` | Interastral Guide → Survival Index → [Planar Ornament Extraction](planar-ornaments.md) | Regular battles require a saved DU clear. Difficulty depends on Equilibrium Level. |
| `peak` | Travel Log → Lightward high-difficulty challenges → Anomaly Arbitration | Equilibrium 6. The client uses panel 21001 for current and earlier seasons. |
| `grid` | Travel Log → Currency Wars → Jade in the Parlor Car → console in Dewlight Pavilion | Level 21. Content 171002 provides early access before 1034109. Both seasons use panel 71101. |
| `photo` | Travel Log → [Track Photo](track-photo.md) → Randolph in Central Starskiff Haven | Level 21 and an open schedule. Early access is available before 1030302. |
| `music` | Conventional Memoir → [Sound Hunt Ninjutsu Inscription](music-rhythm.md) → Paperfold University | Level 21. Follow the campus introduction or use content 130013. |
| `fightclub` | Conventional Memoir → [Boulder Town Super League](boxing-club.md) → Fight Club | Level 21 and 1011001. Follow the invitation through the Gladiator quest. |
| `exhibition` | Conventional Memoir → [Boulder Town Martial Exhibition](boxing-club.md) | Level 21, 1011503, Gladiator and the invitation (8015202). |
| `treasure` | Conventional Memoir → [Underground Treasure Hunt](treasure-dungeon.md) → Balaway in Boulder Town → Aksay in the Great Mine | Level 21 and 1011503. Speak to Aksay after each surface clear. |
| `aether` | Conventional Memoir → [Aetherium Wars](aether-divide.md) → Old Weapon Testing Ground | Level 21 and 2010203. Message 1114900 starts the guide. |
| `zoo` | Conventional Memoir → [Critter Pick](space-zoo.md) → Lifeform Oven in the Seclusion Zone | Level 21 and mission 2001001. Follow the message to the device. |
| `clock` | Conventional Memoir → [Clockie: Dreamjoy Memoir](clock-park.md) → Pisce at Clock Studios Theme Park | Level 21 and mission 1033101. Complete 802210101 to open the script. |
| `sword` | Conventional Memoir → [Saga of Primaveral Blade](sword-training.md) → Central Starskiff Haven | Level 21. Follow the introduction or enter through content 150015. |
| `starlight` | Travel Log → [Morning Starlight](star-fight.md) → Master Control Zone | Level 21 and an open schedule. Speak to the researcher to reach the terminal. |
| `news` | [Limao News](limao-news.md) office marker in the district | Follow objective 105400017. |
| `book` | Amphoreus story → [Tarot Book](tarot-book.md) | The tutorial starts with 104011013. |

## How entry works

The activity ID, module ID and panel ID are different keys. [ActivityConfig.json](../../Config/Custom/ActivityConfig.json) pairs modules with client panels. Its `panelId` holds the `ActivityID` of the `ActivityConfig` row that lists the module, not the row's `ActivityPanelID`: Anomaly Arbitration sends 21010 to 21013 although every season shows panel 21001. The 4.8.51 hot tables provide the corresponding panels and destinations. A module with no panel can belong to a world, a shop or the challenge guide. Giving it a made-up panel would not create a button.

[ContentAccess.json](../../Config/Custom/ContentAccess.json) stores numeric early access requirements and release dependencies. The normal story, a package already in progress and an eligible early start appear separately. Opening the list has no side effects. An explicit transfer carries `SceneIdentifier.ContentId`. The server validates the selected package and destination before entering, then accepts and tracks its opening mission. An ordinary transfer can leave that content. Login and later queries share the same status builder. When missions are disabled, the client gets the released route. Map checks must include client-loaded groups and saved floor switches, even when that floor is not the one the player currently occupies.

## Rewards and schedules

- The version term counts an online day once per daily reset window. The beta supplies the weekly threshold, reward indexes and repeat prize. Using an online day as the qualification is a server choice. Progress rolls on Monday and is pushed when a player remains connected across reset. The initial weeks and subsequent weeks have separate claim requests. The receipt and balance are committed together.
- The repeat package contains gift 300061. The available beta data references random pool 130061 without supplying its contents. The server banks the sealed gift and refuses an empty redemption. It does not invent a prize pool.
- The beta scratch-card configuration has no terms or prizes. Keep the activity dormant without a matching prize table.
- Calyx and Cavern bonus drops use the version limits for rows 10001 and 30001. Successful paid waves and sweeps share the remaining attempts. The configured event start identifies the window. Reopening the panel does not reset the counter. The separate bonus list excludes Trailblaze EXP. [Planar extraction](planar-ornaments.md) has its own pool under row 30003.
- Divergent Universe uses panel 60018. Settling a run updates the active EXP ladder. A retired ladder cannot consume a current claim.

## Verification and rollout

Use the [login and scene regression](../testing/login-scene-regression.md) with the matching cache and export. It exercises KCP requests, map and scene snapshots, activity state and temporary SQLite saves. A real client must still confirm the menu, icons, dialogue, camera transitions and battle presentation. The shipped schedule is the project's availability policy. It does not reproduce a live server calendar.

Back up the database, program and `Config/Custom` together with the server stopped. Deploy the matching cache and configuration as a set. Startup creates activity tables and adds missing mission and activity columns. Old saves have no selected package, recorded first conversations or spent bonus attempts. Existing story completion stays intact. An undated old completion is eligible for its next-day successor. A running wait without a date starts its clock on first observation. For rollback, stop the server and restore the matching program, database and configuration backup. Keep the original cache until the restored program has loaded it.
