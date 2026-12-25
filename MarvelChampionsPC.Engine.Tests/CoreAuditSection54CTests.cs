using System.Collections.Generic;
using System.Linq;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// 전수조사 구간54 묶음C — 근사 A1~A7 + 번역·데이터 T1~T5 (2026-12-25).
    /// A4(Epic Multiplayer 허깨비)는 단일 그룹 동치라 유지, A6은 구간53 P4에서
    /// 이미 고쳐진 유령 카드 제거를 재확인한다.
    /// </summary>
    public static partial class Program
    {
        private static Card S54CAttach(Game g, Card host, string code)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Owner = g.Active;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static Card S54CHand(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Hand;
            g.Hand.Add(c);
            return c;
        }

        private static Card S54CPlay(Game g, string code)
        {
            Card c = g.NewCard(code);
            c.Zone = Zone.Play;
            c.Owner = g.Active;
            if (c.Def.Hp > 0) c.MaxHp = c.Def.Hp;
            g.Play.Add(c);
            return c;
        }

        private static void CoreAuditSection54C20261225(StubUi ui)
        {
            Section("전수조사 구간54 묶음C 근사 A1~A7·번역 T1~T5 (2026-12-25)");
            ui.MultiChooser = null; ui.PayOverride = null;
            ui.Chooser = p => p.Cancelable ? -1 : 0;

            // ── A1 어둠의 홀(55036): 배반 취소 불가.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                Check(!g.W99TreacheriesCannotBeCanceled(), "A1 홀 없으면 취소 가능");
                Card scepter = S54CAttach(g, g.Villain, "55036");
                Check(g.W99TreacheriesCannotBeCanceled(), "A1 홀이 붙으면 배반 취소 불가 판정");
                g.VivianBlankedCards.Add(scepter);
                Check(!g.W99TreacheriesCannotBeCanceled(), "A1 본문 무효인 홀은 취소 불가 아님");
                g.VivianBlankedCards.Remove(scepter);

                // 향상된 스파이더센스(01004)를 들고 있어도 제시되지 않고 배반이 해결된다.
                g.Hand.Clear();
                S54CHand(g, "01004");
                S54CHand(g, "01057"); S54CHand(g, "01058");   // 자원 카드
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card treachery = g.NewCard("55050"); treachery.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(treachery);
                int promptsBefore = ui.Prompts.Count(p => p.Title == "향상된 스파이더센스");
                int log0 = g.Log.Count;
                ui.Chooser = p => p.Title == "향상된 스파이더센스" ? 0 : (p.Cancelable ? -1 : 0);
                g.RevealEncounterCard("테스트", null);
                Check(ui.Prompts.Count(p => p.Title == "향상된 스파이더센스") == promptsBefore,
                    "A1 취소 창 자체가 제시되지 않음");
                Check(g.Identity.Damage == 2 && g.EncounterDiscard.Contains(treachery),
                    "A1 배반(비열한 수법 피해 2)이 그대로 해결됨",
                    "dmg=" + g.Identity.Damage);
                Check(g.Log.Skip(log0).Any(l => l.Contains("취소할 수 없습니다")),
                    "A1 취소 불가 로그");
            }

            // ── A2 탐색 선택: 55023(덱+버린 더미)·55049(버린 더미).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear(); g.Minions.Clear();
                Card first = g.NewCard("55017"); first.Zone = Zone.EncounterDeck;
                Card second = g.NewCard("55018"); second.Zone = Zone.EncounterDiscard;
                g.EncounterDeck.Add(first); g.EncounterDiscard.Add(second);
                Card filler = g.NewCard("01103"); filler.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(filler);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, second));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                Card treachery = g.NewCard("55023");
                g.W99Treachery(treachery);
                Check(g.Minions.Contains(second) && !g.Minions.Contains(first),
                    "A2 55023 탐색은 고른 하수인(버린 더미 쪽)을 공개",
                    "minions=" + string.Join(",", g.Minions.Select(m => m.Def.Code)));
                Check(g.EncounterDeck.Contains(first) || g.EncounterDiscard.Contains(first),
                    "A2 고르지 않은 후보는 덱/버린 더미에 남음");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.EncounterDeck.Clear(); g2.EncounterDiscard.Clear(); g2.Minions.Clear();
                Card a = g2.NewCard("55017"); a.Zone = Zone.EncounterDiscard;
                Card b = g2.NewCard("55018"); b.Zone = Zone.EncounterDiscard;
                g2.EncounterDiscard.Add(a); g2.EncounterDiscard.Add(b);
                ui.Chooser = p =>
                {
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, b));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g2.W99Treachery(g2.NewCard("55049"));
                Check(g2.Minions.Contains(b) && !g2.Minions.Contains(a) &&
                      g2.EncounterDiscard.Contains(a),
                    "A2 55049 버린 더미 탐색도 고른 하수인을 공개");
            }

            // ── A3 집중(55034a/b) 클릭: 무동작 대신 안내.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                Card focus = S54CAttach(g, g.Villain, "55034a");
                int log0 = g.Log.Count;
                bool handled = g.W99CardAction(focus);
                Check(handled && g.Log.Skip(log0).Any(l => l.Contains("클릭으로 쓸 행동이 없습니다")),
                    "A3 집중 클릭 시 행동 없음 안내 로그");
                Card focusB = S54CAttach(g, g.Villain, "55034b");
                log0 = g.Log.Count;
                Check(g.W99CardAction(focusB) &&
                      g.Log.Skip(log0).Any(l => l.Contains("클릭으로 쓸 행동이 없습니다")),
                    "A3 완전한 집중도 같은 안내");
            }

            // ── A4 허깨비: 단일 그룹 동치 유지(데이터 HP 99·환영).
            {
                var def = CardDatabase.Get("55029b");
                Check(def.Hp == 99 && (def.Traits ?? "").Contains("Illusion"),
                    "A4 사라지는 허깨비 데이터(HP 99·[[환영]]) 유지 — Epic 미지원은 현행 유지");
            }

            // ── A5 시너지 후크: 공격/저지 이벤트에도 제시.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                Card env = S54CPlay(g, "55052"); env.Counters = 1;
                g.Hand.Clear();
                Card ev = S54CHand(g, "54015");          // 하나씩 (attack) 피해 2, 비용 1
                S54CHand(g, "54024");                    // 에너지 자원
                ui.Chooser = p =>
                {
                    if (p.Title == "위압적인 힘") return 0;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g.Villain));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g.PlayCard(ev);
                Check(g.Villain.Damage == 6 && env.Counters == 0,
                    "A5 공격 이벤트(피해 2)에 위압적인 힘 +4 적용",
                    "villain=" + g.Villain.Damage + " counters=" + env.Counters);

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                Card env2 = S54CPlay(g2, "55054"); env2.Counters = 1;
                g2.Threat = 10;
                g2.Hand.Clear();
                Card tev = S54CHand(g2, "04049");        // 구역 정리 (thwart) 위협 2, 비용 1
                S54CHand(g2, "01057");
                ui.Chooser = p =>
                {
                    if (p.Title == "거세지는 저항") return 0;
                    int i = p.Options.FindIndex(o => ReferenceEquals(o.Tag, g2.MainScheme));
                    return i >= 0 ? i : (p.Cancelable ? -1 : 0);
                };
                g2.PlayCard(tev);
                Check(g2.Threat == 4 && env2.Counters == 0,
                    "A5 저지 이벤트(위협 2)에 거세지는 저항 +4 적용",
                    "threat=" + g2.Threat + " counters=" + env2.Counters);
            }

            // ── A6 대체 카드: 유령 55026 없음, 뒷면 표시(구간53 P4 재확인).
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear();
                Card envy = S54CAttach(g, g.Identity, "55007b");
                g.Identity.Exhausted = true;
                int boostsBefore = g.Villain.FacedownBoosts.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.W99ForcedAction(envy);
                Check(g.Villain.FacedownBoosts.Count == boostsBefore &&
                      !g.Villain.FacedownBoosts.Any(c => c.Def.Code == "55026"),
                    "A6 빈 덱에서 유령 55026을 만들지 않음");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "winter-soldier", 54);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.EncounterDeck.Clear(); g2.EncounterDiscard.Clear();
                Card disc = g2.NewCard("54031"); disc.Zone = Zone.EncounterDiscard;
                g2.EncounterDiscard.Add(disc);
                Card envy2 = S54CAttach(g2, g2.Identity, "55007b");
                g2.Identity.Exhausted = true;
                g2.W99ForcedAction(envy2);
                Check(g2.Villain.FacedownBoosts.Contains(disc) && disc.FaceDown,
                    "A6 재섞은 실제 카드가 뒷면 부스트로 들어감");
            }

            // ── A7 끌림의 법칙(55021): 찾은 하수인도 버려진 것으로, 못 찾으면 재섞기+가속.
            {
                Game g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g.Form = Form.Hero; g.RecalcIdentity();
                g.EncounterDeck.Clear(); g.EncounterDiscard.Clear(); g.Minions.Clear();
                Card t = g.NewCard("55050"); t.Zone = Zone.EncounterDeck;
                Card enthralled = g.NewCard("55017"); enthralled.Zone = Zone.EncounterDeck;
                Card rest = g.NewCard("01103"); rest.Zone = Zone.EncounterDeck;
                g.EncounterDeck.Add(t); g.EncounterDeck.Add(enthralled); g.EncounterDeck.Add(rest);
                Card scheme = S54CPlay(g, "55021");
                int log0 = g.Log.Count;
                ui.Chooser = p => p.Cancelable ? -1 : 0;
                g.W99SideSchemeRevealed(scheme);
                Check(g.Minions.Contains(enthralled) && g.EncounterDiscard.Contains(t),
                    "A7 [[매료된]] 하수인을 찾아 공개, 앞 카드는 버려짐");
                Check(g.Log.Skip(log0).Any(l => l.Contains("매료된 졸개") && l.Contains("버립니다")),
                    "A7 찾은 하수인도 '버려진' 것으로 로그");

                Game g2 = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man", 54);
                g2.Form = Form.Hero; g2.RecalcIdentity();
                g2.EncounterDeck.Clear(); g2.EncounterDiscard.Clear(); g2.Minions.Clear();
                Card x1 = g2.NewCard("55050"); x1.Zone = Zone.EncounterDeck;
                Card x2 = g2.NewCard("01103"); x2.Zone = Zone.EncounterDeck;
                Card old = g2.NewCard("55026"); old.Zone = Zone.EncounterDiscard;
                g2.EncounterDeck.Add(x1); g2.EncounterDeck.Add(x2);
                g2.EncounterDiscard.Add(old);
                Card scheme2 = S54CPlay(g2, "55021");
                int accelBefore = g2.MainAccel;
                int log1 = g2.Log.Count;
                g2.W99SideSchemeRevealed(scheme2);
                Check(g2.Minions.Count == 0 && g2.MainAccel == accelBefore + 1 &&
                      g2.EncounterDeck.Count == 3 && g2.EncounterDiscard.Count == 0,
                    "A7 못 찾고 덱이 비면 재섞기+가속 1, 새 덱에서 이어 찾지 않음",
                    "accel=" + g2.MainAccel + " deck=" + g2.EncounterDeck.Count);
                Check(g2.Log.Skip(log1).Any(l => l.Contains("찾지 못했습니다")),
                    "A7 못 찾음 로그");
            }

            // ── T1~T5 번역·데이터.
            {
                // T3: 55035 textEn 'identiy'는 CDB 원문과 같은 실물 오타라 유지, 한글은 정상.
                var chains = CardDatabase.Get("55035");
                Check(chains.TextEn.Contains("identiy") && chains.Text.Contains("아이덴티티에게 장착"),
                    "T3 55035 영문 오타(identiy)는 실물대로 유지, 한글 정상");

                // T4: ★부스트 11장 boostText(한글)·boostTextEn(영문) 모두 존재하고 원문과 일치.
                string[] boostCodes = { "55012", "55013", "55014", "55017", "55018", "55021",
                                        "55026", "55047", "55049", "55050", "55060" };
                bool boostOk = boostCodes.All(code =>
                {
                    var d = CardDatabase.Get(code);
                    return !string.IsNullOrEmpty(d.BoostText) &&
                           !string.IsNullOrEmpty(d.BoostTextEn) &&
                           d.TextEn.Contains(d.BoostTextEn);
                });
                Check(boostOk, "T4 ★부스트 11장 boostText·boostTextEn 존재·원문 일치");

                // T1/T2: 양면·뒷면 수치 표본(집중·아바타·1B·세계들의 충돌).
                Check(CardDatabase.Get("55029a").Hp == 15 && CardDatabase.Get("55030a").Atk == 2 &&
                      CardDatabase.Get("55033b").Threat == 8 && CardDatabase.Get("55028b").Threat == 2,
                    "T1 아바타 HP15·1B 목표 8·세계들의 충돌 2 수치 유지");

                // T5: 용어 일관 표본.
                Check(CardDatabase.Get("55052").Text.Contains("시너지 카운터") &&
                      CardDatabase.Get("55036").Text.Contains("배반 카드는 취소할 수 없습니다") &&
                      CardDatabase.Get("55021").Text.Contains("[[매료된]]"),
                    "T5 시너지·취소 불가·[[매료된]] 용어 유지");
            }

            ui.Chooser = p => p.Cancelable ? -1 : 0;
        }
    }
}
