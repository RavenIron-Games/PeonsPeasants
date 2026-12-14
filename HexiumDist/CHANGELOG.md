# Changelog

## [0.1.2] - A Ring at Their Feet

### Added

- **Marked townsfolk.** Another mod (a quest mod, a bank, a guild) can say that a townsperson has an offer for you, is ready
  for a hand-in, or has something of yours in progress, and Peons & Peasants now marks that person: a ring on the ground at
  their feet, which goes where they go. Nothing floats over a head. Without such a mod nothing changes: nobody is marked
  and nothing is asked.
  - Marks are personal: you see your own, another player sees theirs. Nothing about a mark is sent or saved, and a server
    draws none.
  - The look: a ring of runes of light with the mark's own sign at its four quarters (a scroll for an offer, a tick for
    ready, an hourglass for in progress), runes that twirl round the person, and the mark's colour lighting them from below.
  - Four settings, each player's own and not synced: `Show Marks`, `Mark Size`, `Mark Distance` (30 m by default) and
    `Rune Twirl` (off keeps the ring and the light and stops the twirling runes). Marks hide with the HUD.
- **Ten languages.** Hover text, greetings and talk, the store window and the titles under a name now follow your game
  language: English, German, French, Spanish, Brazilian Portuguese, Russian, Polish, Chinese (Simplified), Korean and
  Japanese. The nine new ones are **machine translations** that no native speaker has checked yet.
  - Fix a word, or add a language, with no rebuild: copy `BepInEx/config/PeonsPeasants/Translations/TEMPLATE-English.json`
    into `BepInEx/config/PeonsPeasants/Translations/<Language>/` and change the words. A broken file is skipped with a
    warning, and any word a language lacks stays English.
  - What stays English: setting names and descriptions, console commands and what they print, the log, and the Infinity
    Hammer tool names. A townsperson's own name is never translated.
- **For mod makers** (`PeonsPeasants.PeonsNpcs`), all additive: `MarkersChanged()` (your answers changed: draw them now),
  `AddMarkSource` / `RemoveMarkSource` (several mods can mark the townsfolk without overwriting each other; ready to hand in
  wins over an offer, an offer over in progress), and the constants `MarkNone`, `MarkOffer`, `MarkReady`, `MarkInProgress`.
  `MarkerFor` is unchanged and is now read: a mod written against 0.1.1 gets its marks drawn with no change.
- **Townsfolk can give quests, when a quest mod is installed.** Peons & Peasants plugs its people into QuestyMcTreasureface's
  public API by itself: the server says who the townsfolk are and where each stands, the use key asks the quest mod first
  (a shopkeeper's store stays on **Shift + E**), and its marks are the rings. Without that mod nothing changes. A person
  who walks the roads between towns gives quests only near their post.
- `pp_npc marks`: what is marked on your screen, by how many sources, and whether a quest mod was found.

### Changed

- Built and checked against Valheim 1.0.32. Nothing changed in a save.
- **Required on the server and on every player's game, 0.1.2 or later.** A player without the mod, or with 0.1.1, is now turned away
  at the door with a version message; a player with it cannot join a server without it. Before, a player without the mod got in,
  saw nobody, and froze the walking townsfolk for everyone near them.
- The store window is a real window: drag it by any empty part and it stays where you left it (`Store X`, `Store Y`, your own),
  it is kept on the screen, every button has a tip, and Close sits at the bottom.
- A mark source that throws an error is reported once in the log and, after five errors, is asked no more that session;
  the townsperson keeps working.

## [0.1.1] - The Peon Tools Stay in the Infinity Hammer

### Fixed
- **The Peon tools spilled into the normal build menu.** 0.1.0 wrote them under Infinity Hammer's `hammer` key, and Infinity Hammer adds a key's tools to the build menu of the hammer of that name: all 53 showed in the normal hammer's build menu (its All tab too), next to the walls and roofs. They are now under their own key, `peons`, so they live only in the Infinity Hammer's menu (**Menu → Tools → `peons`**) and never in a build menu. A tool file the mod manages is rewritten at the next start; one taken over by hand is left alone (change its first key from `hammer:` to `peons:`).
- The commands the tools run (`pp_place`, `pp_remove_at`, `pp_edit_at`) are now cheat commands: Infinity Hammer's tools need devcommands on anyway. `pp_here`, `pp_list`, `pp_set`, `pp_remove` and `pp_roles` are unchanged, and the server still checks the admin list on every change.

## [0.1.0] - First Release

First release. Town NPCs and their shops for Valheim 1.0. Runs on the server and on every client.

### Added
- **Townsfolk from the world's NPC file** (`peonspeasants-npcs.json`, from the world's save folder, else Better Worlds' or Better Continents'
  map folder; a new world takes its own copy). Each person is seeded as a persistent object when their zone is first generated, keyed by a stable
  id so nobody is made twice. Placeholder bodies are Haldor's and Hildir's.
- **22 bodies carried inside the DLL** (eight kits, men and women, six alternate looks chosen stably per person). Each body is dressed in a copy of
  the donor's material held at cloth's gloss, faces its NPC's forward as measured from its own bones, and plants its feet on the ground. Idle, walk
  and run are Valheim's own motions; the work loops are the bodies' own (`pp_npc_motion` switches).
- **Work by trade**: a person at their post plays their trade's loop (hammer, saw, wipe, fish, hoe, sweep, ring, weapon check, swagger, read,
  write) and holds its tool: the game's own Hammer, Hoe, FishingRod and SwordIron where it has them, our own saw, broom and hand bell otherwise.
- **Moving about**: shopkeepers pace their shops and keep under their roof, wanderers roam inside their town's bounds, both stopping for a player
  who comes near. With the world's routes file (`peonspeasants-routes.json`) a few people walk the town's streets and a few walk the roads between
  towns, moved by the server's clock while nobody is near. Optional generic townsfolk (`Add Townsfolk Wanderers`) are named from the mod's own list.
- **Greetings and talk**: a greeting and a farewell, and a line of each trade's family on the use key.
- **Shops**: 38 trades sell their own goods (`peonspeasants-vendors.json` beside the DLL) and buy them back at half price from a daily purse.
  Shelves restock each game day and are saved beside the world (`<world>.peonspeasants-shops.json`). Every deal is checked by the server; the
  player's bag changes only after it says yes. Carried backpacks (Backpacks mod) count. An optional `towns` map caps each town's tier.
- **Placing people by hand** (admins; the server decides): `pp_here`, `pp_list`, `pp_set`, `pp_remove`, `pp_roles`, and with Infinity Hammer a
  `Peon <role>` place tool per role plus `Peon remove` (confirmed by a second use within 6 s) and `Peon edit`, written to
  `infinity_tools_peonspeasants.yaml` with Infinity Hammer's own defaults kept. Placed people are kept in the world's folder
  (`peonspeasants-placed.json`), appear at once where the ground is generated, and work exactly like the file's people. A world with no NPC
  file works with placed people alone.
- **An API for other mods** (`PeonsPeasants.PeonsNpcs`): `InteractHandler` (asked before the store on E, after it on Shift + E), `UseItemHandler`,
  `HoverExtra`, `UseVerb`, `MarkerFor`, `Interacted`, and the townsfolk by id and by place.
- **Server-synced settings** (ServerSync, locked to admins), read again when the server's cfg changes.
- Admin test commands: `pp_npc spawn | list | roam | clear | status`.
