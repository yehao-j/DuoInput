#!/usr/bin/env bash
# Mac 端一键重装并重启：编本机架构 .app → 杀掉运行中的 DuoInput → 替换 /Applications/DuoInput.app → 重新打开 → 校验结果
#   ./mac/deploy.sh           # 部署
#   ./mac/deploy.sh --logs    # 持续看 Mac 主日志（Ctrl+C 退出）
set -euo pipefail

HERE=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
cd "$HERE/.."
LOG="$HOME/Library/Logs/DuoInput/duoinput.log"

if [[ "${1:-}" == "--logs" ]]; then
  [[ -f "$LOG" ]] || { echo "Mac 日志还没生成：$LOG" >&2; exit 1; }
  exec tail -f -n 40 "$LOG"
fi

echo "==> [Mac] 编译本机架构（$(uname -m)）并替换 /Applications/DuoInput.app"
DUO_MAC_ARCHS="$(uname -m)" bash ./mac/build.sh --install

echo "==> [Mac] 确认新进程已启动..."
procs=""
for _ in $(seq 1 10); do
  sleep 1
  procs=$(pgrep -x DuoInput || true)
  [[ -n "$procs" ]] && break
done

built="/Applications/DuoInput.app/Contents/MacOS/DuoInput"
src="mac/build/DuoInput.app/Contents/MacOS/DuoInput"
same=false
if [[ -f "$built" && -f "$src" ]] && [[ "$(shasum -a 256 "$built" | awk '{print $1}')" == "$(shasum -a 256 "$src" | awk '{print $1}')" ]]; then
  same=true
fi

if [[ "$same" == true && -n "$procs" ]]; then
  echo "============================================================"
  echo "  ✅ Mac 部署成功：已替换 /Applications/DuoInput.app 并重新运行！"
  echo "  运行中进程 PID：$(echo $procs | tr '\n' ' ')"
  echo "============================================================"
  [[ -f "$LOG" ]] && { echo "==> Mac 主日志末尾："; tail -n 10 "$LOG"; }
  exit 0
else
  echo "============================================================"
  [[ "$same" != true ]] && echo "  ❌ Mac 替换校验失败：/Applications 里的程序与本次编译不一致"
  [[ -z "$procs" ]] && echo "  ❌ Mac 重启失败：等了 10 秒仍未检测到运行中的 DuoInput"
  echo "============================================================"
  [[ -f "$LOG" ]] && tail -n 15 "$LOG"
  exit 1
fi
