namespace Passless;

/// <summary>
/// Controla desbloqueios por sessão: após o PIN, o app fica liberado
/// apenas enquanto estiver em execução. Ao fechar (ou reiniciar o PC),
/// a próxima abertura pedirá o PIN de novo.
/// </summary>
public sealed class UnlockService
{
    /// <summary>Tempo para o processo iniciar após o PIN, antes de considerar a sessão encerrada.</summary>
    private static readonly TimeSpan LaunchGrace = TimeSpan.FromSeconds(8);

    private readonly HashSet<string> _sessionUnlocked =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _graceUntilUtc =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();

    /// <summary>
    /// Libera o executável até que ele pare de rodar (sessão atual).
    /// </summary>
    public void GrantSessionAccess(string executableName)
    {
        executableName = ConfigStore.NormalizeExecutableName(executableName);
        lock (_sync)
        {
            _sessionUnlocked.Add(executableName);
            _graceUntilUtc[executableName] = DateTime.UtcNow.Add(LaunchGrace);
        }
    }

    public bool IsUnlocked(string executableName)
    {
        executableName = ConfigStore.NormalizeExecutableName(executableName);
        lock (_sync)
        {
            return _sessionUnlocked.Contains(executableName);
        }
    }

    /// <summary>
    /// Mantém unlock só para apps ainda em execução (ou dentro da janela de lançamento).
    /// </summary>
    public void SyncWithRunningProcesses(IReadOnlyCollection<string> runningExecutableNames)
    {
        var running = new HashSet<string>(
            runningExecutableNames.Select(ConfigStore.NormalizeExecutableName),
            StringComparer.OrdinalIgnoreCase);

        lock (_sync)
        {
            var now = DateTime.UtcNow;
            var toRevoke = new List<string>();

            foreach (var exe in _sessionUnlocked)
            {
                if (running.Contains(exe))
                    continue;

                if (_graceUntilUtc.TryGetValue(exe, out var grace) && now <= grace)
                    continue;

                toRevoke.Add(exe);
            }

            foreach (var exe in toRevoke)
            {
                _sessionUnlocked.Remove(exe);
                _graceUntilUtc.Remove(exe);
            }
        }
    }

    public void Revoke(string executableName)
    {
        executableName = ConfigStore.NormalizeExecutableName(executableName);
        lock (_sync)
        {
            _sessionUnlocked.Remove(executableName);
            _graceUntilUtc.Remove(executableName);
        }
    }

    public void RevokeAll()
    {
        lock (_sync)
        {
            _sessionUnlocked.Clear();
            _graceUntilUtc.Clear();
        }
    }
}
