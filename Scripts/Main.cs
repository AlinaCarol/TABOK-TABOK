using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CrossyRoadBase;

public partial class Main : Node3D
{
	const float EagleWarnTime = 5f; // seconds without progress before the eagle appears
	const float DogDetectionRadius = 6f;
	const float DogRepathInterval = 0.3f;
	const float DogWanderSpeed = 0.7f;

	sealed class EventNpc
	{
		public Node3D Node;
		public Lane Lane;
		public int[] Cells;
		public float TimeLeft;
	}

	static int best;

	readonly Dictionary<int, Lane> lanes = new();
	readonly Random rng = new();
	readonly List<Pedestrian> pedestrians = new();
	readonly List<TahoMan> tahoMen = new();
	readonly List<EventNpc> eventNpcs = new();
	readonly List<int> lanesToCull = new();

	// landmarks you can walk into
	sealed class DoorInfo { public string Key; public InteriorTheme Theme; }
	readonly Dictionary<int, DoorInfo> doors = new();      // landmark center row -> its door
	readonly HashSet<int> clearedDoors = new();             // doors whose far exit you already reached (the bonus is once each)
	Interior interior;
	int doorRow;
	const int InteriorBonus = 10;

	// score = how far you got (steps) + bonus from walking through landmarks
	int bonus;
	int Score => maxRow + bonus;
	bool InInterior => interior != null;
	bool trophyAwarded;
	PanelContainer trophyPopup;
	TextureRect trophyIcon;

	Player player;
	Eagle eagle;
	Camera3D camera;
	Label scoreLabel, warnLabel, deathTitle, deathScore;
	Label snackLabel, talkPrompt, toastLabel;
	TahoMan talkTarget;
	int talkPromptMode, talkPromptRow = int.MinValue;
	Tween toastTween;
	int snacks;
	Label streetEventLabel;
	Control deathBox;
	Label scoreSavedLabel;
	Vector3 camFocus = new(0, 0, -2);
	int nextRow = -4, maxRow, riverStreak, roadRunLength, safePathX;
	float idle;
	int nextLandmarkRow = 6, landmarkEnd = -1, accidentBackup;
	static readonly int[] StreetEventIds = { 0, 2, 3, 4, 5, 6 };   // event 1 (brownout) was removed for night time
	float streetEventTimer = 10f, dialogueTimer = 5f, streetMessageTime, tanodWatchTime;
	float chaserTime, chaserSpeed, inputDistractTime;
	float beepCooldown, sirenCooldown, crowdCooldown;
	Node3D chaser;
	bool chaserIsDog;
	readonly List<Vector2I> dogPath = new();
	Vector2I dogHomeCell, dogWanderTarget, dogPlannedTarget;
	int dogPathIndex;
	float dogRepathTimer, dogWanderTimer;
	bool dogWasChasing;
	readonly List<string> landmarkBag = new();
	readonly List<(Node3D Node, int Row)> landmarks = new();

	public override void _Ready()
	{
		GameAudio.Ensure(GetTree());
		GetViewport().Msaa3D = Viewport.Msaa.Msaa4X; // smooths thin stripes so they stop shimmering
		City.Current = City.PickNext(rng);           // a new place in Cebu every run
		TimeOfDay.PickNext(rng);                    // day or night, random every run
		GameAudio.PlayStreetMusicForCity(City.Current.Name);
		best = Math.Max(best, HighScores.Best());   // the saved leaderboard counts too
		ScoreWindow.Ensure(GetTree());              // the scoreboard opens in its own window next to the game
		BuildEnvironment();
		GenerateTo(20);

		player = new Player();
		AddChild(player);
		if (TimeOfDay.Night)
			player.AddChild(new OmniLight3D                                    // a little light so you can see yourself at night
			{
				LightColor = new Color("#fff1d0"),
				LightEnergy = 1.1f,
				OmniRange = 4.5f,
				ShadowEnabled = false,
				Position = new Vector3(0, 1.4f, 0)
			});

		eagle = new Eagle();
		AddChild(eagle);
		eagle.Grabbed += () => Die("The Philippine Eagle\ngot you!", squash: false, byEagle: true);

		BuildHud();
		UpdateHud();
		PlaceCamera();
	}

	// ---------- setup ----------

	void BuildEnvironment()
	{
		// Day or night, picked at random for every run.
		// Night: deep blue sky, soft moon with no shadows (no shimmer), and the lamps, headlights, windows and signs glow.
		// Day: bright sky and a sun with one steady shadow map.
		Color sky = City.Current.Sky;
		bool night = TimeOfDay.Night;

		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = night ? new Color(sky.R * 0.07f, sky.G * 0.10f, sky.B * 0.2f) : sky,
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = night ? new Color("#6f86c8") : Colors.White,
			AmbientLightEnergy = 0.55f,
			GlowEnabled = true,
			GlowIntensity = night ? 0.9f : 0.7f,
			GlowBloom = night ? 0.08f : 0.05f,
			GlowHdrThreshold = night ? 1.1f : 1.6f
		};
		AddChild(new WorldEnvironment { Environment = env });

		var sun = new DirectionalLight3D { RotationDegrees = new Vector3(-55, 35, 0) };
		if (night)
		{
			sun.LightColor = new Color("#9db4ff");
			sun.LightEnergy = 0.5f;
			sun.ShadowEnabled = false;
		}
		else
		{
			sun.ShadowEnabled = true;
			sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal;   // one shadow map, so shadows don't shimmer
			sun.DirectionalShadowMaxDistance = 70f;
		}
		AddChild(sun);

		camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 13, Far = 120 };
		AddChild(camera);
	}

	void BuildHud()
	{
		var layer = new CanvasLayer();
		AddChild(layer);

		scoreLabel = new Label { Position = new Vector2(20, 12) };
		scoreLabel.AddThemeFontSizeOverride("font_size", 32);
		layer.AddChild(scoreLabel);

		// snack counter, "press E" prompt and pop-up messages
		snackLabel = new Label();
		snackLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
		snackLabel.OffsetLeft = 20;
		snackLabel.OffsetTop = -56;
		snackLabel.OffsetRight = 360;
		snackLabel.OffsetBottom = -16;
		snackLabel.AddThemeFontSizeOverride("font_size", 26);
		layer.AddChild(snackLabel);

		talkPrompt = new Label { Visible = false, HorizontalAlignment = HorizontalAlignment.Center };
		talkPrompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
		talkPrompt.OffsetTop = -110;
		talkPrompt.OffsetBottom = -70;
		talkPrompt.AddThemeFontSizeOverride("font_size", 30);
		talkPrompt.AddThemeColorOverride("font_color", new Color("#fff176"));
		talkPrompt.AddThemeColorOverride("font_outline_color", Colors.Black);
		talkPrompt.AddThemeConstantOverride("outline_size", 8);
		layer.AddChild(talkPrompt);

		toastLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color(1, 1, 1, 0) };
		toastLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
		toastLabel.OffsetTop = -190;
		toastLabel.OffsetBottom = -140;
		toastLabel.AddThemeFontSizeOverride("font_size", 34);
		toastLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
		toastLabel.AddThemeConstantOverride("outline_size", 8);
		layer.AddChild(toastLabel);

		// trophy for reaching 1000 steps
		var trophyTexture = ResourceLoader.Exists("res://Assets/Icons/trophy.png") ? GD.Load<Texture2D>("res://Assets/Icons/trophy.png") : null;

		trophyIcon = new TextureRect
		{
			Texture = trophyTexture,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			CustomMinimumSize = new Vector2(44, 44),
			Position = new Vector2(20, 58),
			Visible = false
		};
		layer.AddChild(trophyIcon);

		var popupStyle = new StyleBoxFlat { BgColor = new Color(0.1f, 0.14f, 0.2f, 0.95f), BorderColor = new Color("#ffd54f") };
		popupStyle.SetBorderWidthAll(4);
		popupStyle.SetCornerRadiusAll(16);
		popupStyle.SetContentMarginAll(16);

		trophyPopup = new PanelContainer { Visible = false };
		trophyPopup.AddThemeStyleboxOverride("panel", popupStyle);
		var popupRow = new HBoxContainer();
		popupRow.AddThemeConstantOverride("separation", 16);
		trophyPopup.AddChild(popupRow);
		popupRow.AddChild(new TextureRect
		{
			Texture = trophyTexture,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			CustomMinimumSize = new Vector2(110, 110)
		});
		var popupText = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		var popupTitle = new Label { Text = "TROPHY UNLOCKED!" };
		popupTitle.AddThemeFontSizeOverride("font_size", 36);
		popupTitle.AddThemeColorOverride("font_color", new Color("#ffd54f"));
		popupText.AddChild(popupTitle);
		var popupSub = new Label { Text = $"{HighScores.TrophyScore} steps - Mabuhay!" };
		popupSub.AddThemeFontSizeOverride("font_size", 24);
		popupText.AddChild(popupSub);
		popupRow.AddChild(popupText);

		var popupHolder = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		popupHolder.SetAnchorsPreset(Control.LayoutPreset.TopWide);
		popupHolder.OffsetTop = 90;
		popupHolder.OffsetBottom = 240;
		popupHolder.AddChild(trophyPopup);
		layer.AddChild(popupHolder);

		// which place are we in?
		var cityLabel = new Label { Text = $"{City.Current.Name}  -  {TimeOfDay.Name}", HorizontalAlignment = HorizontalAlignment.Right };
		cityLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
		cityLabel.OffsetTop = 12;
		cityLabel.OffsetBottom = 52;
		cityLabel.OffsetRight = -20;
		cityLabel.AddThemeFontSizeOverride("font_size", 28);
		layer.AddChild(cityLabel);

		var banner = new Label
		{
			Text = $"WELCOME TO {City.Current.Name.ToUpper()}!\n{City.Current.Tagline}  ({TimeOfDay.Name})",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		banner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
		banner.OffsetTop = 120;
		banner.OffsetBottom = 240;
		banner.AddThemeFontSizeOverride("font_size", 40);
		banner.AddThemeColorOverride("font_color", Colors.White);
		banner.AddThemeColorOverride("font_outline_color", Colors.Black);
		banner.AddThemeConstantOverride("outline_size", 10);
		layer.AddChild(banner);

		var fade = CreateTween();
		fade.TweenInterval(3.0);
		fade.TweenProperty(banner, "modulate:a", 0f, 1.0f);

		// warning shown while the eagle is on its way
		warnLabel = new Label
		{
			Text = "Keep moving forward! The Philippine Eagle is coming!",
			HorizontalAlignment = HorizontalAlignment.Center,
			Visible = false
		};
		warnLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
		warnLabel.OffsetTop = 60;
		warnLabel.OffsetBottom = 110;
		warnLabel.AddThemeFontSizeOverride("font_size", 30);
		warnLabel.AddThemeColorOverride("font_color", new Color("#ff5a4d"));
		warnLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
		warnLabel.AddThemeConstantOverride("outline_size", 8);
		layer.AddChild(warnLabel);

		streetEventLabel = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			Visible = false
		};
		streetEventLabel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
		streetEventLabel.OffsetTop = 160;
		streetEventLabel.OffsetBottom = 220;
		streetEventLabel.AddThemeFontSizeOverride("font_size", 32);
		streetEventLabel.AddThemeColorOverride("font_color", new Color("#ffe082"));
		streetEventLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
		streetEventLabel.AddThemeConstantOverride("outline_size", 8);
		layer.AddChild(streetEventLabel);

		// game over box
		var center = new CenterContainer { Visible = false };
		center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		layer.AddChild(center);
		deathBox = center;

		var style = new StyleBoxFlat
		{
			BgColor = new Color(0.08f, 0.09f, 0.13f, 0.93f),
			BorderColor = Colors.White
		};
		style.SetBorderWidthAll(4);
		style.SetCornerRadiusAll(18);
		style.SetContentMarginAll(30);

		var panel = new PanelContainer { CustomMinimumSize = new Vector2(440, 0) };
		panel.AddThemeStyleboxOverride("panel", style);
		center.AddChild(panel);

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 14);
		panel.AddChild(box);

		deathTitle = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		deathTitle.AddThemeFontSizeOverride("font_size", 40);
		box.AddChild(deathTitle);

		deathScore = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		deathScore.AddThemeFontSizeOverride("font_size", 26);
		box.AddChild(deathScore);

		scoreSavedLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		scoreSavedLabel.AddThemeFontSizeOverride("font_size", 24);
		scoreSavedLabel.AddThemeColorOverride("font_color", new Color("#ffd54f"));
		box.AddChild(scoreSavedLabel);

		var retryButton = new Button
		{
			Text = "Retry",
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(0, 56)
		};
		retryButton.AddThemeFontSizeOverride("font_size", 28);
		retryButton.Pressed += RetryRun;
		box.AddChild(retryButton);

		var button = new Button
		{
			Text = "Player Select",
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(0, 52)
		};
		button.AddThemeFontSizeOverride("font_size", 26);
		button.Pressed += Restart;
		box.AddChild(button);

		var scoresButton = new Button
		{
			Text = "High Scores",
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(0, 48)
		};
		scoresButton.AddThemeFontSizeOverride("font_size", 24);
		scoresButton.Pressed += () =>
		{
			GameAudio.PlaySfx("click");
			ScoreWindow.Focus(GetTree());   // brings the scoreboard window to the front
		};
		box.AddChild(scoresButton);

		var quitButton = new Button
		{
			Text = "Quit Game",
			FocusMode = Control.FocusModeEnum.None,
			CustomMinimumSize = new Vector2(0, 48)
		};
		quitButton.AddThemeFontSizeOverride("font_size", 24);
		quitButton.Pressed += QuitGame;
		box.AddChild(quitButton);

		var hint = new Label { Text = "Enter/Space: retry   -   R/C: player select   -   Esc: quit", HorizontalAlignment = HorizontalAlignment.Center };
		hint.AddThemeFontSizeOverride("font_size", 18);
		hint.Modulate = new Color(1, 1, 1, 0.6f);
		box.AddChild(hint);
	}

	void UpdateHud()
	{
		best = Math.Max(best, Score);
		scoreLabel.Text = $"Score: {Score}    Best: {best}";
		snackLabel.Text = $"{City.Current.ItemName}: {snacks}";
		CheckTrophy();
	}

	public static void ResetBest()
	{
		best = 0;
	}

	void RetryRun()
	{
		GameAudio.PlaySfx("confirm");
		GetTree().ChangeSceneToFile("res://Main.tscn");
	}

	void Restart()
	{
		GameAudio.PlaySfx("click");
		GetTree().ChangeSceneToFile("res://Select.tscn");
	}

	void QuitGame()
	{
		GameAudio.PlaySfx("click");
		GetTree().Quit();
	}

	// ---------- world generation ----------

	void GenerateTo(int targetRow)
	{
		while (nextRow <= targetRow)
		{
			int row = nextRow;

			// every so often, reserve five rows on the right side for a Cebu landmark
			if (row >= 6 && row >= nextLandmarkRow && row > landmarkEnd)
			{
				landmarkEnd = row + 4;
				nextLandmarkRow = row + 5 + rng.Next(8, 18);
				SpawnLandmark(row + 2);
			}
			bool inLandmarkZone = row <= landmarkEnd;

			var type = PickType(row);
			if (inLandmarkZone) { type = LaneType.Grass; riverStreak = 0; } // sidewalk plaza in front of every landmark: no traffic runs through it
			bool clear = type == LaneType.Grass && row >= 4 && rng.NextDouble() < 0.10;               // some sidewalks are the taho man's street

			// roads: normal traffic, a jam, or an accident (jams back up behind accidents)
			var mode = RoadMode.Flow;
			if (type == LaneType.Road)
			{
				double m = rng.NextDouble();
				if (accidentBackup > 0 && m < 0.85) { mode = RoadMode.Jam; accidentBackup--; }
				else if (m < City.Current.AccidentChance) { mode = RoadMode.Accident; accidentBackup = rng.Next(1, 3); }
				else if (m < City.Current.AccidentChance + City.Current.JamChance) mode = RoadMode.Jam;
			}

			// keep jam gaps passable: the row after a jam must leave the gap open, and jam rows line up
			lanes.TryGetValue(row - 1, out var prev);
			var jamGaps = prev != null && prev.Type == LaneType.Road && prev.Mode == RoadMode.Jam ? prev.JamGaps : null;
			int hint = int.MinValue;
			if (jamGaps != null) foreach (int g in jamGaps) { hint = g; break; }

			int pathHint = prev == null ? safePathX : ChooseNextPathX(prev);
			var lane = new Lane
			{
				Mode = mode,
				KeepFree = jamGaps,
				AvoidCells = prev?.Blocked,
				GapHint = hint,
				PathHint = pathHint
			};
			lane.Init(type, row, clear, inLandmarkZone);
			AddChild(lane);
			if (type == LaneType.Grass && prev?.Type == LaneType.River)
				lane.FaceWavingPeopleAwayFromWater(waterAhead: false);
			if (type == LaneType.River && prev?.Type == LaneType.Grass)
				prev.FaceWavingPeopleAwayFromWater(waterAhead: true);
			lanes[row] = lane;
			safePathX = pathHint;
			nextRow++;

			if (type == LaneType.Road)
			{
				roadRunLength++;
			}
			else
			{
				if (roadRunLength == 4)
					for (int crossingRow = row - roadRunLength; crossingRow < row; crossingRow++)
						if (lanes.TryGetValue(crossingRow, out var crossingLane))
							crossingLane.MarkPedestrianCrossing();
				roadRunLength = 0;
			}

			if (type == LaneType.Grass && row >= 3) TrySpawnPedestrians(row);
			if (clear) SpawnTaho(row);
		}
	}

	int ChooseNextPathX(Lane previous)
	{
		var candidates = new List<int>();
		int origin = Mathf.Clamp(safePathX, -Lane.MaxX, Lane.MaxX);
		for (int x = Math.Max(-Lane.MaxX, origin - 2); x <= Math.Min(Lane.MaxX, origin + 2); x++)
		{
			int direction = Math.Sign(x - origin);
			bool reachable = true;
			for (int cell = origin + direction; direction != 0 && cell != x + direction; cell += direction)
			{
				if (previous.Blocked.Contains(cell) ||
					tahoMen.Any(t => t.Row == previous.Row && Math.Abs(t.Position.X - cell) < 1.9f))
				{
					reachable = false;
					break;
				}
				if (pedestrians.Any(p => p.BlocksCell(previous.Row, cell)))
				{
					reachable = false;
					break;
				}
			}
			if (reachable) candidates.Add(x);
		}

		return candidates.Count > 0 ? candidates[rng.Next(candidates.Count)] : origin;
	}

	void SpawnTaho(int row)
	{
		var taho = new TahoMan();
		AddChild(taho);
		taho.Init(row, () => player);
		tahoMen.Add(taho);
	}

	void SpawnLandmark(int centerRow)
	{
		if (landmarkBag.Count == 0)
			landmarkBag.AddRange(City.Current.Landmarks.OrderBy(_ => rng.Next())); // shuffled so they don't repeat back to back

		string key = landmarkBag[^1];
		landmarkBag.RemoveAt(landmarkBag.Count - 1);

		var building = Landmarks.Build(key);
		building.Position = new Vector3(Lane.MaxX + 1.5f, 0, -centerRow);
		AddChild(building);
		doors[centerRow] = new DoorInfo { Key = key, Theme = Interior.ThemeFor(key) };   // hop on the gold tile, press E
		landmarks.Add((building, centerRow));
	}

	LaneType PickType(int row)
	{
		if (row <= 2) { riverStreak = 0; return LaneType.Grass; }

		var c = City.Current;
		float total = c.WGrass + c.WRoad + c.WConstruction + c.WRiver;
		float r = (float)rng.NextDouble() * total;
		var t = r < c.WGrass ? LaneType.Grass
			  : r < c.WGrass + c.WRoad ? LaneType.Road
			  : r < c.WGrass + c.WRoad + c.WConstruction ? LaneType.Construction
			  : LaneType.River;
		if (t == LaneType.River && riverStreak >= 3) t = LaneType.Grass;
		riverStreak = t == LaneType.River ? riverStreak + 1 : 0;
		return t;
	}

	/// <summary>
	/// Called for each new sidewalk. If there is a stretch of road right behind it (between this
	/// sidewalk and the previous one), maybe put pedestrians there who will cross it.
	/// </summary>
	void TrySpawnPedestrians(int highRow)
	{
		int low = highRow - 1;
		while (lanes.TryGetValue(low, out var l) && l.Type == LaneType.Road) low--;
		if (low == highRow - 1) return;                                                  // no road in between
		if (!lanes.TryGetValue(low, out var lowLane) || lowLane.Type != LaneType.Grass) return; // canal or missing
		if (rng.NextDouble() > 0.6) return;

		var highLane = lanes[highRow];
		int count = rng.Next(1, 3);
		var usedX = new HashSet<int>();
		for (int i = 0; i < count; i++)
		{
			for (int attempt = 0; attempt < 24; attempt++)
			{
				int cx = rng.Next(-6, 7);
				if (usedX.Contains(cx) || lowLane.Blocked.Contains(cx) || highLane.Blocked.Contains(cx) || !PathClear(low, highRow, cx)) continue;

				usedX.Add(cx);
				var ped = new Pedestrian();
				AddChild(ped);
				ped.Init(low, highRow, cx, rng.Next(2) == 0, r => lanes.TryGetValue(r, out var ln) ? ln : null);
				ped.GetPlayer = () => player;
				pedestrians.Add(ped);
				break;
			}
		}
	}

	bool PathClear(int low, int high, int cx)
	{
		for (int r = low + 1; r < high; r++)
			if (lanes.TryGetValue(r, out var l) && l.Blocked.Contains(cx)) return false;
		return true;
	}

	void CullLanes()
	{
		for (int i = landmarks.Count - 1; i >= 0; i--)
		{
			var lm = landmarks[i];
			if (lm.Row >= maxRow - 12) continue;
			lm.Node.QueueFree();
			doors.Remove(lm.Row);
			landmarks.RemoveAt(i);
		}
		for (int i = tahoMen.Count - 1; i >= 0; i--)
		{
			var taho = tahoMen[i];
			if (taho.Row >= maxRow - 10) continue;
			taho.QueueFree();
			tahoMen.RemoveAt(i);
		}
		for (int i = pedestrians.Count - 1; i >= 0; i--)
		{
			var ped = pedestrians[i];
			if (ped.LowRow >= maxRow - 10) continue;
			ped.QueueFree();
			pedestrians.RemoveAt(i);
		}

		lanesToCull.Clear();
		foreach (var entry in lanes)
			if (entry.Key < maxRow - 10)
				lanesToCull.Add(entry.Key);

		foreach (int row in lanesToCull)
		{
			lanes[row].QueueFree();
			lanes.Remove(row);
		}
	}

	// ---------- input ----------

	public override void _UnhandledInput(InputEvent e)
	{
		if (e is not InputEventKey { Pressed: true, Echo: false } k) return;

		if (!player.Alive)
		{
			if (k.Keycode is Key.Space or Key.Enter) RetryRun();
			else if (k.Keycode is Key.R or Key.C) Restart();
			else if (k.Keycode == Key.Escape) QuitGame();
			return;
		}

		if (k.Keycode == Key.R) { Restart(); return; } // restart any time
		if (k.Keycode == Key.C) { GetTree().ChangeSceneToFile("res://Select.tscn"); return; } // back to character select
		if (inputDistractTime > 0f) return;

		switch (k.Keycode)
		{
			case Key.W: case Key.Up:    TryMove(0, 1); break;
			case Key.S: case Key.Down:  TryMove(0, -1); break;
			case Key.A: case Key.Left:  TryMove(-1, 0); break;
			case Key.D: case Key.Right: TryMove(1, 0); break;
			case Key.E: if (!TryEnterDoor()) TryTalk(); break;
		}
	}

	void TryMove(int dx, int dr)
	{
		if (!player.Alive || player.Hopping) return;
		if (InInterior) { TryMoveInterior(dx, dr); return; }

		int newRow = player.Row + dr;
		int newX = Mathf.RoundToInt(player.Position.X) + dx;

		if (Math.Abs(newX) > Lane.MaxX && !(newX == Lane.MaxX + 1 && doors.ContainsKey(newRow))) return;   // the door tile sits just past the edge
		if (newRow < maxRow - 4) return;                       // can't retreat too far
		if (!lanes.TryGetValue(newRow, out var lane)) return;
		if (lane.Blocked.Contains(newX)) return;               // person / sign / bin / hut
		foreach (var taho in tahoMen)                          // the taho man is solid too
			if (taho.Row == newRow && Math.Abs(taho.Position.X - newX) < 1.9f) return;
		foreach (var walker in pedestrians)                    // pedestrians are solid too
			if (walker.BlocksCell(newRow, newX)) return;

		if (lane.Type == LaneType.Road)
		{
			if (tanodWatchTime > 0f && lane.HasPedestrianCrossing &&
				Math.Abs(newX - lane.CrosswalkX) > 1.5f)
			{
				if (sirenCooldown <= 0f)
				{
					sirenCooldown = 3.0f;
					GameAudio.PlaySiren();
				}
				tanodWatchTime = 0f;
				SpawnChaser(dog: false);
				SayFrom(chaser, "Barangay Tanod! Hoy, bawal tumawid diyan!", 2.5f, 1.9f);
			}
			else if (!lane.IsClear(newX, 0f, 0.35f))
			{
				if (beepCooldown <= 0f)
				{
					beepCooldown = 0.8f;
					GameAudio.PlayBeepBeep();
				}
				ShowStreetMessage("Walang preno!", 1.8f);
			}
		}

		float yaw = dr > 0 ? 0 : dr < 0 ? Mathf.Pi : dx < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2;
		player.StartHop(new Vector3(newX, 0, -newRow), yaw, newRow);
		GameAudio.PlaySfx("hop");

		if (lane.Type == LaneType.Grass && lane.HasPersonNear(newX, 1.6f))
		{
			SayFrom(player, "Tabi-tabi po!", 1.6f, player.BubbleHeight);
			if (crowdCooldown <= 0f)
			{
				crowdCooldown = 2.5f;
				GameAudio.PlayCrowd();
			}
		}

		if (newRow > maxRow)
		{
			maxRow = newRow;
			best = Math.Max(best, maxRow);
			idle = 0;
			eagle.Stop(); // moving forward scares the eagle off
			UpdateHud();
			GenerateTo(maxRow + 20);
			CullLanes();
		}
	}

	// ---------- game loop ----------

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		Lane.VisualFocusRow = Mathf.RoundToInt(-player.Position.Z);
		if (beepCooldown > 0f) beepCooldown -= dt;
		if (sirenCooldown > 0f) sirenCooldown -= dt;
		if (crowdCooldown > 0f) crowdCooldown -= dt;

		if (InInterior) { ProcessInterior(dt); return; }

		if (player.Alive)
		{
			CheckHazards(dt);
			if (player.Alive) UpdateStreetEvents(dt);
			if (player.Alive) UpdateChaser(dt);

			if (player.Alive) idle += dt;
			if (player.Alive && idle > EagleWarnTime && !eagle.Active)
			{
				GameAudio.PlaySfx("alert");
				eagle.Swoop(player.Position + new Vector3(8, 10, -12), () => player.Position + new Vector3(0, 0.5f, 0));
			}
		}

		if (eagle.Carrying) player.Position = eagle.Position + new Vector3(0, -0.7f, 0);
		warnLabel.Visible = player.Alive && eagle.Swooping;
		UpdateTalkTarget();
		UpdateStreetVisuals(dt);
		UpdateEventNpcs(dt);

		// smooth camera follow
		var focus = new Vector3(player.Position.X, 0, player.Position.Z - 2f);
		camFocus = camFocus.Lerp(focus, 1f - Mathf.Exp(-3.5f * dt));
		PlaceCamera();
	}

	void UpdateStreetEvents(float dt)
	{
		streetEventTimer -= dt;
		if (streetEventTimer <= 0f)
		{
			TriggerStreetEvent(StreetEventIds[rng.Next(StreetEventIds.Length)]);
			streetEventTimer = 18f + (float)rng.NextDouble() * 14f;
		}

		if (tanodWatchTime > 0f) tanodWatchTime -= dt;
		if (inputDistractTime > 0f) inputDistractTime -= dt;

		dialogueTimer -= dt;
		if (dialogueTimer <= 0f)
		{
			dialogueTimer = 6f + (float)rng.NextDouble() * 5f;
			foreach (int row in new[] { player.Row - 1, player.Row + 1 })
			{
				if (lanes.TryGetValue(row, out var lane) && lane.Type == LaneType.Road &&
					lane.NearbyVehicleKind(player.Position.X, 3f) == "jeepney")
				{
					SayFrom(lane.NearbyVehicleNode(player.Position.X, 3f, "jeepney"), "Libre sakay!", 1.8f, 1.5f);
					if (beepCooldown <= 0f)
					{
						beepCooldown = 1.2f;
						GameAudio.PlayBeepBeep();
					}
					break;
				}
			}
		}
	}

	void TriggerStreetEvent(int eventId)
	{
		switch (eventId)
		{
			case 0:
				SpawnEventNpcs(1, new[] { "HOY! TABI!" }, 4f);
				break;
			case 2:
				if (crowdCooldown <= 0f)
				{
					crowdCooldown = 3.0f;
					GameAudio.PlayCrowd();
				}
				StartChismis();   // the gossipers speak for themselves
				break;
			case 3:
				SpawnEventNpcs(1, new[] { "La-la-la!\nVIDEOKE NIGHT!" }, 5f);
				inputDistractTime = 0.35f;
				break;
			case 4:
				if (!SpawnEventNpcs(1, new[] { "Barangay Tanod:\nUse the marked crossing!" }, 6f)) SayNearby("Barangay Tanod: Use the marked crossing!", 3f);
				tanodWatchTime = 12f;
				break;
			case 5:
				GameAudio.PlaySfx("bark");
				ShowStreetMessage("ASONG KALYE!", 2.5f);
				SpawnChaser(dog: true);
				break;
			default:
				bool reversed = false;
				Node3D trike = null;
				foreach (var lane in lanes.Values
					.Where(l => l.Type == LaneType.Road)
					.OrderBy(l => Math.Abs(l.Row - player.Row)))
				{
					if (lane.ReverseTricycle()) { reversed = true; trike = lane.ReversedTricycle; break; }
				}
				SayFrom(trike, reversed ? "TRICYCLE SPECIAL! Walang preno!" : "TRICYCLE SPECIAL!", 2.5f, 1.5f);
				break;
		}
	}

	void ShowStreetMessage(string text, float duration) => SayNearby(text, duration);

	// ---------- speech bubbles over heads ----------

	/// <summary>Puts the line in a bubble over this speaker's head (a nearby NPC says it if there is no speaker).</summary>
	void SayFrom(Node3D speaker, string text, float seconds, float height = 1.95f)
	{
		if (speaker == null || !GodotObject.IsInstanceValid(speaker)) { SayNearby(text, seconds); return; }
		SpeechBubble.SayOn(speaker, text, seconds, height);
	}

	/// <summary>Someone you can see says it: a pedestrian or a person on the sidewalk. If nobody is around, you say it.</summary>
	void SayNearby(string text, float seconds)
	{
		var candidates = new List<Node3D>();

		void Consider(Node3D n)
		{
			if (n == null || !GodotObject.IsInstanceValid(n) || !n.IsInsideTree()) return;
			Vector3 d = n.GlobalPosition - player.GlobalPosition;
			if (Math.Abs(d.X) <= 9f && d.Z <= 3f && d.Z >= -12f) candidates.Add(n);
		}

		foreach (var ped in pedestrians) Consider(ped);
		foreach (var lane in lanes.Values)
			if (lane.Type == LaneType.Grass && Math.Abs(lane.Row - player.Row) <= 7)
				foreach (var person in lane.PersonNodes) Consider(person);

		if (candidates.Count > 0) SpeechBubble.SayOn(candidates[rng.Next(candidates.Count)], text, seconds);
		else SpeechBubble.SayOn(player, text, seconds, player.BubbleHeight);
	}

	void UpdateStreetVisuals(float dt)
	{
		if (streetMessageTime > 0f)
		{
			streetMessageTime -= dt;
			streetEventLabel.Visible = streetMessageTime > 0f;
		}
	}

	bool SpawnEventNpcs(int count, string[] dialogue, float lifetime)
	{
		foreach (var lane in lanes.Values
			.Where(l => l.Type == LaneType.Grass && l.Row >= maxRow && l.Row <= maxRow + 10)
			.OrderBy(l => Math.Abs(l.Row - (maxRow + 3))))
		{
			for (int x = -7; x <= 7 - count + 1; x++)
			{
				bool available = true;
				for (int i = 0; i < count; i++)
				{
					if (lane.PathHint == x + i || lane.Blocked.Contains(x + i) ||
						tahoMen.Any(t => t.Row == lane.Row && Math.Abs(t.Position.X - (x + i)) < 1.5f))
					{
						available = false;
						break;
					}
				}
				if (!available) continue;

				var cells = new int[count];
				for (int i = 0; i < count; i++)
				{
					cells[i] = x + i;
					lane.Blocked.Add(cells[i]);
					var npc = BuildEventNpc(dialogue[i % dialogue.Length], i == 0
						? new Color("#e67e22")
						: new Color("#2196f3"));
					npc.Position = new Vector3(x + i, 0, -lane.Row);
					npc.RotationDegrees = new Vector3(0, i == 0 ? 35 : -35, 0);
					AddChild(npc);
					eventNpcs.Add(new EventNpc { Node = npc, Lane = lane, Cells = new[] { x + i }, TimeLeft = lifetime });
				}
				return true;
			}
		}
		return false;
	}

	bool StartChismis()
	{
		var candidates = pedestrians.Where(p => p.CanGossip && Math.Abs(p.Row - player.Row) <= 8).ToList();
		Pedestrian first = null, second = null;
		float closest = 5.5f;
		foreach (var a in candidates)
		{
			foreach (var b in candidates)
			{
				if (a == b || a.Row != b.Row) continue;
				float distance = Math.Abs(a.WorldX - b.WorldX);
				if (distance < 1.5f || distance >= closest) continue;
				first = a;
				second = b;
				closest = distance;
			}
		}
		if (first == null || second == null) return false;

		float middle = (first.WorldX + second.WorldX) * 0.5f;
		first.StartGossip(middle - 0.3f, "Saan ka pupunta?", 5.5f);
		second.StartGossip(middle + 0.3f, "Pre, ingat!", 5.5f);
		return true;
	}

	static Node3D BuildEventNpc(string dialogue, Color shirt)
	{
		var npc = new Node3D();
		npc.AddChild(Util.Box(new Vector3(0.42f, 0.48f, 0.28f), shirt, new Vector3(0, 0.62f, 0)));
		npc.AddChild(Util.Box(new Vector3(0.28f, 0.28f, 0.28f), new Color("#c68642"), new Vector3(0, 1.02f, 0)));
		npc.AddChild(Util.Box(new Vector3(0.34f, 0.09f, 0.34f), new Color("#2b1d14"), new Vector3(0, 1.2f, 0)));
		npc.AddChild(Util.Box(new Vector3(0.14f, 0.34f, 0.16f), new Color("#34495e"), new Vector3(-0.11f, 0.19f, 0)));
		npc.AddChild(Util.Box(new Vector3(0.14f, 0.34f, 0.16f), new Color("#34495e"), new Vector3(0.11f, 0.19f, 0)));
		SpeechBubble.SayOn(npc, dialogue, 999f, 1.7f);   // a speech bubble over their head while they stand there
		return npc;
	}

	void UpdateEventNpcs(float dt)
	{
		for (int i = eventNpcs.Count - 1; i >= 0; i--)
		{
			var npc = eventNpcs[i];
			npc.TimeLeft -= dt;
			if (npc.TimeLeft > 0f) continue;
			if (GodotObject.IsInstanceValid(npc.Node)) npc.Node.QueueFree();
			if (GodotObject.IsInstanceValid(npc.Lane))
				foreach (int cell in npc.Cells) npc.Lane.Blocked.Remove(cell);
			eventNpcs.RemoveAt(i);
		}
	}

	void SpawnChaser(bool dog)
	{
		if (chaser != null) return;
		chaserIsDog = dog;
		chaserSpeed = dog ? 2.7f : 3.4f;
		chaserTime = dog ? 9f : 8f;
		chaser = BuildChaser(dog);
		chaser.Position = player.Position + (dog ? new Vector3(-5f, 0, 1f) : new Vector3(5f, 0, 3f));
		if (dog)
		{
			Vector3 desired = chaser.Position;
			if (FindNearestDogCell(desired, 5) is Vector2I spawnCell)
				chaser.Position = DogWorldPosition(spawnCell);
			dogHomeCell = DogCell(chaser.Position);
			dogWanderTarget = dogHomeCell;
			dogPlannedTarget = dogHomeCell;
			dogPath.Clear();
			dogPathIndex = 0;
			dogRepathTimer = 0f;
			dogWanderTimer = 0f;
			dogWasChasing = false;
		}
		AddChild(chaser);
	}

	static Node3D BuildChaser(bool dog)
	{
		var actor = new Node3D();
		if (dog)
		{
			Color fur = new("#9b5b2b");
			actor.AddChild(Util.Box(new Vector3(0.65f, 0.38f, 0.34f), fur, new Vector3(0, 0.48f, 0)));
			actor.AddChild(Util.Box(new Vector3(0.28f, 0.3f, 0.3f), fur, new Vector3(0.38f, 0.58f, -0.02f)));
			actor.AddChild(Util.Box(new Vector3(0.2f, 0.12f, 0.2f), new Color("#d7a26e"), new Vector3(0.57f, 0.48f, -0.08f)));
			foreach (float x in new[] { -0.22f, 0.22f })
				foreach (float z in new[] { -0.11f, 0.11f })
					actor.AddChild(Util.Box(new Vector3(0.12f, 0.28f, 0.12f), fur, new Vector3(x, 0.18f, z)));
			actor.AddChild(Util.Box(new Vector3(0.1f, 0.35f, 0.1f), fur, new Vector3(-0.36f, 0.65f, 0.02f)));
		}
		else
		{
			actor.AddChild(Util.Box(new Vector3(0.46f, 0.55f, 0.3f), new Color("#315b36"), new Vector3(0, 0.66f, 0)));
			actor.AddChild(Util.Box(new Vector3(0.29f, 0.3f, 0.29f), new Color("#c68642"), new Vector3(0, 1.1f, 0)));
			actor.AddChild(Util.Box(new Vector3(0.38f, 0.08f, 0.38f), new Color("#1c2b1f"), new Vector3(0, 1.29f, 0)));
			actor.AddChild(Util.Box(new Vector3(0.12f, 0.38f, 0.12f), new Color("#315b36"), new Vector3(0.29f, 0.68f, 0)));
			actor.AddChild(Util.Box(new Vector3(0.08f, 0.24f, 0.08f), new Color("#8d6e63"), new Vector3(0.36f, 0.46f, -0.12f)));
			actor.AddChild(Util.Box(new Vector3(0.12f, 0.38f, 0.14f), new Color("#263238"), new Vector3(-0.12f, 0.2f, 0)));
			actor.AddChild(Util.Box(new Vector3(0.12f, 0.38f, 0.14f), new Color("#263238"), new Vector3(0.12f, 0.2f, 0)));
		}
		return actor;
	}

	void UpdateChaser(float dt)
	{
		if (chaser == null) return;
		if (chaserIsDog)
		{
			UpdateDogChaser(dt);
			return;
		}

		chaserTime -= dt;
		var direction = player.Position - chaser.Position;
		direction.Y = 0;
		float distance = direction.Length();
		if (distance < 0.8f)
		{
			Die(chaserIsDog ? "The stray dog caught you!" : "The Barangay Tanod caught you!", squash: true);
			return;
		}
		if (chaserTime <= 0f)
		{
			chaser.QueueFree();
			chaser = null;
			return;
		}
		chaser.Position += direction / distance * chaserSpeed * dt;
	}

	void UpdateDogChaser(float dt)
	{
		chaserTime -= dt;
		var direction = player.Position - chaser.Position;
		direction.Y = 0;
		float distance = direction.Length();
		if (distance < 0.8f)
		{
			Die("The stray dog caught you!", squash: true);
			return;
		}
		if (chaserTime <= 0f)
		{
			chaser.QueueFree();
			chaser = null;
			dogPath.Clear();
			return;
		}

		bool chasing = distance <= DogDetectionRadius;
		if (chasing != dogWasChasing)
		{
			dogWasChasing = chasing;
			dogPath.Clear();
			dogRepathTimer = 0f;
			if (!chasing) dogWanderTimer = 0f;
		}

		if (chasing)
		{
			Vector2I target = DogCell(player.Position);
			if (target != dogPlannedTarget) dogRepathTimer = 0f;
			dogRepathTimer -= dt;
			bool atCellCenter = chaser.Position.DistanceTo(DogWorldPosition(DogCell(chaser.Position))) <= 0.05f;
			if (dogRepathTimer <= 0f && (dogPath.Count == 0 || atCellCenter))
			{
				SetDogPath(target);
				dogRepathTimer = DogRepathInterval;
			}
			MoveDogAlongPath(dt, chaserSpeed);
			return;
		}

		dogWanderTimer -= dt;
		if (dogWanderTimer <= 0f) ChooseDogWanderTarget();
		dogRepathTimer -= dt;
		if (dogRepathTimer <= 0f && dogPath.Count == 0)
		{
			SetDogPath(dogWanderTarget);
			dogRepathTimer = 0.65f;
		}
		MoveDogAlongPath(dt, DogWanderSpeed);
	}

	void ChooseDogWanderTarget()
	{
		var candidates = new List<Vector2I>();
		for (int rowOffset = -2; rowOffset <= 2; rowOffset++)
		{
			for (int xOffset = -2; xOffset <= 2; xOffset++)
			{
				if (Math.Abs(xOffset) + Math.Abs(rowOffset) > 2) continue;
				var cell = new Vector2I(dogHomeCell.X + xOffset, dogHomeCell.Y + rowOffset);
				if (CanDogOccupy(cell) && cell != DogCell(chaser.Position)) candidates.Add(cell);
			}
		}

		dogWanderTarget = candidates.Count > 0
			? candidates[rng.Next(candidates.Count)]
			: DogCell(chaser.Position);
		dogWanderTimer = 2.5f + (float)rng.NextDouble() * 2.5f;
		dogRepathTimer = 0f;
	}

	void SetDogPath(Vector2I target)
	{
		Vector2I start = DogCell(chaser.Position);
		dogPath.Clear();
		dogPath.AddRange(FindDogPath(start, target));
		dogPathIndex = dogPath.Count > 1 &&
			chaser.Position.DistanceTo(DogWorldPosition(start)) > 0.05f ? 0 : 1;
		dogPlannedTarget = target;
	}

	void MoveDogAlongPath(float dt, float movementSpeed)
	{
		if (dogPathIndex < 0 || dogPathIndex >= dogPath.Count) return;

		Vector3 destination = DogWorldPosition(dogPath[dogPathIndex]);
		Vector3 direction = destination - chaser.Position;
		direction.Y = 0;
		float distance = direction.Length();
		if (distance <= 0.05f)
		{
			chaser.Position = destination;
			if (dogPathIndex == 0 && dogPath.Count > 1)
				dogPathIndex = 1;
			else if (dogPathIndex > 0)
			{
				dogPath.RemoveAt(0);
				dogPathIndex = dogPath.Count > 1 ? 1 : dogPath.Count;
			}
			return;
		}

		direction /= distance;
		Vector3 next = chaser.Position + direction * Math.Min(distance, movementSpeed * dt);
		if (!CanDogOccupy(DogCell(next)))
		{
			dogPath.Clear();
			dogPathIndex = 0;
			dogRepathTimer = 0f;
			return;
		}

		chaser.Position = next;
		float yaw = Mathf.Atan2(-direction.Z, direction.X);
		chaser.Rotation = new Vector3(0, Mathf.LerpAngle(chaser.Rotation.Y, yaw, Mathf.Min(1f, dt * 8f)), 0);
		if (chaser.Position.DistanceTo(destination) <= 0.05f)
		{
			chaser.Position = destination;
			if (dogPathIndex == 0 && dogPath.Count > 1)
				dogPathIndex = 1;
			else if (dogPathIndex > 0)
			{
				dogPath.RemoveAt(0);
				dogPathIndex = dogPath.Count > 1 ? 1 : dogPath.Count;
			}
		}
	}

	Vector2I? FindNearestDogCell(Vector3 position, int radius)
	{
		Vector2I origin = DogCell(position);
		var candidates = new List<Vector2I>();
		for (int rowOffset = -radius; rowOffset <= radius; rowOffset++)
		{
			for (int xOffset = -radius; xOffset <= radius; xOffset++)
			{
				if (Math.Abs(xOffset) + Math.Abs(rowOffset) > radius) continue;
				candidates.Add(new Vector2I(origin.X + xOffset, origin.Y + rowOffset));
			}
		}

		foreach (Vector2I cell in candidates.OrderBy(c =>
			Math.Abs(c.X - origin.X) + Math.Abs(c.Y - origin.Y)))
			if (CanDogOccupy(cell)) return cell;
		return null;
	}

	bool CanDogOccupy(Vector2I cell)
	{
		if (Math.Abs(cell.X) > Lane.MaxX || !lanes.TryGetValue(cell.Y, out var lane))
			return false;
		if (lane.IsBlockedForChaser(cell.X)) return false;
		foreach (var taho in tahoMen)
			if (taho.Row == cell.Y && Math.Abs(taho.Position.X - cell.X) < 1.4f)
				return false;
		foreach (var pedestrian in pedestrians)
			if (pedestrian.BlocksCell(cell.Y, cell.X))
				return false;
		return true;
	}

	List<Vector2I> FindDogPath(Vector2I start, Vector2I target)
	{
		var path = new List<Vector2I>();
		if (start == target)
		{
			path.Add(start);
			return path;
		}
		if (!CanDogOccupy(target)) return path;

		var open = new List<Vector2I> { start };
		var closed = new HashSet<Vector2I>();
		var cameFrom = new Dictionary<Vector2I, Vector2I>();
		var cost = new Dictionary<Vector2I, int> { [start] = 0 };
		var directions = new[]
		{
			new Vector2I(0, 1), new Vector2I(1, 0),
			new Vector2I(-1, 0), new Vector2I(0, -1)
		};

		while (open.Count > 0)
		{
			int bestIndex = 0;
			for (int i = 1; i < open.Count; i++)
			{
				Vector2I a = open[i], b = open[bestIndex];
				int aScore = cost[a] + Math.Abs(a.X - target.X) + Math.Abs(a.Y - target.Y);
				int bScore = cost[b] + Math.Abs(b.X - target.X) + Math.Abs(b.Y - target.Y);
				if (aScore < bScore) bestIndex = i;
			}

			Vector2I current = open[bestIndex];
			open.RemoveAt(bestIndex);
			if (current == target)
			{
				for (Vector2I cell = target; ; cell = cameFrom[cell])
				{
					path.Add(cell);
					if (cell == start) break;
				}
				path.Reverse();
				return path;
			}
			closed.Add(current);

			foreach (Vector2I offset in directions)
			{
				Vector2I next = current + offset;
				if (closed.Contains(next) || Math.Abs(next.X) > Lane.MaxX ||
					Math.Abs(next.Y - start.Y) > 10 || !CanDogOccupy(next))
					continue;

				int nextCost = cost[current] + 1;
				if (cost.TryGetValue(next, out int knownCost) && knownCost <= nextCost) continue;
				cameFrom[next] = current;
				cost[next] = nextCost;
				if (!open.Contains(next)) open.Add(next);
			}
		}
		return path;
	}

	static Vector2I DogCell(Vector3 position) =>
		new(Mathf.RoundToInt(position.X), Mathf.RoundToInt(-position.Z));

	static Vector3 DogWorldPosition(Vector2I cell) => new(cell.X, 0, -cell.Y);

	void CheckHazards(float dt)
	{
		int row = Mathf.RoundToInt(-player.Position.Z);
		if (!lanes.TryGetValue(row, out var lane)) return;

		if (lane.Type == LaneType.Road)
		{
			string hit = lane.HitBy(player.Position.X);
			if (hit != null)
				Die($"Hit by a {hit}!", squash: true);
		}
		else if (lane.Type == LaneType.River && !player.Hopping)
		{
			if (lane.TryGetRaftVelocity(player.Position.X, out float vel))
			{
				player.Position += new Vector3(vel * dt, 0, 0); // ride the floating trash
				if (Math.Abs(player.Position.X) > Lane.MaxX + 0.5f)
					Die(City.Current.CleanWater ? "Swept away by\nthe current!" : "Swept away by\nthe estero!", squash: false);
			}
			else
			{
				Die(City.Current.CleanWater ? "Splash! You fell\nin the water!" : "Yuck! You fell in\nthe estero!", squash: false);
				CreateTween().TweenProperty(player, "position:y", -0.8f, 0.4f);
			}
		}
	}

	void Die(string title, bool squash, bool byEagle = false)
	{
		if (!player.Alive) return;
		player.Alive = false;
		GameAudio.PlaySfx("hit");
		if (!byEagle) eagle.Stop();
		if (squash) player.Scale = new Vector3(1.3f, 0.08f, 1.3f);

		deathTitle.Text = $"{title}\nNaku po!";
		deathScore.Text = $"{City.Current.Name}\nScore: {Score}    Best: {best}";
		deathBox.Visible = true;
		SaveRun();
	}

	// ---------- high scores ----------

	/// <summary>Saves this run (score = how far you got). Each name is on the board once, with its best score.</summary>
	void SaveRun()
	{
		if (Score <= 0)
		{
			scoreSavedLabel.Text = "Cross a few lanes to get on the board!";
			return;
		}

		string name = HighScores.PlayerName.Length > 0 ? HighScores.PlayerName : "Player";
		var result = HighScores.Add(name, Score, City.Current.Name, Player.Character.ToString());
		scoreSavedLabel.Text = result.Improved
			? $"{name}: new best! #{result.Rank} on the board"
			: $"{name}: your best is {result.Best} (#{result.Rank})";
	}

	// ---------- trophy at 1000 steps ----------

	void CheckTrophy()
	{
		if (trophyAwarded || Score < HighScores.TrophyScore) return;
		trophyAwarded = true;
		GameAudio.PlaySfx("trophy");
		trophyIcon.Visible = true;                  // a little trophy next to your score for the rest of the run
		trophyPopup.Visible = true;
		trophyPopup.Modulate = Colors.White;
		player.ShowTrophy();                        // and a golden one spinning over your head

		var tween = CreateTween();
		tween.TweenInterval(4.0);
		tween.TweenProperty(trophyPopup, "modulate:a", 0f, 1.0f);
		tween.TweenCallback(Callable.From(() => trophyPopup.Visible = false));
	}

	// ---------- landmarks you can walk into ----------

	bool DoorHere(out DoorInfo info)
	{
		info = null;
		return !InInterior && player.Alive && !player.Hopping
			&& Mathf.RoundToInt(player.Position.X) == Lane.MaxX + 1
			&& doors.TryGetValue(player.Row, out info);
	}

	bool TryEnterDoor()
	{
		if (!DoorHere(out var info)) return false;
		EnterLandmark(info);
		return true;
	}

	/// <summary>Everything outside holds still while you are in a landmark.</summary>
	void SetOutdoorsActive(bool on)
	{
		var mode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
		foreach (var lane in lanes.Values) lane.ProcessMode = mode;
		foreach (var ped in pedestrians) ped.ProcessMode = mode;
		foreach (var vendor in tahoMen) vendor.ProcessMode = mode;
		foreach (var npc in eventNpcs) npc.Node.ProcessMode = mode;
		foreach (var lm in landmarks) lm.Node.ProcessMode = mode;
		if (chaser != null) chaser.ProcessMode = mode;
	}

	void EnterLandmark(DoorInfo info)
	{
		doorRow = player.Row;
		eagle.Stop();
		if (chaser != null) { chaser.QueueFree(); chaser = null; }
		SetOutdoorsActive(false);

		interior = new Interior { Position = new Vector3(400, 0, 0) };   // built far away from the street
		interior.Init(info.Theme);
		AddChild(interior);

		player.Position = interior.CellPosition(0, 0);
		player.Row = 0;
		idle = 0;
		camFocus = new Vector3(player.Position.X, 0, player.Position.Z - 2f);
		talkPrompt.Visible = false;
		ShowToast($"Welcome to {info.Theme.Title}! Dodge the {interior.CrowdName}s.");
		GameAudio.PlaySfx("door");
		GameAudio.PlayMusic("landmark");
	}

	void ExitInterior(bool completed)
	{
		if (interior == null) return;

		string title = interior.Theme.Title;
		interior.QueueFree();
		interior = null;
		SetOutdoorsActive(true);

		player.Position = new Vector3(Lane.MaxX + 1, 0, -doorRow);
		player.Row = doorRow;
		idle = 0;
		camFocus = new Vector3(player.Position.X, 0, player.Position.Z - 2f);

		if (completed && clearedDoors.Add(doorRow))
		{
			GameAudio.PlaySfx("bonus");
			bonus += InteriorBonus;
			UpdateHud();
			ShowToast($"You made it through {title}! +{InteriorBonus} steps");
		}
		else
		{
			ShowToast(completed ? "Back on the street!" : "You stepped back outside.");
		}
	}

	void TryMoveInterior(int dx, int dr)
	{
		int newRow = player.Row + dr;
		int newX = Mathf.RoundToInt(player.Position.X - interior.Position.X) + dx;

		if (newRow < 0) { ExitInterior(false); return; }                    // step back out to the street
		if (newRow > Interior.Rows) return;
		if (Math.Abs(newX) > Interior.HalfWidth) return;
		if (interior.IsBlocked(newRow, newX)) return;

		float yaw = dr > 0 ? 0 : dr < 0 ? Mathf.Pi : dx < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2;
		player.StartHop(interior.CellPosition(newX, newRow), yaw, newRow);
		GameAudio.PlaySfx("hop");
	}

	void ProcessInterior(float dt)
	{
		if (player.Alive)
		{
			string hit = interior.HitBy(player.Position);
			if (hit != null) Die($"Bumped into a {hit}!", squash: false);
			else if (!player.Hopping && player.Row == Interior.Rows) { ExitInterior(true); return; }
		}

		talkPrompt.Visible = false;
		var focus = new Vector3(player.Position.X, 0, player.Position.Z - 2f);
		camFocus = camFocus.Lerp(focus, 1f - Mathf.Exp(-3.5f * dt));
		PlaceCamera();
	}

	// ---------- talking to the vendor ----------

	void UpdateTalkTarget()
	{
		talkTarget = null;
		if (DoorHere(out var door))
		{
			if (talkPromptMode != 1 || talkPromptRow != player.Row)
			{
				talkPrompt.Text = $"Press E to enter {door.Theme.Title}";
				talkPromptMode = 1;
				talkPromptRow = player.Row;
			}
			if (!talkPrompt.Visible) talkPrompt.Visible = true;
			return;
		}
		if (player.Alive)
		{
			float closest = TahoMan.TalkRange;
			foreach (var vendor in tahoMen)
			{
				float d = vendor.DistanceTo(player);
				if (d < closest) { closest = d; talkTarget = vendor; }
			}
		}
		if (talkTarget != null)
		{
			if (talkPromptMode != 2)
			{
				talkPrompt.Text = $"Press E to talk to the {City.Current.VendorTitle}";
				talkPromptMode = 2;
				talkPromptRow = int.MinValue;
			}
			if (!talkPrompt.Visible) talkPrompt.Visible = true;
		}
		else if (talkPromptMode != 0)
		{
			talkPrompt.Visible = false;
			talkPromptMode = 0;
			talkPromptRow = int.MinValue;
		}
	}

	void TryTalk()
	{
		if (talkTarget == null) return;

		if (talkTarget.Talk())
		{
			GameAudio.PlaySfx("snack");
			GameAudio.PlayTahoVoice();
			snacks++;
			idle = 0;                                   // a snack break resets the eagle timer
			player.HoldItem(City.Current.Vendor);
			UpdateHud();
			ShowToast(City.Current.GiftText);
		}
		else
		{
			GameAudio.PlaySfx("bump");
			ShowToast("He's sold out!");
		}
	}

	void ShowToast(string text)
	{
		toastLabel.Text = text;
		toastLabel.Modulate = Colors.White;
		toastTween?.Kill();
		toastTween = CreateTween();
		toastTween.TweenInterval(1.6);
		toastTween.TweenProperty(toastLabel, "modulate:a", 0f, 0.6f);
	}

	void PlaceCamera()
	{
		camera.Position = camFocus + new Vector3(-7, 11, 7);
		camera.LookAt(camFocus, Vector3.Up);
	}
}
