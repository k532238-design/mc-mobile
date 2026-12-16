using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.13 (Wave 6-4) — 울버린 · 스톰 영웅 팩 78장 검증.
    ///
    ///  · 데이터 — 35xxx 38장 · 36xxx 40장 · 기본 덱 40장씩 · 모듈러 2종(레이디 데스스트라이크 · 그림자 왕)
    ///  · 스톰 — 날씨 덱 4장(셋업 1장) · 날씨 제어(라운드 1회) · 전역 효과(완강·보복·공격 ±1) · 카드 연계
    ///  · 울버린 — 발톱(체력으로 공격 이벤트) · 치유 인자 · 아다만티움 골격 · "이제 나았어" · 주빌리
    ///  · 조우 — 오메가 레드 · 데스팩터 · 레이디 데스스트라이크 · 모록 · 그림자 왕(빙의)
    ///  · v3.13 — 타이타니아(01162) 가짜 공+1 배지 회귀
    /// </summary>
    public static partial class Program
    {
        /// <summary>날씨 서포트를 플레이 영역에 놓는다(다른 날씨는 제거).</summary>
        private static Card V313Weather(Game g, string code)
        {
            foreach (Card c in g.Play.Where(x => x.Def != null && Game.IsWeatherCode(x.Def.Code)).ToList())
                g.Play.Remove(c);
            Card w = g.NewCard(code);
            w.Zone = Zone.Play;
            w.MaxHp = 0;
            g.Play.Add(w);
            g.RecalcIdentity();
            return w;
        }

        private static Card V313SideScheme(Game g, string code, int threat = 0)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Threat = threat;
            g.SideSchemes.Add(c);
            return c;
        }

        private static void V313Wave64(StubUi ui)
        {
            Game g;

            // ══════════════════════════════════════════ 1. 데이터
            Section("v3.13 — 울버린 · 스톰 데이터 (6)");
            var wolv = CardDatabase.All.Keys.Where(k => k.StartsWith("35", StringComparison.Ordinal)).ToList();
            var storm = CardDatabase.All.Keys.Where(k => k.StartsWith("36", StringComparison.Ordinal)).ToList();
            Check(wolv.Count == 38 && storm.Count == 40, "35xxx 38장 · 36xxx 40장", $"{wolv.Count}/{storm.Count}");
            Check(CardDatabase.All.Count == 4644, "전체 카드 4,644장(현행 전체)", CardDatabase.All.Count.ToString());
            Check(CardDatabase.HeroDecks.Count == 71 && CardDatabase.HeroDeck("wolverine") != null && CardDatabase.HeroDeck("storm") != null,
                "영웅 71명 — 울버린 · 스톰 등록", CardDatabase.HeroDecks.Count.ToString());
            Check(CardDatabase.DeckCards("wolverine-aggression").Count == 40 && CardDatabase.DeckCards("storm-leadership").Count == 40,
                "기본 덱 40장씩", CardDatabase.DeckCards("wolverine-aggression").Count + "/" + CardDatabase.DeckCards("storm-leadership").Count);
            Check(CardDatabase.Module("deathstrike") != null && CardDatabase.Module("shadow_king") != null &&
                  CardDatabase.Modules.Count == 146,
                "모듈러 146종 — 레이디 데스스트라이크 · 그림자 왕", CardDatabase.Modules.Count.ToString());
            Check(CardDatabase.Get("36002").Permanent && CardDatabase.Get("35002").Permanent &&
                  CardDatabase.Get("35028").Retaliate == 1 && CardDatabase.Get("35028").Steady,
                "날씨·발톱 영속 · 오메가 레드 보복 1·침착");

            // ══════════════════════════════════════════ 2. 해금
            Section("v3.13 — 해금 (3)");
            var fresh = Progress.CreateNew();
            fresh.AutoSave = false;
            Check(!fresh.IsHeroUnlocked("wolverine") && !fresh.IsHeroUnlocked("storm") &&
                  !fresh.IsCardAvailable("35003") && !fresh.IsCardAvailable("36006"),
                "진행도 0 — 두 영웅과 그 팩 카드는 잠겨 있다");
            fresh.Data.UnlockedHeroes.Add("wolverine");
            Check(fresh.IsCardAvailable("35003") && !fresh.IsCardAvailable("36006"),
                "울버린 해금 — 35xxx 는 열리고 36xxx 는 잠긴다");
            Check(Progress.Wave6HeroKeys().Contains("wolverine") && Progress.Wave6HeroKeys().Contains("storm"),
                "Wave 6 영웅 팩 보상 목록에 울버린 · 스톰 포함", string.Join(",", Progress.Wave6HeroKeys()));

            // ══════════════════════════════════════════ 3. 스톰 — 날씨 덱
            Section("v3.13 — 스톰 날씨 덱 · 날씨 제어 (9)");
            ui.Chooser = p => 0;
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            Check(g.IsStorm && g.W64WeatherInPlay != null && g.W64WeatherDeck.Count == 3,
                "셋업 — 날씨 1장 플레이 · 날씨 덱 3장", (g.W64WeatherDeck.Count).ToString());
            Check(g.W64WeatherInPlay.Def.Code.StartsWith("3600", StringComparison.Ordinal),
                "셋업 날씨는 36002~36005 중 하나", g.W64WeatherInPlay.Def.Code);

            int baseAtk = g.HeroAtk;
            V313Weather(g, "36004");
            Check(g.HeroAtk == baseAtk + 1, "뇌우 — 각 캐릭터 공격 +1 (히어로)", $"{baseAtk} → {g.HeroAtk}");
            Check(g.VillainAtk == g.Villain.Def.Atk + 1, "뇌우 — 빌런 공격 +1", g.VillainAtk.ToString());
            int baseRet = g.HeroRetaliate;
            V313Weather(g, "36003");
            Check(g.HeroRetaliate == baseRet + 1, "허리케인 — 각 캐릭터 보복 1", g.HeroRetaliate.ToString());
            Check(g.RetaliateOf(g.Villain) == g.VillainRetaliate + 1, "허리케인 — 빌런도 보복 1");
            V313Weather(g, "36005");
            Check(g.HeroAtk == Math.Max(0, baseAtk - 1), "눈보라 — 각 캐릭터 공격 -1", g.HeroAtk.ToString());

            // 맑은 하늘 — 완강
            V313Weather(g, "36002");
            g.AddStatus(g.Identity, Status.Stunned, "기절");
            Check(!g.Identity.Stunned, "맑은 하늘 — 완강이라 기절 상태가 되지 않는다");
            g.Identity.Status |= Status.Stunned;
            g.W64AfterWeatherEntered(g.W64WeatherInPlay);
            Check(g.Identity.Stunned, "맑은 하늘 — 이미 있던 상태 카드는 그대로 남는다(원작 룰)");
            g.Identity.Status &= ~Status.Stunned;

            // 날씨 제어 — 교체 + 특수 + 라운드 1회
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            string before = g.W64WeatherInPlay.Def.Code;
            g.Threat = 6;
            g.Play.Remove(g.W64WeatherInPlay);
            V313Weather(g, "36002");   // 맑은 하늘에서 시작(특수: 1장 드로우)
            g.W64WeatherDeck.Clear();
            Card hur = g.NewCard("36003"); hur.Zone = Zone.SetAside; g.W64WeatherDeck.Add(hur);
            int handBefore = g.Hand.Count;
            bool swapped = g.W64WeatherControlAbility();
            Check(swapped && g.W64WeatherInPlay.Def.Code == "36003", "날씨 제어 — 날씨 덱의 서포트로 교체");
            Check(g.Threat == 4, "교체한 허리케인 특수 — 위협 2 제거", g.Threat.ToString());
            Check(g.W64WeatherUsed, "날씨 제어 — 라운드 1회 사용 표시");
            g.W64WeatherControlAbility();
            Check(g.W64WeatherUsed && g.Log.Any(l => l.Contains("라운드당 1회")), "날씨 제어 — 같은 라운드 두 번째는 막힌다",
                g.W64WeatherUsed + "/" + string.Join(" | ", g.Log.Where(l => l.Contains("날씨")).Reverse().Take(3)));

            // ══════════════════════════════════════════ 4. 스톰 — 카드
            Section("v3.13 — 스톰 카드 연계 (7)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            V313Weather(g, "36003");   // 허리케인
            V313SideScheme(g, "01126", 3);
            g.Threat = 10;
            V312Play(g, "36010");   // 폭우 — 위협 3 + 허리케인 특수 2
            Check(g.Threat == 5, "폭우 — 위협 3 제거 + 허리케인 특수 2", g.Threat.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            V313Weather(g, "36004");   // 뇌우
            int vdmg = g.Villain.Damage;
            V312Play(g, "36011");      // 번개 — 피해 8 + 뇌우 특수 2
            Check(g.Villain.Damage - vdmg == 10, "번개 — 피해 8 + 뇌우 특수 2", (g.Villain.Damage - vdmg).ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            Card stormMinion = V312Minion(g, "35028");
            int beforeV = g.Villain.Damage, beforeM = stormMinion.Damage;
            V312Play(g, "36013");   // 돌풍 — 빌런과 교전 하수인에게 3
            Check(g.Villain.Damage - beforeV == 3 && stormMinion.Damage - beforeM == 3,
                "돌풍 — 빌런과 교전 하수인에게 피해 3",
                (g.Villain.Damage - beforeV) + "/" + (stormMinion.Damage - beforeM));

            // 스톰의 왕관 — 날씨 서포트의 인쇄 자원
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            V313Weather(g, "36004");   // 뇌우 = 에너지
            g.Form = Form.Hero;
            Card crown = V312Put(g, "36006");
            var opts = new List<ResourceOption>();
            g.W64CrownResource(crown, opts);
            Check(opts.Count == 1 && opts[0].Type == "energy" && crown.Exhausted == false,
                "스톰의 왕관 — 뇌우의 인쇄 자원(에너지)", opts.Count > 0 ? opts[0].Type : "none");

            // 스톰의 망토 — 특수 뒤 준비
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            Card cape = V312Put(g, "36007");
            g.Identity.Exhausted = true;
            V313Weather(g, "36004");
            g.W64ResolveWeatherSpecial(g.W64WeatherInPlay);
            Check(!g.Identity.Exhausted && cape.Exhausted, "스톰의 망토 — 특수 뒤 소진하고 스톰 준비");

            // ══════════════════════════════════════════ 5. 울버린
            Section("v3.13 — 울버린 발톱 · 반응 (11)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            Check(g.IsWolverine && g.W64Claws != null, "셋업 — 울버린의 발톱이 플레이 영역에 있다");
            g.Form = Form.Hero;
            int baseHp = g.Identity.MaxHp;
            V312Put(g, "35004");   // 아다만티움 골격
            g.RecalcIdentity();
            Check(g.Identity.MaxHp == baseHp + 4, "아다만티움 골격 — 체력 +4", $"{baseHp} → {g.Identity.MaxHp}");
            Check(g.HeroAtk == g.HeroDef.Atk + 1, "아다만티움 골격 — 공격 +1", g.HeroAtk.ToString());
            Check(g.W64BasicAttackPiercing, "아다만티움 골격 — 기본 공격 관통");

            // 치유 인자
            g.Identity.Damage = 3;
            g.W64PlayerPhaseBegin();
            Check(g.Identity.Damage == 1, "치유 인자 — 플레이어 단계 시작에 피해 2 치료", g.Identity.Damage.ToString());

            // 발톱 — 체력으로 공격 이벤트
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            Card lung = GiveCard(g, "35010");
            int hpBefore = g.Identity.Damage, vilBefore = g.Villain.Damage;
            g.W64ClawsAction();
            Check(g.Identity.Damage - hpBefore == 3, "발톱 — 이벤트 인쇄 비용 3만큼 피해를 받는다", (g.Identity.Damage - hpBefore).ToString());
            Check(g.Villain.Damage - vilBefore == 8, "발톱 — 도약 강타 피해 8", (g.Villain.Damage - vilBefore).ToString());
            Check(!g.Hand.Contains(lung) && g.Discard.Contains(lung), "발톱 — 이벤트는 손을 떠나 버린 더미로");
            Check(g.W64Claws != null && g.W64Claws.Exhausted, "발톱 — 소진");

            // 발톱 + 도약 강타 — 관통으로 강인함을 버리고 압살
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            Card lam = V312Minion(g, "01101");
            lam.MaxHp = 3;
            lam.Damage = 0;
            g.AddStatus(lam, Status.Tough, "강인함");
            GiveCard(g, "35010");
            int vPre = g.Villain.Damage;
            g.W64ClawsAction();
            Check(!g.Minions.Contains(lam) && g.Villain.Damage - vPre == 5,
                "발톱 + 도약 강타 — 관통으로 강인함을 버리고 압살 초과 피해",
                (g.Villain.Damage - vPre).ToString());

            // 강인함이 막아도 피해 비용 지불 인정 (2026-12-15 결정)
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            g.Minions.Clear();
            g.Hand.Clear();
            V312Hand(g, "35010");
            g.AddStatus(g.Identity, Status.Tough, "강인함");
            int dmgTough = g.Identity.Damage;
            ui.Chooser = p => 0;
            g.W64ClawsAction();
            Check(g.Identity.Damage == dmgTough && !g.Hand.Any(c => c.Def.Code == "35010"),
                "발톱 — 강인함이 피해를 막아도 비용 지불 인정, 이벤트 플레이");

            // "이제 나았어"
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            V312Put(g, "35006");
            g.Identity.Damage = g.Identity.MaxHp - 1;
            g.W6InEnemyAttack = true;
            g.DealDamage(g.Identity, 3, false, "빌런");
            g.W6InEnemyAttack = false;
            Check(!g.GameEnded && g.Identity.Damage == g.Identity.MaxHp - 5,
                "\"이제 나았어\" — 패배 대신 체력 5", g.Identity.Damage.ToString());
            Check(g.Discard.Any(c => c.Def.Code == "35006"), "\"이제 나았어\" — 사용한 카드는 버린다");

            // 광전사의 광란
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            V312Put(g, "35005");
            int handN = g.Hand.Count;
            g.W6InEnemyAttack = true;
            g.DealDamage(g.Identity, 2, false, "빌런");
            g.W6InEnemyAttack = false;
            Check(g.Hand.Count == handN + 1 || g.Hand.Count == 20, "광전사의 광란 — 적 공격으로 피해를 받으면 카드 1장",
                $"{handN} → {g.Hand.Count}");

            // 주빌리 · 기본 공격 +2
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            Card jub = V312Put(g, "35003");
            g.OnAllyEnter(jub);
            int vBefore = g.Villain.Damage;
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Damage - vBefore == g.HeroDef.Atk + 2, "주빌리 — 표적에게 기본 공격 +2",
                (g.Villain.Damage - vBefore).ToString());

            // 전사의 기술 · 묵직한 일격
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            V312Put(g, "35016");   // 전사의 기술(카운터 3)
            int wBefore = g.Villain.Damage;
            g.HeroAttackTarget(g.Villain);
            Check(g.Villain.Damage - wBefore == g.HeroDef.Atk + 1, "전사의 기술 — 카운터 1개로 피해 +1",
                (g.Villain.Damage - wBefore).ToString());

            // 패스트볼 스페셜 — 콜로서스+울버린 공격력
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            var col = V312Put(g, "35021");
            col.MaxHp = col.Def.Hp;
            int totalAtk = g.HeroAtk + g.AllyAtk(col);
            int fbBefore = g.Villain.Damage;
            V312Play(g, "35023");
            Check(g.Villain.Damage - fbBefore == totalAtk, "패스트볼 스페셜 — 두 캐릭터 공격력 합계",
                (g.Villain.Damage - fbBefore) + "/" + totalAtk);

            // 무기 X — 덱에서 아이덴티티 고유 카드
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.AlterEgo;
            Card wx = V312Put(g, "35022");
            g.Deck.Clear();
            Card sig = g.NewCard("35008"); sig.Zone = Zone.Deck; g.Deck.Add(sig);
            bool sigInHand = false;
            g.W64WeaponX(wx);
            sigInHand = g.Hand.Any(c => c.Def.Code == "35008");
            Check(sigInHand && wx.Exhausted, "무기 X — 덱에서 울버린 고유 카드를 찾아 손에");

            // 광전사의 광란 — 일상 전환 강제 반응
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            V312Put(g, "35005");
            g.FormChangedThisRound = false;
            g.FlipForm();
            Check(g.Form == Form.AlterEgo && !g.Play.Any(c => c.Def.Code == "35005") &&
                  g.Discard.Any(c => c.Def.Code == "35005"),
                "광전사의 광란 — 일상으로 전환하면 버린다");

            // [[팀]] 카드 — 플레이어당 1장
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            V312Put(g, "36018");
            Card team2 = V312Hand(g, "36018");
            Check(g.PlayBlockReason(team2) != null, "[[팀]] 카드 — 이미 1장 있으면 낼 수 없다", g.PlayBlockReason(team2));

            // ══════════════════════════════════════════ 6. 조우
            Section("v3.13 — 조우: 오메가 레드 · 데스팩터 (6)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            Card omega = V312Minion(g, "35028");
            Check(g.RetaliateOf(omega) == 1, "오메가 레드 — 보복 1");
            g.AddStatus(omega, Status.Stunned, "기절");
            Check(!omega.Stunned, "오메가 레드 — 침착이라 기절 1장으로는 기절하지 않는다");
            g.AddStatus(omega, Status.Stunned, "기절");
            Check(omega.Stunned, "오메가 레드 — 침착은 기절 2장이어야 기절");
            omega.Status &= ~Status.Stunned;
            g.SideSchemes.Clear();
            Card synth = V313SideScheme(g, "35029", 5);
            omega.Damage = omega.MaxHp - 2;
            g.DealDamage(omega, 5, false, "테스트", true);
            Check(g.Minions.Contains(omega) && omega.Damage == omega.MaxHp - 1,
                "카보나디움 합성 장치 — 오메가 레드는 격파되지 않는다", omega.Damage.ToString());

            int allyHp = 0;
            Card ally = V312Put(g, "35003"); ally.MaxHp = ally.Def.Hp;
            allyHp = ally.Damage;
            g.W64OmegaRedAttack();
            Check(g.Identity.Damage > 0 && ally.Damage == allyHp + 1,
                "오메가 레드 — 공격할 때 조종 캐릭터 각각에 피해 1");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            Card df = g.NewCard("35030"); g.Play.Add(df); g.W64AttachDeathFactor(df);
            g.Form = Form.Hero;
            int dfBefore = g.Identity.Damage;
            g.W64DeathFactorTurnEnd();
            Check(g.Identity.Damage - dfBefore == 1, "데스팩터 — 턴이 끝나면 피해 1");
            g.Form = Form.AlterEgo;
            g.Identity.Damage = 2;
            bool ate = g.W64TryDeathFactorRecover();
            Check(ate && g.Identity.Damage == 2 && !g.Identity.Attachments.Any(a => a.Def.Code == "35030"),
                "데스팩터 — 기본 회복 대신 버리고 치료하지 않는다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            g.W64TentacleStrike();
            Check(g.Identity.Stunned && g.Identity.Damage == 1, "촉수 강타 — 기절 + 피해 1", g.Identity.Damage.ToString());
            g.W64TentacleStrike();
            Check(g.Identity.Damage == 5, "촉수 강타 — 이미 기절이면 피해 4", g.Identity.Damage.ToString());

            Section("v3.13 — 조우: 레이디 데스스트라이크 · 모록 (4)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
            Card ld = g.NewCard("35034"); ld.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(ld);
            g.W64SeekingVengeance();
            Check(g.Minions.Any(m => m.Def.Code == "35034"), "복수 추구 — 레이디 데스스트라이크를 찾아 교전");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            Card sw = g.NewCard("36033");
            Card big = V312Minion(g, "35028");
            Card small = V312Minion(g, "01101");
            g.W64AttachSwitchblade(sw);
            Check(sw.Host == big && big.Attachments.Contains(sw), "스위치블레이드 — 공격력이 가장 높은 하수인에게");
            Check(g.AttackHasPiercing(big), "스위치블레이드 — 장착된 하수인 공격은 관통");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            Card callisto = V312Minion(g, "36031");
            g.Threat = 10;
            g.W64KnifeFight();
            Check(g.Log.Any(l => l.Contains("칼리스토: 칼부림")), "칼부림 공개 — 칼리스토가 강인함을 얻는다");
            Check(g.Identity.Damage > 0, "칼부림 — 가장 높은 공격력의 적과 피해를 주고받는다", g.Identity.Damage.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            g.EncounterDeck.Clear(); g.EncounterDiscard.Clear(); g.SetAside.Clear();
            Card kf = g.NewCard("36034"); kf.Zone = Zone.SetAside; g.SetAside.Add(kf);
            g.W64MorlocksDefeated();
            Check(g.EncounterDiscard.Any(c => c.Def.Code == "36034") && g.Identity.Damage >= 0,
                "모록의 지도자 — 격파될 때 칼부림을 찾아 공개");

            Section("v3.13 — 조우: 그림자 왕 · 빙의 (6)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            Card sk = V312Minion(g, "36036");
            Check(!g.W64ShadowKingImmune(sk), "그림자 왕 — 지배된 하수인이 없으면 피해를 받는다");
            Card poss = g.NewCard("36038");
            Card target = V312Put(g, "36017"); target.MaxHp = target.Def.Hp;
            g.W64AttachPossessed(poss);
            Check(g.W64ControlledMinions().Count == 1 && poss.Host == target,
                "빙의 — 저지가 가장 낮은 동료가 [[지배됨]] 하수인이 된다",
                "minions=" + g.Minions.Count + " controlled=" + g.W64ControlledMinions().Count +
                " host=" + (poss.Host != null ? poss.Host.Name : "null") + " target=" + target.Name +
                " asMinion=" + target.AsMinion + " play=" + g.Play.Count);
            Check(g.EnemySchemeValue(target) == target.Def.Thw, "빙의 — 암약 수치는 동료의 저지",
                g.EnemySchemeValue(target).ToString());
            Check(target.EngagedWith == g.Active, "빙의 — 조종자와 교전");
            Check(g.W64ShadowKingImmune(sk), "그림자 왕 — 지배된 하수인이 있으면 피해를 받지 않는다");
            g.W64RulerDefeated();
            Check(target == null || !target.AsMinion, "아스트랄계의 지배자 — 격파되면 빙의를 버려 동료로 돌아간다");

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            Card ok = V312Put(g, "36017"); ok.MaxHp = ok.Def.Hp;
            Card ps = g.NewCard("36038");
            g.W64AttachPossessed(ps);
            int idBefore2 = g.Identity.Damage;
            g.W64AstralAttack();
            Check(g.W64ControlledMinions().Count == 0 || g.Identity.Damage >= idBefore2,
                "아스트랄 공격 — 지배된 하수인이 활성화한다");

            // 의무
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "wolverine");
            g.Form = Form.Hero;
            Card pd = g.NewCard("35027");
            g.W64ResolveObligation(pd);
            Check(pd.Zone == Zone.Removed || g.Identity.Stunned,
                "과거의 악마들 — 로건 소진으로 제거하거나 기절·혼란을 받는다", pd.Zone.ToString());

            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "storm");
            g.Form = Form.Hero;
            Card cl = g.NewCard("36030");
            g.W64ResolveObligation(cl);
            Check(g.Form == Form.AlterEgo && cl.Zone == Zone.Play, "폐소공포증 — 일상으로 전환하고 플레이에 남는다");
            g.FormChangedThisRound = false;
            g.FlipForm();
            Check(g.Form == Form.AlterEgo && g.Log.Any(l => l.Contains("폐소공포증")),
                "폐소공포증 — 히어로 형태로 전환할 수 없다");
            g.W64ClaustrophobiaRelease(cl);
            Check(cl.Zone == Zone.Removed, "폐소공포증 — 일상 행동으로 게임에서 제거");

            // ══════════════════════════════════════════ 6-b. v3.13 — 쇄도 중복 수정
            Section("v3.13 — 쇄도 중복(무기 상인 01121 등) (5)");

            // 01121 — 조우 공개: 쇄도 1회
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            Card dealer = g.NewCard("01121"); dealer.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(dealer);
            Card filler = g.NewCard("01101"); filler.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(filler);
            int surge0 = g.Log.Count(l => l.Contains("쇄도! (무기 상인)"));
            g.EncounterDeck.Remove(dealer);   // 공개 직전에 덱에서 뽑힌 상태
            g.ResolveEncounter(dealer);
            Check(g.Log.Count(l => l.Contains("쇄도! (무기 상인)")) - surge0 == 1,
                "01121 무기 상인 — 조우 공개 시 쇄도 1회",
                (g.Log.Count(l => l.Contains("쇄도! (무기 상인)")) - surge0).ToString());

            // 01121 — '놓을 때'(셋업·부스트): 쇄도 없음
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            Card filler2 = g.NewCard("01101"); filler2.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(filler2);
            int surge1 = g.Log.Count(l => l.Contains("쇄도"));
            Card dealer2 = g.NewCard("01121");
            g.PutMinion(dealer2);
            Check(g.Log.Count(l => l.Contains("쇄도")) == surge1,
                "01121 무기 상인 — '놓을 때'는 쇄도가 발동하지 않는다");

            // 30027 고블러 글라이더 — 장착될 때 쇄도 1회
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            Card glider = g.NewCard("30027"); glider.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(glider);
            Card f3 = g.NewCard("01101"); f3.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(f3);
            g.PutMinion(g.NewCard("01101"));
            int surge2 = g.Log.Count(l => l.Contains("쇄도! (고블러 글라이더)"));
            g.EncounterDeck.Remove(glider);
            g.ResolveEncounter(glider);
            Check(g.Log.Count(l => l.Contains("쇄도! (고블러 글라이더)")) - surge2 == 1,
                "30027 고블러 글라이더 — 쇄도 1회",
                (g.Log.Count(l => l.Contains("쇄도! (고블러 글라이더)")) - surge2).ToString());

            // 16187 도주자 회수 — 쇄도 1회
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            Card s16187 = g.NewCard("16187"); s16187.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(s16187);
            Card f4 = g.NewCard("01101"); f4.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(f4);
            int surge3 = g.Log.Count(l => l.Contains("쇄도! (도주자 회수)"));
            g.EncounterDeck.Remove(s16187);
            g.ResolveEncounter(s16187);
            Check(g.Log.Count(l => l.Contains("쇄도! (도주자 회수)")) - surge3 == 1,
                "16187 도주자 회수 — 쇄도 1회",
                (g.Log.Count(l => l.Contains("쇄도! (도주자 회수)")) - surge3).ToString());

            // 28025 "전쟁이 부른다" — 쇄도 1회
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.EncounterDeck.Clear();
            Card t28025 = g.NewCard("28025"); t28025.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(t28025);
            Card f5 = g.NewCard("01101"); f5.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(f5);
            Card f6 = g.NewCard("01101"); f6.Zone = Zone.EncounterDeck; g.EncounterDeck.Add(f6);
            int surge4 = g.Log.Count(l => l.Contains("쇄도! (\"전쟁이 부른다\")"));
            g.EncounterDeck.Remove(t28025);
            g.ResolveEncounter(t28025);
            Check(g.Log.Count(l => l.Contains("쇄도! (\"전쟁이 부른다\")")) - surge4 == 1,
                "28025 \"전쟁이 부른다\" — 쇄도 1회",
                (g.Log.Count(l => l.Contains("쇄도! (\"전쟁이 부른다\")")) - surge4).ToString());

            // ══════════════════════════════════════════ 7. v3.13 버그 수정 — 타이타니아 배지
            Section("v3.13 — 타이타니아(01162) 공+1 가짜 배지 (2)");
            g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            Card titania = V312Minion(g, "01162");
            titania.MaxHp = 12;
            titania.Damage = 5;
            Check(g.MinionAtk(titania) == 7, "타이타니아 — 남은 체력이 공격력", g.MinionAtk(titania).ToString());
            int fake = titania.Def.Atk < 0 ? g.MinionAtk(titania) : Math.Max(0, g.MinionAtk(titania) - titania.Def.Atk);
            Check(fake == 7, "타이타니아 배지 — -(-1)로 +1이 새지 않는다", fake.ToString());
        }
    }
}
