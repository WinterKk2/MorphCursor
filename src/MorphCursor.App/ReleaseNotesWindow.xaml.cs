using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using MorphCursor.App.Services;

namespace MorphCursor.App;

internal partial class ReleaseNotesWindow : Window
{
    internal ReleaseNotesWindow(bool updated)
    {
        InitializeComponent();
        Localization.Apply(this, Localization.Current);
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        var version = GitHubUpdates.Current;
        Heading.Text = Localization.Current == MorphCursor.Core.UiLanguage.English
            ? updated ? $"Updated to v{version}" : $"What's new in v{version}"
            : updated ? $"已更新至 v{version}" : $"v{version} 更新内容";
        Title = $"MorphCursor · {Heading.Text}";
        var notes = ReleaseNotes.Read(Localization.Current);
        Highlights.ItemsSource = notes.Count != 0 ? notes :
            new[] { new ReleaseHighlight(
                Localization.Current == MorphCursor.Core.UiLanguage.English ? "What's new" : "本版更新",
                Localization.Current == MorphCursor.Core.UiLanguage.English
                    ? "Open the full release notes to see what changed."
                    : "请打开完整发布说明查看本次改动。") };
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Close();

    private void OpenRelease(object sender, RoutedEventArgs e)
    {
        var version = GitHubUpdates.Current.Split('-')[0];
        var url = $"{GitHubUpdates.Releases}/tag/v{version}";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            var message = Localization.Current == MorphCursor.Core.UiLanguage.English
                ? $"Could not open a browser. Visit {url}"
                : $"无法打开浏览器，请访问 {url}";
            System.Windows.MessageBox.Show(this, message, "MorphCursor");
        }
    }
}
