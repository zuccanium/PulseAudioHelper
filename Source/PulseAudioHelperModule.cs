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
using Celeste.Mod.PulseAudioHelper.Extensions;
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
        On.FMOD.System.getDriverInfo += patch_FMOD_System_getDriverInfo;
        On.FMOD.System.getDriver += patch_FMOD_System_getDriver;
        On.FMOD.System.setDriver += patch_FMOD_System_setDriver;
        On.FMOD.Studio.System.initialize += patch_FMOD_Studio_System_initialize;
    }

    public override void Unload() {
        _terraFXInteropPulseCctorHook?.Dispose();
        
        On.FMOD.System.getDriverInfo -= patch_FMOD_System_getDriverInfo;
        On.FMOD.System.getDriver -= patch_FMOD_System_getDriver;
        On.FMOD.System.setDriver -= patch_FMOD_System_setDriver;
        On.FMOD.Studio.System.initialize -= patch_FMOD_Studio_System_initialize;
    }

    private static RESULT patch_FMOD_System_getDriver(On.FMOD.System.orig_getDriver orig, FMOD.System self, out int driver) {
        var systemName = _fmodSystemPtrToName.GetValueOrDefault(self.rawPtr) ?? "Celeste";
        
        var ctx = new PulseContext($"{nameof(PulseAudioHelper)} Context");
        
        var sinkName = default(string?);
        
        IEnumerator<PulseContext.Diver> GetLoopEnumerator(PulseContext.MainloopContext loop) {
            // wait for the pulse context to be ready
            while (true) {
                yield return loop.WaitForStateChange(out var result);
            
                if (result.Value == ContextState.Ready)
                    break;
            }

            var systemSinkInput = default(SinkInputInfo?);
            var sinkIndexToName = new Dictionary<uint, string>();
            
            ctx.GetSinkInfoList();
            
            while (true) {
                yield return loop.WaitForSinkInfo(out var result);
                
                if (result.Value.IsLast)
                    break;
            
                var sink = result.Value.Item!;

                sinkIndexToName[sink.Index] = sink.Description;
            }
            
            // find the system sink input
            ctx.GetSinkInputInfoList();
            
            while (true) {
                yield return loop.WaitForSinkInputInfo(out var result);
                
                if (result.Value.IsLast)
                    break;
            
                var sinkInput = result.Value.Item!;

                if (sinkInput.Proplist.TryGetValue("application.name", out var applicationName) && applicationName == systemName) {
                    systemSinkInput = sinkInput;
                
                    break;
                }
            }
            
            if (systemSinkInput is null) {
                Logger.Error(nameof(PulseAudioHelperModule), $"{nameof(systemSinkInput)} is null!");

                yield break;
            }

            sinkIndexToName.TryGetValue(systemSinkInput.Sink, out sinkName);
        }
        
        // block the thread until this is done
        ctx.Run(GetLoopEnumerator);

        // fallback
        driver = 0;
        
        self.getNumDrivers(out var numDrivers);

        for (var i = 0; i < numDrivers; i++) {
            var nameBuilder = new StringBuilder(256);
            
            self.getDriverInfo(i, nameBuilder, 256, out _, out _, out _, out _)
                .CheckFMOD();

            if (nameBuilder.ToString() == sinkName) {
                driver = i;

                break;
            }
        }
        
        return orig(self, out _);
    }

    private static RESULT patch_FMOD_System_setDriver(On.FMOD.System.orig_setDriver orig, FMOD.System self, int driver) {
        // first get the name of the target driver
        var naiveNameBuilder = new StringBuilder(256);
        
        self.getDriverInfo(driver, naiveNameBuilder, 256, out var naiveGuid, out _, out _, out _)
            .CheckFMOD();

        var naiveName = naiveNameBuilder.ToString();
        var isDefault = naiveName == "SDL Default";
        
        // the only system that wont be in the dictionary is the main one created before the hook is applied
        // it Should always be this
        var systemName = _fmodSystemPtrToName.GetValueOrDefault(self.rawPtr) ?? "Celeste";
        
        var ctx = new PulseContext($"{nameof(PulseAudioHelper)} Context");
        
        IEnumerator<PulseContext.Diver> GetLoopEnumerator(PulseContext.MainloopContext loop) {
            // wait for the pulse context to be ready
            while (true) {
                yield return loop.WaitForStateChange(out var result);
            
                if (result.Value == ContextState.Ready)
                    break;
            }

            var driverName = default(string?);
            var defaultSinkName = default(string?);

            if (!isDefault)
                driverName = naiveName;
            
            else {
                ctx.GetServerInfo();
                
                yield return loop.WaitForServerInfo(out var result);

                var serverInfo = result.Value;

                defaultSinkName = serverInfo.DefaultSinkName;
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

                if (sink.Description == driverName || sink.Name == defaultSinkName) {
                    driverSink = sink;

                    break;
                }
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

                if (sinkInput.Proplist.TryGetValue("application.name", out var applicationName) && applicationName == systemName) {
                    systemSinkInput = sinkInput;
            
                    break;
                }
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
        
        // fmod systems have a default name of just FMOD Audio
        // which makes them difficult to differentiate 
        // this makes it easy for the setDriver hook to correlate fmod systems with pulseaudio clients
        var name = extradriverdata == IntPtr.Zero
            ? new Func<string>(() => {
                var value = $"FMOD Audio ({Guid.NewGuid().ToString()})";
    
                extradriverdata = Marshal.StringToHGlobalAnsi(value);
    
                return value;
            })()
            : Marshal.PtrToStringAnsi(extradriverdata)!;
    
        // what the fuck is that ^^^
        // the rust brainrot is too strong
        
        _fmodSystemPtrToName.Add(lowLevelSystem.rawPtr, name);
        
        return orig(self, maxchannels, studioFlags, flags, extradriverdata);
    }

    private static RESULT patch_FMOD_System_getDriverInfo(
        On.FMOD.System.orig_getDriverInfo orig,
        FMOD.System self,
        int id,
        StringBuilder name,
        int namelen,
        out Guid guid,
        out int systemrate,
        out SPEAKERMODE speakermode,
        out int speakermodechannels
    ) {
        var result = orig(
            self,
            id,
            name,
            namelen,
            out guid,
            out systemrate,
            out speakermode,
            out speakermodechannels
        );

        // fmod fails to get good guids on linux
        // use the semideterministic name as one
        if (guid == Guid.Empty)
            guid = new Guid(name.ToString().GetDeterministicHashCode(), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        
        return result;
    }
}