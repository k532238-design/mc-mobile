using System;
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
            _window = new UIWindow(UIScreen.MainScreen.Bounds);
            _window.BackgroundColor = UIColor.Black;
            _window.RootViewController = new MainViewController();
            _window.MakeKeyAndVisible();
            return true;
        }

        /// <summary>아이폰·아이패드 모두 가로만 허용한다.</summary>
        public override UIInterfaceOrientationMask GetSupportedInterfaceOrientations(UIApplication application, UIWindow forWindow)
        {
            return UIInterfaceOrientationMask.Landscape;
        }
    }
}
