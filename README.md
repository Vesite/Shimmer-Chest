# Shimmered Chests

A Terraria 1.4.4 mod that lets you store an infinite amount of a single item type in one chest.

I originally made this for my own late-game vanilla worlds because I like to hoard pretty much everything. If you've ever had to sort through all the drops from a Pumpkin Moon or a Dungeon farm, you probably know why. With Shimmer Chests you only need one chest for each type of drop.

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3023014857) · [My original suggestion on the Terraria forums](https://forums.terraria.org/index.php?threads/infinite-chests-for-single-items.115468/)

## How it works

Throw any vanilla chest into Shimmer. A Gold Chest becomes a Shimmered Gold Chest, a Boreal Wood Chest becomes a Shimmered Boreal Wood Chest, and so on. Throw it back in to get the original chest back. This replaces the usual Shimmer decrafting for those chests.

## Screenshots

<p>
  <a href="screenshots/workshop-1.jpeg"><img src="screenshots/workshop-1.jpeg" width="49%" alt="A shimmered chest above a pool of Shimmer"></a>
  <a href="screenshots/workshop-2.jpeg"><img src="screenshots/workshop-2.jpeg" width="49%" alt="Several shimmered chest styles on display"></a>
</p>
<p>
  <a href="screenshots/workshop-3.jpeg"><img src="screenshots/workshop-3.jpeg" width="49%" alt="Stone blocks stored in a single chest slot"></a>
  <a href="screenshots/workshop-4.jpeg"><img src="screenshots/workshop-4.jpeg" width="49%" alt="Cactus swords grouped by modifier"></a>
</p>

## Checklist
- [x] Make Shimmer Chests work in multiplayer, even when two people have the same chest open.
- [x] Keep the chest and the blocks under it from breaking while there are items inside.
- [x] Get rid of the old workaround where breaking a chest dropped everything on the ground. You could actually lose items if you hit Terraria's item limit.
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


<details>
<summary>Building and testing the mod</summary>

This release targets stable **tModLoader v2026.10.3.1** (Terraria **1.4.4.9**). For a local test, place `ShimmerChest.tmod` in the folder opened by **Workshop → Manage Mods → Open Mods Folder**. Enable **Shimmer Chest**, reload mods, and use a test world with a Shimmer pool.

For source builds, put the source in a folder named `ShimmerChest` inside tModLoader's `ModSources` directory. Use **Workshop → Develop Mods → Build + Reload**. A checkout named `Shimmer-Chest` supports an IDE compile using `ShimmerChest.csproj`. If tModLoader is outside the default Steam directory, set the MSBuild property `TmlInstallDir` to the directory containing `tMLMod.targets`.

</details>
