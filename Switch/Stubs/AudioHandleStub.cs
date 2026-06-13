using FMOD.Studio;

namespace Celeste64;

/// <summary>
/// Switch AudioHandle. Wraps an OpenAL source id (0 = none). Music is backed by a real
/// looping OpenAL source; SFX events currently return an empty (no-op) handle.
/// Mirrors the public surface used by the game.
/// </summary>
public readonly struct AudioHandle
{
	private readonly uint source;

	public AudioHandle() { source = 0; }
	public AudioHandle(uint source) { this.source = source; }
	public AudioHandle(in EventInstance instance) { source = 0; }

	public FMOD.GUID ID => new();
	public string Path => string.Empty;
	public bool IsLooping => true;
	public bool IsOneshot => false;
	public bool IsStopping => false;

	public bool IsPlaying => source != 0 && AL.GetSourceState(source) == AL.AL_PLAYING;

	public Vec3 Position { get => Vec3.Zero; set { } }   // music is 2D

	public float Volume
	{
		get => 0.0f;
		set { if (source != 0) AL.alSourcef(source, AL.AL_GAIN, value); }
	}

	public void SetCallback(EVENT_CALLBACK callback) { }   // timeline markers unused
	public void Set(PARAMETER_ID id, float value) { }
	public void Set(ulong id, float value) { }
	public void Set((ulong ID, float Value) p) { }
	public void Set(string id, float value) { }            // e.g. "at_baddy" intensity — ignored for now
	public bool Has(string id) => false;

	public void Play() { if (source != 0) AL.alSourcePlay(source); }
	public void PlayNoRelease() { Play(); }
	public void Stop() { Audio.StopSource(source); }
	public void StopNoRelease() { Audio.StopSource(source); }
	public void Release() { }

	internal void SetCallback() { }

	public static implicit operator bool(AudioHandle handle) => handle.source != 0;
}
