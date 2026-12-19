#!/usr/bin/env bash
# 플레이를 끄고 EditMode 테스트를 한 번 돌려 요약과 실패 목록을 출력한다
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
lock_take test || exit 1
trap 'lock_free' EXIT
python3 "$ROOT/Tools/unity_check.py" test
