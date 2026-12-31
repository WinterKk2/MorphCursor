## MorphCursor 7.3.10 · Windows x64

### 本版更新

- **Rust 重构测试版通知** 新增可选的 Beta 体验通知：当 GitHub 发布全新的 **Rust 重构测试版本（如 `R1.0-beta.1`）** 时，会以不抢焦点的小弹窗告知你，你可以自主选择下载体验（独立目录 `MorphCursor-R1`，不覆盖当前配置），也可以一键选择「继续使用正式版」（不再重复提醒同一测试版）。
- **Windows 放大镜适配** 检测系统放大镜活跃状态（全屏、镜头、停靠模式），自动切换至系统指针路径由放大镜原生清晰放大，修复开启「截图时隐藏指针」后在放大镜中指针隐身或错位的问题。
- **远程桌面与 UU 远程兼容** 识别 Windows RDP 远程会话与 UU 远程活动窗口时自动交还原生系统指针，并增加物理坐标跳变保护，避免被控端鼠标漂移、不跟随或锁死。
- **管理员窗口快速点击响应** 增强光标追踪的鼠标按键边沿检测，改善在高权限/管理员窗口（如小黄鸭、Magpie 主界面）中快速单击中键或左右键时动效偶发无响应的问题。

### 使用提示

首次使用请下载 `MorphCursor-7.3.10-windows-x64.zip` 并完整解压，双击 `MorphCursor.exe` 即可运行。v7.3.1 及以上版本可在「系统设置 → 检查更新」中一键热更新。

### English

- **Optional Rust Beta notice** Added a non-intrusive notice when a new **Rust-rewritten Beta test build** (such as `R1.0-beta.1`) is published on GitHub. Choose to download the side-by-side Beta (isolated under `MorphCursor-R1`) or stay on the stable release without repeated prompts for the same Beta tag.
- **Windows Magnifier support** Detects active Windows Magnifier sessions (full-screen, lens, and docked) and routes through the native system cursor path so the cursor stays visible and sharply magnified even when screenshot exclusion is enabled.
- **Remote desktop & UU Remote compatibility** Automatically yields to the native system cursor during RDP sessions and active UU Remote windows, with coordinate-jump protection to prevent cursor drift or lockups.
- **Elevated window quick-click responsiveness** Improved mouse button edge detection so rapid middle/left/right clicks over elevated administrator windows reliably trigger feedback.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.9...v7.3.10)
