# Lua mods

English | [简体中文](lua-mods.zh-CN.md)

Gameplay mods are Lua scripts under `Config/Mods`. They need no build: `/mod reload` loads the scripts again on the server and on your own client while the game runs. The server half runs on [Lua-CSharp](https://github.com/nuskey8/Lua-CSharp); the client half is Luau and runs inside the game, on top of `runtime.client.lua`.

The client half depends on names of client 4.8.51 (`OSBETAWin4.8.51`), several of them obfuscated. After a client update these names have to be looked up again; they are kept at the top of `forms.client.lua` and next to their use in `arena/boss.client.lua`.

## Commands

All commands need the permission `command.mod`, which only the Developer role has by default. `/mod reload` changes the scripts of the whole server and needs `command.reload` as well. To let every player use the commands, see [On a public server](#on-a-public-server).

| Command | Effect |
| --- | --- |
| `/mod` | Lists the loaded mods and their commands |
| `/mod reload` | Loads every script again and sends the client half to you; other players get it at their next login |
| `/mod monsters <id...> vs <id...> [lv=] [hp=]` | Monsters fight monsters, up to five in total |
| `/mod avatars <id...> vs <id...> [lv=]` | Characters fight characters, up to four on each side |
| `/mod boss [id] [vs <avatar...>] [lv=] [hp=]` | You play the boss (Cocolia, `1004010`, by default) against your party |
| `/mod stop` | Leaves the fight |
| `/mod av <index\|all> <value>` | Sets the action value of a unit; 0 acts at once |

In a boss fight the boss waits for you in its turn. Its skills are on copies of the client's skill buttons: click one or press `Q`, `E`, `R`, `F`, `T`, `H`, `J`, `K`, `L` in the order shown. `A` and `D` choose the target, which carries the client's own target mark. `1` to `4` remain the ultimates of the characters. Health and attack are the stock values of the level (80 without `lv=`), so a built team can defeat the boss within a turn or two; `hp=` sets another health.

`lv=` takes a whole number from 1 to 100 and `hp=` one from 1 to 1000000000. Anything else is refused, and the answer names the range.

## Included mods

| Folder | Content |
| --- | --- |
| `realm_coexist` | The realms of Phainon, Castorice and Himeko • Nova no longer exclude each other |
| `character_fun` | Enhancements for Phainon (Scourge up to 8), Castorice, Hyacine and Acheron; ExRanks (奇缘星魂) for Phainon (teammates stay on the field), Castorice, Jingliu and Firefly |
| `arena` | The three kinds of fights above |
| `action_value` | `/mod av` |

Enhancements are switched in **Character Details → Character Enhancement** and ExRanks are activated in **Eidolon**, on the client's own pages. An ExRank of a mod costs nothing.

## On a public server

The enhancements, the ExRanks and the realms need no permission. Two settings open the rest:

1. Add `command.mod` to the User role: in `Config.json` add the entry to the list `ServerOption.PermissionRoles.User` and restart, or change the role on the admin page **Access**, which takes effect at once. The built-in roles above it inherit it. An existing `Config.json` keeps its own role lists, so an update of the server never adds the permission. Leave `command.reload` to the operators: a reload replaces the scripts of the whole server, and players who are online get the client half only at their next login.
2. If players reach the web service through a reverse proxy, set `HttpServer.PublicBaseUrl` to the address they use, for example `https://sr.example.com:8443`. The client scripts report to `<that address>/lua/report`; without the setting they use `PublicAddress` and `Port` of this process. The proxy has to forward the path. Where Dispatch and the game server are separate processes, the address has to lead to the game server.

If no report arrives, the server sends the scripts again after 5, 10 and 20 seconds and then every 30 seconds, 12 times in all and never while the player is in a mod fight. After that, about five minutes, it stops until the next login and logs a warning with the address; the forms of the mods stay hidden for that player.

`command.mod` covers every mod command. `/mod av` works in every battle, challenges included, so players can use it to get better challenge results. Mod fights drop nothing, but a victory counts for missions such as "defeat enemies in battle".

## Writing a mod

A mod is a folder with `mod.lua` for the server and any number of `*.client.lua` files for the client. A mod that fails to load is left out and the error appears in the answer to `/mod reload`; an error on the client is sent back and logged under `LuaMod`.

```lua
mod { name = "Example", desc = "Shown by /mod" }

enhancement { avatar = 1408, id = 1, desc = { "First line", "Second line" } }
exrank { id = 1408901, avatar = 1408, name = "Name", desc = "Description" }

command("hello", function(player, args) player:message("Hello, " .. player.name) end)
on("battle_start", function(player, battle) battle:set { level = 90, rounds = 30 } end)
```

| Server API | Use |
| --- | --- |
| `on(event, fn)` | `login(player)`, `battle_start(player, battle)`, `battle_end(player, battle, won)`, `enhanced(player, avatar, form)`, `exrank(player, avatar)`. `won` is `nil` when the player left the battle |
| `command(name, fn)` | Adds `/mod <name>` |
| `player:message(text)`, `player:signal(name, args)`, `player:client(file, args)` | Shows a message, calls a handler on the client, runs a client script of the mod |
| `player:save(key, value)`, `player:load(key)` | Values kept in the player's save, as text |
| `player:enhanced(avatar)`, `player:has_exrank(id)`, `player:lineup()` | State of the player |
| `player:fight { event, waves, avatars, level, hp, tag }` | Prepares the next battle of that event. Returns `true`, or `false` and the reason. The request is dropped when that battle does not start, when another battle starts or after 60 seconds |
| `battle.tag` | The `tag` of the fight, for the mod that asked for it; `nil` in every other battle |
| `battle:set { level, hp, rounds, waves, buffs }` | Changes a battle before it is sent |

| Client API | Use |
| --- | --- |
| `M7.effect(key, fn)` | Runs while `form:<avatar>:<id>` or `rank:<id>` is switched on |
| `M7.skill(id, { [index] = value })` | Changes skill parameters on every level |
| `M7.inject(name, modifier)` | Runs a modifier in every battle; the table has the layout of the ability JSON files |
| `M7.on(name, fn)`, `M7.every(fn)`, `M7.after(seconds, fn)`, `M7.wait(condition, fn)` | Events (`battle`, `leave` and signals) and scheduling |
| `M7.set(object, key, value)`, `M7.undo(fn)` | Changes that are taken back when the mod is unloaded |

`M7.effect` follows the signal `forms`, a table of these keys and whether each is on. The server half sends it at `login`, `enhanced` and `exrank`; `character_fun/mod.lua` shows how.

Everything registered through these functions is undone before a mod loads again. A new name or description of an ExRank shows after the next login, because the client caches it.

## How it stays compatible

- The enhancement of a mod uses the character's own traces under the new form number. Switching carries the learned traces over.
- The client learns about the forms only after login. The login data therefore reports such a character in its base form without the mod's ExRanks, and an avatar sync follows once the client confirms the scripts. A client that was just started ignores scripts for a few seconds, so the server repeats them until that confirmation arrives at `/lua/report` or it gives up, see [On a public server](#on-a-public-server).
- When a mod is removed, characters that used its form return to the base form at the next login or `/mod reload`.
- The table `lua_mod_data` holds the saved values. It is new; no existing table changes.

## Limits

- In a character fight nobody gains energy. Character scripts name the enemy side outright, so an ultimate of a character on that side finds no targets and never ends.
- In a boss fight the characters act by themselves while auto battle is on.
- Monsters deal little damage to each other. Use `hp=` to shorten a fight.
- Fights start only from the overworld. The server refuses them during a battle, in a raid, a challenge, the Simulated Universe or the Divergent Universe, and in every other scene that is not a town, a map or the Astral Express.
- The client shows one ExRank per character. A mod should not add a second one, nor one for Jing Yuan (1204), Dan Heng • Imbibitor Lunae (1213) or Acheron (1308), who have an official one.

## Verification

There is no automatic regression for the client half. The server half (permissions, where fights start, limits, resends and the report address) is covered by [`LoginSceneRegression`](../testing/login-scene-regression.md) and [`WebServerRegression`](../testing/web-server-regression.md). The report through an HTTPS reverse proxy has not been checked with a real client. The pages, the login and complete boss, monster and character fights were checked by hand on `OSBETAWin4.8.51` against a local server. Not checked yet: turning auto battle off and leaving through the pause menu in these fights, the boss skill on `T`, monster and character fights after the last change to the shared script, the realm of Himeko • Nova, and the numbers of the character enhancements and ExRanks in battle.
