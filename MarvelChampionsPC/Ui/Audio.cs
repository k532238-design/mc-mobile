using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Ui
{
    /// <summary>
    /// Assets/Sounds 의 WAV 효과음과 배경 음악(BGM)을 재생한다.
    /// 오디오 장치가 없거나 파일/코덱이 없어도 예외 없이 조용히 넘어간다.
    /// </summary>
    public static class Audio
    {
        private static readonly Dictionary<SoundKind, MediaPlayer> Players = new Dictionary<SoundKind, MediaPlayer>();
        private static readonly HashSet<SoundKind> Failed = new HashSet<SoundKind>();
        private static readonly DateTime[] _lastHit = { DateTime.MinValue, DateTime.MinValue };
        /// <summary>v1.9.9 — 클릭음 중복 방지 시각. 버튼 자체와 호출부가 둘 다 요청해도 한 번만 낸다.</summary>
        private static DateTime _lastClick = DateTime.MinValue;

        /// <summary>효과음 켜기/끄기 — 마스터 볼륨과 연동된다(0이면 꺼짐).</summary>
        public static bool Enabled = true;

        /// <summary>배경 음악 켜기/끄기 — 마스터 볼륨과 연동된다(0이면 꺼짐).</summary>
        public static bool BgmEnabled = true;

        /// <summary>마스터 볼륨 0.0~1.0 — BGM·효과음 공통.</summary>
        public static double MasterVolume { get; private set; } = 1.0;

        /// <summary>음소거 해제 시 되돌릴 직전 볼륨.</summary>
        private static double _volumeBeforeMute = 1.0;

        /// <summary>마스터 볼륨 설정 — BGM과 재생 중인 효과음에 즉시 반영한다.</summary>
        public static void SetMasterVolume(double volume)
        {
            MasterVolume = Math.Max(0.0, Math.Min(1.0, volume));
            Enabled = MasterVolume > 0.001;
            BgmEnabled = Enabled;
            ApplyBgmVolume();
            foreach (MediaPlayer player in Players.Values)
            {
                try { player.Volume = MasterVolume; } catch { }
            }
        }

        /// <summary>배경 음악 볼륨 — 잔잔하게.</summary>
        public const double BgmVolume = 0.18;

        private static MediaPlayer _bgm;
        private static bool _bgmFailed;
        private static bool _bgmStarted;

        private static string FileName(SoundKind kind)
        {
            switch (kind)
            {
                case SoundKind.PlayCard: return "card_play.wav";
                case SoundKind.Slam: return "card_slam.wav";
                case SoundKind.HitLight: return "hit_light.wav";
                case SoundKind.HitHeavy: return "hit_heavy.wav";
                case SoundKind.Thwart: return "thwart.wav";
                case SoundKind.Heal: return "heal.wav";
                case SoundKind.Draw: return "draw.wav";
                case SoundKind.Bad: return "bad.wav";
                case SoundKind.Win: return "win.wav";
                case SoundKind.Lose: return "lose.wav";
                case SoundKind.Phase: return "phase.wav";
                case SoundKind.Transform: return "transform.wav";
                case SoundKind.Reveal: return "reveal.wav";
                case SoundKind.Deny: return "deny.wav";
                case SoundKind.Impact: return "phase_slam.wav";
                case SoundKind.DeckAdd: return "deck_add.wav";
                case SoundKind.DeckRemove: return "deck_remove.wav";
                case SoundKind.Shuffle: return "shuffle.wav";
                case SoundKind.CardSnap: return "card_snap.wav";
                default: return "click.wav";
            }
        }

        public static void Play(SoundKind kind)
        {
            if (!Enabled) return;
            if (Failed.Contains(kind)) return;
            // v1.9.9 — 클릭음은 ChamferButton 이 스스로 내고, 버튼을 만든 쪽도 낼 수 있다.
            //   같은 순간에 두 번 요청해도 한 번만 들리게 60ms 안의 클릭은 버린다.
            if (kind == SoundKind.Click)
            {
                DateTime nowClick = DateTime.UtcNow;
                if ((nowClick - _lastClick).TotalMilliseconds < 60) return;
                _lastClick = nowClick;
            }
            // 타격음은 연출과 엔진이 거의 동시에 요청한다 — 0.3초 안의 같은 소리는 한 번만 낸다.
            if (kind == SoundKind.HitLight || kind == SoundKind.HitHeavy)
            {
                DateTime now = DateTime.UtcNow;
                if ((now - _lastHit[kind == SoundKind.HitHeavy ? 0 : 1]).TotalMilliseconds < 300) return;
                _lastHit[kind == SoundKind.HitHeavy ? 0 : 1] = now;
            }
            try
            {
                MediaPlayer player;
                if (!Players.TryGetValue(kind, out player))
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds", FileName(kind));
                    if (!File.Exists(path))
                    {
                        Failed.Add(kind);
                        return;
                    }
                    player = new MediaPlayer();
                    SoundKind captured = kind;
                    player.MediaFailed += (s, e) => Failed.Add(captured);
                    player.Open(new Uri(path));
                    Players[kind] = player;
                }
                // SoundPlayer 시절과 같은 거동: 같은 종류를 다시 울리면 처음부터 재생한다.
                player.Stop();
                player.Position = TimeSpan.Zero;
                player.Volume = MasterVolume;
                player.Play();
            }
            catch
            {
                // 오디오 장치 없음 등 — 게임 진행에는 영향이 없어야 한다.
                Failed.Add(kind);
            }
        }

        // ────────────────────────────────────────── 배경 음악

        /// <summary>BGM 을 무한 반복 재생한다. 실패하면 조용히 포기한다.</summary>
        public static void StartBgm()
        {
            if (_bgmStarted || _bgmFailed) return;
            _bgmStarted = true;
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds", "bgm.mp3");
                if (!File.Exists(path))
                {
                    _bgmFailed = true;
                    return;
                }
                _bgm = new MediaPlayer();
                _bgm.MediaEnded += (s, e) =>
                {
                    try
                    {
                        _bgm.Position = TimeSpan.Zero;
                        _bgm.Play();
                    }
                    catch { }
                };
                _bgm.MediaFailed += (s, e) =>
                {
                    _bgmFailed = true;
                    try { _bgm.Close(); } catch { }
                    _bgm = null;
                };
                _bgm.Open(new Uri(path));
                ApplyBgmVolume();
                _bgm.Play();
            }
            catch
            {
                _bgmFailed = true;
                _bgm = null;
            }
        }

        /// <summary>음소거 토글 — 볼륨 0과 직전 볼륨 사이를 오간다(기존 호출부 호환용).</summary>
        public static bool ToggleMute()
        {
            if (MasterVolume > 0.001)
            {
                _volumeBeforeMute = MasterVolume;
                SetMasterVolume(0.0);
            }
            else
            {
                SetMasterVolume(_volumeBeforeMute > 0.001 ? _volumeBeforeMute : 1.0);
            }
            return Enabled;                      // 새 상태(켜짐 여부)
        }

        private static void ApplyBgmVolume()
        {
            try
            {
                if (_bgm != null) _bgm.Volume = (BgmEnabled && MasterVolume > 0.001) ? BgmVolume * MasterVolume : 0.0;
            }
            catch { }
        }
    }
}
