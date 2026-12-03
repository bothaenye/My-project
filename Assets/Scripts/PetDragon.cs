using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A little flying pixel-art dragon that follows its owner around,
/// hovering just behind her shoulder and flapping its wings.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class PetDragon : MonoBehaviour
{
    [SerializeField] PixelCharacter owner;
    [SerializeField] Vector2 offset = new Vector2(0.75f, 1.1f); // behind and above her
    [SerializeField] float followTime = 0.35f;   // higher = lazier following
    [SerializeField] float flapsPerSecond = 6f;
    [SerializeField] float bobHeight = 0.08f;
    [SerializeField] int pixelsPerUnit = 16;

    // 10 x 9 pixels, top row first. Faces right.
    static readonly string[] WingsUp =
    {
        "..KK...KY.",
        ".KWWK.KGGK",
        ".KWWWKGGEK",
        "..KWWKGGGK",
        "...KGGGGK.",
        "KK.KGLLGK.",
        "KGKGGLLGK.",
        ".KGGGGGK..",
        "..KK.KK...",
    };

    static readonly string[] WingsDown =
    {
        ".......KY.",
        "......KGGK",
        "...KKKGGEK",
        "..KWWWKGGK",
        ".KWWKGGGK.",
        "KK.KGLLGK.",
        "KGKGGLLGK.",
        ".KGGGGGK..",
        "..KK.KK...",
    };

    static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
    {
        { 'K', new Color32(30, 50, 48, 255) },    // outline
        { 'G', new Color32(100, 196, 140, 255) }, // body
        { 'L', new Color32(214, 244, 190, 255) }, // belly
        { 'W', new Color32(70, 150, 170, 255) },  // wings
        { 'E', new Color32(20, 20, 30, 255) },    // eye
        { 'Y', new Color32(255, 214, 110, 255) }, // horn
    };

    public Sprite UpSprite => up;
    public Sprite DownSprite => down;

    SpriteRenderer spriteRenderer;
    Sprite up, down;
    Vector3 velocity;
    Vector3 basePosition;
    float time;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        spriteRenderer.sortingOrder = 1; // flies in front of her
        var center = new Vector2(0.5f, 0.5f);
        up = PixelArt.Build(WingsUp, Palette, pixelsPerUnit, center);
        down = PixelArt.Build(WingsDown, Palette, pixelsPerUnit, center);
        spriteRenderer.sprite = up;

        if (owner == null) owner = FindFirstObjectByType<PixelCharacter>();
        basePosition = owner != null ? TargetPosition() : transform.position;
        transform.position = basePosition;
    }

    void Update()
    {
        time += Time.deltaTime;

        if (owner != null)
        {
            basePosition = Vector3.SmoothDamp(basePosition, TargetPosition(), ref velocity, followTime);

            // Look where it's flying; when hovering, look the same way she does.
            if (Mathf.Abs(velocity.x) > 0.3f) spriteRenderer.flipX = velocity.x < 0f;
            else spriteRenderer.flipX = owner.FacingLeft;
        }

        float bob = Mathf.Sin(time * Mathf.PI * 2f * 0.8f) * bobHeight;
        transform.position = basePosition + new Vector3(0f, bob, 0f);

        // Fly just in front of her.
        if (owner != null) spriteRenderer.sortingOrder = owner.SortingOrder + 1;

        int frame = (int)(time * flapsPerSecond) % 2;
        spriteRenderer.sprite = frame == 0 ? up : down;
    }

    Vector3 TargetPosition()
    {
        // Stay on the side behind her.
        float side = owner.FacingLeft ? 1f : -1f;
        Vector3 p = owner.transform.position + new Vector3(offset.x * side, offset.y, 0f);
        p.z = transform.position.z;
        return p;
    }
}
