<p align="center"><img src="docs/icon.png" width="128" alt="DuoInput icon"></p>

# DuoInput

**一套键盘鼠标，同时用 Windows 电脑和 Mac。** 光标推出一台的屏幕边缘，就出现在另一台上；键盘、剪贴板、文件都跟着过去。

[English](README.md) · [使用说明](docs/USAGE.zh-CN.md) · [协议说明](protocol/PROTOCOL.zh-CN.md)

## 跟同类比有什么不同

- **零依赖**：Windows 端是 C# 5，用 Windows 自带的 `csc.exe` 编译；Mac 端是纯 Swift。不要运行库、不要框架、不要包管理器、不要安装程序。Windows 版只有一个 `.exe` 文件。
- **每一行都能看懂**：总共约 8000 行（C# 约 4200、Swift 约 3900）。通信协议逐字节写成文档，两端都对着同一份测试数据自检。
- **别人卡住的地方它能用**：
  - Windows 锁屏、输密码界面、UAC 弹窗：靠一个 SYSTEM 级小助手。
  - Mac 锁屏：自动点亮屏幕，用 Windows 键盘直接输 Mac 密码。
  - 管理员权限的窗口。
- **端到端加密**：每台电脑有自己的 ECDSA P-256 身份，每次连接都用 ECDH 换钥；第一次配对时两边屏幕各显示一个 6 位数字，核对一致才信任。数据用 AES-256-CBC + HMAC-SHA256 加密。

## 功能

| | |
|---|---|
| 控制 | 双向（Windows 控 Mac、Mac 控 Windows），推边缘穿越；热键切换；卡住时一键拉回本机 |
| 键盘 | 完整扫描码对照，左右修饰键分开，Ctrl ↔ ⌘ 互换，媒体键 |
| 剪贴板 | 文字、图片、文件、整个文件夹，双向 |
| 文件 | 拖到屏幕边缘的蓝条上松手，文件进对方的「下载」文件夹；大文件断线后接着传，移动鼠标时自动给键鼠让路 |
| 锁屏 | Windows 锁着照样能用 Mac；Mac 锁着能用 Windows 键盘解锁；Windows 输密码界面和 UAC 弹窗能从 Mac 操作 |
| 网络 | 局域网优先，Tailscale 地址兜底，断了自动重连 |

## 系统要求

- Windows 10 / 11（64 位），自带 .NET Framework 4.8 即可。
- macOS 13 及以上（Apple 芯片或 Intel）。
- 两台在同一个网络里，或者都开着 Tailscale。
- 目前只支持一台 Windows + 一台 Mac；界面目前只有中文。

## 安装

### Windows

1. 到 [Releases](../../releases) 下载 `DuoInput.exe`，直接运行。程序还没有代码签名，如果弹出「Windows 已保护你的电脑」，点「更多信息 → 仍要运行」。
2. 右键托盘图标 →「开机自启（装到本机）」，在 UAC 弹窗点「是」。它会：
   - 装到 `C:\Program Files\DuoInput`；
   - 建两个计划任务：主程序（管理员身份，能控制管理员窗口），和 SYSTEM 小助手（管锁屏和 UAC）。
3. 第一次打开会弹出设置窗口，填上 Mac 的地址（Mac 菜单栏 DuoInput 菜单里写着「本机地址」）。

#### 虚拟鼠标（可选）

如果 KVM 切到 Mac 后，Windows 还能响应点击却看不到指针，可能是切换器断开了最后一只物理鼠标。虚拟鼠标让 Windows 继续识别到鼠标设备，从而显示原生指针。指针一直正常显示的话，可以跳过这一步。

**每套 Windows 系统只需安装一次，重启后仍然有效。** 驱动已包含在 `DuoInput.exe` 中，启动主程序不会自动安装它。在 Windows 托盘打开 **设置 → 安装虚拟鼠标**，按提示授予管理员权限。看到 **已就绪** 即可使用。

| 使用场景 | 是否需要再安装 |
|---|---|
| 重启电脑、关机再开机 | 不需要，Windows 会自动加载设备 |
| 切换 KVM、拔掉物理鼠标 | 不需要 |
| 退出、升级或重装 DuoInput 主程序 | 不需要，虚拟鼠标会保留 |
| 换新电脑、全新安装 Windows，或已手动卸载虚拟鼠标 | 如需使用，在该系统上安装一次 |

重启后可在「设置」左下角确认状态。若要彻底卸载 DuoInput，请先接回物理鼠标，在「设置」中点「卸载虚拟鼠标」，再卸载主程序。

驱动采用本机签名，仅对可信的自用构建执行安装。详见[系统要求和故障排查](windows/virtual-mouse/README.md)。

### Mac

1. 到 [Releases](../../releases) 下载 `DuoInput-mac.zip`，解压后把 `DuoInput.app` 拖进「应用程序」。
2. 打开它，它只在菜单栏里显示。
3. 到「系统设置 → 隐私与安全性」，打开「辅助功能」和「输入监控」。
4. 想开机自动运行：菜单栏 DuoInput 菜单里勾「开机自启」。

### 配对

两台第一次连上时，两边屏幕各弹出一个 6 位数字。一样就两边都点「一样，配对」。只需要配一次。

## 从源码编译

两边都不用另外装东西：

```bat
:: Windows：用系统自带的 C# 编译器
windows\build.cmd
:: 产物 build\DuoInput.exe
```

```bash
# macOS：需要 Swift 编译器（装了 Xcode 或命令行工具就有）
cd mac && ./build.sh            # 编出 build/DuoInput.app（Apple 芯片和 Intel 通用，临时签名）
./build.sh --install            # 顺便装到「应用程序」并启动
# 用自己的证书签：DUOINPUT_SIGN_IDENTITY="Developer ID Application: …" ./build.sh
# 出公证版（借 Xcode 里登录的账号）：DUOINPUT_TEAM_ID=你的团队ID ./notarize.sh
```

## 许可

MIT © 2026 VIATREE LLC
