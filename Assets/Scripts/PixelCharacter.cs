using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A tiny pixel-art girl drawn in code. Walk with WASD or the arrow keys.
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
        "...KKKKK.KK.",
        "..KHHHHHKRRK",
        ".KHHHHHHHKK.",
        ".KHHSSSSSHK.",
        ".KHSSSSSSSK.",
        ".KHSSESSESK.",
        ".KHSCSSSCSK.",
        ".KHHSSSSSK..",
        ".KHHKDDDK...",
        ".KHKDDDDDK..",
        "..KSDDDDDSK.",
        "..KDDDDDDK..",
        ".KDDDDDDDDK.",
    };

    static readonly string[] LegsIdle =
    {
        ".KKKSKKSKKK.",
        "..KBBKKBBK..",
        "..KKK..KKK..",
    };

    static readonly string[] LegsStepA =
    {
        ".KKBBKKSKKK.",
        "..KKK.KBBK..",
        "......KKKK..",
    };

    static readonly string[] LegsStepB =
    {
        ".KKKSKKBBKK.",
        "..KBBK.KKK..",
        "..KKKK......",
    };

    static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
    {
        { 'K', new Color32(46, 26, 40, 255) },    // outline
        { 'H', new Color32(150, 72, 58, 255) },   // auburn hair
        { 'R', new Color32(228, 58, 112, 255) },  // hair bow
        { 'S', new Color32(255, 218, 186, 255) }, // skin
        { 'E', new Color32(40, 24, 36, 255) },    // eyes
        { 'C', new Color32(255, 140, 160, 255) }, // cheeks
        { 'D', new Color32(150, 110, 225, 255) }, // dress
        { 'B', new Color32(120, 50, 80, 255) },   // shoes
    };

    public bool FacingLeft => spriteRenderer != null && spriteRenderer.flipX;
    public bool IsMoving { get; private set; }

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
        Vector2 input = ReadInput();
        IsMoving = input.sqrMagnitude > 0.01f;

        if (IsMoving)
        {
            transform.position += (Vector3)(input.normalized * moveSpeed * Time.deltaTime);
            ClampToScreen();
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
    }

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

    void ClampToScreen()
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return;
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        Vector3 c = cam.transform.position;
        float spriteH = 16f / pixelsPerUnit;
        float spriteHalfW = 6f / pixelsPerUnit;
        Vector3 p = transform.position;
        p.x = Mathf.Clamp(p.x, c.x - halfW + spriteHalfW, c.x + halfW - spriteHalfW);
        p.y = Mathf.Clamp(p.y, c.y - halfH, c.y + halfH - spriteH);
        transform.position = p;
    }

    Sprite BuildSprite(string[] legs)
    {
        var rows = new List<string>(Body);
        rows.AddRange(legs);
        // Pivot at the feet so she stands on her position.
        return PixelArt.Build(rows, Palette, pixelsPerUnit, new Vector2(0.5f, 0f));
    }
}
