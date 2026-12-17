#!/usr/bin/env python3
"""마딱 전수 카드 스윕 드라이버.

웨이브(카드 코드 앞 2자리)별로 card_sweep.dll 을 따로 실행한다.
한 웨이브가 타임아웃으로 멈추면 current.txt 에 적힌 카드를 timeout 고장으로
기록하고 그 카드를 건너뛰어 같은 웨이브를 다시 실행한다(무한 루프 카드 격리).

사용법:
  python3 tools/card_sweep/run_sweep.py [--out DIR] [--waves 01,04] [--timeout 180] [--fresh]
기본 출력: ~/workspace/proactivity/card-sweep-20261217
결과: wave-XX.jsonl / wave-XX.md / SUMMARY.md / summary.json
"""
import argparse, collections, json, os, re, subprocess, sys, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
DLL = os.path.join(ROOT, "tools/card_sweep/bin/Release/net8.0/card_sweep.dll")
DOTNET = os.path.expanduser("~/workspace/.dotnet/dotnet")
if not os.path.exists(DOTNET):
    DOTNET = "dotnet"
CARDS_JSON = os.path.join(ROOT, "MarvelChampionsPC.Engine/Data/cards.json")


def load_cards():
    with open(CARDS_JSON, encoding="utf-8") as f:
        return json.load(f)["cards"]


def strip_tags(s):
    return re.sub(r"<[^>]+>", "", s or "").replace("\n", " ").strip()


def wave_targets(cards, wave):
    out = []
    for code, v in cards.items():
        if not code.startswith(wave):
            continue
        if v["type"] in ("Hero", "AlterEgo", "Villain", "MainScheme"):
            continue
        out.append(code)
    return sorted(out)


def read_jsonl(path):
    rows = []
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if line:
                    rows.append(json.loads(line))
    return rows


def run_wave(wave, out_dir, timeout, cards):
    jsonl = os.path.join(out_dir, f"wave-{wave}.jsonl")
    targets = wave_targets(cards, wave)
    if not targets:
        return []
    while True:
        done = {r["code"] for r in read_jsonl(jsonl)}
        remaining = [c for c in targets if c not in done]
        if not remaining:
            break
        skip_file = os.path.join(out_dir, f".skip-{wave}.txt")
        with open(skip_file, "w", encoding="utf-8") as f:
            f.write("\n".join(sorted(done)))
        cmd = [DOTNET, DLL, "--wave", wave, "--out", out_dir, "--skip-file", skip_file]
        print(f"[{wave}] 실행: 남은 {len(remaining)}장", flush=True)
        try:
            subprocess.run(cmd, timeout=timeout, cwd=ROOT,
                           stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
        except subprocess.TimeoutExpired:
            marker = ""
            mp = os.path.join(out_dir, "current.txt")
            if os.path.exists(mp):
                marker = open(mp, encoding="utf-8").read().strip()
            code = marker.split()[0] if marker else (remaining[0] if remaining else "?")
            v = cards.get(code, {})
            rec = {
                "code": code, "ko": v.get("ko", ""), "en": v.get("en", ""),
                "kind": v.get("type", ""), "faction": v.get("faction", ""),
                "wave": wave, "group": "encounter" if v.get("faction") == "encounter" else "player",
                "verdict": "fault", "reason": f"타임아웃 {timeout}초(무한 루프 의심)",
                "faults": ["timeout"], "text": strip_tags(v.get("text", "")), "attempts": [],
            }
            with open(jsonl, "a", encoding="utf-8") as f:
                f.write(json.dumps(rec, ensure_ascii=False) + "\n")
            print(f"[{wave}] 타임아웃: {code} {rec['ko']} — 기록하고 건너뜀", flush=True)
            continue
        # 정상 종료했는데 남은 카드가 있으면(예: 프로세스 크래시) 한 번 더 시도하되,
        # 진전이 없으면 멈춘다.
        done2 = {r["code"] for r in read_jsonl(jsonl)}
        if len(done2) == len(done):
            print(f"[{wave}] 진전 없이 종료 — 남은 {len(targets)-len(done2)}장 중단", flush=True)
            break
    return read_jsonl(jsonl)


def fault_pattern(f):
    return f.split(":")[0]


def md_escape(s):
    return (s or "").replace("|", "\\|").replace("\n", " ")


def wave_md(wave, rows):
    lines = [f"# 카드 스윕 wave-{wave} (코드 앞자리 {wave})", ""]
    cnt = collections.Counter(r["verdict"] for r in rows)
    lines.append(f"검사 {len(rows)}장: " + ", ".join(f"{k} {v}" for k, v in sorted(cnt.items())))
    lines.append("")
    for verdict, title in [("fault", "고장"), ("suspect", "의심(제안 누락/이유 없는 실패)"),
                           ("expected_block", "정상 불가(조건 미충족)"),
                           ("timing_uncovered", "타이밍 미확인(특수 타이밍)"),
                           ("review", "검토(보이는 효과 없음)")]:
        sel = [r for r in rows if r["verdict"] == verdict]
        if not sel:
            continue
        lines.append(f"## {title} {len(sel)}장")
        lines.append("")
        lines.append("| 코드 | 이름 | 종류 | 성향 | 증상/사유 |")
        lines.append("|---|---|---|---|---|")
        for r in sel:
            lines.append(f"| {r['code']} | {md_escape(r['ko'])} | {r['kind']} | {r['faction']} | "
                         f"{md_escape(', '.join(r.get('faults', [])))} {md_escape(r.get('reason',''))} |")
        lines.append("")
    return "\n".join(lines)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.expanduser("~/workspace/proactivity/card-sweep-20261217"))
    ap.add_argument("--waves", default="")
    ap.add_argument("--timeout", type=int, default=180)
    ap.add_argument("--fresh", action="store_true", help="기존 결과 삭제 후 처음부터")
    args = ap.parse_args()
    os.makedirs(args.out, exist_ok=True)
    cards = load_cards()
    waves = args.waves.split(",") if args.waves else [f"{i:02d}" for i in range(1, 65)]
    waves = [w.strip() for w in waves if w.strip()]

    if args.fresh:
        for w in waves:
            p = os.path.join(args.out, f"wave-{w}.jsonl")
            if os.path.exists(p):
                os.remove(p)

    all_rows = []
    per_wave = {}
    t0 = time.time()
    for w in waves:
        rows = run_wave(w, args.out, args.timeout, cards)
        if not rows:
            continue
        per_wave[w] = rows
        all_rows.extend(rows)
        with open(os.path.join(args.out, f"wave-{w}.md"), "w", encoding="utf-8") as f:
            f.write(wave_md(w, rows))
        cnt = collections.Counter(r["verdict"] for r in rows)
        print(f"[{w}] {len(rows)}장 " + dict(cnt).__repr__(), flush=True)

    # 전체 요약 (이번 실행 웨이브 기준이 아니라 출력 폴더의 모든 jsonl 기준)
    if True:
        all_rows = []
        per_wave = {}
        for fn in sorted(os.listdir(args.out)):
            m = re.match(r"wave-(\d\d)\.jsonl$", fn)
            if m:
                rows = read_jsonl(os.path.join(args.out, fn))
                per_wave[m.group(1)] = rows
                all_rows.extend(rows)

    cnt = collections.Counter(r["verdict"] for r in all_rows)
    patterns = collections.Counter()
    for r in all_rows:
        for f in r.get("faults", []):
            patterns[fault_pattern(f)] += 1
    summary = {
        "total": len(all_rows),
        "verdicts": dict(cnt),
        "fault_patterns": dict(patterns),
        "per_wave": {w: {"total": len(rows),
                         "verdicts": dict(collections.Counter(r["verdict"] for r in rows))}
                     for w, rows in sorted(per_wave.items())},
        "elapsed_sec": round(time.time() - t0, 1),
    }
    with open(os.path.join(args.out, "summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)

    lines = ["# 마딱 전수 카드 스윕 요약", "",
             f"검사 {len(all_rows)}장 (플레이어 "
             f"{sum(1 for r in all_rows if r['group']=='player')} / 조우 "
             f"{sum(1 for r in all_rows if r['group']=='encounter')})",
             "", "## 판정 분포", ""]
    for k, v in sorted(cnt.items()):
        lines.append(f"- {k}: {v}")
    lines += ["", "## 고장 패턴", ""]
    for k, v in patterns.most_common():
        lines.append(f"- {k}: {v}")
    lines += ["", "## 웨이브별", "", "| 웨이브 | 검사 | ok | fault | suspect | expected_block | timing_uncovered | review |",
              "|---|---|---|---|---|---|---|---|"]
    for w, rows in sorted(per_wave.items()):
        c = collections.Counter(r["verdict"] for r in rows)
        lines.append(f"| {w} | {len(rows)} | {c.get('ok',0)} | {c.get('fault',0)} | {c.get('suspect',0)} "
                     f"| {c.get('expected_block',0)} | {c.get('timing_uncovered',0)} | {c.get('review',0)} |")
    for verdict, title in [("fault", "고장 카드"), ("suspect", "의심 카드")]:
        sel = [r for r in all_rows if r["verdict"] == verdict]
        lines += ["", f"## {title} {len(sel)}장", "",
                  "| 코드 | 이름 | 종류 | 성향 | 증상 |", "|---|---|---|---|---|"]
        for r in sel:
            lines.append(f"| {r['code']} | {md_escape(r['ko'])} | {r['kind']} | {r['faction']} | "
                         f"{md_escape(', '.join(r.get('faults', [])))} — {md_escape(r.get('reason',''))} |")
    with open(os.path.join(args.out, "SUMMARY.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print(f"완료: {len(all_rows)}장, {dict(cnt)}, 패턴 {dict(patterns)}")
    print(f"결과 폴더: {args.out}")


if __name__ == "__main__":
    main()
