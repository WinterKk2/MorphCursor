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
        CreateFrozenBrush(Color.FromRgb(216, 220, 213));
    private static readonly Brush ErrorBorderBrush =
        CreateFrozenBrush(Color.FromRgb(198, 83, 83));

    private readonly Action<CursorSettings> _settingsChanged;
    private readonly Func<bool, bool> _autoStartChanged;
    private readonly Func<CursorPreset, CursorSettings> _getPresetSettings;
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
        InitializeComponent();
#if MORPHCURSOR_PREVIEW
        Title = $"MorphCursor {GetType().Assembly.GetName().Version?.ToString(3)} 试用版";
        AutoStartBox.IsEnabled = false;
        AutoStartBox.Content = "试用版保留原有开机启动设置";
#endif
        SettingsPathText.Text =
            $"当前配置：{settingsPath}\n" +
            $"预设记忆：{Path.Combine(
                Path.GetDirectoryName(settingsPath) ?? string.Empty,
                "preset-profiles.json")}";
        HotkeyText.Text = hotkeyRegistered
            ? "紧急开关：Ctrl + Alt + M（随时恢复或重新启用系统指针）"
            : "警告：Ctrl + Alt + M 注册失败，请使用托盘菜单切换。";
        LoadControls(_settings);
        _isLoading = false;
    }

    public void UpdateSettings(CursorSettings settings)
    {
        _settings = settings.Normalize();
        _isLoading = true;
        LoadControls(_settings);
        _isLoading = false;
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
        LinkStyleBox.SelectedIndex =
            settings.LinkStyle == LinkCursorStyle.Hand ? 1 : 0;
        RefreshRateSlider.Value = settings.RefreshRate;
        FollowFrequencySlider.Value = settings.FollowFrequency;
        DampingSlider.Value = settings.DampingRatio;
        CursorSizeSlider.Value = settings.CursorSize;
        StretchSlider.Value = settings.VelocityStretchStrength;
        InertiaSpeedSlider.Value = settings.InertiaSpeed;
        TransitionSlider.Value = settings.TransitionSpeed;
        StrokeWidthSlider.Value = settings.StrokeWidth;
        AccentColorBox.Text = settings.AccentColor;
        RightClickColorBox.Text = settings.RightClickColor;
        AccentColorBox.BorderBrush = NormalBorderBrush;
        RightClickColorBox.BorderBrush = NormalBorderBrush;
        HideNativeCursorBox.IsChecked = settings.HideNativeCursor;
        ShellFallbackBox.IsChecked = settings.ShellCursorFallback;
        PauseInFullscreenBox.IsChecked = settings.PauseInFullscreen;
        ClickAnchorSnapBox.IsChecked = settings.ClickAnchorSnap;
        AutoStartBox.IsChecked = settings.AutoStart;
        DiagnosticsBox.IsChecked = settings.ShowDiagnostics;
        UpdateColorSwatches();
        UpdateValueLabels();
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

    private void AnyControl_OnChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        ApplyCurrentControls("修改已应用，正在自动保存…");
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
        var rightValid = IsHexColor(RightClickColorBox.Text);
        AccentColorBox.BorderBrush = accentValid
            ? NormalBorderBrush
            : ErrorBorderBrush;
        RightClickColorBox.BorderBrush = rightValid
            ? NormalBorderBrush
            : ErrorBorderBrush;

        if (!accentValid || !rightValid)
        {
            StatusText.Text = "颜色格式应为 #RRGGBB 或 #AARRGGBB。";
            return;
        }

        ApplyCurrentControls("颜色已应用并自动保存。");
    }

    private void AccentColorPicker_OnClick(
        object sender,
        RoutedEventArgs e) =>
        ShowColorPicker(AccentColorBox);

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
            StatusText.Text = "开机启动设置未更改。";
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
            FollowFrequency = FollowFrequencySlider.Value,
            DampingRatio = DampingSlider.Value,
            CursorSize = CursorSizeSlider.Value,
            VelocityStretchStrength = StretchSlider.Value,
            InertiaSpeed = InertiaSpeedSlider.Value,
            TransitionSpeed = TransitionSlider.Value,
            StrokeWidth = StrokeWidthSlider.Value,
            AccentColor = IsHexColor(AccentColorBox.Text)
                ? AccentColorBox.Text.ToUpperInvariant()
                : _settings.AccentColor,
            RightClickColor = IsHexColor(RightClickColorBox.Text)
                ? RightClickColorBox.Text.ToUpperInvariant()
                : _settings.RightClickColor,
            HideNativeCursor = HideNativeCursorBox.IsChecked == true,
            ShellCursorFallback = ShellFallbackBox.IsChecked == true,
            PauseInFullscreen = PauseInFullscreenBox.IsChecked == true,
            ClickAnchorSnap = ClickAnchorSnapBox.IsChecked == true,
            AutoStart = AutoStartBox.IsChecked == true,
            ShowDiagnostics = DiagnosticsBox.IsChecked == true
        }).Normalize();

        _settingsChanged(_settings);
        StatusText.Text = status;
    }

    private void UpdateValueLabels()
    {
        RefreshRateValue.Text = $"{RefreshRateSlider.Value:0} Hz";
        FollowFrequencyValue.Text = $"{FollowFrequencySlider.Value:0.0}";
        DampingValue.Text = $"{DampingSlider.Value:0.00}";
        CursorSizeValue.Text = $"{CursorSizeSlider.Value:0.00}×";
        StretchValue.Text = $"{StretchSlider.Value:0.00}×";
        InertiaSpeedValue.Text = $"{InertiaSpeedSlider.Value:0.0}";
        TransitionValue.Text = $"{TransitionSlider.Value:0.0}";
        StrokeWidthValue.Text = $"{StrokeWidthSlider.Value:0.0} px";
        UpdateColorSwatches();
    }

    private void ImportButton_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "导入 MorphCursor 主题",
            Filter = "MorphCursor 主题 (*.json)|*.json|所有文件 (*.*)|*.*",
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
                AutoStart = _settings.AutoStart
            });
            _settingsChanged(_settings);
            StatusText.Text = $"已导入主题：{document.Name}";
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or System.Text.Json.JsonException
            or InvalidDataException)
        {
            MessageBox.Show(
                this,
                $"无法导入这个主题文件。\n\n{exception.Message}",
                "导入失败",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ExportButton_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "导出 MorphCursor 主题",
            Filter = "MorphCursor 主题 (*.json)|*.json",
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
            StatusText.Text = $"主题已导出：{dialog.FileName}";
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                this,
                $"无法保存主题文件。\n\n{exception.Message}",
                "导出失败",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ResetButton_OnClick(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            this,
            $"要恢复“{GetPresetDisplayName(_settings.Preset)}”的出厂参数吗？",
            "恢复当前预设",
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
        StatusText.Text = "当前预设已恢复出厂参数并自动保存。";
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
            MouseButton.Left => "左键",
            MouseButton.Right => "右键",
            MouseButton.Middle => "中键",
            _ => "按键"
        };
        PlaygroundFeedbackText.Text =
            $"链接按钮已响应{buttonName}点击 #{_playgroundClicks}（观察圆环收紧与微核）。";
    }

    private void PlaygroundForbidden_OnMouseLeftButtonDown(
        object sender,
        MouseButtonEventArgs e)
    {
        PlaygroundFeedbackText.Text = "禁止区域已触发水平阻尼微震反馈。";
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

    private static bool IsHexColor(string value)
    {
        if (value.Length is not (7 or 9) || value[0] != '#')
        {
            return false;
        }

        return value.AsSpan(1).IndexOfAnyExcept(
            "0123456789abcdefABCDEF".AsSpan()) < 0;
    }

    private static string GetPresetDisplayName(CursorPreset preset) =>
        preset switch
        {
            CursorPreset.NeonTrail => "切角箭头",
            CursorPreset.SoftDot => "柔和圆点",
            CursorPreset.WindowsClassic => "Windows 经典动态",
            _ => "V 形指针"
        };

    private void UpdateColorSwatches()
    {
        if (IsHexColor(AccentColorBox.Text))
        {
            AccentColorSwatch.Background = new SolidColorBrush(
                (Color)WpfColorConverter.ConvertFromString(
                    AccentColorBox.Text));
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
