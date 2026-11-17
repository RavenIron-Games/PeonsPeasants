using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace PeonsPeasants
{
    // THE PLAYER'S WHOLE PACK, AS THE TOWN'S PEOPLE SEE IT: the inventory, then the inside of every Smoothbrain backpack carried in it, worn or
    // not. Backpacks keeps a backpack's contents in the backpack item's own Inventory (Backpacks.ItemContainer, an ItemDataManager entry), which
    // Player.GetInventory() never lists, so a vendor would see none of it. Reached by reflection (this mod has no build reference to Backpacks): without the mod, the inventory only.
    // What is taken out of a backpack is saved back into the backpack item (ItemContainer.Save), as Backpacks' own API.DeleteItemsFromBackpacks does.
    // Bought goods still go to the inventory: room is counted there only.
    internal static class PackReach
    {
        internal sealed class Bag
        {
            internal Inventory Inv;

            /// <summary>The Backpacks.ItemContainer behind a backpack's inside; null for the player's own inventory.</summary>
            internal object Container;

            internal bool IsBackpack => Container != null;
        }

        private static bool s_tried;
        private static MethodInfo s_data;          // ItemDataManager.ItemExtensions.Data(this ItemDrop.ItemData)
        private static MethodInfo s_get;           // ItemDataManager.ItemInfo.Get<Backpacks.ItemContainer>(string)
        private static FieldInfo s_inventory;      // Backpacks.ItemContainer.Inventory
        private static MethodInfo s_canRemove;     // Backpacks.ItemContainer.CanRemoveItem(ItemData)
        private static MethodInfo s_remove;        // Backpacks.ItemContainer.RemoveItem(ItemData): the container's say before an item leaves
        private static MethodInfo s_save;          // Backpacks.ItemContainer.Save()
        private static bool s_warned;

        private static bool Ready()
        {
            if (s_tried) return s_get != null;
            s_tried = true;
            try
            {
                Type container = AccessTools.TypeByName("Backpacks.ItemContainer");
                // ItemDataManager from Backpacks' OWN assembly: several mods merge their own copy of it (Jewelcrafting and other Smoothbrain mods),
                // and another copy's ItemInfo.Get<Backpacks.ItemContainer> throws ("class not inheriting from ItemData"): the 2026-10-19 walk found
                // that with TypeByName, which returns the first copy loaded
                Type ext = container?.Assembly.GetType("ItemDataManager.ItemExtensions");
                Type info = container?.Assembly.GetType("ItemDataManager.ItemInfo");
                if (container == null || ext == null || info == null) return false;   // no Backpacks mod: nothing to reach
                s_data = AccessTools.Method(ext, "Data", new[] { typeof(ItemDrop.ItemData) });
                MethodInfo get = AccessTools.Method(info, "Get", new[] { typeof(string) });
                s_inventory = AccessTools.Field(container, "Inventory");
                s_canRemove = AccessTools.Method(container, "CanRemoveItem", new[] { typeof(ItemDrop.ItemData) });
                s_remove = AccessTools.Method(container, "RemoveItem", new[] { typeof(ItemDrop.ItemData) });
                s_save = AccessTools.Method(container, "Save", Type.EmptyTypes);
                if (s_data == null || get == null || !get.IsGenericMethodDefinition || s_inventory == null || s_save == null)
                {
                    Plugin.Log.LogWarning("[pack] this Backpacks has no ItemContainer as 1.3.10 has it: backpack contents stay out of the town's reach");
                    return false;
                }
                s_get = get.MakeGenericMethod(container);
                Plugin.Log.LogInfo("[pack] Backpacks found: the vendors also reach into carried backpacks");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[pack] Backpacks could not be reached ({e.Message}): backpack contents stay out of the town's reach");
                s_get = null;
                return false;
            }
        }

        /// <summary>The inventory first, then each carried backpack's inside, in pack order.</summary>
        internal static List<Bag> Bags(Inventory inv)
        {
            var bags = new List<Bag>();
            if (inv == null) return bags;
            bags.Add(new Bag { Inv = inv });
            if (!Ready()) return bags;
            try
            {
                foreach (ItemDrop.ItemData item in inv.GetAllItems())
                {
                    if (item == null) continue;
                    object c = s_get.Invoke(s_data.Invoke(null, new object[] { item }), new object[] { "" });
                    if (c == null) continue;
                    var inside = s_inventory.GetValue(c) as Inventory;
                    if (inside != null && inside != inv) bags.Add(new Bag { Inv = inside, Container = c });
                }
            }
            catch (Exception e)
            {
                Exception inner = e.InnerException ?? e;
                if (!s_warned) Plugin.Log.LogWarning($"[pack] a backpack could not be read ({inner.GetType().Name}: {inner.Message}): only the inventory is counted");
                s_warned = true;
                bags.RemoveRange(1, bags.Count - 1);
            }
            return bags;
        }

        /// <summary>Every item the town may see, with the bag it lies in: the inventory's first, then the backpacks'.</summary>
        internal static IEnumerable<KeyValuePair<Bag, ItemDrop.ItemData>> Items(Inventory inv)
        {
            foreach (Bag b in Bags(inv))
                foreach (ItemDrop.ItemData it in new List<ItemDrop.ItemData>(b.Inv.GetAllItems()))
                    if (it != null && (!b.IsBackpack || MayTake(b, it))) yield return new KeyValuePair<Bag, ItemDrop.ItemData>(b, it);
        }

        /// <summary>The bag that still holds this very item (for a caller that keeps item references between frames), or null.</summary>
        internal static Bag Holder(Inventory inv, ItemDrop.ItemData item)
        {
            if (item == null) return null;
            foreach (Bag b in Bags(inv))
                if (b.Inv.ContainsItem(item)) return b;
            return null;
        }

        /// <summary>Takes <paramref name="count"/> of one stack out of whichever bag holds it, and saves the backpack it came from.</summary>
        internal static bool Remove(Bag bag, ItemDrop.ItemData item, int count)
        {
            if (bag == null || item == null || count < 1) return false;
            if (!bag.IsBackpack)
            {
                if (count >= item.m_stack) bag.Inv.RemoveItem(item);
                else bag.Inv.RemoveItem(item, count);
                return true;
            }
            if (!MayTake(bag, item)) return false;
            try
            {
                if (count >= item.m_stack)
                {
                    if (s_remove != null && !(bool)s_remove.Invoke(bag.Container, new object[] { item })) return false;
                    bag.Inv.RemoveItem(item);
                }
                else bag.Inv.RemoveItem(item, count);
                return true;
            }
            finally
            {
                Save(bag);
            }
        }

        private static bool MayTake(Bag bag, ItemDrop.ItemData item)
        {
            try
            {
                return s_canRemove == null || (bool)s_canRemove.Invoke(bag.Container, new object[] { item });
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Save(Bag bag)
        {
            try
            {
                s_save.Invoke(bag.Container, null);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"[pack] a backpack could not be saved after a hand-over: {e.Message}");
            }
        }
    }
}
