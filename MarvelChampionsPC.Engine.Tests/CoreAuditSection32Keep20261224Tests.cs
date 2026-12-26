using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        private static void CoreAuditSection32Keep20261224(StubUi ui)
        {
            Section("전수조사 구간32 확정·판단·근사 킵 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // E1 매그니토 공개 — 전문가 2인 셋업처럼 두 번 불려도 각 1장만
            {
                Game g = NewDuo(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", "wolverine");
                foreach (PlayerState p in g.Players) p.FacedownEncounters.Clear();
                var h = new MagnetoRevealHandler();
                h.OnVillainRevealed(CardSystem.Runtime(g), g.Villain, new List<string>());
                h.OnVillainRevealed(CardSystem.Runtime(g), g.Villain, new List<string>());
                Check(g.Players.All(p => p.FacedownEncounters.Count == 1),
                    "E1 매그니토 공개 중복 호출에도 각 플레이어 뒷면 1장",
                    string.Join(",", g.Players.Select(p => p.FacedownEncounters.Count)));
            }

            // E2 상한·자기 방울은 이벤트 피해 보정 뒤에 적용
            {
                Game g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", 32);
                g.Form = Form.Hero;
                g.Villain.MaxHp = 99; g.Villain.ToughCards = 0;
                g.Villain.Status &= ~Status.Tough;
                Card ev = g.NewCard("01005");   // 공격 이벤트
                g.OfferEventBoost(ev);
                g.EventDamageBonus = 2;   // 커져라! 보정 상황
                g.DealDamage(g.Villain, 5, false, ev.Def.Ko);
                Check(g.Villain.Damage == 6, "E2 상한 6 — 보정 포함 피해 7도 6까지만",
                    g.Villain.Damage.ToString());
                g.EndEventBoost();
                // 자기 방울: 보정분까지 전부 흡수
                g.Villain.Damage = 0;
                Card bubble = g.NewCard("32149"); bubble.Zone = Zone.Play; bubble.Host = g.Villain;
                g.Villain.Attachments.Add(bubble);
                g.OfferEventBoost(ev);
                g.EventDamageBonus = 2;
                g.DealDamage(g.Villain, 2, false, ev.Def.Ko);
                Check(g.Villain.Damage == 0 && bubble.Counters == 4,
                    "E2 자기 방울 — 이벤트 보정 +2까지 흡수", bubble.Counters.ToString());
                g.EndEventBoost();
            }

            // E3 금속에 휘감기다 — 위세·단호한 방어 비활성
            {
                Game g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", 32);
                g.Form = Form.Hero;
                Card wrapped = g.NewCard("32150"); wrapped.Zone = Zone.Play; wrapped.Host = g.Identity;
                g.Identity.Attachments.Add(wrapped);
                PutPlay(g, "32177"); PutPlay(g, "32189");
                bool swaggerEnabled = true, determinedEnabled = true, saw = false;
                ui.Chooser = p =>
                {
                    foreach (Choice o in p.Options)
                    {
                        if (o.Tag as string == "w6swagger") { swaggerEnabled = o.Enabled; saw = true; }
                        if (o.Tag as string == "w6determined") determinedEnabled = o.Enabled;
                    }
                    int i = p.Options.FindIndex(o => o.Tag as string == "none");
                    return i >= 0 ? i : 0;
                };
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain);
                Check(saw && !swaggerEnabled && !determinedEnabled,
                    "E3 금속에 휘감기다 — 위세·단호한 방어 비활성");
                ui.Chooser = p => 0;
            }

            // E4 선 플레이어 이동 — 메트로 경찰국·매그니토 동료
            {
                Game g = NewDuo(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", "wolverine");
                PlayerState p0 = g.Players[0], p1 = g.Players[1];
                Card metro = g.NewCard("32171b"); metro.Zone = Zone.Play; metro.Owner = p0; p0.Play.Add(metro);
                Card mag = g.NewCard("32172b"); mag.Zone = Zone.Play; mag.Owner = p0; mag.MaxHp = mag.Def.Hp; p0.Play.Add(mag);
                g.FirstPlayerIndex = 1;
                g.W6MoveFirstPlayerAllies();
                Check(metro.Owner == p1 && p1.Play.Contains(metro) && mag.Owner == p1 && p1.Play.Contains(mag),
                    "E4 선 플레이어 변경 시 메트로 경찰국·매그니토 조종권 이동");
            }

            // E5 나노 센티넬 기술 이탈 시 최대 체력 -4
            {
                Game g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", 32);
                Card host = g.NewCard("32026"); g.PutMinion(host);
                int baseHp = host.MaxHp;
                Card tech = g.NewCard("32170"); tech.Zone = Zone.Play; tech.Host = host;
                host.Attachments.Add(tech);
                // 잔존 근사 11 — +4는 MaxHp 게터 동적 보정이다. 옛 테스트는
                // 기본값에 +4를 직접 더한 뒤 장착까지 해 이중 계산(16)이 됐고,
                // 이탈 핸들러가 직접 깎는 옛 방식에 기대고 있었다. 실제 흐름대로
                // 장착으로만 +4를 받고, 떼어낸 뒤 이탈 검사를 부른다.
                Check(host.MaxHp == baseHp + 4, "E5 32170 장착 중 최대 체력 +4(동적 보정)",
                    host.MaxHp + "/" + baseHp);
                host.Attachments.Remove(tech); tech.Host = null;
                g.W6OnHpAttachmentDiscarded(tech, host);
                Check(host.MaxHp == baseHp, "E5 32170 이탈 시 최대 체력 되돌림",
                    host.MaxHp + "/" + baseHp);
            }

            // P1 일격 필살·기습! — 공격/저지 이벤트에도 제안
            {
                Game g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", 32);
                g.Form = Form.Hero;
                PutPlay(g, "32176");
                Card ev = g.NewCard("01005");
                ui.Chooser = p => 0;
                g.OfferEventBoost(ev);
                Check(g.EventDamageBonus == 3 && g.W6CoupEventOverkill &&
                      g.Play.All(c => c.Def.Code != "32176"),
                    "P1 일격 필살 — 공격 이벤트에 피해 +3·압살");
                g.EndEventBoost();
                Check(!g.W6CoupEventOverkill, "P1 이벤트 종료 후 압살 플래그 해제");
            }

            // P3 격파자 없음(조우 효과) — 아멜리아 보그트 무효, 대의 경유는 공개자 기준
            {
                Game g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", 32);
                g.Form = Form.Hero;
                Card amelia = g.NewCard("32160"); g.PutMinion(amelia);
                g.EncounterEffectDepth++;
                g.DefeatMinion(amelia);
                g.EncounterEffectDepth--;
                Check(!g.Identity.Confused, "P3 조우 효과 격파 시 격파자 혼란 없음");
                // 대의를 위한 열정: 교전 중 아콜라이트의 격파될 때 능력을 공개자 기준으로 해결
                Card sen = g.NewCard("32161"); g.PutMinion(sen);
                sen.EngagedWith = g.Active;
                ui.Chooser = p => 0;
                new ZealForTheCauseHandler().ResolveWhenRevealed(CardSystem.Runtime(g), g.NewCard("32164"));
                Check(g.Identity.Stunned, "P3+A3 대의 경유 세냐카 능력은 공개한 플레이어 기절");
            }

            // A1 자석 폭주 덱 소진 — 재섞기+가속
            {
                Game g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", 32);
                g.EncounterDeck.Clear();
                Card nonMag = g.NewCard("32165"); nonMag.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(nonMag);
                g.EncounterDiscard.Clear();
                Card magCard = g.NewCard("32154"); magCard.Zone = Zone.EncounterDiscard;
                g.EncounterDiscard.Add(magCard);
                int accelBefore = g.MainAccel;
                g.MainScheme.Counters = 2;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.W6PlaceMagnetCounter(1, "테스트");
                Check(g.MainAccel == accelBefore + 1 && g.EncounterDeck.Count > 0,
                    "A1 자석 폭주 덱 소진 시 재섞기+가속 토큰",
                    $"accel {accelBefore}->{g.MainAccel} deck {g.EncounterDeck.Count}");
            }

            // A2 본문 무효 — 투구 차단 해제
            {
                Game g = NewSetup(ui, "magneto", Difficulty.Normal, "acolytes", "colossus", 32);
                Card helmet = g.NewCard("32147"); helmet.Zone = Zone.Play; helmet.Host = g.Villain;
                g.Villain.Attachments.Add(helmet);
                Check(g.W6StatusBlocked(g.Villain, Status.Confused), "A2 투구 혼란 차단");
                g.VivianBlankedCards.Add(helmet);
                Check(!g.W6StatusBlocked(g.Villain, Status.Confused), "A2 투구 본문 무효면 혼란 차단 해제");
            }

            // 데이터 E6·번역
            Check(CardDatabase.Get("32153").TextEn.Contains("magnet counter"),
                "E6 32153 textEn magnet 복원");
            Check(CardDatabase.Get("32172b").Text.Contains("하수인") &&
                  !CardDatabase.Get("32172b").Text.Contains("하인"),
                "번역 32172b 하수인 오타 교정");
        }
    }
}
