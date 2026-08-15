using Celeste.Mod.PulseAudioHelper.Core.Helpers;
using TerraFX.Interop;

namespace Celeste.Mod.PulseAudioHelper.Core.Structs;

public record SinkInputInfo {
    public required uint Index { get; init; }
    public required string Name { get; init; }
    public required uint Sink { get; init; }
    public required Proplist Proplist { get; init; }

    public static unsafe SinkInputInfo FromRaw(pa_sink_input_info* raw)
        => new() {
            Index = raw->index,
            Name = StringHelper.FromCString(raw->name),
            Sink = raw->sink,
            Proplist = Proplist.FromRaw(raw->proplist)
        };
}