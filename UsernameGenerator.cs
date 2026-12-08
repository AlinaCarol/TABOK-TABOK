using System;

namespace CrossyRoadBase;

public static class UsernameGenerator
{
    static readonly string[] Prefixes =
    {
        "Kuya", "Ate", "Taho", "Jeep", "Mango", "Colon", "SRP", "Manda",
        "Puso", "Lechon", "Sinulog", "Oslob", "Buko", "Habagat"
    };

    static readonly string[] Suffixes =
    {
        "Hop", "Dash", "Runner", "Ace", "Kid", "Star", "Bolt",
        "Drift", "Crew", "Fox", "Zest", "Pao"
    };

    static readonly Random Rng = new();

    public static string NextAvailableName()
    {
        int maxLen = Math.Max(4, HighScores.MaxNameLength);

        for (int attempt = 0; attempt < 40; attempt++)
        {
            string candidate = $"{Prefixes[Rng.Next(Prefixes.Length)]}{Suffixes[Rng.Next(Suffixes.Length)]}";
            if (Rng.NextDouble() < 0.45)
            {
                string num = Rng.Next(1, 99).ToString();
                int trimLen = Math.Max(1, maxLen - num.Length);
                candidate = candidate.Substring(0, Math.Min(candidate.Length, trimLen)) + num;
            }
            else if (candidate.Length > maxLen)
            {
                candidate = candidate.Substring(0, maxLen);
            }

            if (HighScores.NameError(candidate) == null)
                return candidate;
        }

        string fallback = $"Player{Rng.Next(100, 999)}";
        return fallback.Length > maxLen ? fallback.Substring(0, maxLen) : fallback;
    }
}