using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
#if !ANDROID && !__ANDROID__
using CoreGraphics;
using Foundation;
using UIKit;
using WebKit;
#endif
using MarvelChampionsPC.Engine;

// Android(MarvelChampionsPC.Android)는 이 파일을 링크해 WebPak 복호화 코어만 공유한다.
// 아래 PackSchemeHandler(iOS 전용)는 Android 빌드에서 제외되고, Android 쪽 서빙은
// MarvelChampionsPC.Android/PackWebViewClient.cs 가 맡는다. 키 조각 Enc*/Mask* 이름과
// MCPAK003 형식은 tools/pack_mobile_web.mjs 가 파싱하므로 바꾸지 말 것.

namespace MarvelChampionsPC.Mobile.Pack
{
    /// <summary>
    /// 화면 자산 팩(web.pak) — 난독화·압축된 HTML/JS/CSS + 폰트 + 배경 이미지를
    /// AES-256-CBC+HMAC-SHA256 으로 암호화한 단일 바이너리. 앱 어셈블리에 EmbeddedResource 로 들어간다.
    ///
    ///  · 만드는 쪽: tools/pack_mobile_web.mjs (javascript-obfuscator 난독화 → gzip → AES-CBC+HMAC)
    ///  · 읽는 쪽:   이 파일의 <see cref="WebPak.TryLoad"/> → <see cref="PackSchemeHandler"/>
    ///               가 mc-app://local/... 요청에 복호화된 바이트를 MIME 과 함께 응답한다.
    ///  · cards/ · ui/ 그림은 팩에 넣지 않는다. 기존처럼 번들 파일
    ///    (BundleResource 링크)로 두고 이 핸들러가 파일에서 스트리밍한다.
    ///
    /// 키 공유 방식과 한계:
    ///  · 키는 이 파일의 Enc*/Mask* 조각으로만 존재한다. 팩 스크립트가 이 파일을 파싱해
    ///    같은 키를 재구성하므로, 키를 바꿀 때는 이 파일만 고치고 팩을 다시 만들면 된다.
    ///    (스크립트·CI·저장소 어디에도 평문 키를 따로 두지 않는다.)
    ///  · 그래도 하드코딩 키인 이상, 앱 바이너리(AOT 네이티브 코드)나 소스를 가진 사람은
    ///    결국 키를 꺼내 팩을 풀 수 있다. 이 팩의 목적은 "ipa 를 풀면 HTML/JS 가 그대로
    ///    보이는" 상태를 없애는 것이지, 완전한 DRM 이 아니다. C# 쪽은 난독화하지 않는다
    ///    (iOS AOT 와 충돌) — 네이티브 코드가 된 뒤의 역공학 난이도에 기댄다.
    ///
    /// 팩 형식 v3 (전부 리틀엔디언):
    ///   [0..8)   매직 "MCPAK001"
    ///   [8]      버전 = 3
    ///   [9..25)  AES-CBC IV (16바이트, 팩 만들 때마다 무작위)
    ///   [25..57) HMAC-SHA256 (32바이트) — 헤더 앞부분(매직+버전+IV)+암호문에 대한
    ///            encrypt-then-MAC. 복호화 전에 먼저 검증한다(패딩 오라클 방지).
    ///   [57..61) 암호문 길이 (uint32)
    ///   [61..)   암호문(AES-256-CBC, PKCS7). 평문은 gzip(페이로드)
    ///   암호 키와 MAC 키는 마스터 키에서 HMAC-SHA256 으로 분리 파생한다
    ///   ("MCPAK003-enc" / "MCPAK003-mac").
    ///
    /// 왜 GCM 이 아닌가: 이 프로젝트는 net8.0-ios 인데, .NET 의 AesGcm 은
    /// iOS/tvOS 에서 .NET 9부터 지원된다(Microsoft Learn cross-platform
    /// cryptography). net8 iOS 실기기에서는 PlatformNotSupportedException
    /// ("Cryptography_AlgorithmNotSupported, AesGcm")이 난다(2026-12-18 확인).
    /// AES-CBC 와 HMAC-SHA256 은 모든 플랫폼에서 지원된다.
    /// 옛 팩도 읽는다: v2 는 헤더가 v3 와 같은 61바이트지만 키 파생 없이
    /// 마스터 키를 그대로 AES-CBC+HMAC 에 쓴 형식이고(주석만 GCM 으로 낡아
    /// 있었음, 2026-12-18 옛 핸들러·스크립트로 확인), v1 만 AES-GCM 이라
    /// iOS 에서는 열리지 않는다. 팩 생성 스크립트는 v3 만 만든다.
    ///   페이로드: uint32 항목 수, 항목마다 uint16 경로 길이 + 경로(UTF-8, "js/app.js" 꼴)
    ///             + uint32 데이터 길이 + 데이터
    /// </summary>
    internal static class WebPak
    {
        // ── 키 조각 (Enc[i] ^ Mask[i] = AES-256 키). tools/pack_mobile_web.mjs 가
        //    이 배열들을 이름(Enc0..3/Mask0..3) 순서로 파싱한다. 이름을 바꾸면 스크립트도 고칠 것.
        private static readonly byte[] Enc0  = { 0x13, 0xD0, 0xCF, 0x25, 0x8B, 0xB1, 0x88, 0xBF };
        private static readonly byte[] Mask0 = { 0x93, 0x7F, 0x01, 0xE4, 0x14, 0x53, 0xE1, 0x5C };
        private static readonly byte[] Enc1  = { 0x2B, 0x01, 0xD7, 0xBC, 0x03, 0x22, 0x8C, 0x32 };
        private static readonly byte[] Mask1 = { 0x6E, 0x16, 0xDC, 0x09, 0x50, 0x55, 0x0A, 0xDA };
        private static readonly byte[] Enc2  = { 0xD3, 0x09, 0xA7, 0x46, 0x4A, 0x80, 0xD8, 0xAC };
        private static readonly byte[] Mask2 = { 0xD8, 0x8C, 0xD0, 0x27, 0x8B, 0xD9, 0x2C, 0x11 };
        private static readonly byte[] Enc3  = { 0xB4, 0x5B, 0xE0, 0x9F, 0x2F, 0x4C, 0x0F, 0xEA };
        private static readonly byte[] Mask3 = { 0xF5, 0x8B, 0x0D, 0x63, 0xC0, 0x48, 0x64, 0x34 };

        private static byte[] AssembleKey()
        {
            byte[][] enc = { Enc0, Enc1, Enc2, Enc3 };
            byte[][] mask = { Mask0, Mask1, Mask2, Mask3 };
            byte[] key = new byte[32];
            int at = 0;
            for (int part = 0; part < enc.Length; part++)
                for (int i = 0; i < enc[part].Length; i++)
                    key[at++] = (byte)(enc[part][i] ^ mask[part][i]);
            return key;
        }

        private static Dictionary<string, byte[]> _cache;
        private static string _cacheError;

        /// <summary>임베디드 web.pak 을 복호화해 경로→바이트 사전으로 돌려준다(한 번만 읽는다).</summary>
        public static bool TryLoad(out Dictionary<string, byte[]> entries, out string error)
        {
            if (_cache != null || _cacheError != null)
            {
                entries = _cache;
                error = _cacheError;
                return _cache != null;
            }
            try
            {
                byte[] pak = ReadEmbeddedPak();
                if (pak == null)
                {
                    entries = null;
                    error = _cacheError = "임베디드 web.pak 이 없습니다 (tools/pack_mobile_web.mjs 실행 필요)";
                    return false;
                }
                entries = _cache = Decode(pak);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                entries = null;
                error = _cacheError = "web.pak 복호화 실패: " + ex.Message;
                return false;
            }
        }

        private static byte[] ReadEmbeddedPak()
        {
            Assembly asm = typeof(WebPak).Assembly;
            Stream stream = asm.GetManifestResourceStream("web.pak");
            if (stream == null)
            {
                // LogicalName 이 바뀌어도 이름 끝으로 찾는다.
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith("web.pak", StringComparison.Ordinal))
                    {
                        stream = asm.GetManifestResourceStream(name);
                        break;
                    }
                }
            }
            if (stream == null) return null;
            using (stream)
            using (MemoryStream ms = new MemoryStream())
            {
                stream.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static Dictionary<string, byte[]> Decode(byte[] pak)
        {
            if (pak.Length < 9) throw new InvalidDataException("팩이 너무 짧습니다");
            string magic = Encoding.ASCII.GetString(pak, 0, 8);
            if (magic != "MCPAK001") throw new InvalidDataException("매직 불일치: " + magic);

            byte[] gz;
            if (pak[8] == 3)
            {
                gz = DecodeV3(pak);
            }
            else if (pak[8] == 2)
            {
                // 옛 v2 팩: v3 와 같은 61바이트 헤더, 키 파생 없이 마스터 키를
                // 그대로 AES-CBC+HMAC 에 쓴다. GCM 이 아니므로 iOS 에서도 열린다.
                gz = DecodeV2(pak);
            }
            else if (pak[8] == 1)
            {
                // 옛 AES-GCM 팩. 데스크톱에서는 열리지만 net8 iOS 에서는
                // AesGcm 미지원으로 예외가 난다. 스크립트는 이제 v3 만 만든다.
                gz = DecodeGcm(pak);
            }
            else
            {
                throw new InvalidDataException("지원하지 않는 팩 버전: " + pak[8]);
            }

            byte[] payload;
            using (MemoryStream input = new MemoryStream(gz))
            using (GZipStream unzip = new GZipStream(input, CompressionMode.Decompress))
            using (MemoryStream output = new MemoryStream())
            {
                unzip.CopyTo(output);
                payload = output.ToArray();
            }

            Dictionary<string, byte[]> entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            int at = 0;
            uint count = ReadU32(payload, at); at += 4;
            for (uint i = 0; i < count; i++)
            {
                int pathLen = payload[at] | (payload[at + 1] << 8); at += 2;
                string path = Encoding.UTF8.GetString(payload, at, pathLen); at += pathLen;
                uint dataLen = ReadU32(payload, at); at += 4;
                entries[path] = Slice(payload, at, (int)dataLen); at += (int)dataLen;
            }
            if (at != payload.Length) throw new InvalidDataException("페이로드 끝 위치 불일치");
            if (!entries.ContainsKey("index.html")) throw new InvalidDataException("팩에 index.html 이 없습니다");
            return entries;
        }

        // v3: AES-256-CBC(PKCS7) + HMAC-SHA256(encrypt-then-MAC).
        // 헤더 61바이트: 매직8 + 버전1 + IV16 + HMAC32 + 암호문길이4.
        // 암호·MAC 키는 마스터 키에서 라벨로 분리 파생한다.
        private static byte[] DecodeV3(byte[] pak)
        {
            byte[] master = AssembleKey();
            return DecodeCbc(pak,
                DeriveKey(master, "MCPAK003-enc"),
                DeriveKey(master, "MCPAK003-mac"));
        }

        // v2: 헤더는 v3 와 같지만 키 파생 없이 마스터 키를 암호·MAC 에 그대로 쓴다.
        private static byte[] DecodeV2(byte[] pak)
        {
            byte[] master = AssembleKey();
            return DecodeCbc(pak, master, master);
        }

        private static byte[] DecodeCbc(byte[] pak, byte[] encKey, byte[] macKey)
        {
            const int headerLen = 61;
            if (pak.Length < headerLen) throw new InvalidDataException("팩이 너무 짧습니다");
            byte[] iv = Slice(pak, 9, 16);
            byte[] mac = Slice(pak, 25, 32);
            uint cipherLen = ReadU32(pak, 57);
            if (headerLen + cipherLen != pak.Length)
                throw new InvalidDataException("암호문 길이 불일치");
            byte[] cipher = Slice(pak, headerLen, (int)cipherLen);

            // MAC 먼저 검증(상수 시간 비교) — 통과 전에는 복호화하지 않는다.
            byte[] expected;
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                hmac.TransformBlock(pak, 0, 25, null, 0);          // 매직+버전+IV
                hmac.TransformFinalBlock(cipher, 0, cipher.Length);
                expected = hmac.Hash;
            }
            if (!CryptographicOperations.FixedTimeEquals(expected, mac))
                throw new InvalidDataException("HMAC 검증 실패 (팩 변조 또는 키 불일치)");

            using (Aes aes = Aes.Create())
            {
                aes.Key = encKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (ICryptoTransform decryptor = aes.CreateDecryptor())
                    return decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
            }
        }

        private static byte[] DeriveKey(byte[] master, string label)
        {
            using (HMACSHA256 hmac = new HMACSHA256(master))
                return hmac.ComputeHash(Encoding.ASCII.GetBytes(label));
        }

        // v1: AES-256-GCM. 헤더 41바이트: 매직8 + 버전1 + nonce12 + 태그16 + 암호문길이4.
        private static byte[] DecodeGcm(byte[] pak)
        {
            const int headerLen = 41;
            if (pak.Length < headerLen) throw new InvalidDataException("팩이 너무 짧습니다");
            byte[] nonce = Slice(pak, 9, 12);
            byte[] tag = Slice(pak, 21, 16);
            uint cipherLen = ReadU32(pak, 37);
            if (headerLen + cipherLen != pak.Length)
                throw new InvalidDataException("암호문 길이 불일치");
            byte[] cipher = Slice(pak, headerLen, (int)cipherLen);
            byte[] aad = Slice(pak, 0, 9);

            byte[] gz = new byte[cipher.Length];
            using (AesGcm aes = new AesGcm(AssembleKey(), 16))
                aes.Decrypt(nonce, cipher, tag, gz, aad);   // 태그 불일치면 예외 → 변조 감지
            return gz;
        }

        private static byte[] Slice(byte[] src, int offset, int length)
        {
            byte[] dst = new byte[length];
            Array.Copy(src, offset, dst, 0, length);
            return dst;
        }

        private static uint ReadU32(byte[] src, int offset)
        {
            return (uint)(src[offset] | (src[offset + 1] << 8) | (src[offset + 2] << 16) | (src[offset + 3] << 24));
        }
    }

#if !ANDROID && !__ANDROID__
    /// <summary>
    /// mc-app://local/... 요청 처리기.
    ///  · 팩 안 경로(index.html, js/, css/, fonts/, img/) → 복호화된 바이트 응답
    ///  · cards/ · ui/ → 앱 번들의 Resources/web/ 아래 파일 스트리밍
    ///  · 그 외 → 404 (JS 의 이미지 onerror 가 그대로 동작하게 실패 대신 404 본문을 준다)
    /// </summary>
    internal sealed class PackSchemeHandler : NSObject, IWKUrlSchemeHandler
    {
        public const string Scheme = "mc-app";
        public const string StartUrl = "mc-app://local/index.html";

        private readonly Dictionary<string, byte[]> _entries;
        private readonly string[] _bundleWebRoots;   // .../Resources/web 후보들 (cards 등이 있는 곳)

        public PackSchemeHandler(Dictionary<string, byte[]> entries, string[] bundleWebRoots)
        {
            _entries = entries;
            _bundleWebRoots = bundleWebRoots ?? new string[0];
        }

        public void StartUrlSchemeTask(WKWebView webView, IWKUrlSchemeTask urlSchemeTask)
        {
            try
            {
                NSUrl url = urlSchemeTask.Request != null ? urlSchemeTask.Request.Url : null;
                string path = NormalizePath(url);
                byte[] data;
                if (path != null && _entries.TryGetValue(path, out data))
                {
                    Respond(urlSchemeTask, url, 200, MimeFor(path), data, path);
                    return;
                }
                string file = path != null ? FindBundleFile(path) : null;
                if (file != null)
                {
                    RespondFile(urlSchemeTask, url, MimeFor(path), file, path);
                    return;
                }
                // v3.17.7 — 카드 이미지는 번들에 없다. 기기 캐시에서 찾고,
                // 없으면 비동기로 받아서 응답한다(실패하면 404 → JS 텍스트 폴백).
                string cardCode = CardCodeFromPath(path);
                if (cardCode != null)
                {
                    RespondCardAsync(urlSchemeTask, url, path, cardCode, IsRawCardRequest(url));
                    return;
                }
                Respond(urlSchemeTask, url, 404, "text/plain; charset=utf-8",
                        Encoding.UTF8.GetBytes("not found: " + (path ?? "?")), path);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[MC] mc-app 요청 처리 실패: " + ex.Message);
                try
                {
                    urlSchemeTask.DidFailWithError(new NSError(new NSString("mc-app"), 500, null));
                }
                catch { /* 이미 끝난 작업이면 무시 */ }
            }
        }

        private readonly System.Collections.Generic.HashSet<IWKUrlSchemeTask> _stopped =
            new System.Collections.Generic.HashSet<IWKUrlSchemeTask>();

        public void StopUrlSchemeTask(WKWebView webView, IWKUrlSchemeTask urlSchemeTask)
        {
            // 비동기 카드 다운로드 응답이 중단된 작업에 닿지 않게 표시해 둔다.
            lock (_stopped) _stopped.Add(urlSchemeTask);
        }

        private static string CardCodeFromPath(string path)
        {
            if (path == null || !path.StartsWith("cards/", StringComparison.Ordinal)) return null;
            string name = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrEmpty(name)) return null;
            foreach (char c in name)
                if (!char.IsLetterOrDigit(c) && c != '_') return null;
            return name;
        }

        /// <summary>초상화 추출용 원본 요청(cards/{code}.webp?raw=1)인지.</summary>
        private static bool IsRawCardRequest(NSUrl url)
        {
            if (url == null) return false;
            try
            {
                string query = url.Query;
                if (string.IsNullOrEmpty(query)) return false;
                if (query.StartsWith("?", StringComparison.Ordinal)) query = query.Substring(1);
                foreach (string part in query.Split('&'))
                    if (string.Equals(part, "raw=1", StringComparison.Ordinal)) return true;
            }
            catch { }
            return false;
        }

        /// <summary>
        /// v3.17.8 — HoH 카드의 흰 스캔 테두리만 잘라 JPEG 로 돌려준다.
        /// 원본 캐시는 손대지 않으므로 초상화 좌표(원본 기준)는 그대로 유효하다.
        /// 계산 규칙은 CardImageCache.ComputeWhiteBorderTrim 하나를 공유한다.
        /// </summary>
        private static byte[] TrimHohImageBytes(byte[] rawBytes)
        {
            if (rawBytes == null || rawBytes.Length == 0) return null;
            try
            {
                using (NSData sourceData = NSData.FromArray(rawBytes))
                using (UIImage image = UIImage.LoadFromData(sourceData))
                {
                    CGImage cg = image != null ? image.CGImage : null;
                    if (cg == null) return null;
                    int w = (int)cg.Width;
                    int h = (int)cg.Height;
                    if (w <= 0 || h <= 0) return null;
                    int stride = w * 4;
                    byte[] bgra = new byte[stride * h];
                    var flags = CGBitmapFlags.PremultipliedFirst | CGBitmapFlags.ByteOrder32Little;
                    using (CGColorSpace cs = CGColorSpace.CreateDeviceRGB())
                    using (var ctx = new CGBitmapContext(bgra, w, h, 8, stride, cs, (CGImageAlphaInfo)flags))
                    {
                        ctx.DrawImage(new CGRect(0, 0, w, h), cg);
                    }
                    int left, top, right, bottom;
                    CardImageCache.ComputeWhiteBorderTrim(bgra, w, h, out left, out top, out right, out bottom);
                    if (left == 0 && top == 0 && right == 0 && bottom == 0) return null;
                    int nw = w - left - right;
                    int nh = h - top - bottom;
                    if (nw <= 0 || nh <= 0) return null;
                    using (CGImage cropped = cg.WithImageInRect(new CGRect(left, top, nw, nh)))
                    {
                        if (cropped == null) return null;
                        using (UIImage output = UIImage.FromImage(cropped))
                        using (NSData jpeg = output.AsJPEG(0.92f))
                        {
                            if (jpeg == null) return null;
                            return jpeg.ToArray();
                        }
                    }
                }
            }
            catch { return null; }
        }

        private void RespondCardAsync(IWKUrlSchemeTask task, NSUrl url, string path, string code, bool raw)
        {
            System.Threading.Tasks.Task.Run(async () =>
            {
                byte[] data = null;
                try
                {
                    data = await CardImageCache.GetDisplayBytesAsync(code, raw, TrimHohImageBytes).ConfigureAwait(false);
                }
                catch { data = null; }
                NSOperationQueue.MainQueue.AddOperation(() =>
                {
                    lock (_stopped)
                    {
                        if (_stopped.Remove(task)) return;
                    }
                    try
                    {
                        if (data != null && data.Length > 0)
                            Respond(task, url, 200, CardImageCache.MimeForBytes(data), data, path);
                        else
                            Respond(task, url, 404, "text/plain; charset=utf-8",
                                    Encoding.UTF8.GetBytes("not found: " + path), path);
                    }
                    catch { /* 이미 끝난 작업이면 무시 */ }
                });
            });
        }

        private static string NormalizePath(NSUrl url)
        {
            if (url == null) return null;
            string path = url.Path != null ? url.Path.ToString() : "";
            try { path = Uri.UnescapeDataString(path); } catch { }
            path = path.TrimStart('/');
            if (path.Length == 0) path = "index.html";
            // 번들 밖으로 나가는 경로는 받지 않는다.
            if (path.Contains("..") || path.Contains("\\") || path.Contains(":"))
                return null;
            return path;
        }

        private string FindBundleFile(string path)
        {
            if (                !path.StartsWith("ui/", StringComparison.Ordinal) &&
                !path.StartsWith("sounds/", StringComparison.Ordinal))
                return null;
            foreach (string root in _bundleWebRoots)
            {
                string candidate = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
                try { if (File.Exists(candidate)) return candidate; }
                catch { }
            }
            return null;
        }

        private static void Respond(IWKUrlSchemeTask task, NSUrl url, int status, string mime, byte[] data, string path)
        {
            task.DidReceiveResponse(MakeResponse(url, status, mime, data.Length, path));
            const int chunk = 64 * 1024;
            for (int at = 0; at < data.Length; at += chunk)
            {
                int len = Math.Min(chunk, data.Length - at);
                using (NSData part = NSData.FromArray(Slice(data, at, len)))
                    task.DidReceiveData(part);
            }
            task.DidFinish();
        }

        private static void RespondFile(IWKUrlSchemeTask task, NSUrl url, string mime, string file, string path)
        {
            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                task.DidReceiveResponse(MakeResponse(url, 200, mime, fs.Length, path));
                byte[] buffer = new byte[64 * 1024];
                int read;
                while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
                {
                    using (NSData part = NSData.FromArray(Slice(buffer, 0, read)))
                        task.DidReceiveData(part);
                }
            }
            task.DidFinish();
        }

        private static NSHttpUrlResponse MakeResponse(NSUrl url, int status, string mime, long length, string path)
        {
            NSMutableDictionary headers = new NSMutableDictionary();
            headers[new NSString("Content-Type")] = new NSString(mime);
            headers[new NSString("Content-Length")] = new NSString(length.ToString());
            // 카드 그림·초상화·UI·사운드·폰트는 앱 번들 안에서 바뀌지 않는다.
            // no-store 로 두면 보드를 다시 그릴 때마다 파일을 다시 읽고
            // 디코드해서, 턴 전환 때 카드 사진이 잠시 사라지고 아이콘이
            // 비쳐 보였다(2026-12-17). 이 자산만 길게 캐시하고,
            // HTML/JS/CSS 는 팩 갱신이 바로 먹도록 no-store 를 유지한다.
            bool cacheable = status == 200 && path != null &&
                (path.StartsWith("cards/", StringComparison.Ordinal) ||
                                  path.StartsWith("ui/", StringComparison.Ordinal) ||
                 path.StartsWith("sounds/", StringComparison.Ordinal) ||
                 mime.StartsWith("image/", StringComparison.Ordinal) ||
                 mime.StartsWith("font/", StringComparison.Ordinal));
            headers[new NSString("Cache-Control")] = new NSString(
                cacheable ? "public, max-age=31536000, immutable" : "no-store");
            return new NSHttpUrlResponse(url, status, "HTTP/1.1", headers);
        }

        private static byte[] Slice(byte[] src, int offset, int length)
        {
            byte[] dst = new byte[length];
            Array.Copy(src, offset, dst, 0, length);
            return dst;
        }

        internal static string MimeFor(string path)
        {
            string ext = Path.GetExtension(path ?? "").ToLowerInvariant();
            switch (ext)
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "text/javascript; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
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
#endif
}
