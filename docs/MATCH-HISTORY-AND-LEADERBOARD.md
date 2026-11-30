# Lịch sử đấu & Bảng xếp hạng PvP (BA-004)

- **Nhánh:** `feat/match-history-leaderboard` (tách từ `main` `a39d7cc`)
- **Đặc tả gốc (BA-004):** [BA-004-LICH-SU-DAU-VA-BXH-PVP.md](ba/BA-004-LICH-SU-DAU-VA-BXH-PVP.md) (`docs/ba/BA-004-LICH-SU-DAU-VA-BXH-PVP.md`)
- **Tài nguyên game (`client/www/`):** **Không thay đổi** (`0` byte sửa trong `client/www/`, giữ nguyên `assetSetSha256`, độc lập với nhánh PvE `feat/pve-next-twenty`).

---

## 1. Tóm tắt triển khai kỹ thuật

### Backend (`StatsMessages.cs`, `MatchStatsService.cs`, `NativeBattleSession.cs`, `NativeRooms.cs`, `NativeBattleWorker.cs`, `Program.cs`)
- **Ghi nhận kết quả authoritative ngoài vòng tick 50 Hz (BR-ST-01..05):**
  - Khi trận đấu trong `NativeBattleSession` kết thúc (`World.Match.Finished == true`), `NativeRooms.TickWithMetrics` trích xuất snapshot `MatchHistoryRecord` thuần trong RAM rồi đẩy vào hàng đợi bounded channel `MatchStatsService.EnqueueMatch` **sau khi nhả lock `_guard`**.
  - `NativeBattleWorker` chạy tác vụ nền `DrainQueueAsync` ghi DB bất đồng bộ — không bao giờ làm trễ vòng tick 50 Hz; nếu DB tạm lỗi sẽ ghi log an toàn và **không** làm treo `C613` về sảnh.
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
- Tab Lịch sử: 20 trận gần nhất + bộ lọc `Tất cả / PvP / Đấu Bot`, định dạng `mm:ss` và giờ địa phương.
- Tự động đóng modal khi vào pha `selecting`/`loading`/`scene`; toàn bộ dữ liệu render thuần bằng `textContent` (`0` `innerHTML`).

---

## 2. Migration DB & Rollback Plan (cho SA & DevOps)
- **Thay đổi DB (Additive — không sửa/xóa bảng cũ, giữ `bb_schema.version = 1`):**
  - Thêm 2 bảng mới bằng `CREATE TABLE IF NOT EXISTS` trong `PostgresDatabase.Initialize` và `SqliteMatchStats.Initialize`:
    1. `match_history(match_id, room_mode, team_size, map_id, winner_camp, duration_sec, finished_at, participant_ids, participants_json)` + index `match_history_finished_idx`.
    2. `player_pvp_stats(account_id, username, display_name, wins, losses, draws, kills, deaths, assists, rating, updated_at)` + index `player_pvp_stats_rank_idx`.
  - **Kiểm trước khi chạy production:** kiểm quyền `CREATE TABLE` của role runtime `bb_game` trên schema `public` (hoặc chạy trước DDL 2 bảng mới bằng role admin trên bản clone DB giống production).
- **Rollback Plan:**
  - Bật maintenance (`POST /api/admin/ops/maintenance`) → chờ `safeToStop=true` → quay lại image từ SHA `a39d7ccb053b11e7ec1ea6191798368ce441bff8` (giữ nguyên DB/volume, giữ nguyên cấu hình RAM `1536m`/`512m`/`384m`).
  - Bản `a39d7cc` không đọc 2 bảng mới nên không cần `DROP TABLE` và không mất dữ liệu tài khoản/hồ sơ người chơi.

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
