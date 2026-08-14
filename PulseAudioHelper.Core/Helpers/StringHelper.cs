using System.Runtime.InteropServices;

namespace PulseAudioHelper.Core.Helpers;

public static class StringHelper {
    public static unsafe string FromCString(sbyte* str)
        => Marshal.PtrToStringAnsi((IntPtr)str)!;
}