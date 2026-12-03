using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A pixel-style talk box at the bottom of the screen with the speaker's name.
/// E, Space, Enter or a click finishes the current line / goes to the next one.
/// Can end with a list of choices for her to pick from (W/S or arrows, or hover).
/// Leave the name empty for narration.
/// </summary>
public class Dialogue : MonoBehaviour
{
    public static bool Active { get; private set; }
    public static Villager Speaker { get; private set; }
    /// <summary>Index of the choice picked in the last dialogue that offered choices.</summary>
    public static int LastChoice { get; private set; }

    string speakerName;
    string line = "";
    int shown;
    string[] choices;
    bool choosing;
    static string question = "";
    int selected;

    static Texture2D white;
    static GUIStyle style;

    public static void Open(string name, string[] lines, Villager speaker = null, string[] choices = null)
    {
        if (Active) return;
        Active = true;
        Speaker = speaker;
        question = "";
        var d = new GameObject("Dialogue").AddComponent<Dialogue>();
        d.speakerName = name;
        d.choices = choices;
        d.StartCoroutine(d.Run(lines ?? new string[0]));
    }

    /// <summary>For cutscenes: show lines (and optional choices) and wait until closed.</summary>
    public static IEnumerator Show(string name, string[] lines, Villager speaker = null, string[] choices = null)
    {
        while (Active) yield return null;
        Open(name, lines, speaker, choices);
        while (Active) yield return null;
    }

    void OnDestroy()
    {
        Active = false;
        Speaker = null;
    }

    IEnumerator Run(string[] lines)
    {
        yield return null; // don't let the E that opened us also skip the first line

        bool hasChoices = choices != null && choices.Length > 0;
        for (int n = 0; n < lines.Length; n++)
        {
            string text = lines[n];
            line = text;
            shown = 0;
            float t = 0f;
            while (shown < line.Length)
            {
                t += Time.deltaTime * 45f;
                shown = Mathf.Min(line.Length, (int)t);
                if (Pressed()) shown = line.Length;
                yield return null;
            }
            yield return null;
            if (hasChoices && n == lines.Length - 1) break; // the question: go straight to the choices
            while (!Pressed()) yield return null;
            yield return null;
        }

        if (choices != null && choices.Length > 0)
        {
            // The last line (e.g. "Do you accept?") stays up above the choices.
            question = lines.Length > 0 ? lines[lines.Length - 1] : "";
            choosing = true;
            selected = 0;
            while (true)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                        selected = (selected + choices.Length - 1) % choices.Length;
                    if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                        selected = (selected + 1) % choices.Length;
                }
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    Vector2 m = mouse.position.ReadValue();
                    m.y = Screen.height - m.y;
                    for (int i = 0; i < choices.Length; i++)
                        if (ChoiceRect(i).Contains(m)) selected = i;
                }
                if (Pressed()) break;
                yield return null;
            }
            LastChoice = selected;
            choosing = false;
            yield return null;
        }

        Destroy(gameObject);
    }

    static bool Pressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            return true;
        var mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    // Same 320x180 virtual layout as the battle screen.
    static float S => Screen.height / 180f;
    static float OffsetX => (Screen.width - 320f * S) / 2f;
    static Rect V(float x, float y, float w, float h) => new Rect(OffsetX + x * S, y * S, w * S, h * S);
    static Rect ChoiceRect(int i) => V(12f, ChoiceTop + i * 12f, 296f, 11f);
    static float ChoiceTop => string.IsNullOrEmpty(question) ? 137f : 148f;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (white == null) white = Texture2D.whiteTexture;
        if (style == null) style = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
        GUI.depth = -50;

        Color ink = new Color32(46, 26, 40, 255);
        Color cream = new Color32(255, 246, 236, 255);

        // Name tag ("You" while she's choosing what to say)
        string tag = choosing && string.IsNullOrEmpty(question) ? "You" : speakerName;
        if (!string.IsNullOrEmpty(tag))
        {
            float nameWidth = 12f + tag.Length * 5f;
            Box(V(10f, 121f, nameWidth, 13f), ink);
            Box(V(11f, 122f, nameWidth - 2f, 11f), choosing ? new Color32(110, 116, 140, 255) : new Color32(120, 92, 74, 255));
            Label(tag, 15f, 121f, nameWidth - 8f, 13f, 7, cream, true);
        }

        // Text box
        Box(V(6f, 133f, 308f, 42f), ink);
        Box(V(7f, 134f, 306f, 40f), cream);

        if (choosing)
        {
            if (!string.IsNullOrEmpty(question))
                Label(question, 14f, 137f, 292f, 11f, 7, ink, false);
            for (int i = 0; i < choices.Length; i++)
            {
                bool sel = i == selected;
                if (sel) Box(ChoiceRect(i), new Color32(236, 226, 236, 255));
                Label((sel ? "> " : "  ") + choices[i], 14f, ChoiceTop + i * 12f, 292f, 11f, 7,
                      sel ? (Color)new Color32(120, 60, 110, 255) : ink, sel);
            }
        }
        else
        {
            Label(line.Substring(0, Mathf.Clamp(shown, 0, line.Length)), 14f, 138f, 292f, 34f, 7, ink, false);
        }
        GUI.color = Color.white;
    }

    static void Box(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, white);
    }

    static void Label(string text, float x, float y, float w, float h, int size, Color color, bool bold)
    {
        style.fontSize = Mathf.Max(6, Mathf.RoundToInt(size * S));
        style.alignment = TextAnchor.UpperLeft;
        style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        style.normal.textColor = color;
        GUI.color = Color.white;
        GUI.Label(V(x, y, w, h), text, style);
    }
}
