"""작업 전 변경과 커밋 후보를 읽는다. 스테이징, 커밋, 푸시는 하지 않는다."""
import argparse
import hashlib
import json
import re
import subprocess
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REVIEW = "시안·테스트 출력 (후보 제외)"
BEFORE = "기존 변경 (후보 제외)"
OVERLAP = "기존 파일과 겹침 (확인 필요)"
DISAPPEARED = "기존 변경이 사라짐 (확인 필요)"
TOGETHER = "아트 넘김(기능에 같이)"
GROUPS = ("기능", TOGETHER, "도구", "문서", OVERLAP, DISAPPEARED, BEFORE, REVIEW)


def git(root, *args):
    result = subprocess.run(["git", "--no-optional-locks", "-C", str(root), *args],
                            capture_output=True, encoding="utf-8", errors="replace", timeout=30)
    if result.returncode:
        raise RuntimeError(result.stderr.strip() or f"git {args[0]} 실패")
    return result.stdout.rstrip("\n")


def changes(root):
    # 삭제와 추가를 따로 표시하면 이동 전 파일도 검토 목록에 남는다.
    raw = git(root, "status", "--porcelain=v1", "-z", "--no-renames", "-uall")
    return {item[3:]: item[:2] for item in raw.split("\0") if item}


def group(path, art):
    if re.match(r"Tools/(?:ArtReview\d*|FastTests/TestResults)/", path) or path.endswith(".trx"):
        return REVIEW
    if path in art:
        return TOGETHER
    if path.startswith(("기획/", ".claude/rules/")) or (path.endswith(".md") and "Source~" not in path):
        return "문서"
    if path.startswith(("Tools/", ".codex/", ".claude/", ".agents/", ".gitignore", ".gitattributes")):
        return "도구"
    return "기능"


def fingerprint(root, path, status):
    file = root / path
    digest = "-"
    if file.is_file() and not file.is_symlink():
        with file.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
    index = git(root, "ls-files", "--stage", "-z", "--", path) if status[0] not in (" ", "?") else ""
    return [status, digest, index]


def snapshot(root, items, file):
    data = {"root": str(root), "head": git(root, "rev-parse", "HEAD"),
            "files": {p: fingerprint(root, p, s) for p, s in items.items() if group(p, ()) != REVIEW}}
    # 기존 기록을 덮어쓰지 않는다.
    with file.open("x", encoding="utf-8") as stream:
        json.dump(data, stream, ensure_ascii=False, indent=2)


def classify(root, items, since=None):
    old = {}
    if since:
        data = json.loads(since.read_text(encoding="utf-8"))
        if data["root"] != str(root) or data["head"] != git(root, "rev-parse", "HEAD"):
            raise ValueError("작업 경로 또는 기준 커밋이 달라 기존 변경과 비교할 수 없습니다")
        old = data["files"]
    art = subprocess.run([sys.executable, str(root / "Tools/handoff.py"), "files"], check=True,
                         capture_output=True, encoding="utf-8").stdout.splitlines()
    groups = defaultdict(list)
    for path, status in items.items():
        name = group(path, art)
        if name != REVIEW and path in old:
            name = BEFORE if old[path] == fingerprint(root, path, status) else OVERLAP
        groups[name].append(f"{status} {path}")
    for path in sorted(old.keys() - items.keys()):
        groups[DISAPPEARED].append(f"   {path}")
    return groups


def show(root, items):
    branch = git(root, "rev-parse", "--abbrev-ref", "HEAD")
    head = git(root, "rev-parse", "--short", "HEAD")
    remote = "origin 등록" if "origin" in git(root, "remote").splitlines() else "origin 없음"
    print(f"Git {branch} · {head} · {remote} (로컬 정보)")
    totals = Counter(group(p, ()) for p in items)
    staged = sum(s[0] not in (" ", "?") for s in items.values())
    print(f"미커밋 {len(items)}개 · 스테이징 {staged}개 · 시안과 테스트 출력 {totals[REVIEW]}개")
    print(" · ".join(f"{k} {totals[k]}개" for k in GROUPS if k != REVIEW and totals[k]))


def verify_push(root):
    local = git(root, "rev-parse", "HEAD")
    remote = git(root, "ls-remote", "--exit-code", "origin", "refs/heads/main").split()[0]
    print(f"HEAD {local} · origin/main {remote}")
    print("일치" if local == remote else "불일치")
    return int(local != remote)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--since", type=Path, help="작업 시작 시점의 변경과 비교")
    modes.add_argument("--verify-push", action="store_true", help="HEAD와 실제 원격 main을 조회해 비교")
    parser.add_argument("--all", action="store_true", help="후보에서 제외한 출력 파일도 펼쳐 보기")
    args = parser.parse_args()
    if args.verify_push:
        return verify_push(ROOT)
    items = changes(ROOT)
    groups = classify(ROOT, items, args.since)
    for name in GROUPS:
        if groups[name]:
            print(f"## {name} ({len(groups[name])})")
            if name != REVIEW or args.all:
                print("\n".join(groups[name]))
    if not items and not groups[DISAPPEARED]:
        print("미커밋 변경 없음")
    if any(row[0] not in (" ", "?") for key in (REVIEW, BEFORE, OVERLAP) for row in groups[key]):
        print("[주의] 제외 또는 검토 대상에도 스테이징된 변경이 있습니다.")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, TypeError, RuntimeError, subprocess.SubprocessError) as exc:
        sys.exit(f"커밋 점검 실패 · {exc}")
