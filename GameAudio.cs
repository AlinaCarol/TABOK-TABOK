using Godot;
using System;
using System.Collections.Generic;

namespace CrossyRoadBase;

public partial class GameAudio : Node
{
	static readonly string[] SearchRoots = { "res://Assets/audio", "res://Assets/Audio" };
	const int MixRate = 22050;

	static GameAudio instance;
	static readonly Random Rng = new();

	AudioStreamPlayer musicPlayer;
	AudioStreamPlayer voicePlayer;
	AudioStreamPlayer beepPlayer;
	AudioStreamPlayer sirenPlayer;
	AudioStreamPlayer crowdPlayer;
	string currentMusicKey = "";
	readonly Dictionary<string, AudioStream> musicTracks = new();
	readonly List<AudioStreamPlayer> sfxPool = new();
	readonly Dictionary<string, AudioStreamWav> sfxCache = new();

	public static void Ensure(SceneTree tree)
	{
		if (instance != null && GodotObject.IsInstanceValid(instance)) return;
		instance = new GameAudio { Name = "GameAudio" };
		tree.Root.CallDeferred(Node.MethodName.AddChild, instance);
	}

	public static void PlayMusic(string key)
	{
		if (instance == null || !GodotObject.IsInstanceValid(instance)) return;
		instance.SwitchMusic(key);
	}

	public static void PlayStreetMusicForCity(string cityName)
	{
		string lower = (cityName ?? "").ToLowerInvariant();
		if (lower.Contains("mandaue")) PlayMusic("mandaue");
		else if (lower.Contains("lapu")) PlayMusic("lapulapu");
		else if (lower.Contains("moalboal") || lower.Contains("badian") || lower.Contains("oslob")) PlayMusic("beach");
		else PlayMusic("cebu");
	}

	public static void PlaySfx(string name, float pitchScale = 1f)
	{
		if (instance == null || !GodotObject.IsInstanceValid(instance)) return;
		instance.EmitSfx(name, pitchScale);
	}

	public static void PlayTahoVoice()
	{
		if (instance == null || !GodotObject.IsInstanceValid(instance)) return;
		instance.EmitTahoVoice();
	}

	public static void PlayBeepBeep()
	{
		if (instance == null || !GodotObject.IsInstanceValid(instance)) return;
		instance.EmitBeepBeep();
	}

	public static void PlaySiren()
	{
		if (instance == null || !GodotObject.IsInstanceValid(instance)) return;
		instance.EmitSiren();
	}

	public static void PlayCrowd()
	{
		if (instance == null || !GodotObject.IsInstanceValid(instance)) return;
		instance.EmitCrowd();
	}

	public override void _Ready()
	{
		instance = this;
		ProcessMode = ProcessModeEnum.Always;

		musicPlayer = new AudioStreamPlayer { Bus = "Master", VolumeDb = -8f };
		musicPlayer.Finished += () => { if (musicPlayer.Stream != null) musicPlayer.Play(); };
		AddChild(musicPlayer);

		voicePlayer = new AudioStreamPlayer { Bus = "Master", VolumeDb = 0f };
		AddChild(voicePlayer);

		beepPlayer = new AudioStreamPlayer { Bus = "Master", VolumeDb = -2f };
		AddChild(beepPlayer);

		sirenPlayer = new AudioStreamPlayer { Bus = "Master", VolumeDb = -2f };
		AddChild(sirenPlayer);

		crowdPlayer = new AudioStreamPlayer { Bus = "Master", VolumeDb = -3f };
		AddChild(crowdPlayer);

		for (int i = 0; i < 8; i++)
		{
			var p = new AudioStreamPlayer { Bus = "Master", VolumeDb = -2f };
			AddChild(p);
			sfxPool.Add(p);
		}

		LoadMusic();
		BuildSfxLibrary();

		if (!string.IsNullOrEmpty(currentMusicKey))
		{
			string pending = currentMusicKey;
			currentMusicKey = "";
			SwitchMusic(pending);
		}
	}

	void LoadMusic()
	{
		var foundFiles = new List<string>();
		foreach (string root in SearchRoots)
			ScanAudioFolder(root, foundFiles);

		if (foundFiles.Count == 0)
		{
			GD.PushWarning("GameAudio: No audio files found under res://Assets/audio.");
			return;
		}

		MapTrack("menu", foundFiles, "menu");
		MapTrack("cebu", foundFiles, "cebu");
		MapTrack("mandaue", foundFiles, "mandaue");
		MapTrack("lapulapu", foundFiles, "lapulapu");
		MapTrack("beach", foundFiles, "beach");
		MapTrack("landmark", foundFiles, "landmark");
		MapTrack("taho1", foundFiles, "taho1");
		MapTrack("taho2", foundFiles, "taho2");
		MapTrack("beepbeep", foundFiles, "beepbeep");
		MapTrack("siren", foundFiles, "siren");
		MapTrack("filipinos", foundFiles, "filipinos");
	}

	void ScanAudioFolder(string folderPath, List<string> results)
	{
		if (!DirAccess.DirExistsAbsolute(folderPath)) return;
		using var dir = DirAccess.Open(folderPath);
		if (dir == null) return;

		dir.ListDirBegin();
		string entry = dir.GetNext();
		while (!string.IsNullOrEmpty(entry))
		{
			if (entry != "." && entry != "..")
			{
				string full = $"{folderPath}/{entry}";
				if (dir.CurrentIsDir())
				{
					ScanAudioFolder(full, results);
				}
				else if (!entry.EndsWith(".import"))
				{
					string lower = entry.ToLowerInvariant();
					if (lower.EndsWith(".mp3") || lower.EndsWith(".ogg") || lower.EndsWith(".wav"))
						results.Add(full);
				}
			}
			entry = dir.GetNext();
		}
		dir.ListDirEnd();
	}

	void MapTrack(string key, List<string> files, string token)
	{
		foreach (string path in files)
		{
			string cleanName = path.GetFile().GetBaseName().ToLowerInvariant()
				.Replace(" ", "").Replace("_", "").Replace("-", "");
			if (cleanName.Contains(token) && ResourceLoader.Exists(path))
			{
				var stream = GD.Load<AudioStream>(path);
				if (stream != null)
				{
					musicTracks[key] = stream;
					return;
				}
			}
		}
		GD.PushWarning($"GameAudio: Could not load audio '{key}' matching '{token}' in res://Assets/audio.");
	}

	void SwitchMusic(string key)
	{
		if (currentMusicKey == key && musicPlayer != null && musicPlayer.Playing) return;
		currentMusicKey = key;

		if (musicPlayer == null) return;
		if (!musicTracks.TryGetValue(key, out var stream) && !musicTracks.TryGetValue("cebu", out stream))
			return;

		if (musicPlayer.Stream == stream && musicPlayer.Playing) return;
		musicPlayer.Stream = stream;
		musicPlayer.Play();
	}

	void EmitTahoVoice()
	{
		if (voicePlayer == null || !GodotObject.IsInstanceValid(voicePlayer)) return;

		var pool = new List<AudioStream>();
		if (musicTracks.TryGetValue("taho1", out var v1) && v1 != null) pool.Add(v1);
		if (musicTracks.TryGetValue("taho2", out var v2) && v2 != null) pool.Add(v2);
		if (pool.Count == 0) return;

		voicePlayer.Stream = pool[Rng.Next(pool.Count)];
		voicePlayer.PitchScale = 0.96f + (float)Rng.NextDouble() * 0.08f;
		voicePlayer.Play();
	}

	void EmitBeepBeep()
	{
		if (beepPlayer == null || !GodotObject.IsInstanceValid(beepPlayer)) return;
		if (!musicTracks.TryGetValue("beepbeep", out var stream) || stream == null) return;

		beepPlayer.Stream = stream;
		beepPlayer.PitchScale = 0.95f + (float)Rng.NextDouble() * 0.1f;
		beepPlayer.Play();
	}

	void EmitSiren()
	{
		if (sirenPlayer == null || !GodotObject.IsInstanceValid(sirenPlayer)) return;
		if (!musicTracks.TryGetValue("siren", out var stream) || stream == null) return;

		sirenPlayer.Stream = stream;
		sirenPlayer.PitchScale = 0.98f + (float)Rng.NextDouble() * 0.04f;
		sirenPlayer.Play();
	}

	void EmitCrowd()
	{
		if (crowdPlayer == null || !GodotObject.IsInstanceValid(crowdPlayer)) return;
		if (!musicTracks.TryGetValue("filipinos", out var stream) || stream == null) return;

		crowdPlayer.Stream = stream;
		crowdPlayer.PitchScale = 0.96f + (float)Rng.NextDouble() * 0.08f;
		crowdPlayer.Play();
	}

	void EmitSfx(string name, float pitchScale)
	{
		if (!sfxCache.TryGetValue(name, out var stream)) return;

		AudioStreamPlayer chosen = null;
		foreach (var p in sfxPool)
		{
			if (!p.Playing) { chosen = p; break; }
		}
		chosen ??= sfxPool[0];

		chosen.Stream = stream;
		chosen.PitchScale = pitchScale * (0.95f + (float)Rng.NextDouble() * 0.1f);
		chosen.Play();
	}

	void BuildSfxLibrary()
	{
		sfxCache["hop"] = ToneSweep(0.08f, 260f, 520f, WaveType.Triangle, 0.45f);
		sfxCache["snack"] = Arpeggio(new[] { 523.25f, 659.25f, 783.99f }, 0.06f, WaveType.Sine, 0.45f);
		sfxCache["door"] = ToneSweep(0.16f, 330f, 660f, WaveType.Sine, 0.45f);
		sfxCache["bonus"] = Arpeggio(new[] { 587.33f, 783.99f, 987.77f, 1174.66f }, 0.07f, WaveType.Triangle, 0.5f);
		sfxCache["alert"] = ToneSweep(0.22f, 740f, 440f, WaveType.Square, 0.25f);
		sfxCache["trophy"] = Arpeggio(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.1f, WaveType.Triangle, 0.55f);
		sfxCache["hit"] = NoiseBurst(0.25f, 0.6f);
		sfxCache["bump"] = ToneSweep(0.1f, 190f, 95f, WaveType.Sine, 0.4f);
		sfxCache["click"] = ToneSweep(0.04f, 600f, 800f, WaveType.Sine, 0.25f);
		sfxCache["confirm"] = Arpeggio(new[] { 440f, 554.37f, 659.25f }, 0.055f, WaveType.Triangle, 0.4f);
		sfxCache["honk"] = ToneSweep(0.14f, 440f, 420f, WaveType.Square, 0.2f);
		sfxCache["bark"] = ToneSweep(0.11f, 320f, 160f, WaveType.Square, 0.28f);
	}

	enum WaveType { Sine, Triangle, Square }

	static AudioStreamWav ToneSweep(float duration, float fStart, float fEnd, WaveType wave, float amp)
	{
		int samples = Math.Max(1, (int)(MixRate * duration));
		byte[] pcm = new byte[samples * 2];

		for (int i = 0; i < samples; i++)
		{
			float t = (float)i / samples;
			float freq = Mathf.Lerp(fStart, fEnd, t);
			float env = 1f - t;
			float phase = (i / (float)MixRate) * freq * Mathf.Tau;
			float sinVal = Mathf.Sin(phase);
			float s = wave == WaveType.Square ? (sinVal >= 0f ? 1f : -1f)
					: wave == WaveType.Triangle ? (2f / Mathf.Pi) * Mathf.Asin(sinVal)
					: sinVal;
			short val = (short)(s * env * amp * short.MaxValue);
			pcm[i * 2] = (byte)(val & 0xFF);
			pcm[i * 2 + 1] = (byte)((val >> 8) & 0xFF);
		}

		return new AudioStreamWav { Data = pcm, MixRate = MixRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
	}

	static AudioStreamWav Arpeggio(float[] notes, float noteDur, WaveType wave, float amp)
	{
		int perNote = Math.Max(1, (int)(MixRate * noteDur));
		byte[] pcm = new byte[perNote * notes.Length * 2];

		for (int n = 0; n < notes.Length; n++)
		{
			float freq = notes[n];
			for (int i = 0; i < perNote; i++)
			{
				int idx = n * perNote + i;
				float t = (float)i / perNote;
				float env = 1f - t;
				float phase = (i / (float)MixRate) * freq * Mathf.Tau;
				float sinVal = Mathf.Sin(phase);
				float s = wave == WaveType.Triangle ? (2f / Mathf.Pi) * Mathf.Asin(sinVal) : sinVal;
				short val = (short)(s * env * amp * short.MaxValue);
				pcm[idx * 2] = (byte)(val & 0xFF);
				pcm[idx * 2 + 1] = (byte)((val >> 8) & 0xFF);
			}
		}

		return new AudioStreamWav { Data = pcm, MixRate = MixRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
	}

	static AudioStreamWav NoiseBurst(float duration, float amp)
	{
		int samples = Math.Max(1, (int)(MixRate * duration));
		byte[] pcm = new byte[samples * 2];

		for (int i = 0; i < samples; i++)
		{
			float t = (float)i / samples;
			float env = MathF.Pow(1f - t, 1.8f);
			float n = (float)(Rng.NextDouble() * 2.0 - 1.0);
			short val = (short)(n * env * amp * short.MaxValue);
			pcm[i * 2] = (byte)(val & 0xFF);
			pcm[i * 2 + 1] = (byte)((val >> 8) & 0xFF);
		}

		return new AudioStreamWav { Data = pcm, MixRate = MixRate, Format = AudioStreamWav.FormatEnum.Format16Bits };
	}
}