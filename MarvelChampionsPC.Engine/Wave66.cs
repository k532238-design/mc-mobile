using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.15 (Wave 6-6) — 모조매니아(MojoMania) 시나리오 팩.
    ///  · 마고그: '챔피언'·'도전자들' 두 환경의 평점 카운터 경쟁. 마고그는 격파되지 않고 체력이 되돌아간다.
    ///  · 스파이럴: [[도주]] 면(피해·기절 불가, 메인 음모 위협 제거 불가) ↔ [[궁지]] 면(순간이동 카운터가 차면 도주로).
    ///    쇼 덱([[쇼]] 환경 + '궁지에 몰리다!')으로 장르가 바뀐다.
    ///  · 모조: '장르의 수레바퀴'가 돌아가며 따로 놓은 모듈러 세트를 하나씩 무대에 올린다(다 쓰면 패배).
    /// 장르 모듈러 6종의 [[배경]] 환경(범죄·판타지·호러·SF·시트콤·서부극)의 상시 효과도 여기서 판정한다.
    /// 카드별 효과는 Wave66Cards.cs, 등록은 Cards/Handlers/Wave66Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 판정

        public bool IsMojoMania => Scenario != null && Scenario.Pack == "mojo";
        public string MojoScenKey => Scenario != null ? Scenario.Key : "";
        public bool IsMagogScenario => IsMojoMania && MojoScenKey == "magog";
        public bool IsSpiralScenario => IsMojoMania && MojoScenKey == "spiral";
        public bool IsMojoScenario => IsMojoMania && MojoScenKey == "mojo";

        /// <summary>장르 모듈러 6종의 키(모조매니아 팩).</summary>
        public static readonly string[] W66ModularKeys =
            { "crime", "fantasy", "horror", "sci_fi", "sitcom", "western" };

        /// <summary>모듈러 키 → [[쇼]] 환경 카드 코드.</summary>
        public static string W66ShowEnvironmentFor(string moduleKey)
        {
            switch (moduleKey)
            {
                case "crime": return "39035";
                case "fantasy": return "39041";
                case "horror": return "39047";
                case "sci_fi": return "39053";
                case "sitcom": return "39060";
                case "western": return "39066";
                default: return "";
            }
        }

        public static bool W66IsShowEnvironment(string code)
        {
            return code == "39035" || code == "39041" || code == "39047" ||
                   code == "39053" || code == "39060" || code == "39066";
        }

        // ── 진행 상태
        /// <summary>플레이어가 고른 모듈러(마고그 1 · 스파이럴 3 · 모조 1+인원).</summary>
        public List<string> W66Modules { get; } = new List<string>();
        /// <summary>모조 — 아직 무대에 올리지 않은 따로 놓은 모듈러 세트.</summary>
        public List<string> W66SetAsideModules { get; } = new List<string>();
        /// <summary>스파이럴 — 쇼 덱([[쇼]] 환경 + '궁지에 몰리다!').</summary>
        public List<Card> W66ShowDeck { get; } = new List<Card>();
        public Card W66Champion { get; private set; }
        public Card W66Challengers { get; private set; }
        public Card W66Wheel { get; private set; }
        public Card W66Search { get; private set; }

        public Card W66FindInPlay(string code) =>
            W66AllPlay.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == code);

        /// <summary>게임 전체 플레이 영역(모든 플레이어)에 있는 카드인가.</summary>
        public bool W66InPlay(Card c) => c != null && W66AllPlay.Contains(c);

        /// <summary>모든 플레이어의 플레이 영역에서 뺀다(환경·공용 카드).</summary>
        public void W66RemoveFromAllPlay(Card c)
        {
            if (c == null) return;
            foreach (PlayerState p in Players) if (p != null) p.Play.Remove(c);
            Play.Remove(c);
        }

        /// <summary>플레이 영역(모든 플레이어 포함)의 카드.</summary>
        public IEnumerable<Card> W66AllPlay
        {
            get
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (Card c in Play)
                {
                    if (c == null || c.Def == null) continue;
                    if (seen.Add(c.Uid)) yield return c;
                }
                foreach (PlayerState p in Players)
                {
                    if (p == null) continue;
                    foreach (Card c in p.Play)
                    {
                        if (c == null || c.Def == null) continue;
                        if (seen.Add(c.Uid)) yield return c;
                    }
                }
            }
        }

        // ══════════════════════════════════════════════════════ 모듈러 선택 · 셋업

        /// <summary>조우 덱을 만들기 전에 부른다 — 이 시나리오가 쓰는 모듈러를 정한다.</summary>
        public void W66SelectModules()
        {
            if (!IsMojoMania) return;
            W66Modules.Clear();
            W66SetAsideModules.Clear();
            W66ShowDeck.Clear();
            W66Champion = null; W66Challengers = null; W66Wheel = null; W66Search = null;
            W66MagogDefeated = false;
            W66LastSetAsideKey = null;
            int need = MojoScenKey == "spiral" ? 3 : MojoScenKey == "mojo" ? 1 + PlayerCount : 1;
            var chosen = new List<string>();
            if (Setup != null && Setup.MultiModules != null)
            {
                foreach (string k in Setup.MultiModules)
                    if (W66ModularKeys.Contains(k) && !chosen.Contains(k)) chosen.Add(k);
            }
            var pool = W66ModularKeys.Where(k => !chosen.Contains(k)).ToList();
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = Rng.Next(i + 1);
                string t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            foreach (string k in pool)
            {
                if (chosen.Count >= need) break;
                chosen.Add(k);
            }
            W66Modules.AddRange(chosen.Take(need));
            // 이 팩은 일반 '모듈러 1종' 경로를 쓰지 않는다(모듈러는 셋업이 직접 배치한다).
            if (Setup != null) Setup.ModuleKey = "";
        }

        private void RunW66ScenarioSetup()
        {
            if (!IsMojoMania) return;
            switch (MojoScenKey)
            {
                case "magog": W66SetupMagog(); break;
                case "spiral": W66SetupSpiral(); break;
                case "mojo": W66SetupMojo(); break;
            }
            Ui.Refresh();
        }

        /// <summary>모듈러 한 세트의 카드를 조우 덱에 섞는다.</summary>
        private List<Card> W66AddModuleCards(string key, bool includeShowEnvironment)
        {
            var added = new List<Card>();
            ModuleInfo mod = CardDatabase.Module(key);
            if (mod == null) return added;
            string env = W66ShowEnvironmentFor(key);
            foreach (string code in mod.Cards)
            {
                if (!includeShowEnvironment && code == env) continue;
                Card c = NewCard(code);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                added.Add(c);
            }
            return added;
        }

        /// <summary>환경 카드를 플레이 영역에 놓는다(다른 환경을 버리지 않는다).</summary>
        public Card W66PlayEnvironment(string code)
        {
            Card c = NewCard(code);
            c.Zone = Zone.Play;
            Play.Add(c);
            Say($"환경 카드 {Josa.QIga(c.Name)} 플레이에 들어옵니다.");
            return c;
        }

        // ─────────────────────────────────────────── 1. 마고그

        private void W66SetupMagog()
        {
            foreach (string key in W66Modules) W66AddModuleCards(key, true);
            Shuffle(EncounterDeck);
            W66Champion = W66PlayEnvironment("39003a");
            W66Challengers = W66PlayEnvironment("39004a");
            Say("셋업: '챔피언'과 '도전자들'이 [[야유하는 관중]] 면으로 나옵니다. 평점 카운터 0개.");
            Ui.Animate(AnimKind.BigBanner, null, "마고그!");
            Ui.Sound(SoundKind.Bad);
        }

        public int W66Ratings(Card env) => env != null ? env.Counters : 0;

        /// <summary>평점 카운터를 놓고 뒤집힘·승패를 확인한다.</summary>
        public void W66AddRatings(Card env, int amount, string why)
        {
            if (env == null || amount <= 0 || GameEnded) return;
            env.Counters += amount;
            Say($"'{env.Name}'에 평점 카운터 {amount}개 ({why}) → {env.Counters}/{5 * PlayerCount} (뒤집힘 기준)");
            Ui.Animate(AnimKind.Flash, env.Uid, null);
            W66CheckCrowd();
        }

        private void W66CheckCrowd()
        {
            if (GameEnded) return;
            W66CheckMagogDefeatedWin();   // 웨이브7 확인 필요 3 — 메인 음모 본문 무효면 승리 불가 해제
            if (GameEnded) return;
            // 챔피언 — 5[per_hero]에서 환호로 뒤집히고, 10[per_hero]면 마고그가 또 이긴다.
            if (W66Champion != null && W66InPlay(W66Champion) && !IsTextBlanked(W66Champion))
            {
                if (W66Champion.Def.Code == "39003a" && W66Champion.Counters >= 5 * PlayerCount)
                {
                    W66Champion = W66FlipEnvironment(W66Champion, "39003b");
                    Say("'챔피언'이 [[환호하는 관중]] 면으로 뒤집힙니다! (언더독)");
                    foreach (PlayerState p in LivingPlayersFromFirst())
                    {
                        using (As(p)) DrawToHand(1);
                    }
                    Ui.Refresh();
                }
                if (W66Champion != null && W66Champion.Def.Code == "39003b" && W66Champion.Counters >= 10 * PlayerCount)
                {
                    Lose("'챔피언'의 평점 카운터가 10[per_hero]에 도달했습니다. 마고그가 또 이겼습니다.");
                    return;
                }
            }
            // 도전자들 — 5[per_hero]에서 환호로 뒤집히고, 10[per_hero]면 플레이어 승리.
            if (W66Challengers != null && W66InPlay(W66Challengers) && !IsTextBlanked(W66Challengers))
            {
                if (W66Challengers.Def.Code == "39004a" && W66Challengers.Counters >= 5 * PlayerCount)
                {
                    W66Challengers = W66FlipEnvironment(W66Challengers, "39004b");
                    Say("'도전자들'이 [[환호하는 관중]] 면으로 뒤집힙니다! (태그 팀)");
                    W66TagTeam();
                    Ui.Refresh();
                }
                if (W66Challengers != null && W66Challengers.Def.Code == "39004b" && W66Challengers.Counters >= 10 * PlayerCount)
                {
                    Win("관중이 열광했습니다! '도전자들'로서 모조세움을 제패했습니다.");
                    return;
                }
            }
        }

        /// <summary>같은 환경의 다른 면으로 뒤집는다 — 카운터는 그대로 옮긴다.</summary>
        private Card W66FlipEnvironment(Card old, string newCode)
        {
            if (old == null) return old;
            int idx = Play.IndexOf(old);
            Card next = NewCard(newCode);
            next.Zone = Zone.Play;
            next.Counters = old.Counters;
            next.Damage = old.Damage;
            next.Threat = old.Threat;
            if (idx >= 0) Play[idx] = next; else Play.Add(next);
            PreserveReplacedFace(old);
            Ui.Animate(AnimKind.Banner, null, next.Name + " 뒤집힘!");
            Ui.Sound(SoundKind.Bad);
            return next;
        }

        /// <summary>'도전자들' 태그 팀 — 깜짝 도전자를 교전 상태로 부른다(이미 있으면 강인함).</summary>
        private void W66TagTeam()
        {
            Card existing = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "39007");
            if (existing != null)
            {
                AddStatus(existing, Status.Tough, "강인함");
                Say("태그 팀: '깜짝 도전자'가 이미 플레이 영역에 있어 강인함 상태 카드를 1장 받습니다.");
                return;
            }
            Card found = TakeFromEncounter("39007");
            if (found == null)
            {
                found = EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "39007");
                if (found != null) EncounterDiscard.Remove(found);
            }
            if (found == null)
            {
                Say("태그 팀: 조우 덱과 버린 더미에 '깜짝 도전자'가 없습니다.");
                Shuffle(EncounterDeck);   // v3.15.18 — 39004b 탐색(RRG p.39)
                return;
            }
            Shuffle(EncounterDeck);   // v3.15.18 — 39004b 탐색(RRG p.39)
            found.Zone = Zone.Play;
            PutMinionForFirstPlayer(found, false);   // 39004b — 선 플레이어와 교전, put into play
        }

        /// <summary>마고그가 격파될 상황 — 체력을 되돌리고 도전자들에게 평점을 준다.</summary>
        public bool W66MagogResetOnDefeat()
        {
            if (!IsMagogScenario || Villain == null || IsTextBlanked(Villain)) return false;
            int per = PlayerCount;
            bool b = Villain.Def.Code == "39001b";
            int chal = b ? 2 : 3;   // (A) 3[per_hero] · (B) 2[per_hero]
            Say($"마고그는 아직 쓰러지지 않습니다 — 체력을 10[per_hero]로 되돌립니다. (강제 난입)");
            Villain.Damage = 0;
            Villain.MaxHp = 10 * per;
            // 장착된 조건 카드의 '체력이 되돌아간 뒤' 반응.
            foreach (Card a in Villain.Attachments
                         .Where(a => a.Def != null && (a.Def.Code == "39005" || a.Def.Code == "39006") && !IsTextBlanked(a)).ToList())
            {
                Villain.Attachments.Remove(a);
                a.Host = null;
                W66AddRatings(W66Challengers, 1 * per, a.Name);
                ToEncounterDiscard(a);
            }
            if (!GameEnded) W66AddRatings(W66Challengers, chal * per, "마고그의 체력 되돌림");
            if (!GameEnded)
                foreach (PlayerState p in LivingPlayersFromFirst())
                    W66GiveFacedownEncounter(p, "마고그의 체력 되돌림");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 웨이브7 확인 필요 3 — 메인 음모 39002b의 "도전자들로 관중을 열광시키지 않으면
        /// 승리할 수 없다" 문구가 지금 적용되는가. 이 문구도 카드 본문이므로, 메인 음모
        /// 본문이 무효면 적용되지 않는다(마고그 본문 무효와 같은 기준).
        /// </summary>
        public bool W66MagogCannotWin =>
            IsMagogScenario && MainScheme != null && MainScheme.Def != null &&
            MainScheme.Def.Code == "39002b" && !IsTextBlanked(MainScheme);

        /// <summary>
        /// 마고그 본문이 무효인 상태에서 격파됐지만 메인 음모의 승리 불가 문구가 남아 있어
        /// 게임이 계속되는 상태. 체력을 되돌리지 않으므로 마고그는 격파된 채로 남고,
        /// 적 목록·활성화·피해 대상에서 제외한다(Game.Enemies · VillainActivation · DealDamage).
        /// </summary>
        public bool W66MagogDefeated { get; private set; }

        /// <summary>
        /// 마고그 격파 처리. 본문이 살아 있으면 강제 난입으로 체력을 되돌리고,
        /// 본문이 무효면 되돌림 없이 격파된다. 그때 메인 음모 본문까지 무효면
        /// 승리 불가 문구도 없으므로 false를 돌려 일반 빌런 격파 승리로 진행하고,
        /// 메인 음모 본문이 살아 있으면 격파 상태로 두고 관중 승리만 기다린다.
        /// </summary>
        public bool W66MagogDefeatIntercept()
        {
            if (!IsMagogScenario || Villain == null) return false;
            if (W66MagogDefeated) return true;
            if (W66MagogResetOnDefeat()) return true;
            if (!W66MagogCannotWin) return false;
            W66MagogDefeated = true;
            foreach (Card a in Villain.Attachments.ToList())
            {
                Villain.Attachments.Remove(a);
                a.Host = null;
                ToEncounterDiscard(a);
            }
            foreach (Card boost in Villain.FacedownBoosts.ToList()) ToEncounterDiscard(boost);
            Villain.FacedownBoosts.Clear();
            Say("마고그 격파! 그러나 '모조세움의 난투' 때문에 '도전자들'로 관중을 열광시켜야만 승리할 수 있습니다.");
            Ui.Animate(AnimKind.BigBanner, null, "마고그 격파!");
            Ui.Refresh();
            return true;
        }

        /// <summary>
        /// 격파된 마고그가 있는 상태에서 메인 음모 본문이 무효가 되면 승리 불가 문구가
        /// 사라지므로 그 자리에서 승리한다. 평점 카운터가 놓일 때(W66CheckCrowd) 확인한다.
        /// </summary>
        public void W66CheckMagogDefeatedWin()
        {
            if (GameEnded || !W66MagogDefeated || W66MagogCannotWin) return;
            Win("마고그를 쓰러뜨렸습니다!");
        }

        /// <summary>뒷면 조우 카드 1장.</summary>
        public void W66GiveFacedownEncounter(PlayerState p, string reason)
        {
            if (p == null || p.Defeated) return;
            if (W97OfferReconPrevent(p)) return;   // 구간52 A2
            Card c = TopEncounter();
            if (c == null) { NoticeNoEncounterDeck(); return; }
            c.Zone = Zone.SetAside;
            c.FaceDown = true;
            p.FacedownEncounters.Add(c);
            Say($"{p.Label}: 뒷면 조우 카드 1장 ({reason})");
        }

        /// <summary>마고그가 공격해 피해를 준 뒤 — 챔피언에 평점.</summary>
        public void W66AfterVillainAttack(bool dealt, int damage)
        {
            if (!IsMojoMania || GameEnded) return;
            if (IsMagogScenario && Villain != null && !IsTextBlanked(Villain))
            {
                // 이번 공격으로 실제로 피해를 받은 캐릭터 기준(방어 동료 포함, 기존 피해는 세지 않는다).
                bool hurt = dealt || LastAttackDamagedCharacters.Count > 0;
                if (hurt)
                {
                    int n = Villain.Def.Code == "39001b" ? 2 : 1;
                    W66AddRatings(W66Champion, n, "마고그의 공격");
                }
            }
            // 39027 메이저 도모 — 모조가 공격한 뒤 준 피해만큼 조우 덱을 버린다.
            if (IsMojoScenario && Villain != null && damage > 0 &&
                Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "39027" && !IsTextBlanked(a)))
            {
                Say($"메이저 도모: 모조가 준 피해 {damage}점만큼 조우 덱에서 카드를 버립니다.");
                // DiscardTopCards는 플레이어 덱용이므로 쓰지 않는다 — 조우 덱 맨 위를 버린다.
                // 구간36 — 덱 버리기는 비면 멈추고, 그 뒤 재섞기+가속.
                for (int i = 0; i < damage && !GameEnded && EncounterDeck.Count > 0; i++)
                {
                    Card top = TopEncounter();
                    if (top == null) break;
                    ToEncounterDiscard(top);
                    Say($"메이저 도모: 조우 덱 맨 위 {Josa.Eul(top.Name)} 버립니다.");
                }
                ResetEncounterDeckIfEmpty();
            }
            Ui.Refresh();
        }

        /// <summary>공격 전 스냅샷 대비 실제로 준 피해 합계(방어 동료·격파된 캐릭터 포함).
        /// 39027 메이저 도모의 '그 공격으로 준 피해' 판정용.</summary>
        public int W66SnapshotDamageDealt(Dictionary<Card, int> snapshot)
        {
            if (snapshot == null) return 0;
            int total = 0;
            foreach (KeyValuePair<Card, int> kv in snapshot)
            {
                Card c = kv.Key;
                if (c == null) continue;
                bool inPlay = Players.Any(pl => pl.Identity == c) || AllPlay.Contains(c);
                if (inPlay) total += Math.Max(0, c.Damage - kv.Value);
                else total += Math.Max(0, c.MaxHp - kv.Value);   // 격파돼 떠난 캐릭터는 남은 체력만큼 맞았다
            }
            return total;
        }

        /// <summary>메인 음모 1B가 완료될 상황 — 위협을 비우고 챔피언에 평점.</summary>
        public bool W66MagogMainSchemeInterrupt()
        {
            if (!IsMagogScenario || MainScheme == null) return false;
            if (MainScheme.Def == null || MainScheme.Def.Code != "39002b" || IsTextBlanked(MainScheme)) return false;
            Say("'모조세움의 난투' (1B): 완료 대신 '챔피언'에 평점 카운터 2[per_hero]를 놓고 위협을 모두 제거합니다.");
            Threat = 0;
            MainScheme.Threat = 0;
            W66AddRatings(W66Champion, 2 * PlayerCount, "메인 음모 완료 대신");
            Ui.Refresh();
            return true;
        }

        // ─────────────────────────────────────────── 2. 스파이럴

        private void W66SetupSpiral()
        {
            var envs = new List<string>();
            foreach (string key in W66Modules)
            {
                string env = W66ShowEnvironmentFor(key);
                W66AddModuleCards(key, false);            // 환경을 뺀 나머지만 조우 덱으로
                if (!string.IsNullOrEmpty(env)) envs.Add(env);
            }
            Shuffle(EncounterDeck);
            // 무작위 [[쇼]] 환경 1장을 플레이에.
            if (envs.Count > 0)
            {
                int pick = Rng.Next(envs.Count);
                string first = envs[pick];
                envs.RemoveAt(pick);
                W66PlayEnvironment(first);
            }
            // 나머지 [[쇼]] 환경 + '궁지에 몰리다!' = 쇼 덱
            W66ShowDeck.Clear();
            foreach (string code in envs)
            {
                Card c = NewCard(code);
                c.Zone = Zone.SetAside;
                W66ShowDeck.Add(c);
            }
            Card cornered = NewCard("39017");
            cornered.Zone = Zone.SetAside;
            W66ShowDeck.Add(cornered);
            Shuffle(W66ShowDeck);
            Say($"쇼 덱을 만듭니다 — [[쇼]] 환경 {envs.Count}장 + '궁지에 몰리다!' 1장.");
            // '스파이럴 추적' 부가 음모(영속)
            Card search = NewCard("39016");
            search.Zone = Zone.EncounterDeck;
            PutSideScheme(search, "셋업", false);   // v3.15.8 — 셋업: 놓기
            W66Search = search;
            Say("스파이럴은 [[도주]] 면입니다 — 피해를 받지 않고, 메인 음모의 위협도 제거되지 않습니다.");
            Ui.Animate(AnimKind.BigBanner, null, "스파이럴!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>스파이럴의 지금 면이 [[도주]]인가.</summary>
        public bool W66SpiralEscaped
        {
            get
            {
                if (Villain == null || Villain.Def == null) return false;
                switch (Villain.Def.Code)
                {
                    case "39012a": case "39013a": case "39014a": return true;
                    default: return false;
                }
            }
        }

        public bool W66SpiralCornered => IsSpiralScenario && Villain != null && !W66SpiralEscaped;

        /// <summary>궁지 면에 필요한 순간이동 카운터 수.</summary>
        public int W66TeleportThreshold
        {
            get
            {
                if (Villain == null || Villain.Def == null) return 0;
                switch (Villain.Def.Code)
                {
                    case "39012b": return 3 * PlayerCount;
                    case "39013b": return 2 * PlayerCount;
                    case "39014b": return 3 * PlayerCount;
                    default: return 0;
                }
            }
        }

        /// <summary>[[도주]] 면 — 공격 대신 암약한다(강제 난입).</summary>
        public bool W66SpiralSchemesInsteadOfAttacking => IsSpiralScenario && W66SpiralEscaped && Form == Form.Hero && !IsTextBlanked(Villain);

        public void W66SpiralActivate()
        {
            if (Villain == null || GameEnded) return;
            string vname = Villain.Def.Ko;
            if (Villain.Confused)
            {
                Villain.Status &= ~Status.Confused;
                Say($"{Josa.Iga(vname)} 혼란 상태라 암약하지 못합니다. (혼란 제거)");
                Ui.Animate(AnimKind.Status, Villain.Uid, "혼란!");
                W66SpiralAfterActivation();
                Ui.Refresh();
                Ui.Pause(320);
                return;
            }
            int icons = DrawBoostCards(1, vname + " 암약", BoostKind.Scheme, VillainScheme);
            int threat = VillainScheme + icons;
            threat = OfferEmergencyInterrupt(threat, vname);   // 비상사태 — 도주 면 암약도 빌런 암약이다
            Say($"{vname} 암약 (암약 {VillainScheme} + 부스트 {icons} = 위협 {threat}) — [[도주]] 면이라 공격하지 않고 암약합니다.");
            PlaceThreat(MainScheme, threat, vname + " 암약", activationThreat: true, sourceCharacter: Villain);
            ResolveBoostEffects(false);
            W66SpiralAfterActivation();
            Ui.Refresh();
        }

        /// <summary>스파이럴이 활성화한 뒤 — 궁지 면이면 순간이동 카운터 1개.</summary>
        public void W66SpiralAfterActivation()
        {
            if (!IsSpiralScenario || Villain == null || GameEnded || IsTextBlanked(Villain)) return;
            if (W66SpiralEscaped) return;
            Villain.Counters += 1;
            Say($"{Villain.Name}: 순간이동 카운터 1개 → {Villain.Counters}/{W66TeleportThreshold}");
            if (Villain.Counters >= W66TeleportThreshold && W66TeleportThreshold > 0)
            {
                Say("순간이동 카운터가 가득 찼습니다 — 모두 제거하고 스파이럴이 [[도주]] 면으로 뒤집힙니다.");
                Villain.Counters = 0;
                W66SpiralFlip(false);
            }
            Ui.Refresh();
        }

        private string _w66VillainInciteUid;
        /// <summary>구간36 E3 — RRG FAQ(Dial M for Mojo): 빌런도 조우 카드라 39035의 선동 1을 얻고,
        /// 뒤집힘·단계 전환으로 새 면이 공개되면 그 선동이 해결된다. 같은 빌런 카드에 한 번만.</summary>
        public void W66ApplyVillainIncite()
        {
            if (Villain == null || Villain.Def == null || GameEnded) return;
            if (_w66VillainInciteUid == Villain.Uid) return;
            _w66VillainInciteUid = Villain.Uid;
            ApplyIncite(Villain);
        }

        /// <summary>스파이럴을 다른 면으로 뒤집는다 — 피해·카운터·장착은 그대로.</summary>
        public void W66SpiralFlip(bool toCornered)
        {
            if (Villain == null) return;
            string code = Villain.Def.Code;
            string next;
            switch (code)
            {
                case "39012a": next = "39012b"; break;
                case "39012b": next = "39012a"; break;
                case "39013a": next = "39013b"; break;
                case "39013b": next = "39013a"; break;
                case "39014a": next = "39014b"; break;
                case "39014b": next = "39014a"; break;
                default: return;
            }
            Card old = Villain;
            Card nextCard = NewCard(next);
            nextCard.Zone = Zone.Play;
            nextCard.MaxHp = nextCard.Def.Hp * PlayerCount;
            nextCard.Damage = old.Damage;
            nextCard.Counters = old.Counters;
            nextCard.Status = old.Status;
            nextCard.Exhausted = old.Exhausted;
            foreach (Card a in old.Attachments.ToList())
            {
                old.Attachments.Remove(a);
                nextCard.Attachments.Add(a);
                a.Host = nextCard;
            }
            Villain = nextCard;
            Say($"스파이럴이 {(toCornered ? "[[궁지]]" : "[[도주]]")} 면으로 뒤집힙니다. (피해 {nextCard.Damage}/{nextCard.MaxHp})");
            W66ApplyVillainIncite();   // 구간36 E3 — 새 면 공개 = 선동 해결
            Ui.Animate(AnimKind.Banner, null, toCornered ? "궁지!" : "도주!");
            Ui.Sound(SoundKind.Bad);
            if (toCornered && next == "39014b")
            {
                Say("스파이럴 (III) — 공개될 때: 플레이어 순서로 각 플레이어를 공격합니다 (일상 형태여도).");
                foreach (PlayerState p in LivingPlayersFromFirst())
                {
                    if (GameEnded) break;
                    if (p.Defeated) continue;
                    using (As(p)) W66SpiralAttackPlayer();
                }
            }
            Ui.Refresh();
        }

        private void W66SpiralAttackPlayer()
        {
            if (Villain == null || GameEnded) return;
            // 정식 공격 활성화(부스트·기절·활성화 뒤 순간이동 카운터 포함).
            VillainAttacks("스파이럴 (III) 공개될 때");
        }

        /// <summary>쇼 덱 맨 위를 공개한다 — 배반이면 해결하고, 환경이면 플레이에 놓는다.</summary>
        public Card W66RevealShowDeck(string why)
        {
            if (W66ShowDeck.Count == 0)
            {
                Say($"{why}: 쇼 덱이 비어 있습니다.");
                return null;
            }
            Card c = W66ShowDeck[0];
            W66ShowDeck.RemoveAt(0);
            Say($"{why}: 쇼 덱 맨 위 — '{c.Name}'");
            if (c.Def.Kind == CardType.Treachery)
            {
                c.Zone = Zone.Play;
                ResolveTreachery(c);
                return c;
            }
            W66RevealShowEnvironment(c, why);
            return c;
        }

        /// <summary>새 [[쇼]] 환경을 무대에 올린다 — 이전 [[쇼]] 환경은 규칙대로 처리한다.</summary>
        public void W66RevealShowEnvironment(Card c, string why)
        {
            if (c == null) return;
            foreach (Card other in W66AllPlay.Where(x => x.Def != null && W66IsShowEnvironment(x.Def.Code)).ToList())
            {
                if (other == c) continue;
                W66DiscardShowEnvironment(other);
            }
            c.Zone = Zone.Play;
            if (!Play.Contains(c)) Play.Add(c);
            Say($"[[쇼]] 환경 {Josa.QIga(c.Name)} 무대에 오릅니다. ({why})");
            Ui.Animate(AnimKind.Banner, null, c.Name + "!");
            Ui.Sound(SoundKind.Bad);
            W66GrantSettingTough();
            Ui.Refresh();
        }

        /// <summary>[[쇼]] 환경을 버린다 — 스파이럴 1B면 쇼 덱 맨 아래로.</summary>
        public void W66DiscardShowEnvironment(Card c)
        {
            if (c == null) return;
            W66RemoveFromAllPlay(c);
            if (IsSpiralScenario && MainScheme != null && MainScheme.Def != null && MainScheme.Def.Code == "39015b" && !IsTextBlanked(MainScheme))
            {
                c.Zone = Zone.SetAside;
                c.FaceDown = true;
                if (!W66ShowDeck.Contains(c)) W66ShowDeck.Add(c);
                Say($"{Josa.QEul(c.Name)} 버리는 대신 쇼 덱 맨 아래에 놓습니다. (1B 강제 난입)");
                return;
            }
            c.Zone = Zone.EncounterDiscard;
            EncounterDiscard.Add(c);
            Say($"{Josa.QEul(c.Name)} 버립니다.");
        }

        /// <summary>'스파이럴 추적'의 마지막 위협이 제거되면 쇼 덱 맨 위를 공개하고 위협을 다시 놓는다.</summary>
        public void W66AfterThreatRemoved(Card scheme, bool cleared)
        {
            if (!IsMojoMania || !cleared || scheme == null || scheme.Def == null) return;
            if (IsSpiralScenario && scheme.Def.Code == "39016")
            {
                Say("'스파이럴 추적': 마지막 위협이 제거되어 쇼 덱 맨 위를 공개하고 위협 3[per_hero]을 다시 놓습니다.");
                W66RevealShowDeck("스파이럴 추적");
                if (!GameEnded) scheme.Threat = 3 * PlayerCount;
            }
        }

        // ─────────────────────────────────────────── 3. 모조

        private void W66SetupMojo()
        {
            W66SetAsideModules.Clear();
            W66SetAsideModules.AddRange(W66Modules);
            W66Wheel = W66PlayEnvironment("39026a");
            Say("'장르의 수레바퀴'가 [[회전 중]] 면으로 돌아갑니다.");
            Say($"따로 놓은 모듈러: {string.Join(", ", W66SetAsideModules.Select(k => { ModuleInfo m = CardDatabase.Module(k); return m != null ? m.Ko : k; }))}");
            // 1B '공개될 때' — 따로 놓은 세트 1종을 무작위로 무대에 올린다.
            W66MojoRevealSetAside("1B 공개");
            Ui.Animate(AnimKind.BigBanner, null, "모조매니아!");
            Ui.Sound(SoundKind.Bad);
        }

        /// <summary>따로 놓은 모듈러 1종을 골라 [[쇼]] 환경을 공개하고 나머지를 조우 덱에 섞는다.</summary>
        private bool W66MojoRevealSetAside(string why, bool restOnTop = false)
        {
            if (W66SetAsideModules.Count == 0)
            {
                Say($"{why}: 따로 놓은 모듈러 세트가 남아 있지 않습니다.");
                return false;
            }
            int pick = Rng.Next(W66SetAsideModules.Count);
            string key = W66SetAsideModules[pick];
            W66SetAsideModules.RemoveAt(pick);
            W66LastSetAsideKey = key;
            ModuleInfo mod = CardDatabase.Module(key);
            string envCode = W66ShowEnvironmentFor(key);
            if (!string.IsNullOrEmpty(envCode))
            {
                Card env = NewCard(envCode);
                W66RevealShowEnvironment(env, why + " — " + (mod != null ? mod.Ko : key));
            }
            List<Card> rest = W66AddModuleCards(key, false);
            if (restOnTop)
            {
                // 구간36 A2 — "그 세트의 나머지를 섞어 조우 덱 맨 위에": 세트 카드만 섞고
                // 나머지 덱 순서는 건드리지 않는다. 기존 덱에 있던 같은 세트 카드도 끌어오지 않는다.
                foreach (Card c in rest) EncounterDeck.Remove(c);
                Shuffle(rest);
                EncounterDeck.InsertRange(0, rest);
                W66LastModuleTopCount = rest.Count;
            }
            else Shuffle(EncounterDeck);
            Say($"{why}: '{ (mod != null ? mod.Ko : key) }' 세트를 무대에 올렸습니다. (남은 따로 놓기 {W66SetAsideModules.Count}종)");
            return true;
        }

        /// <summary>수레바퀴(멈춤) — 빌런 페이즈 3단계 시작 시.</summary>
        public void W66WheelStoppedInterrupt()
        {
            if (!IsMojoScenario || W66Wheel == null || !W66InPlay(W66Wheel)) return;
            if (W66Wheel.Def.Code != "39026b") return;
            Say("'장르의 수레바퀴' (멈춤): 따로 놓은 세트 1종을 무작위로 무대에 올립니다.");
            if (!W66MojoRevealSetAside("수레바퀴", true)) return;
            int top = W66LastModuleTopCount;
            if (top > 0) Say($"그 세트의 카드 {top}장을 조우 덱 맨 위에 놓습니다.");
            // 선 플레이어에게 뒷면 조우 카드 2장.
            PlayerState first = Players.Count > Math.Max(0, FirstPlayerIndex)
                ? Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))]
                : Active;
            for (int i = 0; i < 2; i++) W66GiveFacedownEncounter(first, "수레바퀴 (멈춤)");
            // 이 카드를 [[회전 중]] 면으로 되돌린다.
            W66Wheel = W66FlipEnvironment(W66Wheel, "39026a");
            Say("'장르의 수레바퀴'가 다시 [[회전 중]] 면으로 돌아갑니다.");
            Ui.Refresh();
        }

        /// <summary>수레바퀴 멈춤 때 맨 위에 놓은 세트 카드 수.</summary>
        public int W66LastModuleTopCount { get; private set; }

        /// <summary>마지막으로 무대에 올린 세트 키(수레바퀴용).</summary>
        public string W66LastSetAsideKey { get; private set; }

        /// <summary>조우 덱이 다시 섞였을 때 — 수레바퀴([[회전 중]]) 판정.</summary>
        public void W66OnEncounterDeckReset()
        {
            if (!IsMojoScenario || W66Wheel == null || !W66InPlay(W66Wheel)) return;
            if (W66Wheel.Def.Code != "39026a") return;
            if (W66SetAsideModules.Count == 0)
            {
                Lose("'장르의 수레바퀴': 따로 놓은 모듈러 세트가 남아 있지 않습니다. 플레이어들이 패배합니다.");
                return;
            }
            W66Wheel = W66FlipEnvironment(W66Wheel, "39026b");
            Say("조우 덱이 다시 섞였습니다 — '장르의 수레바퀴'가 [[멈춤]] 면으로 뒤집힙니다.");
            Ui.Refresh();
        }

        /// <summary>모조 (I·II·III) 강제 반응 — 당신의 턴이 끝난 뒤 조우 덱을 버리고 위협을 놓는다.</summary>
        public void W66MojoAfterPlayerTurn(PlayerState p)
        {
            if (!IsMojoScenario || p == null || p.Defeated || GameEnded) return;
            if (Villain == null || Villain.Def == null) return;
            int n;
            switch (Villain.Def.Code)
            {
                case "39022": n = 3; break;
                case "39023": n = 4; break;
                case "39024": n = 5; break;
                default: return;
            }
            if (Form == Form.AlterEgo) return;   // '강제 반응 (히어로)'
            int placed = 0;
            // 구간36 — 덱 버리기는 비면 멈추고, 그 뒤 재섞기+가속(수레바퀴 뒤집힘 포함).
            for (int i = 0; i < n && EncounterDeck.Count > 0; i++)
            {
                Card top = TopEncounter();
                if (top == null) break;
                ToEncounterDiscard(top);
                if (top.Def != null && top.Def.Set != "mojo") placed++;
                Say($"모조: 조우 덱 맨 위 {Josa.QEul(top.Name)} 버립니다. (모조 세트 아님 → 위협 +{(top.Def != null && top.Def.Set != "mojo" ? 1 : 0)})");
            }
            ResetEncounterDeckIfEmpty();
            if (placed > 0 && Identity != null)
            {
                Identity.Threat += placed;
                Say($"모조: 이번 턴에 버린 카드 중 모조 세트가 아닌 카드 {placed}장 → 히어로에 위협 {placed} (합계 {Identity.Threat})");
                Ui.Animate(AnimKind.Flash, Identity.Uid, null);
            }
            Ui.Refresh();
        }

        /// <summary>
        /// 위협을 메인 음모로 옮기는 공용 경로 — 옮긴 직후 임계치 판정을 반드시 거친다.
        /// 직접 Threat += 로 옮기던 커튼 콜·모조는 기본이지·모조 1B가 임계치를 넘어도
        /// 패배/진행이 일어나지 않던 것을 막는다(봇 검수 2026-12-15: 40/25·21/19).
        /// 결정8-4(2026-12-24) — 위협 이동은 목적지에 위협이 놓이는 것으로 취급해
        /// 큰 책임 등 위협 배치 난입 창을 연다(PlaceThreat 경유).
        /// </summary>
        public void W66MoveThreatToMainScheme(int n, string logLine)
        {
            if (n <= 0) return;
            Say(logLine);
            PlaceThreat(MainScheme, n, "위협 이동");
            Ui.Refresh();
        }

        /// <summary>모조 1B — 캐릭터가 뒤집히거나 플레이를 떠나면 그 위협을 메인 음모로 옮긴다.</summary>
        public void W66MoveCharacterThreat(Card character)
        {
            if (!IsMojoScenario || character == null || GameEnded) return;
            if (MainScheme == null || MainScheme.Def == null || MainScheme.Def.Code != "39025b" || IsTextBlanked(MainScheme)) return;
            if (character.Def == null || !character.Def.IsCharacter) return;
            if (character.Threat <= 0) return;
            int n = character.Threat;
            character.Threat = 0;
            W66MoveThreatToMainScheme(n,
                $"'{character.Name}'의 위협 {Josa.Eul(n)} 메인 음모로 옮깁니다. (모조 1B) → {Threat + n}/{MainSchemeMax}");
        }

        // ══════════════════════════════════════════════════════ 장르 [[배경]] 환경 상시 효과

        public bool W66SettingInPlay(string code) =>
            W66AllPlay.Any(c => c != null && c.Def != null && c.Def.Code == code && c.Zone == Zone.Play
                && !IsTextBlanked(c));

        public bool W66CrimeSetting => W66SettingInPlay("39035");
        public bool W66FantasySetting => W66SettingInPlay("39041");
        public bool W66HorrorSetting => W66SettingInPlay("39047");
        public bool W66SciFiSetting => W66SettingInPlay("39053");
        public bool W66SitcomSetting => W66SettingInPlay("39060");
        public bool W66WesternSetting => W66SettingInPlay("39066");

        /// <summary>범죄 — 각 아군 캐릭터 저지 +1.</summary>
        /// <summary>완강 — 아드레날린 폭발이 붙은 마고그 · [[도주]] 면의 스파이럴은 기절·혼란이 되지 않는다.</summary>
        public bool W66IsStalwart(Card target)
        {
            if (target == null || Villain == null || !ReferenceEquals(target, Villain)) return false;
            return Villain.Attachments.Any(a => a.Def != null && a.Def.Code == "39005" && !IsTextBlanked(a));
        }

        /// <summary>스파이럴 [[도주]] 면 — 기절만 불가하다(혼란은 가능).</summary>
        public bool W66BlocksStun(Card target)
        {
            return target != null && Villain != null && ReferenceEquals(target, Villain) &&
                   IsSpiralScenario && W66SpiralEscaped && !IsTextBlanked(Villain);
        }

        /// <summary>법과 질서(범죄) — 각 아군 캐릭터 공격 -2.</summary>
        public int W66FriendlyAtkPenalty() =>
            SideSchemes.Any(s => s != null && s.Def != null && s.Def.Code == "39038" && !IsTextBlanked(s)) ? 2 : 0;

        /// <summary>포위망 — 빌런은 피해를 받을 수 없다.</summary>
        public bool W66VillainDamageImmune =>
            SideSchemes.Any(s => s != null && s.Def != null && s.Def.Code == "39039" && !IsTextBlanked(s));

        /// <summary>범죄 — 각 아군 캐릭터 저지 +1.</summary>
        public int W66FriendlyThwBonus() => W66CrimeSetting ? 1 : 0;

        /// <summary>판타지 — 각 플레이어 손패 +1.</summary>
        public int W66HandBonus() => W66FantasySetting ? 1 : 0;

        /// <summary>범죄 — 다른 각 조우 카드 선동 +1.</summary>
        public int W66InciteBonus(Card c)
        {
            if (!W66CrimeSetting || c == null || c.Def == null) return 0;
            if (c.Def.Code == "39035") return 0;
            return 1;
        }

        /// <summary>호러 — 각 하수인 신속.</summary>
        public bool W66MinionsHaveQuickstrike => W66HorrorSetting;

        /// <summary>호러 — 동료가 하수인을 공격한 뒤 결과 피해 -1.</summary>
        public int W66AllyConseqReduction(Card ally, Card target)
        {
            if (!W66HorrorSetting) return 0;
            if (target == null || target.Def == null || target.Def.Kind != CardType.Minion) return 0;
            return 1;
        }

        /// <summary>SF — 각 하수인·동료 강인함.</summary>
        public bool W66MinionsAndAlliesTough => W66SciFiSetting;

        /// <summary>시트콤 — 각 의무 카드 가속 아이콘 1개.</summary>
        public int W66ObligationAccel()
        {
            if (!W66SitcomSetting) return 0;
            return W66AllPlay.Count(c => c != null && c.Def != null && c.Def.Kind == CardType.Obligation);
        }

        /// <summary>서부극 — 각 적의 공격 압살.</summary>
        public bool W66EnemyAttacksOverkill => W66WesternSetting;

        /// <summary>
        /// 서부극 — 캐릭터가 피해를 받을 때 +1.
        /// 웨이브7 확인 필요 1 — 간접 피해는 1점마다 별개의 피해이므로 점마다 +1이 붙는
        /// 현행을 유지한다(Encounter.ApplyIndirectDamage가 1점씩 DealDamage를 부른다).
        /// </summary>
        public int W66DamageIncrease(Card target)
        {
            if (!W66WesternSetting || target == null || target.Def == null) return 0;
            return target.Def.IsCharacter ? 1 : 0;
        }

        /// <summary>SF 환경이 나오면 지금 있는 하수인·동료에게 강인함을 준다.</summary>
        public void W66GrantSettingTough()
        {
            if (!W66SciFiSetting) return;
            foreach (Card m in Minions) if (m != null && !m.Tough && m.MaxHp > 0) m.Status |= Status.Tough;
            foreach (PlayerState p in Players)
            {
                if (p == null) continue;
                foreach (Card a in p.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally))
                    if (!a.Tough) a.Status |= Status.Tough;
            }
        }

        /// <summary>SF — 동료가 등장하면 강인함 1장.</summary>
        public void W66SciFiAllyEnter(Card ally)
        {
            if (W66SciFiSetting && ally != null && !ally.Tough) ally.Status |= Status.Tough;
        }

        /// <summary>39059 아이스-테로이드 M이 플레이 영역에 있어 각 하수인이 경호·순찰을 얻는가.</summary>
        public bool W66IceTeroidInPlay =>
            SideSchemes.Any(s => s != null && s.Def != null && s.Def.Code == "39059" && !IsTextBlanked(s));

        /// <summary>39061 가족 문제 — 그 플레이어의 서포트 본문이 무효인가.</summary>
        public bool W66FamilyMattersBlanked(Card c)
        {
            if (c == null || c.Def == null || c.Def.Kind != CardType.Support) return false;
            foreach (PlayerState p in Players)
            {
                if (p == null || !p.Play.Contains(c)) continue;
                return p.Play.Any(x => x != null && x.Def != null && x.Def.Code == "39061");
            }
            return false;
        }

        /// <summary>39062 성장통 — 지금 플레이어의 업그레이드 플레이 비용 +2.</summary>
        public int W66UpgradeCostIncrease(CardDef def)
        {
            if (def == null || def.Kind != CardType.Upgrade) return 0;
            return Play.Any(c => c != null && c.Def != null && c.Def.Code == "39062") ? 2 : 0;
        }

        /// <summary>39063 별난 커플 — 지금 플레이어의 동료 한도 -2.</summary>
        public int W66AllyLimitModifier() =>
            Play.Any(c => c != null && c.Def != null && c.Def.Code == "39063") ? -2 : 0;

        /// <summary>39064 이별 에피소드(각 조우 카드 위험) · 39065 내가 하는 거 봐(위험 인쇄).</summary>
        public bool W66PerilGranted(Card c)
        {
            if (c != null && c.Def != null && c.Def.Code == "39065") return true;
            return W66AllPlay.Any(x => x != null && x.Def != null && x.Def.Code == "39064");
        }

        /// <summary>시트콤 — 의무 카드를 버린 뒤 선택 반응: 그 플레이어가 1장 뽑을 수 있다.</summary>
        public void W66AfterObligationDiscarded(PlayerState p, string why)
        {
            if (!W66SitcomSetting || p == null || p.Defeated) return;
            using (As(p))
            {
                var prompt = new ChoicePrompt
                {
                    Title = "모조는 못말려",
                    Message = "의무 카드를 버렸습니다. 카드 1장을 뽑을까요?",
                    PreviewCode = "39060",
                    CancelLabel = "넘어간다"
                };
                prompt.Add("카드 1장을 뽑는다");
                if (Choose(prompt) != 0) return;
                DrawToHand(1);
                Say($"모조는 못말려: 의무를 버려 카드 1장을 뽑습니다. ({why})");
            }
        }
    }
}
