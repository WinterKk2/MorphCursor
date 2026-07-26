# 参与贡献

[English](CONTRIBUTING.md) | [简体中文](CONTRIBUTING.zh-CN.md)

欢迎提交 Bug、兼容性反馈、动画设计建议和代码改进。

在准备较大的 Pull Request 前，请先创建 Discussion 或 Issue，说明：

- 希望解决的问题和预期行为；
- 对渲染性能及高刷新率屏幕的影响；
- 对 Windows 版本、显示缩放和多显示器环境的兼容性影响；
- 若改动涉及系统指针隐藏，说明异常退出后的恢复方式。

Bug 报告应尽量包含 Windows 版本、UI 缩放比例、显示器排列、MorphCursor 版本、当前预设、目标软件及稳定复现步骤。不要上传个人文件、用户名路径、凭据或完整用户配置。

## 本地检查

```powershell
dotnet build MorphCursor.sln -c Release
dotnet run --project tests/MorphCursor.SmokeTests/MorphCursor.SmokeTests.csproj -c Release
dotnet src/MorphCursor.App/bin/Release/net8.0-windows/MorphCursor.dll `
  --headless-benchmark --metrics-output=artifacts/render-benchmark.json
```

提交前请确认：

- Release 构建为 0 警告、0 错误；
- 全部自动化测试通过；
- 修改视觉效果时附带更新后的预览图或截图；
- 修改全局输入、系统指针可见性或开机启动时完成安全检查；
- 没有提交证书、密码、令牌、个人路径或导出的用户设置。

进程注入、反作弊绕过和替代应用命中测试不属于本项目范围。
