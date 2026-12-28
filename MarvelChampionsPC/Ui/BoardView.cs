using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Multi;

namespace MarvelChampionsPC.Ui
{
    /// <summary>멀티 스냅샷에서 온 카드 한 장의 부가 정보(조작 판정·실시간 수치). 스냅샷 JSON 에만 있다.</summary>
    internal sealed class GuestCardInfo
    {
        public string Uid = "";
        public string Role = "";
        public bool Playable;
        public bool CanAfford;
        public int EffectiveCost = -1;
        public int Atk;
        public int Thw;
        public int ThreatMax;
        public bool Activatable;
        public string BlockReason = "";
        public string Traits = "";
    }

    /// <summary>
    /// 보드 렌더러(RefreshTop·RefreshHero·RefreshMatBar·RefreshBoard·RefreshHand·RefreshPileButtons)가 읽는 창.
    ///  · 로컬(솔로·듀오): <see cref="G"/>(MainWindow 의 _game)를 그대로 감싸 모든 값·동작을 _game 으로 넘긴다(동작 변화 0).
    ///  · 멀티(PC 호스트 로컬 + PC 게스트): 호스트가 보낸 스냅샷 JSON 을 Card/값으로 풀어 **같은 렌더러**를 먹인다.
    ///    — 그래서 멀티 화면도 솔로/듀오 보드와 같은 코드로 그려진다(빌런 배치·플레이 영역·손패·멀티건 오버레이·호버).
    /// </summary>
    internal sealed class BoardView
    {
        // ══════════════════════════════════════════════════════════════════════
        //  로컬 모드 (Game)
        // ══════════════════════════════════════════════════════════════════════
        public Game G;

        public bool IsGuest { get { return G == null; } }

        public static BoardView Live(Game g)
        {
            if (g == null) return null;
            return new BoardView { G = g };
        }

        // ══════════════════════════════════════════════════════════════════════
        //  멀티 스냅샷 모드
        // ══════════════════════════════════════════════════════════════════════
        private JsonObject _snap;
        public JsonObject Snap { get { return _snap; } }
        public MultiOverlay Ov;
        public int ViewSeat;          // 지금 화면에 그리는 좌석
        public int ViewerSeat;        // 내 좌석
        public int ActiveSeat;        // 차례 좌석
        public bool ViewerTurn;       // snapshot.myTurn
        public bool Spectating;
        public bool GuestPowerAvailable;   // 스냅샷 heroPowerAvailable (지금 폼 영능 존재)
        public string GuestPowerName = "";
        public bool GuestPowerUsed;         // 스냅샷 powerUsed
        public bool IsViewingOpp { get { return IsGuest && Ov != null && Ov.ViewingOpp; } }

        /// <summary>스냅샷 카드의 부가 정보(조작 판정·실시간 수치). 로컬에서는 비어 있다.</summary>
        public readonly Dictionary<string, GuestCardInfo> Info = new Dictionary<string, GuestCardInfo>();

        public GuestCardInfo InfoOf(string uid)
        {
            GuestCardInfo info;
            if (uid != null && Info.TryGetValue(uid, out info)) return info;
            return null;
        }

        private static readonly List<Card> EmptyCards = new List<Card>();
        private static readonly List<PlayerState> EmptyPlayers = new List<PlayerState>();
        private static readonly List<string> EmptyLog = new List<string>();

        private List<Card> _play = EmptyCards, _hand = EmptyCards, _discard = EmptyCards, _allies = EmptyCards, _upgrades = EmptyCards,
            _supports = EmptyCards, _events = EmptyCards, _minions = EmptyCards, _sideSchemes = EmptyCards, _envs = EmptyCards,
            _collection = EmptyCards, _missionAllies = EmptyCards, _missionMinions = EmptyCards, _victory = EmptyCards,
            _removed = EmptyCards, _encounterDeck = EmptyCards, _outOfDeck = EmptyCards, _invocationDiscard = EmptyCards,
            _allPlay = EmptyCards;
        private Card _identity, _villain, _mainScheme, _invocationTop, _magikTop;
        private CardDef _heroDef, _alterDef;
        private int _threat, _mainMax, _mainAccel, _deckCount, _discardCount, _round = 1;
        private int _heroAtk, _heroThw, _heroDefStats, _heroRec;
        private Form _form = Form.AlterEgo;
        private bool _formChanged, _gameEnded, _playerWon;
        private Phase _phase = Phase.Player;
        private int _playerCount = 2, _activeIndex;
        private bool _sectorTop;
        private List<string> _log = EmptyLog;
        private List<PlayerState> _players = EmptyPlayers;
        private PlayerState _active;

        // ── 스냅샷 → BoardView ──────────────────────────────────────────────

        /// <summary>멀티 스냅샷(호스트 로컬·게스트 공통)을 기존 보드 렌더러가 읽는 모양으로 푼다.</summary>
        public static BoardView FromSnapshot(JsonObject snap, MultiOverlay ov)
        {
            if (snap == null) return null;
            var bv = new BoardView();
            bv.G = null;
            bv._snap = snap;
            bv.Ov = ov ?? new MultiOverlay();

            JsonObject viewer = J.Obj(snap, "viewer");
            int vi = bv.Ov.ViewerIndex;
            if (viewer != null && J.HasNumber(viewer, "index")) vi = J.Int(viewer, "index");
            bv.ViewerSeat = vi;
            bool viewingOpp = bv.Ov.ViewingOpp && J.Obj(snap, "opponent") != null;
            bv.ViewSeat = viewingOpp ? (1 - vi) : vi;
            bv.ActiveSeat = J.Int(snap, "activePlayer", 0);
            bv._activeIndex = bv.ActiveSeat;
            bv.ViewerTurn = J.Bool(snap, "myTurn");
            bv.Spectating = viewer != null && J.Bool(viewer, "spectating");
            bv._playerCount = Math.Max(1, J.Int(snap, "playerCount", 2));
            bv._round = J.Int(snap, "round", 1);
            bv._phase = ParsePhase(J.Str(snap, "phase"));
            bv._gameEnded = J.Bool(snap, "gameOver");
            bv._playerWon = J.Bool(snap, "win");
            bv._formChanged = J.Bool(snap, "flippedThisTurn");
            bv._threat = J.Int(snap, "mainThreat");
            bv._mainMax = J.Int(snap, "mainMax");
            bv._mainAccel = J.Int(snap, "mainAccel");
            bv.GuestPowerAvailable = !viewingOpp && J.Bool(snap, "heroPowerAvailable");
            bv.GuestPowerName = !viewingOpp ? J.Str(snap, "heroPowerName") : "";
            bv.GuestPowerUsed = !viewingOpp && J.Bool(snap, "powerUsed");

            JsonObject mat = viewingOpp ? (J.Obj(snap, "opponent") ?? snap) : snap;
            JsonObject heroObj = J.Obj(mat, "hero");
            bool heroForm = J.Bool(mat, "heroForm", true);
            bv._form = heroForm ? Form.Hero : Form.AlterEgo;

            // 현재 면의 인쇄 정의(아이덴티티 카드 코드 = 지금 보고 있는 면의 코드)
            string heroCode = heroObj != null ? J.Str(heroObj, "code") : "";
            CardDef curDef = SafeDef(heroCode);
            CardDef heroDef = null, alterDef = null;
            try
            {
                HeroDeckInfo hdi = string.IsNullOrEmpty(heroCode) ? null : CardDatabase.HeroDeckOfCard(heroCode);
                if (hdi != null)
                {
                    heroDef = SafeDef(hdi.Hero);
                    alterDef = SafeDef(hdi.Alter);
                }
            }
            catch { }
            if (heroForm) heroDef = curDef ?? heroDef;
            else alterDef = curDef ?? alterDef;
            if (heroDef == null) heroDef = curDef ?? alterDef;
            if (alterDef == null) alterDef = curDef ?? heroDef;
            bv._heroDef = heroDef;
            bv._alterDef = alterDef;

            JsonObject hs = J.Obj(mat, "heroStats");
            if (hs != null)
            {
                bv._heroAtk = J.Int(hs, "atk");
                bv._heroThw = J.Int(hs, "thw");
                bv._heroDefStats = J.Int(hs, "def");
                bv._heroRec = J.Int(hs, "rec");
            }

            // 아이덴티티 — 스냅샷 hero 카드(지금 면). 업그레이드 장착물은 '업그레이드' 칸(upgrades[])이 들고 있으므로
            // 여기 Attachments 에는 업그레이드가 아닌 장착물만 남긴다(로컬 RefreshHero 의 nonUpgradeAttach 와 같은 뜻).
            Card identity = bv.Hydrate(heroObj, "hero", Zone.Play, null);
            if (identity != null)
            {
                List<Card> keep = identity.Attachments.Where(a => a != null && a.Def != null && a.Def.Kind != CardType.Upgrade).ToList();
                identity.Attachments.Clear();
                foreach (Card a in keep) identity.Attachments.Add(a);
            }
            bv._identity = identity;

            bv._allies = bv.HydrateList(J.Arr(mat, "allies"), "ally", Zone.Play);
            bv._upgrades = bv.HydrateList(J.Arr(mat, "upgrades"), "upgrade", Zone.Play);
            bv._supports = bv.HydrateList(J.Arr(mat, "supports"), "support", Zone.Play);
            bv._events = bv.HydrateList(J.Arr(mat, "events"), "event", Zone.Play);
            bv._play = bv._allies.Concat(bv._upgrades).Concat(bv._supports).Concat(bv._events).ToList();

            // 손패 — 상대 매트를 보는 동안에는 상대 손패가 비공개(장수만큼 뒷면).
            if (viewingOpp)
            {
                int hn = J.Int(mat, "handCount");
                var backs = new List<Card>();
                CardDef backDef = SafeDef("01001a");
                if (backDef != null)
                {
                    for (int i = 0; i < hn; i++)
                        backs.Add(new Card(backDef) { Uid = "opp-hand-" + i, FaceDown = true, Zone = Zone.Hand });
                }
                bv._hand = backs;
            }
            else
            {
                bv._hand = bv.HydrateList(J.Arr(snap, "hand"), "hand", Zone.Hand);
            }

            bv._deckCount = J.Int(mat, "deckCount");
            bv._discardCount = J.Int(mat, "discardCount");
            bv._discard = bv.HydrateList(J.Arr(mat, "discard"), "discard", Zone.Discard);

            // 덱 맨 위 공개(매직) · 덱 밖 특수 카드 · 인보케이션 더미
            JsonObject mt = J.Obj(snap, "magikTop");
            bv._magikTop = mt != null ? bv.Hydrate(mt, "magiktop", Zone.Deck, null) : null;
            List<Card> special = bv.HydrateList(J.Arr(snap, "specialCards"), "special", Zone.Play);
            bv._invocationDiscard = bv.HydrateList(J.Arr(snap, "invocationDiscard"), "discard", Zone.Discard);
            int invCount = J.Int(snap, "invocationCount");
            if (invCount > 0 && special.Count > 0)
            {
                bv._invocationTop = special[0];
                bv._outOfDeck = special.Skip(1).ToList();
            }
            else
            {
                bv._invocationTop = null;
                bv._outOfDeck = special;
            }

            // 보드(공용) — 빌런 · 메인 음모 · 부가 음모 · 하수인 · 환경 · 임무 지역 · 수집품 · 승리 · 제거 · 조우 덱
            JsonObject vo = J.Obj(snap, "villain");
            bv._villain = vo != null ? bv.Hydrate(vo, "villain", Zone.Play, null) : null;
            JsonObject mo = J.Obj(snap, "mainScheme");
            bv._mainScheme = mo != null ? bv.Hydrate(mo, "main", Zone.Play, null) : null;
            bv._minions = bv.HydrateList(J.Arr(snap, "minions"), "minion", Zone.Play);
            bv._sideSchemes = bv.HydrateList(J.Arr(snap, "sideSchemes"), "scheme", Zone.Play);
            bv._envs = bv.HydrateList(J.Arr(snap, "environments"), "env", Zone.Play);
            bv._missionAllies = bv.HydrateList(J.Arr(snap, "missionAllies"), "missionAlly", Zone.Play);
            bv._missionMinions = bv.HydrateList(J.Arr(snap, "missionMinions"), "missionMinion", Zone.Play);
            bv._collection = bv.HydrateList(J.Arr(snap, "collection"), "collection", Zone.Collection);
            bv._victory = bv.HydrateList(J.Arr(snap, "victory"), "victory", Zone.Victory);

            var allPlay = new List<Card>();
            allPlay.AddRange(bv._play);
            foreach (Card e in bv._envs) if (!allPlay.Contains(e)) allPlay.Add(e);
            bv._allPlay = allPlay;

            // 조우 덱 — 장수 표시용 더미. 구역 스캔/앞면 공개가 있으면 맨 위 카드를 실제로 싣는다.
            CardDef dummyDef = SafeDef("01001a");
            JsonArray sector = J.Arr(snap, "sectorScanTop");
            Card sectorCard = sector != null && sector.Count > 0 ? bv.Hydrate(sector[0] as JsonObject, "sector", Zone.EncounterDeck, null) : null;
            bv._sectorTop = sectorCard != null;
            var enc = new List<Card>();
            if (sectorCard != null) enc.Add(sectorCard);
            int encCount = J.Int(snap, "encounterCount");
            while (enc.Count < encCount && dummyDef != null)
                enc.Add(new Card(dummyDef) { Uid = "__enc" + enc.Count, FaceDown = true, Zone = Zone.EncounterDeck });
            bv._encounterDeck = enc;

            var removed = new List<Card>();
            int removedCount = J.Int(snap, "removedCount");
            while (removed.Count < removedCount && dummyDef != null)
                removed.Add(new Card(dummyDef) { Uid = "__rm" + removed.Count, FaceDown = true, Zone = Zone.Removed });
            bv._removed = removed;

            // 로그(최근 160줄) — 문자열 또는 {t, refs} 객체
            var log = new List<string>();
            JsonArray logArr = J.Arr(snap, "log");
            if (logArr != null)
            {
                foreach (JsonNode ln in logArr)
                {
                    string s = "";
                    JsonValue jv = ln as JsonValue;
                    if (jv != null) { try { s = jv.GetValue<string>() ?? ""; } catch { s = ""; } }
                    else
                    {
                        JsonObject jo = ln as JsonObject;
                        if (jo != null) s = J.Str(jo, "t");
                    }
                    if (!string.IsNullOrEmpty(s)) log.Add(s);
                }
            }
            bv._log = log;

            // 플레이어 자리 — 공용 판정(조우 덱 구역 스캔 등)과 Active 슬롯만 채운다.
            bv._players = new List<PlayerState>();
            int seatCount = Math.Max(2, bv._playerCount);
            for (int i = 0; i < seatCount; i++) bv._players.Add(new PlayerState(null, i));
            var active = bv._players[Math.Max(0, Math.Min(seatCount - 1, bv.ActiveSeat))];
            JsonObject fde = J.Obj(snap, "facedownEncounters");
            JsonArray fdc = fde != null ? J.Arr(fde, "cards") : null;
            if (fdc != null && dummyDef != null)
            {
                for (int i = 0; i < fdc.Count; i++)
                    active.FacedownEncounters.Add(new Card(dummyDef) { Uid = "__fd" + i, FaceDown = true, Zone = Zone.SetAside });
            }
            bv._active = active;

            return bv;
        }

        /// <summary>스냅샷 카드 JSON 한 장을 그대로 카드 뷰로 그릴 때(부스트 확인 창 등) — CardDatabase 의 실물 정의로 Card 를 만든다.</summary>
        public static Card StandaloneCard(JsonObject o, string role = "boost")
        {
            if (o == null) return null;
            var tmp = new BoardView();
            return tmp.Hydrate(o, role, Zone.Play, null);
        }

        private static Phase ParsePhase(string s)
        {
            if (string.IsNullOrEmpty(s)) return Phase.Player;
            try
            {
                Phase p;
                if (Enum.TryParse<Phase>(s, true, out p)) return p;
            }
            catch { }
            return Phase.Player;
        }

        private static CardDef SafeDef(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            try { return CardDatabase.Get(code); } catch { return null; }
        }

        private List<Card> HydrateList(JsonArray arr, string role, Zone zone)
        {
            var list = new List<Card>();
            if (arr == null) return list;
            foreach (JsonNode n in arr)
            {
                Card c = Hydrate(n as JsonObject, role, zone, null);
                if (c != null) list.Add(c);
            }
            return list;
        }

        /// <summary>스냅샷 카드 JSON 한 장 → 실제 Card(CardDef 는 CardDatabase 실물) + 표시 필드.</summary>
        private Card Hydrate(JsonObject o, string role, Zone zone, Card host)
        {
            if (o == null) return null;
            string code = J.Str(o, "code");
            CardDef def = SafeDef(code);
            if (def == null) return null;

            var c = new Card(def);
            c.Uid = J.Str(o, "uid");
            c.Zone = zone;
            c.Host = host;
            c.Exhausted = J.Bool(o, "exhausted");
            c.FaceDown = J.Bool(o, "faceDown");
            c.Threat = J.Int(o, "threat");
            c.Counters = J.Int(o, "counters");     // 스냅샷은 일반+폭탄 합산값을 counters 로 준다
            c.NoHitPoints = J.Bool(o, "infiniteHp");

            // 상태이상 (Status 세터가 카운터를 정리하므로 Status 를 먼저 넣는다)
            Status st = Status.None;
            if (J.Bool(o, "stunned")) st |= Status.Stunned;
            if (J.Bool(o, "confused")) st |= Status.Confused;
            if (J.Bool(o, "tough")) st |= Status.Tough;
            c.Status = st;
            c.StunCards = J.Bool(o, "pendingStun") ? 1 : 0;
            c.ConfuseCards = J.Bool(o, "pendingConfuse") ? 1 : 0;

            // 장착 카드 먼저 — MaxHp 게터가 장착물 체력 보정을 더하므로 보정분을 빼고 MaxHpBase 를 맞춘다.
            JsonArray atts = J.Arr(o, "attachments");
            if (atts != null)
            {
                foreach (JsonNode an in atts)
                {
                    Card ac = Hydrate(an as JsonObject, "attachment", zone, c);
                    if (ac != null) c.Attachments.Add(ac);
                }
            }

            int snapMax = J.Int(o, "maxHp");
            int snapHp = J.Int(o, "hp");
            if (snapMax > 0)
            {
                c.MaxHpBase = 0;
                int bonus = 0;
                try { bonus = Math.Max(0, c.MaxHp); } catch { bonus = 0; }
                c.MaxHpBase = Math.Max(0, snapMax - bonus);
                c.Damage = Math.Max(0, snapMax - snapHp);
            }
            else
            {
                c.MaxHpBase = 0;
                c.Damage = J.Int(o, "damage");
            }

            string uid = c.Uid;
            if (!string.IsNullOrEmpty(uid))
            {
                Info[uid] = new GuestCardInfo
                {
                    Uid = uid,
                    Role = !string.IsNullOrEmpty(J.Str(o, "role")) ? J.Str(o, "role") : (role ?? ""),
                    Playable = J.Bool(o, "playable"),
                    CanAfford = J.Bool(o, "canAfford"),
                    EffectiveCost = J.Int(o, "effectiveCost", -1),
                    Atk = J.Int(o, "atk"),
                    Thw = J.Int(o, "thw"),
                    ThreatMax = J.Int(o, "threatMax"),
                    Activatable = J.Bool(o, "activatable"),
                    BlockReason = J.Str(o, "blockReason"),
                    Traits = J.Str(o, "traits"),
                };
            }
            return c;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  렌더러가 읽는 표면 — 이름을 Game 과 같게 두어 Refresh 코드가 _game 대신 이 창을 그대로 읽는다.
        // ══════════════════════════════════════════════════════════════════════

        public Card Identity { get { return G != null ? G.Identity : _identity; } }
        public CardDef HeroDef { get { return G != null ? G.HeroDef : _heroDef; } }
        public CardDef AlterDef { get { return G != null ? G.AlterDef : _alterDef; } }
        public Form Form { get { return G != null ? G.Form : _form; } }
        public bool FormChangedThisRound { get { return G != null ? G.FormChangedThisRound : _formChanged; } }
        public Phase Phase { get { return G != null ? G.Phase : _phase; } }
        public bool GameEnded { get { return G != null ? G.GameEnded : _gameEnded; } }
        public bool PlayerWon { get { return G != null ? G.PlayerWon : _playerWon; } }
        public int Round { get { return G != null ? G.Round : _round; } }
        public int Threat { get { return G != null ? G.Threat : _threat; } }
        public int MainSchemeMax { get { return G != null ? G.MainSchemeMax : _mainMax; } }
        public int MainAccel { get { return G != null ? G.MainAccel : _mainAccel; } }
        public int HeroAtk { get { return G != null ? G.HeroAtk : _heroAtk; } }
        public int HeroThw { get { return G != null ? G.HeroThw : _heroThw; } }
        public int HeroDef_ { get { return G != null ? G.HeroDef_ : _heroDefStats; } }
        public int HeroRec { get { return G != null ? G.HeroRec : _heroRec; } }
        public int PlayerCount { get { return G != null ? G.PlayerCount : _playerCount; } }
        public int ActiveIndex { get { return G != null ? G.ActiveIndex : _activeIndex; } }
        public int FirstPlayerIndex { get { return G != null ? G.FirstPlayerIndex : 0; } }
        public List<string> Log { get { return G != null ? G.Log : _log; } }
        public PlayerState Active { get { return G != null ? G.Active : _active; } }
        public List<PlayerState> Players { get { return G != null ? G.Players : _players; } }

        public List<Card> Hand { get { return G != null ? G.Hand : _hand; } }
        public List<Card> Play { get { return G != null ? G.Play : _play; } }
        public List<Card> Discard { get { return G != null ? G.Discard : _discard; } }
        public IEnumerable<Card> AllPlay { get { return G != null ? G.AllPlay : (IEnumerable<Card>)_allPlay; } }
        public int DeckCount { get { return G != null ? G.Deck.Count : _deckCount; } }
        public int DiscardCount { get { return G != null ? G.Discard.Count : _discardCount; } }
        public bool HasMagikTop { get { return G != null ? (G.W82MagikTopFaceup(G.Active) && G.Deck.Count > 0) : _magikTop != null; } }
        public Card MagikTopCard { get { return G != null ? (G.Deck.Count > 0 ? G.Deck[0] : null) : _magikTop; } }
        public Card InvocationTop { get { return G != null ? G.InvocationTop : _invocationTop; } }
        public List<Card> InvocationDiscard { get { return G != null ? G.InvocationDiscard : _invocationDiscard; } }
        public List<Card> OutOfDeckPlayerCards { get { return G != null ? G.OutOfDeckPlayerCards : _outOfDeck; } }
        public bool CanPlayLockjawFromDiscard { get { return G != null && G.CanPlayLockjawFromDiscard; } }

        public Card Villain { get { return G != null ? G.Villain : _villain; } }
        public Card MainScheme { get { return G != null ? G.MainScheme : _mainScheme; } }
        public List<Card> Minions { get { return G != null ? G.Minions : _minions; } }
        public List<Card> SideSchemes { get { return G != null ? G.SideSchemes : _sideSchemes; } }
        public List<Card> EncounterDeck { get { return G != null ? G.EncounterDeck : _encounterDeck; } }
        public List<Card> VictoryDisplay { get { return G != null ? G.VictoryDisplay : _victory; } }
        public List<Card> RemovedFromGame { get { return G != null ? G.RemovedFromGame : _removed; } }
        public List<Card> Collection { get { return G != null ? G.Collection : _collection; } }
        public List<Card> W83MissionAllies { get { return G != null ? G.W83MissionAllies : _missionAllies; } }
        public List<Card> W83MissionMinions { get { return G != null ? G.W83MissionMinions : _missionMinions; } }
        public int VillainRetaliate
        {
            get
            {
                if (G != null) return G.VillainRetaliate;
                Card v = _villain;
                if (v == null || v.Def == null) return 0;
                int r = v.Def.Retaliate;
                // 장착 카드의 보복 보정(있으면 인쇄값에 더한다 — 로컬 VillainRetaliate 와 같은 방향)
                if (v.Attachments != null)
                    foreach (Card a in v.Attachments)
                        if (a != null && a.Def != null && a.Def.Kind == CardType.Attachment) r += a.Def.Retaliate;
                return Math.Max(0, r);
            }
        }

        // 다중 빌런 · 타워 디펜스 · 캉 — 로컬 전용(멀티 보드에서는 기본 단일 빌런 배치로 그린다)
        public bool IsWreckingCrew { get { return G != null && G.IsWreckingCrew; } }
        public bool IsTowerDefense { get { return G != null && G.IsTowerDefense; } }
        public bool IsSinisterSix { get { return G != null && G.IsSinisterSix; } }
        public bool IsFourHorsemen { get { return G != null && G.IsFourHorsemen; } }
        public List<Card> CrewVillains { get { return G != null ? G.CrewVillains : EmptyCards; } }
        public List<Card> CrewSchemes { get { return G != null ? G.CrewSchemes : EmptyCards; } }
        public List<Card> TdSchemes { get { return G != null ? G.TdSchemes : EmptyCards; } }
        public List<Card> CrewUnderVillains { get { return G != null ? G.CrewUnderVillains : EmptyCards; } }
        public Card ActiveCrewVillain { get { return G != null ? G.ActiveCrewVillain : null; } }
        public Card TdTower { get { return G != null ? G.TdTower : null; } }
        public int TdTowerCap { get { return G != null ? G.TdTowerCap : 0; } }
        public int TdSchemeCap { get { return G != null ? G.TdSchemeCap : 0; } }
        public int TdAccelOf(Card c) { return G != null ? G.TdAccelOf(c) : 0; }
        public bool KangTimeSplit { get { return G != null && G.KangTimeSplit; } }
        public Card Kang2BCardInPlay() { return G != null ? G.Kang2BCardInPlay() : null; }
        public int Kang2BAccel { get { return G != null ? G.Kang2BAccel : 0; } }

        public int SideSchemeBaseThreat(Card c)
        {
            if (G != null) return G.SideSchemeBaseThreat(c);
            GuestCardInfo info = c != null ? InfoOf(c.Uid) : null;
            if (info != null && info.ThreatMax > 0) return info.ThreatMax;
            return c != null && c.Def != null ? c.Def.BaseThreat : 0;
        }

        public int MinionAtk(Card m)
        {
            if (G != null) return G.MinionAtk(m);
            GuestCardInfo info = m != null ? InfoOf(m.Uid) : null;
            if (info != null) return Math.Max(0, info.Atk);
            return m != null && m.Def != null ? Math.Max(0, m.Def.Atk + m.TempAtk) : 0;
        }

        public int AllyAtk(Card c)
        {
            if (G != null) return G.AllyAtk(c);
            GuestCardInfo info = c != null ? InfoOf(c.Uid) : null;
            if (info != null) return Math.Max(0, info.Atk);
            return c != null && c.Def != null ? Math.Max(0, c.Def.Atk + c.TempAtk) : 0;
        }

        public int AllyThw(Card c)
        {
            if (G != null) return G.AllyThw(c);
            GuestCardInfo info = c != null ? InfoOf(c.Uid) : null;
            if (info != null) return Math.Max(0, info.Thw);
            return c != null && c.Def != null ? Math.Max(0, c.Def.Thw + c.TempThw) : 0;
        }

        public bool W97EncounterTopFaceUp()
        {
            return G != null ? G.W97EncounterTopFaceUp() : _sectorTop;
        }

        public bool CanActivate(Card c)
        {
            if (G != null) return G.CanActivate(c);
            GuestCardInfo info = c != null ? InfoOf(c.Uid) : null;
            return info != null && info.Activatable;
        }

        public bool IsRemovableAttachment(Card c)
        {
            if (G != null) return G.IsRemovableAttachment(c);
            if (c == null || c.Def == null || c.Def.Kind != CardType.Attachment || c.Host == null) return false;
            return MarvelChampionsPC.Engine.Cards.CardLookup.IsRemovableAttachment(c.Def.Code);
        }

        public bool IsAnyPlayerRemovableAttachment(Card c)
        {
            if (G != null) return G.IsAnyPlayerRemovableAttachment(c);
            if (c == null || c.Def == null) return false;
            string code = c.Def.Code;
            if (code != "16123" && code != "16125" && code != "40092") return false;
            return IsRemovableAttachment(c);
        }

        public string AttachmentRequirement(Card c)
        {
            if (G != null) return G.AttachmentRequirement(c);
            if (c != null && c.Def != null)
            {
                string t = MarvelChampionsPC.Engine.Cards.CardLookup.ReleaseRequirementTextOf(c.Def.Code);
                if (t != null) return t;
            }
            return "에너지·정신·육체 자원 각 1개";
        }

        public bool HasTrait(Card c, string trait)
        {
            if (G != null) return G.HasTrait(c, trait);
            if (c == null || c.Def == null) return false;
            if (Game.TraitList(c.Def.Traits).Any(t => string.Equals(t, trait, StringComparison.OrdinalIgnoreCase))) return true;
            string ko = Game.TraitNameKo(trait);
            GuestCardInfo info = InfoOf(c.Uid);
            return !string.IsNullOrEmpty(ko) && info != null && (info.Traits ?? "").Contains(ko);
        }

        public bool GmwCollectionActionAvailable { get { return G != null && G.GmwCollectionActionAvailable; } }
        public bool GmwCollectionAction(Card c) { return G != null && G.GmwCollectionAction(c); }

        // 로컬 전용 상태 표시(멀티 스냅샷에는 없는 영웅별 부가 수치) — 멀티에서는 숨김
        public bool IsWarMachine { get { return G != null && G.IsWarMachine; } }
        public int WmAmmo { get { return G != null ? G.WmAmmo : 0; } }
        public bool IsVision { get { return G != null && G.IsVision; } }
        public bool VisionDense { get { return G != null && G.VisionDense; } }
        public bool IsShadowcat { get { return G != null && G.IsShadowcat; } }
        public bool W6Phased { get { return G != null && G.W6Phased; } }
        public bool IsPhoenix { get { return G != null && G.IsPhoenix; } }
        public Card W63ForceFront { get { return G != null ? G.W63ForceFront : null; } }
        public bool W63Unleashed { get { return G != null && G.W63Unleashed; } }
        public bool IsColossus { get { return G != null && G.IsColossus; } }
        public bool IsIronheart { get { return G != null && G.IsIronheart; } }
        public int W5FProgress { get { return G != null ? G.W5FProgress : 0; } }
        public bool IsSpiderHam { get { return G != null && G.IsSpiderHam; } }
        public int W5FToon { get { return G != null ? G.W5FToon : 0; } }
        public bool IsStorm { get { return G != null && G.IsStorm; } }
        public bool IsThreeForm { get { return G != null && G.IsThreeForm; } }
        public bool IsAngelThreeForm { get { return G != null && G.IsAngelThreeForm; } }
        public HeroSize Size { get { return G != null ? G.Size : HeroSize.Normal; } }
    }
}
