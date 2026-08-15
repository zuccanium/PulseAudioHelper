using System.Runtime.InteropServices;

namespace Celeste.Mod.PulseAudioHelper.Core.Helpers;

public static class StringHelper {
    public static unsafe string FromCString(sbyte* str)
        => Marshal.PtrToStringAnsi((IntPtr)str)!;
}