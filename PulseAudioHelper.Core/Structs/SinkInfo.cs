using Celeste.Mod.PulseAudioHelper.Core.Helpers;
using TerraFX.Interop;

namespace Celeste.Mod.PulseAudioHelper.Core.Structs;

public record SinkInfo {
    public required string Name { get; init; }
    public required uint Index { get; init; }
    public required string Description { get; init; }
    public required Proplist Proplist { get; init; }

    public static unsafe SinkInfo FromRaw(pa_sink_info* raw)
        => new() {
            Name = StringHelper.FromCString(raw->name),
            Index = raw->index,
            Description = StringHelper.FromCString(raw->description),
            Proplist = Proplist.FromRaw(raw->proplist)
        };
}