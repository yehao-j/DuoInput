# DuoInput 虚拟鼠标

KVM 把最后一只鼠标从 Windows 切走后，如果远程移动和点击仍有效，但 Windows 隐藏了指针，可以单独安装这个可选的 UMDF 2 驱动。设备管理器会显示 **DuoInput Virtual Mouse**，其下有一只 HID 鼠标。驱动只声明鼠标，读取请求由 Windows 驱动框架排队和取消。它不生成移动或点击，没有键盘、后台轮询或自定义控制接口。

## 需要安装几次？重启后还有效吗？

**每套 Windows 系统只需安装一次。** 重启或关机再开机后，Windows 会自动加载虚拟鼠标，无需先启动 DuoInput 或为它开启「开机自启」。从 Mac 控制 Windows 仍需两端的 DuoInput 运行并连接。

- 切换 KVM、拔掉物理鼠标、退出或升级 DuoInput 都无需重装。单独卸载主程序也会保留虚拟鼠标。
- 换新电脑、全新安装 Windows 或手动卸载了虚拟鼠标后，如需此功能，在该系统上安装一次即可。启动 DuoInput 不会自动安装驱动。
- 重启后可打开 Windows 托盘 →「设置」，左下角显示「已就绪」就无需再安装。若个别应用主动隐藏指针，虚拟鼠标不会强制显示它，也不会修改“鼠标键”或指针方案。

## 在新电脑上使用

适用于 Windows 10 2004（19041）及以上的 x64 系统，包含 Windows 11 x64。只需新版 `DuoInput.exe`，安装时用系统自带的 Windows PowerShell 5.1，无需另装 SDK、WDK 或 Visual Studio。

1. 打开 Windows 托盘 →「设置」，等待左下角显示检测结果。打开设置只会查询设备。
2. 如果显示「未安装」，点「安装虚拟鼠标」，按提示授权并确认本机签名。看到「已就绪」就可以切走物理鼠标。已安装旧版驱动且显示「已就绪」时无需重装。
3. 如果显示「安装不完整」，先接回物理鼠标，点「清理虚拟鼠标」，再安装。如果提示重启，重启后重新打开设置检查。
4. 卸载前先接回物理鼠标，点「卸载虚拟鼠标」并确认。驱动操作立即生效，设置窗口的「取消」不会撤销操作。

**本机签名仅供可信的个人构建使用。** 安装时脚本使用一次性证书签署驱动目录文件，删除私钥后临时信任公钥证书。操作结束时清除临时信任。若安装中途断电，请检查本机 Root、TrustedPublisher 和 My 存储中以 `DuoInput Mouse Local` 开头的条目。系统策略可能禁止本机签名，请遵守所在组织的策略。对外分发应走正式驱动签名流程。

## 命令行管理已安装的设备

在 Windows PowerShell 中运行项目里的脚本。查询无需提权，卸载需要管理员权限。

```powershell
.\windows\virtual-mouse\manage.ps1 Status
.\windows\virtual-mouse\manage.ps1 Remove
```

第一行检查父设备和对应的 HID 鼠标是否都正常，第二行移除该设备及 DuoInput 的驱动包。卸载前先让 KVM 接回 Windows，避免失去指针。若另存为 `C:\Program Files\DuoInput\DuoMouse.ps1`，可以在管理员 PowerShell 运行 `& "$env:ProgramFiles\DuoInput\DuoMouse.ps1" Status` 或把最后一个参数改成 `Remove`。

## 开发者重新构建驱动

适用于 Windows x64，最低版本为 Windows 10 2004（19041）。实测系统为 Windows 10 专业版 22H2（19045）。单独构建驱动，主程序仍用原来的构建脚本。

- 在 Windows 上安装 Visual Studio C++、Windows SDK 和 WDK，在 x64 Native Tools 命令提示符运行 `windows\virtual-mouse\build.cmd`。
- 在 Mac 上使用 Xcode 的 clang 和 Zig 0.13.0 自带的 lld-link。将 NuGet 包 Microsoft.Windows.WDK.x64、Microsoft.Windows.SDK.CPP、Microsoft.Windows.SDK.CPP.x64 的 10.0.26100.6584 版本分别解压到同一个目录下以小写包名命名的子目录。运行 `windows/virtual-mouse/build-mac.sh <该目录>`，可用环境变量 `ZIG` 指定 zig 路径。

输出为 `build/virtual-mouse/DuoMouse.dll` 和 `DuoMouse.inf`。在 Mac 上编译后，将两个文件复制到 Windows 的对应目录。普通主程序构建使用仓库中的 `prebuilt` 资源。

### 更新主程序内置资源

在项目根目录执行下面的 PowerShell 命令。需要 WDK 的 Inf2Cat，按实际安装位置调整。目录文件覆盖 DLL 和 INF 的具体字节，每次改动都需重新生成。不能把本机签名后的文件作为内置资源。

```powershell
$pkg = (Resolve-Path .\build\virtual-mouse).Path
$src = (Resolve-Path .\windows\virtual-mouse).Path
Copy-Item "$src\DuoMouse.inf" $pkg -Force
& "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.0.26100.0\x86\Inf2Cat.exe" /driver:"$pkg" /os:10_X64
if ($LASTEXITCODE) { throw 'Inf2Cat failed' }
Copy-Item "$pkg\DuoMouse.dll","$pkg\DuoMouse.cat" "$src\prebuilt" -Force
.\windows\build.cmd
```

如需直接测试刚编译的 DLL 和 INF，可在管理员 PowerShell 运行 `.\windows\virtual-mouse\manage.ps1 Install -Package (Resolve-Path .\build\virtual-mouse)`。此方式需要同目录下的 `Device.cs` 和本机 Inf2Cat。注册设备使用 Windows SetupAPI，签名使用 Set-AuthenticodeSignature。

## 验证

可先运行 `.\windows\virtual-mouse\test-status.ps1`，用模拟设备测试检测逻辑。

1. 将 KVM 切到 Mac。确保 Windows 没有其他实体鼠标，运行 `Status` 应显示 `DuoInput HID mouse ready: True`。
2. 从 Mac 跨屏进入 Windows，分别悬停桌面、链接和文本，检查原生光标可见且能改变形状，再推回 Mac。
3. 重复 `Install` 应提示已安装，没有新增设备。
