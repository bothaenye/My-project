using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A little goblin that wanders around near its home spot. Walk into it to start a battle.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class Goblin : MonoBehaviour
{
    public int maxHp = 5;
    [SerializeField] float wanderRadius = 1.4f;
    [SerializeField] float speed = 0.9f;
    [SerializeField] float touchDistance = 0.55f;
    [SerializeField] int pixelsPerUnit = 16;

    // 12 x 12 pixels, top row first. Faces left, club in hand.
    static readonly string[] Art =
    {
        "....KKKK....",
        "...KGGGGK...",
        "KK.KGGGGK.KK",
        "KGKGGGGGGKGK",
        ".KGYGGYGGGK.",
        "CCKGKKGGGK..",
        "CC.KGGGGK...",
        ".CKBBBBBBK..",
        ".KGBBBBBBGK.",
        "..KBBBBBBK..",
        "..KGGKKGGK..",
        "..KKK..KKK..",
    };

    static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
    {
        { 'K', new Color32(34, 40, 30, 255) },    // outline
        { 'G', new Color32(128, 190, 84, 255) },  // skin
        { 'Y', new Color32(255, 226, 80, 255) },  // eyes
        { 'B', new Color32(150, 96, 66, 255) },   // tunic
        { 'C', new Color32(190, 140, 92, 255) },  // club
    };

    public Sprite Sprite { get; private set; }

    SpriteRenderer spriteRenderer;
    Vector2 home, target, ground;
    float wait, cooldown, time;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        Sprite = PixelArt.Build(Art, Palette, pixelsPerUnit, new Vector2(0.5f, 0f));
        spriteRenderer.sprite = Sprite;
        home = target = ground = transform.position;
    }

    /// <summary>Stops the goblin from starting another fight for a little while.</summary>
    public void Cooldown(float seconds) => cooldown = seconds;

    void Update()
    {
        if (BattleSystem.InBattle || Dialogue.Active) return;
        time += Time.deltaTime;
        cooldown -= Time.deltaTime;

        // Wander: walk to a random nearby spot, pause, repeat.
        Vector2 pos = ground;
        bool walking = false;
        if (wait > 0f) wait -= Time.deltaTime;
        else
        {
            Vector2 step = Vector2.MoveTowards(pos, target, speed * Time.deltaTime);
            bool blocked = Village.Instance != null && Village.Instance.Blocks(step, 0.2f, 0.15f);
            if (blocked || (step - target).sqrMagnitude < 0.0001f)
            {
                wait = Random.Range(0.6f, 2f);
                target = home + Random.insideUnitCircle * wanderRadius;
            }
            else
            {
                if (Mathf.Abs(step.x - pos.x) > 0.0001f) spriteRenderer.flipX = step.x > pos.x;
                pos = step;
                walking = true;
            }
        }
        ground = pos;

        // A little hop while walking
        float hop = walking ? Mathf.Abs(Mathf.Sin(time * 10f)) * 0.06f : 0f;
        transform.position = new Vector3(pos.x, pos.y + hop, 0f);
        spriteRenderer.sortingOrder = Village.SortOrderFor(pos.y);

        // Bump into her -> fight!
        if (cooldown <= 0f)
        {
            var player = FindFirstObjectByType<PixelCharacter>();
            if (player != null && Vector2.Distance(player.transform.position, ground) < touchDistance)
                BattleSystem.Begin(player, this);
        }
    }
}
