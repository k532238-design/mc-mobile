using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine.Cards;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.12 (Wave 6-3) — 사이클롭스·피닉스 팩의 조우 카드와 여러 카드가 함께 쓰는 규칙 보조.
    /// 카드별 본문은 `Cards/Handlers/Wave63*Handlers.cs` 가 갖고, 엔진 흐름에 끼어드는 판정만 여기에 모은다.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════════════ 사이킥 조작 (34017)

        /// <summary>
        /// 사이킥 조작 — 빌런이 암약할 때, 이번 활성화는 위협을 놓는 대신 위협을 제거한다.
        /// 처리했으면 0(놓을 위협 없음)을 돌려준다.
        /// </summary>
        public int W63OfferPsychicManipulation(int threat, string source)
        {
            if (GameEnded || threat <= 0) return threat;
            // 웨이브6 재검사(34) — "당신" 제한이 없는 난입이라 [[사이오닉]] 히어로인 다른 플레이어도 쓸 수 있다.
            Card ev = FindInterruptHandCard("34017", true, out PlayerState owner);
            if (ev == null || owner == null || owner.Identity == null || !HasTrait(owner.Identity, "Psionic")) return threat;
            using (As(owner)) { if (!CanAfford(ComputeCost(ev.Def))) return threat; }
            var p = new ChoicePrompt
            {
                Title = ev.Name,
                Message = $"{source}: 위협 {Josa.Eul(threat)} 놓는 대신 제거할까요?",
                PreviewCode = "34017",
                Mode = ChoiceMode.Interrupt,
                CancelLabel = "넘어간다"
            };
            p.Add("사용한다 — 위협 제거", ev);
            if (Choose(p) != 0) return threat;
            using (As(owner)) { if (!MtsPayAndDiscard(ev, "사이킥 조작")) return threat; }
            Say($"사이킥 조작: 이번 활성화는 위협을 놓는 대신 메인 음모에서 위협 {Josa.Eul(threat)} 제거합니다.");
            Ui.Animate(AnimKind.Banner, null, "사이킥 조작!");
            RemoveThreat(MainScheme, threat, "사이킥 조작", ThreatRemovalSource.Direct);
            Ui.Refresh();
            return 0;
        }

        // ══════════════════════════════════════════════════════ 의무 (34028 타오르는 굶주림)

        /// <summary>피닉스의 의무 — 타오르는 굶주림.</summary>
        public bool W63ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            if (c.Def.Code == "33027") { W63RevealLostVisor(c); return true; }
            if (c.Def.Code != "34028") return false;
            // 웨이브6 재검사(34) — "진 그레이 플레이어에게 준다": 다른 플레이어가 공개해도 진 그레이 기준으로 해결한다.
            PlayerState jean = Players.FirstOrDefault(pl => pl != null && !pl.Defeated &&
                pl.HeroDef != null && pl.HeroDef.Code == "34001a");
            if (jean != null && jean != Active)
            {
                using (As(jean)) return W63ResolveObligation(c);
            }
            if (W63Unleashed)
            {
                Say("타오르는 굶주림: [[해방]] 특성 — 다크 피닉스를 찾아 공개합니다.");
                W63RevealDarkPhoenix();
                c.Zone = Zone.Removed;
                RemovedFromGame.Add(c);
                Say("타오르는 굶주림을 게임에서 제거합니다.");
            }
            else
            {
                Say("타오르는 굶주림: [[억제]] 특성 — 피닉스 포스에서 파워 카운터 1개를 제거하고 쇄도를 얻습니다.");
                W63RemovePower(1);
                ToEncounterDiscard(c);
                if (!GameEnded) Surge("타오르는 굶주림");
            }
            Ui.Refresh();
            return true;
        }

        /// <summary>다크 피닉스를 조우 덱·버린 더미·따로 놓인 영역에서 찾아 공개한다.</summary>
        public Card W63RevealDarkPhoenix()
        {
            Card dp = null;
            foreach (var zone in new[] { EncounterDeck, EncounterDiscard, SetAside })
            {
                dp = zone.FirstOrDefault(x => x.Def != null && x.Def.Code == "34029");
                if (dp != null) { zone.Remove(dp); break; }
            }
            Shuffle(EncounterDeck);   // v3.15.18 — 34028 탐색(RRG p.39): 찾지 못해도 섞는다
            if (dp == null)
            {
                Say("다크 피닉스를 찾지 못했습니다.");
                return null;
            }
            ResetCard(dp);
            dp.Zone = Zone.Play;
            dp.MaxHp = dp.Def.Hp;
            Minions.Add(dp);
            dp.EngagedWith = Active;
            if (dp.Def.ToughOnEntry) dp.Status |= Status.Tough;   // 웨이브6 재검사(34) — 수동 공개도 강인함을 받는다
            Say($"다크 피닉스 공개! (HP {dp.MaxHp}, 공격 {dp.Def.Atk}, 암약 {dp.Def.Sch})");
            Ui.Animate(AnimKind.Banner, null, "다크 피닉스!");
            Ui.Sound(SoundKind.Bad);
            W63RevealConsumeTheWorld();
            Ui.Refresh();
            return dp;
        }

        /// <summary>세계를 삼키다를 조우 덱·버린 더미·따로 놓인 영역에서 찾아 공개한다.</summary>
        public Card W63RevealConsumeTheWorld()
        {
            if (SideSchemes.Any(x => x.Def != null && x.Def.Code == "34030")) return null;
            Card ctw = null;
            foreach (var zone in new[] { EncounterDeck, EncounterDiscard, SetAside })
            {
                ctw = zone.FirstOrDefault(x => x.Def != null && x.Def.Code == "34030");
                if (ctw != null) { zone.Remove(ctw); break; }
            }
            Shuffle(EncounterDeck);   // v3.15.18 — 34029 탐색(RRG p.39): 찾지 못해도 섞는다
            if (ctw == null)
            {
                Say("세계를 삼키다를 찾지 못했습니다.");
                return null;
            }
            ResetCard(ctw);
            PutSideScheme(ctw, "다크 피닉스");
            return ctw;
        }

        // ══════════════════════════════════════════════════════ 잃어버린 바이저 (33027)

        /// <summary>잃어버린 바이저 — 손·덱·버린 더미·플레이 영역에서 루비 쿼츠 바이저를 찾아 아래에 뒷면으로.</summary>
        public void W63RevealLostVisor(Card obligation)
        {
            if (obligation == null) return;
            obligation.Zone = Zone.Play;
            if (!Play.Contains(obligation)) Play.Add(obligation);
            Card visor = Hand.FirstOrDefault(c => c.Def != null && c.Def.Code == "33003")
                         ?? Deck.FirstOrDefault(c => c.Def != null && c.Def.Code == "33003")
                         ?? Discard.FirstOrDefault(c => c.Def != null && c.Def.Code == "33003");
            if (visor == null)
            {
                foreach (Card p in Play.ToList())
                {
                    if (p.Def != null && p.Def.Code == "33003") { visor = p; Play.Remove(p); break; }
                    Card a = p.Attachments.FirstOrDefault(x => x.Def != null && x.Def.Code == "33003");
                    if (a != null) { p.Attachments.Remove(a); a.Host = null; visor = a; break; }
                }
            }
            if (visor == null && Identity != null)
            {
                Card a = Identity.Attachments.FirstOrDefault(x => x.Def != null && x.Def.Code == "33003");
                if (a != null) { Identity.Attachments.Remove(a); a.Host = null; visor = a; }
            }
            if (visor != null)
            {
                Hand.Remove(visor);
                Deck.Remove(visor);
                Discard.Remove(visor);
                ResetCard(visor);
                visor.Zone = Zone.SetAside;
                visor.Host = obligation;
                visor.FaceDown = true;
                obligation.Attachments.Add(visor);
                Say("잃어버린 바이저: 루비 쿼츠 바이저를 이 카드 아래에 뒷면으로 놓습니다.");
                Shuffle(Deck);
            }
            else { Say("잃어버린 바이저: 루비 쿼츠 바이저를 찾지 못했습니다."); Shuffle(Deck); }   // v3.15.18 — 33027 탐색(RRG p.39)
            Say("사이클롭스는 공격할 수 없습니다. (일상 행동: 스콧 서머스를 소진 → 바이저를 손에 넣고 이 카드를 제거)");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 더스트 (33012)

        /// <summary>더스트 — 플레이 영역의 각 하수인을 공격하고 결과 피해를 1 더 받는다.</summary>
        public void W63DustSweep(Card dust)
        {
            if (dust == null || !Play.Contains(dust)) return;
            int atk = AllyAtk(dust);
            bool attackedMinion = false;
            Say($"더스트: 플레이 영역의 각 하수인을 공격합니다. (공격력 {atk})");
            foreach (Card m in Minions.ToList())
            {
                if (GameEnded) break;
                // 웨이브6 검수 — 보복으로 더스트가 쓰러지면 남은 하수인은 공격하지 않는다.
                if (!Play.Contains(dust)) break;
                if (m == null || !Minions.Contains(m)) continue;
                Ui.Animate(AnimKind.Strike, m.Uid, atk.ToString(), dust.Uid);
                attackedMinion = true;
                StrikeAndRetaliate(dust, m, atk, dust.Name, false);
            }
            if (!GameEnded && Play.Contains(dust))
            {
                Say("더스트: 이 공격 뒤 결과 피해 1점을 더 받습니다.");
                ConsequentialDamage(dust, Math.Max(0, dust.Def.AtkConseq + 1 - (attackedMinion && W66HorrorSetting ? 1 : 0)), "공격");   // 구간37 A8 — 하수인을 공격했으면 모조 파일 -1
            }
        }

        // ══════════════════════════════════════════════════════ 유전자 치료 (33030) · 유전자 조작 (33029)

        /// <summary>
        /// 유전자 치료 — 유전자 치료가 없는 적 중 인쇄 공격력이 가장 낮은 적에게 장착한다.
        /// 그런 적이 없으면 쇄도를 얻는다.
        /// </summary>
        public bool W63AttachGeneTherapy(Card card)
        {
            if (card == null) return false;
            var candidates = Enemies.Where(e => e != null && e.Def != null &&
                !e.Attachments.Any(a => a.Def != null && a.Def.Code == "33030")).ToList();
            if (candidates.Count == 0)
            {
                Say("유전자 치료: 장착할 적이 없어 쇄도를 얻습니다.");
                ToEncounterDiscard(card);
                Surge("유전자 치료");
                return true;
            }
            int low = candidates.Min(e => e.Def.Atk);
            var tied = candidates.Where(e => e.Def.Atk == low).ToList();
            // 웨이브6 검수 — 동률이면 플레이어가 고른다.
            Card host = tied.Count == 1 ? tied[0] : PickCharacter("유전자 치료 — 장착할 적", tied, true);
            if (host == null) host = tied[0];
            card.Zone = Zone.Play;
            card.Host = host;
            host.Attachments.Add(card);
            Say($"유전자 치료가 {host.Name}에게 장착됩니다. (인쇄 공격력 {host.Def.Atk})");
            Ui.Refresh();
            return true;
        }

        /// <summary>유전자 조작 — 격파될 때 유전자 치료를 찾아 공개한다.</summary>
        public void W63FindGeneTherapy()
        {
            Card gt = TakeFromEncounter("33030");
            if (gt == null)
            {
                Say("유전자 조작: 유전자 치료를 찾지 못했습니다.");
                return;
            }
            Say("유전자 조작: 유전자 치료를 찾아 공개합니다.");
            W63AttachGeneTherapy(gt);
            Shuffle(EncounterDeck);
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 미스터 시니스터 (33028) · 충격파 (33031)

        /// <summary>충격파 — 공개될 때 미스터 시니스터가 있으면 그가 암약/공격한다.</summary>
        public void W63ConcussiveForce()
        {
            Card sinister = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "33028");
            if (Form == Form.AlterEgo)
            {
                if (sinister != null)
                {
                    Say("충격파: 미스터 시니스터가 암약합니다.");
                    MinionActivation(sinister);
                }
                else
                {
                    Say("충격파: 메인 음모에 위협 2를 놓습니다.");
                    PlaceThreat(MainScheme, 2, "충격파");
                }
            }
            else
            {
                if (sinister != null)
                {
                    Say("충격파: 미스터 시니스터가 당신을 공격합니다.");
                    MinionAttack(sinister);
                }
                else
                {
                    Say("충격파: 피해 2점을 받습니다.");
                    DealDamage(Identity, 2, false, "충격파");
                }
            }
            Ui.Refresh();
        }

        /// <summary>미스터 시니스터 ★부스트 — 기절, 이미 기절이면 피해 2.</summary>
        public void W63SinisterBoost()
        {
            if (Identity == null) return;
            if (Identity.Stunned)
            {
                Say("미스터 시니스터 (부스트): 이미 기절 상태라 피해 2점을 받습니다.");
                DealDamage(Identity, 2, false, "미스터 시니스터");
            }
            else
            {
                Say("미스터 시니스터 (부스트): 당신은 기절 상태가 됩니다.");
                AddStatus(Identity, Status.Stunned, "기절");
            }
        }

        // ══════════════════════════════════════════════════════ 불타는 분노 (34031)

        /// <summary>불타는 분노 — 다크 피닉스가 있으면 그녀가 활성화, 없으면 세계를 삼키다에 위협 1 + 쇄도.</summary>
        public void W63FieryRage()
        {
            Card dp = Minions.FirstOrDefault(m => m.Def != null && m.Def.Code == "34029");
            if (dp != null)
            {
                Say("불타는 분노: 다크 피닉스가 당신에게 활성화합니다.");
                MinionActivation(dp);
                Ui.Refresh();
                return;
            }
            Card ctw = SideSchemes.FirstOrDefault(x => x.Def != null && x.Def.Code == "34030");
            if (ctw != null)
            {
                Say("불타는 분노: 세계를 삼키다에 위협 1을 놓습니다.");
                PlaceThreat(ctw, 1, "불타는 분노");
            }
            else Say("불타는 분노: 세계를 삼키다가 플레이 영역에 없습니다.");
            if (!GameEnded) Surge("불타는 분노");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════════════ 사이클롭스(동료 34003)

        /// <summary>사이클롭스(동료)가 플레이를 떠날 때 — 피닉스 포스에서 파워 카운터 2개를 제거한다.</summary>
        public void W63AfterAllyLeavesPlay(Card ally)
        {
            if (GameEnded || ally == null || ally.Def == null) return;
            if (ally.Def.Code != "34003" || IsTextBlanked(ally)) return;
            PlayerState phoenix = Players.FirstOrDefault(pl => pl != null && !pl.Defeated &&
                pl.HeroDef != null && pl.HeroDef.Code == "34001a");
            if (phoenix == null) return;
            using (As(phoenix))
            {
                if (W63ForceFront == null || W63ForceFront.Counters <= 0) return;
                // 웨이브6 재검사(34) — 강제 반응이 아니라 선택 반응이다.
                var p = new ChoicePrompt
                {
                    Title = ally.Name,
                    Message = "사이클롭스가 플레이를 떠났습니다. 피닉스 포스에서 파워 카운터 2개를 제거할까요?",
                    PreviewCode = "34003",
                    CancelLabel = "넘어간다"
                };
                p.Add("반응 사용 — 파워 카운터 2개 제거");
                if (Choose(p) != 0) return;
                Say("사이클롭스(동료): 플레이를 떠나 피닉스 포스에서 파워 카운터 2개를 제거합니다.");
                W63RemovePower(2);
            }
        }

        // ══════════════════════════════════════════════════════ 사이킥 추가타 (34034) 보조

        // 구간33 E6 — 사이킥 추가타 보정이 아직 소비되지 않은 동료(사본 수만큼 쌓인다).
        private readonly List<Card> _w63KickerPending = new List<Card>();

        /// <summary>사이킥 추가타 — 동료의 다음 기본 저지/공격 1회 동안만 +2/+2 (이번 페이즈).</summary>
        public void W63PsychicKicker(Card ally)
        {
            if (ally == null) return;
            W5FAddPhaseTemp(ally, 2, 2);
            _w63KickerPending.Add(ally);
            Say($"사이킥 추가타: {Josa.Iga(ally.Name)} 다음 기본 저지 또는 공격에 저지 +2와 공격 +2를 얻습니다.");
        }

        /// <summary>구간33 E6 — 기본 저지/공격 1회를 마쳤으면 추가타 보정을 거둔다.
        /// 기절·혼란으로 기본 행동을 못 한 경우와 대상 선택 취소는 소비가 아니다(호출처가 가른다).</summary>
        public void W63ConsumePsychicKicker(Card ally)
        {
            if (ally == null) return;
            int n = _w63KickerPending.RemoveAll(c => c == ally);
            if (n <= 0) return;
            ally.TempAtk -= 2 * n;
            ally.TempThw -= 2 * n;
            // 단계 보정 기록에서도 같은 양을 지워 단계 끝 이중 차감을 막는다.
            for (int i = 0; i < n; i++)
            {
                int idx = _w5PhaseTemp.FindIndex(t => t.Card == ally && t.Atk == 2 && t.Thw == 2 && t.Def == 0);
                if (idx >= 0) _w5PhaseTemp.RemoveAt(idx);
            }
        }

        /// <summary>구간33 E6 — 단계가 끝나 보정이 만료되면 소비 대기도 함께 지운다
        /// (W5FClearPhaseTemp가 Temp를 되돌리므로 여기서 또 빼지 않는다).</summary>
        public void W63ClearPsychicKickerPending() => _w63KickerPending.Clear();

        /// <summary>구간33 E6 — 동료가 플레이를 떠나 Temp가 지워지면 소비 대기도 지운다.</summary>
        public void W63ForgetPsychicKicker(Card ally)
        {
            if (ally != null) _w63KickerPending.RemoveAll(c => c == ally);
        }
    }
}
