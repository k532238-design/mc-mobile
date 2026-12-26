using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.3 — 사악한 동기 시나리오 5종의 준비와 진행.
    /// 원작 룰북(mc27)의 SETUP · Special · Ambush! · 글라이더/활성 카운터 규칙을 그대로 옮겼다.
    /// 캠페인 지시는 SmCampaign.cs.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>SM 시나리오 5종 준비 — RunScenarioSetup 에서 한 번 부른다.</summary>
        private void RunSmScenarioSetup()
        {
            if (!IsSm || Scenario == null) return;
            switch (SmKey)
            {
                case "sandman": SmSetupSandman(); break;
                case "venom": SmSetupVenom(); break;
                case "mysterio": SmSetupMysterio(); break;
                case "sinister_six": SmSetupSinisterSix(); break;
                case "venom_goblin": SmSetupVenomGoblin(); break;
            }
            SmCampaignSetup();
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 1. 샌드맨

        private void SmSetupSandman()
        {
            Card city = SmPutEnvironment("27065", "셋업", 4);
            SmCityStreets = city;
            Say("셋업: 도시의 거리를 찾아 플레이 영역에 놓고 모래 카운터 4개를 놓습니다.");
            Ui.Animate(AnimKind.Banner, null, "도시의 거리!");
            Ui.Refresh();
            // 시나리오 구성 전수조사 구간5 — 전문가 시작 빌런 샌드맨 (II)의 '공개될 때'는
            // 도시의 거리가 놓인 뒤에 해결한다(Game.RunScenarioSetup에서 미뤄 둔 것).
            if (Setup != null && Setup.Difficulty == Difficulty.Expert && Villain != null && !GameEnded)
                OnVillainRevealed(Villain);
        }

        /// <summary>샌드맨의 공격 — 간접 피해, 아이덴티티가 피해를 받으면 밀려드는 모래.
        /// preventAllDamage는 모킹버드(04004) 예약이 확정된 경우로, 공격은 진행되되
        /// 간접 피해만 전부 방지된다(밀려드는 모래도 피해가 없어 발동하지 않는다).</summary>
        public void SmSandmanAttack(int amount, string source, bool preventAllDamage = false)
        {
            if (amount <= 0) return;
            Say($"{source}: 모래 폭격 — 공격이 간접 피해 {amount}점을 줍니다.");
            int before = Identity != null ? Identity.Damage : 0;
            if (preventAllDamage)
                Say($"모킹버드: 이 공격의 간접 피해 {amount}점을 전부 방지합니다.");
            else
                AssignIndirectAttackDamage(amount, source + " (모래 폭격)", Villain);   // 구간22 재검수 E7
            bool took = Identity != null && Identity.Damage > before;
            if (took && !GameEnded) SmSurgingSands("모래 폭격");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 2. 베놈

        private void SmSetupVenom()
        {
            Card tower = SmPutEnvironment("27077a", "셋업");
            SmBellTower = tower;
            Say("셋업: 종탑을 [고요] 면으로 플레이 영역에 놓습니다. (종소리 카운터 0)");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 3. 미스테리오

        private void SmSetupMysterio()
        {
            int n = PlayerCount;
            Say($"셋업: 변화하는 환영 하수인 {n}장을 각 플레이어와 교전하는 상태로 놓습니다.");
            for (int i = 0; i < n; i++)
            {
                PlayerState p = i < Players.Count ? Players[i] : Active;
                Card m = TakeFromEncounter("27091");
                if (m == null)
                {
                    m = NewCard("27091");
                    m.Zone = Zone.EncounterDeck;
                }
                using (As(p))
                {
                    PutMinion(m, false);   // v3.15.8 — 셋업: 놓기
                    m.EngagedWith = p;
                }
                if (GameEnded) return;
            }
            if (EncounterDeck.Count > 0) Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 4. 시니스터 식스

        private void SmSetupSinisterSix()
        {
            CrewVillains.Clear();
            CrewUnderVillains.Clear();
            VillainStage = 0;
            var pool = new List<string>(Scenario.Villains(Setup.Difficulty));
            // 무작위로 플레이어 수 + 1명.
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            int take = Math.Min(pool.Count, PlayerCount + 1);
            for (int i = 0; i < take; i++)
            {
                Card v = NewCard(pool[i]);
                v.Zone = Zone.Play;
                v.MaxHp = v.Def.Hp * PlayerCount;
                if (v.Def.ToughOnEntry) v.Status |= Status.Tough;
                CrewVillains.Add(v);
            }
            // 활성화 순서가 가장 낮은 빌런에 활성 카운터.
            int active = 0;
            for (int i = 1; i < CrewVillains.Count; i++)
                if (SmActivationOrder(CrewVillains[i]) < SmActivationOrder(CrewVillains[active])) active = i;
            ActiveCrewIndex = active;
            Villain = CrewVillains[active];
            for (int i = 0; i < pool.Count; i++)
            {
                if (i < take) continue;
                Card v = NewCard(pool[i]);
                v.Zone = Zone.SetAside;
                SetAside.Add(v);
            }
            // 끝의 빛 — 함정! 면으로 플레이. 시작 위협 10 + 방해 10[per_hero].
            Card light = NewCard("27102a");
            light.Zone = Zone.Play;
            light.Threat = light.Def.BaseThreat + SideSchemeHinderThreat(light);   // v3.15.9 — 10 + 10×인원
            SideSchemes.Add(light);
            SmLightAtTheEnd = light;
            Say($"셋업: 시니스터 식스 {take}명을 무작위로 플레이 영역에 놓습니다. (따로 놓인 빌런 {pool.Count - take}명)");
            foreach (Card v in CrewVillains)
                Say($"  {v.Name} — HP {v.MaxHp}, 공격 {v.Def.Atk}, 활성화 순서 {SmActivationOrder(v)}");
            Say($"활성 카운터: {Villain.Name}");
            Say($"끝의 빛 (함정!) — 위협 {light.Threat} (시작 {light.Def.BaseThreat} + 방해 10×{PlayerCount}) · 영속 · 탈출해야 승리");
            Ui.Animate(AnimKind.BigBanner, null, "시니스터 식스!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
        }

        public Card SmLightAtTheEnd { get; private set; }

        /// <summary>시니스터 식스 — 빌런이 활성화하려 할 때 플레이 영역에 빌런이 없으면 매복!.</summary>
        public void SmSinisterSixBeforeVillainActivation()
        {
            if (!IsSinisterSix) return;
            if (CrewVillains.Count == 0)
            {
                Say("빌런이 없습니다 — 메인 음모의 매복! 능력을 해결합니다.");
                SmAmbush("사악한 동기화 (매복!)");
            }
        }

        /// <summary>시니스터 식스 — 활성 빌런이 공격해 피해를 준 뒤 활성 카운터 이동.</summary>
        public void SmSinisterSixAfterAttack(Card villain, bool dealt)
        {
            if (!IsSinisterSix || villain == null || !dealt || GameEnded) return;
            string code = villain.Def.Code;
            switch (code)
            {
                case "27094":   // 닥터 옥토퍼스 — 음모 각각에 위협 1
                    Say("닥터 옥토퍼스: 음모 각각에 위협 1");
                    SmThreatOnEachScheme(1, "닥터 옥토퍼스");
                    break;
                case "27095":   // 일렉트로 — 덱 위 7장 버리기
                    Say("일렉트로: 덱 맨 위에서 카드 7장을 버립니다.");
                    DiscardTopCards(7, "일렉트로");
                    break;
                case "27096":   // 홉고블린 — 간접 피해 2
                    Say("홉고블린: 간접 피해 2점");
                    AssignDamage(2, "홉고블린");
                    break;
                case "27097":   // 사냥꾼 크레이븐 — 업그레이드/서포트 1장 버리기
                    {
                        // 구간26 근사 A3 — 아이덴티티·동료에 장착된 업그레이드도 후보에 포함한다.
                        var targets = HoodControlledCards(CardType.Upgrade, CardType.Support).Where(c => !c.Def.Permanent).ToList(); // 영속 제외
                        if (targets.Count == 1) { Say($"사냥꾼 크레이븐: {Josa.Eul(targets[0].Name)} 버립니다."); DiscardFromPlay(targets[0], "사냥꾼 크레이븐"); }
                        else if (targets.Count > 1)
                        {
                            Card pick = PickCharacter("사냥꾼 크레이븐 — 버릴 카드", targets, true);
                            if (pick != null) DiscardFromPlay(pick, "사냥꾼 크레이븐");
                        }
                        else Say("사냥꾼 크레이븐: 버릴 업그레이드·서포트가 없습니다.");
                    }
                    break;
                case "27098":   // 스콜피온 — 캐릭터 1장 기절
                    {
                        var chars = new List<Card>();
                        if (Identity != null) chars.Add(Identity);
                        chars.AddRange(Play.Where(c => c.Def.Kind == CardType.Ally));
                        if (chars.Count == 1) AddStatus(chars[0], Status.Stunned, "기절");
                        else if (chars.Count > 1)
                        {
                            Card pick = PickCharacter("스콜피온 — 기절", chars, true);
                            if (pick != null) { Say($"스콜피온: {Josa.Eul(pick.Name)} 기절시킵니다."); AddStatus(pick, Status.Stunned, "기절"); }
                        }
                    }
                    break;
                case "27099":   // 벌처 — 손에서 카드 1장
                    if (Hand.Count == 1) { DiscardFromHand(Hand[0], "벌처"); }
                    else if (Hand.Count > 1)
                    {
                        Card pick = PickCharacter("벌처 — 버릴 카드", new List<Card>(Hand), true);
                        if (pick != null) DiscardFromHand(pick, "벌처");
                    }
                    break;
            }
            if (GameEnded) return;
            SmMoveActiveCounter(villain.Def.Ko + "의 공격");
        }

        /// <summary>음모 각각(플레이 영역의 메인 음모 + 부가 음모)에 위협.</summary>
        public void SmThreatOnEachScheme(int amount, string source)
        {
            if (IsVenomGoblin)
            {
                for (int i = 0; i < SmMains.Count; i++) SmAddThreat(i, amount, source);
                foreach (Card s in SideSchemes.ToList())
                {
                    if (GameEnded) return;
                    if (s.Def.Kind == CardType.SideScheme) PlaceThreat(s, amount, source);
                }
                return;
            }
            PlaceThreat(MainScheme, amount, source);
            foreach (Card s in SideSchemes.ToList())
            {
                if (GameEnded) return;
                if (s.Def.Kind != CardType.SideScheme) continue;
                PlaceThreat(s, amount, source);
            }
        }

        /// <summary>끝의 빛 — 마지막 위협이 제거되면 매복! 후 추격! 면으로 뒤집는다.</summary>
        public void SmLightAtTheEndLastThreat(Card scheme)
        {
            if (scheme == null || scheme.Def.Code != "27102a") return;
            Say("끝의 빛 (함정!): 마지막 위협이 제거되었습니다 — 메인 음모의 매복! 능력을 해결하고 이 카드를 뒤집습니다.");
            SmAmbush("끝의 빛 (함정!)");
            if (GameEnded) return;
            LightAtTheEndEscaped = true;
            Card chase = NewCard("27102b");
            chase.Zone = Zone.Play;
            chase.Threat = chase.Def.BaseThreat + SideSchemeHinderThreat(chase);   // v3.15.9 — 시작 5 + 10×인원
            SideSchemes.Remove(scheme);
            SmRemoveFromPlay(scheme);
            scheme.Zone = Zone.Victory;
            VictoryDisplay.Add(scheme);
            SideSchemes.Add(chase);
            SmLightAtTheEnd = chase;
            Say($"끝의 빛 (추격!) — 위협 {chase.Threat} · 마지막 위협이 제거되면 탈출해 승리합니다.");
            Ui.Animate(AnimKind.BigBanner, null, "탈출!");
            Ui.Sound(SoundKind.Win);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 5. 베놈 고블린

        private void SmSetupVenomGoblin()
        {
            SmMains.Clear();
            // Skies Over New York (27116b) — 규칙 카드는 따로 놓는다.
            Card skies = NewCard("27116b");
            skies.Zone = Zone.SetAside;
            SetAside.Add(skies);
            string[] codes = { "27117a", "27118a", "27119a" };
            foreach (string code in codes)
            {
                Card s = NewCard(code);
                s.Zone = Zone.Play;
                // v3.6 — 메인 음모마다 인쇄 시작 위협(로어 1 · 미드타운 2 · 어퍼 0).
                s.Threat = MainSchemeStartThreat(s.Def);
                SmMains.Add(s);
            }
            SmGliderIndex = 1;   // 미드타운
            MainScheme = SmMains[1];
            Threat = SmMains[1].Threat;
            MainStageIndex = 1;
            Say("셋업: 로어·미드타운·어퍼 맨해튼 메인 음모 3장을 플레이 영역에 놓고, 글라이더 카운터를 미드타운 맨해튼에 놓습니다.");
            Say("  뉴욕의 하늘: 메인 음모에 영향을 주는 조우 카드는 글라이더 카운터가 있는 음모에만 적용됩니다.");
            Ui.Animate(AnimKind.BigBanner, null, "뉴욕의 하늘!");
            Ui.Sound(SoundKind.Bad);
            Ui.Refresh();
        }

        /// <summary>베놈 고블린 메인 음모의 위협 제거(글라이더 여부와 무관하게 그 음모에서).</summary>
        public void SmRemoveMainThreat(Card scheme, int amount, string source, ThreatRemovalSource via)
        {
            if (scheme == null || amount <= 0) return;
            // v3.8.4 — 위기 아이콘은 플레이어 카드의 메인 음모 위협 제거만 막는다(조우 카드 능력은 통과).
            if (CrisisInPlay && !(SmIgnoreCrisis && via == ThreatRemovalSource.HeroThwart && source == "기본 저지") && !IsEncounterThreatRemoval(via))
            {
                Say("위기 아이콘 때문에 플레이어 카드로는 메인 음모의 위협을 제거할 수 없습니다.");
                Ui.Sound(SoundKind.Bad);
                return;
            }
            int idx = SmMains.IndexOf(scheme);
            if (idx < 0) return;
            int before = idx == SmGliderIndex ? Threat : scheme.Threat;
            int real = Math.Min(amount, before);
            int after = before - real;
            if (idx == SmGliderIndex) Threat = after; else scheme.Threat = after;
            Say($"{scheme.Name}에서 위협 {real} 제거 → {after}/{SmSchemeCap(idx)}" + (source != null ? $" ({source})" : ""));
            // 2026-12-26 2차 — 실제로 제거된 양을 "-N" 으로 보낸다(UI 가 푸른 별모양 배지로 띄운다).
            Ui.Animate(AnimKind.Flash, scheme.Uid, real > 0 ? "-" + real : null);
            Ui.Sound(SoundKind.Thwart);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 공용 — 위협·승패 훅

        /// <summary>부가 음모 격파 뒤 시나리오 반응(승리 영역 포함).</summary>
        public void SmAfterSideSchemeDefeated(Card scheme)
        {
            if (!IsSm || scheme == null) return;
            if (scheme.Def.Code == "27068")
            {
                Say("흙 함정: 밀려드는 모래를 두 번 해결합니다.");
                SmSurgingSands("흙 함정");
                if (!GameEnded) SmSurgingSands("흙 함정");
            }
            if (scheme.Def.Code == "27178" && scheme.Zone == Zone.Victory) { }
        }

        /// <summary>메인 음모 완료/패배 판정 — 시나리오별.</summary>
        public void SmOnMainSchemeThreshold()
        {
            if (!IsSm) return;
            if (IsVenomGoblin && SmMains.Count > 0) SmCompleteMainScheme(SmGliderIndex, "위협 도달");
        }

        /// <summary>플레이어가 낸 카드가 위협을 놓을 때 — 글라이더 음모로.</summary>
        public Card SmThreatTarget(Card scheme)
        {
            if (IsVenomGoblin && (scheme == MainScheme || (scheme != null && SmMains.Contains(scheme))))
                return scheme;
            return scheme;
        }
    }
}
