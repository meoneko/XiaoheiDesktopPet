using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace XiaoheiDesktopPet.UI;

public sealed class ConnectorSectionView : StackPanel
{
    private const double HeadingScale = 1.2;

    private readonly ConnectorViewModel _model;
    private readonly TextBlock _state = SettingsWindow.BuildNote(string.Empty);
    private readonly TextBlock _server = SettingsWindow.BuildNote(string.Empty);
    private readonly TextBlock _message = SettingsWindow.BuildNote(string.Empty);
    private readonly TextBox _path = new()
    {
        IsReadOnly = true,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, SettingsWindow.Gap)
    };
    private readonly StackPanel _notes = new();
    private readonly Button _connect;
    private readonly Button _disconnect;
    private readonly Button _copy;

    public ConnectorSectionView(ConnectorViewModel model)
    {
        _model = model;
        _connect = SettingsWindow.BuildButton(model.ConnectText, () => _ = _model.ConnectAsync());
        _disconnect = SettingsWindow.BuildButton(model.DisconnectText, () => _ = _model.DisconnectAsync());
        _copy = SettingsWindow.BuildButton(model.CopyText, () => _ = _model.CopyAsync());
        _state.FontWeight = FontWeights.Bold;
        AutomationProperties.SetLiveSetting(_state, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(_server, AutomationLiveSetting.Assertive);
        AutomationProperties.SetLiveSetting(_message, AutomationLiveSetting.Assertive);
        AutomationProperties.SetName(_path, model.FileLabel);

        var buttons = new WrapPanel();
        foreach (Button button in new[] { _connect, _disconnect, _copy })
        {
            button.Margin = new Thickness(0, 0, SettingsWindow.Gap, SettingsWindow.Gap);
            buttons.Children.Add(button);
        }

        TextBlock heading = SettingsWindow.BuildNote(model.Heading);
        heading.FontWeight = FontWeights.Bold;
        heading.FontSize *= HeadingScale;
        heading.Margin = new Thickness(0, SettingsWindow.Gap, 0, SettingsWindow.Gap);
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        Children.Add(heading);
        Children.Add(_state);
        Children.Add(_server);
        Children.Add(SettingsWindow.BuildNote(model.Reports));
        Children.Add(SettingsWindow.BuildNote(model.FileLabel));
        Children.Add(_path);
        if (model.Warning is string warning)
        {
            Children.Add(SettingsWindow.BuildNote(warning));
        }

        Children.Add(buttons);
        Children.Add(_message);
        Children.Add(_notes);

        _model.PropertyChanged += OnModelChanged;
        Show();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => Show();

    private void Show()
    {
        Say(_state, _model.StateText);
        Say(_server, _model.ServerText);
        Say(_message, _model.Message);
        _path.Text = _model.FilePath;
        _connect.Content = _model.ConnectText;
        AutomationProperties.SetName(_connect, _model.ConnectText);
        _connect.IsEnabled = _model.CanConnect;
        _disconnect.IsEnabled = _model.CanDisconnect;
        _copy.IsEnabled = _model.CanCopy;
        _notes.Children.Clear();
        foreach (string note in _model.Notes)
        {
            _notes.Children.Add(SettingsWindow.BuildNote(note));
        }
    }

    // Announced only on a change, or a screen reader repeats it at every read.
    private static void Say(TextBlock block, string? text)
    {
        block.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        if (block.Text == (text ?? string.Empty))
        {
            return;
        }

        block.Text = text ?? string.Empty;
        UIElementAutomationPeer.CreatePeerForElement(block)
            .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
