"""1장 두 입력 속도 비교. 저장소 루트에서 python -B Tools/Balance/chapter_report.py

dotnet run -c Release --project Tools/Balance -- chapter Tools/Balance/bin/chapter 1 20
dotnet run -c Release --project Tools/Balance -- chapter Tools/Balance/bin/chapter-fast 1 20 0.2
별도 측정은 rates.json 경로를 인자로 준다. 진행 실패와 분량 미달은 따로 표시한다.
--csv Tools/Balance/bin/ch152-seeds.csv --before Tools/Balance/bin/ch151-shortcut08/rates.json Tools/Balance/bin/ch151-shortcut02/rates.json
"""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
from statistics import median
import sys


def verify(row):
    if row["blocked"]:
        return row["blocked"]
    stages, jobs, plan = row["stages"], row["work"], row["plan"]
    if row["stage"] != 9 or [s["stage"] for s in stages] != list(range(1, 9)):
        return "장면 누락"
    # 터치는 시작 장면에 1번, 누르는 시간은 실제로 지나간 틱의 장면에 나뉜다.
    if abs(row["tapSeconds"] * row["taps"] - row["input"]) > .001:
        return "입력 횟수와 시간 불일치"
    for part in [row, *stages]:
        active = part["walk"] + part["input"]
        total = active + part["wait"] + part["story"] + part["excluded"]
        if abs(active - part["active"]) > .001 or abs(total - part["gameSeconds"]) > .001:
            return "이동·입력·제외 시간 불일치"
        if "standby" in part and abs(part["wait"] - part["travelWait"] - part["standby"]) > .001:
            return "대기 합계 불일치"
    for key in ("gameSeconds", "active", "walk", "input", "taps", "wait", "story", "excluded"):
        if abs(sum(s[key] for s in stages) - row[key]) > .001:
            return "장면 합계 불일치 " + key
    for key, value in row["mill"].items():
        if abs(sum(j[key] for j in jobs if j["mill"]) - value) > .001:
            return "제분소 합계 불일치 " + key
    if abs(sum(s["mill"] for s in stages) - row["mill"]["active"]) > .001:
        return "장면별 제분소 합계 불일치"
    for exit_ in row.get("millExits", []):
        if exit_["shortcut"] != (exit_["open"] and exit_["fromY"] < exit_["midpoint"]) or exit_["shortcut"] != exit_["atBakery"]:
            return "제분소 출구 또는 도착 위치 불일치"
    if "market" in row:
        market = [j for j in jobs if j["group"] == "market"]
        if not market or any(j["stage"] != 7 or j["mill"] or j["area"] != "mill" for j in market):
            return "장터 작업 위치 또는 분류 오류"
        if market[0]["id"] != "launch" or market[-1]["id"] != "land" or market[-1]["at"] >= next(
                j["at"] for j in jobs if j["group"] == "returns"):
            return "출항·귀항·인계표 순서 오류"
        for key, value in row["market"].items():
            if abs(sum(j[key] for j in market) - value) > .001:
                return "장터 합계 불일치 " + key
        if abs(stages[6]["market"] - row["market"]["active"]) > .001 or any(
                abs(s["market"] + s["nonMarketActive"] - s["active"]) > .001 for s in stages):
            return "장면별 장터 합계 불일치"
        if not any(t["name"].startswith("Wheel +") and t["area"] == "mill" for t in row["trace"]):
            return "물레실 인계 누락"
    flour = "거친 가루" if plan["bran"] else "고운 가루"
    if any(row[k] != plan[k] for k in ("answers", "delegated", "fix")) or row["flour"] != flour:
        return "실제 선택 불일치"
    answers = {"bran": plan["bran"]}
    for job in jobs:
        if job["recall"] and answers.get(job["recall"]) != job["remembered"]:
            return "기억 불일치 " + job["id"]
        answers[job["id"]] = job["other"]
    if not (row["windowStock"] > 0 and row["wrapPayment"] > 0 and row["difference"] == row["unpaid"] == 0):
        return "진열·결제·장부 확인 필요"


def report(rows):
    ok = []
    for row in rows:
        problem = verify(row)
        if problem:
            print(f"  실패 {row['mode']} {row['seed']} · {row['action']} · {problem}")
        else:
            ok.append(row)
    print(f"  진행 {len(ok)}/{len(rows)} · 활동 60분 {sum(r['active'] >= 3600 for r in ok)}/{len(rows)}"
          f" · 제분소 12분 {sum(r['mill']['active'] >= 720 for r in ok)}/{len(rows)}")
    if not ok:
        return False
    best = min(ok, key=lambda r: r["active"])
    print(f"  최단 {best['seed']}번 {best['active']:.2f}초 (이동 {best['walk']:.2f} + 입력 {best['input']:.2f})"
          f" · 제분소 최단 {min(r['mill']['active'] for r in ok):.2f}초")
    print("  중앙값(초)", " · ".join(f"{name} {median(r[key] for r in ok):.2f}" for key, name in
          (("gameSeconds", "경과"), ("active", "활동"), ("wait", "대기"), ("story", "연출"), ("excluded", "재시도 등"))))
    print("  장면별 활동 중앙값(초)", *(f"{median(r['stages'][i]['active'] for r in ok):.2f}" for i in range(8)))
    if "market" in best:
        print("  장터 중앙값(초)", *(f"{key} {median(r['market'][key] for r in ok):.2f}" for key in
                                   ("gameSeconds", "active", "walk", "input", "wait")))
    choices = Counter((r["flour"], r["delegated"]) for r in ok)
    visits = Counter(next(j["group"] for j in r["work"] if j["group"] in ("shelf", "dry")) for r in ok)
    memories = [sum(r["answers"] == i for r in ok) for i in range(8)]
    fix = sum(r["fix"] for r in ok)
    print(f"  기억 0~7 {memories} · 반죽 해법 {len(ok) - fix}/{fix} · 물레 먼저 {visits['shelf']} · 처마 먼저 {visits['dry']}")
    for flour in ("거친 가루", "고운 가루"):
        print(f"  {flour} 직접 운반 {choices[flour, False]} · 위탁 {choices[flour, True]}")
    for key, name in (("emptyShelfSeconds", "매장 두 빵 모두 소진(초)"), ("wheatShortSeconds", "재료 부족(초)"), ("gaveUp", "이탈 손님")):
        print(f"  {name} 중앙값 {median(sum(s[key] for s in r['stages']) for r in ok):.2f}")
    low = [s["minAfterWages"] for r in ok for s in r["stages"] if s["minAfterWages"] is not None]
    print(f"  다음 급여를 빼면 최저 {min(low):.0f}코인 · 일시적 급여 부족 "
          f"{sum(any((s['minAfterWages'] or 0) < 0 for s in r['stages']) for r in ok)}판 · 첫 별 실패 {sum(r['failed'] for r in ok):.0f}회")
    for goal in sorted({s["goal"] for r in ok for s in r["shortfalls"]}):
        short = [s for r in ok for s in r["shortfalls"] if s["goal"] == goal]
        coins = [s["shortage"] for s in short]
        print(f"  {goal} 부족 {len(short)}회 · {min(coins):.0f}~{max(coins):.0f}코인"
              f" · 보충 경과 중앙값 {median(s['seconds'] for s in short):.2f}초")
    if len(rows) == 20 and (min(memories) < 2 or max(memories) > 3 or fix != 10
                            or sorted(choices.values()) != [5] * 4 or len(visits) != 2):
        print("  20판 분기 검증 미달")
        return False
    return len(ok) == len(rows)


def seed_row(row, before):
    result = {"입력간격": row["tapSeconds"], "경로": row["mode"], "시드": row["seed"],
              "중단·검증오류": verify(row) or "", "완료단계": row["stage"], "기억": row["answers"],
              "가루": row["flour"], "배송": "위탁" if row["delegated"] else "직접", "반죽해법": 2 if row["fix"] else 1}
    for key in ("gameSeconds", "active", "walk", "input", "wait", "travelWait", "standby", "story", "excluded"):
        result[key] = row.get(key)
    for key in ("gameSeconds", "active", "wait"):
        slow = max(row["stages"], key=lambda s: s[key], default={})
        result[key + " 최장장면"] = slow.get("stage")
        result[key + " 최장초"] = slow.get(key)
        if before:
            result[key + " 이전"] = before[key]
            result[key + " 증감"] = round(row[key] - before[key], 2)
    result["제분소 활동"] = row["mill"]["active"]
    result["지름길 귀환"] = sum(e["shortcut"] for e in row.get("millExits", []))
    for key, value in row.get("market", {}).items():
        result["장터 " + key] = value
    for i in range(1, 9):
        stage = next((s for s in row["stages"] if s["stage"] == i), {})
        for key in ("gameSeconds", "active", "wait"):
            result[f"{i}장면 {key}"] = stage.get(key)
        if i == 7:
            result["7장면 장터 외 활동"] = stage.get("nonMarketActive")
            if before:
                result["7장면 이전 대기"] = before["stages"][6]["wait"]
    result["첫 별 실패"] = row["failed"]
    result["크루아상 부족액"] = max((s["shortage"] for s in row["shortfalls"] if s["goal"] == "크루아상"), default=0)
    result["자금 보충 경과"] = round(sum(s["seconds"] for s in row["shortfalls"]), 2)
    result["다음 급여 차감 최저액"] = min((s["minAfterWages"] for s in row["stages"] if s["minAfterWages"] is not None), default=None)
    result["급여 미지급"] = row["unpaid"]
    result["장부 차액"] = row["difference"]
    return result


def main():
    folder = Path(__file__).parent / "bin"
    parser = argparse.ArgumentParser()
    parser.add_argument("paths", nargs="*", type=Path)
    parser.add_argument("--csv", type=Path, help="시드별 병목과 시간 내역을 저장할 CSV")
    parser.add_argument("--before", nargs="+", type=Path, help="같은 순서의 이전 측정 JSON")
    args = parser.parse_args()
    paths = args.paths or [folder / d / "rates.json" for d in ("chapter", "chapter-fast")]
    if args.before and len(args.before) != len(paths):
        parser.error("이전과 현재 측정 파일 수가 다릅니다.")
    export = []
    previous = None
    passed = True
    for index, path in enumerate(paths):
        rows = json.loads(Path(path).read_text(encoding="utf-8-sig"))["chapter"]
        pairs = {(r["mode"], r["seed"]): r["plan"] for r in rows}
        if not rows or len(pairs) != len(rows) or (previous is not None and previous != pairs):
            raise ValueError("비교할 두 파일의 경로·씨앗·선택을 확인하세요.")
        previous = pairs
        if args.csv:
            old = {}
            if args.before:
                baseline = json.loads(args.before[index].read_text(encoding="utf-8-sig"))["chapter"]
                old = {(r["mode"], r["seed"]): r for r in baseline}
                if pairs.keys() != old.keys() or any(old[k]["plan"] != plan for k, plan in pairs.items()):
                    raise ValueError("이전과 현재 측정의 씨앗 또는 선택이 다릅니다.")
            for row in rows:
                before = old.get((row["mode"], row["seed"]))
                if before and before["tapSeconds"] != row["tapSeconds"]:
                    raise ValueError("이전과 현재 측정의 입력 간격이 다릅니다.")
                export.append(seed_row(row, before))
        for mode in ("직접", "자동화"):
            route = [r for r in rows if r["mode"] == mode]
            if not route or any(pairs.get(("직접", r["seed"])) != pairs.get(("자동화", r["seed"])) for r in route):
                raise ValueError("같은 씨앗의 두 경로에 선택이 다르거나 한쪽이 빠졌습니다.")
            print(f"{path} · {mode} · 입력 {route[0]['tapSeconds']}초")
            passed &= report(route)
    if args.csv:
        with args.csv.open("w", encoding="utf-8-sig", newline="") as output:
            writer = csv.DictWriter(output, fieldnames=list(export[0]))
            writer.writeheader()
            writer.writerows(export)
        print(f"시드별 {len(export)}판 · {args.csv}")
    return 0 if passed else 1


if __name__ == "__main__":
    sys.exit(main())
