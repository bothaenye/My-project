using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Turn-based battle screen. On her turn she either commands her dragon to breathe
/// fire (1d6 damage) or slaps the goblin herself (1d4). Then the goblin swings its
/// club back (1d3). Drawn as a pixel-art overlay on top of the world.
///
/// Controls: W/S or Up/Down to pick, Space/Enter/Z or click to confirm.
/// </summary>
public class BattleSystem : MonoBehaviour
{
    public static bool InBattle { get; private set; }

    const int PlayerMaxHp = 12;
    const int FireDie = 6, SlapDie = 4, ClubDie = 3;
    static readonly Vector3 RespawnPoint = new Vector3(0f, -0.5f, 0f);

    static readonly string[] Options = { "Dragon: Fire Breath (1d6)", "Slap (1d4)" };

    PixelCharacter player;
    PetDragon dragon;
    Goblin goblin;

    // Battle state
    int playerHp, goblinHp, goblinMaxHp;
    string message = "";
    int shownChars;
    bool choosing;
    int menuIndex;

    // Animation state (all in virtual pixels on a 320x180 stage)
    bool showStage;
    float fade;                       // 0..1 dark overlay
    float girlDx, goblinDx;
    float girlFlash, goblinFlash;     // seconds of hit flash left
    float goblinAlpha = 1f, girlAlpha = 1f;
    float fire = -1f;                 // 0..1 while flames are out, -1 otherwise
    string popup; Vector2 popupPos; float popupTime;
    string bigText; float bigTextTime;

    static Texture2D white;

    public static void Begin(PixelCharacter player, Goblin goblin)
    {
        if (InBattle) return;
        var go = new GameObject("Battle");
        var battle = go.AddComponent<BattleSystem>();
        battle.player = player;
        battle.goblin = goblin;
        battle.dragon = FindFirstObjectByType<PetDragon>();
        InBattle = true;
        battle.StartCoroutine(battle.Run());
    }

    void OnDestroy()
    {
        InBattle = false;
    }

    // ---------------- battle flow ----------------

    IEnumerator Run()
    {
        playerHp = PlayerMaxHp;
        goblinMaxHp = goblin.maxHp;
        goblinHp = goblinMaxHp;

        yield return Fade(0f, 1f, 0.35f);
        showStage = true;
        yield return Fade(1f, 0f, 0.35f);

        yield return Say("A goblin jumps out of the bushes!");

        bool won = false;
        while (true)
        {
            // Her turn
            yield return Choose();

            if (menuIndex == 0)
            {
                yield return Say("Go, little dragon! Fire breath!", false);
                yield return FireAttack();
                int roll = Roll(FireDie);
                HitGoblin(roll);
                yield return Say($"Rolled a {roll} on the d6! The goblin takes {roll} damage!");
            }
            else
            {
                yield return Say("She winds up for a slap...", false);
                yield return Slap();
                int roll = Roll(SlapDie);
                HitGoblin(roll);
                yield return Say($"SLAP! Rolled a {roll} on the d4! The goblin takes {roll} damage!");
            }

            if (goblinHp <= 0)
            {
                yield return GoblinFaints();
                yield return Say("The goblin is defeated! The dragon does a happy little loop.");
                won = true;
                break;
            }

            // Goblin's turn
            yield return Say("The goblin swings its club!", false);
            yield return GoblinAttack();
            int hit = Roll(ClubDie);
            playerHp = Mathf.Max(0, playerHp - hit);
            ShowPopup($"-{hit}", GirlCenter());
            yield return Say($"Bonk! She takes {hit} damage.");

            if (playerHp <= 0)
            {
                yield return Animate(0.8f, t => girlAlpha = 1f - t);
                yield return Say("She's too dizzy to fight... the dragon flies her back to the village.");
                break;
            }
        }

        yield return Fade(0f, 1f, 0.35f);
        showStage = false;
        Finish(won);
        if (won) Cutscene.PlayGoblinThanks(player);
        yield return Fade(1f, 0f, 0.35f);
        Destroy(gameObject);
    }

    void Finish(bool won)
    {
        if (won)
        {
            if (goblin != null) Destroy(goblin.gameObject);
            return;
        }

        // Lost: back to the village, goblin heals up.
        player.transform.position = RespawnPoint;
        if (dragon != null) dragon.transform.position = RespawnPoint + new Vector3(-0.75f, 1.1f, 0f);
        var cam = Camera.main;
        if (cam != null) cam.transform.position = new Vector3(0f, 0f, cam.transform.position.z);
        if (goblin != null) goblin.Cooldown(2f);
    }

    static int Roll(int sides) => Random.Range(1, sides + 1);

    void HitGoblin(int damage)
    {
        goblinHp = Mathf.Max(0, goblinHp - damage);
        ShowPopup($"-{damage}", GoblinCenter());
    }

    IEnumerator Say(string text, bool waitForConfirm = true)
    {
        message = text;
        shownChars = 0;
        yield return null;

        // Typewriter; confirm skips to the end.
        float t = 0f;
        while (shownChars < message.Length)
        {
            t += Time.deltaTime * 45f;
            shownChars = Mathf.Min(message.Length, (int)t);
            if (ConfirmPressed()) shownChars = message.Length;
            yield return null;
        }

        if (waitForConfirm)
        {
            while (!ConfirmPressed()) yield return null;
            yield return null;
        }
        else
        {
            yield return new WaitForSeconds(0.5f);
        }
    }

    IEnumerator Choose()
    {
        message = "What will she do?";
        shownChars = message.Length;
        choosing = true;
        menuIndex = Mathf.Clamp(menuIndex, 0, Options.Length - 1);
        yield return null;

        while (true)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                    menuIndex = (menuIndex + Options.Length - 1) % Options.Length;
                if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                    menuIndex = (menuIndex + 1) % Options.Length;
            }

            // Hovering with the mouse selects too
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 m = mouse.position.ReadValue();
                m.y = Screen.height - m.y;
                for (int i = 0; i < Options.Length; i++)
                    if (OptionRect(i).Contains(m)) menuIndex = i;
            }

            if (ConfirmPressed()) break;
            yield return null;
        }

        choosing = false;
        yield return null;
    }

    static bool ConfirmPressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame ||
                           kb.zKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
            return true;
        var mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    // ---------------- animations ----------------

    IEnumerator Fade(float from, float to, float duration)
    {
        yield return Animate(duration, t => fade = Mathf.Lerp(from, to, t));
    }

    IEnumerator Animate(float duration, System.Action<float> step)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            step(t / duration);
            yield return null;
        }
        step(1f);
    }

    IEnumerator FireAttack()
    {
        yield return Animate(0.45f, t => fire = t);
        goblinFlash = 0.5f;
        yield return Animate(0.5f, t => goblinDx = Mathf.Sin(t * 40f) * 3f * (1f - t));
        fire = -1f;
        goblinDx = 0f;
    }

    IEnumerator Slap()
    {
        yield return Animate(0.25f, t => girlDx = Mathf.SmoothStep(0f, 125f, t));
        goblinFlash = 0.35f;
        bigText = "SLAP!";
        bigTextTime = 0.7f;
        yield return Animate(0.3f, t => goblinDx = Mathf.Sin(t * 40f) * 4f * (1f - t));
        goblinDx = 0f;
        yield return Animate(0.25f, t => girlDx = Mathf.SmoothStep(125f, 0f, t));
    }

    IEnumerator GoblinAttack()
    {
        yield return Animate(0.25f, t => goblinDx = -Mathf.SmoothStep(0f, 120f, t));
        girlFlash = 0.35f;
        bigText = "BONK!";
        bigTextTime = 0.6f;
        yield return Animate(0.3f, t => girlDx = Mathf.Sin(t * 40f) * 4f * (1f - t));
        girlDx = 0f;
        yield return Animate(0.25f, t => goblinDx = -Mathf.SmoothStep(120f, 0f, t));
    }

    IEnumerator GoblinFaints()
    {
        yield return Animate(0.8f, t =>
        {
            goblinAlpha = 1f - t;
            goblinDx = Mathf.Sin(t * 30f) * 2f;
        });
    }

    void ShowPopup(string text, Vector2 at)
    {
        popup = text;
        popupPos = at;
        popupTime = 0.9f;
    }

    void Update()
    {
        girlFlash -= Time.deltaTime;
        goblinFlash -= Time.deltaTime;
        popupTime -= Time.deltaTime;
        bigTextTime -= Time.deltaTime;
    }

    // ---------------- drawing ----------------

    // Layout on a 320x180 virtual stage, scaled to fit the screen height.
    const float GirlX = 70f, GirlFeet = 124f;
    const float DragonX = 112f, DragonFeet = 78f;
    const float GoblinX = 246f, GoblinFeet = 114f;
    const float SpriteScale = 4f;

    static float S => Screen.height / 180f;
    static float OffsetX => (Screen.width - 320f * S) / 2f;
    static Rect V(float x, float y, float w, float h) => new Rect(OffsetX + x * S, y * S, w * S, h * S);
    static Rect OptionRect(int i) => V(186f, 140f + i * 15f, 126f, 14f);

    Vector2 GirlCenter() => new Vector2(GirlX + girlDx, GirlFeet - 34f);
    Vector2 GoblinCenter() => new Vector2(GoblinX + goblinDx, GoblinFeet - 30f);

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (white == null) white = Texture2D.whiteTexture;
        GUI.depth = -100;

        if (showStage) DrawStage();

        if (fade > 0f) Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0.18f, 0.1f, 0.16f, fade));
        GUI.color = Color.white;
    }

    void DrawStage()
    {
        Color ink = new Color32(46, 26, 40, 255);
        Color cream = new Color32(255, 246, 236, 255);

        // Gloomy dark-grey backdrop
        Box(new Rect(0, 0, Screen.width, Screen.height), new Color32(56, 56, 64, 255));
        Box(new Rect(0, 0, Screen.width, 30f * S), new Color32(44, 44, 52, 255));
        Box(new Rect(0, 96f * S, Screen.width, Screen.height), new Color32(36, 36, 42, 255));
        Box(new Rect(0, 96f * S, Screen.width, 2f * S), new Color32(24, 24, 30, 255));
        Ellipse(GirlX + 4f, GirlFeet, 42f, 7f, new Color32(70, 70, 80, 255));
        Ellipse(GoblinX, GoblinFeet, 36f, 7f, new Color32(70, 70, 80, 255));

        // Goblin
        if (goblin != null && goblin.Sprite != null)
        {
            Color tint = goblinFlash > 0f && Mathf.Repeat(goblinFlash, 0.1f) > 0.05f ? new Color(1f, 0.4f, 0.4f) : Color.white;
            tint.a = goblinAlpha;
            float bob = Mathf.Sin(Time.time * 3f) * 1.5f;
            DrawSprite(goblin.Sprite, GoblinX + goblinDx, GoblinFeet + bob, false, tint);
        }

        // Girl
        if (player != null && player.IdleSprite != null)
        {
            Color tint = girlFlash > 0f && Mathf.Repeat(girlFlash, 0.1f) > 0.05f ? new Color(1f, 0.4f, 0.4f) : Color.white;
            tint.a = girlAlpha;
            DrawSprite(player.IdleSprite, GirlX + girlDx, GirlFeet, false, tint);
        }

        // Dragon, flapping
        float dragonBob = Mathf.Sin(Time.time * 5f) * 3f;
        if (dragon != null)
        {
            var frame = ((int)(Time.time * 6f) % 2 == 0) ? dragon.UpSprite : dragon.DownSprite;
            if (frame != null) DrawSprite(frame, DragonX, DragonFeet + dragonBob, false, Color.white);
        }

        // Fire breath
        if (fire >= 0f) DrawFire(new Vector2(DragonX + 20f, DragonFeet + dragonBob - 22f), GoblinCenter());

        // Damage popup and big hit text
        if (popupTime > 0f)
        {
            float rise = (0.9f - popupTime) * 20f;
            Text(popup, popupPos.x - 20f, popupPos.y - 30f - rise, 40f, 14f, 12, new Color32(230, 50, 70, 255), TextAnchor.MiddleCenter, true);
        }
        if (bigTextTime > 0f)
            Text(bigText, 120f, 50f, 80f, 20f, 18, new Color32(230, 50, 110, 255), TextAnchor.MiddleCenter, true);

        // HP panels
        Panel(8f, 8f, 112f, 28f, "Her", playerHp, PlayerMaxHp);
        Panel(200f, 8f, 112f, 28f, "Goblin", goblinHp, goblinMaxHp);

        // Message box
        Box(V(6f, 132f, 308f, 44f), ink);
        Box(V(7f, 133f, 306f, 42f), cream);
        string shown = message.Substring(0, Mathf.Clamp(shownChars, 0, message.Length));
        float textWidth = choosing ? 170f : 290f;
        Text(shown, 14f, 137f, textWidth, 36f, 7, ink, TextAnchor.UpperLeft, false);

        if (choosing)
        {
            Box(V(182f, 136f, 1f, 36f), new Color32(220, 200, 210, 255));
            for (int i = 0; i < Options.Length; i++)
            {
                var r = OptionRect(i);
                bool sel = i == menuIndex;
                if (sel) Box(r, new Color32(255, 214, 228, 255));
                string label = (sel ? "> " : "  ") + Options[i];
                Text(label, 188f, 140f + i * 15f, 124f, 14f, 7, sel ? (Color)new Color32(200, 40, 100, 255) : ink, TextAnchor.MiddleLeft, sel);
            }
        }
    }

    void Panel(float x, float y, float w, float h, string name, int hp, int maxHp)
    {
        Color ink = new Color32(46, 26, 40, 255);
        Box(V(x, y, w, h), ink);
        Box(V(x + 1, y + 1, w - 2, h - 2), new Color32(255, 246, 236, 255));
        Text(name, x + 6f, y + 2f, w - 12f, 12f, 9, ink, TextAnchor.MiddleLeft, true);
        Text($"{hp}/{maxHp}", x + 6f, y + 2f, w - 12f, 12f, 9, ink, TextAnchor.MiddleRight, false);

        float ratio = maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
        Color fill = ratio > 0.5f ? new Color32(110, 200, 110, 255) : ratio > 0.25f ? new Color32(240, 200, 70, 255) : new Color32(230, 70, 80, 255);
        Box(V(x + 6f, y + 17f, w - 12f, 6f), ink);
        Box(V(x + 7f, y + 18f, w - 14f, 4f), new Color32(90, 70, 80, 255));
        Box(V(x + 7f, y + 18f, (w - 14f) * ratio, 4f), fill);
    }

    void DrawFire(Vector2 from, Vector2 to)
    {
        // A stream of chunky pixel flames that grows from the dragon's mouth to the goblin.
        const int count = 46;
        float reach = Mathf.Clamp01(fire * 1.4f);
        for (int i = 0; i < count; i++)
        {
            float t = (i / (float)count) * reach;
            Vector2 p = Vector2.Lerp(from, to, t);
            float spread = 2f + t * 12f;
            p += new Vector2(Random.Range(-spread, spread), Random.Range(-spread, spread));
            float size = Mathf.Round(Random.Range(3f, 5f) + t * 4f);
            Color c = t < 0.3f ? new Color32(255, 240, 140, 255) : t < 0.65f ? new Color32(255, 170, 60, 255) : new Color32(240, 80, 60, 255);
            if (Random.value < 0.25f) c = new Color32(255, 220, 100, 255);
            Box(V(Mathf.Round(p.x - size / 2f), Mathf.Round(p.y - size / 2f), size, size), c);
        }
    }

    void DrawSprite(Sprite sprite, float centerX, float feetY, bool flip, Color tint)
    {
        float w = sprite.rect.width * SpriteScale;
        float h = sprite.rect.height * SpriteScale;
        GUI.color = tint;
        GUI.DrawTextureWithTexCoords(V(Mathf.Round(centerX - w / 2f), Mathf.Round(feetY - h), w, h), sprite.texture,
            flip ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f));
    }

    void Ellipse(float cx, float cy, float rx, float ry, Color c)
    {
        // Pixel ellipse drawn as stacked rows
        for (float y = -ry; y < ry; y += 1f)
        {
            float k = (y + 0.5f) / ry;
            float half = Mathf.Round(rx * Mathf.Sqrt(Mathf.Max(0f, 1f - k * k)));
            Box(V(cx - half, cy + y, half * 2f, 1f), c);
        }
    }

    static void Box(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, white);
    }

    static GUIStyle style;

    static void Text(string text, float x, float y, float w, float h, int size, Color color, TextAnchor anchor, bool bold)
    {
        if (style == null) style = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
        style.fontSize = Mathf.Max(6, Mathf.RoundToInt(size * S));
        style.alignment = anchor;
        style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        style.normal.textColor = color;
        GUI.color = Color.white;
        GUI.Label(V(x, y, w, h), text, style);
    }
}
