using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// v2.0 Phase 4 — 듀오(2핸드 솔로) 플레이매트 전환 UI.
    ///
    ///  · 별도 요약 바 없이 히어로 패널 맨 위의 `◀ P1 P2 ▶` 줄로 1P ↔ 2P 매트를 바꾼다(8.1 D-4).
    ///    화살표 라벨에는 체력·손패 같은 부가 정보를 적지 않는다.
    ///  · 화면은 '보고 있는 플레이어'(<see cref="ViewIndex"/>) 기준으로 그린다. 그리는 동안에만
    ///    Game.ActiveIndex 를 잠시 그 플레이어로 옮겼다가 되돌리므로, 엔진의 호환 프로퍼티
    ///    (Hand · Play · Identity · Form …)가 그대로 그 플레이어의 것이 된다(8.1 D-6).
    ///  · 다른 플레이어의 손패는 어둡게(핸드 묶음 투명도) 처리하고 클릭은 받지 않는다.
    ///  · 플레이어 단계가 아니면 화살표를 잠근다. 단 확인·선택 창이 떠 있는 동안과
    ///    플레이매트 보기(□)로 창을 접어 둔 동안에는 넘겨 볼 수 있다(8.1 D-4).
    ///  · 반대편 매트에 지금 고를 수 있는 방어·반응이 있으면 그쪽 화살표를 금색으로 밝힌다(8.1 D-8).
    /// </summary>
    public sealed partial class MainWindow
    {
        // ── 매트 전환 상태
        private int _viewIndex;
        private StackPanel _matBar;
        private Border _btnMatPrev, _btnMatNext;
        private readonly Border[] _matCell = new Border[2];
        private readonly TextBlock[] _matNum = new TextBlock[2];
        private readonly TextBlock[] _matDot = new TextBlock[2];
        /// <summary>□ 로 창을 접어 플레이매트를 보고 있는 깊이(중첩 창 대응).</summary>
        private int _peekHidden;
        /// <summary>
        /// 진짜 차례인 플레이어(0-based). Refresh 가 화면을 보고 있는 플레이어로 그리는 동안
        /// ActiveIndex 가 잠시 바뀌므로, 턴 종료 라벨처럼 '차례'를 가리키는 문구는 이 값을 쓴다.
        /// </summary>
        private int _actingIndex;
        /// <summary>지금 Refresh 가 화면용으로 ActiveIndex 를 잠시 바꿔 둔 상태인가.</summary>
        private bool _inViewScope;

        /// <summary>2인 게임인가(1인이면 모든 듀오 UI 는 예전 그대로 동작한다). 멀티 보드(호스트·게스트)는 스냅샷의 playerCount 를 본다.</summary>
        private bool IsDuo { get { return _bv != null && _bv.PlayerCount > 1; } }

        /// <summary>지금 화면에 보이는 플레이어(0-based). 1인은 항상 0. 멀티 보드는 호스트가 알려 준 보고 있는 좌석.</summary>
        private int ViewIndex
        {
            get
            {
                if (_bv == null || _bv.PlayerCount <= 1) return 0;
                if (_bv.IsGuest) return _bv.ViewSeat;
                if (_viewIndex < 0 || _viewIndex >= _bv.PlayerCount) _viewIndex = _bv.ActiveIndex;
                return _viewIndex;
            }
        }

        /// <summary>
        /// v2.0.1 — 2인에서 그 플레이어의 매트로 화면을 먼저 넘긴다(빌런 단계 활성화 전).
        /// 부스트 카드를 뽑기 전에 대상 매트를 보고 있게 하려고 엔진이 부른다.
        /// </summary>
        public void FocusPlayer(int index)
        {
            if (!IsDuo || _bv == null || _bv.IsGuest) return;
            if (index < 0 || index >= _bv.PlayerCount) return;
            if (_menuLayer != null) return;
            if (ViewIndex == index && !_inViewScope) return;
            _viewIndex = index;
            if (_hover != null) _hover.Hide();
            Refresh();
        }

        /// <summary>지금 매트를 넘겨 볼 수 있는가 — 플레이어 단계 · 확인/선택 창 · 매트 보기 중.</summary>
        private bool CanSwitchMat
        {
            get
            {
                if (!IsDuo || _bv == null) return false;
                if (_bv.IsGuest)
                {
                    // 멀티 보드(호스트·게스트) — 상대 매트가 있고 게임이 끝나지 않았으면 언제든 넘겨 본다.
                    MultiOverlay ov = _multiState != null ? _multiState.Overlay : null;
                    return ov != null && ov.CanViewOpp && !ov.OverMulti;
                }
                if (_bv.GameEnded) return false;
                if (_bv.Phase == Phase.Player) return true;
                if (_choice != null) return true;     // 확인·선택 창 예외(8.1 D-4)
                if (_peekHidden > 0) return true;     // 플레이매트 보기(□) 중
                return false;
            }
        }

        /// <summary>지금 진짜 차례인 플레이어(화면 스코프에 흔들리지 않음).</summary>
        private int ActingIndex
        {
            get
            {
                if (_bv == null) return 0;
                if (_bv.IsGuest) return _bv.ActiveIndex;
                int i = _inViewScope ? _actingIndex : _bv.ActiveIndex;
                if (i < 0 || i >= _bv.PlayerCount) i = 0;
                return i;
            }
        }

        /// <summary>화면에 보이는 플레이어. 카드·버튼 조작은 이 플레이어가 차례일 때만 된다.</summary>
        private bool ViewingActive
        {
            get
            {
                if (!IsDuo) return true;
                if (_bv != null && _bv.IsGuest)
                    return _bv.ViewerTurn && _bv.ViewSeat == _bv.ViewerSeat;   // 내 차례 · 내 매트일 때만 조작
                return ViewIndex == ActingIndex;
            }
        }

        // ────────────────────────────────────────────── 매트 전환 줄

        /// <summary>히어로 패널 맨 위의 `P1 P2` 줄을 만든다(1인에서는 자리만 비워 둔다).</summary>
        private StackPanel BuildMatBar()
        {
            _matBar = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 6),
                // v2.0.1 — 1인에서도 같은 높이를 비워 둔다(Hidden). 히어로 카드가 듀오와 같은 위치에서 시작한다.
                Visibility = Visibility.Hidden
            };

            _matBar.Children.Add(MatCell(0));
            _matBar.Children.Add(MatCell(1));
            return _matBar;
        }

        /// <summary>
        /// v2.0.1 — 매트 전환 화살표 두 개를 만든다. 자리는 히어로 패널이 아니라 **손패 양옆**이다.
        /// (오른쪽 화살표는 Tab 키로도 넘길 수 있다.)
        /// </summary>
        private Border MatArrowPrev()
        {
            _btnMatPrev = MatArrow("◀", -1);
            _btnMatPrev.ToolTip = Theme.Tip("이전 플레이어", "왼쪽 플레이어의 매트를 봅니다.", Theme.Line);
            return _btnMatPrev;
        }

        private Border MatArrowNext()
        {
            _btnMatNext = MatArrow("▶", +1);
            _btnMatNext.ToolTip = Theme.Tip("다음 플레이어 (Tab)", "오른쪽 플레이어의 매트를 봅니다. Tab 키로도 넘길 수 있습니다.", Theme.Line);
            return _btnMatNext;
        }

        private Border MatArrow(string glyph, int dir)
        {
            // v3.7 (0-3) — 매트 전환 화살표를 더 크게, 노란색으로 바꿔 찾기 쉽게 한다.
            var b = Theme.Button(glyph, () => ShiftView(dir), Theme.Gold, 26);
            b.Width = 58;
            b.Height = 46;
            b.MinWidth = 58;
            b.Padding = new Thickness(0);
            b.Margin = new Thickness(3, 0, 3, 0);
            b.CornerRadius = new CornerRadius(10);
            b.BorderThickness = new Thickness(2);
            b.Background = Theme.Alpha(Theme.Gold, 0.18);
            return b;
        }

        /// <summary>번호 칸 — 보고 있는 플레이어는 금색, 차례인 플레이어에는 초록 점 하나(부가 정보 없음).</summary>
        private Border MatCell(int index)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            _matDot[index] = Theme.Num("●", 9, Theme.Green);
            _matDot[index].Margin = new Thickness(0, 0, 4, 0);
            _matDot[index].Visibility = Visibility.Collapsed;
            sp.Children.Add(_matDot[index]);

            _matNum[index] = Theme.Num("P" + (index + 1), 15, Theme.Text);
            sp.Children.Add(_matNum[index]);

            var b = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = Theme.Line,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Child = sp
            };
            int i = index;
            b.MouseLeftButtonUp += (s, e) =>
            {
                if (!CanSwitchMat) { Audio.Play(SoundKind.Deny); return; }
                if (i == ViewIndex) return;
                Audio.Play(SoundKind.Click);
                SetView(i);
            };
            _matCell[index] = b;
            return b;
        }

        /// <summary>매트 전환 상태를 화면에 반영한다(매 갱신마다).</summary>
        private void RefreshMatBar()
        {
            if (_matBar == null) return;
            bool duo = IsDuo;
            // v2.0.1 — 1인에서도 자리(Hidden)는 차지해 히어로 카드 위치가 듀오와 같다.
            _matBar.Visibility = duo ? Visibility.Visible : Visibility.Hidden;
            // 화살표는 2인이 아니면 아예 보이지 않게 한다(손패 양옆).
            if (_btnMatPrev != null) _btnMatPrev.Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
            if (_btnMatNext != null) _btnMatNext.Visibility = duo ? Visibility.Visible : Visibility.Collapsed;
            if (!duo) return;

            // v2.0.1 — 이번 라운드 선 플레이어가 왼쪽에 오게 칸 순서를 맞춘다.
            OrderMatCells();

            int viewed = ViewIndex;
            int acting = ActingIndex;
            for (int i = 0; i < 2; i++)
            {
                bool isViewed = i == viewed;
                bool isActing = i == acting && !_bv.GameEnded;
                _matNum[i].Foreground = isViewed ? Theme.Gold : Theme.Text;
                _matCell[i].Background = isViewed ? Theme.Alpha(Theme.Gold, 0.18) : Brushes.Transparent;
                _matCell[i].BorderBrush = isViewed ? Theme.Gold : Theme.Line;
                _matCell[i].Opacity = isViewed || isActing ? 1.0 : 0.72;
                _matDot[i].Visibility = isActing ? Visibility.Visible : Visibility.Collapsed;
                _matCell[i].Cursor = CanSwitchMat ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow;
            }

            bool can = CanSwitchMat;
            Theme.Enable(_btnMatPrev, can);
            Theme.Enable(_btnMatNext, can);
            // 8.1 D-8 — 반대편 매트에 지금 고를 수 있는 방어·반응이 있으면 그쪽 화살표를 밝힌다.
            MatArrowLit(_btnMatPrev, can && OtherMatHasReaction(Wrap(viewed - 1)));
            MatArrowLit(_btnMatNext, can && OtherMatHasReaction(Wrap(viewed + 1)));
        }

        /// <summary>
        /// v2.0.1 — `P1 P2` 칸을 이번 라운드 선 플레이어부터 왼쪽으로 놓는다.
        /// (순서가 바뀌는 때는 라운드가 넘어갈 때뿐이라, 바뀔 때만 자식을 다시 붙인다.)
        /// </summary>
        private void OrderMatCells()
        {
            if (_matBar == null || _matBar.Children.Count < 2) return;
            int first = _bv != null ? _bv.FirstPlayerIndex : 0;
            if (_bv == null || first < 0 || first >= _bv.PlayerCount) first = 0;
            int left = first == 0 ? 0 : 1;
            int right = 1 - left;
            if (ReferenceEquals(_matBar.Children[0], _matCell[left])) return;
            _matBar.Children.Clear();
            _matBar.Children.Add(_matCell[left]);
            _matBar.Children.Add(_matCell[right]);
        }

        private static void MatArrowLit(Border arrow, bool lit)
        {
            if (arrow == null) return;
            arrow.BorderBrush = lit ? Theme.Gold : Theme.Line;
            arrow.Background = lit ? Theme.Alpha(Theme.Gold, 0.28) : Theme.ButtonBg;
            arrow.Effect = lit ? Theme.Glow(Theme.Gold, 20, 0.85) : null;
        }

        private int Wrap(int index)
        {
            if (!IsDuo) return 0;
            int n = _bv.PlayerCount;
            return ((index % n) + n) % n;
        }

        private void ShiftView(int dir)
        {
            if (!IsDuo) return;
            if (_bv.IsGuest)
            {
                // 멀티 보드 — 상태 기계가 보고 있는 좌석을 바꾸고 스냅샷을 다시 그린다(어떤 action 도 보내지 않는다).
                if (!CanSwitchMat || _multiState == null) { Audio.Play(SoundKind.Deny); return; }
                if (_hover != null) _hover.Hide();
                _multiState.SwitchMat(dir);
                return;
            }
            if (!CanSwitchMat) { Audio.Play(SoundKind.Deny); return; }
            int next = Wrap(ViewIndex + dir);
            if (next == ViewIndex) return;
            Audio.Play(SoundKind.Click);
            SetView(next);
        }

        /// <summary>그 매트로 화면을 바꾼다.</summary>
        private void SetView(int index)
        {
            if (!IsDuo) return;
            if (_bv.IsGuest)
            {
                if (index == ViewIndex) return;
                ShiftView(index > ViewIndex ? 1 : -1);
                return;
            }
            if (index < 0 || index >= _bv.PlayerCount) return;
            if (index == _viewIndex) return;
            _viewIndex = index;
            DisarmAlly();
            if (_hover != null) _hover.Hide();
            Refresh();
        }

        /// <summary>지금 엔진이 처리 중인 플레이어의 매트로 돌아간다(턴 종료 D-7 · 창이 닫힌 뒤 D-4).</summary>
        private void FollowActive()
        {
            if (!IsDuo || _bv == null || _bv.IsGuest) return;
            _viewIndex = Math.Max(0, Math.Min(_bv.PlayerCount - 1, _bv.ActiveIndex));
        }

        /// <summary>
        /// 보고 있는 플레이어 기준으로 값을 읽는다(덱·버린 더미 창 등).
        /// 그리는 동안에만 Active 를 잠시 옮기고 되도린다.
        /// </summary>
        private T InView<T>(Func<T> read)
        {
            if (read == null) return default(T);
            if (!IsDuo || _bv == null || _bv.IsGuest) return read();
            int saved = _game.ActiveIndex;
            _game.ActiveIndex = ViewIndex;
            try { return read(); }
            finally { _game.ActiveIndex = saved; }
        }

        /// <summary>□ 로 창을 접었는지/폈는지 — 접는 동안에만 매트를 넘겨 볼 수 있다(8.1 D-4).</summary>
        private void SetPeekHidden(bool hidden)
        {
            if (!IsDuo || _bv == null || _bv.IsGuest) return;
            _peekHidden = Math.Max(0, _peekHidden + (hidden ? 1 : -1));
            if (!hidden) FollowActive();   // 진행을 재개하면 지금 대상 플레이어로 복귀
            Refresh();
        }

        // ────────────────────────────────────────────── 반대편 매트의 반응 판정 (D-8)

        /// <summary>이 카드를 가진 플레이어(0-based). 없으면 -1.</summary>
        private int OwnerIndex(Card c)
        {
            if (c == null || _bv == null) return -1;
            for (int i = 0; i < _bv.PlayerCount; i++)
            {
                PlayerState p = _bv.Players[i];
                if (p.Identity != null)
                {
                    if (p.Identity.Uid == c.Uid) return i;
                    if (p.Identity.Attachments.Any(a => a.Uid == c.Uid)) return i;
                }
                if (p.Hand.Any(x => x.Uid == c.Uid)) return i;
                if (p.Play.Any(x => x.Uid == c.Uid)) return i;
            }
            return -1;
        }

        /// <summary>
        /// 지금 떠 있는 선택 창에서 그 플레이어가 고를 수 있는 것(카드·영웅·동료·플레이어 선택지)이 있는가.
        /// 있으면 화살표를 밝혀 "저쪽 매트에 반응할 것이 있다"를 알린다.
        /// </summary>
        private bool OtherMatHasReaction(int other)
        {
            if (!IsDuo || _choice == null) return false;
            if (other < 0 || other >= _bv.PlayerCount) return false;
            if (other == ViewIndex) return false;
            foreach (Choice o in _choice.Options)
            {
                if (o == null || !o.Enabled) continue;
                if (o.PlayerIndex == other) return true;
                Card c = o.Tag as Card;
                if (c != null && OwnerIndex(c) == other) return true;
                PlayerState ps = o.Tag as PlayerState;
                if (ps != null && ps.Index == other) return true;
            }
            return false;
        }

        /// <summary>방어 창에서 이 카드가 가리키는 선택지 태그 — 다른 플레이어의 것이면 crosshero/crossally.</summary>
        private string DefenseTagFor(Card c)
        {
            if (c == null) return null;
            int owner = OwnerIndex(c);
            if (owner < 0 || owner == _game.ActiveIndex) return null;
            if (c.Def != null && c.Def.Kind == CardType.Ally) return "crossally:" + owner;
            return "crosshero:" + owner;
        }

        // ────────────────────────────────────────────── 턴 종료 라벨

        /// <summary>턴 종료 버튼 문구 — 듀오는 누구의 턴인지 함께 적는다.</summary>
        private string TurnEndLabel()
        {
            if (!IsDuo) return "턴 종료";
            // v2.0.1 — '턴 종료 (P1) → 적군 턴' 같은 꼬리표를 없애고 'P1 턴 종료' / 'P2 턴 종료' 로 통일.
            return "P" + (ActingIndex + 1) + " 턴 종료";
        }

        // ────────────────────────────────────────────── 캉 시간대 표시 (P5 · D-3)

        /// <summary>
        /// 보고 있는 플레이어의 시간대를 빌런 칸 맨 위에 한 줄로 알린다 —
        /// `시간대 P1 — 크로노폴리스` / 합류했으면 `· 합류` 만 덧붙인다(부가 설명 없음).
        /// </summary>
        private TextBlock BuildKangZoneLine()
        {
            if (!IsDuo || _bv == null || _bv.IsGuest || !_bv.KangTimeSplit) return null;
            int view = ViewIndex;
            string label = _game.KangZoneLabel(view);
            if (string.IsNullOrEmpty(label)) return null;
            string region = _game.KangZoneRegionName(view);
            string line = string.IsNullOrEmpty(region) ? label : label + " — " + region;
            if (_game.KangZonePlayerCount(view) > 1) line += " · 합류";
            var t = Theme.Txt(line, 11, Theme.Gold, true);
            t.HorizontalAlignment = HorizontalAlignment.Right;
            t.Margin = new Thickness(0, 0, 2, 3);
            return t;
        }
    }
}
