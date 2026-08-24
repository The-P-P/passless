using System.IO;
using System.Windows;

namespace Passless;

public partial class SettingsWindow : Window
{
    private readonly ConfigStore _configStore;
    private readonly UnlockService _unlockService;

    public SettingsWindow(ConfigStore configStore, UnlockService unlockService)
    {
        _configStore = configStore;
        _unlockService = unlockService;
        InitializeComponent();
        LoadUi();
    }

    private void LoadUi()
    {
        var config = _configStore.Load();
        BlockedList.Items.Clear();
        foreach (var exe in config.BlockedExecutables)
            BlockedList.Items.Add(exe);

        StartupCheck.IsChecked = config.StartWithWindows || StartupService.IsEnabled();
    }

    private void ChangePin_Click(object sender, RoutedEventArgs e)
    {
        PinStatusText.Text = string.Empty;
        var current = CurrentPinBox.Password;
        var next = NewPinBox.Password;
        var confirm = ConfirmNewPinBox.Password;

        if (!_configStore.VerifyPin(current))
        {
            PinStatusText.Text = "PIN atual incorreto.";
            PinStatusText.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
            return;
        }

        if (!PinHasher.IsValidPinFormat(next))
        {
            PinStatusText.Text = $"Novo PIN deve ter {PinHasher.MinPinLength}–{PinHasher.MaxPinLength} dígitos.";
            PinStatusText.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
            return;
        }

        if (next != confirm)
        {
            PinStatusText.Text = "A confirmação não coincide.";
            PinStatusText.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
            return;
        }

        _configStore.SetPin(next);
        CurrentPinBox.Password = string.Empty;
        NewPinBox.Password = string.Empty;
        ConfirmNewPinBox.Password = string.Empty;
        PinStatusText.Text = "PIN atualizado.";
        PinStatusText.Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush");
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Executáveis (*.exe)|*.exe|Todos os arquivos (*.*)|*.*",
            Title = "Selecionar aplicativo para bloquear"
        };

        if (dialog.ShowDialog() == true)
            ExeNameBox.Text = Path.GetFileName(dialog.FileName);
    }

    private void AddApp_Click(object sender, RoutedEventArgs e)
    {
        var name = ConfigStore.NormalizeExecutableName(ExeNameBox.Text);
        if (string.IsNullOrWhiteSpace(name))
        {
            System.Windows.MessageBox.Show(
                "Informe o nome do executável (ex.: discord.exe).",
                "Passless",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (name.Equals("passless.exe", StringComparison.OrdinalIgnoreCase))
        {
            System.Windows.MessageBox.Show(
                "Não é possível bloquear o próprio Passless.",
                "Passless",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        var config = _configStore.Load();
        if (!config.BlockedExecutables.Any(x =>
                x.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            config.BlockedExecutables.Add(name);
            _configStore.Save(config);
            // Novo bloqueio: revoga unlock anterior se existir.
            _unlockService.Revoke(name);
        }

        ExeNameBox.Text = string.Empty;
        LoadUi();
    }

    private void RemoveApp_Click(object sender, RoutedEventArgs e)
    {
        if (BlockedList.SelectedItem is not string name)
            return;

        var config = _configStore.Load();
        config.BlockedExecutables.RemoveAll(x =>
            x.Equals(name, StringComparison.OrdinalIgnoreCase));
        _configStore.Save(config);
        _unlockService.Revoke(name);
        LoadUi();
    }

    private void SaveOptions_Click(object sender, RoutedEventArgs e)
    {
        OptionsStatusText.Text = string.Empty;

        var startWithWindows = StartupCheck.IsChecked == true;
        var config = _configStore.Load();
        config.StartWithWindows = startWithWindows;
        _configStore.Save(config);

        try
        {
            StartupService.SetEnabled(startWithWindows);
        }
        catch (Exception ex)
        {
            OptionsStatusText.Text = $"Não foi possível atualizar o início automático: {ex.Message}";
            OptionsStatusText.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
            return;
        }

        OptionsStatusText.Text = "Opções salvas.";
        OptionsStatusText.Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
