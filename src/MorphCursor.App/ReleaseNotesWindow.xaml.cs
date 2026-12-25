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
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        var version = GitHubUpdates.Current;
        Heading.Text = updated ? $"已更新至 v{version}" : $"v{version} 更新内容";
        Title = $"MorphCursor · {Heading.Text}";
        var notes = ReleaseNotes.Read();
        Highlights.ItemsSource = notes.Count != 0 ? notes :
            new[] { new ReleaseHighlight("本版更新", "请打开完整发布说明查看本次改动。") };
    }

    private void Dismiss(object sender, RoutedEventArgs e) => Close();

    private void OpenRelease(object sender, RoutedEventArgs e)
    {
        var version = GitHubUpdates.Current.Split('-')[0];
        var url = $"{GitHubUpdates.Releases}/tag/v{version}";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            System.Windows.MessageBox.Show(this, $"无法打开浏览器，请访问 {url}", "MorphCursor");
        }
    }
}
