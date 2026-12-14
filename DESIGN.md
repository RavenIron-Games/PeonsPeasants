# Peons & Peasants: design

Written 2026-12-13 for 0.1.2, from what the store page (`README.src.md`) and the code already promise; nothing here is a new
promise except section 7 (the marks) and section 9 (languages). Each line that can be checked has a row in
`DESIGN-CHECK.tsv` with the same number. **Stale when** a feature, a setting or the public surface changes.

## 1. What it is

1. One BepInEx plugin (`wubarrk.peonspeasants`), on the dedicated server and in every player's game, with no Jotunn.
2. It cannot be loaded together with the mod that carries the same townsfolk (`wubarrk.valtimaonline`).
3. Every Harmony patch class is bound on its own, so a game update that breaks one costs that feature and not the plugin.
4. It builds against the current reference set (Valheim 1.0.32) with no warning, and every reference into the game resolves
   on the client's and the server's assemblies.

## 2. The townsfolk

1. Two prefabs, `PeonsPeasants_Stander` and `PeonsPeasants_StanderFemale`, are registered in every session; their names and the
   ZDO keys in `Npcs/NpcKeys.cs` never change, because a saved world names them.
2. The server seeds each person of the world's NPC file as a persistent ZDO when their zone is first generated, once per id.
3. A person stands, turns to a player who comes near, greets within `Greet Range`, and says farewell when the player leaves.
4. The use key on a person who keeps no shop gets a line of their trade's family.
5. A person wears one of the 22 bodies carried inside the DLL; which of a kit's two looks is decided from their id, so it is
   the same on every machine.
6. A person at their post plays their trade's work loop with its tool in hand.
7. A shopkeeper paces about the shop and keeps under its roof; a wanderer roams inside the town's bounds; both stop for a
   player who is close.
8. With a routes file, a few people walk the town's streets and a few walk the roads between towns; the server moves a world
   walker by the clock while nobody is near.
9. A person is not a Character: nothing hits, targets or pushes them.

## 3. The shops

1. A person whose role is in `peonspeasants-vendors.json` keeps a shop; the use key opens it, and Shift + use opens it when
   another mod has taken the use key.
2. The server owns every shelf, price and purse; a deal is checked line by line on the server before the player's bag changes.
3. A shop buys back its own trade's goods at the table's rate, from a purse that refills with the shelf each game day.
4. Shelves and purses are saved beside the world and survive a restart.
5. `Vendor Price Scale` and `Vendor Purse` are the server's; `Town Vendors` off on the server closes every shop.
6. The store window is drawn in the shared gilt frame and closes on Escape, Tab, the map key or walking away.

## 4. Placing people by hand

1. `pp_here`, `pp_list`, `pp_set`, `pp_remove` and `pp_roles` place, list, change and remove people; every change is a
   request to the server, which answers only an admin (its `adminlist.txt`, or the host).
2. A player who is not an admin is refused, nobody appears, and the placed file is unchanged.
3. Placed people are kept in the world's folder (`peonspeasants-placed.json`) and work exactly like the file's people.
4. With Infinity Hammer installed, a tool file with a `Peon <role>` tool per role, `Peon remove` and `Peon edit` is kept
   under its own key `peons`, never in a normal build menu.
5. Only people placed by hand can be changed or removed; the NPC file's people are never touched.

## 5. The world's files

1. The NPC file and the routes file are read from the world's save folder first, then from Better Worlds' and Better
   Continents' map folders; a new world takes its own copy of the NPC file, a saved world never takes one.
2. A file that cannot be read is never written over.

## 6. The surface for other mods (`PeonsPeasants.PeonsNpcs`)

1. `InteractHandler`, `UseItemHandler`, `HoverExtra`, `UseVerb`, `MarkerFor` and the `Interacted` event keep the names, types
   and meaning they had in 0.1.1; a mod built against 0.1.1 runs unchanged.
2. A handler that throws is caught and logged; the person still works.
3. `All()`, `TryGet`, `TryGetZdo` and `TryGetPosition` answer on the server; `Near(point, range)` answers on a client.
4. New in 0.1.2, all additive: `MarkersChanged()`, `AddMarkSource`, `RemoveMarkSource` and the constants `MarkNone`,
   `MarkOffer`, `MarkReady`, `MarkInProgress`.

## 7. The marks the townsfolk carry (new in 0.1.2)

Another mod says, per person and for the player whose game asks, one of four things: nothing, an offer, something ready to
hand in, something in progress. Peons & Peasants marks the person for the last three. It does not know why a mark is there.
**The person is marked, not the air** (the owner, 2026-12-13): a ring on the ground at their feet and a glow on them, in the
mark's colour and with its symbol. Nothing floats over a head.

1. `MarkerFor` answers 0 nothing, 1 an offer, 2 ready to hand in, 3 in progress; any other answer draws nothing.
2. A marked person stands in a ring that lies on the ground at their feet (1.2 m across at size 1, lifted 4 cm), turning slowly.
3. Marks are personal: each client asks for its own local player and draws for itself. Nothing about a mark is sent, saved or
   written into a ZDO, and a dedicated server never asks and draws nothing.
4. The people within `Mark Distance` of the local player are asked twice a second; `MarkersChanged()` has them asked again on
   the next frame.
5. A person farther than `Mark Distance` is neither asked nor drawn; a mark that is showing stays until its person is 2 m
   farther than that, so it does not flicker at the edge.
6. The ring is a thing on the ground: it does not grow with the distance. `Mark Size` scales it.
7. `Show Marks` off draws none; marks hide with the HUD and come back with it at once.
8. Several mods can mark the townsfolk: `AddMarkSource` adds a source beside `MarkerFor`. When they disagree about a person,
   ready to hand in wins over an offer, and an offer over in progress. `MarkerFor` itself stays one slot, as in 0.1.1: whoever
   sets it last has it, and the log says once when it is replaced.
9. A source that throws never breaks the person or the frame: the first fault is logged once, and after five the source is
   asked no more that session (logged once). A mod that sets a new delegate starts again.
10. Cheap: nobody is searched for (the people keep their own list), nothing is built when an answer has not changed, a mark's
    object comes from a pool and goes back to it, and neither the asking nor the per-frame placing allocates memory.
11. With no mod plugged in, nobody is asked at all.
12. The four settings (`Show Marks`, `Mark Size`, `Mark Distance`, `Rune Twirl`) are each player's own and are not synced.
13. The look is the rune mark, the owner's approved final look (2026-12-13, from the game's own pictures; art/marks/PICKS.md):
    the ring of runes, the band, the pool, the twirl (art round 4, take B), the rising motes and the light from below. Made in
    code; nothing is baked into a bundle. Until that approval it was a magenta placeholder and the rune mark sat behind a
    setting, `Rune Mark Preview`; both were deleted at his pick.
14. `pp_npc marks` reports, on this screen only, the sources, how many marks show and the settings.
15. The ring goes where its person goes: a person who walks takes it with them; it never stays behind at their post.
16. On open ground the ring leans with the slope under the person, up to 35 degrees; on a floor, on a stair and on steeper
    ground it lies level. Which way the ground faces is looked up once per showing ring per asking, never per frame.
17. The ring is hidden by whatever would hide a thing lying there: tall grass, deep snow, water over the feet, a step, a wall.
    That is why the mark has two parts: the ring is the near sign, the glow on the body is what carries at a distance and
    over grass. (The glow comes with the approved art; the placeholder has none.)
18. Two marked people standing close have rings that overlap, and the rings add their light, as the rune ring does
    everywhere (rewritten 2026-12-14: the line said "plain blending", written for the placeholder; the owner's approved ring is
    additive, MarkRuneMaterial.cs:115-119). Measured on paving at noon (client run 20261213-231206, M41b): where the two circles
    of light cross, 1.01 times as bright as with one ring off, and nothing at full brightness; the picture shows two rings
    crossing, with no blot a single ring does not show.
19. The rune mark's twirl is capped: it runs for the 8 marked people nearest the player (both ribbons within 15 m, one
    beyond), and everyone else in range keeps the ring alone. It is three small particle systems a person, fed by hand as
    TortalPortal's twirl is; no light, no shader of its own, nothing sent or saved.
20. The rune mark's light follows the day: its tints are their night values after dark and 1.4 times those at noon, along the
    game's own curve for its sun (`MarkRules.LightGain`), written to the materials only when the gain has moved by a fiftieth.
    Added light is a fixed amount laid over the scene, so one value was either thin in the sun or bled into the game's bloom
    by night (the game's first frames, 2026-12-13).
21. Under the ring lies a dark band (strength 0.60, approved by the owner from the game's own pictures, 2026-12-13), drawn with
    the plain see-through sibling of the shader the runes glow with; where a game build has none, the band is left out and the
    ring is drawn without it. Where the ground under it is lit only by the day, the band darkens it under the runes (seen in
    final-look run 3's difference picture, an earlier build, before the light from below). On pale sunlit paving the pool of
    light under the ring brightens that ground instead, and the band does not show: measured on paving at noon, a median 2%
    darker inside the runes (client run 20261213-231206, check M44; the picture is evidence/2026-12-14/ml-run). Rewritten
    2026-12-14 at the owner's Approve on the band page: the look stays as he approved it.
22. `Rune Twirl`, each player's own setting, ON by default, switches the twirling ribbons of runes on or off. Off, the ring,
    the band, the pool and the rising glow stay (the owner's note on the final-look page, 2026-12-13: "make the runic spin
    config toggle on off"). Like every config name it stays English (9L rule 6); the README's settings table names it.
23. A glow rises up a marked person and LIGHTS them, in the mark's colour, on all three marks: motes of light rise off the ring
    at the feet past the head, and a coloured light falls on the body, clothes and face ("it needs to travel up the character like
    they are selected"; "the glow needs to cast against their bodies", 2026-12-13). Three ways to light them are built for his pick
    (a light that rises with the motes; a steady light from the ring below; both, softer); he PICKED the light from below, built
    as shown (strength 3.0, reach 3.0 m, on the side of the person each player sees). It casts no shadow and burns only for the
    marked people nearest the player (the twirl's eight); measured +0.165 ms a frame for 3 lights at 1080p.

## 8. Settings and multiplayer

1. Every gameplay setting is the server's and locked to admins, through one `ConfigSync` (`libs-Tools/ServerSync.cs`,
   compiled in, never a private copy); a player who joins takes the server's values while connected.
2. What stays on each machine: the bodies' look (`Meshy Bodies`, `Body Turn`), the marks (`Show Marks`, `Mark Size`,
   `Mark Distance`, `Rune Twirl`), where the store window was left (`Store X`, `Store Y`), the diagnostics and the hammer tool file.
3. The server's cfg is watched: an admin's edit is read at once and reaches every client.
4. The mod is REQUIRED on both sides, with 0.1.2 as the floor (rewritten 2026-12-14 at the owner's answer, "012 floor"):
   `ModRequired = true` and `MinimumRequiredVersion = "0.1.2"`, written out in `PeonsSync.cs` so a later version does not raise the
   floor unasked. ServerSync's version check refuses at the door a client without the mod and a client with 0.1.1 or older; a
   0.1.2 client is refused by a server without the mod (it works both ways). Until 0.1.2 the mod was not required, and a client
   without it got in and saw nobody, logged a warning for each townsperson near it, and froze the walkers it came to own.

## 9. Languages (new in 0.1.2)

1. Every word a player sees (hover text, speech bubbles, the store window, on-screen messages, the titles under a name) is in
   English and nine languages: German, French, Spanish, Brazilian Portuguese, Russian, Polish, Simplified Chinese, Korean, Japanese.
2. English is compiled into the DLL, so a missing file can never show a bare token.
3. A player or admin can fix a word, or add a language, with a file under `BepInEx/config/PeonsPeasants/Translations/<Language>/`;
   a broken file is a warning, never an error.
4. What stays English, on purpose: anything stored or sent (a person's name and title in the save, text on the wire), the
   console commands and what they print, the log, config names and descriptions, and the Infinity Hammer tool file.
5. The nine translations are machine translations until a native speaker has corrected them, and the store page says so.

## 10. The hard rules, and the one that does not apply to drawing a mark

- **Studio standards first:** met by this release as far as the checks in `DESIGN-CHECK.tsv` show. Two gaps in the BUILD were
  found and closed in 0.1.2: the same source now gives the same DLL (the git commit id is no longer written into it, so a test
  run's sha256 still names the file after a commit), and the package ships the PDB that matches its DLL, with no home-folder
  path in either (the fold refuses otherwise). Zip entries carry the time of the fold (the owner, 2026-12-13), so an updated
  install is never loaded under BepInEx's cached record of the old DLL.
- **libs-Tools first:** ServerSync and the gilt frame are compiled in from libs-Tools; every game reference comes from it.
- **Server authoritative:** seeding, placing, removing, shelves, prices and purses are decided by the server (sections 2 to 4).
  **This rule has nothing to decide about the DRAWING of a mark**, and that is the only part it does not reach: a mark is one
  player's own view of another mod's answer about that player. It changes nothing in the world and nothing another player sees
  or can do, so there is no claim for a server to check, and a server that tried would have to know every player's private
  state in another mod. Whatever stands behind a mark (a quest taken, a reward given) is the other mod's to decide on its
  own server side; Peons & Peasants draws and nothing else. Where a quest mod asks who the givers are and where they stand,
  the SERVER answers from its own table (section 12): a client only ever asks to talk to a giver.
- **ServerSync:** kept in full for the mod (section 8). The marks add three settings, all personal screen choices, which the
  rule itself leaves local.

## 12. Meeting a quest mod (new in 0.1.2)

The quest mod (QuestyMcTreasureface) has one public door, `QuestMod.QuestingQuestAPI`, and calls nobody (the owner,
2026-12-13). Peons & Peasants finds that door and plugs itself in (`Npcs/QuestLink.cs`); the contract it was written
against is the quest mod's `docs/QUESTINGQUEST-API.contract.txt`, ApiVersion 1.

1. With no quest mod installed nothing is registered, nothing is drawn and nothing is logged: the mod behaves as 0.1.1.
2. The door is found by the quest mod's plugin id and type name at each world start, never compiled against; an ApiVersion
   other than 1, or a member that is missing, gives one warning and the door is not used.
3. A half the quest mod says it does not do yet (`Has("givers")`, `Has("marks")` false) is treated as absent, with no log line.
4. On the server, the townsfolk of the world's table (the file's and the placed; not the routes file's generic extras) are
   registered as givers, once per process, as the contract's JSON (id, role, town, name, and the post's x, y, z), built once
   per change of the table.
5. `GiversChanged` is called once per world when the table is there, and after every place, change and remove.
6. Where a giver stands is answered from the server's own data: where they are only while that lies within their own roam
   radius of their home plus 3 m (one who walks the streets: inside their own town's bounds), otherwise their post; a road
   walker as it is. The quest server believes no live position more than 50 m from a post, so a road walker gives quests
   only near its post. No client's word about a place is used anywhere.
7. On a client the use key asks the quest mod first (after the shop's own Shift + use), then another mod's handler, then
   the shop, then the stock line. The hover shows the quest mod's line and its verb; a shopkeeper whose use key a quest has
   shows the store on Shift + use.
8. The quest mod's marks come in as one more mark source, on the same path as `AddMarkSource`; its `MarksChanged` has the
   people in range asked again on the next frame.
9. A call into the quest mod that throws is caught and said once; after five the giver half is asked no more this session.
   The townsperson carries on.
10. Nothing of this adds to the wire, a ZDO, a save or the settings. `MarkerFor`, `AddMarkSource`, `RemoveMarkSource` and
    `MarkersChanged` stay public for any other mod.

## 11. Traps

- **T1** A static field takes its default in the order the fields are written: `NoMarker` stands above `MarkerFor`, or the
  default would be null.
- **T2** `Shader.Find` sees only the always-included shaders in the player, and the always-included `Sprites/Default` draws
  NOTHING on a plain mesh in this game (Unity 6: it takes its colour and flip from a SpriteRenderer; seen 2026-12-13, the band
  under the ring was in the scene and in no picture). The band and the placeholder use `Legacy Shaders/Particles/Alpha Blended`,
  found among the game's loaded materials the way the glowing shader is.
- **T2b** The game runs with soft particles on, and every particle shader fades its alpha by the distance to whatever lies
  behind the pixel (libs-Tools RENDERING-AND-VEGETATION-SHADER-FACTS, sections 1 and 13). A picture lying 0.04 m over the
  ground is therefore all but gone seen from above: with the shader at its defaults the band darkened 0 of 72 points on the
  screen and the placeholder changed 9 of 72 (client run 20261213-171136). The band's and the placeholder's material set
  `_InvFade` to 100, which ends the fade within a centimetre. The glowing ring and pool keep the fade: their brightness was
  tuned with it, so they are brighter from far and low than from near and above. Even with the fade ended, the band does not
  show under the pool of light on pale sunlit paving (see 7.21; the owner kept that look, 2026-12-14).
- **T3** The ring is not a child of the person: it is placed from their position each frame, so a body's scale or turn never
  bends it, and it goes back to the pool when the person is destroyed.
- **T5** A ring that grew with the distance, or turned to face the camera, would stop being a thing on the ground: it does neither.
- **T4** `Localization.instance` builds a Localization when there is none, on a headless server too: the loader reads the
  private field instead.
