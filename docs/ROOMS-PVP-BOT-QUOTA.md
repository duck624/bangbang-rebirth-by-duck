# Mở rộng phòng chơi: PvP toàn người, Đấu bot & Quota cộng đồng

- **Nhánh:** `feat/rooms-pvp-bot-quota` (từ `main` `3d6b25a`)
- **Commit code:** `5b3d356f4f1e32064f184531de8e5801de1e870f`
- **Trạng thái:** Đã kiểm thử local & PostgreSQL 16 local, đã push nhánh; **chưa merge/deploy production**, **chưa chứng nhận tải VPS**.

---

## 1. Giới hạn mục tiêu (Cấu hình qua `BangBang:Beta:*` / `.env`)

| Hạng mục | Biến cấu hình | Giá trị mục tiêu (`.env.example` / Compose) | Validation |
| --- | --- | ---: | --- |
| Tổng phòng tồn tại (chờ + chọn + tải + đánh + kết quả giữ) | `BangBang__Beta__MaxTotalRooms` | **10** | `1..1024`, `>= MaxActiveMatches` |
| Trận đồng thời (gồm chọn tank / tải / đang đánh) | `BangBang__Beta__MaxActiveMatches` | **4** | `1..1024` |
| Phòng chờ tối đa (luôn bị chặn thêm bởi `MaxTotalRooms`) | `BangBang__Beta__MaxWaitingRooms` | **10** | `1..1024` |
| Người thật toàn server (gồm sảnh / phòng chờ / trận / slot reconnect) | `BangBang__Beta__MaxConnectedPlayers` | **20** | `1..10000` |
| Người thật tối đa mỗi phòng PvP | `BangBang__Beta__MaxHumansPerPvpRoom` | **10** | `2..10` |
| Người thật tối đa mỗi phòng đấu bot | `BangBang__Beta__MaxHumansPerBotRoom` | **5** | `1..5` |
| Giới hạn chung tương thích ngược | `BangBang__Beta__MaxHumansPerRoom` | **10** | `1..10` |
| Tổng bot tank đã giữ suất / đang đánh toàn server | `BangBang__Beta__MaxActiveBots` | **20** | `0..2048` |
| Replica backend | `deploy.replicas` | **1** | Cố định `1` |
| Đăng ký public | `BangBang__Beta__AllowRegistration` | **`false`** | Tắt ở beta |

> **Lưu ý:** Tổng phòng được kiểm trực tiếp bằng `_rooms.Count <= MaxTotalRooms` (không cộng `MaxWaitingRooms + MaxActiveMatches`). 20 online không bảo đảm mọi cách chia phòng đều có 20 người đánh cùng lúc (vd. 4 phòng `5h+5b` = 20 human + 20 bot; 4 trận PvP `2v2` = 16 human).

---

## 2. Tách hai chế độ phòng (`MatchRoom`, `BotSetup`, `NativeRooms`)

### A. Chế độ PvP toàn người (`room_mode = "pvp"`)
- Hỗ trợ đội hình **1v1, 2v2, 3v3, 4v4, 5v5** (2 / 4 / 6 / 8 / 10 người thật).
- Chia đều người vào 2 phe (`Camp 1` và `Camp 2`), tất cả người chơi phải `Connected` và `Ready` mới được bắt đầu (`C610`).
- Thiếu người hoặc lệch phe → từ chối start và giữ phòng chờ, **không tự thêm bot**.
- Chặn `add_bot` trong phòng PvP; tiêu thụ **0 suất bot** (vẫn start được kể cả khi server hết suất bot `20/20`).
- Người chơi rớt mạng giữa trận PvP không bị thay bằng bot và giữ suất reconnect mà không đếm đôi.

### B. Chế độ Cùng phe đấu bot (`room_mode = "bot"`)
- Tách riêng cap người thật: tối đa **5 người** (`MaxHumansPerBotRoom`), tất cả người thật ở cùng **Phe 1** (chặn join/đổi sang Phe 2, chặn người thứ 6 dù cap PvP là 10).
- Luật đội hình bắt buộc khi start (`MatchRoom.ValidateBeforeBegin`):
  - **1 người:** chỉ được **1v1** (1 bot địch).
  - **2 người:** chỉ được **2v2** (2 bot địch).
  - **3–5 người:** chọn **3v3 / 4v4 / 5v5** với `team_size >= humanCount`, bot bù đủ đồng minh Phe 1 và toàn bộ Phe 2 (vd. 5v5: `3h+7b`, `4h+6b`, `5h+5b`).
  - Không mở solo/2 người đánh 5v5; không âm thầm cắt bot khi thiếu suất.
- Chủ phòng có thể đổi qua lại chế độ & đội hình ngay tại phòng chờ qua action `60006` `"room_config"` (`room_mode`, `team_size`, `revision`) — server kiểm sức chứa trước khi mutate.

---

## 3. Kiểm soát suất nguyên tử & Vòng đời

- Mọi thao tác tạo phòng (`C600`), join (`C601`), start (`C610`), disconnect/reconnect, cancel, load timeout và sweep đều chạy dưới `lock (_guard)` của `NativeRooms`.
- **Bot preview ở `waiting` không ăn quota `MaxActiveBots`.**
- Khi bấm Start (`C610`), server kiểm nguyên tử:
  1. `MaxActiveMatches` (`SelectingRooms + ActiveMatches < MaxActiveMatches`).
  2. Luật đội hình (`ValidateBeforeBegin`).
  3. `ReservedActiveBots + neededBots <= MaxActiveBots`.
  - Thiếu suất → từ chối với thông báo rõ, giữ nguyên phòng `waiting`.
- **Nhả suất đúng một lần:**
  - Trận kết thúc (`Finished == true`) → nhả ngay suất trận (`ActiveMatches`) và suất bot (`ActiveBots`), trong khi phòng kết quả vẫn nằm trong `TotalRooms` cho tới khi hết `PostMatchRetentionSeconds`.
  - Hủy chọn tank, lỗi start, timeout tải map (`> 60s`), hoặc giải tán phòng → nhả đầy đủ suất active & bot, không leak/đếm đôi.

---

## 4. Thay đổi DB, FE, Asset, RAM & Metrics Collector

- **DB / Schema (phân biệt rõ 2 phạm vi):**
  - **Riêng phần quota (`feat/rooms-pvp-bot-quota` so với nền `3d6b25a`):** không thêm bảng/cột DB; `BotSetup` đọc tương thích ngược với `state_json` cũ.
  - **Gói phát hành đầy đủ so với production hiện chạy (`f803470195d88cc35b07cbc462bf3ea2899b6ef5`):** **CÓ migration thêm cột `users.session_version bigint NOT NULL DEFAULT 1`** (từ phần đổi mật khẩu `3d6b25a`). Cần kiểm trước quyền `ALTER TABLE` của role runtime, thời gian chờ lock và hành vi fail-fast trên DB thử giống production (không mặc định coi là zero-downtime).
- **RAM production (`.env.example` & `deploy/docker-compose.yml`):** giữ đúng mức VPS thực tế — **App `1536m`**, **Caddy `512m`**, **PostgreSQL `384m`**. Trước khi khởi chạy phải kiểm lại `deploy/.env` để chắc chắn không hạ cap RAM.
- **Asset (`client/www`, `content/`):** **Không chỉnh sửa.**
- **Frontend (`wwwroot/html5/`):** `csharp_pre_match_model.js` và `csharp_pre_match.js` bổ sung chọn chế độ **PvP toàn người (1v1–5v5)** tách biệt với **Đấu bot (1v1/2v2/3v3–5v5)**.
- **Metrics Collector (`/api/admin/ops/status`, `/api/admin/ops/metrics`):**
  - Xuất thêm `TotalRooms`, `ReservedActiveMatches`, `PreviewBots`, `ActiveBots`, `PvpRooms`, `BotRooms`, `limits`, và bộ đếm `rejections` (`totalRooms`, `activeMatches`, `humans`, `bots`, `roomCapacity`, `formation`). Không xuất credential.

---

## 5. Rollout thử tải từng bậc & Quy trình Rollback

### Thử tải trên VPS (2 → 3 → 4 trận)
1. Bật chế độ bảo trì (`POST /api/admin/ops/maintenance`), chờ `safeToStop=true` trên `/api/admin/ops/status`, sao lưu `deploy/.env`, giữ nguyên DB & volume.
2. **Bậc 1 (2 trận):** khởi chạy với `MaxActiveMatches=2`, `MaxTotalRooms=6`, `MaxConnectedPlayers=10`, `MaxActiveBots=10` *(lưu ý: `MaxActiveBots=10` là chính sách giới hạn bot mới kèm luật 1h=1v1/2h=2v2, không phải cấu hình 2 người + 18 bot của bản production cũ)*. Đo 15–30 phút qua `/api/admin/ops/metrics`.
3. **Bậc 2 (3 trận):** lặp lại quy trình bảo trì → `safeToStop=true` → nâng `MaxActiveMatches=3`, `MaxConnectedPlayers=15`, `MaxActiveBots=15`, đo 15–30 phút.
4. **Bậc 3 (4 trận mục tiêu):** lặp lại quy trình bảo trì → `safeToStop=true` → nâng `MaxTotalRooms=10`, `MaxActiveMatches=4`, `MaxConnectedPlayers=20`, `MaxActiveBots=20`, đo 15–30 phút với đa dạng map/kit.

### Quy trình Rollback (chốt theo SHA cố định, không dùng tên nhánh `main`)
1. **Phương án ưu tiên — Hạ bậc quota ngay trên bản đã fix (khuyến nghị):**
   - Bật maintenance (`POST /api/admin/ops/maintenance`) → chờ `safeToStop=true` trên `/api/admin/ops/status` → sao lưu `deploy/.env` → hạ quota trong `deploy/.env` về mức an toàn (vd. `MaxActiveMatches=2`, `MaxTotalRooms=6`, `MaxConnectedPlayers=10`, `MaxActiveBots=10`; giữ nguyên RAM `APP_MEM_LIMIT=1536m`, `CADDY_MEM_LIMIT=512m`, `POSTGRES_MEM_LIMIT=384m`) → recreate `app` giữ nguyên DB/volume → kiểm `/health/ready` và `/api/admin/ops/status` → tắt maintenance.
   - Cách này giữ nguyên hoàn toàn 2 bản vá P1 chống race đăng nhập & WebSocket GATE (từ SHA `ce63754`).
   - **Không dùng SHA `3d6b25a` làm mốc rollback an toàn**, vì `3d6b25a` chưa có 2 bản vá P1 race `session_version` ở login và WebSocket GATE.
2. **Downgrade toàn phần về mốc production trước nâng cấp (`f803470195d88cc35b07cbc462bf3ea2899b6ef5`, chỉ khi có sự cố nghiêm trọng không thể xử lý bằng hạ quota):**
   - Bật maintenance → chờ `safeToStop=true` → dùng lại image/asset/config của đúng SHA `f803470195d88cc35b07cbc462bf3ea2899b6ef5` (giữ nguyên DB/volume).
   - **Cảnh báo bảo mật:** `f803470` không kiểm `users.session_version`, nên cookie cũ từng bị thu hồi sau khi đổi mật khẩu vẫn có thể hợp lệ nếu cùng DataProtection key ring và chưa hết hạn `8h`. Cần áp dụng phương án làm hết hiệu lực cookie đã kiểm thử trước khi mở lại lưu lượng; **không tự xoá key hoặc restore dump DB cũ như bước mặc định**.

---

## 6. Kết quả kiểm thử (Local Windows + Local PostgreSQL 16)
- `dotnet build BangBang.sln --no-restore -m:1`: **0 Warning(s), 0 Error(s)**.
- `--community-quota` (`tests/BangBang.Checks/CommunityQuotaChecks.cs`): **74/74 PASS**.
- `--beta-ops` (gồm `BetaTwoMatchCapacityChecks`): **PASS toàn bộ**.
- `--change-password`: **26/26 PASS**.
- `--postgres` (PostgreSQL 16 local trên DB `bb_test_*`): **94/94 PASS**.
- JS UI tests (`pre-match-ui`, `native-match-ui`, `skill-icons`, `change-password-ui`): **PASS toàn bộ**.
