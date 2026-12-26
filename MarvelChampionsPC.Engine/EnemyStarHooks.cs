using System;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// 큰 작업 대기 2번 — 하수인이 다른 적을 공격할 때(헤드풀 44014·문드래곤 19013)
    /// 공격자 본인의 인쇄 ★ 능력 통일 디스패처.
    ///
    /// 분류 기준은 영문 원문의 격발 조건이다.
    /// - 발동: "After X attacks"(대상 무관), "After X attacks and damages a character",
    ///   "After X attacks and defeats a character", "After X attacks a character",
    ///   "When X attacks"(강제 난입), 정적 "X's attacks gain …".
    /// - 미발동: "attacks you / damages you / you control"(당신 대상),
    ///   "activates / activates against you"(이 공격은 활성화가 아니다),
    ///   "schemes"(암약), ★부스트(부스트 카드를 받지 않는다 —
    ///   악당 키워드는 "활성화할 때" 부스트를 주므로 카드 효과 공격에는 없다.
    ///   이미 뒷면으로 주어진 부스트도 활성화 때까지 공개하지 않는다).
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>
        /// 공격 개시 ★ 강제 난입. 반환값은 이번 공격 공격력 보정.
        /// 크로스파이어(24026)처럼 대상 자체를 바꾸는 경우 handled=true로 알린다.
        /// </summary>
        public int EnemyStarBeforeAttack(Card attacker, Card target, int atk, out bool handled)
        {
            handled = false;
            if (GameEnded || attacker == null || attacker.Def == null || target == null) return 0;
            if (IsTextBlanked(attacker)) return 0;
            switch (attacker.Def.Code)
            {
                case "24026": // 크로스파이어 — 공격할 때 남은 체력이 가장 적은 아군 캐릭터를 공격(압살·원거리)
                    handled = HoodCrossfireAttack(attacker, atk);
                    return 0;
                case "40116": // 슬랩 — 공격할 때 성장 카운터 1개, 카운터마다 이번 공격 +1
                    return W72NastyBoyAttackInterrupt(attacker);
                case "55038": // 그렌델 — 공격할 때 조우 덱 3장 버리고 배반마다 +1
                    return W99GrendellAttackBonus(attacker);
                case "24024": // 컨트롤러 — 공격이 캐릭터에게 피해를 줄 때 그 캐릭터의 ATK만큼 증가
                    {
                        int add = target == Villain ? VillainAtk : MinionAtk(target);
                        if (add > 0) Say($"컨트롤러: 공격 피해가 대상의 공격력만큼 +{add} 증가합니다.");
                        return add;
                    }
                case "24065": // 레커 — 방어되지 않은 공격이면 +2 (적 대상 공격은 방어자 선언이 없다)
                    Say("레커: 방어되지 않은 공격 → 공격력 +2");
                    return 2;
                case "42025": // 하푼 — [[비행]] 캐릭터를 공격하는 동안 +1
                    if (HasTrait(target, "Aerial"))
                    {
                        Say("하푼: 비행 캐릭터를 공격해 공격력 +1");
                        return 1;
                    }
                    return 0;
                default:
                    return 0;
            }
        }

        /// <summary>
        /// 공격 뒤 ★ 강제 반응. dealt=대상에게 실제로 준 피해,
        /// defeated=대상이 이 공격으로 격파됐는가, excess=초과 피해(맨불).
        /// </summary>
        public void EnemyStarAfterAttack(Card attacker, Card target, int dealt, bool defeated, int excess)
        {
            if (GameEnded || attacker == null || attacker.Def == null) return;
            bool blanked = IsTextBlanked(attacker);
            bool damaged = dealt > 0;
            bool targetInPlay = target != null && Enemies.Contains(target);

            if (!blanked)
            {
                switch (attacker.Def.Code)
                {
                    // ── "After X attacks" (대상 무관)
                    case "01131": // 타이거 샤크 — 강인함
                        if (Minions.Contains(attacker)) AddStatus(attacker, Status.Tough, "강인함");
                        break;
                    case "01177": // 욘 로그 — 프시케-마그니트론 위협 1
                        {
                            Card mag = SideSchemes.FirstOrDefault(s => s.Def != null && s.Def.Code == "01176");
                            if (mag != null) { Say("욘 로그: 프시케-마그니트론에 위협 1"); PlaceThreat(mag, 1, "욘 로그"); }
                            break;
                        }
                    case "01181": // 마담 하이드라 — 하이드라 군단 위협 2
                        MadameHydraLegionThreat();
                        break;
                    case "45135": // 장갑 유니바이크 — 배경 특수 해결
                        W83ResolveSettingSpecial("장갑 유니바이크");
                        break;
                    case "45160": // 스카라브 — 고대 의식 위협 1 (동료 격파 시 3이나 적 대상이라 1)
                        W83PlaceRitualThreat(1, "스카라브");
                        break;
                    case "56024": // 더 후드 — 범죄 지하세계 위협 1
                    case "56028": // 직소 — 피해를 줬으면 위협 2
                        W101AfterMinionAttack(attacker, damaged ? target : null);
                        break;
                    case "60140": // 맨불 — 초과 피해만큼 메인 음모 위협
                        if (excess > 0 && MainScheme != null)
                        {
                            Say($"맨불: 초과 피해 {excess}만큼 메인 음모에 위협을 놓습니다.");
                            PlaceThreat(MainScheme, excess, "맨불");
                        }
                        break;
                    case "62029": // 코튼마우스 — 같은 캐릭터를 2번 추가로 공격(단계당 1회)
                        EnemyStarCottonmouthExtra(attacker, target);
                        break;

                    // ── "After X attacks and damages a character"
                    case "02038": // 스콜피온
                    case "21086": // 슈퍼자이언트
                    case "21156": // 라우페이
                    case "24015": // 그리핀
                    case "32074": // 블롭
                    case "40133": // 기어다니는 버드나무
                        if (damaged && targetInPlay)
                        {
                            Say($"{attacker.Name}: 공격에 피해를 입은 {Josa.Iga(target.Name)} 기절합니다.");
                            AddStatus(target, Status.Stunned, "기절");
                        }
                        break;
                    case "27162": // 스콜피온(시니스터 식스) — 이미 기절이면 피해 2
                        if (damaged && targetInPlay)
                        {
                            if (target.Stunned)
                            {
                                Say($"스콜피온: 이미 기절한 {target.Name}에게 피해 2점");
                                DealDamage(target, 2, false, "스콜피온");
                            }
                            else
                            {
                                Say($"스콜피온: 공격에 피해를 입은 {Josa.Iga(target.Name)} 기절합니다.");
                                AddStatus(target, Status.Stunned, "기절");
                            }
                        }
                        break;
                    case "35034": // 레이디 데스스트라이크 — 그 캐릭터의 소유자가 손에서 1장 무작위 버림.
                                  // 적 캐릭터는 소유자 손패가 없어 적용할 수 없다.
                        break;
                    case "39007": // 깜짝 도전자 — 챔피언 평점 1
                        if (damaged) W66AddRatings(W66Champion, 1, "깜짝 도전자의 공격");
                        break;
                    case "39051": // 뱀파이어 — 전부 회복, 없으면 강인함
                        W66VampireAfterAttack(attacker, damaged);
                        break;

                    // ── "After X attacks and defeats a character"
                    case "37026": // 벨라도나 — 메인 음모 위협 2 (W65EndMinionAttack이 맡는다)
                    case "37028": // 길드 암살자 — 메인 음모 위협 1 (동상)
                        break;
                    case "45182b": // 슈가맨 — 캐릭터를 격파했으면 피해 5 치료
                        if (defeated && Minions.Contains(attacker))
                        {
                            Say("슈가맨: 공격으로 캐릭터를 격파해 피해 5점을 치료합니다.");
                            Heal(attacker, 5);
                        }
                        break;

                    // ── "After X attacks a character"
                    case "54034": // 블리자드 — 얼음에 갇히다 장착, 없으면 기절
                        if (targetInPlay) EnemyStarBlizzard(attacker, target);
                        break;
                }
            }

            // 장착물 "공격한 뒤" 반응(38035 사이버네틱 강화)과 벨라도나·길드 암살자·
            // 암살자 길드는 W65 창이 맡는다. 적 격파는 W65 플래그에 안 잡히므로 여기서 세운다.
            if (defeated) W65AttackDefeatedCharacter = true;
            W65EndMinionAttack(attacker);
            Ui.Refresh();
        }

        /// <summary>코튼마우스(62029) — 적 대상 공격 뒤에도 같은 적을 2번 추가로 공격한다.</summary>
        private void EnemyStarCottonmouthExtra(Card attacker, Card target)
        {
            if (GameEnded || W115CottonmouthExtra) return;
            if (!Minions.Contains(attacker) || W115CottonmouthUsed.Contains(attacker)) return;
            if (target == null || !Enemies.Contains(target)) return;
            W115CottonmouthUsed.Add(attacker);
            Say("코튼마우스: 같은 캐릭터를 2번 추가로 공격합니다. (강제 반응)");
            W115CottonmouthExtra = true;
            try
            {
                for (int i = 0; i < 2 && !GameEnded; i++)
                {
                    if (!Minions.Contains(attacker)) break;
                    if (!Enemies.Contains(target))
                    {
                        Say("코튼마우스: 같은 캐릭터가 플레이 영역에 없어 남은 추가 공격을 하지 않습니다.");
                        break;
                    }
                    EnemyAttacksEnemy(attacker, target, "코튼마우스 추가 공격 " + (i + 1));
                }
            }
            finally { W115CottonmouthExtra = false; }
        }

        /// <summary>블리자드(54034) — 공격한 적 캐릭터에게 얼음에 갇히다 장착, 없으면 기절.</summary>
        private void EnemyStarBlizzard(Card attacker, Card target)
        {
            Card ice = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "54035")
                       ?? EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "54035");
            if (ice != null)
            {
                EncounterDeck.Remove(ice);
                EncounterDiscard.Remove(ice);
                Shuffle(EncounterDeck);
                ice.Zone = Zone.Play;
                ice.Host = target;
                target.Attachments.Add(ice);
                Say($"블리자드: 얼음에 갇히다를 {target.Name}에게 장착합니다.");
            }
            else
            {
                Say($"블리자드: 얼음에 갇히다가 없어 {Josa.Eul(target.Name)} 기절시킵니다.");
                AddStatus(target, Status.Stunned, "기절");
            }
            Ui.Refresh();
        }
    }
}
