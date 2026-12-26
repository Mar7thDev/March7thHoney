# Flying Saucer and Raiden

English | [简体中文](flying-saucer.zh-CN.md)

## How to reach the game

The OSBETAWin4.8.51 client places the saucer in world 701. Its hot-update activity tables contain no separate event panel for it. Follow the story from main mission 1054804 into 1065000, then use the world map and the energy towers and launch pads on these floors. The locations below use the Chinese beta labels from the local hot-update text map.

| Location | Entrance | Landmark | Use |
| --- | --- | --- | --- |
| 雅利洛星系-启行港 | 1060101 | Group 387 | Training, instance 110001 |
| 雅利洛星系-启行港 | 1060101 | Group 276, NPC 16216 | Open the equipment shop at marker 2601. The source link for skin item 451001 uses Goto 25066. |
| 枢纽星区-银河终点 | 2060101 | Group 5, prop 300002 | Board the saucer during the main mission |
| 枢纽星区-银河终点 | 2060101 | Group 124 | Launch the exploration game, instance 110003 |
| 星间漂流-鸣镝舰阵 | 2060201 | Group 83 | Main exploration area, instance 110001 |
| 星间漂流-鸣镝舰阵 | 2060201 | Group 166 | Training room, instance 110001 |

The additional exploration level in raid 40606001, group 185, belongs to that raid. Roller sequences are driven by the client. They use their ordinary map group properties for story progress and do not open a separate online level session.

## Progress and recovery

The [manager](../../GameServer/Game/Activity/FlyingSaucer/FlyingSaucerManager.cs) records the boarded saucer and the active exploration level separately. It looks up each level on the current floor and checks the source session before transferring or leaving. An entrance that is a checkpoint becomes the initial checkpoint. Other entrances use the first listed point. A stale acknowledgement cannot replace the current checkpoint or move the player. A same-floor login restores the saved sessions, while changing maps clears them.

A single group-property request can contain multiple changes. The server checks the affected shooter groups' declared properties and bounds before writing the batch. It acknowledges the changes in request order, then applies [story links](../../GameServer/Game/Scene/SceneInstance.StoryLinks.cs) and the [pickup catalog](../../Config/Custom/FlyingSaucer.json). Pickup records prevent a second grant. The map uses the minigame bucket 105 for property-backed chests and returns their opened IDs and the group's saved properties, including on remote floors.

Talent purchases and refunds check prerequisites. The equipment shop (379) charges 100 units of item 450001 per repair voucher (450002) and 4000 for the one-time skin 451001. The bag item is the ownership record. Repeated purchases and multi-copy requests for the skin are rejected before charging. A revival spends one voucher. The client can send the revival request with no session ID.

## Evidence and limits

The level catalog, checkpoint IDs and pickup references are from the supplied 4.8.51 data. The reward amount for a revival pickup remains the server convention of one voucher. Chests use the existing server drop model. The exported tables do not establish the full original loot economy or a complete source for item 450001. The [regression](../../scripts/LoginSceneRegression/FlyingSaucerRegression.cs) seeds the shop balance in the temporary account and checks the prices and ownership separately from exploration.

Run the [login and scene regression](../testing/login-scene-regression.md) with the matching 4.8.51 cache. It exercises the real request handlers over in-memory KCP and reads back SQLite state. The rendering of flight, aiming, collision, camera transitions and controller prompts still needs a matching client.
