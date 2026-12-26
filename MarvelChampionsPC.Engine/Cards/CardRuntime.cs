using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards
{
    /// <summary>
    /// 새 카드 등록 시스템의 실행 파사드 — 카드 효과 해석기와 카드 핸들러가 게임 상태에
    /// 접근하는 유일한 통로다.
    ///
    /// 왜 필요한가:
    ///  · 지금까지 카드 효과는 <c>Game</c> 의 거대한 switch 안에만 있었다. 그래서 새 카드를
    ///    추가하려면 3,000줄짜리 파일을 열어 case 를 끼워 넣어야 했고, 카드 하나의 플레이·발동·
    ///    등장 효과가 서로 다른 파일·다른 메서드에 흩어졌다.
    ///  · 이 파사드는 그 내부 프리미티브(DealDamage·RemoveThreat·StrikeAndRetaliate …)를
    ///    카드 단위 코드가 쓸 수 있는 좁고 안정된 표면으로 노출한다. 여기 있는 메서드의 동작은
    ///    기존 switch 가 쓰던 것과 **완전히 같은 게임 함수**를 호출하므로, 카드를 이관해도
    ///    로그·상태가 1비트도 달라지지 않는다(골든 해시로 검증).
    ///
    /// 모든 멤버는 "지금 처리 중인 플레이어"(Game.Active) 기준이다 — ExecuteCard 가
    /// <c>using (As(controller))</c> 안에서 해석기를 부르기 때문이다.
    /// </summary>
    public sealed class CardRuntime
    {
        internal readonly Game G;

        internal CardRuntime(Game game)
        {
            G = game;
        }

        public Game Game { get { return G; } }

        /// <summary>
        /// v3.15.8 — 지금 해석기를 부르게 한 이벤트 문맥. 핸들러가 <c>rt.IsRevealed</c> 로
        /// '공개될 때'인지 '플레이에 놓일 때'인지 판단하는 데 쓴다.
        /// (디스패치 경로 밖에서 만든 파사드 — 자원·장착·플레이 제한 판정 — 는 null 이고,
        ///  그 때 IsRevealed 는 true 다: 공개 경로의 판정만 있다.)
        /// </summary>
        public CardEventContext Ctx { get; internal set; }

        /// <summary>
        /// 이번 하수인·부가 음모 배치가 공개(reveal)인가. 원작 RRG: <b>When Revealed</b> 능력은
        /// 공개될 때만 실행하고, 다른 효과로 <b>put into play</b> 된 경우에는 실행하지 않는다.
        /// 기본값 true(문맥이 없거나 시점을 지정하지 않은 옛 호출은 공개로 본다).
        /// </summary>
        public bool IsRevealed { get { return Ctx == null || Ctx.IsRevealed; } }

        // ── 플레이어 · 형태
        public Card Identity { get { return G.Identity; } }
        public Form Form { get { return G.Form; } }
        public int PlayerCount { get { return G.PlayerCount; } }
        public PlayerState Active { get { return G.Active; } }
        public bool Aerial { get { return G.Aerial; } }
        public int HeroAtk { get { return G.HeroAtk; } }
        public int HeroThw { get { return G.HeroThw; } }
        public string HeroName { get { return G.HeroName; } }
        public List<Card> Hand { get { return G.Hand; } }
        /// <summary>잔존 근사 17 — 손 진입 공용 진입점(반응 훅 포함).</summary>
        public bool EnterHand(Card card) { return G.EnterHand(G.Active, card); }
        public bool EnterHand(PlayerState owner, Card card) { return G.EnterHand(owner, card); }
        public List<Card> Play { get { return G.Play; } }
        public List<Card> Deck { get { return G.Deck; } }
        public List<Card> Discard { get { return G.Discard; } }
        /// <summary>구간11 재검수 B — 진짜 부가 음모만(캉 3B는 메인 음모라 제외,
        /// 다른 시간대 부가 음모도 제외). 원본 목록이 필요하면 Game.SideSchemes.</summary>
        public List<Card> SideSchemes { get { return G.VisibleSideSchemes(); } }
        public List<Card> Minions { get { return G.Minions; } }
        public Card Villain { get { return G.Villain; } }
        public Card MainScheme { get { return G.MainScheme; } }
        public int Threat { get { return G.Threat; } }
        public bool CrisisInPlay { get { return G.CrisisInPlay; } }
        public bool GameEnded { get { return G.GameEnded; } }
        public IEnumerable<Card> Enemies { get { return G.Enemies; } }
        public int VillainStage { get { return G.VillainStage; } }

        // ── 진행 플래그(카드 효과가 쓰는 것만)
        public int LeadFromTheFront { get { return G.LeadFromTheFront; } set { G.LeadFromTheFront = value; } }
        public int HelicarrierBonus { get { return G.HelicarrierBonus; } set { G.HelicarrierBonus = value; } }
        public bool AerialTemp { get { return G.AerialTemp; } set { G.AerialTemp = value; } }
        public bool AerialRoundTemp { get { return G.AerialRoundTemp; } set { G.AerialRoundTemp = value; } }
        public int EventDamageBonus { get { return G.EventDamageBonus; } }
        public int AttackEnergyBonusPending { get { return G.AttackEnergyBonusPending; } }
        public int EventThreatBonus { get { return G.EventThreatBonus; } }
        public bool AvengersAssembleUsed { get { return G.AvengersAssembleUsed; } }
        public int AvengerAllyDiscount { get { return G.AvengerAllyDiscount; } set { G.AvengerAllyDiscount = value; } }

        // ── 로그 · 연출
        public void Say(string text) { G.Say(text); }
        /// <summary>v3.5 — 준비(24027 미스터 피어의 추가 비용 포함).</summary>
        public bool TryReady(Card c, string reason, PlayerState payer = null, bool extraCostAlreadyPaid = false) { return G.TryReady(c, reason, payer, extraCostAlreadyPaid); }
        public void Animate(AnimKind kind, string targetUid, string text, string attackerUid = null)
        { G.Ui.Animate(kind, targetUid, text, attackerUid); }
        public void Pause(int ms) { G.Ui.Pause(ms); }
        public void Sound(SoundKind kind) { G.Ui.Sound(kind); }
        public void Refresh() { G.Ui.Refresh(); }

        // ── 선택
        public int Choose(ChoicePrompt prompt) { return G.Choose(prompt); }
        public Card PickEnemy(string title, bool allowVillain = true, bool allowMinions = true,
                              bool ignoreGuard = false, IList<Card> exclude = null, bool mandatory = false)
        { return G.PickEnemy(title, allowVillain, allowMinions, ignoreGuard, exclude, mandatory); }
        public Card PickSchemeForThreatRemoval(int amount) { return G.PickSchemeForThreatRemoval(amount); }
        /// <summary>2026-12-24 전수조사 구간2 — 저지(thwart) 분류면 순찰 필터를 적용한다.</summary>
        public Card PickSchemeForThreatRemoval(int amount, bool thwart) { return G.PickSchemeForThreatRemoval(amount, thwart); }
        public Card PickSchemeForThreatRemoval(int amount, string progress) { return G.PickSchemeForThreatRemoval(amount, progress); }
        public Card PickSchemeForThreatRemoval(int amount, string progress, bool mandatory) { return G.PickSchemeForThreatRemoval(amount, progress, mandatory); }
        public Card PickCharacter(string title, List<Card> candidates, bool mandatory = false, int chooserIndex = -1) { return G.PickCharacter(title, candidates, mandatory, chooserIndex); }
        /// <summary>2026-12-24 — 강제 탐색은 취소 불가, 후보가 있으면 반드시 고른다.</summary>
        public Card PickSearchCandidate(string title, List<Card> candidates) { return G.PickSearchCandidate(title, candidates); }
        public Card PickAlly(string title, bool requireReady = true, bool forceChoice = true)
        { return G.PickAlly(title, requireReady, forceChoice); }

        // ── 효과 프리미티브
        public void StrikeAndRetaliate(Card attacker, Card target, int amount, string source, bool heavy)
        { G.StrikeAndRetaliate(attacker, target, amount, source, heavy); }
        /// <summary>v3.15.11 — 압살(overkill) 인자를 넘기는 오버로드.</summary>
        public void StrikeAndRetaliate(Card attacker, Card target, int amount, string source, bool heavy, bool overkill)
        { G.StrikeAndRetaliate(attacker, target, amount, source, heavy, overkill); }
        /// <summary>v3.15.17 — 관통(piercing) 인자를 넘기는 오버로드(RRG Piercing p.32 — 0피해면 강인함 유지).</summary>
        public void StrikeAndRetaliate(Card attacker, Card target, int amount, string source, bool heavy, bool overkill, bool piercing)
        { G.StrikeAndRetaliate(attacker, target, amount, source, heavy, overkill, piercing); }
        /// <summary>웨이브4 재검사(23) — 이 공격만 원거리를 얻는 경우(미사일 발사대 23006) 보복을 받지 않는다.</summary>
        public void StrikeAndRetaliateRanged(Card attacker, Card target, int amount, string source, bool heavy)
        { G.StrikeAndRetaliate(attacker, target, amount, source, heavy, false, false, true); }
        public bool EnemiesContain(Card c) { return c != null && G.Enemies.Contains(c); }
        /// <summary>피해 뒤 후속 효과 대상 — 빌런 단계가 넘어갔으면 같은 캐릭터인 새 단계 카드.</summary>
        public Card EnemyAsSameCharacter(Card c) { return G.EnemyAsSameCharacter(c); }
        public void DealDamage(Card target, int amount, string source, bool heavy = false)
        { G.DealDamage(target, amount, false, source, heavy, sourceCard: Ctx != null ? Ctx.Card : null); }
        public void RemoveThreat(Card scheme, int amount, string source, bool viaHeroThwart)
        {
            G.RemoveThreat(scheme, amount, source,
                viaHeroThwart ? ThreatRemovalSource.HeroThwart : ThreatRemovalSource.Direct,
                sourceCard: Ctx != null ? Ctx.Card : null);
        }

        /// <summary>
        /// v3.8.4 — 출처를 직접 지정하는 버전(조우 카드·빌런·시나리오 효과는 <see cref="ThreatRemovalSource.Encounter"/>).
        /// 조우 효과 중에는 <c>Game.InEncounterEffect</c> 가 자동으로 서므로 생략해도 우 효과로 판정된다.
        /// </summary>
        public void RemoveThreat(Card scheme, int amount, string source, ThreatRemovalSource via)
        {
            G.RemoveThreat(scheme, amount, source, via,
                sourceCard: Ctx != null ? Ctx.Card : null);
        }
        public void Heal(Card target, int amount) { G.Heal(target, amount); }
        public void Draw(int count) { G.DrawToHand(count); }
        public void DrawFor(PlayerState p, int n) { G.DrawFor(p, n); }
        public void AddStatus(Card target, Status status, string name) { G.AddStatus(target, status, name); }
        public void DiscardFromPlay(Card c, string reason = null) { G.DiscardFromPlay(c, reason); }
        public void StripToughForPlayerAttack(Card target, bool piercing) { G.StripToughForPlayerAttack(target, piercing); }
        public bool HasTrait(Card c, string trait) { return G.HasTrait(c, trait); }
        public void ForEachPlayer(Action<PlayerState> action) { G.ForEachPlayer(action); }
        public PlayerState ChooseOnePlayer(string title, string message, bool cancelable = false) { return G.ChooseOnePlayer(title, message, null, cancelable); }
        public Card NewCard(string code) { return G.NewCard(code); }
        public void DiscardCardFromHand(Card c, string reason = null) { G.DiscardFromHand(c, reason); }
    }
}
