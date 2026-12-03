using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A tiny pixel-art girl in a suit of armour, drawn in code. Walk with WASD or the arrow keys.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PixelCharacter : MonoBehaviour
{
    [SerializeField] float moveSpeed = 3f;
    [SerializeField] float framesPerSecond = 8f;
    [SerializeField] int pixelsPerUnit = 16;
    [SerializeField] Color backgroundColor = new Color(1f, 0.86f, 0.9f);

    // 12 x 16 pixels, top row first. '.' is transparent. She faces right.
    static readonly string[] Body =
    {
        "..KKKKKK.KK.",
        ".KHhHHhHKRRK",
        "KHhHHhHHhKK.",
        "KHHhHHSHHHK.",
        "KhHHSSSSSHK.",
        "KHhHSESSEHK.",
        "KhHSCSSSCSK.",
        "KHhHSSSSSK..",
        "KhHHKdAdK...",
        ".KhKALAAdAK.",
        "..KdALAAadK.",
        "...KddddK...",
        "..KdAaAaAdK.",
    };

    static readonly string[] LegsIdle =
    {
        "..KAdKKdAK..",
        "..KddKKddK..",
        "..KKK..KKK..",
    };

    static readonly string[] LegsStepA =
    {
        "..KddKKdAK..",
        "..KKK.KddK..",
        "......KKKK..",
    };

    static readonly string[] LegsStepB =
    {
        "..KAdKKddK..",
        "..KddK.KKK..",
        "..KKKK......",
    };

    static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
    {
        { 'K', new Color32(46, 26, 40, 255) },    // outline
        { 'H', new Color32(84, 48, 36, 255) },    // dark brown hair
        { 'h', new Color32(122, 76, 54, 255) },   // curl highlights
        { 'R', new Color32(228, 58, 112, 255) },  // hair bow
        { 'S', new Color32(255, 218, 186, 255) }, // skin
        { 'E', new Color32(40, 24, 36, 255) },    // eyes
        { 'C', new Color32(255, 140, 160, 255) }, // cheeks
        { 'A', new Color32(196, 202, 216, 255) }, // steel armour
        { 'a', new Color32(136, 142, 164, 255) }, // armour shading
        { 'L', new Color32(244, 248, 255, 255) }, // armour shine
        { 'G', new Color32(255, 204, 64, 255) },  // gold earrings
        { 'd', new Color32(78, 82, 100, 255) },   // dark steel: waist cinch, trim, boots
    };

    public bool FacingLeft => spriteRenderer != null && spriteRenderer.flipX;
    public bool IsMoving { get; private set; }
    public Sprite IdleSprite => idle;
    public bool HasEarrings { get; private set; }
    public int SortingOrder => spriteRenderer != null ? spriteRenderer.sortingOrder : 0;

    SpriteRenderer spriteRenderer;
    Sprite idle, stepA, stepB;
    float animTime;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        idle = BuildSprite(LegsIdle);
        stepA = BuildSprite(LegsStepA);
        stepB = BuildSprite(LegsStepB);
        spriteRenderer.sprite = idle;

        // Build her village if the scene doesn't already have one.
        if (Village.Instance == null && FindFirstObjectByType<Village>() == null)
            new GameObject("Village").AddComponent<Village>();

        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
        }
    }

    void Start()
    {
        // Bring her pet along if the scene doesn't already have one.
        if (FindFirstObjectByType<PetDragon>() == null)
        {
            var pet = new GameObject("Pet Dragon");
            pet.transform.position = transform.position + new Vector3(-0.75f, 1.1f, 0f);
            pet.AddComponent<PetDragon>();
        }
    }

    void Update()
    {
        if (BattleSystem.InBattle || Dialogue.Active || Cutscene.Active)
        {
            IsMoving = false;
            spriteRenderer.sprite = idle;
            return;
        }

        Vector2 input = ReadInput();
        IsMoving = input.sqrMagnitude > 0.01f;

        if (IsMoving)
        {
            Vector2 step = input.normalized * moveSpeed * Time.deltaTime;
            Vector3 pos = transform.position;
            // Move one axis at a time so she slides along walls instead of sticking.
            if (!Blocked(pos + new Vector3(step.x, 0f, 0f))) pos.x += step.x;
            if (!Blocked(pos + new Vector3(0f, step.y, 0f))) pos.y += step.y;
            transform.position = pos;
            if (Mathf.Abs(input.x) > 0.01f) spriteRenderer.flipX = input.x < 0f;

            // idle -> stepA -> idle -> stepB
            animTime += Time.deltaTime * framesPerSecond;
            int frame = (int)animTime % 4;
            spriteRenderer.sprite = frame == 1 ? stepA : frame == 3 ? stepB : idle;
        }
        else
        {
            animTime = 0f;
            spriteRenderer.sprite = idle;
        }

        // Things lower on screen are drawn in front, so she can walk behind houses and trees.
        spriteRenderer.sortingOrder = Village.SortOrderFor(transform.position.y);
    }

    // Solid scenery and the outer edges of the world stop her; area edges don't.
    static bool Blocked(Vector3 feet) =>
        Village.Instance != null && (!Village.Instance.InsideWorld(feet) || Village.Instance.Blocks(feet));

    static Vector2 ReadInput()
    {
        var kb = Keyboard.current;
        Vector2 v = Vector2.zero;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1;
        }
        var pad = Gamepad.current;
        if (pad != null && v == Vector2.zero) v = pad.leftStick.ReadValue();
        return v;
    }


    /// <summary>Puts on the gold earrings: they show up on her sprite from now on.</summary>
    public void EquipEarrings()
    {
        HasEarrings = true;
        idle = BuildSprite(LegsIdle);
        stepA = BuildSprite(LegsStepA);
        stepB = BuildSprite(LegsStepB);
        spriteRenderer.sprite = idle;
    }

    public void FaceTowards(float x) => spriteRenderer.flipX = x < transform.position.x;

    Sprite BuildSprite(string[] legs)
    {
        var rows = new List<string>(Body);
        if (HasEarrings)
        {
            // Little gold drops dangling below each ear
            rows[6] = Poke(rows[6], 3, 'G');
            rows[7] = Poke(rows[7], 3, 'G');
            rows[7] = Poke(rows[7], 10, 'G');
        }
        rows.AddRange(legs);
        // Pivot at the feet so she stands on her position.
        return PixelArt.Build(rows, Palette, pixelsPerUnit, new Vector2(0.5f, 0f));
    }

    static string Poke(string row, int index, char c)
    {
        var chars = row.ToCharArray();
        chars[index] = c;
        return new string(chars);
    }
}
