#nullable disable
namespace PeonsPeasants.Npcs
{
    // THE GENERIC TOWNSFOLK'S NAMES. A townsperson the routes file adds (RouteExtra) with no name of its own is given one of these: plain Norse and
    // old village first names, our own list. Chosen from the NPC's id with BodyChoice's stable hash, so the same townsperson has the same name on every
    // load and every machine. Pure, shared with the off-game harness.
    internal static class TownsfolkNames
    {
        internal static readonly string[] Men =
        {
            "Arne", "Asger", "Aslak", "Bjarne", "Bodvar", "Brand", "Dagfinn", "Eilif", "Einar", "Erling", "Eskil", "Eyvind", "Finnr", "Frode", "Geir", "Gorm",
            "Grim", "Gunnar", "Haakon", "Halfdan", "Hallvard", "Harald", "Helge", "Hjalmar", "Ingvar", "Ivar", "Jarle", "Kettil", "Knut", "Leif", "Magnar",
            "Njal", "Odd", "Olaf", "Orm", "Ragnar", "Rolf", "Sigurd", "Sindre", "Snorri", "Steinar", "Svein", "Thorald", "Torstein", "Trygve", "Ulf", "Vidar",
            "Alard", "Bennet", "Colin", "Edric", "Godwin", "Hamon", "Jocelin", "Osric", "Piers", "Robin", "Walter", "Wat",
        };

        internal static readonly string[] Women =
        {
            "Aase", "Alfhild", "Astrid", "Bergljot", "Bodil", "Dagny", "Eir", "Embla", "Freydis", "Frida", "Gerd", "Gro", "Gudrun", "Gunhild", "Halla",
            "Helga", "Hilde", "Ingeborg", "Ingrid", "Jorunn", "Kari", "Liv", "Magnhild", "Ragna", "Ragnhild", "Rannveig", "Runa", "Sigrid", "Signy", "Solveig",
            "Svanhild", "Thora", "Thyra", "Tove", "Turid", "Ulla", "Unn", "Vigdis", "Yrsa",
            "Agnes", "Alys", "Beatrix", "Edith", "Elswith", "Emma", "Isolde", "Joan", "Mabel", "Matilda", "Maud", "Rose", "Sibyl",
        };

        /// <summary>A name for a townsperson, the same for the same id every time.</summary>
        internal static string For(string id, bool female)
        {
            string[] names = female ? Women : Men;
            return names[BodyChoice.Hash(id ?? "") % (uint)names.Length];
        }
    }
}
