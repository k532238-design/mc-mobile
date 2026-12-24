using System;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 전수조사 구간 10(블랙 위도우·닥터 스트레인지) 킵 수정 회귀 테스트.
    /// 확정 오류 3 · 판단 1~6 · 근사 1~3 · 번역·데이터 1.
    /// </summary>
    public static partial class Program
    {
        private static void CoreAuditSection10Keep20261224(StubUi ui)
        {
            Section("전수조사 구간10 후속 킵 (2026-12-24)");
            ui.MultiChooser = null;
            ui.PayOverride = null;

            // 확정1·번역1. 첩보술(08018) — 없는 "플레이어당 최대 1장" 제한 제거
            {
                var def = CardDatabase.Get("08018");
                Check(!def.MaxOnePerPlayer && !def.Text.Contains("플레이어당 최대 1장"),
                    "첩보술: 플레이어당 제한 없음(데이터·한글 본문)",
                    def.MaxOnePerPlayer + " / " + def.Text);
            }

            // 확정2. 필사의 방어(09015) — 형태 유전(05001a)이 공용 결제 훅으로 한 번만 제시된다
            {
                Game g = NewSetup(ui, "mutagen_formula", Difficulty.Normal, "goblin_gimmicks", "ms-marvel");
                g.Form = Form.Hero;
                g.Minions.Clear();
                Card dd = GiveCard(g, "09015");
                ui.Prompts.Clear();
                bool ddUsed = false;
                ui.Chooser = p =>
                {
                    if (p.Title == "형태 유전") return 0;
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "09015");
                    if (pick >= 0 && !ddUsed) { ddUsed = true; return pick; }
                    return p.Cancelable ? -1 : 0;
                };
                int defense = g.OfferDefenseBoosts(1);
                Check(defense == 3 && g.Hand.Contains(dd) && g.Identity.Exhausted
                      && ui.Prompts.Count(p => p.Title == "형태 유전") == 1,
                    "필사의 방어: 형태 유전 한 번만 제시·손으로 반환",
                    "defense=" + defense + " morph=" + ui.Prompts.Count(p => p.Title == "형태 유전"));
            }

            // 확정3. 레비테이션 망토(09009)·묠니르(06009) — HasTrait 직접 검사에도 비행 반영
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
                g.Form = Form.Hero;
                Card cloak = g.NewCard("09009"); cloak.Zone = Zone.Play; g.Play.Add(cloak);
                Check(g.HasTrait(g.Identity, "Aerial") && g.GetTraits(g.Identity).Contains("Aerial")
                      && g.Wave1BAerial,
                    "레비테이션 망토: HasTrait·특성 목록에 비행 반영");
                g.Wave1BlankTextThisPhase(cloak);
                Check(!g.HasTrait(g.Identity, "Aerial") && !g.Wave1BAerial,
                    "레비테이션 망토: 본문 무효면 비행도 꺼짐");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "thor");
                g2.Form = Form.Hero;
                Card mjolnir = g2.NewCard("06009"); mjolnir.Zone = Zone.Play; g2.Play.Add(mjolnir);
                Check(g2.HasTrait(g2.Identity, "Aerial"), "묠니르: HasTrait에 비행 반영");
            }

            // 판단1a. 공중 곡예(08006) — 부스트 여러 장이면 취소할 카드를 고른다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                Card acro = g.NewCard("08006"); acro.Zone = Zone.Play; g.Play.Add(acro);
                Card b1 = g.NewCard("01122");   // 부스트 아이콘 1
                Card b2 = g.NewCard("01124");   // 부스트 아이콘 2
                g.BoostCards.Clear(); g.BoostCards.Add(b1); g.BoostCards.Add(b2);
                int villainDmg = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    // 카드 고르기 창(선택지에 카드 이름·아이콘 수)에서 두 번째 카드(아이콘 2) 선택
                    if (p.Options.Any(o => o.Label != null && o.Label.Contains("취소 + 빌런"))) return 1;
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "08006");
                    if (pick >= 0) return pick;
                    if (p.Title == "공중 곡예") return 0;   // 사용 여부 창
                    return p.Cancelable ? -1 : 0;
                };
                int icons = g.OfferWave1BBoostInterrupt(3, b1, false);
                Check(icons == 1 && g.Villain.Damage == villainDmg + 2,
                    "공중 곡예: 고른 카드 아이콘 2개 취소·빌런 피해 2",
                    "icons=" + icons + " dmg=" + (g.Villain.Damage - villainDmg));
            }

            // 판단1b. 목표 확보(08024) — 고른 카드의 ★능력만 취소, 다른 카드는 해결된다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                Card target = g.NewCard("08024"); target.Zone = Zone.Play; g.Play.Add(target);
                Card b1 = g.NewCard("01154");   // ★: 조종 캐릭터 각각 피해 1
                Card b2 = g.NewCard("01121");   // ★: 무기 상인을 교전 상태로 놓음
                g.BoostCards.Clear(); g.BoostCards.Add(b1); g.BoostCards.Add(b2);
                int idDmg = g.Identity.Damage;
                ui.Chooser = p =>
                {
                    if (p.Title == "목표 확보") return 0;   // 충격 폭발 선택
                    int pick = p.Options.FindIndex(o => o.Tag is ReactionOffer ro && ro.Code == "08024");
                    if (pick >= 0) return pick;
                    return p.Cancelable ? -1 : 0;
                };
                g.OfferWave1BBoostInterrupt(0, b1, false);
                Check(g.BoostAbilityCanceled(b1) && !g.BoostAbilityCanceled(b2),
                    "목표 확보: 고른 카드만 취소 표시");
                g.ResolveBoostEffects(false);
                Check(g.Identity.Damage == idDmg && g.Minions.Any(m => m.Def.Code == "01121"),
                    "목표 확보: 취소된 ★는 해결 안 되고 다른 ★는 해결됨",
                    "idDmg=" + g.Identity.Damage + " minions=" + g.Minions.Count);
            }

            // 판단2. 국면 전환(09016) — 기절이면 치료 비용도 지불하지 않는다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
                g.Form = Form.Hero;
                g.Identity.Damage = 3;
                g.Identity.Status |= Status.Stunned;
                int villainDmg = g.Villain.Damage;
                Card ev = GiveCard(g, "09016");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.PlayCard(ev);
                Check(g.Identity.Damage == 3 && g.Villain.Damage == villainDmg
                      && !g.Identity.Stunned && g.Discard.Contains(ev),
                    "국면 전환: 기절 시 치료·피해 없이 기절만 제거",
                    "id=" + g.Identity.Damage + " villain=" + g.Villain.Damage);
            }

            // 판단3. 감시팀(08016) — 음모 선택을 취소하면 소진·카운터 소모 없음
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                g.Play.Clear();
                g.Threat = 4;
                Card side = g.NewCard("01116a"); side.Zone = Zone.Play; side.Threat = 2;
                g.SideSchemes.Add(side);
                Card watch = g.NewCard("08016"); watch.Zone = Zone.Play; g.Play.Add(watch);
                ui.Chooser = p => -1;   // 음모 선택 취소
                g.ActivateCard(watch);
                Check(watch.Counters == 3 && !watch.Exhausted && g.Threat == 4,
                    "감시팀: 선택 취소 시 카운터·소진 소모 없음",
                    watch.Counters + "/" + watch.Exhausted + "/" + g.Threat);
            }

            // 판단4. 의료팀(09018) — 피해 0인 동료도 치료 대상으로 고를 수 있다
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
                g.Form = Form.Hero;
                g.Play.Clear();
                Card ally = g.NewCard("01076"); ally.Zone = Zone.Play; g.Play.Add(ally);
                Card med = g.NewCard("09018"); med.Zone = Zone.Play; g.Play.Add(med);
                ui.Chooser = p =>
                {
                    int pick = p.Options.FindIndex(o => o.Label != null && o.Label.Contains(ally.Name));
                    return pick >= 0 ? pick : 0;
                };
                g.ActivateCard(med);
                Check(med.Counters == 2 && med.Exhausted,
                    "의료팀: 피해 0 동료를 골라 발동 가능(카운터 소모)",
                    med.Counters + "/" + med.Exhausted);
            }

            // 판단5. 신속 대응(08031) — 격파된 동료 주인의 것만 제시된다
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid", "spider-man");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                PutPlayFor(g, p1, "08031");
                Card ally = PutPlayFor(g, p2, "01075");
                ui.Prompts.Clear();
                ui.Chooser = p => 0;
                using (g.As(p2)) g.DefeatAlly(ally);
                Check(!ui.Prompts.Any(p => p.Title == "신속 대응") && p2.Discard.Contains(ally),
                    "신속 대응: 다른 플레이어 동료 격파에는 제시 안 됨");

                PutPlayFor(g, p2, "08031");
                Card ally2 = PutPlayFor(g, p2, "01075");
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "신속 대응" ? 0 : (p.Cancelable ? -1 : 0);
                using (g.As(p1)) g.DefeatAlly(ally2);   // 지금 플레이어는 P1이어도 주인 P2에게 제시
                Check(ui.Prompts.Any(p => p.Title == "신속 대응")
                      && p2.Play.Contains(ally2) && ally2.Damage == 1,
                    "신속 대응: 동료 주인에게 제시돼 피해 1로 복귀",
                    "play=" + p2.Play.Contains(ally2) + " dmg=" + ally2.Damage);
            }

            // 판단6a. 위도우의 이빨(08010) — 다른 플레이어 필드에서도 반응
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "bwid");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                p1.Form = Form.Hero; p2.Form = Form.Hero;
                Card bite = PutPlayFor(g, p2, "08010");
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play; g.Minions.Add(minion);
                ui.Chooser = p => p.Title == "위도우의 이빨" ? 0 : (p.Cancelable ? -1 : 0);
                using (g.As(p1)) g.OfferPreparationMinionEnter(minion);
                Check(minion.Damage == 2 && minion.Stunned && p2.Discard.Contains(bite),
                    "위도우의 이빨: 다른 플레이어 필드에서 피해 2+기절",
                    minion.Damage + "/" + minion.Stunned);
            }

            // 판단6b·근사3. 퀘이크(08012) — 전 플레이어 순회 공용 메서드
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "bwid");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                Card quake = PutPlayFor(g, p2, "08012");
                Card minion = g.NewCard("01101"); minion.Zone = Zone.Play; g.Minions.Add(minion);
                ui.Chooser = p => p.Title == "퀘이크" ? 0 : (p.Cancelable ? -1 : 0);
                using (g.As(p1)) g.OfferQuakeAfterMinionSchemes(minion);
                Check(minion.Damage == 2 && quake.Exhausted,
                    "퀘이크: 다른 플레이어 필드에서 피해 2",
                    minion.Damage + "/" + quake.Exhausted);
            }

            // 판단6c. 방첩(08017) — 다른 플레이어 필드에서도 난입
            {
                Game g = NewDuo(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", "bwid");
                var p1 = g.Players[0]; var p2 = g.Players[1];
                Card ci = PutPlayFor(g, p2, "08017");
                int threat = g.Threat;
                ui.Chooser = p => p.Title == "방첩" ? 0 : (p.Cancelable ? -1 : 0);
                using (g.As(p1)) g.PlaceThreat(g.MainScheme, 5, "테스트");
                Check(g.Threat == threat + 2 && p2.Discard.Contains(ci),
                    "방첩: 다른 플레이어 필드에서 위협 3 방지",
                    threat + "→" + g.Threat);
            }

            // 근사1a. 매복(13017) 해결 뒤 위도우메이커·합성 슈트 통지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                g.Identity.Exhausted = true;
                Card lie = g.NewCard("13017"); lie.Zone = Zone.Play; g.Play.Add(lie);
                Card suit = g.NewCard("08009"); suit.Zone = Zone.Play; g.Play.Add(suit);
                Card minion = g.NewCard("01129"); minion.Zone = Zone.Play;
                minion.EngagedWith = g.Active; g.Minions.Add(minion);
                int villainDmg = g.Villain.Damage;
                ui.Chooser = p =>
                {
                    if (p.Title == "매복" || p.Title == "위도우메이커" || p.Title == "합성 슈트") return 0;
                    int pick = p.Options.FindIndex(o => o.Label != null && o.Label.Contains(g.Villain.Name));
                    if (pick >= 0) return pick;
                    return p.Cancelable ? -1 : 0;
                };
                g.V192OnMinionEnter(minion);
                Check(minion.Damage == 3 && g.Villain.Damage == villainDmg + 1 && !g.Identity.Exhausted,
                    "매복: 해결 뒤 위도우메이커 피해 1·합성 슈트 준비",
                    "minion=" + minion.Damage + " villain=" + g.Villain.Damage
                    + " exhausted=" + g.Identity.Exhausted);
            }

            // 근사1b. 마스터 플랜(50058) 자체와 웨이브9 준비 카드 모두 통지
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "bwid");
                g.Form = Form.Hero;
                Card plan = g.NewCard("50058"); plan.Zone = Zone.Play; g.Play.Add(plan);
                Card prep = g.NewCard("50051"); prep.Zone = Zone.Play; g.Play.Add(prep);
                ui.Prompts.Clear();
                ui.Chooser = p => p.Title == "마스터 플랜" ? 0 : (p.Cancelable ? -1 : 0);
                g.W91DiscardPreparation(prep, g.Active);
                Check(g.Hand.Contains(prep) && g.Discard.Contains(plan)
                      && ui.Prompts.Count(p => p.Title == "위도우메이커") == 2,
                    "마스터 플랜: 준비 카드 2장 해결 모두 위도우메이커 제시",
                    "widow=" + ui.Prompts.Count(p => p.Title == "위도우메이커"));
            }

            // 근사2. 침착함(09020) — 제시·소진·드로우(특수 방어 분기 연결은 코드 대조)
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "doctor-strange");
                g.Form = Form.Hero;
                Card uf = g.NewCard("09020"); uf.Zone = Zone.Play; g.Play.Add(uf);
                int hand = g.Hand.Count;
                ui.Chooser = p => p.Title == "침착함" ? 0 : (p.Cancelable ? -1 : 0);
                g.OfferWave1BUnflappable();
                Check(uf.Exhausted && g.Hand.Count == hand + 1,
                    "침착함: 소진해 카드 1장",
                    uf.Exhausted + "/" + hand + "→" + g.Hand.Count);
            }
        }
    }
}
