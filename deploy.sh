#!/usr/bin/env bash
# 总入口：自动判断哪端改了，调用对应的子脚本重新安装并重启，最后统一输出成功/失败汇总。
#   ./deploy.sh                      # 自动检测未提交改动（也可直接 ./deploy.sh user@ip 跑首次 Windows 连接）
#   ./deploy.sh win [user@ip]        # 强制只调 windows/deploy.sh
#   ./deploy.sh mac                  # 强制只调 mac/deploy.sh
#   ./deploy.sh all                  # 两端脚本都调（先 Windows 后 Mac，互不因对方失败而中断）
# 附加：./deploy.sh --logs 看 Windows 日志；./deploy.sh --logs-mac 看 Mac 日志；./deploy.sh --setup 看 Windows 开 SSH 方法
set -uo pipefail

ROOT=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
cd "$ROOT"

WIN_MODE=0
MAC_MODE=0
MODE="${1:-auto}"

case "$MODE" in
  -h|--help)
    sed -n '2,8p' "$0" | sed 's/^# \{0,1\}//'
    exit 0
    ;;
  --setup)
    exec ./windows/deploy.sh --setup
    ;;
  --logs)
    exec ./windows/deploy.sh --logs
    ;;
  --logs-mac)
    exec ./mac/deploy.sh --logs
    ;;
  win|--win|windows)
    shift; WIN_MODE=1
    ;;
  mac|--mac)
    shift; MAC_MODE=1
    ;;
  all|--all)
    shift; WIN_MODE=1; MAC_MODE=1
    ;;
  *@*)
    # 形如 nick@10.10.2.x 的参数直接交给 Windows 脚本做首次连接/部署
    WIN_MODE=1; MODE=win
    ;;
  auto)
    CHANGED=$(git status --porcelain -- windows mac protocol 2>/dev/null || true)
    if echo "$CHANGED" | cut -c4- | grep -q '^windows/'; then WIN_MODE=1; fi
    if echo "$CHANGED" | cut -c4- | grep -q '^mac/'; then MAC_MODE=1; fi
    # protocol 下非文档文件（如 test-vectors.json）改动两端都受影响
    if echo "$CHANGED" | cut -c4- | grep -E '^protocol/' | grep -qv '\.md$'; then WIN_MODE=1; MAC_MODE=1; fi
    if [[ "$WIN_MODE" == 0 && "$MAC_MODE" == 0 ]]; then
      echo "==> 未检测到未提交的改动（可能已 commit），默认两端都重装；也可显式跑 ./deploy.sh win|mac|all"
      WIN_MODE=1; MAC_MODE=1
    elif [[ "$WIN_MODE" == 1 && "$MAC_MODE" == 1 ]]; then
      echo "==> 检测到 Windows 和 Mac 都有改动：两个脚本依次运行"
    elif [[ "$WIN_MODE" == 1 ]]; then
      echo "==> 检测到只有 Windows 改动：只运行 windows/deploy.sh"
    else
      echo "==> 检测到只有 Mac 改动：只运行 mac/deploy.sh"
    fi
    ;;
  *)
    echo "未知参数：$MODE（可用：无参自动检测 / user@ip / win / mac / all / --logs / --logs-mac / --setup）" >&2
    exit 1
    ;;
esac

RC_WIN=0
RC_MAC=0

if [[ "$WIN_MODE" == 1 ]]; then
  echo ""
  echo "==================== 运行 windows/deploy.sh ===================="
  if [[ "$MODE" == win ]]; then
    ./windows/deploy.sh "$@" || RC_WIN=$?
  else
    ./windows/deploy.sh || RC_WIN=$?
  fi
fi

if [[ "$MAC_MODE" == 1 ]]; then
  echo ""
  echo "==================== 运行 mac/deploy.sh ===================="
  ./mac/deploy.sh || RC_MAC=$?
fi

echo ""
echo "==================== 最终结果汇总 ===================="
[[ "$WIN_MODE" == 1 ]] && { [[ "$RC_WIN" == 0 ]] && echo "  Windows：✅ 成功" || echo "  Windows：❌ 失败（退出码 $RC_WIN）"; }
[[ "$MAC_MODE" == 1 ]] && { [[ "$RC_MAC" == 0 ]] && echo "  Mac：✅ 成功" || echo "  Mac：❌ 失败（退出码 $RC_MAC）"; }
echo "===================================================="
printf '\a'

if [[ "$RC_WIN" != 0 || "$RC_MAC" != 0 ]]; then
  exit 1
fi
exit 0
