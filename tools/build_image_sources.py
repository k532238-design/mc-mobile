# -*- coding: utf-8 -*-
"""카드 이미지 소스 매핑표(card_image_sources.json) 생성.

cards.json 4,644장 전체 코드와 카드 뒷면 2종·울트론 드론 1종(합계 4,647)에 이미지 소스를 배정한다. 앱에는 이미지 파일을
넣지 않고 이 매핑표만 EmbeddedResource 로 포함하며, 로더가 코드 → URL 을
풀어 기기 캐시에 내려받는 구조를 전제로 한다.

배정 우선순위
  0. FACE_OVERRIDES — MarvelCDB imagesrc 가 반대 면을 가리키는 양면 카드의
     면 교정(아래 주석 참고). 눈으로 확인한 것만 넣는다.
  1. duplicate — MarvelCDB API duplicate_of_code(재판/중복). 원본 코드의
     소스를 재사용한다. duplicate 체인은 로더/검증기가 끝까지 따라간다.
  2. marvelcdb — API imagesrc. 없으면 번들 패턴
     https://marvelcdb.com/bundles/cards/{code}.png → .jpg 를 HEAD 로
     실존 확인한 경우에만 배정한다(조우 카드 상당수는 imagesrc 가 없어도
     .jpg 번들이 존재한다).
  3. hoh 확정 21장 — 지시서 1-3 shadowland-gameplay 직결 URL.
  4. quincarter 10장 — 지시서 1-4. ZIP 엔트리명을 함께 기록한다.
  5. hoh 코드명 — Hall of Heroes 팩 페이지 갤러리에서 파일명/제목이 카드
     코드와 일치하는 이미지.
  6. hoh 갤러리 수동 식별 — 파일명이 코드가 아닌 갤러리(e1~e21, 1~18 등)를
     컨택트 시트로 눈으로 확인해 코드에 배정한 것(MANUAL_HOH).
  7. duplicate(수동) — 같은 영문명·타입·본문인 기존 코드로 배정
     (MANUAL_DUPLICATE). 본문 일치는 스크립트가 assert 한다.
  8. 카드 뒷면 2종(back_player/back_encounter) — cards.json 카드가 아니라
     공용 뒷면 그림이라 수동 항목(CARD_BACKS)으로 같은 표에 넣는다.
     키는 옛 번들 파일명과 같아 PC CardView·모바일 cardSrc 가 그대로 쓴다.
  9. 수동 추가 이미지(EXTRA_IMAGES) — 울트론 드론(런타임 전용 코드 "drone").
     cards.json 밖 항목이라 8번과 같이 수동으로 넣는다.

API 는 https://marvelcdb.com/api/public/cards/?encounter=1 을 쓴다.
encounter=1 이 없으면 플레이어 카드만 오지만, 붙이면 조우 카드까지
전부(duplicate_of_code·imagesrc 포함) 온다.

캐시: build/image_sources_cache/ 아래 API JSON 과 HoH 페이지 HTML 을
캐시한다. --refresh 를 주면 다시 받는다. 네트워크 예의: HoH 순차 요청 +
간격, MarvelCDB 번들 프로브 동시 8, 429 백오프.

사용: python3 tools/build_image_sources.py [--refresh]
출력: MarvelChampionsPC.Engine/Data/card_image_sources.json
검증: python3 tools/verify_image_sources.py
"""
import html as htmlmod
import json
import os
import re
import sys
import threading
import time
from concurrent.futures import ThreadPoolExecutor

import requests

BASE = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
CARDS_JSON = os.path.join(BASE, "MarvelChampionsPC.Engine", "Data", "cards.json")
OUT = os.path.join(BASE, "MarvelChampionsPC.Engine", "Data", "card_image_sources.json")
CACHE = os.path.join(BASE, "build", "image_sources_cache")
UA = {"User-Agent": "Mozilla/5.0 (MarvelChampionsPC image-source builder; personal use)"}
CDB_API = "https://marvelcdb.com/api/public/cards/?encounter=1"
CDB_BUNDLE = "https://marvelcdb.com/bundles/cards/{code}.{ext}"
QUINCARTER_ZIP = ("https://github.com/quincarter/marvel-champions-content/releases/"
                  "download/card-art-fne-6697cf521a7c/card-art-fne.zip")

# 지시서 1-3 확정 21장 (2026-12-23 실물 확인)
HOH_CONFIRMED = {
    "63010": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-14-44-screenshot.png",
    "63011": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-15-12-screenshot.png",
    "63014": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-15-22-screenshot.png",
    "63021": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-15-59-screenshot.png",
    "63022": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-16-32-screenshot.png",
    "63034": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-17-27-screenshot.png",
    "63035": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-18-10-screenshot.png",
    "63036": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-18-32-screenshot.png",
    "63037": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-18-59-screenshot.png",
    "63038": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-19-15-screenshot.png",
    "63039": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-20-13-screenshot.png",
    "64009": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-9-46-screenshot.png",
    "64011": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-9-54-screenshot.png",
    "64014": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-10-16-screenshot.png",
    "64021": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-11-38-screenshot.png",
    "64023": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-12-15-screenshot.png",
    "64025": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-12-32-screenshot.png",
    "64030": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-12-55-screenshot.png",
    "64031": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-13-27-screenshot.png",
    "64032": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-13-51-screenshot.png",
    "64033": "https://hallofheroeslcg.com/wp-content/uploads/2026/09/marvel-champions_-the-card-game-shadowland-gameplay-20-36-screenshot.png",
}

# 지시서 1-4 quincarter 전용 10장. ZIP 안 엔트리는 "{code}.png" 평면 구조
# (2026-12-23 ZIP 전체 목록으로 확인, 537 엔트리).
QUINCARTER_CODES = ["63028", "63029", "63030", "63031", "63032", "63033",
                    "64026", "64027", "64028", "64029"]

# HoH 갤러리 수동 식별 (2026-12-23 컨택트 시트로 카드 제목 확인).
# Elektra e-갤러리 / Iron Fist 숫자 갤러리 / 구웨이브 양면 카드 뒷면 등.
MANUAL_HOH = {
    # Elektra (elektra-natchios 페이지 E-갤러리)
    "63002": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e3-1.png",   # Ninja Stars
    "63003": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e4.png",     # Ninja Strike
    "63004": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e5.png",     # Ninja Vanish
    "63005": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e10.png",    # Daredevil
    "63006": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e11.png",    # Acrobatic Prowess
    "63007": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e8.png",     # Killer Blow
    "63008": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e9.png",     # Move Unseen
    "63009": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e6.png",     # Sai Strike
    "63012": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e7.png",     # Elektra's Sai
    "63013": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e13.png",    # History with the Hand
    "63015": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e15.png",    # Shang-Chi
    "63016": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e14.png",    # Black Cat
    "63017": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e18.png",    # Combo Move
    "63018": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e16.png",    # Chain Reaction
    "63019": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e20.png",    # Nerve Strike
    "63020": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e19.png",    # Flow of Battle
    "63023": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/e21.png",    # Hunting Shadows
    # Iron Fist (iron-fist-danny-rand 페이지 숫자 갤러리)
    "64002": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/7.png",      # Deep Breathing
    "64003": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/11-1.png",   # Dragon Punch
    "64004": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/8.png",      # Fists of Fury
    "64005": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/10.png",     # The Way of Things
    "64006": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/9.png",      # Lei Kung
    "64007": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/6.png",      # Book of the Iron Fist
    "64008": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/3.png",      # Channel the Iron Fist
    "64010": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/4.png",      # Feel the Flow
    "64012": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/5.png",      # Redirect Chi
    "64013": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/12.png",     # Helpful Bystander
    "64016": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/14.png",     # Demoralize
    "64018": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/15.png",     # Redirection Mastery
    "64019": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/13.png",     # No Time to Bleed
    "64020": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/16.png",     # Tonfa
    "64022": "https://hallofheroeslcg.com/wp-content/uploads/2026/08/17.png",     # Luke Cage
    # 구웨이브 양면 카드 — CDB 에 한 면만 있어 HoH 갤러리에서 반대 면 식별
    "14001b": "https://hallofheroeslcg.com/wp-content/uploads/2020/12/0a.jpg",    # Pietro Maximoff
    # 주의: 로컬 Assets/Cards의 29002/29003 양면은 29001 복사본이라 로컬과 diff가 크다.
    # 매핑(HoH)이 실물 면과 맞으므로 로컬 기준으로 되돌리지 말 것(2026-12-23 눈으로 확인).
    "29002a": "https://hallofheroeslcg.com/wp-content/uploads/2022/05/i0e.jpg",   # Ironheart VERSION 2
    "29002b": "https://hallofheroeslcg.com/wp-content/uploads/2022/05/i0b.jpg",   # Riri Williams (29002)
    "29003a": "https://hallofheroeslcg.com/wp-content/uploads/2022/05/i0f.jpg",   # Ironheart VERSION 3
    "29003b": "https://hallofheroeslcg.com/wp-content/uploads/2022/05/i0c.jpg",   # Riri Williams (29003)
    "27102a": "https://hallofheroeslcg.com/wp-content/uploads/2022/03/s9a.jpg",   # Light at the End 앞면
    # Synthezoid Smackdown 메인 음모 B면 (A면은 Civil War 재판 duplicate)
    "57005b": "https://hallofheroeslcg.com/wp-content/uploads/2025/08/a7.png",    # Enforce the Law 1B
    "57006b": "https://hallofheroeslcg.com/wp-content/uploads/2025/08/a8.png",    # Mighty Avengers 2B
    "57044b": "https://hallofheroeslcg.com/wp-content/uploads/2026/03/57044.jpg",  # Protect Secret Identities 1B
    "57045b": "https://hallofheroeslcg.com/wp-content/uploads/2026/03/57045-1.jpg",  # Expose Overreach 2B
    # Mad Titan's Shadow 는 조우·빌런 카드(21071~21193) 전부를 아래 MTS_HOH 로 배정한다.
}

# Mad Titan's Shadow 조우·빌런 카드 141장(21071~21193) — MarvelCDB 스캔에 큰 다이아몬드
# 워터마크가 있어 Hall of Heroes 스포일러 갤러리(2021/08)로 전부 교체 (2026-12-24).
# 코드 순서 = 갤러리 파일 순서(중복 매수는 첫 파일 사용), 컨택트 시트로 눈으로 확인.
# 예외 2장: 21162/21163 은 본문이 같아 능력치(SCH 1·ATK 3 = 전사, SCH 3·ATK 1 = 왕)로 구분.
MTS_HOH = {
    # Ebony Maw
    "21071": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e1.jpg",      # 에보니 모 (I)
    "21072": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e2.jpg",      # 에보니 모 (II)
    "21073": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e3.jpg",      # 에보니 모 (III)
    "21074": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e4b.jpg",     # 노웨어 습격 (1B)
    "21074a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e4a.jpg",     # 노웨어 습격 (1A)
    "21075": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e5b.jpg",     # 파워 스톤 (2B)
    "21075a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e5a.jpg",     # 파워 스톤 (2A)
    "21076": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e6.jpg",      # 화염구
    "21077": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e8.jpg",      # 조종
    "21078": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e10.jpg",     # 진정
    "21079": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e12.jpg",     # 파편 폭풍
    "21080": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e14.jpg",     # 타노스의 대리인
    "21081": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e16.jpg",     # 몰입된 무아경
    "21082": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e19.jpg",     # 주문 소거
    "21083": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e20.jpg",     # 속박
    "21084": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e21.jpg",     # 원자로 과부하
    # The Black Order
    "21085": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/b1-1.jpg",    # 블랙 드워프
    "21086": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/b2-1.jpg",    # 슈퍼자이언트
    "21087": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/b3-1.jpg",    # 블랙 오더
    "21088": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/b4-1.jpg",    # 흘려도 될 피
    # Armies of Titan
    "21089": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/a1-2.jpg",    # 블랙 오더 보병
    "21090": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/a3-2.jpg",    # 아웃라이더
    "21091": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/a5-2.jpg",    # 상륙정
    # Tower Defense
    "21092": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t1.jpg",      # 프록시마 미드나이트 (I)
    "21093": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t2.jpg",      # 프록시마 미드나이트 (II)
    "21094": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t3.jpg",      # 프록시마 미드나이트 (III)
    "21095": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t4.jpg",      # 코버스 글레이브 (I)
    "21096": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t5.jpg",      # 코버스 글레이브 (II)
    "21097": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t6.jpg",      # 코버스 글레이브 (III)
    "21098": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t7b.jpg",     # 포위 공격 (1B)
    "21098a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t7a.jpg",     # 포위 공격 (1A)
    "21099": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t8b.jpg",     # 타노스의 군대 (2B)
    "21099a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t8a.jpg",     # 타노스의 군대 (2A)
    "21100": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t9b.jpg",     # 어벤져스 타워 (손상)
    "21100a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t9a.jpg",     # 어벤져스 타워 (요새)
    "21101": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t10.jpg",     # 집중 방어
    "21102": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t11.jpg",     # 블랙 오더 포위병
    "21103": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t15.jpg",     # 프록시마의 창
    "21104": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t16.jpg",     # 코버스의 글레이브
    "21105": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t17.jpg",     # 직접 공격
    "21106": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t19.jpg",     # 프록시마의 힘
    "21107": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t21.jpg",     # 코버스의 교활함
    "21108": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t23.jpg",     # 피로 맺어진 유대
    "21109": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t24.jpg",     # 불의 비
    "21110": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t26.jpg",     # 공격받는 도시
    # Thanos
    "21111": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t1-1.jpg",    # 타노스 (I)
    "21112": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t2-1.jpg",    # 타노스 (II)
    "21113": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t3-1.jpg",    # 타노스 (III)
    "21114": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t4b.jpg",     # 인피니티 스톤 (1B)
    "21114a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t4a.jpg",     # 인피니티 스톤 (1A)
    "21115": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t5b.jpg",     # 균형을 맞춰라 (2B)
    "21115a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t5a.jpg",     # 균형을 맞춰라 (2A)
    "21116": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t6-1.jpg",    # 생크추어리
    "21117": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t7.jpg",      # 타노스의 갑옷
    "21118": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t8.jpg",      # 타노스의 투구
    "21119": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t9.jpg",      # 스톤의 지배자
    "21120": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t11-1.jpg",   # 죽음의 화신
    "21121": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t13-1.jpg",   # 데비안트 증후군
    "21122": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t15-1.jpg",   # "나는 불가피하다"
    "21123": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t17-1.jpg",   # 매드 타이탄
    "21124": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/t19-1.jpg",   # 타이탄의 왕좌
    # Children of Thanos
    "21125": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c1.jpg",      # 코버스 글레이브
    "21126": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c2-1.jpg",    # 프록시마 미드나이트
    "21127": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c3.jpg",      # 에보니 모
    "21128": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c4-1.jpg",    # 공물
    # Infinity Gauntlet
    "21129": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/i1.jpg",      # 인피니티 건틀렛
    "21130": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/i2.jpg",      # 마인드 스톤
    "21131": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/i3.jpg",      # 파워 스톤
    "21132": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/i4.jpg",      # 리얼리티 스톤
    "21133": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/i5.jpg",      # 소울 스톤
    "21134": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/i6.jpg",      # 스페이스 스톤
    "21135": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/i7.jpg",      # 타임 스톤
    # Hela
    "21136a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h1a.jpg",     # 헬라 (A1)
    "21136b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h1b.jpg",     # 헬라 (A2)
    "21137a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h2a.jpg",     # 헬라 (B1)
    "21137b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h2b.jpg",     # 헬라 (B2)
    "21138": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h3b.jpg",     # 오딘의 고통 (1B)
    "21138a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h3a.jpg",     # 오딘의 고통 (1A)
    "21139a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h4a.jpg",     # 오딘 (포로)
    "21139b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h4b.jpg",     # 오딘
    "21140": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h5.jpg",      # 그니파헬리르
    "21141": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h6.jpg",      # 나스트론드 전당
    "21142": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h7.jpg",      # 갈레르브루
    "21143": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h8.jpg",      # 가름
    "21144": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h9.jpg",      # 스커지
    "21145": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h10.jpg",     # 니드호그
    "21146": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h11.jpg",     # 나이트소드
    "21147": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h12.jpg",     # 헬라의 왕관
    "21148": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h13.jpg",     # 헬라의 망토
    "21149": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h14.jpg",     # 헬라의 영역
    "21150": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h16.jpg",     # 헬의 여왕
    "21151": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/h18.jpg",     # 니플헤임의 황야
    # Legions of Hel
    "21152": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l1-1.jpg",    # 드라우그르
    "21153": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l3-1.jpg",    # 전사한 전사
    "21154": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l5-1.jpg",    # 산 자의 자리 없음
    "21155": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l6.jpg",      # 헬의 군단
    # Frost Giants
    "21156": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/f1.jpg",      # 라우페이
    "21157": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/f2.jpg",      # 서리 거인
    "21158": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/f4.jpg",      # 얼어붙음
    "21159": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/f6.jpg",      # 부자연스러운 폭풍
    # Loki
    "21160": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l1.jpg",      # 로키 (I) — 분신
    "21161": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l2.jpg",      # 로키 (I) — 마법사
    "21162": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l3.jpg",      # 로키 (I) — 전사
    "21163": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l4.jpg",      # 로키 (I) — 왕
    "21164": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l5.jpg",      # 로키 (I) — 책략가
    "21165": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l6b.jpg",     # 만세, 로키 왕 (1B)
    "21165a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l6a.jpg",     # 만세, 로키 왕 (1A)
    "21166": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l7.jpg",      # 고대의 겨울 상자
    "21167": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l8.jpg",      # 아스가르드의 전쟁
    "21168": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l9.jpg",      # 미드가르드의 광기
    "21169": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l10.jpg",     # 비프로스트를 열어라
    "21170": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l11.jpg",     # 로키의 지팡이
    "21171": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l12.jpg",     # 로키의 왕관
    "21172": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l13.jpg",     # 로키의 망토
    "21173": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l14.jpg",     # 환영의 대가
    "21174": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l15.jpg",     # 교활한 마법
    "21175": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l17.jpg",     # 무한한 장난
    "21176": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/l19.jpg",     # 책략가
    # Enchantress
    "21177": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e1-1.jpg",    # 인챈트리스
    "21178": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e2-1.jpg",    # 매혹
    "21179": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/e4.jpg",      # 유혹
    # Campaign
    "21180a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c1a.jpg",     # 착륙장 사수
    "21180b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c1b.jpg",     # 코스모
    "21181": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c2.jpg",      # 보안 침해
    "21182a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c3a.jpg",     # 샤와르마 가게를 지켜라
    "21182b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c3b.jpg",     # 블랙 스완
    "21183": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c4.jpg",      # 샤와르마
    "21184a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c8a.jpg",     # 생크추어리 컴퓨터 해킹
    "21184b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c8b.jpg",     # 방어 프로토콜
    "21185": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c9.jpg",      # 시스템 충격
    "21186a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c13a.jpg",    # 노른 스톤 찾기
    "21186b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c13b.jpg",    # 오딘의 갑옷 탈환
    "21187a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c14a.jpg",    # 노른 스톤
    "21187b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c14b.jpg",    # 노른 스톤 (뒷면 형태)
    "21188": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c18.jpg",     # 소환되어 돌아가다
    "21189a": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c19a.jpg",    # 던전을 열어라
    "21189b": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c19b.jpg",    # 요르문간드
    "21190": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c20.jpg",     # 레이디 시프
    "21191": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c21.jpg",     # 판드랄
    "21192": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c22.jpg",     # 호건
    "21193": "https://hallofheroeslcg.com/wp-content/uploads/2021/08/c23.jpg",     # 볼스태그
}

# MarvelCDB imagesrc 가 반대 면을 가리키는 양면 카드의 면 교정.
# - 코어/렉킹 크루 메인 음모: CDB {base}.png = B면, {base}b.png = A면인데
#   API 는 B 코드(01097b 등)에 {base}b.png(A면)를 붙여 뒀다. A/B 를 맞바꾼다.
FACE_OVERRIDES = {}
for _base in ("01097", "01116", "01117", "01137", "01138", "01139"):
    FACE_OVERRIDES[_base + "a"] = ("marvelcdb", CDB_BUNDLE.format(code=_base + "b", ext="png"))
    FACE_OVERRIDES[_base + "b"] = ("marvelcdb", CDB_BUNDLE.format(code=_base, ext="png"))
FACE_OVERRIDES["07001a"] = ("marvelcdb", CDB_BUNDLE.format(code="07001b", ext="png"))
FACE_OVERRIDES["07001b"] = ("marvelcdb", CDB_BUNDLE.format(code="07001", ext="png"))
for _code, _url in MTS_HOH.items():
    FACE_OVERRIDES[_code] = ("hoh", _url)
# Light at the End: CDB 27102.png 가 B면(탈출 승리 면) 스캔, A면은 HoH 수동 식별.
FACE_OVERRIDES["27102b"] = ("marvelcdb", CDB_BUNDLE.format(code="27102", ext="png"))

# 같은 영문명·타입·본문이라 기존 코드 이미지를 재사용하는 수동 duplicate.
MANUAL_DUPLICATE = {
    # Mister Sinister 메인 음모 접미사 없는 코드 = B면과 본문 동일
    "40139": "40139b", "40140": "40140b", "40141": "40141b",
    "40142": "40142b", "40143": "40143b",
    # Civil War PvP 양면 카드 두 벌이 서로 같은 카드
    "56128b": "56206b", "56206a": "56128a",
    # Synthezoid 메인 음모 A면 = Civil War A면 재판
    "57005a": "56063a", "57006a": "56064a",
    "57044a": "56141a", "57045a": "56142a",
}

# 카드 뒷면 2종 (정리1D, 2026-12-25 사용자 결정: HoH에서 받기).
# Hall of Heroes 커스텀 콘텐츠/엑스트라 페이지의 "Player, encounter and
# villain card backs" 갤러리 첫 줄(프로모/팬 뒷면 앞)에서 실물 URL 확정.
# 두 페이지 모두 같은 파일을 가리키며 HEAD 200 image/png 확인.
CARD_BACKS = {
    "back_player": "https://hallofheroeslcg.com/wp-content/uploads/2021/02/marvel-player-back.png",
    "back_encounter": "https://hallofheroeslcg.com/wp-content/uploads/2021/02/marvel-encounter-back.png",
}

# cards.json 밖 수동 항목 — 울트론 드론(런타임 전용 카드 코드 "drone", 2027-01-01).
# 저작권 문제로 번들에 넣지 않고 외부 이미지(1024x1024 WebP, Full Art)를 캐시로 내려받는다.
# source 는 다른 직결 항목과 같은 "marvelcdb"(HoH 아님 → 흰 테두리 자르기 대상 아님).
EXTRA_IMAGES = {
    "drone": {"source": "marvelcdb",
              "url": "https://static.marvelsnap.pro/art/Drone.webp"},
}

# HoH 코드명 이미지를 찾을 팩 페이지 슬러그 (사이트맵 기준).
HOH_PAGES = [
    "core-set-2", "wrecking-crew", "quicksilver", "the-mad-titans-shadow",
    "the-mad-titans-shadow-encounters-and-mods", "sinister-motives",
    "ironheart-riri-williams", "next-evolution", "psylocke-betsy-braddock",
    "the-age-of-apocalypse", "jubilee-jubilation-lee", "agents-of-shield",
    "trickster-takeover", "civil-war", "synthezoid-smackdown", "fear-no-evil",
    "jessica-jones", "luke-cage", "elektra-natchios", "iron-fist-danny-rand",
    "shadowland", "hercules", "simon-williams-wonder-man", "black-panther-shuri",
    "silk-cindy-moon", "falcon-sam-wilson", "winter-soldier-bucky-barnes",
    "magneto-erik-lehnsherr", "nightcrawler-kurt-wagner", "iceman-bobby-drake",
    "mutant-genesis", "deadpool", "mojo-mania",
    "galaxys-most-wanted-encounters-and-mods", "modular-sets", "nemesis-sets",
    "all-heroes",
]


def session():
    s = requests.Session()
    s.headers.update(UA)
    return s


def fetch_cached(url, cache_name, refresh, delay=0.0):
    path = os.path.join(CACHE, cache_name)
    if not refresh and os.path.exists(path) and os.path.getsize(path) > 1000:
        return open(path, "rb").read()
    s = session()
    for i in range(5):
        r = s.get(url, timeout=60)
        if r.status_code == 429:
            wait = 15 * (i + 1)
            print("  429 %s — %d초 대기" % (url, wait), flush=True)
            time.sleep(wait)
            continue
        r.raise_for_status()
        os.makedirs(CACHE, exist_ok=True)
        open(path, "wb").write(r.content)
        if delay:
            time.sleep(delay)
        return r.content
    raise RuntimeError("429 반복: " + url)


def norm_name(name):
    n = name.strip()
    n = n.replace("&#8211;", " ").replace("&amp;#8211;", " ").replace("&#038;", "&")
    n = re.sub(r"\s*-?\s*copy(\s*\(\d\))?", "", n, flags=re.I)
    n = re.sub(r"[^A-Za-z0-9]", "", n)
    return n.lower()


def hoh_index(refresh):
    """HoH 팩 페이지들 → {정규화 파일명/제목: [(면적, 가로여부, url, 파일명줄기)]}"""
    idx = {}
    for slug in HOH_PAGES:
        raw = fetch_cached("https://hallofheroeslcg.com/%s/" % slug,
                           "hoh_%s.html" % slug, refresh, delay=0.6)
        page = raw.decode("utf-8", "replace")
        for m in re.finditer(r"<img\b[^>]*>", page):
            tag = m.group(0)
            u = re.search(r'data-orig-file="([^"]+)"', tag) or re.search(r'\bsrc="([^"]+)"', tag)
            sz = re.search(r'data-orig-size="(\d+),(\d+)"', tag)
            ti = re.search(r'data-image-title="([^"]*)"', tag)
            if not u:
                continue
            url = htmlmod.unescape(u.group(1)).split("?")[0]
            if "wp-content/uploads/" not in url:
                continue
            w = h = 0
            if sz:
                w, h = int(sz.group(1)), int(sz.group(2))
            stem = re.sub(r"\.(jpg|png|jpeg|webp)$", "",
                          url.rsplit("/", 1)[-1], flags=re.I)
            title = htmlmod.unescape(ti.group(1)) if ti else ""
            for key in {norm_name(stem), norm_name(title)}:
                if key:
                    idx.setdefault(key, []).append((w * h, w > h, url, stem))
    return idx


_local = threading.local()


def _sess():
    if not hasattr(_local, "s"):
        _local.s = session()
    return _local.s


def head_ok(url):
    for i in range(5):
        try:
            r = _sess().head(url, timeout=25, allow_redirects=True)
        except Exception:
            time.sleep(2)
            continue
        if r.status_code == 429:
            time.sleep(5 * (i + 1))
            continue
        return r.status_code == 200 and \
            r.headers.get("content-type", "").startswith("image/")
    return False


def probe_bundle(code):
    for ext in ("png", "jpg"):
        url = CDB_BUNDLE.format(code=code, ext=ext)
        if head_ok(url):
            return url
    return None


def norm_text(t):
    t = re.sub(r"<[^>]+>", " ", t or "")
    t = re.sub(r"\s+", " ", t).strip()
    return re.sub(r"\s+([.,:;])", r"\1", t)


def main():
    refresh = "--refresh" in sys.argv
    cards = json.load(open(CARDS_JSON, encoding="utf-8"))["cards"]
    codes = sorted(cards)
    print("cards.json %d장" % len(codes))

    api_raw = fetch_cached(CDB_API, "cdb_cards_encounter.json", refresh)
    api = {c["code"]: c for c in json.loads(api_raw.decode("utf-8"))}
    print("MarvelCDB API(encounter=1) %d장" % len(api))

    # 수동 duplicate 본문 일치 검증
    for code, target in MANUAL_DUPLICATE.items():
        a, b = cards[code], cards[target]
        assert a["en"] == b["en"] and a["type"] == b["type"] and \
            norm_text(a["textEn"]) == norm_text(b["textEn"]), \
            "MANUAL_DUPLICATE 본문 불일치: %s -> %s" % (code, target)

    sources = {}
    how = {}

    def put(code, entry, why):
        if code not in sources:
            sources[code] = entry
            how[code] = why

    # 0. 면 교정
    for code, (src, url) in FACE_OVERRIDES.items():
        put(code, {"source": src, "url": url}, "face-override")
    # 1. duplicate (API)
    for code in codes:
        dup = (api.get(code) or {}).get("duplicate_of_code")
        if dup:
            put(code, {"source": "duplicate", "duplicate_of": dup}, "api-duplicate")
    # 2a. MarvelCDB imagesrc
    for code in codes:
        src = (api.get(code) or {}).get("imagesrc")
        if src:
            url = src if src.startswith("http") else "https://marvelcdb.com" + src
            put(code, {"source": "marvelcdb", "url": url}, "api-imagesrc")
    # 3. HoH 확정 21장
    for code, url in HOH_CONFIRMED.items():
        put(code, {"source": "hoh", "url": url}, "hoh-confirmed")
    # 4. quincarter 10장
    for code in QUINCARTER_CODES:
        put(code, {"source": "quincarter", "zip_url": QUINCARTER_ZIP,
                   "entry": code + ".png"}, "quincarter")
    # 6. HoH 갤러리 수동 식별
    for code, url in MANUAL_HOH.items():
        put(code, {"source": "hoh", "url": url}, "hoh-manual")
    # 7. 수동 duplicate
    for code, target in MANUAL_DUPLICATE.items():
        put(code, {"source": "duplicate", "duplicate_of": target}, "manual-duplicate")

    rest = [c for c in codes if c not in sources]
    print("1차 배정 %d장, 남은 %d장 — 번들 패턴 프로브" % (len(sources), len(rest)))
    # 2b. 번들 패턴 HEAD 프로브
    with ThreadPoolExecutor(max_workers=8) as ex:
        for code, url in zip(rest, ex.map(probe_bundle, rest)):
            if url:
                put(code, {"source": "marvelcdb", "url": url}, "bundle-probe")
    rest = [c for c in codes if c not in sources]
    print("번들 프로브 후 남은 %d장 — HoH 코드명 색인" % len(rest))

    # 5. HoH 코드명 이미지
    if rest:
        idx = hoh_index(refresh)
        for code in rest:
            cands = idx.get(code.lower(), [])
            if not cands:
                continue
            want_horiz = cards[code]["type"] == "MainScheme"
            # 파일명 줄기가 코드와 정확히 같은 것 > 방향 일치 > 면적 큰 순
            cands = sorted(cands, key=lambda t: (t[3].lower() != code.lower(),
                                                 t[1] != want_horiz, -t[0]))
            put(code, {"source": "hoh", "url": cands[0][2]}, "hoh-code")
    rest = [c for c in codes if c not in sources]
    if rest:
        print("!! 미배정 %d장:" % len(rest))
        for code in rest:
            print("   %s %s %s" % (code, cards[code]["en"], cards[code]["type"]))
    else:
        print("미배정 0장")

    # 8. 카드 뒷면 2종 — cards.json 밖 수동 항목이라 미배정 판정과 무관하게 넣는다.
    for code, url in CARD_BACKS.items():
        put(code, {"source": "hoh", "url": url}, "card-back")
    # 9. 수동 추가 이미지(울트론 드론) — 카드 뒷면과 같은 수동 항목.
    for code, entry in EXTRA_IMAGES.items():
        put(code, dict(entry), "extra")

    from collections import Counter
    print("소스별:", dict(Counter(v["source"] for v in sources.values())))
    print("배정 경로별:", dict(Counter(how.values())))

    doc = {
        "_schema": {
            "version": 1,
            "description": (
                "카드 코드 → 이미지 소스 매핑. cards 의 각 항목은 source 에 따라 "
                "url(marvelcdb/hoh), duplicate_of(duplicate — 원본 코드의 소스를 "
                "재사용, 체인 가능), zip_url+entry(quincarter — ZIP 을 1회 받아 "
                "entry 파일만 캐시에 추출) 중 하나를 가진다. 로더는 기기 캐시를 "
                "먼저 보고, 없으면 이 표로 URL 을 풀어 내려받는다. "
                "생성: tools/build_image_sources.py, 검증: tools/verify_image_sources.py"
            ),
            "generated": time.strftime("%Y-%m-%d"),
            # 카드 4,644장 + 뒷면 2종 + 드론 1 = 4,647 (전부 받기 총수와 같다)
            "card_count": len(codes) + len(CARD_BACKS) + len(EXTRA_IMAGES),
            "source_counts": dict(Counter(v["source"] for v in sources.values())),
            "unassigned": rest,
        },
        "cards": {**{code: sources[code] for code in codes if code in sources},
                  **{code: sources[code] for code in CARD_BACKS if code in sources},
                  **{code: sources[code] for code in EXTRA_IMAGES if code in sources}},
    }
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(doc, f, ensure_ascii=False, indent=1, sort_keys=False)
        f.write("\n")
    print("작성: %s (%d bytes)" % (OUT, os.path.getsize(OUT)))
    return 1 if rest else 0


if __name__ == "__main__":
    sys.exit(main())
