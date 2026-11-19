# Changelog

## 0.1.1

### Fixed
- **The Peon tools spilled into the normal build menu.** 0.1.0 wrote them under Infinity Hammer's `hammer` key, and Infinity Hammer adds a key's tools to the build menu of the hammer of that name: all 53 showed in the normal hammer's build menu (its All tab too), next to the walls and roofs. They are now under their own key, `peons`, so they live only in the Infinity Hammer's menu (**Menu → Tools → `peons`**) and never in a build menu. A tool file the mod manages is rewritten at the next start; one taken over by hand is left alone (change its first key from `hammer:` to `peons:`).
- The commands the tools run (`pp_place`, `pp_remove_at`, `pp_edit_at`) are now cheat commands: Infinity Hammer's tools need devcommands on anyway. `pp_here`, `pp_list`, `pp_set`, `pp_remove` and `pp_roles` are unchanged, and the server still checks the admin list on every change.

## 0.1.0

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
