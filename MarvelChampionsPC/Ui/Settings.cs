using System;
using System.IO;
using System.Text.Json;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// PC판 옵션 값 — 옵션 창의 볼륨·전체화면.
    /// (v3.17.20 전에는 이 값을 어디에도 저장하지 않아 껐다 켜면 기본값으로 돌아갔다.)
    /// </summary>
    public sealed class AppSettings
    {
        /// <summary>마스터 볼륨 0~100 (옵션 슬라이더의 퍼센트 값 그대로).</summary>
        public int Volume { get; set; } = 100;

        /// <summary>전체화면(테두리 없음 + 최대화)으로 켤지.</summary>
        public bool Fullscreen { get; set; }
    }

    /// <summary>
    /// PC 설정 저장소 — 실행 파일 옆 settings.json.
    ///
    /// · 위치는 progress.json 과 같은 규칙(SavePaths.ExeDirectory = Environment.ProcessPath 기준).
    ///   단일 EXE(IncludeAllContentForSelfExtract)에서 AppContext.BaseDirectory 를 쓰면
    ///   임시 추출 폴더라 실행할 때마다 사라지므로 여기서도 EXE 옆을 쓴다.
    /// · 바꾼 즉시 Save() 한다(볼륨 슬라이더 ValueChanged · 전체화면 토글). 다음 실행 때 Load() 로 복원.
    /// · 파일이 없거나 깨졌으면 기본값(볼륨 100 · 창모드)으로 시작한다.
    /// </summary>
    public static class SettingsStore
    {
        public const string FileName = "settings.json";

        /// <summary>지금 적용 중인 설정(Load 후 각 조작부가 SetVolume/SetFullscreen 으로 바꾼다).</summary>
        public static AppSettings Current { get; private set; } = new AppSettings();

        /// <summary>실행 파일 옆 settings.json — 단일 EXE 여도 임시 추출 폴더가 아닌 EXE 옆.</summary>
        public static string DefaultPath => Path.Combine(SavePaths.ExeDirectory, FileName);

        /// <summary>설정 파일을 읽어 Current 에 넣는다. 파일이 없으면 기본값.</summary>
        public static AppSettings Load()
        {
            Current = Read();
            return Current;
        }

        public static AppSettings Read(string path = null)
        {
            var s = new AppSettings();
            try
            {
                string file = string.IsNullOrEmpty(path) ? DefaultPath : path;
                if (string.IsNullOrEmpty(path) && !File.Exists(file))
                {
                    // 옛 버전이 임시 추출 폴더(AppContext.BaseDirectory)에 남긴 설정이 있으면 한 번 읽어 온다.
                    // 저장은 언제나 DefaultPath(EXE 옆)로 간다.
                    string legacy = Path.Combine(AppContext.BaseDirectory, FileName);
                    if (!string.Equals(legacy, file, StringComparison.OrdinalIgnoreCase) && File.Exists(legacy))
                        file = legacy;
                }
                if (!File.Exists(file)) return s;
                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file)))
                {
                    JsonElement root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object) return s;
                    JsonElement v;
                    if (root.TryGetProperty("volume", out v) && v.ValueKind == JsonValueKind.Number)
                    {
                        double d;
                        if (v.TryGetDouble(out d) && !double.IsNaN(d) && !double.IsInfinity(d))
                            s.Volume = ClampVolume((int)Math.Round(d));
                    }
                    if (root.TryGetProperty("fullscreen", out v) &&
                        (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False))
                    {
                        s.Fullscreen = v.GetBoolean();
                    }
                }
                return s;
            }
            catch
            {
                return new AppSettings();
            }
        }

        /// <summary>Current 를 settings.json 에 쓴다(임시 파일에 쓴 뒤 바꿔 끼워 반쯤 쓰인 파일을 남기지 않는다).</summary>
        public static void Save()
        {
            try
            {
                AppSettings s = Current ?? new AppSettings();
                string file = DefaultPath;
                string dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = file + ".tmp";
                using (var stream = File.Create(tmp))
                using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
                {
                    w.WriteStartObject();
                    w.WriteNumber("version", 1);
                    w.WriteNumber("volume", ClampVolume(s.Volume));
                    w.WriteBoolean("fullscreen", s.Fullscreen);
                    w.WriteString("savedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    w.WriteEndObject();
                }
                File.Move(tmp, file, true);
            }
            catch
            {
                // 읽기 전용 폴더 등에 놓였을 때 — 이번 실행 동안은 값이 그대로 적용된다.
            }
        }

        /// <summary>볼륨(0~100)을 바꾸고 즉시 저장한다.</summary>
        public static void SetVolume(int volume)
        {
            if (Current == null) Current = new AppSettings();
            Current.Volume = ClampVolume(volume);
            Save();
        }

        /// <summary>전체화면 여부를 바꾸고 즉시 저장한다.</summary>
        public static void SetFullscreen(bool fullscreen)
        {
            if (Current == null) Current = new AppSettings();
            Current.Fullscreen = fullscreen;
            Save();
        }

        public static int ClampVolume(int volume)
        {
            if (volume < 0) return 0;
            if (volume > 100) return 100;
            return volume;
        }
    }
}
