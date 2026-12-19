---
name: repo-tools
description: 커밋 묶기 · 표 버전 올리기 · 포트폴리오 숫자 · 아트 넘김 목록 · 훅(잠금 · 빠른 테스트 · 날짜 알림) — 저장소 Tools/와 .claude/helpers 도구를 쓸 때 읽는다.
---

# 저장소 도구

셸은 Git Bash, `python3`(MSYS)로 돈다. 한글 입출력은 도구가 UTF-8로 맞춘다.

| 하려는 일 | 명령 |
|---|---|
| Codex 수동 경로 검사(저장소 루트, Python 3.11 이상) | `python3 Tools/check_harness.py` |
| 작업 시작 점검(로컬 Git 상태·문서 용량·기존 실패·잠금) | `python3 Tools/check_harness.py --start` |
| 작업 직전 변경 기록(선택) | `python3 Tools/check_harness.py --start --snapshot <새 파일>` |
| 기존 변경과 겹치는 파일 확인 | `python3 Tools/commit_groups.py --since <기록 파일>` |
| 푸시 뒤 로컬 HEAD와 원격 main 비교 | `python3 Tools/commit_groups.py --verify-push` |
| 하네스 자체 검증 | `python3 -B Tools/test_harness.py` |
| 커밋 묶음 보기(기능 · 아트 넘김 · 도구 · 문서) | `python3 Tools/commit_groups.py` |
| 표 버전 올리기(JSON · 테스트 TestCase · 규칙 문서 이력 뼈대) | `python3 Tools/table_bump.py "<까닭(설계 N)>" <Table> [...]` |
| 포트폴리오 5장 숫자 | `python3 Tools/stats.py` |
| 아트 넘김 등록(아트방) · 보기 · 붙임 · 커밋 뒤 비우기 | `python3 Tools/handoff.py add <id> "<메모>" <파일 · glob…>` · `list` · `done <id>` · `clear` |
| 기획서 웹 판 맞추기 | 스킬 `plan-doc` |
| Unity 밖 빠른 테스트 | `bash Tools/fast_test.sh` |

비교 기록은 저장소 밖에 새 파일로 지정한다. 작업 경로나 HEAD가 달라지면 새 기준이 필요하다. 시안·테스트 출력은 후보에서 분리하고 `--all`로 펼쳐 본다. 점검은 Git 인덱스와 원격을 변경하지 않는다.

## 훅 경로

`.codex/hooks.json`은 Codex 설정이고 `.claude/helpers/`에 스크립트가 있다. 수동 검사는 파일과 참조만 읽는다. 훅을 실행하거나 등록하지 않는다. `$CLAUDE_PROJECT_DIR`에 의존하는 명령은 Codex에서 자동 실행을 보장할 수 없어 경고로 표시한다. 경로·형식 오류가 있으면 종료 코드 1, 주의만 있거나 이상이 없으면 0이다.

- `editor-guard.sh`(PreToolUse): 에디터 차례 잠금. unity-editor 스킬 「에디터 차례 잠금」.
- `fast-gate.sh`(PostToolUse 표시 · Stop 검사): Core · Data · 테스트 .cs를 고친 턴은 끝날 때 빠른 테스트.
- `day-check.sh`(UserPromptSubmit): 날짜가 바뀐 첫 명령에 넘김 남은 것을 알린다(새벽 0~5시는 전날).
- `artifact-delete-ok.sh`(PreToolUse `Artifact`, 등록은 저장소 밖 `.claude/settings.local.json`): 아티팩트 삭제는 호출마다 앱이 묻는다(일괄 삭제 · 기본값 설정 없음, 2026-10-06 사용자 「한번에 물어보면 안되나」). 지울 목록을 AskUserQuestion으로 한 번만 묻고 승인된 주소를 `.claude/state/artifact-delete-ok.txt`에 한 줄씩 적으면 그 주소의 삭제만 창 없이 지나간다. 다 지우면 파일을 지운다.
- `Tools/githooks/pre-commit`(`git config core.hooksPath Tools/githooks`): 늘 읽는 문서 12KB 넘으면 막고, 테스트 단언이 빠지면 경고.

## 커밋 순서

1. `commit_groups.py`로 묶음을 본다. 아트 넘김(「붙임」)은 그 기능 커밋에 같이, 도구 · 문서는 따로.
2. 커밋 뒤 `python3 Tools/handoff.py clear`.
