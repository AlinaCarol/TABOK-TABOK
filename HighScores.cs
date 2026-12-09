using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrossyRoadBase;

public class ScoreEntry
{
    public string Name { get; set; } = "";
    public int Score { get; set; }
    public string Place { get; set; } = "";       // which city or municipality the best run ended in
    public string Character { get; set; } = "";   // Boy, Girl or Chicken
    public string Date { get; set; } = "";
    public long Id { get; set; }

    [JsonIgnore] public bool Trophy => Score >= HighScores.TrophyScore;
}

public readonly struct ScoreResult
{
    public readonly int Rank;        // 1 = first place
    public readonly bool Improved;   // this run beat the player's old best (or they are new)
    public readonly int Best;        // the player's best score

    public ScoreResult(int rank, bool improved, int best) { Rank = rank; Improved = improved; Best = best; }
}

/// <summary>
/// The local high score table, saved as JSON in Godot's user:// folder
/// (Project > Open User Data Folder > highscores.json).
/// Every name appears once, with that player's best score. Names can't be shared between players.
/// </summary>
public static class HighScores
{
    const string SavePath = "user://highscores.json";
    public const int ShownCount = 10;               // rows on the board
    public const int TrophyScore = 1000;            // reach this many steps to earn the trophy
    const int KeptCount = 50;
    public const int MaxNameLength = 12;

    /// <summary>The player who is playing right now (set on the start screen).</summary>
    public static string PlayerName { get; private set; } = "";
    public static long LastAddedId = -1;            // the board highlights this entry
    public static event Action Changed;             // the scoreboard window refreshes itself when this fires

    static List<ScoreEntry> cache;

    public static List<ScoreEntry> All()
    {
        Load();
        return cache;
    }

    public static List<ScoreEntry> Top(int count = ShownCount) => All().Take(count).ToList();

    public static int Best()
    {
        var all = All();
        return all.Count > 0 ? all[0].Score : 0;
    }

    public static void SetActivePlayer(string name)
    {
        PlayerName = (name ?? "").Trim();
        Changed?.Invoke();
    }

    static bool SameName(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Why this name can't be used, or null if it is fine.</summary>
    public static string NameError(string typed)
    {
        string name = (typed ?? "").Trim();
        if (name.Length == 0) return "Please type a name first.";

        bool onBoard = All().Any(e => SameName(e.Name, name));
        if (onBoard && !SameName(name, PlayerName))      // the player who is retaking can keep their own name
            return "That name is already on the board - pick another.";
        return null;
    }

    /// <summary>Records a run. If the name is already on the board, only a better score replaces the old one.</summary>
    public static ScoreResult Add(string name, int score, string place, string character)
    {
        Load();

        name = (name ?? "").Trim();
        if (name.Length == 0) name = "Anonymous";
        if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);

        var existing = cache.FirstOrDefault(e => SameName(e.Name, name));
        bool improved;
        ScoreEntry entry;
        if (existing == null)
        {
            entry = new ScoreEntry { Name = name };
            cache.Add(entry);
            improved = true;
        }
        else
        {
            entry = existing;
            improved = score > existing.Score;
        }

        if (improved)
        {
            entry.Score = score;
            entry.Place = place;
            entry.Character = character;
            entry.Date = DateTime.Now.ToString("yyyy-MM-dd");
            entry.Id = DateTime.Now.Ticks;
            LastAddedId = entry.Id;
        }

        cache = Sorted(cache).Take(KeptCount).ToList();
        if (improved) Save();
        Changed?.Invoke();

        int rank = cache.FindIndex(e => ReferenceEquals(e, entry)) + 1;
        return new ScoreResult(rank, improved, entry.Score);
    }

    static IEnumerable<ScoreEntry> Sorted(IEnumerable<ScoreEntry> list) =>
        list.OrderByDescending(e => e.Score).ThenBy(e => e.Id);   // equal scores: the earlier one stays ahead

    static void Load()
    {
        if (cache != null) return;
        cache = new List<ScoreEntry>();

        try
        {
            if (!FileAccess.FileExists(SavePath)) return;
            var list = JsonSerializer.Deserialize<List<ScoreEntry>>(FileAccess.GetFileAsString(SavePath));
            if (list == null) return;

            // older saves could hold the same name several times: keep each name's best run
            cache = Sorted(list.GroupBy(e => (e.Name ?? "").Trim().ToLowerInvariant())
                               .Select(g => g.OrderByDescending(e => e.Score).First())).ToList();
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[HighScores] couldn't read {SavePath}: {ex.Message}");
            cache = new List<ScoreEntry>();
        }
    }

    static void Save()
    {
        try
        {
            using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            if (file == null)
            {
                GD.PrintErr($"[HighScores] couldn't write {SavePath}");
                return;
            }
            file.StoreString(JsonSerializer.Serialize(cache));
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[HighScores] couldn't save: {ex.Message}");
        }
    }
}
