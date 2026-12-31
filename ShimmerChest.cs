using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using ShimmerChest.Furniture;
using ShimmerChest.Items;

namespace ShimmerChest;

public class ShimmerChest : Mod
{
    private readonly Dictionary<(int Tile, int Style), ShimmeredChestItem> variants = new();
    private volatile bool unloading;
    private readonly Dictionary<(int Type, bool Framed), (Point16 Position, float Distance)> nearby = new();
    private ulong nearbyTick;
    private Vector2 nearbyOrigin;
    private int nearbyEntityCount = -1;

    public override void Load()
    {
        RegisterVariants(TileID.Containers, Chest.chestItemSpawn);
        RegisterVariants(TileID.Containers2, Chest.chestItemSpawn2);
        On_Chest.PutItemInNearbyChest += QuickStack;
        On_Player.PlaceThing_Tiles += PlaceItemFrame;
        On_Player.PickTile += MineItemFrame;
        On_Wiring.DeActive += KeepChestSupportsActive;
        if (!Main.dedServ)
        {
            On_Main.CraftItem += StoragePlayer.CraftItem;
            On_Recipe.FindRecipes += StoragePlayer.FindRecipes;
        }
    }

    public override void PostSetupContent()
    {
        // Prepare loaded textures on the graphics thread before the first inventory draw.
        if (!Main.dedServ)
            Main.QueueMainThreadAction(PrepareShimmerTextures);
    }

    private void PrepareShimmerTextures()
    {
        if (unloading)
            return;

        ShimmerChestVisuals.PrepareMask(TextureAssets.Tile[ModContent.TileType<ShimmeredChest>()]);
        ShimmerChestVisuals.PrepareMask(TextureAssets.Tile[ModContent.TileType<ShimmeredChest2>()]);
        foreach (var variant in variants.Values)
            ShimmerChestVisuals.PrepareMask(TextureAssets.Item[variant.Type]);
    }

    public override void Unload()
    {
        unloading = true;
        On_Chest.PutItemInNearbyChest -= QuickStack;
        On_Player.PlaceThing_Tiles -= PlaceItemFrame;
        On_Player.PickTile -= MineItemFrame;
        On_Wiring.DeActive -= KeepChestSupportsActive;
        if (!Main.dedServ)
        {
            On_Main.CraftItem -= StoragePlayer.CraftItem;
            On_Recipe.FindRecipes -= StoragePlayer.FindRecipes;
            // tModLoader can unload on a worker. Keep all mask access, including
            // disposal, on the graphics thread after any queued texture preparation.
            Main.QueueMainThreadAction(ShimmerChestVisuals.Clear);
        }
    }

    private void RegisterVariants(int tile, int[] itemTypes)
    {
        var registered = new HashSet<int>();
        for (int style = 0; style < itemTypes.Length; style++)
        {
            int vanillaItem = itemTypes[style];
            if (vanillaItem <= 0 || !registered.Add(vanillaItem))
                continue;

            var variant = new ShimmeredChestItem(vanillaItem, tile, style);
            AddContent(variant);
            variants.Add((tile, style), variant);
        }
    }

    internal static int GetVariant(int tile, int style) =>
        Instance.variants.TryGetValue((tile, style), out var variant) ? variant.Type : 0;

    private Item QuickStack(On_Chest.orig_PutItemInNearbyChest original, Item item, Vector2 position)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || item.IsAir || item.favorited)
            return original(item, position);

        // Terraria calls this once per inventory slot in the same Quick Stack action.
        IndexNearbyChests(position);
        if (TryStackInto(item, position, framed: true))
            return item;

        Item remaining = original(item, position);
        if (!remaining.IsAir)
            TryStackInto(remaining, position, framed: false);
        return remaining;
    }

    private void IndexNearbyChests(Vector2 position)
    {
        if (nearbyTick == Main.GameUpdateCount && nearbyOrigin == position
            && nearbyEntityCount == TileEntity.ByPosition.Count)
            return;

        nearby.Clear();
        nearbyTick = Main.GameUpdateCount;
        nearbyOrigin = position;
        nearbyEntityCount = TileEntity.ByPosition.Count;
        const float rangeSquared = Chest.chestStackRange * Chest.chestStackRange;
        foreach (TileEntity entity in TileEntity.ByPosition.Values)
        {
            if (entity is not ShimmerChestTileEntity chest)
                continue;

            float distance = Vector2.DistanceSquared(position, chest.Position.ToWorldCoordinates(16, 16));
            if (distance > rangeSquared)
                continue;

            int type = chest.QuickStackItemType;
            var key = (type, chest.HasFrame);
            if (type > 0 && (!nearby.TryGetValue(key, out var closest) || distance < closest.Distance))
                nearby[key] = (chest.Position, distance);
        }
    }

    private bool TryStackInto(Item item, Vector2 position, bool framed)
    {
        if (!nearby.TryGetValue((item.type, framed), out var match)
            || !TileUtils.TryGetChest(match.Position, out var chest) || chest.HasFrame != framed)
            return false;

        Item displayItem = ContentSamples.ItemsByType[item.type];
        int amount = item.stack;
        bool wasEmpty = chest.IsEmpty;
        if (!chest.Deposit(item, matchingOnly: true))
            return false;

        Chest.VisualizeChestTransfer(position, chest.Position.ToWorldCoordinates(16, 16), displayItem, amount);
        PublishChange(chest, wasEmpty, quickStack: true);
        return true;
    }

    private static void PlaceItemFrame(On_Player.orig_PlaceThing_Tiles original, Player player)
    {
        Item held = player.HeldItem;
        int x = Player.tileTargetX;
        int y = Player.tileTargetY;
        if (player.whoAmI != Main.myPlayer || held.type != ItemID.ItemFrame
            || !TileUtils.TryGetChest(x, y, out var chest))
        {
            original(player);
            return;
        }

        StoragePlayer storage = player.GetModPlayer<StoragePlayer>();
        if (!chest.HasFrame && !storage.Waiting && player.ItemTimeIsZero
            && player.itemAnimation > 0 && player.controlUseItem && StoragePlayer.InReach(player, chest.Position))
        {
            player.ApplyItemTime(held, callUseItem: false);
            storage.RequestAt(StorageAction.AttachFrame, chest.Position, player.selectedItem);
        }
    }

    private static void MineItemFrame(On_Player.orig_PickTile original, Player player, int x, int y, int pickPower)
    {
        if (player.whoAmI == Main.myPlayer && pickPower > 0 && TileUtils.TryGetChest(x, y, out var chest)
            && chest.HasFrame && StoragePlayer.InReach(player, chest.Position))
        {
            player.GetModPlayer<StoragePlayer>().RequestAt(StorageAction.DetachFrame, chest.Position);
            return;
        }

        original(player, x, y, pickPower);
    }

    private static void KeepChestSupportsActive(On_Wiring.orig_DeActive original, int x, int y)
    {
        if (!TileUtils.TryGetChest(x, y - 1, out var chest) || chest.Position.Y + 2 != y)
            original(x, y);
    }

    private enum Packet : byte
    {
        Request,
        View,
        Result,
        ReserveCraft,
        CraftReady,
        FinishCraft
    }

    private static ShimmerChest Instance => ModContent.GetInstance<ShimmerChest>();

    private static ModPacket CraftPacket(Packet kind, Point16 position, int id)
    {
        ModPacket packet = Instance.GetPacket();
        packet.Write((byte)kind);
        WritePoint(packet, position);
        packet.Write(id);
        return packet;
    }

    internal static void RequestCraft(Point16 position, int id, int recipeIndex, int type)
    {
        ModPacket packet = CraftPacket(Packet.ReserveCraft, position, id);
        packet.Write(recipeIndex);
        packet.Write(type);
        packet.Send();
    }

    internal static void FinishCraft(Point16 position, int id, int amount)
    {
        ModPacket packet = CraftPacket(Packet.FinishCraft, position, id);
        packet.Write(amount);
        packet.Send();
    }

    private static void ReserveCraft(int playerId, Point16 position, int id, int recipeIndex, int type)
    {
        Player player = Main.player[playerId];
        if (!player.active)
            return;

        if (!player.dead && (uint)recipeIndex < Recipe.numRecipes
            && player.GetModPlayer<StoragePlayer>().Viewing == position && StoragePlayer.InReach(player, position)
            && TileUtils.TryGetChest(position, out var chest) && !chest.IsEmpty && chest.ItemType == type)
        {
            int needed = StoragePlayer.RequiredFromChest(Main.recipe[recipeIndex], type);
            var items = chest.ReserveCraft(playerId, id, needed);
            if (items != null)
            {
                ModPacket reply = CraftPacket(Packet.CraftReady, position, id);
                reply.Write7BitEncodedInt(items.Count);
                foreach (Item item in items)
                {
                    ItemIO.Send(item, reply, writeStack: true);
                    if (reply.BaseStream.Length > ushort.MaxValue)
                        break;
                }
                if (reply.BaseStream.Length <= ushort.MaxValue)
                {
                    reply.Send(playerId);
                    return;
                }
                chest.FinishCraft(playerId, id, 0);
            }
        }

        ModPacket denied = CraftPacket(Packet.CraftReady, position, id);
        denied.Write7BitEncodedInt(0);
        denied.Send(playerId);
    }

    internal static void SendRequest(StorageAction action, Point16 position, int argument = -1, ulong depositSlots = 0,
        string name = null)
    {
        ModPacket packet = Instance.GetPacket();
        packet.Write((byte)Packet.Request);
        packet.Write((byte)action);
        WritePoint(packet, position);
        packet.Write(argument);
        packet.Write(depositSlots);
        if (action == StorageAction.Rename)
            packet.Write(name ?? string.Empty);
        packet.Send();
    }

    internal static void PublishView(StoragePlayer viewer, ShimmerChestTileEntity chest, StorageView? snapshot = null)
    {
        StorageView view = snapshot ?? chest.GetView();
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            viewer.SetView(chest.Position, view);
            return;
        }

        ModPacket packet = Instance.GetPacket();
        packet.Write((byte)Packet.View);
        WritePoint(packet, chest.Position);
        WriteView(packet, view);
        packet.Send(viewer.Player.whoAmI);
    }

    internal static void PublishChange(ShimmerChestTileEntity chest, bool wasEmpty,
        bool tileEntityChanged = false, bool quickStack = false)
    {
        // Refilling an empty frame via Quick Stack preserves its assigned type.
        if (tileEntityChanged || (!quickStack && wasEmpty != chest.IsEmpty))
            Instance.nearbyEntityCount = -1;

        if (Main.netMode == NetmodeID.Server && (tileEntityChanged || chest.IsEmpty != wasEmpty))
            chest.OnNetPlace();

        StorageView? snapshot = null;
        foreach (Player player in Main.ActivePlayers)
        {
            StoragePlayer viewer = player.GetModPlayer<StoragePlayer>();
            if (viewer.Viewing == chest.Position && StoragePlayer.InReach(player, chest.Position))
                PublishView(viewer, chest, snapshot ??= chest.GetView());
        }
    }

    public override void HandlePacket(BinaryReader reader, int whoAmI)
    {
        switch ((Packet)reader.ReadByte())
        {
            case Packet.ReserveCraft when Main.netMode == NetmodeID.Server && (uint)whoAmI < Main.maxPlayers:
                Point16 target = ReadPoint(reader);
                int requestId = reader.ReadInt32();
                int recipeIndex = reader.ReadInt32();
                int type = reader.ReadInt32();
                Main.QueueMainThreadAction(() => ReserveCraft(whoAmI, target, requestId, recipeIndex, type));
                break;
            case Packet.CraftReady when Main.netMode == NetmodeID.MultiplayerClient:
                Point16 source = ReadPoint(reader);
                int craftId = reader.ReadInt32();
                int count = reader.Read7BitEncodedInt();
                var ingredients = count > 0 ? new List<Item>(count) : null;
                for (int index = 0; index < count; index++)
                    ingredients.Add(ItemIO.Receive(reader, readStack: true));
                Main.QueueMainThreadAction(() => StoragePlayer.Local.CraftReady(source, craftId, ingredients));
                break;
            case Packet.FinishCraft when Main.netMode == NetmodeID.Server && (uint)whoAmI < Main.maxPlayers:
                Point16 reserved = ReadPoint(reader);
                int reservationId = reader.ReadInt32();
                int amount = reader.ReadInt32();
                Main.QueueMainThreadAction(() =>
                {
                    if (TileUtils.TryGetChest(reserved, out var chest))
                        chest.FinishCraft(whoAmI, reservationId, amount);
                });
                break;
            case Packet.Request when Main.netMode == NetmodeID.Server && (uint)whoAmI < Main.maxPlayers:
                StorageAction action = (StorageAction)reader.ReadByte();
                Point16 position = ReadPoint(reader);
                int argument = reader.ReadInt32();
                ulong depositSlots = reader.ReadUInt64();
                string name = action == StorageAction.Rename ? reader.ReadString() : null;
                if (Enum.IsDefined(action))
                    Main.QueueMainThreadAction(() => HandleRequest(whoAmI, action, position, argument, depositSlots, name));
                break;
            case Packet.View when Main.netMode == NetmodeID.MultiplayerClient:
                Point16 viewedPosition = ReadPoint(reader);
                StorageView view = ReadView(reader);
                Main.QueueMainThreadAction(() => StoragePlayer.Local.SetView(viewedPosition, view));
                break;
            case Packet.Result when Main.netMode == NetmodeID.MultiplayerClient:
                StorageAction completed = (StorageAction)reader.ReadByte();
                bool moved = reader.ReadBoolean();
                int changed = reader.ReadByte();
                var updates = new List<(byte Slot, Item Item)>(changed);
                for (int index = 0; index < changed; index++)
                    updates.Add((reader.ReadByte(), ItemIO.Receive(reader, readStack: true, readFavorite: true)));

                Main.QueueMainThreadAction(() =>
                {
                    foreach ((byte updatedSlot, Item updatedItem) in updates)
                    {
                        if (updatedSlot <= StoragePlayer.MouseSlot)
                            Main.LocalPlayer.inventory[updatedSlot] = updatedItem;
                        if (updatedSlot == StoragePlayer.MouseSlot)
                            Main.mouseItem = updatedItem.Clone();
                    }
                    StoragePlayer.Local.Complete(moved, completed);
                });
                break;
        }
    }

    private void HandleRequest(int playerId, StorageAction action, Point16 position, int argument, ulong depositSlots,
        string name)
    {
        Player player = Main.player[playerId];
        if (!player.active)
            return;

        var changedSlots = new HashSet<int>();
        bool moved = player.GetModPlayer<StoragePlayer>().Apply(action, position, argument, depositSlots, changedSlots, name);
        if (action is StorageAction.Open or StorageAction.Close)
            return;

        ModPacket response = GetPacket();
        response.Write((byte)Packet.Result);
        response.Write((byte)action);
        response.Write(moved);
        response.Write((byte)changedSlots.Count);
        foreach (int changedSlot in changedSlots)
        {
            response.Write((byte)changedSlot);
            ItemIO.Send(player.inventory[changedSlot], response, writeStack: true, writeFavorite: true);
            NetMessage.SendData(MessageID.SyncEquipment, ignoreClient: playerId, number: playerId, number2: changedSlot);
        }
        response.Send(playerId);
    }

    private static void WriteView(BinaryWriter writer, StorageView view)
    {
        writer.Write7BitEncodedInt(view.ItemType);
        writer.Write7BitEncodedInt64(view.Total);
        writer.Write7BitEncodedInt(view.Groups.Length);
        foreach (StorageGroupView group in view.Groups)
        {
            writer.Write7BitEncodedInt(group.Prefix);
            writer.Write7BitEncodedInt64(group.Count);
        }
    }

    private static StorageView ReadView(BinaryReader reader)
    {
        int itemType = reader.Read7BitEncodedInt();
        long total = reader.Read7BitEncodedInt64();
        var groups = new StorageGroupView[reader.Read7BitEncodedInt()];
        for (int index = 0; index < groups.Length; index++)
            groups[index] = new StorageGroupView(reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt64());

        return new StorageView(itemType, total, groups);
    }

    private static Point16 ReadPoint(BinaryReader reader) => new(reader.ReadInt16(), reader.ReadInt16());

    private static void WritePoint(BinaryWriter writer, Point16 position)
    {
        writer.Write(position.X);
        writer.Write(position.Y);
    }
}
