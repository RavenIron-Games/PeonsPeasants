using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;

namespace PeonsPeasants
{
    // 0.1.2 "9L" (libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md, "A mod without Jotunn"; copied from Njord 2.1.2's Core/NjordLocalization.cs, with
    // Better Continents 0.12.0's reading of Localization.m_instance): every string a player sees is a "pp_" token in the player's game language.
    //
    // Peons & Peasants has no Jotunn, so it does by hand what Jotunn does: a Localization.SetupLanguage postfix writes its words into the game's own
    // dictionary, English first and the language on top, so a key a language lacks stays English.
    //
    // Where a word comes from (later wins, key by key):
    //   1. English, compiled in below: always there, so a token can never show as "[pp_...]".
    //   2. Translations/<Language>/peonspeasants.json, embedded in the DLL (the English file is the source for translators).
    //   3. BepInEx/config/PeonsPeasants/Translations/<Language>/*.json on the player's machine: fix a word or add a language with no rebuild. A
    //      broken file is a warning and is skipped; unknown keys are ignored; a value of "" means "not translated yet".
    //
    // WHAT STAYS ENGLISH, and where it is translated anyway:
    //   - what is STORED or SENT: a person's Name and Title in their ZDO and in the NPC table, the family of talk, the store's refusal words, the
    //     server's answers to an admin, the world's JSON files. A title is put into the player's language at the moment it is shown (Title, Person):
    //     the English is looked up among the pp_title_ keys, a woman's form under the key + "_f". A title that is none of this mod's own (a world
    //     maker's NPC file) shows as written. A first name is a name and is never translated.
    //   - the server's answer to an admin (PlacedPeople) is built from the pp_wire_ English lines (En) and matched back on the admin's machine
    //     (FromWire): the line on screen is in the admin's language, the console and the log keep the English.
    //   - console commands and what they print, the log, config names and descriptions, the Infinity Hammer tool file.
    internal static class PeonsText
    {
        // The English source. Translations/English/peonspeasants.json must say exactly the same (tools/check_translations.py).
        internal static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            // hover text: the word after the use key on a shopkeeper
            { "pp_hover_trade", "Trade" },

            // a person's name and title together ($1 the first name, $2 the title in this language): each language orders them as it reads
            { "pp_name_title", "$1 $2" },

            // speech bubbles: a greeting when a player comes near, a farewell when the player goes
            { "pp_greet_1", "Well met." },
            { "pp_greet_2", "Good day to you." },
            { "pp_greet_3", "Greetings, traveller." },
            { "pp_greet_4", "Hail." },
            { "pp_bye_1", "Safe travels." },
            { "pp_bye_2", "Fare well." },
            { "pp_bye_3", "Come again." },

            // speech bubbles: the stock lines of each family of trades (NpcDialogue)
            { "pp_talk_guildmaster_1", "The guild keeps its doors open to anyone who wants to learn a trade." },
            { "pp_talk_guildmaster_2", "Practice makes the master. Come back when you have earned your title." },
            { "pp_talk_guildmaster_3", "A good name in the guild opens doors across the realm." },
            { "pp_talk_metalwork_1", "Good steel is made, not found. What do you need?" },
            { "pp_talk_metalwork_2", "My forge never cools. Mind the sparks." },
            { "pp_talk_metalwork_3", "A sharp edge and a sound rivet: that is all a soldier asks." },
            { "pp_talk_textile_1", "Cloth, hides and a steady needle. Have a look." },
            { "pp_talk_textile_2", "The best cloaks come from honest wool." },
            { "pp_talk_textile_3", "Nobody walks far in poor boots." },
            { "pp_talk_food_1", "Fresh and honest. Take what you need." },
            { "pp_talk_food_2", "The harvest was kind this year." },
            { "pp_talk_food_3", "A good meal fixes most troubles." },
            { "pp_talk_inn_1", "Welcome, friend. A bed, a meal, a mug?" },
            { "pp_talk_inn_2", "The road is long. Rest a while." },
            { "pp_talk_inn_3", "Keep your voice down and your coin in your purse." },
            { "pp_talk_magic_1", "Reagents, scrolls and a little patience." },
            { "pp_talk_magic_2", "Magic is mostly study. The rest is nerve." },
            { "pp_talk_magic_3", "Careful with that bottle. It is not for drinking." },
            { "pp_talk_healer_1", "Hold still. You look worse than you feel." },
            { "pp_talk_healer_2", "Peace be with you. Are you hurt?" },
            { "pp_talk_healer_3", "Rest and clean water do half the work." },
            { "pp_talk_building_1", "Good work needs good tools." },
            { "pp_talk_building_2", "A fair wind and a sound hull will carry you far." },
            { "pp_talk_building_3", "Every road and every ship begins on a map." },
            { "pp_talk_money_1", "Your coin is safe here." },
            { "pp_talk_money_2", "A fair rate, honestly struck." },
            { "pp_talk_money_3", "Count it twice. I always do." },
            { "pp_talk_services_1", "At your service, traveller." },
            { "pp_talk_services_2", "Come back any time. There is always work." },
            { "pp_talk_services_3", "A word of advice costs nothing." },
            { "pp_talk_townsperson_1", "Fine day for a walk through town." },
            { "pp_talk_townsperson_2", "Mind the road after dark, if you leave by the gate." },
            { "pp_talk_townsperson_3", "The bakers are up before the sun, you know." },
            { "pp_talk_townsperson_4", "I have lived here all my life, and I still find a new lane each year." },
            { "pp_talk_townsperson_5", "If you are looking for work, ask the criers." },
            { "pp_talk_townsfolk_1", "Hear ye, good people, hear ye!" },
            { "pp_talk_townsfolk_2", "Travellers are always welcome here." },
            { "pp_talk_townsfolk_3", "Mind the road after dark." },
            { "pp_talk_escort_1", "I need to reach another town, and I would rather not walk alone." },
            { "pp_talk_escort_2", "These roads are not safe. Could you guide me?" },
            { "pp_talk_escort_3", "I would pay well for a steady sword." },
            { "pp_talk_hireling_1", "I am for hire, if the price is fair." },
            { "pp_talk_hireling_2", "Steady work, steady pay. That is all I ask." },
            { "pp_talk_hireling_3", "Tell me where, and I will follow." },

            // the store window (pp_shop_coins: an amount of coins, $1 the number)
            { "pp_shop_your_coins", "Your coins $1" },
            { "pp_shop_purse", "Its purse today $1" },
            { "pp_shop_restock_soon", "restocks soon" },
            { "pp_shop_restock_hours", "restocks in $1 h" },
            { "pp_shop_restock_minutes", "restocks in $1 min" },
            { "pp_shop_wares", "WARES" },
            { "pp_shop_col_stock", "stock" },
            { "pp_shop_col_price", "price" },
            { "pp_shop_none_for_sale", "Nothing of this trade is for sale in this town." },
            { "pp_shop_sold", "SOLD" },
            { "pp_shop_coins", "$1c" },
            { "pp_shop_buys", "YOUR GOODS IT BUYS" },
            { "pp_shop_col_have", "you have" },
            { "pp_shop_col_pays", "pays" },
            { "pp_shop_carry_nothing", "You carry nothing of this trade.\nIt buys only its own goods." },
            { "pp_shop_you_get", "YOU GET" },
            { "pp_shop_you_give", "YOU GIVE" },
            { "pp_shop_col_count", "count" },
            { "pp_shop_col_value", "value" },
            { "pp_shop_hint_get", "click a ware on the left to buy it\nShift = 5, Ctrl = 20; type a count, or press all" },
            { "pp_shop_hint_give", "click one of your goods on the right to sell it\nright-click takes one back; x clears the line" },
            { "pp_shop_all", "all" },
            { "pp_shop_confirm", "Confirm deal" },
            { "pp_shop_clear", "Clear" },
            { "pp_shop_confirm_tip", "Make the deal: the server checks it before your bag changes" },
            { "pp_shop_clear_tip", "Empty both trays" },
            { "pp_shop_row_buy_tip", "Click: one more to buy (Shift 5, Ctrl 20). Right-click: one back" },
            { "pp_shop_row_sell_tip", "Click: one more to sell (Shift 5, Ctrl 20). Right-click: one back" },
            { "pp_shop_all_buy_tip", "As many as the shelf holds and your coins cover" },
            { "pp_shop_all_sell_tip", "Every one of these you carry" },
            { "pp_shop_remove_tip", "Take this line out of the tray" },
            { "pp_shop_close", "Close" },
            { "pp_shop_close_tip", "Close the store (Esc)" },
            { "pp_shop_footer", "Esc closes · drag by any empty part to move" },
            { "pp_shop_you_pay", "you pay $1" },
            { "pp_shop_it_pays", "it pays you $1" },
            { "pp_shop_even", "even" },

            // the store window's footer: the vendor's own words for each answer (VendorWindow.Words)
            { "pp_vendor_open", "Have a look at what I have." },
            { "pp_vendor_done", "A fair trade. Come again." },
            { "pp_vendor_sold_out", "I have no more of that today." },
            { "pp_vendor_price_moved", "My prices have changed. Look again." },
            { "pp_vendor_purse_empty", "I cannot pay that much today." },
            { "pp_vendor_not_sold", "That is not for sale here." },
            { "pp_vendor_not_bought", "I have no use for that." },
            { "pp_vendor_no_shop", "I have nothing to sell." },
            { "pp_vendor_off", "The shops are closed." },
            { "pp_vendor_bad_deal", "I do not follow you." },
            { "pp_vendor_short_of_coins", "You have not the coin for that." },
            { "pp_vendor_missing_goods", "You do not carry that many." },
            { "pp_vendor_bag_full", "Your pack is too full for that." },
            { "pp_vendor_unknown_item", "I do not know that item." },
            { "pp_vendor_tray_full", "One thing at a time, friend." },
            { "pp_vendor_no_answer", "(no answer from the server)" },
            { "pp_vendor_bag_changed", "Your pack changed before I could hand it over." },

            // the titles this mod writes under a name (RoleCatalog.Title, NpcSeeder). The English is what is stored; "_f" is the form for a woman.
            { "pp_title_alchemist", "the alchemist" }, { "pp_title_alchemist_f", "the alchemist" },
            { "pp_title_animaltrainer", "the animal trainer" }, { "pp_title_animaltrainer_f", "the animal trainer" },
            { "pp_title_architect", "the architect" }, { "pp_title_architect_f", "the architect" },
            { "pp_title_armorer", "the armorer" }, { "pp_title_armorer_f", "the armorer" },
            { "pp_title_artist", "the artist" }, { "pp_title_artist_f", "the artist" },
            { "pp_title_baker", "the baker" }, { "pp_title_baker_f", "the baker" },
            { "pp_title_banker", "the banker" }, { "pp_title_banker_f", "the banker" },
            { "pp_title_bard", "the bard" }, { "pp_title_bard_f", "the bard" },
            { "pp_title_barkeeper", "the barkeeper" }, { "pp_title_barkeeper_f", "the barkeeper" },
            { "pp_title_beekeeper", "the beekeeper" }, { "pp_title_beekeeper_f", "the beekeeper" },
            { "pp_title_blacksmith", "the blacksmith" }, { "pp_title_blacksmith_f", "the blacksmith" },
            { "pp_title_blacksmithguildmaster", "the blacksmith guildmaster" }, { "pp_title_blacksmithguildmaster_f", "the blacksmith guildmistress" },
            { "pp_title_bowyer", "the bowyer" }, { "pp_title_bowyer_f", "the bowyer" },
            { "pp_title_butcher", "the butcher" }, { "pp_title_butcher_f", "the butcher" },
            { "pp_title_carpenter", "the carpenter" }, { "pp_title_carpenter_f", "the carpenter" },
            { "pp_title_cobbler", "the cobbler" }, { "pp_title_cobbler_f", "the cobbler" },
            { "pp_title_cook", "the cook" }, { "pp_title_cook_f", "the cook" },
            { "pp_title_customhairstylist", "the hairstylist" }, { "pp_title_customhairstylist_f", "the hairstylist" },
            { "pp_title_farmer", "the farmer" }, { "pp_title_farmer_f", "the farmer" },
            { "pp_title_fisherman", "the fisher" }, { "pp_title_fisherman_f", "the fisher" },
            { "pp_title_furtrader", "the fur trader" }, { "pp_title_furtrader_f", "the fur trader" },
            { "pp_title_harbormaster", "the harbour master" }, { "pp_title_harbormaster_f", "the harbour master" },
            { "pp_title_healer", "the healer" }, { "pp_title_healer_f", "the healer" },
            { "pp_title_herbalist", "the herbalist" }, { "pp_title_herbalist_f", "the herbalist" },
            { "pp_title_innkeeper", "the innkeeper" }, { "pp_title_innkeeper_f", "the innkeeper" },
            { "pp_title_jeweler", "the jeweler" }, { "pp_title_jeweler_f", "the jeweler" },
            { "pp_title_mage", "the mage" }, { "pp_title_mage_f", "the mage" },
            { "pp_title_mageguildmaster", "the mage guildmaster" }, { "pp_title_mageguildmaster_f", "the mage guildmistress" },
            { "pp_title_mapmaker", "the mapmaker" }, { "pp_title_mapmaker_f", "the mapmaker" },
            { "pp_title_minter", "the minter" }, { "pp_title_minter_f", "the minter" },
            { "pp_title_provisioner", "the provisioner" }, { "pp_title_provisioner_f", "the provisioner" },
            { "pp_title_rancher", "the rancher" }, { "pp_title_rancher_f", "the rancher" },
            { "pp_title_scribe", "the scribe" }, { "pp_title_scribe_f", "the scribe" },
            { "pp_title_shipwright", "the shipwright" }, { "pp_title_shipwright_f", "the shipwright" },
            { "pp_title_tailor", "the tailor" }, { "pp_title_tailor_f", "the tailor" },
            { "pp_title_tailorguildmaster", "the tailor guildmaster" }, { "pp_title_tailorguildmaster_f", "the tailor guildmistress" },
            { "pp_title_tanner", "the tanner" }, { "pp_title_tanner_f", "the tanner" },
            { "pp_title_tavernkeeper", "the tavern keeper" }, { "pp_title_tavernkeeper_f", "the tavern keeper" },
            { "pp_title_tinker", "the tinker" }, { "pp_title_tinker_f", "the tinker" },
            { "pp_title_tinkerguildmaster", "the tinker guildmaster" }, { "pp_title_tinkerguildmaster_f", "the tinker guildmistress" },
            { "pp_title_waiter", "the waiter" }, { "pp_title_waiter_f", "the waiter" },
            { "pp_title_weaponsmith", "the weaponsmith" }, { "pp_title_weaponsmith_f", "the weaponsmith" },
            { "pp_title_weaver", "the weaver" }, { "pp_title_weaver_f", "the weaver" },
            { "pp_title_towncrier", "the town crier" }, { "pp_title_towncrier_f", "the town crier" },
            { "pp_title_hireling", "the hireling" }, { "pp_title_hireling_f", "the hireling" },
            { "pp_title_noble", "the noble" }, { "pp_title_noble_f", "the noble" },
            { "pp_title_merchant", "the merchant" }, { "pp_title_merchant_f", "the merchant" },
            { "pp_title_traveller", "the traveller" }, { "pp_title_traveller_f", "the traveller" },
            { "pp_title_peasant", "the peasant" }, { "pp_title_peasant_f", "the peasant" },
            { "pp_title_beggar", "the beggar" }, { "pp_title_beggar_f", "the beggar" },
            { "pp_title_townsperson", "the townsperson" }, { "pp_title_townsperson_f", "the townsperson" },
            { "pp_title_townsman", "the townsman" },
            { "pp_title_townswoman", "the townswoman" },
            { "pp_title_tester", "the tester" }, { "pp_title_tester_f", "the tester" },

            // what the server answers an admin who places, changes or removes townsfolk. Sent as these English lines (the console and the log keep
            // them); the line on the admin's screen is matched back to its key and shown in the admin's language (FromWire).
            { "pp_wire_admins_only", "Only server admins can place, change or remove townsfolk." },
            { "pp_wire_unknown_request", "Unknown request '$1'." },
            { "pp_wire_server_failed", "The server could not do that (see its log)." },
            { "pp_wire_no_world", "No world is running here." },
            { "pp_wire_unreadable_place", "$1 could not be read this session, so nobody can be placed (see the server's log)." },
            { "pp_wire_unreadable_remove", "$1 could not be read this session, so nobody can be removed (see the server's log)." },
            { "pp_wire_unreadable_change", "$1 could not be read this session, so nobody can be changed (see the server's log)." },
            { "pp_wire_save_failed", "The server could not save $1: $2" },
            { "pp_wire_unknown_role", "Unknown role '$1'. pp_roles lists them." },
            { "pp_wire_needs_xz", "Needs x= and z= (the hammer tool fills them in)." },
            { "pp_wire_placed", "Placed $1: $2 ($3)." },
            { "pp_wire_placed_later", "Placed $1: $2 ($3) (they appear when that ground is first visited)." },
            { "pp_wire_placed_unseeded", "Placed $1: $2 ($3) (but could not be seeded: see the server's log)." },
            { "pp_wire_nobody_near", "Nobody placed by hand within $1 m of ($2, $3)." },
            { "pp_wire_remove_confirm", "Place again on $1 ($2) within $3 s to REMOVE them." },
            { "pp_wire_from_file_remove", "$1 comes from the world's NPC file: only people placed by hand can be removed." },
            { "pp_wire_from_file_change", "$1 comes from the world's NPC file: only people placed by hand can be changed." },
            { "pp_wire_nobody_called", "Nobody placed by hand is called $1." },
            { "pp_wire_removed", "Removed $1: $2." },
            { "pp_wire_removed_unseeded", "Removed $1: $2 (not seeded yet)." },
            { "pp_wire_unknown_body", "Unknown body '$1'. Bodies: $2." },
            { "pp_wire_female_takes", "female= takes 0 or 1." },
            { "pp_wire_roam_takes", "roam= takes stand, pace or wander." },
            { "pp_wire_nothing_to_change", "Nothing to change: $1" },
            { "pp_wire_changed", "Changed $1: $2" },
            { "pp_wire_list_none", "Nobody has been placed by hand in this world." },
            { "pp_wire_list_all", "$1 placed by hand in this world:" },
            { "pp_wire_list_near", "$1 of $2 placed by hand within $3 m:" },
        };

        private const string TitlePrefix = "pp_title_", WirePrefix = "pp_wire_", FemaleSuffix = "_f";

        private static Dictionary<string, string> _current = English;

        /// <summary>The language the mod's words are in now (the last Localization.SetupLanguage).</summary>
        internal static string Language { get; private set; } = "English";

        /// <summary>Goes up each time the words change (a language was set up): whoever keeps a translated text checks it.</summary>
        internal static int Version { get; private set; }

        internal static void SetCurrent(string language, Dictionary<string, string> words)
        {
            Language = language ?? "English";
            _current = words ?? English;
            Version++;
        }

        /// <summary>A word in the player's language, $1.. replaced by <paramref name="words"/>. Never throws; an unknown key comes back as itself.</summary>
        internal static string L(string key, params object[] words)
        {
            if (key == null) return string.Empty;
            if (!_current.TryGetValue(key, out string text) && !English.TryGetValue(key, out text))
                text = key;
            return Insert(text, words);
        }

        /// <summary>The English line, for the log, the console and text that travels to other machines.</summary>
        internal static string En(string key, params object[] words) =>
            Insert(key != null && English.TryGetValue(key, out string text) ? text : key ?? string.Empty, words);

        /// <summary>A word in a named language (English under it), whatever the game's language is now: for a test driver.</summary>
        internal static string In(string language, string key, params object[] words)
        {
            if (key == null) return string.Empty;
            Dictionary<string, string> all = PeonsLocalization.WordsFor(language);
            return Insert(all.TryGetValue(key, out string text) ? text : key, words);
        }

        // One pass, so a value that holds "$1" is never read as a placeholder. $1 to $9.
        private static string Insert(string text, object[] words)
        {
            if (words == null || words.Length == 0 || text.IndexOf('$') < 0)
                return text;
            var sb = new StringBuilder(text.Length + 24);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '$' && i + 1 < text.Length && text[i + 1] >= '1' && text[i + 1] <= '9')
                {
                    int n = text[i + 1] - '1';
                    if (n < words.Length)
                    {
                        sb.Append(Word(words[n]));
                        i++;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static string Word(object w)
        {
            if (w == null) return string.Empty;
            if (w is string s) return s;
            if (w is IFormattable f) return f.ToString(null, CultureInfo.InvariantCulture);
            return w.ToString() ?? string.Empty;
        }

        // ---- a stored English title, shown in the player's language -----------------------------------------------------------------------------

        private static Dictionary<string, string> _titleKeys;      // the English title -> its key
        private static List<string> _titlesLongestFirst;

        private static void BuildTitles()
        {
            if (_titleKeys != null) return;
            var keys = new Dictionary<string, string>(StringComparer.Ordinal);
            // the plain forms first, so "the baker" is pp_title_baker; then a woman's form with English of its own ("the tailor guildmistress")
            foreach (var kv in English)
                if (kv.Key.StartsWith(TitlePrefix, StringComparison.Ordinal) && !IsFemaleForm(kv.Key) && !keys.ContainsKey(kv.Value))
                    keys[kv.Value] = kv.Key;
            foreach (var kv in English)
                if (kv.Key.StartsWith(TitlePrefix, StringComparison.Ordinal) && IsFemaleForm(kv.Key) && !keys.ContainsKey(kv.Value))
                    keys[kv.Value] = kv.Key;
            var list = new List<string>(keys.Keys);
            list.Sort((a, b) => b.Length != a.Length ? b.Length.CompareTo(a.Length) : string.CompareOrdinal(a, b));
            _titlesLongestFirst = list;
            _titleKeys = keys;
        }

        // "pp_title_baker_f" is the woman's form of "pp_title_baker" (a key ending in _f whose plain key exists)
        private static bool IsFemaleForm(string key) =>
            key.EndsWith(FemaleSuffix, StringComparison.Ordinal) && English.ContainsKey(key.Substring(0, key.Length - FemaleSuffix.Length));

        /// <summary>The key of one of this mod's own English titles ("the baker"), the woman's form for a woman; null for any other text.</summary>
        internal static string TitleKey(string english, bool female)
        {
            if (string.IsNullOrEmpty(english)) return null;
            BuildTitles();
            if (!_titleKeys.TryGetValue(english, out string key)) return null;
            if (female && !IsFemaleForm(key) && English.ContainsKey(key + FemaleSuffix)) key += FemaleSuffix;
            return key;
        }

        /// <summary>A stored title in the player's language. A title that is not one of this mod's own (a world maker's NPC file) comes back as written.</summary>
        internal static string Title(string english, bool female)
        {
            string key = TitleKey(english, female);
            return key != null ? L(key) : english ?? string.Empty;
        }

        /// <summary>"Aslak the baker" as the player reads it: the first name as it is, the title in the player's language, in that language's order.</summary>
        internal static string Person(string name, string title, bool female)
        {
            name = name ?? string.Empty;
            if (string.IsNullOrEmpty(title)) return name;
            string key = TitleKey(title, female);
            return key != null ? L("pp_name_title", name, L(key)) : name + " " + title;
        }

        /// <summary>The same from the English name and title in one text (what the server sends as a store's title). Anything else comes back as it was.</summary>
        internal static string PersonFromEnglish(string english, bool female)
        {
            if (string.IsNullOrEmpty(english)) return english ?? string.Empty;
            BuildTitles();
            foreach (string title in _titlesLongestFirst)
            {
                if (english.Length <= title.Length + 1 || !english.EndsWith(title, StringComparison.Ordinal) || english[english.Length - title.Length - 1] != ' ') continue;
                return Person(english.Substring(0, english.Length - title.Length - 1), title, female);
            }
            return english;
        }

        // ---- text from another machine (9L trap 2) ----------------------------------------------------------------------------------------------

        // The server answers an admin with an English line (a 0.1.1 client on a 0.1.2 server reads it as it is, and so does the console). The
        // receiver turns a line it recognises back into its own language; anything else shows as sent. What stands in a $1 hole (an id, a name and
        // title, a role, a file name) is shown as the server wrote it.
        private static Dictionary<string, string> _wireExact;
        private static List<KeyValuePair<string, Regex>> _wireTemplates;

        internal static string FromWire(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            try
            {
                if (_wireExact == null)
                {
                    var exact = new Dictionary<string, string>(StringComparer.Ordinal);
                    var list = new List<KeyValuePair<string, Regex>>();
                    var literal = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var kv in English)
                    {
                        if (!kv.Key.StartsWith(WirePrefix, StringComparison.Ordinal)) continue;
                        if (kv.Value.IndexOf('$') < 0)
                        {
                            exact[kv.Value] = kv.Key;
                            continue;
                        }
                        string pattern = "^" + Regex.Escape(kv.Value) + "$";
                        int holes = 0;
                        for (int i = 1; i <= 9; i++)
                        {
                            string hole = Regex.Escape("$" + i);
                            if (pattern.IndexOf(hole, StringComparison.Ordinal) < 0) continue;
                            pattern = pattern.Replace(hole, "(?<w" + i + ">.*?)");
                            holes++;
                        }
                        list.Add(new KeyValuePair<string, Regex>(kv.Key, new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Singleline)));
                        literal[kv.Key] = kv.Value.Length - 2 * holes;
                    }
                    // the line with the most words of its own first: "Removed $1: $2 (not seeded yet)." before "Removed $1: $2."
                    list.Sort((a, b) => literal[b.Key] != literal[a.Key] ? literal[b.Key].CompareTo(literal[a.Key]) : string.CompareOrdinal(a.Key, b.Key));
                    _wireTemplates = list;
                    _wireExact = exact;
                }

                if (_wireExact.TryGetValue(text, out string exactKey))
                    return L(exactKey);

                foreach (KeyValuePair<string, Regex> t in _wireTemplates)
                {
                    Match m = t.Value.Match(text);
                    if (!m.Success) continue;
                    var words = new List<object>();
                    for (int i = 1; i <= 9 && m.Groups["w" + i].Success; i++)
                        words.Add(m.Groups["w" + i].Value);
                    return L(t.Key, words.ToArray());
                }
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[localization] a line from the server was shown as sent: {e.Message}");
            }

            return text;
        }
    }

    internal static class PeonsLocalization
    {
        internal const string ResourcePrefix = "PeonsPeasants.Translations.";
        internal const string TemplateFile = "TEMPLATE-English.json";
        internal static string OverrideDir => Path.Combine(Paths.ConfigPath, "PeonsPeasants", "Translations");

        /// <summary>Every language the mod knows and its words: English, the built-in nine, and the player's overrides.</summary>
        internal static readonly Dictionary<string, Dictionary<string, string>> Languages =
            new Dictionary<string, Dictionary<string, string>>();

        /// <summary>Languages and token counts loaded, for the log and the test driver.</summary>
        internal static readonly Dictionary<string, int> Loaded = new Dictionary<string, int>();

        private static readonly AccessTools.FieldRef<Localization, Dictionary<string, string>> Translations =
            AccessTools.FieldRefAccess<Localization, Dictionary<string, string>>("m_translations");

        private static bool _setUp;

        /// <summary>
        /// From Plugin.Awake: reads the built-in and the override files once, and gives the words to a Localization that is already up (a later one
        /// gets them from the SetupLanguage postfix). Harmless on a dedicated server: Localization.instance is never touched (its getter BUILDS one
        /// when there is none), only the private m_instance is read, and nothing is done when it is null.
        /// </summary>
        internal static void Init()
        {
            Setup();
            var loc = AccessTools.Field(typeof(Localization), "m_instance")?.GetValue(null) as Localization;
            if (loc != null)
                Apply(loc, loc.GetSelectedLanguage());
        }

        private static void Setup()
        {
            if (_setUp)
                return;
            _setUp = true;

            Languages.Clear();
            Languages["English"] = new Dictionary<string, string>(PeonsText.English);

            try { LoadEmbedded(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"[localization] built-in translations not loaded (English stays): {e.Message}"); }

            try { LoadOverrides(); }
            catch (Exception e) { Plugin.Log?.LogWarning($"[localization] translation overrides not loaded: {e.Message}"); }

            Loaded.Clear();
            var parts = new List<string>();
            foreach (var kv in Languages)
            {
                Loaded[kv.Key] = kv.Value.Count;
                parts.Add($"{kv.Key} {kv.Value.Count}");
            }
            Plugin.Log?.LogInfo($"Localization: {Loaded.Count} languages ({string.Join(", ", parts)}) of {PeonsText.English.Count} tokens.");

            WriteTemplate();
        }

        /// <summary>The words for <paramref name="language"/>: English, then the language on top.</summary>
        internal static Dictionary<string, string> WordsFor(string language)
        {
            if (!_setUp)
                Setup();

            var words = new Dictionary<string, string>(PeonsText.English);
            if (!string.IsNullOrEmpty(language) && language != "English" && Languages.TryGetValue(language, out var lang))
                foreach (var kv in lang)
                    words[kv.Key] = kv.Value;
            else if (Languages.TryGetValue("English", out var en))
                foreach (var kv in en)
                    words[kv.Key] = kv.Value;   // an English override file
            return words;
        }

        /// <summary>From the Localization.SetupLanguage postfix, and from Init: puts the mod's words for <paramref name="language"/> into the game's
        /// dictionary and empties its cache.</summary>
        internal static void Apply(Localization loc, string language)
        {
            if (!_setUp)
                Setup();

            if (string.IsNullOrEmpty(language))
                language = PeonsText.Language;

            Dictionary<string, string> words = WordsFor(language);
            PeonsText.SetCurrent(language, words);

            if (loc == null)
                return;

            try
            {
                Dictionary<string, string> map = Translations(loc);
                foreach (var kv in words)
                    map[kv.Key] = kv.Value;

                // Localize keeps an LRU cache of what it has already translated: without a flush a word it met in the old language stays in it.
                object cache = AccessTools.Field(typeof(Localization), "m_cache")?.GetValue(loc);
                cache?.GetType().GetMethod("EvictAll")?.Invoke(cache, null);
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[localization] could not add the mod's words to the game's: {e.Message}");
            }
        }

        private static void LoadEmbedded()
        {
            Assembly asm = typeof(PeonsLocalization).Assembly;
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.Ordinal))
                    continue;
                string lang = name.Substring(ResourcePrefix.Length, name.Length - ResourcePrefix.Length - ".json".Length);
                try
                {
                    using (Stream s = asm.GetManifestResourceStream(name))
                    {
                        if (s == null) continue;
                        using (var r = new StreamReader(s, Encoding.UTF8))
                            Merge(lang, r.ReadToEnd(), "built-in " + lang);
                    }
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogWarning($"[localization] built-in {lang} translation skipped: {e.Message}");
                }
            }
        }

        private static void LoadOverrides()
        {
            string root = OverrideDir;
            if (!Directory.Exists(root))
                return;

            foreach (string dir in Directory.GetDirectories(root))
            {
                string lang = Path.GetFileName(dir);
                foreach (string file in Directory.GetFiles(dir, "*.json"))
                {
                    try
                    {
                        Merge(lang, File.ReadAllText(file, Encoding.UTF8), file);
                        Plugin.Log?.LogInfo($"Translation override loaded: {lang}/{Path.GetFileName(file)}");
                    }
                    catch (Exception e)
                    {
                        Plugin.Log?.LogWarning($"Translation override {file} skipped: {e.Message}");
                    }
                }
            }
        }

        private static void Merge(string lang, string json, string source)
        {
            if (string.IsNullOrEmpty(lang) || !char.IsUpper(lang[0]))
            {
                Plugin.Log?.LogWarning($"{source}: '{lang}' is not a Valheim language name (e.g. German, Portuguese_Brazilian); skipped.");
                return;
            }

            Dictionary<string, string> parsed = FlatJson.Parse(json);
            if (!Languages.TryGetValue(lang, out var words))
                Languages[lang] = words = new Dictionary<string, string>();

            int unknown = 0;
            foreach (var kv in parsed)
            {
                string key = kv.Key.TrimStart('$');
                if (string.IsNullOrEmpty(kv.Value)) continue;            // empty = "not translated yet": English shows
                if (!PeonsText.English.ContainsKey(key)) { unknown++; continue; }
                words[key] = kv.Value;
            }
            if (unknown > 0)
                Plugin.Log?.LogWarning($"{source}: {unknown} unknown key(s) ignored.");
        }

        // The current English source next to the overrides, for anyone writing a translation. It sits at the folder's top level, where nothing is
        // loaded from, and is rewritten only when the English changed.
        private static void WriteTemplate()
        {
            try
            {
                string text = FlatJson.Write(PeonsText.English);
                string path = Path.Combine(OverrideDir, TemplateFile);
                if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text)
                    return;
                Directory.CreateDirectory(OverrideDir);
                File.WriteAllText(path, text, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Plugin.Log?.LogWarning($"[localization] translation template not written (non-fatal): {e.Message}");
            }
        }

        /// <summary>The game's language was set up (at load, and on every change in the settings): the mod's words go in after the game's own.
        /// SetLanguage clears the game's dictionary first, so English is written again every time: that is the fallback.</summary>
        [HarmonyPatch(typeof(Localization), nameof(Localization.SetupLanguage))]
        internal static class SetupLanguagePatch
        {
            private static void Postfix(Localization __instance, string language)
            {
                try
                {
                    Apply(__instance, language);
                }
                catch (Exception e)
                {
                    Plugin.Log?.LogWarning($"[localization] {e.Message}");
                }
            }
        }
    }

    /// <summary>
    /// A JSON object of string values, nothing more: what a translation file is (copied from Njord, so the loader needs no JSON library). Anything
    /// else (a nested object, a number, a trailing comma) is an error, and the file is skipped with a warning.
    /// </summary>
    internal static class FlatJson
    {
        internal static Dictionary<string, string> Parse(string json)
        {
            var result = new Dictionary<string, string>();
            int i = 0;
            if (json == null) throw new FormatException("empty file");
            if (json.Length > 0 && json[0] == '﻿') i++;   // a BOM is tolerated here; check_translations refuses it in the repo

            Skip(json, ref i);
            Expect(json, ref i, '{');
            Skip(json, ref i);
            if (Peek(json, i) == '}') { i++; return End(json, i, result); }

            while (true)
            {
                Skip(json, ref i);
                string key = ReadString(json, ref i);
                Skip(json, ref i);
                Expect(json, ref i, ':');
                Skip(json, ref i);
                string value = ReadString(json, ref i);
                result[key] = value;
                Skip(json, ref i);
                char c = Peek(json, i);
                if (c == ',') { i++; continue; }
                if (c == '}') { i++; return End(json, i, result); }
                throw new FormatException($"',' or '}}' expected at character {i}");
            }
        }

        private static Dictionary<string, string> End(string json, int i, Dictionary<string, string> result)
        {
            Skip(json, ref i);
            if (i < json.Length) throw new FormatException($"text after the closing '}}' at character {i}");
            return result;
        }

        private static char Peek(string s, int i) => i < s.Length ? s[i] : '\0';

        private static void Skip(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static void Expect(string s, ref int i, char c)
        {
            if (Peek(s, i) != c) throw new FormatException($"'{c}' expected at character {i}");
            i++;
        }

        private static string ReadString(string s, ref int i)
        {
            Expect(s, ref i, '"');
            var sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw new FormatException("a string never ends");
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw new FormatException("a string never ends");
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("a \\u escape is cut short");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new FormatException($"unknown escape \\{e} at character {i - 1}");
                }
            }
        }

        internal static string Write(Dictionary<string, string> words)
        {
            var sb = new StringBuilder("{\n");
            int n = 0;
            foreach (var kv in words)
            {
                sb.Append("  ").Append(Quote(kv.Key)).Append(": ").Append(Quote(kv.Value));
                sb.Append(++n < words.Count ? ",\n" : "\n");
            }
            return sb.Append("}\n").ToString();
        }

        private static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
