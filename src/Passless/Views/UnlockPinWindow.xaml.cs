using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Passless;

public partial class UnlockPinWindow : Window
{
    private static readonly HashSet<string> OpenFor =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConfigStore _configStore;
    private readonly string? _executableName;
    private string _pinBuffer = string.Empty;

    public UnlockPinWindow(ConfigStore configStore, string? executableName, string? customTitle = null)
    {
        _configStore = configStore;
        _executableName = executableName;

        InitializeComponent();

        if (!string.IsNullOrWhiteSpace(customTitle))
        {
            TitleText.Text = customTitle;
            SubtitleText.Text = "Confirme o PIN para continuar.";
        }
        else if (!string.IsNullOrWhiteSpace(executableName))
        {
            TitleText.Text = $"{executableName} bloqueado";
            SubtitleText.Text = "Digite o PIN para abrir. Ao fechar o app, será pedido de novo.";
        }

        Closed += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_executableName))
                OpenFor.Remove(_executableName);
        };

        Loaded += (_, _) => PinBox.Focus();
    }

    /// <summary>
    /// Marca atomicamente que já existe diálogo de PIN para o executável.
    /// Retorna false se já estiver aberto.
    /// </summary>
    public static bool TryMarkOpen(string executableName) =>
        OpenFor.Add(executableName);

    public static bool IsOpenFor(string executableName) =>
        OpenFor.Contains(executableName);

    private void Digit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn)
            return;
        AppendDigit(btn.Content?.ToString() ?? string.Empty);
    }

    private void AppendDigit(string digit)
    {
        if (digit.Length != 1 || digit[0] < '0' || digit[0] > '9')
            return;
        if (_pinBuffer.Length >= PinHasher.MaxPinLength)
            return;

        _pinBuffer += digit;
        PinBox.Password = _pinBuffer;
        ErrorText.Text = string.Empty;
    }

    private void Backspace_Click(object sender, RoutedEventArgs e)
    {
        if (_pinBuffer.Length == 0)
            return;
        _pinBuffer = _pinBuffer[..^1];
        PinBox.Password = _pinBuffer;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => TryUnlock();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            TryUnlock();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Back)
        {
            Backspace_Click(sender, e);
            e.Handled = true;
            return;
        }

        var digit = KeyToDigit(e.Key);
        if (digit != null)
        {
            AppendDigit(digit);
            e.Handled = true;
        }
    }

    private void TryUnlock()
    {
        // Aceita digitação pelo teclado numérico on-screen OU pelo PasswordBox.
        var pin = string.IsNullOrEmpty(_pinBuffer) ? PinBox.Password : _pinBuffer;

        if (!PinHasher.IsValidPinFormat(pin))
        {
            ErrorText.Text = "PIN inválido.";
            return;
        }

        if (!_configStore.VerifyPin(pin))
        {
            ErrorText.Text = "PIN incorreto.";
            _pinBuffer = string.Empty;
            PinBox.Password = string.Empty;
            return;
        }

        DialogResult = true;
        Close();
    }

    private static string? KeyToDigit(Key key) => key switch
    {
        Key.D0 or Key.NumPad0 => "0",
        Key.D1 or Key.NumPad1 => "1",
        Key.D2 or Key.NumPad2 => "2",
        Key.D3 or Key.NumPad3 => "3",
        Key.D4 or Key.NumPad4 => "4",
        Key.D5 or Key.NumPad5 => "5",
        Key.D6 or Key.NumPad6 => "6",
        Key.D7 or Key.NumPad7 => "7",
        Key.D8 or Key.NumPad8 => "8",
        Key.D9 or Key.NumPad9 => "9",
        _ => null
    };
}
