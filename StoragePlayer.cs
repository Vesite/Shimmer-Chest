using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using ShimmerChest.Furniture;
using ShimmerChest.UI;

namespace ShimmerChest;

public partial class StoragePlayer : ModPlayer
{
    internal const int HotbarSlots = 10;
    internal const int InventorySlots = 50;
    internal const int MouseSlot = 58;

    internal static StoragePlayer Local => Main.LocalPlayer.GetModPlayer<StoragePlayer>();
    internal Point16 Viewing { get; private set; } = Point16.NegativeOne;
    internal bool Waiting { get; private set; }
    internal string ChestName => TileUtils.TryGetChest(Viewing, out var chest) && chest.CustomName.Length > 0
        ? chest.CustomName : defaultChestName;
    internal StorageView View { get; private set; }
    internal bool ViewingChest => Viewing != Point16.NegativeOne;
    private bool closeOnNextUpdate;
    private string defaultChestName = string.Empty;

    internal void Open(Point16 position, string chestName)
    {
        Player.chest = -1;
        Player.sign = -1;
        Player.SetTalkNPC(-1);
        Main.editChest = false;
        Main.editSign = false;
        Main.npcChatText = string.Empty;
        Main.playerInventory = true;
        Main.recBigList = false;
        Main.CreativeMenu.CloseMenu();
        defaultChestName = chestName;
        CancelPendingCraft();
        View = default;
        Viewing = position;
        ModContent.GetInstance<UISystemShimmerChest>().Show();
        SoundEngine.PlaySound(SoundID.MenuOpen);
        Recipe.FindRecipes();
        Request(StorageAction.Open);
    }

    internal void Close(bool notifyServer = true, bool clickedChest = false)
    {
        if (Viewing == Point16.NegativeOne)
            return;

        Point16 position = Viewing;
        if (notifyServer && Main.netMode == NetmodeID.MultiplayerClient)
            ShimmerChest.SendRequest(StorageAction.Close, position, clickedChest ? 1 : 0);

        Viewing = Point16.NegativeOne;
        View = default;
        CancelPendingCraft();
        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            ModContent.GetInstance<UISystemShimmerChest>().Hide();
            if (!Main.gameMenu)
                Recipe.FindRecipes();
        }
        if (clickedChest && Main.netMode != NetmodeID.MultiplayerClient && InReach(Player, position))
            PulseOnInteraction(position);
    }

    internal void CloseIfViewing(Point16 position)
    {
        if (Viewing == position)
            Close();
    }

    internal static bool InReach(Player player, Point16 position)
    {
        Vector2 center = player.Center / 16f;
        return Math.Abs(center.X - position.X - 1f) <= Player.tileRangeX + 1
            && Math.Abs(center.Y - position.Y - 1f) <= Player.tileRangeY + 1;
    }

    public override void OnEnterWorld()
    {
        Close(false);
        Waiting = false;
        closeOnNextUpdate = false;
    }

    public override void UpdateDead() => Close(Main.netMode != NetmodeID.Server);

    public override void PostUpdate()
    {
        if (pendingRecipe != null && Main.GameUpdateCount - requestTick >= 600)
        {
            pendingRecipe = null;
            Waiting = false;
        }
        if (Viewing == Point16.NegativeOne)
            return;

        bool isLocal = !Main.dedServ && Player.whoAmI == Main.myPlayer;
        if (closeOnNextUpdate || !InReach(Player, Viewing) || !TileUtils.TryGetChest(Viewing, out _)
            || (isLocal && ((!Main.playerInventory && !ModContent.GetInstance<UISystemShimmerChest>().IsRenaming)
                || Player.chest != -1 || Player.sign >= 0 || Player.talkNPC >= 0
                || Main.CreativeMenu.Enabled)))
        {
            closeOnNextUpdate = false;
            Close(Main.netMode != NetmodeID.Server);
        }
    }

    public override bool ShiftClickSlot(Item[] inventory, int context, int slot)
    {
        if (!IsBackpackSlot(inventory, context, slot))
            return false;

        Item item = inventory[slot];
        if (!Waiting && Main.mouseItem.IsAir && CanDeposit(item))
            Request(StorageAction.DepositSlot, slot);

        return true;
    }

    public override bool HoverSlot(Item[] inventory, int context, int slot)
    {
        if (!ItemSlot.ShiftInUse || !IsBackpackSlot(inventory, context, slot))
            return false;

        if (!Waiting && Main.mouseItem.IsAir && CanDeposit(inventory[slot]))
            Main.cursorOverride = CursorOverrideID.InventoryToChest;
        return true;
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Waiting)
        {
            Player.controlThrow = false;
            Player.controlUseItem = false;
            Player.controlUseTile = false;
        }
    }

    private bool IsBackpackSlot(Item[] inventory, int context, int slot) =>
        Viewing != Point16.NegativeOne && inventory == Player.inventory
        && context == ItemSlot.Context.InventoryItem && (uint)slot < InventorySlots;

    internal bool CanDeposit(Item item) =>
        !item.IsAir && !item.favorited && (View.Total == 0 || View.ItemType == item.type);

    internal void Request(StorageAction action, int argument = -1) => RequestAt(action, Viewing, argument);

    internal void Rename(string name) => RequestAt(StorageAction.Rename, Viewing,
        name: name == defaultChestName ? string.Empty : name);

    internal void RequestAt(StorageAction action, Point16 position, int argument = -1, string name = null)
    {
        if (Waiting && action != StorageAction.Open)
            return;

        if (action is StorageAction.DepositCursor or StorageAction.WithdrawCursor or StorageAction.WithdrawOneCursor
            || action == StorageAction.AttachFrame && argument == MouseSlot)
        {
            Player.inventory[MouseSlot] = Main.mouseItem.Clone();
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: MouseSlot);
        }
        else if (action == StorageAction.AttachFrame && Main.netMode == NetmodeID.MultiplayerClient
            && (uint)argument < InventorySlots)
        {
            NetMessage.SendData(MessageID.SyncEquipment, number: Player.whoAmI, number2: argument);
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ulong depositSlots = 0;
            if (action is StorageAction.DepositSlot or StorageAction.DepositAll)
            {
                for (int index = 0; index < InventorySlots; index++)
                {
                    if (!Player.inventory[index].IsAir && !Player.inventory[index].favorited)
                        depositSlots |= 1UL << index;
                }
            }

            Waiting = action != StorageAction.Open;
            ShimmerChest.SendRequest(action, position, argument, depositSlots, name);
        }
        else
        {
            var slots = new HashSet<int>();
            bool moved = Apply(action, position, argument, ulong.MaxValue, slots, name);
            if (slots.Contains(MouseSlot))
                Main.mouseItem = Player.inventory[MouseSlot].Clone();
            Complete(moved, action);
        }
    }

    internal bool Apply(StorageAction action, Point16 position, int argument, ulong depositSlots, ISet<int> changedSlots,
        string name = null)
    {
        if (action == StorageAction.Close)
        {
            if (Viewing == position)
                Close(notifyServer: false, clickedChest: argument == 1);
            return false;
        }

        if (!Player.active || Player.dead || !InReach(Player, position) || !TileUtils.TryGetChest(position, out var chest))
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
                closeOnNextUpdate = true;
            return false;
        }

        if (action == StorageAction.Open)
        {
            Viewing = position;
            ShimmerChest.PublishView(this, chest);
            PulseOnInteraction(position);
            return false;
        }

        if (action == StorageAction.AttachFrame)
        {
            if (((uint)argument >= InventorySlots && argument != MouseSlot) || !chest.AttachFrame(Player.inventory[argument]))
                return false;

            changedSlots.Add(argument);
            ShimmerChest.PublishChange(chest, chest.IsEmpty, tileEntityChanged: true);
            return true;
        }

        if (action == StorageAction.DetachFrame)
        {
            if (!chest.DetachFrame())
                return false;

            ShimmerChest.PublishChange(chest, chest.IsEmpty, tileEntityChanged: true);
            return true;
        }

        if (Viewing != position)
            return false;

        if (chest.CraftReserved && action is StorageAction.WithdrawStack or StorageAction.WithdrawAll
            or StorageAction.WithdrawCursor or StorageAction.WithdrawOneCursor)
            return false;

        if (action == StorageAction.Rename)
        {
            if (!chest.Rename(name ?? string.Empty))
                return false;

            ShimmerChest.PublishChange(chest, chest.IsEmpty, tileEntityChanged: true);
            return true;
        }

        bool wasEmpty = chest.IsEmpty;
        bool moved = false;
        switch (action)
        {
            case StorageAction.DepositSlot:
                if ((uint)argument < InventorySlots && (depositSlots & (1UL << argument)) != 0)
                {
                    moved = chest.Deposit(Player.inventory[argument]);
                    if (moved)
                        changedSlots.Add(argument);
                }
                break;
            case StorageAction.DepositAll:
                // Only an explicit single-item deposit may reassign an empty labeled chest.
                bool respectLabel = chest.IsEmpty && chest.HasFrame && chest.QuickStackItemType > ItemID.None;
                for (int index = HotbarSlots; index < InventorySlots; index++)
                {
                    if ((depositSlots & (1UL << index)) != 0
                        && chest.Deposit(Player.inventory[index], matchingOnly: respectLabel))
                    {
                        changedSlots.Add(index);
                        moved = true;
                    }
                }
                break;
            case StorageAction.DepositCursor:
                moved = chest.Deposit(Player.inventory[MouseSlot]);
                if (moved)
                    changedSlots.Add(MouseSlot);
                break;
            case StorageAction.WithdrawStack:
                moved = chest.Withdraw(Player, argument, oneStack: true, changedSlots);
                break;
            case StorageAction.WithdrawAll:
                moved = chest.WithdrawAll(Player, changedSlots);
                break;
            case StorageAction.WithdrawCursor:
            case StorageAction.WithdrawOneCursor:
                moved = chest.WithdrawToCursor(Player, argument, action == StorageAction.WithdrawOneCursor, changedSlots);
                break;
        }

        if (moved)
            ShimmerChest.PublishChange(chest, wasEmpty);

        return moved;
    }

    internal void SetView(Point16 position, StorageView view)
    {
        if (Viewing != position)
            return;

        if (view.Groups is { Length: > 1 })
        {
            var comparer = StringComparer.Create(Language.ActiveCulture.CultureInfo, ignoreCase: true);
            view = view with { Groups = view.Groups.OrderBy(group => group.Prefix != 0)
                .ThenBy(group => PrefixName(group.Prefix), comparer).ThenBy(group => group.Prefix).ToArray() };
        }
        bool materialsChanged = View.ItemType != view.ItemType || View.Total != view.Total;
        View = view;
        if (materialsChanged)
            RefreshCraftingMaterials();
    }

    private static string PrefixName(int prefix) => PrefixLoader.GetPrefix(prefix)?.DisplayName.Value
        ?? ((uint)prefix < Lang.prefix.Length ? Lang.prefix[prefix]?.Value : null) ?? string.Empty;

    private static void PulseOnInteraction(Point16 position)
    {
        if (TileUtils.TryGetChest(position, out _)
            && TileLoader.GetTile(Main.tile[position.X, position.Y].TileType) is StorageChestTile tile)
            tile.PulseOnInteraction(position);
    }

    internal void Complete(bool moved, StorageAction action)
    {
        if (action is not (StorageAction.Open or StorageAction.Close))
            Waiting = false;
        if (action == StorageAction.Rename)
            return;
        if (!moved)
        {
            if (action == StorageAction.WithdrawAll && View.Total > 0)
                SoundEngine.PlaySound(SoundID.MenuTick);
            return;
        }

        SoundEngine.PlaySound(action is StorageAction.AttachFrame or StorageAction.DetachFrame ? SoundID.Dig : SoundID.Grab);
        Recipe.FindRecipes();
    }
}

internal readonly record struct StorageView(int ItemType, long Total, StorageGroupView[] Groups);

internal readonly record struct StorageGroupView(int Prefix, long Count);

internal enum StorageAction : byte
{
    // Retain the packet values of the remaining actions.
    Open,
    Close,
    DepositSlot,
    DepositAll,
    WithdrawStack = 5,
    WithdrawAll,
    DepositCursor = 8,
    WithdrawCursor,
    WithdrawOneCursor,
    AttachFrame,
    DetachFrame,
    Rename
}
