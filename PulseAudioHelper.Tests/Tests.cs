using Celeste.Mod.PulseAudioHelper.Core;
using Celeste.Mod.PulseAudioHelper.Core.Structs;
using TerraFX.Interop;

namespace Celeste.Mod.PulseAudioHelper.Tests;

public class Tests {
    [Fact]
    public void ExitingWorks() {
        var ctx = new PulseContext("buh");

        IEnumerator<PulseContext.Diver> Zorg(PulseContext.MainloopContext loop) {
            yield break;
        }
        
        ctx.Run(Zorg);
        
        Assert.True(true);
    }
    
    [Fact]
    public void MovingWorks() {
        var ctx = new PulseContext("buh");

        IEnumerator<PulseContext.Diver> Zorg(PulseContext.MainloopContext loop) {
            while (true) {
                yield return loop.WaitForStateChange(out var result);

                if (result.Value == ContextState.Ready)
                    break;
            }
            
            var sinks = new List<SinkInfo>();
            var sinkInputs = new List<SinkInputInfo>();

            // collect all the sinks
            ctx.GetSinkInfoList();
            
            while (true) {
                yield return loop.WaitForSinkInfo(out var result);
                
                if (result.Value.IsLast)
                    break;
                
                sinks.Add(result.Value.Item!);
            }

            // collect all the sink inputs
            ctx.GetSinkInputInfoList();

            while (true) {
                yield return loop.WaitForSinkInputInfo(out var result);
                
                if (result.Value.IsLast)
                    break;
                
                sinkInputs.Add(result.Value.Item!);
            }
            
            var celesteFmodSinkInputs = sinkInputs
                .Where(sinkInput
                    => sinkInput.Proplist.GetValueOrDefault("application.process.binary") == "Celeste"
                    && sinkInput.Proplist.GetValueOrDefault("application.name") == "FMOD Audio"
                );

            if (celesteFmodSinkInputs.ToArray() is not [.., { } musicSinkInput, { } sfxSinkInput])
                throw new Exception("???");
            
            if (sinks.FirstOrDefault(sink => sink.Name == "celeste_music_virtual_cable_sink") is not { } musicSink)
                throw new Exception("????");
            
            if (sinks.FirstOrDefault(sink => sink.Name == "celeste_sfx_virtual_cable_sink") is not { } sfxSink)
                throw new Exception("????");
            
            ctx.MoveSinkInput(musicSinkInput.Index, musicSink.Index);
            yield return loop.WaitForMoveSinkInput();
            
            ctx.MoveSinkInput(sfxSinkInput.Index, sfxSink.Index);
            yield return loop.WaitForMoveSinkInput();
        }
        
        ctx.Run(Zorg);
    }
}