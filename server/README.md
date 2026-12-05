# Dead Man's Hand — PvP Relay & Authoritative Match Server

Máy chủ trung gian WebSocket (`wss://`) chạy luật **Dead Man's Hand 2.0** tập trung trên VPS để hai người chơi qua Internet không bị rò rỉ bài của đối thủ và không cần mở port phía client.

Docker Compose chỉ mở cổng nội bộ `127.0.0.1:23023` (có thể đổi trong `.env`), đi qua **Nginx trên aaPanel** (port `80`/`443`) để không bị xung đột port với các website/app khác.

## Cấu trúc thư mục `server/`

- `game_rules.py`: Bộ luật chuẩn (King–Citizen–Slave, 12 Citizen kho chung, 5 coin nợ thua trận, điều kiện kết thúc theo thứ tự ưu tiên).
- `lobby.py`: Quản lý sảnh chờ, danh sách người chơi online, gửi/hủy/chấp nhận/từ chối thách đấu và đồng bộ trạng thái trận.
- `ws_server.py`: Dịch vụ WebSocket (`/ws`) + HTTP `/health` và `/`.
- `Dockerfile`, `docker-compose.yml`: Chạy container Python trên `127.0.0.1:23023` (không đụng port `80`/`443`).
- `nginx-aapanel.conf`: Đoạn cấu hình Reverse Proxy chuẩn WebSocket để dán vào aaPanel.

## Triển khai nhanh trên VPS dùng aaPanel + Nginx

1. **Trỏ tên miền (DNS)**:
   - Tạo bản ghi `A` (ví dụ `pvp.tenmiencuaban.com`) trỏ về IP công khai của VPS.

2. **Chạy container server**:
   ```bash
   cd server
   cp .env.example .env
   docker compose up -d --build
   curl http://127.0.0.1:23023/health
   # Kết quả mong đợi: {"status": "ok", "online": 0, "matches": 0}
   ```

3. **Tạo Site trên aaPanel**:
   - Vào **Website → Add site**.
   - **Domain**: nhập `pvp.tenmiencuaban.com`.
   - **PHP version**: chọn **Static** (không cần database).

4. **Bật SSL (`wss://`) trên aaPanel**:
   - Bấm vào tên site vừa tạo → tab **SSL → Let's Encrypt** → chọn domain → **Apply**.
   - Bật **Force HTTPS**.

5. **Cấu hình Reverse Proxy (WebSocket) trên aaPanel**:
   - Trong site settings → tab **Reverse Proxy → Add Reverse Proxy**:
     - **Proxy Name**: `dmh-pvp`
     - **Target URL**: `http://127.0.0.1:23023` (đổi port nếu đã đổi `HOST_PORT`)
     - **Send Domain**: `$host`
     - Bấm **Save**.
   - Bấm nút **Config** (hoặc **Conf**) ngay trên dòng Reverse Proxy `dmh-pvp` vừa tạo, dán nội dung từ [nginx-aapanel.conf](./nginx-aapanel.conf) vào rồi **Save** (quan trọng để Nginx giữ kết nối `Upgrade` / `Connection` cho WebSocket và không bị timeout sau 60s).

6. **Kiểm tra lại**:
   ```bash
   curl https://pvp.tenmiencuaban.com/health
   # Kết quả mong đợi: {"status": "ok", "online": 0, "matches": 0}
   ```

## Kết nối từ Client Unity

- Trong game, chọn **PVP ONLINE** (hoặc vào **CÀI ĐẶT**) và nhập tên miền:
  - `pvp.tenmiencuaban.com` (game tự chuẩn hóa thành `wss://pvp.tenmiencuaban.com/ws`)
  - hoặc nhập đầy đủ `wss://pvp.tenmiencuaban.com/ws`.
- Để gán sẵn tên miền mặc định vào bản build game, sửa `DefaultServerUrl` trong `Assets/DeadMansHand/Runtime/OnlineProtocol.cs`.

## Chạy Unit Test cho Server

```bash
cd server
python3 -m unittest test_server.py -v
```
