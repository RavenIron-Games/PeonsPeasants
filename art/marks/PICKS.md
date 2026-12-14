# The mark above a townsperson's head: what the owner chose (ASSET-001)

## Round 1, shapes: 2026-12-13

Page: https://claude.ai/artifact/BBVyNfgNKKyHHTkZozFGSb (9 plates: 3 forms x 3 takes). Read back from its `picks` collection
on 2026-12-13, by the lead session and again by this one: **0 picked, 2 to change, 0 rejected, 7 still open of 9.** In chat the
owner said "in". Nothing was picked, so no take of round 1 is kept in the project; both "change" takes went to round 2 as a redo.

| Take | File stem | Verdict | Saved | The owner's note, word for word |
|:--|:--|:--|:--|:--|
| 1B, the flat icon, plain signs | `mark-icon-s23` | change | 2026-12-13 11:16:40 | "this but better vfx, we have good runies everywhere but must stay relatable" |
| 2B, the small solid sign, solid things | `mark-sign-s23` | change | 2026-12-13 11:17:16 | "this but better" |

The other seven have no verdict (icon A and C, sign A and C, glow A, B and C) and are treated as not picked. The glow as a
form of its own is out; a glow may still serve the icon as an effect.

How the notes were read (the lead's reading, told to the owner so he can correct it; not his words): he likes both B designs
and wants each taken further. For the icon: stronger effects, with the studio's runes welcome as dressing, while a player must
still understand the three marks at a glance without knowing runes. For the sign: the same things, better made.

## Round 2, the redo: 2026-12-13

Page: https://claude.ai/artifact/Vpc9abtqkuVMy7WE4gTzkD (7 items: 2 subjects x 3 takes, and one question: ship one form, or
let the player choose). Subjects `mark-icon-b-v2` and `mark-sign-b-v2`, takes 11, 23, 37, made by `art/blender/mark_takes2.py`.

Read back from its `picks` collection on 2026-12-13, by the lead session and again by this one: **1 document saved of 7.
0 picked, 0 to change, 0 rejected; all 6 takes still open; the question has no answer chosen.** In chat the owner said
"yeah...answers are in...".

| Item | Key | Verdict | Saved | The owner's note, word for word |
|:--|:--|:--|:--|:--|
| The question (one form, or the player's choice) | `q-one-form-or-both` | none chosen | 2026-12-13 11:34:26 | "they both still suck" |

Nothing is picked, so no take of round 2 is kept in the project either. **No round 3 of this kind is drawn.** The lead's
reading (not the owner's words): the fault is not which symbol or how strong the effect; two rounds of script-modelled flat
shapes have not produced a mark he wants in his game, so the method changes. The lead is asking him which way to go.
Until he answers and approves a final look, 0.1.2 carries the code-made placeholder and ships no mark of its own design.

What stands whatever the mark ends up looking like: the drawing code (`Npcs/NpcMarks.cs`), the placeholder
(`Npcs/MarkVisuals.cs`), the surface for other mods and the three settings.

## The owner's new direction: 2026-12-13

Asked by the lead in the pop-up, after round 2. Relayed to this session by the lead, word for word:

1. "How should the next attempt be made?" He chose **"Mark the person, not the air"**. The option read: nothing floats
   overhead; the townsperson gets a light of their own: a lantern glow, a rune ring at their feet or a soft outline, one
   colour per state.
2. "What should the three marks say?" He typed: **"B & D with the cicle at there feet and the glow"**. B was "Objects:
   scroll, tick, hourglass ... kept, but properly drawn"; D was "Colour and light only: gold for an offer, green for a
   hand-in, grey for in progress".

What follows from it (the lead's reading and mine, not his words): each marked townsperson stands in a ring on the ground
and carries a glow, both in the mark's colour (gold an offer, green ready to hand in, grey in progress), and the mark's symbol
(a scroll, a tick, an hourglass), properly drawn, is part of the ring, so the meaning does not rest on colour alone. The
overhead icon and the floating sign are both dead, in the design and in the placeholder. The ring's art is drawn art in the
studio's own look, shown under the mod's own townsfolk, not primitives on mannequins.

## One more direction, typed to this session by the owner: 2026-12-13

**"think more runes vfx like WoV, Njord, etc"**

So the mark is made in the studio's own rune effect (the runes that rise from Njord's wake and stream from the Valkyrie's
wings: glyphs of light drawn in code, added to what is behind them, rising and fading from a pool), not drawn by a picture
model and not modelled from primitives. A batch for the picture model had been queued for a drawn ring
(`artgen-local\peonspeasants\`, batch `ring1`: 6 subjects x 3 seeds = 18 takes queued); it was stopped before a single take
was drawn (0 drawn of 18) and is not used.

## Round 3, the rune mark: 2026-12-13

Page: https://claude.ai/artifact/QDx1jC2eY5eLAuS41Xohf2 (3 items: one subject, `mark-runes`, takes 11, 23, 37).

Read back from its `picks` collection on 2026-12-13, by the lead session and again by this one: **1 saved of 3. 0 picked,
1 to change, 0 rejected, 2 still open.** In chat the owner said "pp done". The first yes to a direction.

| Take | File stem | Verdict | Saved | The owner's note, word for word |
|:--|:--|:--|:--|:--|
| B, the coil | `mark-runes-s23` | change | 2026-12-13 11:56:23 | "more of this, see the tortal portal twirl" |

A (quiet) and C (strong) have no verdict and are treated as not picked. "Change" is not a pick: no take of round 3 is kept
in the project; the coil goes to round 4, pushed toward TortalPortal's twirl
(`TortalPortal\VFX\TortalPortalRuneVFX.cs`, layer 5, read in full; that repository is not changed).

- The townsfolk are the mod's own bodies (`unity-project/Assets/PeonsPeasantsBodies`: commoner_f, smith_m, robe_m) in a frame
  of their own work loop. The runes are Njord's sixteen, read out of `Njord/VFX/NjordRuneTextureGenerator.cs` by
  `art/blender/rune_prep.py`; the scroll, the tick and the hourglass are drawn in the same two-pass hand.
- A, quiet: a ring of twelve glyphs at the feet (the mark's symbol at the four quarters), a pool of light, four runes rising.
  B, the coil: the ring, and two strands of runes winding up round the body. C, strong: two rings turning against each
  other, eight runes rising with the symbol among them, a ripple on "ready".
- Each plate: nine townsfolk at 3 m, 12 m and 28 m by day and by night, six cases (from the side on planks, from above on
  snow, three together with one walking, a 20 degree slope, a stair, tall grass at dusk), a strip of six moments, what a
  newcomer would take the three to mean, and the cost per marked person (about 6, 14 and 21 pooled sprites; no light).
- Made by `art/blender/mark_takes4.py` on the scenes of `mark_takes3.py`, plates by `mark_sheets3.py`.
- NOT ASSESSED: motion, and the game's own light, grass, fog and bloom. Nothing is built into the mod.

## Round 4, the rune twirl: 2026-12-13

Subject `mark-twirl`, takes 11, 23, 37, made by `art/blender/mark_takes5.py` (the coil as TortalPortal builds its twirl: a
head that runs round the person and drops a ribbon of glow with runes strung along it, weaving up and down, fading where
it was dropped). A: one ribbon, the whole ring. B: two ribbons, taller and faster. C: three ribbons, the ring pared back to
its circle and the four symbols, embers rising.

Page: https://claude.ai/artifact/BTxBLXcB4eez2rPbHsHd48 (3 items).

Read back from its `picks` collection on 2026-12-13, by the lead session and again by this one: **1 saved of 3. 1 picked,
0 to change, 0 rejected, 2 still open.** In chat the owner said "picked". **The design is approved** (art step 2: the shapes).

| Take | File stem | Verdict | Saved | Note | Kept in the project |
|:--|:--|:--|:--|:--|:--|
| B, two ribbons, taller and faster | `mark-twirl-s23` | **pick** | 2026-12-13 12:17:38 | none | `art/concepts/marks/mark-twirl-s23.png` and its record `mark-twirl-s23.json` |

A (one ribbon) and C (three ribbons) have no verdict: not picked, not kept. What the pick fixes: the ring at the feet, whole
(twelve glyphs, the scroll, tick or hourglass at its four quarters, a thin circle of light, a faint dark band under it), and
two heads chasing each other round the person, ankle to head (0.20 to 1.65 m), 0.47 m out, 2.8 radians a second, each
dropping a ribbon of glow (a blob every 0.10 m) with runes strung along it (every 0.20 m); gold, green or pale grey; ready
about half again as fast, in progress slower and dimmer; the twirl for the 8 nearest marked people, one ribbon fewer beyond 15 m.

**Next, art steps 3 and 4 in one for an effect that is made in code:** it is built in the mod (`Npcs/MarkLook.cs`,
`MarkTwirl.cs`, `MarkRuneTexture*.cs`, `MarkRuneMaterial.cs`) BEHIND A SWITCH that is off by default (`Rune Mark Preview`); the
magenta placeholder stays the default until the owner approves the FINAL LOOK from real game screenshots on a final-look page.
NOT ASSESSED: motion, and the game's own light, grass, fog and bloom. TortalPortal has no screenshots on this machine: its
twirl was read from its code. Nothing is built into the mod.

## Final look, round 1: the rune mark in the game, 2026-12-13

Page: https://claude.ai/artifact/AgLjMtf6EuSognDiFP1txw (10 cards), built by `art/marks/make_final_look.py` from client run
20261213-194457 on DLL b3f221a1 (real game screenshots, Rune Mark Preview switched on for them).

Read back from its `picks` collection on 2026-12-13 by the lead session, and again by this one: **10 saved of 10. 9 approved,
1 to change, 0 rejected, 0 still open.** The owner told the lead his verdicts were in.

| Card | What it asked | Verdict | Saved | Note (word for word) |
|:--|:--|:--|:--|:--|
| `look-day` | the mark by day as the game draws it | **approve** | 7:57:33 PM | none |
| `look-night` | the mark by night as the game draws it | **change** | 7:58:41 PM | "the glow. it needs to travel up the character like they are selected, make the runic spin config toggle on off," |
| `motion` | the twirl's pace and shape | **approve** | 7:58:45 PM | none |
| `day-gain` | brightness follows the daylight (x 1.4 at noon) | **approve** | 7:58:50 PM | none |
| `band` | raise the band from 0.42 to 0.60 | **approve** | 7:59:05 PM | none |
| `snow` | accept the mark on snow at noon as it is | **approve** | 7:59:16 PM | none |
| `distance` | found from 12 m by day and night, 28 m by night | **approve** | 7:59:24 PM | none |
| `crowd` | eight twirls at once, the rest ring only | **approve** | 7:59:57 PM | none |
| `ground` | the ring on a floor, a slope, in grass, walking | **approve** | 8:00:03 PM | none |
| `shopkeeper` | a marked shopkeeper still reads as one | **approve** | 8:00:12 PM | none |

How the note is read (the lead's reading, which this session shares): (1) a glow that travels up the person's body, the way a
selected unit is highlighted in a strategy game, rising from the ring at the feet and fading at the head, looping, in the
state's colour, on all three marks; (2) a setting that switches the twirling ribbons of runes on or off: a player's own look
choice, so a LOCAL setting, on by default, in ten languages. With it off the ring, the band, the pool and the rising glow remain.
Next: the band to 0.60; three takes of the rising glow and the twirl switched off, from the game, on a short redo page.

## Redo of "look-night": the rising glow, 2026-12-13

Page: https://claude.ai/artifact/1TGkz4pEDjb42cN7S7YTbx (4 cards), from client run 20261213-201136 on DLL ad36cff9.
Read back from its `picks` collection by the lead session and again by this one: **4 saved of 4. 0 picked, 1 to change,
2 rejected, 1 approved, 0 still open.** The owner told the lead his verdicts were in.

| Card | Verdict | Saved | Note (word for word) |
|:--|:--|:--|:--|
| `take-1-column` | **reject** | 8:16:25 PM | none |
| `take-2-climbing-band` | **reject** | 8:16:27 PM | none |
| `take-3-rising-motes` | **change** | 8:17:12 PM | "this is way..sort of..the glow needs to cast against their bodies" |
| `twirl-off` | **approve** | 8:17:29 PM | "runes off yes, other affects see above" |

How the note is read (the lead's reading, shared by this session): the rising motes are the direction, but the glow must LIGHT
the person: their body, clothes and face catch the mark's colour, rising from the ring at the feet with the motes. The column
and the climbing band are dropped. "Rune Twirl" is approved as built. Next: three ways to light the body (a point light that rises
with the motes; a steady light from the ring at the feet; both, softer), on a one-subject redo page.

## Second redo of "look-night": the glow on their bodies, 2026-12-13

Page: https://claude.ai/artifact/YN5Goqwu8FwnyUsBAEpDn8 (3 cards), from client run 20261213-202737 on DLL 138c6eb9.
Read back from its `picks` collection by the lead session and again by this one: **1 saved of 3. 1 picked, 0 to change,
0 rejected, 2 still open.** The owner said "PICKED!" in chat.

| Card | Verdict | Saved | Note |
|:--|:--|:--|:--|
| `way-2-light-from-below` | **pick** | 8:32:37 PM | none |

Ways 1 (the rising light) and 3 (both, softer) have no verdict: not used, removed from the mod. **The final look is settled:**
the approved rune mark (ring, band at 0.60, pool, twirl with its "Rune Twirl" switch, light that follows the day) plus the rising
motes and a steady light in the mark's colour from the ring below, on the side of the person each player sees, built exactly as shown
(strength 3.0, reach 3.0 m, the 8 nearest marked people). The page told him plainly that by day it washes pale clothes and paving out
white; he picked it with no note, so it is not retuned. The magenta placeholder and the "Rune Mark Preview" switch are deleted.

## The dark band on pale sunlit paving, 2026-12-14

Page: https://claude.ai/artifact/9jn341RdKY5Fi4tsQiMdw4 (1 card), from client run 20261213-231206 on DLL 5e1389d2 (check M44).
Read back from its `picks` collection by the lead session and again by this one: **1 saved of 1. 1 approved, 0 to change,
0 rejected, 0 open.**

| Card | Verdict | Saved | Note |
|:--|:--|:--|:--|
| `band-on-pale-paving` | **approve** | 12:29:27 AM | none |

The ask was: "On pale sunlit paving the dark band under the runes does not show; the pool of light brightens that ground instead.
Approve keeps the look you approved and the design is rewritten to say so." Approved: the look stays as built (band at 0.60 under an
additive pool), and DESIGN 7.21 and traps T2 and T2b now say what the band does, with run 231206's numbers (a median 2% darker inside
the runes on paving at noon) and its picture (evidence/2026-12-14/ml-run/M-band-from-above-noon.png). Phase M is not rerun.

## The store page's pictures 03 and 04, retaken after the store window's port, 2026-12-14

Page: https://claude.ai/artifact/7pFWVgRce82RPAgHGzAage (2 cards), from client run 20261213-225333 on DLL 5e1389d2 (phase R, 8/0/0).
Read back from its `picks` collection by the lead session and again by this one: **2 saved of 2. 2 approved, 0 to change,
0 retaken, 0 open.**

| Card | Verdict | Saved | Note |
|:--|:--|:--|:--|
| `03-the-store-in-german` | **approve** | 12:29:05 AM | none |
| `04-the-store` | **approve** | 12:29:09 AM | none |

Fitted to 960 x 540 (JPEG, no metadata) as screenshots/03-the-store-in-german.jpg and 04-the-store.jpg, recorded in
screenshots/shots.json with their hashes. Pictures 01 and 02 show no window and stay as approved on 2026-12-13.
