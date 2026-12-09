using System;

namespace CrossyRoadBase;

/// <summary>Every run is randomly set in the daytime or at night (never more than two of the same in a row).</summary>
public static class TimeOfDay
{
    public static bool Night { get; private set; }
    public static string Name => Night ? "Nighttime" : "Daytime";

    static int streak;

    public static void PickNext(Random rng)
    {
        bool night = rng.Next(2) == 0;
        if (streak >= 2 && night == Night) night = !night;    // keep it varied
        streak = night == Night && streak > 0 ? streak + 1 : 1;
        Night = night;
    }
}
