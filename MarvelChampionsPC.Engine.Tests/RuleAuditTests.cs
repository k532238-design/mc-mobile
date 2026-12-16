using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.EngineTests
{
    /// <summary>
    /// v3.8 — 영문 원문(textEn) ↔ 코드·데이터 자동 감사기 연동.
    ///
    /// 실제 감사 로직은 tools/audit_card_rules.py 가 단일 소유한다(리포트 build/RULE_AUDIT_REPORT.md).
    /// 이 테스트는
    ///  · 감사기가 실제로 돌았는지(리포트가 이 cards.json 을 대상으로 만들어졌는지),
    ///  · 베이스라인 이후 새 오류가 없는지
    /// 를 확인해, 카드/웨이브를 추가했을 때 감사기가 조용히 낡은 채로 남지 않게 한다.
    ///
    /// 리포트가 없거나 cards.json 보다 오래되면 파이썬 감사기를 직접 실행한다.
    /// 감사 도구(tools/audit_card_rules.py)가 작업본에 없으면(패치만 받은 환경 등)
    /// 최신 리포트도 없을 때 이 구간을 실패가 아니라 건너뜀으로 처리한다.
    /// </summary>
    public static partial class Program
    {
        private static string AuditProjectRoot()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                try
                {
                    DirectoryInfo d = new DirectoryInfo(start);
                    for (int i = 0; i < 7 && d != null; i++, d = d.Parent)
                        if (Directory.Exists(Path.Combine(d.FullName, "MarvelChampionsPC.Engine")))
                            return d.FullName;
                }
                catch { }
            }
            return Directory.GetCurrentDirectory();
        }

        private static string RunRuleAuditScript(string root)
        {
            string script = Path.Combine(root, "tools", "audit_card_rules.py");
            if (!File.Exists(script)) return "감사 스크립트가 없습니다: " + script;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "python3",
                    Arguments = "\"" + script + "\"",
                    WorkingDirectory = root,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    string error = p.StandardError.ReadToEnd();
                    p.WaitForExit(120000);
                    if (p.ExitCode != 0) return "감사기 종료 코드 " + p.ExitCode + " " + error;
                    return null;
                }
            }
            catch (Exception ex)
            {
                return "감사기 실행 실패: " + ex.Message;
            }
        }

        private static void RuleAuditTests()
        {
            Section("v3.8 — 원문(textEn) ↔ 데이터·코드 자동 감사");

            string root = AuditProjectRoot();
            string jsonPath = Path.Combine(root, "build", "rule_audit.json");
            string cardsPath = Path.Combine(root, "MarvelChampionsPC.Engine", "Data", "cards.json");

            bool stale = !File.Exists(jsonPath) ||
                         (File.Exists(cardsPath) && File.GetLastWriteTimeUtc(cardsPath) > File.GetLastWriteTimeUtc(jsonPath));

            // 감사 도구가 없고 쓸 수 있는 최신 리포트도 없으면 환경 문제이므로 건너뛴다.
            // (리포트가 최신이면 도구가 없어도 아래 수치 검사는 그대로 수행한다.)
            string scriptPath = Path.Combine(root, "tools", "audit_card_rules.py");
            if (stale && !File.Exists(scriptPath))
            {
                Console.WriteLine("    건너뜀: 감사 도구(tools/audit_card_rules.py)와 최신 리포트(build/rule_audit.json)가 없어 이 구간을 검사하지 않습니다.");
                return;
            }

            string runError = null;
            if (stale)
            {
                runError = RunRuleAuditScript(root);
                Check(runError == null, "감사기 실행", runError ?? "python3 tools/audit_card_rules.py");
            }
            else
            {
                Check(true, "감사 리포트가 최신", jsonPath);
            }

            if (!File.Exists(jsonPath))
            {
                Check(false, "감사 리포트 존재", jsonPath);
                return;
            }

            int cardCount = 0, scenarioCount = 0, errorCount = -1, noteCount = 0, accepted = 0;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(jsonPath)))
                {
                    JsonElement r = doc.RootElement;
                    cardCount = r.GetProperty("cardCount").GetInt32();
                    scenarioCount = r.GetProperty("scenarioCount").GetInt32();
                    errorCount = r.GetProperty("errorCount").GetInt32();
                    noteCount = r.GetProperty("noteCount").GetInt32();
                    accepted = r.GetProperty("acceptedCount").GetInt32();
                }
            }
            catch (Exception ex)
            {
                Check(false, "감사 리포트 읽기", ex.Message);
                return;
            }

            Check(cardCount == CardDatabase.All.Count, "감사 대상 카드 수가 cards.json 과 같다",
                cardCount + " vs " + CardDatabase.All.Count);
            Check(scenarioCount == CardDatabase.Scenarios.Count, "감사 대상 시나리오 수가 같다",
                scenarioCount + " vs " + CardDatabase.Scenarios.Count);
            Check(errorCount == 0, "베이스라인 이후 새 규칙 오류 없음",
                errorCount == 0 ? "" : errorCount + "건 — build/RULE_AUDIT_REPORT.md 참조");
            Console.WriteLine($"    감사 요약: 카드 {cardCount}장 · 신규 오류 {errorCount}건 · 확인 필요 {noteCount}건 · 기존 적발(수용) {accepted}건");
            Console.WriteLine($"    리포트: {Path.Combine(root, "build", "RULE_AUDIT_REPORT.md")}");
        }
    }
}
