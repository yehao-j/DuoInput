# DuoInput 虚拟鼠标

KVM 把最后一只鼠标从 Windows 切走后，如果远程移动和点击仍有效，但 Windows 隐藏了指针，可以单独安装这个可选的 UMDF 2 驱动。设备管理器会显示 **DuoInput Virtual Mouse**，其下有一只 HID 鼠标。驱动只声明鼠标，读取请求由 Windows 驱动框架排队和取消。它不生成移动或点击，没有键盘、后台轮询或自定义控制接口。

设备在 DuoInput 退出和 KVM 切换后仍然存在。主程序升级和卸载均独立于驱动，若要同时移除，请先卸载虚拟鼠标。它不修改“鼠标键”或指针方案。应用主动隐藏指针时仍以应用行为为准。

## 管理已安装的设备

在 Windows 的管理员 PowerShell 中运行项目里的脚本。查询和卸载无需 WDK。

```powershell
.\windows\virtual-mouse\manage.ps1 Status
.\windows\virtual-mouse\manage.ps1 Remove
```

第一行检查父设备和对应的 HID 鼠标是否都正常，第二行移除该设备及 DuoInput 的驱动包。卸载前先让 KVM 接回 Windows，避免失去指针。若另存为 `C:\Program Files\DuoInput\DuoMouse.ps1`，可以在管理员 PowerShell 运行 `& "$env:ProgramFiles\DuoInput\DuoMouse.ps1" Status` 或把最后一个参数改成 `Remove`。

## 构建

适用于 Windows x64，最低版本为 Windows 10 2004（19041）。实测系统为 Windows 10 专业版 22H2（19045）。单独构建驱动，主程序仍用原来的构建脚本。

- 在 Windows 上安装 Visual Studio C++、Windows SDK 和 WDK，在 x64 Native Tools 命令提示符运行 `windows\virtual-mouse\build.cmd`。
- 在 Mac 上使用 Xcode 的 clang 和 Zig 0.13.0 自带的 lld-link。将 NuGet 包 Microsoft.Windows.WDK.x64、Microsoft.Windows.SDK.CPP、Microsoft.Windows.SDK.CPP.x64 的 10.0.26100.6584 版本分别解压到同一个目录下以小写包名命名的子目录。运行 `windows/virtual-mouse/build-mac.sh <该目录>`，可用环境变量 `ZIG` 指定 zig 路径。

输出为 `build/virtual-mouse/DuoMouse.dll` 和 `DuoMouse.inf`。在 Mac 上编译后，将这两个文件和管理脚本复制到 Windows。

## 本机安装

使用管理员权限的 64 位 Windows PowerShell 5.1，在有官方 SDK 和 WDK 工具的机器上运行。仅对自己构建、检查过的文件使用本机签名。默认工具目录为 Windows Kits 10，版本 10.0.26100.0，可用 `-Tools` 和 `-KitVersion` 指定。

```powershell
.\windows\virtual-mouse\manage.ps1 Install -Package (Resolve-Path .\build\virtual-mouse)
```

安装程序用 Inf2Cat 生成目录、用 SignTool 和本机一次性证书签名。脚本在添加临时信任前删除签名私钥，随后将公钥证书临时加入本机 Root 和 TrustedPublisher，调用 DevCon 注册设备，最后删除并检查临时证书。保持签名强制验证开启。若安装时断电，请检查本机证书存储中以 `DuoInput Mouse Local` 开头的条目。

本机签名只用于本机安装。重新安装需要重新签名。向其他用户分发时应采用正式驱动签名流程。不要分发私钥或要求他人信任开发证书。

## 验证

1. 将 KVM 切到 Mac。确保 Windows 没有其他实体鼠标，运行 `Status` 应显示 `DuoInput HID mouse ready: True`。
2. 从 Mac 跨屏进入 Windows，分别悬停桌面、链接和文本，检查原生光标可见且能改变形状，再推回 Mac。
3. 重复 `Install` 应提示已安装，没有新增设备。
