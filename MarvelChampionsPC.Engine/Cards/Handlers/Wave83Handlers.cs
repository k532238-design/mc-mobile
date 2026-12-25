using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine.Cards.Handlers
{
    // ════════════════════════════════════════════════════════════════════════
    //  v3.16.10 (Wave 8-3) — 에이지 오브 아포칼립스 조우 카드
    //  효과 본체는 Wave83.cs · Wave83Cards.cs · Wave83Campaign.cs 의 W83* 가 갖고,
    //  핸들러는 입구만 부른다.
    // ════════════════════════════════════════════════════════════════════════

    // ── 배반

    [CardHandler("45067", Trigger = CardTrigger.Treachery)]
    public sealed class InfinitePrelateHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83InfinitePrelate(); }
    }

    [CardHandler("45070", Trigger = CardTrigger.Treachery)]
    public sealed class CullingTheWeakHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83PlaceGenePoolThreat(4, "약자 도태"); }
    }

    [CardHandler("45073", Trigger = CardTrigger.Treachery)]
    public sealed class WarWearyHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var g = rt.Game;
            if (!g.Identity.Stunned) g.AddStatus(g.Identity, Status.Stunned, "기절");
            else g.DealDamage(g.Identity, 2, false, "전쟁에 지친");
            g.Ui.Refresh();
        }
    }

    [CardHandler("45076", Trigger = CardTrigger.Treachery)]
    public sealed class DarkDesignsHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83DarkDesigns(); }
    }

    [CardHandler("45077", Trigger = CardTrigger.Treachery)]
    public sealed class SinisterStrikeW83Handler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83SinisterStrike(treachery); }
    }

    [CardHandler("45078", Trigger = CardTrigger.Treachery)]
    public sealed class EvilAllianceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83EvilAlliance(); }
    }

    [CardHandler("45079", Trigger = CardTrigger.Treachery)]
    public sealed class NowhereIsSafeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83NowhereIsSafe(); }
    }

    [CardHandler("45092", Trigger = CardTrigger.Treachery)]
    public sealed class HorsemanOfWarHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83HorsemanTreachery("War"); }
    }

    [CardHandler("45093", Trigger = CardTrigger.Treachery)]
    public sealed class HorsemanOfFamineHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83HorsemanTreachery("Famine"); }
    }

    [CardHandler("45094", Trigger = CardTrigger.Treachery)]
    public sealed class HorsemanOfPestilenceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83HorsemanTreachery("Pestilence"); }
    }

    [CardHandler("45095", Trigger = CardTrigger.Treachery)]
    public sealed class HorsemanOfDeathHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83HorsemanTreachery("Death"); }
    }

    [CardHandler("45096", Trigger = CardTrigger.Treachery)]
    public sealed class RoughRidersHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83RoughRiders(); }
    }

    [CardHandler("45110", Trigger = CardTrigger.Treachery)]
    public sealed class WolfAmongSheepHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83WolfAmongSheep(); }
    }

    [CardHandler("45125", Trigger = CardTrigger.Treachery)]
    public sealed class EvilGeniusHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83EvilGenius(); }
    }

    [CardHandler("45131", Trigger = CardTrigger.Treachery)]
    public sealed class LandOutOfTimeHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83LandOutOfTime(); }
    }

    [CardHandler("45150", Trigger = CardTrigger.Treachery)]
    public sealed class BiomorphicBlastHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var g = rt.Game;
            if (g.W83ApocForm == "biomorph") { g.Say("바이오모프 폭발: 아포칼립스가 당신에게 활성화합니다."); g.VillainActivation(); }   // 구간45 E1 — 활성화는 일상이면 암약, 히어로면 공격
            else
            {
                g.W83SetApocForm("biomorph", "바이오모프 폭발");
                if (!g.GameEnded && g.MainScheme != null) g.MainScheme.Counters++;
            }
        }
    }

    [CardHandler("45151", Trigger = CardTrigger.Treachery)]
    public sealed class TechnologicalInterfaceHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var g = rt.Game;
            if (g.W83ApocForm == "cyberpath") { g.Say("기술 인터페이스: 아포칼립스가 당신에게 활성화합니다."); g.VillainActivation(); }   // 구간45 E1 — 활성화는 일상이면 암약, 히어로면 공격
            else
            {
                g.W83SetApocForm("cyberpath", "기술 인터페이스");
                if (!g.GameEnded && g.MainScheme != null) g.MainScheme.Counters++;
            }
        }
    }

    [CardHandler("45152", Trigger = CardTrigger.Treachery)]
    public sealed class GiantSizedDespotHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery)
        {
            var g = rt.Game;
            if (g.W83ApocForm == "giant") { g.Say("거인 폭군: 아포칼립스가 당신에게 활성화합니다."); g.VillainActivation(); }   // 구간45 E1 — 활성화는 일상이면 암약, 히어로면 공격
            else
            {
                g.W83SetApocForm("giant", "거인 폭군");
                if (!g.GameEnded && g.MainScheme != null) g.MainScheme.Counters++;
            }
        }
    }

    [CardHandler("45158", Trigger = CardTrigger.Treachery)]
    public sealed class CelestialTechHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83CelestialTech(); }
    }

    [CardHandler("45162", Trigger = CardTrigger.Treachery)]
    public sealed class TyrantWorshipHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83TyrantWorship(); }
    }

    [CardHandler("45165", Trigger = CardTrigger.Treachery)]
    public sealed class WorldwideCrisisHandler : ITreacheryHandler
    {
        public void ResolveWhenRevealed(CardRuntime rt, Card treachery) { rt.Game.W83WorldwideCrisis(treachery); }
    }

    // ── 하수인 등장 / 격파

    [CardHandler("45065", Trigger = CardTrigger.MinionEnter)]
    public sealed class InfiniteHunterHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed) rt.Game.W83InfiniteHunter(); }   // 웨이브8 검수 A — '공개될 때'라 놓기·취소 시 발동 금지
    }

    [CardHandler("45097", Trigger = CardTrigger.MinionEnter)]
    public sealed class AhabHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed) rt.Game.W83AhabEnter(); }
    }

    [CardHandler("45098", Trigger = CardTrigger.MinionEnter)]
    public sealed class HoundHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed) rt.Game.W83HoundEnter(minion); }
    }

    [CardHandler("45128", Trigger = CardTrigger.MinionEnter)]
    public sealed class PterosaurHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed && !rt.Game.IsTextBlanked(minion)) rt.Game.W83Pterosaur(); }   // 구간45 A1 — When Revealed·본문 무효
    }

    [CardHandler("45130", Trigger = CardTrigger.MinionDefeat)]
    public sealed class GiantApeDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W83GiantApeDefeated(); }
    }

    [CardHandler("45134", Trigger = CardTrigger.MinionDefeat)]
    public sealed class MagistrateDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W83MagistrateDefeated(rt.Game.LastMinionDefeatCredit ?? rt.Game.Active); }
    }

    [CardHandler("45141", Trigger = CardTrigger.MinionEnter)]
    public sealed class OracleHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed && !rt.Game.IsTextBlanked(minion)) rt.Game.W83OracleEnter(); }   // 구간45 A1 — When Revealed·본문 무효
    }

    [CardHandler("45142", Trigger = CardTrigger.MinionEnter)]
    public sealed class MantaHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed && !rt.Game.IsTextBlanked(minion)) rt.Game.W83MantaEnter(); }   // 구간45 A1 — When Revealed·본문 무효
    }

    [CardHandler("45143", Trigger = CardTrigger.MinionEnter)]
    public sealed class EarthquakeMinionHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed && !rt.Game.IsTextBlanked(minion)) rt.Game.W83EarthquakeEnter(); }   // 구간45 A1 — When Revealed·본문 무효
    }

    [CardHandler("45144", Trigger = CardTrigger.MinionEnter)]
    public sealed class WarstarHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed && !rt.Game.IsTextBlanked(minion)) rt.Game.W83WarstarEnter(); }   // 구간45 A1 — When Revealed·본문 무효
    }

    [CardHandler("45161", Trigger = CardTrigger.MinionDefeat)]
    public sealed class ClanAkkabaZealotDefeatHandler : IMinionDefeatHandler
    {
        public void OnMinionDefeated(CardRuntime rt, Card minion) { rt.Game.W83PlaceRitualThreat(2, "아카바 일족 광신도"); }
    }

    [CardHandler("45164", Trigger = CardTrigger.MinionEnter)]
    public sealed class AgentOfApocalypseHandler : IMinionEnterHandler
    {
        public void OnMinionEnter(CardRuntime rt, Card minion) { if (rt.IsRevealed && !rt.Game.IsTextBlanked(minion)) rt.Game.W83AgentOfApocalypse(minion); }   // 구간45 A1 — When Revealed·본문 무효
    }

    // ── 부가 음모 격파

    [CardHandler("45068", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class EndlessRanksHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W83PlaceGenePoolThreat(3, "끝없는 대열"); }
    }

    [CardHandler("45074", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class TargetedForExterminationHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            var g = rt.Game;
            PlayerState who = g.LastSchemeDefeatCredit ?? g.Active;   // 격파한 플레이어의 아이덴티티가 혼란
            if (who != null && who.Identity != null) g.AddStatus(who.Identity, Status.Confused, "혼란");
            g.Ui.Refresh();
        }
    }

    [CardHandler("45086", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("45087", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("45088", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("45089", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class HorsemanSideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            var g = rt.Game;
            if (g.IsTextBlanked(scheme)) return;   // 구간44 A7 — 본문 무효면 격파 효과 없음
            g.W83HorsemanSideSchemeDefeated(scheme, g.LastSchemeDefeatCredit ?? g.Active);
        }
    }

    [CardHandler("45100", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class ReleaseTheHoundsHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            var g = rt.Game;
            if (g.IsTextBlanked(scheme)) return;   // 구간44 P5 — 본문 무효면 격파 효과 없음
            PlayerState who = g.LastSchemeDefeatCredit ?? g.Active;   // 격파한 플레이어가 자기에게 준다
            Card hound = g.EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "45098");
            if (hound != null) { g.EncounterDeck.Remove(hound); g.Shuffle(g.EncounterDeck); }
            else
            {
                hound = g.EncounterDiscard.FirstOrDefault(c => c.Def != null && c.Def.Code == "45098");
                if (hound != null) g.EncounterDiscard.Remove(hound);
            }
            if (hound == null) { g.Say("하운드를 풀어라: 하운드를 찾지 못했습니다."); g.Ui.Refresh(); return; }
            hound.Zone = Zone.SetAside;
            hound.FaceDown = true;
            g.W97DealFacedownEncounter(who, hound);
            g.Say($"하운드를 풀어라: 하운드 1장을 {who.Label}에게 뒷면 조우 카드로 줍니다.");
            g.Ui.Refresh();
        }
    }

    [CardHandler("45111", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class ApocalypseSolutionHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W83ApocalypseSolution(); }
    }

    [CardHandler("45126", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class TimeTravelShenanigansHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            var g = rt.Game;
            Card env = g.W83SettingEnv;
            if (env == null) { g.Say("시간여행 소동: 배경 환경이 없습니다."); return; }
            string set = env.Def.Set;
            // 전수 검사 — 가드 80까지 재셔플해 다시 뒤지던 것을 공용
            // DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
            Card found = g.DiscardEncounterUntil(c => c.Def.Set == set, "시간여행 소동");
            if (found != null)
            {
                PlayerState who = g.LastSchemeDefeatCredit ?? g.Active;   // 격파한 플레이어가 공개한다
                g.Say($"시간여행 소동: {Josa.QEul(found.Name)} 공개합니다.");
                using (g.As(who)) g.ResolveEncounter(found);
            }
            g.Ui.Refresh();
        }
    }

    [CardHandler("45132", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class VillageUnderAttackHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W83VillageDefeated(); }
    }

    [CardHandler("45138", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class PoliceStateHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme) { rt.Game.W83PoliceStateDefeated(rt.Game.LastSchemeDefeatCredit ?? rt.Game.Active); }
    }

    [CardHandler("45146", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class TrialByCombatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            var g = rt.Game;
            int n = 0;
            foreach (Card c in g.EncounterDiscard.Where(c => c.Def != null && c.Def.Kind == CardType.Minion &&
                                                             rt.Game.HasTrait(c.Def, "Imperial Guard")).ToList())
            {
                g.EncounterDiscard.Remove(c);
                c.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(c);
                n++;
            }
            g.Shuffle(g.EncounterDeck);
            g.Say($"결투 재판: [[임페리얼 가드]] 하수인 {n}장을 조우 덱에 섞습니다.");
            g.Ui.Refresh();
        }
    }

    /// <summary>45153 힘의 원천 · 45154 접속 완료 · 45155 거인화 — 격파될 때:
    /// 아포칼립스가 해당 형태면 이 음모를 격파한 플레이어에게 활성화하고
    /// (그 플레이어가 일상 형태면 공격이 아니라 암약), 아니면 그 형태로 바꾸고 강인함을 준다.</summary>
    [CardHandler("45153", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("45154", Trigger = CardTrigger.SideSchemeDefeat)]
    [CardHandler("45155", Trigger = CardTrigger.SideSchemeDefeat)]
    public sealed class SuperpowerSideSchemeDefeatHandler : ISideSchemeDefeatHandler
    {
        public void OnSideSchemeDefeated(CardRuntime rt, Card scheme)
        {
            var g = rt.Game;
            string form = scheme.Def.Code == "45154" ? "cyberpath"
                        : scheme.Def.Code == "45155" ? "giant" : "biomorph";
            string name = scheme.Def.Code == "45154" ? "접속 완료"
                        : scheme.Def.Code == "45155" ? "거인화" : "힘의 원천";
            if (g.W83ApocForm == form)
            {
                PlayerState who = g.LastSchemeDefeatCredit ?? g.Active;   // 활성 플레이어가 아니라 격파한 플레이어
                g.Say($"{name}: 아포칼립스가 이미 {W83FormKo(form)} 형태라 이 음모를 격파한 {who.Label}에게 활성화합니다.");
                // 구간45 A6 — "activates against"는 공용 활성화 경로로(형태별
                // 공격/암약·기절/혼란·활성화 난입을 VillainActivation이 맡는다).
                using (g.As(who)) g.VillainActivation();
            }
            else
            {
                g.W83SetApocForm(form, name);
                if (!g.GameEnded && g.Villain != null) g.AddStatus(g.Villain, Status.Tough, "강인함");
            }
        }
        private static string W83FormKo(string f) => f == "cyberpath" ? "사이버패스" : f == "giant" ? "자이언트" : "바이오모프";
    }

    /// <summary>다크 라이더스(45117) — 공개될 때 다크 라이더스 하수인을 찾아 공개.</summary>
    [CardHandler("45117", Trigger = CardTrigger.SideSchemeEnter)]
    public sealed class DarkRidersEnterHandler : ISideSchemeEnterHandler
    {
        public void OnSideSchemeEnter(CardRuntime rt, Card scheme)
        {
            var g = rt.Game;
            // 구간44 A1 — "When Revealed"라 공개가 아닌 진입(찾아서 넣기 등)에서는
            // 발동하지 않고, 본문이 무효여도 발동하지 않는다.
            if (!rt.IsRevealed || g.IsTextBlanked(scheme)) return;
            // 전수 검사 — 가드 80까지 재셔플해 다시 뒤지던 것을 공용
            // DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
            Card found = g.DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion && g.HasTrait(c.Def, "Dark Riders"),
                "다크 라이더스");
            if (found != null)
            {
                g.Say($"다크 라이더스: {Josa.QEul(found.Name)} 찾아 공개합니다.");
                g.ResolveEncounter(found);
            }
            g.Ui.Refresh();
        }
    }

    // ── 장착

    [CardHandler("45063", Trigger = CardTrigger.Attach)]
    [CardHandler("45064", Trigger = CardTrigger.Attach)]
    [CardHandler("45106", Trigger = CardTrigger.Attach)]
    [CardHandler("45107", Trigger = CardTrigger.Attach)]
    [CardHandler("45108", Trigger = CardTrigger.Attach)]
    [CardHandler("45122", Trigger = CardTrigger.Attach)]
    [CardHandler("45123", Trigger = CardTrigger.Attach)]
    [CardHandler("45156", Trigger = CardTrigger.Attach)]
    [CardHandler("45157", Trigger = CardTrigger.Attach)]
    [CardHandler("45149", Trigger = CardTrigger.Attach)]
    public sealed class W83VillainAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var g = rt.Game;
            if (g.Villain == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = g.Villain;
            g.Villain.Attachments.Add(attachment);
            g.Say($"{Josa.Iga(attachment.Name)} {g.Villain.Name}에게 장착됩니다.");
            // 어마어마한 힘(45149) — 장착되면 자이언트 형태로.
            if (attachment.Def != null && attachment.Def.Code == "45149") g.W83SetApocForm("giant", "어마어마한 힘");
            g.Ui.Refresh();
            return true;
        }
    }

    [CardHandler("45124", Trigger = CardTrigger.Attach)]
    public sealed class CruelExperimentHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var g = rt.Game;
            // 전수 검사 — 가드 80까지 재셔플해 다시 뒤지던 것을 공용
            // DiscardEncounterUntil(지금 덱 한 바퀴)로 교체한다.
            Card m = g.DiscardEncounterUntil(
                c => c.Def.Kind == CardType.Minion, "잔혹한 실험");
            if (m == null)
            {
                // 구간44 E3 — 하수인이 없으면 장착할 곳이 없어 버려진다.
                // false를 돌려주면 AttachEncounter가 빌런에게 장착해 버린다.
                g.Say("잔혹한 실험: 버릴 하수인을 찾지 못해 버려집니다.");
                g.ToEncounterDiscard(attachment);
                g.Ui.Refresh();
                return true;
            }
            g.Say($"잔혹한 실험: {Josa.QEul(m.Name)} 공개하고 이 카드를 장착합니다.");
            g.ResolveEncounter(m);
            if (!g.GameEnded && !g.Minions.Contains(m))
            {
                // 공개 과정에서 하수인이 이미 격파됐으면 장착할 곳이 없어 버려진다.
                g.Say("잔혹한 실험: 공개된 하수인이 플레이를 떠나 버려집니다.");
                g.ToEncounterDiscard(attachment);
            }
            else if (!g.GameEnded)
            {
                attachment.Zone = Zone.Play;
                attachment.Host = m;
                m.Attachments.Add(attachment);
                // 체력 +2는 MaxHp 게터(45124)가 동적으로 더한다 — 본문 무효 시 해제.
            }
            g.Ui.Refresh();
            return true;
        }
    }

    [CardHandler("45066", Trigger = CardTrigger.Attach)]
    public sealed class GeneticExperimentsHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var g = rt.Game;
            var pool = g.Minions.Where(x => x.Def != null && g.HasTrait(x, "Infinite")).ToList();
            if (pool.Count == 0)
            {
                // 장착할 인피니트 하수인이 없으면 쇄도를 얻고 버려진다(빌런 장착 폴백 금지).
                g.Say("유전자 실험: 장착할 인피니트 하수인이 없어 이 카드는 쇄도를 얻습니다.");
                if (rt.IsRevealed) g.Surge(attachment.Name);
                g.ToEncounterDiscard(attachment);
                g.Ui.Refresh();
                return true;
            }
            Card m = pool.Count == 1 ? pool[0] : g.PickCharacter("유전자 실험 — 장착할 인피니트 하수인", pool, true);
            if (m == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = m;
            m.Attachments.Add(attachment);
            g.Say($"유전자 실험: '{m.Name}'에게 장착합니다. (체력 +2)");
            g.Ui.Refresh();
            return true;
        }
    }

    [CardHandler("45090", Trigger = CardTrigger.Attach)]
    [CardHandler("45091", Trigger = CardTrigger.Attach)]
    [CardHandler("45145", Trigger = CardTrigger.Attach)]
    [CardHandler("45099", Trigger = CardTrigger.Attach)]
    [CardHandler("45109", Trigger = CardTrigger.Attach)]
    [CardHandler("45137", Trigger = CardTrigger.Attach)]
    public sealed class W83SimpleAttachHandler : IAttachHandler
    {
        public bool Attach(CardRuntime rt, Card attachment)
        {
            var g = rt.Game;
            if (attachment.Def == null) return false;
            Card target = null;
            switch (attachment.Def.Code)
            {
                case "45090":   // 황금마 — [[비행]]이 없고 남은 체력이 가장 적은 빌런(체력 0 포함, 동률이면 선택)
                    {
                        // 구간44 P2 — "fewest hit points"는 남은 체력이다(45109의
                        // "highest printed hit points"와 대조). [[비행]] 제외는 네 기사
                        // 밖에서도 적용한다 — 유일한 빌런이 비행이면 장착할 곳이 없다.
                        var pool = (g.IsFourHorsemen && g.CrewVillains.Count > 0)
                            ? g.CrewVillains.Where(v => !g.HasTrait(v, "Aerial")).ToList()
                            : (g.Villain != null && !g.HasTrait(g.Villain, "Aerial")
                                ? new List<Card> { g.Villain } : new List<Card>());
                        if (pool.Count == 0 || pool[0] == null)
                        {
                            g.Say("황금마: 장착할 빌런이 없어 버려집니다.");
                            g.ToEncounterDiscard(attachment);
                            g.Ui.Refresh();
                            return true;
                        }
                        int fewest = pool.Min(v => Math.Max(0, v.MaxHp - v.Damage));
                        var tied = pool.Where(v => Math.Max(0, v.MaxHp - v.Damage) == fewest).ToList();
                        target = tied.Count == 1 ? tied[0] : g.PickCharacter("황금마 — 장착할 빌런", tied, true);
                        break;
                    }
                case "45091":   // 금속 날개 — 죽음에게 장착하고 활성 카운터를 죽음에게
                    target = g.CrewVillains.FirstOrDefault(v => v.Def != null && v.Def.En == "Death");
                    if (target == null)
                    {
                        g.Say("금속 날개: 죽음이 플레이에 없어 버려집니다.");
                        g.ToEncounterDiscard(attachment);
                        g.Ui.Refresh();
                        return true;
                    }
                    break;
                case "45099":   // 아합의 에너지 창 — 아합, 없으면 빌런(네 기사에서는 활성 빌런)
                    target = g.Minions.FirstOrDefault(x => x.Def != null && x.Def.Code == "45097")
                             ?? (g.IsFourHorsemen ? g.W83ActiveHorseman : g.Villain);
                    break;
                case "45109":   // 가장 적합한 자 — 인쇄 체력이 가장 높은 하수인에게 장착하고 강인함, 없으면 쇄도
                    {
                        var pool = g.Minions.Where(x => x.Def != null).ToList();
                        if (pool.Count == 0)
                        {
                            // 구간44 E3 — "Otherwise, this card gains surge."
                            // 쇄도만 얻고 버려진다. false면 빌런에게 장착돼
                            // 인쇄 공격/암약 +1까지 붙는다(45066과 같은 처리).
                            g.Say("가장 적합한 자: 장착할 하수인이 없어 이 카드는 쇄도를 얻습니다.");
                            if (rt.IsRevealed) g.Surge(attachment.Name);
                            g.ToEncounterDiscard(attachment);
                            g.Ui.Refresh();
                            return true;
                        }
                        int best = pool.Max(x => x.Def.Hp);
                        var tied = pool.Where(x => x.Def.Hp == best).ToList();
                        target = tied.Count == 1 ? tied[0] : g.PickCharacter("가장 적합한 자 — 장착할 하수인", tied, true);
                        break;
                    }
                case "45137":   // 탈출한 뮤턴트 — 아이덴티티
                    attachment.Zone = Zone.Play;
                    attachment.Host = g.Identity;
                    g.Identity.Attachments.Add(attachment);
                    g.Say("탈출한 뮤턴트가 아이덴티티에 장착됩니다.");
                    g.Ui.Refresh();
                    return true;
                default:        // 45145 임페리얼 가드 병사 — 하수인에게 장착, 없으면 쇄도
                    {
                        var pool = g.Minions.Where(x => x.Def != null).ToList();
                        if (pool.Count == 0)
                        {
                            // 구간44 E3와 같은 return false 폴백 패턴 — 쇄도 후 버림.
                            g.Say("임페리얼 가드 병사: 장착할 하수인이 없어 이 카드는 쇄도를 얻습니다.");
                            if (rt.IsRevealed) g.Surge(attachment.Name);
                            g.ToEncounterDiscard(attachment);
                            g.Ui.Refresh();
                            return true;
                        }
                        target = pool.Count == 1 ? pool[0] : g.PickCharacter("임페리얼 가드 병사 — 장착할 하수인", pool, true);
                        break;
                    }
                    break;
            }
            if (target == null) return false;
            attachment.Zone = Zone.Play;
            attachment.Host = target;
            target.Attachments.Add(attachment);
            // 체력 보정(45145 +4 · 45109 +5)은 MaxHp 게터가 동적으로 더한다 — 본문 무효 시 해제.
            if (attachment.Def.Code == "45109") g.AddStatus(target, Status.Tough, "강인함");
            g.Say($"{Josa.Iga(attachment.Name)} {target.Name}에게 장착됩니다.");
            if (attachment.Def.Code == "45091") g.W83MoveActiveCounterTo(target, "금속 날개");
            g.Ui.Refresh();
            return true;
        }
    }

    // ── 장착물 행동 (다크 비스트 · 제노샤)

    [CardHandler("45122", Trigger = CardTrigger.Activate)]
    [CardHandler("45123", Trigger = CardTrigger.Activate)]
    public sealed class W83DarkBeastAttachmentActionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W83DarkBeastAttachmentAction(card); }
    }

    [CardHandler("45137", Trigger = CardTrigger.Activate)]
    public sealed class EscapedMutantActionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W83EscapedMutantAction(card); }
    }

    // ── 의무

    [CardHandler("45072", Trigger = CardTrigger.Obligation)]
    public sealed class HuntedObligationHandler : IObligationHandler
    {
        public void ResolveSecondOption(CardRuntime rt, Card obligation) { rt.Game.W83ObligationAction(obligation); }
    }

    [CardHandler("45072", Trigger = CardTrigger.Activate)]
    [CardHandler("45080", Trigger = CardTrigger.Activate)]
    [CardHandler("45178", Trigger = CardTrigger.Activate)]
    public sealed class W83ObligationActionHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W83ObligationAction(card); }
    }

    // ── 캠페인 서포트

    [CardHandler("45171a", Trigger = CardTrigger.Activate)]
    [CardHandler("45171b", Trigger = CardTrigger.Activate)]
    public sealed class MissionTeamHandler : IActivateHandler
    {
        public void Activate(CardRuntime rt, Card card) { rt.Game.W83MissionTeamAction(card); }
    }

    // 캠페인 동료(45172~45175)의 반응은 "손에 들어온 뒤"라 AllyEnter가 아니다.
    // Game.DrawCard 훅(W83CardEnteredHand)과 캠페인 탐색 경로에서 선택 창을 연다.

    // ── 스탠다드 III · 캠페인 모듈러 부스트

    /// <summary>45076·45078·45079 ★부스트 — 이번 활성화를 해결한 뒤 추격 카운터 1개.</summary>
    [CardHandler("45076", Trigger = CardTrigger.Boost)]
    [CardHandler("45078", Trigger = CardTrigger.Boost)]
    [CardHandler("45079", Trigger = CardTrigger.Boost)]
    public sealed class PursuitBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            // 구간44 A6 — "After this activation resolves"라 즉시 놓지 않고
            // 활성화 종료 훅에서 놓는다(W83FlushPendingPursuitBoosts).
            rt.Game.W83QueuePursuitBoost(boost.Name + " (부스트)");
        }
    }

    /// <summary>45164 아포칼립스의 요원 ★부스트 — 임무 지역 동료 1명에게 피해 1(추가 부스트는 공용 표).</summary>
    [CardHandler("45164", Trigger = CardTrigger.Boost)]
    public sealed class AgentBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            var allies = g.W83MissionAllies.Where(a => a != null && a.Damage < a.MaxHp).ToList();
            if (allies.Count == 0) { rt.Say("아포칼립스의 요원 (부스트): 임무 지역에 동료가 없습니다."); return; }
            Card t = allies.Count == 1 ? allies[0]
                : g.PickCharacter("아포칼립스의 요원 (부스트) — 피해 1점을 줄 임무 동료", allies, true);
            if (t != null) g.DealDamage(t, 1, false, "아포칼립스의 요원 (부스트)");
            g.W83MissionCleanup();
        }
    }

    /// <summary>45165 세계적 위기 ★부스트 — 임무 부가 음모에 위협 1(추가 부스트는 공용 표).</summary>
    [CardHandler("45165", Trigger = CardTrigger.Boost)]
    public sealed class WorldwideCrisisBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.W83MissionScheme == null) { rt.Say("세계적 위기 (부스트): 임무 부가 음모가 없습니다."); return; }
            g.PlaceThreat(g.W83MissionScheme, 1, "세계적 위기 (부스트)");
        }
    }

    /// <summary>45150 바이오모프 폭발 · 45151 기술 인터페이스 · 45152 거인 폭군 ★부스트 —
    /// 이번 활성화가 끝난 뒤 아포칼립스를 해당 형태로 바꾼다(활성화 뒤 해결이라 핸들러가 맞다).</summary>
    [CardHandler("45150", Trigger = CardTrigger.Boost)]
    [CardHandler("45151", Trigger = CardTrigger.Boost)]
    [CardHandler("45152", Trigger = CardTrigger.Boost)]
    public sealed class SuperpowerFormBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            string form = boost.Def.Code == "45151" ? "cyberpath"
                        : boost.Def.Code == "45152" ? "giant" : "biomorph";
            rt.Game.W83SetApocForm(form, boost.Name + " (부스트)");
        }
    }

    /// <summary>45149 어마어마한 힘 ★부스트 — "이번 활성화가 끝난 뒤 이 카드를
    /// 공개한다". 구간45 P2 — 뒷면 조우 카드로 미루지 않고 활성화 뒤 부스트
    /// 해결(ResolveBoostEffects)에서 그 자리에서 공개한다. 부스트 능력이
    /// 취소되면 공용 루프가 이 핸들러를 부르지 않는다.</summary>
    [CardHandler("45149", Trigger = CardTrigger.Boost)]
    public sealed class StaggeringStrengthBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            if (g.GameEnded) return;
            rt.Say("어마어마한 힘(부스트): 이번 활성화가 끝나 이 카드를 공개합니다.");
            boost.FaceDown = false;
            g.ResolveEncounter(boost);
        }
    }

    /// <summary>45159 오지맨디아스 · 45162 폭군 숭배 ★부스트 — '고대 의식'에 위협 3 또는
    /// 이 카드가 부스트 아이콘 3개를 얻는다(선택). 아이콘은 이번 활성화 값에 들어가야 해서
    /// 실제로는 DrawBoostCards의 사전 해결(W83DrawBoostPreResolve)이 먼저 묻고 이 핸들러는
    /// 건너뛰어진다(45164·45165와 같은 등록 패턴). 사전 해결을 거치지 않은 경로의 폴백이다.</summary>
    [CardHandler("45159", Trigger = CardTrigger.Boost)]
    [CardHandler("45162", Trigger = CardTrigger.Boost)]
    public sealed class RitualBoostChoiceHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            rt.Game.W83RitualBoostChoice(boost);
        }
    }

    /// <summary>45177 북미 방파제 ★부스트 — 이 카드를 당신에게 뒷면 조우 카드로 준다.</summary>
    [CardHandler("45177", Trigger = CardTrigger.Boost)]
    public sealed class SeaWallBoostHandler : IBoostHandler
    {
        public void ResolveBoost(CardRuntime rt, Card boost, bool attackDealtDamage)
        {
            Game g = rt.Game;
            rt.Say($"북미 방파제 (부스트): 이 카드를 {g.Active.Label}에게 뒷면 조우 카드로 줍니다.");
            boost.Zone = Zone.SetAside;
            boost.FaceDown = true;
            g.W97DealFacedownEncounter(g.Active, boost);
        }
    }
}
