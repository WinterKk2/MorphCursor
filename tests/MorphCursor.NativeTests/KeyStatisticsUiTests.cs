using System.IO;
using System.Text.Json;
using System.Windows;
using MorphCursor.App;
using MorphCursor.App.Configuration;
using MorphCursor.App.Interop;
using MorphCursor.Core;

internal static class KeyStatisticsUiTests
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    internal static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("MorphCursor.StatsTests.");
        var path = Path.Combine(directory.FullName, "settings.json");
        var data = Path.Combine(directory.FullName, "key-statistics.json");
        try
        {
            byte[] reply = new byte[20];
            reply[0] = 0x11; reply[1] = 0xff; reply[2] = 10; reply[3] = 0x2d;
            reply[5] = 10; reply[6] = 40; // 2600 DPI, default 800
            reply[7] = 3; reply[8] = 32;
            Check(LogitechDpi.ParseDpi(reply) == 2600 && LogitechDpi.ParseDpi(reply.AsSpan(0, 6)) == 0,
                "parse active DPI and reject truncated report");
            reply[3] = 0x21;
            Check(LogitechDpi.ParseDpi(reply) == 0, "ignore other HID++ clients");
            var s = new CursorSettings { KeyPulseEnabled = false };
            using (var store = new KeyStatisticsStore(path))
            {
                var w = new SettingsWindow(s, path, true, _ => false, PresetCatalog.Create,
                    _ => throw new InvalidOperationException("statistics changed cursor settings"));
                var changes = 0;
                w.BindStatistics(store, () => changes++, () => true, () => true);
                try
                {
                    w.StatsTab.IsChecked = true;
                    Check(w.StatsPane.Visibility == Visibility.Visible && w.SamplePane.Visibility == Visibility.Collapsed &&
                        !store.Counts.Enabled && !File.Exists(data), "default off without writing files");
                    Check(w.StatsIntro.Visibility == Visibility.Visible && w.HeatKeyboard.Children.Count == 0 &&
                        w.StatsDashboard.Visibility == Visibility.Collapsed && w.ClearCounts.Visibility == Visibility.Collapsed,
                        "first visit defers empty heatmap and destructive actions");
                    w.CountKeysBox.IsChecked = true;
                    w.CountKeysBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(store.Counts.Enabled && changes == 1 && File.Exists(data), "opt in");
                    for (int key = 65; key < 77; key++)
                        store.Counts.CountKey(key, 0, 0, store.Counts.Day, true);
                    w.StatsPeriod.SelectedIndex = 1;
                    Check(w.CountToday.Text == "12" && w.CountLifetime.Text == "12" && w.CountDistinct.Text == "12" &&
                        w.StatsRanking.Children.Count == 5 && w.HeatKeyboard.Children.Count == 5, "dashboard");
                    w.StatsExpand.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(w.StatsRanking.Children.Count == 12, "expand ranking beyond five keys");
                    w.StatsExpand.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(w.StatsRanking.Children.Count == 5, "return to top five");
                    store.Counts.CountKey(76, 1, 0, store.Counts.Day, true);
                    store.Counts.CountKey(76, 0, 0, store.Counts.Day, true);
                    w.StatsPeriod.SelectedIndex = 0;
                    var top = (System.Windows.Controls.StackPanel)w.StatsRanking.Children[0];
                    var labels = (System.Windows.Controls.Grid)top.Children[0];
                    Check(((System.Windows.Controls.TextBlock)labels.Children[0]).Text == "L", "promote key outside top five");
                    w.StatsPeriod.SelectedIndex = 1;
                    foreach (var width in new[] { 834, 1016 })
                    {
                        var root = (FrameworkElement)w.Content;
                        var size = new System.Windows.Size(width, 698);
                        root.Measure(size);
                        root.Arrange(new Rect(size));
                        root.UpdateLayout();
                        Check(w.StatsTab.ActualWidth >= 56 && w.HeatKeyboard.ActualWidth > 450 &&
                            w.CountKeysBox.ActualWidth >= 115, "statistics layout");
                    }
                    w.StatsDevice.SelectedIndex = 1;
                    Check(w.StatsIntro.Visibility == Visibility.Visible && w.DpiControls.Visibility == Visibility.Collapsed,
                        "mouse setup hidden until opt-in");
                    Check(w.MouseDetails.Visibility == Visibility.Visible && w.KeyboardDetails.Visibility == Visibility.Collapsed &&
                        !store.Counts.MouseEnabled && w.CountKeysBox.IsChecked == false && w.TotalClicks.Text == "0",
                        "mouse is separate and off by default");
                    w.CountKeysBox.IsChecked = true;
                    w.CountKeysBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    Check(changes == 2 && store.Counts.Enabled && store.Counts.MouseEnabled, "independent mouse opt-in");
                    store.Counts.CountMouse(0x155, 0, store.Counts.Day);
                    store.Counts.CountMouse(0x400, -360, store.Counts.Day);
                    store.Counts.CountMouse(0x800, 120, store.Counts.Day);
                    store.Counts.SamplePointer(50, 100, store.Counts.Day);
                    store.Counts.SamplePointer(350, -300, store.Counts.Day);
                    store.Counts.SetDetectedDpi(2600);
                    store.Counts.CountRelative(5200, store.Counts.Day);
                    w.StatsPeriod.SelectedIndex = 0;
                    Check(w.TotalClicks.Text == "5" && w.TotalWheel.Text == "4" &&
                        w.WheelTotal.Text == "共 4 格" && w.WheelRows.Children.Count == 4 && w.X2Clicks.Text == "1",
                        "button and wheel totals do not mix");
                    Check(w.ScreenTravel.Text == "500" && w.DeskTravel.Text == $"{5.08:N2} 厘米" &&
                        w.DpiSource.Text.Contains("2600") && w.DpiBox.Visibility == Visibility.Collapsed,
                        "screen and desk travel use separate units");
                    store.Counts.SetDetectedDpi(0);
                    w.StatsPeriod.SelectedIndex = 1;
                    w.DpiBox.Text = "800";
                    w.DpiBox.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
                    Check(store.Counts.FallbackDpi == 800 && w.DeskTravel.Text == $"{5.08:N2} 厘米",
                        "manual DPI is prospective only");
                    w.StatsDevice.SelectedIndex = 0;
                    Check(w.CountLifetime.Text == "13" && w.CountKeysBox.IsChecked == true, "restore keyboard panel");
                    w.SystemTab.IsChecked = true;
                    Check(w.StatsPane.Visibility == Visibility.Collapsed && w.SamplePane.Visibility == Visibility.Visible,
                        "leave statistics");
                }
                finally { w.Close(); }
            }
            using (var json = JsonDocument.Parse(File.ReadAllBytes(data)))
                Check(json.RootElement.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(
                    new[] { "All", "Day", "Enabled", "Mouse", "Today" }) &&
                    json.RootElement.GetProperty("Mouse").EnumerateObject().Select(p => p.Name).Order().SequenceEqual(
                        new[] { "All", "AllTravel", "Enabled", "FallbackDpi", "Today", "TodayTravel" }) &&
                    json.RootElement.GetProperty("Mouse").GetProperty("AllTravel").EnumerateObject()
                        .Select(p => p.Name).Order().SequenceEqual(new[] { "Metres", "Pixels" }), "only aggregate fields");
            using (var store = new KeyStatisticsStore(path))
            {
                Check(store.Counts.Enabled && store.Counts.All[65] == 1 && store.Counts.MouseEnabled &&
                    store.Counts.MouseAll[6] == 3 && store.Counts.MouseAll[8] == 1 && store.Counts.AllTravel.Pixels == 500 &&
                    store.Counts.FallbackDpi == 800 && store.Counts.DetectedDpi == 0, "restore local counts");
                store.Counts.SetEnabled(false);
                store.Flush();
            }
            using (var store = new KeyStatisticsStore(path))
            {
                Check(!store.Counts.Enabled && store.Counts.All[65] == 1, "opt out without data loss");
                var w = new SettingsWindow(s, path, true, _ => false, PresetCatalog.Create, _ => { });
                try
                {
                    w.BindStatistics(store, () => { }, () => false);
                    w.StatsTab.IsChecked = true;
                    Check(w.StatsDashboard.Visibility == Visibility.Visible && w.ClearCounts.IsEnabled &&
                        w.StatsIntro.Visibility == Visibility.Collapsed, "can inspect history even when disabled");
                    w.LanguageBox.SelectedIndex = 1;
                    store.Counts.SetEnabled(true);
                    w.BindStatistics(store, () => { }, () => true, () => true);
                    w.StatsPeriod.SelectedIndex = 0;
                    Check(!w.StatsNotice.Text.Any(c => c >= '\u4e00' && c <= '\u9fff') &&
                        w.StatsNotice.Text.Contains("resets at midnight") &&
                        w.StatsNotice.Text.Contains(store.Counts.Day.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)),
                        "English statistics notice uses invariant month name");
                    w.LanguageBox.SelectedIndex = 0;
                    store.Counts.SetEnabled(false);
                    w.ResetStatistics();
                    Check(w.StatsIntro.Visibility == Visibility.Visible, "clearing paused history returns to setup");
                    Check(w.CountToday.Text == "0" && w.CountLifetime.Text == "0" && store.Counts.MouseAll[6] == 3 &&
                        w.StatsRanking.Children.Count == 0 && !w.ClearCounts.IsEnabled, "UI reset");
                    w.StatsDevice.SelectedIndex = 1;
                    Check(w.CountKeysBox.IsChecked == true && w.ClearCounts.IsEnabled, "independent mouse state");
                    w.ResetStatistics();
                    Check(w.TotalClicks.Text == "0" && w.TotalWheel.Text == "0" && w.ScreenTravel.Text == "0" &&
                        !w.ClearCounts.IsEnabled, "mouse UI reset");
                }
                finally { w.Close(); }
            }
            using (var store = new KeyStatisticsStore(path))
                Check(!store.Counts.Enabled && !store.Counts.All.ContainsAnyExcept(0L) &&
                    store.Counts.MouseEnabled && !store.Counts.MouseAll.ContainsAnyExcept(0L) &&
                    store.Counts.AllTravel == default && store.Counts.FallbackDpi == 800, "persist reset");
            var old = Path.Combine(directory.FullName, "legacy.json");
            var keys = new long[256];
            keys[65] = 42;
            File.WriteAllBytes(old, JsonSerializer.SerializeToUtf8Bytes(new { Enabled = true,
                Day = DateOnly.FromDateTime(DateTime.Now), Today = keys, All = keys }));
            var trialPath = Path.Combine(directory.FullName, "trial", "settings.json");
            using (var store = new KeyStatisticsStore(trialPath, old))
            {
                Check(!store.Counts.Enabled && !store.Counts.MouseEnabled && store.Counts.All[65] == 42,
                    "trial imports legacy histogram without consent flags");
                store.Counts.Reset();
            }
            using (var store = new KeyStatisticsStore(trialPath, old))
                Check(store.Counts.All[65] == 0, "clearing migrated data persists");
            var buttons = new long[9];
            buttons[0] = 260;
            File.WriteAllBytes(old, JsonSerializer.SerializeToUtf8Bytes(new { Enabled = true,
                Day = DateOnly.FromDateTime(DateTime.Now), Today = keys, All = keys,
                Mouse = new { Enabled = true, Today = buttons, All = buttons } }));
            using (var store = new KeyStatisticsStore(Path.Combine(directory.FullName, "new", "settings.json"), old))
                Check(!store.Counts.Enabled && !store.Counts.MouseEnabled && store.Counts.MouseAll[0] == 260 &&
                    store.Counts.All[65] == 42 && store.Counts.AllTravel == default, "preview.8 migration");
            File.WriteAllText(data, "{invalid");
            using (var store = new KeyStatisticsStore(path))
                Check(!store.Counts.Enabled && store.Warning != null, "invalid storage fails closed");
        }
        finally { directory.Delete(true); }
        Console.WriteLine("PASS keyboard and mouse statistics UI, heatmaps, separate consent, migration, persistence, reset and corrupt file");
    }
}
