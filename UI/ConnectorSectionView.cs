using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using XiaoheiDesktopPet.Services;
using XiaoheiDesktopPet.UI.Theme;

namespace XiaoheiDesktopPet.UI;

public sealed class ConnectorSectionView : StackPanel
{
    private const string DetailsExpanderTitle = "Chi tiết cấu hình";

    private readonly ConnectorViewModel _model;
    private readonly TextBlock _state = new()
    {
        FontSize = 11.5,
        FontWeight = FontWeights.SemiBold,
        TextWrapping = TextWrapping.Wrap
    };
    private readonly Border _statePill;
    private readonly TextBlock _server = SettingsControlFactory.BuildNote(string.Empty);
    private readonly TextBlock _message = SettingsControlFactory.BuildNote(string.Empty);
    private readonly TextBox _path = new()
    {
        IsReadOnly = true,
        TextWrapping = TextWrapping.Wrap,
        VerticalContentAlignment = VerticalAlignment.Center
    };
    private readonly StackPanel _notes = new();
    private readonly Button _connect;
    private readonly Button _disconnect;
    private readonly Button _copy;

    public ConnectorSectionView(ConnectorViewModel model)
    {
        _model = model;
        _statePill = BuildStatePill(_state);
        _connect = SettingsControlFactory.BuildButton(model.ConnectText, () => _ = _model.ConnectAsync());
        _connect.SetResourceReference(FrameworkElement.StyleProperty, FluentThemeKeys.PrimaryButtonStyle);
        _disconnect = SettingsControlFactory.BuildButton(model.DisconnectText, () => _ = _model.DisconnectAsync());
        _copy = SettingsControlFactory.BuildButton(model.CopyText, () => _ = _model.CopyAsync());

        AutomationProperties.SetLiveSetting(_state, AutomationLiveSetting.Polite);
        AutomationProperties.SetLiveSetting(_server, AutomationLiveSetting.Assertive);
        AutomationProperties.SetLiveSetting(_message, AutomationLiveSetting.Assertive);
        AutomationProperties.SetName(_path, model.FileLabel);
        _server.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.WarningTextBrush);
        _message.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);

        Children.Add(BuildSummaryRow());
        Children.Add(_server);
        Children.Add(_message);
        Children.Add(BuildDetailsExpander());

        _model.PropertyChanged += OnModelChanged;
        Show();
    }

    private static Border BuildStatePill(TextBlock stateText) => new()
    {
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(9, 2, 9, 2),
        Margin = new Thickness(SettingsWindow.Gap, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = stateText
    };

    private DockPanel BuildSummaryRow()
    {
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(12, 0, 0, 0)
        };
        _connect.Margin = new Thickness(0, 0, SettingsWindow.Gap, 0);
        actions.Children.Add(_connect);
        actions.Children.Add(_disconnect);
        DockPanel.SetDock(actions, Dock.Right);

        var heading = new TextBlock
        {
            Text = _model.Heading,
            FontWeight = FontWeights.SemiBold,
            FontSize = 13.5,
            VerticalAlignment = VerticalAlignment.Center
        };
        heading.SetResourceReference(TextBlock.ForegroundProperty, FluentThemeKeys.TextPrimaryBrush);
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);

        var titleRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        titleRow.Children.Add(heading);
        titleRow.Children.Add(_statePill);

        var info = new StackPanel();
        info.Children.Add(titleRow);
        info.Children.Add(SettingsControlFactory.BuildNote(_model.Reports));

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        row.Children.Add(actions);
        row.Children.Add(info);
        return row;
    }

    private Expander BuildDetailsExpander()
    {
        _copy.Margin = new Thickness(SettingsWindow.Gap, 0, 0, 0);
        DockPanel.SetDock(_copy, Dock.Right);

        var pathRow = new DockPanel { Margin = new Thickness(0, 0, 0, SettingsWindow.Gap) };
        pathRow.Children.Add(_copy);
        pathRow.Children.Add(_path);

        var body = new StackPanel();
        body.Children.Add(SettingsControlFactory.BuildNote(_model.FileLabel));
        body.Children.Add(pathRow);
        if (_model.Warning is string warning)
        {
            body.Children.Add(SettingsControlFactory.BuildNote(warning));
        }

        body.Children.Add(_notes);

        var expander = new Expander
        {
            Header = DetailsExpanderTitle,
            IsExpanded = false,
            Margin = new Thickness(0, 4, 0, 4),
            Content = body
        };
        expander.SetResourceReference(Control.BackgroundProperty, FluentThemeKeys.CardSubtleBrush);
        AutomationProperties.SetName(expander, DetailsExpanderTitle);
        return expander;
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => Show();

    private void Show()
    {
        Say(_state, _model.StateText);
        _statePill.Visibility = _state.Visibility;
        UpdateStatePillColors();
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
            _notes.Children.Add(SettingsControlFactory.BuildNote(note));
        }
    }

    private void UpdateStatePillColors()
    {
        (string backgroundKey, string foregroundKey) = _model.State switch
        {
            ConnectorState.Connected => (FluentThemeKeys.SuccessBackgroundBrush, FluentThemeKeys.SuccessBrush),
            ConnectorState.Unreadable => (FluentThemeKeys.DangerBackgroundBrush, FluentThemeKeys.DangerBrush),
            ConnectorState.OtherFolder or ConnectorState.OutOfDate or ConnectorState.NameTaken =>
                (FluentThemeKeys.WarningBackgroundBrush, FluentThemeKeys.WarningTextBrush),
            _ => (FluentThemeKeys.CardSubtleBrush, FluentThemeKeys.TextSecondaryBrush)
        };
        _statePill.SetResourceReference(Border.BackgroundProperty, backgroundKey);
        _state.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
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
