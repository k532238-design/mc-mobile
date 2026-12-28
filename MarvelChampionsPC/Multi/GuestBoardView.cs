using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// 멀티모드 PC 보드(PC 호스트 로컬 + PC 게스트) — 2026-12-28 전면 재사용 개편.
    ///
    ///  · 새 보드/새 멀리건/새 텍스트 프리뷰를 만들지 않는다. 화면의 보드는 **MainWindow 의 실제 듀오 보드**
    ///    (`_content` — BuildLayout 의 패널/히어로 패널/보드 패널/손패 줄/상태바)를 그대로 쓰고,
    ///    호스트 스냅샷을 <see cref="BoardView"/>(BoardView.cs)로 풀어 기존 렌더러
    ///    `RefreshTop`·`RefreshHero`·`RefreshMatBar`·`RefreshBoard`·`RefreshHand`·`RefreshPileButtons` 를 **직접 호출**한다.
    ///  · 마우스오버 카드 그림은 기존 `AttachHover` → `ShowCardDetail` → `CardHoverLayer.Show`(300px 카드 이미지 + 설명)를 그대로 쓴다.
    ///  · 멀리건 창은 기존 `ShowMulligan` 과 같은 빌더 `BuildMulliganOverlay`(딤 + 파란 테두리 패널 + 140px 카드 줄 + [시작])를 그대로 쓴다.
    ///  · 멀티 전용으로 얹는 것은 최소 오버레이뿐이다 —
    ///    상단 [방 나가기] / 전투 로그(스냅샷 로그) · 대납 바([지원]/[반환], 카드는 직접 클릭 선택) ·
    ///    쉬는 시간 44046 카드 창 · 승리/패배 [시나리오 선택]/[나가기] · 선택/결제/부스트 확인 창 · 방 나가기 확인.
    /// </summary>
    public sealed partial class MainWindow
    {
        // 멀티 전용 오버레이 레이어 — 아래의 _content(진짜 듀오 보드)를 가리지 않는 투명 레이어.
        private Grid _guestBoardLayer;
        private Grid _guestOverlay;
        private TextBlock _guestBreakBadgeText;
        private TextBlock _guestBreakTimerText;
        private readonly HashSet<int> _guestPaySel = new HashSet<int>();
        private int _guestPayPromptId = -1;
        private readonly HashSet<string> _guestMulliganSel = new HashSet<string>();
        private bool _guestMulliganSent;
        private bool _guestMulliganShown;
        private bool _guestLogOpen;
        private bool _guestLeaveConfirm;
        private string _guestArmedUid = "";
        private bool _guestArmedHero;
        // 부스트 확인 창(boostId)마다 Reveal 을 한 번만 울리게 — 오버레이가 다시 그려져도 중복 재생 없음(2026-12-29).
        private int _guestBoostRevealId = -1;

        // ══════════════════════════════════════════════════════════════════════
        //  레이어 · 진입/이탈
        // ══════════════════════════════════════════════════════════════════════

        private void ShowGuestBoardScreen()
        {
            if (_multiLayer != null)
            {
                try { _overlay.Children.Remove(_multiLayer); } catch { }
                _multiLayer = null;
                _multiScreenKey = "";
                _multiJoinGoButton = null;
            }
            EnsureGuestBoardLayers();
            RenderGuestBoard();
        }

        private void EnsureGuestBoardLayers()
        {
            if (_guestBoardLayer != null) return;
            // Background=null — 빈 곳은 클릭이 아래의 진짜 보드(_content)로 그대로 통과한다.
            _guestBoardLayer = new Grid { Background = null };
            Panel.SetZIndex(_guestBoardLayer, 60);
            _guestOverlay = new Grid { Background = null };
            _guestBoardLayer.Children.Add(_guestOverlay);
            _overlay.Children.Add(_guestBoardLayer);
            _guestBreakBadgeText = null;
            _guestBreakTimerText = null;
            _guestLogOpen = false;
            _guestLeaveConfirm = false;
            _guestPaySel.Clear();
            _guestPayPromptId = -1;
            _guestMulliganSel.Clear();
            _guestMulliganSent = false;
            _guestMulliganShown = false;
            _guestArmedUid = "";
            _guestArmedHero = false;
            _guestBoostRevealId = -1;
        }

        private void RemoveGuestBoardScreen()
        {
            if (_guestBoardLayer != null)
            {
                try { _overlay.Children.Remove(_guestBoardLayer); } catch { }
                _guestBoardLayer = null;
            }
            _guestOverlay = null;
            _guestBreakBadgeText = null;
            _guestBreakTimerText = null;
            _guestLogOpen = false;
            _guestLeaveConfirm = false;
            _guestMulliganSent = false;
            _guestMulliganShown = false;
            _guestMulliganSel.Clear();
            _guestPaySel.Clear();
            _guestArmedUid = "";
            _guestArmedHero = false;
            _guestBoostRevealId = -1;
            if (_btnTopLog != null) SetButtonText(_btnTopLog, "전투 로그");
            if (_btnTopMenu != null) SetButtonText(_btnTopMenu, "메뉴");
            if (_logPanel != null) _logPanel.Visibility = Visibility.Collapsed;
            _logOpen = false;
            if (_hover != null) _hover.Hide();
        }

        // ══════════════════════════════════════════════════════════════════════
        //  보드 본문 — 스냅샷을 BoardView 로 풀어 실제 듀오 보드 렌더러를 그대로 부른다
        // ══════════════════════════════════════════════════════════════════════

        private void RenderGuestBoard()
        {
            if (_multiState == null || _multiState.Snapshot == null) return;
            EnsureGuestBoardLayers();
            JsonObject snap = _multiState.Snapshot;
            MultiOverlay ov = _multiState.Overlay ?? new MultiOverlay();

            BoardView bv = BoardView.FromSnapshot(snap, ov);
            if (bv == null) return;
            _bv = bv;

            // 호버 카드 그림 — 실제 PC 카드 상세 레이어(CardHoverLayer)가 스냅샷 카드를 보여 준다.
            CardHover.InGame = true;
            CardHover.LiveGame = null;
            CardHover.CurrentForm = bv.Form;
            CardHover.Host = _hover;
            CardHover.Main = _hover;
            if (_hover != null) _hover.Hide();

            _views.Clear();
            _refreshErrors.Clear();
            _guestOverlay.Children.Clear();
            _guestBreakBadgeText = null;
            _guestBreakTimerText = null;
            if (_statusText != null) _statusText.Text = "";

            // 상단 바 — 같은 버튼 자리의 문구만 멀티용으로 바꾼다(전투 로그 / 방 나가기).
            SetButtonText(_btnTopLog, _guestLogOpen ? "로그 닫기" : "전투 로그");
            SetButtonText(_btnTopMenu, "방 나가기");

            // ── 실제 듀오 보드 렌더러 그대로 호출(로컬 Refresh() 와 같은 메서드·같은 순서) ──
            SafeRefresh(RefreshTop, "상단");
            SafeRefresh(RefreshHero, "영웅");
            SafeRefresh(RefreshMatBar, "매트");
            SafeRefresh(RefreshBoard, "보드");
            SafeRefresh(RefreshHand, "손패");
            SafeRefresh(RefreshPileButtons, "더미");

            // 멀리건 중에는 실제 게임(StartGameCore)과 같게 손패 줄을 숨긴다 — 멀리건 창 안에 손패가 크게 보인다.
            bool mulligan = J.Bool(snap, "mulligan") && !ov.ViewingOpp && !bv.Spectating;
            if (_handBox != null) _handBox.Visibility = mulligan ? Visibility.Collapsed : Visibility.Visible;

            // 대납 지원 선택 · 조준 대상 — 실제 CardView 하이라이트(Selected/Target)를 그대로 쓴다.
            ApplyGuestBoardHighlights(snap, ov, bv);

            // 렌더 한 구역이라도 실패했으면 상태바에 남긴다(보드가 비어 보이는 원인을 바로 알 수 있게).
            if (_refreshErrors.Count > 0 && _statusText != null) _statusText.Text = "화면 갱신 오류: " + string.Join(" / ", _refreshErrors);

            // 멀티 전용 최소 오버레이(멀리건 창 · 대납 바 · 쉬는 시간 · 승패 · 선택/결제 창 · 방 나가기 확인)
            RenderGuestOverlays(snap, ov, bv);
            RefreshGuestLogPanel(snap);
        }

        private bool GuestBoardMyTurn()
        {
            return _multiState != null && _bv != null && _bv.IsGuest && _bv.ViewerTurn && !_bv.Spectating
                && !_bv.IsViewingOpp && _bv.Phase == Phase.Player && !_bv.GameEnded;
        }

        private static bool IsGuestEnemy(Card c)
        {
            return c != null && c.Def != null && (c.Def.Kind == CardType.Villain || c.Def.Kind == CardType.Minion);
        }

        private static bool IsGuestScheme(Card c)
        {
            return c != null && c.Def != null && (c.Def.Kind == CardType.MainScheme || c.Def.Kind == CardType.SideScheme
                || c.Def.Kind == CardType.PlayerSideScheme);
        }

        private void ApplyGuestBoardHighlights(JsonObject snap, MultiOverlay ov, BoardView bv)
        {
            if (bv == null) return;
            if (ov.HelpHelperTurn)
            {
                // 대납 지원자 차례 — 고를 수 있는 카드는 초록(Payable), 고른 카드는 금색(Selected) — PC 결제 화면과 같은 하이라이트.
                foreach (MultiHelpOption e in _multiState.HelpEntries())
                {
                    CardView v;
                    if (e == null || e.Value <= 0 || string.IsNullOrEmpty(e.Uid)) continue;
                    if (_views.TryGetValue(e.Uid, out v) && v != null)
                        v.SetHighlight(_multiState.HelpSel.Contains(e.I) ? HighlightKind.Selected : HighlightKind.Payable);
                }
                return;
            }
            if (GuestBoardMyTurn() && !string.IsNullOrEmpty(_guestArmedUid))
            {
                foreach (KeyValuePair<string, CardView> kv in _views)
                {
                    CardView v = kv.Value;
                    Card c = v != null ? v.Card : null;
                    if (c == null || kv.Key == _guestArmedUid) continue;
                    if (IsGuestEnemy(c) || IsGuestScheme(c)) v.SetHighlight(HighlightKind.Target);
                }
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  카드 클릭 — 로컬 OnCardClicked 자리에서 호스트 명령으로 보낸다
        // ══════════════════════════════════════════════════════════════════════

        private void GuestSendCmd(string cmd, JsonObject args = null)
        {
            if (_multiState == null || string.IsNullOrEmpty(cmd)) return;
            _multiState.SendGuestCmd(cmd, args ?? new JsonObject());
        }

        private void GuestHeroFlip()
        {
            GuestClearArmed();
            GuestSendCmd("flip");
        }

        private void OnEndTurnClick()
        {
            if (_guestBoardLayer != null && _bv != null && _bv.IsGuest)
            {
                if (!GuestBoardMyTurn()) { Audio.Play(SoundKind.Deny); return; }
                GuestClearArmed();
                GuestSendCmd("endTurn");
                return;
            }
            Do(() => _game.EndPlayerPhase());
        }

        private void GuestArm(string uid, bool hero)
        {
            _guestArmedUid = uid;
            _guestArmedHero = hero;
            Audio.Play(SoundKind.CardSnap);   // 동료·영웅 카드 클릭(2026-12-29)
            CardView v;
            if (_views.TryGetValue(uid, out v) && v != null) v.PlayFloat(true);
            if (_bv != null && _bv.Ov != null) ApplyGuestBoardHighlights(_bv.Snap, _bv.Ov, _bv);
            if (_statusText != null)
                _statusText.Text = hero
                    ? "행동 대기 — 빛나는 적을 클릭하면 공격, 음모를 클릭하면 저지, 히어로 카드를 다시 클릭하면 취소"
                    : "행동 대기 — 빛나는 적을 클릭하면 공격, 음모를 클릭하면 저지, 같은 동료를 다시 클릭하면 능력 (다시 클릭으로 취소)";
        }

        private void GuestClearArmed()
        {
            string old = _guestArmedUid;
            _guestArmedUid = "";
            _guestArmedHero = false;
            CardView v;
            if (!string.IsNullOrEmpty(old) && _views.TryGetValue(old, out v) && v != null) v.PlayFloat(false);
            foreach (KeyValuePair<string, CardView> kv in _views)
            {
                CardView cv = kv.Value;
                Card c = cv != null ? cv.Card : null;
                if (c == null) continue;
                if (IsGuestEnemy(c) || IsGuestScheme(c)) cv.SetHighlight(HighlightKind.None);
            }
        }

        private void GuestOnCardClicked(CardView view)
        {
            if (view == null || view.Card == null || _multiState == null || _bv == null || !_bv.IsGuest) return;
            Card c = view.Card;
            MultiOverlay ov = _multiState.Overlay ?? new MultiOverlay();
            string uid = c.Uid ?? "";

            // 1) 대납 지원자 차례 — 지원 후보 카드를 직접 클릭해 고르고(다시 클릭하면 취소) [지원]/[반환]은 바에서 누른다.
            if (ov.HelpHelperTurn)
            {
                MultiHelpOption hit = null;
                foreach (MultiHelpOption e in _multiState.HelpEntries())
                    if (e != null && e.Value > 0 && e.Uid == uid) { hit = e; break; }
                if (hit != null) { _multiState.ToggleHelpByUid(uid); Audio.Play(SoundKind.CardSnap); }
                else Audio.Play(SoundKind.Deny);
                return;
            }
            if (!GuestBoardMyTurn()) { Audio.Play(SoundKind.Deny); return; }
            // 선택·결제 창이 떠 있으면 카드 클릭 대신 창의 버튼으로 응답한다(창 뒤 카드 오클릭 방지).
            if (_multiState.PendingPrompt != null) { Audio.Play(SoundKind.Deny); return; }

            GuestCardInfo info = _bv.InfoOf(uid);
            string role = info != null ? info.Role : "";
            bool heroCard = c.Def != null && (c.Def.Kind == CardType.Hero || c.Def.Kind == CardType.AlterEgo);

            // 2) 조준 중 — 같은 카드를 다시 누르면 취소(동료는 능력), 적이면 공격, 음모면 저지.
            if (!string.IsNullOrEmpty(_guestArmedUid))
            {
                if (uid == _guestArmedUid)
                {
                    bool heroArmed = _guestArmedHero;
                    GuestClearArmed();
                    if (!heroArmed && _bv.CanActivate(c) && !c.Exhausted) { Audio.Play(SoundKind.CardSnap); GuestSendCmd("activate", GuestUidArg(uid)); return; }
                    Audio.Play(SoundKind.CardSnap);
                    return;
                }
                if (IsGuestEnemy(c))
                {
                    bool heroArmed = _guestArmedHero;
                    string actor = _guestArmedUid;
                    GuestClearArmed();
                    if (heroArmed) GuestSendCmd("attackTarget", GuestUidArg(uid));
                    else GuestSendCmd("allyAttack", new JsonObject { ["uid"] = actor, ["targetUid"] = uid });
                    return;
                }
                if (IsGuestScheme(c))
                {
                    bool heroArmed = _guestArmedHero;
                    string actor = _guestArmedUid;
                    GuestClearArmed();
                    if (heroArmed) GuestSendCmd("thwartTarget", GuestUidArg(uid));
                    else GuestSendCmd("allyThwart", new JsonObject { ["uid"] = actor, ["targetUid"] = uid });
                    return;
                }
                // 다른 카드를 누르면 조준을 풀고 그 카드의 클릭을 이어서 처리한다(로컬 보드와 같다).
                GuestClearArmed();
            }

            // 3) 히어로 카드 — 히어로 면이면 공격/저지 대기, 일상이면 안내만(로컬과 같다).
            if (heroCard)
            {
                if (_bv.Form == Form.Hero)
                {
                    if (_bv.Identity != null && _bv.Identity.Exhausted)
                    {
                        Audio.Play(SoundKind.Deny);
                        if (_statusText != null) _statusText.Text = "이미 소진되었습니다.";
                        return;
                    }
                    GuestArm(uid, true);
                }
                else
                {
                    if (_statusText != null) _statusText.Text = "일상 형태입니다. 회복은 [회복] 버튼으로, 변신은 [변신] 버튼으로 합니다.";
                    view.PlayPulse();
                    Audio.Play(SoundKind.CardSnap);
                }
                return;
            }

            // 4) 손패 — 낼 수 있으면 play(비용은 호스트가 결제 창으로 묻는다).
            if (c.Zone == Zone.Hand || role == "hand")
            {
                if (info != null && !info.Playable)
                {
                    Audio.Play(SoundKind.Deny);
                    if (_statusText != null) _statusText.Text = string.IsNullOrEmpty(info.BlockReason) ? "지금은 낼 수 없습니다." : info.BlockReason;
                    return;
                }
                if (info != null && !info.CanAfford && info.EffectiveCost > 0)
                {
                    Audio.Play(SoundKind.Deny);
                    if (_statusText != null) _statusText.Text = "자원이 부족합니다.";
                    return;
                }
                Audio.Play(SoundKind.CardSnap);   // 손패 카드 사용(2026-12-29)
                GuestSendCmd("play", GuestUidArg(uid));
                return;
            }

            // 5) 동료 — 소진이면 능력이 있을 때만, 아니면 공격/저지 대기.
            if (c.Def != null && c.Def.Kind == CardType.Ally)
            {
                if (c.Exhausted)
                {
                    if (_bv.CanActivate(c)) { Audio.Play(SoundKind.CardSnap); GuestSendCmd("activate", GuestUidArg(uid)); return; }
                    Audio.Play(SoundKind.Deny);
                    if (_statusText != null) _statusText.Text = "이미 소진된 동료입니다.";
                    return;
                }
                GuestArm(uid, false);
                return;
            }

            // 6) 업그레이드·서포트·환경·장착물 — 발동 가능하면 activate.
            if (info != null && info.Activatable)
            {
                Audio.Play(SoundKind.CardSnap);   // 보드 카드 클릭(2026-12-29)
                GuestSendCmd("activate", GuestUidArg(uid));
                return;
            }
            if (IsGuestEnemy(c) || IsGuestScheme(c))
            {
                if (_statusText != null) _statusText.Text = "내 히어로나 동료를 먼저 클릭한 뒤 공격·저지할 대상을 클릭합니다.";
                view.PlayPulse();
                return;
            }
            if (info != null && !string.IsNullOrEmpty(info.BlockReason))
            {
                Audio.Play(SoundKind.Deny);
                if (_statusText != null) _statusText.Text = info.BlockReason;
                return;
            }
            view.PlayPulse();
        }

        private static JsonObject GuestUidArg(string uid)
        {
            return new JsonObject { ["uid"] = uid ?? "" };
        }

        // ══════════════════════════════════════════════════════════════════════
        //  멀티 전용 최소 오버레이
        // ══════════════════════════════════════════════════════════════════════

        private void RefreshGuestOverlaysOnly()
        {
            if (_multiState == null || _multiState.Snapshot == null || _guestOverlay == null) return;
            JsonObject snap = _multiState.Snapshot;
            MultiOverlay ov = _multiState.Overlay ?? new MultiOverlay();
            BoardView bv = _bv != null && _bv.IsGuest ? _bv : BoardView.FromSnapshot(snap, ov);
            _guestOverlay.Children.Clear();
            _guestBreakBadgeText = null;
            _guestBreakTimerText = null;
            RenderGuestOverlays(snap, ov, bv);
        }

        private void RequestGuestLeave()
        {
            _guestLeaveConfirm = true;
            RenderGuestBoard();
        }

        private void RenderGuestOverlays(JsonObject snap, MultiOverlay ov, BoardView bv)
        {
            if (_guestOverlay == null) return;

            // 방 나가기 확인
            if (_guestLeaveConfirm)
            {
                _guestOverlay.Children.Add(BuildGuestLeaveConfirm());
                return;
            }

            // 멀리건 창 — 실제 게임 ShowMulligan 과 **같은 빌더**(BuildMulliganOverlay)로 그린다.
            bool mulligan = J.Bool(snap, "mulligan") && !ov.ViewingOpp && !(bv != null && bv.Spectating);
            if (mulligan)
            {
                IList<Card> hand = bv != null ? bv.Hand : new List<Card>();
                int seat = ov.ViewerIndex;
                Grid mroot = BuildMulliganOverlay(hand, seat, _guestMulliganSel, picks =>
                {
                    if (_guestMulliganSent) return;
                    _guestMulliganSent = true;
                    var uids = new JsonArray();
                    foreach (Card p in picks) uids.Add(p.Uid);
                    var pickArr = new JsonArray { new JsonObject { ["player"] = seat, ["uids"] = uids } };
                    GuestSendCmd("mulligan", new JsonObject { ["picks"] = pickArr });
                });
                _guestOverlay.Children.Add(mroot);
                if (!_guestMulliganShown)
                {
                    _guestMulliganShown = true;
                    BringHoverToFront();
                    CardHover.Host = _hover;
                    CardHover.CurrentForm = Form.AlterEgo;
                    Audio.Play(SoundKind.Reveal);
                }
            }
            else
            {
                if (_guestMulliganSel.Count > 0) _guestMulliganSel.Clear();
                _guestMulliganSent = false;
                _guestMulliganShown = false;
            }

            // 쉬는 시간(44046) — 프롬프트 창이 열려 있으면 44046 카드 이미지가 있는 기존 선택/타이머 창
            JsonObject prompt = _multiState.PendingPrompt;
            bool promptIsBreak = prompt != null && J.Str(prompt, "t") == "prompt" && J.Bool(prompt, "breakTimer");
            // 대납 지원 차례에는 지원 바(help.options)가 부분 결제를 맡는다 — 같은 옵션의 결제 창을 겹쳐 띄우지 않는다.
            bool helpBarCoversPay = ov.HelpHelperTurn && ov.HelpOptions != null && ov.HelpOptions.Count > 0
                && prompt != null && J.Str(prompt, "t") == "pay";
            if (prompt != null && J.HasNumber(prompt, "boostId"))
            {
                // PC 멀티(호스트 로컬·게스트)는 엔진 sfx 를 받지 않으므로, 부스트 창이 뜰 때 직접 조우 카드 소리를 낸다(2026-12-29).
                int boostRevealId = J.Int(prompt, "boostId", -1);
                if (boostRevealId != _guestBoostRevealId)
                {
                    _guestBoostRevealId = boostRevealId;
                    Audio.Play(SoundKind.Reveal);
                }
                _guestOverlay.Children.Add(BuildGuestBoostAckWindow(prompt));
            }
            else if (prompt != null && promptIsBreak)
            {
                _guestOverlay.Children.Add(BuildGuestBreakTimerWindow(prompt));
            }
            else if (prompt != null && !helpBarCoversPay)
            {
                if (J.Str(prompt, "t") == "pay") _guestOverlay.Children.Add(BuildGuestPayWindow(prompt, ov));
                else _guestOverlay.Children.Add(BuildGuestPromptWindow(prompt));
            }
            else if (prompt == null)
            {
                _guestPayPromptId = -1;
                _guestBoostRevealId = -1;
                _guestPaySel.Clear();
            }

            // 대납 지원자 바 (helperTurn) — 기존 PC 자원 결제 흐름과 같은 [지원]/[반환]
            if (ov.HelpHelperTurn)
            {
                _guestOverlay.Children.Add(BuildGuestHelpBar(ov));
            }

            // 판 종료 · 재대결
            if (ov.OverMulti)
            {
                _guestOverlay.Children.Add(BuildGuestGameOverPanel(snap, ov));
            }
            else if (ov.BreakActive)
            {
                var bb = Theme.Pill("쉬는 시간 " + MultiMmss(_multiState.BreakSeconds()), Theme.Gold, 13);
                bb.HorizontalAlignment = HorizontalAlignment.Center;
                bb.VerticalAlignment = VerticalAlignment.Top;
                bb.Margin = new Thickness(0, 60, 0, 0);
                bb.IsHitTestVisible = false;
                _guestBreakBadgeText = bb.Child as TextBlock;
                _guestOverlay.Children.Add(bb);
            }
        }

        private void ToggleGuestLog()
        {
            _guestLogOpen = !_guestLogOpen;
            SetButtonText(_btnTopLog, _guestLogOpen ? "로그 닫기" : "전투 로그");
            if (_guestLogOpen)
            {
                if (_multiState != null && _multiState.Snapshot != null) RefreshGuestLogPanel(_multiState.Snapshot);
                if (_logPanel != null) _logPanel.Visibility = Visibility.Visible;
                if (_logScroll != null) _logScroll.ScrollToEnd();
            }
            else if (_logPanel != null)
            {
                _logPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void RefreshGuestLogPanel(JsonObject snap)
        {
            if (_logPanel == null || _logText == null) return;
            if (!_guestLogOpen) { _logPanel.Visibility = Visibility.Collapsed; return; }
            _logPanel.Visibility = Visibility.Visible;
            JsonArray log = snap != null ? J.Arr(snap, "log") : null;
            var lines = new List<string>();
            if (log != null)
            {
                int from = Math.Max(0, log.Count - 80);
                for (int i = from; i < log.Count; i++)
                {
                    JsonNode node = log[i];
                    string s = "";
                    if (node is JsonValue v) { try { s = v.GetValue<string>() ?? ""; } catch { s = ""; } }
                    else if (node is JsonObject jo) s = J.Str(jo, "t");
                    if (string.IsNullOrEmpty(s)) continue;
                    lines.Add(RichText.Plain(s));
                }
            }
            _logText.Inlines.Clear();
            _logLineInlines.Clear();
            _logSynced = 0;
            _logTail = null;
            _logText.Inlines.Add(new System.Windows.Documents.Run(string.Join("\n", lines)));
            if (_logScroll != null) _logScroll.ScrollToEnd();
        }

        private UIElement GuestModalShell(StackPanel content, Brush border, double maxWidth = 620)
        {
            var dim = new Grid { Background = Theme.Alpha(Colors.Black, 0.66) };
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.PanelBg, 0.99), BorderBrush = border, BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(16), Padding = new Thickness(24, 18, 24, 18),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = maxWidth, Effect = Theme.Glow(border, 24, 0.35), Child = content,
            };
            dim.Children.Add(panel);
            return dim;
        }

        /// <summary>부스트·공개 확인 창 — [확인]을 눌러야 엔진이 다음으로 진행한다(M-13).</summary>
        private UIElement BuildGuestBoostAckWindow(JsonObject m)
        {
            int boostId = J.Int(m, "boostId", -1);
            string caption = J.Str(m, "caption");
            JsonObject card = J.Obj(m, "card");
            var sp = new StackPanel { Width = 420 };
            var t = Theme.Txt(string.IsNullOrEmpty(caption) ? "확인" : caption, 20, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            if (card != null)
            {
                Card bc = BoardView.StandaloneCard(card, "boost");
                if (bc != null)
                {
                    var cv = new CardView(bc, 150, false, true, CardCrop.Hand)
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 12, 0, 0)
                    };
                    AttachHover(cv);
                    sp.Children.Add(cv);
                }
                string name = J.Str(card, "name");
                if (!string.IsNullOrEmpty(name))
                {
                    var nm = Theme.Txt(name, 15, Theme.Text, true);
                    nm.HorizontalAlignment = HorizontalAlignment.Center;
                    nm.Margin = new Thickness(0, 8, 0, 0);
                    sp.Children.Add(nm);
                }
            }
            Border ok = Theme.BigButton("확인", () =>
            {
                if (_multiState != null) _multiState.SendGuestCmd("boostAck", new JsonObject { ["id"] = boostId });
                RefreshGuestOverlaysOnly();
            }, Theme.Gold, 15);
            ok.MinWidth = 140;
            ok.HorizontalAlignment = HorizontalAlignment.Center;
            ok.Margin = new Thickness(0, 14, 0, 0);
            sp.Children.Add(ok);
            return GuestModalShell(sp, Theme.Gold);
        }

        private UIElement BuildGuestPromptWindow(JsonObject m)
        {
            int id = J.Int(m, "id", -1);
            string title = J.Str(m, "title");
            string message = J.Str(m, "message");
            bool cancelable = J.Bool(m, "cancelable");
            var sp = new StackPanel { Width = 460 };
            var t = Theme.Txt(string.IsNullOrEmpty(title) ? "선택" : title, 20, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            if (!string.IsNullOrEmpty(message))
            {
                var msg = Theme.Txt(message, 13.5, Theme.Text);
                msg.HorizontalAlignment = HorizontalAlignment.Center;
                msg.Margin = new Thickness(0, 8, 0, 0);
                sp.Children.Add(msg);
            }
            JsonArray opts = J.Arr(m, "options");
            var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
            if (opts != null)
            {
                for (int i = 0; i < opts.Count; i++)
                {
                    JsonObject o = opts[i] as JsonObject;
                    if (o == null) continue;
                    int idx = J.Int(o, "i", i);
                    bool enabled = J.Bool(o, "enabled", true);
                    string label = J.Str(o, "label");
                    if (string.IsNullOrEmpty(label)) label = J.Str(o, "name");
                    Border b = Theme.BigButton(label, () =>
                    {
                        if (_multiState == null) return;
                        _multiState.SendGuestCmd("answer", new JsonObject { ["id"] = id, ["index"] = idx });
                    }, Theme.Gold, 15);
                    b.MinWidth = 130;
                    b.Margin = new Thickness(0, 0, 8, 8);
                    Theme.Enable(b, enabled);
                    wrap.Children.Add(b);
                }
            }
            sp.Children.Add(wrap);
            if (cancelable)
            {
                Border c = Theme.Button("취소", () =>
                {
                    if (_multiState != null) _multiState.SendGuestCmd("cancel", new JsonObject { ["id"] = id });
                }, Theme.Line, 13);
                c.HorizontalAlignment = HorizontalAlignment.Center;
                c.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(c);
            }
            return GuestModalShell(sp, Theme.Gold);
        }

        private UIElement BuildGuestBreakTimerWindow(JsonObject m)
        {
            int id = J.Int(m, "id", -1);
            string title = J.Str(m, "title");
            string message = J.Str(m, "message");
            bool cancelable = J.Bool(m, "cancelable");
            var sp = new StackPanel { Width = 520 };
            var t = Theme.Txt(string.IsNullOrEmpty(title) ? "쉬는 시간" : title, 20, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);

            // 44046 '쉬는 시간' 카드 이미지 + 경과 타이머
            var cardRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
            BitmapSource bmp = null;
            try { bmp = CardView.LoadImage("44046"); } catch { bmp = null; }
            var cardBox = new Border { Width = 120, Height = 168, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(2), BorderBrush = Theme.Gold, Background = Theme.PanelBg2, ClipToBounds = true };
            if (bmp != null)
            {
                var img = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                cardBox.Child = img;
            }
            else cardBox.Child = Theme.Txt("쉬는 시간", 13, Theme.Text, true);
            cardRow.Children.Add(cardBox);

            var timerCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            _guestBreakTimerText = Theme.Num(MultiMmss(_multiState.BreakSeconds()), 40, Theme.Gold, true);
            timerCol.Children.Add(_guestBreakTimerText);
            if (!string.IsNullOrEmpty(message))
            {
                var msg = Theme.Txt(message, 13, Theme.Text);
                msg.Margin = new Thickness(0, 4, 0, 0);
                msg.MaxWidth = 300;
                timerCol.Children.Add(msg);
            }
            cardRow.Children.Add(timerCol);
            sp.Children.Add(cardRow);

            JsonArray opts = J.Arr(m, "options");
            var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
            if (opts != null)
            {
                for (int i = 0; i < opts.Count; i++)
                {
                    JsonObject o = opts[i] as JsonObject;
                    if (o == null) continue;
                    int idx = J.Int(o, "i", i);
                    bool enabled = J.Bool(o, "enabled", true);
                    string label = J.Str(o, "label");
                    Border b = Theme.BigButton(label, () =>
                    {
                        if (_multiState != null) _multiState.SendGuestCmd("answer", new JsonObject { ["id"] = id, ["index"] = idx });
                    }, Theme.Gold, 15);
                    b.MinWidth = 140;
                    b.Margin = new Thickness(0, 0, 8, 0);
                    Theme.Enable(b, enabled);
                    wrap.Children.Add(b);
                }
            }
            sp.Children.Add(wrap);
            if (cancelable)
            {
                Border c = Theme.Button("취소", () =>
                {
                    if (_multiState != null) _multiState.SendGuestCmd("cancel", new JsonObject { ["id"] = id });
                }, Theme.Line, 13);
                c.HorizontalAlignment = HorizontalAlignment.Center;
                c.Margin = new Thickness(0, 10, 0, 0);
                sp.Children.Add(c);
            }
            return GuestModalShell(sp, Theme.Gold);
        }

        private UIElement BuildGuestPayWindow(JsonObject m, MultiOverlay ov)
        {
            int id = J.Int(m, "id", -1);
            if (_guestPayPromptId != id) { _guestPayPromptId = id; _guestPaySel.Clear(); }
            string title = J.Str(m, "title");
            if (string.IsNullOrEmpty(title)) title = J.Str(m, "cardKo");
            int cost = J.Int(m, "cost");
            bool cancelable = J.Bool(m, "cancelable");
            var sp = new StackPanel { Width = 520 };
            var t = Theme.Txt(string.IsNullOrEmpty(title) ? "결제" : title, 20, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var sub = Theme.Txt("비용 " + cost, 13, Theme.Dim, true);
            sub.HorizontalAlignment = HorizontalAlignment.Center;
            sub.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(sub);

            JsonArray opts = J.Arr(m, "options");
            int have = 0;
            var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
            if (opts != null)
            {
                for (int i = 0; i < opts.Count; i++)
                {
                    JsonObject o = opts[i] as JsonObject;
                    if (o == null) continue;
                    int idx = J.Int(o, "i", i);
                    int val = J.Int(o, "value");
                    string label = J.Str(o, "name") + "  " + J.Str(o, "type") + " " + val;
                    bool sel = _guestPaySel.Contains(idx);
                    Border b = Theme.Button(label, () =>
                    {
                        if (_guestPaySel.Contains(idx)) _guestPaySel.Remove(idx); else _guestPaySel.Add(idx);
                        RefreshGuestOverlaysOnly();
                    }, sel ? Theme.Gold : Theme.Line, 13);
                    b.Margin = new Thickness(0, 0, 6, 6);
                    if (sel) { b.Background = Theme.Alpha(Theme.Gold, 0.20); have += val; }
                    wrap.Children.Add(b);
                }
            }
            sp.Children.Add(wrap);

            var cnt = Theme.Num(have + " / " + cost, 20, have >= cost ? Theme.Gold : Theme.Text, true);
            cnt.HorizontalAlignment = HorizontalAlignment.Center;
            cnt.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(cnt);

            var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
            Border pay = Theme.BigButton("지불하기", () =>
            {
                var arr = new JsonArray();
                foreach (int i in _guestPaySel.OrderBy(x => x)) arr.Add(i);
                if (_multiState != null) _multiState.SendGuestCmd("pay", new JsonObject { ["id"] = id, ["indexes"] = arr });
                _guestPaySel.Clear();
            }, Theme.Gold, 15);
            pay.MinWidth = 130;
            Theme.Enable(pay, have >= cost && cost > 0);
            acts.Children.Add(pay);
            if (cancelable)
            {
                Border c = Theme.BigButton("취소", () =>
                {
                    if (_multiState != null) _multiState.SendGuestCmd("cancel", new JsonObject { ["id"] = id });
                }, Theme.Line, 15);
                c.MinWidth = 100;
                c.Margin = new Thickness(8, 0, 0, 0);
                acts.Children.Add(c);
            }
            // 대납 요청 자리 — 요청자 결제 창의 [요청하기]
            if (ov.HelpCanRequest && !ov.HelpLocked)
            {
                Border help = Theme.BigButton("요청하기", () =>
                {
                    if (_multiState != null) _multiState.RequestHelp();
                }, Theme.Justice, 15);
                help.MinWidth = 120;
                help.Margin = new Thickness(8, 0, 0, 0);
                acts.Children.Add(help);
            }
            else if (ov.HelpLocked)
            {
                var wait = Theme.Txt("지원 대기 중…", 13, Theme.Dim, true);
                wait.VerticalAlignment = VerticalAlignment.Center;
                wait.Margin = new Thickness(10, 0, 0, 0);
                acts.Children.Add(wait);
            }
            sp.Children.Add(acts);
            return GuestModalShell(sp, Theme.Justice);
        }

        private UIElement BuildGuestHelpBar(MultiOverlay ov)
        {
            // 카드 이름 버튼 WrapPanel 은 없다 — 손패·보드 카드를 직접 클릭해 고르고(다시 클릭하면 취소), 바에는 제목 + have/need + [지원]/[반환] 만 둔다.
            var bar = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.96), BorderBrush = Theme.Justice, BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 12),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 62, 0, 0), Effect = Theme.Glow(Theme.Justice, 24, 0.35),
            };
            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var t = Theme.Txt(string.IsNullOrEmpty(ov.HelpTitle) ? "대납 지원" : ov.HelpTitle, 16, Theme.Gold, true);
            t.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(t);
            var cnt = Theme.Num(_multiState.HelpHave() + " / " + ov.HelpNeed, 20, Theme.Gold, true);
            cnt.Margin = new Thickness(14, 0, 0, 0);
            head.Children.Add(cnt);
            sp.Children.Add(head);

            var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
            Border ok = Theme.BigButton("지원", () =>
            {
                if (_multiState != null) _multiState.SendHelpResult(false);
            }, Theme.Gold, 15);
            ok.MinWidth = 120;
            acts.Children.Add(ok);
            Border back = Theme.BigButton("반환", () =>
            {
                if (_multiState != null) _multiState.SendHelpResult(true);
            }, Theme.Line, 15);
            back.MinWidth = 100;
            back.Margin = new Thickness(8, 0, 0, 0);
            acts.Children.Add(back);
            sp.Children.Add(acts);
            bar.Child = sp;
            return bar;
        }

        private UIElement BuildGuestGameOverPanel(JsonObject snap, MultiOverlay ov)
        {
            bool win = J.Bool(snap, "win");
            var sp = new StackPanel { Width = 420 };
            var t = Theme.Txt(win ? "승리" : "패배", 36, win ? Theme.Gold : Theme.Red, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            string reason = J.Str(snap, "endReason");
            if (!string.IsNullOrEmpty(reason))
            {
                var r = Theme.Txt(reason, 13, Theme.Dim);
                r.HorizontalAlignment = HorizontalAlignment.Center;
                r.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(r);
            }
            // 기존 승리창 그대로, 멀티 종료 버튼은 [시나리오 선택] / [나가기] 둘뿐.
            var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
            Border scenario = Theme.BigButton("시나리오 선택", () =>
            {
                if (_multiState != null) _multiState.UiSelectScenario();
            }, Theme.Gold, 15);
            scenario.MinWidth = 160;
            acts.Children.Add(scenario);
            Border leave = Theme.BigButton("나가기", () =>
            {
                if (_multiState != null) _multiState.UiLeaveRoomToTitle();
            }, Theme.Line, 15);
            leave.MinWidth = 130;
            leave.Margin = new Thickness(8, 0, 0, 0);
            acts.Children.Add(leave);
            sp.Children.Add(acts);
            return GuestModalShell(sp, win ? Theme.Gold : Theme.Red, 480);
        }

        private UIElement BuildGuestLeaveConfirm()
        {
            var sp = new StackPanel { Width = 380 };
            var t = Theme.Txt("방 나가기", 20, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var msg = Theme.Txt("방을 나가면 게스트 자리가 비워집니다.", 13, Theme.Text);
            msg.HorizontalAlignment = HorizontalAlignment.Center;
            msg.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(msg);
            var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
            Border ok = Theme.BigButton("나가기", () =>
            {
                _guestLeaveConfirm = false;
                if (_multiState != null) _multiState.UiLeaveRoom();
            }, Theme.Red, 15);
            ok.MinWidth = 120;
            acts.Children.Add(ok);
            Border cancel = Theme.BigButton("취소", () =>
            {
                _guestLeaveConfirm = false;
                RenderGuestBoard();
            }, Theme.Line, 15);
            cancel.MinWidth = 110;
            cancel.Margin = new Thickness(8, 0, 0, 0);
            acts.Children.Add(cancel);
            sp.Children.Add(acts);
            return GuestModalShell(sp, Theme.Gold, 420);
        }

        private void OnGuestBoardTick()
        {
            if (_multiState == null) return;
            MultiOverlay ov = _multiState.Overlay;
            if (ov == null) return;
            if (ov.BreakActive)
            {
                string mm = MultiMmss(_multiState.BreakSeconds());
                if (_guestBreakBadgeText != null) _guestBreakBadgeText.Text = "쉬는 시간 " + mm;
                if (_guestBreakTimerText != null) _guestBreakTimerText.Text = mm;
            }
        }
    }
}
