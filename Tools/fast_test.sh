#!/usr/bin/env bash
# 자동화 C: Unity 밖 빠른 테스트(Core · Data · GameKit.Core + EditMode 테스트 대부분). 에디터를 잡지 않는다.
# 빠지는 것: FontAssetTests · BigNumberFormatterTests(Unity · UI 필요), Settle_MatchesSimulation(씨앗 여섯 평균 ±10% 통계 대조 —
# 런타임마다 객체 해시 순서가 달라 dotnet에서는 14% 벗어난다. Unity 테스트에서는 그대로 돈다)
# 사용: bash Tools/fast_test.sh [추가 dotnet test 인자(예: --filter Name~Restaurant)]
cd "$(dirname "${BASH_SOURCE[0]}")/FastTests" || exit 1
filter="FullyQualifiedName!~Settle_MatchesSimulation"
args=()
while (( $# )); do
  case "$1" in
    --filter) [[ -n "$2" ]] || { echo "--filter에 식이 필요합니다." >&2; exit 2; }
              filter="($filter)&($2)"; shift ;;
    --filter=*) filter="($filter)&(${1#*=})" ;;
    *) args+=("$1") ;;
  esac
  shift
done

# tail의 성공 여부와 무관하게 dotnet의 종료 코드를 보존한다.
rc=0
out=$(/usr/bin/timeout "${FAST_TEST_TIMEOUT:-220}" dotnet test --nologo -v q --filter "$filter" "${args[@]}" 2>&1) || rc=$?
if (( rc != 0 )); then
  printf '%s\n' "$out" | tail -40 >&2
  if (( rc == 124 )); then echo '빠른 테스트 시간 초과' >&2; fi
  exit "$rc"
fi

# 필터와 일치하는 테스트가 없어도 dotnet test는 0을 반환할 수 있다.
summary=$(printf '%s\n' "$out" | grep -E '^[[:space:]]*(통과|Passed)!' | tail -1)
if ! grep -Eq '(통과|Passed):[[:space:]]*[1-9][0-9]*([, ]|$)' <<< "$summary" ||
   ! grep -Eq '(실패|Failed):[[:space:]]*0([, ]|$)' <<< "$summary"; then
  printf '%s\n' "$out" | tail -12 >&2
  echo '빠른 테스트 실행 0건 또는 결과 확인 불가' >&2
  exit 2
fi
printf '%s\n' "$summary"
