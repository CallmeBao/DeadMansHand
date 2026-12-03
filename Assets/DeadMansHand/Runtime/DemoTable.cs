using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DeadMansHand
{
    // A self-contained sample table. Rules and AI deliberately do not depend on this view.
    public sealed class DemoTable : MonoBehaviour
    {
        public bool physicsLab;
        enum Phase { Ready, Dealing, Choosing, Revealing, Finished }
        Phase phase;
        readonly System.Random dealRandom = new System.Random();
        readonly System.Random aiRandom = new System.Random();
        readonly List<Card> player = new List<Card>();
        readonly List<Card> opponent = new List<Card>();
        readonly List<Card> seenPlayer = new List<Card>();
        readonly List<Card> seenOpponent = new List<Card>();
        readonly List<CardView> decorations = new List<CardView>();
        Card[] originalAI;
        CardView[] playerViews = new CardView[3], opponentViews = new CardView[3];
        CardView revealPlayer, revealAI, spareView, labCard;
        RectTransform canvas;
        Font font;
        Text status, score, timerText, phaseText, resultText, aiStatus, physicsText;
        Text[] history = new Text[3];
        Button lockButton, startButton, pauseButton, reduceButton;
        Text lockLabel, startLabel, pauseLabel;
        SparePhysics physics;
        int round, selected = -1, aiChoice, playerWins, aiWins;
        float remaining;
        bool paused, reduced;
        Vector2 trayCenter;
        static readonly Color Ink = Hex("101B1B"), Cream = Hex("EDE3CC"), Gold = Hex("D8B878"), Muted = Hex("98AAA4");

        void Start()
        {
            Time.timeScale = 1;
            Time.fixedDeltaTime = 1f / 60f;
            Application.targetFrameRate = 60;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas();
            physics = new GameObject("Spare card • real 2D physics").AddComponent<SparePhysics>();
            physics.transform.SetParent(transform);
            if (physicsLab) BuildLab(); else BuildTable();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-demoSmoke") >= 0)
                StartCoroutine(Smoke());
        }

        void BuildCanvas()
        {
            var go = new GameObject("Demo UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform);
            canvas = go.GetComponent<RectTransform>();
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Box(canvas, "Room", 800, 450, 1600, 900, Hex("091313"));
            Box(canvas, "Table edge", 800, 480, 1540, 744, Hex("273E36"));
            Box(canvas, "Table felt", 800, 480, 1534, 738, Hex("152C27"));
            Box(canvas, "Inner felt", 800, 472, 1492, 698, Hex("19342D"));
            Label(canvas, "DEAD MAN’S HAND", 32, 37, 650, 42, 30, Cream, TextAnchor.MiddleLeft);
            Label(canvas, physicsLab ? "PHÒNG THỬ VẬT LÝ" : "BẢN THỬ • MỘT VÁN / BA LƯỢT", 1080, 40, 485, 30, 15, Gold, TextAnchor.MiddleRight);
            Box(canvas, "Header rule", 800, 84, 1536, 1, Hex("4A6252"));
            Label(canvas, "KING  >  KNIGHT  >  COMMONER  >  KING     /     JESTER THẮNG MỌI LÁ THƯỜNG", 32, 868, 1536, 30, 15, Muted, TextAnchor.MiddleCenter);
        }

        void BuildTable()
        {
            Box(canvas, "Rules panel", 170, 478, 244, 660, Hex("12231F"));
            Label(canvas, "LUẬT BÀN CHƠI", 68, 165, 204, 35, 18, Gold);
            Label(canvas, "01   CHỌN BÀI\n\nChọn một lá trên tay.\nCó thể đổi trước khi khóa.\n\n02   KHÓA KÍN\n\nMáy đã chọn trước bạn.\nHai lá được lật cùng lúc.\n\n03   TÍNH KẾT QUẢ\n\nThắng nhiều lượt hơn\nđể thắng ván.\nHòa không cộng điểm.", 68, 218, 204, 420, 17, Cream);
            Label(canvas, "30 GIÂY / LƯỢT\nHết giờ: dùng lá đang chọn;\nchưa chọn: lấy ngẫu nhiên.", 68, 670, 204, 90, 15, Muted);
            Label(canvas, "ĐỐI THỦ", 330, 140, 300, 30, 17, Muted);
            aiStatus = Label(canvas, "Chờ bắt đầu", 690, 140, 420, 30, 16, Gold, TextAnchor.MiddleRight);
            for (int i = 0; i < 3; i++) opponentViews[i] = CreateCard(new Vector2(560 + i * 170, 257), 105, 142, true, null, null);
            Box(canvas, "Center rule", 729, 358, 770, 1, Hex("496052"));
            phaseText = Label(canvas, "SẴN SÀNG", 340, 370, 780, 25, 16, Gold, TextAnchor.MiddleCenter);
            revealPlayer = CreateCard(new Vector2(640, 488), 110, 146, true, null, null);
            revealAI = CreateCard(new Vector2(820, 488), 110, 146, true, null, null);
            Label(canvas, "BẠN", 585, 570, 110, 25, 13, Muted, TextAnchor.MiddleCenter);
            Label(canvas, "MÁY", 765, 570, 110, 25, 13, Muted, TextAnchor.MiddleCenter);
            Label(canvas, "×", 715, 464, 30, 40, 28, Gold, TextAnchor.MiddleCenter);
            resultText = Label(canvas, "Bấm Bắt đầu để chia bài", 330, 602, 800, 28, 19, Cream, TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                playerViews[i] = CreateCard(new Vector2(560 + i * 170, 718), 130, 174, true, null, () => Select(index));
            }
            Box(canvas, "Session panel", 1350, 478, 398, 660, Hex("12231F"));
            score = Label(canvas, "BẠN  0     :     0  MÁY", 1174, 168, 350, 45, 24, Cream, TextAnchor.MiddleCenter);
            timerText = Label(canvas, "—", 1180, 224, 338, 65, 46, Gold, TextAnchor.MiddleCenter);
            status = Label(canvas, "Mỗi bên nhận 3 lá.\nMột lá dư luôn được giữ kín.", 1180, 301, 338, 62, 16, Muted, TextAnchor.MiddleCenter);
            lockButton = MakeButton(canvas, "KHÓA BÀI", 1350, 402, 330, 51, Gold, Lock);
            lockLabel = lockButton.GetComponentInChildren<Text>();
            lockButton.interactable = false;
            Label(canvas, "LỊCH SỬ CÔNG KHAI", 1184, 449, 330, 25, 14, Gold);
            for (int i = 0; i < 3; i++) history[i] = Label(canvas, "0" + (i + 1) + "    —", 1184, 483 + 30 * i, 330, 27, 15, Cream);
            trayCenter = new Vector2(1350, 654);
            DrawTray(trayCenter);
            spareView = CreateCard(trayCenter, 38, 54, true, null, null);
            spareView.spring.enabled = false;
            spareView.root.gameObject.SetActive(false);
            Label(canvas, "LÁ DƯ • LUÔN ÚP", 1180, 719, 340, 22, 13, Muted, TextAnchor.MiddleCenter);
            startButton = MakeButton(canvas, "BẮT ĐẦU", 1350, 777, 330, 49, Cream, StartGame);
            startLabel = startButton.GetComponentInChildren<Text>();
            pauseButton = MakeButton(canvas, "TẠM DỪNG", 388, 822, 150, 31, Hex("839B8B"), TogglePause);
            pauseLabel = pauseButton.GetComponentInChildren<Text>();
            reduceButton = MakeButton(canvas, "GIẢM CHUYỂN ĐỘNG: TẮT", 702, 822, 300, 31, Hex("839B8B"), ToggleReduced);
            MakeButton(canvas, "THỬ VẬT LÝ", 1000, 822, 190, 31, Hex("839B8B"), () => UnityEngine.SceneManagement.SceneManager.LoadScene("PhysicsLab"));
            phase = Phase.Ready;
        }

        void StartGame()
        {
            if (phase != Phase.Ready && phase != Phase.Finished) return;
            paused = false; Time.timeScale = 1; pauseLabel.text = "TẠM DỪNG";
            var deal = Rules.Draw(dealRandom);
            player.Clear(); player.AddRange(deal.Player);
            opponent.Clear(); opponent.AddRange(deal.Opponent);
            originalAI = (Card[])deal.Opponent.Clone();
            seenPlayer.Clear(); seenOpponent.Clear();
            playerWins = aiWins = 0; round = 0; selected = -1;
            score.text = "BẠN  0     :     0  MÁY";
            for (int i = 0; i < 3; i++) history[i].text = "0" + (i + 1) + "    —";
            startButton.interactable = false; lockButton.interactable = false;
            foreach (var v in playerViews) { v.Set(null); v.root.gameObject.SetActive(false); }
            foreach (var v in opponentViews) { v.Set(null); v.root.gameObject.SetActive(false); }
            revealPlayer.Set(null); revealAI.Set(null);
            revealPlayer.root.gameObject.SetActive(false); revealAI.root.gameObject.SetActive(false);
            physics.Stop(); spareView.root.gameObject.SetActive(false);
            StartCoroutine(DealSequence());
        }

        IEnumerator DealSequence()
        {
            phase = Phase.Dealing; phaseText.text = "KHO BẢY LÁ";
            status.text = "Đang chia bài…\nĐồng hồ chưa bắt đầu.";
            resultText.text = "2 King · 2 Knight · 2 Commoner · 1 Jester";
            aiStatus.text = "Bài đối thủ được giữ kín";
            // These seven illustrations have no association with the secret deal IDs.
            CardKind[] kinds = { CardKind.King, CardKind.King, CardKind.Knight, CardKind.Knight, CardKind.Commoner, CardKind.Commoner, CardKind.Jester };
            for (int i = 0; i < 7; i++)
            {
                var v = CreateCard(new Vector2(398 + i * 110, 479), 88, 120, false, kinds[i], null);
                v.spring.Kick(i % 2 == 0 ? 45 : -45); decorations.Add(v);
            }
            yield return new WaitForSeconds(1.5f);
            foreach (var v in decorations) v.Set(null);
            phaseText.text = "ÚP & GOM BÀI";
            float t = 0;
            Vector2[] begins = new Vector2[7];
            for (int i = 0; i < 7; i++) begins[i] = decorations[i].Position;
            while (t < .4f)
            {
                t += Time.deltaTime;
                for (int i = 0; i < 7; i++) decorations[i].Move(Vector2.Lerp(begins[i], new Vector2(730, 480), Mathf.SmoothStep(0, 1, t / .4f)));
                yield return null;
            }
            phaseText.text = "TRỘN BÀI";
            yield return new WaitForSeconds(.6f);
            foreach (var v in decorations) Destroy(v.root.gameObject);
            decorations.Clear();
            phaseText.text = "CHIA BÀI";
            for (int i = 0; i < 3; i++)
            {
                playerViews[i].root.gameObject.SetActive(true);
                yield return Fly(playerViews[i], new Vector2(560 + i * 170, 718));
                playerViews[i].Set(player[i].Kind);
                opponentViews[i].root.gameObject.SetActive(true);
                yield return Fly(opponentViews[i], new Vector2(560 + i * 170, 257));
            }
            phaseText.text = "LÁ DƯ VÀO KHAY";
            spareView.root.gameObject.SetActive(true); physics.Launch(true);
            while (physics.Active) yield return null;
            BeginRound();
        }

        IEnumerator Fly(CardView view, Vector2 destination)
        {
            float t = 0;
            while (t < .2f)
            {
                t += Time.deltaTime;
                view.Move(Vector2.Lerp(new Vector2(730, 480), destination, Mathf.SmoothStep(0, 1, t / .2f)));
                yield return null;
            }
            view.Move(destination);
        }

        void BeginRound()
        {
            phase = Phase.Choosing; selected = -1; remaining = 30;
            revealPlayer.root.gameObject.SetActive(true); revealAI.root.gameObject.SetActive(true);
            aiChoice = Think.Choose(originalAI, opponent, seenPlayer, aiWins, playerWins, aiRandom);
            phaseText.text = "LƯỢT " + (round + 1) + " / 3";
            aiStatus.text = "● Máy đã khóa bài";
            resultText.text = "Chọn một lá rồi bấm Khóa bài";
            status.text = "Bạn có thể đổi lựa chọn\ntrước khi khóa.";
            lockLabel.text = "CHỌN MỘT LÁ"; lockButton.interactable = false;
            RefreshHands();
        }

        void RefreshHands()
        {
            for (int i = 0; i < 3; i++)
            {
                playerViews[i].root.gameObject.SetActive(i < player.Count);
                opponentViews[i].root.gameObject.SetActive(i < opponent.Count);
                if (i < player.Count)
                {
                    playerViews[i].Set(player[i].Kind);
                    playerViews[i].button.interactable = phase == Phase.Choosing && !paused;
                    playerViews[i].Select(i == selected);
                }
            }
        }

        void Select(int index)
        {
            if (phase != Phase.Choosing || paused || index >= player.Count) return;
            selected = index; RefreshHands();
            playerViews[index].spring.Kick(35);
            lockButton.interactable = true; lockLabel.text = "KHÓA " + player[index].Kind.ToString().ToUpperInvariant();
        }

        void Lock()
        {
            if (phase != Phase.Choosing || paused || selected < 0) return;
            phase = Phase.Revealing; lockButton.interactable = false;
            RefreshHands(); StartCoroutine(Reveal());
        }

        IEnumerator Reveal()
        {
            var a = player[selected]; var b = opponent[aiChoice];
            revealPlayer.Set(null); revealAI.Set(null);
            phaseText.text = "CẢ HAI ĐÃ KHÓA"; aiStatus.text = "Đang lật bài";
            yield return FlipPair(a.Kind, b.Kind);
            int result = Rules.Compare(a.Kind, b.Kind);
            if (result > 0) playerWins++; else if (result < 0) aiWins++;
            string outcome = result > 0 ? "BẠN THẮNG LƯỢT" : result < 0 ? "MÁY THẮNG LƯỢT" : "HÒA LƯỢT";
            resultText.text = outcome; score.text = "BẠN  " + playerWins + "     :     " + aiWins + "  MÁY";
            history[round].text = (round + 1) + "  " + a.Kind + " / " + b.Kind + "  · " + (result > 0 ? "Thắng" : result < 0 ? "Thua" : "Hòa");
            seenPlayer.Add(a); seenOpponent.Add(b);
            player.RemoveAt(selected); opponent.RemoveAt(aiChoice);
            selected = -1; RefreshHands(); round++;
            yield return new WaitForSeconds(1.2f);
            if (round < 3) BeginRound(); else FinishGame();
        }

        IEnumerator FlipPair(CardKind a, CardKind b)
        {
            float duration = reduced ? .08f : .22f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float scale = 1 - t / duration;
                revealPlayer.root.localScale = revealAI.root.localScale = new Vector3(scale, 1, 1);
                yield return null;
            }
            revealPlayer.Set(a); revealAI.Set(b);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                revealPlayer.root.localScale = revealAI.root.localScale = new Vector3(t / duration, 1, 1);
                yield return null;
            }
            revealPlayer.root.localScale = revealAI.root.localScale = Vector3.one;
        }

        void FinishGame()
        {
            phase = Phase.Finished; phaseText.text = "KẾT THÚC VÁN";
            resultText.text = playerWins > aiWins ? "BẠN THẮNG VÁN" : playerWins < aiWins ? "MÁY THẮNG VÁN" : "VÁN HÒA";
            status.text = "Đã xử lý đủ 3 lượt.\nChơi lại để nhận bộ bài mới.";
            timerText.text = "—"; aiStatus.text = "Ván đấu đã kết thúc";
            startButton.interactable = true; startLabel.text = "CHƠI LẠI";
            lockLabel.text = "ĐÃ XONG";
        }

        void TogglePause()
        {
            paused = !paused; Time.timeScale = paused ? 0 : 1;
            pauseLabel.text = paused ? "TIẾP TỤC" : "TẠM DỪNG";
            if (phase == Phase.Choosing) { RefreshHands(); lockButton.interactable = !paused && selected >= 0; }
        }

        void ToggleReduced()
        {
            reduced = !reduced;
            reduceButton.GetComponentInChildren<Text>().text = "GIẢM CHUYỂN ĐỘNG: " + (reduced ? "BẬT" : "TẮT");
            foreach (var spring in GetComponentsInChildren<CardSpring>(true)) spring.reducedMotion = reduced;
        }

        void Update()
        {
            if (physics != null && spareView != null && spareView.root.gameObject.activeSelf)
            {
                spareView.Position = trayCenter + new Vector2(physics.PixelPosition.x, -physics.PixelPosition.y);
                spareView.root.localRotation = Quaternion.Euler(0, 0, physics.Angle);
            }
            if (physicsLab && physicsText != null)
                physicsText.text = "VẬN TỐC  " + physics.SpeedPixels.ToString("F1") + " px/s\nVA CHẠM  " + physics.CollisionCount + "\n" + (physics.Active ? "ĐANG MÔ PHỎNG" : "ĐÃ DỪNG") + "\nFallback: tắt trong khu thử";
            if (!physicsLab && phase == Phase.Choosing && !paused)
            {
                remaining = Mathf.Max(0, remaining - Time.deltaTime);
                timerText.text = Mathf.CeilToInt(remaining).ToString("00") + "s";
                if (remaining <= 0) { if (selected < 0) selected = dealRandom.Next(player.Count); Lock(); }
            }
        }

        void BuildLab()
        {
            Label(canvas, "01 / DAO ĐỘNG CÓ GIẢM CHẤN", 90, 149, 650, 40, 24, Cream);
            Label(canvas, "Đổi độ cứng và giảm chấn, rồi tác động lên lá bài.", 90, 200, 650, 35, 18, Muted);
            labCard = CreateCard(new Vector2(350, 410), 180, 245, false, CardKind.King, null);
            MakeSlider("Độ cứng k", 90, 590, 15, 140, 60, v => labCard.spring.stiffness = v);
            MakeSlider("Giảm chấn c", 90, 660, .5f, 25, 10, v => labCard.spring.damping = v);
            MakeButton(canvas, "TÁC ĐỘNG LÊN BÀI", 350, 763, 420, 50, Gold, () => labCard.spring.Kick(70));
            Box(canvas, "Divider", 800, 465, 1, 610, Hex("496052"));
            Label(canvas, "02 / XUNG LỰC & VA CHẠM", 865, 149, 650, 40, 24, Cream);
            Label(canvas, "Lá úp có khối lượng, lực cản và va chạm thành khay.", 865, 200, 650, 35, 18, Muted);
            trayCenter = new Vector2(1170, 383);
            DrawTray(trayCenter);
            spareView = CreateCard(trayCenter, 38, 54, true, null, null);
            spareView.spring.enabled = false;
            physicsText = Label(canvas, "", 927, 463, 480, 105, 17, Cream, TextAnchor.MiddleCenter);
            MakeSlider("Xung lực (px/s, m = 1)", 880, 590, 80, 400, 210, v => physics.impulsePixels = v);
            Button walls = null;
            walls = MakeButton(canvas, "THÀNH KHAY: BẬT", 1170, 693, 420, 45, Cream, () => {
                physics.WallsEnabled = !physics.WallsEnabled;
                walls.GetComponentInChildren<Text>().text = "THÀNH KHAY: " + (physics.WallsEnabled ? "BẬT" : "TẮT");
                foreach (var wall in trayWalls) wall.enabled = physics.WallsEnabled;
            });
            MakeButton(canvas, "NÉM LÁ DƯ", 1170, 763, 420, 50, Gold, () => physics.Launch(false));
            MakeButton(canvas, "← VỀ BÀN CHƠI", 1380, 111, 290, 32, Hex("839B8B"), () => UnityEngine.SceneManagement.SceneManager.LoadScene("DemoBattle"));
            physics.Launch(false);
        }

        readonly List<Image> trayWalls = new List<Image>();
        void DrawTray(Vector2 p)
        {
            Box(canvas, "Tray felt", p.x, p.y, 200, 110, Hex("081B18"));
            trayWalls.Add(Box(canvas, "Top collider guide", p.x, p.y - 55, 204, 4, Gold));
            trayWalls.Add(Box(canvas, "Bottom collider guide", p.x, p.y + 55, 204, 4, Gold));
            trayWalls.Add(Box(canvas, "Left collider guide", p.x - 100, p.y, 4, 110, Gold));
            trayWalls.Add(Box(canvas, "Right collider guide", p.x + 100, p.y, 4, 110, Gold));
        }

        void MakeSlider(string name, float x, float y, float min, float max, float initial, Action<float> action)
        {
            Text label = Label(canvas, name + "   " + initial.ToString("F1"), x, y - 22, 590, 25, 17, Cream);
            var root = Rect(canvas, name, x + 280, y + 20, 560, 28);
            var hitArea = root.gameObject.AddComponent<Image>();
            hitArea.color = new Color(0, 0, 0, 0); hitArea.raycastTarget = true;
            var bg = Box(root, "Track", 280, 14, 560, 6, Hex("536B5D"));
            var handle = Box(root, "Handle", 280, 14, 20, 28, Gold);
            handle.raycastTarget = true;
            handle.rectTransform.anchoredPosition = Vector2.zero;
            handle.rectTransform.sizeDelta = new Vector2(20, 0);
            var s = root.gameObject.AddComponent<Slider>();
            s.targetGraphic = handle; s.handleRect = handle.rectTransform;
            s.minValue = min; s.maxValue = max; s.value = initial;
            s.onValueChanged.AddListener(v => { label.text = name + "   " + v.ToString("F1"); action(v); });
        }

        sealed class CardView
        {
            public RectTransform root;
            public Text title, symbol, caption;
            public Image face, border;
            public Button button;
            public CardSpring spring;
            float width, height;
            public CardView(float w, float h) { width = w; height = h; }
            public Vector2 Position { get => new Vector2(root.anchoredPosition.x, -root.anchoredPosition.y); set => root.anchoredPosition = new Vector2(value.x, -value.y); }
            public void Move(Vector2 p) { float dx = p.x - Position.x; Position = p; spring.MotionImpulse(dx); }
            public void Select(bool yes) { border.color = yes ? Gold : Hex("526957"); }
            public void Set(CardKind? kind)
            {
                bool back = !kind.HasValue;
                face.color = back ? Hex("243C36") : Cream;
                title.color = caption.color = symbol.color = back ? Gold : Ink;
                title.text = back ? "•  •  •" : kind.Value.ToString().ToUpperInvariant();
                symbol.text = back ? "◇" : kind == CardKind.King ? "K" : kind == CardKind.Knight ? "N" : kind == CardKind.Commoner ? "C" : "J";
                caption.text = back ? "D M H" : kind == CardKind.Jester ? "THẮNG MỌI LÁ" : kind == CardKind.King ? "> KNIGHT" : kind == CardKind.Knight ? "> COMMONER" : "> KING";
            }
        }

        CardView CreateCard(Vector2 p, float w, float h, bool back, CardKind? kind, Action click)
        {
            var v = new CardView(w, h);
            v.root = Rect(canvas, "Card", p.x, p.y, w, h);
            v.border = Box(v.root, "Border", w / 2, h / 2, w, h, Hex("526957"));
            v.face = Box(v.root, "Face", w / 2, h / 2, w - 5, h - 5, Cream);
            Box(v.root, "Top line", w / 2, h * .23f, w * .7f, 1, Hex("9A947A"));
            Box(v.root, "Bottom line", w / 2, h * .76f, w * .7f, 1, Hex("9A947A"));
            v.title = Label(v.root, "", 3, h * .045f, w - 6, h * .16f, Mathf.RoundToInt(w * .12f), Ink, TextAnchor.MiddleCenter);
            v.symbol = Label(v.root, "", 3, h * .25f, w - 6, h * .48f, Mathf.RoundToInt(h * .31f), Ink, TextAnchor.MiddleCenter);
            v.caption = Label(v.root, "", 3, h * .80f, w - 6, h * .13f, Mathf.RoundToInt(w * .085f), Ink, TextAnchor.MiddleCenter);
            v.spring = v.root.gameObject.AddComponent<CardSpring>(); v.spring.reducedMotion = reduced;
            if (click != null)
            {
                v.button = v.root.gameObject.AddComponent<Button>(); v.button.targetGraphic = v.face;
                v.face.raycastTarget = true; v.button.onClick.AddListener(() => click());
                var colors = v.button.colors; colors.disabledColor = Color.white; v.button.colors = colors;
            }
            v.Set(back ? null : kind);
            return v;
        }

        RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); return r;
        }
        Image Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var i = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Image>(); i.color = color; i.raycastTarget = false; return i;
        }
        Text Label(Transform parent, string text, float x, float y, float w, float h, int size, Color color, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var t = Rect(parent, "Text", x + w / 2, y + h / 2, w, h).gameObject.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.alignment = alignment;
            t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; return t;
        }
        Button MakeButton(Transform parent, string text, float x, float y, float w, float h, Color color, Action action)
        {
            var image = Box(parent, text, x, y, w, h, color); image.raycastTarget = true;
            var b = image.gameObject.AddComponent<Button>(); b.targetGraphic = image;
            Label(image.transform, text, 5, 0, w - 10, h, h < 40 ? 13 : 17, Ink, TextAnchor.MiddleCenter);
            b.onClick.AddListener(() => action()); return b;
        }
        static Color Hex(string s) { ColorUtility.TryParseHtmlString("#" + s, out Color c); return c; }

        IEnumerator Smoke()
        {
            string folder = Application.persistentDataPath;
            string[] args = Environment.GetCommandLineArgs();
            int arg = Array.IndexOf(args, "-captureDir"); if (arg >= 0 && arg + 1 < args.Length) folder = args[arg + 1];
            Directory.CreateDirectory(folder);
            yield return new WaitForSeconds(.5f);
            if (physicsLab)
            {
                foreach (var slider in GetComponentsInChildren<Slider>())
                {
                    var r = slider.GetComponent<RectTransform>();
                    ClickUI(r, new Vector2(-r.rect.width * .4f, 0));
                    if (slider.normalizedValue > .2f) throw new Exception("Slider did not respond near minimum");
                    ClickUI(r, new Vector2(r.rect.width * .4f, 0));
                    if (slider.normalizedValue < .8f) throw new Exception("Slider did not respond near maximum");
                }
                File.WriteAllText(Path.Combine(folder, "lab-input-passed.txt"), "PASS: three sliders respond at both ends through UI raycast/events.");
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "physics.png"));
                yield return new WaitForSeconds(1); Application.Quit(); yield break;
            }
            ClickUI(startButton.GetComponent<RectTransform>(), Vector2.zero);
            while (phase != Phase.Choosing) yield return null;
            yield return new WaitForSeconds(.3f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "table.png"));
            yield return new WaitForSeconds(.3f);
            // Exercise selection replacement, pause, lock idempotence, both timeout policies, replay.
            ClickUI(playerViews[0].root, Vector2.zero);
            ClickUI(playerViews[1].root, Vector2.zero);
            if (selected != 1) throw new Exception("Card selection event failed");
            TogglePause();
            float before = remaining; yield return new WaitForSecondsRealtime(.2f);
            if (remaining != before) throw new Exception("Pause changed timer");
            TogglePause(); ClickUI(lockButton.GetComponent<RectTransform>(), Vector2.zero); Lock();
            while (phase != Phase.Choosing && phase != Phase.Finished) yield return null;
            Select(0); remaining = 0;
            yield return null;
            while (phase != Phase.Choosing && phase != Phase.Finished) yield return null;
            remaining = 0; yield return null;
            while (phase != Phase.Finished) yield return null;
            if (round != 3 || player.Count != 0 || opponent.Count != 0 || seenPlayer.Count != 3) throw new Exception("Bad final state");
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "result.png"));
            yield return new WaitForSeconds(.5f);
            StartGame();
            if (round != 0 || playerWins != 0 || aiWins != 0 || seenPlayer.Count != 0) throw new Exception("Replay failed to reset");
            File.WriteAllText(Path.Combine(folder, "smoke-passed.txt"), "PASS: choose/change, pause, duplicate lock, selected timeout, unselected timeout, three rounds, result, replay.");
            UnityEngine.SceneManagement.SceneManager.LoadScene("PhysicsLab");
        }

        void OnDestroy() { Time.timeScale = 1; }

        void ClickUI(RectTransform target, Vector2 offset)
        {
            Canvas.ForceUpdateCanvases();
            var point = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(offset));
            var data = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits);
            if (hits.Count == 0) throw new Exception("UI target has no raycast hit: " + target.name);
            data.pointerCurrentRaycast = hits[0]; data.pointerPressRaycast = hits[0];
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
        }
    }
}
