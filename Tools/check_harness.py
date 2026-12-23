"""Codex 작업 경로 수동 점검. Python 3.11 이상. 파일만 읽고 훅이나 게임은 실행하지 않는다."""
import argparse
import json
import subprocess
import re
import shlex
import sys
import tomllib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
# 문서에 적힌 저장소 경로와 Unity 셸 스크립트가 가리키는 파일
REFERENCE = re.compile(
    r"(?<![\w.~])(?:\.(?:agents|claude|codex)/|Tools/|기획/)(?!state/|settings\.local\.json)"
    r"(?:[\w.-]+/)*[\w.-]+\.(?:md|html|toml|json|py|sh|cs)\b", re.I
)


# 현재 저장소에 등록한 명령의 연결만 확인한다. 훅을 실행하거나 승인하지 않는다.
HOOKS = {
    ("PreToolUse", "editor-guard.sh", ()),
    ("PreToolUse", "artifact-delete-ok.sh", ()),
    ("PostToolUse", "fast-gate.sh", ("mark",)),
    ("UserPromptSubmit", "day-check.sh", ()),
    ("Stop", "fast-gate.sh", ("check",)),
}


def check(root, start=False, snapshot=None):
    errors, warnings = [], []
    checked = {}

    def read(path, source):
        if path not in checked:
            try:
                file = (root / path).resolve(strict=True)
                if file.relative_to(root).as_posix() != path:
                    raise ValueError("경로 표기 또는 대소문자 불일치")
                text = file.read_text(encoding="utf-8-sig")
                if not text.strip():
                    raise ValueError("빈 파일")
                checked[path] = text
            except (OSError, ValueError) as exc:
                errors.append(f"{source} → {path} ({exc})")
                checked[path] = ""
        return checked[path]

    def references(path):
        text = read(path, "Codex")
        for number, line in enumerate(text.splitlines(), 1):
            for ref in REFERENCE.findall(line):
                # 같은 이름의 Claude용 스크립트가 있어도 Codex 스킬의 대상은 구분한다.
                if ref.startswith(".claude/skills/") and path.startswith(".agents/skills/"):
                    errors.append(f"{path}:{number} → {ref} 대신 .agents/skills/ 경로를 확인하세요.")
                read(ref, f"{path}:{number}")
        return text

    # 문서 지도에서 빠진 파일과 지도에만 남은 파일을 양방향으로 확인한다.
    guide = references("AGENTS.md")
    rules = sorted((root / ".claude/rules").glob("*.md"))
    for file in rules:
        name = file.relative_to(root).as_posix()
        references(name)
        if name not in guide:
            errors.append(f"AGENTS.md에 규칙 경로 누락 → {name}")
    philosophy = "기획/게임-디자인-철학.md"
    shared = (".claude/rules/workflow.md", "기획/진행상황.md", philosophy)
    for path in shared:
        if path not in guide:
            errors.append(f"AGENTS.md에 시작 문서 누락 → {path}")
    if f"@{philosophy}" not in read("CLAUDE.md", "시작 문서").splitlines():
        errors.append(f"CLAUDE.md에 자동 읽기 누락 → {philosophy}")
    if philosophy not in checked.get(".claude/rules/workflow.md", ""):
        errors.append(f"공통 작업 절차에 디자인 기준 누락 → {philosophy}")

    skills = set(re.findall(r"스킬 `([\w-]+)`", guide))
    if not skills:
        errors.append("AGENTS.md에 스킬 목록 없음")
    for file in (root / ".agents/skills").glob("*/SKILL.md"):
        if file.parent.name not in skills:
            errors.append(f"AGENTS.md에 스킬 누락 → {file.parent.name}")
    for name in sorted(skills):
        path = f".agents/skills/{name}/SKILL.md"
        text = references(path)
        meta = text.split("---", 2)
        if text and (len(meta) != 3 or f"name: {name}" not in meta[1].splitlines()):
            errors.append(f"{path}의 스킬 이름이 폴더와 다름")
        for ref in re.findall(r"`(scripts/[\w.-]+)`", text):
            read(f".agents/skills/{name}/{ref}", path)
    scripts = ".agents/skills/unity-editor/scripts"
    for script in (root / scripts).glob("*.sh"):
        text = references(f"{scripts}/{script.name}")
        for item in re.findall(r'^source "\$\(dirname .*?\)/([\w.-]+\.sh)"', text, re.M):
            read(f"{scripts}/{item}", script.name)

    agents = sorted((root / ".codex/agents").glob("*.toml"))
    for role in ("art-room", "balance-room"):
        read(f".codex/agents/{role}.toml", "팀원 설정")
    for file in [root / ".codex/config.toml", *agents]:
        path = file.relative_to(root).as_posix()
        try:
            config = tomllib.loads(references(path))
            if file in agents:
                if config.get("name") != file.stem:
                    errors.append(f"{path}의 팀원 이름 확인 필요")
                for key in ("description", "developer_instructions"):
                    if not isinstance(config.get(key), str) or not config[key].strip():
                        errors.append(f"{path}의 {key} 누락")
        except tomllib.TOMLDecodeError as exc:
            errors.append(f"{path} ({exc})")

    # Claude의 루트 변수를 정적으로 해석해 대상만 확인한다. 명령은 실행하지 않는다.
    path = ".codex/hooks.json"
    count = legacy = 0
    found = set()
    try:
        events = json.loads(read(path, "Codex"))["hooks"]
        for event, groups in events.items():
            for group in groups:
                for hook in group["hooks"]:
                    if hook.get("type") != "command" or not isinstance(hook.get("command"), str):
                        raise ValueError(f"{event} 명령 누락")
                    args = shlex.split(hook["command"])
                    if len(args) < 2 or args[0] != "bash":
                        warnings.append(f"{path} {event} 경로를 수동으로 확인하세요.")
                        continue
                    script = args[1]
                    legacy += script.startswith("$CLAUDE_PROJECT_DIR/")
                    read(script.removeprefix("$CLAUDE_PROJECT_DIR/"), f"{path} {event}")
                    binding = (event, Path(script).name, tuple(args[2:]))
                    if binding in found:
                        warnings.append(f"{event} {script} 중복 등록")
                    found.add(binding)
                    count += 1
        for event, script, args in sorted(HOOKS - found):
            errors.append(f"{path}에서 {event} → {script} {' '.join(args)} 연결 누락")
        for event, script, args in sorted(found - HOOKS):
            warnings.append(f"미확인 훅 {event} → {script} {' '.join(args)}")
    except (AttributeError, KeyError, TypeError, ValueError) as exc:
        errors.append(f"{path} 훅 형식 확인 필요 ({exc})")
    if legacy:
        warnings.append(f"훅 명령 {legacy}개는 $CLAUDE_PROJECT_DIR에 의존합니다. Codex 자동 실행은 확인하지 않았습니다.")
    read("Tools/githooks/pre-commit", "Git")
    for entry in ("AGENTS.md", "CLAUDE.md"):
        if not read(entry, "시작 문서") or not all(checked.get(p) for p in shared):
            continue
        size = sum((root / p).stat().st_size for p in (entry, *shared))
        if start:
            print(f"{entry} 포함 {size:,} / 12,288바이트 ({size/12288:.1%})")
        if size > 12288:
            warnings.append(f"{entry} 포함 12KB 초과 · {size - 12288}바이트")
    print(f"규칙 {len(rules)}개 · 스킬 {len(skills)}개 · 팀원 {len(agents)}개 · 훅 명령 {count}개")
    if start and not errors:
        import commit_groups
        from unity_check import KNOWN_FAILURES
        items = commit_groups.changes(root)
        commit_groups.show(root, items)
        print(f"등록된 기존 실패 {len(KNOWN_FAILURES)}건 · 이번 점검은 테스트 미실행")
        lock = root / ".claude/editor.lock"
        print("에디터 잠금 있음" if lock.is_dir() else "에디터 잠금 없음")
        if snapshot:
            commit_groups.snapshot(root, items, snapshot)
            print(f"비교 기준 저장 · {snapshot}")
    for msg in warnings:
        print(f"[주의] {msg}")
    for msg in errors:
        print(f"[오류] {msg}")
    print(f"경로 오류 {len(errors)}건 · 주의 {len(warnings)}건")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.dont_write_bytecode = True
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--start", action="store_true", help="작업 시작 점검 (Git 로컬 상태 포함)")
    parser.add_argument("--snapshot", type=Path, help="변경 비교용 새 파일 저장 (--start와 함께)")
    options = parser.parse_args()
    if options.snapshot and not options.start:
        parser.error("--snapshot은 --start와 함께 사용합니다.")
    try:
        sys.exit(check(ROOT, options.start, options.snapshot))
    except (ImportError, RuntimeError, OSError, subprocess.SubprocessError) as exc:
        sys.exit(f"점검 실패 · {exc}")
