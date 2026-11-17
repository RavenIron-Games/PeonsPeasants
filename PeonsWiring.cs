namespace PeonsPeasants
{
    // WHERE THE NPCS MEET THE STORE. The town NPCs (Npcs/) and the store (Vendors/) build and run apart; this is the one place that joins them: a
    // townsperson whose role keeps a shop (peonspeasants-vendors.json), with the shops on, opens its store on the use key. PeonsNpcs asks here after
    // (plain use key) or before (alternate use key) another mod's InteractHandler, so a mod that plugs in (quests, a bank) can still take precedence.
    internal static class PeonsWiring
    {
        /// <summary>A town NPC whose role keeps a shop, with the shops on.</summary>
        internal static bool Shop(NpcRef n) => n != null && PeonsConfig.Vendors.Value && Vendors.VendorTable.HasShop(n.Role);

        /// <summary>Opens the NPC's store when it keeps one; false when it does not.</summary>
        internal static bool TryOpenShop(NpcRef n)
        {
            if (!Shop(n)) return false;
            Vendors.VendorWindow.Open(n);
            return true;
        }
    }
}
