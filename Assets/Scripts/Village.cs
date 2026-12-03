using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds a little pixel-art world at runtime out of screen-sized areas:
/// the village in the middle, a blossom grove to the east, a farm to the west,
/// a forest to the north and a lake to the south. When the girl walks off the
/// edge of the screen, the camera slides over to the next area.
/// Houses, trees, fences, water and so on are solid; everything is depth-sorted
/// so she can walk behind roofs and treetops.
/// </summary>
public class Village : MonoBehaviour
{
    public static Village Instance { get; private set; }

    /// <summary>Size of one screen-sized area in world units.</summary>
    public const float AreaWidth = 18f;
    public const float AreaHeight = 10f;

    [SerializeField] float cameraSlideSpeed = 45f;

    const int PPU = 16;
    const int GroundOrder = -32000;
    const int RoadOrder = -31000;
    const int DecorOrder = -30000;

    readonly List<Rect> obstacles = new List<Rect>();
    readonly List<Rect> keepClear = new List<Rect>(); // no flowers here
    readonly List<Rect> areas = new List<Rect>();
    readonly List<(Rect rect, Color32 color)> mapFeatures = new List<(Rect, Color32)>();

    /// <summary>Coloured rectangles (world space) the minimap draws, in drawing order.</summary>
    public IReadOnlyList<(Rect rect, Color32 color)> MapFeatures => mapFeatures;
    public IReadOnlyList<Rect> Areas => areas;

    /// <summary>True if this point is inside one of the world's areas.</summary>
    public bool InWorld(Vector2 p) => InArea(p.x, p.y);

    Vector2 origin;          // centre of the area being built
    Transform areaRoot;      // parent for the area being built
    PixelCharacter player;

    Sprite dirt, cobble, blossomTree, greenTree, bush;
    Sprite[] flowerKinds;

    static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
    static readonly Color32 Ink = C(46, 26, 40);

    public static int SortOrderFor(float y) => Mathf.RoundToInt(-y * 100f);

    /// <summary>True if feet standing at this point would overlap something solid.</summary>
    public bool Blocks(Vector2 feet, float halfWidth = 0.22f, float height = 0.18f)
    {
        var r = new Rect(feet.x - halfWidth, feet.y, halfWidth * 2f, height);
        foreach (var o in obstacles)
            if (o.Overlaps(r)) return true;
        return false;
    }

    /// <summary>True if her whole body (feet to head) would still be inside the world.</summary>
    public bool InsideWorld(Vector2 feet, float halfWidth = 0.35f, float height = 1f)
    {
        return InArea(feet.x - halfWidth, feet.y) && InArea(feet.x + halfWidth, feet.y)
            && InArea(feet.x - halfWidth, feet.y + height) && InArea(feet.x + halfWidth, feet.y + height);
    }

    bool InArea(float x, float y)
    {
        var p = new Vector2(x, y);
        foreach (var a in areas)
            if (a.Contains(p)) return true;
        return false;
    }

    void Awake()
    {
        Instance = this;
        Build();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void LateUpdate()
    {
        // Slide the camera to whichever area she's standing in.
        if (player == null) player = FindFirstObjectByType<PixelCharacter>();
        var cam = Camera.main;
        if (player == null || cam == null) return;

        Vector2 body = (Vector2)player.transform.position + Vector2.up * 0.5f;
        var target = new Vector3(Mathf.Round(body.x / AreaWidth) * AreaWidth,
                                 Mathf.Round(body.y / AreaHeight) * AreaHeight,
                                 cam.transform.position.z);
        cam.transform.position = Vector3.MoveTowards(cam.transform.position, target, cameraSlideSpeed * Time.deltaTime);
    }

    void Build()
    {
        dirt = DirtTile();
        cobble = CobbleTile();
        blossomTree = TreeSprite(C(232, 132, 166), C(255, 180, 206), C(255, 224, 236));
        greenTree = TreeSprite(C(66, 136, 78), C(98, 172, 94), C(150, 210, 120));
        bush = BushSprite();
        Color32 yellow = C(255, 214, 90);
        flowerKinds = new[]
        {
            FlowerSprite(C(255, 255, 255), yellow),
            FlowerSprite(C(255, 150, 190), yellow),
            FlowerSprite(C(240, 90, 110), yellow),
            FlowerSprite(C(170, 150, 255), C(255, 255, 255)),
            FlowerSprite(yellow, C(240, 140, 60)),
            FlowerSprite(C(110, 150, 240), C(255, 255, 255)),
            FlowerSprite(C(200, 160, 240), yellow),
        };

        // Grass under the whole world, and the main road running west to east
        origin = Vector2.zero;
        areaRoot = transform;
        Tiled("Grass", GrassTile(), Vector2.zero, new Vector2(AreaWidth * 3f + 4f, AreaHeight * 5f + 4f), GroundOrder);
        Road(new Vector2(0f, -0.8f), new Vector2(AreaWidth * 2f + 10f, 1.2f), true); // the king's road

        Area("Village", 0, 0, BuildVillage);
        Area("Blossom Grove", 1, 0, BuildGrove);
        Area("Farm", -1, 0, BuildFarm);
        Area("Forest", 0, 1, BuildForest);
        Area("Lake", 0, -1, BuildLake);
        Area("Creek Hollow", 0, 2, BuildCreekHollow);
    }

    void Area(string name, int gx, int gy, System.Action build)
    {
        origin = new Vector2(gx * AreaWidth, gy * AreaHeight);
        areas.Add(new Rect(origin.x - AreaWidth / 2f, origin.y - AreaHeight / 2f, AreaWidth, AreaHeight));
        var root = new GameObject(name).transform;
        root.SetParent(transform, false);
        areaRoot = root;
        build();
    }

    // ---------- areas (coordinates are relative to the area's centre) ----------

    void BuildVillage()
    {
        Road(new Vector2(0f, 1.35f), new Vector2(1.2f, 3.1f), true);  // up to the well
        Road(new Vector2(0f, -3.4f), new Vector2(1.0f, 4.2f));        // down to the lake

        var thatch = (C(214, 176, 98), C(178, 140, 72));
        var slate = (C(118, 124, 146), C(90, 96, 118));
        var clay = (C(186, 94, 70), C(150, 70, 54));
        var rose = (C(196, 120, 132), C(160, 92, 104));
        House(new Vector2(-7f, 0.1f), thatch, true);
        House(new Vector2(-4f, 0.1f), slate, true);
        House(new Vector2(3.6f, 0.1f), rose, true);
        House(new Vector2(6.8f, 0.1f), clay, true);
        House(new Vector2(5.2f, 2.7f), thatch, false);

        // Stone watchtower behind the houses
        Place("Watchtower", TowerSprite(), new Vector2(-5.5f, 2.3f));
        MapMark(-6.1f, 2.3f, 1.2f, 1.4f, C(150, 146, 150));
        Block(-5.5f - 0.65f, 2.3f, 1.3f, 0.7f);
        Clear(-6.5f, 2.1f, 2.0f, 3.0f);

        // Market stall by the road
        Place("Market Stall", StallSprite(), new Vector2(-1.9f, 0.15f));
        MapMark(-2.9f, 0.15f, 2f, 0.9f, C(214, 70, 90));
        Block(-1.9f - 1.0f, 0.15f, 2.0f, 0.55f);
        Clear(-3.1f, 0f, 2.4f, 1.9f);

        // Banners either side of the way up to the well
        var banner = BannerSprite();
        foreach (float x in new[] { -1.0f, 1.0f })
        {
            Place("Banner", banner, new Vector2(x, 0.3f));
            Block(x - 0.12f, 0.3f, 0.24f, 0.15f);
        }

        Place("Well", WellSprite(), new Vector2(0f, 2.9f));
        MapMark(-0.5f, 2.9f, 1f, 0.8f, C(150, 146, 150));
        Block(-0.5f, 2.9f, 1.0f, 0.55f);

        Tree(blossomTree, new Vector2(-2.4f, 2.6f));
        Tree(blossomTree, new Vector2(2.2f, 2.4f));
        Tree(greenTree, new Vector2(-8.3f, 3.1f));
        Tree(greenTree, new Vector2(8.4f, 2.9f));
        Tree(blossomTree, new Vector2(-2.9f, 4.1f));
        Tree(greenTree, new Vector2(3.2f, 4.2f));
        Tree(blossomTree, new Vector2(-8.2f, -4.3f));
        Tree(greenTree, new Vector2(-2.3f, -4.6f));
        Tree(blossomTree, new Vector2(2.3f, -4.4f));
        Tree(greenTree, new Vector2(8.4f, -3.4f));

        Fence(-8.6f, -1.3f, -2.5f);
        Fence(1.3f, 8.6f, -2.5f);

        Place("Pond", PondSprite(), new Vector2(5.2f, -4.0f), DecorOrder);
        MapMark(5.2f - 1.5f, -4.0f - 0.8f, 3.0f, 1.6f, C(108, 170, 226));
        Block(5.2f - 1.45f, -4.0f - 0.8f, 2.9f, 1.5f);
        Clear(5.2f - 1.8f, -4.0f - 1.0f, 3.6f, 2.0f);

        Bushes(new Vector2(-1.4f, 3.3f), new Vector2(1.5f, 3.4f), new Vector2(-8.6f, 1.0f),
               new Vector2(8.6f, 1.2f), new Vector2(-0.9f, -4.7f), new Vector2(2.9f, -2.9f));

        NPC("Old Bram", new Vector2(1.5f, 1.6f), Look(C(214, 214, 220), C(110, 120, 150), C(90, 70, 60), beard: true), 0.8f,
            "Ah, a knight! Haven't seen armour that shiny since I was a lad.",
            "That dragon of yours... does it do tricks?",
            "Mind the forest up north, dear. There's a goblin in there that steals turnips.");
        NPC("Mira the Baker", new Vector2(-1.7f, -0.5f), Look(C(170, 92, 60), C(236, 220, 196), C(140, 96, 80)), 0.5f,
            "Fresh bread! Fresh bread! Oh - hello, dear.",
            "My honey buns are the best in the kingdom. Don't let the castle cooks tell you otherwise.",
            "Your little dragon keeps sniffing my loaves...");
        NPC("Little Tomas", new Vector2(4.6f, -1.9f), Look(C(232, 196, 110), C(96, 160, 110), C(110, 90, 70)), 1.4f,
            "Whoa! Is that a REAL dragon?!",
            "When I grow up I'm gonna be a knight too. With a dragon. A BIGGER dragon.",
            "...no offence.");
        Flowers(100, 7);
        Flowers(50, 8, new Rect(-8.4f, -4.9f, 6.8f, 2.0f)); // the fenced garden
    }

    void BuildGrove()
    {
        // The road ends here at a signpost
        Place("Signpost", SignSprite(), new Vector2(5.6f, -0.3f));
        Block(5.45f, -0.3f, 0.3f, 0.2f);

        foreach (var p in new[]
        {
            new Vector2(-6f, 3.2f), new Vector2(-3.5f, 4.1f), new Vector2(-1f, 2.6f), new Vector2(1.8f, 3.8f),
            new Vector2(4.5f, 2.4f), new Vector2(7.2f, 3.6f), new Vector2(-7.5f, 1.2f), new Vector2(7.8f, 0.9f),
            new Vector2(-5f, -3f), new Vector2(-2f, -4.3f), new Vector2(1f, -2.8f), new Vector2(3.8f, -4.1f),
            new Vector2(7.5f, -2.5f), new Vector2(-7.8f, -4.4f),
        })
            Tree(blossomTree, p);

        Place("Picnic Blanket", BlanketSprite(), new Vector2(-2.2f, -2.4f), DecorOrder + 2);
        Clear(-3.2f, -3.1f, 2.0f, 1.4f);

        Bushes(new Vector2(-4.2f, 1.6f), new Vector2(3.0f, 1.3f), new Vector2(5.8f, -3.6f));
        NPC("Lady Rosalind", new Vector2(-0.8f, -2.1f), Look(C(60, 40, 40), C(150, 90, 170), C(120, 70, 140)), 0.6f,
            "Isn't the blossom divine this time of year?",
            "I come here to write poetry. Mostly about cherry trees. Occasionally about brave knights...",
            "Oh! Don't mind me.");
        Flowers(220, 21);
    }

    void BuildFarm()
    {
        var barnRed = (C(204, 76, 70), C(166, 54, 54));
        var straw = (C(234, 196, 104), C(204, 162, 76));
        House(new Vector2(-3f, 0.1f), barnRed, true);
        House(new Vector2(-6.8f, 2.8f), straw, false);

        // Vegetable patch behind a fence
        Tiled("Vegetable Patch", SoilTile(), origin + new Vector2(4f, 2.6f), new Vector2(7f, 3.2f), DecorOrder);
        Clear(0.3f, 0.8f, 7.4f, 3.8f);
        Sprite[] veg = { SproutSprite(), CabbageSprite(), PumpkinSprite(), CabbageSprite() };
        float[] rows = { 1.4f, 2.2f, 3.0f, 3.8f };
        for (int r = 0; r < rows.Length; r++)
            for (float x = 1.0f; x <= 7.0f; x += 0.75f)
                Place("Crop", veg[r], new Vector2(x, rows[r]), DecorOrder + 2);
        Fence(0.3f, 7.7f, 4.4f);

        // Wheat field below the road
        var wheat = WheatSprite();
        Tiled("Wheat Field", SoilTile(), origin + new Vector2(3f, -3.2f), new Vector2(8f, 2.6f), DecorOrder);
        Clear(-1.2f, -4.7f, 8.4f, 3.0f);
        for (float y = -4.3f; y <= -2.1f; y += 0.55f)
            for (float x = -0.7f; x <= 6.7f; x += 0.5f)
                Place("Wheat", wheat, new Vector2(x, y), DecorOrder + 2);

        var hay = HaystackSprite();
        foreach (var p in new[] { new Vector2(-3f, -2.8f), new Vector2(-5.5f, -3.8f), new Vector2(-7.2f, -2.4f) })
        {
            Place("Haystack", hay, p);
            MapMark(p.x - 0.5f, p.y, 1f, 0.7f, C(240, 202, 98));
            Block(p.x - 0.45f, p.y, 0.9f, 0.4f);
            Clear(p.x - 0.7f, p.y - 0.1f, 1.4f, 1.0f);
        }

        Tree(greenTree, new Vector2(-8.2f, 4.2f));
        Tree(greenTree, new Vector2(-1.5f, 4.3f));
        Tree(greenTree, new Vector2(-8.5f, -4.6f));
        Tree(blossomTree, new Vector2(8.4f, -4.4f));
        NPC("Farmer Edda", new Vector2(1.6f, 0.45f), Look(C(120, 76, 50), C(150, 170, 90), C(100, 80, 60), hat: true), 1.0f,
            "Mornin'! Pumpkins are coming in lovely this year.",
            "If you see that goblin in the forest, give it a slap from me. It ate half my cabbages!");
        Flowers(60, 31);
    }

    void BuildForest()
    {
        Road(new Vector2(0f, 4.05f), new Vector2(1.2f, 2.1f)); // north, towards Creek Hollow
        Road(new Vector2(0f, -2.6f), new Vector2(1.2f, 4.8f)); // path into the clearing
        var clearing = new Vector2(0f, 1.5f);

        var rng = new System.Random(41);
        for (float y = -4.4f; y <= 4.5f; y += 1.5f)
            for (float x = -8.2f; x <= 8.3f; x += 1.6f)
            {
                var p = new Vector2(x + Lerp(rng, -0.35f, 0.35f), y + Lerp(rng, -0.3f, 0.3f));
                if (Mathf.Abs(p.x) < 1.4f && p.y < 0.8f) continue;     // keep the path open
                if (Mathf.Abs(p.x) < 1.5f && p.y > 2.6f) continue;     // and the way north
                if (Vector2.Distance(p, clearing) < 3.0f) continue;      // keep the clearing open
                Tree(rng.Next(6) == 0 ? blossomTree : greenTree, p);
            }

        // Fairy ring of mushrooms around an old stump
        Place("Stump", StumpSprite(), clearing);
        Block(clearing.x - 0.35f, clearing.y, 0.7f, 0.35f);
        var mushroom = MushroomSprite();
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            Place("Mushroom", mushroom, clearing + new Vector2(Mathf.Cos(a) * 1.6f, Mathf.Sin(a) * 1.0f));
        }

        // A goblin lurks in the clearing. Bump into it to fight!
        var goblin = new GameObject("Goblin");
        goblin.transform.SetParent(areaRoot, false);
        goblin.transform.position = origin + clearing + new Vector2(2.0f, -0.8f);
        goblin.AddComponent<Goblin>();

        Flowers(45, 51);
    }

    void BuildLake()
    {
        Road(new Vector2(0f, 2.2f), new Vector2(1.0f, 5.6f)); // path from the village

        // Beach, water and a little dock
        Tiled("Beach", SandTile(), origin + new Vector2(0f, -1.2f), new Vector2(AreaWidth, 1.4f), RoadOrder);
        Tiled("Water", WaterTile(), origin + new Vector2(0f, -3.55f), new Vector2(AreaWidth, 3.3f), RoadOrder + 1);
        Tiled("Shore", ShoreTile(), origin + new Vector2(0f, -1.95f), new Vector2(AreaWidth, 0.25f), RoadOrder + 2);
        Tiled("Dock", PlankTile(), origin + new Vector2(0f, -2.9f), new Vector2(1.1f, 2.4f), RoadOrder + 3);
        Clear(-AreaWidth / 2f, -AreaHeight / 2f, AreaWidth, 4.6f);

        // The water is solid everywhere except along the dock
        Block(-AreaWidth / 2f - 0.5f, -AreaHeight / 2f - 0.5f, AreaWidth / 2f - 0.05f, 3.55f);
        Block(0.55f, -AreaHeight / 2f - 0.5f, AreaWidth / 2f - 0.05f, 3.55f);
        Block(-0.55f, -AreaHeight / 2f - 0.5f, 1.1f, 1.4f);

        Place("Rowboat", BoatSprite(), new Vector2(1.6f, -3.3f), RoadOrder + 4);

        var reed = ReedSprite();
        foreach (var p in new[] { new Vector2(-7.2f, -1.85f), new Vector2(-6.8f, -1.75f), new Vector2(-3.1f, -1.85f),
                                  new Vector2(5.2f, -1.8f), new Vector2(7.6f, -1.85f), new Vector2(7.95f, -1.75f) })
            Place("Reeds", reed, p);

        var shell = ShellSprite();
        foreach (var p in new[] { new Vector2(-4.5f, -1.3f), new Vector2(3.2f, -1.0f), new Vector2(6.1f, -1.4f), new Vector2(-1.8f, -0.9f) })
            Place("Shell", shell, p, DecorOrder + 1);

        Tree(blossomTree, new Vector2(-7f, 2.8f));
        Tree(greenTree, new Vector2(-3.5f, 3.6f));
        Tree(blossomTree, new Vector2(3.5f, 3.2f));
        Tree(greenTree, new Vector2(7.2f, 2.4f));
        Tree(blossomTree, new Vector2(-8.2f, 0.4f));
        Bushes(new Vector2(-2.2f, 1.0f), new Vector2(2.5f, 0.8f), new Vector2(6.0f, 0.2f));
        NPC("Fisher Odo", new Vector2(0f, -3.7f), Look(C(90, 90, 96), C(70, 110, 140), C(80, 70, 60), hat: true, beard: true), 0f,
            "Shh... you'll scare the fish.",
            "Caught a fish THIS big yesterday. Well. This big. Roughly.",
            "Your dragon could cook 'em right on the hook, eh?");
        Flowers(80, 61);
    }

    // ---------- villagers ----------

    static VillagerLook Look(Color32 hair, Color32 tunic, Color32 pants, bool hat = false, bool beard = false, Color32? skin = null)
    {
        return new VillagerLook
        {
            hair = hair, tunic = tunic, pants = pants, hat = hat, beard = beard,
            hatColor = C(226, 192, 104),
            skin = skin ?? C(255, 214, 180),
        };
    }

    void NPC(string name, Vector2 pos, VillagerLook look, float wander, params string[] lines)
    {
        Villager.Spawn(areaRoot, origin + pos, name, look, wander, lines);
    }

    void BuildCreekHollow()
    {
        // Mossy ground, a winding rocky path, two creeks with little bridges,
        // boulders and wildflowers lining the path.
        Tiled("Mossy Grass", MossTile(), origin, new Vector2(AreaWidth, AreaHeight), GroundOrder + 1);

        var path = new[]
        {
            new Rect(-0.6f, -5.0f, 1.2f, 3.1f),   // up from the forest
            new Rect(-3.6f, -3.1f, 4.2f, 1.2f),   // west
            new Rect(-3.6f, -2.5f, 1.2f, 4.1f),   // north over the first creek
            new Rect(-3.6f, 0.4f, 6.7f, 1.2f),    // east
            new Rect(1.9f, 0.4f, 1.2f, 4.6f),     // north over the second creek, to the top
        };
        var pathTile = RockyPathTile();
        foreach (var r in path)
        {
            Tiled("Rocky Path", pathTile, origin + r.center, r.size, RoadOrder);
            Clear(r.xMin - 0.05f, r.yMin - 0.05f, r.width + 0.1f, r.height + 0.1f);
        }

        // Creeks, stepping down in little meanders. Solid except at the bridges.
        Creek(-9.5f, -4.9f, -0.9f);
        Creek(-5.3f, 1.2f, -1.3f, -3.0f);
        Creek(0.9f, 9.5f, -0.7f);
        Creek(-9.5f, 0.5f, 3.0f);
        Creek(0.1f, 9.5f, 2.4f, 2.5f);

        // Mossy boulders (solid) and little rocks
        var boulder = BoulderSprite();
        foreach (var p in new[]
        {
            new Vector2(-6f, -3.9f), new Vector2(5f, -3.6f), new Vector2(3.2f, -2.3f), new Vector2(-7.4f, -2.3f),
            new Vector2(-6.5f, 0.5f), new Vector2(6.2f, 0.4f), new Vector2(-0.8f, 1.85f),
            new Vector2(-5f, 4.1f), new Vector2(6.6f, 3.9f), new Vector2(-1.6f, 4.2f),
        })
        {
            Place("Boulder", boulder, p);
            Block(p.x - 0.45f, p.y, 0.9f, 0.4f);
            Clear(p.x - 0.65f, p.y - 0.1f, 1.3f, 0.95f);
            MapMark(p.x - 0.5f, p.y, 1f, 0.7f, C(150, 150, 160));
        }
        var rock = RockSprite();
        var rng = new System.Random(71);
        for (int i = 0, placed = 0; i < 200 && placed < 26; i++)
        {
            var p = new Vector2(Lerp(rng, -8.6f, 8.6f), Lerp(rng, -4.8f, 4.8f));
            if (Inside(keepClear, origin + p)) continue;
            Place("Rock", rock, p, DecorOrder + 1);
            placed++;
        }

        // Reeds on the creek banks
        var reed = ReedSprite();
        foreach (var p in new[] { new Vector2(-8f, -0.35f), new Vector2(-6.2f, -0.35f), new Vector2(4.5f, -0.15f),
                                  new Vector2(7.3f, -0.15f), new Vector2(-7f, 3.55f), new Vector2(5.5f, 2.95f), new Vector2(-2.5f, 3.55f) })
            Place("Reeds", reed, p);

        Tree(greenTree, new Vector2(-8.3f, -4.4f));
        Tree(greenTree, new Vector2(8.3f, -4.6f));
        Tree(greenTree, new Vector2(-8.2f, 1.4f));
        Tree(blossomTree, new Vector2(8.3f, 4.3f));
        Tree(greenTree, new Vector2(-7.8f, 4.4f));

        // Wildflowers lining the rocky path, plus a sprinkle everywhere else
        int seed = 80;
        foreach (var r in path)
            PathFlowers(r, Mathf.RoundToInt((r.width + r.height) * 7f), seed++);
        Flowers(60, 90);
    }

    void Creek(float x0, float x1, float y, params float[] bridgeXs)
    {
        const float width = 0.9f;
        Tiled("Creek", creekTile ??= CreekTile(), origin + new Vector2((x0 + x1) / 2f, y), new Vector2(x1 - x0, width), RoadOrder + 1);
        Clear(x0, y - width / 2f - 0.15f, x1 - x0, width + 0.3f);

        float start = x0;
        foreach (float bx in bridgeXs)
        {
            if (bx - 0.6f > start) Block(start, y - width / 2f, bx - 0.6f - start, width);
            start = bx + 0.6f;
            var bridge = Place("Bridge", BridgeSprite(Mathf.RoundToInt((width + 0.6f) * PPU)), new Vector2(bx, y), RoadOrder + 3);
            MapMark(bx - 0.6f, y - width / 2f - 0.3f, 1.2f, width + 0.6f, C(198, 152, 106));
        }
        if (x1 > start) Block(start, y - width / 2f, x1 - start, width);
    }

    Sprite creekTile;

    /// <summary>Flowers hugging the edges of a path segment (local rect).</summary>
    void PathFlowers(Rect segment, int count, int seed)
    {
        var rng = new System.Random(seed);
        var around = new Rect(segment.xMin - 0.8f, segment.yMin - 0.8f, segment.width + 1.6f, segment.height + 1.6f);
        for (int i = 0, placed = 0; i < count * 6 && placed < count; i++)
        {
            var p = new Vector2(Lerp(rng, around.xMin, around.xMax), Lerp(rng, around.yMin, around.yMax));
            if (Inside(keepClear, origin + p) || !InWorld(origin + p)) continue;
            Place("Flower", flowerKinds[rng.Next(flowerKinds.Length)], p, DecorOrder + 1);
            placed++;
        }
    }

    // ---------- placement helpers (positions relative to the current area) ----------

    SpriteRenderer Place(string name, Sprite sprite, Vector2 localPos, int? order = null)
    {
        return PlaceWorld(name, sprite, origin + localPos, order);
    }

    SpriteRenderer PlaceWorld(string name, Sprite sprite, Vector2 pos, int? order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(areaRoot != null ? areaRoot : transform, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order ?? SortOrderFor(pos.y);
        return sr;
    }

    /// <summary>A repeating tile filling a rectangle. Centre is in world space.</summary>
    void Tiled(string name, Sprite tile, Vector2 worldCenter, Vector2 size, int order)
    {
        var sr = PlaceWorld(name, tile, worldCenter, order);
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = size;

        Color32? mapColor = name switch
        {
            "Road" => tile == cobble ? C(176, 170, 166) : C(222, 196, 150),
            "Door Path" => C(176, 170, 166),
            "Vegetable Patch" or "Wheat Field" => C(150, 102, 74),
            "Beach" => C(246, 226, 176),
            "Water" or "Creek" => C(108, 170, 226),
            "Rocky Path" => C(178, 166, 150),
            "Dock" => C(198, 152, 106),
            _ => null,
        };
        if (mapColor.HasValue)
            mapFeatures.Add((new Rect(worldCenter - size / 2f, size), mapColor.Value));
    }

    void MapMark(float x, float y, float w, float h, Color32 c) => mapFeatures.Add((new Rect(origin.x + x, origin.y + y, w, h), c));

    void Block(float x, float y, float w, float h) => obstacles.Add(new Rect(origin.x + x, origin.y + y, w, h));
    void Clear(float x, float y, float w, float h) => keepClear.Add(new Rect(origin.x + x, origin.y + y, w, h));

    void Road(Vector2 center, Vector2 size, bool cobbled = false)
    {
        Tiled("Road", cobbled ? cobble : dirt, origin + center, size, RoadOrder);
        Clear(center.x - size.x / 2f - 0.15f, center.y - size.y / 2f - 0.15f, size.x + 0.3f, size.y + 0.3f);
    }

    void House(Vector2 pos, (Color32 roof, Color32 shade) colors, bool doorPath)
    {
        Place("Cottage", HouseSprite(colors.roof, colors.shade), pos);
        MapMark(pos.x - 1f, pos.y, 2f, 1.6f, colors.roof);
        Block(pos.x - 0.9f, pos.y, 1.8f, 0.75f);
        Clear(pos.x - 1.2f, pos.y - 0.2f, 2.4f, 2.2f);
        if (doorPath)
        {
            float bottom = -0.25f;
            Tiled("Door Path", cobble, origin + new Vector2(pos.x + 1f / PPU, (bottom + pos.y + 0.1f) / 2f),
                  new Vector2(0.5f, pos.y + 0.1f - bottom), RoadOrder + 1);
        }
    }

    void Tree(Sprite sprite, Vector2 pos)
    {
        Place("Tree", sprite, pos);
        MapMark(pos.x - 0.45f, pos.y + 0.5f, 0.9f, 0.9f, sprite == blossomTree ? C(236, 150, 180) : C(70, 136, 78));
        Block(pos.x - 0.22f, pos.y, 0.44f, 0.3f);
        Clear(pos.x - 0.7f, pos.y - 0.2f, 1.4f, 1.6f);
    }

    void Bushes(params Vector2[] positions)
    {
        foreach (var p in positions) Place("Bush", bush, p);
    }

    void Fence(float x0, float x1, float y)
    {
        int lengthPx = Mathf.RoundToInt((x1 - x0) * PPU);
        Place("Fence", FenceSprite(lengthPx), new Vector2((x0 + x1) / 2f, y));
        MapMark(x0, y, x1 - x0, 0.25f, C(176, 130, 90));
        Block(x0, y, x1 - x0, 0.3f);
        Clear(x0, y - 0.15f, x1 - x0, 0.8f);
    }

    /// <summary>Scatters flowers over the area (or just inside <paramref name="within"/>), avoiding paths and buildings.</summary>
    void Flowers(int count, int seed, Rect? within = null)
    {
        var area = within ?? new Rect(-8.7f, -4.8f, 17.4f, 9.6f);
        var rng = new System.Random(seed);
        int placed = 0;
        for (int i = 0; i < count * 4 && placed < count; i++)
        {
            var p = new Vector2(Lerp(rng, area.xMin, area.xMax), Lerp(rng, area.yMin, area.yMax));
            if (Inside(keepClear, origin + p)) continue;
            Place("Flower", flowerKinds[rng.Next(flowerKinds.Length)], p, DecorOrder + 1);
            placed++;
        }
    }

    static float Lerp(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

    static bool Inside(List<Rect> rects, Vector2 p)
    {
        foreach (var r in rects)
            if (r.Contains(p)) return true;
        return false;
    }

    // ---------- pixel art ----------

    static Sprite GrassTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(146, 204, 104));
        var rng = new System.Random(3);
        Color32 dark = C(118, 180, 88), light = C(178, 224, 128);
        for (int i = 0; i < 9; i++)
        {
            int x = rng.Next(16), y = rng.Next(16);
            c.SetWrap(x, y, dark);
            c.SetWrap(x - 1, y + 1, dark);
            c.SetWrap(x + 1, y + 1, dark);
        }
        for (int i = 0; i < 6; i++) c.SetWrap(rng.Next(16), rng.Next(16), light);
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite DirtTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(228, 198, 150));
        var rng = new System.Random(5);
        Color32 dark = C(204, 170, 124), light = C(242, 220, 182);
        for (int i = 0; i < 8; i++)
        {
            int x = rng.Next(16), y = rng.Next(16);
            c.SetWrap(x, y, dark);
            c.SetWrap(x + 1, y, dark);
        }
        for (int i = 0; i < 6; i++) c.SetWrap(rng.Next(16), rng.Next(16), light);
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite HouseSprite(Color32 roof, Color32 roofShade)
    {
        // A timber-framed medieval cottage: plaster walls, dark oak beams,
        // a stone foundation, leaded windows and an iron-banded door.
        var c = new PixelCanvas(34, 32);
        Color32 plaster = C(246, 232, 204), plasterShade = C(224, 206, 176);
        Color32 beam = C(98, 64, 50), wood = C(132, 84, 60), woodLight = C(158, 104, 74);
        Color32 stone = C(160, 156, 152), stoneDark = C(124, 120, 120);
        Color32 glass = C(96, 132, 160), glassLight = C(170, 204, 224);
        Color32 iron = C(80, 80, 92);

        // Plaster walls on a stone foundation
        c.Rect(3, 1, 28, 15, plaster);
        c.Rect(3, 14, 28, 1, plasterShade);
        c.Rect(3, 1, 28, 3, stone);
        for (int x = 4; x < 31; x += 4) c.Set(x, 2, stoneDark);
        for (int x = 6; x < 31; x += 4) c.Set(x, 1, stoneDark);
        c.Rect(3, 3, 28, 1, stoneDark);

        // Oak timber frame
        c.Rect(3, 4, 28, 1, beam);
        c.Rect(3, 13, 28, 1, beam);
        foreach (int x in new[] { 3, 12, 21, 30 }) c.Rect(x, 4, 1, 11, beam);

        // Leaded windows with flower boxes
        foreach (int x in new[] { 5, 23 })
        {
            c.Rect(x, 6, 6, 6, wood);
            c.Rect(x + 1, 7, 4, 4, glass);
            c.Set(x + 1, 10, glassLight);
            c.Set(x + 3, 8, glassLight);
            c.Set(x + 2, 9, wood);
            c.Set(x + 3, 9, wood);
            c.Rect(x, 5, 6, 1, woodLight);
            c.Set(x + 1, 6, C(240, 110, 140));
            c.Set(x + 4, 6, C(255, 220, 110));
        }

        // Arched oak door with iron bands
        c.Rect(14, 1, 6, 11, wood);
        c.Rect(15, 1, 4, 10, woodLight);
        c.Rect(14, 4, 6, 1, iron);
        c.Rect(14, 8, 6, 1, iron);
        c.Set(14, 11, beam);
        c.Set(19, 11, beam);
        c.Set(18, 6, C(220, 190, 90));

        // Roof: thatch / slate / clay depending on colours, with straw-like streaks
        for (int i = 0; i <= 14; i++)
        {
            int y = 16 + i, x0 = 1 + i, x1 = 32 - i;
            c.Rect(x0, y, x1 - x0 + 1, 1, i == 0 || i % 3 == 2 ? roofShade : roof);
            for (int x = x0; x <= x1; x++)
                if ((x * 3 + i * 2) % 7 == 0) c.Set(x, y, roofShade);
        }

        // Stone chimney
        c.Rect(23, 22, 3, 7, stone);
        c.Set(24, 24, stoneDark);
        c.Set(23, 26, stoneDark);
        c.Rect(22, 28, 5, 1, stoneDark);

        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite CobbleTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(138, 132, 128));
        var rng = new System.Random(29);
        for (int row = 0; row < 4; row++)
        {
            int y = row * 4, offset = (row % 2) * 2;
            for (int x = offset; x < 16 + offset; x += 4)
            {
                int v = rng.Next(3);
                Color32 stone = v == 0 ? C(184, 178, 172) : v == 1 ? C(170, 164, 160) : C(196, 190, 182);
                for (int dy = 0; dy < 3; dy++)
                    for (int dx = 0; dx < 3; dx++)
                        c.SetWrap(x + dx, y + dy, stone);
                c.SetWrap(x, y + 2, C(214, 210, 204));
            }
        }
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite TowerSprite()
    {
        // A stone watchtower with battlements, arrow slits and a pink flag.
        var c = new PixelCanvas(30, 48);
        Color32 stone = C(170, 166, 162), mortar = C(134, 130, 130), light = C(194, 190, 186);
        c.Rect(5, 1, 20, 34, stone);
        for (int y = 4; y < 35; y += 4)
        {
            c.Rect(5, y, 20, 1, mortar);
            int offset = (y / 4) % 2 == 0 ? 7 : 10;
            for (int x = 5 + offset % 6; x < 25; x += 6) c.Rect(x, y - 3, 1, 3, mortar);
        }
        c.Rect(6, 1, 1, 34, light);

        // Battlements
        c.Rect(3, 35, 24, 4, stone);
        c.Rect(3, 35, 24, 1, mortar);
        foreach (int x in new[] { 3, 8, 13, 18, 23 }) c.Rect(x, 39, 3, 3, stone);

        // Arrow slits and door
        Color32 dark = C(52, 40, 48);
        c.Rect(14, 25, 2, 6, dark);
        c.Rect(9, 16, 2, 5, dark);
        c.Rect(19, 16, 2, 5, dark);
        c.Rect(12, 1, 6, 9, C(120, 76, 56));
        c.Rect(12, 4, 6, 1, C(80, 80, 92));
        c.Set(12, 9, stone);
        c.Set(17, 9, stone);

        // Flag
        c.Rect(15, 39, 1, 8, C(112, 70, 56));
        c.Rect(16, 44, 6, 3, C(232, 92, 132));
        c.Rect(16, 43, 4, 1, C(232, 92, 132));
        c.Set(18, 45, C(255, 220, 110));

        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite StallSprite()
    {
        // A market stall with a striped awning and goods on the counter.
        var c = new PixelCanvas(36, 30);
        Color32 wood = C(150, 96, 70), woodDark = C(112, 70, 56);
        Color32 red = C(214, 70, 90), cream = C(255, 240, 220);

        c.Rect(3, 1, 2, 20, woodDark);
        c.Rect(31, 1, 2, 20, woodDark);
        c.Rect(2, 1, 32, 8, wood);
        c.Rect(2, 4, 32, 1, woodDark);
        c.Rect(2, 8, 32, 1, woodDark);

        // Goods: apples, bread, cheese
        foreach (int x in new[] { 5, 7, 9, 6, 8 }) c.Set(x, x % 2 == 0 ? 10 : 9, C(226, 60, 60));
        c.Rect(13, 9, 5, 2, C(214, 160, 90));
        c.Rect(14, 11, 3, 1, C(214, 160, 90));
        c.Rect(21, 9, 4, 3, C(250, 210, 90));
        c.Set(22, 10, C(220, 176, 60));
        c.Rect(27, 9, 3, 2, C(140, 110, 200));

        // Striped awning with a scalloped edge
        for (int y = 20; y <= 26; y++)
            for (int x = 1 + (y - 20) / 2; x <= 34 - (y - 20) / 2; x++)
                c.Set(x, y, (x / 3) % 2 == 0 ? red : cream);
        for (int x = 1; x <= 34; x++)
            if (x % 3 != 0) c.Set(x, 19, (x / 3) % 2 == 0 ? red : cream);

        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite BannerSprite()
    {
        var c = new PixelCanvas(9, 30);
        c.Rect(2, 1, 2, 25, C(112, 70, 56));
        c.Rect(2, 26, 2, 2, C(250, 210, 90));
        c.Rect(4, 13, 4, 12, C(232, 92, 132));
        c.Set(4, 12, C(232, 92, 132));
        c.Set(7, 12, C(232, 92, 132));
        c.Rect(5, 19, 2, 2, C(255, 220, 110));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite TreeSprite(Color32 dark, Color32 mid, Color32 light)
    {
        var c = new PixelCanvas(22, 26);
        Color32 trunk = C(146, 94, 72), trunkDark = C(112, 70, 56);
        c.Rect(9, 1, 4, 9, trunk);
        c.Rect(12, 1, 1, 9, trunkDark);
        c.Set(8, 1, trunk);
        c.Set(13, 1, trunkDark);

        c.Ellipse(11f, 15f, 9.5f, 8.5f, dark);
        c.Ellipse(11f, 16.3f, 8f, 7f, mid);
        c.Ellipse(8.5f, 18.5f, 3.5f, 2.8f, light);
        var rng = new System.Random(11);
        for (int i = 0; i < 7; i++) c.Set(4 + rng.Next(14), 10 + rng.Next(11), light);
        for (int i = 0; i < 5; i++) c.Set(5 + rng.Next(12), 9 + rng.Next(7), dark);

        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite WellSprite()
    {
        var c = new PixelCanvas(18, 21);
        Color32 stone = C(176, 176, 192), stoneDark = C(140, 140, 160), stoneLight = C(206, 206, 218);
        Color32 wood = C(150, 96, 70), roof = C(214, 104, 140), roofShade = C(180, 80, 116);

        c.Rect(2, 1, 14, 7, stone);
        c.Rect(2, 4, 14, 1, stoneDark);
        foreach (int x in new[] { 5, 9, 13 }) c.Rect(x, 1, 1, 3, stoneDark);
        foreach (int x in new[] { 3, 7, 11 }) c.Rect(x, 5, 1, 3, stoneDark);
        c.Rect(1, 8, 16, 2, stoneLight);
        c.Rect(3, 9, 12, 1, C(70, 110, 170));

        c.Rect(2, 10, 2, 6, wood);
        c.Rect(14, 10, 2, 6, wood);
        c.Rect(4, 15, 10, 1, C(112, 70, 56));
        c.Rect(8, 13, 1, 2, C(226, 206, 160));
        c.Rect(7, 11, 3, 2, C(112, 70, 56));

        for (int i = 0; i <= 3; i++)
            c.Rect(1 + i, 16 + i, 16 - 2 * i, 1, i % 2 == 0 ? roofShade : roof);

        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite FenceSprite(int lengthPx)
    {
        var c = new PixelCanvas(lengthPx + 2, 12);
        Color32 rail = C(236, 206, 166), post = C(204, 162, 120);
        c.Rect(1, 3, lengthPx, 2, rail);
        c.Rect(1, 7, lengthPx, 2, rail);
        for (int x = 1; x < lengthPx; x += 8)
        {
            c.Rect(x, 1, 2, 9, post);
            c.Set(x, 10, post);
        }
        c.Rect(lengthPx - 1, 1, 2, 9, post);
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite PondSprite()
    {
        var c = new PixelCanvas(56, 32);
        c.Ellipse(28f, 16f, 26f, 14f, C(236, 216, 172));
        c.Ellipse(28f, 16f, 24f, 12.5f, C(116, 176, 226));
        c.Ellipse(28f, 15f, 18f, 8.5f, C(94, 150, 210));
        Color32 ripple = C(206, 234, 252);
        c.Rect(14, 20, 5, 1, ripple);
        c.Rect(33, 12, 6, 1, ripple);
        c.Rect(38, 21, 3, 1, ripple);
        c.Ellipse(19f, 12f, 2.5f, 1.6f, C(90, 170, 90));
        c.Set(19, 12, C(255, 170, 200));
        c.Ellipse(41f, 17f, 2f, 1.4f, C(90, 170, 90));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }

    static Sprite BushSprite()
    {
        var c = new PixelCanvas(14, 10);
        c.Ellipse(7f, 4.5f, 6f, 4f, C(76, 146, 84));
        c.Ellipse(7f, 5.3f, 5f, 3.2f, C(108, 180, 98));
        c.Set(5, 6, C(160, 214, 126));
        c.Set(8, 7, C(160, 214, 126));
        c.Set(9, 5, C(255, 140, 170));
        c.Set(4, 4, C(255, 140, 170));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite FlowerSprite(Color32 petal, Color32 center)
    {
        var c = new PixelCanvas(3, 3);
        c.Set(1, 0, petal);
        c.Set(0, 1, petal);
        c.Set(2, 1, petal);
        c.Set(1, 2, petal);
        c.Set(1, 1, center);
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }

    // ---------- more pixel art for the other areas ----------

    static Sprite SoilTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(150, 102, 74));
        for (int y = 0; y < 16; y += 4) c.Rect(0, y, 16, 1, C(124, 82, 60));
        var rng = new System.Random(13);
        for (int i = 0; i < 6; i++) c.SetWrap(rng.Next(16), rng.Next(16), C(172, 122, 90));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite SandTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(246, 226, 176));
        var rng = new System.Random(17);
        for (int i = 0; i < 8; i++) c.SetWrap(rng.Next(16), rng.Next(16), C(228, 202, 150));
        for (int i = 0; i < 6; i++) c.SetWrap(rng.Next(16), rng.Next(16), C(252, 240, 204));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite WaterTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(108, 170, 226));
        var rng = new System.Random(19);
        for (int i = 0; i < 4; i++)
        {
            int x = rng.Next(16), y = rng.Next(16);
            for (int k = 0; k < 3; k++) c.SetWrap(x + k, y, C(176, 216, 246));
        }
        for (int i = 0; i < 5; i++) c.SetWrap(rng.Next(16), rng.Next(16), C(92, 152, 212));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite ShoreTile()
    {
        var c = new PixelCanvas(16, 4);
        Color32 foam = C(232, 246, 252);
        c.Rect(0, 2, 16, 2, foam);
        for (int x = 0; x < 16; x++)
            if (x % 6 < 3) c.Set(x, 1, foam);
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite PlankTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(198, 152, 106));
        for (int y = 0; y < 16; y += 4)
        {
            c.Rect(0, y, 16, 1, C(150, 106, 76));
            c.Set(1, y + 2, C(110, 76, 60));
            c.Set(14, y + 2, C(110, 76, 60));
        }
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite SproutSprite()
    {
        var c = new PixelCanvas(7, 6);
        Color32 g = C(110, 190, 90), l = C(160, 224, 120);
        c.Rect(3, 1, 1, 2, g);
        c.Set(2, 3, l); c.Set(1, 4, l); c.Set(4, 3, l); c.Set(5, 4, l);
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite CabbageSprite()
    {
        var c = new PixelCanvas(9, 8);
        c.Ellipse(4.5f, 3.6f, 3.5f, 2.7f, C(92, 168, 96));
        c.Ellipse(4.5f, 4.0f, 2.2f, 1.6f, C(168, 222, 140));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite PumpkinSprite()
    {
        var c = new PixelCanvas(10, 8);
        c.Ellipse(5f, 3.6f, 4f, 2.6f, C(244, 146, 52));
        c.Rect(3, 2, 1, 3, C(212, 112, 40));
        c.Rect(6, 2, 1, 3, C(212, 112, 40));
        c.Set(5, 6, C(96, 150, 70));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite WheatSprite()
    {
        var c = new PixelCanvas(7, 11);
        Color32 stalk = C(214, 180, 92), head = C(244, 210, 112);
        foreach (int x in new[] { 1, 3, 5 })
        {
            c.Rect(x, 1, 1, 6, stalk);
            c.Rect(x, 7, 1, x == 3 ? 3 : 2, head);
        }
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite HaystackSprite()
    {
        var c = new PixelCanvas(18, 14);
        Color32 hay = C(240, 202, 98), hayDark = C(206, 164, 72);
        c.Ellipse(9f, 6.4f, 8f, 5.5f, hay);
        c.Rect(2, 1, 14, 4, hay);
        var rng = new System.Random(23);
        for (int i = 0; i < 12; i++)
        {
            int x = 3 + rng.Next(12), y = 2 + rng.Next(8);
            c.Set(x, y, hayDark);
            c.Set(x + 1, y + 1, hayDark);
        }
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite MushroomSprite()
    {
        var c = new PixelCanvas(9, 9);
        Color32 white = C(255, 255, 255);
        c.Rect(3, 1, 3, 3, C(250, 236, 214));
        c.Ellipse(4.5f, 5f, 3.6f, 2.6f, C(228, 72, 84));
        c.Set(3, 6, white); c.Set(6, 5, white); c.Set(4, 4, white);
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite StumpSprite()
    {
        var c = new PixelCanvas(14, 10);
        c.Rect(2, 1, 10, 5, C(140, 94, 72));
        c.Rect(4, 1, 1, 4, C(112, 70, 56));
        c.Rect(9, 2, 1, 3, C(112, 70, 56));
        c.Ellipse(7f, 6f, 5f, 2f, C(214, 176, 124));
        c.Ellipse(7f, 6f, 2.5f, 1f, C(186, 146, 100));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite BlanketSprite()
    {
        var c = new PixelCanvas(30, 20);
        Color32 red = C(232, 92, 112), white = C(255, 250, 250);
        for (int y = 1; y < 19; y++)
            for (int x = 1; x < 29; x++)
                c.Set(x, y, ((x - 1) / 4 + (y - 1) / 4) % 2 == 0 ? red : white);
        c.Rect(20, 9, 6, 4, C(204, 152, 92));
        c.Rect(20, 11, 6, 1, C(176, 124, 70));
        c.Rect(21, 13, 1, 2, C(176, 124, 70));
        c.Rect(24, 13, 1, 2, C(176, 124, 70));
        c.Rect(22, 15, 2, 1, C(176, 124, 70));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }

    static Sprite SignSprite()
    {
        var c = new PixelCanvas(14, 18);
        Color32 wood = C(150, 96, 70), light = C(214, 164, 112), dark = C(112, 70, 56);
        c.Rect(6, 1, 2, 10, wood);
        c.Rect(1, 9, 12, 6, light);
        c.Rect(3, 12, 8, 1, dark);
        c.Rect(3, 10, 6, 1, dark);
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite BoatSprite()
    {
        var c = new PixelCanvas(34, 9);
        c.Rect(5, 1, 24, 2, C(120, 76, 56));
        c.Rect(2, 3, 30, 3, C(164, 106, 76));
        c.Rect(1, 6, 32, 1, C(204, 146, 100));
        c.Rect(15, 4, 4, 1, C(204, 146, 100));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }

    static Sprite ReedSprite()
    {
        var c = new PixelCanvas(7, 11);
        Color32 g = C(96, 160, 84), tip = C(140, 92, 62);
        c.Rect(1, 1, 1, 6, g);
        c.Rect(3, 1, 1, 7, g);
        c.Rect(5, 1, 1, 5, g);
        c.Rect(3, 7, 1, 3, tip);
        c.Rect(1, 6, 1, 2, tip);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite ShellSprite()
    {
        var c = new PixelCanvas(5, 4);
        c.Ellipse(2.5f, 2f, 2f, 1.5f, C(255, 196, 186));
        c.Set(2, 2, C(255, 240, 236));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }

    // ---------- Creek Hollow pixel art ----------

    static Sprite MossTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(130, 192, 112));
        var rng = new System.Random(37);
        for (int i = 0; i < 10; i++)
        {
            int x = rng.Next(16), y = rng.Next(16);
            c.SetWrap(x, y, C(104, 166, 94));
            c.SetWrap(x + 1, y, C(104, 166, 94));
            c.SetWrap(x, y + 1, C(104, 166, 94));
        }
        for (int i = 0; i < 5; i++) c.SetWrap(rng.Next(16), rng.Next(16), C(166, 216, 136));
        for (int i = 0; i < 2; i++) c.SetWrap(rng.Next(16), rng.Next(16), C(170, 166, 160));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite RockyPathTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(170, 158, 140));
        var rng = new System.Random(43);
        for (int i = 0; i < 14; i++)
        {
            int x = rng.Next(16), y = rng.Next(16), w = 2 + rng.Next(2);
            Color32 stone = rng.Next(2) == 0 ? C(196, 192, 186) : C(184, 178, 170);
            for (int k = 0; k < w; k++)
            {
                c.SetWrap(x + k, y + 1, stone);
                c.SetWrap(x + k, y, k == 0 ? C(214, 210, 204) : stone);
                c.SetWrap(x + k, y - 1, C(132, 122, 110));
            }
        }
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite CreekTile()
    {
        var c = new PixelCanvas(16, 16);
        c.Fill(C(92, 162, 220));
        var rng = new System.Random(47);
        for (int i = 0; i < 6; i++)
        {
            int x = rng.Next(16), y = rng.Next(16), len = 3 + rng.Next(3);
            for (int k = 0; k < len; k++) c.SetWrap(x + k, y, C(176, 220, 248));
        }
        for (int i = 0; i < 6; i++) c.SetWrap(rng.Next(16), rng.Next(16), C(74, 140, 204));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f), true);
    }

    static Sprite BridgeSprite(int heightPx)
    {
        var c = new PixelCanvas(22, heightPx);
        Color32 plank = C(198, 152, 106), gap = C(150, 106, 76), rail = C(112, 70, 56), post = C(150, 96, 70);
        c.Rect(2, 0, 18, heightPx, plank);
        for (int y = 0; y < heightPx; y += 3) c.Rect(2, y, 18, 1, gap);
        c.Rect(0, 0, 2, heightPx, rail);
        c.Rect(20, 0, 2, heightPx, rail);
        foreach (int y in new[] { 0, heightPx - 3 })
        {
            c.Rect(0, y, 2, 3, post);
            c.Rect(20, y, 2, 3, post);
        }
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }

    static Sprite BoulderSprite()
    {
        var c = new PixelCanvas(18, 13);
        c.Ellipse(9f, 6f, 8f, 5f, C(118, 118, 132));
        c.Ellipse(9f, 6.7f, 7.2f, 4.3f, C(156, 156, 168));
        c.Ellipse(7.5f, 8f, 4f, 2.4f, C(184, 184, 194));
        c.Set(6, 9, C(214, 214, 222));
        c.Set(7, 9, C(214, 214, 222));
        Color32 moss = C(112, 172, 92);
        foreach (var (x, y) in new[] { (10, 10), (11, 10), (12, 9), (9, 10), (13, 8), (4, 5) }) c.Set(x, y, moss);
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }

    static Sprite RockSprite()
    {
        var c = new PixelCanvas(8, 6);
        c.Ellipse(4f, 2.8f, 3f, 1.9f, C(150, 150, 162));
        c.Set(3, 3, C(196, 196, 206));
        c.Outline(Ink);
        return c.ToSprite(PPU, new Vector2(0.5f, 0f));
    }
}
