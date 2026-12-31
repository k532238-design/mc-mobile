using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>현재 창에서 쓰이는 호버 팝업 호스트.</summary>
    public static class CardHover
    {
        /// <summary>지금 카드에 마우스를 올리면 쓰이는 레이어(창이 바뀌면 바뀐다).</summary>
        public static CardHoverLayer Host;

        /// <summary>메인 창의 레이어 — 모달 창을 닫을 때 되돌릴 곳.</summary>
        public static CardHoverLayer Main;

        /// <summary>지금 플레이어의 폼 — 카드 상세에서 폼별 효과를 흐리게/선명하게 나눈다.</summary>
        public static Form? CurrentForm;

        /// <summary>
        /// 인게임 여부 — 게임 중에는 지금 폼 효과만 컬러, 다른 폼은 흰색·어둡게(비활성화)로 보여 준다.
        /// 게임 시작·덱 빌딩에서는 두 폼 모두 파란색으로 보여 준다(v1.8.2).
        /// </summary>
        public static bool InGame;

        /// <summary>
        /// ★ 부스트 문단을 상세에 보여 줄지 — 부스트로 공개된 카드에서만 true(v1.8.3).
        /// 필드에 나와 있는 하수인의 ★ 는 부스트 효과가 아니라 일반 능력만 보여 준다.
        /// </summary>
        public static bool ShowBoostSection;

        /// <summary>
        /// v1.9.13 — 지금 진행 중인 게임(인게임이 아니면 null).
        /// 아이언맨처럼 보드 상태에 따라 인쇄 수치가 달라지는 카드는 이 값으로 실제 수치를 읽어 보여 준다.
        /// </summary>
        public static Game LiveGame;

        /// <summary>
        /// v2.0 P4 — 듀오에서 화면에 보이는 플레이어(0-based). -1 이면 Active 를 따라간다.
        /// 카드 상세의 보드 수치가 보고 있는 플레이어 기준으로 나오게 한다.
        /// </summary>
        public static int LiveViewIndex = -1;

        /// <summary>
        /// v3.7 (4-7) — 같은 카드의 '다른 면'도 함께 보여 줄 때 쓴다(비전 밀도 형태처럼 양면 카드).
        /// 매트에는 현재 면 1장만 두고, 마우스를 올리면 두 면을 나란히 보여 준다.
        /// </summary>
        public static Card PairCard;
    }

    /// <summary>
    /// 하스스톤식 호버 팝업 — 카드를 크게 확대하고 오른쪽에 설명 패널을 띄운다.
    /// 창 위에 겹쳐 놓는 레이어라서 어느 카드든(핸드·보드·멀리건) 같은 방식으로 보인다.
    /// </summary>
    public sealed class CardHoverLayer : Canvas
    {
        private readonly Border _box;
        private readonly Image _image;
        private readonly StackPanel _info;
        private readonly ScaleTransform _scale = new ScaleTransform(1, 1);
        private readonly Image _image2;
        private Card _card;
        private Card _pair;

        public CardHoverLayer()
        {
            IsHitTestVisible = false;
            Visibility = Visibility.Collapsed;
            Background = null;

            _image = new Image
            {
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Top,
                Width = 300
            };
            RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);

            _info = new StackPanel { Width = 350 };

            _image2 = new Image
            {
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Top,
                Width = 300,
                Margin = new Thickness(10, 0, 0, 0),
                Visibility = Visibility.Collapsed
            };
            RenderOptions.SetBitmapScalingMode(_image2, BitmapScalingMode.HighQuality);

            var body = new StackPanel { Orientation = Orientation.Horizontal };
            body.Children.Add(_image);
            body.Children.Add(_image2);
            body.Children.Add(_info);

            _box = new Border
            {
                Background = Theme.Alpha(Theme.Bg, 0.97),
                BorderBrush = Theme.Gold,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12),
                Child = body,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 26, ShadowDepth = 4, Opacity = 0.75 },
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = _scale
            };
            Children.Add(_box);
        }

        public void Show(Card card, FrameworkElement anchor)
        {
            if (card == null || anchor == null) return;
            _card = card;
            _pair = CardHover.PairCard;
            Build(card);

            Visibility = Visibility.Visible;
            _box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double bw = _box.DesiredSize.Width;
            double bh = _box.DesiredSize.Height;
            if (bw <= 0 || bh <= 0) { bw = 680; bh = 460; }

            Point p;
            try { p = anchor.TranslatePoint(new Point(0, 0), this); }
            catch { p = new Point(0, 0); }
            double aw = anchor.ActualWidth;
            double ah = anchor.ActualHeight;

            double x = p.X + aw + 10;
            if (x + bw > ActualWidth - 4) x = p.X - bw - 10;
            if (x < 4) x = 4;
            if (x + bw > ActualWidth) x = Math.Max(4, ActualWidth - bw - 4);

            double y = p.Y + (ah - bh) / 2.0;
            if (y < 4) y = 4;
            if (y + bh > ActualHeight - 4) y = Math.Max(4, ActualHeight - bh - 4);

            SetLeft(_box, x);
            SetTop(_box, y);

            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, Pop(0.95, 1.0));
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, Pop(0.95, 1.0));
        }

        /// <summary>
        /// v3.8 — 뒷면 조우 카드의 상세 — 실제 주황 뒷면 그림과 '조우 카드/뒷면'만 보여 준다.
        /// (이름·종류·효과는 공개될 때까지 숨긴다.)
        /// </summary>
        private void BuildBackCard()
        {
            _image.Source = CardView.LoadBackImage(true);
            _image.Width = 300;
            _image.Visibility = _image.Source == null ? Visibility.Collapsed : Visibility.Visible;
            if (_image2 != null)
            {
                _image2.Source = null;
                _image2.Visibility = Visibility.Collapsed;
            }
            _info.Children.Clear();
            _info.Margin = new Thickness(_image.Visibility == Visibility.Visible ? 14 : 0, 0, 0, 0);
            _info.Children.Add(Theme.Txt("조우 카드", 21, Theme.Encounter, true));
            var sub = Theme.Txt("뒷면", 12.5, Theme.Dim);
            sub.Margin = new Thickness(0, 3, 0, 0);
            _info.Children.Add(sub);
        }

        private static DoubleAnimation Pop(double from, double to)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(110)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        }

        public void Hide()
        {
            Visibility = Visibility.Collapsed;
            _card = null;
            _pair = null;
            CardHover.PairCard = null;
            if (_image2 != null) _image2.Visibility = Visibility.Collapsed;
        }

        // ────────────────────────────────────────── 내용

        private void Build(Card card)
        {
            CardDef d = card.Def;
            // v3.8 — 아직 공개되지 않은 조우 카드(뒷면)는 앞면 그림·효과를 보여 주지 않는다(스포일러 방지).
            if (card.FaceDown && CardView.IsEncounterCard(d))
            {
                BuildBackCard();
                return;
            }
            bool scheme = d.Kind == CardType.MainScheme || d.Kind == CardType.SideScheme || d.Kind == CardType.PlayerSideScheme;
            // v1.8.5 — 가로형(음모·환경 등) 원본은 가로 비율 그대로 크게, 세로형은 세로 비율로 보여 준다.
            // (가로 카드에 세로 폭을 주면 상세 팝업에서 위아래로 늘어나 보였다.)
            _image.Source = CardView.LoadImage(d.Code);
            bool landscape = CardView.IsLandscape(d.Code);
            _image.Width = landscape ? (scheme ? 360 : 330) : (scheme ? 300 : 300);
            _image.Visibility = _image.Source == null ? Visibility.Collapsed : Visibility.Visible;
            // v3.7 (4-7) — 다른 면을 함께 보여 준다(있을 때만).
            if (_image2 != null)
            {
                _image2.Source = _pair != null ? CardView.LoadImage(_pair.Def.Code) : null;
                _image2.Width = _image.Width;
                _image2.Visibility = _image2.Source == null ? Visibility.Collapsed : Visibility.Visible;
            }

            _info.Children.Clear();
            _info.Margin = new Thickness(_image.Visibility == Visibility.Visible ? 14 : 0, 0, 0, 0);

            var title = Theme.Txt(d.Ko, 21, Theme.Gold, true);
            _info.Children.Add(title);

            // 동료 부제(일반 이름) — 호크아이 밑 케이트 비숍처럼 이름 바로 아래.
            // 부제가 있는 카드는 동료 185장뿐이라 그 경우에만 한 줄 붙는다.
            if (!string.IsNullOrEmpty(d.Subname))
            {
                var realName = Theme.Txt(Game.SubnameKo(d.Subname), 12.5, Theme.Dim);
                realName.Margin = new Thickness(0, 2, 0, 0);
                _info.Children.Add(realName);
            }

            var sub = Theme.Txt(Subtitle(card), 12.5, Theme.Dim);
            sub.Margin = new Thickness(0, 3, 0, 0);
            _info.Children.Add(sub);

            // ── 카드가 주는 자원 줄은 표시하지 않는다(v1.8.5, item 21) — 카드 그림에 이미 자원 아이콘이 있다.

            // 다른 카드가 부여한 특성 (예: 명예 어벤져 → [[어벤져]])
            if (card.GrantedTraits.Count > 0)
            {
                var traitRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0) };
                var lbl = Theme.Txt("획득 특성", 11.5, Theme.Dim);
                lbl.VerticalAlignment = VerticalAlignment.Center;
                traitRow.Children.Add(lbl);
                foreach (string t in card.GrantedTraits)
                {
                    var pill = Theme.Pill(Game.TraitNameKo(t), Theme.Gold);
                    pill.Margin = new Thickness(5, 0, 0, 0);
                    pill.ToolTip = Theme.Tip("획득 특성", $"다른 카드의 효과로 [[{Game.TraitNameKo(t)}]] 특성을 얻었습니다.", Theme.Gold);
                    traitRow.Children.Add(pill);
                }
                _info.Children.Add(traitRow);
            }

            // ── 양면 아이덴티티: 지금 폼을 항상 위에 파란색, 비활성 폼은 아래에 흰색 볼드
            HeroDeckInfo self = CardDatabase.HeroDeckOfCard(d.Code);
            if (self != null)
            {
                string heroCode = self.Hero;
                string alterCode = self.Alter;
                // v3.7 (0-22) — 다면 영웅(앤트맨·와스프·아이언하트 버전·SP//dr)은 지금 보고 있는 면을 그대로 쓴다.
                //  (대표 코드만 보면 자이언트/버전 2·3 면이 '아이덴티티'로 인식되지 않아 상세가 바뀌지 않았다.)
                if (d.Kind == CardType.Hero)
                {
                    heroCode = d.Code;
                    if (d.Code.Length == 6)
                    {
                        string pair = d.Code.Substring(0, 5) + "b";
                        // v3.7 (5-3) — 같은 세트의 버전 면끼리만 짝지어야 '리리 윌리엄스'가 여러 장처럼 보이지 않는다.
                        if (CardDatabase.All.ContainsKey(pair)) { heroCode = d.Code; alterCode = pair; }
                    }
                }
                else if (d.Kind == CardType.AlterEgo && d.Code.Length == 6 && d.Code.EndsWith("b", StringComparison.Ordinal))
                {
                    string pair = d.Code.Substring(0, 5) + "a";
                    if (CardDatabase.All.ContainsKey(pair)) { heroCode = pair; alterCode = d.Code; }
                }
                string heroName = CardDatabase.Get(heroCode).Ko;
                string alterName = CardDatabase.Get(alterCode).Ko;
                CardDef hd = CardDatabase.Get(heroCode);
                CardDef ad = CardDatabase.Get(alterCode);
                string heroStats = $"공격 {hd.Atk} · 저지 {hd.Thw} · 방어 {hd.Def} · 손패 {hd.Hand}";
                // v1.9.13 — 아이언맨의 손패는 [[기술]] 업그레이드 수만큼 늘어난다(최대 7).
                //   인게임에서는 지금 보드의 업그레이드 수를 세어 합산된 숫자만 보여 주고(문구 잘림 방지),
                //   덱 빌더·메뉴 프리뷰에서는 기본~최대 표기를 짧게 유지한다.
                if (hd.Code == "01029a") heroStats = $"공격 {hd.Atk} · 저지 {hd.Thw} · 방어 {hd.Def} · 손패 {IronManHandText(hd.Code)}";
                string alterStats = $"회복 {ad.Rec} · 손패 {ad.Hand}";
                // 인게임 보드 위가 아니면(메뉴·영웅 선택·덱 빌더 등) 일상·히어로 두 면 모두 활성화 표시.
                // CurrentForm 이 null 인 경우와 InGame 플래그가 꺼진 경우 모두 '보드 위 아님'으로 본다.
                bool bothActive = !CardHover.InGame || CardHover.CurrentForm == null;
                bool heroNow = (CardHover.CurrentForm ?? Form.AlterEgo) == Form.Hero;
                if (heroNow)
                {
                    AddIdentitySection(true, "히어로 — " + heroName, heroStats, hd.Text, heroCode);
                    AddIdentitySection(bothActive, "일상 — " + alterName, alterStats, ad.Text, alterCode);
                }
                else
                {
                    AddIdentitySection(true, "일상 — " + alterName, alterStats, ad.Text, alterCode);
                    AddIdentitySection(bothActive, "히어로 — " + heroName, heroStats, hd.Text, heroCode);
                }
                AddFlavor(d, 14);
                AddStatusLine(card);
                return;
            }

            var effect = new TextBlock { Margin = new Thickness(0, 10, 0, 0) };
            RichText.Fill(effect, d.Text, 15.5, Theme.Text, Theme.Gold, CardHover.CurrentForm);
            _info.Children.Add(effect);

            // v3.17.20 (2026-12-29) — 카드에 인쇄된 아이콘(수렁·위기·가속·증폭)이 있으면 상세에 이름을 쓰고,
            //  아래 키워드 설명에도 같은 이름을 넣는다(모바일 cardpeek·detailmodal 과 같은 규칙).
            List<string> iconNames = CardIcons.Names(d);
            if (d.Code == "40109" && CardHover.LiveGame != null)
            {
                if (CardHover.LiveGame.W72PurePowerCrisis() && !iconNames.Contains("위기")) iconNames.Add("위기");
                if (CardHover.LiveGame.W72PurePowerAmplify() > 0 && !iconNames.Contains("증폭")) iconNames.Add("증폭");
            }
            if (iconNames.Count > 0)
            {
                var iconLine = new TextBlock { Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap };
                iconLine.Inlines.Add(new Run("아이콘  ") { Foreground = Theme.Dim, FontSize = 13, FontWeight = FontWeights.Bold });
                iconLine.Inlines.Add(new Run(string.Join(" · ", iconNames)) { Foreground = Theme.Purple, FontSize = 14, FontWeight = FontWeights.Bold });
                _info.Children.Add(iconLine);
            }

            // 장착 카드가 능력치를 올려 주면 눈에 띄게 — 모바일 statBonusHtml 과 같은 규칙(장착 카드의 인쇄 +N,
            // 보드에 붙기 전 호버·덱 빌더에서도 보인다. 본문 바로 아래·키워드 설명 위).
            if (d.Kind == CardType.Attachment && (d.Atk != 0 || d.Sch != 0))
            {
                var parts = new List<string>();
                if (d.Atk != 0) parts.Add((d.Atk > 0 ? "+" : "") + d.Atk + " 공격");
                if (d.Sch != 0) parts.Add((d.Sch > 0 ? "+" : "") + d.Sch + " 암약");
                var boost = new TextBlock { Margin = new Thickness(0, 10, 0, 0) };
                RichText.Fill(boost, string.Join(" · ", parts), 17, Theme.Gold, Theme.Gold, CardHover.CurrentForm);
                _info.Children.Add(boost);
            }

            // 플레이버는 카드 효과 바로 밑에 작고 기울임체로
            AddFlavor(d, 14);

            // ★ 부스트 — 별 부스트 효과가 실제로 있는 카드(조우 카드 등)는 어느 상세 팝업에서도 보여 준다(2026-12-31).
            // 부스트로 공개된 카드에서만 보여 주던 v1.8.3 조건을 일반 호버 상세까지 넓혔다(모바일 cardpeek 과 같은 규칙).
            string boostText = d.BoostText ?? "";
            // "[star] <b>부스트</b>: …"로 시작하는 카드(엘렉트라·저스티스 조우)는 부스트 문구가 본문에도 들어 있어
            // 머리말과 겹친다 — 본문에 이미 같은 문구가 있으면 따로 붙이지 않는다(모바일 boostStarHtml 과 같은 판정).
            if (System.Text.RegularExpressions.Regex.IsMatch(boostText, @"^\s*\[star\]\s*<b>\s*부스트\s*</b>", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                string stripped = System.Text.RegularExpressions.Regex.Replace(boostText, @"^\s*\[star\]\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                stripped = System.Text.RegularExpressions.Regex.Replace(stripped, @"^\s*<b>\s*부스트\s*</b>\s*:?\s*", "");
                string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(
                    System.Text.RegularExpressions.Regex.Replace((s ?? "").Replace("[star]", ""), "<[^>]*>", " "), @"\s+", " ").Trim();
                if (Plain(d.Text).Contains(Plain(stripped))) boostText = "";
            }
            if ((CardHover.ShowBoostSection || Game.HasBoostStarEffect(d)) && !string.IsNullOrEmpty(boostText))
            {
                var head = Theme.Txt("★ 부스트", 14, Theme.Gold, true);
                head.Margin = new Thickness(0, 10, 0, 0);
                _info.Children.Add(head);
                var bt = new TextBlock { Margin = new Thickness(0, 3, 0, 0) };
                RichText.Fill(bt, boostText, 14.5, Theme.Text, Theme.Gold, CardHover.CurrentForm);
                _info.Children.Add(bt);
            }

            var keys = RichText.KeywordsOf(d.Text);
            foreach (string ic in iconNames) if (!keys.Contains(ic)) keys.Add(ic);
            var kb = RichText.KeywordBlock(keys, 13.5);
            if (kb != null)
            {
                var box = new Border
                {
                    Background = Theme.Alpha(Theme.PanelBg2, 0.9),
                    BorderBrush = Theme.Line,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 10, 0, 0),
                    Child = kb
                };
                _info.Children.Add(box);
            }

            AddStatusLine(card);
        }

        /// <summary>
        /// v1.9.13 — 아이언맨 손패 표기. 인게임에서 그 영웅을 조종 중이면 기술 업그레이드 수를 더한
        /// 최종 손패 크기(예: `4`)를, 그 밖에서는 `1~7` 처럼 기본~최대만 짧게 보여 준다.
        /// </summary>
        private static string IronManHandText(string code)
        {
            Game live = CardHover.LiveGame;
            if (live != null)
            {
                int idx = CardHover.LiveViewIndex;
                if (idx >= 0 && idx < live.Players.Count)
                {
                    PlayerState p = live.Players[idx];
                    if (p.HeroDef != null && p.HeroDef.Code == code) return p.HeroHandSize.ToString();
                }
                if (live.HeroDef != null && live.HeroDef.Code == code)
                    return live.HeroHandSize.ToString();
            }
            return "1~7";
        }

        /// <summary>일상/히어로 효과 한 칸 — 메뉴에서는 둘 다 파란 제목, 인게임에서는 지금 폼만 컬러.</summary>
        private void AddIdentitySection(bool current, string header, string stats, string text, string code)
        {
            // current=true 로 넘어온 면은 항상 밝게 — 인게임에서 반대 면만 흐리게 한다.
            // (메뉴 등에서는 호출 쪽이 두 면 모두 current=true 로 넘긴다.)
            bool inGame = CardHover.InGame && CardHover.CurrentForm != null;
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            var name = Theme.Txt(header, 15.5, inGame && !current ? Theme.Text : Theme.Blue, true);
            if (inGame && !current) name.Opacity = 0.6;
            head.Children.Add(name);
            var st = Theme.Txt("  " + stats, 12.5, inGame && !current ? Theme.Dim : Theme.Dim);
            if (inGame && !current) st.Opacity = 0.6;
            head.Children.Add(st);
            _info.Children.Add(head);

            var tb = new TextBlock { Margin = new Thickness(0, 4, 0, 0) };
            RichText.Fill(tb, text, 14.5, Theme.Text, Theme.Gold,
                inGame && current ? CardHover.CurrentForm : (Form?)(header.StartsWith("히어로") ? Form.Hero : Form.AlterEgo));
            tb.FontWeight = FontWeights.Bold;
            tb.Opacity = !inGame || current ? 1.0 : 0.45;
            _info.Children.Add(tb);

            // v3.17.20 — 폼 카드에 인쇄된 아이콘(아크엔젤 42001c 가속)도 이름과 키워드 설명으로 보여 준다.
            CardDef fd = null;
            try { fd = CardDatabase.Get(code); } catch { }
            List<string> iconNames = fd != null ? CardIcons.Names(fd) : new List<string>();
            if (iconNames.Count > 0)
            {
                var iconLine = new TextBlock { Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
                iconLine.Inlines.Add(new Run("아이콘  ") { Foreground = Theme.Dim, FontSize = 12, FontWeight = FontWeights.Bold });
                iconLine.Inlines.Add(new Run(string.Join(" · ", iconNames)) { Foreground = Theme.Purple, FontSize = 13, FontWeight = FontWeights.Bold });
                if (inGame && !current) iconLine.Opacity = 0.45;
                _info.Children.Add(iconLine);
            }

            var keys = RichText.KeywordsOf(text);
            foreach (string ic in iconNames) if (!keys.Contains(ic)) keys.Add(ic);
            var kb = RichText.KeywordBlock(keys, 13);
            if (kb != null) _info.Children.Add(kb);
        }

        private void AddFlavor(CardDef d, double size)
        {
            var fl = RichText.FlavorBlock(d.Flavor, size - 1.5);
            if (fl != null) _info.Children.Add(fl);
        }

        /// <summary>
        /// 카드 종류 줄 — "동료 · 비용 3 · 어벤져, 신비".
        /// v1.8.6 — 카드 종류가 적힌 줄 옆에 특성(Traits)을 같은 폰트로 붙인다(모든 카드).
        /// </summary>
        private static string Subtitle(Card card)
        {
            CardDef d = card.Def;
            string traits = Game.TraitsText(d);
            // 하수인 상세 팝업에는 "하수인 · 공격 ~ HP" 줄을 두지 않는다(v1.8.1) — 특성만 남는다.
            if (d.Kind == CardType.Minion) return traits;
            string s = d.TypeName;
            if (d.Cost >= 0) s += " · 비용 " + d.Cost;
            if (!string.IsNullOrEmpty(traits)) s += " · " + traits;
            return s;
        }

        private void AddStatusLine(Card card)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            bool any = false;
            if (card.Stunned) { sp.Children.Add(Theme.Pill("기절", Theme.Purple)); any = true; }
            if (card.Confused) { sp.Children.Add(Theme.Pill("혼란", Theme.Blue)); any = true; }
            if (card.Tough) { sp.Children.Add(Theme.Pill("강인함", Theme.Green)); any = true; }
            if (card.Counters > 0 && card.Zone == Zone.Play) { sp.Children.Add(Theme.Pill((string.IsNullOrEmpty(card.Def.CounterName) ? "카운터" : card.Def.CounterName) + " " + card.Counters, Theme.Gold)); any = true; }   // v1.8.5 — 필드에 있을 때만
            // v3.16.14 — 다목적 카운터 · 슈트 위협
            int w91AllPurpose = CardHover.LiveGame != null ? CardHover.LiveGame.W91AllPurposeCount(card) : 0;
            if (w91AllPurpose > 0 && card.Zone == Zone.Play) { sp.Children.Add(Theme.Pill("다목적 카운터 " + w91AllPurpose, Theme.Gold)); any = true; }
            if (card.Def != null && (card.Def.Code == "50035a" || card.Def.Code == "50035b") && card.Threat > 0 && card.Zone == Zone.Play) { sp.Children.Add(Theme.Pill("슈트 위협 " + card.Threat, Theme.Purple)); any = true; }
            if (card.Exhausted) { sp.Children.Add(Theme.Pill("소진", Theme.Dim)); any = true; }
            if (any) _info.Children.Add(sp);
        }
    }
}
