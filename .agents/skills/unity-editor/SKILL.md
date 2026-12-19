---
name: unity-editor
description: 이 프로젝트(ProjectTycoon)의 Unity 에디터를 CLI로 다룰 때 읽는다 — 컴파일 확인, EditMode 테스트, 플레이 검증, 화면 캡처, 프리팹 직접 수정, 굽기 메뉴, 에디터 멈춤 복구. Unity를 건드리기 전에 먼저 읽는다.
---

# Unity 에디터 조작

Git Bash에서 `bash .agents/`와 `bash Tools/`로 시작하는 명령은 저장소 루트에서 실행한다. `unity cmd`는 `ProjectTycoon/`에서 실행한다.

## 자주 쓰는 것

| 하려는 일 | 명령 |
|---|---|
| 월드 프리팹 굽기 | `bash .agents/skills/unity-editor/scripts/bake.sh` |
| 컴파일 + 콘솔 확인 | `bash .agents/skills/unity-editor/scripts/compile.sh` |
| EditMode 테스트 | `bash .agents/skills/unity-editor/scripts/test.sh` |
| 플레이 시작(세로 캡처 준비 포함) | `bash .agents/skills/unity-editor/scripts/play.sh` |
| 캡처 | `bash .agents/skills/unity-editor/scripts/capture.sh <이름>` → `<scratchpad>/<이름>.png` 경로를 출력 |
| 플레이 끝 + 임시 캡처 삭제 | `bash .agents/skills/unity-editor/scripts/stop.sh` |
| 에디터 열기 / 연결 확인 | `unity projects open ProjectTycoon` / `unity pipeline list` |
| 명령 목록 | `unity list` |
| 에디터 잠금 보기 · 기다리기 | `bash .agents/skills/unity-editor/scripts/lock.sh [show \| wait \| take <일> \| free \| force]` |
| Unity 밖 빠른 테스트(에디터 안 잡음, 10초) | `bash Tools/fast_test.sh [--filter Name~Restaurant]` |
| 검증 플레이 한 줄 명령(플레이 중) | `bash .agents/skills/unity-editor/scripts/dev.sh status \| cheats \| cheat <줄> <버튼> \| near <사물> \| rect <사물> \| wait '<식>' \| scale <배속>` |
| 캡처 자르기 · 나란히 | `<Windows Python> .agents/skills/unity-editor/scripts/shots.py crop <in> <out> $(dev.sh rect <사물>)` · `shots.py pair <out> <a> <b>` |

## 에디터 차례 잠금

두 방이 에디터 하나를 나눠 쓴다. 메시지로 「쓴다 / 비었음」을 주고받지 않고 잠금(`.claude/editor.lock`)이 대신한다. 공용 `Tools/editor_lock.sh`가 Codex 대화 ID와 역할을 함께 구분한다.

- `play.sh`가 잡고 `stop.sh`가 놓는다. `compile.sh` · `test.sh`는 잡았다 끝나면 놓는다. 다른 방이 잡고 있으면 스크립트가 최대 5분 기다린다.
- `unity cmd`로 직접 바꾸기 전에 잠금을 확인한다. `.claude/helpers/editor-guard.sh`의 자동 차단은 Codex에서 보장되지 않는다.
- 팀원은 스크립트 앞에 방 이름을 붙인다. 예를 들어 아트방은 `ME=art bash .agents/skills/unity-editor/scripts/play.sh`로 실행한다.
- 플레이 잠금 중에는 `Assets/**/*.cs`를 고치지 않는다. 다른 일을 하거나 `lock.sh wait`로 기다린다.
- 오래 손대지 않은 잠금은 버려진 것으로 본다(cmd 2분 · play 20분, 플레이 잠금인데 에디터가 멈춰 있으면 1분). 굽기처럼 스크립트 밖에서 오래 쓸 때는 `lock.sh take bake` → 끝나면 `free`.

- Core · Data · 테스트 .cs를 고친 뒤 빠른 테스트는 `bash Tools/fast_test.sh`로 확인한다. `.claude/helpers/fast-gate.sh` 자동 실행 여부는 별도다.
- 빠른 테스트는 Core · Data 규칙 확인용이다. 폰트 · UI · 통계 대조(`Settle_MatchesSimulation`)는 빠지니 마무리 검증은 `test.sh`로.

`compile.sh`와 `test.sh`는 `Tools/unity_check.py`로 판정한다. 실패·0건·불완전한 결과는 오류, 시간 초과는 종료 코드 124다. 이전 EditMode XML은 `python3 Tools/unity_check.py xml <파일>`로 다시 판정할 수 있다. 기존 실패도 실패에 포함한다.

## 명령 문법

- 에디터 명령은 `unity cmd <이름>`이다(`unity editor_status`는 없는 명령).
- 인자는 `--이름 값`: `unity cmd menu --path "ZooTycoon/Bake/Bakery"`, `unity cmd capture_game_view --source camera --width 1080 --height 1920 --save_path "Temp/x.png"`.
- 한 줄 C#: `unity cmd eval --code '... return "ok";'`. `using`을 못 쓰니 타입은 전체 이름으로.
- 여러 줄 C#: 파일로 쓰고 `unity cmd run_script --file <절대경로.cs> --entry 클래스.메서드 --mode ephemeral [--timeout 300]`. 메서드는 `public static string`.
- 결과 읽기: `| tail -1 | grep -o '"result":"[^"]*"'`. JSON이 필요하면 `--json`을 붙이고 python으로 파싱한다(`data.result`).
- 상태: `unity cmd editor_status`의 `playMode`(playing/stopped) · `compiling` · `domainReloadInProgress`.
- 굽기 메뉴: `Import UI Sprites`(UI 조각 + 월드 복사본) · `Fonts` · `Bakery`(월드 프리팹) · `Import Visitor Sheets`. 오래 걸리는 메뉴는 `eval`(5초 타임아웃) 대신 `run_script`로 `EditorApplication.ExecuteMenuItem`.

## 프리팹 직접 수정

`scripts/PrefabEdit.cs`를 scratchpad에 복사해 `Edit()` 안만 고쳐 `run_script`로 돌린다. 직렬화 필드 연결은 `SerializedObject`로. 프리팹 diff가 몇 줄로 끝나야 정상이다. 스크립트로 붙인 `HorizontalLayoutGroup`·`VerticalLayoutGroup`은 `childControlWidth/Height`를 직접 켠다(에디터의 `AddComponent`는 `Reset()`이 둘을 끈다. 플레이 중 목업에서는 켜져 있어 결과가 달라진다).

## 플레이 검증

- `play.sh`는 늘 저장을 끄고(`GameManager.PauseSave`) 돌아왔을 때 · 소식지 팝업을 닫는다. 판정은 상태 값(`dev.sh status` · `wait`)으로 먼저 하고, 캡처는 증거 · 사람용이다.

- 게임 뷰는 가로 1280×720이라 `--source screen` 캡처는 가로로 나오고 멈춘 프레임을 줄 때가 있다. **세로 UI 캡처는 캔버스를 카메라로 돌린 뒤 `--source camera`**로 찍는다(`play.sh`가 `UiCamera.cs`로 해 준다. 팝업을 새로 연 뒤 캔버스가 바뀌면 `UiCamera.Run`을 다시).
- 버튼은 `onClick.Invoke()`, 눌림은 `ExecuteEvents.Execute(..., pointerDownHandler)`로 흉내 낸다. private 필드는 리플렉션으로.
- 사용자가 직접 확인할 때는 에디터 전용 치트 창을 알려 준다(플레이 중 `, `Game/CheatConsole`, 치트 추가는 `Add` 한 줄).
- 1초짜리 연출·소리는 캡처 대신 상태 값을 읽는다(`GameManager.Instance`, `SoundManager`의 AudioSource).
- 시간을 멈춰 찍으려면 `Time.timeScale = 0`(끝나고 1로).
- 프리팹을 고친 뒤에는 플레이를 새로 시작한다.
- 캡처 `save_path`는 프로젝트 안만 되고 `Temp/x.png`는 `Assets/Temp/`에 생긴다 → `stop.sh`가 지운다.

## 함정

- **에셋 조작(삭제·임포트·굽기·프리팹 저장)과 `recompile`·`run_tests`는 `playMode=stopped`에서만.** 플레이 중 굽기는 실행 중 값이 프리팹에 저장되고, 플레이 중 재컴파일은 도메인 리로드로 오류가 난다. 사용자가 작업을 요청한 상태면 `editor_stop`으로 끄고 진행한다.
- 플레이 종료 직후 바로 에셋을 지우면 에디터가 멈춘 적이 있다 → `stopped`를 확인하고 2초 뒤에.
- 플레이 진입 · 종료를 짧은 간격으로 되풀이하지 않는다(「Reloading Domain」에서 멈추는 Unity 버그 #20062).
- 타임아웃 난 `unity` 명령은 그대로 다시 보내지 않는다. 효과가 이미 적용됐을 수 있으니 상태부터 본다.
- `run_tests`는 한 번만 부른다. 같은 명령을 겹쳐 부르면 테스트 러너가 깨진다.
- 플레이 중에 스크립트를 고치면 다음 `run_script` 때 다시 컴파일돼 도메인이 다시 읽히고 `GameManager.Instance`가 빈다(화면만 남음, 2026-10-05). 스크립트는 플레이를 끈 뒤 고친다. 플레이 중의 「컴파일 0」은 새 코드를 검사한 결과가 아니다.
- 플레이는 30초마다 `save.json`(persistentDataPath)에 저장한다. 코인 · 단계를 바꾸는 검증 스크립트는 첫 줄에서 `GameManager`의 `m_saveOff`를 리플렉션으로 켠다(2026-10-06 코인 +1천만이 저장에 남아 손으로 되돌림).
- 콘솔은 세션을 넘어 남는다. 판정 전에 `clear_console`. 잘못된 명령을 부르면 그 호출이 콘솔 오류 1건으로 남는다.
- 콘솔의 `Failed to handle /api/exec request: Main thread operation timed out`은 도메인 리로드 중에 보낸 명령이 기다리다 난 도구 오류다(게임 오류 아님). `compile.sh`를 한 번 더 돌리면 사라진다.
- 콘솔의 `TreeViewController NullReference`·`GUIClips`는 에디터 내부 오류다. 게임 오류는 `error CS`와 게임 스택만 본다.
- Run In Background는 프로젝트 설정으로 늘 켠다(`ProjectSettings.asset` `runInBackground: 1`, 2026-09-29 사용자). 에디터가 포커스를 잃어도 플레이가 돈다. 0으로 바뀐 diff는 되돌리지 말고 1로 고친다. 플레이 중에 바꾼 값은 플레이가 끝나면 에디터가 되돌리므로, 멈춘 상태에서 `PlayerSettings.runInBackground` + `AssetDatabase.SaveAssets()`로 바꾼다.
- 재굽기는 fileID를 새로 만들어 diff가 커진다. 내용이 같은 부산물(손님 시트 메타, `CoinPopup.prefab` 등)은 `git checkout` 뒤 `AssetDatabase.Refresh`.
- 같은 경로에 에셋을 다시 만들 때는 기존 파일에 덮어써 GUID를 지킨다(프리팹 참조가 그대로 넘어간다). 이름만 바꿀 때는 `AssetDatabase.MoveAsset`.
- `GetComponent ?? AddComponent`는 가짜 null로 실패한다 → `TryGetComponent`.
- libsndfile로 OGG를 쓸 때는 1초씩 나눠 쓴다(한 번에 쓰면 조용히 죽는다).

## 에디터가 멈췄을 때

`editor_status`가 **한 번** 타임아웃되면 진단하지 말고 재시작한다(재시도 루프 금지).

```
powershell Stop-Process -Name Unity -Force
rm -f ProjectTycoon/Temp/UnityLockfile
unity projects open ProjectTycoon        # 백그라운드로
# unity cmd editor_status 가 ready 가 될 때까지 기다린 뒤 하던 일을 이어 한다
```

재시작한 사실은 보고에 한 줄로 적는다.

## 환경

- 이미지·소리 처리는 Windows Python `C:/Users/jiwon/AppData/Local/Programs/Python/Python312/python.exe`(Pillow·numpy). PATH의 `python3`은 MSYS(패키지 없음)라 텍스트 처리에만 쓴다.
- 한글이 든 파일은 셸 heredoc보다 Write 도구로 쓴다. 파일 안 줄바꿈은 CRLF가 섞여 있으니 문자열 치환 전에 확인한다.
- 모니터 1(왼쪽, DISPLAY1)에 에디터를 두는 것이 기본이다.
