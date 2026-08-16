using System.Runtime.InteropServices;
using Celeste.Mod.PulseAudioHelper.Core.Helpers;
using TerraFX.Interop;

namespace Celeste.Mod.PulseAudioHelper.Core.Structs;

public record ServerInfo {
    public required string UserName { get; init; }
    public required string HostName { get; init; }
    public required string ServerVersion { get; init; }
    public required string ServerName { get; init; }
    public required string DefaultSinkName { get; init; }
    public required string DefaultSourceName { get; init; }

    public static unsafe ServerInfo FromRaw(pa_server_info* raw)
        => new() {
            UserName = StringHelper.FromCString(raw->user_name),
            HostName = StringHelper.FromCString(raw->host_name),
            ServerVersion = StringHelper.FromCString(raw->server_version),
            ServerName = StringHelper.FromCString(raw->server_name),
            DefaultSinkName = StringHelper.FromCString(raw->default_sink_name),
            DefaultSourceName = StringHelper.FromCString(raw->default_source_name),
        };
}