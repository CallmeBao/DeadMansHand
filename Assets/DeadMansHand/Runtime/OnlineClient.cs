using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DeadMansHand.Full
{
    public sealed class OnlineClient : MonoBehaviour
    {
        public bool IsConnecting { get; private set; }
        public bool IsConnected { get; private set; }
        public bool IsRegistered { get; private set; }
        public string PlayerUid { get; private set; } = "";
        public string PlayerId { get; private set; } = "";
        public string Nickname { get; private set; } = "";
        public string ServerUrl { get; private set; } = "";

        public event Action OnConnected;
        public event Action<string> OnDisconnected;
        public event Action<NeedNicknameMessage> OnNeedNickname;
        public event Action<WelcomeMessage> OnWelcome;
        public event Action<OnlinePlayerInfo[]> OnPlayersUpdated;
        public event Action<ChallengeSentMessage> OnChallengeSent;
        public event Action<ChallengeReceivedMessage> OnChallengeReceived;
        public event Action<ChallengeEndedMessage> OnChallengeDeclined;
        public event Action<ChallengeEndedMessage> OnChallengeCancelled;
        public event Action<ChallengeEndedMessage> OnChallengeExpired;
        public event Action<MatchStartMessage> OnMatchStart;
        public event Action<MatchStateMessage> OnMatchState;
        public event Action<LeaderboardMessage> OnLeaderboard;
        public event Action<ErrorMessage> OnServerError;

        readonly ConcurrentQueue<Action> mainThreadQueue = new ConcurrentQueue<Action>();
        readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);

        ClientWebSocket socket;
        CancellationTokenSource cts;
        int connectionEpoch;
        float pingTimer;

        void Update()
        {
            while (mainThreadQueue.TryDequeue(out var action))
            {
                try
                {
                    action?.Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }

            if (IsConnected)
            {
                pingTimer += Time.unscaledDeltaTime;
                if (pingTimer >= 15f)
                {
                    pingTimer = 0f;
                    SendObject(new SimpleTypeMessage { type = "ping" });
                }
            }
        }

        public void Connect(string url, string uid)
        {
            Disconnect(silent: true);

            string normalized = OnlineUrl.Normalize(url);
            if (string.IsNullOrEmpty(normalized))
            {
                OnServerError?.Invoke(new ErrorMessage
                {
                    code = "invalid_url",
                    message = "Không thể kết nối tới máy chủ trò chơi."
                });
                return;
            }

            ServerUrl = normalized;
            PlayerUid = (uid ?? "").Trim();
            IsConnecting = true;
            IsConnected = false;
            IsRegistered = false;
            PlayerId = "";
            pingTimer = 0f;

            int epoch = ++connectionEpoch;
            var localCts = new CancellationTokenSource();
            cts = localCts;
            var ws = new ClientWebSocket();
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            socket = ws;

            _ = RunConnectionAsync(ws, localCts, normalized, PlayerUid, epoch);
        }

        public void RegisterNickname(string nickname)
        {
            string trimmed = (nickname ?? "").Trim();
            if (!IsConnected || socket == null || socket.State != WebSocketState.Open)
            {
                OnDisconnected?.Invoke("Kết nối tới máy chủ đã bị gián đoạn.");
                return;
            }

            SendObject(new RegisterMessage
            {
                uid = PlayerUid,
                nickname = trimmed
            });
        }

        public void Disconnect(bool silent = false)
        {
            connectionEpoch++;
            bool wasActive = IsConnecting || IsConnected || IsRegistered;

            IsConnecting = false;
            IsConnected = false;
            IsRegistered = false;
            PlayerId = "";

            var oldCts = cts;
            cts = null;
            var oldWs = socket;
            socket = null;

            if (oldCts != null)
            {
                try { oldCts.Cancel(); } catch { }
                try { oldCts.Dispose(); } catch { }
            }

            if (oldWs != null)
            {
                try { oldWs.Abort(); } catch { }
                try { oldWs.Dispose(); } catch { }
            }

            if (wasActive && !silent)
                OnDisconnected?.Invoke("Đã ngắt kết nối khỏi máy chủ.");
        }

        public void RequestPlayerList()
        {
            SendObject(new SimpleTypeMessage { type = "list_players" });
        }

        public void RequestLeaderboard()
        {
            SendObject(new SimpleTypeMessage { type = "get_leaderboard" });
        }

        public void SendChallenge(string targetId, string side)
        {
            SendObject(new ChallengeSendMessage
            {
                targetId = targetId ?? "",
                side = string.IsNullOrEmpty(side) ? "random" : side
            });
        }

        public void CancelChallenge(string challengeId)
        {
            SendObject(new ChallengeCancelMessage { challengeId = challengeId ?? "" });
        }

        public void RespondChallenge(string challengeId, bool accept)
        {
            SendObject(new ChallengeRespondMessage
            {
                challengeId = challengeId ?? "",
                accept = accept
            });
        }

        public void SelectCard(string matchId, int turn, int cardId, int sequence)
        {
            SendObject(new CardCommandMessage
            {
                type = "select_card",
                matchId = matchId ?? "",
                turn = turn,
                cardId = cardId,
                sequence = sequence
            });
        }

        public void LockCard(string matchId, int turn, int cardId, int sequence)
        {
            SendObject(new CardCommandMessage
            {
                type = "lock_card",
                matchId = matchId ?? "",
                turn = turn,
                cardId = cardId,
                sequence = sequence
            });
        }

        public void LeaveMatch(string matchId)
        {
            SendObject(new LeaveMatchMessage { matchId = matchId ?? "" });
        }

        public void ReturnLobby()
        {
            SendObject(new SimpleTypeMessage { type = "return_lobby" });
        }

        void SendObject(object payload)
        {
            var ws = socket;
            var tokenSource = cts;
            if (!IsConnected || ws == null || tokenSource == null || ws.State != WebSocketState.Open)
                return;

            string json = JsonUtility.ToJson(payload);
            _ = SendTextAsync(ws, tokenSource.Token, json);
        }

        async Task SendTextAsync(ClientWebSocket ws, CancellationToken token, string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await sendLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
                    await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token).ConfigureAwait(false);
            }
            catch
            {
                // Receive loop handles disconnect reporting.
            }
            finally
            {
                sendLock.Release();
            }
        }

        async Task RunConnectionAsync(ClientWebSocket ws, CancellationTokenSource localCts, string url, string uid, int epoch)
        {
            string disconnectReason = "";
            try
            {
                await ws.ConnectAsync(new Uri(url), localCts.Token).ConfigureAwait(false);
                if (epoch != connectionEpoch || localCts.IsCancellationRequested)
                    return;

                Enqueue(() =>
                {
                    if (epoch != connectionEpoch) return;
                    IsConnecting = false;
                    IsConnected = true;
                    OnConnected?.Invoke();
                });

                string authJson = JsonUtility.ToJson(new AuthMessage { uid = uid });
                await SendTextAsync(ws, localCts.Token, authJson).ConfigureAwait(false);

                var buffer = new byte[4096];
                using (var ms = new MemoryStream())
                {
                    while (ws.State == WebSocketState.Open && !localCts.IsCancellationRequested && epoch == connectionEpoch)
                    {
                        ms.SetLength(0);
                        WebSocketReceiveResult result;
                        do
                        {
                            result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), localCts.Token).ConfigureAwait(false);
                            if (result.MessageType == WebSocketMessageType.Close)
                            {
                                disconnectReason = string.IsNullOrEmpty(result.CloseStatusDescription)
                                    ? "Máy chủ đã đóng kết nối."
                                    : result.CloseStatusDescription;
                                break;
                            }
                            if (result.Count > 0)
                                ms.Write(buffer, 0, result.Count);
                        }
                        while (!result.EndOfMessage);

                        if (result.MessageType == WebSocketMessageType.Close)
                            break;

                        if (result.MessageType == WebSocketMessageType.Text && ms.Length > 0)
                        {
                            string message = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                            Enqueue(() =>
                            {
                                if (epoch != connectionEpoch) return;
                                DispatchJson(message);
                            });
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                disconnectReason = "Không thể kết nối tới máy chủ trò chơi. Vui lòng thử lại sau.";
            }

            if (epoch == connectionEpoch && !localCts.IsCancellationRequested)
            {
                string finalReason = string.IsNullOrEmpty(disconnectReason)
                    ? "Mất kết nối tới máy chủ."
                    : disconnectReason;
                Enqueue(() =>
                {
                    if (epoch != connectionEpoch) return;
                    IsConnecting = false;
                    IsConnected = false;
                    IsRegistered = false;
                    PlayerId = "";
                    OnDisconnected?.Invoke(finalReason);
                });
            }
        }

        void DispatchJson(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return;

            ServerTypePeek peek;
            try
            {
                peek = JsonUtility.FromJson<ServerTypePeek>(raw);
            }
            catch
            {
                return;
            }

            if (peek == null || string.IsNullOrEmpty(peek.type))
                return;

            switch (peek.type)
            {
                case "need_nickname":
                {
                    var msg = JsonUtility.FromJson<NeedNicknameMessage>(raw);
                    if (msg != null)
                        OnNeedNickname?.Invoke(msg);
                    break;
                }
                case "welcome":
                {
                    var msg = JsonUtility.FromJson<WelcomeMessage>(raw);
                    if (msg != null)
                    {
                        IsRegistered = true;
                        PlayerId = msg.playerId ?? "";
                        Nickname = msg.nickname ?? Nickname;
                        OnWelcome?.Invoke(msg);
                    }
                    break;
                }
                case "players_update":
                {
                    var msg = JsonUtility.FromJson<PlayersUpdateMessage>(raw);
                    if (msg != null)
                        OnPlayersUpdated?.Invoke(msg.players ?? new OnlinePlayerInfo[0]);
                    break;
                }
                case "challenge_sent":
                {
                    var msg = JsonUtility.FromJson<ChallengeSentMessage>(raw);
                    if (msg != null) OnChallengeSent?.Invoke(msg);
                    break;
                }
                case "challenge_received":
                {
                    var msg = JsonUtility.FromJson<ChallengeReceivedMessage>(raw);
                    if (msg != null) OnChallengeReceived?.Invoke(msg);
                    break;
                }
                case "challenge_declined":
                {
                    var msg = JsonUtility.FromJson<ChallengeEndedMessage>(raw);
                    if (msg != null) OnChallengeDeclined?.Invoke(msg);
                    break;
                }
                case "challenge_cancelled":
                {
                    var msg = JsonUtility.FromJson<ChallengeEndedMessage>(raw);
                    if (msg != null) OnChallengeCancelled?.Invoke(msg);
                    break;
                }
                case "challenge_expired":
                {
                    var msg = JsonUtility.FromJson<ChallengeEndedMessage>(raw);
                    if (msg != null) OnChallengeExpired?.Invoke(msg);
                    break;
                }
                case "match_start":
                {
                    var msg = JsonUtility.FromJson<MatchStartMessage>(raw);
                    if (msg != null) OnMatchStart?.Invoke(msg);
                    break;
                }
                case "match_state":
                {
                    var msg = JsonUtility.FromJson<MatchStateMessage>(raw);
                    if (msg != null) OnMatchState?.Invoke(msg);
                    break;
                }
                case "leaderboard":
                {
                    var msg = JsonUtility.FromJson<LeaderboardMessage>(raw);
                    if (msg != null) OnLeaderboard?.Invoke(msg);
                    break;
                }
                case "error":
                {
                    var msg = JsonUtility.FromJson<ErrorMessage>(raw);
                    if (msg != null) OnServerError?.Invoke(msg);
                    break;
                }
            }
        }

        void Enqueue(Action action)
        {
            mainThreadQueue.Enqueue(action);
        }

        void OnDestroy()
        {
            Disconnect(silent: true);
        }

        void OnApplicationQuit()
        {
            Disconnect(silent: true);
        }
    }
}
