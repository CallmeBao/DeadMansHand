from __future__ import annotations

import asyncio
from http import HTTPStatus
import json
import logging
import os
import signal
import time
import uuid
from typing import Dict

from websockets.asyncio.server import ServerConnection, serve
from websockets.datastructures import Headers
from websockets.http11 import Request, Response

from lobby import LobbyManager
from storage import PlayerStore


logging.basicConfig(
    level=os.environ.get("LOG_LEVEL", "INFO"),
    format="%(asctime)s [%(levelname)s] %(message)s",
)
logger = logging.getLogger("dmh-pvp")


class WebSocketServer:
    def __init__(self) -> None:
        self.connections: Dict[str, ServerConnection] = {}
        self.send_queues: Dict[str, asyncio.Queue] = {}
        data_dir = os.environ.get("DATA_DIR", os.path.join(os.path.dirname(os.path.abspath(__file__)), "data"))
        self.store = PlayerStore(os.path.join(data_dir, "players.db"))
        self.lobby = LobbyManager(
            send_fn=self._enqueue_send,
            store=self.store,
            kick_fn=self._kick_connection,
            turn_seconds=float(os.environ.get("TURN_SECONDS", "30")),
            reveal_seconds=float(os.environ.get("REVEAL_SECONDS", "2.6")),
            challenge_seconds=float(os.environ.get("CHALLENGE_SECONDS", "30")),
        )

    def _enqueue_send(self, conn_id: str, payload: dict) -> None:
        queue = self.send_queues.get(conn_id)
        if queue is None:
            return
        try:
            queue.put_nowait(json.dumps(payload, ensure_ascii=False))
        except Exception:
            logger.debug("Failed to enqueue message for %s", conn_id)

    def _kick_connection(self, conn_id: str, reason: str) -> None:
        ws = self.connections.get(conn_id)
        if ws is None:
            return
        try:
            asyncio.create_task(ws.close(1000, reason[:120]))
        except Exception:
            pass

    def process_request(self, connection: ServerConnection, request: Request) -> Response | None:
        if request.path == "/health":
            body = json.dumps(
                {
                    "status": "ok",
                    "online": len(self.lobby.players),
                    "matches": len(self.lobby.matches),
                }
            ).encode("utf-8")
            headers = Headers([("Content-Type", "application/json; charset=utf-8")])
            return Response(HTTPStatus.OK, "OK", headers, body)
        upgrade = request.headers.get("Upgrade", "").lower()
        if request.path == "/" and upgrade != "websocket":
            headers = Headers([("Content-Type", "text/plain; charset=utf-8")])
            return Response(HTTPStatus.OK, "OK", headers, b"Dead Man's Hand PvP Server Online\n")
        return None

    async def handle_client(self, websocket: ServerConnection) -> None:
        path = websocket.request.path if websocket.request else "/"
        if path not in ("/", "/ws"):
            await websocket.close(1008, "Unsupported path")
            return

        conn_id = uuid.uuid4().hex
        queue: asyncio.Queue = asyncio.Queue()
        self.connections[conn_id] = websocket
        self.send_queues[conn_id] = queue

        async def writer() -> None:
            try:
                while True:
                    raw = await queue.get()
                    if raw is None:
                        break
                    await websocket.send(raw)
            except Exception:
                pass

        writer_task = asyncio.create_task(writer())
        logger.info("Client connected: %s", conn_id)
        try:
            async for raw_message in websocket:
                if not isinstance(raw_message, str):
                    continue
                try:
                    data = json.loads(raw_message)
                except json.JSONDecodeError:
                    self._enqueue_send(conn_id, {"type": "error", "code": "bad_json", "message": "JSON không hợp lệ."})
                    continue
                self.lobby.handle_message(conn_id, data, time.monotonic())
        except Exception as exc:
            logger.debug("Connection closed (%s): %s", conn_id, exc)
        finally:
            self.lobby.handle_disconnect(conn_id, time.monotonic())
            self.connections.pop(conn_id, None)
            self.send_queues.pop(conn_id, None)
            try:
                queue.put_nowait(None)
            except Exception:
                pass
            await writer_task
            logger.info("Client disconnected: %s", conn_id)

    async def tick_loop(self, stop_event: asyncio.Event) -> None:
        while not stop_event.is_set():
            try:
                self.lobby.tick(time.monotonic())
            except Exception:
                logger.exception("Error inside lobby tick")
            try:
                await asyncio.wait_for(stop_event.wait(), timeout=0.25)
            except asyncio.TimeoutError:
                pass


async def main() -> None:
    port = int(os.environ.get("PORT", "8080"))
    server = WebSocketServer()
    stop_event = asyncio.Event()

    loop = asyncio.get_running_loop()
    for sig in (signal.SIGINT, signal.SIGTERM):
        try:
            loop.add_signal_handler(sig, stop_event.set)
        except NotImplementedError:
            pass

    ticker = asyncio.create_task(server.tick_loop(stop_event))
    logger.info("Starting Dead Man's Hand PvP WebSocket server on 0.0.0.0:%d", port)
    try:
        async with serve(
            server.handle_client,
            "0.0.0.0",
            port,
            process_request=server.process_request,
            max_size=16384,
            ping_interval=20,
            ping_timeout=20,
        ):
            await stop_event.wait()
    finally:
        ticker.cancel()
        try:
            await ticker
        except asyncio.CancelledError:
            pass
        server.store.close()


if __name__ == "__main__":
    asyncio.run(main())
