using Godot;
using System;

namespace CrossyRoadBase;

/// <summary>
/// The high score board lives in its own operating-system window next to the game window, so it can sit on a
/// second monitor. It opens with the game, stays open between scenes, and refreshes whenever a score is saved.
/// </summary>
public static class ScoreWindow
{
    static Window window;

    public static void Ensure(SceneTree tree)
    {
        if (window != null && GodotObject.IsInstanceValid(window)) return;

        window = new Window
        {
            Title = "Crossy Cebu - High Scores",
            Size = new Vector2I(560, 820),
            MinSize = new Vector2I(420, 520),
            ForceNative = true,                                   // a real window, not a panel inside the game
            Transient = false,
            Exclusive = false,
            ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems,
            ContentScaleAspect = Window.ContentScaleAspectEnum.Expand,
            ContentScaleSize = new Vector2I(560, 820)
        };
        window.CloseRequested += () => window.Hide();             // closing it just hides it; the buttons bring it back
        window.AddChild(new ScoreBoardView());

        var win = window;
        tree.Root.CallDeferred(Node.MethodName.AddChild, win);    // the root is busy while a scene starts up
        Callable.From(() => Place(win, tree)).CallDeferred();
    }

    /// <summary>Shows the board window and brings it to the front.</summary>
    public static void Focus(SceneTree tree)
    {
        Ensure(tree);
        if (window == null || !GodotObject.IsInstanceValid(window)) return;
        window.Show();
        window.GrabFocus();
    }

    static void Place(Window win, SceneTree tree)
    {
        if (!GodotObject.IsInstanceValid(win)) return;

        Window game = tree.Root;
        int screens = DisplayServer.GetScreenCount();
        int gameScreen = game.CurrentScreen;

        if (screens > 1)
        {
            // a second monitor is connected: fill it with the board
            int other = (gameScreen + 1) % screens;
            win.Position = DisplayServer.ScreenGetPosition(other) + new Vector2I(80, 80);
            win.Mode = Window.ModeEnum.Maximized;
        }
        else
        {
            // one monitor: sit right beside the game window (squeezed in at the screen edge if needed)
            Rect2I usable = DisplayServer.ScreenGetUsableRect(gameScreen);
            int x = game.Position.X + game.Size.X + 10;
            if (x + win.Size.X > usable.End.X) x = usable.End.X - win.Size.X;
            win.Position = new Vector2I(Math.Max(usable.Position.X, x), usable.Position.Y + 40);
        }
    }
}

/// <summary>The board itself: the top 10 players, each name once, with a trophy for anyone who reached 1000 steps.</summary>
public partial class ScoreBoardView : Control
{
    static readonly Color Gold = new("#ffd54f"), Silver = new("#cfd8dc"), Bronze = new("#d99058"), Dim = new("#6d7b8a");

    Texture2D trophy;
    VBoxContainer column;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        trophy = ResourceLoader.Exists("res://Assets/Icons/trophy.png") ? GD.Load<Texture2D>("res://Assets/Icons/trophy.png") : null;

        var bg = new ColorRect { Color = new Color("#101a2b") };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (string side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 20);
        AddChild(margin);

        column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        HighScores.Changed += Rebuild;
        TreeExiting += () => HighScores.Changed -= Rebuild;
        Rebuild();
    }

    void Rebuild()
    {
        if (column == null) return;
        foreach (Node child in column.GetChildren()) child.QueueFree();

        column.AddChild(Text("HIGH SCORES", 46, Gold, HorizontalAlignment.Center));
        column.AddChild(Text("Score = how far you got (steps)", 20, new Color(1, 1, 1, 0.75f), HorizontalAlignment.Center));

        var style = new StyleBoxFlat { BgColor = new Color(0.1f, 0.14f, 0.2f, 1f), BorderColor = new Color("#3a4a5c") };
        style.SetBorderWidthAll(4);
        style.SetCornerRadiusAll(16);
        style.SetContentMarginAll(18);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", style);
        column.AddChild(panel);

        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 4);
        panel.AddChild(grid);

        grid.AddChild(Cell("#", 40, HorizontalAlignment.Center, Dim, 18));
        grid.AddChild(Cell("NAME", 190, HorizontalAlignment.Left, Dim, 18));
        grid.AddChild(Cell("SCORE", 90, HorizontalAlignment.Right, Dim, 18));
        grid.AddChild(Cell("PLACE", 150, HorizontalAlignment.Left, Dim, 18));

        var top = HighScores.Top();
        long highlight = HighScores.LastAddedId;
        for (int i = 0; i < HighScores.ShownCount; i++)
        {
            if (i < top.Count)
            {
                var e = top[i];
                bool mine = e.Id == highlight;
                Color rank = i == 0 ? Gold : i == 1 ? Silver : i == 2 ? Bronze : Colors.White;
                Color main = mine ? Gold : Colors.White;

                grid.AddChild(Cell((i + 1).ToString(), 40, HorizontalAlignment.Center, rank));
                grid.AddChild(NameCell(e, main));
                grid.AddChild(Cell(e.Score.ToString(), 90, HorizontalAlignment.Right, main));
                grid.AddChild(Cell(e.Place, 150, HorizontalAlignment.Left, mine ? Gold : new Color("#b0bec5"), 20));
            }
            else
            {
                grid.AddChild(Cell((i + 1).ToString(), 40, HorizontalAlignment.Center, Dim));
                grid.AddChild(Cell("- - -", 190, HorizontalAlignment.Left, Dim));
                grid.AddChild(Cell("", 90, HorizontalAlignment.Right, Dim));
                grid.AddChild(Cell("", 150, HorizontalAlignment.Left, Dim));
            }
        }

        // legend + who is playing
        var legend = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        legend.AddThemeConstantOverride("separation", 8);
        if (trophy != null) legend.AddChild(TrophyIcon(30));
        legend.AddChild(Text($"= reached {HighScores.TrophyScore} steps", 18, Gold, HorizontalAlignment.Center));
        column.AddChild(legend);

        string playing = HighScores.PlayerName.Length > 0 ? HighScores.PlayerName : "-";
        column.AddChild(Text($"Now playing: {playing}", 26, new Color("#80deea"), HorizontalAlignment.Center));
    }

    Control NameCell(ScoreEntry e, Color color)
    {
        var box = new HBoxContainer { CustomMinimumSize = new Vector2(190, 0) };
        box.AddThemeConstantOverride("separation", 6);
        if (e.Trophy && trophy != null) box.AddChild(TrophyIcon(26));
        var name = new Label { Text = e.Name };
        name.AddThemeFontSizeOverride("font_size", 26);
        name.AddThemeColorOverride("font_color", color);
        box.AddChild(name);
        return box;
    }

    TextureRect TrophyIcon(int size) => new TextureRect
    {
        Texture = trophy,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        CustomMinimumSize = new Vector2(size, size)
    };

    static Label Text(string text, int size, Color color, HorizontalAlignment align)
    {
        var label = new Label { Text = text, HorizontalAlignment = align };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    static Label Cell(string text, int width, HorizontalAlignment align, Color color, int size = 26)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, CustomMinimumSize = new Vector2(width, 0) };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }
}
