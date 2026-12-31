using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace ShimmerChest.UI;

internal sealed class UICanvasShimmerChest : UIState
{
    private const int Columns = 10;
    private const int Rows = 4;
    private const int SlotsPerPage = Columns * Rows;
    private const float SlotScale = 0.755f;
    private const int SlotColumnSpacing = 40;
    private const int SlotRowSpacing = 38;
    private const int GridWidth = 423;
    private const int GridHeight = 169;
    private const int SidebarLeft = 431;
    private const int SidebarWidth = 190;

    private UIElement panel;
    private StoragePanel grid;
    private UIText title;
    private UIText pageText;
    private ChestButton previousPage;
    private ChestButton nextPage;
    private readonly ModifierSlot[] slots = new ModifierSlot[SlotsPerPage];
    private int page;
    private int displayedPage = -1;
    private StorageView displayedView;
    private string displayedName;

    public override void OnInitialize()
    {
        panel = new UIElement();
        panel.Width.Set(SidebarLeft + SidebarWidth, 0);
        panel.Height.Set(GridHeight, 0);
        panel.Left.Set(73, 0);
        Append(panel);

        grid = new StoragePanel { BackgroundColor = new Color(54, 48, 86) * 0.96f };
        grid.SetPadding(8);
        grid.Width.Set(GridWidth, 0);
        grid.Height.Set(GridHeight, 0);
        grid.OnLeftClick += (evt, _) =>
        {
            if (evt.Target == grid && !ItemSlot.ShiftInUse)
                DepositHeldItem();
        };
        panel.Append(grid);

        for (int index = 0; index < slots.Length; index++)
        {
            slots[index] = new ModifierSlot { HAlign = 0.5f, VAlign = 0.5f };
            grid.Append(slots[index]);
        }

        title = AddText(panel, SidebarLeft, 0, 1f);
        AddButton(Lang.inter[29].Value, SidebarLeft + 2, 28, () => StoragePlayer.Local.Request(StorageAction.WithdrawAll));
        AddButton(Lang.inter[30].Value, SidebarLeft + 2, 54, () => StoragePlayer.Local.Request(StorageAction.DepositAll));
        AddButton(Lang.inter[61].Value, SidebarLeft + 2, 80, () => ModContent.GetInstance<UISystemShimmerChest>().BeginRename());
        previousPage = AddButton(Text("Previous"), SidebarLeft + 2, 132, () => TurnPage(-1));
        pageText = AddText(panel, SidebarLeft + 23, 135, 0.74f);
        nextPage = AddButton(Text("Next"), SidebarLeft + 80, 132, () => TurnPage(1));
    }

    internal void ResetPage()
    {
        page = 0;
        displayedPage = -1;
        displayedName = null;
        displayedView = default;
        grid?.ClearHeader();
        foreach (ModifierSlot slot in slots)
            slot?.Clear();
    }

    internal void SetChestTop(int y)
    {
        if (panel != null && panel.Top.Pixels != y)
        {
            panel.Top.Set(y, 0);
            Recalculate();
        }
    }

    private static UIText AddText(UIElement parent, float left, float top, float scale)
    {
        var label = new UIText(string.Empty, scale) { IgnoresMouseInteraction = true };
        label.Left.Set(left, 0);
        label.Top.Set(top, 0);
        parent.Append(label);
        return label;
    }

    private ChestButton AddButton(string label, int left, int top, Action onClick)
    {
        var button = new ChestButton(label);
        button.Left.Set(left, 0);
        button.Top.Set(top, 0);
        button.Width.Set(Math.Min(SidebarWidth - 2, FontAssets.MouseText.Value.MeasureString(label).X + 4), 0);
        button.Height.Set(24, 0);
        button.OnLeftClick += (_, _) => onClick();
        panel.Append(button);
        return button;
    }

    private static string Text(string key, params object[] args) =>
        Language.GetTextValue($"Mods.ShimmerChest.Storage.{key}", args);

    private static void DepositHeldItem()
    {
        StoragePlayer storage = StoragePlayer.Local;
        if (storage.CanDeposit(Main.mouseItem))
            storage.Request(StorageAction.DepositCursor);
    }

    private void TurnPage(int offset)
    {
        int count = StoragePlayer.Local.View.Groups?.Length ?? 0;
        page = Math.Clamp(page + offset, 0, Math.Max(0, (count - 1) / SlotsPerPage));
    }

    public override void Update(GameTime gameTime)
    {
        StoragePlayer storage = StoragePlayer.Local;
        string chestName = storage.ChestName;
        if (displayedName != chestName)
        {
            float nameWidth = FontAssets.MouseText.Value.MeasureString(chestName).X;
            title.SetText(chestName, nameWidth > SidebarWidth ? SidebarWidth / nameWidth : 1f, false);
            displayedName = chestName;
        }

        // Storage snapshots are replaced on a transfer, never edited in place.
        if (displayedView != storage.View || displayedPage != page)
        {
            RefreshSlots(storage.View);
            displayedView = storage.View;
            displayedPage = page;
        }

        base.Update(gameTime);
        if (grid.ContainsPoint(Main.MouseScreen))
            Main.LocalPlayer.mouseInterface = true;
    }

    private void RefreshSlots(StorageView view)
    {
        var groups = view.Groups ?? Array.Empty<StorageGroupView>();
        int maxPage = Math.Max(0, (groups.Length - 1) / SlotsPerPage);
        page = Math.Clamp(page, 0, maxPage);
        int start = page * SlotsPerPage;
        int countOnPage = Math.Min(groups.Length - start, SlotsPerPage);
        bool largeSlot = groups.Length <= 1;
        int visibleSlots = Math.Max(1, countOnPage);

        pageText.SetText(maxPage > 0 ? Text("Page", page + 1, maxPage + 1) : string.Empty);
        SetPageButton(previousPage, maxPage > 0, page > 0);
        SetPageButton(nextPage, maxPage > 0, page < maxPage);

        for (int index = 0; index < slots.Length; index++)
        {
            ModifierSlot slot = slots[index];
            if (index < visibleSlots)
            {
                bool occupied = index < countOnPage;
                PlaceSlot(slot, index, visibleSlots, largeSlot, occupied);
                int itemType = occupied || ContentSamples.ItemsByType.ContainsKey(view.ItemType) ? view.ItemType : ItemID.None;
                slot.SetGroup(itemType, occupied ? groups[start + index] : default);
            }
            else
            {
                slot.Clear();
            }
        }

        grid.SetHeader(view, slots[0]);
    }

    private static void PlaceSlot(ModifierSlot slot, int index, int count, bool large, bool occupied)
    {
        int row = index / Columns;
        int columnsInRow = Math.Min(Columns, count - row * Columns);
        int rowsOnPage = (count + Columns - 1) / Columns;
        int left = (2 * (index % Columns) + 1 - columnsInRow) * SlotColumnSpacing / 2;
        // Keep all 40 slots on a full page, with room for the item total above them.
        int spacing = rowsOnPage == Rows ? 34 : SlotRowSpacing;
        int top = (2 * row + 1 - rowsOnPage) * spacing / 2;
        if (occupied)
            top += large ? 13 : 10;
        int width = large ? 70 : 37;
        int height = large ? 70 : 31;
        if (slot.Left.Pixels != left || slot.Top.Pixels != top || slot.Width.Pixels != width || slot.Height.Pixels != height)
        {
            slot.Left.Set(left, 0);
            slot.Top.Set(top, 0);
            slot.Width.Set(width, 0);
            slot.Height.Set(height, 0);
            slot.Recalculate();
        }
    }

    private static void SetPageButton(ChestButton button, bool show, bool canClick)
    {
        button.Visible = show;
        button.IgnoresMouseInteraction = !canClick;
    }

    private sealed class StoragePanel : UIPanel
    {
        private string header;
        private float headerScale;
        private float headerOffset;

        internal void ClearHeader() => header = null;

        internal void SetHeader(StorageView view, UIElement firstSlot)
        {
            if (view.Total <= 0)
            {
                ClearHeader();
                return;
            }

            header = $"{Lang.GetItemNameValue(view.ItemType)} - {view.Total}";
            float width = FontAssets.MouseText.Value.MeasureString(header).X;
            headerScale = Math.Min(0.85f, (GridWidth - 32) / width);
            headerOffset = firstSlot.Top.Pixels - firstSlot.Height.Pixels / 2f - 14f;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);
            var bounds = GetDimensions().ToRectangle();
            ShimmerChestVisuals.DrawPanelEdge(spriteBatch, bounds);
            if (header != null)
                Utils.DrawBorderString(spriteBatch, header, new Vector2(bounds.Center.X, bounds.Center.Y + headerOffset),
                    Color.White, headerScale, 0.5f, 0.5f);
        }
    }

    private sealed class ChestButton(string label) : UIElement
    {
        internal bool Visible { get; set; } = true;

        public override void MouseOver(UIMouseEvent evt)
        {
            base.MouseOver(evt);
            if (!IgnoresMouseInteraction)
                SoundEngine.PlaySound(SoundID.MenuTick);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (IsMouseHovering && !IgnoresMouseInteraction)
                Main.LocalPlayer.mouseInterface = true;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            if (!Visible)
                return;
            Color color = IgnoresMouseInteraction ? Color.Silver
                : IsMouseHovering ? Main.OurFavoriteColor : Color.White * 0.97f;
            var bounds = GetDimensions();
            Utils.DrawBorderString(spriteBatch, label, new Vector2(bounds.X, bounds.Center().Y), color,
                IsMouseHovering && !IgnoresMouseInteraction ? 0.85f : 0.75f, 0f, 0.5f);
        }
    }

    private sealed class ModifierSlot : UIElement
    {
        private Item item;
        private int prefix;
        private long quantity;
        private string countText;
        private int heldPrefix = -1;
        private ulong nextRepeat;
        private bool visible;

        private bool IsLarge => Width.Pixels > 50;

        internal void SetGroup(int itemType, StorageGroupView group)
        {
            visible = true;
            if (itemType <= ItemID.None)
            {
                item = null;
            }
            else if (item?.type != itemType || prefix != group.Prefix)
            {
                heldPrefix = -1;
                prefix = group.Prefix;
                item = new Item(itemType);
                if (prefix != 0)
                    item.Prefix(prefix);
            }
            if (quantity != group.Count || countText == null)
                countText = !IsLarge && group.Count > 1 ? FormatBadge(group.Count) : null;
            quantity = group.Count;
            if (quantity == 0)
                heldPrefix = -1;
        }

        internal void Clear()
        {
            item = null;
            visible = false;
            quantity = 0;
            countText = null;
            heldPrefix = -1;
        }

        public override bool ContainsPoint(Vector2 point) => visible && base.ContainsPoint(point);

        public override void LeftClick(UIMouseEvent evt)
        {
            base.LeftClick(evt);
            if (!visible)
                return;

            if (!Main.mouseItem.IsAir)
                DepositHeldItem();
            else if (quantity > 0 && item != null)
                StoragePlayer.Local.Request(ItemSlot.ShiftInUse ? StorageAction.WithdrawStack : StorageAction.WithdrawCursor, prefix);
        }

        public override void RightMouseDown(UIMouseEvent evt)
        {
            base.RightMouseDown(evt);
            if (quantity == 0 || item == null)
                return;

            heldPrefix = prefix;
            nextRepeat = Main.GameUpdateCount + 18;
            TakeOne();
        }

        private void TakeOne()
        {
            Item cursor = Main.mouseItem;
            if (cursor.IsAir || cursor.type == item.type && cursor.prefix == prefix && cursor.stack < cursor.maxStack)
                StoragePlayer.Local.Request(StorageAction.WithdrawOneCursor, prefix);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Main.mouseRight || !IsMouseHovering)
                heldPrefix = -1;

            if (item != null && heldPrefix == prefix && Main.GameUpdateCount >= nextRepeat && !StoragePlayer.Local.Waiting)
            {
                TakeOne();
                nextRepeat = Main.GameUpdateCount + 5;
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            if (!visible)
                return;

            var bounds = GetDimensions().ToRectangle();
            var border = IsMouseHovering ? new Color(153, 129, 205) : new Color(104, 88, 146);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, bounds, border);
            var interior = bounds;
            interior.Inflate(-2, -2);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, interior, new Color(57, 49, 88));
            if (item == null)
                return;

            if (quantity == 0)
                DrawAssignmentIcon(spriteBatch, bounds.Center.ToVector2());
            else
            {
                ItemSlot.DrawItemIcon(item, ItemSlot.Context.ChestItem, spriteBatch, bounds.Center.ToVector2(),
                    IsLarge ? 1.5f : SlotScale, IsLarge ? 36f : 32f, Color.White);
                if (!IsLarge && countText != null)
                    Utils.DrawBorderString(spriteBatch, countText, new Vector2(bounds.X + 4, bounds.Bottom - 11),
                        Color.White, 0.68f);
            }

            if (IsMouseHovering)
            {
                if (quantity > 0 && ItemSlot.ShiftInUse && Main.mouseItem.IsAir && !StoragePlayer.Local.Waiting)
                    Main.cursorOverride = CursorOverrideID.ChestToInventory;
                Main.HoverItem = item.Clone();
                Main.hoverItemName = item.AffixName();
            }
        }

        private void DrawAssignmentIcon(SpriteBatch spriteBatch, Vector2 center)
        {
            Main.instance.LoadItem(item.type);
            Texture2D texture = TextureAssets.Item[item.type].Value;
            Rectangle frame = Main.itemAnimations[item.type]?.GetFrame(texture) ?? texture.Bounds;
            Vector2 origin = new(frame.Width / 2f, frame.Height / 2f);
            float scale = 1.5f * Math.Min(1f, 36f / Math.Max(frame.Width, frame.Height));
            spriteBatch.Draw(texture, center, frame, Color.White * ShimmerChestVisuals.EmptyFrameIconOpacity,
                0f, origin, scale, SpriteEffects.None, 0f);
        }

        private static string FormatBadge(long amount) => amount switch
        {
            < 10_000 => amount.ToString(),
            < 1_000_000 => $"{amount / 1_000}k",
            < 1_000_000_000 => $"{amount / 1_000_000}m",
            _ => $"{amount / 1_000_000_000}b"
        };
    }
}
