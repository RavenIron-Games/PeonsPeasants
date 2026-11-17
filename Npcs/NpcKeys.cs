namespace PeonsPeasants.Npcs
{
    // The ZDO keys a town NPC carries, and the names of its prefabs. Both are PERMANENT once a world has been saved with them: a saved ZDO holds its
    // prefab's hash, and a prefab that a world's save names but the game does not register is destroyed on a host (ZNetScene.CreateObjectsSorted).
    // So a prefab is never renamed and never dropped; add a new one instead.
    internal static class NpcKeys
    {
        // prefabs: the stander is a clone of Haldor's body (a man) or Hildir's (a woman), see NpcPrefabs
        internal const string Stander = "PeonsPeasants_Stander";
        internal const string StanderFemale = "PeonsPeasants_StanderFemale";

        // keys, as strings (ZDO.Set / GetString hash them)
        internal const string Id = "PeonsPeasants_NpcId";           // the stable id, unique in the world: "harbourtown.towncrier", "harbourtown.baker.2"
        internal const string Name = "PeonsPeasants_Name";          // the first name ("Aslak")
        internal const string Title = "PeonsPeasants_Title";        // the label under it ("the town crier")
        internal const string Role = "PeonsPeasants_Role";          // the role name ("TownCrier", "Baker"): the vendor table keys its shops by it
        internal const string Town = "PeonsPeasants_Town";          // the town's id ("harbourtown")
        internal const string Body = "PeonsPeasants_Body";          // the body the NPC wants ("commoner_f", "smith_m"): NpcBodies.Apply
        internal const string Rev = "PeonsPeasants_Rev";            // the revision of the NPC file that made it
        internal const string Family = "PeonsPeasants_Family";      // the role's family ("Guildmaster")
        internal const string Female = "PeonsPeasants_Female";
        internal const string Ground = "PeonsPeasants_Ground";      // what the post stands on: "floor" (a town floor piece), "fixed" (a height the file gives) or "terrain" (the ground)
        internal const string Test = "PeonsPeasants_NpcTest";       // made by an admin command, not by the NPC table
        internal const string Extra = "PeonsPeasants_NpcExtra";     // a generic townsperson the routes file adds (NpcMotion), not one of the table's: removed again when the setting goes off

        // how a stander moves about (NpcMotion writes them from the table's ranges, NpcStroll reads them; no key: it stands where it is)
        internal const string RoamRev = "PeonsPeasants_RoamRev";    // the revision of the rules that wrote the keys below (RoamRules.Revision); 0 or none: not given yet
        internal const string RoamKind = "PeonsPeasants_RoamKind";  // 1 pace (a shopkeeper about its shop), 2 wander (a hireling, a farmer about the town), 3 town wanderer (the whole town's streets), 4 world walker (the roads between towns)
        internal const string Roam = "PeonsPeasants_Roam";          // how far from its home it goes, in metres, as the table's walking range gives it (the settings may cut it)
        internal const string RoamHome = "PeonsPeasants_RoamHome";  // its home, world metres: where the table put its post
        internal const string RouteGoal = "PeonsPeasants_RouteGoal"; // a world walker's next town (its id), written by the server as it plans the walker's road; "" while it rests
        internal const string RoamVel = "PeonsPeasants_RoamVel";    // its walking velocity, written by whoever moves it, so the others can draw it between updates
    }
}
