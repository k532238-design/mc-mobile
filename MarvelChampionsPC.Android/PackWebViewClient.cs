using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Android.Content;
using Android.Graphics;
using Android.Util;
using Android.Webkit;
using MarvelChampionsPC.Engine;

namespace MarvelChampionsPC.Android
{
    /// <summary>
    /// iOS <c>PackSchemeHandler</c> 의 Android 대응 — WebView 요청을 가로채 서빙한다.
    ///
    ///  · 팩 안 경로(index.html, js/, css/, fonts/, img/) → 복호화된 바이트 응답.
    ///    index.html 에는 브릿지 shim 을 &lt;head&gt; 바로 뒤에 끼워 넣는다(아래 참조).
    ///  · cards/{code}.webp → 기기 캐시 우선, 없으면 <see cref="CardImageCache"/> 로
    ///    다운로드한 뒤 반환. 실패하면 404 라 JS 가 기존 텍스트 폴백을 표시한다.
    ///  · ui/ · sounds/ → APK assets/web/ 아래 파일 스트리밍.
    ///  · 그 외 → 404.
    ///
    /// 시작 URL 은 iOS 와 같은 mc-app:// 가 아니라 https://appassets.androidplatform.net
    /// 가상 호스트다. Android WebView 는 커스텀 스킴 메인 프레임 로딩과 그 오리진의
    /// localStorage·클립보드(보안 컨텍스트 필요)가 기기/버전마다 불안정해서, 표준
    /// WebViewAssetLoader 방식의 가상 https 호스트를 쓰고 여기서 전부 가로챈다.
    /// mc-app:// 요청도 같은 경로로 가로채므로 상대 경로 자산은 어느 쪽이든 동작한다.
    /// 실제 네트워크로 나가는 요청은 없다(가로채지 못한 외부 URL 은 차단한다).
    ///
    /// 브릿지 shim: 화면 JS(bridge.js)는 로딩 시점에
    /// <c>window.webkit.messageHandlers.mc</c> 존재로 라이브 여부를 판정한다.
    /// Android 에는 그 객체가 없으므로, index.html 을 서빙할 때 bridge.js 보다 먼저
    /// 실행되는 shim 스크립트를 끼워 넣어 iOS 와 같은 모양으로 맞춘다.
    /// OnPageStarted 주입은 페이지 스크립트 실행과 경합할 수 있어 보조로만 쓴다.
    /// </summary>
    internal sealed class PackWebViewClient : WebViewClient
    {
        public const string StartUrl = "https://appassets.androidplatform.net/index.html";

        /// <summary>JS → C# 브릿지 객체 이름(MainActivity 가 AddJavascriptInterface 로 등록).</summary>
        public const string BridgeObjectName = "McAndroid";

        /// <summary>window.webkit.messageHandlers.mc 호환 shim. 멱등하다.</summary>
        public const string BridgeShimJs =
            "window.webkit=window.webkit||{};" +
            "window.webkit.messageHandlers=window.webkit.messageHandlers||{};" +
            "window.webkit.messageHandlers.mc={postMessage:function(s){" +
            "window." + BridgeObjectName + ".postMessage(s);}};";

        private const string VirtualHost = "appassets.androidplatform.net";

        private readonly Context _context;
        private readonly Dictionary<string, byte[]> _entries;

        public PackWebViewClient(Context context, Dictionary<string, byte[]> entries)
        {
            _context = context;
            _entries = entries ?? new Dictionary<string, byte[]>();
        }

        public override void OnPageStarted(WebView view, string url, Bitmap favicon)
        {
            base.OnPageStarted(view, url, favicon);
            // 보조 주입 — 본 주입은 index.html 서빙 시점이다(클래스 주석 참조).
            try { view.EvaluateJavascript(BridgeShimJs, null); }
            catch { }
        }

        public override bool ShouldOverrideUrlLoading(WebView view, IWebResourceRequest request)
        {
            string url = request != null && request.Url != null ? request.Url.ToString() : "";
            if (IsAppUrl(request != null ? request.Url : null)) return false;
            // 게임 화면 밖으로 나가는 이동은 막는다(덱 주소 열기 등은 C# 쪽이 처리한다).
            Log.Info("MC", "외부 이동 차단: " + url);
            return true;
        }

        public override void OnReceivedError(WebView view, IWebResourceRequest request, WebResourceError error)
        {
            base.OnReceivedError(view, request, error);
            try
            {
                Log.Warn("MC", "WebView 오류: " +
                    (request != null && request.Url != null ? request.Url.ToString() : "?") +
                    " " + (error != null ? error.Description : ""));
            }
            catch { }
        }

        public override WebResourceResponse ShouldInterceptRequest(WebView view, IWebResourceRequest request)
        {
            try
            {
                if (request == null || !IsAppUrl(request.Url)) return null;
                string path = NormalizePath(request.Url);
                if (path == null) return NotFound("?");

                byte[] data;
                if (_entries.TryGetValue(path, out data))
                {
                    if (path == "index.html") data = InjectBridgeShim(data);
                    return Respond(200, MimeFor(path), data, path);
                }

                string code = CardCodeFromPath(path);
                if (code != null) return RespondCard(path, code, IsRawCardRequest(request.Url));

                if (                    path.StartsWith("ui/", StringComparison.Ordinal) ||
                    path.StartsWith("sounds/", StringComparison.Ordinal))
                {
                    Stream asset = OpenAsset(path);
                    if (asset != null) return Respond(200, MimeFor(path), asset, path);
                }

                return NotFound(path);
            }
            catch (Exception ex)
            {
                Log.Warn("MC", "요청 처리 실패: " + ex.Message);
                return NotFound("?");
            }
        }

        private static bool IsAppUrl(global::Android.Net.Uri url)
        {
            if (url == null) return false;
            if (string.Equals(url.Scheme, "mc-app", StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(url.Scheme, "https", StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(url.Host, VirtualHost, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizePath(global::Android.Net.Uri url)
        {
            string path = url != null && url.Path != null ? url.Path : "";
            try { path = Uri.UnescapeDataString(path); } catch { }
            path = path.TrimStart('/');
            if (path.Length == 0) path = "index.html";
            // 앱 밖으로 나가는 경로는 받지 않는다.
            if (path.Contains("..") || path.Contains("\\") || path.Contains(":"))
                return null;
            return path;
        }

        private static byte[] InjectBridgeShim(byte[] html)
        {
            try
            {
                string text = Encoding.UTF8.GetString(html);
                int head = text.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
                string script = "<script>" + BridgeShimJs + "</script>";
                text = head >= 0
                    ? text.Insert(head + "<head>".Length, script)
                    : script + text;
                return Encoding.UTF8.GetBytes(text);
            }
            catch { return html; }
        }

        private static string CardCodeFromPath(string path)
        {
            if (path == null || !path.StartsWith("cards/", StringComparison.Ordinal)) return null;
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrEmpty(name)) return null;
            foreach (char c in name)
                if (!char.IsLetterOrDigit(c) && c != '_') return null;
            return name;
        }

        /// <summary>초상화 추출용 원본 요청(cards/{code}.webp?raw=1)인지.</summary>
        private static bool IsRawCardRequest(global::Android.Net.Uri url)
        {
            if (url == null) return false;
            try
            {
                string raw = url.GetQueryParameter("raw");
                return string.Equals(raw, "1", StringComparison.Ordinal);
            }
            catch { return false; }
        }

        /// <summary>
        /// v3.17.8 — HoH 카드의 흰 스캔 테두리만 잘라 JPEG 로 돌려준다.
        /// 원본 캐시는 손대지 않으므로 초상화 좌표(원본 기준)는 그대로 유효하다.
        /// 계산 규칙은 CardImageCache.ComputeWhiteBorderTrim 하나를 공유한다.
        /// </summary>
        private static byte[] TrimHohImageBytes(byte[] rawBytes)
        {
            if (rawBytes == null || rawBytes.Length == 0) return null;
            Bitmap source = null;
            Bitmap cropped = null;
            try
            {
                var opts = new BitmapFactory.Options { InPreferredConfig = Bitmap.Config.Argb8888 };
                source = BitmapFactory.DecodeByteArray(rawBytes, 0, rawBytes.Length, opts);
                if (source == null) return null;
                int w = source.Width;
                int h = source.Height;
                if (w <= 0 || h <= 0) return null;
                int[] pixels = new int[w * h];
                source.GetPixels(pixels, 0, w, 0, 0, w, h);
                byte[] bgra = new byte[w * h * 4];
                for (int i = 0; i < pixels.Length; i++)
                {
                    int p = pixels[i];
                    int o = i * 4;
                    bgra[o] = (byte)(p & 0xFF);             // B
                    bgra[o + 1] = (byte)((p >> 8) & 0xFF);  // G
                    bgra[o + 2] = (byte)((p >> 16) & 0xFF); // R
                    bgra[o + 3] = (byte)((p >> 24) & 0xFF); // A
                }
                int left, top, right, bottom;
                CardImageCache.ComputeWhiteBorderTrim(bgra, w, h, out left, out top, out right, out bottom);
                if (left == 0 && top == 0 && right == 0 && bottom == 0) return null;
                int nw = w - left - right;
                int nh = h - top - bottom;
                if (nw <= 0 || nh <= 0) return null;
                cropped = Bitmap.CreateBitmap(source, left, top, nw, nh);
                if (cropped == null) return null;
                using (var ms = new MemoryStream())
                {
                    if (!cropped.Compress(Bitmap.CompressFormat.Jpeg, 92, ms)) return null;
                    return ms.ToArray();
                }
            }
            catch { return null; }
            finally
            {
                if (cropped != null && !ReferenceEquals(cropped, source)) cropped.Recycle();
                if (source != null) source.Recycle();
            }
        }

        /// <summary>
        /// 카드 이미지 — 캐시 파일이 있으면 즉시, 없으면 다운로드가 끝날 때까지
        /// 이 스레드(WebView 요청 스레드)에서 기다렸다가 반환한다.
        /// raw=true(초상화 추출)나 HoH 가 아닌 카드는 원본을, HoH 카드는 흰 테두리를
        /// 자른 표시용 이미지를 돌려준다.
        /// </summary>
        private WebResourceResponse RespondCard(string path, string code, bool raw)
        {
            byte[] data = null;
            try
            {
                Task<byte[]> task = CardImageCache.GetDisplayBytesAsync(code, raw, TrimHohImageBytes);
                // 로더 자체 타임아웃(20초)보다 조금 길게만 기다린다.
                if (task.Wait(TimeSpan.FromSeconds(25))) data = task.Result;
            }
            catch { data = null; }

            if (data != null && data.Length > 0)
                return Respond(200, CardImageCache.MimeForBytes(data), data, path);
            return NotFound(path);
        }

        private Stream OpenAsset(string path)
        {
            try { return _context.Assets.Open("web/" + path); }
            catch { return null; }
        }

        private static WebResourceResponse NotFound(string path)
        {
            return Respond(404, "text/plain",
                Encoding.UTF8.GetBytes("not found: " + path), path);
        }

        private static WebResourceResponse Respond(int status, string mime, byte[] data, string path)
        {
            return Respond(status, mime, new MemoryStream(data ?? new byte[0]), path);
        }

        private static WebResourceResponse Respond(int status, string mime, Stream data, string path)
        {
            // 카드·초상화·UI·사운드·폰트는 바뀌지 않거나 캐시 파일이 원본이라 길게 캐시한다.
            // no-store 로 두면 보드를 다시 그릴 때마다 다시 읽어 카드 사진이 잠시
            // 사라져 보였다(iOS 2026-12-17). HTML/JS/CSS 는 팩 갱신이 바로 먹도록 no-store.
            bool cacheable = status == 200 && path != null &&
                (path.StartsWith("cards/", StringComparison.Ordinal) ||
                                  path.StartsWith("ui/", StringComparison.Ordinal) ||
                 path.StartsWith("sounds/", StringComparison.Ordinal) ||
                 mime.StartsWith("image/", StringComparison.Ordinal) ||
                 mime.StartsWith("font/", StringComparison.Ordinal));
            Dictionary<string, string> headers = new Dictionary<string, string>
            {
                { "Cache-Control", cacheable ? "public, max-age=604800" : "no-store" }
            };
            string encoding = mime.StartsWith("text/", StringComparison.Ordinal) ||
                              mime == "application/json"
                ? "utf-8" : null;
            return new WebResourceResponse(mime, encoding, status,
                status == 200 ? "OK" : "Not Found", headers, data);
        }

        // iOS PackSchemeHandler.MimeFor 와 같은 표. Android 는 charset 을
        // MIME 에 섞지 않고 encoding 인자로 따로 받으므로 여기서는 빼고 돌려준다.
        private static string MimeFor(string path)
        {
            string ext = System.IO.Path.GetExtension(path ?? "").ToLowerInvariant();
            switch (ext)
            {
                case ".html": return "text/html";
                case ".css": return "text/css";
                case ".js": return "text/javascript";
                case ".json": return "application/json";
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".webp": return "image/webp";
                case ".gif": return "image/gif";
                case ".svg": return "image/svg+xml";
                case ".ico": return "image/x-icon";
                case ".woff2": return "font/woff2";
                case ".woff": return "font/woff";
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                default: return "application/octet-stream";
            }
        }
    }
}
