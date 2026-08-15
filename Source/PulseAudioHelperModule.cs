using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using FMOD;
using Celeste.Mod.PulseAudioHelper.Core;
using Celeste.Mod.PulseAudioHelper.Core.Structs;
using MonoMod.RuntimeDetour;
using TerraFX.Interop;

namespace Celeste.Mod.PulseAudioHelper;

public class PulseAudioHelperModule : EverestModule {
    public static PulseAudioHelperModule Instance { get; private set; }

    public override Type SettingsType => typeof(PulseAudioHelperModuleSettings);
    public static PulseAudioHelperModuleSettings Settings => (PulseAudioHelperModuleSettings) Instance._Settings;

    public override Type SessionType => typeof(PulseAudioHelperModuleSession);
    public static PulseAudioHelperModuleSession Session => (PulseAudioHelperModuleSession) Instance._Session;

    public override Type SaveDataType => typeof(PulseAudioHelperModuleSaveData);
    public static PulseAudioHelperModuleSaveData SaveData => (PulseAudioHelperModuleSaveData) Instance._SaveData;

    private static readonly Dictionary<nint, string> _fmodSystemPtrToName = [];

    private static Hook? _terraFXInteropPulseCctorHook;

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
        // make the cctor not do anything
        // this prevents it from trying to evaluate a DllImport before the proper resolver is set
        if (typeof(Pulse).TypeInitializer is { } target)
            _terraFXInteropPulseCctorHook = new Hook(target, new Action(() => {
                Logger.Verbose(nameof(PulseAudioHelperModule), $"intercepting cctor...");
            }));
        
        // give it a resolver that actually works
        var terraFxInteropPulseAssembly = typeof(Pulse).Assembly;
        
        var resolver = new DllImportResolver((libraryName, assembly, searchPath)
            => libraryName == "libpulse"
                ? NativeLibrary.Load("libpulse.so.0", assembly, searchPath)
                : IntPtr.Zero
        );
        
        NativeLibrary.SetDllImportResolver(terraFxInteropPulseAssembly, resolver);
        
        // apply regular hooks
        On.FMOD.System.setDriver += patch_FMOD_System_setDriver;
        On.FMOD.Studio.System.initialize += patch_FMOD_Studio_System_initialize;
    }

    public override void Unload() {
        _terraFXInteropPulseCctorHook?.Dispose();
        
        On.FMOD.System.setDriver -= patch_FMOD_System_setDriver;
        On.FMOD.Studio.System.initialize -= patch_FMOD_Studio_System_initialize;
    }

    private static RESULT patch_FMOD_System_setDriver(On.FMOD.System.orig_setDriver orig, FMOD.System self, int driver) {
        // first get the name of the target driver
        var nameBuilder = new StringBuilder(256);
        
        self.getDriverInfo(driver, nameBuilder, 256, out _, out _, out _, out _)
            .CheckFMOD();
        
        var driverName = nameBuilder.ToString();
    
        // then get the name of the system
        if (!_fmodSystemPtrToName.TryGetValue(self.rawPtr, out var systemName)) {
            Logger.Error(nameof(PulseAudioHelperModule), "failed to get systemName!");

            // maybe make this return RESULT.ERR_[SOMETHING]
            // ?
            return RESULT.OK;
        }
        
        var ctx = new PulseContext($"{nameof(PulseAudioHelper)} Context");
        
        IEnumerator<PulseContext.Diver> GetLoopEnumerator(PulseContext.MainloopContext loop) {
            // wait for the pulse context to be ready
            while (true) {
                yield return loop.WaitForStateChange(out var result);
            
                if (result.Value == ContextState.Ready)
                    break;
            }
            
            var driverSink = default(SinkInfo?);
            var systemSinkInput = default(SinkInputInfo?);
            
            // find the driver sink
            ctx.GetSinkInfoList();
            
            while (true) {
                yield return loop.WaitForSinkInfo(out var result);
                
                if (result.Value.IsLast)
                    break;
            
                var sink = result.Value.Item!;
            
                if (sink.Description != driverName)
                    continue;
                
                driverSink = sink;
            
                break;
            }

            if (driverSink is null) {
                Logger.Error(nameof(PulseAudioHelperModule), $"{nameof(driverSink)} is null!");

                yield break;
            }
            
            // find the system sink input
            ctx.GetSinkInputInfoList();
            
            while (true) {
                yield return loop.WaitForSinkInputInfo(out var result);
                
                if (result.Value.IsLast)
                    break;
            
                var sinkInput = result.Value.Item!;

                if (!sinkInput.Proplist.TryGetValue("application.name", out var applicationName))
                    continue;
                
                if (applicationName != systemName)
                    continue;
                
                systemSinkInput = sinkInput;
            
                break;
            }
            
            if (systemSinkInput is null) {
                Logger.Error(nameof(PulseAudioHelperModule), $"{nameof(systemSinkInput)} is null!");

                yield break;
            }
            
            // do the reassigning that fmod doesnt
            ctx.MoveSinkInput(systemSinkInput.Index, driverSink.Index);
            
            yield return loop.WaitForMoveSinkInput();            
        }
        
        // block the thread until this is done
        ctx.Run(GetLoopEnumerator);
        
        return orig(self, driver);
    }
    
    private static RESULT patch_FMOD_Studio_System_initialize(
        On.FMOD.Studio.System.orig_initialize orig,
        FMOD.Studio.System self,
        int maxchannels,
        FMOD.Studio.INITFLAGS studioFlags,
        INITFLAGS flags,
        IntPtr extradriverdata
    ) {
        self.getLowLevelSystem(out var lowLevelSystem)
            .CheckFMOD();
        
        // make it easy for the setDriver hook to correlate fmod systems with pulseaudio clients 
        var name = extradriverdata == IntPtr.Zero
            ? new Func<string>(() => {
                var value = $"FMOD Audio + ({Guid.NewGuid().ToString()})";
    
                extradriverdata = Marshal.StringToHGlobalAnsi(value);
    
                return value;
            })()
            : Marshal.PtrToStringAnsi(extradriverdata)!;
    
        // what the fuck is that ^^^
        // the rust brainrot is too strong
        
        _fmodSystemPtrToName.Add(lowLevelSystem.rawPtr, name);
        
        return orig(self, maxchannels, studioFlags, flags, extradriverdata);
    }
}