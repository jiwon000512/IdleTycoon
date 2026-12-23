# 사업가 웜뱃 (Project Tycoon)

1인 모바일 타이쿤(Android 우선·iOS). 같은 업종의 굴도 여럿 가능.
https://github.com/jiwon000512/IdleTycoon (main). 코드명 ZooTycoon·ProjectTycoon 유지.

## 작업 시작

@기획/진행상황.md
@기획/게임-디자인-철학.md

매번 두 문서를 적용한다. 보이지 않으면 직접 읽는다.

## 문서 지도

| 무엇 | 어디 | 언제 읽히나 |
|---|---|---|
| 작업 절차 | `.claude/rules/workflow.md` | 늘 |
| 코드 규칙 요약 | `.claude/rules/code.md` | `Scripts/`·`Tests/`를 읽을 때 |
| 데이터 테이블 규칙 요약 | `.claude/rules/data-tables.md` | `Resources/Data/`·표 클래스를 읽을 때 |
| UI 규칙(원칙·공용 조각·팔레트) | `.claude/rules/ui.md` | UI 스크립트·프리팹·조각을 읽을 때 |
| 아트 규칙(스타일·검수) | `.claude/rules/art.md` | 스프라이트를 읽을 때 |
| Unity | 스킬 `unity-editor` | Unity를 건드리기 전 |
| 그림 | 스킬 `asset-codex` | 그림을 만들 때 |
| 소리 | 스킬 `bgm` | 소리를 만들 때 |
| 연출·완성도 점검 | 스킬 `polish-review` | 사용자가 부를 때 |
| 결정·수치·범위 원본 | `기획/기획서.html` → 아티팩트 「사업가 웜뱃」(스킬 `plan-doc`) | 기획을 다룰 때 |
| 상세 참조 | `기획/코드-규칙.md` · `프로그래밍-규약.md` · `데이터-테이블-규칙.md` | 요약으로 모자랄 때 |
| 기록 | `기획/포트폴리오.md` · `재미-프로필.md` · `기획/보관/`(폐기 문서) | 필요할 때만 |

경로 규칙은 Read 도구로 해당 파일을 읽을 때 자동으로 들어온다. 셸로만 작업해 규칙이 보이지 않으면 위 표의 파일을 직접 읽는다.

## ProjectTycoon/Assets

`Scenes/Main.unity` 단일 씬 · `Scripts/` · `Tests/EditMode/` · `Resources/`(Data·UI·Sprites·Audio·Shaders) · `Prefabs/Bakery/`(Bake/Bakery). 그림·소리 원본은 Sprites/{UI,World}·Audio의 Source~/.

## 기술 결정

| 항목 | 결정 |
|---|---|
| 엔진 | Unity 6000.3.24f1, URP 2D Renderer |
| 화면 | 세로 1080×1920, 직교 2D, 발끝 피벗 정렬, 웜뱃 추적 |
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
