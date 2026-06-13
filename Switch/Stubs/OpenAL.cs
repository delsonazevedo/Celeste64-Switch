using System;
using System.Runtime.InteropServices;

namespace Celeste64;

// Minimal OpenAL bindings for the Switch music backend. Resolved statically against
// devkitPro's switch-libopenal (-lopenal) via <DirectPInvoke Include="openal"/>.
internal static unsafe class AL
{
	private const string LIB = "openal";

	// --- ALC (context/device) ---
	[DllImport(LIB)] public static extern IntPtr alcOpenDevice(byte* deviceName);
	[DllImport(LIB)] public static extern IntPtr alcCreateContext(IntPtr device, int* attrList);
	[DllImport(LIB)] public static extern byte   alcMakeContextCurrent(IntPtr context);

	// --- AL (buffers/sources) ---
	[DllImport(LIB)] public static extern void alGenBuffers(int n, uint* buffers);
	[DllImport(LIB)] public static extern void alDeleteBuffers(int n, uint* buffers);
	[DllImport(LIB)] public static extern void alBufferData(uint buffer, int format, void* data, int size, int freq);
	[DllImport(LIB)] public static extern void alGenSources(int n, uint* sources);
	[DllImport(LIB)] public static extern void alDeleteSources(int n, uint* sources);
	[DllImport(LIB)] public static extern void alSourcei(uint source, int param, int value);
	[DllImport(LIB)] public static extern void alSourcef(uint source, int param, float value);
	[DllImport(LIB)] public static extern void alSourcePlay(uint source);
	[DllImport(LIB)] public static extern void alSourceStop(uint source);
	[DllImport(LIB)] public static extern void alGetSourcei(uint source, int param, int* value);

	// constants
	public const int AL_FORMAT_MONO16   = 0x1101;
	public const int AL_FORMAT_STEREO16 = 0x1103;
	public const int AL_BUFFER          = 0x1009;
	public const int AL_LOOPING         = 0x1007;
	public const int AL_GAIN            = 0x100A;
	public const int AL_SOURCE_STATE    = 0x1010;
	public const int AL_PLAYING         = 0x1012;

	public static uint GenSource() { uint s; alGenSources(1, &s); return s; }
	public static uint GenBuffer() { uint b; alGenBuffers(1, &b); return b; }
	public static int  GetSourceState(uint s) { int v; alGetSourcei(s, AL_SOURCE_STATE, &v); return v; }
}
