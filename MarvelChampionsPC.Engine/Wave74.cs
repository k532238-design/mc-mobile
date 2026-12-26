using System;
using System.Collections.Generic;
using System.Linq;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.16.3 (Wave 7-4) — X-23 · 데드풀 영웅 팩과 'Pool 성향의 규칙 본체.
    ///
    ///  · <b>X-23</b>(43001a): 피해를 받을 때마다 준비된다(단계당 1회). 셋업으로 X-23의 발톱(43002, 영속)을
    ///    플레이 영역에 놓고, 발톱을 소진하며 피해 2점을 받아 공격 +2를 얻는다. 허니 배저(43003)도
    ///    피해를 받으면 X-23을 준비시킨다.
    ///  · <b>데드풀</b>(44001a): 패배 대신 체력 다이얼 1로 일상 형태가 되고 메인 음모에 가속 토큰 1개를 놓는다.
    ///  · <b>Pool 성향</b>: 다섯 번째 성향. 'Pool 카드는 결과 피해가 없고 대신 위기·가속·증폭·수렁 아이콘을
    ///    갖는다. 이 게임에서 'Pool 성향 덱을 쓰면 셋업 때 무한 데드풀들의 위기(44037) 1장을 조우 덱에
    ///    섞고 드레드풀 모듈러 세트는 따로 빼 둔다(44037 이 나오면 그때 섞는다).
    ///  · <b>돌격(Assault)</b>: 돌격이 있는 음모에 기본 저지를 하면 THW 대신 ATK 를 쓴다.
    ///  · <b>연결(Linked)</b>: 덱에 넣지 못하고 셋업 때 따로 빼 두는 전문화 업그레이드 4장(43034~43037).
    ///
    /// 카드별 효과는 Wave74Cards.cs, 등록은 Cards/Handlers/Wave74Handlers.cs.
    /// </summary>
    public sealed partial class Game
    {
        // ══════════════════════════════════════════════ 신원 · 공용 판정

        public bool IsX23Hero => HeroDef != null && HeroDef.Code == "43001a";
        public bool IsDeadpoolHero => HeroDef != null && HeroDef.Code == "44001a";

        /// <summary>허니 배저 동료(43003)가 이 플레이어의 플레이 영역에 있는가.</summary>
        public Card W74HoneyBadger => AllPlay.FirstOrDefault(c => c != null && c.Def != null && c.Def.Code == "43003");   // 구간41 E8 — 다른 플레이어 조종 포함

        /// <summary>아이덴티티 인쇄 본문이 지금 무효인가(44035 타불라 라사 16 · 구간42 E5 44040 공격 범위).</summary>
        public bool W74IdentityTextBlanked => Identity != null && IsTextBlanked(Identity);

        /// <summary>
        /// 플레이 영역의 [crisis] 아이콘 수 — 위기 아이콘은 카드마다 1개다.
        /// (PlayerSideScheme 44024 는 위기·가속·증폭·수렁 네 아이콘을 모두 갖는다.)
        /// </summary>
        // 웨이브7 감사 B — 데이터에 빠진 위기 아이콘 보정(40087·40146·40168a/b)도 센다.
        // (cards.json에 crisis를 넣으면 이중 계산되므로 코드 보정으로 통일 — 40202 증폭과 같은 택일.)
        // 구간11 재검수 C — 다른 시간대 위기 아이콘은 세지 않는다(Active 시간대 기준).
        public int W74CrisisIconCount => CardsInPlay().Count(d => d.Def != null && KangCardInActiveZone(d) && !W81SchemeIconsLost(d) &&
            (d.Def.Crisis || W72SchemeCrisisDataFix(d)));

        /// <summary>
        /// 44017 긁힌 것도 아님 · 44019 · 44021 · 44023 · 44052 · 44055 가 세는 아이콘 수
        /// ([crisis] + [acceleration] + [amplify] + [hazard]).
        /// FAQ — 가속 **토큰**은 가속 **아이콘**이 아니다(따로 센다).
        /// </summary>
        public int W74IconCount => W74CrisisIconCount + AccelIconsInPlay() + AmplifyIconsInPlay() + HazardIconsInPlay();

        /// <summary>메인 음모 위 가속 토큰 수. 케이블·몽타주·기 빨리는 성격이 읽는다.
        /// 구간11 재검수 B — 캉 2B 토큰은 메인 음모 위 토큰이 아니다.</summary>
        public int W74AccelTokens => Kang2BInPlay ? 0
            : IsTowerDefense ? TdAccelTotal : Math.Max(0, MainAccel);

        // ══════════════════════════════════════════════ 셋업

        /// <summary>
        /// 셋업 — X-23의 발톱(영속) · 연결(전문화) 4장 따로 빼 두기 · 'Pool 성향이면 무한 데드풀들의 위기
        /// 1장을 조우 덱에 섞고 드레드풀 세트를 따로 빼 두기.
        /// </summary>
        public void W74HeroSetup(PlayerState player)
        {
            if (player == null || player.HeroDef == null) return;
            using (As(player))
            {
                if (HeroDef.Code == "43001a")
                {
                    if (!Play.Any(c => c.Def != null && c.Def.Code == "43002"))
                    {
                        Card claws = NewCard("43002");
                        claws.Zone = Zone.Play;
                        Play.Add(claws);
                        Say("셋업: X-23의 발톱(43002)을 플레이 영역에 놓습니다. (영속)");
                    }
                }
                // 연결(Linked) — 특수 훈련(43021)을 덱에 넣은 플레이어라면 전문화 업그레이드를 따로 빼 둔다.
                if (Deck.Any(c => c.Def != null && c.Def.Code == "43021") || Play.Any(c => c.Def != null && c.Def.Code == "43021"))
                    W74SetAsideLinked(player);
                if (HeroDef.Code == "44001a")
                {
                    Say("웨이드 윌슨: 패배하려 할 때 대신 체력 1 · 일상 형태가 되고 메인 음모에 가속 토큰 1개를 놓습니다.");
                }
            }
            // 'Pool 성향 덱이 이 게임에 하나라도 있으면 무한 데드풀들의 위기를 조우 덱에 섞는다(MC44 인서트).
            if (W74PoolAspectInUse()) W74ShuffleDreadpoolSeed();
        }

        /// <summary>연결(Linked) 카드 4장을 따로 빼 둔다 — 덱에 넣지 않고, 특수 훈련(43021) 격파 때 꺼내 쓴다.</summary>
        public void W74SetAsideLinked(PlayerState player)
        {
            if (player == null) return;
            foreach (string code in new[] { "43034", "43035", "43036", "43037" })
            {
                if (!CardDatabase.All.TryGetValue(code, out CardDef d)) continue;
                if (SetAside.Any(c => c.Def != null && c.Def.Code == code)) continue;
                Card c = new Card(d) { Uid = NextUid(), Zone = Zone.SetAside };
                ResetCard(c);
                c.Zone = Zone.SetAside;
                SetAside.Add(c);
            }
            Say("연결: 전문화 업그레이드 4장을 따로 빼 둡니다. (특수 훈련이 격파되면 꺼냅니다)");
        }

        /// <summary>이 게임에 'Pool 성향 덱이 있는가 — 덱 목록에 Pool 카드가 1장이라도 있으면.</summary>
        public bool W74PoolAspectInUse()
        {
            foreach (PlayerState p in Players)
            {
                if (p == null || p.HeroDeck == null) continue;
                if ((p.HeroDeck.Faction ?? "").Trim().ToLowerInvariant() == "pool") return true;
                foreach (Card c in p.Deck)
                    if (c != null && c.Def != null && c.Def.Faction == Faction.Pool) return true;
                foreach (Card c in p.Hand)
                    if (c != null && c.Def != null && c.Def.Faction == Faction.Pool) return true;
            }
            return false;
        }

        /// <summary>무한 데드풀들의 위기 1장을 조우 덱에 섞고, 드레드풀 세트의 나머지는 따로 빼 둔다.</summary>
        public void W74ShuffleDreadpoolSeed()
        {
            Card seed = EncounterDeck.FirstOrDefault(c => c.Def != null && c.Def.Code == "44037");
            if (seed == null && !W74DreadpoolSeeded)
            {
                Card c = NewCard("44037");
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
                seed = c;
            }
            if (seed != null) Shuffle(EncounterDeck);
            // 드레드풀 세트의 나머지(44038~44042)는 따로 빼 둔다 — 44037 이 공개될 때 섞인다.
            W74SetAsideDreadpoolRest();
            W74DreadpoolSeeded = true;
            Say("'Pool 성향: 무한 데드풀들의 위기(44037) 1장을 조우 덱에 섞고, 드레드풀 세트의 나머지는 따로 빼 둡니다.");
        }

        /// <summary>'Pool 성향 셋업이 이미 되었는가(두 번째 플레이어에서 두 번 섞지 않게).</summary>
        public bool W74DreadpoolSeeded { get; set; }

        /// <summary>드레드풀 세트의 나머지 카드(44038~44042)를 따로 빼 둔다.</summary>
        public void W74SetAsideDreadpoolRest()
        {
            foreach (string code in new[] { "44038", "44039", "44040", "44041", "44042" })
            {
                if (!CardDatabase.All.TryGetValue(code, out CardDef d)) continue;
                int qty = Math.Max(1, d.Qty);
                for (int i = 0; i < qty; i++)
                {
                    Card c = new Card(d) { Uid = NextUid(), Zone = Zone.SetAside };
                    ResetCard(c);
                    c.Zone = Zone.SetAside;
                    SetAside.Add(c);
                }
            }
        }

        /// <summary>44037 무한 데드풀들의 위기 — 따로 빼 둔 드레드풀·무서운 짓을 공개하고 나머지를 섞는다.</summary>
        public void W74CrisisOfInfiniteDeadpools()
        {
            Card minion = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "44038");
            Card scheme = SetAside.FirstOrDefault(c => c.Def != null && c.Def.Code == "44039");
            if (scheme != null)
            {
                SetAside.Remove(scheme);
                PutSideScheme(scheme, "무한 데드풀들의 위기");
            }
            if (minion != null)
            {
                SetAside.Remove(minion);
                PutMinion(minion);
            }
            var rest = SetAside.Where(c => c.Def != null && (c.Def.Code == "44040" || c.Def.Code == "44041" || c.Def.Code == "44042")).ToList();
            foreach (Card c in rest)
            {
                SetAside.Remove(c);
                c.Zone = Zone.EncounterDeck;
                EncounterDeck.Add(c);
            }
            Shuffle(EncounterDeck);
            Say($"무한 데드풀들의 위기: 드레드풀 세트 {rest.Count}장을 조우 덱에 섞습니다.");
            Ui.Refresh();
        }

        // ══════════════════════════════════════════════ 수치 보정

        /// <summary>X-23·데드풀 라운드 한정 공격 보정(발톱 +2 · 발톱의 달인 +2).</summary>
        public int W74AtkBonusRound { get; set; }

        /// <summary>X-23의 기본 공격이 압살을 얻는가(발톱의 달인 + 허니 배저).</summary>
        public bool W74BasicAttackOverkill { get; set; }

        public int W74HeroAtkBonus(Card identity)
        {
            if (identity == null) return 0;
            // 웨이브7 검수(43) — 발톱·발톱의 달인 +2는 X-23 본인에게만(2인에서 상대 히어로로 새던 문제).
            int v = IsX23Hero && Form == Form.Hero ? W74AtkBonusRound : 0;
            // 43034 전투 전문가 +1 — 특수 훈련으로 어느 히어로든 얻을 수 있어 X-23 한정이 아니다.
            if (Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "43034" && !IsTextBlanked(c))) v += 1;
            // 43019 "이제 화났어" — 남은 체력이 시작 체력의 절반 미만이면 공격 +1, 저지 -1.
            if (Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "43019" && !IsTextBlanked(c) && W74BelowHalf))
                v += 1;
            // 44055 레이저 소드 — 아이콘 1개당 +1 (최대 +4).
            if (Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "44055" && !IsTextBlanked(c)))
                v += Math.Min(4, W74IconCount);
            return v;
        }

        public int W74HeroThwBonus()
        {
            int v = 0;
            // 43037 감시 전문가 — 저지 +1.
            if (Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "43037" && !IsTextBlanked(c))) v += 1;
            // 43019 "이제 화났어" — 남은 체력이 절반 미만이면 저지 -1.
            if (Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "43019" && !IsTextBlanked(c) && W74BelowHalf))
                v -= 1;
            return v;
        }

        public int W74HeroDefBonus()
        {
            if (Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "43035" && !IsTextBlanked(c))) return 1;   // 방어 전문가
            return 0;
        }

        public int W74HeroRetaliateBonus()
        {
            // 43009 아다만티움 도금 — X-23은 보복 1.
            if (Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "43009" && !IsTextBlanked(c))) return 1;
            return 0;
        }

        public int W74HeroHpBonus()
        {
            int v = 0;
            if (Play.Any(c => c.Def != null && c.Def.Code == "43009" && !IsTextBlanked(c))) v += 2;   // 아다만티움 도금
            if (Play.Any(c => c.Def != null && c.Def.Code == "43036" && !IsTextBlanked(c))) v += 4;   // 최전선 전문가
            if (Play.Any(c => c.Def != null && c.Def.Code == "43027" && !IsTextBlanked(c))) v += 3;   // 인내력(재판)
            return v;
        }

        public int W74HandBonus()
        {
            // 44024 위험하게 살아라 — 각 아이덴티티 손패 +2.
            return SideSchemes.Any(c => c.Def != null && c.Def.Code == "44024") ? 2 : 0;
        }

        public int W74AllyAtkBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            if (ally.Def.Code == "44002" && !IsTextBlanked(ally)) return Math.Min(3, W74AccelTokens);   // 케이블
            return 0;
        }

        public int W74AllyThwBonus(Card ally)
        {
            if (ally == null || ally.Def == null) return 0;
            if (ally.Def.Code == "44002" && !IsTextBlanked(ally)) return Math.Min(3, W74AccelTokens);   // 케이블
            return 0;
        }

        /// <summary>남은 체력이 시작 체력의 절반 미만인가(43019 판정 — 2인에서도 자기 아이덴티티 기준).</summary>
        public bool W74BelowHalf
        {
            get
            {
                if (Identity == null || HeroDef == null) return false;
                return Identity.MaxHp - Identity.Damage < (HeroDef.Hp + 1) / 2;
            }
        }

        /// <summary>히어로 기본 공격이 관통을 얻는가(43009). 키드풀 44015는 자기 공격만 관통이다.</summary>
        public bool W74BasicAttackPiercing =>
            Form == Form.Hero && Play.Any(c => c.Def != null && c.Def.Code == "43009" && !IsTextBlanked(c));

        // ══════════════════════════════════════════════ 반응 훅

        /// <summary>X-23 — 이번 단계에 피해를 받아 준비하는 반응을 썼는가(단계당 1회).</summary>
        public bool W74X23ReadyUsedThisPhase { get; set; }

        /// <summary>웨이브7 검수(43) — 선택 반응(전문화 등)을 쓸지 묻는다. 쓰면 true.</summary>
        public bool W74AskOptional(string title, string message, string code, string useLabel)
        {
            var p = new ChoicePrompt
            {
                Title = title,
                Message = message,
                PreviewCode = code,
                CancelLabel = "넘어간다"
            };
            p.Add(useLabel);
            return Choose(p) == 0;
        }

        /// <summary>아이덴티티가 피해를 받은 뒤 — X-23 자신과 최전선 전문가.</summary>
        public void W74AfterIdentityDamage(int amount, Card damagedIdentity = null)
        {
            if (GameEnded || amount <= 0 || Identity == null) return;
            bool activeIdentity = damagedIdentity == null || damagedIdentity == Identity;
            // 43001a 살아 있는 무기 — 선택 반응, 단계당 1회. 준비 금지를 우회하지 않는다.
            if (activeIdentity && IsX23Hero && Form == Form.Hero && !W74IdentityTextBlanked && !W74X23ReadyUsedThisPhase && Identity.Exhausted
                && W74AskOptional("살아 있는 무기", "X-23이 피해를 받았습니다. 준비시킬까요? (단계당 1회)", "43001a", "반응 사용 — X-23 준비"))
            {
                W74X23ReadyUsedThisPhase = true;
                if (TryReady(Identity, "살아 있는 무기"))
                {
                    Say("살아 있는 무기: X-23이 피해를 받고 준비됩니다. (단계당 1회)");
                    Ui.Animate(AnimKind.Banner, null, "준비!");
                }
                Ui.Refresh();
            }
            // 43036 최전선 전문가 — 적의 공격으로 피해를 받은 뒤(단계 무관) 선택 반응.
            Card front = !activeIdentity ? null : Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "43036" && !c.Exhausted && !IsTextBlanked(c));
            if (front != null && W6InEnemyAttack
                && W74AskOptional("최전선 전문가", "적의 공격으로 피해를 받았습니다. 이 카드를 소진하고 카드 1장을 뽑을까요?", "43036", "반응 사용 — 소진하고 1장 드로우"))
            {
                front.Exhausted = true;
                Say("최전선 전문가: 카드 1장을 뽑습니다.");
                DrawToHand(1);
                Ui.Refresh();
            }
            // 44034 비자발적 시술 — 데드풀이 피해를 받을 때마다 여기에 위협 1.
            Card proc = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "44034");
            bool damagedDeadpool = damagedIdentity != null && Players.Any(q => q != null && q.Identity == damagedIdentity && q.HeroDef != null && q.HeroDef.Code == "44001a");
            if (proc != null && (damagedDeadpool || (damagedIdentity == null && IsDeadpoolHero)) && !IsTextBlanked(proc))
            {
                PlaceThreat(proc, 1, "비자발적 시술");
                Say($"비자발적 시술: 위협 → {proc.Threat}/10");
                if (proc.Threat >= 10)
                {
                    SideSchemes.Remove(proc);
                    proc.Zone = Zone.Removed;
                    Say("비자발적 시술: 위협 10 — 게임에서 제거합니다.");
                }
                Ui.Refresh();
            }
        }

        /// <summary>동료가 피해를 받은 뒤 — 허니 배저가 맞으면 X-23을 준비시킨다.</summary>
        public void W74AfterAllyDamage(Card ally, int amount)
        {
            if (GameEnded || ally == null || ally.Def == null || amount <= 0) return;
            if (ally.Def.Code != "43003") return;
            if (!IsX23Hero || Form != Form.Hero) return;
            if (Identity == null || !Identity.Exhausted) return;
            // 웨이브7 검수(43) — 히어로 반응은 선택이고, 준비 금지를 우회하지 않는다.
            if (!W74AskOptional("허니 배저", "허니 배저가 피해를 받았습니다. X-23을 준비시킬까요?", "43003", "반응 사용 — X-23 준비")) return;
            if (TryReady(Identity, "허니 배저")) Say("허니 배저: 피해를 받아 X-23이 준비됩니다.");
            Ui.Refresh();
        }

        /// <summary>X-23 카드를 플레이한 뒤 — 43011 통증 내성(피해 1 치료).</summary>
        public void W74AfterX23CardPlayed(Card card)
        {
            if (GameEnded || card == null || card.Def == null || Identity == null) return;
            if (card.Def.Set != "x23") return;
            Card pain = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "43011" && !IsTextBlanked(c));
            if (pain == null) return;
            if (Identity.Damage <= 0) return;
            // 웨이브7 검수(43) — 반응은 선택이다(사본마다).
            foreach (Card pc in Play.Where(c => c.Def != null && c.Def.Code == "43011" && !IsTextBlanked(c)).ToList())
            {
                if (GameEnded || Identity.Damage <= 0) return;
                if (!W74AskOptional("통증 내성", "X-23 카드를 플레이했습니다. 아이덴티티의 피해 1점을 치료할까요?", "43011", "반응 사용 — 피해 1 치료")) continue;
                Heal(Identity, 1);
                Say("통증 내성: 아이덴티티의 피해 1점을 치료합니다.");
            }
        }

        /// <summary>히어로 기본 공격 뒤 — 43012 찔린 상처의 대상 기록 · 전투 전문가.</summary>
        public void W74AfterHeroBasicAttack(Card target)
        {
            if (GameEnded) return;
            if (target != null) W74RecordAttacked(target);
            Card spec = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "43034" && !c.Exhausted && !IsTextBlanked(c));
            // 웨이브7 검수(43) — 히어로 반응은 선택이다.
            if (spec != null && W74AskOptional("전투 전문가", "히어로가 기본 공격을 했습니다. 이 카드를 소진하고 카드 1장을 뽑을까요?", "43034", "반응 사용 — 소진하고 1장 드로우"))
            {
                spec.Exhausted = true;
                Say("전투 전문가: 카드 1장을 뽑습니다.");
                DrawToHand(1);
                Ui.Refresh();
            }
        }

        /// <summary>히어로 기본 저지 뒤 — 감시 전문가.</summary>
        public void W74AfterHeroThwart(Card scheme)
        {
            if (GameEnded) return;
            Card spec = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "43037" && !c.Exhausted && !IsTextBlanked(c));
            // 웨이브7 검수(43) — 히어로 반응은 선택이다.
            if (spec != null && W74AskOptional("감시 전문가", "히어로가 기본 저지를 했습니다. 이 카드를 소진하고 카드 1장을 뽑을까요?", "43037", "반응 사용 — 소진하고 1장 드로우"))
            {
                spec.Exhausted = true;
                Say("감시 전문가: 카드 1장을 뽑습니다.");
                DrawToHand(1);
                Ui.Refresh();
            }
        }

        /// <summary>히어로 기본 방어 뒤 — 방어 전문가.</summary>
        public void W74AfterHeroDefended()
        {
            if (GameEnded) return;
            Card spec = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "43035" && !c.Exhausted && !IsTextBlanked(c));
            // 웨이브7 검수(43) — 히어로 반응은 선택이다.
            if (spec != null && W74AskOptional("방어 전문가", "히어로가 기본 방어를 했습니다. 이 카드를 소진하고 카드 1장을 뽑을까요?", "43035", "반응 사용 — 소진하고 1장 드로우"))
            {
                spec.Exhausted = true;
                Say("방어 전문가: 카드 1장을 뽑습니다.");
                DrawToHand(1);
                Ui.Refresh();
            }
        }

        /// <summary>기본 회복 뒤 — 43028 자기 고립 해제 · 44008 치미창가 트럭.</summary>
        public void W74AfterBasicRecovery()
        {
            if (GameEnded) return;
            // 43028 자기 고립 — 기본 회복을 하면 이 의무와 허니 배저를 버린다.
            Card obl = ObligationInPlay("43028");
            // 구간41 A3 — 선택 반응이라 버릴지 묻는다.
            if (obl != null && W74AskOptional("자기 고립", "기본 회복을 했습니다. 이 의무와 허니 배저를 버릴까요?", "43028", "반응 사용 — 의무와 허니 배저 버리기"))
            {
                Card badger = obl.Attachments.FirstOrDefault();
                if (badger != null) obl.Attachments.Remove(badger);
                Play.Remove(obl);
                obl.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(obl);
                if (badger != null) { badger.Zone = Zone.Discard; Discard.Add(badger); }
                Say("자기 고립: 기본 회복 — 이 의무 카드와 허니 배저를 버립니다.");
            }
            // 44008 치미창가 트럭.
            foreach (Card truck in Play.Where(c => c.Def != null && c.Def.Code == "44008" && !c.Exhausted && !IsTextBlanked(c)).ToList())
            {
                if (Identity == null || !Identity.Exhausted) break;
                if (!W74AskOptional("치미창가 트럭", "기본 회복을 했습니다. 트럭을 소진해 아이덴티티를 준비시킬까요?", "44008", "반응 사용 — 소진하고 준비")) continue;
                truck.Exhausted = true;
                if (TryReady(Identity, "치미창가 트럭")) Say("치미창가 트럭: 아이덴티티를 준비시킵니다.");
            }
            Ui.Refresh();
        }

        /// <summary>이번 턴 X-23 또는 허니 배저가 공격한 적(43012 찔린 상처의 장착 대상).</summary>
        private readonly HashSet<string> _w74AttackedThisTurn = new HashSet<string>(StringComparer.Ordinal);

        public void W74RecordAttacked(Card enemy)
        {
            if (enemy == null) return;
            _w74AttackedThisTurn.Add(enemy.Uid);
        }

        public bool W74AttackedThisTurn(Card enemy)
        {
            return enemy != null && _w74AttackedThisTurn.Contains(enemy.Uid);
        }

        /// <summary>플레이어 단계가 시작될 때 — 강제 반응을 처리하고 X-23·데드풀의 단계 한도를 되돌린다.</summary>
        public void W74PlayerPhaseBegin()
        {
            if (GameEnded) return;
            W74X23ReadyUsedThisPhase = false;
            _w74AttackedThisTurn.Clear();
            // 43012 찔린 상처 — 플레이어 단계가 시작되면 버리고 장착된 적에게 피해 3.
            var wounds = Enemies.SelectMany(e => e.Attachments.Where(a => a.Def != null && a.Def.Code == "43012").Select(a => new { Enemy = e, Attach = a })).ToList();
            foreach (var w in wounds)
            {
                w.Enemy.Attachments.Remove(w.Attach);
                Say($"찔린 상처: {w.Enemy.Name}에게 피해 3점을 주고 이 카드를 버립니다.");
                DealDamage(w.Enemy, 3, false, "찔린 상처", true);
                if (GameEnded) return;
            }
            // 44029 치유 인자 — 반응은 선택이고, 소유자마다 자기 아이덴티티를 치료한다.
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated).ToList())
            {
                using (As(owner))
                {
                    foreach (Card h in Play.Where(c => c.Def != null && c.Def.Code == "44029" && !c.Exhausted && !IsTextBlanked(c)).ToList())
                    {
                        if (GameEnded) break;
                        if (!W74AskOptional("치유 인자", "플레이어 단계가 시작됐습니다. 치유 인자를 소진해 아이덴티티의 피해 2점을 치료할까요?", "44029", "반응 사용 — 소진하고 피해 2 치료")) continue;
                        h.Exhausted = true;
                        Heal(Identity, 2);
                        Say("치유 인자: 아이덴티티의 피해 2점을 치료합니다.");
                    }
                }
            }
            Ui.Refresh();
        }

        /// <summary>라운드가 끝날 때 — 이번 라운드 한정 보정을 되돌린다.</summary>
        public void W74RoundReset()
        {
            W74AtkBonusRound = 0;
            W74BasicAttackOverkill = false;
            W74ClawMasteryUsedThisRound = false;
            W74NotMyResponsibility = false;
        }

        /// <summary>플레이어 턴이 끝날 때 — 43032 치명상 · 44012 이 카드는 최고다.</summary>
        public void W74TurnEndEffects()
        {
            // 웨이브7 검수(43) — "이번 턴 공격한 적"은 플레이어 턴이 끝나면 비운다(2인에서 다음 턴으로 새던 문제).
            _w74AttackedThisTurn.Clear();
            if (GameEnded) return;
            W74CriticalWoundAtTurnEnd();
            if (!GameEnded) W74ThisCardIsFireHandCheck();
        }

        // ══════════════════════════════════════════════ 패배 대신 (데드풀 · Git Gud)

        /// <summary>
        /// 데드풀(44001a)의 강제 난입과 44028 Git Gud — 패배하려 할 때 대신 체력 1 · 일상 형태.
        /// 이 플레이어가 이미 이번 게임에서 쓴 Git Gud 은 게임에서 제거되어 다시 쓸 수 없다.
        /// 처리했으면 true(패배하지 않는다).
        /// </summary>
        public bool W74TrySurviveDefeat()
        {
            if (GameEnded) return false;
            // Git Gud — "a player would be defeated": 어느 플레이어의 것이든 쓸 수 있다.
            PlayerState gitOwner = Players.FirstOrDefault(q => q != null && !q.Defeated && q.Play.Any(c => c.Def != null && c.Def.Code == "44028" && !IsTextBlanked(c)));
            Card git = gitOwner == null ? null : gitOwner.Play.First(c => c.Def.Code == "44028");
            if (git != null)
            {
                var p = new ChoicePrompt
                {
                    Title = "Git Gud",
                    Message = $"{Josa.Iga((Identity != null ? HeroName : "당신"))} 패배하려 합니다. Git Gud 으로 살아남을까요?",
                    PreviewCode = "44028",
                    Cancelable = false,
                    CancelLabel = null
                };
                p.Add("Git Gud 사용 — 체력 1 · 일상 형태 · 이 카드를 게임에서 제거");
                Choose(p);
                gitOwner.Play.Remove(git);
                git.Zone = Zone.Removed;
                int keep = Identity.Damage;
                if (Identity.MaxHp > 1) Identity.Damage = Identity.MaxHp - 1;
                else Identity.Damage = keep;
                W74SurviveToAlterEgo("Git Gud");
                Say("Git Gud: 패배 대신 체력 1 · 일상 형태가 되고 이 카드를 게임에서 제거합니다.");
                Ui.Refresh();
                return true;
            }
            if (IsDeadpoolHero && Form == Form.Hero && !W74IdentityTextBlanked)
            {
                if (Identity.MaxHp > 1) Identity.Damage = Identity.MaxHp - 1;
                W74SurviveToAlterEgo("재생하는 타락한 놈");
                PlaceAccelerationTokenOnMain("재생하는 타락한 놈",
                    () => Say($"재생하는 타락한 놈: 패배 대신 체력 1 · 일상 형태가 되고 메인 음모에 가속 토큰 1개를 놓습니다. (가속 {MainAccel})"));
                Ui.Animate(AnimKind.Banner, null, "안 죽어!");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>패배 대신 일상 형태로 바꾼다(형태 전환 1회 한도를 쓰지 않는다).</summary>
        private void W74SurviveToAlterEgo(string reason)
        {
            if (AlterDef != null && Identity != null)
            {
                Identity.Def = AlterDef;
                Form = Form.AlterEgo;
                // 형태 전환은 준비시키지 않는다 — 소진 상태 그대로 일상 형태가 된다.
                Say($"{reason}: {AlterName}으로 바뀝니다.");
                RecalcIdentity();
            }
        }

        // ══════════════════════════════════════════════ 돌격(Assault) · 찔린 상처

        /// <summary>
        /// 이 음모에 기본 저지를 할 때 THW 대신 ATK 를 쓰는가(돌격).
        /// 43018 붙잡아 두기는 인쇄 키워드, 43020 정면 돌파는 장착된 음모에 돌격을 준다.
        /// </summary>
        public bool W74SchemeHasAssault(Card scheme)
        {
            if (scheme == null || scheme.Def == null) return false;
            if (scheme.Def.Code == "43018") return true;
            if (scheme.Def.Code == "40087") return true;   // 웨이브7 검수 B — 영역 장악 돌격
            return scheme.Attachments.Any(a => a.Def != null && a.Def.Code == "43020" && !IsTextBlanked(a));
        }

        /// <summary>찔린 상처(43012)로 장착된 적의 공격 -1.</summary>
        public int W74EnemyAtkPenalty(Card enemy)
        {
            if (enemy == null) return 0;
            return enemy.Attachments.Count(a => a.Def != null && a.Def.Code == "43012");
        }

        // ══════════════════════════════════════════════ 상태

        /// <summary>44030 끈질김 · X-23 발톱 · 43005 발톱의 달인이 쓰는 라운드 한도.</summary>
        public bool W74ClawMasteryUsedThisRound { get; set; }
        /// <summary>44022 내 책임 아냐 — 다음 위협 배치를 피해로 바꾼다.</summary>
        public bool W74NotMyResponsibility { get; set; }

        /// <summary>구간42 E5 — 44040 재생 방지 광선으로 지금 본문이 무효인가(공격 프레임 판정).</summary>
        public bool W74TextBlankedByAntiRegen(Card character) => W74AntiRegenBlanked(character);

        /// <summary>43030 복수의 이름으로 — 부가 음모가 플레이에 있는 동안 각 적은 보복 1.</summary>
        public int W74RetaliateBonus(Card enemy)
        {
            if (enemy == null) return 0;
            return SideSchemes.Any(s => s.Def != null && s.Def.Code == "43030" && !IsTextBlanked(s)) ? 1 : 0;
        }

        /// <summary>44054 주의 분산 — 장착된 하수인은 활성화할 수 없다.</summary>
        public bool W74MinionCannotActivate(Card minion)
        {
            return minion != null && minion.Attachments.Any(a => a.Def != null && a.Def.Code == "44054" && !IsTextBlanked(a));
        }

        /// <summary>
        /// 'Pool 성향 동료는 결과 피해를 받지 않는다(MC44 인사트 — 대신 가속·증폭 아이콘을 갖는다).
        /// 44041 '풀'화가 붙은 동료도 같다.
        /// </summary>
        public bool W74NoConsequentialDamage(Card ally)
        {
            if (ally == null || ally.Def == null || ally.Def.Kind != CardType.Ally) return false;
            if (ally.Def.Faction == Faction.Pool) return true;
            return ally.Attachments.Any(a => a.Def != null && a.Def.Code == "44041");
        }

        // ══════════════════════════════════════════════ 의무

        /// <summary>43001b 로라 키니 · 44001b 웨이드 윌슨의 일상 행동.</summary>
        public bool W74AlterEgoSpecial()
        {
            if (Form != Form.AlterEgo) return false;
            if (AlterDef == null) return false;
            if (AlterDef.Code == "43001b") return W74LauraAction();
            if (AlterDef.Code == "44001b") return W74WadeAction();
            return false;
        }

        /// <summary>43028 자기 고립 · 44032 입담 좋은 용병.</summary>
        public bool W74ResolveObligation(Card c)
        {
            if (c == null || c.Def == null) return false;
            switch (c.Def.Code)
            {
                case "43028":
                    W74SelfIsolation(c);
                    return true;
                case "44032":
                    W74MercWithTheMouth(c);
                    return true;
                default:
                    return false;
            }
        }

        private void W74SelfIsolation(Card c)
        {
            c.Zone = Zone.Play;
            Play.Add(c);
            // 손·덱·버린 더미·플레이 영역에서 허니 배저를 찾아 이 카드 아래에 뒷면으로.
            bool searchedDeck = Deck.Any(x => x.Def != null && x.Def.Code == "43003");
            Card badger = Hand.FirstOrDefault(x => x.Def != null && x.Def.Code == "43003")
                          ?? Deck.FirstOrDefault(x => x.Def != null && x.Def.Code == "43003")
                          ?? Discard.FirstOrDefault(x => x.Def != null && x.Def.Code == "43003")
                          ?? Play.FirstOrDefault(x => x.Def != null && x.Def.Code == "43003");
            if (searchedDeck) Shuffle(Deck);   // 덱을 탐색했으면 섞는다(RRG SEARCH)
            // 대기 3번 — 플레이 중이던 허니 배저가 의무 아래로 가는 것도 이탈이다.
            if (badger != null && AllPlay.Contains(badger) && AllyLeavesPlay(badger, "의무 아래")) badger = null;
            if (badger != null)
            {
                Hand.Remove(badger); Deck.Remove(badger); Discard.Remove(badger); Play.Remove(badger);
                ResetCard(badger);
                badger.Zone = Zone.SetAside;
                badger.FaceDown = true;   // 봇 검수(2026-12-15) — 뒷면으로 놓는 카드
                badger.Host = c;
                c.Attachments.Add(badger);
                Say($"자기 고립: 허니 배저를 이 카드 아래에 뒷면으로 놓습니다. (기본 회복 뒤 버립니다)");
            }
            else
            {
                Play.Remove(c);
                c.Zone = Zone.EncounterDiscard;
                EncounterDiscard.Add(c);
                Wave3GiveFacedownEncounter(Active, "자기 고립");
                Say("자기 고립: 허니 배저를 찾지 못해 이 카드를 버리고 조우 카드 1장을 받습니다.");
            }
            Ui.Refresh();
        }

        private void W74MercWithTheMouth(Card c)
        {
            c.Zone = Zone.Play;
            Play.Add(c);
            foreach (Card a in Play.Where(x => x.Def != null && x.Def.Kind == CardType.Ally).ToList()) a.Exhausted = true;
            Say("입담 좋은 용병: 동료들이 모두 소진되고, 동료가 준비될 수 없으며 다른 플레이어가 당신의 턴에 카드 능력을 쓸 수 없습니다. (플레이어 단계가 끝나면, 말을 하지 않았다면 버립니다)");
            Ui.Refresh();
        }

        /// <summary>44032 입담 좋은 용병이 깔려 있는가(동료 준비·타 플레이어 능력 차단).</summary>
        public bool W74MercSilence => Play.Any(c => c.Def != null && c.Def.Code == "44032");

        /// <summary>
        /// 44032 — 다른 플레이어는 웨이드의 턴 동안 플레이어 카드 능력을 해결할 수 없다.
        /// 웨이드가 활성 플레이어인 동안 다른 플레이어 소유 카드의 플레이·발동을 막고,
        /// 구간42 A6에서 반응 창 내부 해결도 W74MercBlocksOffer로 막는다.
        /// </summary>
        public bool W74MercBlocks(Card card)
        {
            if (card == null || Phase != Phase.Player || PlayerCount <= 1) return false;
            PlayerState mercOwner = Players.FirstOrDefault(p => p != null && !p.Defeated &&
                p.Play.Any(c => c.Def != null && c.Def.Code == "44032" && !IsTextBlanked(c)));
            if (mercOwner == null || Active != mercOwner) return false;
            PlayerState owner = card.Owner ?? ControllerOf(card);
            return owner != null && owner != mercOwner;
        }

        /// <summary>구간42 A6 — 반응 창 내부 해결도 막는다. offer 카드가 있으면 소유자로,
        /// 없으면 코드가 다른 플레이어 손패·플레이에만 있을 때 그 플레이어 능력으로 본다.</summary>
        public bool W74MercBlocksOffer(ReactionOffer offer)
        {
            if (offer == null || Phase != Phase.Player || PlayerCount <= 1) return false;
            PlayerState mercOwner = Players.FirstOrDefault(p => p != null && !p.Defeated &&
                p.Play.Any(c => c.Def != null && c.Def.Code == "44032" && !IsTextBlanked(c)));
            if (mercOwner == null || Active != mercOwner) return false;
            // 큰 작업 1번 — 반응을 해결하는 플레이어가 명시돼 있으면 그 기준이
            // 코드 보유 여부 추정보다 우선한다.
            if (offer.Owner != null) return offer.Owner != mercOwner;
            if (offer.Card != null) return W74MercBlocks(offer.Card);
            if (string.IsNullOrEmpty(offer.Code)) return false;
            bool mercHas = HandLikeCards(mercOwner).Any(c => c.Def != null && c.Def.Code == offer.Code) ||
                           mercOwner.Play.Any(c => c.Def != null && c.Def.Code == offer.Code);
            if (mercHas) return false;
            return Players.Any(p => p != null && p != mercOwner && !p.Defeated &&
                (HandLikeCards(p).Any(c => c.Def != null && c.Def.Code == offer.Code) ||
                 p.Play.Any(c => c.Def != null && c.Def.Code == offer.Code)));
        }

        /// <summary>플레이어 단계가 끝날 때 44032 — 말을 하지 않았으면 버린다(원문 그대로).
        /// 구간42 E10 — 웨이드가 마지막 활성 플레이어가 아니어도 의무 소유자를 찾아 묻는다.</summary>
        public void W74EndOfPlayerPhase()
        {
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated).ToList())
            {
                Card merc = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "44032");
                if (merc == null) continue;
                var p = new ChoicePrompt
                {
                    Title = "입담 좋은 용병",
                    Message = $"이번 단계에 말을 했습니까? ({owner.Label} · 하지 않았다면 이 의무를 버립니다)",
                    PreviewCode = "44032",
                    CancelLabel = null
                };
                p.Add("말했다 — 그대로 둔다");
                p.Add("말하지 않았다 — 이 카드를 버린다");
                if (Choose(p) == 1)
                {
                    owner.Play.Remove(merc);
                    merc.Zone = Zone.EncounterDiscard;
                    EncounterDiscard.Add(merc);
                    Say("입담 좋은 용병: 이번 단계에 말을 하지 않아 이 카드를 버립니다.");
                }
            }
        }

        // ══════════════════════════════════════════════ 조우 공개 취소 · ★부스트

        /// <summary>44005 메타 지식 · 44044 네가소닉 · 44047 내 앞에 서! · 43038 뻔한 계략이 취소한 카드.</summary>
        public Card W74RevealedSuppressed { get; set; }
        public bool W74SuppressDiscard { get; set; }

        /// <summary>조우 카드의 '공개될 때'를 취소하는 손패·플레이 카드들을 제안한다.
        /// 구간42 E3/E4/E11/E12 — 테이블 공용 난입 창이라 전 플레이어의 손패·동료를 보고,
        /// 비용·피해·빌런 공격 대상·드로우는 카드 소유자 기준으로 처리한다.
        /// 타불라 라사 16(44035)은 아이덴티티 인쇄 본문만 무효라 손패 이벤트·동료 능력을 막지 않는다.
        /// 메타 지식(44005)은 "an encounter card"라 의무 공개도 취소할 수 있다(구간42 P1 확정).</summary>
        public bool W74OfferRevealCancel(Card revealed)
        {
            if (revealed == null || revealed.Def == null || GameEnded) return false;
            bool hasVictoryScheme = W71VictorySideSchemeCount > 0;
            var owners = PlayersInPlayerOrder().Where(q => q != null && !q.Defeated).ToList();

            // 44005 메타 지식 — 손패 이벤트(비용 1). 피해는 부스트 영역 아이콘 수만큼, 소유자가 받는다.
            foreach (PlayerState owner in owners)
            {
                Card meta = HandLikeCards(owner).FirstOrDefault(c => c.Def != null && c.Def.Code == "44005");
                if (meta == null || owner.Form != Form.Hero || W74MercBlocks(meta)) continue;
                bool afford;
                using (As(owner)) afford = CanAfford(ComputeCost(CardDatabase.Get("44005")));
                if (!afford) continue;
                var p = new ChoicePrompt
                {
                    Title = "메타 지식",
                    Message = $"'{revealed.Name}'의 효과를 모두 취소하고 버릴까요? ({owner.Label} 손패 · 피해 {W74BoostAreaIcons(revealed)}점)",
                    PreviewCode = "44005",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 취소하고 버린다");
                if (Choose(p) != 0) continue;
                bool paid;
                using (As(owner)) paid = MtsPayAndDiscard(meta, "메타 지식");
                if (!paid) continue;
                int dmg = CountBoostAreaIcons(revealed);   // 구간14 재검수 A
                W74RevealedSuppressed = revealed;
                W74SuppressDiscard = true;
                Say($"메타 지식: '{revealed.Name}'의 효과를 취소하고 버립니다.");
                if (dmg > 0) using (As(owner)) DealDamage(owner.Identity, dmg, false, "메타 지식", true);
                Ui.Refresh();
                return true;
            }

            // 43038 뻔한 계략 — 승리 영역에 부가 음모가 있을 때만. 배반 카드만(구간41 E10).
            if (revealed.Def.Kind == CardType.Treachery && hasVictoryScheme)
            foreach (PlayerState owner in owners)
            {
                Card ploy = HandLikeCards(owner).FirstOrDefault(c => c.Def != null && c.Def.Code == "43038");
                if (ploy == null || owner.Form != Form.Hero || W74MercBlocks(ploy)) continue;
                bool afford;
                using (As(owner)) afford = CanAfford(ComputeCost(CardDatabase.Get("43038")));
                if (!afford) continue;
                var p = new ChoicePrompt
                {
                    Title = "뻔한 계략",
                    Message = $"배반 카드 '{revealed.Name}'의 \"공개될 때\" 효과를 취소할까요? ({owner.Label} 손패)",
                    PreviewCode = "43038",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 효과 취소");
                if (Choose(p) != 0) continue;
                bool paid;
                using (As(owner)) paid = MtsPayAndDiscard(ploy, "뻔한 계략");
                if (!paid) continue;
                W74RevealedSuppressed = revealed;
                Say($"뻔한 계략: '{revealed.Name}'의 \"공개될 때\" 효과를 취소합니다.");
                Ui.Refresh();
                return true;
            }

            // 44047 내 앞에 서! — 조우 덱에서 공개된 배반 카드만. 취소하고 빌런이 소유자를 공격.
            // 동료나 다른 히어로가 방어하면 소유자가 카드 1장을 뽑는다(구간42 E3).
            if (revealed.Def.Kind == CardType.Treachery)
            foreach (PlayerState owner in owners)
            {
                Card shield = HandLikeCards(owner).FirstOrDefault(c => c.Def != null && c.Def.Code == "44047");
                if (shield == null || owner.Form != Form.Hero || W74MercBlocks(shield)) continue;
                bool afford;
                using (As(owner)) afford = CanAfford(ComputeCost(CardDatabase.Get("44047")));
                if (!afford) continue;
                var p = new ChoicePrompt
                {
                    Title = "내 앞에 서!",
                    Message = $"'{revealed.Name}'의 \"공개될 때\"를 취소하고 빌런의 공격을 받을까요? ({owner.Label} 손패)",
                    PreviewCode = "44047",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 취소하고 빌런이 공격");
                if (Choose(p) != 0) continue;
                bool paid;
                using (As(owner)) paid = MtsPayAndDiscard(shield, "내 앞에 서!");
                if (!paid) continue;
                W74RevealedSuppressed = revealed;
                Say($"내 앞에 서!: '{revealed.Name}'의 효과를 취소합니다. 빌런이 대신 공격합니다.");
                if (Villain != null && !GameEnded)
                {
                    LastDefendingCharacter = null;
                    using (As(owner)) VillainAttacks("내 앞에 서!");
                    Card defender = LastDefendingCharacter;
                    bool allyOrOtherHero = defender != null && defender.Def != null &&
                        (defender.Def.Kind == CardType.Ally ||
                         (defender.Def.Kind == CardType.Hero && defender != owner.Identity));
                    if (allyOrOtherHero && !GameEnded && !owner.Defeated)
                    {
                        Say($"내 앞에 서!: {Josa.Iga(defender.Name)} 방어해 {Josa.Iga(owner.Label)} 카드 1장을 뽑습니다.");
                        using (As(owner)) DrawToHand(1);
                    }
                }
                Ui.Refresh();
                return true;
            }

            // 44044 네가소닉 틴에이지 워헤드 — 어느 플레이어의 동료든, 피해 2는 네가소닉 자체가 받는다.
            if (revealed.Def.Kind == CardType.Treachery)
            foreach (PlayerState owner in owners)
            {
                Card ntw = owner.Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "44044" && !IsTextBlanked(c));
                if (ntw == null || W74MercBlocks(ntw)) continue;
                var p = new ChoicePrompt
                {
                    Title = "네가소닉 틴에이지 워헤드",
                    Message = $"'{revealed.Name}'의 \"공개될 때\"를 취소할까요? ({owner.Label}의 네가소닉이 피해 2점)",
                    PreviewCode = "44044",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("사용한다 — 취소");
                if (Choose(p) != 0) continue;
                W74RevealedSuppressed = revealed;
                Say($"네가소닉 틴에이지 워헤드: '{revealed.Name}'의 효과를 취소합니다.");
                using (As(owner)) DealDamage(ntw, 2, false, "네가소닉 틴에이지 워헤드");
                Ui.Refresh();
                return true;
            }
            return false;
        }

        /// <summary>카드의 부스트 영역 아이콘 수([star] + [boost]) 인쇄값 — 44005 메타 지식 · 44058.
        /// 구간14 재검수 A — ★ 판정은 HasStarBoostIcon으로 통일한다(boostText에
        /// "[star]"가 적힌 일부 카드만 세던 누락 수정). 실제 세기는 호출처에서
        /// CountBoostAreaIcons로 보정까지 적용한다.</summary>
        public int W74BoostAreaIcons(Card c)
        {
            if (c == null || c.Def == null) return 0;
            return Math.Max(0, c.Def.Boost) + (HasStarBoostIcon(c.Def) ? 1 : 0);
        }

        /// <summary>★부스트 처리 — x23 · deadpool · dreadpool 세트.</summary>
        public bool W74BoostEffect(Card boost, bool attackDealtDamage)
        {
            if (boost == null || boost.Def == null) return false;
            switch (boost.Def.Code)
            {
                case "43028":   // 자기 고립 ★ — 카드를 버리고 조우 카드 1장.
                    Say("자기 고립(부스트): 이 카드를 버리고 조우 카드 1장을 뒷면으로 받습니다.");
                    Wave3GiveFacedownEncounter(Active, "자기 고립 (부스트)");
                    return true;
                case "44032":   // 입담 좋은 용병 ★ — 혼란.
                    if (Identity != null && !Identity.Confused)
                    {
                        AddStatus(Identity, Status.Confused, "혼란");
                        Say("입담 좋은 용병(부스트): 당신은 혼란 상태가 됩니다.");
                    }
                    return true;
                case "44033":   // 버틀러 ★ — 혼란.
                    if (Identity != null) AddStatus(Identity, Status.Confused, "혼란");
                    Say("버틀러(부스트): 당신은 혼란 상태가 됩니다.");
                    return true;
                case "44035":   // 타불라 라사 16 ★ — 아이덴티티에 장착.
                    if (Identity != null && !Identity.Attachments.Any(a => a.Def != null && a.Def.Code == "44035"))
                    {
                        boost.Zone = Zone.Play;
                        boost.Host = Identity;
                        Identity.Attachments.Add(boost);
                        Say("타불라 라사 16(부스트): 당신의 아이덴티티에 장착합니다. (인쇄 텍스트 무효)");
                        RecalcIdentity();
                    }
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>44033 버틀러의 암약 — 위협을 비자발적 시술에 놓는다.</summary>
        public void W74ButlerSchemes(Card butler)
        {
            if (butler == null) return;
            Card proc = SideSchemes.FirstOrDefault(c => c.Def != null && c.Def.Code == "44034");
            if (proc == null) return;
            Say("버틀러: 암약 위협을 비자발적 시술에 놓습니다.");
        }


        /// <summary>
        /// 44022 내 책임 아냐 — 난입: 위협이 놓이려 할 때 손에서 내어, 낸 플레이어나 그 동료가 대신 피해를 받는다.
        /// (전에는 플레이어 단계에 미리 켜 두는 예약형이라 타이밍이 달랐다.)
        /// </summary>
        public bool W74OfferNotMyResponsibility(Card scheme, ref int amount, string source)
        {
            if (amount <= 0 || scheme == null || GameEnded) return false;
            foreach (PlayerState owner in PlayersInPlayerOrder().Where(q => q != null && !q.Defeated).ToList())
            {
                Card ev = HandLikeCards(owner).FirstOrDefault(c => c.Def != null && c.Def.Code == "44022");
                if (ev == null) continue;
                var p = new ChoicePrompt
                {
                    Title = "내 책임 아냐",
                    Message = $"'{scheme.Name}'에 놓일 위협 {Josa.Eul(amount)} 대신 피해로 받을까요? ({owner.Label})",
                    PreviewCode = "44022",
                    Mode = ChoiceMode.Interrupt,
                    CancelLabel = "넘어간다"
                };
                p.Add("아이덴티티가 받는다");
                var allies = owner.Play.Where(c => c.Def != null && c.Def.Kind == CardType.Ally && !c.AsMinion).ToList();
                if (allies.Count > 0) p.Add("동료가 받는다");
                int i = Choose(p);
                if (i < 0) continue;
                using (As(owner)) DiscardFromHand(ev);
                if (i == 1 && allies.Count > 0)
                {
                    Card a = allies.Count == 1 ? allies[0] : PickCharacter("내 책임 아냐 — 피해를 받을 동료", allies, true);
                    if (a == null) a = allies[0];
                    Say($"내 책임 아냐: {Josa.Iga(a.Name)} 위협 {amount} 대신 피해를 받습니다.");
                    using (As(owner)) DealDamage(a, amount, false, "내 책임 아냐");
                }
                else
                {
                    Say($"내 책임 아냐: 아이덴티티가 위협 {amount} 대신 피해를 받습니다.");
                    using (As(owner)) DealDamage(owner.Identity, amount, false, "내 책임 아냐");
                }
                amount = 0;
                Ui.Refresh();
                return true;
            }
            return false;
        }

        // ══════════════════════════════════════════════ 자원

        /// <summary>43010 굳은 결의 · 44025~44027 Self 자원 · 44007 몽타주.</summary>
        public void W74AddResourceOptions(List<ResourceOption> opts, Card playing)
        {
            if (GameEnded) return;
            // 43010 굳은 결의 — 소진 + 피해 1 → [wild].
            Card grim = Play.FirstOrDefault(c => c.Def != null && c.Def.Code == "43010" && !c.Exhausted && !IsTextBlanked(c));
            if (grim != null)
            {
                opts.Add(new ResourceOption
                {
                    Id = "w74grim:" + grim.Uid,
                    Label = "굳은 결의 ([wild] 1 · 피해 1)",
                    Type = "wild",
                    Value = 1,
                    Card = grim,
                    Source = "w74grim"
                });
            }
            // 44025~44027 Self 자원 — 받은 피해가 5 미만이면 2배, 0이면 3배.
            foreach (Card c in Play)
            {
                if (c.Def == null) continue;
                if (c.Def.Code != "44025" && c.Def.Code != "44026" && c.Def.Code != "44027") continue;
                if (IsTextBlanked(c)) continue;
                string type = c.Def.Code == "44025" ? "physical" : c.Def.Code == "44026" ? "mental" : "energy";
                int mult = 1;
                if (Identity != null && Identity.Damage == 0) mult = 3;
                else if (Identity != null && Identity.Damage < 5) mult = 2;
                opts.Add(new ResourceOption
                {
                    Id = "w74self:" + c.Uid,
                    Label = $"{c.Name} ({CardText.IconsKo(type, mult)})",
                    Type = type,
                    Value = mult,
                    Card = c,
                    Source = "w74self"
                });
            }
        }

        /// <summary>자원 사용 뒤 — 43010 굳은 결의는 소진되고 피해 1점을 받는다.</summary>
        public void W74ResourceUsed(Card c, string source)
        {
            if (c == null || GameEnded) return;
            if (source == "w74grim")
            {
                c.Exhausted = true;
                DealDamage(Identity, 1, false, "굳은 결의");
                Ui.Refresh();
            }
        }

        /// <summary>44007 몽타주가 내는 추가 [wild] 수.</summary>
        public int W74MontageExtra => Math.Min(3, W74AccelTokens);
    }
}
