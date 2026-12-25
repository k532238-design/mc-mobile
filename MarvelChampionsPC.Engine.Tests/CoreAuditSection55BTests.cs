using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간55 묶음2 — 확정 E5~E8 + 근사 A1 (2026-12-25).
    /// 56035 모방 형태는 카드 효과 빌런 공격도 암약으로 대체 · 난입 이벤트
    /// (56017·56038·56047·56050) 뒤 형태 반응(56032~56035) 제시 ·
    /// 56038 중장갑 방어 강인함은 공격이 끝난 뒤 부여 ·
    /// 56044 야간 간호사는 히어로 형태만 대상, 강인함 제거는 StripTough 경유.
    /// </summary>
    public static partial class Program
    {
        private static Card S55BPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            c.MaxHp = c.Def.Hp;
            if (c.Def.DefaultCounters > 0) c.Counters = c.Def.DefaultCounters;
            g.Play.Add(c);
            return c;
        }

        private static Card S55BHand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            c.Owner = g.Active;
            g.Hand.Add(c);
            return c;
        }

        // 방어 선택은 "그냥 맞는다"(none), 난입 창에서는 이름이 든 선택지,
        // 그 밖의 질문(형태 반응 등)은 첫 선택지(수락)를 고른다.
        private static int S55BChooser(ChoicePrompt p, string interruptName)
        {
            int none = p.Options.FindIndex(o => (o.Tag as string) == "none");
            if (none >= 0 && p.Title.Contains("방어")) return none;
            if (interruptName != null)
            {
                int pick = p.Options.FindIndex(o => o.Label.Contains(interruptName));
                if (pick >= 0) return pick;
            }
            return 0;
        }

        private static void CoreAuditSection55B20261225(StubUi ui)
        {
            Section("전수조사 구간55 묶음2 E5~E8+A1 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => S55BChooser(p, null);

            // ── E5 — 56035 모방 형태: 카드 효과 빌런 공격도 암약으로 대체한다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                S55BPlay(g, "56035");
                int threatBefore = g.Threat;
                g.VillainAttacks("카드 효과 공격");
                Check(g.Identity.Damage == 0 && g.Threat > threatBefore,
                    "E5 모방 형태: 카드 효과 빌런 공격이 암약으로 대체됨",
                    "dmg=" + g.Identity.Damage + " threat " + threatBefore + "→" + g.Threat);
            }
            // ── E5 — 본문이 무효인 모방 형태는 대체하지 않는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card shape = S55BPlay(g, "56035");
                g.VivianBlankedCards.Add(shape);
                g.VillainAttacks("카드 효과 공격");
                Check(g.Identity.Damage > 0,
                    "E5 본문이 무효인 모방 형태는 카드 효과 공격을 대체하지 않음",
                    "dmg=" + g.Identity.Damage);
            }
            // ── E5 — 일상 형태에서는 대체하지 않는다(히어로 난입).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                S55BPlay(g, "56035");
                Check(!g.W101ImitationSchemesInstead(g.Villain, g.Active),
                    "E5 일상 형태에서는 모방 형태 암약 대체 없음");
            }

            // ── E6 — 56017 거침없는 일격(기본 공격 난입) 뒤 날개 형태 반응.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card winged = S55BPlay(g, "56032");
                S55BHand(g, "56017");
                for (int i = 0; i < 3; i++) S55BHand(g, "01088");
                g.Threat = 5;
                bool overkill = false, piercing = false;
                int atk = g.W101OfferBasicAttackInterrupts(g.Identity, 1, ref overkill, ref piercing);
                Check(atk == 7 && piercing, "E6 거침없는 일격: 공격력 +6·관통",
                    "atk=" + atk + " piercing=" + piercing);
                Check(winged.Exhausted && g.Threat == 3,
                    "E6 난입 이벤트(56017) 뒤 날개 형태 반응 제시·위협 2 제거",
                    "exhausted=" + winged.Exhausted + " threat=" + g.Threat);
            }

            // ── E6+E7 — 56038 중장갑 방어: 형태 반응 제시 + 강인함은 공격 뒤.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card winged = S55BPlay(g, "56032");
                S55BHand(g, "56038");
                S55BHand(g, "01088");
                g.Threat = 5;
                ui.Chooser = p => S55BChooser(p, "중장갑 방어");
                g.AttackPlayer(4, false, false, "테스트 공격", true, g.Villain);
                Check(g.Identity.Damage == 4,
                    "E7 중장갑 방어 강인함이 이 공격 피해를 흡수하지 않음",
                    "dmg=" + g.Identity.Damage);
                Check(g.Identity.Tough,
                    "E7 공격이 끝난 뒤 강인함 상태 카드 부여");
                Check(winged.Exhausted && g.Threat == 3,
                    "E6 난입 이벤트(56038) 뒤 날개 형태 반응 제시·위협 2 제거",
                    "exhausted=" + winged.Exhausted + " threat=" + g.Threat);
                ui.Chooser = p => S55BChooser(p, null);
            }

            // ── E6 — 56050 양날의 검(방어 난입) 뒤 형태 반응.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card winged = S55BPlay(g, "56032");
                S55BHand(g, "56050");
                g.Threat = 5;
                ui.Chooser = p => S55BChooser(p, "양날의 검");
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain);
                Check(winged.Exhausted && g.Threat == 3,
                    "E6 난입 이벤트(56050) 뒤 날개 형태 반응 제시·위협 2 제거",
                    "exhausted=" + winged.Exhausted + " threat=" + g.Threat);
                ui.Chooser = p => S55BChooser(p, null);
            }

            // ── E6 — 56047 "하루 종일 할 수도 있어"(방어 선언 난입) 뒤 형태 반응.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                Card winged = S55BPlay(g, "56032");
                S55BHand(g, "56047");
                S55BHand(g, "01088");
                g.Threat = 5;
                ui.Chooser = p =>
                {
                    int allDay = p.Options.FindIndex(o => (o.Tag as string) == "w101allday");
                    return allDay >= 0 ? allDay : 0;
                };
                g.AttackPlayer(3, false, false, "테스트 공격", true, g.Villain);
                Check(!g.Identity.Exhausted,
                    "E6 하루 종일 할 수도 있어: 소진 없이 방어");
                Check(winged.Exhausted && g.Threat == 3,
                    "E6 난입 이벤트(56047) 뒤 날개 형태 반응 제시·위협 2 제거",
                    "exhausted=" + winged.Exhausted + " threat=" + g.Threat);
                ui.Chooser = p => S55BChooser(p, null);
            }

            // ── E8 — 56044 야간 간호사: 일상 형태 아이덴티티는 대상이 아니다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "hulkling", 55);
                g.Form = Form.AlterEgo;
                g.Hand.Clear();
                Card nurse = S55BPlay(g, "56044");
                g.Identity.Damage = 2;
                g.W101Activate(nurse);
                Check(!nurse.Exhausted && nurse.Counters == 3 && g.Identity.Damage == 2,
                    "E8 일상 형태만 있으면 야간 간호사 발동 불가·비용 무손실",
                    "exhausted=" + nurse.Exhausted + " counters=" + nurse.Counters +
                    " dmg=" + g.Identity.Damage);
            }

            // ── A1 — 56044 강인함 제거는 StripTough 경유(버림 반응 발동).
            //    콜로서스 + 강철의 의지(32004): 강인함이 버려지면 1장 뽑는다.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "colossus", 55);
                g.Form = Form.Hero;
                g.Hand.Clear();
                S55BPlay(g, "32004");
                Card nurse = S55BPlay(g, "56044");
                g.Identity.Damage = 1;
                g.Identity.ToughCards = 1;
                int handBefore = g.Hand.Count;
                ui.Chooser = p =>
                {
                    int tough = p.Options.FindIndex(o => o.Label.Contains("강인함"));
                    return tough >= 0 ? tough : 0;
                };
                g.W101Activate(nurse);
                Check(!g.Identity.Tough && g.Identity.ToughCards == 0,
                    "A1 야간 간호사로 강인함 상태 카드 버림");
                Check(g.Hand.Count == handBefore + 1,
                    "A1 StripTough 경유로 강철의 의지(강인함 버림 반응) 발동",
                    "hand " + handBefore + "→" + g.Hand.Count);
                ui.Chooser = p => S55BChooser(p, null);
            }
        }
    }
}
