#!/usr/bin/env node
// ─────────────────────────────────────────────────────────────────────────────
// 모바일 화면 자산 팩(web.pak) 생성 — HTML/JS/CSS 보호
//
// 하는 일:
//   1) Resources/web/js/{bridge,sound,menu,app}.js 를 javascript-obfuscator 로 난독화
//      (전역 MC/MCMenu/MCBridge 는 예약, 문자열 배열 RC4 인코딩, 제어흐름 평탄화 끔)
//   2) index.html / css/{theme,menu}.css 주석·공백 제거 압축
//      (index.html 에서는 미리보기 전용 스크립트 태그 3개를 빼낸다)
//   3) 위 결과 + fonts/*.woff2 + img/* 를 gzip → AES-256-CBC+HMAC-SHA256 으로 묶어
//      MarvelChampionsPC.Mobile/web.pak 단일 바이너리로 쓴다.
//      이 파일은 .csproj 가 EmbeddedResource 로 앱 어셈블리에 넣고,
//      Pack/PackSchemeHandler.cs 가 mc-app:// 스킴으로 복호화해 서빙한다.
//
// 넣지 않는 것:
//   · js/preview.js, js/board_preview.js, js/menu_preview.js (브라우저 미리보기 전용)
//   · cards/ portraits/ ui/ 그림 (번들 파일 그대로, 핸들러가 파일 스트리밍)
//
// 키: Pack/PackSchemeHandler.cs 의 Enc*/Mask* 조각을 파싱해 재구성한다.
//     평문 키는 이 스크립트에도, CI에도 두지 않는다. 다만 하드코딩 키라
//     소스/바이너리를 가진 사람은 결국 풀 수 있다 — 목적은 ipa 를 풀었을 때
//     HTML/JS 가 그대로 보이지 않게 하는 것이지 완전한 DRM 이 아니다.
//
// 사용:
//   node tools/pack_mobile_web.mjs              # web.pak 생성 + 자체 검증
//   node tools/pack_mobile_web.mjs --check      # 기존 web.pak 복호화해 목록만 확인
//   node tools/pack_mobile_web.mjs --extract build/pack_web
//                                               # 팩을 풀어 로컬 서빙으로 검증할 때
//   node tools/pack_mobile_web.mjs --keep-temp build/pack_tmp
//                                               # 난독화 중간 산출물을 남겨 눈으로 확인
// 난독화기 탐색 순서: $JAVASCRIPT_OBFUSCATOR → 저장소 node_modules/.bin → PATH
//                     → npx --yes javascript-obfuscator@4.1.1
// ─────────────────────────────────────────────────────────────────────────────
import { spawnSync } from 'node:child_process';
import { createCipheriv, createDecipheriv, createHash, createHmac, randomBytes, timingSafeEqual } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, readdirSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync, gunzipSync } from 'node:zlib';

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const WEB = join(ROOT, 'MarvelChampionsPC.Mobile', 'Resources', 'web');
const HANDLER_CS = join(ROOT, 'MarvelChampionsPC.Mobile', 'Pack', 'PackSchemeHandler.cs');
const DEFAULT_OUT = join(ROOT, 'MarvelChampionsPC.Mobile', 'web.pak');
const OBFUSCATOR_VERSION = '4.1.1';

const JS_FILES = ['js/bridge.js', 'js/sound.js', 'js/splash.js', 'js/menu.js', 'js/app.js', 'js/multi-lobby.js'];
const CSS_FILES = ['css/theme.css', 'css/menu.css', 'css/multi-lobby.css'];
const PREVIEW_JS = ['js/preview.js', 'js/board_preview.js', 'js/menu_preview.js'];
// 팩 바이트에 이 평문이 보이면 암호화가 새는 것이다(자체 검증용 표본).
const PLAINTEXT_MARKERS = [
  'renderAll', 'onCardTap', 'applyPrompt', 'MC_PREVIEW', 'preview.js',
  'board_preview', 'menu_preview', '턴 종료', '명령 전송 실패',
];

const args = process.argv.slice(2);
const checkOnly = args.includes('--check');
const keepTempAt = (() => {
  const i = args.indexOf('--keep-temp');
  return i >= 0 && args[i + 1] ? resolve(args[i + 1]) : null;
})();
const outPath = (() => {
  const i = args.indexOf('--out');
  return i >= 0 && args[i + 1] ? resolve(args[i + 1]) : DEFAULT_OUT;
})();

function fail(msg) {
  console.error('실패: ' + msg);
  process.exit(1);
}

// ── 키: C# 조각 파싱 ─────────────────────────────────────────────────────────
function loadKey() {
  const src = readFileSync(HANDLER_CS, 'utf8');
  const parts = {};
  const re = /\b(Enc|Mask)(\d)\s*=\s*\{([^}]*)\}/g;
  let m;
  while ((m = re.exec(src)) !== null) {
    parts[m[1] + m[2]] = [...m[3].matchAll(/0x([0-9A-Fa-f]{2})/g)].map((h) => parseInt(h[1], 16));
  }
  const key = [];
  for (let i = 0; i < 4; i++) {
    const enc = parts['Enc' + i];
    const mask = parts['Mask' + i];
    if (!enc || !mask || enc.length !== mask.length)
      fail(`PackSchemeHandler.cs 에서 Enc${i}/Mask${i} 키 조각을 찾지 못했습니다`);
    for (let j = 0; j < enc.length; j++) key.push(enc[j] ^ mask[j]);
  }
  if (key.length !== 32) fail(`키 길이가 32바이트가 아닙니다: ${key.length}`);
  return Buffer.from(key);
}

// ── 난독화 ───────────────────────────────────────────────────────────────────
function obfuscatorCommand() {
  const fromEnv = process.env.JAVASCRIPT_OBFUSCATOR;
  if (fromEnv) return { cmd: fromEnv, prefix: [] };
  const local = join(ROOT, 'node_modules', '.bin',
    process.platform === 'win32' ? 'javascript-obfuscator.cmd' : 'javascript-obfuscator');
  if (existsSync(local)) return { cmd: local, prefix: [] };
  const probe = spawnSync(process.platform === 'win32' ? 'where' : 'which',
    ['javascript-obfuscator'], { encoding: 'utf8' });
  if (probe.status === 0 && probe.stdout.trim())
    return { cmd: probe.stdout.trim().split(/\r?\n/)[0], prefix: [] };
  return {
    cmd: process.platform === 'win32' ? 'npx.cmd' : 'npx',
    prefix: ['--yes', `javascript-obfuscator@${OBFUSCATOR_VERSION}`],
  };
}

function obfuscateJs(relPath, tmpDir) {
  const src = join(WEB, relPath);
  const dst = join(tmpDir, relPath);
  mkdirSync(dirname(dst), { recursive: true });
  const { cmd, prefix } = obfuscatorCommand();
  const r = spawnSync(cmd, [
    ...prefix, src, '--output', dst,
    '--compact', 'true',
    '--control-flow-flattening', 'false',   // 켜면 크기·속도 손해가 커서 끈다(<=0.2 허용 범위)
    '--rename-globals', 'false',            // 파일 간 전역(MCBridge 등) 참조 보존
    '--reserved-names', '^MC,^MCMenu,^MCBridge,^MCSound',
    '--string-array', 'true',
    '--string-array-encoding', 'rc4',
    '--string-array-threshold', '1',
    '--identifier-names-generator', 'hexadecimal',
    '--self-defending', 'false',
    '--debug-protection', 'false',
    '--disable-console-output', 'false',
    '--unicode-escape-sequence', 'false',
  ], { encoding: 'utf8' });
  if (r.status !== 0)
    fail(`난독화 실패 ${relPath}\n${(r.stdout || '') + (r.stderr || '')}`);
  const check = spawnSync(process.execPath, ['--check', dst], { encoding: 'utf8' });
  if (check.status !== 0)
    fail(`난독화 결과 문법 오류 ${relPath}\n${check.stderr || ''}`);
  return readFileSync(dst);
}

// ── CSS/HTML 압축 (문자열 리터럴은 건드리지 않는다) ──────────────────────────
function minifyCss(text) {
  // 문자열 밖에서만 주석 제거·공백 축소. calc() 안의 "100% - 7px" 공백은
  // 축소만 하고 제거하지 않으므로 안전하다.
  let out = '';
  let i = 0;
  while (i < text.length) {
    const ch = text[i];
    if (ch === '"' || ch === "'") {
      let j = i + 1;
      while (j < text.length && text[j] !== ch) { if (text[j] === '\\') j++; j++; }
      out += text.slice(i, j + 1);
      i = j + 1;
    } else if (ch === '/' && text[i + 1] === '*') {
      const end = text.indexOf('*/', i + 2);
      i = end < 0 ? text.length : end + 2;
    } else if (/\s/.test(ch)) {
      let j = i;
      while (j < text.length && /\s/.test(text[j])) j++;
      const prev = out[out.length - 1] || '';
      const next = text[j] || '';
      // 구분자 주변 공백은 버리고, 그 외(후손 선택자, calc 연산자 등)는 한 칸 남긴다.
      if (prev && next && !'{};,>'.includes(prev) && !'{};,>'.includes(next)) out += ' ';
      i = j;
    } else {
      out += ch;
      i++;
    }
  }
  return out.replace(/;\}/g, '}').trim();
}

function minifyHtml(text) {
  let html = text;
  // 미리보기 전용 스크립트는 팩에 없으므로 태그째 뺀다(안 빼면 앱에서 404).
  for (const p of PREVIEW_JS) {
    const name = p.split('/').pop();
    const before = html;
    html = html.replace(new RegExp(`<script[^>]*src=["']js/${name}["'][^>]*>\\s*</script>`, 'g'), '');
    if (html === before) fail(`index.html 에서 미리보기 스크립트 태그를 찾지 못했습니다: js/${name}`);
  }
  html = html.replace(/<!--[\s\S]*?-->/g, '');
  html = html.replace(/\s+/g, ' ');          // 속성값·SVG 경로의 단일 공백은 그대로 유지된다
  html = html.replace(/> </g, '><');
  return html.trim();
}

// ── 팩 인코딩/디코딩 (PackSchemeHandler.cs 의 WebPak.Decode 와 짝) ──────────
// 팩 형식 v3: AES-256-CBC(PKCS7) + HMAC-SHA256(encrypt-then-MAC).
// 왜 GCM 이 아닌가: 앱은 net8.0-ios 인데 .NET AesGcm 의 iOS 지원은 .NET 9부터라
// 실기기에서 PlatformNotSupportedException 이 난다(2026-12-18 확인).
// AES-CBC·HMAC-SHA256 은 모든 플랫폼 지원. 키는 마스터에서 라벨로 분리 파생한다.
// 헤더 61바이트: 매직8 + 버전3(1) + IV16 + HMAC32 + 암호문길이4.
// HMAC 대상: 매직+버전+IV+암호문.
function deriveKeys(key) {
  return {
    enc: createHmac('sha256', key).update('MCPAK003-enc', 'ascii').digest(),
    mac: createHmac('sha256', key).update('MCPAK003-mac', 'ascii').digest(),
  };
}

function encodePak(entries, key) {
  const chunks = [];
  const count = Buffer.alloc(4);
  count.writeUInt32LE(entries.length, 0);
  chunks.push(count);
  for (const [path, data] of entries) {
    const pathBuf = Buffer.from(path, 'utf8');
    const head = Buffer.alloc(2 + pathBuf.length + 4);
    head.writeUInt16LE(pathBuf.length, 0);
    pathBuf.copy(head, 2);
    head.writeUInt32LE(data.length, 2 + pathBuf.length);
    chunks.push(head, data);
  }
  const gz = gzipSync(Buffer.concat(chunks), { level: 9 });
  const { enc, mac } = deriveKeys(key);
  const iv = randomBytes(16);
  const cipher = createCipheriv('aes-256-cbc', enc, iv);
  const body = Buffer.concat([cipher.update(gz), cipher.final()]);
  const head = Buffer.concat([Buffer.from('MCPAK001', 'ascii'), Buffer.from([3]), iv]);
  const tag = createHmac('sha256', mac).update(head).update(body).digest();
  const header = Buffer.alloc(61);
  head.copy(header, 0);
  tag.copy(header, 25);
  header.writeUInt32LE(body.length, 57);
  return Buffer.concat([header, body]);
}

function decodePak(pak, key) {
  if (pak.length < 9 || pak.toString('ascii', 0, 8) !== 'MCPAK001')
    fail('web.pak 헤더가 올바르지 않습니다');
  let gz;
  if (pak[8] === 3) {
    if (pak.length < 61) fail('web.pak 헤더가 올바르지 않습니다');
    const iv = pak.subarray(9, 25);
    const tag = pak.subarray(25, 57);
    const cipherLen = pak.readUInt32LE(57);
    if (61 + cipherLen !== pak.length) fail('web.pak 암호문 길이가 맞지 않습니다');
    const body = pak.subarray(61);
    const { enc, mac } = deriveKeys(key);
    const expected = createHmac('sha256', mac).update(pak.subarray(0, 25)).update(body).digest();
    if (!timingSafeEqual(expected, tag)) fail('web.pak HMAC 검증 실패');
    const decipher = createDecipheriv('aes-256-cbc', enc, iv);
    gz = Buffer.concat([decipher.update(body), decipher.final()]);
  } else if (pak[8] === 1 || pak[8] === 2) {
    // 옛 AES-GCM 팩(--check 로 옛 팩 확인할 때만; 앱 net8 iOS 에서는 안 열린다)
    if (pak.length < 41) fail('web.pak 헤더가 올바르지 않습니다');
    const nonce = pak.subarray(9, 21);
    const tag = pak.subarray(21, 37);
    const cipherLen = pak.readUInt32LE(37);
    if (41 + cipherLen !== pak.length) fail('web.pak 암호문 길이가 맞지 않습니다');
    const decipher = createDecipheriv('aes-256-gcm', key, nonce);
    decipher.setAAD(pak.subarray(0, 9));
    decipher.setAuthTag(tag);
    gz = Buffer.concat([decipher.update(pak.subarray(41)), decipher.final()]);
  } else {
    fail('지원하지 않는 팩 버전: ' + pak[8]);
  }
  const payload = gunzipSync(gz);
  const entries = new Map();
  let at = 0;
  const count = payload.readUInt32LE(at); at += 4;
  for (let i = 0; i < count; i++) {
    const pathLen = payload.readUInt16LE(at); at += 2;
    const path = payload.toString('utf8', at, at + pathLen); at += pathLen;
    const dataLen = payload.readUInt32LE(at); at += 4;
    entries.set(path, payload.subarray(at, at + dataLen)); at += dataLen;
  }
  if (at !== payload.length) fail('web.pak 페이로드 끝 위치가 맞지 않습니다');
  return entries;
}

function collectFiles(dir, prefix) {
  const out = [];
  if (!existsSync(dir)) return out;
  for (const name of readdirSync(dir).sort()) {
    const full = join(dir, name);
    if (statSync(full).isDirectory()) out.push(...collectFiles(full, `${prefix}/${name}`));
    else out.push([`${prefix}/${name}`, readFileSync(full)]);
  }
  return out;
}

// ── 본체 ─────────────────────────────────────────────────────────────────────
const key = loadKey();

const extractAt = (() => {
  const i = args.indexOf('--extract');
  return i >= 0 && args[i + 1] ? resolve(args[i + 1]) : null;
})();

if (checkOnly || extractAt) {
  if (!existsSync(outPath)) fail(`web.pak 이 없습니다: ${outPath}`);
  const entries = decodePak(readFileSync(outPath), key);
  console.log(`web.pak 복호화 OK — 항목 ${entries.size}개`);
  for (const [path, data] of entries) {
    console.log(`  ${path}  ${data.length} bytes`);
    if (extractAt) {
      const dst = join(extractAt, path);
      mkdirSync(dirname(dst), { recursive: true });
      writeFileSync(dst, data);
    }
  }
  if (extractAt) console.log(`풀어 둔 곳: ${extractAt}`);
  process.exit(0);
}

for (const rel of ['index.html', ...JS_FILES, ...CSS_FILES])
  if (!existsSync(join(WEB, rel))) fail(`원본이 없습니다: Resources/web/${rel}`);

const tmpDir = keepTempAt || join(ROOT, 'build', 'pack_mobile_web_tmp');
rmSync(tmpDir, { recursive: true, force: true });
mkdirSync(tmpDir, { recursive: true });

const entries = [];
const sizes = [];
function addEntry(path, data, note) {
  entries.push([path, data]);
  sizes.push([path, data.length, note]);
}

addEntry('index.html',
  Buffer.from(minifyHtml(readFileSync(join(WEB, 'index.html'), 'utf8')), 'utf8'),
  '미리보기 태그 제거+압축');
for (const rel of CSS_FILES)
  addEntry(rel, Buffer.from(minifyCss(readFileSync(join(WEB, rel), 'utf8')), 'utf8'), '압축');
for (const rel of JS_FILES)
  addEntry(rel, obfuscateJs(rel, tmpDir), '난독화');
for (const [path, data] of collectFiles(join(WEB, 'fonts'), 'fonts'))
  if (path.endsWith('.woff2')) addEntry(path, data, '그대로');
for (const [path, data] of collectFiles(join(WEB, 'img'), 'img'))
  addEntry(path, data, '그대로');

for (const p of PREVIEW_JS)
  if (entries.some(([path]) => path === p)) fail(`미리보기 파일이 팩에 들어갔습니다: ${p}`);

const pak = encodePak(entries, key);

// 자체 검증 1) 다시 풀어 항목이 바이트 단위로 같은지
const back = decodePak(pak, key);
if (back.size !== entries.length) fail('자체 검증: 항목 수 불일치');
for (const [path, data] of entries) {
  const got = back.get(path);
  if (!got || !got.equals(data)) fail(`자체 검증: 내용 불일치 ${path}`);
}
// 자체 검증 2) 팩 바이트에 평문 함수명/문자열이 보이지 않는지
for (const marker of PLAINTEXT_MARKERS) {
  if (pak.includes(Buffer.from(marker, 'utf8')))
    fail(`자체 검증: 팩에 평문이 보입니다: ${marker}`);
}

mkdirSync(dirname(outPath), { recursive: true });
const tmpOut = outPath + '.tmp';
writeFileSync(tmpOut, pak);
renameSync(tmpOut, outPath);
if (!keepTempAt) rmSync(tmpDir, { recursive: true, force: true });

const sha = createHash('sha256').update(pak).digest('hex');
console.log(`web.pak 생성: ${relative(ROOT, outPath)}  ${pak.length} bytes  sha256=${sha.slice(0, 16)}…`);
for (const [path, len, note] of sizes) console.log(`  ${path}  ${len} bytes  (${note})`);
console.log('자체 검증 통과: 복호화 왕복 일치, 평문 표본 없음, 난독화 JS 문법 OK');
if (keepTempAt) console.log(`중간 산출물: ${keepTempAt}`);
