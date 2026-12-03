using UnityEngine;

/// <summary>
/// A round pixel-art minimap in the bottom-left corner, centred on the girl.
/// A blinking red marker shows where the quest is; if it's off the edge of the
/// map, the marker sits on the rim pointing the way.
/// </summary>
public class MiniMap : MonoBehaviour
{
    const int Size = 60;                 // texture pixels across
    const float UnitsPerPixel = 0.25f;   // world units per map pixel
    const float GridRes = 4f;            // world colour samples per unit

    Texture2D tex;
    Color32[] pixels;
    Color32[] world;
    int worldW, worldH;
    Rect worldBounds;
    PixelCharacter player;
    float appear;                        // 0..1 pop-in

    static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    static readonly Color32 Ink = new Color32(46, 26, 40, 255);
    static readonly Color32 Rim = new Color32(214, 176, 98, 255);
    static readonly Color32 RimDark = new Color32(150, 112, 60, 255);
    static readonly Color32 Unknown = new Color32(52, 46, 58, 255);
    static readonly Color32 Grass = new Color32(146, 204, 104, 255);

    void Start()
    {
        tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        pixels = new Color32[Size * Size];
        BuildWorldColours();
    }

    /// <summary>Bakes a low-res colour picture of the whole world from the village's map features.</summary>
    void BuildWorldColours()
    {
        var village = Village.Instance;
        worldBounds = new Rect(0f, 0f, 0f, 0f);
        bool first = true;
        if (village != null)
            foreach (var area in village.Areas)
            {
                worldBounds = first ? area : Rect.MinMaxRect(Mathf.Min(worldBounds.xMin, area.xMin), Mathf.Min(worldBounds.yMin, area.yMin),
                                                             Mathf.Max(worldBounds.xMax, area.xMax), Mathf.Max(worldBounds.yMax, area.yMax));
                first = false;
            }
        worldW = Mathf.CeilToInt(worldBounds.width * GridRes);
        worldH = Mathf.CeilToInt(worldBounds.height * GridRes);
        world = new Color32[worldW * worldH];

        for (int y = 0; y < worldH; y++)
            for (int x = 0; x < worldW; x++)
            {
                var p = new Vector2(worldBounds.xMin + (x + 0.5f) / GridRes, worldBounds.yMin + (y + 0.5f) / GridRes);
                world[y * worldW + x] = village != null && village.InWorld(p) ? Grass : Unknown;
            }

        if (village == null) return;
        foreach (var (rect, color) in village.MapFeatures)
        {
            int x0 = Mathf.FloorToInt((rect.xMin - worldBounds.xMin) * GridRes);
            int x1 = Mathf.CeilToInt((rect.xMax - worldBounds.xMin) * GridRes);
            int y0 = Mathf.FloorToInt((rect.yMin - worldBounds.yMin) * GridRes);
            int y1 = Mathf.CeilToInt((rect.yMax - worldBounds.yMin) * GridRes);
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(worldH, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(worldW, x1); x++)
                    if (world[y * worldW + x].Equals(Unknown) == false)
                        world[y * worldW + x] = color;
        }
    }

    Color32 Sample(Vector2 p)
    {
        int x = Mathf.FloorToInt((p.x - worldBounds.xMin) * GridRes);
        int y = Mathf.FloorToInt((p.y - worldBounds.yMin) * GridRes);
        if (x < 0 || y < 0 || x >= worldW || y >= worldH) return Unknown;
        return world[y * worldW + x];
    }

    void Update()
    {
        if (!Quest.Active) { Destroy(gameObject); return; }
        if (player == null) player = FindFirstObjectByType<PixelCharacter>();
        if (player == null) return;

        appear = Mathf.MoveTowards(appear, 1f, Time.deltaTime * 2.5f);
        Redraw((Vector2)player.transform.position + Vector2.up * 0.5f);
    }

    void Redraw(Vector2 center)
    {
        float r = Size / 2f;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                Color32 c;
                if (d > r) c = Clear;
                else if (d > r - 1f) c = Ink;
                else if (d > r - 3f) c = (x + y) % 4 == 0 ? RimDark : Rim;
                else if (d > r - 4f) c = Ink;
                else c = Sample(center + new Vector2(dx, dy) * UnitsPerPixel);
                pixels[y * Size + x] = c;
            }

        // Her: a little white-and-pink dot in the middle
        int m = Size / 2;
        for (int y = -2; y <= 1; y++)
            for (int x = -2; x <= 1; x++)
            {
                bool edge = x == -2 || x == 1 || y == -2 || y == 1;
                bool corner = (x == -2 || x == 1) && (y == -2 || y == 1);
                if (corner) continue;
                Put(m + x, m + y, edge ? Ink : new Color32(255, 140, 180, 255));
            }

        // Quest marker, clamped to the rim if it's far away
        Vector2 toTarget = (Quest.Target - center) / UnitsPerPixel;
        float limit = r - 8f;
        bool offMap = toTarget.magnitude > limit;
        Vector2 mp = offMap ? toTarget.normalized * limit : toTarget;
        int mx = Mathf.RoundToInt(m + mp.x), my = Mathf.RoundToInt(m + mp.y);
        bool blink = Mathf.Repeat(Time.time, 0.8f) < 0.55f;
        Color32 red = blink ? new Color32(236, 56, 76, 255) : new Color32(255, 140, 120, 255);
        DrawDiamond(mx, my, 3, Ink);
        DrawDiamond(mx, my, 2, red);
        Put(mx, my, new Color32(255, 236, 200, 255));

        // A little arrow tip pointing onward when the target is off the map
        if (offMap)
        {
            Vector2 dir = toTarget.normalized;
            for (int k = 4; k <= 5; k++)
                Put(Mathf.RoundToInt(mx + dir.x * k), Mathf.RoundToInt(my + dir.y * k), red);
        }

        tex.SetPixels32(pixels);
        tex.Apply();
    }

    void DrawDiamond(int cx, int cy, int radius, Color32 c)
    {
        for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
                if (Mathf.Abs(x) + Mathf.Abs(y) <= radius) Put(cx + x, cy + y, c);
    }

    void Put(int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= Size || y >= Size) return;
        if (pixels[y * Size + x].a == 0) return; // stay inside the circle
        pixels[y * Size + x] = c;
    }

    static GUIStyle style;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || tex == null) return;
        if (BattleSystem.InBattle || Dialogue.Active) return; // stay out of the way of text boxes

        float s = Screen.height / 180f;
        float size = Size * s * Mathf.SmoothStep(0f, 1f, appear);
        float margin = 6f * s;
        float cx = margin + Size * s / 2f, cy = Screen.height - margin - Size * s / 2f;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(cx - size / 2f, cy - size / 2f, size, size), tex);

        if (appear < 1f) return;
        if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.fontSize = Mathf.Max(6, Mathf.RoundToInt(7 * s));

        // "N" for north at the top of the rim
        style.normal.textColor = new Color32(46, 26, 40, 255);
        GUI.Label(new Rect(cx - 6f * s, cy - Size * s / 2f - 1f * s, 12f * s, 6f * s), "N", style);
        style.alignment = TextAnchor.MiddleCenter;
    }
}
