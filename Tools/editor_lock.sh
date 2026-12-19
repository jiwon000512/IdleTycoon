# 두 도구가 같은 Unity 프로젝트를 쓰므로 잠금은 공유하고 대화와 역할로 소유자를 구분한다.
LOCK="$ROOT/.claude/editor.lock"
if [[ -n "${CODEX_THREAD_ID:-}" ]]; then
  ME="codex-${CODEX_THREAD_ID}-${ME:-lead}"
else
  ME="${ME:-${CLAUDE_CODE_SESSION_ID:-user}}"
fi

# info는 실행하지 않고 세 필드만 읽는다.
lock_get() {
  local key value modified
  owner=; what=; since=$(date +%s); age=0
  [[ -d "$LOCK" && ! -L "$LOCK" ]] || return 1
  if [[ -f "$LOCK/info" ]]; then
    while IFS='=' read -r key value; do
      case "$key" in
        owner) owner="$value" ;;
        what) what="$value" ;;
        since) [[ "$value" =~ ^[0-9]+$ ]] && since="$value" ;;
      esac
    done < "$LOCK/info"
  fi
  modified=$(stat -c %Y "$LOCK/info" 2>/dev/null || stat -c %Y "$LOCK" 2>/dev/null) || return 1
  age=$(( $(date +%s) - modified ))
}
lock_say() { echo "$([ "$owner" = "$ME" ] && echo 이 방 || echo 다른 방)이 $what 중($(( ($(date +%s) - since) / 60 ))분째)"; }
lock_stale() {
  local limit=900
  case "$what" in cmd) limit=120 ;; play) limit=1200 ;; esac
  (( age > limit )) && return 0
  [[ "$what" = play && $age -gt 60 ]] && status | grep -q '"playMode":"stopped"'
}
lock_drop() {
  [[ -d "$LOCK" && ! -L "$LOCK" ]] || return 1
  rm -f "$LOCK/info" && rmdir "$LOCK"
}
# 오래된 잠금 교체와 새 잠금 획득을 동시에 진행하지 않는다. 짧은 변경 구간만 직렬화한다.
lock_change() (
  local mode="$1" task="$2" guard="$ROOT/.claude/state/editor-lock-update"
  mkdir -p "$ROOT/.claude/state" || exit 1
  for attempt in {1..50}; do
    if mkdir "$guard" 2>/dev/null; then
      trap 'rmdir "$guard"' EXIT
      break
    fi
    if (( attempt == 50 )); then
      echo "잠금 변경 대기 시간 초과. $guard 확인 필요" >&2
      exit 1
    fi
    sleep 0.1
  done
  if lock_get; then
    if [[ "$mode" = force ]]; then lock_drop; exit $?; fi
    if [[ "$owner" = "$ME" ]]; then
      if [[ "$mode" = free ]]; then lock_drop; exit $?; fi
      if [[ "$mode" = use ]]; then touch "$LOCK/info"; exit $?; fi
    elif [[ "$mode" = free ]]; then
      echo "다른 대화의 잠금은 유지합니다." >&2
      exit 1
    elif lock_stale; then
      echo "오래된 에디터 잠금 해제 중. $(lock_say)" >&2
      lock_drop || exit 1
    else
      exit 3
    fi
  elif [[ "$mode" = free || "$mode" = force ]]; then
    exit 0
  else
    mkdir "$LOCK" || exit 1
  fi
  printf 'owner=%s\nwhat=%s\nsince=%s\n' "$ME" "$task" "$(date +%s)" > "$LOCK/info"
)
lock_take() {
  local waited=0 rc
  while :; do
    rc=0
    lock_change "${2:-take}" "$1" || rc=$?
    if (( rc == 0 )); then lock_get; return $?; fi
    (( rc == 3 )) || return "$rc"
    lock_get || continue
    if (( waited >= ${LOCK_WAIT:-300} )); then
      echo "에디터 잠금 대기 시간 초과. $(lock_say)" >&2
      return 1
    fi
    (( waited == 0 )) && echo "$(lock_say). 에디터 대기 중" >&2
    sleep 5; waited=$((waited + 5))
  done
}
lock_use() { lock_take cmd use; }
lock_free() { lock_change free; }
