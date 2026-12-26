using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.15.3 — 모든 캠페인(레드 스컬 · GMW · MTS · SM · 뮤턴트 제네시스) 공통 규칙.
    ///  · 익스퍼트 캠페인 모드를 **1단계(첫 빌런) 시작 때 한 번만** 묻고 캠페인 저장 슬롯에 남긴다.
    ///    2~5단계에서는 다시 묻지 않고 저장된 값만 따른다.
    ///  · 빌런 난이도(스탠다드/익스퍼트)도 처음 정한 값으로 캠페인 내내 고정한다(v3.16.40).
    ///  · 아직 정하지 않은 구버전 세이브는 지금까지처럼 빌런 난이도(EXPERT)를 따른다.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>
        /// 이번 판이 '익스퍼트 캠페인 모드'인가.
        ///  · 캠페인 저장 슬롯에 정한 값(ExpertCampaign)이 있으면 그 값을 쓴다.
        ///  · 없으면(구버전 세이브) 빌런 난이도가 EXPERT 인지로 판단한다 — 예전 동작 그대로.
        ///  · 캠페인 시나리오가 아니면 항상 false.
        /// </summary>
        public bool IsExpertCampaignMode
        {
            get
            {
                if (Setup == null || Scenario == null || !Scenario.IsCampaign) return false;
                // 진행도 저장이 없는 게임(테스트 모드 등)은 예전처럼 빌런 난이도만 본다.
                if (Progress == null) return DifficultyRules.IsExpertBase(Setup.Difficulty);
                bool? saved = Progress.CampaignExpert(Setup.HeroKey, Scenario.CampaignKey);
                if (saved.HasValue) return saved.Value;
                return DifficultyRules.IsExpertBase(Setup.Difficulty);
            }
        }

        /// <summary>
        /// v3.16.40 — 캠페인 빌런 난이도 고정.
        /// 처음 캠페인 시나리오를 시작할 때 고른 스탠다드/익스퍼트를 캠페인 슬롯에 저장하고,
        /// 이후 단계에서는 메뉴에서 바꿔 골라도 저장된 난이도로 강제한다.
        /// 조우 덱·빌런 단계를 만들기 전에 불러야 한다(솔로·듀오 공통).
        /// 구버전 세이브(고정값 없음)는 다음 시작 난이도로 확정한다.
        /// </summary>
        public void ApplyCampaignVillainDifficultyLock()
        {
            if (Progress == null || Setup == null || Scenario == null || !Scenario.IsCampaign) return;
            Setup.Difficulty = Progress.LockCampaignVillainDifficulty(
                Setup.HeroKey, Scenario.CampaignKey, Setup.Difficulty);
            SaveProgressQuietly();
        }

        private const string V3153ExpertLabel = "익스퍼트 캠페인으로 시작한다";
        private const string V3153StandardLabel = "스탠다드 캠페인으로 시작한다";

        /// <summary>
        /// 익스퍼트 캠페인 모드를 정한다 — **1단계(첫 빌런) 시작 때 한 번만** 묻는다.
        ///  · 이미 정했으면 아무것도 하지 않는다(2~5단계에서 다시 묻지 않는다).
        ///  · 진행 중인 구버전 세이브(stage &gt; 0)는 묻지 않고 빌런 난이도로 확정한다(기존 규칙 유지).
        ///  · NewGame 셋업에서 캠페인 셋업(의무 카드·체력 이월)보다 먼저 부른다.
        /// </summary>
        public void EnsureCampaignExpertChoice()
        {
            if (Progress == null || Setup == null || Scenario == null || !Scenario.IsCampaign) return;
            string camp = Scenario.CampaignKey;
            if (Progress.CampaignExpert(Setup.HeroKey, camp).HasValue) return;

            // 구버전 세이브 — 이미 진행 중이면 예전처럼 빌런 난이도를 따른다(묻지 않는다).
            if (Progress.CampaignStageFor(Setup.HeroKey, camp) > 0)
            {
                bool legacy = DifficultyRules.IsExpertBase(Setup.Difficulty);
                Progress.SetCampaignExpert(Setup.HeroKey, camp, legacy);
                SaveProgressQuietly();
                return;
            }
            // 1단계 시작에서만 묻는다.
            if (Scenario.CampaignOrder != 1) return;

            var pr = new ChoicePrompt
            {
                Title = "캠페인 모드",
                Message =
                    "이 캠페인을 익스퍼트 캠페인 모드로 진행할까요?\n\n" +
                    "· 스탠다드 캠페인 — 시나리오마다 인쇄 체력으로 시작합니다(체력 이월 없음).\n" +
                    "· 익스퍼트 캠페인 — 남은 체력을 이월하고, 의무 카드 · 뒷면 조우 · 가속 토큰 같은 " +
                    "패널티를 받고 회복합니다. 마지막 시나리오에서 지면 캠페인 패배입니다.\n\n" +
                    "이 캠페인 내내 유지됩니다(2~5단계에서는 다시 묻지 않습니다). 빌런 난이도도 처음 정한 값으로 고정됩니다.",
                Cancelable = false
            };
            // 지금 고른 난이도에 맞는 쪽을 첫 번째에 둔다(예전 동작과 같은 기본값).
            bool expertFirst = DifficultyRules.IsExpertBase(Setup.Difficulty);
            var labels = expertFirst
                ? new List<string> { V3153ExpertLabel, V3153StandardLabel }
                : new List<string> { V3153StandardLabel, V3153ExpertLabel };
            foreach (string label in labels) pr.Add(label);
            int pick = Choose(pr);
            if (pick < 0 || pick >= labels.Count) pick = 0;
            bool expert = labels[pick] == V3153ExpertLabel;
            Progress.SetCampaignExpert(Setup.HeroKey, camp, expert);
            SaveProgressQuietly();
            Say(expert
                ? "캠페인 모드: 익스퍼트 캠페인 — 남은 체력을 이월하고 패널티(의무 · 뒷면 조우 · 가속)로 회복합니다."
                : "캠페인 모드: 스탠다드 캠페인 — 시나리오마다 인쇄 체력으로 시작합니다.");
        }

        /// <summary>
        /// 시나리오 사이 체력 회복 선택 창의 공통 머리말(제목·남은 체력).
        /// (제목을 '익스퍼트 캠페인'으로 쓰면 '모드를 켤지' 묻는 창으로 오해된다 — v3.15.3)
        /// </summary>
        private string V3153CarryMessage(PlayerState p, string penalty)
        {
            int max = p != null && p.Identity != null ? p.Identity.MaxHp : 0;
            int left = p != null && p.Identity != null ? Math.Max(0, p.Identity.MaxHp - p.Identity.Damage) : 0;
            string head = p == null ? "" : (p.Label + " — 지금 남은 체력 " + left + "/" + max + ".\n");
            return head + penalty + "\n회복하지 않으면 남은 체력으로 계속합니다.";
        }
    }
}
