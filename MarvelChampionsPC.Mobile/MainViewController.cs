using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Foundation;
using UIKit;
using WebKit;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;
using MarvelChampionsPC.Mobile.Pack;

namespace MarvelChampionsPC.Mobile
{
    /// <summary>
    /// 게임 화면 — WKWebView 하나에 화면(index.html)을 띄운다.
    ///
    ///  · 기본 경로는 보호 팩이다: 난독화·암호화된 web.pak(EmbeddedResource)을
    ///    <see cref="PackSchemeHandler"/> 가 복호화해 mc-app://local/index.html 로 서빙한다.
    ///    cards/ 그림은 기기 캐시에서, ui/ 그림은 번들 파일에서 같은 스킴으로 스트리밍한다.
    ///  · 팩이 없을 때만(Debug 빌드에서 팩을 아직 안 만든 경우) 번들의
    ///    Resources/web/index.html 파일을 직접 여는 옛 경로로 폴백한다.
    ///    Release 번들에는 평문 web 이 들어가지 않으므로(.csproj 조건부) 폴백도 없다.
    ///  · JS ↔ C# : JS 가 <c>webkit.messageHandlers.mc.postMessage(JSON.stringify(...))</c> 로 명령을 보내면
    ///    <see cref="DidReceiveScriptMessage"/> 가 받아 <see cref="EngineBridge.SendCommand"/> 로 넘긴다.
    ///  · C# → JS : <see cref="PostToWeb"/> 가 <c>window.MC.recv("...json...")</c> 를 실행한다.
    ///  · 세이프 에어리어는 화면을 뷰 가장자리까지 채우고 CSS 의 env(safe-area-inset-*) 로 처리한다.
    /// </summary>
    [Register("MainViewController")]
    public sealed class MainViewController : UIViewController, IWKScriptMessageHandler
    {
        private WKWebView _web;
        private EngineBridge _bridge;
        private PackSchemeHandler _packHandler;   // WKWebView 가 약하게 잡으므로 여기서 살려 둔다

        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            try { ViewDidLoadCore(); }
            catch (Exception ex)
            {
                // 시작 단계 예외로 그냥 튕기지 않게 사유를 화면에 남긴다.
                Console.WriteLine("[MC] 화면 시작 실패: " + ex);
                UILabel label = new UILabel(View.Bounds)
                {
                    Text = "시작 실패: " + ex.Message,
                    TextColor = UIColor.White,
                    BackgroundColor = UIColor.Black,
                    Lines = 0,
                    TextAlignment = UITextAlignment.Center
                };
                View.AddSubview(label);
            }
        }

        private void ViewDidLoadCore()
        {
            View.BackgroundColor = UIColor.Black;

            // v3.17.7 — 카드 이미지 캐시는 Library/Caches/cards (시스템이 비울 수 있는 자리).
            try
            {
                NSUrl[] caches = NSFileManager.DefaultManager.GetUrls(
                    NSSearchPathDirectory.CachesDirectory, NSSearchPathDomain.User);
                if (caches != null && caches.Length > 0 && caches[0].Path != null)
                    CardImageCache.CacheDirectory = Path.Combine(caches[0].Path, "cards");
            }
            catch { }

            Dictionary<string, byte[]> pakEntries;
            string pakError;
            bool usePack = WebPak.TryLoad(out pakEntries, out pakError);
            if (!usePack) Console.WriteLine("[MC] web.pak 사용 불가: " + pakError);

            WKWebViewConfiguration config = new WKWebViewConfiguration();
            config.UserContentController = new WKUserContentController();
            config.UserContentController.AddScriptMessageHandler(this, "mc");
            if (usePack)
            {
                _packHandler = new PackSchemeHandler(pakEntries, BundleWebRoots());
                config.SetUrlSchemeHandler(_packHandler, PackSchemeHandler.Scheme);
            }

            WKWebView web = new WKWebView(View.Bounds, config);
            web.AutoresizingMask = UIViewAutoresizing.FlexibleWidth | UIViewAutoresizing.FlexibleHeight;
            web.Opaque = false;
            web.BackgroundColor = UIColor.Black;
            web.ScrollView.Bounces = false;
            web.ScrollView.ScrollEnabled = false;
            web.ScrollView.ContentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentBehavior.Never;
            View.AddSubview(web);
            _web = web;

            _bridge = new EngineBridge(new WebPresenter(this));

            // 앱을 내리면 BGM이 계속 나오지 않게 웹 쪽 사운드를 멈추고, 돌아오면 재개한다.
            NSNotificationCenter.DefaultCenter.AddObserver(
                UIApplication.DidEnterBackgroundNotification, _ => NotifyAppActive(false));
            NSNotificationCenter.DefaultCenter.AddObserver(
                UIApplication.WillEnterForegroundNotification, _ => NotifyAppActive(true));
            // WillEnterForeground 시점엔 오디오가 아직 안 풀릴 수 있어,
            // 완전히 활성화된 뒤에도 한 번 더 알려 웹 쪽 복구를 다시 건다.
            NSNotificationCenter.DefaultCenter.AddObserver(
                UIApplication.DidBecomeActiveNotification, _ => NotifyAppActive(true));

            if (usePack)
            {
                web.LoadRequest(new NSUrlRequest(new NSUrl(PackSchemeHandler.StartUrl)));
                return;
            }

#if DEBUG
            // 팩이 없는 Debug 빌드 전용 폴백 — 평문 Resources/web 을 파일로 연다.
            string dir = FindWebDir();
            if (dir != null)
            {
                NSUrl readAccess = NSUrl.FromFilename(dir);
                NSUrl index = NSUrl.FromFilename(Path.Combine(dir, "index.html"));
                web.LoadFileUrl(index, readAccess);
                return;
            }
#endif
            Console.WriteLine("[MC] 화면을 열 수 없습니다. 팩 오류: " + pakError +
                              " 번들: " + NSBundle.MainBundle.BundlePath);
            string detail = System.Net.WebUtility.HtmlEncode(pakError ?? "(사유 없음)");
            web.LoadHtmlString(new NSString(ErrorHtml(
                "화면 팩(web.pak)을 열지 못했습니다.<br/>" +
                "빌드 전에 저장소 루트에서 <b>node tools/pack_mobile_web.mjs</b> 를 실행했는지 확인하세요.<br/>" +
                "실패 사유: " + detail)), null);
        }

        /// <summary>번들 안 web 폴더 후보들(빌드 방식에 따라 경로가 갈린다). cards/ 등이 여기 있다.</summary>
        private static string[] BundleWebRoots()
        {
            string bundle = NSBundle.MainBundle.BundlePath;
            return new[]
            {
                Path.Combine(bundle, "Resources", "web"),
                Path.Combine(bundle, "web"),
                Path.Combine(bundle, "Resources", "Resources", "web")
            };
        }

#if DEBUG
        /// <summary>평문 index.html 이 있는 번들 폴더(Debug 폴백 전용).</summary>
        private static string FindWebDir()
        {
            foreach (string c in BundleWebRoots())
            {
                try
                {
                    if (File.Exists(Path.Combine(c, "index.html"))) return c;
                }
                catch { }
            }
            return null;
        }
#endif

        private void NotifyAppActive(bool active)
        {
            WKWebView web = _web;
            if (web == null) return;
            string js = "window.MCSound&&window.MCSound.setAppActive(" + (active ? "true" : "false") + ");";
            try { web.EvaluateJavaScript(new NSString(js), (NSObject r, NSError e) => { }); }
            catch (Exception ex) { Console.WriteLine("[MC] 사운드 상태 전달 실패: " + ex.Message); }
        }

        // ─────────────────────────────────────────── JS → C#

        public void DidReceiveScriptMessage(WKUserContentController userContentController, WKScriptMessage message)
        {
            if (_bridge == null || message == null) return;
            string body = null;
            NSString s = message.Body as NSString;
            if (s != null) body = s.ToString();
            else if (message.Body != null) body = message.Body.ToString();
            if (string.IsNullOrEmpty(body)) return;
            // 클립보드 읽기는 엔진이 아니라 여기서 처리한다 — 덱 불러오기 창을
            // 열 때 복사해 둔 덱 주소/텍스트를 저절로 채우기 위한 것.
            // 다른 앱에서 복사한 내용은 iOS가 붙여넣기 허용 프롬프트를 띄울 수
            // 있다(시스템 동작). 문자열이 아예 없으면 읽지 않아 프롬프트도 없다.
            try
            {
                if (TryHandleClipboardRead(body)) return;
                _bridge.SendCommand(body);
            }
            catch (Exception ex) { Console.WriteLine("[MC] 명령 처리 실패: " + ex); }
        }

        private bool TryHandleClipboardRead(string body)
        {
            bool force = false;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(body))
                {
                    JsonElement root = doc.RootElement;
                    JsonElement cmd;
                    if (root.ValueKind != JsonValueKind.Object ||
                        !root.TryGetProperty("cmd", out cmd) ||
                        cmd.ValueKind != JsonValueKind.String ||
                        cmd.GetString() != "clipboardRead")
                        return false;
                    JsonElement f;
                    if (root.TryGetProperty("force", out f) && f.ValueKind == JsonValueKind.Number)
                        force = f.GetInt32() != 0;
                }
            }
            catch { return false; }

            string text = "";
            try
            {
                UIPasteboard board = UIPasteboard.General;
                if (board != null && board.HasStrings) text = board.String ?? "";
            }
            catch (Exception ex) { Console.WriteLine("[MC] 클립보드 읽기 실패: " + ex.Message); }

            try
            {
                string json = JsonSerializer.Serialize(new Dictionary<string, object>
                {
                    { "t", "clipboard" },
                    { "text", text },
                    { "force", force ? 1 : 0 }
                });
                PostToWeb(json);
            }
            catch (Exception ex) { Console.WriteLine("[MC] 클립보드 응답 실패: " + ex.Message); }
            return true;
        }

        // ─────────────────────────────────────────── C# → JS

        /// <summary>브릿지가 만든 메시지 한 건을 화면에 전달한다(어느 스레드에서 불러도 된다).</summary>
        public void PostToWeb(string json)
        {
            WKWebView web = _web;
            if (web == null) return;
            string literal = System.Text.Json.JsonSerializer.Serialize(json ?? "");
            string js = "window.MC&&window.MC.recv(" + literal + ");";
            Action run = () =>
            {
                try
                {
                    web.EvaluateJavaScript(new NSString(js), (NSObject result, NSError error) => { });
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[MC] JS 전달 실패: " + ex.Message);
                }
            };
            if (NSThread.IsMain) run();
            else BeginInvokeOnMainThread(run);
        }

        private sealed class WebPresenter : IWebPresenter
        {
            private readonly WeakReference<MainViewController> _vc;
            public WebPresenter(MainViewController vc) { _vc = new WeakReference<MainViewController>(vc); }
            public void Post(string json)
            {
                MainViewController vc;
                if (_vc.TryGetTarget(out vc)) vc.PostToWeb(json);
            }
        }

        private static string ErrorHtml(string message)
        {
            return "<!doctype html><html><head><meta charset='utf-8'>" +
                   "<meta name='viewport' content='width=device-width,initial-scale=1,viewport-fit=cover'>" +
                   "<style>body{margin:0;height:100vh;display:grid;place-items:center;background:#0E1016;color:#E8EBF2;" +
                   "font-family:-apple-system,'Apple SD Gothic Neo',sans-serif;padding:24px}" +
                   "div{max-width:560px;border:1px solid #2C3242;background:#171A23;border-radius:12px;padding:20px;line-height:1.7}" +
                   "b{color:#F2C14E}</style></head><body><div><b>화면을 열지 못했습니다</b><br/>" + message + "</div></body></html>";
        }
    }
}
