# Lịch sử đấu & Bảng xếp hạng PvP (BA-004)

- **Nhánh:** `feat/match-history-leaderboard` (đã tích hợp `main` `18f304b`, giữ nguyên bản sửa Chat/Mời phòng trên Edge)
- **Đặc tả gốc (BA-004):** `docs/ba/BA-004-LICH-SU-DAU-VA-BXH-PVP.md` *(tài liệu hồ sơ BA quản lý trên ổ D)*
- **Tài nguyên game (`client/www/`):** **Không thay đổi** (`0` byte sửa trong `client/www/`, giữ nguyên `assetSetSha256`, độc lập với nhánh PvE `feat/pve-next-twenty`).

---

## 1. Tóm tắt triển khai kỹ thuật

### Backend (`StatsMessages.cs`, `MatchStatsService.cs`, `NativeBattleSession.cs`, `NativeRooms.cs`, `NativeBattleWorker.cs`, `Program.cs`)
- **Ghi nhận kết quả authoritative ngoài vòng tick 50 Hz (BR-ST-01..05):**
  - Khi trận đấu trong `NativeBattleSession` kết thúc (`World.Match.Finished == true`), `NativeRooms.TickWithMetrics` trích xuất snapshot `MatchHistoryRecord` (với `team_size` tính từ quy mô thực tế mỗi phe lúc vào trận khi phòng PvP linh hoạt có `TeamSize=0`, nên trận 1v1 luôn ghi `PvP 1v1`) và đẩy vào hàng đợi bộ nhớ `MatchStatsService.EnqueueMatch` **ngay dưới cùng lock `_guard`** với `_matchFinishedAt.TryAdd` (thuần bộ nhớ không I/O, triệt tiêu hoàn toàn kẽ hở `safeToStop`).
  - `NativeBattleWorker` chạy tác vụ nền `DrainQueueAsync` ghi DB bất đồng bộ — không bao giờ làm trễ vòng tick 50 Hz; nếu DB tạm lỗi sẽ ghi log an toàn và **không** làm treo `C613` về sảnh.
  - **Bảo toàn dữ liệu khi bảo trì / dừng app:** `MatchStatsService.PendingWrites` được cộng vào điều kiện `safeToStop` trên `/api/admin/ops/status` và `/api/admin/ops/maintenance` (`safeToStop = SelectingRooms == 0 && ActiveMatches == 0 && pendingStatsWrites == 0`). Khi nhận tín hiệu dừng, `NativeBattleWorker` gọi `ShutdownAndFlushAsync(10s)` áp **1 thời hạn tổng 10 giây duy nhất** cho cả lần ghi DB đang chạy dở lẫn phần còn lại trong hàng đợi; nếu hết hạn hoặc DB lỗi, hệ thống ghi log rõ mã trận/số bản ghi chưa lưu để vận hành đối soát.
- **Quy tắc phân loại & lọc (BR-ST-02, BR-ST-03):**
  - Bỏ qua hoàn toàn trận `< 60 giây`, map thử `101`, và map PvE (`>= 200`).
  - `room_mode = "pvp"`: `botCount == 0` và cả 2 phe đều có ít nhất 1 người thật trên 22 map PvP chính thức → ghi `match_history` **và** cập nhật `player_pvp_stats` trong **1 transaction duy nhất**.
  - `room_mode = "bot"`: trận có bot trên 22 map PvP (`>= 60s`) → chỉ ghi `match_history` (nhãn `Đấu Bot`), **tuyệt đối không** cập nhật `player_pvp_stats`.
  - Trận Hòa `>= 60s`: ghi lịch sử `draw` (`Hòa`), tăng `draws`, không tăng `wins`/`losses`.
- **Chống ghi trùng (BR-ST-04):** `match_id` là `PRIMARY KEY`; dùng `ON CONFLICT (match_id) DO NOTHING` (PostgreSQL) / `INSERT OR IGNORE` (SQLite) — nếu trùng thì bỏ qua ngay, không cộng trùng chỉ số.
- **Thứ tự xếp hạng BXH (TC-ST-05):** Chỉ tính người chơi có `>= 1` trận PvP hợp lệ; sắp xếp `wins DESC → win_rate DESC → kda DESC → updated_at ASC → account_id ASC` (giữ sẵn cột `rating = 1000`).
- **API người chơi (`.RequireAuthorization()`, `Cache-Control: no-store`, rate-limit `read`, kiểm `Origin`):**
  - `GET /api/stats/history?limit=20&filter=all|pvp|bot` — kẹp `limit` trong `1..20`, chỉ trả dữ liệu của `ctx.User.Identity.Name`.
  - `GET /api/stats/leaderboard?limit=20` — trả Top 20 (`entries`) kèm dòng `self` ("Hạng của bạn").

### Frontend (`csharp_stats_modal.js`, `csharp_ui.js`, `csharp_connection.js`, `app.js`, `csharp_pre_match.css`)
- Nối thẳng nút **Bảng xếp hạng** gốc ở màn Sảnh (`m81-leaderboard` → `navigate('leaderboard')`) để mở modal 2 Tab (**Bảng xếp hạng PvP** + **Lịch sử đấu**), không sửa `client/www/`.
- Tab BXH: đủ 6 cột (`Hạng`, `Người chơi`, `Thắng`, `Số trận`, `Tỉ lệ thắng`, `KDA`), thanh ghim **"Hạng của bạn"**, nút **Làm mới** có debounce.
- Tab Lịch sử: 20 trận gần nhất + bộ lọc `Tất cả / PvP / Đấu Bot`, dùng chung danh mục tên bản đồ chuẩn `BATTLE_MAPS` từ `m810_modes.js` (Map 17 = `Quán Ăn Vui Vẻ`) và hàm tên tank `M8UIAssets.tankName()` (`m8_garage_catalog.json`, Tank `10000077` = `Zoro`), định dạng `mm:ss` và giờ địa phương.
- Tự động đóng modal khi vào pha `selecting`/`loading`/`scene`; toàn bộ dữ liệu render thuần bằng `textContent` (`0` `innerHTML`).

---

## 2. Migration DB & Rollback Plan (cho SA & DevOps)
- **Thay đổi DB (Additive — không sửa/xóa bảng cũ, giữ `bb_schema.version = 1`):**
  - Thêm 2 bảng mới bằng `CREATE TABLE IF NOT EXISTS` trong `PostgresDatabase.Initialize` và `SqliteMatchStats.Initialize`:
    1. `match_history(match_id, room_mode, team_size, map_id, winner_camp, duration_sec, finished_at, participant_ids, participants_json)` + index `match_history_finished_idx`.
    2. `player_pvp_stats(account_id, username, display_name, wins, losses, draws, kills, deaths, assists, rating, updated_at)` + index `player_pvp_stats_rank_idx`.
  - **Kiểm trước khi chạy production:** kiểm quyền `CREATE TABLE` của role runtime `bb_game` trên schema `public` (hoặc chạy trước DDL 2 bảng mới bằng role admin trên bản clone DB giống production).
- **Rollback Plan:**
  - Bật maintenance (`POST /api/admin/ops/maintenance`) → chờ `safeToStop=true` (tức `ActiveMatches == 0`, `SelectingRooms == 0`, và `pendingStatsWrites == 0`) → quay lại **image bản ổn định đang chạy trên VPS ngay trước đợt nâng cấp** (ví dụ `18f304b5971934b6db76be15ee02db6ed510bde1` nếu đã lên BA-003, hoặc `1b5d20afd6e445350ea28b06e41882a8540556e4` nếu nâng cấp trực tiếp từ `1b5d20a`; **không** dùng `a39d7cc` làm mốc rollback vì bản đó còn lỗi Chat trên Edge).
  - Giữ nguyên DB/volume và cấu hình RAM `1536m`/`512m`/`384m`; các bản trước không đọc 2 bảng mới nên không cần `DROP TABLE` và không mất dữ liệu tài khoản/hồ sơ người chơi.

---

## 3. Bảng nghiệm thu BA-004 (TC-ST-01..TC-ST-09)

| Ca test | Nội dung kiểm chứng | Trạng thái | Bộ test |
|---|---|---|---|
| **TC-ST-01** | Trận PvP hợp lệ (`>= 60s`, `0` bot) ghi lịch sử + cập nhật BXH & "Hạng của bạn" | **PASS** | `--match-stats` |
| **TC-ST-02** | Trận Co-op Bot (`>= 60s`) vào Lịch sử (`Đấu Bot`), không ảnh hưởng BXH PvP | **PASS** | `--match-stats`, `--postgres` |
| **TC-ST-03** | Trận `< 60s` (`59s`), map `101`, map PvE (`201`) bỏ qua hoàn toàn | **PASS** | `--match-stats` |
| **TC-ST-04** | Trận PvP Hòa `>= 60s` ghi `Hòa` và cộng `draws` (không cộng `wins`/`losses`) | **PASS** | `--match-stats` |
| **TC-ST-05** | Thứ tự phân hạng `wins ↓ → win_rate ↓ → kda ↓ → updated_at ↑`; loại người `0` trận PvP | **PASS** | `--match-stats` |
| **TC-ST-06** | Idempotency theo `match_id` không ghi/cộng trùng | **PASS** | `--match-stats`, `--postgres` |
| **TC-ST-07** | 25 trận kẹp đúng 20 trận mới nhất + lọc `Tất cả / PvP / Đấu Bot` chính xác | **PASS** | `--match-stats`, `stats-ui.test.mjs` |
| **TC-ST-08** | Chưa đăng nhập trả `401`; chỉ đọc lịch sử của chính mình; XSS `<script>` render `textContent` | **PASS** | Live HTTP E2E, `stats-ui.test.mjs` |
| **TC-ST-09** | Bền vững PostgreSQL 16 qua reload; `0` byte đổi `client/www/`; modal 2 tab & tự đóng khi vào trận; hồi quy toàn bộ PASS | **PASS** | `--postgres` (96/96), `--chat-invite` (22/22), `--change-password` (32/32), `--community-quota` (74/74), `--beta-ops`, 6/6 JS tests |
