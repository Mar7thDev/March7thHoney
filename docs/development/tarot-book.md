# Tarot Book

English | [简体中文](tarot-book.zh-CN.md)

## Story entry

Follow Amphoreus main mission 1040110. After the conversation at 104011005 the player opens a pack (104011013), unlocks story 1001 (104011014), reads it (104011015) and returns to the conversation at 104011016. The client owns the illustrations, dialogue and reading interface. The server provides the collection, energy, unlocks and read status. The chat shortcut is `/activity book`.

## State and rewards

[TarotBook.json](../../Config/Custom/TarotBook.json) gives the server's pack release order, chapter gates and persistent interaction conditions. The 4.8.51 pack pools distribute 65 stories among 13 characters. Each story has one character card and three distinct clues. Inventory is derived from opened packs minus unlocked stories. A batch is checked in full before any cards or clues are spent. Stories in one ordinary unlock request must use the same card and include their predecessors or have them unlocked already.

Commands 8142–8160 cover the query, single and bulk openings, unlocking, reading and interactions. The client merges the deltas in an opening reply. The query and unlock replies replace the current inventory. Read counts and collection objectives use account history and the ordinary quest reward flow. A repeated read or reconnect cannot create another reward. `PlayerTarotBook` stores a complete replacement record per action.

The tutorial chain and story contents follow the supplied tables. Later release timing, one energy per available pack and the final character level are service choices. Page idle times and other client-only triggers remain on the client. Verify the book UI, animation and timing there. [LoginSceneRegression](../testing/login-scene-regression.md) exercises KCP commands, story transitions, invalid batches and a SQLite readback. See [rollout and rollback](activity-access.md#verification-and-rollout).
