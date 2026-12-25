using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간54 묶음2 — 확정 E7~E12 + 판단 P1~P3 (2026-12-25).
    /// P2(교체 승계)·P3(펜리르 Victory 없음)는 룰 인서트·원문 확인으로 현행 유지라
    /// 기대값을 잠그는 테스트만 둔다.
    /// </summary>
    public static partial class Program
    {
        private static Card S54BPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static Card S54BAttach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Owner = g.Active;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static Card S54BHand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static void S54BEncounterTop(Game g, params string[] codes)
        {
            g.EncounterDeck.Clear();
            foreach (string code in codes)
            {
                Card c = g.NewCard(code);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
            }
        }

        private static void CoreAuditSection54B20261225(StubUi ui)
        {
            Section("전수조사 구간54 묶음2 E7~E12·P1~P3 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── E7 사슬에 묶이다(55035): 자연 준비에서도 준비되지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card chain = g.NewCard("55035");
                Check(g.W99Attach(chain) && g.Identity.Exhausted && g.Identity.CannotReadyLocked,
                    "E7 사슬 장착: 아이덴티티 소진 + 준비 잠금");
                g.SyncTiedUpLocks();   // 다른 잠금 동기화가 사슬 잠금을 지우지 않는다
                Check(g.Identity.CannotReadyLocked, "E7 잠금 동기화 뒤에도 사슬 잠금 유지");
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.EndOfPlayerPhase();
                Check(g.Identity.Exhausted, "E7 플레이어 단계 끝 자연 준비에서도 준비되지 않음");
                g.W99DiscardAttachment(chain, "테스트");
                Check(!g.Identity.CannotReadyLocked, "E7 사슬을 버리면 준비 잠금 해제");
                g.Identity.Exhausted = false;
                Check(!g.Identity.Exhausted, "E7 잠금 해제 뒤에는 준비 가능");
            }

            // ── E8 그렌델(55038): 공격하지 않는 활성화에서는 덱을 버리지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                Card grendell = g.NewCard("55038");
                g.PutMinion(grendell, false);
                S54BEncounterTop(g, "55024", "55024", "55024", "01103");
                grendell.Status |= Status.Stunned;
                grendell.StunCards = 1;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.MinionAttack(grendell);
                Check(g.EncounterDeck.Count == 4 && g.Identity.Damage == 0 && !grendell.Stunned,
                    "E8 기절로 공격이 취소되면 조우 덱을 버리지 않음",
                    "deck=" + g.EncounterDeck.Count);

                // 일상 형태라 암약하는 경우도 마찬가지.
                g.Form = Form.AlterEgo; g.RecalcIdentity();
                int threatBefore = g.Threat;
                g.MinionAttack(grendell);
                Check(g.EncounterDeck.Count == 4 && g.Threat == threatBefore + 1,
                    "E8 일상 형태 암약에서는 덱을 버리지 않고 위협만 +1",
                    "deck=" + g.EncounterDeck.Count + " threat=" + g.Threat);

                // 실제로 공격하면 배반 3장만큼 +3 (기본 1 + 3 = 4).
                g.Form = Form.Hero; g.RecalcIdentity();
                g.MinionAttack(grendell);
                Check(g.EncounterDeck.Count == 1 && g.Identity.Damage == 4,
                    "E8 실제 공격에서는 배반 3장을 버리고 공격력 +3",
                    "deck=" + g.EncounterDeck.Count + " dmg=" + g.Identity.Damage);
            }

            // ── E9 거세지는 저항(55054): 히어로 기본 저지에 +4가 실제로 적용된다.
            {
                Game g = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card env = g.Play.First(c => c.Def.Code == "55054");
                env.Counters = 1;
                Card side = g.NewCard("55047");
                side.Zone = Zone.Play; side.Threat = 7;
                g.SideSchemes.Add(side);
                int thw = g.HeroThw;
                ui.Chooser = p => p.Title == "거세지는 저항" ? 0 : (p.Cancelable ? -1 : 0);
                g.HeroThwartTarget(side);
                Check(env.Counters == 0 && side.Threat == 7 - (thw + 4),
                    "E9 기본 저지: 카운터 소모 + 저지력+4만큼 위협 제거",
                    "thw=" + thw + " side=" + side.Threat);
            }

            // ── E10 비참한 로키(55032a): 카드 효과 공격에서도 활성화 난입 적용.
            {
                Game g = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear();
                g.Villain.Def = CardDatabase.Get("55032a");
                g.Villain.MaxHp = 15; g.Villain.Damage = 0;
                // 부스트 카드(01103 부스트 2)가 먼저 나눠지고, 그다음 맨 위 배반이
                // 난입으로 버려진다(빌런 단계 활성화와 같은 시점).
                S54BEncounterTop(g, "01103", "55024", "01103");
                ui.Chooser = p => p.Cancelable ? -1 : 0;   // 방어하지 않는다
                g.VillainAttacks("이야기와 거짓말");
                // 공격력 1 + 비참한 로키 +1 + 부스트 2 = 4
                Check(g.Identity.Damage == 4 && g.EncounterDeck.Count == 1,
                    "E10 카드 효과 공격: 덱 맨 위 배반을 버리고 공격 +1",
                    "dmg=" + g.Identity.Damage + " deck=" + g.EncounterDeck.Count +
                    " log=" + string.Join(" / ", g.Log.Skip(Math.Max(0, g.Log.Count - 12))));

                // 맨 위가 배반이 아니면 보정 없음(버리기는 한다).
                Game g2 = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Hand.Clear();
                g2.Villain.Def = CardDatabase.Get("55032a");
                g2.Villain.MaxHp = 15; g2.Villain.Damage = 0;
                S54BEncounterTop(g2, "01103", "01103", "01103");   // 부스트 2, 그다음 맨 위도 하수인
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g2.VillainAttacks("이야기와 거짓말");
                Check(g2.Identity.Damage == 3,
                    "E10 맨 위가 배반이 아니면 공격 보정 없음 (1+부스트2)",
                    "dmg=" + g2.Identity.Damage);
            }

            // ── E11 휠윈드 동료(55065): 위기로 막힌 메인 음모는 제거로 세지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card ally = S54BPlay(g, "55065");
                g.Threat = 3;
                Card crisis = g.NewCard("55045");   // [[위기]]
                crisis.Zone = Zone.Play; crisis.Threat = 2;
                g.SideSchemes.Add(crisis);
                Card side = g.NewCard("55021");
                side.Zone = Zone.Play; side.Threat = 2;
                g.SideSchemes.Add(side);
                ui.Chooser = p => p.Title == "휠윈드" ? 0 : (p.Cancelable ? -1 : 0);
                int bonus = g.W99AllyAttackBonus(ally);
                Check(g.Threat == 3 && crisis.Threat == 1 && side.Threat == 1 && bonus == 2,
                    "E11 위기 차단된 메인 음모는 세지 않고 실제 제거 2개만 +2",
                    "main=" + g.Threat + " bonus=" + bonus);
            }

            // ── E12 트릭스터 탱고(55060): 부스트 취소 시 압살 없음.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                Card tango = g.NewCard("55060");
                g.BoostCards.Clear();
                g.BoostCards.Add(tango);
                Check(g.EnemyAttackHasOverkill(g.Villain),
                    "E12 탱고 ★부스트: 이번 공격 압살");
                g.CancelBoostAbilityOf(tango);
                Check(!g.EnemyAttackHasOverkill(g.Villain),
                    "E12 부스트 능력이 취소되면 압살 없음");
                g.BoostCards.Clear();
            }

            // ── P1 유혹의 부름(55012): 강제 행동이라 낼 수 있으면 거절 불가.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.Hand.Clear(); g.Discard.Clear();
                Card call = S54BAttach(g, g.Identity, "55012");
                Card ev = S54BHand(g, "54015");   // 하나씩 비용 1 → 할인 뒤 0
                ui.Chooser = p =>
                {
                    if (p.Title.Contains("유혹의 부름")) return -1;   // 거절 시도
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.W99ForcedAction(call);
                Check(call.Exhausted && g.Discard.Contains(ev) && g.Villain.Damage == 2,
                    "P1 낼 수 있는 카드는 거절해도 강제 플레이됨",
                    "villain=" + g.Villain.Damage);

                // 할인 뒤에도 비용을 낼 수 없으면 아무 일 없이 넘어간다.
                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.Hand.Clear();
                Card call2 = S54BAttach(g2, g2.Identity, "55012");
                Card pricey = S54BHand(g2, "01005");   // 비용 3, 자원 없음
                int promptsBefore = ui.Prompts.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g2.W99ForcedAction(call2);
                Check(g2.Hand.Contains(pricey) &&
                      !ui.Prompts.Skip(promptsBefore).Any(p => p.Title.Contains("유혹의 부름")),
                    "P1 낼 수 있는 카드가 없으면 선택 창 없이 넘어감");
            }

            // ── P2 이야기와 거짓말(55051) 교체 승계: 룰 인서트대로 현행 유지.
            {
                Game g = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                string oldCode = g.Villain.Def.Code;
                Card focus = S54BAttach(g, g.Villain, "55034a");
                g.Villain.MaxHp = g.W99AvatarMaxHp();
                g.Villain.Damage = 3;
                g.Villain.Counters = 2;               // 분쇄 카운터
                g.Villain.Status |= Status.Tough;
                g.Villain.ToughCards = 1;
                g.W99SwapAvatar("이야기와 거짓말");
                Check(g.Villain.Def.Code != oldCode && g.Villain.Damage == 3 &&
                      g.Villain.Counters == 2 && g.Villain.Attachments.Contains(focus) &&
                      g.Villain.ToughCards == 1 && g.Villain.MaxHp == 17,
                    "P2 교체: 피해·분쇄 카운터·장착물·상태 승계, 집중 포함 최대 체력 17",
                    "code=" + g.Villain.Def.Code + " max=" + g.Villain.MaxHp);
                Check(g.W99SetAsideAvatars.Contains(oldCode),
                    "P2 교체된 옛 아바타는 따로 빼 둔 쪽으로 돌아감");
            }

            // ── P3 펜리르(55042): 원문에 Victory가 없어 승리 영역에 들어가지 않는다.
            {
                Game g = NewSetup(ui, "god_of_lies", Difficulty.Normal, "trickster_magic", "spider-man", 54);
                Check(!CardDatabase.Get("55042").HasVictory,
                    "P3 펜리르 데이터에 Victory 없음(원문 그대로)");
                Card fenris = g.NewCard("55042");
                g.PutMinion(fenris, false);
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.DealDamage(fenris, 99, false, "테스트");
                Check(!g.Minions.Contains(fenris) && g.EncounterDiscard.Contains(fenris) &&
                      !g.VictoryDisplay.Contains(fenris),
                    "P3 펜리르 격파: 승리 영역이 아니라 조우 버린 더미로");
            }

            ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
