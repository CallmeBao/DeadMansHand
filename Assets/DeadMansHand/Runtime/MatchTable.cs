using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace DeadMansHand.Full
{
    public sealed class MatchTable : MonoBehaviour
    {
        RectTransform canvas, backdrop, page, modal;
        Font font;
        MatchAudio sound;
        CoinScale scale;
        Match match;
        readonly System.Random rng = new System.Random();
        int sequence, aiSequence, selected = -1, lastRecord, tutorial;
        float remaining, transition;
        bool paused, reduced, smoke;
        float volume;
        string screen;
        Text choiceHint, ownDanger, enemyDanger;
        readonly List<Image> ownDebt = new List<Image>(), enemyDebt = new List<Image>();
        bool endingStarted, endingComplete;
        int presentationEpoch;
        Font titleFont;
        Image ownPortrait, enemyPortrait;
        int previousCoinTotal;
        Text heading, phaseLabel, timer, ownCoin, enemyCoin, reserve, status, result, historyLabel, lockLabel;
        Button lockButton;
        readonly List<CardWidget> cards = new List<CardWidget>(), backs = new List<CardWidget>();
        CardWidget revealA, revealB;
        OnlineClient online;
        string serverUrl = OnlineUrl.DefaultServerUrl, deviceUid = "", nickname = "", preferredSide = "random";
        string ownNick = "BẠN", enemyNick = "ĐỐI THỦ";
        OnlinePlayerInfo[] onlinePlayers = new OnlinePlayerInfo[0];
        bool isOnlineMatch, onlineLockPending;
        int onlineSeat;
        MatchStateMessage onlineState;
        string pendingChallengeId = "", lobbyNotice = "";
        float challengeRemaining;
        int refreshNoticeEpoch;
        InputField nicknameInput;
        Text onlineStatusLabel, lobbyCountLabel, lobbySubCountLabel, lobbyNoticeLabel, challengeTimerLabel, lobbyRefreshText;
        Button registerButton, sideRandomBtn, sideKingBtn, sideSlaveBtn, lobbyRefreshBtn;
        RefreshSpinner lobbyRefreshSpinner;
        RectTransform lobbyListContent;
        static readonly Color Ink = C("17130F"), Panel = C("211B14"), Gold = C("C7A15D"), Cream = C("F0DFBB"), Teal = C("245C58"), Muted = C("C1AE8C");
        const string Help = "King thắng Citizen → Citizen thành Slave.\nCitizen thắng Slave → Slave bị loại.\nSlave thắng King → Slave thành King mới.\n\nHai Citizen: cả hai bị loại; người giữ King nhận 1 coin. Hai Slave: hòa và trở lại tay.\n\nBên thua lượt nhận 1 coin. Đủ 5 coin → thua trận. Hết Citizen trên tay và trong kho → người giữ King thua. Kho cạn và tay hết bài → thua.\n\nCó 30 giây để chọn và khóa. Hết giờ: dùng lá đã chọn; chưa chọn: lấy ngẫu nhiên. Kho 12 Citizen bù tay lên tối đa 3 lá.";
        void Start()
        {
            Time.timeScale = 1;
            Time.fixedDeltaTime = 1f / 60;
            Application.targetFrameRate = 60;
            #if UNITY_ANDROID || UNITY_IOS
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            #endif
            if (Camera.main != null)
                Camera.main.backgroundColor = new Color(.03f, .02f, .01f, 1f);
            reduced = PlayerPrefs.GetInt("dmh.reduced", 0) == 1;
            volume = PlayerPrefs.GetFloat("dmh.volume", .55f);
            deviceUid = OnlineIdentity.GetOrCreateUid();
            serverUrl = OnlineUrl.ResolveEndpoint();
            smoke = Array.IndexOf(Environment.GetCommandLineArgs(), "-fullSmoke") >= 0;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            titleFont = Font.CreateDynamicFontFromOSFont(new[]{"Georgia", "Times New Roman", "Arial"}, 40);
            if (titleFont == null) titleFont = font;
            var go = new GameObject("Dead Man's Hand UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform);
            canvas = go.GetComponent<RectTransform>();
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1600, 900);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (EventSystem.current == null)
                new GameObject("Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            sound = gameObject.AddComponent<MatchAudio>();
            sound.SetVolume(volume);
            sound.StartAmbient();
            online = gameObject.AddComponent<OnlineClient>();
            WireOnline();
            Menu();
            if (smoke)
                StartCoroutine(GuardSmoke());
        }

        void Page(string name)
        {
            Close();
            if (backdrop != null)
            {
                backdrop.gameObject.SetActive(false);
                Destroy(backdrop.gameObject);
            }
            if (page != null)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }

            if (scale != null)
                Destroy(scale);
            scale = null;
            presentationEpoch++;
            endingStarted = endingComplete = false;
            ownDebt.Clear(); enemyDebt.Clear();
            cards.Clear();
            backs.Clear();
            nicknameInput = null;
            onlineStatusLabel = lobbyCountLabel = lobbySubCountLabel = lobbyNoticeLabel = challengeTimerLabel = lobbyRefreshText = null;
            registerButton = sideRandomBtn = sideKingBtn = sideSlaveBtn = lobbyRefreshBtn = null;
            lobbyRefreshSpinner = null;
            lobbyListContent = null;
            screen = name;
            backdrop = StretchOverlay(canvas, name + " Backdrop", new Color(.03f, .02f, .01f, 1f));
            if (name != "game")
            {
                var bg = StretchOverlay(backdrop, "Room", Color.white);
                var bgImg = bg.GetComponent<Image>();
                bgImg.sprite = ProceduralArt.SpriteFor("room");
                bgImg.preserveAspect = false;
                var fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = 16f / 9f;
                StretchOverlay(backdrop, "Shade", new Color(.03f, .02f, .01f, .6f));
            }
            page = Rect(canvas, name, 0, 0, 1600, 900);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(.5f, .5f);
            page.anchoredPosition = Vector2.zero;
        }

        RectTransform StretchOverlay(Transform parent, string name, Color color)
        {
            var r = Rect(parent, name, 0, 0, 0, 0);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(.5f, .5f);
            r.offsetMin = r.offsetMax = Vector2.zero;
            var im = r.gameObject.AddComponent<Image>();
            im.color = color;
            im.raycastTarget = false;
            return r;
        }

        void Menu()
        {
            Reset(); Page("menu");
            online?.Disconnect(silent: true);
            Box(page, 60, 70, 605, 745, new Color(Ink.r, Ink.g, Ink.b, .97f));
            Label(page,"MỘT MÓN NỢ. MỘT CƠ HỘI SỐNG.",85,96,555,32,20,Gold,TextAnchor.MiddleCenter);
            if (ApprovedArt.Find("logo") != null)
                Art(page, "logo", 80, 134, 565, 198);
            else
            {
                var title=Label(page,"DEAD MAN’S\nHAND",98,146,530,170,72,Cream); title.font=titleFont;
            }
            Label(page,"Đọc đối thủ. Đừng để cán cân gọi tên bạn.",85,342,555,50,23,Muted,TextAnchor.MiddleCenter);
            Btn(page,"CHƠI ĐƠN",105,415,510,54,Teal,Side);
            Btn(page,"CHƠI ONLINE",105,480,510,54,Gold,EnterOnline);
            Btn(page,"HƯỚNG DẪN",105,545,510,52,Panel,()=>{tutorial=0;Tutorial();});
            Btn(page,"CÀI ĐẶT",105,608,248,52,Panel,Settings);
            Btn(page,"CREDITS",367,608,248,52,Panel,Credits);
            Btn(page,"THOÁT",105,671,510,52,Panel,()=>Application.Quit());
            Label(page,"LUẬT 2.0  •  12 CITIZEN  •  5 COIN NỢ",105,745,510,35,21,Gold,TextAnchor.MiddleCenter);
            var a=CardUI(page,755,255,205,339,null); a.Set(Kind.King); a.root.localRotation=Quaternion.Euler(0,0,9);
            var b=CardUI(page,970,220,205,339,null); b.Set(Kind.Citizen);
            var c=CardUI(page,1185,255,205,339,null); c.Set(Kind.Slave); c.root.localRotation=Quaternion.Euler(0,0,-9);
            Label(page,"KING  >  CITIZEN  >  SLAVE  >  KING",735,675,730,55,27,Gold,TextAnchor.MiddleCenter);
            Label(page,"Một lá bài có thể đổi ngôi.",760,735,680,45,26,Cream,TextAnchor.MiddleCenter);
        }

        void Side()
        {
            Page("side");
            Title("CHỌN PHE KHỞI ĐẦU", "Mỗi bên nhận 3 lá. Phe đối thủ được phân bổ đối xứng.");
            SideCard(260, true);
            SideCard(880, false);
            Back();
        }

        void SideCard(float x, bool king)
        {
            Box(page,x,222,460,540,Panel);
            var card=CardUI(page,x+151,248,158,262,null); card.Set(king?Kind.King:Kind.Slave);
            Label(page,king?"PHE KING":"PHE SLAVE",x+20,527,420,48,32,Gold,TextAnchor.MiddleCenter);
            Label(page,king?"1 King + 2 Citizen\nQuyền lực cũng là một món nợ.":"1 Slave + 2 Citizen\nMột lá bài có thể đổi ngôi.",x+20,584,420,78,25,Cream,TextAnchor.MiddleCenter);
            Btn(page,"CHỌN PHE",x+65,683,330,56,Teal,()=>Solo(king));
        }

        void Solo(bool king)
        {
            isOnlineMatch = false;
            onlineState = null;
            onlineLockPending = false;
            ownNick = "BẠN";
            enemyNick = "ĐỐI THỦ";
            paused = false;
            match = new Match(king, rng.Next());
            sequence = aiSequence = 0;
            selected = -1;
            lastRecord = 0;
            previousCoinTotal = 0;
            remaining = 30;
            transition = smoke ? .08f : 1.6f;
            Game();
            phaseLabel.text = "CHIA BÀI";
            sound.Play("deal");
            Refresh();
        }

        void Begin()
        {
            selected = -1;
            remaining = 30;
            int ai = MatchAI.Choose(match.hands[1], match.history, match.coins[1], match.coins[0], match.KingSeat, 1, rng);
            match.Lock(1, ai, ++aiSequence);
            Refresh();
        }

        void Game()
        {
            Page("game");
            // The room is fitted between the rails; the two chairs stay visible.
            Art(page,"room",260,110,1080,608);
            Box(page,0,0,1600,93,Ink);
            var title=Label(page,"DEAD MAN’S HAND",30,23,370,40,29,Cream); title.font=titleFont;
            phaseLabel=Label(page,"CHIA BÀI",410,18,760,43,27,Gold,TextAnchor.MiddleCenter);
            heading=Label(page,"",480,61,620,24,17,Muted,TextAnchor.MiddleCenter);
            Btn(page,"LUẬT",1240,22,120,48,Panel,ShowHelp);
            Btn(page,"MENU",1375,22,190,48,Panel,Pause);
            Box(page,30,126,245,276,Ink);
            ownCoin=Label(page,"",45,140,215,70,25,Cream,TextAnchor.MiddleCenter);
            for(int i=0;i<5;i++) ownDebt.Add(Art(page,"coin",53+i*41,225,31,31));
            ownDanger=Label(page,"Đủ 5 coin nợ: thua trận",48,265,210,87,22,Muted,TextAnchor.MiddleCenter);
            Box(page,1325,126,245,405,Ink);
            enemyCoin=Label(page,"",1338,140,219,70,25,Cream,TextAnchor.MiddleCenter);
            for(int i=0;i<5;i++) enemyDebt.Add(Art(page,"coin",1348+i*41,225,31,31));
            enemyDanger=Label(page,"",1340,260,215,65,22,Muted,TextAnchor.MiddleCenter);
            reserve=Label(page,"",1340,340,215,65,24,Gold,TextAnchor.MiddleCenter);
            timer=Label(page,"30",1340,431,215,65,43,Cream,TextAnchor.MiddleCenter);
            for(int i=0;i<3;i++) backs.Add(CardUI(page,672+i*88,112,72,119,null));
            status=Label(page,"",540,239,520,48,22,Cream,TextAnchor.MiddleCenter);
            Frame(Box(page,489,310,115,190,new Color(.04f,.03f,.02f,.45f)));
            Frame(Box(page,996,310,115,190,new Color(.04f,.03f,.02f,.45f)));
            revealA=CardUI(page,489,310,115,190,null);
            revealB=CardUI(page,996,310,115,190,null);
            Label(page,"BẠN",489,508,115,27,19,Muted,TextAnchor.MiddleCenter);
            Label(page,"ĐỐI THỦ",996,508,115,27,19,Muted,TextAnchor.MiddleCenter);
            var sr=Rect(page,"In-match debt scale",640,322,320,150);
            sr.localScale=Vector3.one*1.1f;
            scale=gameObject.AddComponent<CoinScale>(); scale.Initialize(sr);
            Label(page,"BẠN",650,463,100,27,18,Gold,TextAnchor.MiddleCenter);
            Label(page,"ĐỐI THỦ",856,463,110,27,18,Gold,TextAnchor.MiddleCenter);
            // The room already contains the silhouettes. These anchors locate shock effects.
            ownPortrait=Box(page,315,320,140,240,Color.clear).GetComponent<Image>();
            enemyPortrait=Box(page,1145,320,140,240,Color.clear).GetComponent<Image>();
            for(int i=0;i<3;i++){int slot=i;cards.Add(CardUI(page,535+i*182,542,166,275,()=>Choose(slot)));}
            choiceHint=Label(page,"",460,817,680,30,20,Cream,TextAnchor.MiddleCenter);
            lockButton=Btn(page,"CHỌN MỘT LÁ",620,852,360,43,Teal,Lock); lockLabel=lockButton.GetComponentInChildren<Text>();
            Box(page,1325,550,245,291,Ink);
            Label(page,"LƯỢT VỪA LẬT",1340,567,215,32,22,Gold,TextAnchor.MiddleCenter);
            result=Label(page,"",1345,609,205,110,21,Cream,TextAnchor.MiddleCenter);
            historyLabel=Label(page,"",1345,727,205,45,18,Muted,TextAnchor.MiddleCenter);
            Btn(page,"LỊCH SỬ",1345,783,205,42,Panel,History);
            Label(page,"1 / 2 / 3: chọn\nEnter: khóa\nEsc: menu",40,735,220,85,21,Muted);
            Label(page,"Coin là món nợ,\nkhông phải điểm thưởng.",42,453,208,76,21,Cream);
        }

        PlayingCard[] Hand()
        {
            if (isOnlineMatch)
            {
                if (onlineState == null || onlineState.ownHand == null)
                    return new PlayingCard[0];
                var list = new PlayingCard[onlineState.ownHand.Length];
                for (int i = 0; i < onlineState.ownHand.Length; i++)
                    list[i] = onlineState.ownHand[i].ToPlayingCard();
                return list;
            }
            return match?.hands[0].ToArray() ?? new PlayingCard[0];
        }

        bool Locked()
        {
            if (isOnlineMatch)
                return onlineLockPending || (onlineState != null && onlineState.ownLocked);
            return match?.locked[0] ?? false;
        }

        bool Done()
        {
            if (isOnlineMatch)
                return onlineState != null && onlineState.finished;
            return match?.Finished ?? false;
        }

        void Choose(int slot)
        {
            if (paused || transition > 0 || screen != "game")
                return;
            var h = Hand();
            if (slot < 0 || slot >= h.Length || Locked() || Done())
                return;
            if (isOnlineMatch && (onlineState == null || onlineState.awaitingNextTurn))
                return;
            selected = h[slot].id;
            if (isOnlineMatch)
                online?.SelectCard(onlineState.matchId, onlineState.turn, selected, ++sequence);
            else
                match.Select(0, selected, ++sequence);
            cards[slot].spring.Kick(38);
            sound.Play("select");
            Refresh();
        }

        void Lock()
        {
            if (paused || transition > 0 || selected < 0 || Locked() || Done())
                return;
            if (isOnlineMatch && (onlineState == null || onlineState.awaitingNextTurn))
                return;
            if (isOnlineMatch)
            {
                onlineLockPending = true;
                online?.LockCard(onlineState.matchId, onlineState.turn, selected, ++sequence);
            }
            else
            {
                match.Lock(0, selected, ++sequence);
            }
            sound.Play("lock");
            Refresh();
        }

        void Refresh()
        {
            if (screen != "game") return;
            if (!isOnlineMatch && match == null) return;
            if (isOnlineMatch && onlineState == null) return;

            var h = Hand();
            int seat = isOnlineMatch ? onlineState.seat : 0;
            int own = isOnlineMatch ? onlineState.ownCoins : match.coins[0];
            int enemy = isOnlineMatch ? onlineState.enemyCoins : match.coins[1];
            int ec = isOnlineMatch ? onlineState.enemyHandCount : match.hands[1].Count;
            int t = isOnlineMatch ? onlineState.turn : match.turn;
            int stock = isOnlineMatch ? onlineState.reserve : match.reserve;
            TurnRecord[] records = isOnlineMatch
                ? (onlineState.history ?? new OnlineTurnRecordDto[0]).Select(r => r.ToTurnRecord()).ToArray()
                : match.history.ToArray();
            bool reveal = isOnlineMatch ? onlineState.awaitingNextTurn : match.AwaitingNextTurn;
            bool enemyReady = isOnlineMatch ? onlineState.enemyLocked : match.locked[1];
            string ownDisplay = isOnlineMatch ? ownNick : "BẠN";
            string enemyDisplay = isOnlineMatch ? enemyNick : "ĐỐI THỦ";
            bool can = !paused && !Done() && !reveal && transition <= 0 && !Locked() && modal == null;

            heading.text = (isOnlineMatch ? "CHƠI ONLINE (" + ownDisplay + " vs " + enemyDisplay + ")" : "CHƠI ĐƠN") + "  /  LƯỢT " + t;
            reserve.text = stock == 0 ? "KHO ĐÃ CẠN\nKhông còn rút bài" : "KHO CITIZEN\n" + stock + " / 12";
            ownCoin.text = ownDisplay + "\nNỢ " + own + " / 5";
            enemyCoin.text = enemyDisplay + "\nNỢ " + enemy + " / 5";
            ownDanger.text = own >= 5 ? "MÓN NỢ ĐẾN HẠN" : own == 4 ? "Thêm 1 coin nợ\nsẽ thua trận" : "Đủ 5 coin nợ:\nthua trận";
            enemyDanger.text = enemy >= 5 ? "MÓN NỢ ĐẾN HẠN" : enemy == 4 ? "Cách thất bại\n1 coin nợ" : "Đủ 5 coin nợ:\nthua trận";
            ownDanger.color = own >= 4 ? C("E1947F") : Muted;
            enemyDanger.color = enemy >= 4 ? C("E1947F") : Muted;
            for (int i = 0; i < 5; i++)
            {
                ownDebt[i].color = i < own ? Color.white : new Color(.25f, .22f, .18f, 1);
                enemyDebt[i].color = i < enemy ? Color.white : new Color(.25f, .22f, .18f, 1);
            }
            scale.SetCoins(own, enemy, reduced);
            for (int i = 0; i < 3; i++)
            {
                cards[i].root.gameObject.SetActive(i < h.Length);
                if (i < h.Length)
                {
                    cards[i].Set(h[i].kind);
                    cards[i].Select(h[i].id == selected && !reveal && !Done());
                    cards[i].button.interactable = can;
                    cards[i].spring.reducedMotion = reduced;
                    cards[i].art.color = reveal || Done() ? new Color(.72f, .72f, .72f) : Color.white;
                }
                backs[i].root.gameObject.SetActive(i < ec);
                backs[i].Set(null);
                backs[i].spring.reducedMotion = reduced;
            }
            phaseLabel.text = endingStarted && !endingComplete ? "MÓN NỢ ĐÃ ĐẾN HẠN" : paused ? "TẠM DỪNG" : Done() ? "TRẬN ĐẤU KẾT THÚC" : reveal ? "LẬT BÀI • PHÂN ĐỊNH" : transition > 0 ? "CHIA BÀI" : Locked() ? "ĐÃ KHÓA • CHỜ ĐỐI THỦ" : "CHỌN BÀI • LƯỢT " + t;
            lockButton.interactable = can && selected >= 0;
            lockLabel.text = Done() ? "TRẬN ĐÃ KẾT THÚC" : reveal ? "ĐANG PHÂN ĐỊNH" : Locked() ? "ĐÃ KHÓA" : selected < 0 ? "CHỌN MỘT LÁ" : "KHÓA BÀI";
            status.text = Done() ? "" : reveal ? "Hai lá đã công khai" : Locked() ? "Lá của bạn đã được giữ kín" : enemyReady ? "Đối thủ đã sẵn sàng" : "Đối thủ đang chọn";
            var chosen = h.FirstOrDefault(c => c.id == selected);
            choiceHint.text = Done() ? "" : reveal ? "Kết quả do luật quyết định; coin chỉ thể hiện món nợ." : Locked() ? "Không thể đổi bài sau khi khóa." : chosen == null ? "Chọn một lá. Có thể đổi ý trước khi khóa." : chosen.kind == Kind.King ? "KING thắng Citizen • Thua Slave" : chosen.kind == Kind.Citizen ? "CITIZEN thắng Slave • Thua King" : "SLAVE thắng King • Thua Citizen";
            revealA.root.gameObject.SetActive(reveal || Done());
            revealB.root.gameObject.SetActive(reveal || Done());
            if (records.Length > 0)
            {
                var r = records[records.Length - 1];
                revealA.Set(seat == 0 ? r.a : r.b);
                revealB.Set(seat == 0 ? r.b : r.a);
                result.text = FormatTurnText(r.text, seat, ownDisplay, enemyDisplay);
                historyLabel.text = "Lượt " + r.turn + " • " + (seat == 0 ? r.a : r.b) + " / " + (seat == 0 ? r.b : r.a);
                if (r.turn > lastRecord)
                {
                    lastRecord = r.turn;
                    sound.Play("reveal");
                    previousCoinTotal = own + enemy;
                    StartCoroutine(RevealMotion());
                    StartCoroutine(RevealCue(presentationEpoch, r));
                }
            }
            else
            {
                result.text = "Mỗi lựa chọn\nđều để lại dấu vết.";
                historyLabel.text = "Chưa có lượt công khai.";
            }
            if (Done() && !endingStarted)
            {
                endingStarted = true;
                StartCoroutine(EndSequence(presentationEpoch));
            }
            if (Done() && endingComplete && modal == null)
                Results();
        }

        string FormatTurnText(string raw, int seat, string ownName, string enemyName)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            if (!isOnlineMatch)
                return raw.Replace("Ghế " + (seat + 1), "Bạn").Replace("Ghế " + (2 - seat), "Đối thủ");
            return raw.Replace("Ghế " + (seat + 1), ownName).Replace("Ghế " + (2 - seat), enemyName);
        }

        IEnumerator RevealCue(int epoch, TurnRecord record)
        {
            yield return new WaitForSeconds(.35f);
            if(epoch!=presentationEpoch||screen!="game")yield break;
            sound.Play(record.a==Kind.Slave&&record.b==Kind.Slave?"lock":record.a==Kind.King||record.b==Kind.King?"transform":"remove");
            // Contact sound is fired by the physical coin hitting its pan.
        }

        IEnumerator EndSequence(int epoch)
        {
            bool instantForfeit = isOnlineMatch && onlineState != null && onlineState.forfeit;
            yield return new WaitForSecondsRealtime(smoke || instantForfeit ? .2f : 1.6f);
            if (epoch != presentationEpoch || screen != "game") yield break;
            Close(); paused = false; Time.timeScale = 1;
            int seat = isOnlineMatch && onlineState != null ? onlineState.seat : 0;
            int loser = isOnlineMatch && onlineState != null ? onlineState.loserSeat : match.Loser;
            int own = isOnlineMatch && onlineState != null ? onlineState.ownCoins : match.coins[0];
            int enemy = isOnlineMatch && onlineState != null ? onlineState.enemyCoins : match.coins[1];
            // The approved punishment is triggered by the five-debt condition only.
            if (own >= 5 && (loser == seat || loser < 0)) AddShock(true);
            if (enemy >= 5 && (loser == 1 - seat || loser < 0)) AddShock(false);
            if (own >= 5 || enemy >= 5) { phaseLabel.text = "MÓN NỢ ĐÃ ĐẾN HẠN"; sound.Play("shock"); yield return new WaitForSecondsRealtime(1.15f); }
            if (epoch != presentationEpoch || screen != "game") yield break;
            endingComplete = true; Refresh();
        }

        void AddShock(bool own)
        {
            var arc=Rect(page,own?"Your chair shock":"Opponent chair shock",own?310:1135,310,160,245).gameObject.AddComponent<ChairShock>();
            arc.raycastTarget=false;arc.reduced=reduced;
        }

        IEnumerator RevealMotion()
        {
            var a = revealA.root;
            var b = revealB.root;
            float time = 0;
            while (time < .28f && a != null && b != null)
            {
                time += Time.deltaTime;
                float x = reduced ? 1 : Mathf.Clamp01(time / .28f);
                a.localScale = b.localScale = new Vector3(Mathf.Max(.02f, x), 1, 1);
                yield return null;
            }

            if (a != null)
                a.localScale = Vector3.one;
            if (b != null)
                b.localScale = Vector3.one;
        }

        void Update()
        {
            var k = Keyboard.current;
            if (screen == "online_register" && modal == null && k != null && k.enterKey.wasPressedThisFrame)
            {
                if (registerButton == null || registerButton.interactable)
                    SubmitRegistration();
                return;
            }

            if (screen == "online_lobby" && !string.IsNullOrEmpty(pendingChallengeId) && challengeTimerLabel != null)
            {
                challengeRemaining = Mathf.Max(0, challengeRemaining - Time.unscaledDeltaTime);
                challengeTimerLabel.text = "Thời gian còn lại: " + Mathf.CeilToInt(challengeRemaining) + " s";
            }

            if (k != null && screen == "game" && modal == null)
            {
                if (k.digit1Key.wasPressedThisFrame)
                    Choose(0);
                if (k.digit2Key.wasPressedThisFrame)
                    Choose(1);
                if (k.digit3Key.wasPressedThisFrame)
                    Choose(2);
                if (k.enterKey.wasPressedThisFrame)
                    Lock();
            }

            if (k != null && k.escapeKey.wasPressedThisFrame && screen == "game")
                Pause();
            if (screen != "game")
                return;

            if (isOnlineMatch)
            {
                if (onlineState != null && !onlineState.finished && !onlineState.awaitingNextTurn)
                    remaining = Mathf.Max(0, remaining - Time.unscaledDeltaTime);

                if (Done() && endingComplete && modal == null)
                    Results();

                if (timer != null && onlineState != null)
                {
                    timer.fontSize = Done() || onlineState.awaitingNextTurn ? 28 : 43;
                    timer.text = Done() ? "KẾT THÚC" : onlineState.awaitingNextTurn ? "LẬT BÀI" : Mathf.CeilToInt(Mathf.Max(0, remaining)).ToString("00") + " s";
                }
                return;
            }

            if (match != null && !paused && !match.Finished)
            {
                if (transition > 0)
                {
                    transition -= Time.deltaTime;
                    if (transition <= 0)
                    {
                        if (match.AwaitingNextTurn)
                            match.NextTurn();
                        if (match.Finished)
                            Refresh();
                        else
                            Begin();
                    }
                }
                else
                {
                    remaining = Mathf.Max(0, remaining - Time.deltaTime);
                    if ((match.locked[0] && match.locked[1]) || remaining <= 0)
                    {
                        if (match.Resolve(remaining <= 0))
                        {
                            transition = smoke ? .04f : 2.4f;
                            selected = -1;
                            Refresh();
                        }
                    }
                }
            }

            if (Done() && endingComplete && modal == null)
                Results();
            if (timer != null)
            {
                timer.fontSize = Done() || paused || match.AwaitingNextTurn ? 28 : 43;
                timer.text = Done() ? "KẾT THÚC" : paused ? "DỪNG" : match.AwaitingNextTurn ? "LẬT BÀI" : Mathf.CeilToInt(Mathf.Max(0, remaining)).ToString("00") + " s";
            }
        }

        void Results()
        {
            int seat = isOnlineMatch && onlineState != null ? onlineState.seat : 0;
            int loser = isOnlineMatch && onlineState != null ? onlineState.loserSeat : match.Loser;
            string why = isOnlineMatch && onlineState != null ? onlineState.reason : match.Reason;
            int own = isOnlineMatch && onlineState != null ? onlineState.ownCoins : match.coins[0];
            int enemy = isOnlineMatch && onlineState != null ? onlineState.enemyCoins : match.coins[1];
            bool win = loser >= 0 && loser != seat;
            sound.Play(win ? "win" : "lose");
            Modal(win ? "BẠN ĐƯỢC TỰ DO" : loser < 0 ? "TRẬN ĐẤU HÒA" : "MÓN NỢ ĐÃ ĐẾN HẠN");
            Label(modal, why, 100, 170, 700, 118, 30, Cream, TextAnchor.MiddleCenter);
            Label(modal, (isOnlineMatch ? ownNick : "Nợ của bạn") + ": " + own + " / 5\n" + (isOnlineMatch ? enemyNick : "Nợ đối thủ") + ": " + enemy + " / 5", 150, 310, 600, 90, 28, Gold, TextAnchor.MiddleCenter);
            if (isOnlineMatch)
            {
                Btn(modal, "VỀ SẢNH CHỜ", 120, 463, 310, 64, Gold, () =>
                {
                    Close();
                    isOnlineMatch = false;
                    onlineState = null;
                    if (online != null && online.IsConnected)
                    {
                        online.ReturnLobby();
                        OnlineLobby();
                    }
                    else
                    {
                        EnterOnline();
                    }
                });
                Btn(modal, "VỀ MENU", 470, 463, 310, 64, Panel, Menu);
            }
            else
            {
                Btn(modal, "CHƠI LẠI", 120, 463, 310, 64, Gold, () =>
                {
                    Close();
                    Side();
                });
                Btn(modal, "VỀ MENU", 470, 463, 310, 64, Panel, Menu);
            }
        }

        void Pause()
        {
            if (screen != "game" || (endingStarted && !endingComplete))
                return;
            if (modal != null)
            {
                if (paused || modal.name == "Pause")
                {
                    Close();
                    paused = false;
                    Time.timeScale = 1;
                    Refresh();
                }

                return;
            }

            if (isOnlineMatch)
            {
                Modal("TRẬN ĐẤU ONLINE");
                modal.name = "Pause";
                Label(modal, "Đồng hồ lượt đấu vẫn tiếp tục chạy.", 80, 165, 740, 100, 28, Cream, TextAnchor.MiddleCenter);
                Btn(modal, "TIẾP TỤC", 200, 310, 500, 64, Gold, () => { Close(); Refresh(); });
                Btn(modal, "RỜI BÀN & VỀ SẢNH", 200, 395, 500, 60, Teal, () => Leave(toLobby: true));
                Btn(modal, "VỀ MENU", 200, 475, 500, 60, Panel, () => Leave(toLobby: false));
                return;
            }

            paused = true;
            Time.timeScale = paused ? 0 : 1;
            Modal("TẠM DỪNG");
            modal.name = "Pause";
            Label(modal, "Đồng hồ, AI và hiệu ứng đã dừng.", 80, 170, 740, 120, 29, Cream, TextAnchor.MiddleCenter);
            Btn(modal, "TIẾP TỤC", 200, 340, 500, 66, Gold, () =>
            {
                Close();
                paused = false;
                Time.timeScale = 1;
                Refresh();
            }

            );
            Btn(modal, "VỀ MENU", 200, 430, 500, 60, Panel, () => Leave(toLobby: false));
        }

        void ShowHelp()
        {
            Modal("LUẬT BÀN CHƠI");
            ScrollText(modal, Help, 60, 122, 780, 418);
            Btn(modal, "ĐÃ HIỂU", 300, 560, 300, 52, Gold, () => { Close(); Refresh(); });
        }

        void History()
        {
            Modal("LỊCH SỬ CÔNG KHAI");
            int seat = isOnlineMatch && onlineState != null ? onlineState.seat : 0;
            TurnRecord[] r = isOnlineMatch && onlineState != null
                ? (onlineState.history ?? new OnlineTurnRecordDto[0]).Select(v => v.ToTurnRecord()).ToArray()
                : match.history.ToArray();
            string ownDisplay = isOnlineMatch ? ownNick : "Bạn";
            string enemyDisplay = isOnlineMatch ? enemyNick : "Đối thủ";
            string body = r.Length == 0
                ? "Chưa có lượt công khai."
                : string.Join("\n\n", r.Select(v => "Lượt " + v.turn + " • " + (seat == 0 ? v.a : v.b) + " / " + (seat == 0 ? v.b : v.a) + "\n" + FormatTurnText(v.text, seat, ownDisplay, enemyDisplay)));
            ScrollText(modal, body, 60, 125, 780, 390);
            Btn(modal, "ĐÓNG", 300, 550, 300, 55, Gold, () => { Close(); Refresh(); });
        }

        void Leave(bool toLobby = false)
        {
            Modal("RỜI BÀN CHƠI?");
            Label(modal, isOnlineMatch
                ? "Rời trận giữa chừng sẽ bị tính thua cuộc.\nBạn chắc chắn muốn rời bàn?"
                : "Trận hiện tại sẽ bị hủy.\nKhông ghi nhận thắng hoặc thua.",
                100, 180, 700, 120, 30, Cream, TextAnchor.MiddleCenter);
            Btn(modal, "Ở LẠI", 120, 410, 310, 64, Gold, () =>
            {
                Close();
                paused = false;
                Time.timeScale = 1;
            });
            Btn(modal, "RỜI TRẬN", 470, 410, 310, 64, Panel, () =>
            {
                if (isOnlineMatch)
                {
                    if (onlineState != null && !onlineState.finished)
                        online?.LeaveMatch(onlineState.matchId);
                    isOnlineMatch = false;
                    onlineState = null;
                    Close();
                    if (toLobby && online != null && online.IsRegistered)
                    {
                        online.ReturnLobby();
                        OnlineLobby();
                    }
                    else
                        Menu();
                }
                else
                {
                    Menu();
                }
            });
        }













        void Settings()
        {
            Page("settings");
            Title("CÀI ĐẶT", "Thiết lập được lưu trên máy này.");
            Box(page, 300, 230, 1000, 470, Panel);
            Label(page, "ÂM LƯỢNG", 360, 275, 600, 45, 29, Gold);
            Slider(page, volume, 0, 1, 360, 340, 880, v =>
            {
                volume = v;
                sound.SetVolume(v);
                PlayerPrefs.SetFloat("dmh.volume", v);
            }

            );
            Btn(page, "GIẢM CHUYỂN ĐỘNG: " + (reduced ? "BẬT" : "TẮT"), 360, 440, 880, 70, Teal, () =>
            {
                reduced = !reduced;
                PlayerPrefs.SetInt("dmh.reduced", reduced ? 1 : 0);
                PlayerPrefs.Save();
                Settings();
            }

            );
            Label(page, "Giảm rung và dao động; vẫn giữ đầy đủ thông tin bài, coin và kết quả.\nHiệu ứng không dùng chớp sáng toàn màn hình.", 360, 550, 880, 100, 26, Cream);
            Back();
        }

        void Tutorial()
        {
            Page("tutorial");
            Title("HƯỚNG DẪN  " + (tutorial + 1) + " / 3", "Khu hướng dẫn độc lập, không ảnh hưởng đến trận thật.");
            Box(page, 160, 210, 1280, 535, Panel);
            string[] titles = {"CHỌN PHE, GIỮ BÀI KÍN", "BA LÁ BÀI, MỘT VÒNG KHẮC CHẾ", "CÁN CÂN KHÔNG CHỜ ĐỢI"};
            string[] texts = {"Phe King: 1 King + 2 Citizen.\nPhe Slave: 1 Slave + 2 Citizen.\n\nMỗi lượt chọn một lá rồi KHÓA. Bạn có 30 giây; có thể đổi ý trước khi khóa. Hai lá chỉ lật khi cả hai sẵn sàng hoặc hết giờ.", "King thắng Citizen → Citizen hóa Slave.\nCitizen thắng Slave → loại Slave.\nSlave thắng King → đổi ngôi; loại King cũ.\n\nBài thắng trở lại tay. Hai Citizen bị loại; người giữ King nhận 1 coin. Hai Slave hòa và trở lại tay.", "Thua lượt: nhận 1 coin. Đủ 5 coin: thua trận.\nHết Citizen trong kho và trên tay: người giữ King thua.\nKho cạn, tay hết bài: thua trận.\n\nTrước lượt mới, kho 12 Citizen bù tay lên tối đa 3 lá. Các điều kiện kết thúc được xét theo thứ tự trên."};
            Label(page, titles[tutorial], 215, 252, 1170, 60, 36, Gold);
            for(int i=0;i<3;i++){var c=CardUI(page,215+i*155,350,130,215,null);c.Set((Kind)i);}
            Label(page, texts[tutorial], 720, 350, 660, 300, 24, Cream);
            Btn(page, tutorial < 2 ? "TIẾP THEO" : "BẮT ĐẦU CHƠI", 1000, 660, 360, 60, Gold, () =>
            {
                if (tutorial < 2)
                {
                    tutorial++;
                    Tutorial();
                }
                else
                    Side();
            }

            );
            Back();
        }



        void Credits()
        {
            Modal("DEAD MAN’S HAND");
            if (ApprovedArt.Find("logo") != null)
            {
                Art(modal, "logo", 240, 104, 420, 132);
                Label(modal,"Lê Gia Bảo • Hoàng Thế Huy • Nguyễn Văn Hiệp\n\nBộ luật King–Citizen–Slave • GDD 2.0\n\nGiữ nguyên tranh bài từ thiết kế đã cung cấp.\nCoin, cán cân và điện giật chỉ thể hiện kết quả trận.\n\nUnity 6000.6 • Bản thiết kế được duyệt",70,246,760,286,25,Cream,TextAnchor.MiddleCenter);
            }
            else
            {
                Label(modal,"Lê Gia Bảo • Hoàng Thế Huy • Nguyễn Văn Hiệp\n\nBộ luật King–Citizen–Slave • GDD 2.0\n\nGiữ nguyên tranh bài từ thiết kế đã cung cấp.\nCoin, cán cân và điện giật chỉ thể hiện kết quả trận.\n\nUnity 6000.6 • Bản thiết kế được duyệt",70,150,760,330,27,Cream,TextAnchor.MiddleCenter);
            }
            Btn(modal,"ĐÓNG",300,550,300,55,Teal,Close);
        }

        void Reset()
        {
            if (!smoke)
                StopAllCoroutines();
            match = null;
            isOnlineMatch = false;
            onlineState = null;
            onlineLockPending = false;
            pendingChallengeId = "";
            lobbyNotice = "";
            paused = false;
            Time.timeScale = 1;
            selected = -1;
            transition = 0;
        }

        void OnDestroy()
        {
            Time.timeScale = 1;
            online?.Disconnect(silent: true);
        }

        void Close()
        {
            if (modal != null)
            {
                var shade = modal.parent.gameObject;
                shade.SetActive(false);
                Destroy(shade);
                modal = null;
            }
        }

        void Modal(string title)
        {
            Close();
            var shade = StretchOverlay(canvas, "Modal Shade", new Color(0, 0, 0, .76f));
            shade.GetComponent<Image>().raycastTarget = true;
            modal = Rect(shade, "Modal", 0, 0, 900, 650);
            modal.anchorMin = modal.anchorMax = modal.pivot = new Vector2(.5f, .5f);
            modal.anchoredPosition = Vector2.zero;
            Box(modal, 0, 0, 900, 650, Ink);
            var caption=Label(modal, title, 40, 35, 820, 65, 35, Gold, TextAnchor.MiddleCenter); caption.font=titleFont;
        }

        void WideModal(string title)
        {
            Close();
            var shade = StretchOverlay(canvas, "Modal Shade", new Color(0, 0, 0, .78f));
            shade.GetComponent<Image>().raycastTarget = true;
            modal = Rect(shade, "Modal", 0, 0, 1140, 720);
            modal.anchorMin = modal.anchorMax = modal.pivot = new Vector2(.5f, .5f);
            modal.anchoredPosition = Vector2.zero;
            Box(modal, 0, 0, 1140, 720, Ink);
            var caption = Label(modal, title, 40, 26, 1060, 56, 34, Gold, TextAnchor.MiddleCenter);
            caption.font = titleFont;
        }

        void Title(string a, string b)
        {
            var caption=Label(page, a, 90, 55, 1420, 80, 48, Cream); caption.font=titleFont;
            Label(page, b, 95, 140, 1410, 48, 26, Muted);
        }

        void Back()
        {
            Btn(page, "← MENU", 65, 820, 250, 54, Panel, () =>
            {
                PlayerPrefs.Save();
                Menu();
            }

            );
        }

        static Color C(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString("#" + hex, out c);
            return c;
        }

        RectTransform Rect(Transform p, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(p, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        RectTransform Box(Transform p, float x, float y, float w, float h, Color c)
        {
            var r = Rect(p, "Panel", x, y, w, h);
            var im = r.gameObject.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
            if(w>=200 && h>=40 && c.a>.8f) Frame(r);
            return r;
        }

        Image Art(Transform p, string key, float x, float y, float w, float h)
        {
            var r=Rect(p,key,x,y,w,h);var im=r.gameObject.AddComponent<Image>();
            im.sprite=ProceduralArt.SpriteFor(key);im.preserveAspect=true;im.raycastTarget=false;return im;
        }

        void Frame(RectTransform parent)
        {
            var im = parent.GetComponent<Image>();
            if (im != null && im.sprite == null && im.color.a > 0f && !(parent.sizeDelta.x >= 1600f && parent.sizeDelta.y >= 900f))
            {
                im.sprite = ApprovedArt.BeveledFill();
                im.type = Image.Type.Sliced;
            }
            var go=new GameObject("Brass frame",typeof(RectTransform),typeof(BrassFrame));
            var r=go.GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            go.GetComponent<BrassFrame>().raycastTarget=false;
        }

        Text Label(Transform p, string text, float x, float y, float w, float h, int size, Color color, TextAnchor align = TextAnchor.UpperLeft)
        {
            var r = Rect(p, "Text", x, y, w, h);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font;
            t.supportRichText = false;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        Button Btn(Transform p, string title, float x, float y, float w, float h, Color color, UnityEngine.Events.UnityAction action)
        {
            var r = Box(p, x, y, w, h, color);
            if(w<200) Frame(r);
            var im = r.GetComponent<Image>();
            im.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = im;
            var c = b.colors;
            c.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            c.pressedColor = new Color(.7f, .7f, .7f);
            c.disabledColor = new Color(.45f, .45f, .45f, .7f);
            b.colors = c;
            b.onClick.AddListener(() =>
            {
                sound?.Play("select");
                action();
            }

            );
            Label(r, title, 8, 0, w - 16, h, 23, color == Gold || color == Cream ? Ink : Cream, TextAnchor.MiddleCenter);
            return b;
        }

        Button FlatChoiceBtn(Transform p, string title, float x, float y, float w, float h, UnityEngine.Events.UnityAction action)
        {
            var r = Rect(p, "Choice", x, y, w, h);
            var im = r.gameObject.AddComponent<Image>();
            im.color = Ink;
            im.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = im;
            var c = b.colors;
            c.highlightedColor = new Color(1.12f, 1.12f, 1.12f);
            c.pressedColor = new Color(.78f, .78f, .78f);
            b.colors = c;
            b.onClick.AddListener(() =>
            {
                sound?.Play("select");
                action();
            });
            Label(r, title, 4, 0, w - 8, h, 18, Cream, TextAnchor.MiddleCenter);
            return b;
        }

        InputField Field(Transform p, string initial, float x, float y, float w, float h, string placeholder = "", int limit = 256)
        {
            var r = Box(p, x, y, w, h, C("0B171B"));
            r.GetComponent<Image>().raycastTarget = true;
            var f = r.gameObject.AddComponent<InputField>();
            var t = Label(r, initial, 14, 7, w - 28, h - 14, 24, Cream, TextAnchor.MiddleLeft);
            t.supportRichText = false;
            f.textComponent = t;
            if (!string.IsNullOrEmpty(placeholder))
            {
                var ph = Label(r, placeholder, 14, 7, w - 28, h - 14, 22, new Color(Muted.r, Muted.g, Muted.b, .65f), TextAnchor.MiddleLeft);
                f.placeholder = ph;
            }
            f.caretColor = Gold;
            f.selectionColor = new Color(Gold.r, Gold.g, Gold.b, .35f);
            f.text = initial;
            f.characterLimit = limit;
            return f;
        }

        void WireOnline()
        {
            if (online == null) return;

            online.OnConnected += () =>
            {
                if (screen == "online_connecting" && onlineStatusLabel != null)
                {
                    onlineStatusLabel.color = Gold;
                    onlineStatusLabel.text = "Đang xác thực thiết bị...";
                }
            };

            online.OnNeedNickname += _ =>
            {
                OnlineRegister();
            };

            online.OnWelcome += msg =>
            {
                nickname = msg.nickname;
                onlinePlayers = msg.players ?? new OnlinePlayerInfo[0];
                pendingChallengeId = "";
                lobbyNotice = "";
                OnlineLobby();
            };

            online.OnPlayersUpdated += players =>
            {
                onlinePlayers = players ?? new OnlinePlayerInfo[0];
                if (screen == "online_lobby")
                    RebuildPlayerList();
            };

            online.OnLeaderboard += msg =>
            {
                if (screen == "online_lobby" && string.IsNullOrEmpty(pendingChallengeId))
                    ShowLeaderboardModal(msg);
            };

            online.OnChallengeSent += msg =>
            {
                pendingChallengeId = msg.challengeId;
                challengeRemaining = msg.timeoutSeconds;
                if (screen == "online_lobby")
                {
                    ShowOutgoingChallengeModal(msg);
                    RebuildPlayerList();
                }
            };

            online.OnChallengeReceived += msg =>
            {
                pendingChallengeId = msg.challengeId;
                challengeRemaining = msg.timeoutSeconds;
                if (screen == "online_lobby")
                {
                    sound?.Play("reveal");
                    ShowIncomingChallengeModal(msg);
                    RebuildPlayerList();
                }
            };

            online.OnChallengeDeclined += msg =>
            {
                bool wasPending = msg.challengeId == pendingChallengeId;
                pendingChallengeId = "";
                if (wasPending) Close();
                lobbyNotice = string.IsNullOrEmpty(msg.byNickname)
                    ? "Lời mời thách đấu đã bị từ chối."
                    : msg.byNickname + " đã từ chối lời mời thách đấu.";
                if (screen == "online_lobby")
                {
                    if (lobbyNoticeLabel != null) lobbyNoticeLabel.text = lobbyNotice;
                    RebuildPlayerList();
                }
            };

            online.OnChallengeCancelled += msg =>
            {
                bool wasPending = msg.challengeId == pendingChallengeId;
                pendingChallengeId = "";
                if (wasPending) Close();
                lobbyNotice = string.IsNullOrEmpty(msg.reason) ? "Lời mời thách đấu đã bị hủy." : msg.reason;
                if (screen == "online_lobby")
                {
                    if (lobbyNoticeLabel != null) lobbyNoticeLabel.text = lobbyNotice;
                    RebuildPlayerList();
                }
            };

            online.OnChallengeExpired += msg =>
            {
                bool wasPending = msg.challengeId == pendingChallengeId;
                pendingChallengeId = "";
                if (wasPending) Close();
                lobbyNotice = "Lời mời thách đấu đã hết hạn.";
                if (screen == "online_lobby")
                {
                    if (lobbyNoticeLabel != null) lobbyNoticeLabel.text = lobbyNotice;
                    RebuildPlayerList();
                }
            };

            online.OnMatchStart += msg =>
            {
                Close();
                pendingChallengeId = "";
                lobbyNotice = "";
                isOnlineMatch = true;
                onlineSeat = msg.seat;
                ownNick = string.IsNullOrEmpty(msg.ownNickname) ? nickname : msg.ownNickname;
                enemyNick = string.IsNullOrEmpty(msg.enemyNickname) ? "ĐỐI THỦ" : msg.enemyNickname;
                onlineState = null;
                onlineLockPending = false;
                match = null;
                paused = false;
                Time.timeScale = 1;
                sequence = 0;
                selected = -1;
                lastRecord = 0;
                previousCoinTotal = 0;
                remaining = 30f;
                transition = 0f;
                Game();
                phaseLabel.text = "CHIA BÀI";
                sound?.Play("deal");
            };

            online.OnMatchState += state =>
            {
                if (!isOnlineMatch) return;
                bool newTurn = onlineState == null || state.turn != onlineState.turn;
                onlineState = state;
                onlineSeat = state.seat;
                if (!string.IsNullOrEmpty(state.ownNickname)) ownNick = state.ownNickname;
                if (!string.IsNullOrEmpty(state.enemyNickname)) enemyNick = state.enemyNickname;
                remaining = Mathf.Max(0f, state.remainingSeconds);
                if (newTurn || state.ownLocked || state.awaitingNextTurn || state.finished)
                    onlineLockPending = false;
                selected = state.ownSelectedId;
                Refresh();
            };

            online.OnServerError += err =>
            {
                string message = string.IsNullOrEmpty(err.message) ? "Không thể xử lý yêu cầu." : err.message;
                if (screen == "online_register")
                {
                    if (onlineStatusLabel != null)
                    {
                        onlineStatusLabel.color = C("E1947F");
                        onlineStatusLabel.text = message;
                    }
                    if (registerButton != null) registerButton.interactable = true;
                }
                else if (screen == "online_connecting")
                {
                    ShowConnectionErrorModal(message);
                }
                else if (screen == "online_lobby")
                {
                    lobbyNotice = message;
                    if (lobbyNoticeLabel != null) lobbyNoticeLabel.text = lobbyNotice;
                }
            };

            online.OnDisconnected += reason =>
            {
                pendingChallengeId = "";
                onlineLockPending = false;
                if (screen == "online_connecting" || screen == "online_register")
                {
                    ShowConnectionErrorModal(reason);
                }
                else if (screen == "online_lobby" || (screen == "game" && isOnlineMatch && !Done()))
                {
                    isOnlineMatch = false;
                    onlineState = null;
                    Modal("MẤT KẾT NỐI");
                    Label(modal, reason, 100, 185, 700, 140, 27, Cream, TextAnchor.MiddleCenter);
                    Btn(modal, "THỬ LẠI", 140, 430, 290, 60, Teal, () =>
                    {
                        Close();
                        EnterOnline();
                    });
                    Btn(modal, "VỀ MENU", 470, 430, 290, 60, Panel, Menu);
                }
            };
        }

        void ShowConnectionErrorModal(string message)
        {
            Modal("CHƯA THỂ KẾT NỐI");
            Label(modal, message, 90, 185, 720, 140, 27, Cream, TextAnchor.MiddleCenter);
            Btn(modal, "THỬ LẠI", 140, 430, 290, 60, Gold, () =>
            {
                Close();
                EnterOnline();
            });
            Btn(modal, "VỀ MENU", 470, 430, 290, 60, Panel, Menu);
        }

        void EnterOnline()
        {
            isOnlineMatch = false;
            onlineState = null;
            pendingChallengeId = "";
            OnlineConnecting();
            online?.Connect(serverUrl, deviceUid);
        }

        void OnlineConnecting()
        {
            Page("online_connecting");
            Box(page, 380, 200, 840, 480, Ink);

            if (ApprovedArt.Find("icon") != null)
            {
                Art(page, "icon", 705, 224, 190, 190);
            }
            else
            {
                var c1 = CardUI(page, 690, 240, 105, 174, null);
                c1.Set(Kind.King);
                c1.root.localRotation = Quaternion.Euler(0, 0, 8);
                var c2 = CardUI(page, 805, 240, 105, 174, null);
                c2.Set(Kind.Slave);
                c2.root.localRotation = Quaternion.Euler(0, 0, -8);
            }

            var headingText = Label(page, "SẢNH CHƠI ONLINE", 430, 434, 740, 56, 36, Cream, TextAnchor.MiddleCenter);
            headingText.font = titleFont;
            onlineStatusLabel = Label(page, "Đang kết nối tới bàn cược...", 430, 498, 740, 44, 24, Gold, TextAnchor.MiddleCenter);
            Btn(page, "HỦY", 650, 578, 300, 54, Panel, Menu);
        }

        void OnlineRegister()
        {
            Page("online_register");
            Title("KHẮC DANH TÍNH", "Chọn tên người chơi của bạn trên bàn cược.");
            Box(page, 360, 215, 880, 505, Ink);

            var crestLeft = CardUI(page, 695, 245, 92, 152, null);
            crestLeft.Set(Kind.King);
            crestLeft.root.localRotation = Quaternion.Euler(0, 0, 7);
            var crestRight = CardUI(page, 813, 245, 92, 152, null);
            crestRight.Set(Kind.Slave);
            crestRight.root.localRotation = Quaternion.Euler(0, 0, -7);

            Label(page, "TÊN NGƯỜI CHƠI (2–20 KÝ TỰ)", 440, 420, 720, 34, 22, Gold, TextAnchor.MiddleLeft);
            nicknameInput = Field(page, "", 440, 460, 720, 58, "Nhập tên bạn muốn sử dụng...", 20);
            Label(page, "Tên này gắn cố định với thiết bị của bạn và không thể đổi sau khi xác nhận.", 440, 530, 720, 34, 20, Muted, TextAnchor.MiddleCenter);
            onlineStatusLabel = Label(page, "", 440, 568, 720, 36, 21, C("E1947F"), TextAnchor.MiddleCenter);
            registerButton = Btn(page, "XÁC NHẬN & VÀO SẢNH", 530, 622, 540, 58, Gold, SubmitRegistration);
            Back();
        }

        void SubmitRegistration()
        {
            if (online == null) return;
            string raw = nicknameInput != null ? nicknameInput.text : "";
            string cleaned = string.Join(" ", (raw ?? "").Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));
            if (cleaned.Length < 2 || cleaned.Length > 20)
            {
                if (onlineStatusLabel != null)
                {
                    onlineStatusLabel.color = C("E1947F");
                    onlineStatusLabel.text = "Tên người chơi cần từ 2 đến 20 ký tự.";
                }
                return;
            }

            if (onlineStatusLabel != null)
            {
                onlineStatusLabel.color = Gold;
                onlineStatusLabel.text = "Đang ghi danh lên sảnh chờ...";
            }
            if (registerButton != null) registerButton.interactable = false;
            online.RegisterNickname(cleaned);
        }

        void OnlineLobby()
        {
            isOnlineMatch = false;
            onlineState = null;
            Page("online_lobby");

            // Top header bar matching Game() HUD symmetry
            Box(page, 0, 0, 1600, 93, Ink);
            var brand = Label(page, "DEAD MAN’S HAND", 30, 23, 370, 46, 29, Cream, TextAnchor.MiddleLeft);
            brand.font = titleFont;
            Label(page, "SẢNH CHỜ ĐỐI KHÁNG", 410, 14, 780, 42, 27, Gold, TextAnchor.MiddleCenter);
            lobbyCountLabel = Label(page, "", 410, 56, 780, 26, 18, Muted, TextAnchor.MiddleCenter);

            lobbyRefreshBtn = Btn(page, "", 1205, 22, 185, 48, Panel, RefreshLobby);
            var spinRect = Rect(lobbyRefreshBtn.transform, "RefreshSpinner", 18, 12, 24, 24);
            spinRect.pivot = new Vector2(.5f, .5f);
            spinRect.anchoredPosition = new Vector2(30f, -24f);
            lobbyRefreshSpinner = spinRect.gameObject.AddComponent<RefreshSpinner>();
            lobbyRefreshSpinner.color = Gold;
            lobbyRefreshSpinner.reduced = reduced;
            lobbyRefreshSpinner.raycastTarget = false;
            lobbyRefreshText = Label(lobbyRefreshBtn.transform, "LÀM MỚI", 46, 0, 128, 48, 21, Cream, TextAnchor.MiddleCenter);

            Btn(page, "VỀ MENU", 1405, 22, 165, 48, Panel, Menu);

            // Left card: Player identity & duel side preference
            Box(page, 55, 126, 405, 730, Ink);
            var cardK = CardUI(page, 168, 158, 86, 142, null);
            cardK.Set(Kind.King);
            cardK.root.localRotation = Quaternion.Euler(0, 0, 8);
            var cardS = CardUI(page, 262, 158, 86, 142, null);
            cardS.Set(Kind.Slave);
            cardS.root.localRotation = Quaternion.Euler(0, 0, -8);

            var nickText = Label(page, nickname, 80, 330, 355, 50, 36, Cream, TextAnchor.MiddleCenter);
            nickText.font = titleFont;
            Label(page, OnlineIdentity.ShortTag(deviceUid), 85, 384, 345, 30, 19, Muted, TextAnchor.MiddleCenter);
            Label(page, "● Đang trực tuyến", 85, 418, 345, 30, 20, C("7FD1AE"), TextAnchor.MiddleCenter);

            Box(page, 88, 468, 340, 2, new Color(Gold.r, Gold.g, Gold.b, .35f));

            Label(page, "PHE KHI THÁCH ĐẤU", 80, 496, 355, 30, 19, Gold, TextAnchor.MiddleCenter);
            var track = Rect(page, "SideSelectorTrack", 78, 540, 360, 52);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.color = Panel;
            trackImg.raycastTarget = false;
            var trackOutline = track.gameObject.AddComponent<Outline>();
            trackOutline.effectColor = new Color(Gold.r, Gold.g, Gold.b, .45f);
            trackOutline.effectDistance = new Vector2(1, -1);

            sideRandomBtn = FlatChoiceBtn(page, "NGẪU NHIÊN", 82, 544, 116, 44, () => SelectPreferredSide("random"));
            sideKingBtn = FlatChoiceBtn(page, "KING", 202, 544, 112, 44, () => SelectPreferredSide("king"));
            sideSlaveBtn = FlatChoiceBtn(page, "SLAVE", 318, 544, 116, 44, () => SelectPreferredSide("slave"));

            Btn(page, "BẢNG XẾP HẠNG", 95, 648, 325, 56, Gold, OpenLeaderboard);
            Btn(page, "LUẬT BÀN CHƠI", 95, 724, 325, 56, Panel, ShowHelp);

            // Right card: Online opponents hall
            Box(page, 485, 126, 1060, 730, Ink);
            var hallTitle = Label(page, "TÌM ĐỐI THỦ", 518, 148, 520, 42, 28, Gold);
            hallTitle.font = titleFont;
            lobbySubCountLabel = Label(page, "", 980, 154, 530, 34, 20, Muted, TextAnchor.MiddleRight);

            Box(page, 512, 204, 1006, 44, Panel);
            Label(page, "ĐỐI THỦ", 540, 211, 440, 30, 18, Gold, TextAnchor.MiddleLeft);
            Label(page, "TRẠNG THÁI", 960, 211, 240, 30, 18, Gold, TextAnchor.MiddleCenter);
            Label(page, "THÁCH ĐẤU", 1245, 211, 245, 30, 18, Gold, TextAnchor.MiddleCenter);

            var view = Box(page, 512, 254, 1006, 522, new Color(.06f, .05f, .04f, .88f));
            view.gameObject.AddComponent<RectMask2D>();
            view.GetComponent<Image>().raycastTarget = true;

            lobbyListContent = Rect(view, "LobbyListContent", 0, 0, 1006, 522);
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = view;
            sr.content = lobbyListContent;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;

            lobbyNoticeLabel = Label(page, lobbyNotice, 512, 794, 1006, 40, 21, Gold, TextAnchor.MiddleCenter);

            UpdateSideSelector();
            RebuildPlayerList();
        }

        void RefreshLobby()
        {
            if (screen != "online_lobby") return;
            online?.RequestPlayerList();
            if (lobbyRefreshSpinner != null && !lobbyRefreshSpinner.spinning)
                StartCoroutine(SpinRefreshButton(presentationEpoch));
        }

        IEnumerator SpinRefreshButton(int epoch)
        {
            if (lobbyRefreshSpinner != null)
            {
                lobbyRefreshSpinner.reduced = reduced;
                lobbyRefreshSpinner.spinning = true;
            }
            if (lobbyRefreshText != null)
                lobbyRefreshText.text = reduced ? "ĐANG TẢI" : "LÀM MỚI";
            if (lobbyRefreshBtn != null)
                lobbyRefreshBtn.interactable = false;

            yield return new WaitForSecondsRealtime(.65f);
            if (epoch != presentationEpoch || screen != "online_lobby") yield break;

            if (lobbyRefreshSpinner != null)
                lobbyRefreshSpinner.spinning = false;
            if (lobbyRefreshText != null)
                lobbyRefreshText.text = "LÀM MỚI";
            if (lobbyRefreshBtn != null)
                lobbyRefreshBtn.interactable = true;

            if (string.IsNullOrEmpty(lobbyNotice) && lobbyNoticeLabel != null)
            {
                int noticeId = ++refreshNoticeEpoch;
                lobbyNoticeLabel.text = "Đã cập nhật danh sách.";
                yield return new WaitForSecondsRealtime(1.6f);
                if (epoch == presentationEpoch && screen == "online_lobby" && noticeId == refreshNoticeEpoch && string.IsNullOrEmpty(lobbyNotice) && lobbyNoticeLabel != null)
                    lobbyNoticeLabel.text = "";
            }
        }

        void OpenLeaderboard()
        {
            WideModal("BẢNG XẾP HẠNG");
            Label(modal, "Đang tải bảng xếp hạng...", 120, 290, 900, 60, 26, Gold, TextAnchor.MiddleCenter);
            Btn(modal, "ĐÓNG", 415, 636, 310, 56, Panel, Close);
            online?.RequestLeaderboard();
        }

        void ShowLeaderboardModal(LeaderboardMessage msg)
        {
            WideModal("BẢNG XẾP HẠNG");
            int total = msg != null ? msg.totalPlayers : 0;
            Label(modal, "Thắng +3 điểm  •  Hòa +1 điểm  •  Tổng " + total + " người chơi", 60, 84, 1020, 34, 20, Muted, TextAnchor.MiddleCenter);

            Box(modal, 48, 128, 1044, 42, Panel);
            Label(modal, "HẠNG", 64, 134, 90, 30, 18, Gold, TextAnchor.MiddleCenter);
            Label(modal, "NGƯỜI CHƠI", 174, 134, 380, 30, 18, Gold, TextAnchor.MiddleLeft);
            Label(modal, "T / H / B", 574, 134, 200, 30, 18, Gold, TextAnchor.MiddleCenter);
            Label(modal, "TỈ LỆ", 784, 134, 140, 30, 18, Gold, TextAnchor.MiddleCenter);
            Label(modal, "ĐIỂM", 934, 134, 130, 30, 18, Gold, TextAnchor.MiddleCenter);

            var view = Box(modal, 48, 174, 1044, 370, new Color(.06f, .05f, .04f, .92f));
            view.gameObject.AddComponent<RectMask2D>();
            view.GetComponent<Image>().raycastTarget = true;

            var content = Rect(view, "LeaderboardContent", 0, 0, 1044, 370);
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = view;
            sr.content = content;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;

            var entries = msg != null && msg.entries != null ? msg.entries : new LeaderboardEntryDto[0];
            if (entries.Length == 0)
            {
                content.sizeDelta = new Vector2(1044, 370);
                Label(content, "Chưa có dữ liệu xếp hạng.", 60, 150, 924, 50, 24, Muted, TextAnchor.MiddleCenter);
            }
            else
            {
                float rowHeight = 62f;
                float y = 10f;
                foreach (var e in entries)
                {
                    if (e == null) continue;
                    bool isSelf = e.uid == deviceUid || (online != null && e.uid == online.PlayerId);
                    var row = Box(content, 12, y, 1020, 54, isSelf ? new Color(.14f, .19f, .18f, .96f) : Panel);

                    Color rankColor = e.rank == 1 ? Gold : e.rank == 2 ? Cream : e.rank == 3 ? C("D2996B") : Muted;
                    var rankLbl = Label(row, "#" + e.rank, 12, 8, 90, 38, 22, rankColor, TextAnchor.MiddleCenter);
                    if (e.rank <= 3) rankLbl.font = titleFont;

                    string name = (isSelf ? e.nickname + " (BẠN)" : e.nickname) + "  " + OnlineIdentity.ShortTag(e.uid);
                    Label(row, name, 114, 8, 390, 38, 21, isSelf ? Gold : Cream, TextAnchor.MiddleLeft);

                    Label(row, e.wins + " / " + e.draws + " / " + e.losses, 514, 8, 200, 38, 20, Cream, TextAnchor.MiddleCenter);
                    string rateText = e.matches > 0 ? e.winRate.ToString("0.#") + "%" : "—";
                    Label(row, rateText, 724, 8, 140, 38, 20, Muted, TextAnchor.MiddleCenter);
                    Label(row, e.points.ToString(), 874, 8, 130, 38, 23, Gold, TextAnchor.MiddleCenter);

                    y += rowHeight;
                }
                content.sizeDelta = new Vector2(1044, Mathf.Max(370, y + 8f));
            }

            if (msg != null && msg.selfEntry != null && msg.selfEntry.rank > 0)
            {
                var s = msg.selfEntry;
                var selfBar = Box(modal, 48, 554, 1044, 58, new Color(.14f, .19f, .18f, .96f));
                Label(selfBar, "HẠNG CỦA BẠN: #" + s.rank, 20, 10, 260, 38, 22, Gold, TextAnchor.MiddleLeft);
                Label(selfBar, s.nickname + "  " + OnlineIdentity.ShortTag(s.uid), 290, 10, 310, 38, 21, Cream, TextAnchor.MiddleLeft);
                Label(selfBar, s.wins + "T • " + s.draws + "H • " + s.losses + "B", 610, 10, 220, 38, 20, Cream, TextAnchor.MiddleCenter);
                Label(selfBar, s.points + " điểm", 845, 10, 175, 38, 22, Gold, TextAnchor.MiddleRight);
            }

            Btn(modal, "LÀM MỚI", 240, 636, 300, 56, Panel, OpenLeaderboard);
            Btn(modal, "ĐÓNG", 600, 636, 300, 56, Gold, Close);
        }

        void SelectPreferredSide(string side)
        {
            preferredSide = side;
            UpdateSideSelector();
        }

        void UpdateSideSelector()
        {
            StyleChoiceButton(sideRandomBtn, preferredSide == "random");
            StyleChoiceButton(sideKingBtn, preferredSide == "king");
            StyleChoiceButton(sideSlaveBtn, preferredSide == "slave");
        }

        void StyleChoiceButton(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? Gold : Ink;
            var txt = btn.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.color = active ? Ink : Cream;
                txt.fontSize = 18;
            }
        }

        void RebuildPlayerList()
        {
            if (screen != "online_lobby" || lobbyListContent == null) return;

            for (int i = lobbyListContent.childCount - 1; i >= 0; i--)
                Destroy(lobbyListContent.GetChild(i).gameObject);

            var players = onlinePlayers ?? new OnlinePlayerInfo[0];
            int total = players.Length;
            var opponents = players.Where(p => p != null && p.id != deviceUid && (online == null || p.id != online.PlayerId)).ToList();
            int readyCount = opponents.Count(p => p.status == "idle");
            int busyCount = opponents.Count - readyCount;

            if (lobbyCountLabel != null)
                lobbyCountLabel.text = "Trực tuyến: " + total + " người chơi";
            if (lobbySubCountLabel != null)
                lobbySubCountLabel.text = opponents.Count == 0
                    ? "Không có đối thủ khác"
                    : readyCount + " sẵn sàng  •  " + busyCount + " đang đấu";

            if (opponents.Count == 0)
            {
                lobbyListContent.sizeDelta = new Vector2(1006, 522);
                Label(lobbyListContent, "Chưa có đối thủ nào trực tuyến lúc này.\nDanh sách sẽ tự động cập nhật khi có người chơi mới.", 80, 195, 846, 90, 23, Muted, TextAnchor.MiddleCenter);
                return;
            }

            float rowHeight = 82f;
            float padding = 14f;
            float y = padding;
            bool busyWithChallenge = !string.IsNullOrEmpty(pendingChallengeId);

            foreach (var p in opponents)
            {
                var row = Box(lobbyListContent, 14, y, 978, 72, Panel);

                var badge = Box(row, 16, 13, 46, 46, Ink);
                string initial = string.IsNullOrEmpty(p.nickname) ? "?" : p.nickname.Substring(0, 1).ToUpperInvariant();
                var emblem = Label(badge, initial, 0, 0, 46, 46, 24, Gold, TextAnchor.MiddleCenter);
                emblem.font = titleFont;

                Label(row, p.nickname, 76, 10, 380, 32, 23, Cream, TextAnchor.MiddleLeft);
                Label(row, OnlineIdentity.ShortTag(p.id), 76, 40, 200, 24, 16, Muted, TextAnchor.MiddleLeft);

                bool isIdle = p.status == "idle";
                Label(row, isIdle ? "● Sẵn sàng" : "● Đang đấu", 450, 18, 230, 36, 20, isIdle ? C("7FD1AE") : C("E1947F"), TextAnchor.MiddleCenter);

                string targetId = p.id;
                var btn = Btn(row, isIdle ? "THÁCH ĐẤU" : "ĐANG ĐẤU", 740, 13, 216, 46, isIdle ? Teal : Ink, () =>
                {
                    lobbyNotice = "";
                    if (lobbyNoticeLabel != null) lobbyNoticeLabel.text = "";
                    online?.SendChallenge(targetId, preferredSide);
                });
                btn.interactable = isIdle && !busyWithChallenge;

                y += rowHeight;
            }

            lobbyListContent.sizeDelta = new Vector2(1006, Mathf.Max(522, y + padding));
        }

        void ShowOutgoingChallengeModal(ChallengeSentMessage msg)
        {
            Modal("ĐÃ GỬI THÁCH ĐẤU");
            var preview = CardUI(modal, 402, 118, 96, 158, null);
            preview.Set(msg.side == "slave" ? Kind.Slave : Kind.King);
            string sideText = msg.side == "king" ? "Bạn cầm King" : msg.side == "slave" ? "Bạn cầm Slave" : "Chia phe ngẫu nhiên";
            Label(modal, "Đang chờ " + msg.toNickname + " (" + OnlineIdentity.ShortTag(msg.toId) + ") phản hồi\n" + sideText, 80, 294, 740, 90, 27, Cream, TextAnchor.MiddleCenter);
            challengeTimerLabel = Label(modal, "Thời gian còn lại: " + Mathf.CeilToInt(challengeRemaining) + " s", 150, 392, 600, 44, 23, Gold, TextAnchor.MiddleCenter);
            Btn(modal, "HỦY LỜI MỜI", 285, 476, 330, 62, Panel, () =>
            {
                string cid = pendingChallengeId;
                pendingChallengeId = "";
                Close();
                online?.CancelChallenge(cid);
                RebuildPlayerList();
            });
        }

        void ShowIncomingChallengeModal(ChallengeReceivedMessage msg)
        {
            Modal("LỜI MỜI THÁCH ĐẤU");
            var preview = CardUI(modal, 402, 118, 96, 158, null);
            preview.Set(msg.side == "king" ? Kind.Slave : Kind.King);
            string sideInfo = msg.side == "king"
                ? "Đối thủ cầm King • Bạn cầm Slave"
                : msg.side == "slave"
                    ? "Đối thủ cầm Slave • Bạn cầm King"
                    : "Chia phe King / Slave ngẫu nhiên";
            Label(modal, msg.fromNickname + " (" + OnlineIdentity.ShortTag(msg.fromId) + ") mời bạn đấu!\n" + sideInfo, 80, 294, 740, 90, 27, Cream, TextAnchor.MiddleCenter);
            challengeTimerLabel = Label(modal, "Thời gian còn lại: " + Mathf.CeilToInt(challengeRemaining) + " s", 150, 392, 600, 44, 23, Gold, TextAnchor.MiddleCenter);
            Btn(modal, "CHẤP NHẬN", 120, 476, 310, 64, Teal, () =>
            {
                string cid = pendingChallengeId;
                pendingChallengeId = "";
                Close();
                online?.RespondChallenge(cid, true);
            });
            Btn(modal, "TỪ CHỐI", 470, 476, 310, 64, Panel, () =>
            {
                string cid = pendingChallengeId;
                pendingChallengeId = "";
                Close();
                online?.RespondChallenge(cid, false);
                RebuildPlayerList();
            });
        }

        void Slider(Transform p, float value, float min, float max, float x, float y, float w, UnityEngine.Events.UnityAction<float> action)
        {
            var r = Rect(p, "Slider", x, y, w, 36);
            r.gameObject.AddComponent<Image>().color = Color.clear;
            Box(r, 0, 13, w, 10, C("365453"));
            var area = Rect(r, "Handle area", 14, 0, w - 28, 36);
            var handle = Box(area, 0, 0, 28, 36, Gold);
            handle.GetComponent<Image>().raycastTarget = true;
            var sl = r.gameObject.AddComponent<Slider>();
            sl.targetGraphic = handle.GetComponent<Image>();
            sl.handleRect = handle;
            sl.minValue = min;
            sl.maxValue = max;
            sl.value = value;
            handle.pivot = new Vector2(.5f, .5f);
            handle.sizeDelta = new Vector2(28, 0);
            sl.onValueChanged.AddListener(action);
        }

        void ScrollText(Transform p, string body, float x, float y, float w, float h)
        {
            var view = Box(p, x, y, w, h, Panel);
            view.gameObject.AddComponent<RectMask2D>();
            var text = Label(view, body, 15, 12, w - 30, Mathf.Max(h, body.Split('\n').Length * 40), 25, Cream);
            text.rectTransform.sizeDelta = new Vector2(w - 30, Mathf.Max(h, text.preferredHeight + 24));
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = view;
            sr.content = text.rectTransform;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            view.GetComponent<Image>().raycastTarget = true;
        }

        CardWidget CardUI(Transform p,float x,float y,float w,float h,UnityEngine.Events.UnityAction action)
        {
            var r=Rect(p,"Card",x,y,w,h);var bg=r.gameObject.AddComponent<Image>();bg.color=Color.clear;bg.raycastTarget=action!=null;
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=bg;if(action!=null)b.onClick.AddListener(action);
            var art=Rect(r,"Preserved artwork",0,0,w,h).gameObject.AddComponent<Image>();art.preserveAspect=false;art.raycastTarget=false;
            var label=Label(r,"",w*.06f,h*.849f,w*.88f,h*.101f,Mathf.RoundToInt(w*.125f),C("25190F"),TextAnchor.MiddleCenter);label.font=titleFont;label.fontStyle=FontStyle.Bold;
            var spring=r.gameObject.AddComponent<DeadMansHand.CardSpring>();
            var outline=art.gameObject.AddComponent<Outline>();outline.effectColor=new Color(1,.72f,.23f,.9f);outline.effectDistance=new Vector2(3,-3);outline.enabled=false;
            var v=new CardWidget{root=r,button=b,art=art,label=label,spring=spring,outline=outline};v.Set(null);return v;
        }

        sealed class CardWidget
        {
            public RectTransform root;
            public Button button;
            public Image art;
            public Text label;
            public DeadMansHand.CardSpring spring;
            public Outline outline;
            public void Set(Kind? k)
            {
                art.sprite = ProceduralArt.SpriteFor(k.HasValue ? k.Value.ToString().ToLowerInvariant() : "back");
                label.text = k.HasValue ? k.Value.ToString().ToUpperInvariant() : "";
            }

            public void Select(bool yes)
            {
                outline.enabled=yes;
                root.localScale = Vector3.one * (yes ? 1.025f : 1);
            }
        }

        IEnumerator GuardSmoke()
        {
            var run = Smoke();
            while (true)
            {
                bool more;
                try
                {
                    more = run.MoveNext();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Path.Combine(Application.dataPath, "../QA"));
                    File.WriteAllText(Path.Combine(Application.dataPath, "../QA/full-smoke-failed.txt"), ex.ToString());
                    Debug.LogException(ex);
                    Application.Quit(1);
                    yield break;
                }

                if (!more)
                    break;
                yield return run.Current;
            }
        }

        IEnumerator Smoke()
        {
            // An offscreen camera makes visual checks deterministic even when the
            // automation window is hidden. Normal player rendering is unchanged.
            UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline=null;
            QualitySettings.renderPipeline=null;
            CoinScale.VerifyPhysics();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../QA"));
            Directory.CreateDirectory(folder);
            yield return null;
            if(page.GetComponentsInChildren<Text>().Any(x=>x.text.Contains("THỬ VẬT LÝ"))) throw new Exception("Removed physics mode is visible");
            CaptureFrame(Path.Combine(folder, "menu.png"));
            yield return new WaitForSecondsRealtime(.3f);
            Solo(true);
            while (transition > 0)
                yield return null;
            yield return null;
            Click(cards[0].root);
            Click(cards[1].root);
            if (selected != match.hands[0][1].id)
                throw new Exception("Selection replacement failed");
            Pause();
            float before = remaining;
            yield return new WaitForSecondsRealtime(.2f);
            if (remaining != before)
                throw new Exception("Pause advanced timer");
            Pause();
            yield return null;
            CaptureFrame(Path.Combine(folder, "playing.png"));
            yield return new WaitForSecondsRealtime(.2f);
            Click(lockButton.GetComponent<RectTransform>());
            Lock();
            int safety = 0;
            bool helped = false;
            while (!match.Finished && safety++ < 20000)
            {
                if (!helped && match.turn >= 2) { ShowHelp(); helped = true; }
                if (transition <= 0 && !match.AwaitingNextTurn)
                {
                    if (match.turn % 2 == 0)
                    {
                        selected = -1;
                        remaining = 0;
                    }
                    else
                    {
                        Choose(0);
                        remaining = 0;
                    }
                }

                yield return null;
            }

            if (!match.Finished)
                throw new Exception("Match did not finish");
            Close();
            while (!endingComplete) yield return null;
            yield return null;
            if (modal == null) throw new Exception("Result missing after closing help");
            yield return new WaitForSecondsRealtime(.2f);
            CaptureFrame(Path.Combine(folder, "result.png"));
            yield return new WaitForSecondsRealtime(.3f);
            Close();
            Solo(false);
            while (transition > 0)
                yield return null;
            if (match.coins[0] != 0 || match.reserve != 12 || !match.hands[0].Any(c => c.kind == Kind.Slave))
                throw new Exception("Replay/side reset failed");
            Settings();
            yield return new WaitForSecondsRealtime(.3f);
            CaptureFrame(Path.Combine(folder, "settings.png"));
            yield return new WaitForSecondsRealtime(.2f);
            Solo(false);
            while(transition>0) yield return null;
            match.coins[0]=4;match.coins[1]=2;Refresh();
            yield return new WaitForSecondsRealtime(1.7f);
            CaptureFrame(Path.Combine(folder,"scale-critical.png"));
            // Resolve a real losing turn at four debt, then verify the delayed result.
            match=new Match(false,173);sequence=aiSequence=0;match.coins[0]=4;match.coins[1]=2;
            Game();transition=0;Refresh();
            match.Lock(0,match.hands[0].First(c=>c.kind==Kind.Citizen).id,++sequence);
            match.Lock(1,match.hands[1].First(c=>c.kind==Kind.King).id,++aiSequence);
            if(!match.Resolve()||!match.Finished||match.Loser!=0)throw new Exception("Five-debt test setup failed");
            Refresh();
            if(modal!=null)throw new Exception("Result covered final coin immediately");
            yield return new WaitForSecondsRealtime(.4f);
            if(page.GetComponentsInChildren<ChairShock>().Length!=1)throw new Exception("Five-debt chair shock missing");
            CaptureFrame(Path.Combine(folder,"shock.png"));
            while(!endingComplete)yield return null;
            if(modal==null)throw new Exception("Result missing after punishment");
            CaptureFrame(Path.Combine(folder,"defeat-after-shock.png"));
            Close();
            reduced=true;scale.SetCoins(5,2,true);AddShock(false);
            if(scale.Active||Mathf.Abs(scale.Speed)>.01f)throw new Exception("Reduced motion physics still moving");
            yield return new WaitForSecondsRealtime(1.2f);
            reduced=false;
            tutorial = 2;
            Tutorial();
            yield return new WaitForSecondsRealtime(.3f);
            CaptureFrame(Path.Combine(folder, "tutorial.png"));
            yield return new WaitForSecondsRealtime(.2f);
            Side();
            yield return new WaitForSecondsRealtime(.3f);
            CaptureFrame(Path.Combine(folder, "side-selection.png"));
            yield return new WaitForSecondsRealtime(.2f);
            File.WriteAllText(Path.Combine(folder, "full-smoke-passed.txt"), "PASS: menu, UI raycasts, selection change, pause, duplicate lock, timeout, full match, result, replay, side choice, settings, in-match coin physics, shock, reduced motion, no physics mode.\n" + Screen.width + "x" + Screen.height);
            Application.Quit(0);
        }

        void CaptureFrame(string path)
        {
            var cameraObject=new GameObject("QA offscreen capture",typeof(Camera));
            var capture=cameraObject.GetComponent<Camera>();capture.enabled=false;
            capture.clearFlags=CameraClearFlags.SolidColor;capture.backgroundColor=Color.black;
            capture.orthographic=true;capture.orthographicSize=450;capture.nearClipPlane=.1f;capture.farClipPlane=1000;
            var texture=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32);texture.Create();
            var rootCanvas=canvas.GetComponent<Canvas>();
            var oldMode=rootCanvas.renderMode;var oldCamera=rootCanvas.worldCamera;
            var previous=RenderTexture.active;
            Texture2D pixels=null;
            try
            {
                capture.targetTexture=texture;rootCanvas.renderMode=RenderMode.ScreenSpaceCamera;
                rootCanvas.worldCamera=capture;rootCanvas.planeDistance=10;
                Canvas.ForceUpdateCanvases();capture.Render();RenderTexture.active=texture;
                pixels=new Texture2D(1600,900,TextureFormat.RGB24,false);pixels.ReadPixels(new Rect(0,0,1600,900),0,0);pixels.Apply();
                var colors=pixels.GetPixels32();int visible=0;
                for(int i=0;i<colors.Length;i+=100)if(colors[i].r+colors[i].g+colors[i].b>60)visible++;
                if(visible<200)throw new Exception("Visual capture is blank: "+path);
                File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=previous;rootCanvas.renderMode=oldMode;rootCanvas.worldCamera=oldCamera;
                capture.targetTexture=null;texture.Release();Destroy(texture);if(pixels!=null)Destroy(pixels);Destroy(cameraObject);
            }
        }

        void Click(RectTransform target)
        {
            Canvas.ForceUpdateCanvases();
            var d = new PointerEventData(EventSystem.current)
            {position = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center)), button = PointerEventData.InputButton.Left};
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(d, hits);
            if (hits.Count == 0)
                throw new Exception("No UI hit");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, d, ExecuteEvents.pointerClickHandler);
        }
    }
}
