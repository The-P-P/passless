using System.Diagnostics;

namespace Passless;

/// <summary>
/// Monitora processos do usuário e encerra executáveis bloqueados
/// que não tenham sessão de unlock ativa (PIN nesta abertura).
/// </summary>
public sealed class ProcessMonitor : IDisposable
{
    private readonly ConfigStore _configStore;
    private readonly UnlockService _unlockService;
    private readonly Action<BlockedAppInfo> _onBlocked;
    private readonly HashSet<string> _ownNames;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public ProcessMonitor(
        ConfigStore configStore,
        UnlockService unlockService,
        Action<BlockedAppInfo> onBlocked)
    {
        _configStore = configStore;
        _unlockService = unlockService;
        _onBlocked = onBlocked;

        // Nunca bloquear o próprio Passless.
        _ownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "passless.exe",
            ConfigStore.NormalizeExecutableName(Process.GetCurrentProcess().ProcessName)
        };
    }

    public void Start()
    {
        if (_cts != null)
            return;

        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => RunAsync(_cts.Token));
    }

    public void Dispose()
    {
        _cts?.Cancel();
        try
        {
            _loop?.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
            // Ignora cancelamento/timeout no shutdown.
        }
        _cts?.Dispose();
        _cts = null;
    }

    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                ScanOnce();
            }
            catch
            {
                // Continua o loop mesmo se uma varredura falhar.
            }

            try
            {
                await Task.Delay(250, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void ScanOnce()
    {
        var config = _configStore.Load();
        if (config.BlockedExecutables.Count == 0)
            return;

        var blocked = new HashSet<string>(
            config.BlockedExecutables.Select(ConfigStore.NormalizeExecutableName),
            StringComparer.OrdinalIgnoreCase);

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch
        {
            return;
        }

        var runningBlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var process in processes)
        {
            try
            {
                using (process)
                {
                    string exeName;
                    try
                    {
                        exeName = ConfigStore.NormalizeExecutableName(process.ProcessName);
                    }
                    catch
                    {
                        continue;
                    }

                    if (_ownNames.Contains(exeName))
                        continue;

                    if (!blocked.Contains(exeName))
                        continue;

                    runningBlocked.Add(exeName);

                    if (_unlockService.IsUnlocked(exeName))
                        continue;

                    string? filePath = null;
                    try
                    {
                        filePath = process.MainModule?.FileName;
                    }
                    catch
                    {
                        // Processos de outros usuários / protegidos podem negar MainModule.
                    }

                    var info = new BlockedAppInfo
                    {
                        ExecutableName = exeName,
                        FilePath = filePath,
                        ProcessId = process.Id
                    };

                    TryKill(process);
                    _onBlocked(info);
                }
            }
            catch
            {
                // Processo pode ter terminado entre GetProcesses e o acesso.
            }
        }

        // Se o usuário fechou o app, a próxima abertura pedirá o PIN de novo.
        _unlockService.SyncWithRunningProcesses(runningBlocked);
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch
            {
                // Sem privilégio ou processo já encerrado.
            }
        }
    }
}
