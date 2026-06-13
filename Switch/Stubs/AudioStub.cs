using System;
using System.Collections.Generic;
using System.IO;
using FMOD.Studio;

namespace Celeste64;

/// <summary>
/// Switch audio backend (OpenAL + NVorbis). Music streams from Content/Audio/music/*.ogg;
/// SFX from Content/Audio/sfx/&lt;event-path&gt;.ogg (extracted from the FMOD banks, mapped by
/// name). Mirrors the public surface of Source/Audio/Audio.cs. FMOD events the build has no
/// matching ogg for (e.g. footsteps, dialogue VO) are simply silent.
/// </summary>
public static class Audio
{
	private class Module : Foster.Framework.Module
	{
		public override void Update() => Audio.Update();
		public override void Shutdown() => Audio.Shutdown();
	}

	private static readonly Dictionary<string, string> MusicMap = new()
	{
		["event:/music/mus_title"]      = "mus_title",
		["event:/music/mus_lvl1"]       = "mus_lvl1",
		["event:/music/mus_lvl1_bside"] = "mus_lvl1_bside",
	};

	// Events that should loop (held by the game and stopped via the handle).
	private static readonly HashSet<string> LoopSet = new()
	{
		"event:/sfx/ambience/mountain",
		"event:/sfx/general/bubble_travel_loop",
		"event:/sfx/madeline/wall_slide",
		"event:/sfx/prop/feather_state_loop",
		"event:/sfx/prop/zipmover_loop",
		"event:/sfx/prop/zipmover_retract_loop",
	};

	private const int SfxVoices = 24;

	private static IntPtr device, context;
	private static string audioDir = string.Empty;
	private static float musicGain = 1.0f;
	private static float sfxGain = 1.0f;

	private static uint musicSource, musicBuffer;
	private static uint[] sfxPool = Array.Empty<uint>();
	private static readonly Dictionary<string, uint> sfxBuffers = new();  // event -> AL buffer (0 = missing)

	public static unsafe void Init()
	{
		device = AL.alcOpenDevice(null);
		if (device != IntPtr.Zero)
		{
			context = AL.alcCreateContext(device, null);
			AL.alcMakeContextCurrent(context);

			sfxPool = new uint[SfxVoices];
			fixed (uint* p = sfxPool) AL.alGenSources(SfxVoices, p);
		}
		Log.Info($"Audio: Switch OpenAL backend (device={(device != IntPtr.Zero ? "ok" : "FAILED")}).");
		App.Register<Module>();
	}

	public static void SetListener(in Camera camera) { }
	private static void Update() { }
	private static void Shutdown() { StopSource(musicSource); }

	public static void Load(string directory) => audioDir = directory;
	public static void LoadBank(string path) { }
	public static void Unload() { }

	public static AudioHandle Create(in FMOD.GUID id, in Vec3 position) => new();
	public static AudioHandle Create(in FMOD.GUID id) => new();
	public static AudioHandle Create(string path) => new();
	public static AudioHandle Play(in FMOD.GUID id, Vec3? position = null, float volume = 1.0f) => new();

	public static AudioHandle Play(string ev, Vec3? position = null, float volume = 1.0f)
	{
		if (string.IsNullOrEmpty(ev)) return new();
		if (MusicMap.TryGetValue(ev, out var file))
			return PlayMusic(file, musicGain * volume);
		if (ev.StartsWith("event:/sfx/"))
			return PlaySfx(ev, sfxGain * volume);
		return new();   // snapshots / unmapped
	}

	public static void StopAll(bool immediate)
	{
		StopSource(musicSource);
		foreach (var s in sfxPool) AL.alSourceStop(s);
	}
	public static void StopBus(string name, bool immediate) { }
	public static void SetBusPaused(string name, bool paused) { }
	public static void SetBusVolume(FMOD.GUID busGuid, float value) { }
	public static void SetBusVolume(string busName, float value) { }

	public static void SetVCAVolume(string vcaName, float value)
	{
		if (vcaName == "vca:/music")
		{
			musicGain = value;
			if (musicSource != 0) AL.alSourcef(musicSource, AL.AL_GAIN, musicGain);
		}
		else
		{
			sfxGain = value;   // vca:/sfx and friends
		}
	}

	public static EventDescription GetEventByID(in FMOD.GUID id) => new();
	public static void SetParameter(string id, float value) { }
	internal static void Check(FMOD.RESULT result) { }

	// ---------------- music ----------------

	private static unsafe AudioHandle PlayMusic(string file, float gain)
	{
		StopSource(musicSource);
		musicSource = 0; musicBuffer = 0;
		try
		{
			uint buffer = LoadOggBuffer(Path.Join(audioDir, "music", file + ".ogg"));
			if (buffer == 0) return new();

			uint source = AL.GenSource();
			AL.alSourcei(source, AL.AL_BUFFER, (int)buffer);
			AL.alSourcei(source, AL.AL_LOOPING, 1);
			AL.alSourcef(source, AL.AL_GAIN, gain);
			AL.alSourcePlay(source);
			musicSource = source; musicBuffer = buffer;
			return new AudioHandle(source);
		}
		catch (Exception e) { Log.Warning($"Audio: music '{file}' failed: {e.Message}"); return new(); }
	}

	// ---------------- sfx ----------------

	private static AudioHandle PlaySfx(string ev, float gain)
	{
		uint buffer = GetSfxBuffer(ev);
		if (buffer == 0) return new();

		uint source = AcquireSfxSource();
		if (source == 0) return new();

		AL.alSourceStop(source);
		AL.alSourcei(source, AL.AL_BUFFER, (int)buffer);
		AL.alSourcei(source, AL.AL_LOOPING, LoopSet.Contains(ev) ? 1 : 0);
		AL.alSourcef(source, AL.AL_GAIN, gain);
		AL.alSourcePlay(source);
		return new AudioHandle(source);
	}

	private static uint GetSfxBuffer(string ev)
	{
		if (sfxBuffers.TryGetValue(ev, out var b))
			return b;
		uint buffer = 0;
		try
		{
			// "event:/sfx/madeline/jump" -> <audioDir>/sfx/sfx/madeline/jump.ogg
			string rel = ev.Substring("event:/".Length);
			string path = Path.Join(audioDir, "sfx", rel + ".ogg");
			if (File.Exists(path))
				buffer = LoadOggBuffer(path);
		}
		catch (Exception e) { Log.Warning($"Audio: sfx '{ev}' failed: {e.Message}"); }
		sfxBuffers[ev] = buffer;   // cache (incl. 0 = missing, so we don't retry)
		return buffer;
	}

	// Find a free (not playing) pooled source, else reuse the first.
	private static uint AcquireSfxSource()
	{
		if (sfxPool.Length == 0) return 0;
		foreach (var s in sfxPool)
			if (AL.GetSourceState(s) != AL.AL_PLAYING)
				return s;
		return sfxPool[0];
	}

	// ---------------- helpers ----------------

	internal static unsafe void StopSource(uint source)
	{
		if (source == 0) return;
		AL.alSourceStop(source);
		if (source == musicSource)
		{
			AL.alSourcei(source, AL.AL_BUFFER, 0);
			AL.alDeleteSources(1, &source);
			if (musicBuffer != 0) { uint b = musicBuffer; AL.alDeleteBuffers(1, &b); }
			musicSource = 0; musicBuffer = 0;
		}
		// pooled sfx sources are just stopped and reused
	}

	private static unsafe uint LoadOggBuffer(string path)
	{
		if (!File.Exists(path)) { Log.Warning($"Audio: file not found: {path}"); return 0; }
		if (!DecodeOgg(path, out short[] pcm, out int channels, out int rate) || pcm.Length == 0)
			return 0;
		uint buffer = AL.GenBuffer();
		int format = channels == 2 ? AL.AL_FORMAT_STEREO16 : AL.AL_FORMAT_MONO16;
		fixed (short* p = pcm)
			AL.alBufferData(buffer, format, p, pcm.Length * sizeof(short), rate);
		return buffer;
	}

	private static bool DecodeOgg(string path, out short[] pcm, out int channels, out int rate)
	{
		pcm = Array.Empty<short>(); channels = 2; rate = 48000;
		using var reader = new NVorbis.VorbisReader(path);
		channels = reader.Channels;
		rate = reader.SampleRate;
		long totalFloats = reader.TotalSamples * channels;
		if (totalFloats <= 0 || totalFloats > int.MaxValue) return false;
		var floats = new float[totalFloats];
		int read = reader.ReadSamples(floats, 0, floats.Length);
		if (read <= 0) return false;
		pcm = new short[read];
		for (int i = 0; i < read; i++)
		{
			float s = floats[i];
			if (s > 1f) s = 1f; else if (s < -1f) s = -1f;
			pcm[i] = (short)(s * 32767f);
		}
		return true;
	}
}

public static class AudioUtil
{
	public static PARAMETER_ID U64ToParameterID(ulong id)
		=> new PARAMETER_ID { data1 = (uint)(id >> 32), data2 = (uint)id };

	public static ulong ParameterIDToU64(PARAMETER_ID id)
		=> ((ulong)id.data1 << 32) | (id.data2);
}
