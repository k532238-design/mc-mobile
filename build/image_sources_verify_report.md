# 카드 이미지 소스 검증 리포트

- 실행: 2026-12-23 12:35:06 (소요 155초)
- 입력: `MarvelChampionsPC.Engine/Data/cards.json`, `MarvelChampionsPC.Engine/Data/card_image_sources.json`
- 방법: 고유 URL 전수 HEAD (불가 시 Range GET), MarvelCDB 동시 8 / HoH 동시 2, 429 백오프 최대 4회 재시도, quincarter ZIP 1회 다운로드해 엔트리 확인

## 결과 요약

| 항목 | 수 |
|---|---:|
| 전체 카드 | 4644 |
| 소스: marvelcdb | 3907 |
| 소스: hoh | 358 |
| 소스: duplicate | 369 |
| 소스: quincarter | 10 |
| 미배정 | 0 |
| 매핑표에만 있는 코드 | 0 |
| duplicate 체인 오류 | 0 |
| 검사한 고유 URL | 4264 |
| URL 통과 | 4264 |
| URL 실패 | 0 |
| quincarter 카드 | 10 |
| **카드 기준 통과** | **4644** |
| **카드 기준 실패** | **0** |

## quincarter ZIP

- `https://github.com/quincarter/marvel-champions-content/releases/download/card-art-fne-6697cf521a7c/card-art-fne.zip` — HTTP 200, 40058910 bytes, 엔트리 537개

## 실패 목록

없음 — 미배정·404·깨진 링크 0장.
