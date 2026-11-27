# Bang Bang Rebirth — Báo Cáo Gói E: Hồi Quy Tự Động & Checklist Nghiệm Thu Mở Beta

Ngày lập báo cáo: **27/11/2026**
Phạm vi: Kết quả hồi quy tự động trên máy Windows + PostgreSQL 16 cục bộ (DB thử độc lập `bb_test_*`, không chạm DB cá nhân) và checklist chạy thật trên Linux VPS / Internet trước khi mời nhóm thử beta kín.

---

## 1. Thông tin môi trường & baseline

| Hạng mục | Giá trị ghi nhận |
| --- | --- |
| Nhánh Git | `feat/beta-linux-readiness` (có thay đổi local Gói A, B, C, D, E chưa commit/merge) |
| HEAD SHA cơ sở | `38ae3b78ddf751d2a9c5a76d5a74746d8e6571d9` |
| .NET SDK | `10.0.402` (khớp `global.json`, `RestorePackagesWithLockFile=true`) |
| Node.js | `v24.15.0` |
| PostgreSQL thử | PostgreSQL 16 cục bộ (`127.0.0.1:55432`), dùng 2 DB tạm `bb_test_*` rồi tự xóa (`realPlayerData=false`) |
| Catalog / Asset | `client/import-manifest.json`, `content/catalog.json`, `content/skin-effects.json`, `content/maps/*` |

---

## 2. Lỗi thực tế phát hiện và đã sửa trong quá trình chạy Gói E

Việc chạy full `Test-Postgres.ps1` đã bắt được 3 vấn đề thực tế và đã khắc phục triệt để trước khi ghi nhận PASS:

1. **Khôi phục route đối soát lost-ACK `/api/game/operations/{id}`** trong [Program.cs](../src/BangBang.Server/Program.cs):
   - Khi tái cấu trúc rate limit theo luồng ở Gói A/B, route `GET /api/game/operations/{id}` bị đổi nhầm thành `/api/game/commands/{id}` và thiếu kiểm tra định dạng `id` (`1..64` ký tự chữ/số/`-`/`_`). Đã khôi phục đúng nguyên bản và gắn limiter `read`.
2. **Tương thích harness HTTP cục bộ trong [Smoke.ps1](../tools/Smoke.ps1):**
   - `Smoke.ps1` chạy server trên `http://127.0.0.1:<port>` mặc định môi trường `Production`, nên cookie `Secure` của Gói A bị `HttpClient` không gửi lại qua HTTP. Đã truyền tường minh `--BangBang:Proxy:RequireHttpsInProduction false` cho harness local HTTP (giữ nguyên `CookieSecurePolicy.Always` bắt buộc ở Production HTTPS thật; nhánh `-Postgres` vẫn giữ `ASPNETCORE_ENVIRONMENT=Production` để kiểm luôn ràng buộc `RequirePostgres`).
3. **Cập nhật regex kiểm từ chối trận chưa hỗ trợ trong [client-adapter.test.mjs](../tests/client-adapter.test.mjs):**
   - Dòng 61 trước đó chỉ khớp thông báo cũ (`/đang chuyển tiếp/`), trong khi bản 5v5 bot trả về thông báo mới (`Phòng đấu bot hỗ trợ tối đa 5v5...`). Đã mở rộng regex giữ nguyên assertion từ chối tạo trận giả.

---

## 3. Kết quả hồi quy tự động (Windows x64 + PostgreSQL 16 thử)

| Lệnh kiểm tra | Mã thoát | Kết quả | Chi tiết phạm vi đã xác nhận |
| --- | :---: | :---: | --- |
| `dotnet restore .\BangBang.sln --locked-mode` | `0` | **PASS** | Khôi phục thành công cả 7 project đúng lockfile, không nâng dependency |
| `.\tools\Audit-Port.ps1` | `0` | **PASS** | `Source audit: 237 modules, partial=142, pending=95, complete=0; full game port is NOT complete.` |
| `.\tools\Test-Postgres.ps1` (gồm `Smoke.ps1 -Postgres`) | `0` | **PASS** | Log run: `.run/postgres-669295ebd0ed433aac688108ceb3c61f` & `.run/smoke-4298d40001a848e6989c9a9d841962f1` |
| ↳ `BangBang.Checks.dll --postgres` | `0` | **PASS** | **ALL 93 POSTGRES CHECKS PASSED** (locking, transaction, receipt, grant, sequence, migration guard) |
| ↳ `BangBang.Checks.dll` (Full + HTTP/WS/Native/BetaOps) | `0` | **PASS** | **ALL 2808 CHECKS PASSED** (Domain, 91 kits, 22 maps, 323 skins, Balance Overrides, Gói A/B/C/D BetaOps, HTTP/WS/Native Duel) |
| ↳ `tests/native-websocket.test.mjs` | `0` | **PASS** | Close handshake & frame payload lengths 125/126/127/128/32768 |
| ↳ `tests/pre-match-ui.test.mjs` | `0` | **PASS** | 22 maps, 91 tanks, bot opt-in, loading progress, UI contracts |
| ↳ `tests/native-match-ui.test.mjs` | `0` | **PASS** | `csharp_ui.js` & `csharp_native_match.js` selection/loading contracts |
| ↳ `tests/native-survival.test.mjs` | `0` | **PASS** | Survival reducer map30 & map40 |
| ↳ `tests/client-adapter.test.mjs` | `0` | **PASS** | Auth, 91 lv6 tanks, lost-ACK recovery, companion, shop 207 offers, reload, logout |
| ↳ `tests/garage-portraits.test.mjs` | `0` | **PASS** | Garage portrait audit |
| ↳ `tests/persistence-restart.test.mjs` | `0` | **PASS** | **Restart tiến trình server thật** với cùng DB PostgreSQL + DataProtection keys |
| ↳ `tests/native-client-match.test.mjs` | `0` | **PASS** | Native match across kits |
| ↳ `tests/result-return.test.mjs` | `0` | **PASS** | Luồng kết quả → Về sảnh C613 |
| ↳ `tests/session-lifecycle.test.mjs` | `0` | **PASS** | Vòng đời phiên, đóng socket, reconnect |
| ↳ `tests/native-map.test.mjs` | `0` | **PASS** | Kiểm thử toàn bộ các map native |

> **Giới hạn phạm vi (báo cáo trung thực):** Toàn bộ kết quả PASS ở bảng trên chạy trên **Windows x64 + PostgreSQL 16 cục bộ**, không phải Linux/ARM64, không qua Caddy HTTPS/WSS công khai, không đo tải 30 phút trên VPS thật và không thay thế kiểm thử 2 thiết bị khác mạng qua Internet.

---

## 4. Hạng mục còn lại cần thực hiện trên VPS Linux đích trước khi mở beta kín

### A. Nghiệm thu thực tế Gói C (Docker Linux + Proxy + Backup/Restore)
- [ ] Commit chốt SHA trên nhánh phát hành; chạy `.\tools\Export-BetaAssets.ps1` và chuyển gói asset sạch lên VPS.
- [ ] Chạy `./verify-assets.sh /srv/bangbang/assets/current "$GIT_SHA"` trên Linux VPS → **PASS** (đủ ~21.726 file + khớp SHA).
- [ ] `docker compose build --pull && docker compose up -d` → 3 container `postgres`, `app` (healthy), `caddy` chạy ổn định; kiểm log `postgres` khởi tạo không lộ mật khẩu.
- [ ] Kiểm HTTPS/WSS cùng origin, cookie có `Secure; HttpOnly; SameSite=Strict`, Origin lạ bị `403`, `/api/admin/*` & `/dev-lab/` trả `404` từ Internet, giả `X-Forwarded-For: 127.0.0.1` không vượt `AllowedHosts`.
- [ ] Kiểm `/health/ready`: dừng `postgres` → trả `503` (container `app` **không** restart loop); bật lại `postgres` → tự hồi `200`.
- [ ] Kiểm cookie còn hiệu lực sau `docker compose up -d --force-recreate --no-deps app`.
- [ ] Chạy `./backup.sh` (kèm thao tác ghi DB đồng thời) → chạy `./restore-test.sh` → **PASS** (khớp `backup-manifest.txt` 100%, từ chối mật khẩu sai qua TCP SCRAM, ghi/đọc bằng `bb_game` + sequence OK, xóa DB tạm sạch).

### B. Nghiệm thu thực tế Gói D (Đo tải 30 phút trên VPS đích)
- [ ] Chạy 30 phút kịch bản **1 người + 9 bot** (độ khó Hard, map có hazard/summon/projectile) + thao tác DB hợp lệ song song.
- [ ] Chạy 30 phút kịch bản **5 người + 5 bot** + tải asset + giao tranh dày + hồi sinh.
- [ ] Xác nhận tiêu chí: `p99` tick < 20 ms, tick trễ không tăng dần, không OOM, queue không phình liên tục, không disconnect bất thường.

### C. Ma trận chơi thật qua Internet (10 ca bắt buộc)
| # | Ca kiểm thử | Thiết lập & kỳ vọng | Trạng thái |
| :---: | --- | --- | :---: |
| 1 | **BOT 1** | 1 người + 4 bot vs 5 bot; tải và đánh trọn trận tới màn kết quả | [ ] Chưa chạy |
| 2 | **BOT 2** | 2 người + 3 bot vs 5 bot trên **≥ 2 thiết bị khác mạng** | [ ] Chưa chạy |
| 3 | **BOT 5** | 5 người vs 5 bot; đủ ACK 5 người mới bắt đầu, không chờ ACK bot | [ ] Chưa chạy |
| 4 | **Vòng đời** | Kết quả → Về sảnh → phòng kế tiếp tối thiểu **3 lượt** liên tiếp (không F5 che lỗi) | [ ] Chưa chạy |
| 5 | **Mất kết nối** | Rời lúc chờ, F5 lúc chọn/tải, rớt mạng rồi reconnect giữa trận; không nhân đôi actor / kẹt loading | [ ] Chưa chạy |
| 6 | **Đội hình** | Bạn vào thay bot đúng phe; rời phòng bù lại bot; thao tác cấm giữa trận bị chặn | [ ] Chưa chạy |
| 7 | **Capacity** | 2 host tranh suất trận cuối → chỉ 1 giữ suất; người đang đánh reconnect không bị chặn đầy | [ ] Chưa chạy |
| 8 | **Kinh tế** | Mất ACK sau commit đối soát không trừ tiền/cấp đồ lặp; restart giữ profile/revision/receipt | [ ] Chưa chạy |
| 9 | **Proxy** | HTTPS/WSS, cookie, Origin đúng/sai, IP thật (không gom chung IP proxy), chặn URL riêng | [ ] Chưa chạy |
| 10 | **Bảo trì** | Bật bảo trì → từ chối trận mới, trận đang chạy & reconnect tiếp tục bình thường, dừng đúng thứ tự | [ ] Chưa chạy |
