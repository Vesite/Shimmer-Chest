# Shimmer Chest

A Terraria 1.4.4 mod that lets you store an infinite amount of a single item type in one chest.

I originally made this for my own late-game vanilla worlds because I like to hoard pretty much everything. If you've ever had to sort through all the drops from a Pumpkin Moon or a Dungeon farm, you probably know why. With Shimmer Chests you only need one chest for each type of drop.

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3023014857) · [My original suggestion on the Terraria forums](https://forums.terraria.org/index.php?threads/infinite-chests-for-single-items.115468/)

## How do I get one?

Throw a vanilla chest into Shimmer. A Gold Chest becomes a Shimmered Gold Chest, a Boreal Wood Chest becomes a Shimmered Boreal Wood Chest, and so on. Throw it back in to get the original chest back. This replaces the usual Shimmer decrafting for those chests.

If you used the old version, your purple chests are now called **Legacy Shimmer Chests**. They keep their old look and everything you stored in them.

## My original checklist

- [x] Make Shimmer Chests work in multiplayer, even when two people have the same chest open.
- [x] Keep the chest and the blocks under it from breaking while there are items inside.
- [x] Get rid of the old workaround where breaking a chest dropped everything on the ground. You could actually lose items if you hit Terraria's item limit.
- [x] Make an empty chest drop where you broke it instead of on top of the player.
- [x] Fix the chest sometimes refusing to open.
- [x] Close the UI when leaving a world so it doesn't stick around and crash the game when you rejoin.
- [x] Stop clicks on the chest buttons from also using the item in your hand.
- [x] Fix the chest closing sound playing whenever you broke a chest.
- [x] Give each chest its own item name and count in the UI.
- [x] Save the contents when you leave and come back.
- [x] Save a list of actual items so they keep their extra data from other mods.
- [x] Keep the modifiers on weapons and accessories when you store them.
- [x] Give each modifier its own slot so you can pick the one you want. You can finally put 1,000 Shackles in one chest and still grab a Warding one.
- [x] Let you shift-click items in and out of the chest.
- [x] Fix shift-click sometimes picking up the item on your cursor instead.
- [x] Use Terraria's **Quick Stack to Nearby Chests** button and transfer animation. You can forget about the old Q hotkey.
- [x] Show the stored item on the front of the chest by placing an Item Frame on it.
- [x] Make Shimmer Chests by throwing chests into Shimmer. Throw them back in to reverse it.

## A few more things I added

- [x] Keep the look of the chest you picked, with a little pink, blue and white shimmer on the chest and its inventory icon.
- [x] Show the item name and exact total above the slots, even if you have several different modifiers.
- [x] Sort modifiers alphabetically, with unmodified items first.
- [x] Add **Loot All**, **Deposit All** and **Rename**. Custom names also show up on the map.
- [x] Craft directly from an open Shimmer Chest. Terraria uses what's in your inventory first.
- [x] Give labeled chests priority when you Quick Stack, even when they're empty.
- [x] Make **Deposit All** respect the label too. If you empty your Stone Block chest, the first Dirt Block in your inventory won't turn it into a dirt chest.
- [x] Show a faded item icon inside an empty labeled chest and keep the icon on the outside visible.
- [x] Let you change the label by putting a different item into the empty chest. Mine the Item Frame off to clear the label and get the frame back.
- [x] Make the chest UI work with the Journey menu and the expanded crafting list.
- [x] Keep the wiring on a Shimmered Dead Man's Chest working when you open and close it.

Left-click a slot to take a stack, right-click to take one item, or hold right-click to keep taking items. If you're holding a stack on your cursor, click anywhere inside the purple panel to deposit it.

This was my first Terraria mod. If you find a bug or have an idea for something I could improve, [open an issue](https://github.com/Vesite/Shimmer-Chest/issues). Pull requests are very welcome too!

<details>
<summary>Building and testing the mod</summary>

This release targets stable **tModLoader v2026.10.3.1** (Terraria **1.4.4.9**). For a local test, place `ShimmerChest.tmod` in the folder opened by **Workshop → Manage Mods → Open Mods Folder**. Enable **Shimmer Chest**, reload mods, and use a test world with a Shimmer pool.

For source builds, put the source in a folder named `ShimmerChest` inside tModLoader's `ModSources` directory. Use **Workshop → Develop Mods → Build + Reload**. A checkout named `Shimmer-Chest` supports an IDE compile using `ShimmerChest.csproj`. If tModLoader is outside the default Steam directory, set the MSBuild property `TmlInstallDir` to the directory containing `tMLMod.targets`.

### In-game smoke test

1. Throw wooden and crystal chests into Shimmer. Place both, check their appearance, then break and Shimmer them again. Both should return their respective normal chest.
2. Deposit unmodified, Warding, and Menacing Shackles into one chest. Look for three icons with separate counts. Withdraw from the Warding slot and confirm the other counts stay the same. Check that a chest of Stone Blocks uses one large centered slot.
3. With a stackable item, left-click to pick up a stack, right-click to take one, then hold right-click to repeat. Deposit the cursor stack by clicking the grid. Shift-click in both directions and check that favorited items stay put.
4. Give a framed Shimmer Chest an item assignment, then empty it. Put the matching item in an ordinary chest and in your inventory. Use Quick Stack and check that the empty framed chest gets the inventory items and shows the vanilla transfer animation.
5. Save and reload an empty framed chest. Check that its dim icon and label survived. Manually deposit a different item and check that the frame updates. Empty the chest again and check that Quick Stack now uses the new label. Mine once to recover the frame.
6. Try to break a filled chest and its support. Empty the chest and check that it drops at its position.
7. Open the Journey menu, then open a Shimmer Chest. Check that the Journey menu closes and the crafting column remains unobstructed. Open the expanded crafting list and check that it takes over the chest area.
8. Wire a Shimmered Dead Man's Chest to a lamp and right-click it to open and close it. Check that both interactions toggle the lamp and that a pulse cannot deactivate the chest's supports.
9. In multiplayer, open a chest on two clients. Deposit on one client and check the other client's count. Save and rejoin to check the total and frame assignment.
10. Empty a chest labeled for Stone Blocks. Put Dirt Blocks before Stone Blocks in your backpack and click Deposit All. Only Stone Blocks should move. Repeat without any stone and check the label remains. Shift-click dirt to deliberately change the label.
11. With no other wood available, keep three Wood in your inventory and seven in a framed chest. Open it and craft a Work Bench. Both sources should empty and the dim Wood label should remain. Repeat with a mix of wood types, and close the chest to verify the recipes disappear.
12. Have two players try to craft a Work Bench from the same last ten Wood. Check that only one bench is made. Also try closing the chest during a craft request, then reopening it and withdrawing the items.

</details>
