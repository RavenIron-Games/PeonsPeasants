<!-- README schema v3 -->
<!-- README schema v3.1 -->
<!-- README schema v4 -->
<!-- README schema v4.1 -->
# 🧑‍🌾 Peons & Peasants

![ᚹ PEONS & PEASANTS · TOWNSFOLK FOR VALHEIM](https://img.shields.io/badge/PEONS_%26_PEASANTS-TOWNSFOLK_FOR_VALHEIM-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDciIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)
![VERSION · 0.1.2](https://img.shields.io/badge/VERSION-0.1.2-8b1e1e?style=for-the-badge&labelColor=1b1b1b)
![SERVER + CLIENT · REQUIRED ON BOTH, 0.1.2+](https://img.shields.io/badge/SERVER_%2B_CLIENT-REQUIRED_ON_BOTH%2C_0.1.2%2B-1f4e79?style=for-the-badge&labelColor=1b1b1b)

| 🎭 **22** | 🪙 **38** | 🛒 **E** | 🔒 **Server** |
|:-:|:-:|:-:|:-:|
| bodies, carried inside the mod | trades keep their own shop | on a shopkeeper opens a store | owns the town, the shops and the prices |

> *The baker was up before the sun. The smith has been hammering since the cock crowed, the crier is three streets over shouting about a lost goat, and somewhere a hireling is checking the edge of a sword he has never once swung in anger. None of them know you are a hero. Most of them would like to sell you something.*

### Your towns get people. People who work, wander, talk, and keep shops.

Shopkeepers, guildmasters, criers, hirelings, nobles and travellers stand at their posts and go about their trades: sweeping, hammering, sawing, fishing, ringing a bell. They greet you, turn to look at you, walk the streets from one meeting place to another, and a few walk the roads between towns. Press **E** on a shopkeeper and a real store opens: their own trade's goods, a purse to buy yours, and a shelf that restocks every game day.

![Townsfolk at their posts on a paved town square by day, a cook at a table and a smith by a woodpile](https://raw.githubusercontent.com/RavenIron-Games/PeonsPeasants/v0.1.2/screenshots/01-a-town-with-people.jpg)

*The townsfolk at their posts: nobody here is a player.*

---

![ᛞ NEW IN 0.1.2 · A RING AT THEIR FEET](https://img.shields.io/badge/NEW_IN_0.1.2-A_RING_AT_THEIR_FEET-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAyVjEyTDkgMlYxMkwxIDIiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2JmODM4MyIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**A townsperson is marked when another mod has something for you there.** A quest mod, a bank or a guild can now say that this person has an offer for you, is ready for a hand-in, or has something of yours in progress, and Peons & Peasants marks them: a ring on the ground at their feet, which goes where they go. Nothing floats over a head. On its own the mod marks nobody: nothing changes until such a mod is installed.

![Three townsfolk side by side, each standing in a different ring on the ground](https://raw.githubusercontent.com/RavenIron-Games/PeonsPeasants/v0.1.2/screenshots/02-three-marks.jpg)

*The three marks: an offer, ready to hand in, and in progress.*

| You | It |
|---|---|
| **walk through town** | whoever has something for *you* stands in a ring, out to `Mark Distance` (30 m unless you change it) |
| **play with friends** | marks are personal: you see yours, they see theirs. Nothing about a mark is sent or saved. |
| **want them smaller, nearer or gone** | `Mark Size`, `Mark Distance` and `Show Marks` are your own settings, not the server's. Marks hide with the HUD. |
| **look closely** | the ring is runes of light with the mark's own sign at its four quarters (a scroll for an offer, a tick for ready, an hourglass for in progress), runes twirl round the person, and the mark's colour lights them from below |
| **want the runes still** | `Rune Twirl` off keeps the ring and the light and stops the twirling runes |

**The townsfolk speak ten languages.** Hover text, greetings and talk, the store window and the titles under a name follow your game language: English, German, French, Spanish, Portuguese (BR), Russian, Polish, Chinese, Korean or Japanese. The nine new ones are **machine translations** that no native speaker has checked yet; "Fix a word, or add your language" under Settings says how to correct one.

![The store window of a shopkeeper drawn in German, with wares on the left and the bag on the right](https://raw.githubusercontent.com/RavenIron-Games/PeonsPeasants/v0.1.2/screenshots/03-the-store-in-german.jpg)

*The same store, with the game set to German.*

**For mod makers,** `MarkerFor` is now read, and `MarkersChanged()`, `AddMarkSource` and `RemoveMarkSource` are new (see V). A mod written against the last version gets its marks with no change.

🔹 Required on both sides, 0.1.2 or later: a player on 0.1.1, or without the mod, is turned away at the door with a version message.

---

![ᚾ BEFORE YOU INSTALL · READ THIS](https://img.shields.io/badge/BEFORE_YOU_INSTALL-READ_THIS-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

| | If… | Then… |
|---|---|---|
| 🛑 | a player joins **without** Peons & Peasants, or with **0.1.1** or older | the server turns them away at the door with a version message. It goes on the server **and** in every player's game, 0.1.2 or later. |
| 🚪 | you put Peons & Peasants only in your **own** game | a server without it turns you away the same way: it must be on the server too. |
| 📜 | your world has **no NPC file** | nobody appears by themselves. Place people by hand (see III), or give the world a `peonspeasants-npcs.json` (see IV). |
| 🌍 | you add an NPC file to a world that has **already been saved** | it is not used: a world takes its NPC file only while it is new. People placed by hand work in any world. |
| 💾 | you are moving from another mod that ships the same townsfolk | this is a fresh start: its NPCs, shelves and keys are not read. The two cannot be loaded together. |
| 🔨 | you want the hammer tools | they need **Infinity Hammer** and **Server Devcommands** (devcommands on) on the admin's game, and live in its menu (Menu → Tools → `peons`), never in the normal build menu. Everything else works without them. |

---

![ᛖ I · THE TOWNSFOLK](https://img.shields.io/badge/I-THE_TOWNSFOLK-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDUgNUw5IDFWMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**Who they are and what they do.**

| They… | |
|---|---|
| **stand at their posts** | and rise and turn their heads to you when you come near |
| **greet you** | with a speech bubble when you come within `Greet Range`, and say farewell when you go |
| **talk** | press **E** for a line of their trade (a shopkeeper opens the store instead) |
| **work** | at their post they play their trade's work loop, tool in hand: hammer, saw, broom, hoe, rod, bell, sword; away from it they idle or walk |
| **move about** | a shopkeeper paces round the shop (and keeps under its roof), a wanderer roams the town inside its bounds |
| **walk the town** | a few per town follow the streets from meeting place to meeting place, resting a while at each |
| **walk the world** | a few walk the roads between the towns of their landmass, resting in each; the server moves them while nobody is near |
| **stop for you** | a moving NPC stands still while a player is close (`Stop For Players Metres`), and for a minute after you talk to it |
| **carry a mark** | a ring at their feet when another mod has something for you there: an offer, a hand-in, something in progress (yours alone; `Show Marks`) |

🎭 **22 bodies, carried inside the mod:** 8 kits (commoner, apron, robe, smith, tool, crier, hireling, noble), men and women, with alternate looks. 🧍 **From a file:** the world's own NPC file puts every townsperson at their post as the ground is first generated. 🔨 **By hand:** admins place, edit and remove people anywhere, with Infinity Hammer tools or a console command.

<details>
<summary>📖 <b>Read the saga</b> — how a townsperson is made</summary>

Every townsperson is a persistent object in the world's save, written key by key on the server: an id, a name, a title, a role, a town, a body and how they move. Every client builds the same person from those keys, so they look and act the same for everyone, after every restart.

The body is a clone of Haldor's or Hildir's, with the real body (one of 22, carried inside the DLL) worn over it. No Character, no AI, no rigidbody: they cannot be hit, cannot fall and cannot get lost. Whoever is nearest walks them, and everyone else sees them where that machine puts them.

Which of the two looks a kit gives a person is decided from their id, so the same person wears the same face on every machine. Their work follows their trade, not their look: a cook in an apron wipes the counter, a carpenter in the same apron saws.

</details>

---

![ᛈ II · THE SHOPS](https://img.shields.io/badge/II-THE_SHOPS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgMUw2IDRMOSAxTTMgMTNMNiAxMEw5IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Press E on a shopkeeper.** 38 trades sell their own goods and buy them back, server-checked, restocked every game day.

| | |
|---|---|
| 🧺 **Their own trade's goods** | the baker sells bread and the oven's dishes, the butcher raw meat, the smith nails and bars, the healer meads |
| 🪙 **They buy back** | their own trade's goods only, at half the price, from a purse of coins that refills each game day (`Vendor Purse`; its default is in the Ledger) |
| 🔄 **Restock** | the shelf and the purse refill at the first visit of each game day |
| 🎒 **Backpacks count** | goods and coins in a carried backpack (Backpacks mod) sell and pay like any others |
| ⚖️ **The server decides** | every price and every shelf is the server's; a deal is checked line by line before your bag changes |
| 🗺️ **By town** | a shop sells up to its town's tier (the vendor file's optional `towns` map); unnamed towns sell up to the Black Forest |

Click a ware to stage it (Shift = 5, Ctrl = 20, or type a count), click your own goods on the right to sell them, then **Confirm**. Escape, Tab, M or walking away closes the store.

![The store window of a cook in its gilt frame, wares and prices on the left, the player's goods on the right](https://raw.githubusercontent.com/RavenIron-Games/PeonsPeasants/v0.1.2/screenshots/04-the-store.jpg)

*A cook's store: their goods, their purse, your bag.*

<details>
<summary>🛠️ <b>The vendor table</b> — <code>peonspeasants-vendors.json</code> beside the DLL</summary>

| Key | |
|---|---|
| `roles` | a role name → the stock lists it sells (`"InnKeeper": ["Drinks", "Tavern", "Feasts"]`). A role not here keeps no shop. |
| `lists` | a list name → rows: `prefab`, `name`, `price` (coins), `stock` (after a restock), `tier` (`Unrestricted`, `Meadows` … `DeepNorth`) |
| `towns` | optional: a town id → the highest tier its shops sell (`"harbourtown": "Swamp"`). Ships empty. |
| `buyBack`, `restockGameDays`, `purse` | what a vendor pays for your goods (0.5 = half), how often it restocks, its purse in the table |

Edit freely: a prefab the game does not know is skipped. `tools/build_vendors.py` in the source rebuilds the table from your own pack's item catalogue.

</details>

---

![ᚱ III · PLACING PEOPLE](https://img.shields.io/badge/III-PLACING_PEOPLE-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDdMOCAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**Admins put people where they want them.** Every request goes to the server, which answers only admins (its `adminlist.txt`, or the host of the game). Only people placed by hand can be changed or removed; the NPC file's people are never touched.

| With Infinity Hammer | |
|---|---|
| **`Peon <role>`** | one place tool per role (`Peon Baker`, `Peon Town Crier` …), each showing what it sells. Aim, turn the ghost, place. |
| **`Peon remove`** | place on a person to name them; place on the same person again within 6 s to remove them |
| **`Peon edit`** | place on a person to see who they are, and the `pp_set` line to change them |

The tools are written to `BepInEx/config/infinity_tools_peonspeasants.yaml` when Infinity Hammer is installed (`Write Hammer Tools`). Delete its first line to take the file over by hand. A file you took over by hand under 0.1.0 still lists the tools under `hammer:`, which puts them in the normal hammer's build menu: change that first key to `peons:`. Infinity Hammer's own pipettes and hoe tools are kept. **Server Devcommands with devcommands on** is needed for Infinity Hammer's tools. **Where they are:** in the Infinity Hammer's menu, **Menu → Tools → `peons`** (or type `tool Peon Baker`). They never appear in the normal hammer's build menu. The commands they run are cheat commands, and the server refuses anyone who is not an admin.

| Without a hammer (console, F5) | |
|---|---|
| `pp_here <role> [name=] [female=0/1] [roam=]` | places a person where you stand, facing your way |
| `pp_list [radius \| all]` | the people placed by hand near you (50 m), or all of them, with their ids |
| `pp_set <id> name= role= female=0/1 body= roam=stand\|pace\|wander` | changes a placed person (`_` in a name is a space) |
| `pp_remove <id>` | removes a placed person at once |
| `pp_roles` | every role that can be placed, and what each sells |

<details>
<summary>📖 <b>Read the saga</b> — what a placed person is</summary>

A placed person joins the world's townsfolk exactly as the NPC file's do: they keep shop by their role, greet, work, pace or wander, and other mods see them. They get an id (`placed.1`, `placed.2` …), a name from the mod's own list of Norse and village names unless you give one, a sex at random unless you give one, the body of their role's kit, and the town whose bounds hold the spot (if any).

They are kept in the world's own folder as `peonspeasants-placed.json`. A person placed where the ground is already generated appears at once; elsewhere they appear when the ground is first visited. `roam=stand` keeps them still; `pace` keeps them about their post; `wander` lets them roam about 30 m.

</details>

---

![ᛜ IV · FOR WORLD MAKERS](https://img.shields.io/badge/IV-FOR_WORLD_MAKERS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxTDkgN0w1IDEzTDEgN1oiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**Two optional files per world.** They are read from the world's own save folder first, then from Better Worlds' world folder, Better Worlds' templates folder, and Better Continents' map folder (its `Directory` setting). A new world takes a copy of the NPC file into its save folder; an already-saved world never takes one.

<details>
<summary>🛠️ <b><code>peonspeasants-npcs.json</code></b> — who stands where</summary>

```json
{
  "format": 1,
  "landmass": "main",
  "era": "1",
  "towns": [ { "id": "harbourtown", "name": "Harbourtown", "npcs": 12, "zone": [[1200, -340, 60, 45]] } ],
  "npcs": [
    { "id": "harbourtown.baker", "role": "Baker", "town": "harbourtown", "name": "Aslak", "title": "the baker",
      "female": false, "family": "Food & farm", "body": "commoner_m",
      "x": 1210.5, "y": 2.0, "z": -332.0, "yaw": 90,
      "ground": "terrain", "lens": "", "move": "stand", "home": 0, "walk": 5 }
  ]
}
```

| Field | |
|---|---|
| `landmass`, `era` | free labels; the routes file must carry the same ones to be used |
| `towns[].zone` | the town's bounds: rectangles `[x, z, half x, half z]` in world metres. Roaming NPCs keep inside them. |
| `id` | unique and stable: a person is never seeded twice under one id |
| `role` | any word; the vendor table's role names keep shops |
| `family` | their talk: `Guildmaster`, `Metalwork`, `Textile & leather`, `Food & farm`, `Inn & tavern`, `Magic & medicine`, `Healer`, `Building, tools & sea`, `Money`, `Services`, `Townsperson`, `Townsfolk`, `Escort giver`, `Hireling` |
| `body` | a kit and sex: `commoner`, `apron`, `robe`, `smith`, `tool`, `crier`, `hireling`, `noble` + `_m` or `_f` |
| `ground` | `terrain` (the world's ground), `floor` (a floor at `y`) or `fixed` (exactly `y`) |
| `y` | metres above the water level (for `floor`, `fixed`, or any post with a `lens`) |
| `lens` | the town core the post is in, if any; empty for the countryside |
| `move`, `home`, `walk` | `stand` (paces its post) or `wander`; the home and walking ranges in range units (2 m inside a core, 15 m outside); the walking range wins when above 0 |

</details>

<details>
<summary>🛠️ <b><code>peonspeasants-routes.json</code></b> — the streets and roads they walk</summary>

```json
{
  "format": 1,
  "landmass": "main",
  "era": "1",
  "nodes": [ { "id": "harbourtown#0", "town": "harbourtown", "kind": "centre", "x": 1200, "z": -340 },
             { "id": "harbourtown#1", "town": "harbourtown", "kind": "meet", "x": 1260, "z": -320 } ],
  "edges": [ { "a": "harbourtown#0", "b": "harbourtown#1", "kind": "street", "pts": [1200, -340, 1230, -335, 1260, -320] } ],
  "walkers": [ { "id": "harbourtown.towncrier", "town": "harbourtown", "kind": "town", "role": "TownCrier" } ],
  "extras": [ { "id": "harbourtown.townsperson.1", "town": "harbourtown", "female": true, "x": 1260, "z": -320 } ]
}
```

| Field | |
|---|---|
| `nodes` | each town's centre (`kind: "centre"`, one per town) and meeting places |
| `edges` | `street` (inside a town) or `road` (between towns' centres), as polylines `[x, z, x, z …]` in world metres |
| `walkers` | NPCs of the NPC file that walk: `kind: "town"` (the town's streets) or `"world"` (the roads between the towns of their landmass) |
| `extras` | optional generic townsfolk added when `Add Townsfolk Wanderers` is on; they are named from the mod's own list |

</details>

---

![ᚨ V · FOR MOD MAKERS](https://img.shields.io/badge/V-FOR_MOD_MAKERS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgMUw4IDVNMyA1TDggOSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**`PeonsPeasants.PeonsNpcs`** — plug a quest giver, a bank or anything else into the townsfolk.

| Member | |
|---|---|
| `InteractHandler` | `Func<NpcRef, bool, bool>`: take the use key on an NPC (return true). Asked before the store on **E**, after it on **Shift + E** |
| `UseItemHandler` | an item used on an NPC (a hand-in) |
| `HoverExtra`, `UseVerb` | an extra hover line; the word after the use key (a shopkeeper whose **E** you take shows the store on **Shift + E**) |
| `MarkerFor` | `Func<string, int>`: the mark a person shows the local player, by id: 0 none, 1 an offer, 2 ready to hand in, 3 in progress. Asked twice a second for the people in range: keep it a lookup |
| `MarkersChanged()` | your answers changed: the marks are asked again on the next frame |
| `AddMarkSource`, `RemoveMarkSource` | one more source beside `MarkerFor`, so several mods can mark the townsfolk. Ready to hand in wins over an offer, an offer over in progress |
| `MarkNone`, `MarkOffer`, `MarkReady`, `MarkInProgress` | the four values, by name |
| `Interacted` | event: the player pressed the use key on an NPC |
| `All()`, `TryGet`, `TryGetZdo`, `TryGetPosition` | the server's townsfolk (file and placed), by id |
| `Near(point, range)` | the townsfolk this client has around a point |

A handler that throws is caught: the townsperson keeps working. A mark source that throws is reported once in the log and, after five errors, is asked no more that session.

---

![ᛃ THE LEDGER · WHAT THE DLL SHIPS WITH](https://img.shields.io/badge/THE_LEDGER-WHAT_THE_DLL_SHIPS_WITH-3d3d3d?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNCAyTDEgNUw0IDhNNiA2TDkgOUw2IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM5NDk0OTQiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Every default and range, read from the code at each build.** The page cannot drift from the DLL.

| Section | Setting | Default | Range |
|---|---|---|---|
| NPCs | `Seed Town NPCs` | **on** |  |
| NPCs | `Greet Range` | **4 m** | 1 to 12 |
| NPCs | `Move About` | **on** |  |
| NPCs | `Shopkeeper Roam Metres` | **6 m** | 1 to 20 |
| NPCs | `Wanderer Roam Metres` | **40 m** | 5 to 100 |
| NPCs | `Stop For Players Metres` | **4 m** | 1.5 to 12 |
| NPCs | `Stop For Players Seconds` | **12 s** | 1 to 600 |
| Vendors | `Town Vendors` | **on** |  |
| Vendors | `Vendor Price Scale` | **1** | 0.1 to 10 |
| Vendors | `Vendor Purse` | **1000 coins** | 0 to 1000000 |

**The vendor table's own defaults** (`peonspeasants-vendors.json`): a vendor pays back **50%** of a price, restocks every **1** game day, and keeps a purse of **1,000** coins.

<details>
<summary>📜 <b>The whole ledger</b> — all 26 settings: 15 the server's, 11 yours</summary>

🔒 **The server's**

| Section | Setting | Default | Range |
|---|---|---|---|
| NPCs | `Seed Town NPCs` | **on** |  |
| NPCs | `Greet Range` | **4 m** | 1 to 12 |
| NPCs | `Snap To Floor` | **on** |  |
| Vendors | `Town Vendors` | **on** |  |
| Vendors | `Vendor Price Scale` | **1** | 0.1 to 10 |
| Vendors | `Vendor Purse` | **1000 coins** | 0 to 1000000 |
| NPCs | `Move About` | **on** |  |
| NPCs | `Shopkeeper Roam Metres` | **6 m** | 1 to 20 |
| NPCs | `Wanderer Roam Metres` | **40 m** | 5 to 100 |
| NPCs | `Town Wanderers` | **on** |  |
| NPCs | `Add Townsfolk Wanderers` | **off** |  |
| NPCs | `World Walkers` | **on** |  |
| NPCs | `Walker Pace Metres Per Second` | **2 m/s** | 0.5 to 20 |
| NPCs | `Stop For Players Metres` | **4 m** | 1.5 to 12 |
| NPCs | `Stop For Players Seconds` | **12 s** | 1 to 600 |

🖥️ **Yours alone**

| Section | Setting | Default | Range |
|---|---|---|---|
| NPCs | `Meshy Bodies` | **on** |  |
| NPCs | `Body Turn` | **0 °** | -180 to 180 |
| NPCs | `NPC Diagnostics` | **on** |  |
| NPCs | `Write Hammer Tools` | **on** |  |
| NPCs | `Show Marks` | **on** |  |
| NPCs | `Mark Size` | **1** | 0.5 to 2 |
| NPCs | `Mark Distance` | **30 m** | 5 to 60 |
| NPCs | `Rune Twirl` | **on** |  |
| Vendors | `Vendor Diagnostics` | **on** |  |
| Windows | `Store X` | **-1** |  |
| Windows | `Store Y` | **-1** |  |

</details>

---

![ᚷ MULTIPLAYER · THE SERVER KEEPS THE TOWN](https://img.shields.io/badge/MULTIPLAYER-THE_SERVER_KEEPS_THE_TOWN-1f4e79?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzOWRiNSIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

| On the dedicated server | In every player's game | Single player / hosting |
|---|---|---|
| the NPC file, seeding, the walkers' roads, placed people, the shops' shelves and purses | the bodies, the walking, the talking, the store window | all of it |

> ⚠️ **Settings are the server's.** A player who joins takes the server's settings while connected (ServerSync), locked to admins. Only the body look, the marks, the diagnostics and the hammer tool file stay on each machine.

---

![ᛗ COMPATIBILITY · PLAYS WELL WITH OTHERS](https://img.shields.io/badge/COMPATIBILITY-PLAYS_WELL_WITH_OTHERS-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

| Mod | |
|---|---|
| **Better Worlds / Better Continents** | Optional. Their map folders are where a world's NPC and routes files are looked for. |
| **Infinity Hammer + Server Devcommands** | Optional. The `Peon` tools for placing people (admins). |
| **QuestyMcTreasureface** | Optional. With it the townsfolk give quests: the use key asks it first (a shopkeeper's store stays on **Shift + E**), and its marks are the rings at their feet. A person who walks the roads between towns gives quests only near their post. |
| **Backpacks** | Optional. Shopkeepers reach into carried backpacks. |
| **Wonderland** | The vendor table's tiers use the same progression names. |
| ⛔ **Mods that ship these same townsfolk** | Cannot be loaded together: the people would be doubled. |

---

![ᛚ SETTINGS · SERVER CONFIG](https://img.shields.io/badge/SETTINGS-SERVER_CONFIG-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

All safe to leave alone. `BepInEx/config/wubarrk.peonspeasants.cfg`. Every default and range is in the Ledger above.

<details>
<summary>🔒 <b>Server</b> — set on the dedicated server, synced to every player</summary>

| Section | Setting | What it does |
|---|---|---|
| 1 NPCs | `Seed Town NPCs` | put the NPC file's people into the world as the ground is generated |
| 1 NPCs | `Greet Range` | how near you come before they greet you |
| 1 NPCs | `Snap To Floor` | settle each NPC on the floor under it once a second |
| 1 NPCs | `Move About` | shopkeepers pace and wanderers roam (off: everyone stands) |
| 1 NPCs | `Shopkeeper Roam Metres`, `Wanderer Roam Metres` | how far they go from their posts |
| 1 NPCs | `Town Wanderers`, `World Walkers` | the street walkers and the road walkers |
| 1 NPCs | `Add Townsfolk Wanderers` | add the routes file's generic townsfolk |
| 1 NPCs | `Walker Pace Metres Per Second` | how fast the server moves a world walker nobody is near |
| 1 NPCs | `Stop For Players Metres`, `Stop For Players Seconds` | when a moving NPC stops for you, and for how long |
| 2 Vendors | `Town Vendors` | the shops open (off: they only talk) |
| 2 Vendors | `Vendor Price Scale` | every price times this |
| 2 Vendors | `Vendor Purse` | the coins each vendor has to buy your goods each day |

</details>

<details>
<summary>🖥️ <b>Local to your game</b></summary>

| Section | Setting | What it does |
|---|---|---|
| 1 NPCs | `Meshy Bodies` | wear the 22 bodies (off: the placeholder bodies) |
| 1 NPCs | `Body Turn` | an extra turn of the bodies, in degrees |
| 1 NPCs | `Show Marks` | mark the townsfolk another mod has something for you with (a ring at their feet) |
| 1 NPCs | `Mark Size` | how large the ring is drawn |
| 1 NPCs | `Mark Distance` | how far away a mark is drawn |
| 1 NPCs | `Rune Twirl` | the runes twirling round a marked townsperson (off: the ring and the rising glow stay) |
| 1 NPCs | `NPC Diagnostics` | log seeding and the first NPCs that wake |
| 1 NPCs | `Write Hammer Tools` | keep the Infinity Hammer tool file |
| 2 Vendors | `Vendor Diagnostics` | log stores and deals |
| 3 Windows | `Store X` | where you left the store window, across (-1: centred) |
| 3 Windows | `Store Y` | where you left the store window, down (-1: centred) |

</details>

<details>
<summary>🌍 <b>Fix a word, or add your language</b></summary>

Peons & Peasants writes `BepInEx/config/PeonsPeasants/Translations/TEMPLATE-English.json` on first start. Copy the lines you want into `BepInEx/config/PeonsPeasants/Translations/<Language>/anything.json` (the language as the game names it: `German`, `French`, `Spanish`, `Portuguese_Brazilian`, `Russian`, `Polish`, `Chinese`, `Korean`, `Japanese`, or any other the game has) and change the words. A broken file is skipped with a warning, and any word a language lacks stays English.

**What stays English:** setting names and descriptions, the console commands and what they print, the log, and the Infinity Hammer tool names. A townsperson's own name is never translated, and a title a world maker wrote into their own NPC file is shown as written.

</details>

---

![ᛟ CREDITS · THANK YOU](https://img.shields.io/badge/CREDITS-THANK_YOU-1b1b1b?style=for-the-badge&labelColor=c9a227&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiMxYjFiMWIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Needs:** [BepInExPack Valheim](https://valheim.thunderstore.io/package/denikson/BepInExPack_Valheim/) · [JsonDotNET](https://valheim.thunderstore.io/package/ValheimModding/JsonDotNET/)

- **Wu'barrk**: design, the townsfolk, their shops and their bodies.
- **Support Raven Iron.** Every Raven Iron mod is free, and stays free: all of it, always. Nothing is held back for patrons, and nothing ever will be. To help cover server hosting and test hardware: the [website](https://ravenirongames.com/) · [Patreon](https://www.patreon.com/cw/RavenIronGames) · [Discord](https://discord.gg/AGKDEurAVa), a channel per mod and where the testing happens.

*A Raven Iron mod.* **License:** MIT. Use it, fork it, repackage it, ship it in a modpack; keep the copyright notice with it. The full text is in `LICENSE.md`.

<details>
<summary>ᛟ <b>The runes on this page</b> — every banner is sealed with one</summary>

| Rune | Means | Seals |
|---|---|---|
| ![ᚹ Wunjo](https://img.shields.io/badge/-WUNJO-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDciIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | joy, fellowship | the name: joy, fellowship, a town of people |
| ![ᛞ Dagaz](https://img.shields.io/badge/-DAGAZ-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAyVjEyTDkgMlYxMkwxIDIiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2JmODM4MyIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | dawn, a new day | what is new |
| ![ᚾ Nauthiz](https://img.shields.io/badge/-NAUTHIZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | need, what must be | what you need to know first |
| ![ᛖ Ehwaz](https://img.shields.io/badge/-EHWAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDUgNUw5IDFWMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the horse, movement | the townsfolk, who move about |
| ![ᛈ Perthro](https://img.shields.io/badge/-PERTHRO-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgMUw2IDRMOSAxTTMgMTNMNiAxMEw5IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the lot cup, chance | the shops, a trade by lot |
| ![ᚱ Raidho](https://img.shields.io/badge/-RAIDHO-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNEwzIDdMOCAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the ride, the road | placing people |
| ![ᛜ Ingwaz](https://img.shields.io/badge/-INGWAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxTDkgN0w1IDEzTDEgN1oiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the seed, a thing complete | the world files |
| ![ᚨ Ansuz](https://img.shields.io/badge/-ANSUZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgMUw4IDVNMyA1TDggOSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | Odin's word, a message | the API for other mods |
| ![ᛃ Jera](https://img.shields.io/badge/-JERA-3d3d3d?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNCAyTDEgNUw0IDhNNiA2TDkgOUw2IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM5NDk0OTQiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the harvest, the year's reckoning | the ledger of defaults |
| ![ᚷ Gebo](https://img.shields.io/badge/-GEBO-1f4e79?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzOWRiNSIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the gift, give and take | multiplayer |
| ![ᛗ Mannaz](https://img.shields.io/badge/-MANNAZ-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | humankind, the folk | other mods |
| ![ᛚ Laguz](https://img.shields.io/badge/-LAGUZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | water, the flow | the settings |
| ![ᛟ Othala](https://img.shields.io/badge/-OTHALA-1b1b1b?style=for-the-badge&labelColor=c9a227&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiMxYjFiMWIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the homestead, heritage | the credits |

</details>
