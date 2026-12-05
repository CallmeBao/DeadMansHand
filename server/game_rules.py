from __future__ import annotations

from dataclasses import dataclass, field
from enum import IntEnum
import random
import uuid
from typing import List, Optional, Tuple


class Kind(IntEnum):
    KING = 0
    CITIZEN = 1
    SLAVE = 2


@dataclass
class PlayingCard:
    id: int
    kind: Kind


@dataclass
class TurnRecord:
    turn: int
    a: Kind
    b: Kind
    text: str
    coinA: int
    coinB: int
    winner: int
    kingSeatBefore: int
    kingSeatAfter: int
    reserveAfter: int
    handA: int
    handB: int

    def to_dict(self) -> dict:
        return {
            "turn": self.turn,
            "a": int(self.a),
            "b": int(self.b),
            "text": self.text,
            "coinA": self.coinA,
            "coinB": self.coinB,
            "winner": self.winner,
            "kingSeatBefore": self.kingSeatBefore,
            "kingSeatAfter": self.kingSeatAfter,
            "reserveAfter": self.reserveAfter,
            "handA": self.handA,
            "handB": self.handB,
        }


def compare_kinds(a: Kind, b: Kind) -> int:
    if a not in (Kind.KING, Kind.CITIZEN, Kind.SLAVE) or b not in (Kind.KING, Kind.CITIZEN, Kind.SLAVE):
        raise ValueError("Invalid card kind")
    if a == Kind.KING and b == Kind.KING:
        raise ValueError("Exactly one King must exist.")
    if a == b:
        return 0
    if (
        (a == Kind.KING and b == Kind.CITIZEN)
        or (a == Kind.CITIZEN and b == Kind.SLAVE)
        or (a == Kind.SLAVE and b == Kind.KING)
    ):
        return 1
    return -1


class Match:
    def __init__(self, player_is_king: bool, seed: Optional[int] = None) -> None:
        self.id: str = uuid.uuid4().hex
        self.turn: int = 1
        self.reserve: int = 12
        self.coins: List[int] = [0, 0]
        self.selected: List[int] = [-1, -1]
        self.last_sequence: List[int] = [0, 0]
        self.hands: List[List[PlayingCard]] = [
            [
                PlayingCard(0, Kind.KING if player_is_king else Kind.SLAVE),
                PlayingCard(1, Kind.CITIZEN),
                PlayingCard(2, Kind.CITIZEN),
            ],
            [
                PlayingCard(3, Kind.SLAVE if player_is_king else Kind.KING),
                PlayingCard(4, Kind.CITIZEN),
                PlayingCard(5, Kind.CITIZEN),
            ],
        ]
        self.history: List[TurnRecord] = []
        self.locked: List[bool] = [False, False]
        self.finished: bool = False
        self.loser: int = -1
        self.reason: str = ""
        self.awaiting_next_turn: bool = False
        self._random = random.Random(seed)
        self._next_card_id: int = 6

    @property
    def king_seat(self) -> int:
        for seat in range(2):
            for card in self.hands[seat]:
                if card.kind == Kind.KING:
                    return seat
        return -1

    @property
    def citizen_count(self) -> int:
        count = self.reserve
        for seat in range(2):
            for card in self.hands[seat]:
                if card.kind == Kind.CITIZEN:
                    count += 1
        return count

    def _find(self, seat: int, card_id: int) -> Optional[PlayingCard]:
        if seat < 0 or seat > 1:
            return None
        for card in self.hands[seat]:
            if card.id == card_id:
                return card
        return None

    def _can_command(self, seat: int, card_id: int, sequence: int) -> bool:
        return (
            0 <= seat <= 1
            and not self.finished
            and not self.awaiting_next_turn
            and not self.locked[seat]
            and sequence > self.last_sequence[seat]
            and self._find(seat, card_id) is not None
        )

    def select(self, seat: int, card_id: int, sequence: int) -> bool:
        if not self._can_command(seat, card_id, sequence):
            return False
        self.selected[seat] = card_id
        self.last_sequence[seat] = sequence
        return True

    def lock(self, seat: int, card_id: int, sequence: int) -> bool:
        if not self._can_command(seat, card_id, sequence):
            return False
        self.selected[seat] = card_id
        self.locked[seat] = True
        self.last_sequence[seat] = sequence
        return True

    def resolve(self, timeout: bool = False) -> bool:
        if self.finished or self.awaiting_next_turn or (not timeout and (not self.locked[0] or not self.locked[1])):
            return False

        played: List[Optional[PlayingCard]] = [None, None]
        for seat in range(2):
            card = self._find(seat, self.selected[seat])
            if card is None:
                if not timeout or len(self.hands[seat]) == 0:
                    return False
                card = self._random.choice(self.hands[seat])
            played[seat] = card

        p0 = played[0]
        p1 = played[1]
        assert p0 is not None and p1 is not None

        a, b = p0.kind, p1.kind
        result = compare_kinds(a, b)
        king_before = self.king_seat

        for seat, card in enumerate((p0, p1)):
            self.selected[seat] = card.id
            self.locked[seat] = True
            self.hands[seat].remove(card)

        if a == Kind.CITIZEN and b == Kind.CITIZEN:
            self.coins[king_before] += 1
            detail = "Hai Citizen rời bàn. Người giữ King nhận 1 coin."
        elif result == 0:
            self.hands[0].append(p0)
            self.hands[1].append(p1)
            detail = "Hai Slave hòa; cả hai trở về tay."
        else:
            winner_seat = 0 if result > 0 else 1
            loser_seat = 1 - winner_seat
            self.coins[loser_seat] += 1
            win_card = played[winner_seat]
            lose_card = played[loser_seat]
            assert win_card is not None and lose_card is not None
            winner_kind = win_card.kind
            loser_kind = lose_card.kind

            if winner_kind == Kind.SLAVE:
                win_card.kind = Kind.KING
            self.hands[winner_seat].append(win_card)

            if loser_kind == Kind.CITIZEN:
                lose_card.kind = Kind.SLAVE
                self.hands[loser_seat].append(lose_card)

            suffix = (
                "Citizen hóa Slave."
                if loser_kind == Kind.CITIZEN
                else "Slave hóa King; King cũ rời bàn."
                if winner_kind == Kind.SLAVE
                else "Slave thua rời bàn."
            )
            detail = f"Ghế {loser_seat + 1} nhận 1 coin. {suffix}"

        self.history.append(
            TurnRecord(
                turn=self.turn,
                a=a,
                b=b,
                text=detail,
                coinA=self.coins[0],
                coinB=self.coins[1],
                winner=-1 if result == 0 else (0 if result > 0 else 1),
                kingSeatBefore=king_before,
                kingSeatAfter=self.king_seat,
                reserveAfter=self.reserve,
                handA=len(self.hands[0]),
                handB=len(self.hands[1]),
            )
        )
        self.awaiting_next_turn = True
        self._check_end_conditions()
        return True

    def next_turn(self) -> None:
        if self.finished or not self.awaiting_next_turn:
            return

        first = (self.turn - 1) % 2
        while self.reserve > 0 and (len(self.hands[0]) < 3 or len(self.hands[1]) < 3):
            for step in range(2):
                if self.reserve <= 0:
                    break
                seat = (first + step) % 2
                if len(self.hands[seat]) >= 3:
                    continue
                self.hands[seat].append(PlayingCard(self._next_card_id, Kind.CITIZEN))
                self._next_card_id += 1
                self.reserve -= 1

        self._check_end_conditions()
        if self.finished:
            return

        self.turn += 1
        self.awaiting_next_turn = False
        for seat in range(2):
            self.locked[seat] = False
            self.selected[seat] = -1

    def forfeit(self, seat: int, reason: str) -> bool:
        if self.finished or seat not in (0, 1):
            return False
        self.finished = True
        self.loser = seat
        self.reason = reason
        return True

    def _check_end_conditions(self) -> None:
        if self._finish_if(self.coins[0] >= 5, self.coins[1] >= 5, "Đạt 5 coin."):
            return
        if self.citizen_count == 0:
            k = self.king_seat
            if self._finish_if(k == 0, k == 1, "Không còn Citizen; người giữ King bị phế truất."):
                return
        if self.reserve == 0:
            self._finish_if(
                len(self.hands[0]) == 0,
                len(self.hands[1]) == 0,
                "Hết bài và xấp chung đã cạn.",
            )

    def _finish_if(self, a: bool, b: bool, reason: str) -> bool:
        if not a and not b:
            return False
        self.finished = True
        self.loser = -1 if a == b else (0 if a else 1)
        self.reason = f"Hòa: hai bên cùng thua. {reason}" if (a and b) else reason
        return True

    def validate(self) -> Tuple[bool, str]:
        if self.reserve < 0 or self.reserve > 12:
            return False, "Invalid reserve"

        seen = set()
        kings = 0
        for seat in range(2):
            if len(self.hands[seat]) > 3 or self.coins[seat] < 0:
                return False, "Invalid hand/coin count"
            for card in self.hands[seat]:
                if card is None or card.id in seen or card.kind not in (Kind.KING, Kind.CITIZEN, Kind.SLAVE):
                    return False, "Invalid/duplicate card"
                seen.add(card.id)
                if card.kind == Kind.KING:
                    kings += 1

        if kings != 1:
            return False, "Exactly one King must exist"

        return True, ""
