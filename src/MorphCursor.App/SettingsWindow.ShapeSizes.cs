using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using MorphCursor.Core;
using Button = System.Windows.Controls.Button;

namespace MorphCursor.App;

public partial class SettingsWindow
{
    private static readonly (CursorState State, string Name)[] SizeChoices =
    [
        (CursorState.Unknown, "默认大小"), (CursorState.Arrow, "常规指针"), (CursorState.Link, "链接"),
        (CursorState.Text, "文本"), (CursorState.Crosshair, "准星"), (CursorState.Move, "移动"),
        (CursorState.Wait, "忙碌"), (CursorState.AppStarting, "后台忙碌"), (CursorState.Forbidden, "禁止"),
        (CursorState.Help, "帮助"), (CursorState.UpArrow, "备用选择"), (CursorState.ResizeVertical, "垂直调整"),
        (CursorState.ResizeHorizontal, "水平调整"), (CursorState.ResizeDiagonalDown, "斜向 ↘"),
        (CursorState.ResizeDiagonalUp, "斜向 ↗")
    ];
    private readonly TextBlock[] _roleValues = new TextBlock[SizeChoices.Length];
    private bool _settingSize;

    private void PopulateSizeChoices()
    {
        for (int i = 0; i < SizeChoices.Length; i++)
        {
            var name = SizeChoices[i].Name;
            var stack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            stack.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            _roleValues[i] = new TextBlock { Style = (Style)FindResource("Small"), Margin = new Thickness(6,0,0,0) };
            stack.Children.Add(_roleValues[i]);
            var item = new ListBoxItem { Content = stack, Margin = new Thickness(4,3,4,3), ToolTip = name };
            AutomationProperties.SetName(item, name);
            SizeRoles.Items.Add(item);
        }
        SizeRoles.SelectedIndex = 1;
    }

    private void RefreshShapeSizes()
    {
        if (SizeRoles.SelectedIndex < 0) return;
        var sizes = _settings.ShapeSizes;
        int count = 0;
        for (int i = 0; i < SizeChoices.Length; i++)
        {
            var state = SizeChoices[i].State;
            var custom = sizes[state].HasValue;
            if (custom) count++;
            _roleValues[i].Text = custom || i == 0 ? $"{_settings.SizeFor(state):0.00}×" : L("跟随");
            _roleValues[i].FontWeight = custom ? FontWeights.SemiBold : FontWeights.Normal;
        }
        ShapeSizeCount.Text = count == 0 ? L("文字、链接、窗口缩放等")
            : _settings.Language == UiLanguage.English
                ? count == 1 ? "1 custom size" : $"{count} custom sizes"
                : $"{count} 项单独设置";
        if (ShapeSizePane.Visibility != Visibility.Visible) return;
        var (role, sourceLabel) = SizeChoices[SizeRoles.SelectedIndex];
        var label = L(sourceLabel);
        _settingSize = true;
        ShapeSizeSlider.Value = _settings.SizeFor(role);
        _settingSize = false;
        AutomationProperties.SetName(ShapeSizeSlider, role == CursorState.Unknown ? label
            : _settings.Language == UiLanguage.English ? $"{label} size" : $"{label}大小");
        SizeRoleName.Text = label;
        ShapeSizeValue.Text = $"{ShapeSizeSlider.Value:0.00}×";
        ResetAllSizes.IsEnabled = count > 0;
        ResetRoleSize.IsEnabled = sizes[role].HasValue;
        PreviewLabel.Text = $"{label}  ·  {ShapeSizeValue.Text}";
        LivePointer.Configure(_settings, large: true, state: role);
    }

    private void EditShapeSizes_OnClick(object sender, RoutedEventArgs e)
    {
        AppearancePane.Visibility = Visibility.Collapsed;
        ShapeSizePane.Visibility = Visibility.Visible;
        RefreshShapeSizes();
        PageScroll.ScrollToTop();
    }

    private void BackToAppearance_OnClick(object sender, RoutedEventArgs e)
    {
        ShapeSizePane.Visibility = Visibility.Collapsed;
        AppearancePane.Visibility = Visibility.Visible;
        UpdateSamples();
    }

    private void SizeRoles_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        if (SizeRoles.SelectedIndex < 0 && e.RemovedItems.Count > 0)
            SizeRoles.SelectedItem = e.RemovedItems[0];
        else RefreshShapeSizes();
    }

    private void ShapeSizeSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isLoading || _settingSize || SizeRoles.SelectedIndex < 0) return;
        var (state, sourceLabel) = SizeChoices[SizeRoles.SelectedIndex];
        var label = L(sourceLabel);
        var value = Math.Round(e.NewValue, 2);
        if (state == CursorState.Unknown)
        {
            CursorSizeSlider.Value = value;
            return;
        }
        ApplySizes(_settings.ShapeSizes.Set(state, value), _settings.Language == UiLanguage.English
            ? $"{label} set to {value:0.00}×"
            : $"{label}已单独设置为 {value:0.00}×");
    }

    private void ResetSize_OnClick(object sender, RoutedEventArgs e)
    {
        var (state, sourceLabel) = SizeChoices[SizeRoles.SelectedIndex];
        var label = L(sourceLabel);
        if (sender == ResetAllSizes) ApplySizes(CursorSizes.Empty, L("当前预设的所有形态已跟随默认大小"));
        else ApplySizes(_settings.ShapeSizes.Set(state, null), _settings.Language == UiLanguage.English
            ? $"{label} now follows the default size"
            : $"{label}已跟随默认大小");
    }

    private void ApplySizes(CursorSizes sizes, string message)
    {
        if (_settings.ShapeSizes == sizes) return;
        _settings = _settings with { ShapeSizes = sizes };
        RefreshShapeSizes();
        _settingsChanged(_settings);
        StatusText.Text = message;
    }

    private void DemoInput_OnClick(object sender, RoutedEventArgs e)
    {
        var direction = ((Button)sender).Tag as string;
        LivePointer.DemoInput(direction switch { "Up" => 120, "Down" => -120, _ => 0 });
    }
}
