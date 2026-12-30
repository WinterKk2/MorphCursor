using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MorphCursor.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using DrawingColor = System.Drawing.Color;
using FormsColorDialog = System.Windows.Forms.ColorDialog;
using FormsDialogResult = System.Windows.Forms.DialogResult;
using WpfTextBox = System.Windows.Controls.TextBox;
using WpfColorConverter = System.Windows.Media.ColorConverter;

namespace MorphCursor.App;

public partial class SettingsWindow : Window
{
    private static readonly Brush NormalBorderBrush =
        CreateFrozenBrush(Color.FromRgb(222, 222, 215));
    private static readonly Brush ErrorBorderBrush =
        CreateFrozenBrush(Color.FromRgb(198, 83, 83));

    private readonly Action<CursorSettings> _settingsChanged;
    private readonly Func<bool, bool> _autoStartChanged;
    private readonly Func<CursorPreset, CursorSettings> _getPresetSettings;
    private readonly string _settingsPath;
    private readonly bool _hotkeyRegistered;
    private CursorSettings _settings;
    private bool _isLoading = true;
    private int _playgroundClicks;

    public SettingsWindow(
        CursorSettings settings,
        string settingsPath,
        bool hotkeyRegistered,
        Func<bool, bool> autoStartChanged,
        Func<CursorPreset, CursorSettings> getPresetSettings,
        Action<CursorSettings> settingsChanged)
    {
        _settings = settings.Normalize();
        _autoStartChanged = autoStartChanged;
        _getPresetSettings = getPresetSettings;
        _settingsChanged = settingsChanged;
        _settingsPath = settingsPath;
        _hotkeyRegistered = hotkeyRegistered;
        InitializeComponent();
        LanguageBox.SelectedIndex = (int)_settings.Language;
        PopulateSizeChoices();
        FinderPreview.ZoomChanged += zoom =>
        {
            var name = GetPresetDisplayName(_settings.Preset);
            PreviewLabel.Text = zoom == 1 ? name : $"{name}  ·  {zoom:0.0}×";
        };
        PreviewKeyDown += (_, e) =>
        {
            FinderPreview.Interrupt();
            if (ButtonTab.IsChecked == true && _settings.KeyPulseEnabled)
            {
                if (e.IsRepeat) return;
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                var vk = KeyInterop.VirtualKeyFromKey(key);
                if (!KeycapFrame.IsKey(vk)) return;
                LivePointer.DemoKeyDown(
                    _settings.ShowKeyLetters ? KeycapFrame.Select(vk, true) : KeycapFrame.Mask,
                    vk, (ushort)vk);
            }
        };
        PreviewKeyUp += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk != 0) LivePointer.DemoKeyUp(vk);
        };
        Deactivated += (_, _) => LivePointer.ReleaseDemoKeys();
        PreviewCanvas.PreviewMouseWheel += (_, e) =>
        {
            if (ButtonTab.IsChecked == true && _settings.WheelPullEnabled) LivePointer.DemoInput(e.Delta);
        };
        PreviewMouseDown += (_, _) => FinderPreview.Interrupt();
        PopulatePalette(AccentPalette, AccentColorBox);
        PopulatePalette(OutlinePalette, OutlineColorBox);
        PopulatePalette(RightClickPalette, RightClickColorBox);
        AppearanceTab.IsChecked = true;
        var workArea = SystemParameters.WorkArea;
        Height = Math.Min(Height, workArea.Height);
        Width = Math.Min(Width, workArea.Width);
#if MORPHCURSOR_PREVIEW
        Title = $"MorphCursor {Services.GitHubUpdates.Current} 试用版";
        EditionText.Text = "试用";
        EditionBadge.Visibility = Visibility.Visible;
#endif
        if (App.UsesTrialProfile)
        {
            AutoStartBox.IsEnabled = false;
            AutoStartBox.Content = "试用版保留原有开机启动设置";
        }
        UpdateWindowMeta();
        LoadControls(_settings);
        _isLoading = false;
        ApplyLanguage();
    }

    private void HeaderGrid_OnSizeChanged(object sender, SizeChangedEventArgs e) =>
        UpdateHeaderLayout(e.NewSize.Width);

    private void UpdateHeaderLayout(double? headerWidth = null)
    {
        var innerWidth = headerWidth ?? (HeaderGrid.ActualWidth > 0
            ? HeaderGrid.ActualWidth
            : Math.Max(0, (ActualWidth > 0 ? ActualWidth : Width) - 32));
        var compact = innerWidth < 900;
        var showBadge = App.UsesTrialProfile && !compact;
        EditionBadge.Visibility = showBadge ? Visibility.Visible : Visibility.Collapsed;
        HeaderGrid.Margin = compact ? new Thickness(16, 0, 10, 0) : new Thickness(20, 0, 12, 0);

        var tabPadding = compact ? new Thickness(7, 7, 7, 7) : new Thickness(10, 7, 10, 7);
        var tabFont = compact ? 12.5 : 13.0;
        foreach (var tab in NavTabs.Children.OfType<System.Windows.Controls.RadioButton>())
        {
            tab.Padding = tabPadding;
            tab.FontSize = tabFont;
        }

        var infinite = new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity);
        BrandPanel.Measure(infinite);
        NavTabs.Measure(infinite);
        RightHeaderPanel.Measure(infinite);

        var singleRowNeed = BrandPanel.DesiredSize.Width + NavTabs.DesiredSize.Width + RightHeaderPanel.DesiredSize.Width + 16;
        var wrapNav = innerWidth > 0 && singleRowNeed > innerWidth;

        if (wrapNav)
        {
            Grid.SetRow(NavTabs, 1);
            Grid.SetColumn(NavTabs, 0);
            Grid.SetColumnSpan(NavTabs, 3);
            SecondNavRow.Height = new GridLength(42);
            Chrome.CaptionHeight = 56;
        }
        else
        {
            Grid.SetRow(NavTabs, 0);
            Grid.SetColumn(NavTabs, 1);
            Grid.SetColumnSpan(NavTabs, 1);
            SecondNavRow.Height = new GridLength(0);
            Chrome.CaptionHeight = 57;
        }
    }

    private void LanguageBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || LanguageBox.SelectedIndex < 0) return;
        _settings = (_settings with
        {
            Language = LanguageBox.SelectedIndex == 1 ? UiLanguage.English : UiLanguage.Chinese
        }).Normalize();
        ApplyLanguage();
        _settingsChanged(_settings);
        StatusText.Text = Localization.Text("界面语言已保存", _settings.Language);
    }

    private void ApplyLanguage()
    {
        Localization.Current = _settings.Language;
        UpdateValueLabels();
        LoadButtonAnimations(_settings);
        LoadPointerColors();
        UpdatePaletteTooltips();
        UpdateWindowMeta();
        const string defaultPlaygroundText = "拖选这行文字，试试指针变化";
        if (PlaygroundTextBox.Text == defaultPlaygroundText ||
            PlaygroundTextBox.Text == Localization.Text(defaultPlaygroundText, UiLanguage.English))
            PlaygroundTextBox.Text = L(defaultPlaygroundText);
        Localization.Apply(this, _settings.Language);
        UpdateSamples();
        RefreshStatisticsLanguage();
        Title = _settings.Language == UiLanguage.English
#if MORPHCURSOR_PREVIEW
            ? $"MorphCursor {Services.GitHubUpdates.Current} Preview"
            : $"MorphCursor {Services.GitHubUpdates.Current} 试用版";
#else
            ? "MorphCursor"
            : "MorphCursor";
#endif
        UpdateHeaderLayout();
    }

    private void UpdateWindowMeta()
    {
        EditionText.Text = App.UsesTrialProfile ? L("试用") : string.Empty;
        if (App.UsesTrialProfile) AutoStartBox.Content = L("试用版保留原有开机启动设置");
        VersionText.Text = $"MorphCursor  v{Services.GitHubUpdates.Current}";
        var profilePath = Path.Combine(
            Path.GetDirectoryName(_settingsPath) ?? string.Empty,
            "preset-profiles.json");
        SettingsPathText.Text = _settings.Language == UiLanguage.English
            ? $"Configuration: {_settingsPath}\nPreset memory: {profilePath}"
            : $"当前配置：{_settingsPath}\n预设记忆：{profilePath}";
        HotkeyText.Text = _hotkeyRegistered
            ? _settings.Language == UiLanguage.English
                ? "Ctrl + Alt + M    Pause or resume animation"
                : "Ctrl + Alt + M    暂停或继续动画"
            : L("快捷键不可用，请从托盘切换");
    }

    private string L(string value) => Localization.Text(value, _settings.Language);

    internal void ShowUpdatePage()
    {
        SystemTab.IsChecked = true;
        PageScroll.ScrollToTop();
    }

    public void UpdateSettings(CursorSettings settings)
    {
        _settings = settings.Normalize();
        _isLoading = true;
        LoadControls(_settings);
        _isLoading = false;
        ApplyLanguage();
    }

    private static readonly (string Name, string Color)[] Palette =
    [
        ("暖白", "#FFF8EC"), ("鼠尾草绿", "#92B4A0"), ("雾蓝", "#8FAEC8"),
        ("丁香紫", "#B1A4CE"), ("陶土红", "#DA9176"), ("麦芽金", "#E3BC77")
    ];

    private static readonly (string Name, string Color)[] OutlineSwatches =
    [
        ("默认墨色", CursorColors.DefaultOutline), ("纯黑", "#000000"), ("松绿", "#264B41"),
        ("靛蓝", "#334169"), ("可可", "#66463D"), ("纯白", "#FFFFFF")
    ];

    private static readonly Brush SelectionBrush = CreateFrozenBrush(Color.FromRgb(62, 87, 76));

    private void PopulatePalette(System.Windows.Controls.Primitives.UniformGrid panel, WpfTextBox target)
    {
        foreach (var (name, hex) in target == OutlineColorBox ? OutlineSwatches : Palette)
        {
            var swatch = new System.Windows.Controls.Button
            {
                Background = CreateFrozenBrush((Color)WpfColorConverter.ConvertFromString(hex)),
                Style = (Style)FindResource("DotButton"),
                Tag = hex
            };
            swatch.Click += (_, _) =>
            {
                target.Text = hex;
                ValidateAndApplyColors();
                if (target == RightClickColorBox)
                    LivePointer.PreviewColor();
            };
            panel.Children.Add(swatch);
        }
    }

    private void UpdatePaletteTooltips()
    {
        void Update(System.Windows.Controls.Primitives.UniformGrid panel, (string Name, string Color)[] swatches, string prefix)
        {
            var translatedPrefix = L(prefix);
            for (int i = 0; i < panel.Children.Count && i < swatches.Length; i++)
            {
                if (panel.Children[i] is not System.Windows.Controls.Button swatch) continue;
                var (name, hex) = swatches[i];
                var translatedName = L(name);
                swatch.ToolTip = $"{translatedName}  {hex}";
                System.Windows.Automation.AutomationProperties.SetName(swatch,
                    _settings.Language == UiLanguage.English
                        ? $"{translatedPrefix}: {translatedName}"
                        : translatedPrefix + translatedName);
            }
        }
        Update(AccentPalette, Palette, "主色");
        Update(OutlinePalette, OutlineSwatches, "描边色");
        Update(RightClickPalette, Palette, "按键动效色");
    }

    private static readonly double[] FinderHoldChoices =
        [0.3, 1, 2, 3, 5, CursorSettings.FinderHoldUntilMoved];

    private static int FinderHoldIndex(double seconds)
    {
        if (seconds < 0) return FinderHoldChoices.Length - 1;
        int best = 0;
        double bestDiff = double.MaxValue;
        for (int i = 0; i < FinderHoldChoices.Length - 1; i++)
        {
            var diff = Math.Abs(FinderHoldChoices[i] - seconds);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = i;
            }
        }
        return best;
    }

    private void UpdateSamples()
    {
        if (ShapeSizePane.Visibility != Visibility.Visible)
            LivePointer.Configure(_settings, large: true);
        // A preview can be tried without turning the feature on for the desktop.
        FinderPreview.Configure(_settings with { FinderEnabled = true });
        ClickDetails.Tag = $"{GetPresetDisplayName(_settings.Preset)} · {L("左键、中键、右键")}";
        FinderHoldHint.Text = _settings.FinderHoldSeconds < 0
            ? L("停手后持续保持放大，直到再次移动指针、点击或按键才缩回。")
            : _settings.FinderHoldSeconds <= 0.35
                ? L("停手后短暂保持约 0.3 秒，随即自然弹回原大小。")
                : _settings.Language == UiLanguage.English
                    ? $"Stays enlarged for {_settings.FinderHoldSeconds:0.#}s after stopping. Click or press a key to shrink early."
                    : $"停手后保持放大约 {_settings.FinderHoldSeconds:0.#} 秒，点击或按键可提前缩回。";
        ElasticityHint.Text = _settings.FinderElasticity switch
        {
            1 => L("轻微拉伸，停手后快速收住。"),
            3 => L("尾部拉得更长，停手后多晃两下。"),
            _ => L("拉伸和回弹都很明显，适合日常使用。")
        };
        PreviewLabel.Text = GetPresetDisplayName(_settings.Preset);
        RefreshShapeSizes();
        PointerSample[] samples = [Sample0, Sample1, Sample2, Sample3];
        for (int i = 0; i < samples.Length; i++)
        {
            var preset = (CursorPreset)i;
            samples[i].Configure(preset == _settings.Preset ? _settings : _getPresetSettings(preset));
        }
        var colors = CursorColors.Resolve(_settings);
        foreach (var (panel, hex) in new[] { (AccentPalette, colors.Fill),
            (OutlinePalette, colors.Outline), (RightClickPalette, _settings.RightClickColor) })
        {
            foreach (System.Windows.Controls.Button button in panel.Children)
            {
                button.BorderBrush = string.Equals((string)button.Tag, hex, StringComparison.OrdinalIgnoreCase)
                    ? SelectionBrush : System.Windows.Media.Brushes.Transparent;
            }
        }
    }

    private void SamplePane_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        PlaygroundTitle.Visibility = PlaygroundFeedbackText.Visibility =
            e.NewSize.Height < 455 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Details_OnExpanded(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource == sender) RevealSection((Expander)sender);
    }

    private void RevealSection(FrameworkElement section)
    {
        // Scroll just enough to reveal the controls and keep their switch within reach.
        Dispatcher.InvokeAsync(() =>
        {
            if (section.IsVisible && section is not Expander { IsExpanded: false } && PageScroll.ViewportHeight > 0)
                section.BringIntoView(new Rect(0, 0, section.ActualWidth,
                    Math.Min(section.ActualHeight, PageScroll.ViewportHeight)));
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void Page_OnChecked(object sender, RoutedEventArgs e)
    {
        if (ShapeSizePane.Visibility == Visibility.Visible)
        {
            ShapeSizePane.Visibility = Visibility.Collapsed;
            UpdateSamples();
        }
        PresetHeader.Visibility = AppearancePane.Visibility =
            sender == AppearanceTab ? Visibility.Visible : Visibility.Collapsed;
        ButtonPane.Visibility =
            sender == ButtonTab ? Visibility.Visible : Visibility.Collapsed;
        MotionPane.Visibility = sender == MotionTab ? Visibility.Visible : Visibility.Collapsed;
        SystemPane.Visibility = sender == SystemTab ? Visibility.Visible : Visibility.Collapsed;
        ShowStatistics(sender == StatsTab);
        ThemeActions.Visibility = sender == AppearanceTab ? Visibility.Visible : Visibility.Collapsed;
        if (sender == StatsTab) StatsScroll.ScrollToTop();
        bool finder = sender == FinderTab;
        FinderPane.Visibility = FinderPreview.Visibility = PlayFinder.Visibility =
            finder ? Visibility.Visible : Visibility.Collapsed;
        LivePointer.Visibility = PressDemos.Visibility = finder ? Visibility.Collapsed : Visibility.Visible;
        if (!_isLoading && finder && _settings.FinderEnabled) FinderPreview.Play();
        else if (!_isLoading) FinderPreview.Stop();
        PageScroll.ScrollToTop();
    }

    private void PlayFinder_OnClick(object sender, RoutedEventArgs e)
    {
        FinderPreview.Fast = sender == PlayFast;
        FinderPreview.Play();
    }

    private void Finder_OnChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        if (FinderZoomBox.SelectedIndex < 0)
        {
            FinderZoomBox.SelectedIndex = _settings.FinderZoom - 2;
            return;
        }
        if (FinderHoldBox.SelectedIndex < 0)
        {
            FinderHoldBox.SelectedIndex = FinderHoldIndex(_settings.FinderHoldSeconds);
            return;
        }
        if (FinderElasticityBox.SelectedIndex < 0)
        {
            FinderElasticityBox.SelectedIndex = _settings.FinderElasticity - 1;
            return;
        }
        ApplyCurrentControls("寻找指针设置已保存 · 所有预设通用");
        if (_settings.FinderEnabled)
        {
            if (sender == FinderEnabledBox) RevealSection(FinderGroup);
            FinderPreview.Play();
        }
    }

    private void Demo_OnClick(object sender, RoutedEventArgs e) =>
        LivePointer.Press(int.Parse((string)((FrameworkElement)sender).Tag));

    private void Preview_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (FinderTab.IsChecked == true) return;
        if (e.ChangedButton == MouseButton.Left &&
            (DemoLeft.IsMouseOver || DemoMiddle.IsMouseOver || DemoRight.IsMouseOver))
            return;
        if (e.ChangedButton is not (MouseButton.Left or MouseButton.Middle or MouseButton.Right)
            || (!PreviewCanvas.IsMouseCaptured && !PreviewCanvas.CaptureMouse()))
            return;

        LivePointer.Press((int)e.ChangedButton, hold: true);
        e.Handled = true;
    }

    private void Preview_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!PreviewCanvas.IsMouseCaptured ||
            e.ChangedButton is not (MouseButton.Left or MouseButton.Middle or MouseButton.Right))
            return;

        LivePointer.Release((int)e.ChangedButton);
        if (!LivePointer.IsHolding)
            PreviewCanvas.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void Preview_OnLostCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.OriginalSource == PreviewCanvas)
            LivePointer.Release();
    }

    private void Minimize_OnClick(object sender, RoutedEventArgs e) =>
        SystemCommands.MinimizeWindow(this);

    private void Maximize_OnClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void LoadControls(CursorSettings settings)
    {
        PresetBox.SelectedIndex = settings.Preset switch
        {
            CursorPreset.NeonTrail => 1,
            CursorPreset.SoftDot => 2,
            CursorPreset.WindowsClassic => 3,
            _ => 0
        };
        LoadButtonAnimations(settings);
        LinkStyleBox.SelectedIndex =
            settings.LinkStyle == LinkCursorStyle.Hand ? 1 : 0;
        RefreshRateSlider.Value = settings.RefreshRate;
        LowPowerModeBox.IsChecked = settings.LowPowerMode;
        CompatibilityBox.IsChecked = settings.CompatibilityMode;
        ExcludedAppsBox.Text = settings.ExcludedApps;
        FollowBox.SelectedValue = FollowProfile.FromFrequency(settings.FollowFrequency);
        FinderEnabledBox.IsChecked = settings.FinderEnabled;
        FinderStarsBox.IsChecked = settings.FinderStars;
        FinderZoomBox.SelectedIndex = settings.FinderZoom - 2;
        FinderHoldBox.SelectedIndex = FinderHoldIndex(settings.FinderHoldSeconds);
        FinderElasticityBox.SelectedIndex = settings.FinderElasticity - 1;
        CursorSizeSlider.Value = settings.CursorSize;
        WheelPullBox.IsChecked = settings.WheelPullEnabled;
        KeyPulseBox.IsChecked = settings.KeyPulseEnabled;
        KeyEffectBox.SelectedIndex = settings.KeyEffect == KeyboardEffect.Keycap ? 0 : 1;
        KeyHoldModeBox.SelectedIndex = settings.KeyHoldMode == KeyboardHoldMode.Repeat ? 1 : 0;
        KeyRepeatSlider.Value = settings.KeyRepeatRate;
        LoadKeyEffect(settings.KeyEffect);
        ShowKeyLettersBox.IsChecked = settings.ShowKeyLetters;
        StretchSlider.Value = settings.VelocityStretchStrength;
        InertiaSpeedSlider.Value = settings.InertiaSpeed;
        TransitionSlider.Value = settings.TransitionSpeed;
        BounceSlider.Value = settings.ReleaseBounceEnergy;
        StrokeWidthSlider.Value = settings.StrokeWidth;
        ColorModeBox.SelectedIndex = (int)settings.ColorMode;
        LoadPointerColors();
        RightClickColorBox.Text = settings.RightClickColor;
        RightClickColorBox.BorderBrush = NormalBorderBrush;
        HideNativeCursorBox.IsChecked = settings.HideNativeCursor;
        ExcludeFromCaptureBox.IsChecked = settings.ExcludeFromCapture;
        ShellFallbackBox.IsChecked = settings.ShellCursorFallback;
        ShellAnimationBox.IsChecked = settings.ShellCursorAnimation;
        PauseInFullscreenBox.IsChecked = settings.PauseInFullscreen;
        ClickAnchorSnapBox.IsChecked = settings.ClickAnchorSnap;
        AutoStartBox.IsChecked = settings.AutoStart;
        TrayIconBox.IsChecked = settings.ShowTrayIcon;
        DiagnosticsBox.IsChecked = settings.ShowDiagnostics;
        UpdateValueLabels();
        UpdateSamples();
    }

    private sealed record AnimationChoice(ButtonAnimation Animation, string Label)
    {
        public override string ToString() => Label;
    }

    private void LoadButtonAnimations(CursorSettings settings)
    {
        var (primary, secondary) = settings.BaseStyle switch
        {
            CursorBaseStyle.Chevron => (L("左臂收短"), L("右臂收短")),
            CursorBaseStyle.CutArrow => (L("左角收拢"), L("右角收拢")),
            CursorBaseStyle.WindowsArrow => (L("两翼合拢"), L("顺时针偏转")),
            CursorBaseStyle.Dot => (L("原色缩小"), L("放大变色")),
            _ => (L("箭头压缩"), L("顺时针偏转"))
        };
        AnimationChoice[] choices =
        [
            new(ButtonAnimation.Primary, primary),
            new(ButtonAnimation.Squeeze, settings.BaseStyle == CursorBaseStyle.Dot ? L("缩小变色") : L("整体收缩")),
            new(ButtonAnimation.Secondary, secondary),
            new(ButtonAnimation.None, L("无动效"))
        ];

        void Select(System.Windows.Controls.ListBox box, ButtonAnimation animation)
        {
            box.ItemsSource = choices;
            box.SelectedItem = choices.First(choice => choice.Animation == animation);
        }

        Select(LeftAnimationBox, settings.LeftButtonAnimation);
        Select(MiddleAnimationBox, settings.MiddleButtonAnimation);
        Select(RightAnimationBox, settings.RightButtonAnimation);
    }

    private int ButtonIndex(object box) => box == LeftAnimationBox ? 0 : box == MiddleAnimationBox ? 1 : 2;

    private void AnimationBox_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Replay an already selected animation without saving a second time.
        if (sender is System.Windows.Controls.ListBox box && e.OriginalSource is DependencyObject source &&
            ItemsControl.ContainerFromElement(box, source) is ListBoxItem { IsSelected: true })
            LivePointer.Press(ButtonIndex(box));
    }

    private void AnimationBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || sender is not System.Windows.Controls.ListBox box)
            return;

        if (box.SelectedItem is not AnimationChoice choice)
        {
            // Ctrl-click can deselect the current item. Only "无动效" disables a button.
            if (e.RemovedItems.Count > 0)
                box.SelectedItem = e.RemovedItems[0];
            return;
        }

        int button = ButtonIndex(box);
        var next = button switch
        {
            0 => _settings with { LeftButtonAnimation = choice.Animation },
            1 => _settings with { MiddleButtonAnimation = choice.Animation },
            _ => _settings with { RightButtonAnimation = choice.Animation }
        };
        if (next == _settings)
            return;

        _settings = next;
        UpdateSamples();
        _settingsChanged(_settings);
        LivePointer.Press(button);
        StatusText.Text = $"{System.Windows.Automation.AutomationProperties.GetName(box)} · {choice.Label} · {L("已保存")}";
    }

    private void ResetAnimations_OnClick(object sender, RoutedEventArgs e)
    {
        var defaults = PresetCatalog.Create(_settings.Preset);
        UpdateSettings(_settings with
        {
            LeftButtonAnimation = defaults.LeftButtonAnimation,
            MiddleButtonAnimation = defaults.MiddleButtonAnimation,
            RightButtonAnimation = defaults.RightButtonAnimation
        });
        _settingsChanged(_settings);
        StatusText.Text = L("已恢复当前指针的默认按键动效。");
    }

    private void PresetBox_OnSelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        var preset = PresetBox.SelectedIndex switch
        {
            1 => CursorPreset.NeonTrail,
            2 => CursorPreset.SoftDot,
            3 => CursorPreset.WindowsClassic,
            _ => CursorPreset.VibeMinimal
        };
        var presetSettings = _getPresetSettings(preset);

        UpdateSettings(presetSettings);
        ApplyCurrentControls("已应用预设并自动保存。");
    }

    private void LinkStyleBox_OnSelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        ApplyCurrentControls(
            LinkStyleBox.SelectedIndex == 1
                ? "链接反馈已切换为“灵动手型”。"
                : "链接反馈已切换为“极简圆环”。");
    }

    private void LoadKeyEffect(KeyboardEffect mode)
    {
        bool keycap = mode == KeyboardEffect.Keycap;
        KeySizeLabel.Text = keycap ? L("键帽大小") : L("字符大小");
        KeySizeSlider.Value = keycap ? _settings.KeycapSize : _settings.KeyGlyphSize;
    }

    private void KeyEffect_OnChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        _isLoading = true;
        if (KeyEffectBox.SelectedIndex < 0)
            KeyEffectBox.SelectedIndex = _settings.KeyEffect == KeyboardEffect.Keycap ? 0 : 1;
        LoadKeyEffect((KeyboardEffect)KeyEffectBox.SelectedIndex);
        _isLoading = false;
        ApplyCurrentControls("键盘动效已保存");
        LivePointer.DemoInput(0);
    }

    private void KeyHoldMode_OnChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        if (KeyHoldModeBox.SelectedIndex < 0)
        {
            KeyHoldModeBox.SelectedIndex = _settings.KeyHoldMode == KeyboardHoldMode.Repeat ? 1 : 0;
            return;
        }
        ApplyCurrentControls("键盘动效已保存");
    }

    private void FollowBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading)
            return;
        if (FollowBox.SelectedValue is null)
        {
            // Ctrl+click should not leave a profile unselected.
            FollowBox.SelectedValue = FollowProfile.FromFrequency(_settings.FollowFrequency);
            return;
        }

        ApplyCurrentControls("跟随手感已保存到当前预设");
    }

    private void AnyControl_OnChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        ApplyCurrentControls(sender == ShowKeyLettersBox
            ? ShowKeyLettersBox.IsChecked == true ? L("已保存真实按键显示，输入敏感信息前请关闭")
                : _settings.KeyEffect == KeyboardEffect.Keycap ? L("已切换为空白键帽") : L("已切换为随机符号")
            : L("修改已应用 · 自动保存"));
        if (sender == KeyPulseBox && _settings.KeyPulseEnabled) RevealSection(KeyboardGroup);
        if (sender == BounceSlider)
            LivePointer.ReplayLastPress();
        if (sender == KeySizeSlider || sender == ShowKeyLettersBox) LivePointer.DemoInput(0);
    }

    private void LoadPointerColors()
    {
        var colors = CursorColors.Resolve(_settings);
        AccentColorBox.Text = colors.Fill;
        OutlineColorBox.Text = colors.Outline;
        AccentColorBox.BorderBrush = OutlineColorBox.BorderBrush = NormalBorderBrush;
        EditableColors.IsEnabled = !CursorColors.IsMonochrome(_settings.ColorMode);
        EditableColors.Opacity = EditableColors.IsEnabled ? 1 : .62;
        ColorModeHint.Text = _settings.ColorMode switch
        {
            CursorColorMode.Inverted => L("显示反色后的色值，透明度不变"),
            CursorColorMode.Swapped => L("主色与描边已交换"),
            CursorColorMode.BlackOnWhite or CursorColorMode.WhiteOnBlack => L("展开「配色与描边」选原色可继续调色"),
            _ => L("每套预设单独保存")
        };
    }

    private void ColorModeBox_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        if (ColorModeBox.SelectedIndex < 0)
        {
            ColorModeBox.SelectedIndex = (int)_settings.ColorMode;
            return;
        }
        var mode = (CursorColorMode)ColorModeBox.SelectedIndex;
        if (mode == _settings.ColorMode) return;
        _settings = _settings with { ColorMode = mode };
        LoadPointerColors();
        ApplyCurrentControls("已切换配色 · 按键动效色保持不变");
    }

    private void ColorBox_OnLostKeyboardFocus(
        object sender,
        KeyboardFocusChangedEventArgs e)
    {
        ValidateAndApplyColors();
    }

    private void ColorBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        ValidateAndApplyColors();
        Keyboard.ClearFocus();
    }

    private void ValidateAndApplyColors()
    {
        if (_isLoading)
        {
            return;
        }

        var accentValid = IsHexColor(AccentColorBox.Text);
        var outlineValid = IsHexColor(OutlineColorBox.Text);
        OutlineColorBox.BorderBrush = outlineValid ? NormalBorderBrush : ErrorBorderBrush;
        var rightValid = IsHexColor(RightClickColorBox.Text);
        AccentColorBox.BorderBrush = accentValid
            ? NormalBorderBrush
            : ErrorBorderBrush;
        RightClickColorBox.BorderBrush = rightValid
            ? NormalBorderBrush
            : ErrorBorderBrush;

        if (!accentValid || !outlineValid || !rightValid)
        {
            StatusText.Text = L("颜色格式应为 #RRGGBB 或 #AARRGGBB。");
            return;
        }

        if (!CursorColors.IsMonochrome(_settings.ColorMode))
        {
            var display = new CursorColors(AccentColorBox.Text.ToUpperInvariant(),
                OutlineColorBox.Text.ToUpperInvariant());
            if (CursorColors.BothTransparent(display.Fill, display.Outline))
            {
                AccentColorBox.BorderBrush = OutlineColorBox.BorderBrush = ErrorBorderBrush;
                StatusText.Text = L("主色和描边不能同时完全透明。");
                return;
            }
            var original = display.Transform(_settings.ColorMode);
            _settings = _settings with { AccentColor = original.Fill, OutlineColor = original.Outline };
        }
        ApplyCurrentControls("颜色已应用并自动保存。");
    }

    private void AccentColorPicker_OnClick(
        object sender,
        RoutedEventArgs e) =>
        ShowColorPicker(AccentColorBox);

    private void OutlineColorPicker_OnClick(
        object sender, RoutedEventArgs e) =>
        ShowColorPicker(OutlineColorBox);

    private void RightClickColorPicker_OnClick(
        object sender,
        RoutedEventArgs e) =>
        ShowColorPicker(RightClickColorBox);

    private void ShowColorPicker(WpfTextBox target)
    {
        using var dialog = new FormsColorDialog
        {
            AnyColor = true,
            FullOpen = true,
            SolidColorOnly = false,
            Color = ParseDrawingColor(target.Text)
        };
        if (dialog.ShowDialog() != FormsDialogResult.OK)
        {
            return;
        }

        var alphaPrefix = target.Text.Length == 9 && IsHexColor(target.Text)
            ? target.Text.Substring(1, 2).ToUpperInvariant()
            : string.Empty;
        target.Text = alphaPrefix is { Length: 2 } && alphaPrefix != "FF"
            ? $"#{alphaPrefix}{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}"
            : $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
        ValidateAndApplyColors();
    }

    private void AutoStartBox_OnChanged(
        object sender,
        RoutedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        var enabled = AutoStartBox.IsChecked == true;
        if (!_autoStartChanged(enabled))
        {
            _isLoading = true;
            AutoStartBox.IsChecked = _settings.AutoStart;
            _isLoading = false;
            StatusText.Text = L("开机启动设置未更改。");
            return;
        }

        ApplyCurrentControls(
            enabled
                ? "已启用开机启动并自动保存。"
                : "已关闭开机启动并自动保存。");
    }

    private void ApplyCurrentControls(string status)
    {
        UpdateValueLabels();
        _settings = (_settings with
        {
            Preset = PresetBox.SelectedIndex switch
            {
                1 => CursorPreset.NeonTrail,
                2 => CursorPreset.SoftDot,
                3 => CursorPreset.WindowsClassic,
                _ => CursorPreset.VibeMinimal
            },
            LinkStyle = LinkStyleBox.SelectedIndex == 1
                ? LinkCursorStyle.Hand
                : LinkCursorStyle.Circle,
            RefreshRate = (int)Math.Round(RefreshRateSlider.Value),
            LowPowerMode = LowPowerModeBox.IsChecked == true,
            CompatibilityMode = CompatibilityBox.IsChecked == true,
            ExcludedApps = ExcludedAppsBox.Text,
            FollowFrequency = ((FollowProfile)FollowBox.SelectedValue).Frequency,
            CursorSize = CursorSizeSlider.Value,
            WheelPullEnabled = WheelPullBox.IsChecked == true,
            KeyPulseEnabled = KeyPulseBox.IsChecked == true,
            KeyEffect = KeyEffectBox.SelectedIndex == 0 ? KeyboardEffect.Keycap : KeyboardEffect.Symbols,
            KeyHoldMode = KeyHoldModeBox.SelectedIndex == 1 ? KeyboardHoldMode.Repeat : KeyboardHoldMode.Charge,
            KeyRepeatRate = (int)Math.Round(KeyRepeatSlider.Value),
            KeycapSize = KeyEffectBox.SelectedIndex == 0 ? KeySizeSlider.Value : _settings.KeycapSize,
            KeyGlyphSize = KeyEffectBox.SelectedIndex == 0 ? _settings.KeyGlyphSize : KeySizeSlider.Value,
            ShowKeyLetters = ShowKeyLettersBox.IsChecked == true,
            VelocityStretchStrength = StretchSlider.Value,
            InertiaSpeed = InertiaSpeedSlider.Value,
            TransitionSpeed = TransitionSlider.Value,
            ReleaseBounceEnergy = BounceSlider.Value,
            StrokeWidth = StrokeWidthSlider.Value,
            RightClickColor = IsHexColor(RightClickColorBox.Text)
                ? RightClickColorBox.Text.ToUpperInvariant()
                : _settings.RightClickColor,
            HideNativeCursor = HideNativeCursorBox.IsChecked == true,
            ExcludeFromCapture = ExcludeFromCaptureBox.IsChecked == true,
            ShellCursorFallback = ShellFallbackBox.IsChecked == true,
            ShellCursorAnimation = ShellAnimationBox.IsChecked == true,
            PauseInFullscreen = PauseInFullscreenBox.IsChecked == true,
            ClickAnchorSnap = ClickAnchorSnapBox.IsChecked == true,
            FinderEnabled = FinderEnabledBox.IsChecked == true,
            FinderStars = FinderStarsBox.IsChecked == true,
            FinderZoom = FinderZoomBox.SelectedIndex + 2,
            FinderHoldSeconds = FinderHoldBox.SelectedIndex >= 0 && FinderHoldBox.SelectedIndex < FinderHoldChoices.Length
                ? FinderHoldChoices[FinderHoldBox.SelectedIndex]
                : _settings.FinderHoldSeconds,
            FinderElasticity = FinderElasticityBox.SelectedIndex + 1,
            AutoStart = AutoStartBox.IsChecked == true,
            ShowTrayIcon = TrayIconBox.IsChecked == true,
            ShowDiagnostics = DiagnosticsBox.IsChecked == true
        }).Normalize();

        UpdateSamples();
        _settingsChanged(_settings);
        ApplyLanguage();
        StatusText.Text = Localization.Text(status, _settings.Language);
    }

    private void UpdateValueLabels()
    {
        var compatible = CompatibilityBox.IsChecked == true;
        var lowPower = LowPowerModeBox.IsChecked == true || compatible;
        var repeatMode = KeyHoldModeBox.SelectedIndex == 1;
        var repeatRate = (int)Math.Round(KeyRepeatSlider.Value);
        KeyRepeatRow.Visibility = repeatMode ? Visibility.Visible : Visibility.Collapsed;
        KeyRepeatValue.Text = _settings.Language == UiLanguage.English ? $"{repeatRate} /s" : $"{repeatRate} 次/秒";
        var keyStyle = repeatMode
            ? _settings.Language == UiLanguage.English
                ? $"Repeats at {repeatRate} /s while held"
                : $"按住时以 {repeatRate} 次/秒连续冒出"
            : KeyEffectBox.SelectedIndex == 0 ? L("按住越久，键帽弹得越高") : L("一次一枚，按住越久飞得越远");
        var keyLabel = ShowKeyLettersBox.IsChecked == true ? L("显示真实按键")
            : KeyEffectBox.SelectedIndex == 0 ? L("使用空白键帽") : L("使用随机符号");
        KeyEffectHint.Text = KeyPulseBox.IsChecked == true
            ? $"{keyStyle} · {(ShowKeyLettersBox.IsChecked == true ? keyLabel : _settings.Language == UiLanguage.English ? char.ToUpperInvariant(keyLabel[0]) + keyLabel[1..] : keyLabel)}"
            : _settings.Language == UiLanguage.English
                ? ShowKeyLettersBox.IsChecked == true
                    ? "When enabled, actual key labels appear beside the cursor."
                    : $"When enabled, {keyLabel} appear beside the cursor."
                : $"开启后会在指针旁{keyLabel}。";
        KeySizeValue.Text = $"{KeySizeSlider.Value:0.00}×";
        PauseInFullscreenBox.IsEnabled = !compatible;
        PauseInFullscreenBox.Content = compatible ? L("全屏自动避让（兼容模式下暂不生效）") : L("全屏游戏与视频时自动避让");
        var effectiveRate = lowPower ? Math.Min(60, RefreshRateSlider.Value) : RefreshRateSlider.Value;
        RefreshRateValue.Text = $"{effectiveRate:0} Hz";
        RefreshRateSlider.IsEnabled = !lowPower;
        RefreshDetails.Tag = (compatible ? L("兼容模式") : lowPower ? L("轻量模式已开") : L("轻量模式与刷新率"))
            + $" · {effectiveRate:0} Hz";
        LowPowerHint.Text = compatible ? L("Winlator 兼容模式已限帧，备用指针最高 30 帧。") : lowPower
            ? _settings.Language == UiLanguage.English
                ? $"Fallback cursor is capped at 30 FPS. Disabling this restores {RefreshRateSlider.Value:0} Hz."
                : $"备用指针最高 30 帧。关闭后恢复到 {RefreshRateSlider.Value:0} Hz。"
            : L("桌面和辅助显示最高 60 帧，备用指针最高 30 帧。所有预设通用。");
        CursorSizeValue.Text = $"{CursorSizeSlider.Value:0.00}×";
        StretchValue.Text = $"{StretchSlider.Value:0.00}×";
        InertiaSpeedValue.Text = $"{InertiaSpeedSlider.Value:0.0}";
        TransitionValue.Text = $"{TransitionSlider.Value:0.0}";
        BounceValue.Text = BounceSlider.Value == 0 ? L("关闭") : $"{BounceSlider.Value:0.00}×";
        StrokeWidthValue.Text = $"{StrokeWidthSlider.Value:0.0} px";
        UpdateColorSwatches();
    }

    private void ImportButton_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = L("导入 MorphCursor 主题"),
            Filter = _settings.Language == UiLanguage.English
                ? "MorphCursor theme (*.json)|*.json|All files (*.*)|*.*"
                : "MorphCursor 主题 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var document = CursorThemeCodec.Deserialize(
                File.ReadAllText(dialog.FileName));
            UpdateSettings(document.Settings with
            {
                Language = _settings.Language,
                AutoStart = _settings.AutoStart,
                ExcludeFromCapture = _settings.ExcludeFromCapture,
                KeyPulseEnabled = _settings.KeyPulseEnabled,
                KeyEffect = _settings.KeyEffect,
                KeyHoldMode = _settings.KeyHoldMode,
                KeyRepeatRate = _settings.KeyRepeatRate,
                KeycapSize = _settings.KeycapSize,
                KeyGlyphSize = _settings.KeyGlyphSize,
                CompatibilityMode = _settings.CompatibilityMode,
                ExcludedApps = _settings.ExcludedApps,
                ShowKeyLetters = _settings.ShowKeyLetters,
                WheelPullEnabled = _settings.WheelPullEnabled,
                LowPowerMode = _settings.LowPowerMode,
                ShowTrayIcon = _settings.ShowTrayIcon
            });
            _settingsChanged(_settings);
            StatusText.Text = _settings.Language == UiLanguage.English
                ? $"Theme imported: {document.Name}"
                : $"已导入主题：{document.Name}";
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or System.Text.Json.JsonException
            or InvalidDataException)
        {
            MessageBox.Show(
                this,
                _settings.Language == UiLanguage.English
                    ? $"Could not import this theme file.\n\n{exception.Message}"
                    : $"无法导入这个主题文件。\n\n{exception.Message}",
                L("导入失败"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ExportButton_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = L("导出 MorphCursor 主题"),
            Filter = _settings.Language == UiLanguage.English
                ? "MorphCursor theme (*.json)|*.json"
                : "MorphCursor 主题 (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = $"MorphCursor-{_settings.Preset}.json"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(
                dialog.FileName,
                CursorThemeCodec.Serialize(
                    _settings,
                    $"{_settings.Preset} Custom"));
            StatusText.Text = _settings.Language == UiLanguage.English
                ? $"Theme exported: {dialog.FileName}"
                : $"主题已导出：{dialog.FileName}";
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                this,
                _settings.Language == UiLanguage.English
                    ? $"Could not save the theme file.\n\n{exception.Message}"
                    : $"无法保存主题文件。\n\n{exception.Message}",
                L("导出失败"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ResetButton_OnClick(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            this,
            _settings.Language == UiLanguage.English
                ? $"Reset {GetPresetDisplayName(_settings.Preset)} to its factory settings?"
                : $"要恢复“{GetPresetDisplayName(_settings.Preset)}”的出厂参数吗？",
            L("恢复当前预设"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        UpdateSettings(PresetProfiles.ApplyGlobalSettings(
            PresetCatalog.Create(_settings.Preset),
            _settings));
        _settingsChanged(_settings);
        StatusText.Text = L("当前预设已恢复出厂参数并自动保存。");
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) =>
        Close();

    private void PlaygroundLinkButton_OnPreviewMouseDown(
        object sender,
        MouseButtonEventArgs e)
    {
        _playgroundClicks++;
        var buttonName = e.ChangedButton switch
        {
            MouseButton.Left => L("左键"),
            MouseButton.Right => L("右键"),
            MouseButton.Middle => L("中键"),
            _ => L("按键")
        };
        PlaygroundFeedbackText.Text = _settings.Language == UiLanguage.English
            ? $"Link clicked ({buttonName}) · #{_playgroundClicks}"
            : $"链接已响应{buttonName}点击 · 第 {_playgroundClicks} 次";
    }

    private void PlaygroundForbidden_OnMouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        PlaygroundFeedbackText.Text = _settings.LeftButtonAnimation == ButtonAnimation.None
            ? L("左键动效已关闭。")
            : L("已触发禁止指针的轻微震动。");
    }

    private void PlaygroundTextBox_OnPreviewMouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        if (PlaygroundTextBox.SelectionLength > 0 &&
            (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            var point = e.GetPosition(PlaygroundTextBox);
            var charIndex = PlaygroundTextBox.GetCharacterIndexFromPoint(
                point,
                snapToText: true);
            if (charIndex >= PlaygroundTextBox.SelectionStart &&
                charIndex <= PlaygroundTextBox.SelectionStart + PlaygroundTextBox.SelectionLength)
            {
                // 二次从已有选区内拖拽时先收起选区，避免触发 WPF 内部 OLE 拖放切回默认拖拽光标。
                PlaygroundTextBox.SelectionLength = 0;
            }
        }
    }

    private void PlaygroundTextBox_OnPreviewQueryContinueDrag(
        object sender,
        System.Windows.QueryContinueDragEventArgs e)
    {
        e.Action = System.Windows.DragAction.Cancel;
        e.Handled = true;
    }

    private static Brush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static bool IsHexColor(string value) => CursorSettings.IsHexColor(value);

    private string GetPresetDisplayName(CursorPreset preset) =>
        preset switch
        {
            CursorPreset.NeonTrail => L("切角箭头"),
            CursorPreset.SoftDot => L("柔和圆点"),
            CursorPreset.WindowsClassic => L("Windows 经典动态"),
            _ => L("V 形指针")
        };

    private void UpdateColorSwatches()
    {
        if (IsHexColor(AccentColorBox.Text))
        {
            AccentColorSwatch.Background = new SolidColorBrush(
                (Color)WpfColorConverter.ConvertFromString(
                    AccentColorBox.Text));
        }

        if (IsHexColor(OutlineColorBox.Text))
        {
            OutlineColorSwatch.Background = new SolidColorBrush(
                (Color)WpfColorConverter.ConvertFromString(OutlineColorBox.Text));
        }

        if (IsHexColor(RightClickColorBox.Text))
        {
            RightClickColorSwatch.Background = new SolidColorBrush(
                (Color)WpfColorConverter.ConvertFromString(
                    RightClickColorBox.Text));
        }
    }

    private static DrawingColor ParseDrawingColor(string value)
    {
        if (!IsHexColor(value))
        {
            return DrawingColor.White;
        }

        var offset = value.Length == 9 ? 3 : 1;
        return DrawingColor.FromArgb(
            Convert.ToByte(value.Substring(offset, 2), 16),
            Convert.ToByte(value.Substring(offset + 2, 2), 16),
            Convert.ToByte(value.Substring(offset + 4, 2), 16));
    }
}
