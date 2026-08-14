using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using FMOD;
using PulseAudioHelper.Core;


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
        On.FMOD.System.setDriver += patch_FMOD_System_setDriver;
    }

    public override void Unload() {
        On.FMOD.System.setDriver -= patch_FMOD_System_setDriver;
    }
    
    private static RESULT patch_FMOD_System_setDriver(On.FMOD.System.orig_setDriver orig, FMOD.System self, int driver) {
        var nameBuilder = new StringBuilder(256);
        var result = self.getDriverInfo(driver, nameBuilder, 256, out _, out _, out _, out _);
        
        result.CheckFMOD();

        var driverName = nameBuilder.ToString();

        return RESULT.OK;
    }
}