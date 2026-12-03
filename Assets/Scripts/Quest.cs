using UnityEngine;

/// <summary>The quest she's currently on. Starting one brings up the minimap.</summary>
public static class Quest
{
    public static bool Active { get; private set; }
    public static string Title { get; private set; }
    /// <summary>Where the quest leads, in world space. The minimap points here.</summary>
    public static Vector2 Target { get; private set; }

    // Domain reload is off in this project, so statics survive between play sessions: reset them.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Active = false;
        Title = null;
    }

    public static void Begin(string title, Vector2 target)
    {
        Active = true;
        Title = title;
        Target = target;
        if (Object.FindFirstObjectByType<MiniMap>() == null)
            new GameObject("Mini Map").AddComponent<MiniMap>();
    }

    public static void Complete()
    {
        Active = false;
        Title = null;
    }
}
