using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Cil;
using Terraria;
using Terraria.GameContent.UI.States;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using ShimmerChest.Furniture;

namespace ShimmerChest.UI;

public class UISystemShimmerChest : ModSystem
{
    private UserInterface userInterface;
    private UICanvasShimmerChest canvas;
    private GameTime lastUpdate;
    private UIVirtualKeyboard renameKeyboard;
    internal bool IsRenaming => renameKeyboard != null && Main.inFancyUI && Main.InGameUI.CurrentState == renameKeyboard;

    public override void Load()
    {
        if (!Main.dedServ)
        {
            canvas = new UICanvasShimmerChest();
            userInterface = new UserInterface();
            On_ChestUI.Draw += DrawChest;
            IL_Main.DrawBestiaryIcon += UseChestLayoutForUtility;
            IL_Main.DrawEmoteBubblesButton += UseChestLayoutForUtility;
            IL_Main.DrawTrashItemSlot += UseChestLayoutForUtility;
            IL_Main.DrawInventory += HideInventoryActions;
        }
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            if (renameKeyboard != null)
                Main.QueueMainThreadAction(CloseKeyboard);
            On_ChestUI.Draw -= DrawChest;
            IL_Main.DrawBestiaryIcon -= UseChestLayoutForUtility;
            IL_Main.DrawEmoteBubblesButton -= UseChestLayoutForUtility;
            IL_Main.DrawTrashItemSlot -= UseChestLayoutForUtility;
            IL_Main.DrawInventory -= HideInventoryActions;
        }
    }

    public override void OnWorldUnload()
    {
        if (!Main.dedServ)
            StoragePlayer.Local.Close(false);
        Hide();
    }

    internal void Show()
    {
        canvas?.ResetPage();
        userInterface?.SetState(canvas);
    }

    internal void Hide()
    {
        CloseKeyboard();
        userInterface?.SetState(null);
    }

    internal void BeginRename()
    {
        StoragePlayer storage = StoragePlayer.Local;
        if (!ShouldDraw || storage.Waiting)
            return;

        // The inventory layer hides the keyboard's own text field for vanilla chest editing.
        // Keep the chest session open while the standalone keyboard owns the screen.
        renameKeyboard = new UIVirtualKeyboard(Language.GetTextValue("UI.EnterNewName"), string.Empty,
            FinishRename, () => FinishRename(null), inputMode: 0, allowEmpty: true);
        renameKeyboard.SetMaxInputLength(ShimmerChestTileEntity.MaxNameLength);
        renameKeyboard.Text = storage.ChestName;
        renameKeyboard.CustomEscapeAttempt = () =>
        {
            FinishRename(null);
            return true;
        };
        Main.clrInput();
        IngameFancyUI.OpenUIState(renameKeyboard);
        UIVirtualKeyboard.ShouldHideText = false;
        UIVirtualKeyboard.OffsetDown = 0;
    }

    private void FinishRename(string name)
    {
        if (!IsRenaming)
            return;

        CloseKeyboard();
        Main.playerInventory = true;
        if (name != null)
            StoragePlayer.Local.Rename(name);
    }

    private void CloseKeyboard()
    {
        if (IsRenaming)
            IngameFancyUI.Close();
        renameKeyboard = null;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        lastUpdate = gameTime;
        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient && !Main.gameMenu && StoragePlayer.Local.Waiting)
        {
            Main.mouseLeftRelease = false;
            Main.mouseRightRelease = false;
            Main.stackSplit = Math.Max(Main.stackSplit, 2);
            Main.LocalPlayer.noThrow = 2;
            Main.LocalPlayer.mouseInterface = true;
        }
        if (ShouldDraw)
        {
            canvas.SetChestTop(Main.instance.invBottom);
            userInterface.Update(gameTime);
        }
    }

    private bool ShouldDraw => userInterface?.CurrentState != null && Main.playerInventory
        && Main.LocalPlayer.chest == -1 && !Main.inFancyUI && !Main.recBigList && !Main.CreativeMenu.Enabled;

    private void UseChestLayoutForUtility(ILContext il)
    {
        if (!UseVisibleChestCheck(new ILCursor(il)))
            Mod.Logger.Warn($"Could not match the chest layout check in {il.Method.Name}.");
    }

    private void HideInventoryActions(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(MoveType.After, instruction => instruction.MatchCall(typeof(ChestUI), nameof(ChestUI.Draw)))
            || !UseVisibleChestCheck(cursor) || !UseVisibleChestCheck(cursor))
            Mod.Logger.Warn("Could not match the inventory Quick Stack and Sort visibility checks.");
    }

    private bool UseVisibleChestCheck(ILCursor cursor)
    {
        if (!cursor.TryGotoNext(MoveType.Before,
            instruction => instruction.MatchLdfld<Player>(nameof(Player.chest)),
            instruction => instruction.MatchLdcI4(-1),
            instruction => instruction.MatchBneUn(out _),
            instruction => instruction.MatchCall<Main>("get_npcShop")))
            return false;

        // Change the layout comparison without assigning a vanilla chest or bank to the player.
        cursor.Index++;
        cursor.EmitDelegate<Func<int, int>>(chest => chest == -1 && ShouldDraw ? -2 : chest);
        return true;
    }

    private void DrawChest(On_ChestUI.orig_Draw original, SpriteBatch spriteBatch)
    {
        if (!ShouldDraw || lastUpdate == null)
        {
            original(spriteBatch);
            return;
        }

        canvas.SetChestTop(Main.instance.invBottom);
        userInterface.Draw(spriteBatch, lastUpdate);
    }
}
