using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// 카드 효과문 서식 처리.
    /// · &lt;b&gt; / &lt;i&gt; 태그를 실제 굵기/기울임으로 바꾼다.
    /// · &lt;hero&gt; / &lt;alter&gt; 로 폼별 효과를 나누고, 지금 폼이 아닌 쪽은 흐리게 보여 준다.
    ///   태그가 없는 카드(대부분의 배반)는 "공개될 때 (일상)/(히어로)" 머리말 줄을 보고
    ///   같은 태그 구간으로 바꿔서(TagFormSections) 같은 흐림 처리를 받게 한다.
    /// · 난입·반응·행동·자원 같은 타이밍 키워드, '히어로 형태 전용.', '+3 공격' 같은 핵심 수치는 크게 강조한다.
    /// · [mental] 같은 영문 자원 표기를 공식 한글(육체/정신/에너지/만능)로 바꾼다.
    /// · v1.8.3 — [[특성]] 은 볼드+조금 크게, 키워드(위기·보복·쇄도 등)는 색을 입히고, ★ 는 노란색.
    /// </summary>
    public static class RichText
    {
        /// <summary>타이밍 키워드 — 볼드 + 본문보다 큰 글자.</summary>
        private static readonly string[] Timing =
        {
            "강제 난입", "강제 반응", "히어로 난입", "일상 난입", "히어로 행동", "일상 행동",
            "난입", "반응", "행동", "방해", "자원", "공개될 때", "격파될 때", "셋업"
        };

        /// <summary>
        /// 상태이상·키워드 설명 — 한국어 정발판 기준(v1.8.3, 나무위키 키워드 문서 대조).
        /// </summary>
        private static readonly string[][] Glossary =
        {
            new[] { "기절", "다음번 공격을 할 수 없습니다. 암약은 막지 못합니다. (공격 대신 기절이 제거됩니다)" },
            new[] { "혼란", "빌런은 다음 암약을, 아군은 다음 저지를 취소합니다. (해당 행동 대신 혼란이 제거됩니다)" },
            new[] { "강인함", "다음에 받는 피해를 1회 모두 막습니다. (그 피해를 받는 대신 강인함 상태가 제거됩니다)" },
            new[] { "경호", "이 하수인과 교전하는 동안에는 빌런을 공격할 수 없습니다." },   // v1.9.7 — 괄호 부연 삭제
            new[] { "제한", "플레이어당 제한 카드는 최대 2장입니다." },
            new[] { "보복", "이 캐릭터가 공격받은 뒤, 공격한 캐릭터에게 피해를 줍니다. (피해를 입지 않았더라도 발동합니다)" },
            new[] { "압살", "동료나 하수인이 받은 초과 피해가 플레이어(또는 빌런)에게 들어옵니다." },
            new[] { "관통", "공격 전에 대상의 강인함 상태 카드를 먼저 제거한 뒤 피해를 줍니다." },
            new[] { "원거리", "이 공격은 반격(보복)을 무시합니다." },
            new[] { "과잉", "동료나 하수인이 받은 초과 피해가 플레이어(또는 빌런)에게 들어옵니다." },
            new[] { "돌진", "이 공격은 압살을 얻습니다. (공격이 끝나면 이 카드를 버립니다)" },
            new[] { "방해", "이 카드가 공개될 때, 이곳에 방해 X(플레이어 수만큼)만큼 위협을 놓습니다." },
            new[] { "위기", "플레이 영역에 위기 아이콘이 있는 카드가 있는 동안, 플레이어 카드로는 메인 음모의 위협을 제거할 수 없습니다. (조우 카드의 능력은 영향받지 않습니다)" },
            new[] { "가속", "빌런 단계 1단계에, 플레이 영역의 가속 아이콘 1개마다 메인 음모에 위협 +1." },
            // v1.9.10 — 표기를 '수렁' 하나로 통일한다(하자드·해저드 표현 삭제).
            // v3.8.4 — 원작 RRG: 수렁 아이콘 1개마다 플레이어 **한 명**에게 조우 카드 +1장(플레이어마다가 아니다). 산 플레이어부터 순서대로.
            new[] { "수렁", "빌런 단계 3단계에, 플레이 영역의 수렁 아이콘 1개마다 플레이어 한 명에게 조우 카드 +1장(선 플레이어부터 순서대로)." },
            new[] { "신속", "이 하수인이 히어로와 교전한 뒤 곧바로 공격합니다." },
            new[] { "쇄도", "이 카드가 공개되면 조우 덱에서 카드를 1장 더 공개합니다." },
            new[] { "승리", "해결되어 버려질 때 버린 더미 대신 승점 구역에 놓습니다." },
            new[] { "증폭", "플레이 영역에 있는 증폭 아이콘 1개마다, 적이 활성화할 때 공개하는 부스트 카드의 부스트 아이콘이 +1 됩니다." },
            // v1.9.0 — 레드 스컬의 부상에서 추가된 키워드
            new[] { "영속", "이 카드는 플레이를 떠날 수 없습니다. (캠페인 전용 강화)" },
            new[] { "선동", "이 카드가 공개될 때 메인 음모에 위협을 X만큼 놓습니다." },
            new[] { "순찰", "이 하수인과 교전하는 동안에는 메인 음모를 저지할 수 없습니다." },
            // v1.8.9 — 간접 피해 키워드 설명(공식 룰)
            new[] { "간접 피해", "피해를 받는 플레이어가 자신이 조종하는 캐릭터들에게 나누어 받는 피해입니다." },
            new[] { "확고", "기절하거나 혼란 상태가 될 수 없습니다." },
        };

        private static readonly Regex Token =
            new Regex("(<b>|</b>|<i>|</i>|<alter>|</alter>|<hero>|</hero>|\\[\\[[^\\]\\n]+\\]\\]|\\[[a-z_]+\\]|\\{\\{[a-z]+\\}\\})", RegexOptions.Compiled);

        /// <summary>본문에 색을 입히는 키워드 — 긴 것부터(경호·강인함이 다른 단어에 먹히지 않게).</summary>
        private static readonly Regex Keyword =
            new Regex("(강제\\s?난입|강제\\s?반응|공개될\\s?때|격파될\\s?때|간접\\s?피해|강인함|경호|신속|보복|돌진|관통|압살|원거리|과잉|쇄도|승리|흥분|위기|가속|방해|증폭|수렁)", RegexOptions.Compiled);

        private static readonly Regex TraitToken = new Regex(@"\[\[([^\]\n]+)\]\]", RegexOptions.Compiled);

        /// <summary>카드 효과문을 화면용으로 다듬는다(수렁·가속·위기는 키워드로).</summary>
        public static string Normalize(string markup)
        {
            if (string.IsNullOrEmpty(markup)) return markup;
            string s = markup;
            // 자원 토큰은 접지 않고 아이콘을 개수만큼 나란히 보여 준다(2026-12-15). 빈 괄호만 지운다.
            s = CardText.Clean(s);
            s = Regex.Replace(s, @"\s*<i>\((?:수렁|하자드|해저드) 아이콘:[^)]*\)</i>", " {{hazard}}");
            s = Regex.Replace(s, @"\s*<i>\(가속 아이콘:[^)]*\)</i>", " {{accel}}");
            s = Regex.Replace(s, @"\s*<i>\(위기 아이콘:[^)]*\)</i>", " {{crisis}}");
            // b/i/alter/hero 외 태그 정규화(2026-12-17 태그 노출 전면 수정) —
            // 한글 본문은 <b>/<i> 뿐이지만 <span class="icon-star">·<p>·<hr />·
            // <b class="card-traits">·<em> 같은 태그가 섞여 오면 날것으로 보였다.
            s = Regex.Replace(s, @"<(/?)(?:strong|b)(?:\s[^>]*)?>", "<$1b>", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<(/?)(?:em|i)(?:\s[^>]*)?>", "<$1i>", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"<(?:br|hr|/p)(?:\s[^>]*)?/?>", "\n", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"</?(?!b>|/b>|i>|/i>|alter>|/alter>|hero>|/hero>)[a-z][^>]*>", " ", RegexOptions.IgnoreCase);
            return TagFormSections(s);
        }

        /// <summary>
        /// 폼별 효과 머리말 줄 — "&lt;b&gt;공개될 때 (일상)&lt;/b&gt;:" · "&lt;b&gt;강제 반응 (히어로)&lt;/b&gt;:" ·
        /// 태그 없는 "공개될 때(일상):"(50176). 줄 맨 앞에서 시작하는 것만 구간 시작으로 본다.
        /// </summary>
        private static readonly Regex FormHeaderLine =
            new Regex(@"^\s*(?:<b>[^<\n]{0,24}\((일상|히어로)\)</b>|공개될 때\s?\((일상|히어로)\))\s*:", RegexOptions.Compiled);

        /// <summary>폼과 무관한 새 능력 줄 — "&lt;b&gt;강제 반응&lt;/b&gt;:" 처럼 볼드 머리말 + 콜론으로 시작한다.</summary>
        private static readonly Regex AbilityLine =
            new Regex(@"^\s*<b>[^<\n]+</b>\s*:", RegexOptions.Compiled);

        /// <summary>한 줄을 통째로 차지하는 키워드 — 폼 구간 뒤에 오면 폼과 무관한 공통 효과다(예: 쇄도.).</summary>
        private static readonly Regex KeywordLine =
            new Regex(@"^\s*(?:<b>)?(?:쇄도|위기|가속|수렁|증폭|선동|방해|승리|흥분|경호|순찰|신속|보복|강인함|★)(?:</b>)?(?:\s+\d+)?\.?\s*$", RegexOptions.Compiled);

        /// <summary>
        /// 태그 없이 머리말로만 나뉜 일상/히어로 효과를 &lt;alter&gt;/&lt;hero&gt; 구간으로 바꾼다.
        /// 데이터의 래퍼 태그는 2026-12-17(UX 2차 섹션 5)에 전부 제거했고, 이제 모든
        /// "공개될 때 (일상)/(히어로)" 카드가 머리말 텍스트만으로 이 경로를 탄다.
        /// 구간은 머리말 줄에서 시작해 다음 폼 머리말·새 능력 줄·키워드 줄 앞에서 끝나고,
        /// 그 밖의 줄(구간 앞의 "쇄도." 등)은 폼과 무관하게 그대로 둔다.
        /// 이미 태그가 있는 본문은 손대지 않는다(중첩 방지 — 기존 구간 판별을 그대로 쓴다).
        /// </summary>
        private static string TagFormSections(string markup)
        {
            if (string.IsNullOrEmpty(markup)) return markup;
            if (markup.IndexOf("<alter>", StringComparison.Ordinal) >= 0
                || markup.IndexOf("<hero>", StringComparison.Ordinal) >= 0) return markup;
            if (markup.IndexOf("(일상)", StringComparison.Ordinal) < 0
                && markup.IndexOf("(히어로)", StringComparison.Ordinal) < 0) return markup;

            string[] lines = markup.Replace("\r\n", "\n").Split('\n');
            var sb = new StringBuilder();
            string open = null;   // 지금 열려 있는 구간 태그("alter"/"hero"), 없으면 null
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                Match m = FormHeaderLine.Match(line);
                if (m.Success)
                {
                    string form = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    string tag = form == "일상" ? "alter" : "hero";
                    if (open != null) sb.Append("</").Append(open).Append('>');
                    sb.Append('<').Append(tag).Append('>');
                    open = tag;
                }
                else if (open != null && (AbilityLine.IsMatch(line) || KeywordLine.IsMatch(line)))
                {
                    sb.Append("</").Append(open).Append('>');
                    open = null;
                }
                sb.Append(line);
                if (i < lines.Length - 1) sb.Append('\n');
            }
            if (open != null) sb.Append("</").Append(open).Append('>');
            return sb.ToString();
        }

        private static string IconKeywordText(string token)
        {
            switch (token)
            {
                case "hazard": return "수렁";
                case "accel": return "가속";
                case "crisis": return "위기";
                case "amplify": return "증폭";
                default: return "";
            }
        }

        /// <summary>'히어로 형태 전용.' 과 '+3 공격' 같은 핵심 수치.</summary>
        private static readonly Regex Emphasis =
            new Regex("(히어로 형태 전용\\.?|일상 형태 전용\\.?|[+＋]\\s?\\d+\\s?(?:공격|저지|방어|위협|체력|HP))", RegexOptions.Compiled);

        public static string ResKo(string type)
        {
            switch (type)
            {
                case "mental":
                case "metal":
                    return "정신";
                case "physical": return "육체";
                case "energy": return "에너지";
                case "wild": return "만능";
                default: return "";
            }
        }

        public static Brush ResBrush(string type)
        {
            switch (type)
            {
                case "mental":
                case "metal":
                    return Theme.Blue;
                case "physical": return Theme.Red;
                case "energy": return Theme.Gold;
                case "wild": return Theme.Purple;
                default: return Theme.Dim;
            }
        }

        /// <summary>
        /// 영문 자원 태그([mental] 등)와 [star] 를 한국어로 바꾼다 — 선택지·안내 문구·로그용.
        /// (카드 본문은 Fill 이 토큰 단위로 처리한다.)
        /// </summary>
        public static string KoTags(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string t = CardText.StripFormTags(s);   // <alter>/<hero> 래퍼가 선택지·로그에 날것으로 새지 않게 (UX 2차 섹션 5)
            t = Regex.Replace(t, @"</?(?:b|i|em|strong|span|p)(?:\s[^>]*)?>", "", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<(?:br|hr)(?:\s[^>]*)?/?>", " ", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"\[(mental|metal)\]", "정신");
            t = Regex.Replace(t, @"\[physical\]", "육체");
            t = Regex.Replace(t, @"\[energy\]", "에너지");
            t = Regex.Replace(t, @"\[wild\]", "만능");
            t = t.Replace("[per_hero]", "인당");
            t = t.Replace("[star]", "★");
            return t;
        }

        /// <summary>자원 목록을 아이콘 개수만큼 나란히 — '육체 · 육체' (×N 표기 폐지, 2026-12-15).</summary>
        public static string ResList(IEnumerable<string> res)
        {
            if (res == null) return "";
            var parts = new List<string>();
            foreach (string r in res)
            {
                string name = ResKo(r);
                if (name.Length > 0) parts.Add(name);
            }
            return string.Join(" · ", parts);
        }

        /// <summary>태그를 걷어 낸 순수 텍스트(로그·툴팁용).</summary>
        public static string Plain(string markup)
        {
            if (string.IsNullOrEmpty(markup)) return "";
            markup = Normalize(markup);   // b/i 외 태그(<span> 등)도 여기서 걷어 낸다
            var sb = new StringBuilder();
            foreach (string seg in Token.Split(markup))
            {
                if (seg == "<b>" || seg == "</b>" || seg == "<i>" || seg == "</i>") continue;
                if (seg == "<alter>" || seg == "</alter>" || seg == "<hero>" || seg == "</hero>") continue;
                if (seg.Length > 4 && seg[0] == '{' && seg[1] == '{' && seg[seg.Length - 1] == '}')
                {
                    sb.Append(IconKeywordText(seg.Substring(2, seg.Length - 4)));
                    continue;
                }
                if (seg.Length > 4 && seg[0] == '[' && seg[1] == '[' && seg[seg.Length - 1] == ']' && seg[seg.Length - 2] == ']')
                {
                    sb.Append(seg.Substring(2, seg.Length - 4));
                    continue;
                }
                if (seg.Length > 2 && seg[0] == '[' && seg[seg.Length - 1] == ']')
                {
                    sb.Append(IconText(seg.Substring(1, seg.Length - 2)));
                    continue;
                }
                sb.Append(seg);
            }
            return sb.ToString();
        }

        /// <summary>자원 토큰 → 확정 픽토그램 파일명(없으면 null).</summary>
        private static string ResFile(string token)
        {
            switch (token)
            {
                case "mental":
                case "metal": return "res_mental.png";
                case "physical": return "res_physical.png";
                case "energy": return "res_energy.png";
                case "wild": return "res_wild.png";
                default: return null;
            }
        }

        private static string IconText(string token)
        {
            switch (token)
            {
                case "mental":
                case "metal":        // 데이터 오타 방어(v1.8.2 검수)
                    return "정신";
                case "physical": return "육체";
                case "energy": return "에너지";
                case "wild": return "만능";
                case "per_hero": return "인당";
                case "star": return "★";
                default: return "";
            }
        }

        /// <summary>키워드 하나의 강조색 — 계열별로 구분한다. 방어 창 키워드 줄도 같은 색을 쓴다.</summary>
        public static Brush KeywordBrush(string kw)
        {
            switch (kw)
            {
                case "보복":
                case "돌진":
                case "관통":
                case "압살":
                case "원거리":
                case "과잉":
                    return Theme.Red;
                case "위기":
                case "가속":
                case "방해":
                case "쇄도":
                case "승리":
                case "흥분":
                case "증폭":
                case "수렁":
                case "방어 불가":
                    return Theme.Purple;
                case "제한":
                    return Theme.Text;   // v1.8.5 — '제한'은 흰색
                default:
                    return Theme.Gold;   // 강인함 · 경호 · 신속 · 기절
            }
        }

        /// <summary>TextBlock 에 서식 있는 효과문을 채운다.</summary>
        public static void Fill(TextBlock tb, string markup, double size, Brush fg = null, Brush accent = null, Form? form = null)
        {
            tb.Inlines.Clear();
            tb.FontFamily = Theme.Font;
            tb.FontSize = size;
            tb.Foreground = fg ?? Theme.Text;
            tb.TextWrapping = TextWrapping.Wrap;
            tb.LineHeight = Math.Round(size * 1.45);
            markup = Normalize(markup);
            if (string.IsNullOrWhiteSpace(markup)) return;

            bool bold = false, italic = false;
            Form? block = null;             // 지금 <hero>/<alter> 구간
            Brush accentBrush = accent ?? Theme.Gold;
            // 다른 폼 구간 흐림 — 영웅 카드 상세에서 비활성 폼 본문이 흰색·불투명도 0.45 인 것과 같은 표현
            // (CardHover.AddIdentitySection). 폰트는 위 Theme.Font 로 영웅 카드와 동일하다.
            Brush fadedBrush = Theme.Alpha(Theme.Text, 0.45);
            bool wroteAny = false;
            bool lastIsBreak = true;
            string lastText = "";           // 직전에 쓴 글자(따옴표 안 키워드에서 줄을 끊지 않으려고)

            foreach (string seg in Token.Split(markup))
            {
                if (seg.Length == 0) continue;
                if (seg == "<b>") { bold = true; continue; }
                if (seg == "</b>") { bold = false; continue; }
                if (seg == "<i>") { italic = true; continue; }
                if (seg == "</i>") { italic = false; continue; }
                // 폼별 효과는 새 줄에서 시작한다 — "공개될 때(일상)"과 "공개될 때(히어로)"가 붙지 않게.
                if (seg == "<alter>" || seg == "<hero>")
                {
                    if (wroteAny && !lastIsBreak)
                    {
                        tb.Inlines.Add(new LineBreak());
                        lastIsBreak = true;
                        lastText = "\n";
                    }
                    block = seg == "<alter>" ? Form.AlterEgo : Form.Hero;
                    continue;
                }
                if (seg == "</alter>" || seg == "</hero>") { block = null; continue; }

                // 지금 폼과 다른 폼 구간은 영웅 카드 비활성 폼처럼 흰색 45% 로 흐리게(머리말·키워드·자원 색도 함께)
                bool faded = form.HasValue && block.HasValue && block.Value != form.Value;
                Brush baseFg = faded ? fadedBrush : (fg ?? Theme.Text);

                if (seg.Length > 4 && seg[0] == '{' && seg[1] == '{' && seg[seg.Length - 1] == '}')
                {
                    string tok = seg.Substring(2, seg.Length - 4);
                    string word = IconKeywordText(tok);
                    if (word.Length == 0) continue;
                    tb.Inlines.Add(new Run(word)
                    {
                        FontWeight = FontWeights.Bold,
                        FontSize = Math.Round(size * 1.12, 1),
                        Foreground = faded ? fadedBrush : Theme.Red
                    });
                    wroteAny = true;
                    lastIsBreak = false;
                    lastText = word;
                    continue;
                }

                // [[특성]] — 대괄호를 떼고 볼드 + 조금 크게(v1.8.3)
                if (seg.Length > 4 && seg[0] == '[' && seg[1] == '[' && seg[seg.Length - 1] == ']' && seg[seg.Length - 2] == ']')
                {
                    string word = seg.Substring(2, seg.Length - 4);
                    tb.Inlines.Add(new Run(word)
                    {
                        FontWeight = FontWeights.Bold,
                        FontSize = Math.Round(size * 1.12, 1),
                        Foreground = faded ? fadedBrush : Theme.Gold
                    });
                    wroteAny = true;
                    lastIsBreak = false;
                    lastText = word;
                    continue;
                }

                if (seg.Length > 2 && seg[0] == '[' && seg[seg.Length - 1] == ']')
                {
                    string tok = seg.Substring(1, seg.Length - 2);

                    // v1.9.5 — 자원 표기 앞에 확정 픽토그램(src_res/res_*.png)을 폰트 크기에 맞춰 인라인으로 넣는다.
                    string file = ResFile(tok);
                    if (file != null)
                    {
                        Image icon = UiAssets.Icon("res/" + file, Math.Round(size * 1.08, 1));
                        if (icon != null)
                        {
                            icon.Margin = new Thickness(0, 0, 1, 0);
                            icon.Opacity = faded ? 0.45 : 1.0;
                            tb.Inlines.Add(new InlineUIContainer(icon) { BaselineAlignment = BaselineAlignment.Center });
                        }
                    }

                    var run = new Run(IconText(tok))
                    {
                        FontWeight = FontWeights.Bold,
                        Foreground = faded ? fadedBrush : ResBrush(tok)
                    };
                    if (tok == "star")
                    {
                        run.Foreground = faded ? fadedBrush : Theme.Gold;   // ★ 노란색
                        run.FontSize = Math.Round(size * 1.18, 1);
                    }
                    tb.Inlines.Add(run);
                    wroteAny = true;
                    lastIsBreak = false;
                    lastText = run.Text;
                    continue;
                }

                // 줄바꿈은 LineBreak 로 나눈다.
                string[] lines = seg.Replace("\r\n", "\n").Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i > 0) { tb.Inlines.Add(new LineBreak()); lastIsBreak = true; lastText = "\n"; }
                    if (lines[i].Length == 0) continue;

                    string kw = bold ? TimingMatch(lines[i]) : null;
                    foreach (string piece in Emphasis.Split(lines[i]))
                    {
                        if (piece.Length == 0) continue;
                        bool emph = Emphasis.Match(piece).Value == piece;

                        if (kw != null)
                        {
                            // 타이밍 키워드: 굵게 + 본문보다 크게 + 강조색.
                            // 카드 한 장 안에서 머리말이 본문에 붙어 있으면 새 줄에서 시작한다.
                            // v3.15.5 — 큰따옴표뿐 아니라 **작은따옴표** 안의 머리말도 붙여 둔다.
                            //   (질서와 혼돈: "'<b>공개될 때</b>' 으로 …" — 따옴표 앞에서 줄이 끊겼다.)
                            string lastTail = (lastText ?? "").TrimEnd();
                            if (wroteAny && !lastIsBreak && lines[i].TrimStart().StartsWith(kw, StringComparison.Ordinal)
                                && !lastTail.EndsWith("\"", StringComparison.Ordinal)
                                && !lastTail.EndsWith("'", StringComparison.Ordinal))
                            {
                                tb.Inlines.Add(new LineBreak());
                                lastIsBreak = true;
                            }
                            var run = new Run(piece)
                            {
                                FontStyle = italic ? FontStyles.Italic : FontStyles.Normal,
                                FontWeight = FontWeights.Bold,
                                FontSize = Math.Round(size * 1.18, 1),
                                Foreground = faded ? fadedBrush : accentBrush
                            };
                            tb.Inlines.Add(run);
                            wroteAny = true;
                            lastIsBreak = false;
                            lastText = piece;
                            continue;
                        }

                        if (emph)
                        {
                            // '히어로 형태 전용.' · '+3 공격' — 가장 눈에 띄게
                            var run = new Run(piece)
                            {
                                FontStyle = italic ? FontStyles.Italic : FontStyles.Normal,
                                FontWeight = FontWeights.Bold,
                                FontSize = Math.Round(size * 1.22, 1),
                                Foreground = faded ? fadedBrush : Theme.Gold
                            };
                            tb.Inlines.Add(run);
                            wroteAny = true;
                            lastIsBreak = false;
                            lastText = piece;
                            continue;
                        }

                        if (bold)
                        {
                            var run = new Run(piece)
                            {
                                FontStyle = italic ? FontStyles.Italic : FontStyles.Normal,
                                FontWeight = FontWeights.Bold,
                                Foreground = faded ? fadedBrush : (fg ?? Theme.Text)
                            };
                            tb.Inlines.Add(run);
                            wroteAny = true;
                            lastIsBreak = false;
                            lastText = piece;
                            continue;
                        }

                        // 일반 본문 — 키워드와 ★ 에 색을 입힌다(v1.8.3).
                        var styleFlag = italic ? FontStyles.Italic : FontStyles.Normal;
                        foreach (string part in Keyword.Split(piece))
                        {
                            if (part.Length == 0) continue;
                            bool isKw = Keyword.Match(part).Value == part;
                            if (isKw)
                            {
                                tb.Inlines.Add(new Run(part)
                                {
                                    FontStyle = styleFlag,
                                    FontWeight = FontWeights.Bold,
                                    Foreground = faded ? fadedBrush : KeywordBrush(part.Trim())
                                });
                            }
                            else if (part.IndexOf('★') >= 0)
                            {
                                // ★ 는 노란색으로(v1.8.3) — 나머지 글자는 그대로.
                                int idx = 0;
                                while (idx < part.Length)
                                {
                                    int star = part.IndexOf('★', idx);
                                    if (star < 0)
                                    {
                                        tb.Inlines.Add(new Run(part.Substring(idx)) { Foreground = baseFg, FontStyle = styleFlag });
                                        break;
                                    }
                                    if (star > idx)
                                        tb.Inlines.Add(new Run(part.Substring(idx, star - idx)) { Foreground = baseFg, FontStyle = styleFlag });
                                    tb.Inlines.Add(new Run("★")
                                    {
                                        Foreground = faded ? fadedBrush : Theme.Gold,
                                        FontWeight = FontWeights.Bold,
                                        FontSize = Math.Round(size * 1.12, 1)
                                    });
                                    idx = star + 1;
                                }
                            }
                            else
                            {
                                tb.Inlines.Add(new Run(part) { Foreground = baseFg, FontStyle = styleFlag });
                            }
                            wroteAny = true;
                            lastIsBreak = false;
                            lastText = part;
                        }
                    }
                }
            }
        }

        private static string TimingMatch(string text)
        {
            string t = text.Trim();
            foreach (string kw in Timing)
                if (t.IndexOf(kw, StringComparison.Ordinal) >= 0) return kw;
            return null;
        }

        /// <summary>
        /// 일반 단어로도 쓰이는 키워드의 판정 패턴(2026-12-18 오부착 수정).
        /// 제한=1회 제한·덱당 제한, 승리=승리합니다, 순찰=하이드라 순찰 세트명,
        /// 위기=카드명(하프월드의 위기), 관통 피해=압살, 돌진=카드명은 키워드가 아니다.
        /// 모바일 app.js/menu.js KEYWORD_PATTERN 과 같은 규칙을 유지한다.
        /// </summary>
        private static readonly Dictionary<string, Regex> KeywordPattern = new Dictionary<string, Regex>
        {
            { "제한", new Regex(@"(^|[.|]\s*)제한\.|제한 카드|제한 키워드|제한을 얻", RegexOptions.Compiled) },
            { "승리", new Regex(@"승리\s*-?\d|승리 영역|승리 표시", RegexOptions.Compiled) },
            { "순찰", new Regex(@"순찰\.|순찰을|순찰 키워드|순찰,|경호와 순찰|순찰도", RegexOptions.Compiled) },
            { "위기", new Regex(@"위기(?=[\s.,)]|$)", RegexOptions.Compiled) },
            { "관통", new Regex(@"관통을|관통과|관통도|관통,|관통·|관통 중|관통 공격", RegexOptions.Compiled) },
            { "돌진", new Regex(@"돌진\.|돌진을 얻|돌진 키워드", RegexOptions.Compiled) },
        };

        /// <summary>효과문에 등장하는 설명이 필요한 키워드 목록.</summary>
        public static List<string> KeywordsOf(string markup)
        {
            var list = new List<string>();
            string plain = Plain(markup);
            if (plain.Length == 0) return list;
            foreach (string[] row in Glossary)
            {
                bool hit = KeywordPattern.TryGetValue(row[0], out Regex pat)
                    ? pat.IsMatch(plain)
                    : plain.IndexOf(row[0], StringComparison.Ordinal) >= 0;
                if (hit && !list.Contains(row[0])) list.Add(row[0]);
            }
            return list;
        }

        public static string Describe(string keyword)
        {
            foreach (string[] row in Glossary)
                if (row[0] == keyword) return row[1];
            return "";
        }

        /// <summary>키워드 설명 블록(효과문 아래에 붙인다).</summary>
        public static UIElement KeywordBlock(IEnumerable<string> keywords, double size)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            bool any = false;
            foreach (string kw in keywords)
            {
                string desc = Describe(kw);
                if (desc.Length == 0) continue;
                any = true;
                var line = new WrapPanel { Margin = new Thickness(0, 1, 0, 1) };
                var name = Theme.Txt(kw, size * 0.92, KeywordBrush(kw), true);
                name.Margin = new Thickness(0, 0, 6, 0);
                line.Children.Add(name);
                var d = Theme.Txt(desc, size * 0.92, Theme.Dim);
                line.Children.Add(d);
                sp.Children.Add(line);
            }
            return any ? sp : null;
        }

        /// <summary>플레이버 텍스트 — 카드 효과 아래에 작고 기울임체로.</summary>
        public static UIElement FlavorBlock(string flavor, double size)
        {
            if (string.IsNullOrWhiteSpace(flavor)) return null;
            var t = new TextBlock
            {
                Text = Plain(flavor),
                FontFamily = Theme.Font,
                FontSize = size,
                FontStyle = FontStyles.Italic,
                Foreground = Theme.Alpha(Theme.Dim, 0.95),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = Math.Round(size * 1.45),
                Margin = new Thickness(0, 0, 0, 0)
            };
            var bar = new Border
            {
                BorderBrush = Theme.Alpha(Theme.Line, 0.9),
                BorderThickness = new Thickness(2, 0, 0, 0),
                Padding = new Thickness(8, 0, 0, 0),
                Margin = new Thickness(0, 10, 0, 0),
                Child = t
            };
            return bar;
        }
    }
}
