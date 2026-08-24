namespace Passless;

/// <summary>
/// Informações do processo bloqueado detectado pelo monitor.
/// </summary>
public sealed class BlockedAppInfo
{
    public required string ExecutableName { get; init; }
    public string? FilePath { get; init; }
    public int ProcessId { get; init; }
}
