using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using SharedUI;
using UnityEngine;

namespace PeonsPeasants.Vendors
{
    // THE STORE WINDOW, on the shared gilt theme with a bronze metal, a 40% translucent backdrop and brighter text: the vendor's wares on the left
    // (stock and price), the player's goods it buys on the right (how many you carry, what it pays), and below them a tray of fixed height, YOU GET
    // beside YOU GIVE, each line with a count box, "all" and x, then one balance line and Confirm. A click stages one, Shift five, Ctrl twenty; a
    // right-click takes one back. It closes on Escape, Use, Tab or M, when the player dies, walks more than 5 m from the vendor, or another of the
    // game's screens opens. The window renders the server's shelf and sends deals; it never decides a price (VendorServer does).
    //
    // 9L: every word it draws comes from the mod's own lookup (PeonsText.L, the current language's dictionary), not Localization.Localize: no
    // cache churn every frame, and a name with a "$" in it is never read as a token. The server's refusal words (VendorNet) and the title it
    // sends stay English on the wire and are put into the player's language here (Words, PeonsText.PersonFromEnglish).
    //
    // MENUS SCHEMA v2.2 (libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md; ported 2026-12-14 at the lead's ruling, S1). Framing A, the gilt frame,
    // as before. The window code is copied from Fatty 1.4.1's UI/FattyWindow.cs (itself Njord 2.1.2's HUD/NjordWindow.cs), keeping this
    // store's own absolute layout inside the callback. Per rule:
    //   1 a real GUI.Window (GUIContent.none, GUIStyle.none); GiltFrameTheme.DrawWindow paints frame and title inside, window-local (Fatty).
    //   2 GUI.DragWindow over the whole window, the LAST call in the callback (Fatty).
    //   3 the spot in two LOCAL entries, Store X / Store Y (-1: centred), written once on release and on close, only when it changed (Fatty).
    //   4 clamped onto the screen every draw (Fatty's FitToScreen).
    //   5 never taller or wider than the screen: min(design, max(200, Screen.height)); the two lists scroll, the header, the tray and the
    //     button row stay put.
    //   6 a Close button at the bottom, Esc closes (Tick), and the footer says both (pp_shop_footer, in the frame's footer strip).
    //   7 floating tooltips: GUI.tooltip cleared as the callback's FIRST line (v2.2), every button carries a tip, the tip drawn LAST before
    //     DragWindow on its own dark backing (Fatty's DrawFloatingTooltip, with LastTipDrawn for the client autotest).
    //   8, 8b modal through vanilla's own gate: the StoreGui.IsVisible postfix (option (b), a shop), still "visible" the frame after it closes.
    //   9 it closes when the inventory, the map or the pause menu opens (Tick); 10 the mod's only window; 10b the Close flag is read at the
    //     start of the NEXT Draw; 11 every click that adds or removes controls is queued (Later) and run at the start of the next Draw, on any
    //     event; 12 it closes on death or beyond 5 m (Tick); 13 every word through PeonsText.L.
    internal static class VendorWindow
    {
        private const float CloseDistance = 5f;
        private const int TrayRows = 4;
        private const float TrayRowHeight = 26f;
        private const string CountBoxPrefix = "PeonsShop_count_";
        private const string HexDim = "#B8AE9A";

        private sealed class TrayLine
        {
            public string Prefab = "";
            public int Count;
        }

        private static bool s_open;
        private static int s_closedFrame = -10;
        private static string s_npcId = "", s_title = "";
        private static bool s_female;   // the vendor's sex: a title has a woman's form in most languages
        private static Vector3 s_at;   // where the vendor stands (it never leaves its post)
        private static ShopShelf s_shelf;
        private static readonly List<TrayLine> s_get = new List<TrayLine>(), s_give = new List<TrayLine>();
        private static readonly Dictionary<string, int> s_have = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> s_names = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Sprite> s_icons = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static int s_coins, s_awaiting, s_throws;
        private static float s_countAge, s_openedAt, s_awaitSince;
        private static string s_message = "";
        private static Rect s_rect, s_focusedBox;
        private static Vector2 s_scrollWares, s_scrollBuys, s_scrollGet, s_scrollGive;
        private static string s_editName = "", s_editText = "";
        private static bool s_fieldFocused;
        private static GUIStyle s_small, s_smallFrom, s_confirm, s_confirmFrom, s_wrapNote, s_wrapNoteFrom;
        private static readonly int WindowId = "PeonsPeasants_Store".GetStableHashCode();
        private static bool s_closeClicked, s_positionDirty;
        private static readonly List<Action> s_later = new List<Action>();
        private static GUIStyle s_statusStyle, s_statusFrom, s_tooltipStyle;
        private static Texture2D s_tooltipBg;
        /// <summary>The last tip the window drew on a Repaint, and its frame: for the client autotest's phase U.</summary>
        internal static string LastTipDrawn;
        internal static int LastTipFrame = -1;
        /// <summary>For tests: where the window is now (screen pixels, IMGUI's top-down).</summary>
        internal static Rect WindowRect => s_rect;
        /// <summary>For tests: Close clicked, as the button sets it (the window closes at its next Draw: rule 10b).</summary>
        internal static void ClickCloseForTest() { if (s_open) s_closeClicked = true; }

        internal static bool IsOpen => s_open;
        /// <summary>For tests: what the footer says now.</summary>
        internal static string Message => s_message;

        // ---- opening and closing -----------------------------------------------------------------------------------------------------------

        /// <summary>E on a vendor: the window opens at once with "..." and fills when the server's shelf arrives.</summary>
        internal static void Open(NpcRef npc)
        {
            if (npc == null) return;
            if (InventoryGui.IsVisible() || Minimap.IsOpen() || Menu.IsVisible() || global::Console.IsVisible()) return;
            s_npcId = npc.Id;
            s_female = npc.Female;
            s_title = PeonsText.Person(npc.Name, npc.Title, npc.Female);
            s_names.Clear();   // the items' names are kept in the language they were read in: read again, in case it changed
            s_at = npc.Position;
            s_shelf = null;
            s_get.Clear();
            s_give.Clear();
            s_awaiting = 0;
            s_message = "...";
            s_editName = s_editText = "";
            s_fieldFocused = false;
            s_scrollWares = s_scrollBuys = s_scrollGet = s_scrollGive = Vector2.zero;
            s_openedAt = Time.time;
            s_countAge = 1f;
            s_closeClicked = false;
            s_positionDirty = false;
            s_later.Clear();
            Size();
            float x = PeonsConfig.StoreX != null ? PeonsConfig.StoreX.Value : -1f, y = PeonsConfig.StoreY != null ? PeonsConfig.StoreY.Value : -1f;
            s_rect.x = x >= 0f ? x : Mathf.Round((Screen.width - s_rect.width) * 0.5f);
            s_rect.y = y >= 0f ? y : Mathf.Round((Screen.height - s_rect.height) * 0.5f);
            FitToScreen();
            s_open = true;
            VendorClient.AskShelf(npc.Id);
            if (PeonsConfig.VendorDiagnostics.Value) Plugin.Log.LogInfo($"[vendors] the store of {npc} opens");
        }

        internal static void Close(string why)
        {
            if (!s_open) return;
            s_open = false;
            s_closedFrame = Time.frameCount;
            SavePositionIfMoved();
            s_later.Clear();
            s_fieldFocused = false;
            GUIUtility.keyboardControl = 0;
            if (PeonsConfig.VendorDiagnostics.Value) Plugin.Log.LogInfo($"[vendors] the store closes: {why}");
        }

        // ---- the server's word ---------------------------------------------------------------------------------------------------------------

        internal static void OnShelf(ShopShelf s)
        {
            if (!s_open || s.NpcId != s_npcId) return;
            bool first = s_shelf == null;
            s_shelf = s;
            if (!string.IsNullOrEmpty(s.Title)) s_title = PeonsText.PersonFromEnglish(s.Title, s_female);   // the server sends the English name and title
            Clamp();
            if (first) s_message = Words("open");
        }

        internal static void OnAnswer(ShopAnswer a)
        {
            if (!s_open) return;
            if (a.Nonce == 0)
            {
                // the open request was refused (no shop here, the shops are off)
                if (a.Shelf == null) s_message = Words(a.Reason);
                return;
            }
            if (a.Nonce != s_awaiting) return;
            s_awaiting = 0;
            if (a.Shelf != null && a.Shelf.NpcId == s_npcId) s_shelf = a.Shelf;
            if (!a.Ok)
            {
                s_message = Words(a.Reason);
                Clamp();
                return;
            }
            Player p = Player.m_localPlayer;
            bool applied = p != null && VendorClient.Apply(p.GetInventory(), a);
            s_get.Clear();
            s_give.Clear();
            s_message = applied ? Words("done") : Words("bag_changed");
            s_countAge = 1f;
        }

        // ---- the Update side: the closing rules and the bag's counts -------------------------------------------------------------------------

        internal static void Tick(float dt)
        {
            if (!s_open) return;
            try
            {
                if (ZInput.GetKeyDown(KeyCode.Escape)) { Close("escape"); return; }
                if (!s_fieldFocused)
                {
                    // each key that closes the window is stood down, so it does not also open the inventory or the map in the same frame
                    if (Time.time - s_openedAt > 0.3f && ZInput.GetButtonDown("Use")) { ZInput.ResetButtonStatus("Use"); Close("use"); return; }
                    if (ZInput.GetButtonDown("Inventory")) { ZInput.ResetButtonStatus("Inventory"); Close("inventory"); return; }
                    if (ZInput.GetButtonDown("Map")) { ZInput.ResetButtonStatus("Map"); Close("map"); return; }
                }
                if (InventoryGui.IsVisible() || Minimap.IsOpen() || Menu.IsVisible()) { Close("another screen opened"); return; }
                Player p = Player.m_localPlayer;
                if (p == null || p.IsDead()) { Close("player gone"); return; }
                if (Vector3.Distance(p.transform.position, s_at) > CloseDistance) { Close("too far"); return; }
                if (s_awaiting != 0 && Time.time - s_awaitSince > 5f)
                {
                    s_awaiting = 0;
                    s_message = Words("no_answer");
                }
                s_countAge += dt;
                if (s_countAge >= 0.25f)
                {
                    s_countAge = 0f;
                    Recount(p.GetInventory());
                }
            }
            catch (Exception e)
            {
                if (s_throws++ < 3) Plugin.Log.LogError($"[vendors] the store's tick: {e}");
                Close("error");
            }
        }

        private static void Recount(Inventory inv)
        {
            s_have.Clear();
            s_coins = VendorClient.Count(inv, VendorClient.CoinsPrefab);
            if (s_shelf == null || inv == null) return;
            foreach (ShelfLine l in s_shelf.Lines)
                if (l.Pays > 0)
                {
                    int n = VendorClient.Count(inv, l.Prefab);
                    if (n > 0) s_have[l.Prefab] = n;
                }
        }

        private static int Has(string prefab) => s_have.TryGetValue(prefab, out int n) ? n : 0;

        private static ShelfLine Line(string prefab)
        {
            if (s_shelf == null) return null;
            foreach (ShelfLine l in s_shelf.Lines) if (l.Prefab == prefab) return l;
            return null;
        }

        // the tray follows the shelf: a sold-out ware or a good it no longer buys leaves it, a count above the stock or the bag comes down
        private static void Clamp()
        {
            s_get.RemoveAll(t => { ShelfLine l = Line(t.Prefab); if (l == null || l.Price <= 0 || l.Stock <= 0) return true; t.Count = Math.Min(t.Count, l.Stock); return t.Count < 1; });
            s_give.RemoveAll(t => { ShelfLine l = Line(t.Prefab); return l == null || l.Pays <= 0; });
        }

        // ---- the OnGUI side -----------------------------------------------------------------------------------------------------------------

        internal static void Draw()
        {
            if (!s_open) return;
            try
            {
                GiltFrameTheme.EnsureBuilt(Theme());
                // rule 10b: the callback of the last pass ran after that pass's Draw returned, so its flags are read here
                if (s_closeClicked) { s_closeClicked = false; Close("close button"); return; }
                // rule 11: what the last pass's clicks queued, run now (on any event), before this pass lays the controls out
                if (s_later.Count > 0)
                {
                    var run = s_later.ToArray();
                    s_later.Clear();
                    foreach (Action a in run) a();
                }
                Size();
                FitToScreen();
                Rect before = s_rect;
                s_rect = GUI.Window(WindowId, s_rect, DrawWindow, GUIContent.none, GUIStyle.none);
                if (s_rect.x != before.x || s_rect.y != before.y)
                {
                    FitToScreen();
                    s_positionDirty = true;
                }
                if (s_positionDirty && !Input.GetMouseButton(0)) SavePositionIfMoved();
            }
            catch (Exception e)
            {
                if (s_throws++ < 3) Plugin.Log.LogError($"[vendors] the store's window: {e}");
                GUI.enabled = true;
                Close("error");
            }
        }

        // the window's own pass (window-local coordinates): runs AFTER the OnGUI that called GUI.Window has returned (rule 10b)
        private static void DrawWindow(int id)
        {
            GUI.tooltip = string.Empty;          // rule 7 (v2.2): the ONE global tooltip string is cleared first, so no other window's tip is drawn here
            try
            {
                Rect win = new Rect(0f, 0f, s_rect.width, s_rect.height);
                Event ev = Event.current;
                if (s_fieldFocused && ev != null && ev.type == EventType.MouseDown && !s_focusedBox.Contains(ev.mousePosition)) GUIUtility.keyboardControl = 0;
                GiltFrameTheme.DrawWindow(win, s_title);
                Rect body = GiltFrameTheme.Body(win);
                float S(float v) => GiltFrameTheme.S(v);

                Rect header = new Rect(body.x, body.y, body.width, S(28f));
                GUI.Label(new Rect(header.x, header.y, S(220f), header.height), PeonsText.L("pp_shop_your_coins", s_coins), GiltFrameTheme.Value);
                if (s_shelf != null)
                {
                    GUI.Label(new Rect(header.x + S(230f), header.y, S(260f), header.height), PeonsText.L("pp_shop_purse", s_shelf.Purse), GiltFrameTheme.Value);
                    // 220 wide as it was, and wider to the left when a language's words need it
                    string restock = Restock(s_shelf.RestockInSeconds);
                    float restockW = Mathf.Max(S(220f), GiltFrameTheme.SubTitle.CalcSize(new GUIContent(restock)).x + S(4f));
                    GUI.Label(new Rect(body.xMax - restockW, header.y, restockW, header.height), restock, GiltFrameTheme.SubTitle);
                }

                float paneTop = header.yMax + S(8f);
                float trayH = S(30f) + TrayRows * S(TrayRowHeight) + S(6f);
                float buttonsH = S(28f);
                float statusH = S(26f);
                float paneH = Mathf.Max(S(60f), body.yMax - paneTop - trayH - statusH - buttonsH - S(26f));
                float gap = S(12f);
                float paneW = (body.width - gap) * 0.5f;
                Rect left = new Rect(body.x, paneTop, paneW, paneH);
                Rect right = new Rect(body.x + paneW + gap, paneTop, paneW, paneH);
                Rect tray = new Rect(body.x, left.yMax + S(8f), body.width, trayH);
                if (s_shelf == null) GUI.Label(new Rect(left.x, left.y, body.width, S(30f)), "...", GiltFrameTheme.Note);
                else
                {
                    DrawWares(left);
                    DrawBuys(right);
                    DrawTray(tray);
                }
                // the deal's own words (the server's answer, a refusal): a wrapped status line above the buttons (rule 6 keeps the footer for the hint)
                Rect status = new Rect(body.x, tray.yMax + S(4f), body.width, statusH);
                GUI.Label(status, s_awaiting != 0 ? "..." : s_message, StatusStyle());
                DrawButtons(new Rect(body.x, status.yMax + S(2f), body.width, buttonsH));
                // rule 6: the footer says how it closes and moves, in the frame's own footer strip
                GUI.Label(GiltFrameTheme.FooterLine(win), PeonsText.L("pp_shop_footer"), GiltFrameTheme.Footer);

                string focused = GUI.GetNameOfFocusedControl();
                s_fieldFocused = !string.IsNullOrEmpty(focused) && focused.StartsWith(CountBoxPrefix, StringComparison.Ordinal);
                if (s_fieldFocused && ev != null && ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter))
                {
                    GUIUtility.keyboardControl = 0;
                    s_fieldFocused = false;
                    s_editName = s_editText = "";
                    ev.Use();
                }

                DrawFloatingTooltip(win);
                // rule 2: LAST, over the whole window: only a press on empty panel (title, frame, labels, gaps) starts a drag
                GUI.DragWindow(new Rect(0f, 0f, win.width, win.height));
            }
            catch (Exception e)
            {
                if (s_throws++ < 3) Plugin.Log.LogError($"[vendors] the store's window: {e}");
                GUI.enabled = true;
                s_closeClicked = true;      // closed at the next Draw (rule 10b), never from inside the callback
            }
        }

        // ---- the window's own rules (copied from Fatty 1.4.1's UI/FattyWindow.cs) ---------------------------------------------------------------

        // rule 11: a click that adds or removes controls is run at the start of the next Draw, not inside the callback
        private static void Later(Action a) { if (a != null) s_later.Add(a); }

        // rule 5: the design size, never wider or taller than the screen (alt-tab can report a 0-sized screen for a frame)
        private static void Size()
        {
            if (Screen.width < 1 || Screen.height < 1) return;
            s_rect.width = Mathf.Min(GiltFrameTheme.S(980f), Mathf.Max(400f, Screen.width));
            s_rect.height = Mathf.Min(GiltFrameTheme.S(700f), Mathf.Max(200f, Screen.height));
        }

        // rule 4: kept on the screen; bounds ordered with Max so repeated application settles
        private static void FitToScreen()
        {
            if (Screen.width < 1 || Screen.height < 1) return;
            s_rect.x = Mathf.Clamp(s_rect.x, 0f, Mathf.Max(0f, Screen.width - s_rect.width));
            s_rect.y = Mathf.Clamp(s_rect.y, 0f, Mathf.Max(0f, Screen.height - s_rect.height));
        }

        // rule 3: written once, on release and on close, and only when the rounded value changed
        private static void SavePositionIfMoved()
        {
            if (!s_positionDirty) return;
            s_positionDirty = false;
            if (PeonsConfig.StoreX == null || PeonsConfig.StoreY == null) return;
            float nx = Mathf.Round(s_rect.x), ny = Mathf.Round(s_rect.y);
            if (PeonsConfig.StoreX.Value != nx) PeonsConfig.StoreX.Value = nx;
            if (PeonsConfig.StoreY.Value != ny) PeonsConfig.StoreY.Value = ny;
        }

        // rule 7: GUI.tooltip is filled only in the repaint pass AFTER the hovered control drew, so this runs last in the window. Window-local,
        // clamped inside the window, flipped above the cursor when there is no room below; its own dark backing and light text.
        private static void DrawFloatingTooltip(Rect win)
        {
            if (string.IsNullOrEmpty(GUI.tooltip)) return;
            if (Event.current.type == EventType.Repaint) { LastTipDrawn = GUI.tooltip; LastTipFrame = Time.frameCount; }
            if (s_tooltipStyle == null || s_tooltipBg == null || s_tooltipStyle.font != GiltFrameTheme.Note.font)
            {
                if (s_tooltipBg == null)
                {
                    s_tooltipBg = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                    s_tooltipBg.SetPixel(0, 0, new Color(0.10f, 0.08f, 0.05f, 0.97f));
                    s_tooltipBg.Apply();
                }
                s_tooltipStyle = new GUIStyle(GiltFrameTheme.Note) { wordWrap = true, padding = new RectOffset(9, 9, 7, 7) };
                s_tooltipStyle.normal.background = s_tooltipBg;
                s_tooltipStyle.normal.textColor = new Color(0.92f, 0.87f, 0.74f, 1f);
            }
            var content = new GUIContent(GUI.tooltip);
            float width = Mathf.Min(300f, win.width - 24f);
            float height = s_tooltipStyle.CalcHeight(content, width);
            Vector2 mouse = Event.current.mousePosition;
            var box = new Rect(mouse.x + 16f, mouse.y + 24f, width, height);
            if (box.xMax > win.width - 8f) box.x = Mathf.Max(8f, win.width - 8f - width);
            if (box.yMax > win.height - 8f) box.y = mouse.y - height - 10f;
            GUI.Label(box, content, s_tooltipStyle);
        }

        private static GUIStyle StatusStyle()
        {
            if (s_statusStyle == null || !ReferenceEquals(s_statusFrom, GiltFrameTheme.SubTitle))
            {
                s_statusFrom = GiltFrameTheme.SubTitle;
                s_statusStyle = new GUIStyle(GiltFrameTheme.SubTitle) { wordWrap = true, clipping = TextClipping.Clip };
            }
            return s_statusStyle;
        }

        // the store's look: bronze metal, a 0.4 backdrop and brighter text, set through the theme's own options
        private static ThemeOptions Theme()
        {
            ThemeOptions o = ThemeOptions.Default;
            o.Metal = new Color(0.66f, 0.48f, 0.26f, 1f);
            o.PanelOpacity = 0.4f;
            o.Text = new Color(0.97f, 0.94f, 0.86f, 1f);
            o.MutedText = new Color(0.78f, 0.74f, 0.64f, 1f);
            return o;
        }

        private static void DrawWares(Rect r)
        {
            float S(float v) => GiltFrameTheme.S(v);
            GUI.Label(new Rect(r.x, r.y, r.width - S(170f), S(22f)), PeonsText.L("pp_shop_wares"), GiltFrameTheme.Header);
            // one label over each column (9L: two words in one label would only line up in English); the scroll bar takes 16 of the well
            GUI.Label(new Rect(r.xMax - S(166f), r.y, S(72f), S(22f)), PeonsText.L("pp_shop_col_stock"), GiltFrameTheme.Key);
            GUI.Label(new Rect(r.xMax - S(92f), r.y, S(90f), S(22f)), PeonsText.L("pp_shop_col_price"), GiltFrameTheme.Key);
            Rect well = new Rect(r.x, r.y + S(24f), r.width, r.height - S(24f));
            GiltFrameTheme.DrawInset(well);
            float rowH = S(30f);
            var rows = new List<ShelfLine>();
            foreach (ShelfLine l in s_shelf.Lines) if (l.Price > 0) rows.Add(l);
            Rect view = new Rect(0, 0, well.width - S(16f), Mathf.Max(well.height, rows.Count * rowH));
            s_scrollWares = GUI.BeginScrollView(well, s_scrollWares, view);
            try
            {
                if (rows.Count == 0) NoteLabel(new Rect(S(8f), 0, view.width - S(16f), rowH), PeonsText.L("pp_shop_none_for_sale"));
                float y = 0f;
                foreach (ShelfLine l in rows)
                {
                    Rect line = new Rect(0, y, view.width, rowH);
                    if (RightClicked(line)) { int n = StageCount(); string pf = l.Prefab; Later(() => Unstage(s_get, pf, n)); }
                    bool clicked = GUI.Button(line, new GUIContent(string.Empty, PeonsText.L("pp_shop_row_buy_tip")), GiltFrameTheme.Row);
                    DrawIcon(new Rect(line.x + S(4f), line.y + S(2f), rowH - S(4f), rowH - S(4f)), l.Prefab);
                    GUI.Label(new Rect(line.x + rowH + S(6f), line.y, line.width - rowH - S(160f), rowH), Name(l.Prefab), GiltFrameTheme.Value);
                    GUI.Label(new Rect(line.xMax - S(150f), line.y, S(70f), rowH), l.Stock > 0 ? l.Stock.ToString(CultureInfo.InvariantCulture) : PeonsText.L("pp_shop_sold"), l.Stock > 0 ? GiltFrameTheme.Value : GiltFrameTheme.Key);
                    GUI.Label(new Rect(line.xMax - S(76f), line.y, S(70f), rowH), Coins(l.Price), GiltFrameTheme.Value);
                    if (clicked) { int n = StageCount(); ShelfLine sl = l; Later(() => StageBuy(sl, n)); }
                    y += rowH;
                }
            }
            finally { GUI.EndScrollView(); }
        }

        private static void DrawBuys(Rect r)
        {
            float S(float v) => GiltFrameTheme.S(v);
            GUI.Label(new Rect(r.x, r.y, r.width - S(170f), S(22f)), PeonsText.L("pp_shop_buys"), GiltFrameTheme.Header);
            GUI.Label(new Rect(r.xMax - S(166f), r.y, S(72f), S(22f)), PeonsText.L("pp_shop_col_have"), GiltFrameTheme.Key);
            GUI.Label(new Rect(r.xMax - S(92f), r.y, S(90f), S(22f)), PeonsText.L("pp_shop_col_pays"), GiltFrameTheme.Key);
            Rect well = new Rect(r.x, r.y + S(24f), r.width, r.height - S(24f));
            GiltFrameTheme.DrawInset(well);
            float rowH = S(30f);
            var rows = new List<ShelfLine>();
            foreach (ShelfLine l in s_shelf.Lines) if (l.Pays > 0 && Has(l.Prefab) > 0) rows.Add(l);
            Rect view = new Rect(0, 0, well.width - S(16f), Mathf.Max(well.height, rows.Count * rowH));
            s_scrollBuys = GUI.BeginScrollView(well, s_scrollBuys, view);
            try
            {
                if (rows.Count == 0) NoteLabel(new Rect(S(8f), 0, view.width - S(16f), rowH * 2f), PeonsText.L("pp_shop_carry_nothing"));
                float y = 0f;
                foreach (ShelfLine l in rows)
                {
                    Rect line = new Rect(0, y, view.width, rowH);
                    if (RightClicked(line)) { int n = StageCount(); string pf = l.Prefab; Later(() => Unstage(s_give, pf, n)); }
                    bool clicked = GUI.Button(line, new GUIContent(string.Empty, PeonsText.L("pp_shop_row_sell_tip")), GiltFrameTheme.Row);
                    DrawIcon(new Rect(line.x + S(4f), line.y + S(2f), rowH - S(4f), rowH - S(4f)), l.Prefab);
                    GUI.Label(new Rect(line.x + rowH + S(6f), line.y, line.width - rowH - S(160f), rowH), Name(l.Prefab), GiltFrameTheme.Value);
                    GUI.Label(new Rect(line.xMax - S(150f), line.y, S(70f), rowH), "x" + Has(l.Prefab), GiltFrameTheme.Value);
                    GUI.Label(new Rect(line.xMax - S(76f), line.y, S(70f), rowH), Coins(l.Pays), GiltFrameTheme.Value);
                    if (clicked) { int n = StageCount(); ShelfLine sl = l; Later(() => StageSell(sl, n)); }
                    y += rowH;
                }
            }
            finally { GUI.EndScrollView(); }
        }

        // ---- staging --------------------------------------------------------------------------------------------------------------------------

        private static int StageCount()
        {
            Event e = Event.current;
            return e != null && e.control ? 20 : e != null && e.shift ? 5 : 1;
        }

        private static bool RightClicked(Rect r)
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.MouseDown || e.button != 1 || !r.Contains(e.mousePosition)) return false;
            e.Use();
            return true;
        }

        private static TrayLine Find(List<TrayLine> side, string prefab)
        {
            foreach (TrayLine t in side) if (t.Prefab == prefab) return t;
            return null;
        }

        private static void StageBuy(ShelfLine l, int n)
        {
            if (l.Stock < 1) { s_message = Words("sold_out"); return; }
            TrayLine t = Find(s_get, l.Prefab);
            if (t == null)
            {
                if (s_get.Count >= ShopDeal.MaxLines) { s_message = Words("tray_full"); return; }
                t = new TrayLine { Prefab = l.Prefab };
                s_get.Add(t);
            }
            t.Count = Math.Min(t.Count + n, l.Stock);
        }

        private static void StageSell(ShelfLine l, int n)
        {
            int has = Has(l.Prefab);
            if (has < 1) { s_message = Words("missing_goods"); return; }
            TrayLine t = Find(s_give, l.Prefab);
            if (t == null)
            {
                if (s_give.Count >= ShopDeal.MaxLines) { s_message = Words("tray_full"); return; }
                t = new TrayLine { Prefab = l.Prefab };
                s_give.Add(t);
            }
            t.Count = Math.Min(t.Count + n, has);
        }

        private static void Unstage(List<TrayLine> side, string prefab, int n)
        {
            TrayLine t = Find(side, prefab);
            if (t == null) return;
            t.Count -= n;
            if (t.Count < 1) side.Remove(t);
        }

        private static int Max(TrayLine t, bool get)
        {
            ShelfLine l = Line(t.Prefab);
            if (l == null) return 0;
            return get ? l.Stock : Has(t.Prefab);
        }

        private static long Cost { get { long c = 0; foreach (TrayLine t in s_get) { ShelfLine l = Line(t.Prefab); if (l != null) c += (long)t.Count * l.Price; } return c; } }
        private static long Paid { get { long c = 0; foreach (TrayLine t in s_give) { ShelfLine l = Line(t.Prefab); if (l != null) c += (long)t.Count * l.Pays; } return c; } }

        // ---- the tray ---------------------------------------------------------------------------------------------------------------------------

        private static void DrawTray(Rect r)
        {
            float S(float v) => GiltFrameTheme.S(v);
            GiltFrameTheme.DrawRule(new Rect(r.x, r.y, r.width, 1f));
            float y = r.y + S(6f);
            float gap = S(12f);
            float colW = (r.width - gap) * 0.5f;
            float rowH = S(TrayRowHeight);
            Rect getCol = new Rect(r.x, y, colW, S(22f));
            Rect giveCol = new Rect(r.x + colW + gap, y, colW, S(22f));
            // as wide as the column leaves before "count" (it was 120, the width of the English)
            float headW = Mathf.Max(S(120f), colW - S(220f));
            GUI.Label(new Rect(getCol.x, getCol.y, headW, getCol.height), PeonsText.L("pp_shop_you_get"), GiltFrameTheme.Header);
            GUI.Label(new Rect(giveCol.x, giveCol.y, headW, giveCol.height), PeonsText.L("pp_shop_you_give"), GiltFrameTheme.Header);
            foreach (Rect col in new[] { getCol, giveCol })
            {
                GUI.Label(new Rect(col.xMax - S(212f), col.y, S(60f), col.height), PeonsText.L("pp_shop_col_count"), GiltFrameTheme.Key);
                GUI.Label(new Rect(col.xMax - S(74f), col.y, S(70f), col.height), PeonsText.L("pp_shop_col_value"), GiltFrameTheme.Key);
            }
            float wellH = TrayRows * rowH + S(4f);
            Rect getWell = new Rect(getCol.x, getCol.yMax + S(2f), colW, wellH);
            Rect giveWell = new Rect(giveCol.x, giveCol.yMax + S(2f), colW, wellH);
            GiltFrameTheme.DrawInset(getWell);
            GiltFrameTheme.DrawInset(giveWell);
            if (s_get.Count == 0)
                NoteLabel(new Rect(getWell.x + S(8f), getWell.y, getWell.width - S(16f), getWell.height), PeonsText.L("pp_shop_hint_get"));
            else DrawWell(getWell, s_get, true, ref s_scrollGet, rowH);
            if (s_give.Count == 0)
                NoteLabel(new Rect(giveWell.x + S(8f), giveWell.y, giveWell.width - S(16f), giveWell.height), PeonsText.L("pp_shop_hint_give"));
            else DrawWell(giveWell, s_give, false, ref s_scrollGive, rowH);
        }

        private static void DrawWell(Rect well, List<TrayLine> lines, bool get, ref Vector2 scroll, float rowH)
        {
            float S(float v) => GiltFrameTheme.S(v);
            Rect inner = new Rect(well.x + S(2f), well.y + S(2f), well.width - S(4f), well.height - S(4f));
            int n = lines.Count;
            Rect view = new Rect(0, 0, inner.width - (n > TrayRows ? S(16f) : 0f), Mathf.Max(inner.height, n * rowH));
            scroll = GUI.BeginScrollView(inner, scroll, view);
            try
            {
                Vector2 origin = inner.position - scroll;
                for (int i = 0; i < n && i < lines.Count; i++)
                {
                    TrayLine t = lines[i];
                    DrawTrayLine(new Rect(0, i * rowH, view.width, rowH), t, lines, get, origin);
                }
            }
            finally { GUI.EndScrollView(); }
        }

        private static void DrawTrayLine(Rect line, TrayLine t, List<TrayLine> lines, bool get, Vector2 origin)
        {
            float S(float v) => GiltFrameTheme.S(v);
            float h = line.height;
            ShelfLine l = Line(t.Prefab);
            int unit = l == null ? 0 : get ? l.Price : l.Pays;
            DrawIcon(new Rect(line.x + S(2f), line.y + S(2f), h - S(4f), h - S(4f)), t.Prefab);
            float right = line.xMax;
            GUI.Label(new Rect(right - S(74f), line.y, S(72f), h), Coins((long)t.Count * unit), GiltFrameTheme.Value);
            right -= S(78f);
            GUIStyle small = SmallButton();
            if (GUI.Button(new Rect(right - S(24f), line.y + S(2f), S(24f), h - S(4f)), new GUIContent("x", PeonsText.L("pp_shop_remove_tip")), small)) Later(() => lines.Remove(t));
            right -= S(28f);
            if (GUI.Button(new Rect(right - S(40f), line.y + S(2f), S(40f), h - S(4f)), new GUIContent(PeonsText.L("pp_shop_all"), PeonsText.L(get ? "pp_shop_all_buy_tip" : "pp_shop_all_sell_tip")), small))
            {
                Later(() =>
                {
                    t.Count = get ? AllAffordable(t) : Max(t, false);
                    if (t.Count < 1) lines.Remove(t);
                    if (s_editName.Length > 0) { GUIUtility.keyboardControl = 0; s_editName = s_editText = ""; }
                });
            }
            right -= S(44f);
            Rect box = new Rect(right - S(58f), line.y + S(2f), S(56f), h - S(4f));
            string name = CountBoxPrefix + (get ? "get_" : "give_") + t.Prefab;
            GUI.SetNextControlName(name);
            bool focused = GUI.GetNameOfFocusedControl() == name;
            string shown = focused && s_editName == name ? s_editText : t.Count.ToString(CultureInfo.InvariantCulture);
            string typed = GUI.TextField(box, shown, 5, GiltFrameTheme.Field);
            if (focused) s_focusedBox = new Rect(box.x + origin.x, box.y + origin.y, box.width, box.height);
            if (typed != shown)
            {
                string digits = Digits(typed);
                s_editName = name;
                s_editText = digits;
                if (digits.Length > 0 && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int want) && want >= 1)
                {
                    int applied = Math.Min(want, Max(t, get));
                    if (applied >= 1) t.Count = applied;
                    if (applied != want) s_editText = t.Count.ToString(CultureInfo.InvariantCulture);
                }
            }
            else if (!focused && s_editName == name) s_editName = s_editText = "";
            right -= S(62f);
            GUI.Label(new Rect(line.x + h + S(2f), line.y, Mathf.Max(0f, right - line.x - h - S(4f)), h),
                      Name(t.Prefab) + "  <color=" + HexDim + ">@ " + Coins(unit) + "</color>", GiltFrameTheme.Value);
        }

        // "all" on a ware: as many as the shelf holds and the player's coins (and what the tray gives) cover
        private static int AllAffordable(TrayLine t)
        {
            ShelfLine l = Line(t.Prefab);
            if (l == null || l.Price <= 0) return 0;
            long otherCost = Cost - (long)t.Count * l.Price;
            long budget = s_coins + Paid - otherCost;
            return (int)Math.Max(0, Math.Min(l.Stock, budget / l.Price));
        }

        private static void DrawButtons(Rect r)
        {
            float S(float v) => GiltFrameTheme.S(v);
            bool empty = s_get.Count == 0 && s_give.Count == 0;
            long net = Paid - Cost;
            string why = empty ? null : Check(net);
            try
            {
                GUI.enabled = s_awaiting == 0 && !empty && why == null;
                if (GUI.Button(new Rect(r.x, r.y, S(150f), r.height), new GUIContent(PeonsText.L("pp_shop_confirm"), PeonsText.L("pp_shop_confirm_tip")), ConfirmButton())) Later(() => Confirm(Paid - Cost));
                GUI.enabled = s_awaiting == 0;
                if (GUI.Button(new Rect(r.x + S(158f), r.y, S(90f), r.height), new GUIContent(PeonsText.L("pp_shop_clear"), PeonsText.L("pp_shop_clear_tip")), GiltFrameTheme.Button))
                    Later(() => { s_get.Clear(); s_give.Clear(); s_message = ""; });
            }
            finally { GUI.enabled = true; }
            // rule 6: Close at the bottom, as wide as its word needs in the longest language
            string close = PeonsText.L("pp_shop_close");
            float closeW = Mathf.Max(S(110f), GiltFrameTheme.Button.CalcSize(new GUIContent(close)).x + S(24f));
            if (GUI.Button(new Rect(r.xMax - closeW, r.y, closeW, r.height), new GUIContent(close, PeonsText.L("pp_shop_close_tip")), GiltFrameTheme.Button)) s_closeClicked = true;
            string balance = empty ? "" : net < 0 ? PeonsText.L("pp_shop_you_pay", Coins(-net)) : net > 0 ? PeonsText.L("pp_shop_it_pays", Coins(net)) : PeonsText.L("pp_shop_even");
            if (why != null && balance.Length > 0) balance += "  <color=" + HexDim + ">" + Words(why) + "</color>";
            GUI.Label(new Rect(r.x + S(260f), r.y, Mathf.Max(0f, r.width - S(260f) - closeW - S(8f)), r.height), balance, GiltFrameTheme.SubTitle);
        }

        // the checks Confirm makes, run on every draw so the button is lit only when the deal can go
        private static string Check(long net)
        {
            if (net < 0 && s_coins < -net) return "short_of_coins";
            if (s_shelf != null && Paid > s_shelf.Purse) return "purse_empty";
            Player p = Player.m_localPlayer;
            return VendorClient.CanApply(p != null ? p.GetInventory() : null, Lines(s_get, true), Lines(s_give, false), net);
        }

        private static List<DealLine> Lines(List<TrayLine> side, bool get)
        {
            var list = new List<DealLine>();
            foreach (TrayLine t in side)
            {
                ShelfLine l = Line(t.Prefab);
                if (l != null && t.Count > 0) list.Add(new DealLine { Prefab = t.Prefab, Count = t.Count, Unit = get ? l.Price : l.Pays });
            }
            return list;
        }

        // true when the deal was sent; the answer may already have come and been applied (a host answers inside the send)
        private static bool Confirm(long net)
        {
            string why = Check(net);
            if (why != null) { s_message = Words(why); return false; }
            var d = new ShopDeal { NpcId = s_npcId, Buy = Lines(s_get, true), Sell = Lines(s_give, false) };
            VendorClient.SendDeal(d, nonce =>
            {
                s_awaiting = nonce;
                s_awaitSince = Time.time;
            });
            return true;
        }

        // ---- words and pictures -------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The vendor's own words for each answer (our own wording), in the player's language. The answer itself is a word of VendorNet's (it
        /// travels, and the code compares it), so it stays English; a word this version does not know (a newer server's) shows as it came.
        /// </summary>
        internal static string Words(string why)
        {
            string key = WordsKey(why);
            if (key != null) return PeonsText.L(key);
            return why == "no_bag" ? "..." : why ?? "";
        }

        /// <summary>The token of the vendor's words for an answer; null for an answer with no words of its own.</summary>
        internal static string WordsKey(string why)
        {
            switch (why)
            {
                case "open": return "pp_vendor_open";
                case "done": return "pp_vendor_done";
                case VendorNet.SoldOut: return "pp_vendor_sold_out";
                case VendorNet.PriceMoved: return "pp_vendor_price_moved";
                case VendorNet.PurseEmpty: return "pp_vendor_purse_empty";
                case VendorNet.NotSold: return "pp_vendor_not_sold";
                case VendorNet.NotBought: return "pp_vendor_not_bought";
                case VendorNet.NoShop: return "pp_vendor_no_shop";
                case VendorNet.Off: return "pp_vendor_off";
                case VendorNet.BadDeal: return "pp_vendor_bad_deal";
                case "short_of_coins": return "pp_vendor_short_of_coins";
                case "missing_goods": return "pp_vendor_missing_goods";
                case "bag_full": return "pp_vendor_bag_full";
                case "unknown_item": return "pp_vendor_unknown_item";
                case "tray_full": return "pp_vendor_tray_full";
                case "no_answer": return "pp_vendor_no_answer";
                case "bag_changed": return "pp_vendor_bag_changed";
                default: return null;
            }
        }

        // an amount of coins as the store writes it ("12c" in English)
        private static string Coins(long n) => PeonsText.L("pp_shop_coins", n);

        private static string Restock(double seconds)
        {
            if (seconds <= 0) return PeonsText.L("pp_shop_restock_soon");
            double minutes = seconds / 60.0;
            return minutes >= 60 ? PeonsText.L("pp_shop_restock_hours", (minutes / 60.0).ToString("0.#")) : PeonsText.L("pp_shop_restock_minutes", Math.Max(1, (int)Math.Round(minutes)));
        }

        private static string Digits(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in s) if (c >= '0' && c <= '9') sb.Append(c);
            return sb.ToString();
        }

        private static string Name(string prefab)
        {
            if (s_names.TryGetValue(prefab, out string name)) return name;
            name = prefab;
            try
            {
                ItemDrop.ItemData d = VendorClient.Data(prefab);
                if (d != null && Localization.instance != null) name = Localization.instance.Localize(d.m_shared.m_name);
            }
            catch { }
            if (string.IsNullOrEmpty(name)) name = prefab;
            s_names[prefab] = name;
            return name;
        }

        // the item's icon from its sprite's own rect of the atlas page (Sprite.texture is the whole page)
        private static void DrawIcon(Rect r, string prefab)
        {
            if (!s_icons.TryGetValue(prefab, out Sprite s))
            {
                s = null;
                try { s = VendorClient.Data(prefab)?.GetIcon(); } catch { }
                s_icons[prefab] = s;
            }
            if (s == null || s.texture == null) return;
            Texture2D t = s.texture;
            Rect tr = s.textureRect;
            GUI.DrawTextureWithTexCoords(r, t, new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height));
        }

        private static GUIStyle SmallButton()
        {
            if (s_small == null || !ReferenceEquals(s_smallFrom, GiltFrameTheme.Button))
            {
                s_smallFrom = GiltFrameTheme.Button;
                s_small = new GUIStyle(GiltFrameTheme.Button) { padding = new RectOffset(2, 2, 2, 2) };
            }
            return s_small;
        }

        // 9L: a note whose words may run to more lines in another language. The theme's Note does not wrap (it clips), so this is a copy that does,
        // drawn in the same place and made taller only when the words need it: the English looks as it did.
        private static void NoteLabel(Rect r, string text)
        {
            if (s_wrapNote == null || !ReferenceEquals(s_wrapNoteFrom, GiltFrameTheme.Note))
            {
                s_wrapNoteFrom = GiltFrameTheme.Note;
                s_wrapNote = new GUIStyle(GiltFrameTheme.Note) { wordWrap = true };
            }
            float h = Mathf.Max(r.height, s_wrapNote.CalcHeight(new GUIContent(text), r.width));
            GUI.Label(new Rect(r.x, r.y, r.width, h), text, s_wrapNote);
        }

        // the theme's Primary button with its face in the bright gold (confirm has to stand out)
        private static GUIStyle ConfirmButton()
        {
            if (s_confirm == null || !ReferenceEquals(s_confirmFrom, GiltFrameTheme.Primary))
            {
                s_confirmFrom = GiltFrameTheme.Primary;
                s_confirm = new GUIStyle(GiltFrameTheme.Primary);
                s_confirm.normal.textColor = GiltFrameTheme.GoldBright;
                s_confirm.hover.textColor = Color.white;
                s_confirm.active.textColor = Color.white;
                s_confirm.focused.textColor = GiltFrameTheme.GoldBright;
            }
            return s_confirm;
        }

        // ---- a test driver's hands --------------------------------------------------------------------------------------------------------

        /// <summary>Stages <paramref name="n"/> of a ware to buy, or of the player's goods to sell, as clicks would. Null when staged, else why not.</summary>
        internal static string StageForTest(string prefab, int n, bool buy)
        {
            if (!s_open || s_shelf == null) return "the store is not open";
            Player p = Player.m_localPlayer;
            if (p != null) Recount(p.GetInventory());
            ShelfLine l = Line(prefab);
            if (l == null) return prefab + " is not on this shelf";
            if (buy)
            {
                if (l.Price <= 0) return prefab + " is not for sale here";
                StageBuy(l, n);
            }
            else
            {
                if (l.Pays <= 0) return "this vendor does not buy " + prefab;
                StageSell(l, n);
            }
            return null;
        }

        /// <summary>Confirm, as the button would; null when the deal was sent, else why not.</summary>
        internal static string ConfirmForTest()
        {
            if (!s_open) return "the store is not open";
            long net = Paid - Cost;
            string why = Check(net);
            if (why != null) return Words(why);
            return Confirm(net) ? null : s_message;
        }

        // An open store counts as an open shop, so vanilla's own StoreGui.IsVisible checks stop movement, mouse look, attacks and the Esc menu
        // and free the cursor; still "visible" for one frame after closing, so the Escape
        // that closed it does not also open the pause menu.
        [HarmonyPatch(typeof(StoreGui), nameof(StoreGui.IsVisible))]
        internal static class GatePatch
        {
            private static void Postfix(ref bool __result)
            {
                if (s_open || Time.frameCount - s_closedFrame <= 1) __result = true;
            }
        }
    }
}
