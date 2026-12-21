using System;
using System.Threading.Tasks;
using AVFoundation;
using Foundation;
using UIKit;

namespace MarvelChampionsPC.Mobile
{
    /// <summary>
    /// 앱 델리게이트 — 창 하나에 게임 화면(MainViewController)을 올리고, 화면 방향을 가로로 고정한다.
    /// (Info.plist 의 UISupportedInterfaceOrientations 에도 가로만 적혀 있다.)
    /// </summary>
    [Register("AppDelegate")]
    public sealed class AppDelegate : UIApplicationDelegate
    {
        private UIWindow _window;

        public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
        {
            try
            {
                // 처리되지 않은 예외를 콘솔(기기 로그)에 남긴다 — 시작 실패 원인 추적용.
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                    Console.WriteLine("[MC] 처리되지 않은 예외: " + e.ExceptionObject);
                TaskScheduler.UnobservedTaskException += (s, e) =>
                {
                    Console.WriteLine("[MC] 관찰되지 않은 Task 예외: " + e.Exception);
                    e.SetObserved();
                };
            }
            catch { }
            try
            {
                ConfigureAudioSession();
                _window = new UIWindow(UIScreen.MainScreen.Bounds);
                _window.BackgroundColor = UIColor.Black;
                _window.RootViewController = new MainViewController();
            }
            catch (Exception ex)
            {
                // 시작 단계 예외로 그냥 튕기지 않게, 사유를 화면에 남긴다.
                Console.WriteLine("[MC] 시작 실패: " + ex);
                try
                {
                    UIViewController vc = new UIViewController();
                    UILabel label = new UILabel(UIScreen.MainScreen.Bounds)
                    {
                        Text = "시작 실패: " + ex.Message,
                        TextColor = UIColor.White,
                        BackgroundColor = UIColor.Black,
                        Lines = 0,
                        TextAlignment = UITextAlignment.Center
                    };
                    vc.View.AddSubview(label);
                    if (_window == null) _window = new UIWindow(UIScreen.MainScreen.Bounds);
                    _window.BackgroundColor = UIColor.Black;
                    _window.RootViewController = vc;
                }
                catch (Exception ex2)
                {
                    Console.WriteLine("[MC] 시작 실패 화면도 그리지 못했습니다: " + ex2);
                }
            }
            try { _window.MakeKeyAndVisible(); }
            catch (Exception ex) { Console.WriteLine("[MC] 창 표시 실패: " + ex); }
            return true;
        }

        /// <summary>
        /// 게임 사운드용 오디오 세션 — .ambient 라 무음(진동) 스위치를 따르고,
        /// 다른 앱 음악을 끊지 않으며, 잠금 화면 "재생 중"에 뜨지 않는다.
        /// 실제 소리는 WKWebView 안 WebAudio 가 내고(sound.js 가
        /// navigator.audioSession.type='ambient' 로 고정), 웹 프로세스 세션은
        /// 앱 세션과 별개라 이 설정만으로는 웹 소리를 못 바꾼다. 그래도 앱
        /// 쪽 세션을 같은 성격으로 맞춰 두어, 네이티브 소리가 생겨도
        /// .playback 으로 새지 않게 한다. (2026-12-17: HTML audio 재생이
        /// 세션을 .playback 으로 올려 무음 모드에서도 소리가 나고
        /// "재생 중"에 게임이 뜨던 문제)
        /// </summary>
        private static void ConfigureAudioSession()
        {
            try
            {
                AVAudioSession session = AVAudioSession.SharedInstance();
                NSError error;
                session.SetCategory(AVAudioSessionCategory.Ambient,
                    AVAudioSessionCategoryOptions.MixWithOthers, out error);
                if (error != null)
                    Console.WriteLine("[MC] 오디오 세션 카테고리 설정 실패: " + error.LocalizedDescription);
                session.SetActive(true, out error);
                if (error != null)
                    Console.WriteLine("[MC] 오디오 세션 활성화 실패: " + error.LocalizedDescription);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[MC] 오디오 세션 설정 실패: " + ex.Message);
            }
        }

        /// <summary>
        /// 백그라운드에서 돌아올 때 오디오 세션을 다시 활성화한다.
        /// 앱을 내리거나 통화 인터럽트가 오면 세션이 비활성화될 수 있어,
        /// 실행 때 한 번만 켜 두면 복귀 뒤 소리가 안 날 수 있다.
        /// (2026-12-19: 내렸다 올리면 사운드가 사라짐 — 웹 쪽 interrupted
        /// 컨텍스트 복구는 sound.js recoverAudio 가 맡는다.)
        /// </summary>
        public override void WillEnterForeground(UIApplication application)
        {
            base.WillEnterForeground(application);
            ConfigureAudioSession();
        }

        public override void OnActivated(UIApplication application)
        {
            base.OnActivated(application);
            ConfigureAudioSession();
        }

        /// <summary>아이폰·아이패드 모두 가로만 허용한다.</summary>
        public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations(UIApplication application, UIWindow forWindow)
        {
            return UIInterfaceOrientationMask.Landscape;
        }
    }
}
