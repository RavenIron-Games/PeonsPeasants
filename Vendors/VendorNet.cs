using System;
using System.Collections.Generic;

namespace PeonsPeasants.Vendors
{
    // What the store sends over the wire. The server owns every vendor's shelf and purse, so every player sees the same stock; a player's own bag
    // is changed on the player's machine, only after the server has said yes to the deal (ask, then apply).
    //   client -> server  OpenRpc   (npc id)                           the window is opening: send me this vendor's shelf
    //   server -> client  ShelfRpc  ShopShelf                          the shelf as it is now, for this player
    //   client -> server  DealRpc   ShopDeal                           buy and sell these, at the prices I was shown
    //   server -> client  AnswerRpc ShopAnswer                         yes (with the coins that change hands) or why not, and the shelf after it
    internal sealed class ShelfLine
    {
        public string Prefab = "";
        public int Price;   // 0: not for sale here (above the town's tier, or a list it only buys from)
        public int Stock;   // on the shelf now
        public int Pays;    // what it pays for one of yours; 0: it does not buy them
    }

    internal sealed class ShopShelf
    {
        public string NpcId = "";
        public string Title = "";
        public string Tier = "";
        public int Purse;
        public double RestockInSeconds;
        public List<ShelfLine> Lines = new List<ShelfLine>();

        internal ZPackage Pack()
        {
            var p = new ZPackage();
            p.Write(1);
            p.Write(NpcId);
            p.Write(Title);
            p.Write(Tier);
            p.Write(Purse);
            p.Write(RestockInSeconds);
            p.Write(Lines.Count);
            foreach (ShelfLine l in Lines)
            {
                p.Write(l.Prefab);
                p.Write(l.Price);
                p.Write(l.Stock);
                p.Write(l.Pays);
            }
            return p;
        }

        internal static ShopShelf Read(ZPackage p)
        {
            if (p.ReadInt() != 1) return null;
            var s = new ShopShelf { NpcId = p.ReadString(), Title = p.ReadString(), Tier = p.ReadString(), Purse = p.ReadInt(), RestockInSeconds = p.ReadDouble() };
            int n = p.ReadInt();
            for (int i = 0; i < n; i++) s.Lines.Add(new ShelfLine { Prefab = p.ReadString(), Price = p.ReadInt(), Stock = p.ReadInt(), Pays = p.ReadInt() });
            return s;
        }
    }

    internal sealed class DealLine
    {
        public string Prefab = "";
        public int Count;
        public int Unit;    // the unit price the player was shown (a buy's price, a sale's pay): the server refuses the deal if it has moved
    }

    internal sealed class ShopDeal
    {
        public const int MaxLines = 16;
        public string NpcId = "";
        public int Nonce;
        public List<DealLine> Buy = new List<DealLine>();
        public List<DealLine> Sell = new List<DealLine>();

        internal long BuyTotal { get { long t = 0; foreach (DealLine l in Buy) t += (long)l.Count * l.Unit; return t; } }
        internal long SellTotal { get { long t = 0; foreach (DealLine l in Sell) t += (long)l.Count * l.Unit; return t; } }

        internal ZPackage Pack()
        {
            var p = new ZPackage();
            p.Write(1);
            p.Write(NpcId);
            p.Write(Nonce);
            WriteLines(p, Buy);
            WriteLines(p, Sell);
            return p;
        }

        internal static ShopDeal Read(ZPackage p)
        {
            if (p.ReadInt() != 1) return null;
            var d = new ShopDeal { NpcId = p.ReadString(), Nonce = p.ReadInt() };
            if (!ReadLines(p, d.Buy) || !ReadLines(p, d.Sell)) return null;
            return d;
        }

        internal static void WriteLines(ZPackage p, List<DealLine> lines)
        {
            p.Write(lines.Count);
            foreach (DealLine l in lines)
            {
                p.Write(l.Prefab);
                p.Write(l.Count);
                p.Write(l.Unit);
            }
        }

        internal static bool ReadLines(ZPackage p, List<DealLine> into)
        {
            int n = p.ReadInt();
            if (n < 0 || n > MaxLines) return false;
            for (int i = 0; i < n; i++) into.Add(new DealLine { Prefab = p.ReadString(), Count = p.ReadInt(), Unit = p.ReadInt() });
            return true;
        }
    }

    internal sealed class ShopAnswer
    {
        public int Nonce;
        public string Reason = "";   // "" = yes; else one of the Refusal words below
        public int CoinsDelta;       // coins the player gets (+) or pays (-)
        public List<DealLine> Buy = new List<DealLine>();
        public List<DealLine> Sell = new List<DealLine>();
        public ShopShelf Shelf;      // the shelf after the deal (or as it is, when refused)

        internal bool Ok => Reason.Length == 0;

        internal ZPackage Pack()
        {
            var p = new ZPackage();
            p.Write(1);
            p.Write(Nonce);
            p.Write(Reason);
            p.Write(CoinsDelta);
            ShopDeal.WriteLines(p, Buy);
            ShopDeal.WriteLines(p, Sell);
            p.Write(Shelf != null);
            if (Shelf != null) p.Write(Shelf.Pack());
            return p;
        }

        internal static ShopAnswer Read(ZPackage p)
        {
            if (p.ReadInt() != 1) return null;
            var a = new ShopAnswer { Nonce = p.ReadInt(), Reason = p.ReadString(), CoinsDelta = p.ReadInt() };
            if (!ShopDeal.ReadLines(p, a.Buy) || !ShopDeal.ReadLines(p, a.Sell)) return null;
            if (p.ReadBool()) a.Shelf = ShopShelf.Read(p.ReadPackage());
            return a;
        }
    }

    internal static class VendorNet
    {
        internal const string OpenRpc = "PeonsPeasants_ShopOpen";
        internal const string ShelfRpc = "PeonsPeasants_ShopShelf";
        internal const string DealRpc = "PeonsPeasants_ShopDeal";
        internal const string AnswerRpc = "PeonsPeasants_ShopAnswer";

        // the server's refusals, said in the vendor's own words by the window (VendorWindow.Words)
        internal const string NoShop = "no_shop", NotSold = "not_sold", SoldOut = "sold_out", PriceMoved = "price_moved", NotBought = "not_bought",
                              PurseEmpty = "purse_empty", BadDeal = "bad_deal", Off = "off";

        private static ZRoutedRpc _registeredOn;

        // every machine registers all four (a host is both ends); each handler checks which end it is. Called from the plugin's Update: a new
        // ZRoutedRpc comes with every world session
        internal static void EnsureRegistered()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc == null || ReferenceEquals(rpc, _registeredOn)) return;
            _registeredOn = rpc;
            try
            {
                rpc.Register<ZPackage>(OpenRpc, VendorServer.RPC_Open);
                rpc.Register<ZPackage>(DealRpc, VendorServer.RPC_Deal);
                rpc.Register<ZPackage>(ShelfRpc, VendorClient.RPC_Shelf);
                rpc.Register<ZPackage>(AnswerRpc, VendorClient.RPC_Answer);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"[vendors] the store's RPCs: register failed: {e.Message}");
            }
        }
    }
}
