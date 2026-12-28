# MorphCursor 可选 UIAccess 指针显示组件

这个组件用于帮助用户在开始菜单、任务栏、任务切换器等界面上看清指针。它只绘制鼠标位置附近的标准指针图像，不接收键鼠操作，不处理脚本，不修改窗口权限。设置、更新、导入主题和恢复光标都留在普通权限的主程序。

## 在设置中启用

默认关闭。GitHub 正式版内置显示组件。普通桌面沿用原有动画。主程序和更新器平时仍以普通权限运行。

1. 打开「系统设置 → 开始菜单与任务栏」，确认「隐藏 Windows 原生指针」和「系统界面使用备用指针」均已开启。
2. 选择「安装并启用 UIAccess」。首次会看到 Windows UAC 和安装确认。若取消，保留原有方式。程序不会在启动、导入主题、更新或后台检测时发起安装。
3. 确认后会在 Program Files 下的 MorphCursor 安装专用显示组件。安装进程只处理本次操作，随后退出。主程序检测组件的权限和窗口，出现「UIAccess 已就绪」后可试用。安装成功但被 Windows 拒绝启动时，可重新检测，或卸载后继续使用原方案。

### 关于本机信任

首次确认会向 Windows **本地计算机的受信任根证书颁发机构**添加一张自签名代码签名证书，影响所有用户。仅在你信任当前构建、了解风险并获准管理此设备时使用。单位管理的电脑建议使用管理员已签名部署的组件。不要关闭安全策略。

- 只对程序内置的指针组件签名。证书用途为代码签名，不能签发子证书，有效期一年。私钥只存在于签名进程内，加入信任库前即释放。不会额外写入个人证书或受信任的发布者，也不会更改 UAC 策略。
- 关闭开关只停用组件。选择「卸载组件和证书」并确认管理员操作才会清理本机信任。按安装记录核对组件哈希和证书原始内容，避免误删同名证书。若文件已被替换，先核实安装目录中的更改。
- 更换本地组件版本、证书到期或不再使用时，请先在设置中卸载组件和证书。删除便携版目录不会自动移除系统证书。卸载影响全机用户，建议先退出其他实例。
- 开关保存在当前配置目录的 uiaccess.enabled，不随主题导入。普通自动更新只替换主程序，程序不会在更新时静默修改系统信任。

### 动效和回退

- 关闭 UIAccess 返回原生指针帧方式。关闭「备用指针保留弹性和按键动效」可让回退指针保持静态。
- 进入时保留原有显示状态，避免短暂闪出静态指针。首帧超过 60 毫秒未获确认时，在下次检查回退。组件被遮挡或异常退出时也会恢复备用指针。离开系统菜单时立即通知组件隐藏。
- 支持箭头、链接、文字、等待、后台忙碌、调整大小等 14 种标准指针。安全桌面、权限更高的窗口、暂停、全屏避让及动态画布超过 256 像素时不使用辅助层。Windows 或目标应用主动隐藏、自绘或独占的指针不强制覆盖。

## 构建带本地安装入口的版本

Windows x64 环境需 .NET 8 SDK 和 MinGW-w64 的 g++、windres。构建会从源码编译并嵌入独立显示组件。可在其他构建配置中显式设置 IncludePointerHost=true。没有嵌入组件的构建只检测已安装的签名版本。

    dotnet publish src/MorphCursor.App/MorphCursor.App.csproj -c Release -r win-x64 --self-contained true -p:IncludePointerHost=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

## 可选的外部签名部署

以下步骤用于持有受信任代码签名证书的发布方或管理员。内置安装模式无需运行脚本。

### 开发者构建和签名

需要 Windows x64、MinGW-w64 的 g++ 与 windres。以下命令在仓库根目录的 64 位 PowerShell 中运行。

输入普通构建命令可生成未签名开发产物。它不能用于实际 UIAccess 授权。

    .\tools\Build-PointerHost.ps1

使用 Windows 信任的代码签名证书。私钥保留在签名机的证书存储或硬件中，不需要提供给用户。构建工具只使用明确指定的证书，不创建根证书，也不更改系统信任。

    $id = '替换为已核实的代码签名证书指纹'
    .\tools\Build-PointerHost.ps1 -CertificateThumbprint $id
    Get-AuthenticodeSignature -LiteralPath .\artifacts\access\MorphCursor.PointerHost.exe

可用 -TimestampServer 指定证书提供方的时间戳服务。交付时单独提供签名组件和经核实的发布方指纹。不要把未签名版本当成可安装包。

### 安装签名组件

管理员先核对来源和发布者。在 64 位管理员 PowerShell 中使用同一证书指纹和**已签名**的文件。先关闭 UIAccess 开关。脚本拒绝不受信任的签名、指纹不一致、重定向目录和已有文件。

    $id = '替换为已核实的发布方证书指纹'
    .\tools\Install-PointerHost.ps1 -SignedFile .\artifacts\access\MorphCursor.PointerHost.exe -CertificateThumbprint $id

组件固定安装在 %ProgramFiles%\MorphCursor\Accessibility\MorphCursor.PointerHost.exe。回到普通权限的 MorphCursor，打开开关或点击「重新检测」。对于外部签名部署，如需更换或卸载组件，先关闭开关，确认组件退出，然后由管理员移除该文件。不要取消 Windows 的签名检查或安全目录要求。

## 核查方法

1. 开关关闭，验证原生备用指针的弹性、按键反馈和静态开关。
2. 打开开关，确认已就绪。按 Win 进入开始菜单，右键任务栏并经过子菜单。随后分别测试 Alt+Tab 和 Win+G。经过搜索框、链接、窗口边缘及后台忙碌状态，关注是否存在闪烁、双指针或热点偏移。
3. 关闭开关，验证无需重启即可恢复原有方式。暂停或退出时确认无辅助层残留。
4. 改变显示缩放比例并跨屏移动。全屏避让打开时检查视频和游戏是否仍能正常避让。

在未经签名的开发机上可运行以下隔离测试。测试使用不可见的临时桌面和模拟坐标，不具备 UIAccess 权限，不能替代上述真机验收。

    .\tools\Build-PointerHost.ps1
    g++ -std=c++17 -O2 -Wall -Wextra -Werror -static -municode tests/MorphCursor.PointerHostTests/window.cpp -o artifacts/access/host-window-test.exe -ldwmapi -lgdi32 -luser32 -ladvapi32
    .\artifacts\access\host-window-test.exe
    dotnet run --project tests/MorphCursor.NativeTests -c Release -p:IncludePointerHost=true -- --test-transport --test-signing

参阅 [Microsoft 对辅助技术的安全要求](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview) 和 [Windows UAC 策略](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/user-account-control/settings-and-configuration)。
