using System.Collections.Generic;
using UnityEngine;

// Combines time-scale requests (pause menu, switch wheel, Flash's speed force) so they don't
// overwrite each other: the slowest request wins, and releasing one restores the next slowest.
public static class TimeControl
{
    static readonly Dictionary<object, float> Requests = new();

    public static void Request(object owner, float scale)
    {
        Requests[owner] = scale;
        Apply();
    }

    public static void Release(object owner)
    {
        if (Requests.Remove(owner))
            Apply();
    }

    static void Apply()
    {
        float scale = 1f;
        foreach (var requested in Requests.Values)
            scale = Mathf.Min(scale, requested);
        Time.timeScale = scale;
    }

    // Static state survives play sessions when domain reload is off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        Requests.Clear();
        Time.timeScale = 1f;
    }
}
