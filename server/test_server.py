import os
import random
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from game_rules import Kind, Match, PlayingCard, compare_kinds
from lobby import LobbyManager
from storage import PlayerStore


class TestGameRules(unittest.TestCase):
    def test_compare_all_pairs(self) -> None:
        matrix = [
            [0, 1, -1],
            [-1, 0, 1],
            [1, -1, 0],
        ]
        for a in range(3):
            for b in range(3):
                if a == 0 and b == 0:
                    with self.assertRaises(ValueError):
                        compare_kinds(Kind.KING, Kind.KING)
                else:
                    self.assertEqual(compare_kinds(Kind(a), Kind(b)), matrix[a][b])

    def test_end_condition_priority_five_coins_over_citizen_extinction(self) -> None:
        m = Match(True, seed=17)
        m.hands[0] = [PlayingCard(0, Kind.CITIZEN)]
        m.hands[1] = [PlayingCard(3, Kind.KING)]
        m.reserve = 0
        m.coins[0] = 4
        self.assertTrue(m.lock(0, 0, 1))
        self.assertTrue(m.lock(1, 3, 1))
        self.assertTrue(m.resolve())
        self.assertTrue(m.finished)
        self.assertEqual(m.loser, 0)
        self.assertIn("5 coin", m.reason)

    def test_citizen_extinction_deposes_king(self) -> None:
        m = Match(True, seed=5)
        m.hands[0] = [PlayingCard(0, Kind.CITIZEN), PlayingCard(1, Kind.KING)]
        m.hands[1] = [PlayingCard(3, Kind.CITIZEN)]
        m.reserve = 0
        self.assertTrue(m.lock(0, 0, 1))
        self.assertTrue(m.lock(1, 3, 1))
        self.assertTrue(m.resolve())
        self.assertTrue(m.finished)
        self.assertEqual(m.loser, 0)
        self.assertIn("Citizen", m.reason)

    def test_scarce_refill_alternates_priority(self) -> None:
        for turn in (1, 2):
            m = Match(True, seed=9)
            m.hands[0] = [PlayingCard(0, Kind.CITIZEN), PlayingCard(2, Kind.SLAVE)]
            m.hands[1] = [PlayingCard(3, Kind.CITIZEN), PlayingCard(4, Kind.SLAVE), PlayingCard(5, Kind.CITIZEN)]
            m.hands[0].append(PlayingCard(1, Kind.KING))
            m.turn = turn
            m.reserve = 1
            self.assertTrue(m.lock(0, 0, 1))
            self.assertTrue(m.lock(1, 3, 1))
            self.assertTrue(m.resolve())
            m.next_turn()
            self.assertEqual(len(m.hands[(turn - 1) % 2]), 3)
            self.assertEqual(len(m.hands[turn % 2]), 2)

    def test_fuzz_500_matches(self) -> None:
        for seed in range(500):
            m = Match(seed % 2 == 0, seed=seed)
            rng = random.Random(seed ^ 58123)
            moves = 0
            while not m.finished and moves < 250:
                ok, issue = m.validate()
                self.assertTrue(ok, issue)
                if seed % 7 == 0:
                    self.assertTrue(m.resolve(timeout=True))
                else:
                    for seat in (0, 1):
                        cid = rng.choice(m.hands[seat]).id
                        self.assertTrue(m.lock(seat, cid, m.last_sequence[seat] + 1))
                    self.assertTrue(m.resolve(timeout=False))
                moves += 1
                ok, issue = m.validate()
                self.assertTrue(ok, issue)
                m.next_turn()
                ok, issue = m.validate()
                self.assertTrue(ok, issue)
            self.assertTrue(m.finished)


class TestLobbyAndPvP(unittest.TestCase):
    def setUp(self) -> None:
        self.inbox = {}
        self.store = PlayerStore(":memory:")

        def send_fn(conn_id: str, payload: dict) -> None:
            self.inbox.setdefault(conn_id, []).append(payload)

        self.lobby = LobbyManager(
            send_fn=send_fn,
            store=self.store,
            turn_seconds=30.0,
            reveal_seconds=2.5,
            challenge_seconds=30.0,
            rng=random.Random(42),
        )

    def tearDown(self) -> None:
        self.store.close()

    def pop_messages(self, conn_id: str) -> list:
        msgs = list(self.inbox.get(conn_id, []))
        self.inbox[conn_id] = []
        return msgs

    def register(self, conn_id: str, uid: str, nick: str, now: float = 0.0) -> None:
        self.lobby.handle_message(conn_id, {"type": "auth", "uid": uid}, now=now)
        self.pop_messages(conn_id)
        self.lobby.handle_message(conn_id, {"type": "register", "uid": uid, "nickname": nick}, now=now)

    def test_persistent_uid_registration_lock_and_offline_uniqueness(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            db_path = os.path.join(tmp, "players.db")
            inbox = {}

            def send_fn(cid: str, payload: dict) -> None:
                inbox.setdefault(cid, []).append(payload)

            s1 = PlayerStore(db_path)
            l1 = LobbyManager(send_fn=send_fn, store=s1)

            # First connection asks for nickname
            l1.handle_message("c1", {"type": "auth", "uid": "uid_device_0001"}, now=1.0)
            self.assertEqual(inbox["c1"][-1]["type"], "need_nickname")

            # Invalid nickname rejected
            l1.handle_message("c1", {"type": "register", "uid": "uid_device_0001", "nickname": "  "}, now=2.0)
            self.assertEqual(inbox["c1"][-1]["code"], "invalid_nickname")

            # Register valid nickname
            l1.handle_message("c1", {"type": "register", "uid": "uid_device_0001", "nickname": "Alice"}, now=3.0)
            self.assertEqual(inbox["c1"][-1]["type"], "welcome")
            self.assertEqual(inbox["c1"][-1]["playerId"], "uid_device_0001")
            self.assertEqual(inbox["c1"][-1]["nickname"], "Alice")

            # Disconnect Alice and recreate server on the same DB file
            l1.handle_disconnect("c1", now=4.0)
            s1.close()

            inbox.clear()
            s2 = PlayerStore(db_path)
            l2 = LobbyManager(send_fn=send_fn, store=s2)

            # Another device cannot take Alice's nickname even while Alice is offline
            l2.handle_message("c2", {"type": "auth", "uid": "uid_device_0002"}, now=5.0)
            self.assertEqual(inbox["c2"][-1]["type"], "need_nickname")
            l2.handle_message("c2", {"type": "register", "uid": "uid_device_0002", "nickname": "alice"}, now=6.0)
            self.assertEqual(inbox["c2"][-1]["code"], "nickname_taken")

            # Alice reconnects with her UID -> auto-welcome, no nickname prompt
            l2.handle_message("c3", {"type": "auth", "uid": "uid_device_0001"}, now=7.0)
            self.assertEqual(inbox["c3"][-1]["type"], "welcome")
            self.assertEqual(inbox["c3"][-1]["nickname"], "Alice")

            # Attempting to re-register the same UID with a different name keeps the locked name
            l2.handle_message("c3", {"type": "register", "uid": "uid_device_0001", "nickname": "Bob"}, now=8.0)
            self.assertEqual(inbox["c3"][-1]["nickname"], "Alice")
            s2.close()

    def test_challenge_decline_cancel_and_expire(self) -> None:
        self.register("c1", "uid_alice_001", "Alice", now=0.0)
        self.register("c2", "uid_bob_0002", "Bob", now=0.0)
        self.pop_messages("c1")
        self.pop_messages("c2")

        self.lobby.handle_message("c1", {"type": "challenge_send", "targetId": "uid_bob_0002", "side": "king"}, now=1.0)
        sent = self.pop_messages("c1")[0]
        recv = self.pop_messages("c2")[0]
        self.assertEqual(sent["type"], "challenge_sent")
        self.assertEqual(recv["type"], "challenge_received")
        cid = sent["challengeId"]

        self.lobby.handle_message("c2", {"type": "challenge_respond", "challengeId": cid, "accept": False}, now=2.0)
        self.assertEqual(self.pop_messages("c1")[0]["type"], "challenge_declined")
        self.assertEqual(self.pop_messages("c2")[0]["type"], "challenge_declined")

        self.lobby.handle_message("c1", {"type": "challenge_send", "targetId": "uid_bob_0002", "side": "slave"}, now=3.0)
        cid2 = self.pop_messages("c1")[0]["challengeId"]
        self.pop_messages("c2")
        self.lobby.handle_message("c1", {"type": "challenge_cancel", "challengeId": cid2}, now=4.0)
        self.assertEqual(self.pop_messages("c1")[0]["type"], "challenge_cancelled")
        self.assertEqual(self.pop_messages("c2")[0]["type"], "challenge_cancelled")

        self.lobby.handle_message("c1", {"type": "challenge_send", "targetId": "uid_bob_0002", "side": "random"}, now=10.0)
        self.pop_messages("c1")
        self.pop_messages("c2")
        self.lobby.tick(now=40.5)
        self.assertEqual(self.pop_messages("c1")[0]["type"], "challenge_expired")
        self.assertEqual(self.pop_messages("c2")[0]["type"], "challenge_expired")

    def test_accept_challenge_privacy_and_full_match_flow(self) -> None:
        self.register("c1", "uid_alice_001", "Alice", now=0.0)
        self.register("c2", "uid_bob_0002", "Bob", now=0.0)
        self.pop_messages("c1")
        self.pop_messages("c2")

        self.lobby.handle_message("c1", {"type": "challenge_send", "targetId": "uid_bob_0002", "side": "king"}, now=1.0)
        cid = self.pop_messages("c1")[0]["challengeId"]
        self.pop_messages("c2")

        self.lobby.handle_message("c2", {"type": "challenge_respond", "challengeId": cid, "accept": True}, now=2.0)
        p1_msgs = self.pop_messages("c1")
        p2_msgs = self.pop_messages("c2")

        s1 = [m for m in p1_msgs if m["type"] == "match_state"][-1]
        s2 = [m for m in p2_msgs if m["type"] == "match_state"][-1]
        mid = s1["matchId"]

        self.assertNotIn("enemyHand", s1)
        self.assertNotIn("enemyHand", s2)
        self.assertEqual(s1["ownHand"][0]["kind"], int(Kind.KING))
        self.assertEqual(s2["ownHand"][0]["kind"], int(Kind.SLAVE))

        self.lobby.handle_message("c1", {"type": "select_card", "matchId": mid, "turn": 1, "cardId": 0, "sequence": 1}, now=3.0)
        self.assertEqual(len(self.pop_messages("c2")), 0)
        s1_sel = self.pop_messages("c1")[-1]
        self.assertEqual(s1_sel["ownSelectedId"], 0)

        self.lobby.handle_message("c1", {"type": "lock_card", "matchId": mid, "turn": 1, "cardId": 0, "sequence": 2}, now=4.0)
        s2_after_lock = self.pop_messages("c2")[-1]
        self.assertTrue(s2_after_lock["enemyLocked"])
        self.assertEqual(len(s2_after_lock["history"]), 0)
        self.pop_messages("c1")

        self.lobby.handle_message("c2", {"type": "lock_card", "matchId": mid, "turn": 1, "cardId": 4, "sequence": 1}, now=5.0)
        s1_rev = self.pop_messages("c1")[-1]
        s2_rev = self.pop_messages("c2")[-1]
        self.assertTrue(s1_rev["awaitingNextTurn"])
        self.assertEqual(s2_rev["ownCoins"], 1)
        self.assertEqual(len(s1_rev["history"]), 1)

        self.lobby.tick(now=8.0)
        s1_t2 = self.pop_messages("c1")[-1]
        s2_t2 = self.pop_messages("c2")[-1]
        self.assertEqual(s1_t2["turn"], 2)
        self.assertFalse(s1_t2["awaitingNextTurn"])
        self.assertEqual(s1_t2["reserve"], 12)
        self.assertEqual(sum(1 for c in s2_t2["ownHand"] if c["kind"] == int(Kind.SLAVE)), 2)

    def test_timeout_disconnect_forfeit_and_stats_recorded(self) -> None:
        self.register("c1", "uid_alice_001", "Alice", now=0.0)
        self.register("c2", "uid_bob_0002", "Bob", now=0.0)
        self.lobby.handle_message("c1", {"type": "challenge_send", "targetId": "uid_bob_0002", "side": "random"}, now=1.0)
        cid = self.pop_messages("c1")[-1]["challengeId"]
        self.pop_messages("c2")
        self.lobby.handle_message("c2", {"type": "challenge_respond", "challengeId": cid, "accept": True}, now=2.0)
        self.pop_messages("c1")
        self.pop_messages("c2")

        self.lobby.tick(now=33.0)
        s1 = self.pop_messages("c1")[-1]
        self.assertTrue(s1["awaitingNextTurn"])
        self.assertEqual(len(s1["history"]), 1)

        self.lobby.handle_disconnect("c2", now=34.0)
        p1_msgs = self.pop_messages("c1")
        final_state = [m for m in p1_msgs if m["type"] == "match_state"][-1]
        self.assertTrue(final_state["finished"])
        self.assertTrue(final_state["forfeit"])
        self.assertEqual(final_state["loserSeat"], 1)

        alice_stats = self.store.get_by_uid("uid_alice_001")
        bob_stats = self.store.get_by_uid("uid_bob_0002")
        self.assertEqual(alice_stats["wins"], 1)
        self.assertEqual(bob_stats["losses"], 1)

    def test_leaderboard_ordering_and_self_entry(self) -> None:
        self.register("c1", "uid_alice_001", "Alice", now=1.0)
        self.register("c2", "uid_bob_0002", "Bob", now=2.0)
        self.register("c3", "uid_cara_003", "Cara", now=3.0)
        self.pop_messages("c1")
        self.pop_messages("c2")
        self.pop_messages("c3")

        # Alice: 2W 1D 0L -> 7 pts; Cara: 2W 0D 0L -> 6 pts; Bob: 0W 1D 2L -> 1 pt
        self.store.record_match_result("uid_alice_001", "uid_bob_0002", loser_seat=1)
        self.store.record_match_result("uid_alice_001", "uid_bob_0002", loser_seat=1)
        self.store.record_match_result("uid_alice_001", "uid_bob_0002", loser_seat=-1)
        self.store.record_match_result("uid_cara_003", "uid_bob_0002", loser_seat=1)
        self.store.record_match_result("uid_cara_003", "uid_bob_0002", loser_seat=1)

        # Verify ordering & selfEntry for Bob (rank 3)
        self.lobby.handle_message("c2", {"type": "get_leaderboard"}, now=4.0)
        lb = self.pop_messages("c2")[-1]
        self.assertEqual(lb["type"], "leaderboard")
        self.assertEqual(lb["totalPlayers"], 3)
        self.assertEqual([e["nickname"] for e in lb["entries"]], ["Alice", "Cara", "Bob"])
        self.assertEqual(lb["entries"][0]["points"], 7)
        self.assertEqual(lb["entries"][1]["winRate"], 100.0)
        self.assertEqual(lb["selfEntry"]["rank"], 3)
        self.assertEqual(lb["selfEntry"]["uid"], "uid_bob_0002")
        self.assertEqual(lb["selfEntry"]["points"], 1)


if __name__ == "__main__":
    unittest.main()
