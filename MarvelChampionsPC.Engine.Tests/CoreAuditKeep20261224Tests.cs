using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 코어 구간 1 전수조사 후속 킵 수정 회귀 테스트.
    /// 코스믹 플라이트·거미줄 포획·초인적 힘·위기 개입·원투 펀치·이중 인격·
    /// 쉬헐크 반응·리펄서 블래스트·페퍼 포츠·와칸다 포에버·워 머신·printed 번역.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditKeep20261224(StubUi ui)
        {
            Section("코어 전수조사 후속 킵 (2026-12-24)");

            // 1a. 코스믹 플라이트 — 직접 피해에도 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
                g.Form = Form.Hero; g.Hand.Clear(); g.Play.Clear();
                PutPlay(g, "01017");
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.DealDamage(g.Identity, 4, false, "충격 폭발");
                Check(g.Identity.Damage == 1, "코스믹 플라이트: 직접 피해 4 중 3 방지");
                Check(ui.Prompts.Count(p => p.Title == "코스믹 플라이트") == 1,
                    "코스믹 플라이트: 직접 피해에 한 번 제시");
            }

            // 1b. 코스믹 플라이트 — 간접 피해는 1점씩 들어오므로 첫 점에서 제시
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
                g.Form = Form.Hero; g.Hand.Clear(); g.Play.Clear(); g.Minions.Clear();
                PutPlay(g, "01017");
                ui.Prompts.Clear();
                ui.Chooser = p =>
                {
                    if (p.Title == "코스믹 플라이트") return 0;
                    for (int i = 0; i < p.Options.Count; i++)
                        if (ReferenceEquals(p.Options[i].Tag, g.Identity)) return i;
                    return 0;
                };
                g.AssignDamage(3, "간접 피해 테스트");
                Check(g.Identity.Damage == 2,
                    "코스믹 플라이트: 간접 피해 1점씩 — 첫 점 방지, 남은 2점 적용",
                    g.Identity.Damage.ToString());
                Check(ui.Prompts.Count(p => p.Title == "코스믹 플라이트") == 1,
                    "코스믹 플라이트: 간접 피해 제시 1회(버린 뒤 재제시 없음)");
            }

            // 1c. 공격 방어 창에서 거절하면 DealDamage에서 다시 묻지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
                g.Form = Form.Hero; g.Hand.Clear(); g.Play.Clear();
                PutPlay(g, "01017");
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "방어 선택" ? p.IndexOfTag("none") : 0;
                g.AttackPlayer(5, false, false, "라이노");
                Check(g.Identity.Damage == 5, "코스믹 플라이트 거절: 공격 피해 5 그대로");
                Check(ui.Prompts.Count(p => p.Title == "코스믹 플라이트") == 0,
                    "코스믹 플라이트: 방어 창 거절 뒤 재제시 없음");
                Check(g.Play.Any(c => c.Def.Code == "01017"), "코스믹 플라이트: 거절 시 플레이에 남음");
            }

            // 2. 거미줄 포획 — 카드 효과 직접 공격(동료 대상)도 막는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                Card ally = g.NewCard("01050"); ally.Zone = Zone.Play; ally.MaxHp = ally.Def.Hp; g.Play.Add(ally);
                Card web = g.NewCard("01009"); web.Zone = Zone.Play; web.Host = g.Villain;
                g.Villain.Attachments.Add(web);
                ui.Chooser = p => 0;
                g.AttackPlayer(4, false, false, "카드 효과 공격", true, g.Villain, ally);
                Check(ally.Damage == 0, "거미줄 포획: 직접 공격(동료 대상) 취소");
                Check(g.Villain.Stunned, "거미줄 포획: 공격한 적 기절");
                Check(g.Discard.Contains(web), "거미줄 포획: 장착 카드 버림");
            }

            // 3. 초인적 힘 — 기본 공격에서 한 번만, 강제 반응
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                PutPlay(g, "01028");
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                g.HeroAttackTarget(g.Villain);
                Check(g.Villain.Stunned, "초인적 힘: 공격 뒤 적 기절");
                Check(!g.Play.Any(c => c.Def.Code == "01028"), "초인적 힘: 버려짐");
                Check(ui.Prompts.Count(p => p.Title == "초인적 힘") == 1,
                    "초인적 힘: 확인창 한 번만(이중 발동 없음)");
            }

            // 4. 위기 개입 — 두 번째 음모 후보에서 위협 제거 차단 음모 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "captain-marvel");
                g.Form = Form.Hero; g.Play.Clear(); g.SideSchemes.Clear();
                PutPlay(g, "01017");   // 비행
                g.Threat = 5;
                Card blocked = g.NewCard("47003"); blocked.Zone = Zone.Play; blocked.Threat = 3;
                g.SideSchemes.Add(blocked);
                Card open = g.NewCard("01107"); open.Zone = Zone.Play; open.Threat = 3;
                g.SideSchemes.Add(open);
                Card crisis = GiveCard(g, "01012");
                ChoicePrompt second = null;
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("두 번째")) second = p;
                    for (int i = 0; i < p.Options.Count; i++)
                        if (ReferenceEquals(p.Options[i].Tag, g.MainScheme)) return i;
                    return 0;
                };
                g.PlayCardFree(crisis);
                Check(second != null && !second.Options.Any(o => ReferenceEquals(o.Tag, blocked)),
                    "위기 개입: 두 번째 후보에서 쇼핑 삼매경(위협 제거 차단) 제외");
                Check(second != null && second.Options.Any(o => ReferenceEquals(o.Tag, open)),
                    "위기 개입: 차단되지 않은 음모는 후보에 남음");
            }

            // 5. 원투 펀치 — 결제 재검증 실패 시 사용되지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
                g.Form = Form.Hero; g.Play.Clear();
                Card punch = GiveCard(g, "01024");
                Card res = g.NewCard("01090"); res.Zone = Zone.Hand; g.Hand.Add(res);
                ui.Chooser = p => p.Title == "원투 펀치" ? 0 : 0;
                ui.PayOverride = r => r.Title == "원투 펀치" ? new PaymentResult() : null;
                g.HeroAttackTarget(g.Villain);
                ui.PayOverride = null;
                Check(g.Hand.Contains(punch), "원투 펀치: 결제 재검증 실패 시 손에 남음");
                Check(g.Identity.Exhausted, "원투 펀치: 재검증 실패 시 준비되지 않음");
            }

            // 6. 이중 인격 — 전환이 막히면 드로우하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
                g.Hand.Clear();
                PutPlay(g, "02048");   // 꽁꽁 묶인 — 형태 전환 불가
                Card split = g.NewCard("01025"); split.Zone = Zone.Hand; g.Hand.Add(split);
                ui.Chooser = p => 0;
                g.PlayCardFree(split);
                Check(g.Form == Form.AlterEgo, "이중 인격: 전환 차단 시 일상 형태 유지");
                Check(g.Hand.Count == 0, "이중 인격: 전환 차단 시 드로우 없음");
            }

            // 7. 쉬헐크 반응 취소 — 이중 인격 플레이 전체가 롤백되지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "she-hulk");
                g.Hand.Clear();
                Card split = g.NewCard("01025"); split.Zone = Zone.Hand; g.Hand.Add(split);
                ui.Chooser = p => p.Title.Contains("쉬헐크") ? -1 : 0;
                g.PlayCardFree(split);
                Check(g.Form == Form.Hero, "쉬헐크 반응 취소: 형태 전환 유지");
                Check(g.Discard.Contains(split) && !g.Hand.Contains(split),
                    "쉬헐크 반응 취소: 이중 인격은 버려진 채(롤백 없음)");
                Check(g.Hand.Count == 4, "쉬헐크 반응 취소: 기본 손패 크기까지 드로우 유지",
                    g.Hand.Count.ToString());
                Check(g.Villain.Damage == 0, "쉬헐크 반응 취소: 피해 효과만 취소");
            }

            // 8. 리펄서 블래스트 — 덱 부족 시 자기 자신이 섞여 들어가지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                Card blast = g.NewCard("01031"); blast.Zone = Zone.Hand; g.Hand.Add(blast);
                g.Deck.Clear(); g.Discard.Clear();
                g.Deck.Add(g.NewCard("01088"));   // 에너지 2
                g.Deck.Add(g.NewCard("01088"));
                for (int i = 0; i < 3; i++)
                {
                    Card d = g.NewCard("01090"); d.Zone = Zone.Discard; g.Discard.Add(d);
                }
                ui.Chooser = p => 0;
                g.PlayCardFree(blast);
                // 구간7 판정 — 버리는 도중 덱이 비면 재셔플 뒤 새 덱에서 더 버리지
                // 않는다. 덱 2장(에너지 4개)만 버려 피해 9. 재순환에서 해결 중인
                // 리펄서 블래스트 자체는 섞이지 않고 버린 더미에 남는다.
                Check(g.Villain.Damage == 9, "리펄서 블래스트: 덱 2장만 버려 [energy] 4개 → 피해 9",
                    g.Villain.Damage.ToString());
                Check(g.Deck.Count == 5 && g.Discard.Count == 1 && g.Discard.Contains(blast),
                    "리펄서 블래스트: 재순환하되 해결 중 이벤트는 제외(버린 더미에 남음)",
                    g.Deck.Count + "/" + g.Discard.Count);
            }

            // 8b. 재순환 공용 경로 — 해결 중 이벤트 제외
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
                g.Deck.Clear(); g.Discard.Clear();
                Card ev = g.NewCard("01031"); ev.Zone = Zone.Discard; g.Discard.Add(ev);
                Card a = g.NewCard("01088"); a.Zone = Zone.Discard; g.Discard.Add(a);
                Card b = g.NewCard("01090"); b.Zone = Zone.Discard; g.Discard.Add(b);
                g.ResolvingEventCard = ev;
                Check(g.RefillPlayerDeckIfEmpty(), "재순환: 해결 중 이벤트 외 카드로 덱 재구성");
                Check(g.Deck.Count == 2 && g.Discard.Count == 1 && g.Discard.Contains(ev),
                    "재순환: 해결 중 이벤트는 버린 더미에 남음");
                g.ResolvingEventCard = null;
            }

            // 9. 페퍼 포츠 클릭 안내 없음(2026-12-24 구간5 결정으로 안내 문구 삭제) · 워 머신 로그 · 와칸다 포에버 변형 미리보기
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "iron-man");
                g.Form = Form.Hero;
                Card pepper = g.NewCard("01033"); pepper.Zone = Zone.Play; g.Play.Add(pepper);
                ui.Chooser = p => 0;
                g.ActivateCard(pepper);
                Check(!g.Log.Any(l => l.Contains("자원으로 씁니다")),
                    "페퍼 포츠: 클릭 안내 문구 없음");
                Card wm = g.NewCard("01030"); wm.Zone = Zone.Play; wm.MaxHp = wm.Def.Hp; g.Play.Add(wm);
                g.ActivateCard(wm);
                Check(g.Log.Any(l => l.Contains("각 적에게 피해 1점씩")),
                    "워 머신: 로그 문구 각 적에게");
            }
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "black-panther");
                g.Form = Form.Hero; g.Play.Clear(); g.Hand.Clear();
                PutPlay(g, "01046"); PutPlay(g, "01047");
                Card wakanda = g.NewCard("01043c"); wakanda.Zone = Zone.Hand; g.Hand.Add(wakanda);
                ChoicePrompt order = null;
                ui.Chooser = p =>
                {
                    if (p.Title == "와칸다 포에버!") order = p;
                    return 0;
                };
                g.PlayCardFree(wakanda);
                Check(order != null && order.PreviewCode == "01043c",
                    "와칸다 포에버: 변형 c 미리보기·카드 상세 개별 설정",
                    order == null ? "창 없음" : order.PreviewCode);
            }

            // 10. printed 번역 — 기본
            Check(CardDatabase.Get("01002").Text.Contains("기본 [mental] 자원"),
                "블랙 캣: printed → 기본 [mental] 자원");
            Check(CardDatabase.Get("01031").Text.Contains("기본 [energy] 자원"),
                "리펄서 블래스트: printed → 기본 [energy] 자원");
        }
    }
}
