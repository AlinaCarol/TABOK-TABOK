using Godot;

namespace CrossyRoadBase;

/// <summary>
/// Start screen: type your name, pick the boy, the girl or the chicken, then press PLAY.
/// Every run you play is saved to the high score board under this name.
/// </summary>
public partial class Select : Node
{
	static readonly string[] Labels = { "BOY", "GIRL", "CHICKEN" };
	static readonly string[] Images =
	{
		"res://Assets/Drafts/boy_draft.png",
		"res://Assets/Drafts/girl_draft.png",
        "res://Assets/Drafts/chicken_draft.png"
	};

	int highlighted;                                   // index into PlayerCharacter
	LineEdit nameInput;
	readonly StyleBoxFlat[] cardStyles = new StyleBoxFlat[3];

	public override void _Ready()
	{
		highlighted = (int)Player.Character;

		var layer = new CanvasLayer();
		AddChild(layer);

		var bg = new ColorRect { Color = new Color("#101a2b") };
		bg.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(bg);

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(center);

		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 10);
		center.AddChild(column);

		var title = new Label { Text = "CROSSY CEBU", HorizontalAlignment = HorizontalAlignment.Center };
		title.AddThemeFontSizeOverride("font_size", 54);
		column.AddChild(title);

		// name entry
		var nameRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		nameRow.AddThemeConstantOverride("separation", 12);
		column.AddChild(nameRow);

		var nameLabel = new Label { Text = "Your name:", VerticalAlignment = VerticalAlignment.Center };
		nameLabel.AddThemeFontSizeOverride("font_size", 26);
		nameLabel.AddThemeColorOverride("font_color", new Color("#ffe082"));
		nameRow.AddChild(nameLabel);

		nameInput = new LineEdit
		{
			Text = HighScores.PlayerName,
			PlaceholderText = "Enter your name",
			MaxLength = 12,
			CustomMinimumSize = new Vector2(300, 46)
		};
		nameInput.AddThemeFontSizeOverride("font_size", 26);
		nameInput.TextSubmitted += _ => Play();           // Enter in the name box starts the game
		nameRow.AddChild(nameInput);

		// the three players
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 28);
		column.AddChild(row);
		for (int i = 0; i < 3; i++)
			row.AddChild(MakeCard(i));

		// play + high scores
		var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		bottom.AddThemeConstantOverride("separation", 24);
		column.AddChild(bottom);

		var play = new Button { Text = "PLAY", CustomMinimumSize = new Vector2(240, 56), FocusMode = Control.FocusModeEnum.None };
		play.AddThemeFontSizeOverride("font_size", 30);
		play.Pressed += Play;
		bottom.AddChild(play);

		var scores = new Button { Text = "HIGH SCORES", CustomMinimumSize = new Vector2(240, 56), FocusMode = Control.FocusModeEnum.None };
		scores.AddThemeFontSizeOverride("font_size", 26);
		scores.Pressed += OpenScores;
		bottom.AddChild(scores);

		var top = HighScores.Top(1);
		if (top.Count > 0)
		{
			var champ = new Label
			{
				Text = $"Top score: {top[0].Name}  -  {top[0].Score}",
				HorizontalAlignment = HorizontalAlignment.Center
			};
			champ.AddThemeFontSizeOverride("font_size", 22);
			champ.AddThemeColorOverride("font_color", new Color("#ffd54f"));
			column.AddChild(champ);
		}

		var hint = new Label
		{
			Text = "Type your name, click a player (or press F1 / F2 / F3), then PLAY or Enter",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		hint.AddThemeFontSizeOverride("font_size", 18);
		hint.Modulate = new Color(1, 1, 1, 0.7f);
		column.AddChild(hint);

		Refresh();
		nameInput.CallDeferred("grab_focus");
	}

	Control MakeCard(int index)
	{
		var style = new StyleBoxFlat { BgColor = new Color(0.1f, 0.14f, 0.2f, 1f) };
		style.SetBorderWidthAll(5);
		style.SetCornerRadiusAll(16);
		style.SetContentMarginAll(12);
		cardStyles[index] = style;

		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel", style);
		card.GuiInput += e =>                                  // click a card to pick it, double-click to play
		{
			if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mb)
			{
				highlighted = index;
				Refresh();
				if (mb.DoubleClick) Play();
			}
		};

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 8);
		card.AddChild(box);

		Texture2D tex = ResourceLoader.Exists(Images[index]) ? GD.Load<Texture2D>(Images[index]) : null;
		box.AddChild(new TextureRect
		{
			Texture = tex,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			CustomMinimumSize = new Vector2(220, 220),
			MouseFilter = Control.MouseFilterEnum.Ignore
		});

		var button = new Button { Text = Labels[index], CustomMinimumSize = new Vector2(0, 46), FocusMode = Control.FocusModeEnum.None };
		button.AddThemeFontSizeOverride("font_size", 24);
		button.Pressed += () => { highlighted = index; Refresh(); };
		box.AddChild(button);

		return card;
	}

	void Refresh()
	{
		for (int i = 0; i < cardStyles.Length; i++)
			cardStyles[i].BorderColor = i == highlighted ? new Color("#ffd54f") : new Color("#3a4a5c");
	}

	void Play()
	{
		string name = nameInput.Text.Trim();
		HighScores.PlayerName = name.Length > 0 ? name : "Player";
		Player.Character = (PlayerCharacter)highlighted;
		GetTree().ChangeSceneToFile("res://Main.tscn");
	}

	void OpenScores()
	{
		HighScores.PlayerName = nameInput.Text.Trim();       // keep what was typed
		GetTree().ChangeSceneToFile("res://ScoreBoard.tscn");
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (e is not InputEventKey { Pressed: true, Echo: false } k) return;

		// letters and arrows belong to the name box while it has focus, so use F-keys for the shortcuts
		switch (k.Keycode)
		{
			case Key.F1: highlighted = 0; Refresh(); break;
			case Key.F2: highlighted = 1; Refresh(); break;
			case Key.F3: highlighted = 2; Refresh(); break;
			case Key.Left: highlighted = Mathf.Max(0, highlighted - 1); Refresh(); break;
			case Key.Right: highlighted = Mathf.Min(2, highlighted + 1); Refresh(); break;
			case Key.Enter: Play(); break;
		}
	}
}
