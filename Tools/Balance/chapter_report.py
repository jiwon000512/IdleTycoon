"""1장 두 입력 속도 비교. 저장소 루트에서 python -B Tools/Balance/chapter_report.py

dotnet run -c Release --project Tools/Balance -- chapter Tools/Balance/bin/chapter 1 20
dotnet run -c Release --project Tools/Balance -- chapter Tools/Balance/bin/chapter-fast 1 20 0.2
별도 측정은 rates.json 경로를 인자로 준다. 진행 실패와 분량 미달은 따로 표시한다.
--csv Tools/Balance/bin/ch155-seeds.csv --before Tools/Balance/bin/chapter-v154/rates.json Tools/Balance/bin/chapter-fast-v154/rates.json
"""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path
from statistics import median
import sys


GATES = ("intake_float", "wheel_mark", "lift_split")
FOLDS = ("fold", "patch", "dough")
STATIONS = (*GATES, *FOLDS, "service")
MILL_FIELD = ("irrigate", "grind")
FIELD = (*MILL_FIELD, "specialty")
TRADERS = (4, 5, 6)


def verify_picnic(row, before):
    plan = row["plan"]
    jobs = {j["id"]: j for j in row["work"]}
    if "picnicRolls" not in plan and "picnic" not in jobs and "picnicRolls" not in row:
        if before and row["shipping"] != before["shipping"]:
            return "기준 대비 납품 대금 변화"
        return
    # 중간에 새 작업이 있어도 원래 부탁·선택·첫 배송 순서는 유지한다.
    required = ["sketch_lunch", "tool_lunch", "cart_lunch", "picnic", "team", "greet_line", "share_pack", "separate", "strap"]
    if [name for name, j in jobs.items() if name in required and j["group"] in ("outing", "first")] != required:
        return "단체 주문 또는 첫 배송 이야기 누락"
    rolls = row["picnicRolls"]
    if rolls not in (2, 4) or rolls != plan["picnicRolls"] or jobs["picnic"]["other"] != (rolls == 4):
        return "첫 상자 메뉴 불일치"
    if row["cloudPacks"] != plan["cloudPacks"] or jobs["team"]["other"] != row["cloudPacks"]:
        return "포장 담당 불일치"
    if not row["picnicSale"] or row["picnicSales"] < 1:
        return "역할 선택 뒤 매장 결제 누락"
    if row["firstCount"] != 6 or row["shipped"] != 20:
        return "첫 상자 또는 전체 납품 수량 불일치"
    presses = sum(t["name"] == "Pack" and t["Shipped"] == 0 for t in row["trace"])
    if presses != row["picnicPackTaps"] or presses != (0 if row["cloudPacks"] else row["firstCount"] // row["bagSize"]):
        return "첫 상자 포장 탭 수 불일치"
    extra = rolls * (row["rollPrice"] - row["loafPrice"])
    if row["firstPay"] != row["firstCount"] * row["loafPrice"] + extra:
        return "첫 상자 혼합 납품액 불일치"
    if row["shipping"] != row["baseShipping"] + extra:
        return "전체 납품 대금 불일치"
    if before and row["baseShipping"] != before.get("baseShipping", before["shipping"]):
        return "기준 납품액 변화"


def verify_work(row):
    jobs = {j["id"]: j for j in row["work"]}
    if len(jobs) != len(row["work"]):
        return "작업 중복 기록"
    for name, job in jobs.items():
        if abs(job["walk"] + job["input"] - job["active"]) > .001 or abs(
                job["active"] + job["wait"] - job["gameSeconds"]) > .001:
            return "작업 시간 불일치 " + name
    # v1.52 원본에는 작업별 탭과 노점 주문 기록이 없다.
    if "ordersServed" not in row and "service" not in jobs and not any("taps" in j for j in jobs.values()):
        return
    expected = set(STATIONS)
    if "fieldTaps" in row or any(name in jobs for name in FIELD):
        expected.update(FIELD)
        if not all(name in jobs and jobs[name]["stage"] == stage for stage, name in enumerate(FIELD, 4)):
            return "밀밭·제분·맞춤빵 누락 또는 장면 오류"
        if not row.get("crossedFieldPath") or not row.get("enteredField"):
            return "밀밭 통로 또는 밭 진입 누락"
        if [jobs[name]["area"] for name in FIELD] != ["mill", "mill", "bakery"]:
            return "밀밭·제분·맞춤빵 작업 장소 오류"
        if row["finishStep"] != jobs["specialty"]["taps"] or min(row["whiteLeft"], row["redLeft"]) < 0:
            return "맞춤빵 완성 단계 또는 남은 밀가루 오류"
        if row.get("fieldTaps") != sum(jobs[name].get("taps", 0) for name in FIELD):
            return "밀밭·제분·맞춤빵 탭 합계 불일치"
    if expected != {name for name, j in jobs.items() if j.get("stations")}:
        return "작업대 기록 누락 또는 분류 오류"
    for name, job in jobs.items():
        steps = job.get("stations") or []
        if job.get("taps") != (len(steps) or 1) or abs(job["taps"] * row["tapSeconds"] - job["input"]) > .001:
            return "작업 탭 수 불일치 " + name
        if any(i < 0 for i in steps) or (name in GATES and not set(steps) <= {0, 1, 2}) or (
                name in FOLDS and not set(steps) <= {0, 1}):
            return "작업대 번호 오류 " + name
    market = [name for name, j in jobs.items() if j["group"] == "market"]
    if "service" not in market:
        return "노점 주문 누락"
    pos = market.index("service")
    if market[pos - 1:pos + 2] != ["trade_apple", "service", "sail"]:
        return "노점 주문과 귀항 순서 오류"
    orders = row.get("orders", [])
    if sorted((o["trader"], o["apple"]) for o in orders) != [(t, a) for t in TRADERS for a in (False, True)]:
        return "상인별 사과·생빵 주문 오류"
    if row.get("ordersServed") != len(orders) or row.get("stallCoins") != sum(o["pay"] for o in orders):
        return "노점 주문 결제 합계 불일치"
    service = []
    for order in orders:
        if order["bread"] not in ("b01", "b02") or not 1 <= order["count"] <= 3 or order["pay"] <= 0:
            return "노점 주문 내용 오류"
        steps = [0 if order["bread"] == "b01" else 1] * order["count"]
        if order["apple"]:
            steps.extend((2, 3))
        steps.extend((4 if order["cloth"] else 5, 6))
        if order["taps"] != len(steps):
            return "노점 주문별 탭 수 불일치"
        service.extend(steps)
    if service != jobs["service"]["stations"]:
        return "노점 주문 조작 순서 불일치"


def verify(row, before=None):
    if row["blocked"]:
        return row["blocked"]
    stages, jobs, plan = row["stages"], row["work"], row["plan"]
    if row["stage"] != 9 or [s["stage"] for s in stages] != list(range(1, 9)):
        return "장면 누락"
    problem = verify_work(row)
    if problem:
        return problem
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
    if "fieldTaps" in row or "millTotal" in row:
        if any(j["mill"] and j["id"] in FIELD for j in jobs):
            return "기존 제분소 지표에 새 작업 포함"
        if any(j.get("millTotal") != (j["mill"] or j["id"] in MILL_FIELD) for j in jobs):
            return "제분소 전체 작업 분류 오류"
        extra = [j for j in jobs if j["id"] in MILL_FIELD]
        for key in ("active", "walk", "input"):
            expected = row["mill"][key] + sum(j[key] for j in extra)
            if abs(row.get("millTotal", {}).get(key, -1) - expected) > .001:
                return "제분소 전체 합계 불일치 " + key
        for stage in stages:
            expected = sum(j["active"] for j in jobs if j["stage"] == stage["stage"] and j["millTotal"])
            if abs(stage.get("millTotal", -1) - expected) > .001:
                return f"{stage['stage']}장면 제분소 전체 합계 불일치"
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
    if before and any(row.get(k) != before[k] for k in ("shipped", "friends", "stallCoins", "ordersServed") if k in before):
        return "기준 대비 납품 수량·단골 결제·노점 정산 변화"
    if before and "fieldTaps" in row and "picnicRolls" in before and any(
            row[k] != before[k] for k in ("picnicRolls", "firstCount", "firstPay", "shipping", "loafPrice", "rollPrice")):
        return "기준 대비 첫 상자 구성·빵 단가·납품액 변화"
    return verify_picnic(row, before)


def report(rows, old):
    ok = []
    for row in rows:
        problem = verify(row, old.get((row["mode"], row["seed"])))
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
    if "millTotal" in best:
        totals = [r["millTotal"] for r in ok]
        print(f"  기존 제분소 활동 중앙값 {median(r['mill']['active'] for r in ok):.2f}초 · "
              f"제분소 전체 활동(밀밭·제분 포함) 최단 {min(t['active'] for t in totals):.2f}초 · "
              f"12분 {sum(t['active'] >= 720 for t in totals)}/{len(rows)}")
        print("  제분소 전체 중앙값(초)", " · ".join(
            f"{label} {median(t[key] for t in totals):.2f}" for key, label in
            (("active", "활동"), ("walk", "이동"), ("input", "입력"))))
    print("  중앙값(초)", " · ".join(f"{name} {median(r[key] for r in ok):.2f}" for key, name in
          (("gameSeconds", "경과"), ("active", "활동"), ("wait", "대기"), ("story", "연출"), ("excluded", "재시도 등"))))
    if old:
        print("  같은 시드별 증감 중앙값", " · ".join(
            f"{name} {median(r[key] - old[r['mode'], r['seed']][key] for r in ok):+.2f}{unit}"
            for key, name, unit in (("gameSeconds", "경과", "초"), ("active", "활동", "초"), ("wait", "대기", "초"),
                                    ("taps", "입력", "탭"), ("coins", "잔액", "코인"))))
        if "fieldTaps" in best:
            prior = [old[r["mode"], r["seed"]] for r in ok]
            for label, key in (("활동", "active"), ("대기", "wait")):
                base = [sum(s[key] for s in r["stages"][3:6]) for r in prior]
                now = [sum(s[key] for s in r["stages"][3:6]) for r in ok]
                print(f"  ④~⑥ {label} 중앙값 {median(base):.2f}초 → {median(now):.2f}초 · "
                      f"시드별 증감 중앙값 {median(n - b for n, b in zip(now, base)):+.2f}초")
            print("  매장 매출·급여 중앙값(코인)", " · ".join(
                f"{label} {median(r[key] for r in prior):.1f} → {median(r[key] for r in ok):.1f}"
                for label, key in (("매출", "sales"), ("급여", "wages"))))
    print("  장면별 활동 중앙값(초)", *(f"{median(r['stages'][i]['active'] for r in ok):.2f}" for i in range(8)))
    if "market" in best:
        print("  장터 중앙값(초)", *(f"{label} {median(r['market'][key] for r in ok):.2f}" for key, label in
              (("gameSeconds", "경과"), ("active", "활동"), ("walk", "이동"), ("input", "입력"), ("wait", "대기"))))
    if "ordersServed" in best:
        for name in (*STATIONS, *FIELD):
            jobs = [j for r in ok for j in r["work"] if j["id"] == name]
            if not jobs:
                continue
            counts = "/".join(str(n) for n in sorted({j["taps"] for j in jobs}))
            print(f"  {name} {counts}탭 · 중앙값(초)", " · ".join(
                f"{label} {median(j[key] for j in jobs):.2f}" for key, label in
                (("active", "활동"), ("walk", "이동"), ("input", "입력"), ("wait", "대기"))))
        payments = "/".join(f"{n:.0f}" for n in sorted({r["shipping"] for r in ok}))
        print(f"  납품 {best['shipped']}개 {payments}코인 · 단골 {best['friends']}회 · "
              f"노점 주문 {best['ordersServed']}건 {best['stallCoins']:.0f}코인 · 주문별 탭",
              *(o["taps"] for o in best["orders"]))
    if "picnicRolls" in best:
        combinations = Counter((r["picnicRolls"], r["cloudPacks"]) for r in ok)
        for rolls, cloud in sorted(combinations):
            group = [r for r in ok if (r["picnicRolls"], r["cloudPacks"]) == (rolls, cloud)]
            print(f"  첫 상자 식빵 {group[0]['firstCount'] - rolls}개·크루아상 {rolls}개 · "
                  f"{'구름' if cloud else '내가'} 포장 {len(group)}판 · 포장 {group[0]['picnicPackTaps']}탭 · "
                  f"첫 배송 {group[0]['firstPay']:.0f}코인 · "
                  f"⑤~⑥ 활동 중앙값 {median(sum(s['active'] for s in r['stages'][4:6]) for r in group):.2f}초")
        if len(rows) == 20 and sorted(combinations.values()) != [5] * 4:
            print("  메뉴·포장 담당 네 조합 5판씩 검증 미달")
            return False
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
              "중단·검증오류": verify(row, before) or "", "완료단계": row["stage"], "기억": row["answers"],
              "가루": row["flour"], "배송": "위탁" if row["delegated"] else "직접", "반죽해법": 2 if row["fix"] else 1}
    for key in ("gameSeconds", "active", "walk", "input", "taps", "wait", "travelWait", "standby", "story", "excluded"):
        result[key] = row.get(key)
    for key in ("gameSeconds", "active", "wait"):
        slow = max(row["stages"], key=lambda s: s[key], default={})
        result[key + " 최장장면"] = slow.get("stage")
        result[key + " 최장초"] = slow.get(key)
        if before:
            result[key + " 이전"] = before[key]
            result[key + " 증감"] = round(row[key] - before[key], 2)
    result["제분소 활동"] = row["mill"]["active"]
    for key, label in (("active", "활동"), ("walk", "이동"), ("input", "입력")):
        result["제분소 전체 " + label] = row.get("millTotal", {}).get(key)
    result["지름길 귀환"] = sum(e["shortcut"] for e in row.get("millExits", []))
    for key, value in row.get("market", {}).items():
        result["장터 " + key] = value
    jobs = {j["id"]: j for j in row["work"]}
    for name in (*STATIONS, *FIELD):
        job = jobs.get(name, {})
        result[name + " 탭"] = job.get("taps", 1 if job else None)
        result[name + " 활동"] = job.get("active")
        if name in FIELD:
            result[name + " 이동"] = job.get("walk")
            result[name + " 입력"] = job.get("input")
            result[name + " 대기"] = job.get("wait")
    result["밀밭 통로 통과"] = row.get("crossedFieldPath")
    result["밀밭 진입"] = row.get("enteredField")
    result["세 작업 탭"] = row.get("fieldTaps")
    result["맞춤빵 완성 단계"] = row.get("finishStep")
    result["남은 흰밀 가루"] = row.get("whiteLeft")
    result["남은 붉은밀 가루"] = row.get("redLeft")
    for label, key in (("활동", "active"), ("대기", "wait")):
        current = sum(s[key] for s in row["stages"] if 4 <= s["stage"] <= 6)
        result["④~⑥ " + label] = round(current, 2)
        if before:
            prior = sum(s[key] for s in before["stages"][3:6])
            result["④~⑥ " + label + " 이전"] = round(prior, 2)
            result["④~⑥ " + label + " 증감"] = round(current - prior, 2)
    for group in ("outing", "first"):
        work = [j for j in row["work"] if j["group"] == group]
        result[group + " 탭"] = sum(j.get("taps", 1) for j in work)
        result[group + " 활동"] = round(sum(j["active"] for j in work), 2)
    result["첫 상자 크루아상"] = row.get("picnicRolls")
    result["포장 담당"] = ("구름" if row["cloudPacks"] else "나") if "cloudPacks" in row else None
    result["첫 상자 포장 탭"] = row.get("picnicPackTaps")
    result["역할 선택 뒤 매장 결제"] = row.get("picnicSales")
    result["첫 배송 전 식빵 굽기"] = row.get("picnicLoafBatches")
    result["첫 배송 전 크루아상 굽기"] = row.get("picnicRollBatches")
    result["첫 배송 수량"] = row.get("firstCount")
    result["첫 배송 대금"] = row.get("firstPay")
    orders = row.get("orders", [])
    for i in range(2 * len(TRADERS)):
        result[f"노점 주문 {i + 1} 탭"] = orders[i]["taps"] if i < len(orders) else None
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
    result["매장 매출"] = row["sales"]
    result["급여"] = row["wages"]
    result["납품 수량"] = row["shipped"]
    result["납품 대금"] = row["shipping"]
    result["단골 결제"] = row["friends"]
    result["노점 주문 건수"] = row.get("ordersServed", 0)
    result["노점 주문 대금"] = row.get("stallCoins", 0)
    result["잔액"] = row["coins"]
    if before:
        result["탭 증감"] = row["taps"] - before["taps"]
        result["잔액 증감"] = row["coins"] - before["coins"]
        result["납품 대금 증감"] = row["shipping"] - before["shipping"]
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
        old = {}
        if args.before:
            baseline = json.loads(args.before[index].read_text(encoding="utf-8-sig"))["chapter"]
            old = {(r["mode"], r["seed"]): r for r in baseline}
            # v1.53에는 메뉴와 포장 담당이 없다. 기준판에 기록된 선택은 전부 일치해야 한다.
            if len(old) != len(baseline) or pairs.keys() != old.keys() or any(
                    not old[k]["plan"].items() <= plan.items() for k, plan in pairs.items()):
                raise ValueError("이전과 현재 측정의 씨앗 또는 선택이 다릅니다.")
        for row in rows:
            before = old.get((row["mode"], row["seed"]))
            if before and before["tapSeconds"] != row["tapSeconds"]:
                raise ValueError("이전과 현재 측정의 입력 간격이 다릅니다.")
            if args.csv:
                export.append(seed_row(row, before))
        for mode in ("직접", "자동화"):
            route = [r for r in rows if r["mode"] == mode]
            if not route or any(pairs.get(("직접", r["seed"])) != pairs.get(("자동화", r["seed"])) for r in route):
                raise ValueError("같은 씨앗의 두 경로에 선택이 다르거나 한쪽이 빠졌습니다.")
            print(f"{path} · {mode} · 입력 {route[0]['tapSeconds']}초")
            passed &= report(route, old)
    if args.csv:
        with args.csv.open("w", encoding="utf-8-sig", newline="") as output:
            writer = csv.DictWriter(output, fieldnames=list(export[0]))
            writer.writeheader()
            writer.writerows(export)
        print(f"시드별 {len(export)}판 · {args.csv}")
    return 0 if passed else 1


if __name__ == "__main__":
    sys.exit(main())
