namespace Celeste.Mod.PulseAudioHelper.Core.Structs;

public enum ContextState {
    Unconnected,
    Connecting,
    Authorizing,
    SettingName,
    Ready,
    Failed,
    Terminated,
}