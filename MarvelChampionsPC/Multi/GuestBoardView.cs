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
    /// 멀티모드 PC WPF 게스트(M-2) — 호스트 state(GuestNet 스냅샷) JSON 을 PC 보드 모양으로 그리는 읽기 전용 보드 화면.
    ///  · 내 매트: 호스트 스냅샷의 top-level(hero·hand·allies·upgrades·supports·events·deckCount·discardCount).
    ///  · ◀/▶ 상대 매트 전환: opponent 블록(+캉 시간대 분리 시 상대 시간대)을 같은 자리에 읽기 전용으로 그린다.
    ///    전환 자체는 어떤 action 도 보내지 않는다. 상대 손패는 장수만(뒷면) — 관전(spectating)이면 공개.
    ///  · 카드 상세 hover/peek 허용(모든 카드 타일 — 상대 매트 포함).
    ///  · 행동은 기존 명령 이름 그대로 릴레이 action 으로 보낸다(play · activate · attackTarget · thwartTarget · flip · heroAbility · recover · endTurn · answer · pay · cancel).
    ///  · 기존 PC 토큰(Theme·CardView.LoadImage·LoadBackImage)만 쓴다 — 새 디자인 언어 없음.
    /// </summary>
    public sealed partial class MainWindow
    {
        private Grid _guestBoardLayer;
        private Grid _guestRoot;
        private Grid _guestOverlay;
        private Border _guestPeek;
        private TextBlock _guestBreakBadgeText;
        private TextBlock _guestBreakTimerText;
        private readonly HashSet<int> _guestPaySel = new HashSet<int>();
        private int _guestPayPromptId = -1;
        private readonly HashSet<string> _guestMulliganSel = new HashSet<string>();
        private bool _guestLogOpen;
        private bool _guestLeaveConfirm;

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
            _guestBoardLayer = new Grid { Background = Theme.Bg };
            Panel.SetZIndex(_guestBoardLayer, 60);
            _guestRoot = new Grid();
            _guestOverlay = new Grid { Background = null };
            _guestBoardLayer.Children.Add(_guestRoot);
            _guestBoardLayer.Children.Add(_guestOverlay);
            _overlay.Children.Add(_guestBoardLayer);
            _guestBreakBadgeText = null;
            _guestBreakTimerText = null;
            _guestPeek = null;
            _guestLogOpen = false;
            _guestLeaveConfirm = false;
            _guestPaySel.Clear();
            _guestPayPromptId = -1;
        }

        private void RemoveGuestBoardScreen()
        {
            if (_guestBoardLayer != null)
            {
                try { _overlay.Children.Remove(_guestBoardLayer); } catch { }
                _guestBoardLayer = null;
            }
            _guestRoot = null;
            _guestOverlay = null;
            _guestPeek = null;
            _guestBreakBadgeText = null;
            _guestBreakTimerText = null;
            _guestLogOpen = false;
            _guestLeaveConfirm = false;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  보드 본문
        // ══════════════════════════════════════════════════════════════════════

        private void RenderGuestBoard()
        {
            if (_multiState == null || _multiState.Snapshot == null) return;
            EnsureGuestBoardLayers();
            JsonObject snap = _multiState.Snapshot;
            MultiOverlay ov = _multiState.Overlay ?? new MultiOverlay();
            _guestRoot.Children.Clear();
            _guestOverlay.Children.Clear();
            _guestPeek = null;
            _guestBreakBadgeText = null;
            _guestBreakTimerText = null;

            var root = new Grid { Margin = new Thickness(10, 6, 10, 4) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(178) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });

            UIElement top = BuildGuestTopBar(snap, ov);
            Grid.SetRow(top, 0);
            root.Children.Add(top);

            var body = new Grid { Margin = new Thickness(0, 8, 0, 4) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(288) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            UIElement heroPanel = BuildGuestHeroPanel(snap, ov);
            Grid.SetColumn(heroPanel, 0);
            body.Children.Add(heroPanel);
            UIElement boardPanel = BuildGuestBoardPanel(snap, ov);
            Grid.SetColumn(boardPanel, 1);
            body.Children.Add(boardPanel);
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            UIElement handRow = BuildGuestHandRow(snap, ov);
            Grid.SetRow(handRow, 2);
            root.Children.Add(handRow);

            UIElement status = BuildGuestStatusBar(snap, ov);
            Grid.SetRow(status, 3);
            root.Children.Add(status);

            _guestRoot.Children.Add(root);
            RenderGuestOverlays(snap, ov);
        }

        private static string GuestPhaseLabel(string phase)
        {
            if (phase == "Player") return "플레이어 단계";
            if (phase == "Villain") return "빌런 단계";
            return phase;
        }

        private UIElement BuildGuestTopBar(JsonObject snap, MultiOverlay ov)
        {
            var bar = new Border
            {
                Background = Theme.PanelBg, BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 0, 14, 0),
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(Theme.Num("라운드 " + J.Int(snap, "round", 1), 17, Theme.Text, true));
            var ph = Theme.Txt(GuestPhaseLabel(J.Str(snap, "phase")), 15, Theme.Green, true);
            ph.Margin = new Thickness(14, 0, 0, 0);
            left.Children.Add(ph);
            string turnTxt = "P" + (J.Int(snap, "activePlayer") + 1) + " 턴";
            if (ov.ViewingOpp) turnTxt += "  ·  보는 중: P" + (ov.ViewedSeat + 1);
            var tt = Theme.Txt(turnTxt, 13, Theme.Dim, true);
            tt.Margin = new Thickness(14, 0, 0, 0);
            left.Children.Add(tt);
            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (ov.BreakActive)
            {
                Border bb = Theme.Pill("쉬는 시간 " + MultiMmss(_multiState.BreakSeconds()), Theme.Gold, 13);
                bb.Margin = new Thickness(0, 0, 8, 0);
                _guestBreakBadgeText = bb.Child as TextBlock;
                right.Children.Add(bb);
            }
            else if (!string.IsNullOrEmpty(ov.NetBadge))
            {
                Border bp = Theme.Pill(ov.NetBadge, Theme.Gold, 13);
                bp.Margin = new Thickness(0, 0, 8, 0);
                right.Children.Add(bp);
            }
            Border logBtn = Theme.Button(_guestLogOpen ? "로그 닫기" : "로그", () =>
            {
                _guestLogOpen = !_guestLogOpen;
                RenderGuestBoard();
            }, Theme.Blue, 13);
            logBtn.Margin = new Thickness(0, 0, 4, 0);
            right.Children.Add(logBtn);
            Border leaveBtn = Theme.Button("방 나가기", () =>
            {
                _guestLeaveConfirm = true;
                RefreshGuestOverlays();
            }, Theme.Line, 13);
            leaveBtn.Margin = new Thickness(0);
            right.Children.Add(leaveBtn);
            Grid.SetColumn(right, 2);
            g.Children.Add(right);

            bar.Child = g;
            return bar;
        }

        // ────────────────────────────────────────── 왼쪽: 히어로 패널

        private UIElement BuildGuestHeroPanel(JsonObject snap, MultiOverlay ov)
        {
            bool opp = ov.ViewingOpp;
            bool spectating = J.Obj(snap, "viewer") != null && J.Bool(J.Obj(snap, "viewer"), "spectating");
            JsonObject op = J.Obj(snap, "opponent");
            JsonObject hero = opp && op != null ? (J.Obj(op, "hero") ?? J.Obj(snap, "hero")) : J.Obj(snap, "hero");
            JsonObject stats = opp && op != null ? J.Obj(op, "heroStats") : J.Obj(snap, "heroStats");
            int hp = hero != null ? J.Int(hero, "hp") : 0;
            int maxHp = hero != null ? J.Int(hero, "maxHp") : 0;
            if (opp && op != null) { hp = J.Int(op, "hp"); maxHp = J.Int(op, "maxHp"); }
            bool exhausted = opp && op != null ? J.Bool(op, "heroExhausted") : J.Bool(snap, "heroExhausted");
            bool heroForm = hero != null && J.Bool(hero, "heroForm", true);
            if (!opp) heroForm = J.Bool(snap, "heroForm", true);
            string heroName = hero != null ? J.Str(hero, "name") : "";
            string alterName = opp && op != null ? J.Str(op, "alterKo") : J.Str(snap, "alterName");
            int seatIdx = opp ? ov.OpponentSeat : ov.ViewerIndex;
            bool myTurn = J.Bool(snap, "myTurn") && !ov.OverMulti;

            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Theme.Num("P" + (seatIdx + 1) + " 매트", 16, opp ? Theme.Blue : Theme.Gold, true));
            Border tag = Theme.Pill(opp ? "읽기 전용" : (spectating ? "관전" : "내 매트"), opp ? Theme.Dim : Theme.Green, 11);
            tag.Margin = new Thickness(8, 0, 0, 0);
            head.Children.Add(tag);
            sp.Children.Add(head);

            if (hero != null)
            {
                UIElement heroTile = BuildGuestCardTile(hero, 160, false, null);
                if (heroTile is FrameworkElement fe) { fe.HorizontalAlignment = HorizontalAlignment.Center; fe.Margin = new Thickness(0, 8, 0, 0); }
                sp.Children.Add(heroTile);
            }
            if (!string.IsNullOrEmpty(heroName))
            {
                var nm = Theme.Txt(heroName + (string.IsNullOrEmpty(alterName) ? "" : "  ·  " + alterName), 14, Theme.Text, true);
                nm.HorizontalAlignment = HorizontalAlignment.Center;
                nm.Margin = new Thickness(0, 8, 0, 0);
                sp.Children.Add(nm);
            }
            var hpBar = Theme.Bar(236, 20, maxHp > 0 ? (double)hp / maxHp : 0, Theme.HealthBar, hp + " | " + maxHp, Brushes.White);
            hpBar.HorizontalAlignment = HorizontalAlignment.Center;
            hpBar.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(hpBar);

            if (stats != null)
            {
                var st = Theme.Txt("THW " + J.Int(stats, "thw") + "  ·  ATK " + J.Int(stats, "atk") + "  ·  DEF " + J.Int(stats, "def")
                                   + "  ·  REC " + J.Int(stats, "rec") + "  ·  HAND " + J.Int(stats, "hand"), 12.5, Theme.Dim, true);
                st.HorizontalAlignment = HorizontalAlignment.Center;
                st.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(st);
            }
            var formTxt = Theme.Txt((heroForm ? "히어로" : "일터에고") + (exhausted ? "  ·  소진" : "  ·  준비"), 12.5, exhausted ? Theme.Dim : Theme.Green, true);
            formTxt.HorizontalAlignment = HorizontalAlignment.Center;
            formTxt.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(formTxt);

            if (!opp && myTurn && !spectating)
            {
                var btnRow = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
                btnRow.Children.Add(GuestCmdButton("형태 전환", "flip", Theme.Blue));
                btnRow.Children.Add(GuestCmdButton("영능", "heroAbility", Theme.Gold));
                btnRow.Children.Add(GuestCmdButton("회복", "recover", Theme.Green));
                btnRow.Children.Add(GuestCmdButton("턴 종료", "endTurn", Theme.Gold));
                sp.Children.Add(btnRow);
            }
            else if (opp)
            {
                var note = Theme.Txt("상대 매트 — 조작 없음 (카드 상세만 볼 수 있음)", 11.5, Theme.Dim);
                note.HorizontalAlignment = HorizontalAlignment.Center;
                note.Margin = new Thickness(0, 10, 0, 0);
                sp.Children.Add(note);
            }

            return MenuChrome.Panel(sp, new Thickness(0, 0, 8, 0), new Thickness(16, 14, 16, 12));
        }

        private Border GuestCmdButton(string label, string cmd, Brush accent)
        {
            Border b = Theme.Button(label, () =>
            {
                if (_multiState == null) return;
                _multiState.SendGuestCmd(cmd);
            }, accent, 13);
            b.Margin = new Thickness(0, 0, 6, 6);
            return b;
        }

        // ────────────────────────────────────────── 오른쪽: 보드 패널 (빌런 · 음모 · 하수인 · 플레이 영역)

        private UIElement BuildGuestBoardPanel(JsonObject snap, MultiOverlay ov)
        {
            bool opp = ov.ViewingOpp;
            bool spectating = J.Obj(snap, "viewer") != null && J.Bool(J.Obj(snap, "viewer"), "spectating");
            bool myTurn = J.Bool(snap, "myTurn") && !ov.OverMulti && !opp && !spectating;
            JsonObject op = J.Obj(snap, "opponent");
            JsonObject kang = J.Obj(snap, "kang");
            JsonObject kangZone = null;
            if (opp && kang != null && J.Bool(kang, "split"))
            {
                JsonArray zones = J.Arr(kang, "zones");
                int oz = J.Int(kang, "opponentZone", -1);
                if (zones != null && oz >= 0 && oz < zones.Count) kangZone = zones[oz] as JsonObject;
            }

            JsonObject villain = opp && kangZone != null ? J.Obj(kangZone, "villain") : J.Obj(snap, "villain");
            JsonObject mainScheme = opp && kangZone != null ? J.Obj(kangZone, "scheme") : J.Obj(snap, "mainScheme");
            int mainThreat = opp && kangZone != null ? J.Int(kangZone, "threat") : J.Int(snap, "mainThreat");
            int mainMax = opp && kangZone != null ? J.Int(kangZone, "threatMax") : J.Int(snap, "mainMax");

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            var sp = new StackPanel();

            // 빌런 + 메인 음모
            var topRow = new StackPanel { Orientation = Orientation.Horizontal };
            if (villain != null)
            {
                var vCol = new StackPanel { Margin = new Thickness(0, 0, 18, 0) };
                var vEven = Theme.Txt("빌런", 12, Theme.Dim, true);
                vCol.Children.Add(vEven);
                string vUid = J.Str(villain, "uid");
                Action vClick = myTurn ? (Action)(() => _multiState.SendGuestCmd("attackTarget", GuestUidArg(vUid))) : null;
                vCol.Children.Add(BuildGuestCardTile(villain, 112, myTurn, vClick));
                int vhp = J.Int(villain, "hp"), vmax = J.Int(villain, "maxHp");
                vCol.Children.Add(Theme.Bar(112, 16, vmax > 0 ? (double)vhp / vmax : 0, Theme.HealthBar, vhp + " | " + vmax, Brushes.White));
                topRow.Children.Add(vCol);
            }
            if (mainScheme != null)
            {
                var mCol = new StackPanel { Margin = new Thickness(0, 0, 18, 0) };
                mCol.Children.Add(Theme.Txt("메인 음모", 12, Theme.Dim, true));
                string mUid = J.Str(mainScheme, "uid");
                Action mClick = myTurn ? (Action)(() => _multiState.SendGuestCmd("thwartTarget", GuestUidArg(mUid))) : null;
                mCol.Children.Add(BuildGuestCardTile(mainScheme, 112, myTurn, mClick));
                mCol.Children.Add(Theme.Bar(112, 16, mainMax > 0 ? (double)mainThreat / mainMax : 0, Theme.ThreatBar, mainThreat + " / " + mainMax, Brushes.White));
                topRow.Children.Add(mCol);
            }

            // 부가 음모 · 하수인
            var sideWrap = new WrapPanel { Margin = new Thickness(12, 0, 0, 0), Width = 420 };
            AddGuestCardList(sideWrap, J.Arr(snap, "sideSchemes"), 92, myTurn, "thwartTarget");
            AddGuestCardList(sideWrap, J.Arr(snap, "minions"), 96, myTurn, "attackTarget");
            AddGuestCardList(sideWrap, J.Arr(snap, "missionMinions"), 84, myTurn, "attackTarget");
            AddGuestCardList(sideWrap, J.Arr(snap, "missionAllies"), 84, myTurn, "activate");
            topRow.Children.Add(sideWrap);
            sp.Children.Add(topRow);

            // 환경 · 특수 카드
            var envWrap = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            AddGuestCardList(envWrap, J.Arr(snap, "environments"), 76, false, null);
            AddGuestCardList(envWrap, J.Arr(snap, "specialCards"), 76, false, null);
            if (envWrap.Children.Count > 0) sp.Children.Add(envWrap);

            // 플레이 영역 (내 매트 또는 상대 공개 매트)
            JsonObject mat = opp && op != null ? op : snap;
            var playHead = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 4) };
            playHead.Children.Add(Theme.Txt(opp ? "P" + (ov.OpponentSeat + 1) + " 플레이 영역" : "플레이 영역", 14, Theme.Dim, true));
            int deckCount = J.Int(mat, "deckCount"), discardCount = J.Int(mat, "discardCount");
            var counts = Theme.Txt("덱 " + deckCount + "  ·  버림 " + discardCount, 12.5, Theme.Dim, true);
            counts.Margin = new Thickness(12, 0, 0, 0);
            playHead.Children.Add(counts);
            sp.Children.Add(playHead);

            var playWrap = new WrapPanel();
            AddGuestCardList(playWrap, J.Arr(mat, "allies"), 82, myTurn, "activate");
            AddGuestCardList(playWrap, J.Arr(mat, "upgrades"), 72, myTurn, "activate");
            AddGuestCardList(playWrap, J.Arr(mat, "supports"), 72, myTurn, "activate");
            AddGuestCardList(playWrap, J.Arr(mat, "events"), 66, false, null);
            if (playWrap.Children.Count == 0)
                playWrap.Children.Add(Theme.Txt("—", 13, Theme.Dim));
            sp.Children.Add(playWrap);

            scroll.Content = sp;
            return MenuChrome.Panel(scroll, new Thickness(0), new Thickness(16, 14, 16, 10));
        }

        private static JsonObject GuestUidArg(string uid)
        {
            return new JsonObject { ["uid"] = uid ?? "" };
        }

        // ── 대납 지원자 차례(2026-12-28) — 지원 바의 카드 이름 버튼을 없앴다.
        //    PC 자원 결제와 같게 손패·보드 카드를 직접 클릭하면 선택, 다시 클릭하면 취소한다.
        private bool GuestHelpTurn()
        {
            return _multiState != null && _multiState.Overlay != null && _multiState.Overlay.HelpHelperTurn;
        }

        private MultiHelpOption GuestHelpOptionOf(string uid)
        {
            if (!GuestHelpTurn() || string.IsNullOrEmpty(uid)) return null;
            foreach (MultiHelpOption e in _multiState.HelpEntries())
            {
                if (e != null && e.Uid == uid && e.Value > 0) return e;
            }
            return null;
        }

        private void AddGuestCardList(WrapPanel host, JsonArray arr, double width, bool interactive, string cmd)
        {
            if (arr == null) return;
            bool helpTurn = GuestHelpTurn();
            foreach (JsonNode n in arr)
            {
                JsonObject card = n as JsonObject;
                if (card == null) continue;
                string uid = J.Str(card, "uid");
                bool helpCard = GuestHelpOptionOf(uid) != null;
                bool activatable = (interactive && !helpTurn && J.Bool(card, "activatable", true)) || helpCard;
                Action click;
                if (helpCard) click = () => { if (_multiState != null) _multiState.ToggleHelpByUid(uid); };
                else if (helpTurn) click = null;   // 지원자 차례에는 다른 카드 행동을 막는다
                else click = (interactive && cmd != null) ? (Action)(() => { if (_multiState != null) _multiState.SendGuestCmd(cmd, GuestUidArg(uid)); }) : null;
                UIElement tile = BuildGuestCardTile(card, width, activatable, click);
                if (tile is FrameworkElement fe) fe.Margin = new Thickness(0, 0, 6, 6);
                host.Children.Add(tile);
            }
        }

        // ────────────────────────────────────────── 손패 + ◀ ▶ (상대 매트 전환 · 읽기 전용)

        private UIElement BuildGuestHandRow(JsonObject snap, MultiOverlay ov)
        {
            bool opp = ov.ViewingOpp;
            bool spectating = J.Obj(snap, "viewer") != null && J.Bool(J.Obj(snap, "viewer"), "spectating");
            bool myTurn = J.Bool(snap, "myTurn") && !ov.OverMulti && !opp && !spectating;

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border prev = GuestMatArrow("◀", -1);
            prev.VerticalAlignment = VerticalAlignment.Center;
            prev.Margin = new Thickness(2, 0, 8, 0);
            Theme.Enable(prev, ov.CanViewOpp);
            if (ov.CanViewOpp) prev.Background = Theme.Alpha(Theme.Gold, 0.18);
            Grid.SetColumn(prev, 0);
            row.Children.Add(prev);

            Border panel = Theme.Panel(BuildGuestHandContent(snap, ov, myTurn, spectating), Theme.Line, 10);
            Grid.SetColumn(panel, 1);
            row.Children.Add(panel);

            Border next = GuestMatArrow("▶", +1);
            next.VerticalAlignment = VerticalAlignment.Center;
            next.Margin = new Thickness(8, 0, 2, 0);
            Theme.Enable(next, ov.CanViewOpp);
            if (ov.CanViewOpp) next.Background = Theme.Alpha(Theme.Gold, 0.18);
            Grid.SetColumn(next, 2);
            row.Children.Add(next);
            return row;
        }

        private Border GuestMatArrow(string glyph, int dir)
        {
            Border b = Theme.Button(glyph, () =>
            {
                if (_multiState != null) _multiState.SwitchMat(dir);
            }, Theme.Gold, 26);
            b.Width = 58;
            b.Height = 46;
            b.MinWidth = 58;
            b.Padding = new Thickness(0);
            b.CornerRadius = new CornerRadius(10);
            b.BorderThickness = new Thickness(2);
            b.ToolTip = Theme.Tip(dir < 0 ? "내 매트" : "상대 매트", "상대 매트는 읽기 전용입니다 (카드 상세만 볼 수 있음).", Theme.Line);
            return b;
        }

        private UIElement BuildGuestHandContent(JsonObject snap, MultiOverlay ov, bool myTurn, bool spectating)
        {
            bool opp = ov.ViewingOpp;
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (!opp)
            {
                JsonArray hand = J.Arr(snap, "hand");
                int n = hand != null ? hand.Count : 0;
                bool mulligan = J.Bool(snap, "mulligan");
                var cap = Theme.Txt(mulligan ? "멀리건 — 바꿀 카드 선택 " + _guestMulliganSel.Count + "장" : "내 손패 " + n + "장", 12, Theme.Dim, true);
                cap.VerticalAlignment = VerticalAlignment.Top;
                cap.Margin = new Thickness(0, 0, 10, 0);
                sp.Children.Add(cap);
                bool helpTurn = GuestHelpTurn();
                if (hand != null)
                {
                    foreach (JsonNode node in hand)
                    {
                        JsonObject card = node as JsonObject;
                        if (card == null) continue;
                        string uid = J.Str(card, "uid");
                        bool helpCard = GuestHelpOptionOf(uid) != null;
                        Action click;
                        if (mulligan)
                        {
                            click = () =>
                            {
                                if (_guestMulliganSel.Contains(uid)) _guestMulliganSel.Remove(uid);
                                else _guestMulliganSel.Add(uid);
                                RenderGuestBoard();
                            };
                        }
                        else if (helpCard) click = () => { if (_multiState != null) _multiState.ToggleHelpByUid(uid); };
                        else if (helpTurn) click = null;   // 지원자 차례에는 손패 사용을 막는다
                        else click = myTurn ? (Action)(() => { if (_multiState != null) _multiState.SendGuestCmd("play", GuestUidArg(uid)); }) : null;
                        UIElement tile = BuildGuestCardTile(card, 104, mulligan || helpCard || (myTurn && !helpTurn), click);
                        if (mulligan && _guestMulliganSel.Contains(uid))
                        {
                            tile = new Border
                            {
                                BorderBrush = Theme.Gold, BorderThickness = new Thickness(3),
                                CornerRadius = new CornerRadius(9), Child = tile,
                            };
                        }
                        if (tile is FrameworkElement fe) fe.Margin = new Thickness(4, 0, 4, 0);
                        sp.Children.Add(tile);
                    }
                }
            }
            else
            {
                JsonObject op = J.Obj(snap, "opponent");
                int n = op != null ? J.Int(op, "handCount") : 0;
                var cap = Theme.Txt("P" + (ov.OpponentSeat + 1) + " 손패 " + n + "장" + (spectating ? " (관전 공개)" : " · 뒷면"), 12, Theme.Dim, true);
                cap.VerticalAlignment = VerticalAlignment.Top;
                cap.Margin = new Thickness(0, 0, 10, 0);
                sp.Children.Add(cap);
                JsonArray handArr = (op != null && spectating) ? J.Arr(op, "hand") : null;
                if (handArr != null)
                {
                    foreach (JsonNode node in handArr)
                    {
                        JsonObject card = node as JsonObject;
                        if (card == null) continue;
                        UIElement tile = BuildGuestCardTile(card, 88, false, null);
                        if (tile is FrameworkElement fe) fe.Margin = new Thickness(4, 0, 4, 0);
                        sp.Children.Add(tile);
                    }
                }
                else
                {
                    for (int i = 0; i < n && i < 12; i++)
                    {
                        UIElement back = BuildGuestCardBack(88);
                        if (back is FrameworkElement fe) fe.Margin = new Thickness(4, 0, 4, 0);
                        sp.Children.Add(back);
                    }
                }
            }
            return sp;
        }

        private UIElement BuildGuestStatusBar(JsonObject snap, MultiOverlay ov)
        {
            bool opp = ov.ViewingOpp;
            JsonObject mat = opp && J.Obj(snap, "opponent") != null ? J.Obj(snap, "opponent") : snap;
            int deckCount = J.Int(mat, "deckCount"), discardCount = J.Int(mat, "discardCount");
            JsonObject op = J.Obj(snap, "opponent");
            int oppHand = op != null ? J.Int(op, "handCount") : 0;
            string txt = "덱 " + deckCount + "  ·  버림 " + discardCount + "  ·  상대 손패 " + oppHand + "장  ·  방 코드 #" + (_multiState.RoomId ?? "") + "  ·  v" + (_multiState.Version ?? "");
            var tb = Theme.Txt(txt, 11.5, Theme.Dim);
            tb.VerticalAlignment = VerticalAlignment.Center;
            tb.Margin = new Thickness(8, 0, 0, 0);
            return tb;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  카드 타일 · 뒷면 · hover/peek
        // ══════════════════════════════════════════════════════════════════════

        private UIElement BuildGuestCardTile(JsonObject card, double width, bool interactive, Action onClick)
        {
            string code = J.Str(card, "code");
            bool faceDown = J.Bool(card, "faceDown");
            bool exhausted = J.Bool(card, "exhausted");
            double w = Math.Max(40, width);
            double h = w * 1.396;
            var host = new Grid { Width = w, Height = h };

            // 대납 지원자 차례 — 고를 수 있는 카드는 금색 테두리, 고른 카드는 굵은 금색 + 광택(다시 클릭하면 취소).
            string cardUid = J.Str(card, "uid");
            MultiHelpOption helpOpt = GuestHelpOptionOf(cardUid);
            bool helpSel = helpOpt != null && _multiState.HelpSel.Contains(helpOpt.I);
            var border = new Border
            {
                Width = w, Height = h, CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(helpOpt != null ? (helpSel ? 4 : 2.5) : 2),
                BorderBrush = (interactive || helpOpt != null) ? Theme.Gold : Theme.Line, Background = Theme.PanelBg2,
                Cursor = (interactive || helpOpt != null) ? Cursors.Hand : Cursors.Arrow, ClipToBounds = true, Opacity = exhausted ? 0.45 : 1.0,
            };
            if (helpSel) border.Effect = Theme.Glow(Theme.Gold, 16, 0.55);
            BitmapSource bmp = null;
            if (faceDown)
            {
                try { bmp = CardView.LoadBackImage(false); } catch { bmp = null; }
            }
            else if (!string.IsNullOrEmpty(code))
            {
                try { bmp = CardView.LoadImage(code); } catch { bmp = null; }
            }
            if (bmp != null)
            {
                var img = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                border.Child = img;
            }
            else
            {
                string nm = faceDown ? "?" : (J.Str(card, "name") is string s && s.Length > 0 ? s : code);
                var fb = Theme.Txt(nm, Math.Max(9, w * 0.14), Theme.Text, true);
                fb.TextAlignment = TextAlignment.Center;
                fb.Margin = new Thickness(4);
                border.Child = fb;
            }
            host.Children.Add(border);

            // 체력/위협 게이지 · 카운터 · 소진 표시
            int maxHp = J.Int(card, "maxHp"), hp = J.Int(card, "hp");
            int threatMax = J.Int(card, "threatMax"), threat = J.Int(card, "threat");
            int counters = J.Int(card, "counters");
            if (!faceDown && (maxHp > 0 || threatMax > 0))
            {
                StackPanel bars = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 3, 3), IsHitTestVisible = false };
                if (maxHp > 0) bars.Children.Add(Theme.Bar(w - 8, 14, (double)hp / Math.Max(1, maxHp), Theme.HealthBar, hp + "/" + maxHp, Brushes.White));
                if (threatMax > 0 && J.Str(card, "role") != "main") bars.Children.Add(Theme.Bar(w - 8, 14, (double)threat / Math.Max(1, threatMax), Theme.ThreatBar, threat + "/" + threatMax, Brushes.White));
                host.Children.Add(bars);
            }
            if (!faceDown && counters > 0)
            {
                var cb = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.86), BorderBrush = Theme.Gold, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 0, 4, 1),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3),
                    IsHitTestVisible = false, Child = Theme.Num(counters.ToString(), 11, Theme.Gold),
                };
                host.Children.Add(cb);
            }
            if (!faceDown && exhausted)
            {
                var ex = new Border
                {
                    Background = Theme.Alpha(Theme.Bg, 0.80), CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 0, 4, 1),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3),
                    IsHitTestVisible = false, Child = Theme.Txt("소진", 10, Theme.Dim, true),
                };
                host.Children.Add(ex);
            }
            if (exhausted)
            {
                // Theme.Bar 는 위 StackPanel 바깥이라 타일 전체 흐림만 적용
            }

            host.MouseEnter += (s, e) => { if (!faceDown) ShowGuestPeek(card, host); };
            host.MouseLeave += (s, e) => { HideGuestPeek(); };
            if (onClick != null)
            {
                host.MouseLeftButtonUp += (s, e) =>
                {
                    onClick();
                    e.Handled = true;
                };
            }
            return host;
        }

        private UIElement BuildGuestCardBack(double width)
        {
            double w = Math.Max(40, width);
            double h = w * 1.396;
            var border = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(2), BorderBrush = Theme.Line, Background = Theme.PanelBg2, ClipToBounds = true };
            BitmapSource bmp = null;
            try { bmp = CardView.LoadBackImage(false); } catch { bmp = null; }
            if (bmp != null)
            {
                var img = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                border.Child = img;
            }
            else
            {
                border.Child = Theme.Txt("?", 20, Theme.Dim, true);
            }
            return border;
        }

        private void ShowGuestPeek(JsonObject card, FrameworkElement anchor)
        {
            if (_guestOverlay == null || card == null) return;
            HideGuestPeek();
            string name = J.Str(card, "name");
            string type = J.Str(card, "type");
            string faction = J.Str(card, "faction");
            string traits = J.Str(card, "traits");
            string text = J.Str(card, "text");
            string boost = J.Str(card, "boostText");
            int hp = J.Int(card, "hp"), maxHp = J.Int(card, "maxHp");
            int atk = J.Int(card, "atk"), thw = J.Int(card, "thw"), def = J.Int(card, "def");
            int threat = J.Int(card, "threat");

            var sp = new StackPanel { Width = 330 };
            var nm = Theme.Txt(string.IsNullOrEmpty(name) ? J.Str(card, "code") : name, 17, Theme.Gold, true);
            sp.Children.Add(nm);
            var meta = Theme.Txt(JoinNonEmpty(" · ", type, faction, traits), 12, Theme.Dim, true);
            meta.Margin = new Thickness(0, 3, 0, 0);
            sp.Children.Add(meta);
            string statLine = "";
            if (maxHp > 0) statLine += "체력 " + hp + " / " + maxHp + "   ";
            if (threat > 0) statLine += "위협 " + threat + "   ";
            if (atk > 0 || thw > 0 || def > 0) statLine += "ATK " + atk + " · THW " + thw + " · DEF " + def;
            if (!string.IsNullOrEmpty(statLine))
            {
                var st = Theme.Txt(statLine.Trim(), 12.5, Theme.Text, true);
                st.Margin = new Thickness(0, 5, 0, 0);
                sp.Children.Add(st);
            }
            if (!string.IsNullOrEmpty(text))
            {
                var tx = Theme.Txt(text, 12.5, Theme.Text);
                tx.Margin = new Thickness(0, 8, 0, 0);
                sp.Children.Add(tx);
            }
            if (!string.IsNullOrEmpty(boost))
            {
                var bt = Theme.Txt("★ " + boost, 12, Theme.Dim);
                bt.Margin = new Thickness(0, 6, 0, 0);
                sp.Children.Add(bt);
            }
            var box = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.97), BorderBrush = Theme.Gold, BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 12), Child = sp,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 24, 0), IsHitTestVisible = false, Effect = Theme.Glow(Theme.Gold, 20, 0.35),
            };
            _guestPeek = box;
            _guestOverlay.Children.Add(box);
        }

        private void HideGuestPeek()
        {
            if (_guestPeek != null && _guestOverlay != null)
            {
                try { _guestOverlay.Children.Remove(_guestPeek); } catch { }
            }
            _guestPeek = null;
        }

        private static string JoinNonEmpty(string sep, params string[] parts)
        {
            var list = new List<string>();
            foreach (string p in parts) if (!string.IsNullOrEmpty(p)) list.Add(p);
            return string.Join(sep, list);
        }

        // ══════════════════════════════════════════════════════════════════════
        //  인게임 오버레이 — 선택/결제 창 · 대납 지원 바 · 쉬는 시간(44046) 창 · 종료/나가기 · 로그
        // ══════════════════════════════════════════════════════════════════════

        private void RefreshGuestOverlays()
        {
            if (_multiState == null || _multiState.Snapshot == null || _guestOverlay == null) return;
            JsonObject snap = _multiState.Snapshot;
            MultiOverlay ov = _multiState.Overlay ?? new MultiOverlay();
            _guestOverlay.Children.Clear();
            _guestPeek = null;
            _guestBreakTimerText = null;
            RenderGuestOverlays(snap, ov);
        }

        private void RenderGuestOverlays(JsonObject snap, MultiOverlay ov)
        {
            // 방 나가기 확인
            if (_guestLeaveConfirm)
            {
                _guestOverlay.Children.Add(BuildGuestLeaveConfirm());
                return;
            }

            // 로그 패널
            if (_guestLogOpen) _guestOverlay.Children.Add(BuildGuestLogPanel(snap));

            // 멀리건 확정 바 — 바꿀 카드를 손패에서 고르고 확정한다(안 고르면 그대로 유지).
            if (J.Bool(snap, "mulligan") && !ov.ViewingOpp)
            {
                _guestOverlay.Children.Add(BuildGuestMulliganBar(ov));
            }

            // 쉬는 시간(44046) — 프롬프트 창이 열려 있으면 44046 카드 이미지가 있는 기존 선택/타이머 창
            JsonObject prompt = _multiState.PendingPrompt;
            bool promptIsBreak = prompt != null && J.Str(prompt, "t") == "prompt" && J.Bool(prompt, "breakTimer");
            // 대납 지원 차례에는 지원 바(help.options)가 부분 결제를 맡는다 — 같은 옵션의
            // 결제 창을 겹쳐 띄우지 않는다(후보가 없을 때만 결제 창이 폴백).
            bool helpBarCoversPay = ov.HelpHelperTurn && ov.HelpOptions != null && ov.HelpOptions.Count > 0
                && prompt != null && J.Str(prompt, "t") == "pay";
            if (prompt != null && J.HasNumber(prompt, "boostId"))
            {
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
                // 상대 화면 배지 — 이미 top bar 에 있다(전환 중에도 보이게 한 번 더)
                var bb = Theme.Pill("쉬는 시간 " + MultiMmss(_multiState.BreakSeconds()), Theme.Gold, 13);
                bb.HorizontalAlignment = HorizontalAlignment.Center;
                bb.VerticalAlignment = VerticalAlignment.Top;
                bb.Margin = new Thickness(0, 60, 0, 0);
                bb.IsHitTestVisible = false;
                _guestOverlay.Children.Add(bb);
            }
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

        private UIElement BuildGuestMulliganBar(MultiOverlay ov)
        {
            var bar = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.96), BorderBrush = Theme.Gold, BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 12),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 62, 0, 0), Effect = Theme.Glow(Theme.Gold, 24, 0.35),
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var t = Theme.Txt("멀리건 — 바꿀 카드를 손패에서 고르세요 (" + _guestMulliganSel.Count + "장)", 15, Theme.Gold, true);
            t.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(t);
            Border ok = Theme.BigButton("확정", () =>
            {
                var uids = new JsonArray();
                foreach (string uid in _guestMulliganSel) uids.Add(uid);
                var picks = new JsonArray
                {
                    new JsonObject { ["player"] = ov.ViewerIndex, ["uids"] = uids }
                };
                _guestMulliganSel.Clear();
                if (_multiState != null) _multiState.SendGuestCmd("mulligan", new JsonObject { ["picks"] = picks });
            }, Theme.Gold, 15);
            ok.MinWidth = 110;
            ok.Margin = new Thickness(14, 0, 0, 0);
            row.Children.Add(ok);
            bar.Child = row;
            return bar;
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
                UIElement tile = BuildGuestCardTile(card, 150, false, null);
                if (tile is FrameworkElement fe)
                {
                    fe.HorizontalAlignment = HorizontalAlignment.Center;
                    fe.Margin = new Thickness(0, 12, 0, 0);
                }
                sp.Children.Add(tile);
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
                RefreshGuestOverlays();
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
                        RefreshGuestOverlays();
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
            // 2026-12-28 사용자 피드백 — 카드 이름 버튼 WrapPanel 을 없앴다.
            //  손패·보드 카드를 직접 클릭해 고르고(다시 클릭하면 취소), 바에는 제목 + have/need + [지원]/[반환] 만 둔다.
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
            // 2026-12-28 확정 — 기존 승리창 그대로, 멀티 종료 버튼은 [시나리오 선택] / [나가기] 둘뿐.
            // 게스트 종료 요약·배지(M-5b)는 삭제됐다(모바일과 같은 형태).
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
                RefreshGuestOverlays();
            }, Theme.Line, 15);
            cancel.MinWidth = 110;
            cancel.Margin = new Thickness(8, 0, 0, 0);
            acts.Children.Add(cancel);
            sp.Children.Add(acts);
            return GuestModalShell(sp, Theme.Gold, 420);
        }

        private UIElement BuildGuestLogPanel(JsonObject snap)
        {
            var sp = new StackPanel();
            var head = Theme.Txt("전투 로그", 15, Theme.Blue, true);
            sp.Children.Add(head);
            JsonArray log = J.Arr(snap, "log");
            var lines = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            if (log != null)
            {
                int from = Math.Max(0, log.Count - 60);
                for (int i = log.Count - 1; i >= from; i--)
                {
                    JsonNode node = log[i];
                    string s = "";
                    if (node is JsonValue v) { string str; if (v.TryGetValue<string>(out str)) s = str ?? ""; }
                    else if (node is JsonObject jo) s = J.Str(jo, "t");
                    if (string.IsNullOrEmpty(s)) continue;
                    var line = Theme.Txt(s, 12, Theme.Text);
                    line.Margin = new Thickness(0, 1, 0, 1);
                    lines.Children.Add(line);
                }
            }
            else lines.Children.Add(Theme.Txt("—", 12, Theme.Dim));
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Height = 360, Content = lines,
            };
            sp.Children.Add(scroll);
            var panel = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.95), BorderBrush = Theme.Line, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 10, 14, 10), Width = 380,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 60, 16, 0), Child = sp,
            };
            return panel;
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
