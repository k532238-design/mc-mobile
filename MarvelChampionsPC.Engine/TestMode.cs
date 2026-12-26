using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 인게임 🧪 테스트 모드 — 신규 카드와 빌런 효과를 즉시 확인하기 위한 조작 도구.
    /// 모드를 끄면 일반 게임과 완전히 동일하게 동작한다(이 클래스의 값은 테스트 중에만 쓰인다).
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>테스트 모드가 켜져 있는가.</summary>
        public bool TestMode { get; set; }

        /// <summary>무한 자원 — 손패 카드 비용을 0으로 처리한다.</summary>
        public bool TestFreePlay { get; set; }

        private static bool Matches(CardDef d, string query)
        {
            if (d == null) return false;
            if (string.IsNullOrWhiteSpace(query)) return true;
            string q = query.Trim().ToLowerInvariant();
            return (d.Ko ?? "").ToLowerInvariant().Contains(q)
                || (d.En ?? "").ToLowerInvariant().Contains(q)
                || (d.Code ?? "").ToLowerInvariant().Contains(q)
                || (d.Traits ?? "").ToLowerInvariant().Contains(q);
        }

        /// <summary>내 카드(플레이어가 쓸 수 있는 카드) 검색.</summary>
        public List<CardDef> SearchPlayerCards(string query)
        {
            var list = new List<CardDef>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Faction == Faction.Encounter) continue;
                if (d.Kind == CardType.Villain || d.Kind == CardType.MainScheme || d.Kind == CardType.SideScheme ||
                    d.Kind == CardType.Minion || d.Kind == CardType.Treachery || d.Kind == CardType.Attachment ||
                    d.Kind == CardType.Environment || d.Kind == CardType.Obligation ||
                    d.Kind == CardType.Hero || d.Kind == CardType.AlterEgo) continue;
                if (Matches(d, query)) list.Add(d);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
            return list;
        }

        /// <summary>조우 카드(하수인·부가 음모·배반·장착·의무) 검색.</summary>
        public List<CardDef> SearchEncounterCards(string query)
        {
            var list = new List<CardDef>();
            foreach (CardDef d in CardDatabase.All.Values)
            {
                if (d.Kind != CardType.Minion && d.Kind != CardType.SideScheme && d.Kind != CardType.Treachery &&
                    d.Kind != CardType.Attachment && d.Kind != CardType.Obligation) continue;
                if (Matches(d, query)) list.Add(d);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
            return list;
        }

        /// <summary>카드를 만들어 손패에 넣는다.</summary>
        public Card TestAddToHand(string code)
        {
            if (!CardDatabase.All.ContainsKey(code)) return null;
            Card c = NewCard(code);
            c.Zone = Zone.Hand;
            EnterHand(Active, c);
            Say($"[테스트] {Josa.Eul(c.Name)} 손패에 넣습니다.");
            Ui.Refresh();
            return c;
        }

        /// <summary>카드 1장(또는 여러 장) 뽑기.</summary>
        public void TestDraw(int count = 1)
        {
            DrawToHand(Math.Max(1, count));
            Ui.Refresh();
        }

        /// <summary>히어로와 동료 모두 준비(소진 해제).</summary>
        public void TestReadyAll()
        {
            if (Identity != null) Identity.Exhausted = false;
            foreach (Card c in Play) c.Exhausted = false;
            foreach (Card m in Minions) m.Exhausted = false;
            if (Villain != null) Villain.Exhausted = false;
            Say("[테스트] 모든 캐릭터를 준비시킵니다.");
            Ui.Refresh();
        }

        /// <summary>빌런 체력 ±. 양수는 치료, 음수는 피해.</summary>
        public void TestVillainHp(int delta)
        {
            if (Villain == null) return;
            if (delta < 0) DealDamage(Villain, -delta, false, "테스트 모드");
            else Heal(Villain, Math.Min(delta, Villain.Damage));
            Ui.Refresh();
        }

        /// <summary>히어로 체력 ±. 양수는 치료, 음수는 피해.</summary>
        public void TestHeroHp(int delta)
        {
            if (Identity == null) return;
            if (delta < 0) DealDamage(Identity, -delta, false, "테스트 모드");
            else Heal(Identity, Math.Min(delta, Identity.Damage));
            Ui.Refresh();
        }

        /// <summary>메인 음모 위협 ±.</summary>
        public void TestThreat(int delta)
        {
            if (MainScheme == null) return;
            if (delta < 0) RemoveThreat(MainScheme, -delta, "테스트 모드");
            else PlaceThreat(MainScheme, delta, "테스트 모드", false);
            Ui.Refresh();
        }

        /// <summary>상태이상(기절·혼란·강인함) 부여/해제.</summary>
        public void TestSetStatus(Card target, Status status, bool add)
        {
            if (target == null) return;
            if (add) target.Status |= status;
            else
            {
                target.Status &= ~status;
                if ((status & Status.Tough) != 0) target.ToughCards = 0;   // v3.5 — 다중 강인함도 모두 해제
            }
            Say($"[테스트] {target.Name} — {status} {(add ? "부여" : "해제")}");
            Ui.Refresh();
        }

        /// <summary>
        /// v3.10 — 테스트 모드 '게임 승리'. 실제 Win() 경로를 그대로 타므로 캠페인 진행·해금·보상 선택이
        /// 일반 승리와 똑같이 처리된다(진행도·캠페인 기록 포함).
        /// </summary>
        public void TestWin()
        {
            if (GameEnded) return;
            Say("[테스트] 게임 승리");
            Win(Scenario != null ? Scenario.Ko + " — 테스트 모드 승리" : "테스트 모드 승리");
            Ui.Refresh();
        }

        /// <summary>v3.10 — 테스트 모드 '게임 패배'. 실제 Lose() 경로를 그대로 탄다.</summary>
        public void TestLose()
        {
            if (GameEnded) return;
            Say("[테스트] 게임 패배");
            Lose("테스트 모드 — 게임 패배");
            Ui.Refresh();
        }

        /// <summary>빌런 단계를 즉시 다음 단계로.</summary>
        public void TestAdvanceVillain()        {
            if (Villain == null || GameEnded) return;
            Villain.Damage = Villain.MaxHp;
            Say("[테스트] 빌런 단계를 즉시 진행합니다.");
            // v3.6 — 타워 디펜스는 두 빌런 규칙(체력 0 유지 → 함께 격파)을 탄다.
            if (IsTowerDefense && IsCrewVillain(Villain)) TdVillainDefeated(Villain);
            else VillainDefeated();
            Ui.Refresh();
        }

        /// <summary>지정한 조우 카드를 지금 공개한다(효과까지 처리).</summary>
        public Card TestRevealEncounter(string code)
        {
            if (!CardDatabase.All.ContainsKey(code)) return null;
            EncounterDeck.RemoveAll(c => c.Def.Code == code);
            Card c = NewCard(code);
            c.Zone = Zone.EncounterDeck;
            EncounterDeck.Insert(0, c);
            Say($"[테스트] 조우 카드 {Josa.Eul(c.Name)} 공개합니다.");
            RevealEncounterCard("테스트 모드");
            Ui.Refresh();
            return c;
        }

        /// <summary>하수인을 바로 플레이 영역에 소환한다.</summary>
        public Card TestSpawnMinion(string code)
        {
            if (!CardDatabase.All.ContainsKey(code)) return null;
            CardDef def = CardDatabase.Get(code);
            if (def.Kind != CardType.Minion) return null;
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            c.MaxHp = def.Hp;
            PutMinion(c);
            Ui.Refresh();
            return c;
        }

        /// <summary>부가 음모를 바로 플레이 영역에 공개한다.</summary>
        public Card TestSpawnSideScheme(string code)
        {
            if (!CardDatabase.All.ContainsKey(code)) return null;
            CardDef def = CardDatabase.Get(code);
            if (def.Kind != CardType.SideScheme) return null;
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            PutSideScheme(c, "테스트 모드");
            Ui.Refresh();
            return c;
        }

        /// <summary>빌런에게 장착 카드를 붙인다.</summary>
        public Card TestAttachVillain(string code)
        {
            if (!CardDatabase.All.ContainsKey(code)) return null;
            CardDef def = CardDatabase.Get(code);
            if (def.Kind != CardType.Attachment) return null;
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            AttachEncounter(c);
            Ui.Refresh();
            return c;
        }

        /// <summary>테스트 모드 상태 요약(패널에 표시).</summary>
        public string TestSummary()
        {
            string villain = Villain != null
                ? $"{Math.Max(0, Villain.MaxHp - Villain.Damage)}/{Villain.MaxHp}"
                : "-";
            string hero = Identity != null
                ? $"{Math.Max(0, Identity.MaxHp - Identity.Damage)}/{Identity.MaxHp}"
                : "-";
            string extra = IsRiskyBusiness ? $" · 악명 {Infamy} · 광기 {Madness}" : "";
            return $"빌런 HP {villain} · 히어로 HP {hero} · 위협 {Threat}/{MainSchemeMax} · 드론 {Drones.Count}" + extra;
        }
    }
}
