using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;

namespace ShimmerChest.Furniture;

public class ShimmerChestTileEntity : ModTileEntity
{
    private const string InventoryKey = "chestInventoryList";
    private const string FrameKey = "itemFrame";
    private const string FrameItemKey = "frameItem";
    private const string ChestNameKey = "chestName";
    internal const int MaxNameLength = 63;
    private readonly SortedDictionary<int, ModifierGroup> groups = new();

    internal bool IsEmpty => groups.Count == 0;
    private bool hasItemsOnServer;
    private int displayedItemOnServer;
    private ItemDefinition frameItem;
    internal bool HasItems => Main.netMode == NetmodeID.MultiplayerClient ? hasItemsOnServer : !IsEmpty;
    internal bool HasFrame { get; private set; }
    internal int DisplayItemType => !HasFrame ? ItemID.None
        : Main.netMode == NetmodeID.MultiplayerClient ? displayedItemOnServer : QuickStackItemType;
    internal int QuickStackItemType => IsEmpty ? frameItem?.Type ?? ItemID.None : ItemType;
    internal int ItemType { get; private set; }
    internal long Count { get; private set; }
    internal string CustomName { get; private set; } = string.Empty;

    private sealed class ModifierGroup
    {
        internal readonly List<Item> Items = new();
        internal long Count;
        // Stacks before this index are full. Later stacks can still differ in mod data.
        private int firstPartial;

        internal void Add(Item item)
        {
            Items.Add(item);
            SkipFullStacks();
        }

        internal void FillPartialStacks(Item source)
        {
            for (int index = Items.Count - 1; index >= firstPartial && source.stack > 0; index--)
            {
                Item stored = Items[index];
                if (stored.stack < stored.maxStack)
                    ItemLoader.TryStackItems(stored, source, out _);
            }
            SkipFullStacks();
        }

        internal void UpdateAfterWithdrawal(int index)
        {
            if (Items[index].stack == 0)
                Items.RemoveAt(index);
            firstPartial = Math.Min(firstPartial, index);
            SkipFullStacks();
        }

        private void SkipFullStacks()
        {
            while (firstPartial < Items.Count && Items[firstPartial].stack >= Items[firstPartial].maxStack)
                firstPartial++;
        }
    }

    public override bool IsTileValidForEntity(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        return tile.HasTile && TileLoader.GetTile(tile.TileType) is StorageChestTile
            && TileObjectData.IsTopLeft(x, y);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(!IsEmpty);
        writer.Write(HasFrame);
        if (HasFrame)
            writer.Write7BitEncodedInt(DisplayItemType);
        writer.Write(CustomName);
    }

    public override void NetReceive(BinaryReader reader)
    {
        hasItemsOnServer = reader.ReadBoolean();
        HasFrame = reader.ReadBoolean();
        displayedItemOnServer = HasFrame ? reader.Read7BitEncodedInt() : ItemID.None;
        CustomName = reader.ReadString();
    }

    public override int Hook_AfterPlacement(int i, int j, int type, int style, int direction, int alternate)
    {
        int top = j - 1;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            NetMessage.SendTileSquare(Main.myPlayer, i, top, 2, 2);
            NetMessage.SendData(MessageID.TileEntityPlacement, number: i, number2: top, number3: Type);
            return -1;
        }

        return Place(i, top);
    }

    public override void OnNetPlace() =>
        NetMessage.SendData(MessageID.TileEntitySharing, number: ID, number2: Position.X, number3: Position.Y);

    public override void SaveData(TagCompound tag)
    {
        if (!IsEmpty)
            tag[InventoryKey] = groups.Values.SelectMany(group => group.Items).ToList();
        if (CustomName.Length > 0)
            tag[ChestNameKey] = CustomName;
        if (HasFrame)
        {
            tag[FrameKey] = true;
            if (frameItem != null)
                tag[FrameItemKey] = frameItem;
        }
    }

    public override void LoadData(TagCompound tag)
    {
        groups.Clear();
        ItemType = 0;
        Count = 0;
        CustomName = tag.GetString(ChestNameKey);
        HasFrame = tag.GetBool(FrameKey);
        frameItem = HasFrame && tag.TryGet(FrameItemKey, out ItemDefinition savedItem) ? savedItem : null;
        foreach (Item item in tag.GetList<Item>(InventoryKey))
        {
            if (!item.IsAir)
            {
                ModifierGroup group = GetOrAddGroup(item);
                group.Add(item);
                AddCount(group, item.stack);
            }
        }
        if (HasFrame && !IsEmpty && frameItem?.Type != ItemType)
            frameItem = new ItemDefinition(ItemType);
    }

    internal bool AttachFrame(Item item)
    {
        if (HasFrame || item.IsAir || item.type != ItemID.ItemFrame)
            return false;

        HasFrame = true;
        frameItem = IsEmpty ? null : new ItemDefinition(ItemType);
        if (--item.stack == 0)
            item.TurnToAir();
        return true;
    }

    internal bool DetachFrame()
    {
        if (!HasFrame || Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        HasFrame = false;
        frameItem = null;
        Item.NewItem(new EntitySource_TileBreak(Position.X, Position.Y), Position.X * 16, Position.Y * 16,
            32, 32, ItemID.ItemFrame);
        return true;
    }

    internal StorageView GetView() =>
        new(QuickStackItemType, Count, groups.Select(entry => new StorageGroupView(entry.Key, entry.Value.Count)).ToArray());

    internal bool Rename(string name)
    {
        string cleanName = new string(name.Where(character => !char.IsControl(character)).ToArray()).Trim();
        if (cleanName.Length > MaxNameLength)
        {
            int length = char.IsHighSurrogate(cleanName[MaxNameLength - 1]) ? MaxNameLength - 1 : MaxNameLength;
            cleanName = cleanName[..length];
        }
        if (CustomName == cleanName)
            return false;

        CustomName = cleanName;
        return true;
    }

    internal bool CanDeposit(Item item, bool matchingOnly = false) =>
        !item.IsAir && !item.favorited
        && (matchingOnly ? item.type == QuickStackItemType : IsEmpty || item.type == ItemType);

    internal bool Deposit(Item item, bool matchingOnly = false)
    {
        if (!CanDeposit(item, matchingOnly))
            return false;

        if (HasFrame && IsEmpty && frameItem?.Type != item.type)
            frameItem = new ItemDefinition(item.type);

        ModifierGroup group = GetOrAddGroup(item);
        AddCount(group, item.stack);
        if (item.maxStack > 1)
            group.FillPartialStacks(item);

        if (item.stack > 0)
            group.Add(item.Clone());

        item.TurnToAir();
        return true;
    }

    private ModifierGroup GetOrAddGroup(Item item)
    {
        if (IsEmpty)
            ItemType = item.type;

        if (!groups.TryGetValue(item.prefix, out ModifierGroup group))
        {
            group = new ModifierGroup();
            groups.Add(item.prefix, group);
        }

        return group;
    }

    private void AddCount(ModifierGroup group, int units)
    {
        group.Count += units;
        Count += units;
    }

    // Deposits may append stacks while a craft is in flight. Remember the original
    // indices so a new deposit (or a newly added prefix) isn't consumed instead.
    private readonly List<(int Prefix, int Index, int Amount)> reservedStacks = new();
    private int crafter = -1;
    private int craftId;
    private ulong craftStarted;
    internal bool CraftReserved => crafter >= 0 && Main.player[crafter].active
        && Main.GameUpdateCount - craftStarted < 1800;

    internal List<Item> ReserveCraft(int player, int id, int amount)
    {
        if (amount <= 0 || CraftReserved || IsEmpty)
            return null;

        reservedStacks.Clear();
        var ingredients = new List<Item>();
        foreach (var (prefix, group) in groups)
        {
            for (int index = group.Items.Count - 1; index >= 0 && amount > 0; index--)
            {
                Item copy = group.Items[index].Clone();
                copy.stack = Math.Min(amount, copy.stack);
                ingredients.Add(copy);
                reservedStacks.Add((prefix, index, copy.stack));
                amount -= copy.stack;
            }
            if (amount == 0)
                break;
        }

        crafter = player;
        craftId = id;
        craftStarted = Main.GameUpdateCount;
        return ingredients;
    }

    internal void FinishCraft(int player, int id, int consumed)
    {
        if (player != crafter || craftId != id || !CraftReserved)
            return;

        crafter = -1;
        bool changed = false;
        foreach (var (prefix, index, amount) in reservedStacks)
        {
            if (consumed <= 0)
                break;

            ModifierGroup group = groups[prefix];
            Item stored = group.Items[index];
            int before = stored.stack;
            int used = Math.Min(consumed, amount);
            stored.stack -= used;
            consumed -= used;
            RecordWithdrawal(prefix, group, index, before);
            changed = true;
        }
        reservedStacks.Clear();
        if (changed)
            global::ShimmerChest.ShimmerChest.PublishChange(this, wasEmpty: false);
    }

    internal bool Withdraw(Player player, int prefix, bool oneStack, ISet<int> changedSlots)
    {
        if (!groups.TryGetValue(prefix, out ModifierGroup group))
            return false;

        long before = group.Count;
        for (int index = group.Items.Count - 1; index >= 0 && HasInventorySpace(player, prefix); index--)
        {
            Item stored = group.Items[index];
            int originalStack = stored.stack;
            MoveToInventory(player, stored, changedSlots);
            RecordWithdrawal(prefix, group, index, originalStack);
            if (oneStack)
                break;
        }

        return before != group.Count;
    }

    internal bool WithdrawAll(Player player, ISet<int> changedSlots)
    {
        long before = Count;
        foreach (int prefix in groups.Keys.ToArray())
            Withdraw(player, prefix, oneStack: false, changedSlots);

        return Count != before;
    }

    internal bool WithdrawToCursor(Player player, int prefix, bool oneItem, ISet<int> changedSlots)
    {
        if (!groups.TryGetValue(prefix, out ModifierGroup group))
            return false;

        ref Item cursor = ref player.inventory[StoragePlayer.MouseSlot];
        if (!cursor.IsAir && (cursor.type != ItemType || cursor.prefix != prefix || cursor.stack >= cursor.maxStack))
            return false;

        int remaining = oneItem ? 1 : cursor.IsAir ? group.Items[^1].maxStack : cursor.maxStack - cursor.stack;
        int before = remaining;
        for (int index = group.Items.Count - 1; index >= 0 && remaining > 0; index--)
        {
            Item stored = group.Items[index];
            int originalStack = stored.stack;
            remaining -= Transfer(ref cursor, stored, remaining);
            RecordWithdrawal(prefix, group, index, originalStack);
        }

        if (remaining == before)
            return false;

        changedSlots.Add(StoragePlayer.MouseSlot);
        return true;
    }

    private void RecordWithdrawal(int prefix, ModifierGroup group, int index, int originalStack)
    {
        Item stored = group.Items[index];
        if (originalStack == stored.stack)
            return;

        AddCount(group, stored.stack - originalStack);
        group.UpdateAfterWithdrawal(index);
        if (group.Items.Count == 0)
        {
            groups.Remove(prefix);
            if (IsEmpty)
                ItemType = 0;
        }
    }

    private bool HasInventorySpace(Player player, int prefix)
    {
        for (int slot = 0; slot < StoragePlayer.InventorySlots; slot++)
        {
            Item item = player.inventory[slot];
            if (item.IsAir || item.type == ItemType && item.prefix == prefix && item.stack < item.maxStack)
                return true;
        }

        return false;
    }

    private static void MoveToInventory(Player player, Item stored, ISet<int> changedSlots)
    {
        for (int slot = 0; slot < StoragePlayer.InventorySlots && stored.stack > 0; slot++)
        {
            Item item = player.inventory[slot];
            if (!item.IsAir && Transfer(ref player.inventory[slot], stored, stored.stack) > 0)
                changedSlots.Add(slot);
        }

        for (int offset = 0; offset < StoragePlayer.InventorySlots && stored.stack > 0; offset++)
        {
            int slot = (offset + StoragePlayer.HotbarSlots) % StoragePlayer.InventorySlots;
            if (!player.inventory[slot].IsAir)
                continue;

            if (Transfer(ref player.inventory[slot], stored, stored.stack) > 0)
                changedSlots.Add(slot);
        }
    }

    private static int Transfer(ref Item destination, Item source, int limit)
    {
        if (destination.IsAir)
        {
            int amount = Math.Min(limit, Math.Min(source.stack, source.maxStack));
            destination = source.Clone();
            if (amount == source.stack)
                source.stack = 0;
            else
                ItemLoader.SplitStack(destination, source, amount);
            return amount;
        }

        if (destination.type != source.type || destination.prefix != source.prefix
            || destination.stack >= destination.maxStack || !ItemLoader.CanStack(destination, source))
            return 0;

        int available = Math.Min(source.stack, destination.maxStack - destination.stack);
        ItemLoader.StackItems(destination, source, out int moved, numToTransfer: Math.Min(limit, available));
        return moved;
    }
}
