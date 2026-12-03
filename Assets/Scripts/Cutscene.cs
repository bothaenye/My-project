using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scripted story moments. While one plays she can't move and villagers stop pottering.
/// </summary>
public class Cutscene : MonoBehaviour
{
    public static bool Active { get; private set; }

    const string Edda = "Farmer Edda";
    const int PPU = 16;

    PixelCharacter player;

    static Cutscene Create(PixelCharacter player)
    {
        Active = true;
        var c = new GameObject("Cutscene").AddComponent<Cutscene>();
        c.player = player;
        return c;
    }

    void OnDestroy() => Active = false;

    // ---------------------------------------------------------------
    // After the goblin is beaten, Farmer Edda comes to say thank you.
    // ---------------------------------------------------------------

    public static void PlayGoblinThanks(PixelCharacter player)
    {
        var c = Create(player);
        c.StartCoroutine(c.GoblinThanks());
    }

    IEnumerator GoblinThanks()
    {
        while (BattleSystem.InBattle) yield return null;
        yield return new WaitForSeconds(0.6f);

        var edda = Villager.Find(Edda);
        if (edda == null || player == null) { Destroy(gameObject); yield break; }

        // Edda hurries up the forest path from the village side.
        Vector2 her = player.transform.position;
        float forestBottom = Village.AreaHeight - Village.AreaHeight / 2f; // bottom edge of the forest screen
        edda.Teleport(new Vector2(0f, forestBottom + 0.3f));
        float side = her.x >= 0f ? -1f : 1f; // approach from the path side
        Vector2 standAt = her + new Vector2(0.85f * side, 0f);

        yield return edda.WalkTo(new Vector2(0f, Mathf.Min(her.y, forestBottom + 4.6f)));
        yield return edda.WalkTo(standAt);
        edda.Face(her);
        player.FaceTowards(standAt.x);
        yield return new WaitForSeconds(0.3f);

        yield return Dialogue.Show(Edda, new[]
        {
            "Thank you, you are so kind! This goblin has been stealing my crops for quite some time.",
            "I have gold earrings as compensation. It's not much, but it's something.",
        }, edda);

        // Hand over the earrings
        yield return HandOver(edda.Position + new Vector2(0f, 0.5f), (Vector2)player.transform.position + new Vector2(0f, 0.75f));
        player.EquipEarrings();
        yield return Sparkles((Vector2)player.transform.position + new Vector2(0f, 0.65f));

        yield return Dialogue.Show("", new[] { "She put on the gold earrings. They sparkle!" });

        // Her reply
        yield return Dialogue.Show(Edda, new string[0], edda, new[]
        {
            "Thank you, it was no problem at all!",
            "Just earrings? I killed a goblin for you.",
        });

        string answer = Dialogue.LastChoice == 0
            ? "Oh, bless you, dear. They really don't make knights like you anymore."
            : "Ha! Fair enough, fair enough... I'm only a farmer, not a king.";
        const string adventure = "Hey... since you're here, how would you feel about an adventure of sorts...";

        yield return Dialogue.Show(Edda, new[] { answer, adventure }, edda);

        // Talk to Edda again to hear what the adventure is about.
        var p = player;
        edda.CustomTalk = () => PlayEddaQuestOffer(p);
        Destroy(gameObject);
    }

    // ---------------------------------------------------------------
    // Talking to Edda again: the story of her lost love, and the quest.
    // ---------------------------------------------------------------

    public static void PlayEddaQuestOffer(PixelCharacter player)
    {
        if (Active || Dialogue.Active) return;
        var c = Create(player);
        c.StartCoroutine(c.EddaQuestOffer());
    }

    IEnumerator EddaQuestOffer()
    {
        var edda = Villager.Find(Edda);
        if (edda == null) { Destroy(gameObject); yield break; }
        player.FaceTowards(edda.Position.x);
        edda.Face(player.transform.position);

        yield return Dialogue.Show(Edda, new[]
        {
            "I lost my love to a creature up north.",
            "She was travelling to visit family when he stopped her, and took her.",
            "To this day I do not know what it wants, or if she will ever be returned... and I don't have the means to fight it.",
            "It's not much, but if you were able to return her home, I'd scrape together what I have...",
            "Do you accept?",
        }, edda, new[] { "Yes", "No" });

        if (Dialogue.LastChoice == 0)
        {
            yield return Dialogue.Show(Edda, new[]
            {
                "Thank you... truly. Head north, past the forest. Follow your map, and please... bring her home.",
            }, edda);

            // Somewhere north, beyond Creek Hollow
            Quest.Begin("Rescue Edda's love", new Vector2(0f, Village.AreaHeight * 3f + 1f));
            edda.CustomTalk = null;
            edda.SetLines("Please... bring her home. Follow your map north.");
        }
        else
        {
            yield return Dialogue.Show(Edda, new[]
            {
                "I understand. It's a lot to ask... come find me if you change your mind.",
            }, edda);
        }

        Destroy(gameObject);
    }

    // ---------------- little effects ----------------

    static Sprite earringSprite, sparkleSprite;

    IEnumerator HandOver(Vector2 from, Vector2 to)
    {
        if (earringSprite == null) earringSprite = MakeEarrings();
        var sr = Effect("Gold Earrings", earringSprite, from);

        // Hold them up for a moment, then toss them over in a little arc.
        yield return Animate(0.5f, t => sr.transform.position = from + new Vector2(0f, Mathf.Sin(t * Mathf.PI) * 0.12f));
        yield return Animate(0.7f, t =>
        {
            Vector2 p = Vector2.Lerp(from, to, t) + new Vector2(0f, Mathf.Sin(t * Mathf.PI) * 0.6f);
            sr.transform.position = p;
            float pulse = 1f + Mathf.Sin(t * Mathf.PI * 4f) * 0.15f;
            sr.transform.localScale = new Vector3(pulse, pulse, 1f);
        });
        Destroy(sr.gameObject);
    }

    IEnumerator Sparkles(Vector2 at)
    {
        if (sparkleSprite == null) sparkleSprite = MakeSparkle();
        var bits = new List<(SpriteRenderer sr, Vector2 dir)>();
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 2f / 8f;
            bits.Add((Effect("Sparkle", sparkleSprite, at), new Vector2(Mathf.Cos(a), Mathf.Sin(a))));
        }
        yield return Animate(0.6f, t =>
        {
            foreach (var (sr, dir) in bits)
            {
                sr.transform.position = at + dir * (0.15f + t * 0.55f);
                var col = Color.white;
                col.a = 1f - t * t;
                sr.color = col;
            }
        });
        foreach (var (sr, _) in bits) Destroy(sr.gameObject);
    }

    SpriteRenderer Effect(string name, Sprite sprite, Vector2 at)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = at;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 32100;
        return sr;
    }

    static IEnumerator Animate(float duration, System.Action<float> step)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            step(t / duration);
            yield return null;
        }
        step(1f);
    }

    static Sprite MakeEarrings()
    {
        // A pair of little gold hoops
        var c = new PixelCanvas(15, 9);
        Color32 gold = new Color32(255, 204, 64, 255), shine = new Color32(255, 244, 190, 255), clear = new Color32(0, 0, 0, 0);
        foreach (float cx in new[] { 4f, 11f })
        {
            c.Ellipse(cx, 3.5f, 2.8f, 2.8f, gold);
            c.Ellipse(cx, 3.5f, 1.3f, 1.3f, clear);
            c.Set((int)cx, 7, gold);
            c.Set((int)cx - 2, 4, shine);
        }
        c.Outline(new Color32(46, 26, 40, 255));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }

    static Sprite MakeSparkle()
    {
        var c = new PixelCanvas(5, 5);
        Color32 yellow = new Color32(255, 230, 120, 255);
        c.Set(2, 0, yellow); c.Set(2, 1, yellow); c.Set(2, 3, yellow); c.Set(2, 4, yellow);
        c.Set(0, 2, yellow); c.Set(1, 2, yellow); c.Set(3, 2, yellow); c.Set(4, 2, yellow);
        c.Set(2, 2, new Color32(255, 255, 255, 255));
        return c.ToSprite(PPU, new Vector2(0.5f, 0.5f));
    }
}
