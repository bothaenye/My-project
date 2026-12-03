using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>How a villager looks.</summary>
public struct VillagerLook
{
    public Color32 hair, skin, tunic, pants;
    public bool hat, beard;
    public Color32 hatColor;
}

/// <summary>
/// A little villager who potters around near home. When the girl is close,
/// an "E" prompt appears above them; press E to chat.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class Villager : MonoBehaviour
{
    const int PPU = 16;
    const float TalkDistance = 1.1f;

    static readonly List<Villager> all = new List<Villager>();

    public string DisplayName { get; private set; }
    string[] lines;
    float wanderRadius;
    float speed = 0.6f;

    SpriteRenderer spriteRenderer, prompt;
    Vector2 home, target, ground;
    float wait, time;
    PixelCharacter player;

    // 10 x 13 pixels, top row first. Smaller than the girl.
    static readonly string[] Head =
    {
        "...KKKK...",
        "..KHHHHK..",
        ".KHHHHHHK.",
        ".KHSSSSHK.",
        ".KSESSESK.",
    };
    static readonly string[] HatHead =
    {
        "...KKKK...",
        "..KYYYYK..",
        "KYYYYYYYYK",
        ".KHSSSSHK.",
        ".KSESSESK.",
    };
    static readonly string[] FaceRows = { ".KSSSSSSK.", "..KSSSSK.." };
    static readonly string[] BeardFace = { ".KWSSSSWK.", "..KWWWWK.." };
    static readonly string[] Body =
    {
        "..KTTTTK..",
        ".KSTTTTSK.",
        ".KTTTTTTK.",
        "..KTTTTK..",
        "..KPKKPK..",
        "..KK..KK..",
    };

    static readonly string[] PromptArt =
    {
        ".KKKKKKK.",
        "KWWWWWWWK",
        "KWWKKKWWK",
        "KWWKWWWWK",
        "KWWKKWWWK",
        "KWWKWWWWK",
        "KWWKKKWWK",
        "KGGGGGGGK",
        ".KKKKKKK.",
    };

    static Sprite promptSprite;

    public static Villager Spawn(Transform parent, Vector2 position, string name, VillagerLook look, float wanderRadius, params string[] lines)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var v = go.AddComponent<Villager>();
        v.Init(name, look, wanderRadius, lines);
        return v;
    }

    void Init(string name, VillagerLook look, float radius, string[] talk)
    {
        DisplayName = name;
        lines = talk;
        wanderRadius = radius;

        var rows = new List<string>(look.hat ? HatHead : Head);
        rows.AddRange(look.beard ? BeardFace : FaceRows);
        rows.AddRange(Body);
        var palette = new Dictionary<char, Color32>
        {
            { 'K', new Color32(46, 26, 40, 255) },
            { 'H', look.hair },
            { 'S', look.skin },
            { 'E', new Color32(40, 24, 36, 255) },
            { 'T', look.tunic },
            { 'P', look.pants },
            { 'W', new Color32(226, 226, 232, 255) },
            { 'Y', look.hatColor },
        };
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.sprite = PixelArt.Build(rows, palette, PPU, new Vector2(0.5f, 0f));

        if (promptSprite == null)
        {
            var promptPalette = new Dictionary<char, Color32>
            {
                { 'K', new Color32(46, 26, 40, 255) },
                { 'W', new Color32(255, 255, 255, 255) },
                { 'G', new Color32(190, 186, 200, 255) },
            };
            promptSprite = PixelArt.Build(PromptArt, promptPalette, PPU, new Vector2(0.5f, 0f));
        }
        var p = new GameObject("Talk Prompt");
        p.transform.SetParent(transform, false);
        prompt = p.AddComponent<SpriteRenderer>();
        prompt.sprite = promptSprite;
        prompt.sortingOrder = 32000;
        prompt.enabled = false;

        home = target = ground = transform.position;
        wait = Random.Range(0f, 2f);
    }

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    void Update()
    {
        if (player == null) player = FindFirstObjectByType<PixelCharacter>();
        time += Time.deltaTime;

        bool busy = BattleSystem.InBattle || Dialogue.Active || Cutscene.Active;
        bool talkingToMe = Dialogue.Active && Dialogue.Speaker == this;

        if (!busy) Wander();
        else if (talkingToMe && player != null)
            spriteRenderer.flipX = player.transform.position.x < ground.x; // face her

        float hop = scriptedWalk ? Mathf.Abs(Mathf.Sin(time * 12f)) * 0.06f : 0f;
        transform.position = new Vector3(ground.x, ground.y + hop, 0f);
        spriteRenderer.sortingOrder = Village.SortOrderFor(ground.y);

        // Talk prompt
        bool closest = !busy && player != null && Nearest(player.transform.position) == this;
        prompt.enabled = closest;
        if (closest)
            prompt.transform.localPosition = new Vector3(0f, 14f / PPU + 0.12f + Mathf.Sin(time * 4f) * 0.04f, 0f);

        var kb = Keyboard.current;
        if (closest && kb != null && kb.eKey.wasPressedThisFrame)
        {
            if (CustomTalk != null) CustomTalk();
            else Dialogue.Open(DisplayName, lines, this);
        }
    }

    void Wander()
    {
        if (wanderRadius <= 0f) return;
        if (wait > 0f) { wait -= Time.deltaTime; return; }

        Vector2 step = Vector2.MoveTowards(ground, target, speed * Time.deltaTime);
        bool blocked = Village.Instance != null && Village.Instance.Blocks(step, 0.18f, 0.12f);
        if (blocked || (step - target).sqrMagnitude < 0.0001f)
        {
            wait = Random.Range(1f, 3.5f);
            target = home + Random.insideUnitCircle * wanderRadius;
            return;
        }
        if (Mathf.Abs(step.x - ground.x) > 0.0001f) spriteRenderer.flipX = step.x < ground.x;
        ground = step;
    }

    // ---------- cutscene controls ----------

    bool scriptedWalk;

    public Vector2 Position => ground;

    public static Villager Find(string name) => all.Find(v => v.DisplayName == name);

    public void SetLines(params string[] newLines) => lines = newLines;

    /// <summary>If set, pressing E runs this instead of the normal lines (e.g. to start a cutscene).</summary>
    public System.Action CustomTalk;

    /// <summary>Moves instantly and makes this the new spot to potter around.</summary>
    public void Teleport(Vector2 position)
    {
        ground = home = target = position;
        transform.position = position;
    }

    public void Face(Vector2 point) => spriteRenderer.flipX = point.x < ground.x;

    /// <summary>Walks straight to a point (ignores obstacles) and settles there.</summary>
    public System.Collections.IEnumerator WalkTo(Vector2 point, float walkSpeed = 1.6f)
    {
        scriptedWalk = true;
        while ((ground - point).sqrMagnitude > 0.0001f)
        {
            Face(point);
            ground = Vector2.MoveTowards(ground, point, walkSpeed * Time.deltaTime);
            yield return null;
        }
        scriptedWalk = false;
        home = target = ground;
    }

    /// <summary>The villager within talking range of this point, closest first.</summary>
    static Villager Nearest(Vector2 point)
    {
        Villager best = null;
        float bestDist = TalkDistance;
        foreach (var v in all)
        {
            float d = Vector2.Distance(point, v.ground);
            if (d < bestDist) { bestDist = d; best = v; }
        }
        return best;
    }
}
