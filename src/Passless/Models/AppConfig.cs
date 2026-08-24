namespace Passless;

/// <summary>
/// Configuração persistida em %AppData%\Passless\config.json.
/// O PIN nunca é armazenado em texto puro — apenas salt + hash PBKDF2.
/// </summary>
public sealed class AppConfig
{
    public string? PinSaltBase64 { get; set; }
    public string? PinHashBase64 { get; set; }
    public int PinIterations { get; set; } = PinHasher.DefaultIterations;

    /// <summary>Nomes de executáveis bloqueados (ex.: chrome.exe).</summary>
    public List<string> BlockedExecutables { get; set; } = new();

    /// <summary>Duração do desbloqueio temporário, em minutos.</summary>
    public int UnlockDurationMinutes { get; set; } = 15;

    public bool StartWithWindows { get; set; }

    public bool HasPinConfigured =>
        !string.IsNullOrWhiteSpace(PinSaltBase64) &&
        !string.IsNullOrWhiteSpace(PinHashBase64);
}
