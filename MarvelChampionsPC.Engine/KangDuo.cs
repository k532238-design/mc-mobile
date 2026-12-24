using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v2.0 Phase 5 (D-3) — 과거와 미래의 캉: 2인 **시간대 분리**(원작 룰).
    ///
    /// 흐름:
    ///   캉 (I) 격파 → 2B(시간의 지배자) 공개 → 플레이어마다 자기 3A(시간대) 공개
    ///   → **시간대 분리**: 각자 자기 캉 (II)와 자기 지역 음모(3B)를 상대한다
    ///   → 한 시간대의 캉 (II)를 먼저 격파한 플레이어는 남은 시간대로 **합류**
    ///   → 모든 시간대의 캉 (II)를 격파하면 4A(캉의 분노) → 캉 (III) 최종 결전.
    ///
    /// 구현 방식:
    ///  · 시간대마다 빌런 카드·지역 음모 카드·위협을 따로 들고 있다(<see cref="KangZoneState"/>).
    ///  · 엔진의 <c>Villain</c> · <c>MainScheme</c> · <c>Threat</c> 는 **지금 처리 중인 플레이어(Active)가
    ///    있는 시간대**의 값을 돌려주는 프로퍼티다. 그래서 기존 규칙 코드(공격·암약·위협·격파)는
    ///    한 줄도 바꾸지 않고 자기 시간대에서 돈다.
    ///  · 분리된 동안 각 시간대는 **그 시간대의 플레이어 1명 기준(1인 스케일)** 으로 돈다 —
    ///    빌런 체력·메인 음모 임계치·에스컬레이션이 모두 인쇄값이다. 합류하면 그대로 유지되고,
    ///    캉 (III)에서 다시 2인 스케일(×2)로 돌아간다.
    ///  · 다른 시간대 플레이어와의 상호작용(교차 방어·플레이어 선택·다른 플레이어 지원)은
    ///    <see cref="KangCrossZoneBlocked"/> 로 막는다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>한 시간대(플레이어 1명이 처음 들어간 곳)의 상태.</summary>
        public sealed class KangZoneState
        {
            /// <summary>이 시간대를 처음 연 플레이어(0-based).</summary>
            public int PlayerIndex;
            /// <summary>지역 index(0~3 — 크로노폴리스·가차없는 운명·라마-투트의 영역·현재의 미래 전쟁).</summary>
            public int RegionIndex;
            /// <summary>이 시간대의 캉 (II).</summary>
            public Card Villain;
            /// <summary>이 시간대의 지역 메인 음모(3B).</summary>
            public Card Scheme;
            /// <summary>이 시간대 음모의 위협.</summary>
            public int Threat;
            /// <summary>이 시간대가 무너졌는가(캉 (II) 격파 또는 3B 완료).</summary>
            public bool Cleared;
        }

        /// <summary>시간대 분리 중인가.</summary>
        public bool KangTimeSplit { get; private set; }

        /// <summary>웨이브2 재검사 — 3B 음모 완료로 4A 아래에 뒷면으로 놓인 '캉의 지배' 수.
        /// 캉 (II)를 격파한 시간대는 놓지 않는다(3B 강제 반응은 음모 완료 시에만).</summary>
        public int KangDominionUnder4A;

        /// <summary>시간대별 상태(최대 2개).</summary>
        public readonly KangZoneState[] KangZones = new KangZoneState[2];

        /// <summary>플레이어(0-based) → 지금 있는 시간대 index. 분리 전에는 자기 자신.</summary>
        public readonly int[] KangPlayerZone = new int[2];

        /// <summary>2인 시간대 지역 뽑기 — SetupKangStages 가 채운다.</summary>
        public readonly int[] KangZoneRegion = new int[2];

        // ── 엔진 필드(시간대 분리 중에는 시간대 값으로 바뀐다) ─────────────
        private Card _villain;
        private Card _mainScheme;
        private int _threat;

        /// <summary>지금 처리 중인 플레이어가 있는 시간대. 분리 중이 아니면 null.</summary>
        private KangZoneState ActiveKangZone
        {
            get
            {
                if (!KangTimeSplit) return null;
                if (ActiveIndex < 0 || ActiveIndex >= PlayerCount) return null;
                int z = KangPlayerZone[ActiveIndex];
                return z >= 0 && z < KangZones.Length ? KangZones[z] : null;
            }
        }

        /// <summary>지금 처리 중인 플레이어의 **자기** 시간대(값을 쓸 때).</summary>
        private KangZoneState OwnKangZone
        {
            get
            {
                if (!KangTimeSplit) return null;
                if (ActiveIndex < 0 || ActiveIndex >= PlayerCount) return null;
                return KangZones[ActiveIndex];
            }
        }

        /// <summary>시간대 분리 중에는 각 시간대가 1인 스케일이다(임계치·에스컬레이션).</summary>
        public int KangSchemeScale { get { return KangTimeSplit ? 1 : PlayerCount; } }

        public Card Villain
        {
            get { KangZoneState z = ActiveKangZone; return z != null ? z.Villain : _villain; }
            set { KangZoneState z = OwnKangZone; if (z != null) { z.Villain = value; return; } _villain = value; }
        }

        public Card MainScheme
        {
            get { KangZoneState z = ActiveKangZone; return z != null ? z.Scheme : _mainScheme; }
            set { KangZoneState z = OwnKangZone; if (z != null) { z.Scheme = value; return; } _mainScheme = value; }
        }

        public int Threat
        {
            get { KangZoneState z = ActiveKangZone; return z != null ? z.Threat : _threat; }
            set { KangZoneState z = OwnKangZone; if (z != null) { z.Threat = value; if (z.Scheme != null) z.Scheme.Threat = value; return; } _threat = value; }
        }

        // ══════════════════════════════════════════════ 시간대 판정

        /// <summary>이 플레이어가 지금 있는 시간대 index(분리 전에는 자기 자신).</summary>
        public int KangZoneOf(int playerIndex)
        {
            if (!KangTimeSplit || playerIndex < 0 || playerIndex >= PlayerCount) return playerIndex;
            int z = KangPlayerZone[playerIndex];
            return z < 0 ? playerIndex : z;
        }

        /// <summary>두 플레이어가 같은 시간대에 있는가(분리 전에는 항상 true).</summary>
        public bool KangSameZone(PlayerState a, PlayerState b)
        {
            if (!KangTimeSplit || a == null || b == null) return true;
            return KangZoneOf(a.Index) == KangZoneOf(b.Index);
        }

        /// <summary>분리된 다른 시간대라 상호작용(교차 방어·지원·선택)이 막히는가.</summary>
        public bool KangCrossZoneBlocked(PlayerState a, PlayerState b)
        {
            if (!KangTimeSplit || a == null || b == null || ReferenceEquals(a, b)) return false;
            return KangZoneOf(a.Index) != KangZoneOf(b.Index);
        }

        /// <summary>그 플레이어의 시간대 이름(화면 표시용 — 시간대 연 플레이어 번호).</summary>
        public string KangZoneLabel(int playerIndex)
        {
            if (!KangTimeSplit) return "";
            int z = KangZoneOf(playerIndex);
            if (z < 0 || z >= KangZones.Length || KangZones[z] == null) return "시간대 P" + (z + 1);
            return "시간대 P" + (KangZones[z].PlayerIndex + 1);
        }

        /// <summary>그 플레이어의 시간대 지역 이름(크로노폴리스 등 — 화면 표시용).</summary>
        public string KangZoneRegionName(int playerIndex)
        {
            if (!KangTimeSplit) return "";
            int z = KangZoneOf(playerIndex);
            if (z < 0 || z >= KangZones.Length || KangZones[z] == null) return "";
            int r = KangZones[z].RegionIndex;
            return r >= 0 && r < KangRegionNames.Length ? KangRegionNames[r] : "";
        }

        /// <summary>그 시간대에 지금 몇 명이 있는가(합류 표시용).</summary>
        public int KangZonePlayerCount(int playerIndex)
        {
            if (!KangTimeSplit) return PlayerCount;
            int z = KangZoneOf(playerIndex);
            int n = 0;
            for (int i = 0; i < PlayerCount; i++)
                if (!Players[i].Defeated && KangZoneOf(i) == z) n++;
            return n;
        }

        // ══════════════════════════════════════════════ 분리 · 합류

        /// <summary>
        /// 캉 (I) 격파 직후 — 플레이어마다 자기 시간대를 열고 분리한다.
        /// (2B 연출과 부가 음모 정리는 부른 쪽이 먼저 처리한다.)
        /// </summary>
        private void KangStartTimeSplit()
        {
            if (PlayerCount <= 1) return;
            bool expert = Setup != null && Setup.Difficulty == Difficulty.Expert;
            KangTimeSplit = true;
            for (int i = 0; i < PlayerCount; i++)
            {
                int region = KangZoneRegion[i];
                if (region < 0 || region >= KangRegionSchemes.Length) region = 0;
                var zone = new KangZoneState { PlayerIndex = i, RegionIndex = region, Threat = 0 };
                string vcode = expert ? KangRegionVillainsExpert[region] : KangRegionVillains[region];
                zone.Villain = NewCard(vcode);
                zone.Villain.Zone = Zone.Play;
                // 시간대에는 플레이어 1명 — 그 시간대 기준(1인 스케일)으로 체력을 잡는다.
                zone.Villain.MaxHp = zone.Villain.Def.Hp;
                if (zone.Villain.Def.ToughOnEntry) zone.Villain.Status |= Status.Tough; // 구간11
                zone.Scheme = NewCard(KangRegionSchemes[region]);
                zone.Scheme.Zone = Zone.Play;
                // 구간11 근사6 — 3B도 음모 목록(SideSchemes)에 넣는다. 종류는 메인 음모 그대로라
                // 저지로 격파되지는 않고(RemoveThreat 가드), 다른 시간대 후보 제외는 Owner로 판정한다.
                zone.Scheme.Owner = Players[i];
                if (!SideSchemes.Contains(zone.Scheme)) SideSchemes.Add(zone.Scheme);
                // v3.6 — 각 시간대의 3B 시작 위협(인쇄 1 · 고정값).
                zone.Scheme.Threat = MainSchemeStartThreat(zone.Scheme.Def);
                zone.Threat = zone.Scheme.Threat;
                KangZones[i] = zone;
                KangPlayerZone[i] = i;
            }
            VillainStage = 1;
            MainStageIndex = 1;
            // 구간11 근사5 — 3A를 플레이어마다 화면 중앙에 크게 공개한다(전에는 3B를 바로 만들었다).
            for (int i = 0; i < PlayerCount; i++)
            {
                string aCode = KangRegionSchemes[KangZones[i].RegionIndex] + "a";
                if (CardDatabase.All.ContainsKey(aCode))
                    Ui.ShowBigCard(NewCard(aCode), Players[i].Label + " 시간대");
            }
            Say("시간대 분리 — 플레이어마다 자기 시간대에서 캉 (II)와 싸웁니다.");
            for (int i = 0; i < PlayerCount; i++)
            {
                KangZoneState z = KangZones[i];
                Say($"  {Players[i].Label} 시간대 — {KangRegionNames[z.RegionIndex]} · '{z.Scheme.Name}' (임계치 {MainStages[1].Threat}) · {z.Villain.Name} HP {z.Villain.MaxHp}");
            }
            Say("분리된 동안 다른 시간대와는 교차 방어·지원을 할 수 없습니다.");
            foreach (PlayerState p in PlayersInPlayerOrder()) if (!p.Defeated) Wave3GiveFacedownEncounter(p, "캉 3A"); // 구간11
            Ui.Animate(AnimKind.Banner, null, "시간대 분리!");
            Ui.Refresh();
            if (MainScheme != null) Ui.ShowSchemeAdvance(MainScheme, "시간대 이동!");
            Ui.Refresh();
        }

        /// <summary>
        /// 한 시간대가 무너졌다 — 캉 (II) 격파 또는 지역 음모(3B) 완료.
        /// 그 시간대에 있던 플레이어는 남은 시간대로 합류하고, 모두 무너지면 4A(캉의 분노)로 넘어간다.
        /// </summary>
        private void KangZoneCleared(int playerIndex, string reason)
        {
            if (!KangTimeSplit) return;
            int z = KangZoneOf(playerIndex);
            if (z < 0 || z >= KangZones.Length) return;
            KangZoneState zone = KangZones[z];
            if (zone == null || zone.Cleared) return;

            zone.Cleared = true;
            if (reason != null && reason.Contains("음모")) KangDominionUnder4A++;
            Card beaten = zone.Villain;
            string who = zone.PlayerIndex >= 0 && zone.PlayerIndex < PlayerCount ? Players[zone.PlayerIndex].Label : "?";
            if (reason != null && reason.Contains("음모"))
                Say($"{who} 시간대의 지역 음모가 완료되었습니다 ({reason}) — 시간대가 무너집니다.");
            else
                Say($"{(beaten != null ? beaten.Name : "시간대")} 격파! ({who} 시간대 · {reason}) — 시간대가 무너집니다.");
            // 구간11 판단7 — "Remove … from the game"은 따로 빼 두기(SetAside)가 아니라
            // 게임에서 제거(Removed)다. SetAside는 캉의 지배처럼 나중에 돌아올 카드용이다.
            if (beaten != null)
            {
                foreach (Card a in beaten.Attachments.ToList()) ToEncounterDiscard(a);
                beaten.Attachments.Clear();
                MoveToRemovedArea(beaten, "시간대 붕괴");
            }
            if (zone.Scheme != null)
            {
                foreach (Card a in zone.Scheme.Attachments.ToList()) ToEncounterDiscard(a);
                zone.Scheme.Attachments.Clear();
                MoveToRemovedArea(zone.Scheme, "시간대 붕괴");
            }
            Ui.Animate(AnimKind.Banner, null, "시간대 붕괴!");

            int remaining = -1;
            for (int k = 0; k < PlayerCount; k++)
                if (KangZones[k] != null && !KangZones[k].Cleared) { remaining = k; break; }

            if (remaining < 0)
            {
                KangEndTimeSplit(zone);
                return;
            }

            // 이 시간대에 있던 플레이어(들)는 남은 시간대로 합류한다.
            for (int i = 0; i < PlayerCount; i++)
                if (KangPlayerZone[i] == z) KangPlayerZone[i] = remaining;
            KangZoneState rest = KangZones[remaining];
            string restWho = rest.PlayerIndex >= 0 && rest.PlayerIndex < PlayerCount ? Players[rest.PlayerIndex].Label : "?";
            Say($"{who}이(가) {restWho} 시간대로 합류합니다 — 남은 캉 (II): {(rest.Villain != null ? rest.Villain.Name : "?")}");
            KangResolveUniqueDuplicates();
            if (rest.Villain != null) rest.Villain.Exhausted = false;
            Ui.Refresh();
        }

        /// <summary>구간11 합류 시 고유 중복 정리 — 첫 플레이어가 남길 카드를 고른다.</summary>
        private void KangResolveUniqueDuplicates()
        {
            var seen = new List<Card>();
            foreach (PlayerState p in PlayersInPlayerOrder())
            {
                foreach (Card c in p.Play.ToList())
                {
                    if (c.Def == null || !c.Def.Unique || c.FaceDown) continue;
                    Card dup = seen.FirstOrDefault(x => SameUniqueCard(x.Def, c.Def));
                    if (dup == null) { seen.Add(c); continue; }
                    Card keep = dup;
                    using (As(Players[Math.Max(0, Math.Min(Players.Count - 1, FirstPlayerIndex))]))
                        keep = PickCharacter("합류 — 고유 카드 중복, 남길 카드 (첫 플레이어 선택)", new List<Card> { dup, c }, true) ?? dup;
                    Card drop = keep == dup ? c : dup;
                    PlayerState owner = ControllerOf(drop) ?? p;
                    using (As(owner)) DiscardFromPlay(drop, "고유 중복");
                    Say($"합류: 고유 카드 중복으로 {drop.Name}을(를) 버립니다.");
                    seen.Remove(dup); seen.Add(keep);
                }
            }
        }

        /// <summary>모든 시간대가 무너졌다 — 4A(캉의 분노)로 넘어가 캉 (III)와 최종 결전.</summary>
        private void KangEndTimeSplit(KangZoneState lastZone)
        {
            if (lastZone != null && lastZone.Villain != null) _villain = lastZone.Villain;
            KangTimeSplit = false;
            for (int i = 0; i < KangPlayerZone.Length; i++) KangPlayerZone[i] = i;
            VillainStage = 1;      // 4A 처리는 '캉 (II) 격파' 경로를 그대로 쓴다
            MainStageIndex = 1;
            Say("모든 시간대가 무너졌습니다 — 플레이어들이 한자리에 모입니다.");
            KangResolveUniqueDuplicates();
            Ui.Animate(AnimKind.Banner, null, "시간대 통합!");
            KangEnterWrath("모든 시간대의 캉 (II)");
        }

        /// <summary>
        /// 캉 (II) 격파 또는 지역 음모(3B) 완료 → 캉의 분노(4A) → 캉 (III).
        /// 1인과 2인(모든 시간대 격파)이 같은 경로를 쓴다.
        /// (v3.11.1 — 지역 음모 완료 시에는 11009b~11012b 문구가 4A를 열므로 schemeCompleted=true.)
        /// </summary>
        private void KangEnterWrath(string beaten, bool schemeCompleted = false)
        {
            Say(schemeCompleted
                ? $"{beaten} 완료! '캉의 지배'를 4A 아래에 놓고 캉의 분노를 공개합니다."
                : $"{beaten} 격파! '캉의 지배'를 4A 아래에 놓고 캉의 분노를 공개합니다.");
            // 구간12 근사1 — 4A(11013a) 카드 자체를 화면 중앙에 크게 공개한다(2A/3A와 같은 방식).
            if (CardDatabase.All.ContainsKey("11013a"))
                Ui.ShowBigCard(NewCard("11013a"), "캉의 분노");
            // 웨이브2 재검사 — 4A 공개 시 4A 아래 뒷면 '캉의 지배'를 각각 공개한다.
            //  뒷면으로 놓이는 것은 3B 음모가 완료된 시간대뿐이라, 캉 (II)를 격파만 했으면 0장이다.
            int domCount = KangDominionUnder4A + (schemeCompleted && PlayerCount <= 1 ? 1 : 0);
            for (int i = 0; i < domCount; i++)
            {
                Card dom = SetAside.FirstOrDefault(c => c.Def.Code == "11023");
                if (dom == null) break;
                SetAside.Remove(dom);
                dom.Zone = Zone.Play;
                SideSchemes.Add(dom);
                dom.Threat = SideSchemeBaseThreat(dom) + SideSchemeHinderThreat(dom);   // 구간12 — 3[per_hero], 합류 뒤 인원 배수
                Say("캉의 지배가 공개됩니다. (캉은 피해를 받지 않습니다)");
            }
            if (MainStages.Count >= 3)
            {
                // 구간11 판단7 — 옛 3B는 "게임에서 제거"된다(표시 없이 덮어쓰지 않는다).
                if (MainScheme != null && IsKangRegionStage3(MainScheme.Def.Code))
                {
                    MoveToRemovedArea(MainScheme, "캉의 분노");
                }
                MainStageIndex = 2;
                MainScheme = NewCard(MainStages[2].Code);
                MainScheme.Zone = Zone.Play;
                Threat = 0;
                V36PlaceMainSchemeStartThreat();   // v3.6 — 4B 시작 위협(인쇄값)
                Say($"메인 음모 진행: '{MainScheme.Name}' (임계치 {MainSchemeMax})");
                Ui.ShowSchemeAdvance(MainScheme, "음모 진행!");
                Wave2OnMainSchemeRevealed(MainScheme);
            }
            AdvanceVillain("캉의 분노!");
            Ui.Refresh();
        }

        /// <summary>
        /// 시간대 분리 중 빌런 페이즈 1단계 — 각 시간대의 음모에 위협을 놓는다.
        /// (합류해 같은 시간대에 있는 플레이어는 한 번만 센다.)
        /// </summary>
        private void KangPlaceThreatPerZone(int amount, string source)
        {
            var done = new HashSet<int>();
            foreach (PlayerState p in LivingPlayers.ToList())
            {
                int z = KangZoneOf(p.Index);
                if (!done.Add(z)) continue;
                if (z < 0 || z >= KangZones.Length || KangZones[z] == null || KangZones[z].Cleared) continue;
                int owner = KangZones[z].PlayerIndex;
                if (owner < 0 || owner >= PlayerCount) continue;
                using (As(Players[owner]))
                {
                    PlaceThreat(MainScheme, amount, source);
                }
                if (GameEnded) return;
            }
        }

        /// <summary>모든 시간대에 위협을 한 번씩 놓는다(카드 효과용).</summary>
        public void KangPlaceThreatOnEachZone(int amount, string source)
        {
            if (!KangTimeSplit) return;
            KangPlaceThreatPerZone(amount, source);
        }

        /// <summary>분리 중 시간대의 빌런을 모두 준비시킨다(플레이어 페이즈 종료).</summary>
        public void KangReadyZoneVillains()
        {
            if (!KangTimeSplit) return;
            foreach (KangZoneState z in KangZones)
                if (z != null && !z.Cleared && z.Villain != null) z.Villain.Exhausted = false;
        }

        /// <summary>
        /// 분리 중 플레이어가 쓰러졌을 때 — 그 시간대에 남은 플레이어가 없으면 시간대를 정리한다.
        /// (그대로 두면 아무도 상대할 수 없는 캉 (II)가 남아 게임이 끝나지 않는다.)
        /// </summary>
        public void KangOnPlayerDefeated(PlayerState p)
        {
            if (!KangTimeSplit || p == null) return;
            if (p.Index < 0 || p.Index >= PlayerCount) return;
            int z = KangPlayerZone[p.Index];
            if (z < 0 || z >= KangZones.Length) return;
            KangZoneState zone = KangZones[z];
            if (zone == null || zone.Cleared) return;
            for (int i = 0; i < PlayerCount; i++)
                if (!Players[i].Defeated && KangPlayerZone[i] == z) return;   // 아직 그 시간대에 플레이어가 있다

            zone.Cleared = true;
            KangDominionUnder4A++; // 구간11: 전원 패배로 완료돼도 지배 카드
            Say($"{p.Label}이(가) 쓰러져 {KangZoneLabel(p.Index)}도 무너집니다.");
            if (zone.Villain != null)
            {
                foreach (Card a in zone.Villain.Attachments.ToList()) ToEncounterDiscard(a);
                zone.Villain.Attachments.Clear();
                MoveToRemovedArea(zone.Villain, "플레이어 패배");   // 구간11 판단7 — 게임에서 제거
            }
            if (zone.Scheme != null)
            {
                MoveToRemovedArea(zone.Scheme, "플레이어 패배");
            }

            int remaining = -1;
            for (int k = 0; k < PlayerCount; k++)
                if (KangPlayerZone[k] != z && KangZones[k] != null && !KangZones[k].Cleared) { remaining = k; break; }
            if (remaining < 0)
            {
                KangEndTimeSplit(zone);
                return;
            }
            // 남은 플레이어의 시간대로 표시를 합친다(합류 표시용).
            KangPlayerZone[p.Index] = remaining;
            Ui.Refresh();
        }
    }
}
