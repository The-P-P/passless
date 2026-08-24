using System.Windows;
using System.Windows.Controls;

namespace Passless;

public partial class SetupPinWindow : Window
{
    private readonly ConfigStore _configStore;

    public SetupPinWindow(ConfigStore configStore)
    {
        _configStore = configStore;
        InitializeComponent();
        PinBox.Focus();
    }

    private void Pin_Changed(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = string.Empty;
        CreateButton.IsEnabled =
            PinHasher.IsValidPinFormat(PinBox.Password) &&
            PinBox.Password == ConfirmBox.Password;
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        var pin = PinBox.Password;
        if (!PinHasher.IsValidPinFormat(pin))
        {
            ErrorText.Text = $"O PIN deve ter {PinHasher.MinPinLength} a {PinHasher.MaxPinLength} dígitos.";
            return;
        }

        if (pin != ConfirmBox.Password)
        {
            ErrorText.Text = "Os PINs não coincidem.";
            return;
        }

        _configStore.SetPin(pin);
        DialogResult = true;
        Close();
    }
}
