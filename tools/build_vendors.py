#!/usr/bin/env python3
"""Build Peons & Peasants' vendor stock table (peonspeasants-vendors.json) from the game's own item catalogue.

Each vendor sells only its own trade's goods: the baker flour, breads and the oven's dishes, the butcher raw meat, and so on. Each trade (a role
name, as the world's NPC file has them) gets the goods its station makes, read from the modpack itself, so a mod that adds an oven dish puts it in
the baker's stock on the next build:

  python3 tools/build_vendors.py ITEMS.json TIERS.json [--npcs NPCS.json] [--towns TOWNS.json] [--out FILE] [--md FILE]

ITEMS.json  the pack's item catalogue: every item, recipe, conversion, creature drop and pickable (as a catalogue dump of the pack writes it)
TIERS.json  Wonderland's progression table (BepInEx/config/Wonderland/progression_tiers.json): the tier each item is gated at, so a shop never
            sells past the world's progress
NPCS.json   optional: a world's peonspeasants-npcs.json, only to count how many NPCs of each role the shops serve in the printed summary
TOWNS.json  optional: {"<town id>": "<tier>", ...}, the highest tier each town's shops sell (towns not named sell up to BlackForest);
            without it the table's "towns" map is empty
--out       where to write the table (default: HexiumDist/plugins/peonspeasants-vendors.json beside this folder)

Prices are coins. They start from a set of anchor prices (based on Haldor's values, e.g. Ruby 20, Iron 25), then a crafted item costs its
ingredients plus a quarter, a cooked one its raw input plus a third, a fermented one its base split over the drinks it makes. A vendor buys back
its own trade's goods at half price.
"""
import argparse
import collections
import json
import math
import os
import re
import sys

TIERS = ["Meadows", "BlackForest", "Swamp", "Mountain", "Plains", "Mistlands", "Ashlands", "DeepNorth"]

# the anchor prices every other price is built on
ANCHORS = {
    "Bronze": 15, "Iron": 25, "Silver": 40, "BlackMetal": 60, "FlametalNew": 110, "Flametal": 110, "Eitr": 45, "BlackCore": 300,
    "ArrowIron": 2, "ArrowFrost": 3, "BoltIron": 3, "MeadHealthMinor": 12, "MeadStaminaMinor": 12, "MeadTasty": 10, "Honey": 2,
    "Wood": 1, "RoundLog": 3, "FineWood": 3, "ElderBark": 3, "Blackwood": 4, "YggdrasilWood": 5, "Resin": 1, "Coal": 1, "Stone": 1,
    "Flint": 1, "Feathers": 3, "LeatherScraps": 3, "DeerHide": 3, "TrollHide": 6, "WolfPelt": 6, "LoxPelt": 8, "ScaleHide": 6,
    "AskHide": 10, "BjornHide": 10, "Flax": 3, "LinenThread": 10, "Barley": 3, "JuteRed": 6, "JuteBlue": 8, "WolfHairBundle": 4,
    "CopperOre": 5, "TinOre": 5, "IronScrap": 22, "SilverOre": 36, "BlackMetalScrap": 50, "FlametalOreNew": 90, "FlametalOre": 90,
    "Guck": 4, "Bloodbag": 3, "Entrails": 3, "Ooze": 3, "Chain": 12, "Chitin": 5, "Obsidian": 4, "Crystal": 8, "FreezeGland": 4,
    "Needle": 6, "SurtlingCore": 15, "Sap": 6, "Softtissue": 8, "Carapace": 10, "WitheredBone": 8,
    "Copper": 9, "Tin": 9, "Coins": 1,
    # a fishing rod is a bronze-age tool; bait sells by the handful
    "FishingRod": 100, "FishingBait": 1, "BarberKit": 100,
}

# the biome each vanilla creature lives in (its raw drops are priced by it); bosses are left out (their drops are never sold)
CREATURE_TIER = {
    "Boar": 0, "Deer": 0, "Neck": 0, "Greyling": 0, "Crow": 0, "Seagal": 0,
    "Greydwarf": 1, "Greydwarf_Elite": 1, "Greydwarf_Shaman": 1, "Troll": 1, "Skeleton": 1, "Skeleton_Poison": 1, "Ghost": 1, "Bjorn": 1,
    "Draugr": 2, "Draugr_Elite": 2, "Draugr_Ranged": 2, "Blob": 2, "BlobElite": 2, "Leech": 2, "Surtling": 2, "Wraith": 2,
    "Abomination": 2, "Serpent": 2,
    "Wolf": 3, "Fenring": 3, "Fenring_Cultist": 3, "StoneGolem": 3, "Hatchling": 3, "Ulv": 3, "Bat": 3,
    "Goblin": 4, "GoblinArcher": 4, "GoblinBrute": 4, "GoblinShaman": 4, "Lox": 4, "Deathsquito": 4, "BlobTar": 4, "Unbjorn": 4, "Hen": 4, "Chicken": 4,
    "Seeker": 5, "SeekerBrute": 5, "SeekerBrood": 5, "Tick": 5, "Gjall": 5, "Hare": 5, "Dverger": 5, "DvergerMage": 5,
    "Asksvin": 6, "Volture": 6, "Charred_Melee": 6, "Charred_Archer": 6, "Charred_Mage": 6, "Morgen": 6, "FallenValkyrie": 6,
    "BonemawSerpent": 6, "BlobLava": 6,
}
BOSSES = {"Eikthyr", "gd_king", "Bonemass", "Dragon", "GoblinKing", "SeekerQueen", "Fader", "BonemawSerpent_Boss"}

# what a raw item without an anchor costs, by its biome
RAW_MATERIAL = [2, 3, 5, 8, 12, 18, 26, 36]
RAW_MEAT = [2, 3, 4, 6, 8, 10, 14, 18]
FISH_TIER = {"Fish1": 0, "Fish2": 1, "Fish5": 2, "Fish3": 2, "Fish12": 3, "Fish4_cave": 3, "Fish6": 4, "Fish7": 4, "Fish8": 4, "Fish9": 5,
             "Fish11": 6, "Fish10": 7, "FishAnglerRaw": 5, "FishRaw": 1}
FISH_PRICE = [6, 8, 10, 12, 16, 20, 26, 32]
NAMED_TIER = {  # raw goods with no creature source: ores, woods, plants
    "Raspberry": 0, "Mushroom": 0, "Dandelion": 0, "Blueberries": 1, "Carrot": 1, "CarrotSeeds": 1, "Thistle": 1, "MushroomYellow": 1,
    "Turnip": 2, "TurnipSeeds": 2, "Onion": 3, "OnionSeeds": 3, "Cloudberry": 4, "MushroomBlue": 4, "MushroomJotunPuffs": 5,
    "MushroomMagecap": 5, "Vineberry": 6, "VineberrySeeds": 6, "Fiddleheadfern": 6, "MushroomSmokePuff": 6, "Amber": 1, "AmberPearl": 2,
    "Ruby": 2, "SilverNecklace": 2, "BeechSeeds": 0, "BirchSeeds": 4, "FirCone": 1, "PineCone": 1, "Acorn": 4, "QueenBee": 1,
    "GoldOre": 7, "Frostwood": 7, "GemstoneBlue": 6, "GemstoneGreen": 6, "GemstoneRed": 6, "Thunderstone": 4,
    "ChickenEgg": 4, "AsksvinEgg": 6, "VoltureEgg": 6,
}

# raw goods a player gathers without a recipe, a creature drop or a pickable the catalogue records: mining, chopping, fishing, beehives,
# trees' seeds, nests and chests. Anything else with no way to make it is a creature's own gear or a mod's display copy, never sold.
RAW_OBTAINABLE = {"Wood", "FineWood", "RoundLog", "ElderBark", "YggdrasilWood", "Blackwood", "Frostwood", "Stone", "Flint", "Resin", "CopperOre",
                  "TinOre", "IronScrap", "SilverOre", "BlackMetalScrap", "FlametalOre", "FlametalOreNew", "GoldOre", "Obsidian", "Crystal", "Honey",
                  "QueenBee", "BeechSeeds", "BirchSeeds", "FirCone", "PineCone", "Acorn", "Amber", "AmberPearl", "Ruby", "SilverNecklace",
                  "ChickenEgg", "AsksvinEgg", "VoltureEgg", "Thunderstone", "FishingRod", "FishingBait", "Coal", "Chitin", "JuteRed", "JuteBlue"}
EGGS = {"ChickenEgg", "AsksvinEgg", "VoltureEgg"}
PLANTS = re.compile(r"(berr|Mushroom|Shroom|Thistle|Dandelion|Chili|Tomato|Fern|Flower|Herb|Leaf|Moss|Root|Cap$|Blossom|Lingon)", re.I)
GEMS = re.compile(r"^(Gemstone|AncientGemstone)|^(Crystal)$")

CROPS = {"Carrot", "Turnip", "Onion", "Barley", "Flax", "MushroomJotunPuffs", "MushroomMagecap", "Vineberry", "Fiddleheadfern", "Oat",
         "Poteitr", "Kale", "Cabbage", "Potato", "Garlic", "Pea", "Bean"}
DRINK_WORDS = re.compile(r"(Ale$|AleBase|Beer|Blaand|MeadTasty|DvergrMead|HeidrunMead|SuttungrMead|Cider|Perry$|Lingondricka|Eggnog)", re.I)
NEVER = re.compile(r"^(Upgrader\d|HealthUpgrade_|StaminaUpgrade_|VegvisirShard_|Mold|Trophy|Cheat|SledgeCheat|SwordCheat|LastBossGate|FW_|SP_|"
                   r"Catapult_|CapeTest$|Feaster$)|(Fragment|Key|Drop|_Mat|_Material)$")
BOSS_ITEMS = {"Wishbone", "DragonTear", "YagluthDrop", "QueenDrop", "FaderDrop", "FrozenKingDrop", "CryptKey", "DragonEgg", "TrophyFader",
              "HildirKey_mountaincave", "HildirKey_forestcrypt", "HildirKey_plainsfortress", "DvergrKey", "BloodGoldKey", "PowderedDragonEgg"}
WORN = {"Helmet", "Chest", "Legs", "Shoulder", "Utility", "Hands"}
WEAPONS = {"OneHandedWeapon", "TwoHandedWeapon", "TwoHandedWeaponLeft"}


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


class Catalogue:
    def __init__(self, cat, tiers):
        self.items = {i["prefab"]: i for i in cat["items"]}
        self.recipes = collections.defaultdict(list)
        for r in cat["recipes"]:
            if r.get("enabled") and r.get("item") in self.items:
                self.recipes[r["item"]].append(r)
        self.convs = collections.defaultdict(list)
        self.conv_inputs = collections.defaultdict(set)   # station -> the items it takes in
        for c in cat["conversions"]:
            self.convs[c["to"]].append(c)
            self.conv_inputs[c["station"]].add(c["from"])
        self.drops = collections.defaultdict(set)
        for d in cat["drops"]:
            self.drops[d["item"]].add(d["from"])
        self.picks = collections.defaultdict(set)
        for p in cat["picks"]:
            self.picks[p["item"]].add(p["from"])
        self.tier = {k: v.get("tier", "Unrestricted") for k, v in tiers.get("items", {}).items()}
        self.game = cat.get("game", "")
        self._price = {}
        self._gate = {}

    def stations(self, p):
        s = set("R:" + str(r["station"]) for r in self.recipes.get(p, []))
        s |= set("C:" + c["station"] for c in self.convs.get(p, []))
        return s

    def gate(self, p, stack=()):
        """the tier an item belongs to, as an index on TIERS: the higher of Wonderland's gate and the biome its ingredients come from (Wonderland
        leaves raw drops unrestricted, so on its own a starting town's butcher would sell Ashlands meat on day one; the shops sell by town)"""
        if p in self._gate:
            return self._gate[p]
        if p in stack or len(stack) > 40:
            return 0
        stack = stack + (p,)
        w = self.tier.get(p, "Unrestricted")
        wi = TIERS.index(w) if w in TIERS else 0
        cands = []
        for r in self.recipes.get(p, []):
            ts = [self.gate(n["item"], stack) for n in r["needs"] if n["item"] in self.items]
            if ts:
                only1 = all(self.items.get(n["item"], {}).get("type") == "Fish" for n in r["needs"]) and len(ts) > 1
                cands.append(min(ts) if only1 else max(ts))
        for c in self.convs.get(p, []):
            if c["from"] in self.items:
                cands.append(self.gate(c["from"], stack))
        if p.startswith("Feast") and p + "_Material" in self.items:
            cands.append(self.gate(p + "_Material", stack))
        own = min(cands) if cands else self.biome(p)
        g = max(wi, own)
        self._gate[p] = g
        return g

    def obtainable(self, p):
        return bool(self.recipes.get(p) or self.convs.get(p) or self.drops.get(p) or self.picks.get(p)) or p in RAW_OBTAINABLE or \
            self.items.get(p, {}).get("type") == "Fish" or p.startswith("Feast") and p + "_Material" in self.items

    def biome(self, p):
        """the biome a raw good comes from (creature drops by the creature, else the named table)"""
        if p in NAMED_TIER:
            return NAMED_TIER[p]
        if p in FISH_TIER:
            return FISH_TIER[p]
        ts = [CREATURE_TIER[c] for c in self.drops.get(p, ()) if c in CREATURE_TIER]
        if ts:
            return min(ts)
        g = self.tier.get(p, "Unrestricted")
        return TIERS.index(g) if g in TIERS else 1

    def price(self, p, stack=()):
        if p in ANCHORS:
            return ANCHORS[p]
        if p in self._price:
            return self._price[p]
        if p in stack or len(stack) > 40:
            return None
        it = self.items.get(p)
        if it is None:
            return None
        stack = stack + (p,)
        cands = []
        for r in self.recipes.get(p, []):
            vals, ok = [], True
            for n in r["needs"]:
                v = self.price(n["item"], stack)
                if v is None:
                    ok = False
                    break
                vals.append(v * max(1, n["amount"]))
            if not ok or not vals:
                continue
            # a recipe that takes any ONE of its ingredients (raw fish from any fish) costs its cheapest; the dump says so from its next build,
            # until then a recipe made only of fish is read that way
            only1 = r.get("only1", all(self.items.get(n["item"], {}).get("type") == "Fish" for n in r["needs"]) and len(vals) > 1)
            cands.append((min(vals) if only1 else sum(vals)) / max(1, r["amount"]) * 1.25)
        if p.startswith("Feast") and p + "_Material" in self.items:
            v = self.price(p + "_Material", stack)
            if v is not None:
                cands.append(v * 1.1)
        for c in self.convs.get(p, []):
            v = self.price(c["from"], stack)
            if v is None:
                continue
            kind = c["kind"]
            if kind == "cook":
                cands.append(v * 1.33 + 1)
            elif kind == "ferment":
                cands.append(max(2.0, v * 1.3 / max(1, c.get("count", 1))))
            else:   # smelting, the windmill, the spinning wheel, the kiln, the refinery
                fuel = 1 if kind.startswith("smelt:Coal") else 0
                cands.append(v * 1.15 + fuel)
        if it.get("value", 0) > 0:
            cands = [2.0 * it["value"]]   # a valuable: the jeweller pays its own value back (Haldor's rate)
        if not cands:
            b = self.biome(p)
            if it["type"] == "Fish" or p in FISH_TIER:
                cands = [FISH_PRICE[FISH_TIER.get(p, b)]]
            elif re.search(r"Meat|NeckTail|Tentacle|Heart", p) and it["type"] == "Material":
                cands = [RAW_MEAT[b]]
            elif it["type"] == "Consumable":
                cands = [max(2, RAW_MEAT[b])]
            else:
                cands = [RAW_MATERIAL[b]]
        v = max(1, int(round(min(cands))))
        self._price[p] = v
        return v


def classify(cat):
    """trade -> set of prefabs it sells, by what makes each item (first rule wins for the exclusive trades)"""
    items = cat.items
    out = collections.defaultdict(set)
    oven_in = cat.conv_inputs.get("piece_oven", set())
    grill_in = set()
    for st in ("piece_cookingstation", "piece_cookingstation_iron", "mm_corewood_cookingstation", "BCA_Griller", "BCA_LargeMeat_Griller"):
        grill_in |= cat.conv_inputs.get(st, set())
    cure_in = set()
    for st, ins in cat.conv_inputs.items():
        if st.startswith("VC_Smokehouse") or st.startswith("VC_Drying"):
            cure_in |= ins
    ferment_from = {}
    for to, cs in cat.convs.items():
        for c in cs:
            if c["kind"] == "ferment":
                ferment_from.setdefault(c["from"], set()).add(to)

    for p, it in items.items():
        t, name = it["type"], it.get("name") or p
        st = cat.stations(p)
        gate = cat.tier.get(p, "Unrestricted")
        if gate == "Cheat" or NEVER.search(p) or p in BOSS_ITEMS or not cat.obtainable(p) or p == "Coins" or \
           p.endswith("Uncooked") and p not in oven_in or \
           t in ("Customization", "Trophy", "Misc") and p not in EGGS and not p.startswith("Saddle"):
            continue
        if any(c in BOSSES for c in cat.drops.get(p, ())) and not cat.drops[p] - BOSSES:
            continue   # only a boss drops it
        food = it.get("food", 0) > 0 or it.get("stamina", 0) > 0
        # --- food and drink -----------------------------------------------------------------------------------------------
        if "C:piece_oven" in st or ("C:windmill" in st or "C:mm_corewood_windmill" in st) and p != "VC_BoneMeal" or (p in oven_in and "R:piece_preptable" in st):
            out["Baker"].add(p); continue
        if p in EGGS:
            out["Rancher"].add(p); continue
        if t == "Fish" or p in ("FishRaw", "FishAnglerRaw", "SerpentBait", "HelmetFishingHat") or p.startswith("FishingBait") or p == "FishingRod":
            out["Fisherman"].add(p); continue
        if p in grill_in and cat.drops.get(p) or p == "Entrails" or "R:cauldron_ext3_butchertable" in st or \
           (t == "Material" and re.search(r"(Meat|NeckTail)$", p) and cat.drops.get(p)):
            out["Butcher"].add(p); continue
        if any(s.startswith("C:VC_Smokehouse") or s.startswith("C:VC_Drying") for s in st) or p.startswith("BCA_Salted_") or p.startswith("BCA_Coated_") \
           or p.startswith("BCA_Undryed_") or p in cure_in and "R:piece_preptable" in st or re.search(r"Jerky$", p) or \
           re.match(r"^VC_(Uncured|Unfermented)", p):
            out["Provisioner"].add(p); continue
        if any(s.startswith("C:") and ("fermenter" in s.lower() or "Fermenter" in s or "FoodBarrel" in s or "DvergrCauldron" in s) for s in st) or \
           "R:piece_MeadCauldron" in st or "Philter" in p:
            # the Mead Ketill's bases are brewing stock (the alchemist's); a finished drink for pleasure is the bar's; a fermented food (cheese,
            # pickles, lutefisk) keeps for the road (the provisioner's); every other brew is a potion
            if p == "OatMilk":
                out["Rancher"].add(p)
            elif "R:piece_MeadCauldron" in st or p.endswith("Base"):
                out["Alchemist"].add(p)
            elif DRINK_WORDS.search(p) and not p.startswith("BarleyWine"):
                out["Drinks"].add(p)
            elif food:
                out["Provisioner"].add(p)
            elif it["type"] == "Consumable":
                out["Alchemist"].add(p)
            continue
        if any(s in st for s in ("C:piece_cookingstation", "C:piece_cookingstation_iron", "C:mm_corewood_cookingstation", "C:BCA_Griller",
                                 "C:BCA_LargeMeat_Griller")) or \
           any(s in st for s in ("R:piece_cauldron", "R:VC_ChefTable", "R:VC_Eldhrimnir", "R:VC_FulingCauldron", "R:VC_VolvaCauldron", "R:BCA_CookingPot")) and (food or "Spice" in p):
            if DRINK_WORDS.search(p):
                out["Drinks"].add(p)
            else:
                out["Cook"].add(p)
            continue
        if p.startswith("Feast") and not p.endswith("_Material"):
            out["Feasts"].add(p); continue
        if "R:piece_preptable" in st and food:
            out["Tavern"].add(p); continue
        if "R:VC_ButterChurn" in st or re.search(r"(Egg|Milk)$", p) and t in ("Material", "Consumable") and not st:
            out["Rancher"].add(p); continue
        if p in ("Honey", "QueenBee") or p.startswith("BK_"):
            out["Beekeeper"].add(p); continue
        if p in CROPS or p.endswith("Seeds") or p.endswith("Seed") or p in ("FirCone", "PineCone", "Acorn", "VC_BoneMeal", "mm_mystical_seed") or \
           p in cat.picks and p in CROPS:
            out["Farmer"].add(p); continue
        if p in cat.picks and t in ("Consumable", "Material") and PLANTS.search(p):
            out["Herbalist"].add(p); continue
        # --- metal, wood, cloth, leather --------------------------------------------------------------------------------------
        made_at_forge = any(s in st for s in ("R:forge", "R:blackforge", "C:piece_FrostFoundry"))
        if t == "Bow" or t in ("Ammo", "AmmoNonEquipable") or "Crossbow" in p or p.startswith("BBH_Infusion"):
            out["Bowyer"].add(p); continue
        if p.startswith("Saddle"):
            out["AnimalTrainer"].add(p); continue
        if t == "Tool" or p.startswith("Pickaxe") or p in ("Hammer", "Hoe", "Cultivator", "Scythe", "Lantern", "KnifeButcher", "Tankard", "Shovel", "GrapplingHook"):
            out["Tinker"].add(p); continue
        if "R:piece_magetable" in st or "C:eitrrefinery" in st or p.startswith("Staff") or p.startswith("ArmorMage") or p.startswith("HelmetMage") or \
           "Staff" in p or p == "Demister":
            out["Mage"].add(p); continue
        if made_at_forge and (t in WORN or t == "Shield"):
            out["Armorer"].add(p); continue
        if made_at_forge and t in WEAPONS:
            out["Weaponsmith"].add(p); continue
        if any(s.startswith("C:smelter") or s.startswith("C:blastfurnace") or s.startswith("C:mm_corewood_smelter") or s.startswith("C:charcoal_kiln")
               or s.startswith("C:mm_corewood_kiln") for s in st) or p in ("BronzeNails", "IronNails", "Chain") or (made_at_forge and t == "Material"):
            out["Blacksmith"].add(p); continue
        if it.get("value", 0) > 0 or t == "Trinket" or p == "Thunderstone" or GEMS.search(p):
            out["Jeweler"].add(p); continue
        if p in ("Wood", "FineWood", "RoundLog", "ElderBark", "YggdrasilWood", "Blackwood", "Frostwood", "Resin") or \
           "R:piece_workbench" in st and t in ("Shield",) and "Wood" in p:
            out["Carpenter"].add(p); continue
        if p in ("LinenThread", "JuteRed", "JuteBlue", "NornThread", "WolfHairBundle") or "C:piece_spinningwheel" in st:
            out["Weaver"].add(p); continue
        if t == "Shoulder" or p.startswith("ArmorRags"):
            out["Tailor"].add(p); continue
        if re.search(r"(Hide|Pelt)$", p) and t == "Material":
            out["Furtrader"].add(p); continue
        if p == "LeatherScraps" or "R:piece_workbench" in st and t in WORN:
            out["Tanner"].add(p); continue
        if p == "Torch" or "Backpack" in p:
            out["Provisioner"].add(p); continue
    # the shipwright's chandlery: what a ship is built from (Karve, longship, drakkar), from the other trades' stock
    out["Shipwright"] |= {p for p in ("FineWood", "BronzeNails", "IronNails", "DeerHide", "Resin", "ElderBark", "LinenThread", "YggdrasilWood") if p in items}
    return out


# role (as the NPC file names it) -> the stock lists it sells; a role not here has no shop (it talks, or another mod gives it work)
ROLES = {
    "Baker": ["Baker"], "Butcher": ["Butcher"], "Cook": ["Cook"], "Fisherman": ["Fisherman"], "Farmer": ["Farmer"], "Rancher": ["Rancher"],
    "Beekeeper": ["Beekeeper"], "Herbalist": ["Herbalist"], "Alchemist": ["Alchemist"], "Barkeeper": ["Drinks"],
    "TavernKeeper": ["Drinks", "Tavern"], "Waiter": ["Drinks", "Tavern"], "InnKeeper": ["Drinks", "Tavern", "Feasts"],
    "Provisioner": ["Provisioner"], "Blacksmith": ["Blacksmith"], "BlacksmithGuildmaster": ["Blacksmith"], "Armorer": ["Armorer"],
    "Weaponsmith": ["Weaponsmith"], "Bowyer": ["Bowyer"], "Carpenter": ["Carpenter"], "Tinker": ["Tinker"], "TinkerGuildmaster": ["Tinker"],
    "Shipwright": ["Shipwright"], "Tanner": ["Tanner"], "Furtrader": ["Furtrader"], "Tailor": ["Tailor"], "TailorGuildmaster": ["Tailor"],
    "Weaver": ["Weaver"], "Jeweler": ["Jeweler"], "Mage": ["Mage"], "MageGuildmaster": ["Mage"], "AnimalTrainer": ["AnimalTrainer"],
}


# the trades with no Valheim goods of their own: each is given a small stock, a role of its own with one list of its name, written into "roles"
# beside ROLES
PROPOSED = {
    "Cobbler": ["ArmorRagsLegs", "ArmorLeatherLegs", "ArmorTrollLeatherLegs", "ArmorLoxLegs", "ArmorRootLegs", "ArmorFenringLegs", "ArmorBerserkerLegs",
                "LeatherScraps"],
    "Healer": ["MeadHealthMinor", "MeadHealthMedium", "MeadHealthMajor", "MeadHealthLingering", "VC_HerbalRemedy"],
    "CustomHairstylist": ["BarberKit"],
    "Architect": ["Stone", "Grausten", "BFP_Clay", "BFP_Straw", "BGP_Glass", "BronzeNails", "IronNails"],
    "Scribe": ["CandleWick", "Feathers"],
    "Bard": ["VC_TorrablotHorn", "VC_BloodmoonHorn"],
}


def stock_for(price, t):
    if t in ("Ammo", "AmmoNonEquipable"):
        return 200
    return 20 if price <= 20 else 10 if price <= 100 else 5 if price <= 400 else 2 if price <= 1500 else 1


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("items")
    ap.add_argument("tiers")
    ap.add_argument("--npcs", default=None)
    ap.add_argument("--towns", default=None)
    ap.add_argument("--out", default=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "HexiumDist", "plugins",
                                                  "peonspeasants-vendors.json"))
    ap.add_argument("--md", default=None)
    a = ap.parse_args()
    cat = Catalogue(load(a.items), load(a.tiers))
    lists = classify(cat)
    roles_seen = collections.Counter(n["role"] for n in load(a.npcs)["npcs"]) if a.npcs else collections.Counter()
    towns = load(a.towns) if a.towns else {}
    bad = {t: v for t, v in towns.items() if v not in TIERS}
    if bad:
        sys.exit(f"--towns: not tiers ({', '.join(TIERS)}): {bad}")
    doc = {
        "format": 1,
        "about": "Peons & Peasants' town vendors: what each trade sells and buys back, in coins (tools/build_vendors.py builds it from the pack's item "
                 "catalogue). Edit freely: a prefab the game does not know is skipped. roles: a role name -> the stock lists it sells (a role not here "
                 "keeps no shop). tier = the progression tier an item is gated at (Unrestricted = always on sale). towns (optional): a town id -> the "
                 "highest tier its shops sell; a town not named sells up to BlackForest.",
        "game": cat.game,
        "buyBack": 0.5,
        "restockGameDays": 1,
        "purse": 1000,
        "roles": {r: ROLES.get(r) or [r] for r in sorted(set(ROLES) | set(PROPOSED))},
        "towns": dict(sorted(towns.items())),
        "lists": {},
    }
    for name in sorted(lists):
        rows = []
        for p in sorted(lists[name], key=lambda q: (cat.price(q) or 0, q)):
            it = cat.items[p]
            pr = cat.price(p) or 1
            rows.append({"prefab": p, "name": it.get("name") or p, "price": pr, "stock": stock_for(pr, it["type"]),
                         "tier": TIERS[cat.gate(p)]})
        doc["lists"][name] = rows
    for role, prefabs in sorted(PROPOSED.items()):
        rows = []
        for p in prefabs:
            it = cat.items.get(p)
            if it is None:
                print(f"  proposed {role}: {p} is not in this pack, left out")
                continue
            pr = cat.price(p) or 1
            rows.append({"prefab": p, "name": it.get("name") or p, "price": pr, "stock": stock_for(pr, it["type"]), "tier": TIERS[cat.gate(p)]})
        doc["lists"][role] = sorted(rows, key=lambda r: (r["price"], r["prefab"]))
    with open(a.out, "w", encoding="utf-8") as f:
        json.dump(doc, f, indent=1, ensure_ascii=False)
        f.write("\n")
    sold = set().union(*lists.values()) if lists else set()
    print(f"{a.out}: {len(doc['lists'])} lists, {len(sold)} items on sale of {len(cat.items)}")
    for name, rows in doc["lists"].items():
        tiers = collections.Counter(r["tier"] for r in rows)
        users = [r for r, ls in ROLES.items() if name in ls] or ([name] if name in PROPOSED else [])
        print(f"  {name:13} {len(rows):4} items  {sum(roles_seen.get(u.split(' ')[0], 0) for u in users):3} NPCs ({', '.join(users)})  "
              + " ".join(f"{k}:{v}" for k, v in tiers.most_common()))
    if a.md:
        write_md(a.md, doc, cat, roles_seen)


def write_md(path, doc, cat, roles_seen):
    lines = ["# Peons & Peasants' vendors: what each trade sells", "",
             f"Built by `tools/build_vendors.py` from the pack's own catalogue ({cat.game}). Prices in coins; a vendor buys its own goods back at "
             f"{int(doc['buyBack'] * 100)}%.", ""]
    for name, rows in doc["lists"].items():
        users = [r for r, ls in doc["roles"].items() if name in ls]
        lines.append(f"## {name} ({len(rows)} items; sold by {', '.join(users)})")
        lines.append("")
        lines.append("| Item | Prefab | Price | Stock | Tier |")
        lines.append("|---|---|---|---|---|")
        for r in rows:
            lines.append(f"| {r['name']} | `{r['prefab']}` | {r['price']} | {r['stock']} | {r['tier']} |")
        lines.append("")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines))


if __name__ == "__main__":
    main()
