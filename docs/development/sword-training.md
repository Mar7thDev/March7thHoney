# Saga of Primaveral Blade

English | [简体中文](sword-training.zh-CN.md)

## Finding the event

Reach Trailblaze Level 21, open Conventional Memoir and choose Saga of Primaveral Blade (初花习剑录). Follow the introduction to Central Starskiff Haven. The event uses panel 50015, module 5001501 and content 150015. The ordinary route needs missions 2021701, 2022101 and the release of content 200003. Early access can start the guide before those prerequisites.

The first conversation (802410101 or the alternative 802410103) sets `FSV_SwordTrainingActivityEntry` on floor 10201001. The map must expose group 275, NPC 3134 and marker 2420. The client loads this group. An empty server entity list does not imply a missing marker. In chat, `/activity sword` shows the route.

## Playing a route

[The event configuration](../../Config/Custom/SwordTraining.json) projects numeric rules from the 4.8.51 training tables. The [manager](../../GameServer/Game/Activity/SwordTraining/SwordTrainingManager.cs) owns a run, a checkpoint, saved runs by route, the skills learned across runs and the endings reached. The client sends one plan per training day with four actions and any required partner choices. Each phase must arrive in order. A pending conversation or event choice must be resolved before the next phase. A query restores the current day, party offers, choices, mood, attributes and skills.

Skill prerequisites are evaluated against the training attributes. Exams use the stage from the current turn, the event trial avatar 1036022 and buffs from learned skills. The ordinary party stays intact. A failed exam can restore the checkpoint. A win advances after confirmation. The final exam offers the route's allowed endings. With missions enabled, the associated ending mission must finish. Different ending missions count toward the guide's increasing thresholds. The first settlement of each route commits its reward and receipt together.

## Limits and verification

The client tables supply the available actions, status changes, conditions, skills, exams, routes and ending IDs. The timing of adventure scenes, random dialogue, partner offers, overlapping bonus effects and checkpoint boundaries are server policies. The beta export does not establish the original server's exact roll order. Scene presentation, encounter difficulty, ending cinematics and in-client resume still require verification.

[LoginSceneRegression](../testing/login-scene-regression.md) checks entry through early access, the map switch, sequential plans, invalid inputs, real battle packets, a failed exam and retry, route settlement, and opening the next route. Use the matching cache and the shipped configuration. Startup creates `PlayerSwordTraining`. See [rollout and rollback](activity-access.md#verification-and-rollout).
