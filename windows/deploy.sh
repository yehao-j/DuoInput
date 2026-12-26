#!/usr/bin/env bash
# 在 Mac 上一条命令把 Windows 端改动部署到笔记本并重启：
#   ./windows/deploy.sh nick@10.10.2.50   # 第一次（输入一次 Windows 登录密码，自动配免密并记住目标）
#   ./windows/deploy.sh                   # 之后每次：同步源码 → 远端 csc.exe 编译 → --install 免 UAC 安装重启 → 打印进程和日志
#   ./windows/deploy.sh --logs            # 持续跟踪笔记本上的主日志（Ctrl+C 退出）
#   ./windows/deploy.sh --setup           # 打印笔记本上只需跑一次的「开启 OpenSSH」命令
set -euo pipefail

HERE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
TARGET_FILE="$HERE/.deploy-target"
KEY="$HOME/.ssh/id_ed25519_duo_win"

print_setup() {
  cat <<'EOF'
在 Windows 笔记本上，用「管理员身份」打开 PowerShell，粘贴执行下面这段（只需一次）：

  Add-WindowsCapability -Online -Name OpenSSH.Server~~~~0.0.1.0
  Start-Service sshd
  Set-Service -Name sshd -StartupType Automatic
  if (!(Get-NetFirewallRule -Name "OpenSSH-Server-In-TCP" -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -Name 'OpenSSH-Server-In-TCP' -DisplayName 'OpenSSH Server (sshd)' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 22
  }
  ipconfig | Select-String "IPv4"

然后把显示的 IPv4 地址和 Windows 登录用户名一起传给脚本，例如：
  ./windows/deploy.sh 你的用户名@10.10.2.xxx

注意：
- SSH 用的账号必须是笔记本的管理员账号，且和笔记本当前登录桌面的账号一致（否则装好后界面不会弹出来）。
- 笔记本电源选项里建议插电时「永不睡眠」，否则合盖/睡眠后 SSH 连不上。
EOF
}

SSH_OPTS=(-o ConnectTimeout=8 -o ServerAliveInterval=15 -o StrictHostKeyChecking=accept-new)

ensure_key() {
  if [[ ! -f "$KEY" ]]; then
    mkdir -p "$HOME/.ssh" && chmod 700 "$HOME/.ssh"
    ssh-keygen -q -t ed25519 -N "" -C "duo-input-win-deploy" -f "$KEY"
  fi
  SSH_OPTS+=(-i "$KEY" -o IdentitiesOnly=yes)
}

run_ps() {
  local b64
  b64=$(python3 -I -c 'import sys,base64; print(base64.b64encode(sys.stdin.read().encode("utf-16-le")).decode("ascii"))')
  ssh -n "${SSH_OPTS[@]}" "$TARGET" "powershell -NoProfile -ExecutionPolicy Bypass -EncodedCommand $b64"
}

ps_prelude() {
  cat <<'EOF'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
$OutputEncoding = [Console]::OutputEncoding
EOF
}

case "${1:-}" in
  --setup|-h|--help)
    print_setup
    exit 0
    ;;
  --logs)
    TARGET="${DUO_WIN:-$(cat "$TARGET_FILE" 2>/dev/null || true)}"
    [[ -n "$TARGET" ]] || { echo "还没配置过目标，先跑 ./windows/deploy.sh 用户名@IP" >&2; exit 1; }
    ensure_key
    exec ssh -t "${SSH_OPTS[@]}" "$TARGET" "powershell -NoProfile -Command \"[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding \$false; Get-Content (Join-Path \$env:ProgramData 'DuoInput\logs\duoinput.log') -Tail 40 -Wait -Encoding UTF8\""
    ;;
esac

if [[ -n "${1:-}" ]]; then
  TARGET="$1"
elif [[ -n "${DUO_WIN:-}" ]]; then
  TARGET="$DUO_WIN"
elif [[ -f "$TARGET_FILE" ]]; then
  TARGET=$(cat "$TARGET_FILE")
else
  echo "用法：./windows/deploy.sh 用户名@笔记本IP （第一次会记住目标，之后直接 ./windows/deploy.sh）" >&2
  echo "还没开 OpenSSH 的话，先跑：./windows/deploy.sh --setup" >&2
  exit 1
fi

ensure_key

if ! ssh -n "${SSH_OPTS[@]}" -o BatchMode=yes "$TARGET" "exit 0" >/dev/null 2>&1; then
  echo "==> 首次连接 $TARGET：请输入一次 Windows 登录密码（用来写入免密公钥）"
  PUBKEY=$(cat "$KEY.pub")
  { ps_prelude
    cat <<EOF
\$id = [Security.Principal.WindowsIdentity]::GetCurrent()
\$p = New-Object Security.Principal.WindowsPrincipal(\$id)
if (-not \$p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
  Write-Host "这个 Windows 账号不是管理员，装不到 Program Files 并绕过 UAC。请换笔记本的管理员账号。"
  exit 5
}
\$dir = Join-Path \$env:ProgramData 'ssh'
New-Item -ItemType Directory -Force \$dir | Out-Null
\$file = Join-Path \$dir 'administrators_authorized_keys'
\$lines = @()
if (Test-Path \$file) { \$lines = @(Get-Content \$file -Encoding ascii | Where-Object { \$_ -match '\S' }) }
if (\$lines -notcontains '$PUBKEY') { \$lines += '$PUBKEY'; Set-Content -Path \$file -Value \$lines -Encoding ascii }
icacls \$file /inheritance:r /grant '*S-1-5-32-544:F' /grant '*S-1-5-18:F' | Out-Null
Write-Host "公钥已写入 administrators_authorized_keys"
EOF
  } | run_ps || { echo "写入公钥失败（密码或权限不对？）" >&2; exit 1; }

  if ! ssh -n "${SSH_OPTS[@]}" -o BatchMode=yes "$TARGET" "exit 0" >/dev/null 2>&1; then
    echo "公钥已写入但免密登录仍失败，请检查 Windows 上 C:\\ProgramData\\ssh\\sshd_config 是否禁用了公钥登录。" >&2
    exit 1
  fi
fi

echo "$TARGET" > "$TARGET_FILE"
echo "==> 目标：$TARGET"

echo "==> 同步 windows/ 源码到笔记本（%LOCALAPPDATA%\\DuoInput-build\\windows）"
SYNC_B64=$({ ps_prelude
  cat <<'EOF'
$winDir = Join-Path $env:LOCALAPPDATA 'DuoInput-build\windows'
New-Item -ItemType Directory -Force $winDir | Out-Null
if (Test-Path (Join-Path $winDir 'src')) { Remove-Item -Recurse -Force (Join-Path $winDir 'src') }
tar -xf - -C $winDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
exit 0
EOF
} | python3 -I -c 'import sys,base64; print(base64.b64encode(sys.stdin.read().encode("utf-16-le")).decode("ascii"))')

tar -cf - -C "$HERE" build.cmd app.ico app.manifest src virtual-mouse \
  | ssh "${SSH_OPTS[@]}" "$TARGET" "powershell -NoProfile -ExecutionPolicy Bypass -EncodedCommand $SYNC_B64"

echo "==> 在笔记本上编译并安装重启（失败时不会动已装好的旧版）"
run_ps <<EOF
$(ps_prelude)
\$winDir = Join-Path \$env:LOCALAPPDATA 'DuoInput-build\windows'
\$exe = Join-Path \$env:LOCALAPPDATA 'DuoInput-build\build\DuoInput.exe'
& chcp.com 65001 | Out-Null
& cmd.exe /d /c "call \`"\$winDir\build.cmd\`""
if (\$LASTEXITCODE -ne 0) { Write-Host "编译失败，已保留当前运行版本" -ForegroundColor Red; exit \$LASTEXITCODE }
& \$exe --install
if (\$LASTEXITCODE -ne 0) { Write-Host "--install 返回错误码 \$LASTEXITCODE，旧版未能正常重启" -ForegroundColor Red; exit \$LASTEXITCODE }
Write-Host "==> 替换完成，已触发计划任务重新运行，正在确认新进程..."
\$procs = @()
for (\$i = 0; \$i -lt 15; \$i++) {
  Start-Sleep -Seconds 1
  \$procs = @(Get-Process DuoInput -ErrorAction SilentlyContinue)
  if (\$procs.Count -ge 2) { break }
}
\$installed = 'C:\Program Files\DuoInput\DuoInput.exe'
\$same = \$false
if (Test-Path \$installed) {
  \$same = (Get-FileHash \$installed -Algorithm SHA256).Hash -eq (Get-FileHash \$exe -Algorithm SHA256).Hash
}
\$log = Join-Path \$env:ProgramData 'DuoInput\logs\duoinput.log'
if (\$same -and \$procs.Count -gt 0) {
  Write-Host ""
  Write-Host "============================================================" -ForegroundColor Green
  Write-Host "  ✅ 部署成功：新版已替换并已重新运行！" -ForegroundColor Green
  Write-Host ("  位置：C:\Program Files\DuoInput\DuoInput.exe（与本次编译一致）")
  Write-Host ("  状态：检测到 " + \$procs.Count + " 个 DuoInput 进程正在运行（正常安装版约 4 个）")
  Write-Host "  现在可以直接在笔记本上验证功能了。" -ForegroundColor Green
  Write-Host "============================================================" -ForegroundColor Green
} else {
  Write-Host ""
  Write-Host "============================================================" -ForegroundColor Red
  if (-not \$same) { Write-Host "  ❌ 替换校验失败：Program Files 里的 exe 与本次编译不一致" -ForegroundColor Red }
  if (\$procs.Count -eq 0) { Write-Host "  ❌ 重启失败：等了 15 秒仍未检测到运行中的 DuoInput 进程" -ForegroundColor Red }
  Write-Host "============================================================" -ForegroundColor Red
  if (Test-Path \$log) { Get-Content \$log -Tail 20 -Encoding UTF8 }
  exit 1
}
if (Test-Path \$log) { Write-Host "==> 主日志末尾："; Get-Content \$log -Tail 15 -Encoding UTF8 }
EOF

printf '\a'
echo "==> 完成。持续看日志可跑：./windows/deploy.sh --logs"
