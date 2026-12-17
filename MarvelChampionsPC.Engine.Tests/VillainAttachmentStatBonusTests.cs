using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    public static partial class Program
    {
        // 빌런 장착물 인쇄 수치 보정 전수 대조(2026-12-17):
        // 실물 카드 왼쪽 +N ATK/SCH 아이콘이 cards.json atk/sch 0으로 빠져 있던 13장.
        // 본문(textEn)에는 인쇄 아이콘 수치가 없으므로 데이터 필드가 정본이다.
        private static Card AttachForStatTest(Game g, string code, Card host)
        {
            Card a = g.NewCard(code);
            a.Zone = Zone.Play;
            a.Host = host;
            host.Attachments.Add(a);
            return a;
        }

        private static void VillainAttachmentStatBonus(StubUi ui)
        {
            Section("빌런 장착물 인쇄 수치 보정 — 헤라클레스의 망토 +3 등 13장");

            // 데이터 표 자체가 실물 인쇄 아이콘과 같은지.
            var expected = new[]
            {
                ("01153", 1, 0), ("04119", 2, 2), ("16056", 2, 0), ("16064", 1, 0),
                ("16109", 1, 1), ("16122", 3, 0), ("16149", 1, 1), ("19028", 2, 0),
                ("21104", 1, 0), ("22030", 1, 0), ("27089", 3, 0), ("27090", 0, 1),
                ("29031", 1, 0),
            };
            foreach (var (code, atk, sch) in expected)
            {
                CardDef d = CardDatabase.Get(code);
                Check(d.Atk == atk && d.Sch == sch,
                    code + " " + d.Ko + " 인쇄 보정 atk " + atk + "/sch " + sch,
                    "atk " + d.Atk + "/sch " + d.Sch);
            }

            var g = NewSetup(ui, "rhino", Difficulty.Normal, "bomb_scare", "spider-man");
            g.Form = Form.Hero;

            // 헤라클레스의 망토(16122) — 빌런에게 붙으면 공격 +3.
            int villainAtk0 = g.VillainAtk;
            Card cloak = AttachForStatTest(g, "16122", g.Villain);
            Check(g.VillainAtk == villainAtk0 + 3,
                "16122 헤라클레스의 망토: 빌런 공격 +3",
                villainAtk0 + " → " + g.VillainAtk);
            g.Villain.Attachments.Remove(cloak);

            // 망토가 하수인에게 붙어도 +3(가장 낮은 공격의 적).
            Card minion = g.NewCard("01101");
            minion.Zone = Zone.Play;
            minion.MaxHp = minion.Def.Hp;
            g.Minions.Add(minion);
            int minionAtk0 = g.MinionAtk(minion);
            int minionSch0 = g.EnemySchemeValue(minion);
            cloak.Host = minion;
            minion.Attachments.Add(cloak);
            Check(g.MinionAtk(minion) == minionAtk0 + 3,
                "16122 헤라클레스의 망토: 하수인 공격 +3",
                minionAtk0 + " → " + g.MinionAtk(minion));
            minion.Attachments.Remove(cloak);

            // 신경 이식 장치(04119) — 하수인 공격·암약 각 +2.
            Card implants = AttachForStatTest(g, "04119", minion);
            Check(g.MinionAtk(minion) == minionAtk0 + 2 &&
                  g.EnemySchemeValue(minion) == minionSch0 + 2,
                "04119 신경 이식 장치: 하수인 공격 +2·암약 +2",
                "atk " + minionAtk0 + " → " + g.MinionAtk(minion) +
                ", sch " + minionSch0 + " → " + g.EnemySchemeValue(minion));
            minion.Attachments.Remove(implants);

            // 하수인 대표 케이스: 바주카 +2, 도전 수락 +2, 사이보그 기술 +1, 치명적인 무기 +1.
            foreach (var (code, bonus) in new[] { ("16056", 2), ("19028", 2), ("29031", 1), ("22030", 1) })
            {
                Card a = AttachForStatTest(g, code, minion);
                Check(g.MinionAtk(minion) == minionAtk0 + bonus,
                    code + " " + a.Name + ": 하수인 공격 +" + bonus,
                    minionAtk0 + " → " + g.MinionAtk(minion));
                minion.Attachments.Remove(a);
            }

            // 빌런 대표 케이스: 충격 파동포·드랭의 창·코버스의 글레이브 +1, 거대한 환각 +3.
            foreach (var (code, bonus) in new[] { ("01153", 1), ("16064", 1), ("21104", 1), ("27089", 3) })
            {
                Card a = AttachForStatTest(g, code, g.Villain);
                Check(g.VillainAtk == villainAtk0 + bonus,
                    code + " " + a.Name + ": 빌런 공격 +" + bonus,
                    villainAtk0 + " → " + g.VillainAtk);
                g.Villain.Attachments.Remove(a);
            }

            // 유니버설 웨폰(16109)·파워 스톤(16149) — 빌런 공격·암약 각 +1.
            int villainSch0 = g.VillainScheme;
            foreach (string code in new[] { "16109", "16149" })
            {
                Card a = AttachForStatTest(g, code, g.Villain);
                Check(g.VillainAtk == villainAtk0 + 1 && g.VillainScheme == villainSch0 + 1,
                    code + " " + a.Name + ": 빌런 공격 +1·암약 +1",
                    "atk " + villainAtk0 + " → " + g.VillainAtk +
                    ", sch " + villainSch0 + " → " + g.VillainScheme);
                g.Villain.Attachments.Remove(a);
            }

            // 교묘한 신기루(27090) — 빌런 암약 +1.
            Card mirage = AttachForStatTest(g, "27090", g.Villain);
            Check(g.VillainScheme == villainSch0 + 1,
                "27090 교묘한 신기루: 빌런 암약 +1",
                villainSch0 + " → " + g.VillainScheme);
            g.Villain.Attachments.Remove(mirage);

            // 파워 스톤이 히어로에게 붙으면 저지·공격 각 +1, 치명적인 무기는 공격 +1.
            int heroAtk0 = g.HeroAtk;
            int heroThw0 = g.HeroThw;
            Card stone = AttachForStatTest(g, "16149", g.Identity);
            Check(g.HeroAtk == heroAtk0 + 1 && g.HeroThw == heroThw0 + 1,
                "16149 파워 스톤: 히어로 공격 +1·저지 +1",
                "atk " + heroAtk0 + " → " + g.HeroAtk + ", thw " + heroThw0 + " → " + g.HeroThw);
            g.Identity.Attachments.Remove(stone);

            Card lethal = AttachForStatTest(g, "22030", g.Identity);
            Check(g.HeroAtk == heroAtk0 + 1,
                "22030 치명적인 무기: 히어로 공격 +1",
                heroAtk0 + " → " + g.HeroAtk);
            g.Identity.Attachments.Remove(lethal);

            // 치명적인 무기가 동료에게 붙어도 공격 +1.
            Card ally = g.NewCard("01002");
            ally.Zone = Zone.Play;
            ally.MaxHp = ally.Def.Hp;
            g.Play.Add(ally);
            int allyAtk0 = g.AllyAtk(ally);
            lethal.Host = ally;
            ally.Attachments.Add(lethal);
            Check(g.AllyAtk(ally) == allyAtk0 + 1,
                "22030 치명적인 무기: 동료 공격 +1",
                allyAtk0 + " → " + g.AllyAtk(ally));
        }
    }
}
