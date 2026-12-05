from __future__ import annotations

from dataclasses import dataclass
import random
import re
import time
import uuid
from typing import Callable, Dict, List, Optional

from game_rules import Match
from storage import PlayerStore


SendFn = Callable[[str, dict], None]
KickFn = Callable[[str, str], None]
_CONTROL_RE = re.compile(r"[\x00-\x1f\x7f]")
_UID_RE = re.compile(r"^[A-Za-z0-9_-]{8,64}$")


@dataclass
class PlayerSession:
    id: str
    nickname: str
    status: str = "idle"  # "idle" | "in_match"
    match_id: Optional[str] = None

    def to_public_dict(self) -> dict:
        return {
            "id": self.id,
            "nickname": self.nickname,
            "status": self.status,
        }


@dataclass
class Challenge:
    id: str
    from_id: str
    to_id: str
    side: str  # "random" | "king" | "slave"
    expires_at: float


@dataclass
class OnlineMatch:
    match: Match
    seat_players: List[str]
    seat_nicknames: List[str]
    turn_deadline: float
    reveal_deadline: float = 0.0
    forfeit: bool = False
    result_recorded: bool = False
    left_seats: Optional[set] = None

    def __post_init__(self) -> None:
        if self.left_seats is None:
            self.left_seats = set()

    def seat_of(self, player_id: str) -> int:
        if self.seat_players[0] == player_id:
            return 0
        if self.seat_players[1] == player_id:
            return 1
        return -1


class LobbyManager:
    def __init__(
        self,
        send_fn: SendFn,
        store: Optional[PlayerStore] = None,
        kick_fn: Optional[KickFn] = None,
        turn_seconds: float = 30.0,
        reveal_seconds: float = 2.6,
        challenge_seconds: float = 30.0,
        rng: Optional[random.Random] = None,
    ) -> None:
        self._send_conn = send_fn
        self._kick_conn = kick_fn
        self.store = store or PlayerStore(":memory:")
        self.turn_seconds = float(turn_seconds)
        self.reveal_seconds = float(reveal_seconds)
        self.challenge_seconds = float(challenge_seconds)
        self._rng = rng or random.Random()
        self.players: Dict[str, PlayerSession] = {}
        self.conn_to_uid: Dict[str, str] = {}
        self.uid_to_conn: Dict[str, str] = {}
        self.challenges: Dict[str, Challenge] = {}
        self.matches: Dict[str, OnlineMatch] = {}

    def _send_uid(self, uid: str, payload: dict) -> None:
        conn_id = self.uid_to_conn.get(uid)
        if conn_id is not None:
            self._send_conn(conn_id, payload)

    def _error_conn(self, conn_id: str, code: str, message: str) -> None:
        self._send_conn(conn_id, {"type": "error", "code": code, "message": message})

    def _error_uid(self, uid: str, code: str, message: str) -> None:
        self._send_uid(uid, {"type": "error", "code": code, "message": message})

    def _public_players(self) -> List[dict]:
        items = [p.to_public_dict() for p in self.players.values()]
        items.sort(key=lambda item: (0 if item["status"] == "idle" else 1, item["nickname"].casefold()))
        return items

    def _broadcast_players(self, exclude_uid: Optional[str] = None) -> None:
        payload = {"type": "players_update", "players": self._public_players()}
        for uid in list(self.players.keys()):
            if uid != exclude_uid:
                self._send_uid(uid, payload)

    def _pending_challenge_for(self, uid: str) -> Optional[Challenge]:
        for ch in self.challenges.values():
            if ch.from_id == uid or ch.to_id == uid:
                return ch
        return None

    def _validate_uid(self, raw: object) -> Optional[str]:
        if not isinstance(raw, str):
            return None
        cleaned = raw.strip()
        if not _UID_RE.match(cleaned):
            return None
        return cleaned

    def _validate_nickname(self, raw: object) -> Optional[str]:
        if not isinstance(raw, str):
            return None
        cleaned = " ".join(raw.strip().split())
        if len(cleaned) < 2 or len(cleaned) > 20:
            return None
        if _CONTROL_RE.search(cleaned):
            return None
        return cleaned

    def _record_match_if_finished(self, online_match: OnlineMatch) -> None:
        if online_match.match.finished and not online_match.result_recorded:
            online_match.result_recorded = True
            self.store.record_match_result(
                online_match.seat_players[0],
                online_match.seat_players[1],
                online_match.match.loser,
            )

    def _attach_session(self, conn_id: str, uid: str, nickname: str, now: float) -> None:
        old_conn = self.uid_to_conn.get(uid)
        if old_conn is not None and old_conn != conn_id:
            self.handle_disconnect(old_conn, now)
            if self._kick_conn is not None:
                self._kick_conn(old_conn, "Tài khoản đã đăng nhập từ phiên khác.")

        session = PlayerSession(id=uid, nickname=nickname)
        self.players[uid] = session
        self.conn_to_uid[conn_id] = uid
        self.uid_to_conn[uid] = conn_id

        self._send_conn(
            conn_id,
            {
                "type": "welcome",
                "playerId": session.id,
                "nickname": session.nickname,
                "players": self._public_players(),
            },
        )
        self._broadcast_players(exclude_uid=uid)

    def handle_message(self, conn_id: str, msg: dict, now: Optional[float] = None) -> None:
        if now is None:
            now = time.monotonic()
        if not isinstance(msg, dict):
            self._error_conn(conn_id, "bad_message", "Dữ liệu không hợp lệ.")
            return

        msg_type = msg.get("type")
        if msg_type == "ping":
            self._send_conn(conn_id, {"type": "pong"})
            return

        if msg_type == "auth":
            self._on_auth(conn_id, msg, now)
            return

        if msg_type == "register":
            self._on_register(conn_id, msg, now)
            return

        uid = self.conn_to_uid.get(conn_id)
        player = self.players.get(uid) if uid is not None else None
        if player is None:
            self._error_conn(conn_id, "not_registered", "Chưa xác thực người chơi.")
            return

        if msg_type == "list_players":
            self._send_uid(player.id, {"type": "players_update", "players": self._public_players()})
        elif msg_type == "get_leaderboard":
            data = self.store.get_leaderboard(limit=50, self_uid=player.id)
            self._send_uid(player.id, {"type": "leaderboard", **data})
        elif msg_type == "challenge_send":
            self._on_challenge_send(player, msg, now)
        elif msg_type == "challenge_cancel":
            self._on_challenge_cancel(player, msg)
        elif msg_type == "challenge_respond":
            self._on_challenge_respond(player, msg, now)
        elif msg_type == "select_card":
            self._on_card_command(player, msg, lock=False, now=now)
        elif msg_type == "lock_card":
            self._on_card_command(player, msg, lock=True, now=now)
        elif msg_type == "leave_match":
            self._on_leave_match(player, now)
        elif msg_type == "return_lobby":
            self._on_return_lobby(player, now)
        else:
            self._error_uid(player.id, "unknown_type", "Yêu cầu không được hỗ trợ.")

    def _on_auth(self, conn_id: str, msg: dict, now: float) -> None:
        uid = self._validate_uid(msg.get("uid"))
        if uid is None:
            self._error_conn(conn_id, "invalid_uid", "Định danh thiết bị không hợp lệ.")
            return

        record = self.store.get_by_uid(uid)
        if record is None:
            self._send_conn(conn_id, {"type": "need_nickname", "uid": uid})
            return

        self.store.touch(uid, now)
        self._attach_session(conn_id, uid, record["nickname"], now)

    def _on_register(self, conn_id: str, msg: dict, now: float) -> None:
        uid = self._validate_uid(msg.get("uid"))
        if uid is None:
            self._error_conn(conn_id, "invalid_uid", "Định danh thiết bị không hợp lệ.")
            return

        existing_uid = self.conn_to_uid.get(conn_id)
        if existing_uid is not None and existing_uid in self.players:
            session = self.players[existing_uid]
            self._send_conn(
                conn_id,
                {
                    "type": "welcome",
                    "playerId": session.id,
                    "nickname": session.nickname,
                    "players": self._public_players(),
                },
            )
            return

        existing_record = self.store.get_by_uid(uid)
        if existing_record is not None:
            self.store.touch(uid, now)
            self._attach_session(conn_id, uid, existing_record["nickname"], now)
            return

        nickname = self._validate_nickname(msg.get("nickname"))
        if nickname is None:
            self._error_conn(conn_id, "invalid_nickname", "Tên người chơi phải từ 2 đến 20 ký tự hợp lệ.")
            return

        record, err = self.store.register(uid, nickname, now)
        if err == "nickname_taken" or record is None:
            self._error_conn(conn_id, "nickname_taken", "Tên này đã có người sử dụng. Hãy chọn tên khác.")
            return

        self._attach_session(conn_id, uid, record["nickname"], now)

    def _on_challenge_send(self, sender: PlayerSession, msg: dict, now: float) -> None:
        target_id = msg.get("targetId")
        if not isinstance(target_id, str) or target_id == sender.id:
            self._error_uid(sender.id, "invalid_target", "Không thể tự thách đấu chính mình.")
            return

        target = self.players.get(target_id)
        if target is None:
            self._error_uid(sender.id, "player_offline", "Người chơi đã rời sảnh chờ.")
            return

        if sender.status != "idle" or target.status != "idle":
            self._error_uid(sender.id, "player_busy", "Người chơi đang ở trong một trận đấu khác.")
            return

        if self._pending_challenge_for(sender.id) is not None:
            self._error_uid(sender.id, "challenge_busy", "Bạn đang có lời mời thách đấu chưa xử lý.")
            return

        if self._pending_challenge_for(target.id) is not None:
            self._error_uid(sender.id, "target_busy", f"{target.nickname} đang nhận một lời mời khác.")
            return

        side = msg.get("side", "random")
        if side not in ("random", "king", "slave"):
            side = "random"

        challenge = Challenge(
            id=uuid.uuid4().hex,
            from_id=sender.id,
            to_id=target.id,
            side=side,
            expires_at=now + self.challenge_seconds,
        )
        self.challenges[challenge.id] = challenge

        self._send_uid(
            sender.id,
            {
                "type": "challenge_sent",
                "challengeId": challenge.id,
                "toId": target.id,
                "toNickname": target.nickname,
                "side": side,
                "timeoutSeconds": self.challenge_seconds,
            },
        )
        self._send_uid(
            target.id,
            {
                "type": "challenge_received",
                "challengeId": challenge.id,
                "fromId": sender.id,
                "fromNickname": sender.nickname,
                "side": side,
                "timeoutSeconds": self.challenge_seconds,
            },
        )

    def _on_challenge_cancel(self, player: PlayerSession, msg: dict) -> None:
        challenge_id = msg.get("challengeId")
        challenge = self.challenges.get(challenge_id) if isinstance(challenge_id, str) else None
        if challenge is None:
            challenge = self._pending_challenge_for(player.id)
        if challenge is None or challenge.from_id != player.id:
            return

        self.challenges.pop(challenge.id, None)
        other = self.players.get(challenge.to_id)
        payload = {
            "type": "challenge_cancelled",
            "challengeId": challenge.id,
            "reason": f"{player.nickname} đã hủy lời mời thách đấu.",
        }
        self._send_uid(player.id, payload)
        if other is not None:
            self._send_uid(other.id, payload)

    def _on_challenge_respond(self, target: PlayerSession, msg: dict, now: float) -> None:
        challenge_id = msg.get("challengeId")
        if not isinstance(challenge_id, str):
            return
        challenge = self.challenges.get(challenge_id)
        if challenge is None or challenge.to_id != target.id:
            self._error_uid(target.id, "challenge_missing", "Lời mời thách đấu không còn tồn tại.")
            return

        self.challenges.pop(challenge.id, None)
        challenger = self.players.get(challenge.from_id)
        if challenger is None:
            self._send_uid(
                target.id,
                {
                    "type": "challenge_cancelled",
                    "challengeId": challenge.id,
                    "reason": "Người thách đấu đã rời sảnh chờ.",
                },
            )
            return

        accept = bool(msg.get("accept"))
        if not accept:
            declined_payload = {
                "type": "challenge_declined",
                "challengeId": challenge.id,
                "byId": target.id,
                "byNickname": target.nickname,
            }
            self._send_uid(challenger.id, declined_payload)
            self._send_uid(target.id, declined_payload)
            return

        if challenger.status != "idle" or target.status != "idle":
            self._error_uid(target.id, "player_busy", "Một trong hai người chơi không còn sẵn sàng.")
            return

        if challenge.side == "king":
            seat0_is_king = True
        elif challenge.side == "slave":
            seat0_is_king = False
        else:
            seat0_is_king = bool(self._rng.randint(0, 1))

        seed = self._rng.randint(1, 2_147_483_647)
        match = Match(seat0_is_king, seed=seed)
        online_match = OnlineMatch(
            match=match,
            seat_players=[challenger.id, target.id],
            seat_nicknames=[challenger.nickname, target.nickname],
            turn_deadline=now + self.turn_seconds,
        )
        self.matches[match.id] = online_match
        challenger.status = "in_match"
        challenger.match_id = match.id
        target.status = "in_match"
        target.match_id = match.id

        self._broadcast_players()
        for seat in range(2):
            pid = online_match.seat_players[seat]
            self._send_uid(
                pid,
                {
                    "type": "match_start",
                    "matchId": match.id,
                    "seat": seat,
                    "ownNickname": online_match.seat_nicknames[seat],
                    "enemyNickname": online_match.seat_nicknames[1 - seat],
                },
            )
        self._send_match_state(online_match, now)

    def _on_card_command(self, player: PlayerSession, msg: dict, lock: bool, now: float) -> None:
        if player.match_id is None:
            return
        online_match = self.matches.get(player.match_id)
        if online_match is None:
            return

        match_id = msg.get("matchId")
        if isinstance(match_id, str) and match_id != online_match.match.id:
            return

        turn = msg.get("turn")
        if isinstance(turn, int) and turn != online_match.match.turn:
            return

        seat = online_match.seat_of(player.id)
        card_id = msg.get("cardId")
        sequence = msg.get("sequence")
        if seat < 0 or not isinstance(card_id, int) or not isinstance(sequence, int):
            return

        if lock:
            if not online_match.match.lock(seat, card_id, sequence):
                return
            if online_match.match.locked[0] and online_match.match.locked[1]:
                if online_match.match.resolve(timeout=False):
                    online_match.reveal_deadline = now + self.reveal_seconds
                    self._record_match_if_finished(online_match)
            self._send_match_state(online_match, now)
        else:
            if not online_match.match.select(seat, card_id, sequence):
                return
            self._send_uid(player.id, self.build_match_state(online_match, seat, now))

    def _on_leave_match(self, player: PlayerSession, now: float) -> None:
        if player.match_id is None:
            return
        online_match = self.matches.get(player.match_id)
        if online_match is None:
            player.status = "idle"
            player.match_id = None
            self._broadcast_players()
            return

        seat = online_match.seat_of(player.id)
        if seat >= 0:
            if not online_match.match.finished:
                online_match.forfeit = True
                online_match.match.forfeit(seat, f"{player.nickname} đã rời bàn chơi.")
                self._record_match_if_finished(online_match)
                other_id = online_match.seat_players[1 - seat]
                if other_id in self.players:
                    self._send_uid(other_id, self.build_match_state(online_match, 1 - seat, now))
            assert online_match.left_seats is not None
            online_match.left_seats.add(seat)
            if len(online_match.left_seats) >= 2:
                self.matches.pop(online_match.match.id, None)

        player.status = "idle"
        player.match_id = None
        self._broadcast_players()

    def _on_return_lobby(self, player: PlayerSession, now: float) -> None:
        if player.match_id is not None:
            online_match = self.matches.get(player.match_id)
            if online_match is not None:
                seat = online_match.seat_of(player.id)
                if not online_match.match.finished and seat >= 0:
                    self._on_leave_match(player, now)
                    return
                if seat >= 0:
                    assert online_match.left_seats is not None
                    online_match.left_seats.add(seat)
                    if len(online_match.left_seats) >= 2:
                        self.matches.pop(online_match.match.id, None)
        player.status = "idle"
        player.match_id = None
        self._send_uid(player.id, {"type": "players_update", "players": self._public_players()})
        self._broadcast_players(exclude_uid=player.id)

    def handle_disconnect(self, conn_id: str, now: Optional[float] = None) -> None:
        if now is None:
            now = time.monotonic()
        uid = self.conn_to_uid.pop(conn_id, None)
        if uid is None:
            return
        if self.uid_to_conn.get(uid) == conn_id:
            self.uid_to_conn.pop(uid, None)
        else:
            return

        player = self.players.pop(uid, None)
        if player is None:
            return

        for cid in list(self.challenges.keys()):
            ch = self.challenges[cid]
            if ch.from_id == uid or ch.to_id == uid:
                self.challenges.pop(cid, None)
                other_id = ch.to_id if ch.from_id == uid else ch.from_id
                if other_id in self.players:
                    self._send_uid(
                        other_id,
                        {
                            "type": "challenge_cancelled",
                            "challengeId": cid,
                            "reason": f"{player.nickname} đã mất kết nối.",
                        },
                    )

        if player.match_id is not None:
            online_match = self.matches.get(player.match_id)
            if online_match is not None:
                seat = online_match.seat_of(uid)
                if seat >= 0:
                    if not online_match.match.finished:
                        online_match.forfeit = True
                        online_match.match.forfeit(seat, f"{player.nickname} đã mất kết nối.")
                        self._record_match_if_finished(online_match)
                        other_id = online_match.seat_players[1 - seat]
                        if other_id in self.players:
                            self._send_uid(other_id, self.build_match_state(online_match, 1 - seat, now))
                    assert online_match.left_seats is not None
                    online_match.left_seats.add(seat)
                    if len(online_match.left_seats) >= 2:
                        self.matches.pop(online_match.match.id, None)

        self._broadcast_players()

    def tick(self, now: Optional[float] = None) -> None:
        if now is None:
            now = time.monotonic()

        for cid in list(self.challenges.keys()):
            ch = self.challenges[cid]
            if now >= ch.expires_at:
                self.challenges.pop(cid, None)
                payload = {"type": "challenge_expired", "challengeId": cid}
                if ch.from_id in self.players:
                    self._send_uid(ch.from_id, payload)
                if ch.to_id in self.players:
                    self._send_uid(ch.to_id, payload)

        for mid in list(self.matches.keys()):
            om = self.matches[mid]
            m = om.match
            if m.finished:
                continue
            if not m.awaiting_next_turn:
                if now >= om.turn_deadline:
                    if m.resolve(timeout=True):
                        om.reveal_deadline = now + self.reveal_seconds
                        self._record_match_if_finished(om)
                        self._send_match_state(om, now)
            else:
                if now >= om.reveal_deadline:
                    m.next_turn()
                    if m.finished:
                        self._record_match_if_finished(om)
                    else:
                        om.turn_deadline = now + self.turn_seconds
                    self._send_match_state(om, now)

    def _send_match_state(self, online_match: OnlineMatch, now: float) -> None:
        for seat in range(2):
            pid = online_match.seat_players[seat]
            if pid in self.players and (online_match.left_seats is None or seat not in online_match.left_seats):
                self._send_uid(pid, self.build_match_state(online_match, seat, now))

    def build_match_state(self, online_match: OnlineMatch, seat: int, now: float) -> dict:
        m = online_match.match
        enemy_seat = 1 - seat
        remaining = 0.0 if (m.finished or m.awaiting_next_turn) else max(0.0, online_match.turn_deadline - now)
        return {
            "type": "match_state",
            "matchId": m.id,
            "seat": seat,
            "ownNickname": online_match.seat_nicknames[seat],
            "enemyNickname": online_match.seat_nicknames[enemy_seat],
            "turn": m.turn,
            "reserve": m.reserve,
            "ownCoins": m.coins[seat],
            "enemyCoins": m.coins[enemy_seat],
            "ownHand": [{"id": c.id, "kind": int(c.kind)} for c in m.hands[seat]],
            "enemyHandCount": len(m.hands[enemy_seat]),
            "ownSelectedId": m.selected[seat],
            "ownLocked": m.locked[seat],
            "enemyLocked": m.locked[enemy_seat],
            "awaitingNextTurn": m.awaiting_next_turn,
            "remainingSeconds": round(remaining, 2),
            "finished": m.finished,
            "loserSeat": m.loser,
            "reason": m.reason,
            "forfeit": online_match.forfeit,
            "history": [r.to_dict() for r in m.history],
        }
