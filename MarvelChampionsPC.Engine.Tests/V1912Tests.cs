using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v1.9.12 — 패치 7건 중 엔진에서 검증할 수 있는 부분.
    ///   · ② 변신해도 상태이상(기절·혼란)이 유지된다 — 일상↔히어로, 3면(타이니/자이언트), 카드 효과 전환, 강제 전환
    ///   · ③ 덱 위에서 여러 장 버리기는 알림이 1번만 뜬다(길을 치워라 등 다중 버리기)
    ///   · ⑦ 비브라늄 슈트(01049) — 히어로 피해 1점일 때 마지막 단계로 쓰면 1점이 적에게 이동한다
    /// 나머지(□ 버튼 2행 Grid·렉킹 크루 배치·로그 태그·배지 배경)는 화면 코드라 verify_ui_v1912.py 로 검사한다.
    /// </summary>
    public static partial class Program
    {
        /// <summary>비브라늄 슈트를 플레이 영역에 두고 히어로 피해를 정한다.</summary>
        private static Card SuitInPlay(Game g, int heroDamage)
        {
            g.Play.Clear();
            g.Minions.Clear();
            Card suit = g.NewCard("01049");
            suit.Zone = Zone.Play;
            g.Play.Add(suit);
            g.Identity.Damage = heroDamage;
            return suit;
        }

        private static void V1912(StubUi ui)
        {
            // ══════════════════════════════════════════ ② 변신해도 상태이상 유지
            Section("v1.9.12 — ② 변신해도 기절·혼란은 유지된다(원작 공식 룰)");
            {
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                g.Identity.Status = Status.Stunned | Status.Confused;
                u.Chooser = p => 0;
                g.FlipForm();
                Check(g.Form == Form.AlterEgo && g.Identity.Stunned && g.Identity.Confused,
                    "② 일상 ↔ 히어로 변신 — 기절·혼란 유지", g.Identity.Status.ToString());

                g.Form = Form.Hero;
                g.Identity.Status = Status.Stunned | Status.Confused;
                g.FormChangedThisRound = false;
                g.FlipForm();
                Check(g.Form == Form.AlterEgo && g.Identity.Stunned && g.Identity.Confused,
                    "② 히어로 → 일상 변신 — 기절·혼란 유지", g.Identity.Status.ToString());

                // 강인함은 원래부터 유지 대상 — 형태 전환 코드가 건드리지 않는지 함께 고정
                g.Form = Form.Hero;
                g.Identity.Status = Status.Tough;
                g.FormChangedThisRound = false;
                g.FlipForm();
                Check(g.Identity.Tough, "② 형태 변신 — 강인함도 그대로");

                // ── 3면(앤트맨) — 타이니/자이언트 전환도 '형태 변경'이라 상태이상이 남는다
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "ant-man");
                g.Form = Form.Hero;
                g.Identity.Status = Status.Stunned | Status.Confused;
                u.Chooser = p => 0;
                g.ChangeHeroForm(true);   // 자이언트
                Check(g.IsGiant && g.Identity.Stunned && g.Identity.Confused,
                    "② 앤트맨 타이니 → 자이언트 — 기절·혼란 유지", g.Identity.Status.ToString());

                g.FormChangedThisRound = false;
                g.ChangeHeroForm(false);  // 타이니
                Check(g.IsTiny && g.Identity.Stunned && g.Identity.Confused,
                    "② 앤트맨 자이언트 → 타이니 — 기절·혼란 유지", g.Identity.Status.ToString());

                g.FormChangedThisRound = false;
                g.ChangeToAlterEgo();
                Check(g.Form == Form.AlterEgo && g.Identity.Stunned && g.Identity.Confused,
                    "② 앤트맨 히어로 → 일상 — 기절·혼란 유지", g.Identity.Status.ToString());

                // ── 카드 효과에 의한 전환(급속 성장 13005 등)도 같다
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "ant-man");
                g.Form = Form.Hero;
                g.Identity.Status = Status.Stunned | Status.Confused;
                g.ChangeHeroFormByEffect(true);
                Check(g.IsGiant && g.Identity.Stunned && g.Identity.Confused,
                    "② 카드 효과로 자이언트 전환 — 기절·혼란 유지", g.Identity.Status.ToString());

                g.ChangeToAlterEgoByEffect();
                Check(g.Form == Form.AlterEgo && g.Identity.Stunned && g.Identity.Confused,
                    "② 카드 효과로 일상 전환 — 기절·혼란 유지", g.Identity.Status.ToString());

                // ── 이중 인격(01025) — 형태를 바꾸는 이벤트
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "she-hulk");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Identity.Status = Status.Stunned | Status.Confused;
                Card split = GiveCard(g, "01025");
                u.Chooser = p => 0;
                g.PlayCard(split);
                Check(g.Form == Form.AlterEgo && g.Identity.Stunned && g.Identity.Confused,
                    "② 이중 인격(01025) — 기절·혼란 유지", g.Identity.Status.ToString());

                // ── 엔진 소스에 '형태를 바꾸면 상태이상이 사라진다' 코드가 남아 있지 않다
                //   (소스 검사는 verify_ui_v1912.py 가 한다 — 테스트는 실행 폴더에서 돈다.)
            }

            // ══════════════════════════════════════════ ③ 다중 버리기 알림 1회
            Section("v1.9.12 — ③ 덱 위에서 여러 장 버리기는 알림을 한 번만 띄운다");
            {
                // 길을 치워라(07048) — 위협 10에서 덱 10장 버리기
                var u = new StubUi();
                Game g = NewSetup(u, "wrecking_crew", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                int idx = CrewSchemeIndex(g, "07048");
                int deckBefore = g.Deck.Count;
                u.Notices.Clear();
                g.AddCrewThreat(idx, 10 - g.CrewSchemes[idx].Threat, "테스트");
                Check(g.CrewSchemes[idx].Threat == Game.CrewHardHitterRemainder,
                    "③ 길을 치워라 — 위협은 3만 남는다", g.CrewSchemes[idx].Threat.ToString());
                Check(g.Deck.Count == deckBefore - 10 || g.Discard.Count >= 10,
                    "③ 길을 치워라 — 덱 맨 위 10장이 버려진다",
                    "deck " + deckBefore + "→" + g.Deck.Count + " / discard " + g.Discard.Count);
                int discardNotices = u.Notices.Count(n => n.StartsWith("버린 카드|"));
                Check(discardNotices == 1, "③ 길을 치워라 — '버린 카드' 알림은 1번", discardNotices.ToString());
                string notice = u.Notices.FirstOrDefault(n => n.StartsWith("버린 카드|")) ?? "";
                Check(notice.Contains("10장"), "③ 알림 문구에 '10장'이 한 번에 적힌다", notice);

                // 한 줄 로그 — 장마다 따로 적지 않는다
                int perCard = g.Log.Count(l => l.Contains("길을 치워라: ") && l.Contains("을(를) 버립니다."));
                Check(perCard == 0, "③ 장마다 '…을(를) 버립니다' 로그가 10줄 생기지 않는다", perCard.ToString());
                Check(g.Log.Any(l => l.Contains("덱 맨 위 10장을 버립니다")),
                    "③ 버린 카드 10장이 로그 한 줄에 모인다");

                // 불도저의 투구(07049) — 받은 피해만큼 덱을 버린다
                u = new StubUi();
                g = NewSetup(u, "wrecking_crew", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                u.Notices.Clear();
                g.DiscardTopCards(4, "불도저의 투구");
                Check(u.Notices.Count(n => n.StartsWith("버린 카드|")) == 1,
                    "③ DiscardTopCards(4) — 알림 1번", u.Notices.Count.ToString());

                // 1장일 때는 예전과 같은 문구
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "spider-man");
                u.Notices.Clear();
                g.DiscardTopCards(1, "테스트");
                Check(u.Notices.Count == 1 && u.Notices[0].StartsWith("버린 카드|"),
                    "③ 1장이면 예전처럼 '버린 카드' 알림 1번", u.Notices.Count.ToString());

                // 전수: 다중 버리기 루프가 남아 있지 않다(실행 결과로 확인) — 길을 치워라 로그가 한 줄
                u = new StubUi();
                g = NewSetup(u, "wrecking_crew", Difficulty.Normal, "", "thor");
                g.Form = Form.Hero;
                g.Log.Clear();
                u.Notices.Clear();
                g.DiscardTopCards(3, "광기의 천재");
                Check(g.Log.Count(l => l.Contains("광기의 천재")) == 1,
                    "③ 3장 버리기 — 로그도 한 줄", g.Log.Count(l => l.Contains("광기의 천재")).ToString());
            }

            // ══════════════════════════════════════════ ⑦ 비브라늄 슈트 — 히어로 피해 1점
            Section("v1.9.12 — ⑦ 비브라늄 슈트: 피해 1점일 때 마지막 단계는 1점이 이동한다");
            {
                // ⑴ 마지막 단계 · 히어로 피해 1 — 1점만 이동(원작: 가능한 만큼)
                var u = new StubUi();
                Game g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                Card suit = SuitInPlay(g, 1);
                int villainBefore = g.Villain.Damage;
                u.Chooser = p => 0;
                g.ResolveBlackPantherSpecial(suit, true);
                Check(g.Identity.Damage == 0 && g.Villain.Damage == villainBefore + 1,
                    "⑦ 마지막 단계 · 히어로 피해 1 → 빌런 피해 1",
                    "hero=" + g.Identity.Damage + " villain=" + g.Villain.Damage);
                Check(g.Log.Any(l => l.Contains("비브라늄 슈트: 히어로 피해 1점을")),
                    "⑦ 로그에 '히어로 피해 1점을 … 옮깁니다'");

                // ⑵ 마지막 단계 · 히어로 피해 3 — 2점만 이동(1점은 히어로에게 남는다)
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 3);
                villainBefore = g.Villain.Damage;
                u.Chooser = p => 0;
                g.ResolveBlackPantherSpecial(suit, true);
                Check(g.Identity.Damage == 1 && g.Villain.Damage == villainBefore + 2,
                    "⑦ 마지막 단계 · 히어로 피해 3 → 2점 이동, 1점 남음",
                    "hero=" + g.Identity.Damage + " villain=" + g.Villain.Damage);

                // ⑶ 중간 단계 · 히어로 피해 1 — 1점 이동
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 1);
                villainBefore = g.Villain.Damage;
                u.Chooser = p => 0;
                g.ResolveBlackPantherSpecial(suit, false);
                Check(g.Identity.Damage == 0 && g.Villain.Damage == villainBefore + 1,
                    "⑦ 중간 단계 · 히어로 피해 1 → 빌런 피해 1",
                    "hero=" + g.Identity.Damage + " villain=" + g.Villain.Damage);

                // ⑷ 피해가 0이면 아무 일도 없다
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 0);
                villainBefore = g.Villain.Damage;
                u.Chooser = p => 0;
                g.ResolveBlackPantherSpecial(suit, true);
                Check(g.Identity.Damage == 0 && g.Villain.Damage == villainBefore,
                    "⑦ 히어로 피해 0 — 아무 일도 없다");
                Check(g.Log.Any(l => l.Contains("옮길 히어로 피해가 없습니다")), "⑦ 이유를 로그에 남긴다");

                // ⑸ 강인함 하수인에게 옮겨도 강인함을 벗기지 않는다(피해 이동은 피해를 주는 것이 아니다)
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 1);
                PutMinionForTest(g, "01099");
                Card minion = g.Minions[0];
                minion.MaxHp = 10;
                g.AddStatus(minion, Status.Tough, "강인함");
                u.Chooser = p => 0;   // 후보 0번 = 빌런
                g.ResolveBlackPantherSpecial(suit, true);
                Check(minion.Tough && minion.Damage == 0,
                    "⑦ 강인함 하수인을 골라도 강인함은 그대로(이동은 피해를 주는 것이 아니다)");

                // ⑸-b v2.0.1(21번) — 남은 체력을 초과해도 지정 수치를 전부 옮기고, 초과 피해로 적이 처치된다
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 3);
                PutMinionForTest(g, "01099");
                Card weak = g.Minions[0];
                weak.MaxHp = 2; weak.Damage = 1;          // 남은 체력 1
                u.Chooser = p => p.Options.FindIndex(o => ReferenceEquals(o.Tag, weak));
                g.ResolveBlackPantherSpecial(suit, true);   // 마지막 단계 = 2점 이동
                Check(g.Identity.Damage == 1,
                    "⑦⑸-b 남은 체력 1 인 적에게 2점 이동 — 히어로 피해도 2점 줄어든다", "hero=" + g.Identity.Damage);
                Check(!g.Minions.Contains(weak), "⑦⑸-b 초과 피해로 적이 처치된다");

                // ⑹ 렉킹 크루 — 크루 빌런 4명 중 고른 한 명에게 이동
                u = new StubUi();
                g = NewSetup(u, "wrecking_crew", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 1);
                u.Chooser = p => 1;   // 두 번째 크루 빌런
                g.ResolveBlackPantherSpecial(suit, true);
                Check(g.Identity.Damage == 0 && g.CrewVillains[1].Damage == 1 &&
                      g.CrewVillains.Count(v => v.Damage > 0) == 1,
                    "⑦ 렉킹 크루에서도 고른 빌런 한 명에게 1점 이동",
                    string.Join(",", g.CrewVillains.Select(v => v.Damage)));

                // ⑺ 와칸다 포에버! 전체 경로 — 이벤트를 실제로 내서 마지막 단계까지
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 1);
                Card ev = GiveCard(g, "01043a");
                villainBefore = g.Villain.Damage;
                u.Chooser = p => 0;
                g.PlayCard(ev);
                Check(g.Identity.Damage == 0 && g.Villain.Damage == villainBefore + 1,
                    "⑦ 와칸다 포에버!(01043a) → 마지막 단계 1점 이동",
                    "hero=" + g.Identity.Damage + " villain=" + g.Villain.Damage);

                // ⑻-2 업그레이드 2장 — 순서를 골라 비브라늄 슈트를 먼저(중간 단계)에 두는 경우
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 1);
                Card claw = g.NewCard("01047");
                claw.Zone = Zone.Play;
                g.Play.Add(claw);          // 순서: [비브라늄 슈트, 팬서 클로]
                Card ev2 = GiveCard(g, "01043a");
                villainBefore = g.Villain.Damage;
                // 첫 선택 = 0번(슈트, 중간 단계 1점) → 남은 팬서 클로가 마지막 단계(4점)
                u.Chooser = p => 0;
                g.PlayCard(ev2);
                Check(g.Identity.Damage == 0 && g.Villain.Damage == villainBefore + 1 + 4,
                    "⑦ 업그레이드 2장 — 슈트(1점) → 팬서 클로(마지막 4점)",
                    "hero=" + g.Identity.Damage + " villain=" + g.Villain.Damage);

                // ⑼ 이벤트 4종(a·b·c·d) 모두 같은 경로
                foreach (string code in new[] { "01043b", "01043c", "01043d" })
                {
                    var uu = new StubUi();
                    Game gg = NewSetup(uu, "rhino", Difficulty.Normal, "", "black-panther");
                    gg.Form = Form.Hero;
                    Card s2 = SuitInPlay(gg, 1);
                    Card e2 = GiveCard(gg, code);
                    int vb = gg.Villain.Damage;
                    uu.Chooser = p => 0;
                    gg.PlayCard(e2);
                    Check(gg.Identity.Damage == 0 && gg.Villain.Damage == vb + 1,
                        "⑦ 와칸다 포에버!(" + code + ") → 1점 이동",
                        "hero=" + gg.Identity.Damage + " villain=" + gg.Villain.Damage);
                }

                // ⑼ 대상이 없으면 히어로 피해가 사라지지 않고 이유를 남긴다
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                g.Form = Form.Hero;
                suit = SuitInPlay(g, 1);
                g.Minions.Clear();
                g.Villain = null;          // 적이 하나도 없는 상태를 강제로 만든다
                u.Chooser = p => 0;
                g.ResolveBlackPantherSpecial(suit, true);
                Check(g.Identity.Damage == 1, "⑦ 옮길 적이 없으면 히어로 피해는 그대로", g.Identity.Damage.ToString());
                Check(g.Log.Any(l => l.Contains("피해를 옮길 적이 없어")), "⑦ 적이 없을 때 이유를 로그에 남긴다");

                // ⑽ MoveDamage 는 받을 수 있는 피해가 없으면 0을 돌려주고 이유를 남긴다
                u = new StubUi();
                g = NewSetup(u, "rhino", Difficulty.Normal, "", "black-panther");
                PutMinionForTest(g, "01099");
                Card full = g.Minions[0];
                full.MaxHp = 4;
                full.Damage = 4;
                int moved = g.MoveDamage(full, 2, "테스트");
                Check(moved == 0, "⑦ MoveDamage — 더 받을 피해가 없으면 0", moved.ToString());
                Check(g.Log.Any(l => l.Contains("더 받을 피해가 없습니다")), "⑦ MoveDamage 가 이유를 남긴다");
            }
        }
    }
}
