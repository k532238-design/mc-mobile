using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 정리 4단계 묶음A(2026-12-25) — 피해 출처 전수 적용.
    /// 근사7 인쇄 자원 출처 판정 5장(드래곤 39042·고블린 39043·트롤 39044·
    /// 뱀파이어 39051·블롭 39055), 근사8 과거로 되돌리기 40033 등 행위자 기준,
    /// 근사15 교통 체증 60189 출처 캐릭터 전파.
    /// 설계: 호출부 수백 곳 인자 전수 대신 ①피해/위협 함수 선택적 출처 인자
    /// (알려진 자리만 연결, 진입 시 효과 범위 자동 연결) ②출처 이름→실물 전 구역·
    /// DB 정의 조회 폴백 ③행위자는 출처 조종자 우선·추정 폴백 축소.
    /// </summary>
    public static partial class Program
    {
        private static Card S4Minion(Game g, string code)
        {
            Card m = g.NewCard(code);
            m.Zone = Zone.Play;
            m.MaxHp = Math.Max(10, m.Def.Hp);
            m.EngagedWith = g.Active;
            g.Minions.Add(m);
            return m;
        }

        private static void CleanupStage4BundleA_20261225(StubUi ui)
        {
            Section("정리 4단계 묶음A — 피해 출처 전수 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;

            // ── 근사7 드래곤: 범위 없는 직접 피해도 출처 이름(버린 더미 실물)으로 [energy] 판정 2배
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card dragon = S4Minion(g, "39042");
                Card energyEv = g.NewCard("01088");   // 에너지 [energy][energy]
                energyEv.Zone = Zone.Discard;
                g.Discard.Add(energyEv);
                g.DealDamage(dragon, 2, false, energyEv.Name);
                Check(dragon.Damage == 4,
                    "근사7 드래곤 39042 범위 없는 직접 피해도 버린 더미 출처 이름으로 [energy] 2배",
                    "dmg=" + dragon.Damage);
                // [energy] 아닌 출처는 2배 없음 (어퍼컷 [physical], 실물 없음 → DB 정의 일치)
                g.DealDamage(dragon, 2, false, "어퍼컷");
                Check(dragon.Damage == 6,
                    "근사7 드래곤 [energy] 아닌 출처(DB 정의)는 2배 없음",
                    "dmg=" + dragon.Damage);
                // 꼬리표 출처도 정규화해 판정
                g.DealDamage(dragon, 1, false, "에너지 (부스트)");
                Check(dragon.Damage == 8,
                    "근사7 드래곤 '(부스트)' 꼬리표 출처도 카드명으로 정규화해 2배",
                    "dmg=" + dragon.Damage);
            }

            // ── 근사7 트롤: [mental] 출처 +1, 아니면 그대로
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card troll = S4Minion(g, "39044");
                g.DealDamage(troll, 2, false, "사이드 스텝");   // [mental], DB 정의
                Check(troll.Damage == 3,
                    "근사7 트롤 39044 범위 없는 [mental] 출처 피해 +1",
                    "dmg=" + troll.Damage);
                g.DealDamage(troll, 2, false, "어퍼컷");        // [physical]
                Check(troll.Damage == 5,
                    "근사7 트롤 [mental] 아닌 출처는 +1 없음",
                    "dmg=" + troll.Damage);
            }

            // ── 근사7 고블린: [physical] 출처만 피해, 아니면 거부 (범위 없는 직접 피해 포함)
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card goblin = S4Minion(g, "39043");
                goblin.MaxHp = 10;
                g.DealDamage(goblin, 2, false, "사이드 스텝");   // [mental] → 거부
                Check(goblin.Damage == 0,
                    "근사7 고블린 39043 [physical] 아닌 범위 없는 피해 거부",
                    "dmg=" + goblin.Damage);
                g.DealDamage(goblin, 2, false, "어퍼컷");        // [physical] → 통과
                Check(goblin.Damage == 2,
                    "근사7 고블린 [physical] 출처 피해는 통과",
                    "dmg=" + goblin.Damage);
                // 출처 카드를 직접 넘기면 이름이 라벨이어도 판정
                Card phys = g.NewCard("01054");
                g.DealDamage(goblin, 1, false, "라벨", sourceCard: phys);
                Check(goblin.Damage == 3,
                    "근사7 고블린 sourceCard 인자로 출처 확정 시 라벨이어도 통과",
                    "dmg=" + goblin.Damage);
                Card mental = g.NewCard("14015");
                g.DealDamage(goblin, 1, false, "어퍼컷", sourceCard: mental);
                Check(goblin.Damage == 3,
                    "근사7 고블린 sourceCard 확정 시 이름 폴백으로 뒤집지 않음",
                    "dmg=" + goblin.Damage);
            }

            // ── 근사7 뱀파이어·블롭: 범위 (attack) 라벨 직접 피해도 공격으로 판정
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card blob = S4Minion(g, "39055");
                Card atkCard = g.NewCard("01038");   // 동력 건틀릿 — 업그레이드 (attack) 라벨
                using (g.EffectScope(atkCard, null))
                    g.DealDamage(blob, 5, false, "라벨");
                Check(blob.Damage == 2,
                    "근사7 블롭 39055 (attack) 라벨 능력 직접 피해도 공격 상한 2",
                    "dmg=" + blob.Damage);
                // 공격이 아닌 직접 피해는 상한 없음
                g.DealDamage(blob, 3, false, "사이드 스텝");
                Check(blob.Damage == 5,
                    "근사7 블롭 공격 아닌 직접 피해는 상한 없음",
                    "dmg=" + blob.Damage);
            }

            // ── 근사7 보복 출처: 보복 캐릭터의 인쇄 자원으로 판정 (sourceCard 연결)
            {
                Game g = NewSetup(ui, "mojo", Difficulty.Normal, "sitcom", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card dragon = S4Minion(g, "39042");
                Card energyAlly = g.NewCard("01088");   // [energy] 출처 캐릭터 대역
                g.DealDamage(dragon, 2, false, "보복", sourceCard: energyAlly);
                Check(dragon.Damage == 4,
                    "근사7 보복 피해도 보복 캐릭터 인쇄 자원으로 드래곤 2배",
                    "dmg=" + dragon.Damage);
                // 이름에 보복 캐릭터가 박힌 출처 문자열도 정규화
                Card tigra = CaPlay(g, g.Active, "01051");   // 티그라 [mental]
                Card troll = S4Minion(g, "39044");
                g.DealDamage(troll, 2, false, "보복 (" + tigra.Name + ")");
                Check(troll.Damage == 3,
                    "근사7 '보복 (이름)' 출처도 보복 캐릭터 자원으로 트롤 +1",
                    "dmg=" + troll.Damage);
            }

            // ── 근사8 과거로 되돌리기: 범위 없는 직접 호출도 출처 이름 실물의 조종자 기준
            {
                var g = new Game(ui, 37);
                g.NewGame(new GameSetup("rhino", Difficulty.Normal, "bomb_scare", "cable")
                    { PlayerCount = 2, HeroKey2 = "domino" });
                g.SideSchemes.Clear(); g.Minions.Clear();
                Card bt = g.NewCard("40033");
                bt.Zone = Zone.Play; bt.Threat = 4;
                g.SideSchemes.Add(bt);
                PlayerState cable = g.Players[0], other = g.Players[1];
                foreach (PlayerState p in g.Players) { p.Form = Form.Hero; p.Hand.Clear(); }
                // 도미노(p1) 동료를 플레이에 두고, 활성은 케이블(p0)인 채 범위 없이
                // 그 동료 이름으로 위협 제거 → 행위자는 도미노라 40033 제거 불가
                Card otherAlly = CaPlay(g, other, "01051");
                g.ActiveIndex = 0; g.RecalcIdentity();
                g.RemoveThreat(bt, 1, otherAlly.Name);
                Check(bt.Threat == 4,
                    "근사8 40033 범위 없는 직접 제거도 출처 동료 조종자(다른 플레이어) 기준이라 불가",
                    "threat=" + bt.Threat);
                // 케이블 동료 이름이면 활성이 도미노여도 케이블 기준이라 가능
                Card cableAlly = CaPlay(g, cable, "01052");
                g.ActiveIndex = 1; g.RecalcIdentity();
                g.RemoveThreat(bt, 1, cableAlly.Name);
                Check(bt.Threat == 3,
                    "근사8 40033 출처 동료 조종자가 케이블이면 활성 플레이어와 무관하게 가능",
                    "threat=" + bt.Threat);
                // 피해도 같은 기준: 활성은 도미노, 출처는 케이블 동료 → 빌런 피해 불가
                int v0 = g.Villain.Damage;
                g.DealDamage(g.Villain, 2, false, cableAlly.Name);
                Check(g.Villain.Damage == v0,
                    "근사8 40033 범위 없는 직접 피해도 출처 조종자(케이블) 기준이라 빌런 피해 불가",
                    "vdmg=" + g.Villain.Damage);
                // 출처가 도미노 동료면 활성이 케이블이어도 빌런 피해 가능
                g.ActiveIndex = 0; g.RecalcIdentity();
                g.DealDamage(g.Villain, 2, false, otherAlly.Name);
                Check(g.Villain.Damage == v0 + 2,
                    "근사8 40033 출처 조종자가 다른 플레이어면 빌런 피해 가능",
                    "vdmg=" + g.Villain.Damage);
                // 조우 카드 이름 출처는 플레이어 제한 밖 (활성 케이블이어도 통과)
                g.DealDamage(g.Villain, 1, false, bt.Name);
                Check(g.Villain.Damage == v0 + 3,
                    "근사8 40033 조우 출처 피해는 활성 플레이어로 추정하지 않아 제한 밖",
                    "vdmg=" + g.Villain.Damage);
                // 행위자 헬퍼 자체: 이름 실물 조종자 / 조우 이름 null / 모르면 활성
                Check(ReferenceEquals(g.ActingPlayer(otherAlly.Name), other) &&
                      g.ActingPlayer(bt.Name) == null &&
                      ReferenceEquals(g.ActingPlayer("없는 라벨"), cable),
                    "근사8 ActingPlayer — 출처 조종자 우선, 조우 출처 null, 미확정만 활성 추정");
            }

            // ── 근사15 교통 체증: 출처 캐릭터 미지정 위협 이동도 도출해 대체
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 42);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.SideSchemes.Clear();
                Card jam = g.NewCard("60189");
                jam.Zone = Zone.Play; jam.Threat = 5;
                g.SideSchemes.Add(jam);
                Card other = g.NewCard("01109");   // 다른 부가 음모
                other.Zone = Zone.Play; other.Threat = 5;
                g.SideSchemes.Add(other);
                // 아이덴티티에 차량 장착
                Card vehicle = g.NewCard("04015");   // 스카이 사이클 [[차량]]
                vehicle.Zone = Zone.Play; vehicle.Host = g.Identity;
                g.Identity.Attachments.Add(vehicle);
                int main0 = g.Threat;
                // 출처 없는 직접 제거 + 이벤트 이름 출처(버린 더미 실물 소유자=아이덴티티)
                Card thwartEv = g.NewCard("01012");   // 위기 개입 (저지 이벤트)
                thwartEv.Zone = Zone.Discard;
                g.Discard.Add(thwartEv);
                g.RemoveThreat(other, 2, thwartEv.Name);
                Check(jam.Threat == 3 && other.Threat == 5,
                    "근사15 60189 출처 미지정 위협 제거도 이벤트 소유자 캐릭터 차량으로 교통 체증에서 제거",
                    "jam=" + jam.Threat + " other=" + other.Threat);
                // 효과 범위(이벤트 카드)로 연 직접 제거도 아이덴티티 기준
                Card ev2 = g.NewCard("01012");
                using (g.EffectScope(ev2))
                    g.RemoveThreat(other, 1, "라벨");
                Check(jam.Threat == 2 && other.Threat == 5,
                    "근사15 60189 이벤트 범위 위협 제거도 낸 캐릭터 차량으로 대체",
                    "jam=" + jam.Threat + " other=" + other.Threat);
                // 위협 더하기: 빌런에 차량 장착 + 출처 이름만으로 PlaceThreat
                Card glider = g.NewCard("02019");   // 고블린 글라이더 [[차량]] 장착물
                glider.Zone = Zone.Play; glider.Host = g.Villain;
                g.Villain.Attachments.Add(glider);
                g.PlaceThreat(g.MainScheme, 2, g.Villain.Name + " 암약", allowInterrupt: false);
                Check(jam.Threat == 4 && g.Threat == main0,
                    "근사15 60189 출처 미지정 위협 더하기도 빌런 차량으로 교통 체증에 더함",
                    "jam=" + jam.Threat + " main=" + g.Threat + "/" + main0);
                // 서포트 출처는 캐릭터가 아니라 대체 없음
                Card support = CaPlay(g, g.Active, "01092");   // 헬리캐리어 서포트
                using (g.EffectScope(support))
                    g.RemoveThreat(other, 1, support.Name);
                Check(other.Threat == 4 && jam.Threat == 4,
                    "근사15 60189 서포트 출처 위협 제거는 캐릭터가 아니라 대체 없음",
                    "jam=" + jam.Threat + " other=" + other.Threat);
                // 차량 없는 동료 출처는 대체 없음
                Card ally = CaPlay(g, g.Active, "01051");
                g.RemoveThreat(other, 1, ally.Name, ThreatRemovalSource.AllyThwart);
                Check(other.Threat == 3 && jam.Threat == 4,
                    "근사15 60189 차량 없는 동료 출처는 대체 없음",
                    "jam=" + jam.Threat + " other=" + other.Threat);
                // sourceCard 인자로 동료+차량 확정 시 대체
                Card vehicle2 = g.NewCard("04015");
                vehicle2.Zone = Zone.Play; vehicle2.Host = ally;
                ally.Attachments.Add(vehicle2);
                g.RemoveThreat(other, 1, "라벨", sourceCard: ally);
                Check(jam.Threat == 3 && other.Threat == 3,
                    "근사15 60189 sourceCard 동료(차량 장착) 확정 시 교통 체증에서 제거",
                    "jam=" + jam.Threat + " other=" + other.Threat);
            }

            ui.MultiChooser = null; ui.PayOverride = null; ui.Chooser = p => 0;
        }
    }
}
