# 사업가 웜뱃 (Project Tycoon)

1인 개발 모바일 방치형 타이쿤(Android 우선·iOS). 웜뱃이 굴을 파고 가게를 연다. 같은 업종의 굴이 여러 개일 수 있다.
원격 https://github.com/jiwon000512/IdleTycoon (main). 옛 이름 `ZooTycoon`·`ProjectTycoon`은 코드에서 유지한다.

## 작업 시작

먼저 `기획/진행상황.md`와 `.claude/rules/workflow.md`를 읽고 따른다. 경로는 저장소 루트 기준이다.
Codex와 Claude가 `.claude/rules/` 원본을 공유한다. 아래 분야의 파일을 읽거나 고치기 전에 해당 규칙을 직접 읽는다. 여러 분야에 걸치면 모두 적용한다.

## 문서 지도

| 무엇 | 어디 | 언제 읽나 |
|---|---|---|
| 코드 | `.claude/rules/code.md` | `Scripts/`·`Tests/` |
| 데이터 | `.claude/rules/data-tables.md` | `Resources/Data/`·표 클래스·검증 |
| UI | `.claude/rules/ui.md` | UI 스크립트·프리팹·조각 |
| 아트 | `.claude/rules/art.md` | 스프라이트 |
| 코드 탐색 | 스킬 `graft` | 클래스·호출 관계 |
| 저장소 도구 | 스킬 `repo-tools` | 커밋·표·훅·하네스 |
| Unity 에디터 조작·함정 | 스킬 `unity-editor` | Unity를 건드리기 전 |
| 그림 리소스 만들기 | 스킬 `asset-codex` | 그림을 만들 때 |
| BGM·효과음 만들기 | 스킬 `bgm` | 소리를 만들 때 |
| 연출·완성도 점검 | 스킬 `polish-review` | 사용자가 부를 때 |
| 기획서(결정·숫자·범위의 단일 출처) | `기획/기획서.html` → 아티팩트 「사업가 웜뱃」(스킬 `plan-doc`) | 기획을 다룰 때 |
| 상세 참조 | `기획/코드-규칙.md` · `기획/프로그래밍-규약.md` · `기획/데이터-테이블-규칙.md` | 요약으로 모자랄 때 |
| 기록 | `기획/포트폴리오.md` · `기획/재미-프로필.md` · `기획/보관/`(폐기 문서) | 필요할 때만 |

스킬은 `.agents/skills/<이름>/SKILL.md`, 팀원은 `.codex/agents/`에 있다. AskUserQuestion은 Codex 객관식 질문 도구로 대신한다.
수동 시작 점검은 `python3 Tools/check_harness.py --start`, 경로만 검사할 때는 `--start`를 뺀다.

## 폴더

```
Tycoon/
├─ 기획/                    진행상황 · 상세 규칙 · 포트폴리오 · 보관
└─ ProjectTycoon/Assets/    Unity 프로젝트
   ├─ Scenes/Main.unity     단일 씬(조립 지점만)
   ├─ Scripts/  Core · Data · Game · UI · World · Editor
   ├─ Tests/EditMode/       Core·Data 유닛 테스트
   ├─ Resources/  Data(JSON) · UI(UI 프리팹) · Sprites · Audio · Shaders
   ├─ Prefabs/Bakery/       월드 프리팹(메뉴 Bake/Bakery가 굽는다)
   ├─ Sprites/  UI · World  조각 원본과 만드는 스크립트는 각 Source~/
   └─ Audio/Source~/        효과음·BGM 원본 스크립트
```

## 기술 결정

| 항목 | 결정 |
|---|---|
| 엔진 | Unity 6000.3.24f1, URP 2D Renderer |
| 화면 | 세로 고정 1080×1920. 월드는 직교 카메라가 보는 2D, 깊이는 발끝(Pivot) 기준 정렬. 카메라는 웜뱃을 따라간다 |
| UI | uGUI + TextMeshPro(갈무리 비트맵 폰트). UI Toolkit 사용 안 함. MVP |
| 입력 | Input System. 플로팅 조이스틱 + 상호작용 버튼 |
| 구조 | asmdef 7개(`ZooTycoon.Core/.Data/.Game/.UI/.World/.Editor/.Tests.EditMode`). 상태·서비스는 `GameManager.Init`, 씬 조립은 `MainScene` |
| 공통 기반 | GameKit UPM 패키지 `com.jiwon.gamekit`(저장소 `C:\project\UnityGameKit`, GitHub jiwon000512/UnityGameKit): MonoSingleton·EventBus·TableSet·UI·Pool·Sound |
| 데이터 | JSON 단일 원본 + Newtonsoft.Json. ScriptableObject 사용 안 함 |
| 숫자 | `double` + K/M/B 표기. 시뮬은 매 프레임(`Mall.Tick`) |
| 저장 | 로컬 JSON 1파일 + 오프라인 정산 |
| 빌드 | 목표 Android IL2CPP ARM64(지금 타깃은 Standalone). 제품명·회사명·패키지 ID는 임시 |
| 패키지 | `com.unity.pipeline`은 Unity CLI 연결용이라 지우지 않는다. `com.unity.nuget.newtonsoft-json` 3.2.2 |
| 리소스 생성 | 그림은 Codex CLI, 소리는 로컬 ACE-Step 1.5(`C:\project\ACE-Step-1.5`) |
