using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns text grids into crisp pixel-art sprites. Each character is one pixel,
/// looked up in a palette; '.' (or anything not in the palette) is transparent.
/// </summary>
public static class PixelArt
{
    public static Sprite Build(IList<string> rows, Dictionary<char, Color32> palette, int pixelsPerUnit, Vector2 pivot)
    {
        int h = rows.Count;
        int w = 0;
        foreach (var r in rows) w = Mathf.Max(w, r.Length);

        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            string row = rows[h - 1 - y]; // texture rows start at the bottom
            for (int x = 0; x < w; x++)
            {
                char ch = x < row.Length ? row[x] : '.';
                pixels[y * w + x] = palette.TryGetValue(ch, out var col) ? col : new Color32(0, 0, 0, 0);
            }
        }
        return MakeSprite(pixels, w, h, pixelsPerUnit, pivot, false);
    }

    public static Sprite MakeSprite(Color32[] pixels, int w, int h, int pixelsPerUnit, Vector2 pivot, bool fullRect)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        tex.SetPixels32(pixels);
        tex.Apply();
        var meshType = fullRect ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, pixelsPerUnit, 0, meshType);
    }
}

/// <summary>
/// A small drawing surface for building pixel-art sprites from shapes.
/// Coordinates start at the bottom-left pixel.
/// </summary>
public class PixelCanvas
{
    public readonly int Width, Height;
    readonly Color32[] px;

    public PixelCanvas(int width, int height)
    {
        Width = width;
        Height = height;
        px = new Color32[width * height];
    }

    public void Set(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        px[y * Width + x] = c;
    }

    public void SetWrap(int x, int y, Color32 c)
    {
        x = ((x % Width) + Width) % Width;
        y = ((y % Height) + Height) % Height;
        px[y * Width + x] = c;
    }

    public void Fill(Color32 c)
    {
        for (int i = 0; i < px.Length; i++) px[i] = c;
    }

    public void Rect(int x, int y, int w, int h, Color32 c)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                Set(i, j, c);
    }

    public void Ellipse(float cx, float cy, float rx, float ry, Color32 c)
    {
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float dx = (x + 0.5f - cx) / rx;
                float dy = (y + 0.5f - cy) / ry;
                if (dx * dx + dy * dy <= 1f) px[y * Width + x] = c;
            }
    }

    /// <summary>Draws a 1-pixel outline around everything drawn so far.</summary>
    public void Outline(Color32 c)
    {
        var copy = (Color32[])px.Clone();
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (copy[y * Width + x].a != 0) continue;
                if (Solid(copy, x - 1, y) || Solid(copy, x + 1, y) || Solid(copy, x, y - 1) || Solid(copy, x, y + 1))
                    px[y * Width + x] = c;
            }
    }

    bool Solid(Color32[] src, int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return false;
        return src[y * Width + x].a != 0;
    }

    public Sprite ToSprite(int pixelsPerUnit, Vector2 pivot, bool fullRect = false)
    {
        return PixelArt.MakeSprite(px, Width, Height, pixelsPerUnit, pivot, fullRect);
    }
}
