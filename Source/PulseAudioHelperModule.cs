using System;

namespace Celeste.Mod.PulseAudioHelper;

public class PulseAudioHelperModule : EverestModule {
    public static PulseAudioHelperModule Instance { get; private set; }

    public override Type SettingsType => typeof(PulseAudioHelperModuleSettings);
    public static PulseAudioHelperModuleSettings Settings => (PulseAudioHelperModuleSettings) Instance._Settings;

    public override Type SessionType => typeof(PulseAudioHelperModuleSession);
    public static PulseAudioHelperModuleSession Session => (PulseAudioHelperModuleSession) Instance._Session;

    public override Type SaveDataType => typeof(PulseAudioHelperModuleSaveData);
    public static PulseAudioHelperModuleSaveData SaveData => (PulseAudioHelperModuleSaveData) Instance._SaveData;

    public PulseAudioHelperModule() {
        Instance = this;
#if DEBUG
        // debug builds use verbose logging
        Logger.SetLogLevel(nameof(PulseAudioHelperModule), LogLevel.Verbose);
#else
        // release builds use info logging to reduce spam in log files
        Logger.SetLogLevel(nameof(PulseAudioHelperModule), LogLevel.Info);
#endif
    }

    public override void Load() {
        // TODO: apply any hooks that should always be active
    }

    public override void Unload() {
        // TODO: unapply any hooks applied in Load()
    }
}