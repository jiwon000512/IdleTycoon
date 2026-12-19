"""Unity 검증 스크립트의 공통 판정. XML 판정은 에디터와 무관하게 실행한다."""
import argparse
import json
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from collections import Counter

# 2026-12-15 원본과 변경판 모두에서 실패. 표시만 구분하고 실패 판정은 유지한다.
KNOWN_FAILURES = {
    "ZooTycoon.Tests.OfflineTests.Settle_MatchesSimulation(60,False)",
    "ZooTycoon.Tests.OfflineTests.Settle_MatchesSimulation(30,False)",
}


def report_tests(summary, results):
    if not isinstance(summary, dict) or not isinstance(results, list):
        raise ValueError("테스트 결과 형식 오류")
    counts = Counter()
    for case in results:
        name, status = case["FullName"], case["Status"]
        if not name or status not in ("Passed", "Failed", "Skipped", "Inconclusive"):
            raise ValueError(f"결과를 판정할 수 없음 {name} {status}")
        counts[status] += 1
        if status in ("Failed", "Inconclusive"):
            label = "판정 불가" if status == "Inconclusive" else "기존 실패" if name in KNOWN_FAILURES else "새 실패"
            print(f"[{label}] {name} {(case.get('Message') or '')[:500]}")
    print(f"총 {len(results)}건 · 통과 {counts['Passed']} · 실패 {counts['Failed']} · "
          f"건너뜀 {counts['Skipped']} · 판정 불가 {counts['Inconclusive']}")
    if summary["Total"] != len(results) or any(
        summary.get(key, 0) != counts[key] for key in ("Passed", "Failed", "Skipped", "Inconclusive")
    ):
        raise ValueError("테스트 요약과 개별 결과가 다릅니다")
    if not counts["Passed"] + counts["Failed"] + counts["Inconclusive"]:
        raise ValueError("실행한 테스트가 없습니다")
    return 1 if counts["Failed"] or counts["Inconclusive"] else 0


def check_xml(path):
    root = ET.parse(path).getroot()
    keys = ("Total", "Passed", "Failed", "Skipped", "Inconclusive")
    summary = {key: int(root.attrib[key.lower()]) for key in keys}
    cases = [{"FullName": test.attrib["fullname"], "Status": test.attrib["result"],
              "Message": test.findtext("failure/message")} for test in root.iter("test-case")]
    return report_tests(summary, cases) or int(root.get("result") != "Passed")


def command(name, *args, timeout=30):
    run = subprocess.run(["unity", "cmd", name, *args, "--json"], capture_output=True,
                         encoding="utf-8", errors="replace", timeout=timeout)
    if run.returncode:
        detail = (run.stderr or run.stdout)[-600:]
        if run.returncode == 124 or "timed out" in detail.lower():
            raise TimeoutError(name)
        raise RuntimeError(f"{name} 명령 실패 ({run.returncode}) {detail}")
    data = json.loads(run.stdout.lstrip("\ufeff"))
    for key in ("data", "result", None):
        if isinstance(data, dict):
            if data.get("success") is False or data.get("Success") is False or data.get("error"):
                message = str(data)[:600]
                if "timed out" in message.lower():
                    raise TimeoutError(name)
                raise RuntimeError(f"{name} 응답 오류 {message}")
            if key in data:
                data = data[key]
                if isinstance(data, str) and data.lstrip().startswith("{"):
                    data = json.loads(data)
    return data


def wait_idle():
    for _ in range(80):
        status = command("editor_status")
        if (status["playMode"] == "stopped" and status["compiling"] is False
                and status["domainReloadInProgress"] is False):
            return
        time.sleep(3)
    raise TimeoutError("에디터 정지 및 준비 대기")


def compile_scripts():
    command("eval", "--code", 'UnityEditor.AssetDatabase.Refresh(); return "ok";')
    wait_idle()
    status = command("recompile")
    for _ in range(80):
        if status.get("failed") or status.get("compilationFailed") or status["status"] == "failed":
            raise RuntimeError(f"컴파일 실패 {str(status)[:600]}")
        if status["status"] in ("completed", "up_to_date"):
            wait_idle()
            return
        time.sleep(3)
        # 도메인 재로딩 중 연결이 잠깐 끊길 수 있다. 컴파일은 다시 요청하지 않는다.
        try:
            status = command("recompile_status")
        except RuntimeError:
            continue
    raise TimeoutError("재컴파일 대기")


def verify(mode):
    if command("editor_status")["playMode"] != "stopped":
        command("editor_stop")
    wait_idle()
    command("clear_console")
    result = 0
    if mode == "test":
        data = command("run_tests", "--mode", "editor", "--timeout", "600", timeout=615)
        result = report_tests(data["Summary"], data["Results"])
    else:
        compile_scripts()
    for _ in range(10):
        response = command("console_status")
        console = response.get("groundTruth", response)
        if console is not None:
            break
        time.sleep(1)
    else:
        raise TimeoutError("콘솔 첫 결과 대기")
    print(f"컴파일 실패 {console['compilationFailed']} · 콘솔 오류 {console['consoleErrors']} · "
          f"경고 {console.get('consoleWarnings', '?')}")
    if console["compilationFailed"] is not False or console["consoleErrors"] != 0:
        for entry in command("console").get("entries", [])[:10]:
            if entry.get("level") != "log":
                print(str(entry.get("message", ""))[:300])
        return 1
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["test", "compile", "xml"])
    parser.add_argument("path", nargs="?")
    args = parser.parse_args()
    if (args.mode == "xml") != bool(args.path):
        parser.error("xml 모드에만 결과 파일 경로가 필요합니다")
    try:
        return check_xml(args.path) if args.mode == "xml" else verify(args.mode)
    except (TimeoutError, subprocess.TimeoutExpired) as exc:
        print(f"검증 시간 초과 · {exc}", file=sys.stderr)
        return 124
    except (RuntimeError, OSError, ET.ParseError, KeyError, TypeError, ValueError, AttributeError) as exc:
        print(f"검증 실패 · {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
