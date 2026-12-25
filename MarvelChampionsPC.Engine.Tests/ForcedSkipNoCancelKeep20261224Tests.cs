using System;
using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Engine.Cards;
using MarvelChampionsPC.Engine.Cards.Handlers;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 2026-12-24 사용자 결정 — 후보 목록 4번 강제 스킵 후보 분류 적용.
    /// 강제 반응·플레이어 불이익·도발적인 위압/팀을 위한 희생/고블러 글라이더는
    /// 취소 불가, 이득 효과(시니스터 식스 격파 위협 제거·주의 돌리기/파괴 공작
    /// 부스트·방파제 파괴·도그풀·히드라 증원)는 취소 허용으로 남긴다.
    /// </summary>
    public static partial class Program
    {
        private static void ForcedSkipNoCancelKeep20261224(StubUi ui)
        {
            Section("강제 스킵 취소 불가 킵 (2026-12-24)");

            void Reset(Func<ChoicePrompt, int> chooser)
            {
                ui.Prompts.Clear(); ui.Pays.Clear(); ui.PayOverride = null;
                ui.Chooser = chooser;
            }
            void PromptNoCancel(string name, Func<ChoicePrompt, bool> match)
            {
                ChoicePrompt p = ui.Prompts.LastOrDefault(match);
                Check(p != null && !p.Cancelable,
                    name + ": 취소 버튼 없음",
                    p == null ? "창 없음" : "cancelable=" + p.Cancelable);
            }

            // 01050 헐크 — 강제 반응 육체 자원 피해 2 대상 취소 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                Card hulk = g.NewCard("01050"); hulk.Zone = Zone.Play; hulk.MaxHp = hulk.Def.Hp; g.Play.Add(hulk);
                g.Deck.Insert(0, g.NewCard("01090"));   // 힘(육체)
                int villainDamage = g.Villain.Damage;
                Reset(p => p.Title.Contains("헐크") ? -1 : 0);   // 취소 누수 시뮬레이션
                g.AllyAttack(hulk, g.Villain);
                PromptNoCancel("01050 헐크 강제 반응", p => p.Title.Contains("헐크"));
                Check(g.Villain.Damage >= villainDamage + 2,
                    "01050 헐크: 취소 누수에도 피해 2 적용", "damage=" + g.Villain.Damage);
            }

            // 60105 "싸워라." — 강제 행동 피해 대상 취소 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                PutPlay(g, "01067");   // 마리아 힐(동료 후보)
                Card command = g.NewCard("60105");
                command.Zone = Zone.Play; command.Counters = 3; command.Owner = g.Active;
                g.Play.Add(command);
                Card ally = g.Play.First(c => c.Def.Code == "01067");
                int allyDamage = ally.Damage;
                Reset(p => p.Title.Contains("싸워라") ? -1 : 0);
                g.W112CheckCommandForced(g.Active);
                PromptNoCancel("60105 싸워라 강제 행동", p => p.Title.Contains("싸워라"));
                Check(g.Identity.Damage > 0 || ally.Damage > allyDamage,
                    "60105 싸워라: 취소 누수에도 피해 2 적용");
            }

            // 01084 닉 퓨리 — 강제 반응 피해 분기·위협 분기 취소 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                Card nick = g.NewCard("01084"); nick.Zone = Zone.Play; nick.MaxHp = nick.Def.Hp; g.Play.Add(nick);
                int villainDamage = g.Villain.Damage;
                Reset(p => p.PreviewCode == "01084" ? 2 : -1);
                new CoreAllyEnter_01084().OnEnterPlay(CardSystem.Runtime(g), nick);
                PromptNoCancel("01084 닉 퓨리 피해 대상", p => p.Title.Contains("닉 퓨리"));
                Check(g.Villain.Damage == villainDamage + 4,
                    "01084 닉 퓨리: 취소 누수에도 피해 4 적용", "damage=" + g.Villain.Damage);

                g.Threat = 5;
                Reset(p => p.PreviewCode == "01084" ? 0 : -1);
                new CoreAllyEnter_01084().OnEnterPlay(CardSystem.Runtime(g), nick);
                PromptNoCancel("01084 닉 퓨리 위협 음모", p => p.Title == "음모 선택");
                Check(g.Threat == 3, "01084 닉 퓨리: 취소 누수에도 위협 2 제거", "threat=" + g.Threat);
            }

            // 08019 닉 퓨리 재판 — 강제 반응 피해 분기 취소 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                Card nick = g.NewCard("08019"); nick.Zone = Zone.Play; nick.MaxHp = nick.Def.Hp; g.Play.Add(nick);
                int villainDamage = g.Villain.Damage;
                Reset(p => p.PreviewCode == "08019" ? 2 : -1);
                new Wave1BAlly_08019().OnEnterPlay(CardSystem.Runtime(g), nick);
                PromptNoCancel("08019 닉 퓨리 피해 대상", p => p.Title.Contains("닉 퓨리"));
                Check(g.Villain.Damage == villainDamage + 4,
                    "08019 닉 퓨리: 취소 누수에도 피해 4 적용", "damage=" + g.Villain.Damage);
            }

            // 50054·54021 닉 퓨리 시니어 — 강제 반응 강인함·위협 분기 취소 불가
            foreach (string code in new[] { "50054", "54021" })
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero;
                PutPlay(g, "01067");   // 마리아 힐(S.H.I.E.L.D. 동료 후보)
                PutPlay(g, "01084");   // 닉 퓨리(S.H.I.E.L.D. 동료 후보 2명째)
                Card nick = g.NewCard(code); nick.Zone = Zone.Play; nick.MaxHp = nick.Def.Hp; g.Play.Add(nick);
                // 구간53 P5 — 54021은 불가 선택지가 빠져 순서가 바뀌므로 태그로 고른다.
                Reset(p => p.PreviewCode == code
                    ? p.Options.FindIndex(o => (string)o.Tag == "tough") : -1);
                if (code == "50054") g.W91NickFurySrEnter(nick); else g.W98NickFurySrEnter(nick);
                PromptNoCancel(code + " 닉 퓨리 시니어 강인함 대상",
                    p => p.Title.Contains("닉 퓨리 시니어"));
                Check(g.Play.Any(c => (c.Status & Status.Tough) != 0),
                    code + " 닉 퓨리 시니어: 취소 누수에도 강인함 적용");

                g.Threat = 5;
                Reset(p => p.PreviewCode == code
                    ? p.Options.FindIndex(o => (string)o.Tag == "threat") : -1);
                if (code == "50054") g.W91NickFurySrEnter(nick); else g.W98NickFurySrEnter(nick);
                PromptNoCancel(code + " 닉 퓨리 시니어 위협 음모", p => p.Title == "음모 선택");
                Check(g.Threat == 2, code + " 닉 퓨리 시니어: 취소 누수에도 위협 3 제거",
                    "threat=" + g.Threat);
            }

            // 27104 도발적인 위압 · 27106 팀을 위한 희생 — 동률 선택 취소 불가(매복 오발동 방지)
            foreach (string code in new[] { "27104", "27106" })
            {
                Game g = NewSetup(ui, "sinister_six", Difficulty.Normal, "", "spider-man");
                // 동률 빌런 2명으로 맞춘다(체력·공격 모두 동률이면 두 카드 모두 선택 창).
                while (g.CrewVillains.Count > 2) g.CrewVillains.RemoveAt(g.CrewVillains.Count - 1);
                foreach (Card v in g.CrewVillains) { v.MaxHp = 20; v.Damage = 0; v.TempAtk = 5 - v.Def.Atk; }
                Card attach = g.NewCard(code);
                Reset(p => -1);
                bool ok = code == "27104"
                    ? new TauntingPresenceHandler().Attach(CardSystem.Runtime(g), attach)
                    : new TakeOneForTheTeamHandler().Attach(CardSystem.Runtime(g), attach);
                PromptNoCancel(code + " 동률 빌런 선택", p => p.Title.Contains("빌런"));
                Check(ok && attach.Host != null && g.CrewVillains.Count == 2,
                    code + ": 취소 누수에도 장착되고 매복 없음",
                    "host=" + (attach.Host?.Name ?? "없음") + " villains=" + g.CrewVillains.Count);
            }

            // 30027 고블러 글라이더 — 숙주 하수인 선택 취소 불가
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-ham");
                g.Minions.Clear();
                foreach (string minionCode in new[] { "01165", "01166" })
                {
                    Card m = g.NewCard(minionCode); m.Zone = Zone.Play; m.MaxHp = m.Def.Hp;
                    g.Minions.Add(m);
                }
                Card glider = g.NewCard("30027");
                Reset(p => -1);
                bool ok = new GobblerGliderHandler().Attach(CardSystem.Runtime(g), glider);
                PromptNoCancel("30027 고블러 글라이더 숙주 선택", p => p.Title.Contains("고블러 글라이더"));
                Check(ok && glider.Host != null && g.Minions.Contains(glider.Host),
                    "30027 고블러 글라이더: 취소 누수에도 하수인에게 장착");
            }

            // 55008b 탐욕의 무아경 — 강제 행동 플레이 취소 시 피해 1
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Hand.Clear();
                Card trance = g.NewCard("55008b");
                trance.Zone = Zone.Play; g.Play.Add(trance);
                // 뽑을 카드: 대상 선택이 필요한 이벤트(스윙 킥 01005)를 덱 맨 위에.
                g.Deck.Insert(0, g.NewCard("01005"));
                for (int i = 0; i < 6; i++) { Card r = g.NewCard("01088"); r.Zone = Zone.Hand; g.Hand.Add(r); }
                int identityDamage = g.Identity.Damage;
                // 플레이한다(0) → 대상 선택에서 취소(-1)해 플레이 전체 롤백.
                Reset(p => p.Title.Contains("탐욕의 무아경") ? 0 : -1);
                g.W99ForcedAction(trance);
                Check(g.Hand.Any(c => c.Def.Code == "01005") && g.Identity.Damage == identityDamage + 1,
                    "55008b 탐욕의 무아경: 플레이 취소 시 카드 남고 피해 1",
                    "damage=" + g.Identity.Damage);
            }

            // 이득 효과는 취소 허용으로 남긴다 — 도그풀(44013) 대상 창은 취소 가능.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
                g.Form = Form.Hero; g.Minions.Clear();
                int villainDamage = g.Villain.Damage;
                Reset(p => -1);
                g.W74DogpoolDefeat();
                ChoicePrompt p = ui.Prompts.LastOrDefault(x => x.Title.Contains("도그풀"));
                Check(p != null && p.Cancelable && g.Villain.Damage == villainDamage,
                    "44013 도그풀: 이득 효과라 취소 허용 유지");
            }
        }
    }
}
