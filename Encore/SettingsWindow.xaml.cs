using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Encore;

public partial class SettingsWindow : Window
{
    static Settings S => App.Settings;
    bool _fillingSources;
    string _sourcesKey = "";

    public SettingsWindow()
    {
        ThemeMode = Theme.WindowThemeMode(S.Theme);
        InitializeComponent();
        Theme.ApplyAccent(Resources); // after XAML, which sets its own Resources
        DataContext = S;

        FillScreens();
        FillSources();
        RefreshTexts();
        RefreshUpdate();

        S.PropertyChanged += OnSetting;
        Loc.I.Changed += OnLanguage;
        App.UpdateStateChanged += RefreshUpdate;
        App.Media.Changed += FillSources;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplays;

        Closed += (_, _) =>
        {
            S.PropertyChanged -= OnSetting;
            Loc.I.Changed -= OnLanguage;
            App.UpdateStateChanged -= RefreshUpdate;
            App.Media.Changed -= FillSources;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplays;
        };
    }

    public void ShowAbout() => Tabs.SelectedIndex = 2;

    void OnSetting(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Settings.Theme))
            ThemeMode = Theme.WindowThemeMode(S.Theme);
    }

    void OnLanguage()
    {
        FillScreens();
        _sourcesKey = "";
        FillSources();
        RefreshTexts();
        RefreshUpdate();
    }

    void OnDisplays(object? sender, EventArgs e) => Dispatcher.InvokeAsync(FillScreens);

    void RefreshTexts() => VersionText.Text = Loc.F("Version", Updater.CurrentText);

    bool _fillingScreens;

    void FillScreens()
    {
        _fillingScreens = true;
        ScreenBox.ItemsSource = Screens.Names().ToList();
        ScreenBox.SelectedIndex = Math.Clamp(S.Monitor, 0, ScreenBox.Items.Count - 1);
        _fillingScreens = false;
    }

    void ScreenBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingScreens || ScreenBox.SelectedIndex < 0) return;
        S.Monitor = ScreenBox.SelectedIndex;
        if (S.Corner == Corner.Custom) S.Corner = Corner.BottomRight;
    }

    /// <summary>Media apps Windows knows about; "Automatic" first.</summary>
    void FillSources()
    {
        var list = new List<(string? Id, string Name)> { (null, Loc.T("SourceAuto")) };
        foreach (var s in App.Media.Sessions())
            if (list.All(x => x.Id != s.Id)) list.Add((s.Id, s.Name));
        if (S.PreferredSource != null && list.All(x => x.Id != S.PreferredSource))
            list.Add((S.PreferredSource, MediaService.FriendlyName(S.PreferredSource)));

        var key = string.Join("|", list.Select(x => x.Id + "=" + x.Name)) + "#" + S.PreferredSource;
        if (key == _sourcesKey) return;
        _sourcesKey = key;

        _fillingSources = true;
        SourceBox.Items.Clear();
        foreach (var (id, name) in list)
            SourceBox.Items.Add(new ComboBoxItem { Content = name, Tag = id });
        SourceBox.SelectedIndex = Math.Max(0, list.FindIndex(x => x.Id == S.PreferredSource));
        _fillingSources = false;
    }

    void SourceBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingSources || SourceBox.SelectedItem is not ComboBoxItem item) return;
        S.PreferredSource = item.Tag as string;
    }

    void RefreshUpdate()
    {
        UpdateText.Text = App.UpdateStatus;
        InstallBtn.Visibility = App.AvailableUpdate != null ? Visibility.Visible : Visibility.Collapsed;
    }

    async void Check_Click(object sender, RoutedEventArgs e)
    {
        CheckBtn.IsEnabled = false;
        await App.Instance.CheckForUpdatesAsync(silent: false);
        CheckBtn.IsEnabled = true;
    }

    async void Install_Click(object sender, RoutedEventArgs e)
    {
        InstallBtn.IsEnabled = false;
        await App.Instance.InstallUpdateAsync();
        InstallBtn.IsEnabled = true;
    }

    void GitHub_Click(object sender, RoutedEventArgs e) => Updater.OpenUrl(Updater.RepoUrl);
    void Kofi_Click(object sender, RoutedEventArgs e) => Updater.OpenUrl(Updater.KofiUrl);
}
