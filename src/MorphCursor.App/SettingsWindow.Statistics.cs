using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MorphCursor.App.Configuration;
using MorphCursor.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MessageBox = System.Windows.MessageBox;

namespace MorphCursor.App;

public partial class SettingsWindow
{
    private KeyStatisticsStore? _stats;
    private Action? _statsSwitched;
    private Func<bool>? _isCounting;
    private Func<bool>? _isCountingMouse;
    private bool MouseSelected => StatsDevice.SelectedIndex == 1;
    private bool StatsEnabled => MouseSelected ? _stats?.Counts.MouseEnabled == true : _stats?.Counts.Enabled == true;
    private DispatcherTimer? _statsTimer;
    private long _statsRevision = -1;
    private long _travelRevision = -1;
    private (DateOnly Day, bool Today, bool Enabled, bool Running, string? Warning) _noticeState;
    private (int Detected, int Backup, bool Enabled)? _dpiState;
    private int _hoverKey;
    private bool _allRanks;
    private readonly List<(int Id, Border Cap, TextBlock Face, long Count, int Level)> _keys = [];
    private static readonly Brush[] HeatColors =
    [
        CreateFrozenBrush(Color.FromRgb(242, 241, 235)), CreateFrozenBrush(Color.FromRgb(220, 233, 215)),
        CreateFrozenBrush(Color.FromRgb(182, 211, 190)), CreateFrozenBrush(Color.FromRgb(130, 176, 150)),
        CreateFrozenBrush(Color.FromRgb(79, 135, 111)), CreateFrozenBrush(Color.FromRgb(42, 92, 76))
    ];
    private static readonly Brush HeatInk = CreateFrozenBrush(Color.FromRgb(43, 66, 57));

    internal void BindStatistics(KeyStatisticsStore store, Action switched, Func<bool> isCounting,
        Func<bool>? isCountingMouse = null)
    {
        _stats = store;
        _statsSwitched = switched;
        _isCounting = isCounting;
        _isCountingMouse = isCountingMouse;
        IsVisibleChanged += (_, _) => UpdateStatsTimer();
        StateChanged += (_, _) => UpdateStatsTimer();
        Closed += (_, _) => _statsTimer?.Stop();
        if (StatsTab.IsChecked == true) ShowStatistics(true);
    }

    private void ShowStatistics(bool show)
    {
        SamplePane.Visibility = OptionsPane.Visibility = HotkeyText.Visibility =
            StatusText.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        StatsPane.Visibility = StatsPrivacy.Visibility = ClearCounts.Visibility =
            show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
        {
            if (StatsDevice.SelectedIndex < 0) StatsDevice.SelectedIndex = 0;
            if (StatsPeriod.SelectedIndex < 0) StatsPeriod.SelectedIndex = 0;
            RefreshStatistics(true);
        }
        UpdateStatsTimer();
    }

    private void UpdateStatsTimer()
    {
        if (!IsVisible || WindowState == WindowState.Minimized || StatsTab.IsChecked != true ||
            _stats == null || (!StatsEnabled && (!MouseSelected || _stats.Counts.TodayTravel == default) &&
                !(MouseSelected ? _stats.Counts.MouseToday : _stats.Counts.Today).ContainsAnyExcept(0L)))
        {
            _statsTimer?.Stop();
            return;
        }
        if (_statsTimer == null)
        {
            _statsTimer = new DispatcherTimer(DispatcherPriority.Background);
            _statsTimer.Tick += (_, _) => RefreshStatistics(false);
        }
        _statsTimer.Interval = TimeSpan.FromMilliseconds(StatsEnabled ? 350 : 10000);
        _statsTimer.Start();
    }

    private void CountKeys_OnClick(object sender, RoutedEventArgs e)
    {
        if (_stats == null) return;
        if (MouseSelected) _stats.Counts.SetMouseEnabled(CountKeysBox.IsChecked == true);
        else _stats.Counts.SetEnabled(CountKeysBox.IsChecked == true);
        _statsSwitched?.Invoke();
        _stats.Flush();
        RefreshStatistics(true);
        UpdateStatsTimer();
    }

    private void ClearCounts_OnClick(object sender, RoutedEventArgs e)
    {
        var device = MouseSelected ? L("鼠标") : L("键盘");
        var title = MouseSelected ? L("清空鼠标统计") : L("清空键盘统计");
        if (_stats == null || MessageBox.Show(this,
            _settings.Language == UiLanguage.English
                ? $"This clears today's and lifetime {device.ToLowerInvariant()} statistics and cannot be undone. Continue?"
                : $"将清空{device}的今日和累计统计，清空后无法恢复。要继续吗？", title,
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        ResetStatistics();
    }

    internal void ResetStatistics()
    {
        if (_stats == null) return;
        if (MouseSelected) _stats.Counts.ResetMouse();
        else _stats.Counts.Reset();
        _stats.Flush();
        RefreshStatistics(true);
        UpdateStatsTimer();
    }

    private void ApplyStatsDeviceLabels()
    {
        bool mouse = MouseSelected;
        if (!mouse) StatsHint.Text = L("长按只算一次。暂停动画、进入避让或安全界面时暂停统计。");
        StatsPrivacy.Text = mouse ? L("统计仅保存在本机，不保存点击位置或移动轨迹。")
            : L("次数仅保存在本机，不保存输入内容或按键顺序。");
        CountKeysBox.ToolTip = mouse ? L("统计按键、滚轮和移动距离。暂停动画、进入避让或安全界面时暂停统计。")
            : L("只保存每个按键的次数。部分网页密码框无法自动识别，输入敏感信息前可关闭统计。");
        AutomationProperties.SetName(CountKeysBox, mouse ? L("开启鼠标统计") : L("开启键盘统计"));
        ClearCounts.Content = mouse ? L("清空鼠标统计") : L("清空键盘统计");
    }

    private void RefreshStatisticsLanguage()
    {
        _noticeState = default;
        _dpiState = null;
        _statsRevision = -1;
        _travelRevision = -1;
        for (int i = 0; i < _keys.Count; i++)
        {
            var (id, cap, face, count, level) = _keys[i];
            if (id is 8 or 32 or 93)
            {
                var label = id == 8 ? (_settings.Language == UiLanguage.English ? "Bksp" : "退格") : KeyName(id);
                face.Text = label;
                face.FontSize = label.Length >= 4 ? 11 : 12;
            }
            if (count >= 0)
                AutomationProperties.SetName(cap, $"{KeyName(id)} {FormatCount(count, "press", "presses", "次")}");
        }
        ApplyStatsDeviceLabels();
        if (_stats != null) RefreshStatistics(true);
    }

    private string FormatCount(long value, string singular, string plural, string zhUnit) =>
        _settings.Language == UiLanguage.English
            ? $"{value:N0} {(value == 1 ? singular : plural)}"
            : $"{value:N0} {zhUnit}";

    private void StatsDevice_OnChanged(object sender, SelectionChangedEventArgs e)
    {
        if (StatsDevice.SelectedIndex < 0) { StatsDevice.SelectedIndex = 0; return; }
        _dpiState = null;
        bool mouse = MouseSelected;
        MouseSummary.Visibility = MouseDetails.Visibility =
            mouse ? Visibility.Visible : Visibility.Collapsed;
        KeyboardSummary.Visibility = KeyboardDetails.Visibility = mouse ? Visibility.Collapsed : Visibility.Visible;
        SummaryRow.Height = new GridLength(mouse ? 62 : 112);
        RangeRow.Height = new GridLength(mouse ? 112 : 62);
        Grid.SetRow(StatsRange, mouse ? 0 : 1);
        ApplyStatsDeviceLabels();
        RefreshStatistics(true);
        UpdateStatsTimer();
    }

    private void StatsPeriod_OnChanged(object sender, SelectionChangedEventArgs e)
    {
        if (StatsPeriod.SelectedIndex < 0) StatsPeriod.SelectedIndex = 0;
        else
        {
            RankingScroll.ScrollToTop();
            RefreshStatistics(true);
        }
    }

    private void StatsExpand_OnClick(object sender, RoutedEventArgs e)
    {
        _allRanks = !_allRanks;
        RankingScroll.ScrollToTop();
        RefreshStatistics(true);
    }

    private void ShowStatisticsContent(KeyStatistics counts)
    {
        bool mouse = MouseSelected;
        bool show = StatsEnabled || (mouse
            ? counts.AllTravel != default || counts.MouseAll.ContainsAnyExcept(0L)
            : counts.All.ContainsAnyExcept(0L));
        StatsDashboard.Visibility = ClearCounts.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        StatsIntro.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        DpiControls.Visibility = show && mouse ? Visibility.Visible : Visibility.Collapsed;
        if (show)
        {
            if (!mouse && _keys.Count == 0) BuildKeyboard();
            return;
        }

        MouseIcon.Visibility = mouse ? Visibility.Visible : Visibility.Collapsed;
        KeyboardIcon.Visibility = mouse ? Visibility.Collapsed : Visibility.Visible;
        StatsIntroTitle.Text = mouse ? L("鼠标统计未开启") : L("键盘统计未开启");
        StatsIntroHint.Text = mouse
            ? L("开启后可查看鼠标各键的点击次数、滚轮方向和移动距离。")
            : L("开启后可查看每天按了多少次键、哪些键最常用，以及按键热力图。");
        StatsIntroNote.Text = _stats?.Warning != null ? L(_stats.Warning) : (mouse
            ? L("只想统计鼠标时，单独打开右上角的开关即可。")
            : L("部分密码框无法识别，输入敏感信息前请关闭统计。"));
    }

    private void RefreshStatistics(bool force)
    {
        if (_stats == null) return;
        var counts = _stats.Counts;
        counts.SetDay(DateOnly.FromDateTime(DateTime.Now));
        var today = StatsPeriod.SelectedIndex != 1;
        var enabled = StatsEnabled;
        if (force) ShowStatisticsContent(counts);
        var running = enabled && (MouseSelected ? _isCountingMouse : _isCounting)?.Invoke() == true;
        var notice = (counts.Day, today, enabled, running, _stats.Warning);
        if (notice != _noticeState)
        {
            _noticeState = notice;
            StatsNotice.Text = _stats.Warning != null ? L(_stats.Warning) : (!enabled
                ? L("未开启统计 · 已有次数保留在本机")
                : !running ? L("当前已暂停，返回普通桌面后继续")
                : today
                    ? _settings.Language == UiLanguage.English
                        ? $"Counting · {counts.Day.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}, resets at midnight"
                        : $"统计中 · {counts.Day:MM 月 dd 日}，本地时间零点重置"
                    : L("统计中 · 自首次开启或上次清空起累计"));
        }
        if (MouseSelected && (force || _travelRevision != counts.TravelRevision))
        {
            _travelRevision = counts.TravelRevision;
            RefreshTravel(counts, today);
        }
        var revision = MouseSelected ? counts.MouseRevision : counts.Revision;
        if (!force && _statsRevision == revision) return;
        _statsRevision = revision;
        CountKeysBox.IsChecked = enabled;
        StatsToggleText.Text = enabled ? L("统计已开启") : L("开启统计");
        if (MouseSelected)
        {
            RefreshMouseStatistics(counts, today);
            return;
        }
        var values = today ? counts.Today : counts.All;
        long total = 0, day = 0;
        int distinct = 0;
        Span<int> best = stackalloc int[KeyStatistics.KeyCount];
        int used = 0;
        for (int i = 1; i < values.Length; ++i)
        {
            total += counts.All[i];
            day += counts.Today[i];
            if (counts.Today[i] > 0) ++distinct;
            if (values[i] == 0) continue;
            int j = used++;
            // When collapsed, keep the top five only. Equal counts stay
            // in key order, just as in the expanded ranking.
            if (!_allRanks && j >= 5)
            {
                if (values[i] <= values[best[4]]) continue;
                j = 4;
            }
            while (j > 0 && values[i] > values[best[j - 1]])
            {
                best[j] = best[j - 1];
                --j;
            }
            best[j] = i;
        }
        CountToday.Text = day.ToString("N0");
        CountLifetime.Text = total.ToString("N0");
        CountDistinct.Text = distinct.ToString("N0");
        ClearCounts.IsEnabled = total != 0;
        var peak = used == 0 ? 0 : values[best[0]];
        for (int i = 0; i < _keys.Count; ++i)
        {
            var (id, cap, face, count, previousLevel) = _keys[i];
            int level = values[id] == 0 ? 0 : 1 + (int)Math.Round(4 * Math.Sqrt((double)values[id] / peak));
            if (level == previousLevel && count == values[id]) continue;
            if (level != previousLevel)
            {
                cap.Background = HeatColors[level];
                face.Foreground = level >= 4 ? System.Windows.Media.Brushes.White : HeatInk;
            }
            if (count != values[id])
                AutomationProperties.SetName(cap, $"{KeyName(id)} {FormatCount(values[id], "press", "presses", "次")}");
            _keys[i] = (id, cap, face, values[id], level);
        }
        ShowKeyDetail();
        RankingEmpty.Visibility = peak > 0 ? Visibility.Collapsed : Visibility.Visible;
        RankingEmptyText.Text = counts.Enabled ? L("按下第一个键，看看排行") : L("开启统计后试着按几个键");
        StatsExpand.Visibility = used > 5 ? Visibility.Visible : Visibility.Collapsed;
        StatsExpand.Content = _allRanks ? L("收起") : L("查看全部");
        RankingScroll.VerticalScrollBarVisibility = _allRanks && used > 5
            ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        int visible = _allRanks ? used : Math.Min(5, used);
        if (StatsRanking.Children.Count > visible)
            StatsRanking.Children.RemoveRange(visible, StatsRanking.Children.Count - visible);
        for (int i = 0; i < visible; i++)
            UpdateBar(StatsRanking, i, KeyName(best[i]), values[best[i]], peak, FormatCount(values[best[i]], "press", "presses", "次"));
    }

    private static readonly string[] WheelLabels = ["↑  向上", "↓  向下", "←  向左", "→  向右"];

    private void RefreshMouseStatistics(KeyStatistics counts, bool today)
    {
        const int buttons = (int)MouseAction.WheelUp;
        static long Sum(ReadOnlySpan<long> values)
        {
            long sum = 0;
            foreach (var value in values) sum += value;
            return sum;
        }
        var values = today ? counts.MouseToday : counts.MouseAll;
        long clicks = Sum(values[..buttons]);
        long wheel = Sum(values[buttons..]);
        TotalClicks.Text = clicks.ToString("N0");
        TotalWheel.Text = wheel.ToString("N0");
        ClearCounts.IsEnabled = counts.AllTravel != default || counts.MouseAll.ContainsAnyExcept(0L);
        ClickTotal.Text = _settings.Language == UiLanguage.English ? FormatCount(clicks, "click", "clicks", "次") : $"共 {clicks:N0} 次";
        WheelTotal.Text = _settings.Language == UiLanguage.English ? FormatCount(wheel, "step", "steps", "格") : $"共 {wheel:N0} 格";
        long peak = 0;
        for (int i = 0; i < buttons; ++i) peak = Math.Max(peak, values[i]);
        void ButtonCount(TextBlock text, System.Windows.Shapes.Shape shape, long value)
        {
            text.Text = value.ToString("N0");
            text.FontSize = text.Text.Length > 8 ? 14 : 21;
            shape.Fill = HeatColors[value == 0 ? 0 : 1 + (int)Math.Round(4 * Math.Sqrt((double)value / peak))];
        }
        ButtonCount(LeftClicks, LeftHeat, values[(int)MouseAction.Left]);
        ButtonCount(RightClicks, RightHeat, values[(int)MouseAction.Right]);
        ButtonCount(MiddleClicks, MiddleHeat, values[(int)MouseAction.Middle]);
        ButtonCount(X1Clicks, X1Heat, values[(int)MouseAction.X1]);
        ButtonCount(X2Clicks, X2Heat, values[(int)MouseAction.X2]);
        for (int i = 0; i < WheelLabels.Length; ++i)
            UpdateBar(WheelRows, i, L(WheelLabels[i]), values[buttons + i], wheel, FormatCount(values[buttons + i], "step", "steps", "格"));
    }

    private void RefreshTravel(KeyStatistics counts, bool today)
    {
        var travel = today ? counts.TodayTravel : counts.AllTravel;
        ScreenTravel.Text = travel.Pixels.ToString("N0");
        DeskTravel.Text = travel.Metres switch
        {
            0 when counts.DetectedDpi == 0 && counts.FallbackDpi == 0 => "—",
            >= 1000 => $"{travel.Metres / 1000:N2} {L("千米")}",
            >= 1 => $"{travel.Metres:N2} {L("米")}",
            _ => $"{travel.Metres * 100:N2} {L("厘米")}"
        };
        if (counts.AllTravel != default && !ClearCounts.IsEnabled) ClearCounts.IsEnabled = true;
        var state = (counts.DetectedDpi, counts.FallbackDpi, counts.MouseEnabled);
        if (_dpiState == state) return;
        _dpiState = state;
        bool auto = counts.DetectedDpi != 0;
        DpiSource.Text = auto ? $"G502 HERO  ·  {L("自动")} {counts.DetectedDpi} DPI" : L("备用 DPI");
        DpiBox.Visibility = auto ? Visibility.Collapsed : Visibility.Visible;
        if (!DpiBox.IsKeyboardFocusWithin)
        {
            var text = counts.FallbackDpi == 0 ? "" : counts.FallbackDpi.ToString();
            if (DpiBox.Text != text) DpiBox.Text = text;
        }
        StatsHint.Text = auto ? L("屏幕按像素累计，桌面距离根据鼠标当前 DPI 估算。")
            : counts.FallbackDpi != 0 ? L("桌面距离按备用 DPI 估算，调整后只影响后续移动。")
            : counts.MouseEnabled ? L("移动鼠标可自动识别 G502 HERO。其他鼠标可填写备用 DPI。")
            : L("开启后统计指针路程。识别到鼠标 DPI 时还会估算桌面距离。");
    }

    private void DpiBox_OnLostFocus(object sender, RoutedEventArgs e) => SaveFallbackDpi();

    private void DpiBox_OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Enter) return;
        e.Handled = true;
        SaveFallbackDpi();
        StatsDevice.Focus();
    }

    private void SaveFallbackDpi()
    {
        if (_stats == null) return;
        var text = DpiBox.Text.Trim();
        int dpi = 0;
        if (text.Length != 0 && (!int.TryParse(text, out dpi) || !KeyStatistics.ValidDpi(dpi)))
        {
            DpiBox.Text = _stats.Counts.FallbackDpi == 0 ? "" : _stats.Counts.FallbackDpi.ToString();
            return;
        }
        if (dpi == _stats.Counts.FallbackDpi) return;
        _stats.Counts.SetFallbackDpi(dpi);
        _stats.Flush();
        RefreshStatistics(true);
    }

    private void UpdateBar(StackPanel panel, int index, string label, long value, long peak, string formattedValue)
    {
        if (index >= panel.Children.Count) AddBar(panel);
        var row = (StackPanel)panel.Children[index];
        var titles = (Grid)row.Children[0];
        var bar = (Grid)row.Children[1];
        ((TextBlock)titles.Children[0]).Text = label;
        ((TextBlock)titles.Children[1]).Text = formattedValue;
        bar.ColumnDefinitions[0].Width = new GridLength(value, GridUnitType.Star);
        bar.ColumnDefinitions[1].Width = new GridLength(peak == 0 ? 1 : peak - value, GridUnitType.Star);
    }

    private void AddBar(StackPanel panel)
    {
        var row = new StackPanel { Height = 36, Margin = new Thickness(0, panel == WheelRows ? 16 : 7, 4, 1) };
        var titles = new Grid();
        titles.Children.Add(new TextBlock { FontWeight = FontWeights.SemiBold, FontSize = 13 });
        titles.Children.Add(new TextBlock { HorizontalAlignment = HorizontalAlignment.Right,
            FontSize = 12, Foreground = HeatInk });
        row.Children.Add(titles);
        var bar = new Grid { Height = 5, Margin = new Thickness(0, 6, 0, 0) };
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        var track = new Border { CornerRadius = new CornerRadius(3), Background = HeatColors[0] };
        Grid.SetColumnSpan(track, 2);
        bar.Children.Add(track);
        bar.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = HeatColors[4] });
        row.Children.Add(bar);
        panel.Children.Add(row);
    }

    private void ShowKeyDetail()
    {
        if (_hoverKey == 0 || _stats == null)
        {
            KeyDetail.Text = L("悬停查看单键次数，功能键和小键盘也计入统计。");
            return;
        }
        var counts = _stats.Counts;
        KeyDetail.Text = _settings.Language == UiLanguage.English
            ? $"{KeyName(_hoverKey)}     Today {counts.Today[_hoverKey]:N0}     All time {counts.All[_hoverKey]:N0}"
            : $"{KeyName(_hoverKey)}     今日 {counts.Today[_hoverKey]:N0} 次     累计 {counts.All[_hoverKey]:N0} 次";
    }

    private void BuildKeyboard()
    {
        foreach (var brush in HeatColors)
            HeatScale.Children.Add(new Border { Background = brush, CornerRadius = new CornerRadius(3),
                Width = 15, Height = 12, Margin = new Thickness(1.5, 0, 1.5, 0) });
        var row = new Grid();
        var edge = CreateFrozenBrush(Color.FromArgb(36, 25, 55, 40));
        void Row()
        {
            row = new Grid();
            HeatKeyboard.Children.Add(row);
        }
        void Key(int id, string? label = null, double units = 1)
        {
            var face = new TextBlock { Text = label ?? KeyName(id), FontSize = label?.Length >= 4 ? 11 : 12,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                FontWeight = FontWeights.SemiBold, Foreground = HeatInk };
            var cap = new Border { CornerRadius = new CornerRadius(6), Background = HeatColors[0], Child = face,
                BorderThickness = new Thickness(0, 0, 0, 2), BorderBrush = edge,
                Margin = new Thickness(2, 2, 2, 3) };
            cap.MouseEnter += (_, _) => { _hoverKey = id; ShowKeyDetail(); };
            cap.MouseLeave += (_, _) => { _hoverKey = 0; ShowKeyDetail(); };
            _keys.Add((id, cap, face, -1, 0));
            Grid.SetColumn(cap, row.ColumnDefinitions.Count);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(units, GridUnitType.Star) });
            row.Children.Add(cap);
        }
        Row();
        Key(192); foreach (char ch in "1234567890") Key(ch);
        Key(189); Key(187); Key(8, _settings.Language == UiLanguage.English ? "Bksp" : "退格", 2);
        Row();
        Key(9, "Tab", 1.5); foreach (char ch in "QWERTYUIOP") Key(ch);
        Key(219); Key(221); Key(220, null, 1.5);
        Row();
        Key(20, "Caps", 1.75); foreach (char ch in "ASDFGHJKL") Key(ch);
        Key(186); Key(222); Key(13, "Enter", 2.25);
        Row();
        Key(160, "Shift", 2.25); foreach (char ch in "ZXCVBNM") Key(ch);
        Key(188); Key(190); Key(191); Key(161, "Shift", 2.75);
        Row();
        Key(162, "Ctrl", 1.25); Key(91, "Win", 1.25); Key(164, "Alt", 1.25); Key(32, KeyName(32), 6.25);
        Key(165, "Alt", 1.25); Key(92, "Win", 1.25); Key(93, KeyName(93), 1.25); Key(163, "Ctrl", 1.25);
    }

    private string KeyName(int id) => id switch
    {
        >= 48 and <= 57 or >= 65 and <= 90 => ((char)id).ToString(),
        >= 96 and <= 105 => $"{L("小键盘")} {id - 96}",
        >= 112 and <= 135 => $"F{id - 111}",
        8 => L("退格"), 9 => "Tab", 13 => "Enter", 19 => "Pause", 20 => "Caps Lock",
        27 => "Esc", 32 => L("空格"), 33 => "Page Up", 34 => "Page Down", 35 => "End", 36 => "Home",
        37 => "←", 38 => "↑", 39 => "→", 40 => "↓", 44 => L("截屏"), 45 => "Insert", 46 => "Delete",
        91 => $"{L("左")} Win", 92 => $"{L("右")} Win", 93 => L("菜单"), 106 => $"{L("小键盘")} ×", 107 => $"{L("小键盘")} +",
        109 => $"{L("小键盘")} −", 110 => $"{L("小键盘")} .", 111 => $"{L("小键盘")} ÷", 144 => "Num Lock", 145 => "Scroll Lock",
        160 => $"{L("左")} Shift", 161 => $"{L("右")} Shift", 162 => $"{L("左")} Ctrl", 163 => $"{L("右")} Ctrl", 164 => $"{L("左")} Alt", 165 => $"{L("右")} Alt",
        186 => ";", 187 => "=", 188 => ",", 189 => "-", 190 => ".", 191 => "/", 192 => "`",
        219 => "[", 220 => "\\", 221 => "]", 222 => "'", _ => $"{L("按键")} {id:X2}"
    };
}
