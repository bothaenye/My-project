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

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };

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
        tex.SetPixels32(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, pixelsPerUnit);
    }
}
