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

## 4. Thay đổi DB, FE, Asset & Metrics Collector

- **DB / Schema:** **Không thay đổi schema DB** (`BotSetup` đọc tương thích ngược với `state_json` cũ; không reset tài khoản/skin/ví).
- **Asset (`client/www`, `content/`):** **Không chỉnh sửa.**
- **Frontend (`wwwroot/html5/`):** `csharp_pre_match_model.js` và `csharp_pre_match.js` bổ sung chọn chế độ **PvP toàn người (1v1–5v5)** tách biệt với **Đấu bot (1v1/2v2/3v3–5v5)**.
- **Metrics Collector (`/api/admin/ops/status`, `/api/admin/ops/metrics`):**
  - Xuất thêm `TotalRooms`, `ReservedActiveMatches`, `PreviewBots`, `ActiveBots`, `PvpRooms`, `BotRooms`, `limits`, và bộ đếm `rejections` (`totalRooms`, `activeMatches`, `humans`, `bots`, `roomCapacity`, `formation`). Không xuất credential.

---

## 5. Rollout thử tải từng bậc & Rollback

### Thử tải trên VPS (2 → 3 → 4 trận)
1. Deploy với mức hiện tại (`MaxActiveMatches=2`, `MaxTotalRooms=6`, `MaxConnectedPlayers=10`, `MaxActiveBots=10`), đo 15–30 phút qua `/api/admin/ops/metrics`.
2. Nâng lên `3` trận (`MaxActiveMatches=3`, `MaxConnectedPlayers=15`, `MaxActiveBots=15`), đo 15–30 phút.
3. Nâng lên mục tiêu `4` trận (`MaxTotalRooms=10`, `MaxActiveMatches=4`, `MaxConnectedPlayers=20`, `MaxActiveBots=20`), đo 15–30 phút với đa dạng map/kit.

### Rollback
- **Hạ bậc cấu hình (không cần rebuild):** sửa `deploy/.env` về mức cũ rồi `docker compose up -d app`.
- **Rollback code hoàn toàn:** checkout lại `main` (`3d6b25a`) và rebuild container (không cần rollback DB).

---

## 6. Kết quả kiểm thử (Local Windows + Local PostgreSQL 16)
- `dotnet build BangBang.sln --no-restore -m:1`: **0 Warning(s), 0 Error(s)**.
- `--community-quota` (`tests/BangBang.Checks/CommunityQuotaChecks.cs`): **74/74 PASS**.
- `--beta-ops` (gồm `BetaTwoMatchCapacityChecks`): **PASS toàn bộ**.
- `--change-password`: **26/26 PASS**.
- `--postgres` (PostgreSQL 16 local trên DB `bb_test_*`): **94/94 PASS**.
- JS UI tests (`pre-match-ui`, `native-match-ui`, `skill-icons`, `change-password-ui`): **PASS toàn bộ**.
