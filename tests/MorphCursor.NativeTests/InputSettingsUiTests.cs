using System.Windows;
using MorphCursor.App;
using MorphCursor.App.Services;
using MorphCursor.Core;
using Button = System.Windows.Controls.Button;

internal static class InputSettingsUiTests
{
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }

    private static void CheckStoredPreference()
    {
        var temp = System.IO.Directory.CreateTempSubdirectory("MorphCursor.Labels.");
        try
        {
            var path = System.IO.Path.Combine(temp.FullName, "settings.json");
            MorphCursor.App.Configuration.SettingsStore Reopen() => new(path, path + ".bundled");
            System.IO.File.WriteAllText(path, """{"keyPulseEnabled":true}""");
            Check(Reopen().Load().ShowKeyLetters, "missing preference in 7.3.7");
            foreach (bool show in new[] { false, true })
            {
                var settings = new CursorSettings { KeyPulseEnabled = false, ShowKeyLetters = show };
                Reopen().Save(settings);
                var fresh = Reopen().Load();
                Check(fresh.ShowKeyLetters == show && !fresh.KeyPulseEnabled,
                    "restart with effects off restores the label setting");
                Reopen().Save(fresh with { KeyPulseEnabled = true, KeyEffect = KeyboardEffect.Symbols });
                Check(Reopen().Load().EffectiveKeyEffect ==
                    (show ? KeyboardEffect.KeyGlyph : KeyboardEffect.Symbols), "scatter preference after restart");
            }
        }
        finally { temp.Delete(recursive: true); }
        Console.WriteLine("PASS real settings file, legacy default, restart, opt-out and opt-in");
    }

    public static void Run()
    {
        CheckStoredPreference();
        CheckDisclosure();
        var s = new CursorSettings();
        int changes = 0;
        var w = new SettingsWindow(s, "settings.json", false, _ => false, PresetCatalog.Create,
            changed => { s = changed; changes++; });
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        try
        {
            w.AppearanceTab.IsChecked = true;
            Click(w.EditShapeSizes);
            Check(w.SizeRoles.Items.Count == Enum.GetValues<CursorState>().Length &&
                w.ShapeSizePane.Visibility == Visibility.Visible, "all shape choices");
            var layout = (FrameworkElement)w.Content;
            var size = new System.Windows.Size(w.MinWidth, 698);
            layout.Measure(size);
            layout.Arrange(new Rect(size));
            layout.UpdateLayout();
            Check(w.ShapeSizeSlider.ActualWidth > 110 && w.ResetRoleSize.ActualWidth > 60,
                "size controls fit minimum width");
            for (int i = 0; i < w.SizeRoles.Items.Count; i++) w.SizeRoles.SelectedIndex = i;
            Check(changes == 0, "browsing shapes must not save overrides");
            w.SizeRoles.SelectedIndex = 2;
            w.ShapeSizeSlider.Value = 1.4;
            w.SizeRoles.SelectedIndex = 3;
            w.ShapeSizeSlider.Value = .65;
            w.SizeRoles.SelectedIndex = 0;
            w.ShapeSizeSlider.Value = 2;
            Check(s.SizeFor(CursorState.Arrow) == 2 && s.SizeFor(CursorState.Link) == 1.4 &&
                s.SizeFor(CursorState.Text) == .65 && w.CursorSizeSlider.Value == 2, "independent UI settings");
            w.SizeRoles.SelectedIndex = 2;
            Click(w.ResetRoleSize);
            Check(s.ShapeSizes.Link == null && w.ShapeSizeSlider.Value == 2 && s.ShapeSizes.Text == .65,
                "single reset");
            Click(w.ResetAllSizes);
            Check(s.ShapeSizes == CursorSizes.Empty && s.CursorSize == 2, "reset sizes only");
            w.ButtonTab.IsChecked = true;
            w.KeyPulseBox.IsChecked = true;
            w.WheelPullBox.IsChecked = false;
            Check(s.KeyPulseEnabled && !s.WheelPullEnabled && w.ShapeSizePane.Visibility == Visibility.Collapsed,
                "keyboard and wheel preferences");
            Check(s.ShowKeyLetters && w.ShowKeyLettersBox.IsChecked == true, "key labels start enabled");
            w.ShowKeyLettersBox.IsChecked = false;
            w.KeyPulseBox.IsChecked = false;
            w.KeyPulseBox.IsChecked = true;
            Check(!s.ShowKeyLetters && w.ShowKeyLettersBox.IsChecked == false, "keep opt-out after toggling effects");
            w.KeySizeSlider.Value = 1.75;
            w.KeyEffectBox.SelectedIndex = 1;
            Check(s.KeyEffect == KeyboardEffect.Symbols && !s.ShowKeyLetters && w.KeySizeSlider.Value == 1 &&
                w.KeyEffectBox.Items.Count == 2 && w.ShowKeyLettersBox.Visibility == Visibility.Visible &&
                w.ShowKeyLettersLabel.Text == "显示真实按键", "one scatter mode with optional reveal");
            w.KeySizeSlider.Value = .75;
            w.ShowKeyLettersBox.IsChecked = true;
            Check(s.KeyEffect == KeyboardEffect.Symbols && s.EffectiveKeyEffect == KeyboardEffect.KeyGlyph &&
                s.ShowKeyLetters && w.KeyEffectBox.SelectedIndex == 1,
                "switch from symbols to real key without changing style");
            w.ShowKeyLettersBox.IsChecked = false;
            Check(s.KeyEffect == KeyboardEffect.Symbols && !s.ShowKeyLetters, "switch back to anonymous symbols");
            Check(s.KeyGlyphSize == .75 && s.KeycapSize == 1.75 && !s.ShowKeyLetters, "sizes independent");
            w.ShowKeyLettersBox.IsChecked = true;
            w.KeyEffectBox.SelectedIndex = 0;
            Check(s.ShowKeyLetters && s.KeyEffect == KeyboardEffect.Keycap, "keep preference on style change");
            Check(w.KeySizeSlider.Value == 1.75 && s.CursorSize == 2, "restore cap size without changing cursor");
            w.SystemTab.IsChecked = true;
            w.AppDetails.IsExpanded = true;
            w.CompatibilityBox.IsChecked = true;
            Check(!w.PauseInFullscreenBox.IsEnabled && !s.EffectivePauseInFullscreen, "compatibility mode");
            w.CompatibilityBox.IsChecked = false;
            Check(w.PauseInFullscreenBox.IsEnabled && s.PauseInFullscreen, "original fullscreen setting");
            w.ExcludedAppsBox.Text = "mpv.exe，Magpie";
            Check(new CursorExclusions(s.ExcludedApps).Matches("mpv"), "application exclusion edited");
            w.ExcludedAppsBox.Clear();
            Check(s.ExcludedApps == "", "application exclusions cleared");
            w.AppearanceTab.IsChecked = true;
            Check(w.AppearancePane.Visibility == Visibility.Visible, "return to appearance");
        }
        finally { w.Close(); }
        VerifyAlphaConversion();
        Console.WriteLine("PASS individual size controls, linked defaults, input switches and exact native pixel conversion");
    }

    private static void CheckDisclosure()
    {
        var s = new CursorSettings { KeyPulseEnabled = false, ShowKeyLetters = false, FinderEnabled = false };
        int writes = 0;
        var w = new SettingsWindow(s, "settings.json", true, _ => false, PresetCatalog.Create,
            changed => { s = changed; writes++; });
        var layout = (FrameworkElement)w.Content;
        void Layout(double width = 1016, double height = 698)
        {
            var size = new System.Windows.Size(width, height);
            layout.Measure(size);
            layout.Arrange(new Rect(size));
            layout.UpdateLayout();
        }

        void Toggle(System.Windows.Controls.Expander section, FrameworkElement child)
        {
            Layout();
            Check(!section.IsExpanded, "advanced group starts closed");
            var header = (System.Windows.Controls.Primitives.ToggleButton)
                section.Template.FindName("HeaderSite", section);
            var body = (FrameworkElement)section.Template.FindName("Body", section);
            Check(header.ActualWidth > 300 && body.Visibility == Visibility.Collapsed, "visible disclosure header");
            header.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, true);
            Layout(w.MinWidth, w.MinHeight);
            Check(section.IsExpanded && body.Visibility == Visibility.Visible && child.ActualWidth > 30,
                "opening the group reveals controls at minimum size: " + section.Header);
            header.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, false);
            Layout();
            Check(!section.IsExpanded && body.Visibility == Visibility.Collapsed, "header closes the group");
        }

        try
        {
            Layout();
            Check(w.AppearanceTab.IsChecked == true && w.CursorSizeSlider.ActualWidth > 100 &&
                w.AccentPalette.ActualWidth > 150 && w.PageScroll.ScrollableHeight == 0, "first page basics");
            Toggle(w.ColorDetails, w.StrokeWidthSlider);
            w.MotionTab.IsChecked = true;
            Toggle(w.SpeedDetails, w.InertiaSpeedSlider);
            Toggle(w.RefreshDetails, w.RefreshRateSlider);
            w.ButtonTab.IsChecked = true;
            Toggle(w.ClickDetails, w.MiddleAnimationBox);
            Check(w.KeyboardOptions.Visibility == Visibility.Collapsed && w.KeyEffectHint.Text.Contains("空白"),
                "keyboard details deferred and privacy choice explained");
            w.FinderTab.IsChecked = true;
            Layout();
            Check(w.FinderOptions.Visibility == Visibility.Collapsed && w.PlayFinder.IsEnabled,
                "finder preview available before opt-in");
            w.ShowUpdatePage();
            Layout();
            Check(w.UpdateButton.ActualWidth > 80 && w.PageScroll.ScrollableHeight == 0,
                "system essentials fit default height");
            Toggle(w.ThemeDetails, w.RestoreSystemCursorButton);
            Toggle(w.ShellDetails, w.UiAccessBox);
            Toggle(w.AppDetails, w.ExcludedAppsBox);
            Toggle(w.AdvancedDetails, w.DiagnosticsBox);
            Check(writes == 0, "navigation and opening every group must not change settings");

            w.ButtonTab.IsChecked = true;
            w.KeyPulseBox.IsChecked = true;
            Layout();
            Check(w.KeyboardOptions.Visibility == Visibility.Visible && !s.ShowKeyLetters &&
                w.ShowKeyLettersBox.ActualWidth > 300, "show privacy choice without overwriting it");
            w.KeySizeSlider.Value = 1.5;
            w.KeyPulseBox.IsChecked = false;
            Layout();
            Check(w.KeyboardOptions.Visibility == Visibility.Collapsed && s.KeycapSize == 1.5 &&
                !s.ShowKeyLetters && !s.KeyPulseEnabled, "collapsing keeps key size and privacy");
            w.FinderTab.IsChecked = true;
            w.FinderEnabledBox.IsChecked = true;
            Layout();
            Check(w.FinderOptions.Visibility == Visibility.Visible && w.FinderZoomBox.ActualWidth > 100,
                "show finder controls when enabled");
        }
        finally { w.Close(); }
        Console.WriteLine("PASS progressive disclosure, minimal window layout, preview and opt-in controls");
    }

    private static void VerifyAlphaConversion()
    {
        // Include isolated pixels at both ends, transparent runs of every
        // length, opaque areas and every nonzero alpha.
        var pixels = new uint[65536];
        for (uint a = 1; a <= 255; a++)
        {
            int start = (int)(a - 1) * 256;
            Array.Fill(pixels, (a << 24) | ((a / 2) << 16) | ((a / 3) << 8) | a, start, (int)a);
        }
        pixels[^1] = 0x43371508;
        var actual = pixels.ToArray();
        SystemCursorModeService.NativeFrameBuffer.Unpremultiply(actual);
        for (int i = 0; i < pixels.Length; i++)
        {
            uint p = pixels[i], a = p >> 24;
            uint Channel(int shift) => ((((p >> shift) & 255) * 255 + a / 2) / a) << shift;
            var expected = a == 0 ? p : (a << 24) | Channel(16) | Channel(8) | Channel(0);
            Check(actual[i] == expected, "native alpha mismatch");
        }
    }
}
