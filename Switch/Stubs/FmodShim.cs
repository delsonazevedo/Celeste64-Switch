using System;
using System.Runtime.InteropServices;

// Minimal FMOD type shims for the Switch (NativeAOT) build.
// The real FMOD bindings (Source/Audio/FMOD/*.cs) are excluded from this build because
// FMOD has no Switch homebrew library and their 583 [DllImport("fmod")] externs would
// leave undefined symbols at link time. Only the handful of types still referenced by
// the game (Game.cs) and the audio stubs are reproduced here — as inert declarations,
// never calling native code.

namespace FMOD
{
	public enum RESULT : int
	{
		OK = 0,
	}

	public struct GUID
	{
		public int Data1;
		public int Data2;
		public int Data3;
		public int Data4;
	}
}

namespace FMOD.Studio
{
	public enum EVENT_CALLBACK_TYPE : uint
	{
		CREATED                  = 0x00000001,
		DESTROYED                = 0x00000002,
		STARTING                 = 0x00000004,
		STARTED                  = 0x00000008,
		RESTARTED                = 0x00000010,
		STOPPED                  = 0x00000020,
		START_FAILED             = 0x00000040,
		TIMELINE_MARKER          = 0x00000800,
		TIMELINE_BEAT            = 0x00001000,
		ALL                      = 0xFFFFFFFF,
	}

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	public delegate RESULT EVENT_CALLBACK(EVENT_CALLBACK_TYPE type, IntPtr _event, IntPtr parameters);

	public struct PARAMETER_ID
	{
		public uint data1;
		public uint data2;
	}

	// Opaque handles — used only as types in the stubbed audio API, never dereferenced.
	public struct EventDescription { }
	public struct EventInstance { }
}
