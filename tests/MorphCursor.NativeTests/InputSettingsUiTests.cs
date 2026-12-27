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

    public static void Run()
    {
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
            w.MotionTab.IsChecked = true;
            w.KeyPulseBox.IsChecked = true;
            w.WheelPullBox.IsChecked = false;
            Check(s.KeyPulseEnabled && !s.WheelPullEnabled && w.ShapeSizePane.Visibility == Visibility.Collapsed,
                "keyboard and wheel preferences");
            w.ShowKeyLettersBox.IsChecked = true;
            Check(s.ShowKeyLetters, "session reveal");
            w.KeyPulseBox.IsChecked = false;
            w.KeyPulseBox.IsChecked = true;
            Check(!s.ShowKeyLetters && w.ShowKeyLettersBox.IsChecked == false, "disable resets reveal");
            w.KeySizeSlider.Value = 1.75;
            w.ShowKeyLettersBox.IsChecked = true;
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
            Check(!s.ShowKeyLetters && s.KeyEffect == KeyboardEffect.Keycap, "switching style opts out");
            Check(w.KeySizeSlider.Value == 1.75 && s.CursorSize == 2, "restore cap size without changing cursor");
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
