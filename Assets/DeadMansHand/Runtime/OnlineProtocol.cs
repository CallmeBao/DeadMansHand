using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DeadMansHand.Full
{
    public static class OnlineUrl
    {
        public const string DefaultServerUrl = "wss://dmh.yatzitlin.tech/ws";

        public static string ResolveEndpoint()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-serverUrl", StringComparison.OrdinalIgnoreCase))
                {
                    string custom = Normalize(args[i + 1]);
                    if (!string.IsNullOrEmpty(custom))
                        return custom;
                }
            }
            return Normalize(DefaultServerUrl);
        }

        public static string Normalize(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "";

            string trimmed = raw.Trim();
            if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                trimmed = "wss://" + trimmed.Substring(8);
            else if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                trimmed = "ws://" + trimmed.Substring(7);
            else if (!trimmed.StartsWith("wss://", StringComparison.OrdinalIgnoreCase) &&
                     !trimmed.StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
            {
                bool local = trimmed.StartsWith("localhost", StringComparison.OrdinalIgnoreCase) ||
                             trimmed.StartsWith("127.0.0.1", StringComparison.OrdinalIgnoreCase);
                trimmed = (local ? "ws://" : "wss://") + trimmed;
            }

            Uri uri;
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out uri))
                return "";
            if (uri.Scheme != "ws" && uri.Scheme != "wss")
                return "";
            if (string.IsNullOrEmpty(uri.Host))
                return "";

            var builder = new UriBuilder(uri);
            if (string.IsNullOrEmpty(builder.Path) || builder.Path == "/")
                builder.Path = "/ws";
            return builder.Uri.ToString();
        }
    }

    public static class OnlineIdentity
    {
        const string PrefUidKey = "dmh.uid";

        public static string GetOrCreateUid()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-pvpUid", StringComparison.OrdinalIgnoreCase))
                {
                    string custom = Sanitize(args[i + 1]);
                    if (custom.Length >= 8)
                        return custom;
                }
            }

            string stored = Sanitize(PlayerPrefs.GetString(PrefUidKey, ""));
            if (stored.Length >= 8)
                return stored;

            string rawDevice = SystemInfo.deviceUniqueIdentifier;
            string uid;
            if (!string.IsNullOrEmpty(rawDevice) && rawDevice != SystemInfo.unsupportedIdentifier)
            {
                using (var sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes("dmh:" + rawDevice));
                    var sb = new StringBuilder(32);
                    for (int i = 0; i < 16; i++)
                        sb.Append(hash[i].ToString("x2"));
                    uid = sb.ToString();
                }
            }
            else
            {
                uid = Guid.NewGuid().ToString("N");
            }

            PlayerPrefs.SetString(PrefUidKey, uid);
            PlayerPrefs.Save();
            return uid;
        }

        public static string ShortTag(string uid)
        {
            if (string.IsNullOrEmpty(uid))
                return "#0000";
            string clean = uid.Trim();
            int take = Math.Min(4, clean.Length);
            return "#" + clean.Substring(clean.Length - take).ToUpperInvariant();
        }

        static string Sanitize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "";
            var sb = new StringBuilder(value.Length);
            foreach (char ch in value.Trim())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') ||
                    (ch >= '0' && ch <= '9') || ch == '_' || ch == '-')
                    sb.Append(ch);
            }
            string s = sb.ToString();
            return s.Length > 64 ? s.Substring(0, 64) : s;
        }
    }

    [Serializable]
    public sealed class OnlinePlayerInfo
    {
        public string id = "";
        public string nickname = "";
        public string status = "idle";
    }

    [Serializable]
    public sealed class OnlineCardDto
    {
        public int id;
        public int kind;

        public PlayingCard ToPlayingCard()
        {
            return new PlayingCard(id, (Kind)kind);
        }
    }

    [Serializable]
    public sealed class OnlineTurnRecordDto
    {
        public int turn;
        public int a;
        public int b;
        public string text = "";
        public int coinA;
        public int coinB;
        public int winner = -1;
        public int kingSeatBefore;
        public int kingSeatAfter;
        public int reserveAfter;
        public int handA;
        public int handB;

        public TurnRecord ToTurnRecord()
        {
            return new TurnRecord
            {
                turn = turn,
                a = (Kind)a,
                b = (Kind)b,
                text = text ?? "",
                coinA = coinA,
                coinB = coinB,
                winner = winner,
                kingSeatBefore = kingSeatBefore,
                kingSeatAfter = kingSeatAfter,
                reserveAfter = reserveAfter,
                handA = handA,
                handB = handB
            };
        }
    }

    [Serializable]
    public sealed class ServerTypePeek
    {
        public string type = "";
    }

    [Serializable]
    public sealed class NeedNicknameMessage
    {
        public string type = "";
        public string uid = "";
    }

    [Serializable]
    public sealed class WelcomeMessage
    {
        public string type = "";
        public string playerId = "";
        public string nickname = "";
        public OnlinePlayerInfo[] players = new OnlinePlayerInfo[0];
    }

    [Serializable]
    public sealed class PlayersUpdateMessage
    {
        public string type = "";
        public OnlinePlayerInfo[] players = new OnlinePlayerInfo[0];
    }

    [Serializable]
    public sealed class ChallengeSentMessage
    {
        public string type = "";
        public string challengeId = "";
        public string toId = "";
        public string toNickname = "";
        public string side = "random";
        public float timeoutSeconds = 30f;
    }

    [Serializable]
    public sealed class ChallengeReceivedMessage
    {
        public string type = "";
        public string challengeId = "";
        public string fromId = "";
        public string fromNickname = "";
        public string side = "random";
        public float timeoutSeconds = 30f;
    }

    [Serializable]
    public sealed class ChallengeEndedMessage
    {
        public string type = "";
        public string challengeId = "";
        public string byId = "";
        public string byNickname = "";
        public string reason = "";
    }

    [Serializable]
    public sealed class MatchStartMessage
    {
        public string type = "";
        public string matchId = "";
        public int seat;
        public string ownNickname = "";
        public string enemyNickname = "";
    }

    [Serializable]
    public sealed class MatchStateMessage
    {
        public string type = "";
        public string matchId = "";
        public int seat;
        public string ownNickname = "";
        public string enemyNickname = "";
        public int turn = 1;
        public int reserve = 12;
        public int ownCoins;
        public int enemyCoins;
        public OnlineCardDto[] ownHand = new OnlineCardDto[0];
        public int enemyHandCount = 3;
        public int ownSelectedId = -1;
        public bool ownLocked;
        public bool enemyLocked;
        public bool awaitingNextTurn;
        public float remainingSeconds = 30f;
        public bool finished;
        public int loserSeat = -1;
        public string reason = "";
        public bool forfeit;
        public OnlineTurnRecordDto[] history = new OnlineTurnRecordDto[0];
    }

    [Serializable]
    public sealed class ErrorMessage
    {
        public string type = "";
        public string code = "";
        public string message = "";
    }

    [Serializable]
    public sealed class LeaderboardEntryDto
    {
        public int rank;
        public string uid = "";
        public string nickname = "";
        public int wins;
        public int losses;
        public int draws;
        public int points;
        public int matches;
        public float winRate;
    }

    [Serializable]
    public sealed class LeaderboardMessage
    {
        public string type = "";
        public int totalPlayers;
        public LeaderboardEntryDto[] entries = new LeaderboardEntryDto[0];
        public LeaderboardEntryDto selfEntry;
    }

    [Serializable]
    sealed class AuthMessage
    {
        public string type = "auth";
        public string uid = "";
    }

    [Serializable]
    sealed class RegisterMessage
    {
        public string type = "register";
        public string uid = "";
        public string nickname = "";
    }

    [Serializable]
    sealed class SimpleTypeMessage
    {
        public string type = "";
    }

    [Serializable]
    sealed class ChallengeSendMessage
    {
        public string type = "challenge_send";
        public string targetId = "";
        public string side = "random";
    }

    [Serializable]
    sealed class ChallengeCancelMessage
    {
        public string type = "challenge_cancel";
        public string challengeId = "";
    }

    [Serializable]
    sealed class ChallengeRespondMessage
    {
        public string type = "challenge_respond";
        public string challengeId = "";
        public bool accept;
    }

    [Serializable]
    sealed class CardCommandMessage
    {
        public string type = "";
        public string matchId = "";
        public int turn;
        public int cardId;
        public int sequence;
    }

    [Serializable]
    sealed class LeaveMatchMessage
    {
        public string type = "leave_match";
        public string matchId = "";
    }
}
