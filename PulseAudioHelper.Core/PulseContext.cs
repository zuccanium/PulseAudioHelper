using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Celeste.Mod.PulseAudioHelper.Core.Structs;
using TerraFX.Interop;

namespace Celeste.Mod.PulseAudioHelper.Core;

public unsafe class PulseContext : IDisposable {
    public class DiveResult<T> {
        public T Value { get; set; } = default!;
    }

    public class Diver {}

    public class Diver<T> : Diver {
        public required DiveResult<T> Result { get; set; }
    }

    public record struct ListItemPacket<T>(T? Item, bool IsLast);
    
    private class StateChangeInfoDiver : Diver<ContextState>;
    private class SinkInfoReceivedDiver : Diver<ListItemPacket<SinkInfo>>;
    private class SinkInputInfoReceivedDiver : Diver<ListItemPacket<SinkInputInfo>>;
    private class ServerInfoDiver : Diver<ServerInfo>;

    private class MoveSinkInputDiver : Diver;
    
    public class MainloopContext {
        private PulseContext _context;

        public MainloopContext(PulseContext context) {
            _context = context;
        }

        public Diver WaitForStateChange(out DiveResult<ContextState> state)
            => new StateChangeInfoDiver { Result = state = new() };

        public Diver WaitForSinkInfo(out DiveResult<ListItemPacket<SinkInfo>> sinkInfo)
            => new SinkInfoReceivedDiver { Result = sinkInfo = new() };

        public Diver WaitForSinkInputInfo(out DiveResult<ListItemPacket<SinkInputInfo>> sinkInputInfo)
            => new SinkInputInfoReceivedDiver { Result = sinkInputInfo = new() };

        public Diver WaitForServerInfo(out DiveResult<ServerInfo> serverInfo)
            => new ServerInfoDiver { Result = serverInfo = new() };

        public Diver WaitForMoveSinkInput()
            => new MoveSinkInputDiver();
    }
    
    private nint _mainloop;
    private nint _ctx;
    
    private static Dictionary<nint, PulseContext> _contexts = [];

    private IEnumerator<Diver>? _enumerator;
    private Diver? _currentWaitInstruction;

    public PulseContext(string name) {
        _mainloop = Pulse.pa_mainloop_new();
        
        var mainloopApiPtr = Pulse.pa_mainloop_get_api(_mainloop);
        var lowLevelName = (sbyte*)Marshal.StringToHGlobalAnsi(name);

        _ctx = Pulse.pa_context_new(mainloopApiPtr, lowLevelName);
        
        _contexts[_ctx] = this;
        
        Pulse.pa_context_set_state_callback(_ctx, &StateCallback, null);

        if (Pulse.pa_context_connect(_ctx, null, 0, null) != 0)
            throw new Exception($"Failed to connect: {GetError()}");
    }
    
    public void Dispose() {
        Pulse.pa_signal_done();
        Pulse.pa_mainloop_free(_mainloop);
        
        _contexts.Remove(_ctx);
    }

    public int Run(Func<MainloopContext, IEnumerator<Diver>> func) {
        var context = new MainloopContext(this);
        
        _enumerator = func(context);

        ResumeEnumerator();
        
        var retval = 0;

        if (Pulse.pa_mainloop_run(_mainloop, &retval) < 0)
            throw new Exception("mainloop failed!");
        
        // finish
        Pulse.pa_context_disconnect(_ctx);
        Pulse.pa_context_unref(_ctx);
        
        Pulse.pa_signal_done();
        Pulse.pa_mainloop_free(_mainloop);

        return retval;
    }

    public void GetSinkInfoList()
        => Pulse.pa_context_get_sink_info_list(_ctx, &SinkInfoCallback, null);

    public void GetSinkInputInfoList()
        => Pulse.pa_context_get_sink_input_info_list(_ctx, &SinkInputInfoCallback, null);

    public void GetServerInfo()
        => Pulse.pa_context_get_server_info(_ctx, &ServerInfoCallback, null);

    public void MoveSinkInput(uint sinkInputIndex, uint targetSinkIndex)
        => Pulse.pa_context_move_sink_input_by_index(_ctx, sinkInputIndex, targetSinkIndex, &SimpleCallback, null);
    
    private void ResumeEnumerator() {
        if (_enumerator is null)
            return;
        
        if (!_enumerator.MoveNext())
            Pulse.pa_mainloop_quit(_mainloop, 0);
        
        _currentWaitInstruction = _enumerator.Current;
    }

    [UnmanagedCallersOnly]
    private static void SimpleCallback(nint ctx, int success, void* userdata) {
        var instance = _contexts[ctx];

        if (success != 1)
            throw new Exception(instance.GetError());
        
        if (instance._currentWaitInstruction is MoveSinkInputDiver)
            instance.ResumeEnumerator();
    }
    
    [UnmanagedCallersOnly]
    private static void StateCallback(nint ctx, void* userdata) {
        var state = Pulse.pa_context_get_state(ctx);
        var instance = _contexts[ctx];

        if (instance._currentWaitInstruction is not StateChangeInfoDiver diver)
            return;

        diver.Result.Value = (ContextState)state;
        
        instance.ResumeEnumerator();
    }

    [UnmanagedCallersOnly]
    private static void SinkInfoCallback(nint ctx, pa_sink_info* info, int isLast, void* userdata) {
        var instance = _contexts[ctx];

        if (instance._currentWaitInstruction is not SinkInfoReceivedDiver diver)
            return;

        diver.Result.Value = new ListItemPacket<SinkInfo>(info != null ? SinkInfo.FromRaw(info) : null, isLast == 1);
        
        instance.ResumeEnumerator();
    }

    [UnmanagedCallersOnly]
    private static void SinkInputInfoCallback(nint ctx, pa_sink_input_info* info, int isLast, void* userData) {
        var instance = _contexts[ctx];

        if (instance._currentWaitInstruction is not SinkInputInfoReceivedDiver diver)
            return;
        
        diver.Result.Value = new ListItemPacket<SinkInputInfo>(info != null ? SinkInputInfo.FromRaw(info) : null, isLast == 1);
        
        instance.ResumeEnumerator();
    }
    
    [UnmanagedCallersOnly]
    private static void ServerInfoCallback(nint ctx, pa_server_info* info, void* userdata) {
        var instance = _contexts[ctx];

        if (instance._currentWaitInstruction is not ServerInfoDiver diver)
            return;

        diver.Result.Value = ServerInfo.FromRaw(info);
        
        instance.ResumeEnumerator();
    }

    private string? GetError()
        => Marshal.PtrToStringAnsi((IntPtr)Pulse.pa_strerror(Pulse.pa_context_errno(_ctx)));
}