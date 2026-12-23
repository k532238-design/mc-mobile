using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Util;
using Android.Views;
using Android.Webkit;
using Android.Widget;
using Java.Interop;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Mobile.Bridge;
using MarvelChampionsPC.Mobile.Pack;

namespace MarvelChampionsPC.Android
{
    /// <summary>
    /// 게임 화면 — iOS <c>MainViewController</c> 대응. WebView 하나에 화면(index.html)을 띄운다.
    ///
    ///  · 기본 경로는 보호 팩이다: 난독화·암호화된 web.pak(EmbeddedResource)을
    ///    <see cref="PackWebViewClient"/> 가 복호화해 가상 https 호스트로 서빙한다.
    ///    ui/ · sounds/ 는 APK assets 에서, cards/ 는 기기 캐시에서 온다. 초상화는 카드 이미지에서 잘라낸다.
    ///  · JS ↔ C# : JS 가 shim 을 거쳐 <c>McAndroid.postMessage(JSON)</c> 로 명령을 보내면
    ///    <see cref="McBridge.PostMessage"/> 가 받아 <see cref="EngineBridge.SendCommand"/> 로 넘긴다.
    ///  · C# → JS : <see cref="PostToWeb"/> 가 <c>window.MC.recv("...json...")</c> 를 실행한다.
    ///  · 가로 고정(sensorLandscape) + 몰입형 풀스크린. 뒤로 가기는 화면 닫기(Escape)로
    ///    바꾸고 앱을 바로 종료하지 않는다.
    /// </summary>
    [Activity(
        Name = "com.kwonosang.marvelchampions.MainActivity",
        Label = "마블 챔피언스",
        Exported = true,
        ScreenOrientation = ScreenOrientation.SensorLandscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
            ConfigChanges.KeyboardHidden | ConfigChanges.ScreenLayout |
            ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode,
        WindowSoftInputMode = SoftInput.AdjustResize)]
    public sealed class MainActivity : Activity
    {
        private WebView _web;
        private EngineBridge _bridge;
        private McBridge _jsBridge;   // WebView 가 약하게 잡을 수 있어 여기서 살려 둔다
        private long _lastBackMs;

        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            try { OnCreateCore(); }
            catch (Exception ex)
            {
                // 시작 단계 예외로 그냥 튕기지 않게 사유를 화면에 남긴다.
                Log.Error("MC", "화면 시작 실패: " + ex);
                TextView label = new TextView(this)
                {
                    Text = "시작 실패: " + ex.Message,
                    Gravity = GravityFlags.Center
                };
                label.SetTextColor(Color.White);
                label.SetBackgroundColor(Color.Black);
                SetContentView(label);
            }
        }

        private void OnCreateCore()
        {
            // 카드 이미지 캐시는 기기 캐시 폴더 아래에 둔다(앱 삭제/캐시 비우기로 정리됨).
            try
            {
                CardImageCache.CacheDirectory =
                    Path.Combine(CacheDir.AbsolutePath, "cards");
            }
            catch (Exception ex) { Log.Warn("MC", "캐시 폴더 설정 실패: " + ex.Message); }

            Dictionary<string, byte[]> pakEntries;
            string pakError;
            bool usePack = WebPak.TryLoad(out pakEntries, out pakError);
            if (!usePack) Log.Warn("MC", "web.pak 사용 불가: " + pakError);

            WebView web = new WebView(this);
            web.SetBackgroundColor(Color.Black);
            web.OverScrollMode = OverScrollMode.Never;
            web.VerticalScrollBarEnabled = false;
            web.HorizontalScrollBarEnabled = false;
            // 카드 꾹 누르기(상세 보기)가 시스템 롱클릭/텍스트 선택으로 새지 않게 한다.
            web.LongClickable = false;
            web.HapticFeedbackEnabled = false;

            WebSettings settings = web.Settings;
            settings.JavaScriptEnabled = true;
            settings.DomStorageEnabled = true;
            settings.MediaPlaybackRequiresUserGesture = false;
            settings.AllowFileAccess = false;
            settings.AllowContentAccess = false;
            settings.BuiltInZoomControls = false;
            settings.DisplayZoomControls = false;
            settings.SetSupportZoom(false);
            settings.LoadWithOverviewMode = true;
            settings.UseWideViewPort = true;
            settings.TextZoom = 100;

            _bridge = new EngineBridge(new WebPresenter(this));
            _jsBridge = new McBridge(this);
            web.AddJavascriptInterface(_jsBridge, PackWebViewClient.BridgeObjectName);
            web.SetWebViewClient(new PackWebViewClient(this, pakEntries));
            web.SetWebChromeClient(new McChromeClient());

            _web = web;
            SetContentView(web);
            ApplyImmersive();

            if (usePack)
            {
                web.LoadUrl(PackWebViewClient.StartUrl);
                return;
            }

            Log.Error("MC", "화면을 열 수 없습니다. 팩 오류: " + pakError);
            string detail = System.Net.WebUtility.HtmlEncode(pakError ?? "(사유 없음)");
            web.LoadDataWithBaseURL(null, ErrorHtml(
                "화면 팩(web.pak)을 열지 못했습니다.<br/>" +
                "빌드 전에 저장소 루트에서 <b>node tools/pack_mobile_web.mjs</b> 를 실행했는지 확인하세요.<br/>" +
                "실패 사유: " + detail), "text/html", "utf-8", null);
        }

        // ─────────────────────────────────────────── 몰입형 풀스크린

        private void ApplyImmersive()
        {
            try
            {
                Window.AddFlags(WindowManagerFlags.Fullscreen | WindowManagerFlags.KeepScreenOn);
                Window.DecorView.SystemUiFlags =
                    SystemUiFlags.LayoutStable |
                    SystemUiFlags.LayoutHideNavigation |
                    SystemUiFlags.LayoutFullscreen |
                    SystemUiFlags.HideNavigation |
                    SystemUiFlags.Fullscreen |
                    SystemUiFlags.ImmersiveSticky;
            }
            catch (Exception ex) { Log.Warn("MC", "풀스크린 적용 실패: " + ex.Message); }
        }

        public override void OnWindowFocusChanged(bool hasFocus)
        {
            base.OnWindowFocusChanged(hasFocus);
            if (hasFocus) ApplyImmersive();
        }

        // ─────────────────────────────────────────── 수명주기·사운드

        protected override void OnResume()
        {
            base.OnResume();
            ApplyImmersive();
            NotifyAppActive(true);
        }

        protected override void OnPause()
        {
            // 앱을 내리면 BGM이 계속 나오지 않게 웹 쪽 사운드를 멈춘다.
            NotifyAppActive(false);
            base.OnPause();
        }

        protected override void OnDestroy()
        {
            try
            {
                if (_web != null)
                {
                    _web.StopLoading();
                    _web.Destroy();
                    _web = null;
                }
            }
            catch { }
            base.OnDestroy();
        }

        private void NotifyAppActive(bool active)
        {
            WebView web = _web;
            if (web == null) return;
            string js = "window.MCSound&&window.MCSound.setAppActive(" + (active ? "true" : "false") + ");";
            try { web.EvaluateJavascript(js, null); }
            catch (Exception ex) { Log.Warn("MC", "사운드 상태 전달 실패: " + ex.Message); }
        }

        // ─────────────────────────────────────────── 뒤로 가기

        public override void OnBackPressed()
        {
            // 한 번은 화면 닫기(Escape — JS 가 시트/조준을 닫는다), 짧게 두 번이면
            // 종료하지 않고 백그라운드로 보낸다. 게임 중 실수 종료 방지.
            long now = Java.Lang.JavaSystem.CurrentTimeMillis();
            if (now - _lastBackMs < 1500)
            {
                MoveTaskToBack(true);
                return;
            }
            _lastBackMs = now;
            WebView web = _web;
            if (web != null)
            {
                try
                {
                    web.EvaluateJavascript(
                        "document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}));", null);
                }
                catch { }
            }
        }

        // ─────────────────────────────────────────── JS → C#

        private void OnJsMessage(string body)
        {
            if (_bridge == null || string.IsNullOrEmpty(body)) return;
            // 클립보드 읽기는 엔진이 아니라 여기서 처리한다 — 덱 불러오기 창을
            // 열 때 복사해 둔 덱 주소/텍스트를 저절로 채우기 위한 것(iOS 와 같은 처리).
            try
            {
                if (TryHandleClipboardRead(body)) return;
                _bridge.SendCommand(body);
            }
            catch (Exception ex) { Log.Error("MC", "명령 처리 실패: " + ex); }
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
                ClipboardManager board =
                    GetSystemService(ClipboardService) as ClipboardManager;
                if (board != null && board.HasPrimaryClip && board.PrimaryClip.ItemCount > 0)
                {
                    Java.Lang.ICharSequence seq =
                        board.PrimaryClip.GetItemAt(0).CoerceToText(this);
                    if (seq != null) text = seq.ToString() ?? "";
                }
            }
            catch (Exception ex) { Log.Warn("MC", "클립보드 읽기 실패: " + ex.Message); }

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
            catch (Exception ex) { Log.Warn("MC", "클립보드 응답 실패: " + ex.Message); }
            return true;
        }

        /// <summary>JS shim 이 부르는 진입점. WebView 스레드에서 호출된다.</summary>
        private sealed class McBridge : Java.Lang.Object
        {
            private readonly WeakReference<MainActivity> _activity;

            public McBridge(MainActivity activity)
            {
                _activity = new WeakReference<MainActivity>(activity);
            }

            [JavascriptInterface]
            [Export("postMessage")]
            public void PostMessage(string body)
            {
                MainActivity activity;
                if (_activity.TryGetTarget(out activity)) activity.OnJsMessage(body);
            }
        }

        private sealed class McChromeClient : WebChromeClient
        {
            public override bool OnConsoleMessage(ConsoleMessage consoleMessage)
            {
                try
                {
                    Log.Info("MC-JS", consoleMessage.Message() +
                        " (" + consoleMessage.SourceId() + ":" + consoleMessage.LineNumber() + ")");
                }
                catch { }
                return true;
            }
        }

        // ─────────────────────────────────────────── C# → JS

        /// <summary>브릿지가 만든 메시지 한 건을 화면에 전달한다(어느 스레드에서 불러도 된다).</summary>
        public void PostToWeb(string json)
        {
            WebView web = _web;
            if (web == null) return;
            string literal = JsonSerializer.Serialize(json ?? "");
            string js = "window.MC&&window.MC.recv(" + literal + ");";
            RunOnUiThread(() =>
            {
                try { web.EvaluateJavascript(js, null); }
                catch (Exception ex) { Log.Warn("MC", "JS 전달 실패: " + ex.Message); }
            });
        }

        private sealed class WebPresenter : IWebPresenter
        {
            private readonly WeakReference<MainActivity> _activity;
            public WebPresenter(MainActivity activity)
            {
                _activity = new WeakReference<MainActivity>(activity);
            }
            public void Post(string json)
            {
                MainActivity activity;
                if (_activity.TryGetTarget(out activity)) activity.PostToWeb(json);
            }
        }

        private static string ErrorHtml(string message)
        {
            return "<!doctype html><html><head><meta charset='utf-8'>" +
                   "<meta name='viewport' content='width=device-width,initial-scale=1,viewport-fit=cover'>" +
                   "<style>body{margin:0;height:100vh;display:grid;place-items:center;background:#0E1016;color:#E8EBF2;" +
                   "font-family:sans-serif;padding:24px}" +
                   "div{max-width:560px;border:1px solid #2C3242;background:#171A23;border-radius:12px;padding:20px;line-height:1.7}" +
                   "b{color:#F2C14E}</style></head><body><div><b>화면을 열지 못했습니다</b><br/>" + message + "</div></body></html>";
        }
    }
}
