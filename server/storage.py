from __future__ import annotations

import os
import sqlite3
from typing import Dict, Optional, Tuple


class PlayerStore:
    def __init__(self, db_path: str = ":memory:") -> None:
        if db_path != ":memory:":
            parent = os.path.dirname(os.path.abspath(db_path))
            if parent:
                os.makedirs(parent, exist_ok=True)
        self._conn = sqlite3.connect(db_path, check_same_thread=False)
        self._conn.row_factory = sqlite3.Row
        self._conn.execute("PRAGMA journal_mode=WAL;")
        self._conn.execute(
            """
            CREATE TABLE IF NOT EXISTS players (
                uid TEXT PRIMARY KEY,
                nickname TEXT NOT NULL,
                nickname_lower TEXT NOT NULL UNIQUE,
                created_at REAL NOT NULL,
                last_seen_at REAL NOT NULL,
                wins INTEGER NOT NULL DEFAULT 0,
                losses INTEGER NOT NULL DEFAULT 0,
                draws INTEGER NOT NULL DEFAULT 0
            );
            """
        )
        self._conn.commit()

    def _row_to_dict(self, row: Optional[sqlite3.Row]) -> Optional[dict]:
        if row is None:
            return None
        return {
            "uid": row["uid"],
            "nickname": row["nickname"],
            "created_at": row["created_at"],
            "last_seen_at": row["last_seen_at"],
            "wins": row["wins"],
            "losses": row["losses"],
            "draws": row["draws"],
        }

    def get_by_uid(self, uid: str) -> Optional[dict]:
        cur = self._conn.execute("SELECT * FROM players WHERE uid = ?", (uid,))
        return self._row_to_dict(cur.fetchone())

    def register(self, uid: str, nickname: str, now: float) -> Tuple[Optional[dict], Optional[str]]:
        existing = self.get_by_uid(uid)
        if existing is not None:
            self.touch(uid, now)
            return self.get_by_uid(uid), None

        lowered = nickname.casefold()
        taken = self._conn.execute(
            "SELECT uid FROM players WHERE nickname_lower = ?",
            (lowered,),
        ).fetchone()
        if taken is not None:
            return None, "nickname_taken"

        try:
            self._conn.execute(
                """
                INSERT INTO players (uid, nickname, nickname_lower, created_at, last_seen_at)
                VALUES (?, ?, ?, ?, ?)
                """,
                (uid, nickname, lowered, float(now), float(now)),
            )
            self._conn.commit()
        except sqlite3.IntegrityError:
            existing_after = self.get_by_uid(uid)
            if existing_after is not None:
                return existing_after, None
            return None, "nickname_taken"

        return self.get_by_uid(uid), None

    def touch(self, uid: str, now: float) -> None:
        self._conn.execute(
            "UPDATE players SET last_seen_at = ? WHERE uid = ?",
            (float(now), uid),
        )
        self._conn.commit()

    def record_match_result(self, uid0: str, uid1: str, loser_seat: int) -> None:
        if loser_seat == -1:
            self._conn.execute("UPDATE players SET draws = draws + 1 WHERE uid IN (?, ?)", (uid0, uid1))
        elif loser_seat == 0:
            self._conn.execute("UPDATE players SET losses = losses + 1 WHERE uid = ?", (uid0,))
            self._conn.execute("UPDATE players SET wins = wins + 1 WHERE uid = ?", (uid1,))
        elif loser_seat == 1:
            self._conn.execute("UPDATE players SET wins = wins + 1 WHERE uid = ?", (uid0,))
            self._conn.execute("UPDATE players SET losses = losses + 1 WHERE uid = ?", (uid1,))
        self._conn.commit()

    def get_leaderboard(self, limit: int = 50, self_uid: Optional[str] = None) -> dict:
        rows = self._conn.execute(
            """
            SELECT uid, nickname, wins, losses, draws, created_at
            FROM players
            ORDER BY (wins * 3 + draws) DESC, wins DESC, losses ASC, created_at ASC, uid ASC
            """
        ).fetchall()

        entries = []
        self_entry = None
        for idx, row in enumerate(rows, start=1):
            wins = int(row["wins"])
            losses = int(row["losses"])
            draws = int(row["draws"])
            matches = wins + losses + draws
            entry = {
                "rank": idx,
                "uid": row["uid"],
                "nickname": row["nickname"],
                "wins": wins,
                "losses": losses,
                "draws": draws,
                "points": wins * 3 + draws,
                "matches": matches,
                "winRate": round(wins * 100.0 / matches, 1) if matches > 0 else 0.0,
            }
            if len(entries) < limit:
                entries.append(entry)
            if self_uid is not None and row["uid"] == self_uid:
                self_entry = entry

        return {
            "totalPlayers": len(rows),
            "entries": entries,
            "selfEntry": self_entry,
        }

    def close(self) -> None:
        self._conn.close()
