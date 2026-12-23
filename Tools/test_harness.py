"""수동 하네스 회귀 테스트. 게임이나 프로젝트의 에디터 잠금을 사용하지 않는다."""
import contextlib
import io
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import check_harness
import commit_groups
import unity_check

ROOT = Path(__file__).resolve().parents[1]


class UnityChecks(unittest.TestCase):
    def setUp(self):
        self.output = io.StringIO()
        self.enterContext(contextlib.redirect_stdout(self.output))
        self.enterContext(contextlib.redirect_stderr(self.output))

    @patch.object(unity_check, "KNOWN_FAILURES", {"Old.One", "Old.Two"})
    def test_known_and_new_still_fail(self):
        cases = [{"FullName": name, "Status": "Failed"} for name in [*unity_check.KNOWN_FAILURES, "New.Test"]]
        self.assertEqual(unity_check.report_tests({"Total": 3, "Failed": 3}, cases), 1)
        self.assertEqual(self.output.getvalue().count("[기존 실패]"), 2)
        self.assertIn("[새 실패] New.Test", self.output.getvalue())

    def test_empty_skipped_and_incomplete(self):
        for summary, cases in [
            ({"Total": 0}, []),
            ({"Total": 1, "Skipped": 1}, [{"FullName": "x", "Status": "Skipped"}]),
            ({"Total": 2, "Passed": 2}, [{"FullName": "x", "Status": "Passed"}])
        ]:
            with self.assertRaises(ValueError):
                unity_check.report_tests(summary, cases)

    def test_timeout_and_bad_response(self):
        with patch.object(sys, "argv", ["unity_check.py", "compile"]):
            for exc, expected in [(subprocess.TimeoutExpired("unity", 1), 124), (ValueError("JSON"), 1)]:
                with patch.object(unity_check, "command", side_effect=exc):
                    self.assertEqual(unity_check.main(), expected)

    def test_cli_response(self):
        cmd = subprocess.CompletedProcess([], 0, '{"data":{"result":{"hello":1}}}', "")
        with patch.object(unity_check.subprocess, "run", return_value=cmd):
            self.assertEqual(unity_check.command("status"), {"hello": 1})
            cmd.returncode = 1
            with self.assertRaises(RuntimeError):
                unity_check.command("status")

    def test_console_and_compile_errors(self):
        responses = {
            "editor_status": {"playMode": "stopped", "compiling": False, "domainReloadInProgress": False},
            "recompile": {"status": "up_to_date"},
            "run_tests": {"Summary": {"Total": 1, "Passed": 1},
                          "Results": [{"FullName": "x", "Status": "Passed"}]},
            "console_status": {"groundTruth": {"compilationFailed": False, "consoleErrors": 0}},
        }
        with patch.object(unity_check, "command", side_effect=lambda key, *a, **kw: responses.get(key, {})):
            self.assertEqual(unity_check.verify("compile"), 0)
            self.assertEqual(unity_check.verify("test"), 0)
            responses["console_status"]["groundTruth"]["consoleErrors"] = 1
            self.assertNotEqual(unity_check.verify("test"), 0)
            responses["recompile"] = {"status": "completed", "failed": True}
            with self.assertRaises(RuntimeError):
                unity_check.verify("compile")


class ManualChecks(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory())).resolve()

    def test_groups(self):
        self.assertEqual(commit_groups.group("Tools/ArtReview65/shots/A.png", ()), commit_groups.REVIEW)
        self.assertEqual(commit_groups.group("Tools/FastTests/TestResults/r.trx", ()), commit_groups.REVIEW)
        self.assertEqual(commit_groups.group("ProjectTycoon/Assets/World/water.png", ()), "기능")
        self.assertEqual(commit_groups.group(".agents/skills/s/scripts/test.sh", ()), "도구")

    def test_prior_edits(self):
        items = {"한 글.md": "??", "older.txt": " M"}
        for file in items:
            (self.root / file).write_text("old")
        path = self.root / "before.json"
        with patch.object(commit_groups, "git", return_value="head"), patch.object(
            commit_groups.subprocess, "run", return_value=subprocess.CompletedProcess([], 0, "")
        ):
            commit_groups.snapshot(self.root, items, path)
            (self.root / "older.txt").write_text("new")
            groups = commit_groups.classify(self.root, {**items, "fresh.md": "??"}, path)
            self.assertEqual(groups[commit_groups.BEFORE], ["?? 한 글.md"])
            self.assertEqual(groups[commit_groups.OVERLAP], [" M older.txt"])
            self.assertEqual(groups["문서"], ["?? fresh.md"])
            self.assertEqual(commit_groups.classify(self.root, {}, path)[commit_groups.DISAPPEARED],
                             ["   older.txt", "   한 글.md"])

    def test_remote_comparison(self):
        with contextlib.redirect_stdout(io.StringIO()):
            for remote, expected in [("123", 0), ("abc", 1)]:
                with patch.object(commit_groups, "git", side_effect=["123", remote + "\trefs/heads/main"]):
                    self.assertEqual(commit_groups.verify_push(self.root), expected)

    def test_references(self):
        # 실제 저장소와 같은 구성에서 각각 하나만 바꾼다.
        for name in ("AGENTS.md", "CLAUDE.md", ".claude/rules", ".claude/helpers", ".agents/skills",
                     ".codex/agents", ".codex/hooks.json", ".codex/config.toml", "Tools/githooks"):
            src, dst = ROOT / name, self.root / name
            dst.parent.mkdir(parents=True, exist_ok=True)
            if src.is_dir():
                shutil.copytree(src, dst)
            else:
                shutil.copyfile(src, dst)
        for pattern in ("기획/*.md", "기획/*.html", "기획/보관/*.md", "Tools/*.py", "Tools/*.sh"):
            for src in ROOT.glob(pattern):
                dst = self.root / src.relative_to(ROOT)
                dst.parent.mkdir(exist_ok=True, parents=True)
                dst.write_text("fixture")

        def check():
            with contextlib.redirect_stdout(io.StringIO()) as output:
                code = check_harness.check(self.root)
            return code, output.getvalue()

        code, msg = check()
        self.assertEqual(code, 0, msg)
        for file, old, new in [
            ("기획/게임-디자인-철학.md", None, None),
            ("기획/게임-디자인-철학.md", "fixture", " "),
            ("AGENTS.md", "기획/게임-디자인-철학.md", ""),
            ("CLAUDE.md", "@기획/게임-디자인-철학.md", "기획/게임-디자인-철학.md"),
            (".claude/rules/workflow.md", "기획/게임-디자인-철학.md", ""),
            (".codex/agents/balance-room.toml", None, None),
            (".agents/skills/unity-editor/scripts/bake.sh", None, None),
            (".codex/agents/art-room.toml", "developer_instructions", "instructions_typo"),
            (".codex/hooks.json", "PostToolUse", "PostToolUsu"),
            (".codex/hooks.json", " mark", " typo"),
            (".agents/skills/unity-editor/scripts/test.sh", "/common.sh", "/commmon.sh"),
            (".claude/rules/code.md", "기획/코드-규칙.md", "기획/없는규칙.md")
        ]:
            with self.subTest(file=file, old=old):
                target = self.root / file
                body = target.read_bytes()
                try:
                    if old is None:
                        target.unlink()
                    else:
                        target.write_bytes(body.replace(old.encode(), new.encode()))
                    code, msg = check()
                    self.assertNotEqual(code, 0, msg)
                finally:
                    target.write_bytes(body)


class ShellChecks(unittest.TestCase):
    def setUp(self):
        self.root = Path(self.enterContext(tempfile.TemporaryDirectory())).resolve()
        self.bash = shutil.which("bash")
        if os.name == "nt":
            git = Path(shutil.which("git")).resolve()
            for parent in git.parents:
                candidate = parent / "bin/bash.exe"
                if candidate.is_file():
                    self.bash = str(candidate)
                    break
        if not self.bash:
            self.skipTest("Git Bash 없음")
        for folder in (".claude", "Tools/FastTests", "bin"):
            (self.root / folder).mkdir(parents=True)
        for name in ("Tools/fast_test.sh", "Tools/editor_lock.sh"):
            shutil.copyfile(ROOT / name, self.root / name)

    def shell(self, script, thread="A"):
        env = dict(os.environ, CODEX_THREAD_ID=thread, LOCK_WAIT="0", ME="art")
        result = subprocess.run([self.bash, "--noprofile", "--norc", "-c",
                                 'export PATH="$PWD/bin:/usr/bin:/bin"; ROOT="$PWD"; ' + script],
                                cwd=self.root, env=env, capture_output=True, timeout=15)
        return result.returncode

    def test_design_start_documents_in_index(self):
        # 실제 저장소의 인덱스는 건드리지 않는다.
        def git(*args):
            subprocess.run(["git", *args], cwd=self.root, check=True, capture_output=True)

        def pre_commit():
            hook = ROOT / "Tools/githooks/pre-commit"
            return subprocess.run([self.bash, str(hook)], cwd=self.root, capture_output=True).returncode

        git("init", "-q")
        for name in ("AGENTS.md", "CLAUDE.md", ".claude/rules/workflow.md", "기획/진행상황.md"):
            dest = self.root / name
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(ROOT / name, dest)
            git("add", "--", name)
        path = "기획/게임-디자인-철학.md"
        shutil.copyfile(ROOT / path, self.root / path)
        self.assertEqual(pre_commit(), 1)
        git("add", "--", path)
        (self.root / path).write_bytes(b"x" * 12288)
        self.assertEqual(pre_commit(), 0)
        git("add", "--", path)
        self.assertEqual(pre_commit(), 1)

    def test_two_threads_same_role(self):
        prefix = "source Tools/editor_lock.sh || exit 99; "
        self.assertEqual(self.shell(prefix + "lock_take play"), 0)
        self.assertEqual(self.shell(prefix + "lock_take compile", "B"), 1)
        self.assertEqual(self.shell(prefix + "lock_free", "B"), 1)
        self.assertIn("what=play", (self.root / ".claude/editor.lock/info").read_text())
        self.assertEqual(self.shell(prefix + "lock_free"), 0)
        self.assertEqual(self.shell(prefix + "lock_take compile", "B"), 0)

    def test_fast_exit_codes(self):
        stub = self.root / "bin/dotnet"
        for output, code, expected in [
            ("Passed! - Failed: 0, Passed: 3, Total: 3", 0, 0),
            ("Failed! - Failed: 1, Passed: 0, Total: 1", 1, 1),
            ("Passed! - Failed: 0, Passed: 0, Total: 0", 0, 2),
            ("", 0, 2), ("", 124, 124)
        ]:
            with self.subTest(code=code, output=output):
                stub.write_bytes(f'#!/bin/bash\necho "{output}"\nexit {code}\n'.encode())
                stub.chmod(0o755)
                self.assertEqual(self.shell('bash Tools/fast_test.sh'), expected)


if __name__ == "__main__":
    unittest.main()
