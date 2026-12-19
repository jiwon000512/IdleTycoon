#!/usr/bin/env bash
# 플레이를 끄고 → 에셋 새로고침 → 재컴파일 → 콘솔 오류·경고를 출력한다
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
lock_take compile || exit 1
trap 'lock_free' EXIT
python3 "$ROOT/Tools/unity_check.py" compile
