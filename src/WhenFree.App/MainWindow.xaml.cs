using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Storage.Pickers;
using WhenFree.App.Infrastructure;
using WhenFree.App.ViewModels;
using WhenFree.Core.Models;

namespace WhenFree.App;

public sealed partial class MainWindow : Window
{
    private readonly Grid OperationsView = new();
    private readonly Grid SettingsView = new();
    private readonly Button OperationsNavButton = new();
    private readonly Button SettingsNavButton = new();
    private readonly ToggleButton AllFilterButton = new();
    private readonly ToggleButton WaitingFilterButton = new();
    private readonly ToggleButton CompletedFilterButton = new();
    private readonly ToggleButton FailedFilterButton = new();
    private readonly ListView OperationsList = new();
    private readonly StackPanel EmptyState = new();
    private readonly ToggleSwitch StartupToggle = new();
    private readonly ToggleSwitch NotificationsToggle = new();
    private readonly ToggleSwitch TrayToggle = new();
    private readonly NumberBox CheckIntervalBox = new();
    private readonly NumberBox MaxRetryBox = new();
    private readonly App _app;
    private readonly TrayIcon _tray;
    private readonly DispatcherTimer _refreshTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private AppSettings _settings = new();
    private string _filter = "All";
    private bool _loadingSettings = true;

    public MainWindow(App app)
    {
        _app = app;
        InitializeComponent();
        BuildUi();
        OperationsNavButton.Click += OperationsNavButton_Click;
        SettingsNavButton.Click += SettingsNavButton_Click;
        AllFilterButton.Click += FilterButton_Click;
        WaitingFilterButton.Click += FilterButton_Click;
        CompletedFilterButton.Click += FilterButton_Click;
        FailedFilterButton.Click += FilterButton_Click;
        StartupToggle.Toggled += Setting_Toggled;
        NotificationsToggle.Toggled += Setting_Toggled;
        TrayToggle.Toggled += Setting_Toggled;
        CheckIntervalBox.ValueChanged += NumberSetting_ValueChanged;
        MaxRetryBox.ValueChanged += NumberSetting_ValueChanged;
        Title = "WhenFree";
        SystemBackdrop = new Microsoft.UI.Xaml.Media.MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var appWindow = AppWindow.GetFromWindowId(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd));
        appWindow.Resize(new SizeInt32(820, 680));
        appWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "WhenFree.ico"));
        appWindow.Closing += AppWindow_Closing;
        _tray = new TrayIcon(this, () => _app.ShowMainWindow(), () => _app.ShowMainWindow(true), _app.ExitCompletely);

        _app.Queue.Changed += Queue_Changed;
        _refreshTimer.Tick += async (_, _) => await ReloadAsync();
        _refreshTimer.Start();
        _ = LoadSettingsAsync();
        _ = ReloadAsync();
    }

    private void BuildUi()
    {
        var root = new Grid { Background = Brush(17, 17, 19), RequestedTheme = ElementTheme.Dark };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Grid { Padding = new Thickness(28, 12, 28, 12), BorderBrush = Brush(48, 48, 54), BorderThickness = new Thickness(0, 0, 0, 1) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new Image { Width = 36, Height = 36, Source = new BitmapImage(new Uri("ms-appx:///Assets/WhenFree.png")) });
        brand.Children.Add(new TextBlock { Text = "WhenFree", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        header.Children.Add(brand);
        OperationsNavButton.Content = "Operations";
        SettingsNavButton.Content = "Settings";
        OperationsNavButton.Padding = SettingsNavButton.Padding = new Thickness(14, 7, 14, 7);
        var headerNav = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        headerNav.Children.Add(OperationsNavButton); headerNav.Children.Add(SettingsNavButton);
        Grid.SetColumn(headerNav, 1); header.Children.Add(headerNav);
        root.Children.Add(header);

        var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        ConfigureFilter(AllFilterButton, "All", true);
        ConfigureFilter(WaitingFilterButton, "Waiting", false);
        ConfigureFilter(CompletedFilterButton, "Completed", false);
        ConfigureFilter(FailedFilterButton, "Failed", false);
        filters.Children.Add(AllFilterButton); filters.Children.Add(WaitingFilterButton); filters.Children.Add(CompletedFilterButton); filters.Children.Add(FailedFilterButton);

        EmptyState.HorizontalAlignment = HorizontalAlignment.Center;
        EmptyState.VerticalAlignment = VerticalAlignment.Center;
        EmptyState.Spacing = 10;
        EmptyState.Children.Add(new FontIcon { Glyph = "\uE8B7", FontSize = 42, Foreground = Brush(85, 85, 96) });
        EmptyState.Children.Add(new TextBlock { Text = "Nothing here yet", FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        EmptyState.Children.Add(new TextBlock { Text = "Use the Explorer context menu to queue an operation.", Foreground = Brush(141, 141, 151) });

        var operationsLayout = new Grid { Padding = new Thickness(28, 24, 28, 28) };
        operationsLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        operationsLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        operationsLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var heading = new StackPanel();
        heading.Children.Add(new TextBlock { Text = "Operations", FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        heading.Children.Add(new TextBlock { Text = "Files WhenFree is watching for you.", Foreground = Brush(168, 168, 176), Margin = new Thickness(0, 5, 0, 0) });
        operationsLayout.Children.Add(heading);
        filters.Margin = new Thickness(0, 22, 0, 16); Grid.SetRow(filters, 1); operationsLayout.Children.Add(filters);
        var listLayer = new Grid(); Grid.SetRow(listLayer, 2);
        OperationsList.SelectionMode = ListViewSelectionMode.None;
        OperationsList.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        listLayer.Children.Add(OperationsList); listLayer.Children.Add(EmptyState);
        operationsLayout.Children.Add(listLayer);
        OperationsView.Children.Add(operationsLayout);
        Grid.SetRow(OperationsView, 1); root.Children.Add(OperationsView);

        SettingsView.Visibility = Visibility.Collapsed;
        var settings = new StackPanel { Padding = new Thickness(28, 24, 28, 36), Spacing = 16, MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Stretch };
        var settingsHeading = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        settingsHeading.Children.Add(new TextBlock { Text = "Settings", FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        settingsHeading.Children.Add(new TextBlock { Text = "Keep WhenFree quiet and predictable.", Foreground = Brush(168, 168, 176), Margin = new Thickness(0, 5, 0, 0) });
        settings.Children.Add(settingsHeading);
        StartupToggle.Header = "Start with Windows";
        NotificationsToggle.Header = "Show notifications";
        TrayToggle.Header = "Minimize to tray";
        StartupToggle.OnContent = NotificationsToggle.OnContent = TrayToggle.OnContent = "On";
        StartupToggle.OffContent = NotificationsToggle.OffContent = TrayToggle.OffContent = "Off";
        CheckIntervalBox.Minimum = 2; CheckIntervalBox.Maximum = 300;
        MaxRetryBox.Minimum = 1; MaxRetryBox.Maximum = 168;
        var toggles = Card(); var toggleStack = new StackPanel { Spacing = 16 };
        toggleStack.Children.Add(StartupToggle); toggleStack.Children.Add(NotificationsToggle); toggleStack.Children.Add(TrayToggle); toggles.Child = toggleStack;
        settings.Children.Add(toggles);
        var retryCard = Card(); var retryGrid = new Grid { RowSpacing = 18, ColumnSpacing = 20 };
        retryGrid.RowDefinitions.Add(new RowDefinition()); retryGrid.RowDefinitions.Add(new RowDefinition());
        retryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); retryGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        retryGrid.Children.Add(SettingLabel("Check interval", "Base delay between attempts."));
        CheckIntervalBox.Header = "Seconds"; CheckIntervalBox.SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact; Grid.SetColumn(CheckIntervalBox, 1); retryGrid.Children.Add(CheckIntervalBox);
        var maxLabel = SettingLabel("Max retry time", "Stop after this many hours."); Grid.SetRow(maxLabel, 1); retryGrid.Children.Add(maxLabel);
        MaxRetryBox.Header = "Hours"; MaxRetryBox.SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact; Grid.SetRow(MaxRetryBox, 1); Grid.SetColumn(MaxRetryBox, 1); retryGrid.Children.Add(MaxRetryBox);
        retryCard.Child = retryGrid; settings.Children.Add(retryCard);
        settings.Children.Add(new TextBlock { Text = "All data stays on this PC. No account, cloud, telemetry, or file-content logging.", Foreground = Brush(119, 119, 129), TextWrapping = TextWrapping.Wrap });
        SettingsView.Children.Add(new ScrollViewer { Content = settings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Grid.SetRow(SettingsView, 1); root.Children.Add(SettingsView);
        Content = root;
    }

    private static void ConfigureFilter(ToggleButton button, string label, bool selected)
    {
        button.Content = label; button.Tag = label; button.IsChecked = selected; button.Padding = new Thickness(14, 6, 14, 6);
        button.Resources["ToggleButtonBackgroundChecked"] = Brush(245, 197, 66);
        button.Resources["ToggleButtonBackgroundCheckedPointerOver"] = Brush(255, 211, 82);
        button.Resources["ToggleButtonBackgroundCheckedPressed"] = Brush(217, 170, 37);
        button.Resources["ToggleButtonForegroundChecked"] = Brush(24, 24, 24);
        button.Resources["ToggleButtonBorderBrushChecked"] = Brush(245, 197, 66);
    }

    private static Border Card() => new()
    {
        Background = Brush(27, 27, 31), BorderBrush = Brush(48, 48, 54), BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12), Padding = new Thickness(18)
    };

    private static StackPanel SettingLabel(string title, string subtitle)
    {
        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = subtitle, Foreground = Brush(146, 146, 156), FontSize = 12 });
        return panel;
    }

    private static SolidColorBrush Brush(byte red, byte green, byte blue) => new(Windows.UI.Color.FromArgb(255, red, green, blue));

    public void ShowWindow() { AppTrace.Write("window-activate"); Activate(); ReloadAsync().ConfigureAwait(false); }
    public void HideWindow() { AppTrace.Write("window-hide"); AppWindow.Hide(); }
    public void ShowSettings()
    {
        OperationsView.Visibility = Visibility.Collapsed;
        SettingsView.Visibility = Visibility.Visible;
    }

    public async Task PromptMoveAsync(string source)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null)
            await _app.Queue.EnqueueAsync(OperationType.Move, source, Path.Combine(folder.Path, Path.GetFileName(source)));
    }

    public async Task PromptRenameAsync(string source)
    {
        var input = new TextBox { Text = Path.GetFileName(source), SelectionStart = 0, SelectionLength = Path.GetFileNameWithoutExtension(source).Length };
        var dialog = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "Rename when free",
            Content = input,
            PrimaryButtonText = "Queue rename",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        var name = input.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return;
        await _app.Queue.EnqueueAsync(OperationType.Rename, source, Path.Combine(Path.GetDirectoryName(source)!, name));
    }

    private async Task LoadSettingsAsync()
    {
        _loadingSettings = true;
        _settings = await _app.SettingsStore.LoadAsync();
        StartupToggle.IsOn = _settings.StartWithWindows;
        NotificationsToggle.IsOn = _settings.ShowNotifications;
        TrayToggle.IsOn = _settings.MinimizeToTray;
        CheckIntervalBox.Value = _settings.CheckIntervalSeconds;
        MaxRetryBox.Value = _settings.MaxRetryHours;
        _loadingSettings = false;
    }

    private async Task SaveSettingsAsync()
    {
        if (_loadingSettings || double.IsNaN(CheckIntervalBox.Value) || double.IsNaN(MaxRetryBox.Value)) return;
        _settings = new AppSettings
        {
            StartWithWindows = StartupToggle.IsOn,
            ShowNotifications = NotificationsToggle.IsOn,
            MinimizeToTray = TrayToggle.IsOn,
            CheckIntervalSeconds = (int)CheckIntervalBox.Value,
            MaxRetryHours = (int)MaxRetryBox.Value
        }.Normalize();
        await _app.SettingsStore.SaveAsync(_settings);
        try { StartupRegistration.SetEnabled(_settings.StartWithWindows); } catch { }
        _app.Queue.NotifyChanged();
    }

    private async Task ReloadAsync()
    {
        var items = await _app.Queue.GetAllAsync();
        var filtered = _filter == "All" ? items : items.Where(x => x.Status.ToString() == _filter);
        var viewModels = filtered.Select(x => new OperationViewModel(x)).ToArray();
        OperationsList.Items.Clear();
        foreach (var viewModel in viewModels) OperationsList.Items.Add(BuildOperationCard(viewModel));
        EmptyState.Visibility = viewModels.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private Border BuildOperationCard(OperationViewModel vm)
    {
        var card = Card();
        card.Padding = new Thickness(16);
        card.Margin = new Thickness(0, 0, 0, 10);
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconBox = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(10), Background = Brush(40, 40, 46), VerticalAlignment = VerticalAlignment.Top };
        iconBox.Child = new FontIcon { Glyph = vm.Glyph, Foreground = Brush(245, 197, 66), FontSize = 18 };
        grid.Children.Add(iconBox);

        var content = new StackPanel { Spacing = 4 };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        titleRow.Children.Add(new TextBlock { Text = vm.Title, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var badge = new Border { Background = Brush(37, 37, 42), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2) };
        badge.Child = new TextBlock { Text = vm.Status, Foreground = vm.StatusBrush, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        titleRow.Children.Add(badge); content.Children.Add(titleRow);
        content.Children.Add(new TextBlock { Text = vm.Source, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brush(230, 230, 233) });
        if (vm.HasDestination) content.Children.Add(new TextBlock { Text = vm.Destination, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Brush(184, 184, 192) });
        var details = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        details.Children.Add(new TextBlock { Text = vm.Detail, Foreground = Brush(157, 157, 166), FontSize = 12 });
        details.Children.Add(new TextBlock { Text = "·", Foreground = Brush(104, 104, 114), FontSize = 12 });
        details.Children.Add(new TextBlock { Text = vm.Created, Foreground = Brush(121, 121, 131), FontSize = 12 });
        content.Children.Add(details); Grid.SetColumn(content, 1); grid.Children.Add(content);

        var menu = new Button { Tag = vm, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), VerticalAlignment = VerticalAlignment.Top, Content = new FontIcon { Glyph = "\uE712", FontSize = 16 } };
        ToolTipService.SetToolTip(menu, "Actions"); menu.Click += OperationMenu_Click; Grid.SetColumn(menu, 2); grid.Children.Add(menu);
        card.Child = grid;
        return card;
    }

    private void Queue_Changed(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(async () => await ReloadAsync());

    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        AppTrace.Write("window-closing");
        if (_settings.MinimizeToTray)
        {
            args.Cancel = true;
            sender.Hide();
        }
        else
        {
            _tray.Dispose();
            _app.ExitCompletely();
        }
    }

    private void OperationsNavButton_Click(object sender, RoutedEventArgs e)
    {
        SettingsView.Visibility = Visibility.Collapsed;
        OperationsView.Visibility = Visibility.Visible;
    }

    private void SettingsNavButton_Click(object sender, RoutedEventArgs e) => ShowSettings();

    private async void FilterButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton selected) return;
        foreach (var button in ((StackPanel)selected.Parent).Children.OfType<ToggleButton>()) button.IsChecked = button == selected;
        _filter = selected.Tag?.ToString() ?? "All";
        await ReloadAsync();
    }

    private void OperationMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: OperationViewModel vm } button) return;
        var menu = new MenuFlyout();
        if (vm.Model.Status == OperationStatus.Waiting)
        {
            AddMenuItem(menu, "Retry now", async () => await _app.Queue.SaveAsync(vm.Model with { NextAttemptAt = DateTimeOffset.UtcNow }));
            AddMenuItem(menu, "Cancel", async () => await _app.Queue.SaveAsync(vm.Model with { Status = OperationStatus.Cancelled, NextAttemptAt = null }));
        }
        else
            AddMenuItem(menu, "Remove from history", async () => await _app.Queue.RemoveAsync(vm.Id));
        AddMenuItem(menu, "Open source folder", () => { OpenSource(vm.Model.Source); return Task.CompletedTask; });
        menu.ShowAt(button);
    }

    private static void AddMenuItem(MenuFlyout menu, string text, Func<Task> action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += async (_, _) => await action();
        menu.Items.Add(item);
    }

    private static void OpenSource(string source)
    {
        var path = File.Exists(source) || Directory.Exists(source) ? source : Path.GetDirectoryName(source);
        if (path is null) return;
        var argument = File.Exists(path) ? $"/select,\"{path}\"" : $"\"{path}\"";
        Process.Start(new ProcessStartInfo("explorer.exe", argument) { UseShellExecute = true });
    }

    private async void Setting_Toggled(object sender, RoutedEventArgs e) => await SaveSettingsAsync();
    private async void NumberSetting_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => await SaveSettingsAsync();
}
