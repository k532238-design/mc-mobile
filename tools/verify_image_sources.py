# -*- coding: utf-8 -*-
"""카드 이미지 소스 매핑표 전수 검증.

cards.json 4,644장 전체 코드와 카드 뒷면 2종(back_player/back_encounter),
수동 추가 1종(drone, 합계 4,647)이 card_image_sources.json 에 소스를 갖고, 그 소스가 실제로
살아 있는지 PC/CI 에서 확인한다(폰/PC 재설치 테스트 방지).

검사 항목
  1. 미배정 코드 0장 (cards.json 에 있는데 매핑표에 없는 코드, 그 반대도)
  2. duplicate 체인이 순환/누락 없이 실제 소스로 풀리는지
  3. marvelcdb/hoh URL 전수 HEAD (불가 시 Range: bytes=0-63 GET)
     - 200/206 + Content-Type image/* 확인
     - 같은 URL 은 한 번만 검사하고 결과는 그 URL 을 쓰는 모든 코드에 적용
     - 동시성: MarvelCDB 8, Hall of Heroes 2 (429 회피)
     - 429 는 백오프 후 최대 4회 재시도, 5xx/네트워크 오류는 최대 2회
  4. quincarter ZIP 을 1회 받아 엔트리 존재 확인 (Content-Length 도 기록)

출력: build/image_sources_verify_report.md
종료 코드: 실패/미배정 0장이면 0, 아니면 1.

사용: python3 tools/verify_image_sources.py [--codes 01001a,63028]
      (--codes 는 부분 점검용. 리포트가 부분 결과로 덮어써지니 주의)
"""
import io
import json
import os
import sys
import threading
import time
import zipfile
from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor
from urllib.parse import urlparse

import requests

BASE = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
CARDS_JSON = os.path.join(BASE, "MarvelChampionsPC.Engine", "Data", "cards.json")
SOURCES_JSON = os.path.join(BASE, "MarvelChampionsPC.Engine", "Data",
                            "card_image_sources.json")
REPORT = os.path.join(BASE, "build", "image_sources_verify_report.md")
UA = {"User-Agent": "Mozilla/5.0 (MarvelChampionsPC image-source verifier; personal use)"}
# cards.json 밖 수동 항목 — 공용 카드 뒷면 2종(정리1D, HoH 갤러리).
# 매핑표에만 있는 코드로 실패 처리하지 않고 검증 대상에 포함한다.
BACK_CODES = ("back_player", "back_encounter")
# cards.json 밖 수동 추가 이미지 — 울트론 드론(런타임 전용 코드 "drone", 2027-01-01).
EXTRA_CODES = ("drone",)
HOST_CONCURRENCY = {"marvelcdb.com": 8, "hallofheroeslcg.com": 2}
DEFAULT_CONCURRENCY = 4

_local = threading.local()
_semaphores = {}
_sem_lock = threading.Lock()


def _sess():
    if not hasattr(_local, "s"):
        _local.s = requests.Session()
        _local.s.headers.update(UA)
    return _local.s


def _semaphore(host):
    with _sem_lock:
        if host not in _semaphores:
            _semaphores[host] = threading.Semaphore(
                HOST_CONCURRENCY.get(host, DEFAULT_CONCURRENCY))
        return _semaphores[host]


def check_url(url):
    """(ok, detail) — HEAD 우선, 불가하면 Range GET."""
    host = urlparse(url).netloc
    with _semaphore(host):
        last = "no attempt"
        retries_429 = 0
        retries_err = 0
        while True:
            try:
                r = _sess().head(url, timeout=30, allow_redirects=True)
                status = r.status_code
                ctype = r.headers.get("content-type", "")
                if status == 429:
                    if retries_429 >= 4:
                        return False, "429 (재시도 4회 소진)"
                    retries_429 += 1
                    wait = 10 * retries_429
                    retry_after = r.headers.get("retry-after", "")
                    if retry_after.isdigit():
                        wait = max(wait, int(retry_after))
                    time.sleep(wait)
                    continue
                if status in (405, 501) or (status == 200 and
                                            not ctype.startswith("image/")):
                    # HEAD 불가/부정확 — Range GET 으로 재확인
                    g = _sess().get(url, timeout=30, allow_redirects=True,
                                    headers={"Range": "bytes=0-63"})
                    gtype = g.headers.get("content-type", "")
                    if g.status_code in (200, 206) and gtype.startswith("image/"):
                        return True, "range-get %d %s" % (g.status_code, gtype)
                    return False, "head %d %s / range-get %d %s" % (
                        status, ctype, g.status_code, gtype)
                if status == 200 and ctype.startswith("image/"):
                    return True, "head 200 %s" % ctype
                if status >= 500 and retries_err < 2:
                    retries_err += 1
                    time.sleep(3 * retries_err)
                    continue
                return False, "head %d %s" % (status, ctype or "-")
            except Exception as e:
                last = "err %s" % type(e).__name__
                if retries_err >= 2:
                    return False, last
                retries_err += 1
                time.sleep(3 * retries_err)


def resolve(code, mapping):
    """duplicate 체인을 따라 최종 항목 반환. (entry, error)"""
    seen = []
    cur = code
    while True:
        entry = mapping.get(cur)
        if entry is None:
            return None, "매핑 없음: %s" % cur
        if entry.get("source") != "duplicate":
            return entry, None
        target = entry.get("duplicate_of")
        if target in seen or target == cur:
            return None, "duplicate 순환: %s" % " -> ".join(seen + [cur, str(target)])
        seen.append(cur)
        cur = target


def main():
    t0 = time.time()
    only = None
    if "--codes" in sys.argv:
        only = sys.argv[sys.argv.index("--codes") + 1].split(",")

    cards = json.load(open(CARDS_JSON, encoding="utf-8"))["cards"]
    doc = json.load(open(SOURCES_JSON, encoding="utf-8"))
    mapping = doc["cards"]
    card_codes = sorted(cards)
    codes = card_codes + list(BACK_CODES) + list(EXTRA_CODES)   # 검증 대상 = 카드 + 뒷면 2종 + 드론
    if only:
        codes = [c for c in codes if c in set(only)]

    unassigned = [c for c in codes if c not in mapping]
    extra = sorted(set(mapping) - set(cards) - set(BACK_CODES) - set(EXTRA_CODES)) if not only else []
    dist = Counter(mapping[c]["source"] for c in codes if c in mapping)

    # 코드 → 최종 소스, URL → 코드 목록
    url_codes = defaultdict(list)
    quincarter = {}   # code -> entry
    resolve_errors = []
    for code in codes:
        if code not in mapping:
            continue
        entry, err = resolve(code, mapping)
        if err:
            resolve_errors.append((code, err))
        elif entry["source"] == "quincarter":
            quincarter[code] = entry
        elif entry.get("url"):
            url_codes[entry["url"]].append(code)
        else:
            resolve_errors.append((code, "url 없음: %r" % entry))

    urls = sorted(url_codes)
    print("대상 %d장 · 소스 분포 %s" % (len(codes), dict(dist)), flush=True)
    print("검사할 고유 URL %d개 (CDB 동시 %d, HoH 동시 %d)" % (
        len(urls), HOST_CONCURRENCY["marvelcdb.com"],
        HOST_CONCURRENCY["hallofheroeslcg.com"]), flush=True)

    results = {}
    done = [0]
    lock = threading.Lock()

    def work(url):
        ok, detail = check_url(url)
        with lock:
            done[0] += 1
            if done[0] % 500 == 0 or done[0] == len(urls):
                print("  %d/%d (%.0f초)" % (done[0], len(urls), time.time() - t0),
                      flush=True)
        return url, ok, detail

    with ThreadPoolExecutor(max_workers=12) as ex:
        for url, ok, detail in ex.map(work, urls):
            results[url] = (ok, detail)

    failed_urls = {u: d for u, (ok, d) in results.items() if not ok}
    failed_codes = []
    for url, detail in sorted(failed_urls.items()):
        for code in sorted(url_codes[url]):
            failed_codes.append((code, url, detail))

    # quincarter ZIP 엔트리 확인 (ZIP URL 별 1회 다운로드)
    quin_results = []
    quin_failed = []
    by_zip = defaultdict(list)
    for code, entry in quincarter.items():
        by_zip[entry["zip_url"]].append((code, entry["entry"]))
    for zip_url, items in by_zip.items():
        try:
            r = requests.get(zip_url, headers=UA, timeout=180)
            size = len(r.content)
            names = set(zipfile.ZipFile(io.BytesIO(r.content)).namelist()) \
                if r.status_code == 200 else set()
            quin_results.append((zip_url, r.status_code, size, len(names)))
            for code, entry_name in sorted(items):
                if entry_name not in names:
                    quin_failed.append((code, zip_url, "엔트리 없음: " + entry_name))
        except Exception as e:
            quin_results.append((zip_url, "err", 0, 0))
            for code, entry_name in sorted(items):
                quin_failed.append((code, zip_url, "ZIP 확인 실패: %s" % e))

    elapsed = time.time() - t0
    ok_url_count = len(urls) - len(failed_urls)
    pass_codes = len(codes) - len(unassigned) - len(resolve_errors) \
        - len(failed_codes) - len(quin_failed)
    total_fail = len(unassigned) + len(extra) + len(resolve_errors) \
        + len(failed_codes) + len(quin_failed)

    lines = []
    lines.append("# 카드 이미지 소스 검증 리포트")
    lines.append("")
    lines.append("- 실행: %s (소요 %.0f초)%s" % (
        time.strftime("%Y-%m-%d %H:%M:%S"), elapsed,
        " — **부분 점검 (--codes)**" if only else ""))
    lines.append("- 입력: `MarvelChampionsPC.Engine/Data/cards.json`, "
                 "`MarvelChampionsPC.Engine/Data/card_image_sources.json`")
    lines.append("- 방법: 고유 URL 전수 HEAD (불가 시 Range GET), "
                 "MarvelCDB 동시 %d / HoH 동시 %d, 429 백오프 최대 4회 재시도, "
                 "quincarter ZIP 1회 다운로드해 엔트리 확인" % (
                     HOST_CONCURRENCY["marvelcdb.com"],
                     HOST_CONCURRENCY["hallofheroeslcg.com"]))
    lines.append("")
    lines.append("## 결과 요약")
    lines.append("")
    lines.append("| 항목 | 수 |")
    lines.append("|---|---:|")
    lines.append("| 전체 카드 | %d |" % len(card_codes))
    lines.append("| 카드 뒷면 | %d |" % len(BACK_CODES))
    lines.append("| 수동 추가(드론) | %d |" % len(EXTRA_CODES))
    lines.append("| 검증 대상 합계 | %d |" % (
        len(codes) if only else len(card_codes) + len(BACK_CODES) + len(EXTRA_CODES)))
    for src in ("marvelcdb", "hoh", "duplicate", "quincarter"):
        if dist.get(src):
            lines.append("| 소스: %s | %d |" % (src, dist[src]))
    lines.append("| 미배정 | %d |" % len(unassigned))
    lines.append("| 매핑표에만 있는 코드 | %d |" % len(extra))
    lines.append("| duplicate 체인 오류 | %d |" % len(resolve_errors))
    lines.append("| 검사한 고유 URL | %d |" % len(urls))
    lines.append("| URL 통과 | %d |" % ok_url_count)
    lines.append("| URL 실패 | %d |" % len(failed_urls))
    lines.append("| quincarter 카드 | %d |" % len(quincarter))
    lines.append("| **카드 기준 통과** | **%d** |" % pass_codes)
    lines.append("| **카드 기준 실패** | **%d** |" % (len(codes) - pass_codes))
    lines.append("")
    if quin_results:
        lines.append("## quincarter ZIP")
        lines.append("")
        for zip_url, status, size, n in quin_results:
            lines.append("- `%s` — HTTP %s, %d bytes, 엔트리 %d개" %
                         (zip_url, status, size, n))
        lines.append("")
    lines.append("## 실패 목록")
    lines.append("")
    if total_fail == 0:
        lines.append("없음 — 미배정·404·깨진 링크 0장.")
    else:
        if unassigned:
            lines.append("### 미배정 (%d장)" % len(unassigned))
            lines.append("")
            for code in unassigned:
                lines.append("- `%s` %s" % (code, cards[code]["en"] if code in cards else "카드 뒷면"))
            lines.append("")
        if extra:
            lines.append("### 매핑표에만 있는 코드 (%d장)" % len(extra))
            lines.append("")
            for code in extra:
                lines.append("- `%s`" % code)
            lines.append("")
        if resolve_errors:
            lines.append("### duplicate 체인 오류 (%d장)" % len(resolve_errors))
            lines.append("")
            for code, err in resolve_errors:
                lines.append("- `%s` — %s" % (code, err))
            lines.append("")
        if failed_codes:
            lines.append("### URL 실패 (%d장, 고유 URL %d개)" %
                         (len(failed_codes), len(failed_urls)))
            lines.append("")
            lines.append("| 코드 | 카드 | URL | 결과 |")
            lines.append("|---|---|---|---|")
            for code, url, detail in failed_codes:
                lines.append("| `%s` | %s | %s | %s |" %
                             (code, cards[code]["en"] if code in cards else "카드 뒷면", url, detail))
            lines.append("")
        if quin_failed:
            lines.append("### quincarter 실패 (%d장)" % len(quin_failed))
            lines.append("")
            for code, zip_url, detail in quin_failed:
                lines.append("- `%s` — %s (%s)" % (code, detail, zip_url))
            lines.append("")
    os.makedirs(os.path.dirname(REPORT), exist_ok=True)
    open(REPORT, "w", encoding="utf-8").write("\n".join(lines) + "\n")

    print("통과 %d장 · 실패 %d장 (미배정 %d, URL 실패 코드 %d, quincarter 실패 %d) "
          "· %.0f초" % (pass_codes, len(codes) - pass_codes, len(unassigned),
                        len(failed_codes), len(quin_failed), elapsed))
    print("리포트: %s" % REPORT)
    return 0 if total_fail == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
