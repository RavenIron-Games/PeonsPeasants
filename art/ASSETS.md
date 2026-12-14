# Peons & Peasants: art assets

One numbered card per asset, across the project (the `art-pipeline` skill, step 0). The 22 bodies, the saw, the broom and the
bell in `Bundles/peonspeasants-bodies.bundle` were made and approved before these cards existed and are not carded here.

## ASSET-001 The mark above a townsperson's head          status: final approved (2026-12-13: the final-look page and its two redo pages; art/marks/PICKS.md)

- **What it is / where it is seen:** a small sign over the head of a townsperson for whom another mod has something for the
  player who is looking: an offer, something ready to hand in, something in progress. Seen from 2 m (talking to them) to
  30 m (across a square; the `Mark Distance` setting, 5 to 60 m), by day, at night, in mist and rain, over 22 different
  bodies. Each player sees their own marks.
- **Reference:** none drawn. The need is written in the quest mod's note "The mark above a quest giver's head: what it has
  to say" (2026-12-13) and in `DESIGN.md` section 7. Peons & Peasants does not know about quests: three marks, no words.
- **Size:** fits a square of 0.34 m (`MarkRules.BaseSide`) at size 1; its lowest edge is 2.08 m over the feet
  (`MarkRules.BottomHeight`), clear of a 1.8 m head and a hat. Past 12 m the code grows it with the distance, up to 2.5 times,
  so it stays about 24 px wide at 1920 x 1080 (measured in the round 1 frames: 24 to 33 px at 12 m and 28 m, 97 to 120 px at 3 m).
- **Budget:** a flat icon: 2 triangles and one texture of at most 128 px a side per mark (or one 3-cell strip). A solid sign:
  at most 600 triangles a mark, one material, no texture over 256 px. A glow: at most 3 quads or one small particle system a
  mark, no real light past 10 m. Up to about 20 marks can show at once in a busy town.
- **Attach / origin:** the centre of its square, +Y up; placed by code over the person's feet each frame (`NpcMarks.Place`),
  never parented to a bone. No collider, no shadow for an icon or a glow.
- **Look:** NOT DECIDED. Round 1 asks the owner to choose the form (a flat icon, a small solid sign or a glow) and a take.
  Whatever is chosen must tell the three marks apart without relying on colour alone, and must read at 24 px.
- **Three marks, in this order of strength** (when two mods disagree the stronger shows): ready to hand in, an offer, in progress.
- **Owner's words:** on the quest mod's review page, to "who draws the mark", he chose the answer `peons-draws`: "Peons &
  Peasants draws it, in a small new release of that mod (0.1.2), so every mod that plugs in gets marks. Cost: the art, and
  that repo is changed and published again." (relayed by the lead session, 2026-12-13; read from that page's database by the lead)
- **Round 1 (2026-12-13), shapes:** 3 forms x 3 takes (11, 23, 37) = 9 plates, modelled by script
  (`art/blender/mark_takes.py`, plates by `art/blender/mark_sheets.py`; Blender 5.3.0, EEVEE, flat colours). Each plate: a day
  frame and a night frame at 1920 x 1080 and the game's 65 degree view, nine 1.8 m figures at 3 m, 12 m and 28 m, the six far
  marks enlarged 3.5 times. Review page: https://claude.ai/artifact/BBVyNfgNKKyHHTkZozFGSb (verdicts in its `picks` collection).
  - Measured, triangles per mark as modelled (offer / ready / in progress):
    icon A rune disc 180 / 180 / 182; icon B plain signs 18 / 96 / 8; icon C shapes only 4 / 2 / 256;
    sign A carved plaque 1,348 / 1,348 / 1,372; sign B solid things 300 / 1,176 / 388; sign C cut gems 8 / 18 / 96;
    glow A wisp 1,584 each; glow B halo ring 3,456 / 3,456 / 8,184; glow C beam 180 each.
    A flat icon ships as 2 triangles and a picture whatever its preview count; sign A and B are over the 600 budget as
    modelled and would be cut down before step 3; the glows' shells are preview stand-ins for a soft picture.
  - What I would still change: sign B's scroll reads poorly from the side; a solid sign needs its own light to be seen at
    night away from a fire; a glow needs a second cue besides colour.
  - NOT ASSESSED: how any of them looks under the game's own light, fog and bloom (Blender's light is an approximation).
- **After review (2026-12-13), round 1:** 0 picked, 2 to change, 0 rejected, 7 still open of 9. Icon B: "this but better vfx,
  we have good runies everywhere but must stay relatable". Sign B: "this but better". The full record is `art/marks/PICKS.md`.
- **Round 2 (2026-12-13), the redo of the two B takes:** `mark-icon-b-v2` and `mark-sign-b-v2`, three takes each
  (`art/blender/mark_takes2.py`): the same scroll, tick and hourglass, redrawn; what varies is how the meaning is carried (the
  symbol alone, in a runic ring, with a rune beside it) and how strong the effect is. Each plate adds a strip of six moments
  of one cycle with nothing named, and what a newcomer would take the three to mean. One question card: ship one form, or let
  the player choose. Review page: https://claude.ai/artifact/Vpc9abtqkuVMy7WE4gTzkD (7 items).
  - Measured, triangles per mark as modelled (offer / ready / in progress): icon A 298 / 260 / 182; icon B 606 / 696 / 490;
    icon C 403 / 361 / 277; sign A 860 / 1,400 / 540; sign B 1,808 / 2,140 / 1,832; sign C 1,940 / 2,480 / 1,620.
    Every solid sign but one mark is over the 600 budget as modelled and would be cut down before step 3.
  - What I would still change: the tick can be read as "finished, nothing more here"; sign A is edge-on for part of every
    turn; the runes cannot be read past 12 m (dressing only).
  - NOT ASSESSED: motion (a strip of stills is not motion), and the game's own light, fog and bloom.
- **After review (2026-12-13), round 2:** 1 saved of 7: no take has a verdict, and on the question card, with no answer
  chosen: "they both still suck". No round 3 of this kind. The next round starts from the studio's own look (the list of
  what exists and where is in the sessions' shared notes, `W7-peons-STUDIO-RUNE-ART-INVENTORY.md`), in whatever method he chooses.
- **The owner's direction (2026-12-13):** "Mark the person, not the air"; "B & D with the cicle at there feet and the glow";
  "think more runes vfx like WoV, Njord, etc". Nothing floats over a head. What the card said above about a square over the
  head (0.34 m, 2.08 m up, growing with the distance) is dead: the mark is a ring of 1.2 m on the ground (`MarkRules.RingRadius`
  0.60, lifted 0.04) and runes rising round the body, as pooled sprites; budget: at most about 20 sprites a marked person, no
  light, one shared pool.
- **Round 3 (2026-12-13), the rune mark:** three takes on the mod's own bodies with Njord's own runes
  (https://claude.ai/artifact/QDx1jC2eY5eLAuS41Xohf2, 3 items). Record in `art/marks/PICKS.md`.
- **After review (2026-12-13), round 3:** 1 saved of 3: take B, the coil, to change: "more of this, see the tortal portal
  twirl". The first yes to a direction.
- **Round 4 (2026-12-13), the rune twirl:** the coil built as TortalPortal builds its twirl (a head that drops a ribbon of
  glow with runes strung along it), three takes: one, two, three ribbons
  (https://claude.ai/artifact/BTxBLXcB4eez2rPbHsHd48, 3 items). Budget as shown: 2 or 3 particle systems a marked person
  (10 + 10, 26 + 26 or 45 + 45 particles alive, 8 embers in the fullest), the twirl for the 8 marked people nearest the
  player, one ribbon fewer beyond 15 m, the ring alone for the rest.
- **After review (2026-12-13), round 4:** 1 saved of 3: take B, two ribbons, PICKED, no note. Kept: `art/concepts/marks/mark-twirl-s23.png`.
  Built in the mod behind `Rune Mark Preview` (off by default) for the final-look page; measured in the game there, not estimated.
- **In the game until step 4 is approved:** a placeholder made in code (`Npcs/MarkVisuals.cs`): a plain flat ring of magenta
  and black blocks with the mark's number at its quarters, no glow. Nothing is baked into a bundle.
- After the first frames in the game (2026-12-13, client runs 20261213-144003 and -150910, tuning phase B; never shown to the owner):
  the twirl was right by night and thin by day; the ring was a hair line; the pool of light and the dark band did not show at all
  (the band's shader drew nothing on a mesh). Changed in `Npcs/MarkLook.cs`: ring 0.85 -> 1.55, pool 0.32 -> 0.65, band 0.42 -> 0.60
  on a shader that draws, runes and glow kept; and every tint now follows the day (x 1.4 at noon, x 1 by night). The final look
  with these values has NOT been seen yet: the final-look run takes its pictures.
- After the final-look run's first try (2026-12-13, client run 20261213-171136; never shown to the owner): ring, runes, twirl and
  pool read as meant on paving by day and by night; the band still did not draw, and neither did the placeholder ring (pixel
  checks F11 and F12 failed); on snow at noon the mark is almost invisible. Cause of the missing band: the game's soft-particle
  fade (DESIGN.md T2b), not the shader and not its darkness. Changed: the band's and the placeholder's material no longer fade
  (`MarkRuneMaterial.FlatInvFade`), and the band is back at the picked plate's 0.42. How dark the band should be is a look
  choice: the next run takes it at several strengths on paving and on snow.
- Final look APPROVED (2026-12-13, art step 4): the final-look page (9 approved, the night card sent back), its first redo (the column
  and the climbing band rejected, the rising motes sent back: "the glow needs to cast against their bodies"; "Rune Twirl" off approved)
  and its second redo (way 2, the light from below, PICKED). Built as shown: band 0.60, light from below 3.0 at 3.0 m, the 8 nearest.
  The placeholder and the "Rune Mark Preview" switch are deleted. art/marks/PICKS.md has every verdict.
