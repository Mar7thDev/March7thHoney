# Aetherium Wars

English | [简体中文](aether-divide.zh-CN.md)

Use `/activity aether` or open Conventional Memoir at level 21 after mission 2010203. Read section 1114900 and follow the guide to the Old Weapon Testing Ground. The tutorial uses a trial team. Complete 8014101 to enter the Corridor of Fading Echoes. The next gyms are Cloudford, Herta Space Station and the Great Mine.

[The rules](../../Config/Custom/AetherDivide.json) link client events, capturable spirits, promotion costs, chip slots and duels. The first spirit item is kept when spending duplicate fragments. The server accepts a payable split of fragment and common experience. The exact meaning of the two amount fields still needs client confirmation.

[Login and scene regression](../testing/login-scene-regression.md) checks handler registration and the story segments between duels. The optional Cloudford objective 801410313 is unresolved. End-to-end combat and client rendering remain unverified. Before deploying, back up the database, executable, cache and custom configuration together. The new PlayerAetherDivide table starts empty on existing accounts. Restore that backup set to roll back.
