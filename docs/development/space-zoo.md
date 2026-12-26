# Critter Pick

English | [简体中文](space-zoo.zh-CN.md)

Use `/activity zoo` or choose **Conventional Memoir → Critter Pick**. The 4.8.51 panel is 30008 and the permanent module is 3000801. Reach Trailblaze Level 21 and finish mission 2001001, then read the message in section 1221200. Follow the guide to the Lifeform Oven in the Seclusion Zone. The conversation at 801620103 sets `SpaceZooEntrance` on floor 20004001. Group 168 contains the device.

## From the first hybrid to the final photograph

- Pair the starting parents and follow the dialogue. The tutorial uses the three channel sets in `ConstValueClient`. Resolve the special event with ingredient 408001 to discover 10001. If an ingredient is missing, the event offers one for credits. The game keeps the pending mutation across reconnects.
- Discover traits and rare creations. The first phase needs 300 research points. Place three distinct creations in slots 7–9, follow the cattery guide and use the remaining slots after 801620207. The second phase needs 700 points. Send each rare creation's photo from the associated message. Repeating a placement or deleting an offspring does not erase discoveries or earn more points.
- Use the investigation entrance after 8016202. Raid 4400101 has three successive difficulties and returns to the original spot. Credits and materials are first-clear rewards per difficulty. Clearing the final investigation completes the requirement for 8016210. Continue the messages and the last phase at the oven. The hidden creation is associated with the rescue encounter in group 151 and the final conversation of 4140119.
- The last research goal needs 1100 points and the late photos. Complete the remaining conversation and section 1222200. The permanent research claims use quests 6016181–6016186. The last one grants chat bubble 220003. The supplied channel table has no separate handbook rewards, so a channel claim without a reward row returns an error.

## Rules and verification

[SpaceZoo.json](../../Config/Custom/SpaceZoo.json) holds the numeric parts of the templates, channel rules, prices, thresholds and tutorial. Normal channels inherit from the parents. The other channels use defaults until mutation. The server favors missing combinations. Its mutation odds increase to a guaranteed opportunity within the configured limit. Template release timing, weighting, the rescue association and interpreting placement operands by their disjoint ID ranges are server choices. The original server distribution and client-side button sequence need live confirmation. The server does not impose a breeding currency cost from an item ID alone.

The persisted collection owns unique IDs and pending ingredients. Research projects into item 281004 for both login and changes. The cost and resulting creature commit together. A locked slot, missing ingredient, duplicate mutation or invalid release batch leaves the collection intact. [Login and scene regression](../testing/login-scene-regression.md) exercises dialogue, inheritance, purchase, mutation, placing, release, investigations, photos, rewards and SQLite reload. It cannot verify model appearance or UI transitions.

Before deployment stop the service and back up the database, matching build, cache and `Config/Custom`. New saves use the `PlayerSpaceZoo` table. A cleared investigation in the old raid record already counts when replayed. The separate `RaidData.ActivityFirstClears` column keeps those receipts through resets of a raid scene. Restore the same backup set to roll back.
