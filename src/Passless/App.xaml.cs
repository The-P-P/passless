using System.IO;
using System.Windows;

namespace Passless;

/// <summary>
/// Ponto de entrada do Passless. Garante instância única, configura a bandeja
/// e inicia o monitoramento de processos após o PIN estar cadastrado.
/// </summary>
public partial class App : System.Windows.Application
{
    private const string MutexName = "Global\\Passless_SingleInstance_Mutex";

    private Mutex? _mutex;
    private TrayIconService? _tray;
    private ProcessMonitor? _monitor;
    private UnlockService? _unlockService;
    private ConfigStore? _configStore;
    private bool _settingsOpen;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "O Passless já está em execução.",
                "Passless",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Evita encerrar o processo ao fechar janelas de diálogo (config / PIN).
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _configStore = new ConfigStore();
        var config = _configStore.Load();

        _unlockService = new UnlockService();
        _tray = new TrayIconService(
            onOpenSettings: OpenSettings,
            onExit: RequestExit);

        // Primeiro uso: obrigar cadastro do PIN antes de monitorar.
        if (!config.HasPinConfigured)
        {
            var setup = new SetupPinWindow(_configStore);
            var result = setup.ShowDialog();
            if (result != true)
            {
                Shutdown();
                return;
            }
            config = _configStore.Load();
        }

        // Garante consistência entre config e registro de inicialização.
        try
        {
            StartupService.SetEnabled(config.StartWithWindows);
        }
        catch
        {
            // Não impede o app de iniciar se o registro falhar.
        }

        _monitor = new ProcessMonitor(
            _configStore,
            _unlockService,
            OnBlockedAppDetected);
        _monitor.Start();

        _tray.ShowBalloon(
            "Passless ativo",
            "O monitoramento de aplicativos está em execução.");
    }

    private void OnBlockedAppDetected(BlockedAppInfo info)
    {
        // BeginInvoke: o monitor continua encerrando novas tentativas enquanto o PIN é pedido.
        Dispatcher.BeginInvoke(() =>
        {
            // Evita múltiplas janelas de PIN para o mesmo executável.
            if (!UnlockPinWindow.TryMarkOpen(info.ExecutableName))
                return;

            var window = new UnlockPinWindow(_configStore!, info.ExecutableName);
            var ok = window.ShowDialog() == true;
            if (!ok)
                return;

            // Liberação só nesta sessão (enquanto o app estiver aberto).
            _unlockService!.GrantSessionAccess(info.ExecutableName);

            // Relança o aplicativo desbloqueado, se soubermos o caminho.
            if (!string.IsNullOrWhiteSpace(info.FilePath) && File.Exists(info.FilePath))
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = info.FilePath,
                        UseShellExecute = true
                    });
                }
                catch
                {
                    // Relançamento é best-effort; o unlock já foi concedido.
                }
            }
        });
    }

    private void OpenSettings()
    {
        if (_settingsOpen)
            return;

        _settingsOpen = true;
        try
        {
            var window = new SettingsWindow(_configStore!, _unlockService!);
            window.ShowDialog();
        }
        finally
        {
            _settingsOpen = false;
        }
    }

    private void RequestExit()
    {
        var confirm = new UnlockPinWindow(_configStore!, null, "Digite o PIN para sair do Passless");
        if (confirm.ShowDialog() != true)
            return;

        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _monitor?.Dispose();
        _tray?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
