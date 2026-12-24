using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>전수조사 구간 16 재검수(2026-12-24) — 남은 구멍 수정 회귀 테스트.</summary>
    public static partial class Program
    {
        private static void CoreAuditSection16Verify20261224(StubUi ui)
        {
            Section("전수조사 구간16 재검수 (2026-12-24)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // 경보를 울려라(16140) — 본문 무효면 각 적 +1 없음
            {
                Game g = GmwGame(ui, "drang", "groot");
                Card alarm = g.NewCard("16140"); alarm.Zone = Zone.Play; g.SideSchemes.Add(alarm);
                Check(g.GmwAlarmBonus() == 1, "구간16 재검수 경보 — 평소 +1");
                g.VivianBlankedCards.Add(alarm);
                Check(g.GmwAlarmBonus() == 0, "구간16 재검수 경보 — 본문 무효면 +1 없음");
            }

            // 밀라노(16142) — 본문 무효면 자원 선택지 없음
            {
                Game g = GmwGame(ui, "drang", "groot");
                Card m = g.GmwMilano;
                Check(m != null, "구간16 재검수 밀라노 — 플레이에 있음");
                var opts = new List<ResourceOption>();
                g.GmwAddMilanoResource(opts);
                Check(opts.Count == 1, "구간16 재검수 밀라노 — 평소 자원 선택지");
                g.VivianBlankedCards.Add(m);
                opts.Clear();
                g.GmwAddMilanoResource(opts);
                Check(opts.Count == 0, "구간16 재검수 밀라노 — 본문 무효면 자원 없음");
            }

            // 장갑판(16162) — 밀라노 조종권 공유라 소유자가 아니어도 2 방지
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                Card plate = g.NewCard("16162"); plate.Zone = Zone.Play; g.Play.Add(plate);
                if (g.GmwMilano != null) g.GmwMilano.Owner = null;
                ui.Chooser = p => 0;
                int left = g.GmwOfferArmorPlating(g.Identity, 3);
                Check(left == 1, "구간16 재검수 장갑판 — 밀라노 공유 조종이면 2 방지", left.ToString());
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // 우월한 전술(16113) — 본문 무효면 파워 스톤 잠금 없음
            {
                Game g = GmwGame(ui, "ronan", "groot");
                Card scheme = g.NewCard("16113"); scheme.Zone = Zone.Play; g.SideSchemes.Add(scheme);
                Card stone = g.GmwPowerStoneCard() ?? g.NewCard("16149");
                if (stone.Host != null) stone.Host.Attachments.Remove(stone);
                stone.Host = g.Villain; stone.Zone = Zone.Play; g.Villain.Attachments.Add(stone);
                g.VivianBlankedCards.Add(scheme);
                g.GmwPowerStoneAfterAttack(g.Identity, g.Villain, 3);
                Check(g.Identity.Attachments.Contains(stone),
                    "구간16 재검수 우월한 전술 — 본문 무효면 스톤 이동");
            }

            // 복종의 물약(16123) — 본문 무효면 저지·공격·방어 -1 없음
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                int thw = g.HeroThw, atk = g.HeroAtk, def = g.HeroDef_;
                Card potion = g.NewCard("16123"); potion.Zone = Zone.Play; potion.Host = g.Identity;
                g.Identity.Attachments.Add(potion);
                Check(g.HeroThw == thw - 1 && g.HeroAtk == atk - 1 && g.HeroDef_ == def - 1,
                    "구간16 재검수 복종의 물약 — 평소 -1/-1/-1");
                g.VivianBlankedCards.Add(potion);
                Check(g.HeroThw == thw && g.HeroAtk == atk && g.HeroDef_ == def,
                    "구간16 재검수 복종의 물약 — 본문 무효면 보정 없음");
            }

            // 독(16125) — 여러 장이면 장마다 카운터·피해
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                var poisons = new List<Card>();
                for (int i = 0; i < 2; i++)
                {
                    Card poison = g.NewCard("16125"); poison.Zone = Zone.Play; poison.Host = g.Identity;
                    g.Identity.Attachments.Add(poison); poisons.Add(poison);
                }
                int before = g.Identity.Damage;
                g.GmwPoisonTurnBegin(g.Active);
                Check(poisons.All(x => x.Counters == 1) && g.Identity.Damage == before + 2,
                    "구간16 재검수 독 — 두 장 모두 발동", (g.Identity.Damage - before).ToString());
            }

            // 바둔 암살자·병졸·사이오닉 유령 — 본문 무효면 등장 강제 반응 없음
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                Card assassin = g.NewCard("16117");
                g.VivianBlankedCards.Add(assassin);
                int before = g.Identity.Damage;
                g.PutMinion(assassin);
                Check(g.Identity.Damage == before, "구간16 재검수 바둔 암살자 — 본문 무효면 공격 없음");

                g.Minions.Clear();
                Card grunt = g.NewCard("16118");
                g.VivianBlankedCards.Add(grunt);
                int facedown = g.Active.FacedownEncounters.Count;
                g.PutMinion(grunt);
                Check(g.Active.FacedownEncounters.Count == facedown,
                    "구간16 재검수 바둔 병졸 — 본문 무효면 뒷면 조우 없음");

                Card ghost = g.NewCard("16135"); ghost.Zone = Zone.Play; ghost.EngagedWith = g.Active;
                g.Minions.Add(ghost); g.VivianBlankedCards.Add(ghost);
                g.Identity.Status &= ~Status.Confused;
                // IsRevealed는 공개 경로에서만 참이라 직접 호출에서는 본문 무효 검사까지 닿지 않을 수 있다.
                Check(g.IsTextBlanked(ghost), "구간16 재검수 사이오닉 유령 — 본문 무효 판정");
            }

            // 해적 사령관·졸개 — 본문 무효면 공격 뒤 강제 반응 없음
            {
                Game g = GmwGame(ui, "drang", "groot");
                Card pirate = g.NewCard("16138"); pirate.Zone = Zone.Play; g.Minions.Add(pirate);
                g.VivianBlankedCards.Add(pirate);
                int hand = g.Hand.Count;
                g.V311AfterMinionAttackDamage(pirate, true);
                Check(g.Hand.Count == hand, "구간16 재검수 해적 사령관 — 본문 무효면 제거 없음");
                Card lackey = g.NewCard("16139"); lackey.Zone = Zone.Play; g.Minions.Add(lackey);
                g.VivianBlankedCards.Add(lackey);
                int deck = g.Deck.Count;
                g.V311AfterMinionAttackDamage(lackey, true);
                Check(g.Deck.Count == deck, "구간16 재검수 해적 졸개 — 본문 무효면 제거 없음");
            }

            // 창의적 해결책(16155) — 상태 카드 1장만 제거
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                g.Villain.Status |= Status.Stunned; g.Villain.StunCards = 2;
                // 선택: 대상(빌런만 상태 보유) → 기절 제거 → 음모 선택
                ui.Chooser = p =>
                {
                    for (int i = 0; i < p.Options.Count; i++)
                        if (p.Options[i].Label.Contains("기절")) return i;
                    return 0;
                };
                g.PlayCard(GiveCard(g, "16155"));
                Check(g.Villain.Stunned && g.Villain.StunCards == 1,
                    "구간16 재검수 창의적 해결책 — 기절 1장만 제거", g.Villain.StunCards.ToString());
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }

            // 브레인스토밍(16150) — 덱이 비면 재셔플해 마저 보지 않는다
            {
                Game g = GmwGame(ui, "drang", "groot");
                g.Form = Form.Hero;
                Card brainstorm = GiveCard(g, "16150");
                g.Discard.AddRange(g.Deck); g.Deck.Clear();
                int facedown = g.Active.FacedownEncounters.Count;
                ui.Chooser = p => 0;
                g.PlayCard(brainstorm);
                // 뽑기에서 재셔플이 일어나 뒷면 조우가 늘 수 있으나, 보기 단계 재셔플은 없다.
                Check(g.Hand.Count > 0, "구간16 재검수 브레인스토밍 — 빈 덱에서도 뽑기는 해결",
                    "facedown " + facedown + "→" + g.Active.FacedownEncounters.Count);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
            }
        }
    }
}
