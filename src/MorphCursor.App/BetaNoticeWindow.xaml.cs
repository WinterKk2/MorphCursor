using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using MorphCursor.App.Services;
using MorphCursor.Core;

namespace MorphCursor.App;

internal partial class BetaNoticeWindow : Window
{
    private readonly BetaRelease _beta;
    private readonly Action<string> _onDismissTag;

    internal BetaNoticeWindow(BetaRelease beta, Action<string> onDismissTag)
    {
        _beta = beta;
        _onDismissTag = onDismissTag;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;

        var english = Localization.Current == UiLanguage.English;
        var sizeSuffix = beta.Size is > 0
            ? $"（约 {beta.Size.Value / 1048576d:0.0} MB）"
            : "";
        var sizeSuffixEn = beta.Size is > 0
            ? $" (~{beta.Size.Value / 1048576d:0.0} MB)"
            : "";

        if (english)
        {
            Title = $"MorphCursor · {beta.Tag} Beta";
            BadgeText.Text = "Rust Rewrite · Beta";
            Heading.Text = $"Try the new Rust Beta ({beta.Tag})";
            LeadText.Text = $"MorphCursor {beta.Tag} is a new test version rewritten from scratch in Rust{sizeSuffixEn}. You can try it now or keep using the current stable release.";
            Point1Title.Text = "Beta test version rewritten in Rust";
            Point1Detail.Text = "Rebuilt natively with Rust + Win32 + Direct2D for a much smaller download (~1 MB) and lower memory usage. As a Beta build, minor rough edges may still be refined.";
            Point2Title.Text = "Runs side-by-side without overwriting stable";
            Point2Detail.Text = "The Beta stores its own preferences under MorphCursor-R1, leaving your current stable settings untouched so you can switch back anytime.";
            Point3Title.Text = "Your choice";
            Point3Detail.Text = "Choosing to stay on the stable version dismisses this prompt for the current Beta release. You can still view it later in System Settings.";
            DownloadButton.Content = "Download Beta  ↗";
            StayButton.Content = "Stay on stable";
        }
        else
        {
            Title = $"MorphCursor · {beta.Tag} 测试版";
            BadgeText.Text = "Rust 重构 · 测试版";
            Heading.Text = $"全新 Rust 重构测试版 {beta.Tag} 已发布";
            LeadText.Text = $"MorphCursor {beta.Tag} 是使用 Rust 全新重构的测试版本（Beta）{sizeSuffix}。你可以选择下载体验，也可以继续使用当前正式版。";
            Point1Title.Text = "使用 Rust 原生重构的测试版本";
            Point1Detail.Text = "基于 Rust + Win32 + Direct2D 重写，程序体积大幅缩小（约 1 MB）、内存占用更低；目前仍处于 Beta 测试阶段，部分细节会持续打磨。";
            Point2Title.Text = "与正式版独立并存，不覆盖原有配置";
            Point2Detail.Text = "测试版使用独立的配置目录（MorphCursor-R1），不会覆盖你现有的正式版设置与统计数据，随时可以切回正式版。";
            Point3Title.Text = "完全自主选择，不打扰日常使用";
            Point3Detail.Text = "点击「继续使用正式版」后将不再重复弹出当前测试版通知；之后如果感兴趣，仍可在「系统设置」中随时查看。";
            DownloadButton.Content = "下载 Beta 测试版  ↗";
            StayButton.Content = "继续使用正式版";
        }
    }

    private void StayStable(object sender, RoutedEventArgs e)
    {
        _onDismissTag(_beta.Tag);
        Close();
    }

    private void DownloadBeta(object sender, RoutedEventArgs e)
    {
        _onDismissTag(_beta.Tag);
        try
        {
            Process.Start(new ProcessStartInfo(_beta.PageUrl) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            var message = Localization.Current == UiLanguage.English
                ? $"Could not open a browser. Visit {_beta.PageUrl}"
                : $"无法打开浏览器，请访问 {_beta.PageUrl}";
            System.Windows.MessageBox.Show(this, message, "MorphCursor");
        }
        Close();
    }
}
