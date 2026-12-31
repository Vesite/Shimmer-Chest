using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;

namespace ShimmerChest;

internal static class ShimmerChestVisuals
{
    internal const float EmptyFrameIconOpacity = 0.4f;
    private static readonly Color Pink = new(250, 113, 221);
    private static readonly Color Cyan = new(103, 224, 255);
    private static readonly Dictionary<Texture2D, Texture2D> Masks = new();

    internal static void DrawPanelEdge(SpriteBatch spriteBatch, Rectangle bounds)
    {
        const int shineLength = 72;
        const int segmentWidth = 6;
        int left = bounds.Left + 10;
        int right = bounds.Right - 10;
        float phase = Main.GlobalTimeWrappedHourly * 0.32f % 1f;
        int shineStart = left - shineLength + (int)(phase * (right - left + shineLength));

        for (int offset = 0; offset < shineLength; offset += segmentWidth)
        {
            int start = Math.Max(left, shineStart + offset);
            int end = Math.Min(right, shineStart + offset + segmentWidth);
            if (end <= start)
                continue;

            float t = (offset + segmentWidth / 2f) / shineLength;
            float intensity = 1f - Math.Abs(2f * t - 1f);
            Color tint = Color.Lerp(Color.Lerp(Pink, Cyan, t), Color.White, intensity * 0.45f) * (intensity * 0.55f);
            spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(start, bounds.Top + 2, end - start, 2), tint);
        }
    }

    internal static void Draw(SpriteBatch spriteBatch, Texture2D texture, Rectangle source, Vector2 position,
        float scale, Point offset, Point size, float phaseOffset, float brightness)
    {
        if (brightness <= 0)
            return;

        Texture2D mask = GetMask(texture);
        float phase = (Main.GlobalTimeWrappedHourly * 0.48f + phaseOffset) % 1f;
        float hue = 0.5f + 0.5f * MathF.Cos(phase * MathHelper.TwoPi);
        Color glaze = Color.Lerp(Pink, Cyan, hue) * (0.32f * brightness);
        DrawRegion(spriteBatch, mask, source, position, scale, glaze);

        const int bandWidth = 10;
        int diagonal = size.Y / 2;
        int edge = (int)(phase * (size.X + diagonal + 2 * bandWidth)) - diagonal - bandWidth;
        if (edge + offset.Y / 2 - offset.X >= source.Width
            || edge + (offset.Y + source.Height - 1) / 2 - offset.X + bandWidth <= 0)
            return;

        Color pink = Pink * (0.65f * brightness);
        Color white = Color.White * (0.84f * brightness);
        Color cyan = Cyan * (0.70f * brightness);
        for (int y = 0; y < source.Height; y += 3)
        {
            int x = edge + (offset.Y + y) / 2 - offset.X;
            if (x >= source.Width)
                break;
            if (x + bandWidth <= 0)
                continue;

            int height = Math.Min(3, source.Height - y);
            DrawBand(spriteBatch, mask, source, position, scale, x, y, 4, height, pink);
            DrawBand(spriteBatch, mask, source, position, scale, x + 4, y, 2, height, white);
            DrawBand(spriteBatch, mask, source, position, scale, x + 6, y, 4, height, cyan);
        }
    }

    private static void DrawBand(SpriteBatch spriteBatch, Texture2D mask, Rectangle source, Vector2 position,
        float scale, int x, int y, int width, int height, Color color)
    {
        int start = Math.Max(0, x);
        int end = Math.Min(source.Width, x + width);
        if (end <= start)
            return;

        var band = new Rectangle(source.X + start, source.Y + y, end - start, height);
        DrawRegion(spriteBatch, mask, band, position + new Vector2(start, y) * scale, scale, color);
    }

    private static void DrawRegion(SpriteBatch spriteBatch, Texture2D mask, Rectangle source, Vector2 position,
        float scale, Color color) =>
        spriteBatch.Draw(mask, position, source, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);

    internal static void PrepareMask(Asset<Texture2D> texture)
    {
        if (texture?.IsLoaded == true && !texture.Value.IsDisposed)
            GetMask(texture.Value);
    }

    private static Texture2D GetMask(Texture2D texture)
    {
        if (Masks.TryGetValue(texture, out Texture2D mask) && !mask.IsDisposed)
            return mask;

        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        for (int i = 0; i < pixels.Length; i++)
        {
            byte alpha = pixels[i].A;
            pixels[i] = new Color(alpha, alpha, alpha, alpha);
        }

        mask = new Texture2D(texture.GraphicsDevice, texture.Width, texture.Height);
        mask.SetData(pixels);
        Masks[texture] = mask;
        return mask;
    }

    internal static void Clear()
    {
        foreach (Texture2D mask in Masks.Values)
        {
            if (!mask.IsDisposed)
                mask.Dispose();
        }
        Masks.Clear();
    }
}
