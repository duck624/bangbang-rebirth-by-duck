# Báo cáo Bàn giao Gói A, B, D — Chuẩn bị Beta Kín (Gửi SA & DevOps)

Ngày lập báo cáo: **26/11/2026**  
Đối chiếu theo yêu cầu: `BANGBANG-BETA-CODE-HANDOFF-2026-11-26.md`  
Phạm vi báo cáo: Hoàn thành phần code phía backend cho **Gói A** (Proxy/HTTPS/Postgres/Readiness), **Gói B** (Quota beta/Rate limit/Bảo trì), và **Gói D** (Runtime metrics & ranh giới khóa `_guard`). **Chưa triển khai Gói C (Dockerfile/Compose/Proxy config) và Gói E (kiểm thử trên VPS Linux / 2 thiết bị khác mạng / backup-restore thật).**

---

## 1. Baseline, Môi trường & Danh sách file thay đổi

| Hạng mục | Giá trị thực tế |
|---|---|
| Repo | `https://github.com/duck624/bangbang-rebirth-by-duck` |
| Nhánh làm việc | `feat/beta-linux-readiness` (tách từ `main` tại `38ae3b7`) |
| Base commit trên `main` | `38ae3b7` (`feat(balance): add PostgreSQL balance_overrides table, hot-reload, admin API and schema docs`, kế tiếp `c537f20` skin 323/323 + 101 effect maps) |
| .NET SDK | `10.0.402` (khớp pin trong source) |
| Node.js | `v24.15.0` |
| Trạng thái worktree | Đang chứa các thay đổi của Gói A, B, D + tài liệu này (chưa commit/merge vào `main`) |

### Danh sách file đã thêm / chỉnh sửa

| File | Loại | Lý do thay đổi |
|---|---|---|
| `.env.example` | Mới | File biến môi trường mẫu sạch cho beta Linux (không chứa mật khẩu/secret thật). |
| `src/BangBang.Server/ServerOptions.cs` | Mới | Định nghĩa & validate `ProxyOptions`, `HealthOptions`, `RateLimitOptions` (không fix cứng). |
| `src/BangBang.Application/BetaRuntimeOptions.cs` | Mới | Định nghĩa & validate quota beta (`MaxActiveMatches`, `MaxWaitingRooms`, `MaxConnectedPlayers`, `MaxHumansPerRoom`, khóa lab, khóa đăng ký). |
| `src/BangBang.Application/MaintenanceState.cs` | Mới | Trạng thái bảo trì thread-safe cho phép trận đang chạy & reconnect tiếp tục, chặn mở phòng/trận mới. |
| `src/BangBang.Application/RuntimeMetrics.cs` | Mới | Bộ thu thập metrics vòng đệm cố định (1024 mẫu, bộ nhớ hữu hạn): tick `avg/p50/p95/p99/max`, sim vs. present, tick trễ, `>20ms`, thời gian giữ `_guard` của `Outside()`, socket, RSS/GC. |
| `src/BangBang.Server/AdminOpsEndpoints.cs` | Mới | Kênh quản trị bảo vệ bằng `X-Admin-Key`: `/api/admin/ops/status`, `/api/admin/ops/metrics`, `POST /api/admin/ops/maintenance`. |
| `src/BangBang.Application/NativeRooms.cs` | Sửa | Thực thi quota beta & bảo trì nguyên tử trong `_guard`; bảo đảm reconnect trận đang sống không bị chặn khi đầy/bảo trì; tách `Outside(harmless: true)` khỏi `_guard`; thêm `TickWithMetrics` & `MetricsSnapshot`. |
| `src/BangBang.Server/NativeBattleWorker.cs` | Sửa | Đo & ghi nhận `totalMs`, `simMs`, `presentMs`, `lateMs` mỗi tick 20 ms vào `RuntimeMetrics`. |
| `src/BangBang.Server/NativeGameSocket.cs` | Sửa | Đọc `GateFramesPerSecond` từ `RateLimitOptions` (bỏ số cứng 100) và ghi nhận `connects/disconnects/sendTimeouts/rateExceeded`. |
| `src/BangBang.Server/OriginalClientFiles.cs` | Sửa | Chặn `/dev-lab/` trả `404` khi `BangBang:Beta:DisableLabEndpoints=true`. |
| `src/BangBang.Server/Program.cs` | Sửa | Nối `UseForwardedHeaders`, `AllowedHosts`, cookie `Secure` ở Production, bắt buộc PostgreSQL ở Production, `/health/live`, `/health/ready`, tách 4 rate limiter + `Retry-After`, cổng `X-Beta-Invite` đăng ký kín, tắt lab routes khi bật beta. |
| `tests/BangBang.Checks/BetaOpsChecks.cs` | Mới | 21 ca kiểm chứng tự động: tranh chấp đọc–ghi `Outside(harmless: true)` [P1-1], trận đã kết thúc `PostMatchRooms` + `safeToStop` + TTL dọn phòng + deadline bảo trì [P1-2], giữ suất reconnect không vượt `MaxConnectedPlayers` [P2-3], hủy tải không vượt `MaxWaitingRooms` [P2-4], tách `lockWaitMs`/`lockHoldMs`/`dbMs`/`perMatchMs`/`allocKbPerSec` [Gói D]. |
| `tests/BangBang.Checks/Program.cs` | Sửa | Nối `BetaOpsChecks` vào bộ kiểm mặc định và cờ `--beta-ops`. |
| `docs/PVP-BOTS-5V5-AND-M6-QA.md` | Sửa | Làm rõ phạm vi `BotPerfBenchmark.cs` (duyệt tuần tự, 1 viewer/phòng, không thay thế đo socket/VPS thật). |

---

## 2. Toàn bộ Options cấu hình mới & Giá trị mặc định

Tất cả cấu hình đều bind từ `IConfiguration` (ENV dùng dấu `__`), được validate ngay lúc startup (sai định dạng/vượt ngưỡng sẽ fail-fast). Xem mẫu đầy đủ tại `.env.example`.

| Option (ENV key) | Mặc định (local/dev) | Giá trị đề xuất Beta | Ý nghĩa & Ràng buộc |
|---|---|---|---|
| `BangBang:Storage:Provider` | `Sqlite` | **`Postgres`** | Bắt buộc là `Postgres` khi `ASPNETCORE_ENVIRONMENT=Production` hoặc `RequirePostgres=true`. Không fallback SQLite. |
| `BangBang:Storage:RequirePostgres` | `false` | `true` | Ép buộc PostgreSQL kể cả ngoài môi trường Production. |
| `BangBang:Proxy:Enabled` | `false` | `true` | Bật `ForwardedHeadersMiddleware` (`X-Forwarded-For`, `X-Forwarded-Proto`). Nếu `true` mà không khai báo `KnownProxies`/`KnownNetworks` → **startup fail**. |
| `BangBang:Proxy:ForwardLimit` | `1` | `1` | Số hop proxy tin cậy (`1..5`). |
| `BangBang:Proxy:KnownProxies` | `[]` | VD: `["127.0.0.1"]` | Danh sách IP proxy tin cậy (kiểm hợp lệ `IPAddress.TryParse`). |
| `BangBang:Proxy:KnownNetworks` | `[]` | VD: `["172.16.0.0/12"]` | Danh sách CIDR mạng nội bộ proxy (VD mạng Docker Compose). |
| `BangBang:Proxy:AllowedHosts` | `[]` | VD: `["beta.example.com"]` | Nếu khác rỗng, từ chối (`400`) mọi request có `Host` không nằm trong danh sách. |
| `BangBang:Proxy:RequireHttpsInProduction` | `true` | `true` | Đặt `Cookie.SecurePolicy = Always` khi `IsProduction()`. |
| `BangBang:Health:DbProbeTimeoutMs` | `2000` | `2000` | Timeout probe `SELECT 1` của `/health/ready` (`200..10000` ms). |
| `BangBang:Beta:MaxActiveMatches` | `128` | **`1`** | Số trận hoạt động tối đa (tính **cả `selecting` đang giữ suất/chờ tải và `battle`**). |
| `BangBang:Beta:MaxWaitingRooms` | `128` | **`1`** | Số phòng chờ tối đa. |
| `BangBang:Beta:MaxConnectedPlayers` | `100` | **`5`** | Tổng kết nối người thật đồng thời (bot không tính; **không chặn reconnect** của người đang trong trận sống). |
| `BangBang:Beta:MaxHumansPerRoom` | `10` | **`5`** | Số người thật tối đa trong 1 phòng (đội hình 5v5 tự bù bot). |
| `BangBang:Beta:PostMatchRetentionSeconds` | `60` | **`60`** | Thời hạn giữ phòng xem kết quả sau khi `Match.Finished=true` (`5..600` giây), hết hạn `Sweep` tự giải phóng phòng. |
| `BangBang:Beta:MaintenanceDrainTimeoutSeconds` | `300` | **`300`** | Thời hạn chờ bảo trì mặc định (`10..3600` giây) trả kèm `deadlineUtc` và `drainTimedOut`. |
| `BangBang:Beta:DisableLabEndpoints` | `false` | **`true`** | Tắt `/dev-lab/`, `/api/rooms/*`, `/ws/rooms/*` (tránh đi vòng quota qua đường lab). Giữ nguyên `/api/migration`. |
| `BangBang:Beta:AllowRegistration` | `true` | `true` / `false` | Khóa/mở đăng ký tài khoản mới phía server. |
| `BangBang:Beta:RegistrationInviteCode` | `null` | `<mã bí mật>` | Nếu cấu hình, `/api/auth/register` yêu cầu header `X-Beta-Invite` khớp (so sánh constant-time). |
| `BangBang:RateLimit:AuthPermitsPerMinute` | `15` | `15` | Giới hạn `/api/auth/register`, `/api/auth/login` theo IP thật sau proxy. |
| `BangBang:RateLimit:ReadPermitsPerMinute` | `120` | `120` | Giới hạn đọc profile/status/shop catalog/bot setup theo tài khoản. |
| `BangBang:RateLimit:WritePermitsPerMinute` | `60` | `60` | Giới hạn lệnh ghi kinh tế/profile (`/api/game/commands`, `/api/bots/save`) theo tài khoản. |
| `BangBang:RateLimit:RoomPermitsPerMinute` | `30` | `30` | Giới hạn thao tác phòng lab (khi chưa tắt lab). |
| `BangBang:RateLimit:GateFramesPerSecond` | `100` | `100` | Giới hạn frame nhị phân trên WebSocket `/html5/ws?role=GATE` (`10..500`). |
| `BangBang:AdminKey` | `null` | `<chuỗi >= 16 ký tự>` | Bắt buộc >= 16 ký tự để mở `/api/admin/*`. Nếu bỏ trống, toàn bộ `/api/admin/*` tự động trả **`403`**. |

---

## 3. Đặc tả kỹ thuật để DevOps cấu hình Proxy, Health Check & Giám sát

### 3.1. Yêu cầu Reverse Proxy (Gói A → đầu vào cho Gói C)
- Thứ tự middleware trong `Program.cs`:
  1. `UseForwardedHeaders` (khi `Proxy:Enabled=true`) — giải mã `X-Forwarded-For` và `X-Forwarded-Proto` **trước** mọi middleware sau.
  2. Kiểm `AllowedHosts` → Security Headers → **Origin check** (so khớp chính xác `Scheme` và `Authority` với `Request.Host` trên `/api/*`, `/ws/*`, `/html5/ws`).
  3. `UseAuthentication` → `UseAuthorization` → `UseRateLimiter` → `UseWebSockets`.
  4. Static assets (`/html5/*`, `/rez/*`, `/content/*`) — **không gắn RateLimiter** để không chặn burst tải asset lúc vào trận.
- Reverse proxy (Caddy/Nginx) cần:
  - Chuyển tiếp `Host`, `X-Forwarded-For`, `X-Forwarded-Proto` và xóa header giả từ client bên ngoài.
  - Hỗ trợ upgrade WebSocket tại `/html5/ws` giữ nguyên query `?role=GATE` và cùng origin với UI/API.
  - Không shared-cache các đường `/api/*` (app đã đặt `Cache-Control: no-store`).

### 3.2. Endpoints Health & Giám sát (Gói A & D)
- **`GET /health/live`** (Liveness — không gọi DB):
  - Luôn trả `200 OK`: `{ "ok": true, "status": "live", "uptimeSeconds": ... }`.
  - Dùng cho container liveness check (tránh vòng lặp restart game server nếu DB chập chờn tạm thời).
- **`GET /health/ready`** (Readiness — có timeout ngắn):
  - Thực hiện `SELECT 1` trên connection pool PostgreSQL với timeout `BangBang:Health:DbProbeTimeoutMs`.
  - DB bình thường → `200 OK`: `{ "ok": true, "status": "ready", "storage": "Postgres", "maintenance": false }`.
  - DB lỗi/timeout → `503 Service Unavailable`: `{ "ok": false, "status": "not_ready", "storage": "Postgres", "reason": "database_unavailable" }` (tuyệt đối không trả connection string hay stack trace).
- **`GET /api/admin/ops/status`** *(yêu cầu header `X-Admin-Key`)*:
  - Trả trạng thái bảo trì (gồm `deadlineUtc`, `drainTimedOut`), cấu hình quota, số phòng/người/bot (tách rõ `connectedHumans`, `reservedHumanSlots`, `activeMatches`, `postMatchRooms`) và cờ **`safeToStop`** (`true` khi `selectingRooms == 0 && activeMatches == 0`, không bị treo bởi phòng đang xem kết quả).
- **`GET /api/admin/ops/metrics`** *(yêu cầu header `X-Admin-Key`)*:
  - Trả thống kê rolling 1024 mẫu: `ticks` (`totalTicks`, `over20MsCount`, `totalMs`, `simulationMs`, `presentationMs`, `perMatchMs`, `latenessMs` với `avg/p50/p95/p99/max`), `guardLockOutside` (tách riêng `lockWaitMs`, `lockHoldMs`, `dbInsideLockMs`, `dbOutsideLockMs`), `sockets` (`connects`, `disconnects`, `sendTimeouts`, `rateExceeded`), `process` (`cpuCores`, `cpuPercent`, `allocKbPerSec`, `workingSetMb`, `gcHeapMb`, `gen0/1/2`).
- **`POST /api/admin/ops/maintenance`** *(yêu cầu header `X-Admin-Key`)*:
  - Body: `{ "enabled": true, "reason": "Bảo trì cập nhật bản mới", "drainTimeoutSeconds": 300 }`.
  - Chặn ngay `C600` (tạo phòng) và `C610` (bắt đầu chọn tank/trận); trận đang chạy và reconnect của người trong trận tiếp tục bình thường.

### 3.4. Bốn lỗi review SA & DevOps đã xử lý triệt để
1. **[P1-1] Tranh chấp đọc–ghi profile trong `Outside(harmless: true)`:** chỉ cập nhật `peer.Profile` khi `refreshed.State.Revision > peer.Profile.State.Revision` (không bao giờ ghi đè snapshot cũ lên revision mới); chỉnh lại mô tả nhánh `harmless` là các lệnh được phép trong trận không sửa build/trạng thái phòng (gồm cả lệnh thiết lập `C79`/`C88` có ghi DB).
2. **[P1-2] Bảo trì chờ vô hạn khi trận đã kết thúc (`Finished=true`):** tách `activeMatches` (đang đánh) với `postMatchRooms` (đang xem kết quả); `safeToStop` chỉ phụ thuộc `selectingRooms == 0 && activeMatches == 0`; thêm TTL tự dọn phòng kết quả `PostMatchRetentionSeconds` và thời hạn chờ bảo trì `MaintenanceDrainTimeoutSeconds` (`deadlineUtc` / `drainTimedOut`).
3. **[P2-3] Vượt `MaxConnectedPlayers` khi reconnect:** người ngắt kết nối giữa trận đang sống giữ nguyên suất trong `reservedHumanSlots` suốt thời gian chờ reconnect, nên người mới không thể chiếm suất và tổng người kết nối không bao giờ vượt `MaxConnectedPlayers`.
4. **[P2-4] Vượt `MaxWaitingRooms` khi hủy tải trận:** khi `CancelSelectionOrMatch` hoặc `Detach` từ `selecting` gặp trường hợp suất phòng chờ đã đủ (`>= MaxWaitingRooms`), phòng được giải tán sạch về sảnh kèm thông báo lỗi thay vì quay về `waiting`.

### 3.3. Lưu ý đóng gói tài nguyên cho Gói C (Linux)
Ngoài danh mục ở `SA-DEVOPS-HANDOFF.md` ngày 24/11 (`client/www`, `client/reference`, `content/catalog.json`, `content/templates/`, `content/public/`, `content/maps/`):
- **Bắt buộc kèm `content/skin-effects.json`** (đã được whitelist trong `.gitignore` và track trên Git) để 101 bảng hiệu ứng skin nạp thành công lúc startup (`PresentationCatalog`).
- **Tách dữ liệu ghi bền vững (`BangBang__DataRoot`):** phải mount volume bền vững cho `DataRoot/keys` (DataProtection key ring, application name `BangBang.CSharp.M1`) ngoài webroot để cookie đăng nhập không mất qua restart container.

---

## 4. Bằng chứng kiểm chứng (PASS/FAIL theo từng lớp)

| Lớp kiểm chứng | Lệnh thực thi | Kết quả | Phạm vi xác nhận |
|---|---|---|---|
| Build toàn solution + C# Regression (gồm 22 ca `BetaOpsChecks`, 13 ca `BalanceOverrideChecks`, 14 ca `SkinEffectsChecks`, 91 kit, 22 map) | `powershell -NoProfile -ExecutionPolicy Bypass -File tools\Check.ps1` | **PASS** (`0 Warning, 0 Error`, **`ALL 2752 CHECKS PASSED`**) | Logic gameplay, quota beta, tranh chấp profile, giữ suất reconnect, dọn phòng hậu trận, bảo trì, metrics DB cả khi lỗi/timeout, DB balance overrides, 323 skin & 101 effect maps. |
| Frontend Pre-match UI contract | `node --experimental-vm-modules tests\pre-match-ui.test.mjs` | **PASS** | Hợp đồng tạo phòng, 22 map, chọn 91 tank, màn tải. |
| Frontend Native Match UI contract | `node --experimental-vm-modules tests\native-match-ui.test.mjs` | **PASS** | Hợp đồng `csharp_ui.js` & `csharp_native_match.js`. |
| PostgreSQL smoke (`Test-Postgres.ps1`) | Chưa chạy lại ở lượt này (PostgreSQL cục bộ đang tắt theo yêu cầu chủ dự án) | **Chưa chạy ở commit mới** | Cần chạy lại sau khi bật PostgreSQL hoặc trên DB thử Linux ở Gói E. |
| Linux / ARM build, Reverse Proxy thật, 2 thiết bị khác mạng, Soak test 30 phút, Backup/Restore thử | Thuộc Gói C & Gói E | **Chưa thực hiện** | Bắt buộc hoàn thành trước khi mở beta kín (Mục 11 tài liệu handoff). |

---

## 5. Giới hạn còn lại & Rủi ro cần lưu ý
1. **Chưa có bộ deploy Linux (Gói C):** chưa có `Dockerfile`, `docker-compose`, file cấu hình Caddy/Nginx và kiểm chứng phân biệt chữ hoa/thường đường dẫn asset trên Linux.
2. **Khóa `_guard` khi mutation DB trong `Outside()`:** đã tách các lệnh được phép trong trận không sửa build/trạng thái phòng (`harmless=true`, gồm status shop và thiết lập `C79`/`C88`) ra khỏi `_guard` với ràng buộc revision tăng đơn điệu, đồng thời ghi đủ thời gian DB qua `try/finally` kể cả khi lỗi/timeout ở `guardLockOutside.lockWaitMs`, `guardLockOutside.lockHoldMs`, `guardLockOutside.dbInsideLockMs`, và `guardLockOutside.dbOutsideLockMs`. Trong Gói D/E trên VPS thật cần theo dõi nếu mutation PostgreSQL khi đang có trận làm `holdOver5MsCount` tăng thì tiếp tục tối ưu ranh giới khóa.
3. **Trận nằm trong RAM (single replica):** restart/redeploy container sẽ làm mất trận đang đánh; PostgreSQL lưu bền vững tài khoản, tiến trình, biên nhận và `balance_overrides`.
4. **Cổng đăng ký beta kín (`X-Beta-Invite`):** phía backend đã kiểm header `X-Beta-Invite` khi cấu hình `RegistrationInviteCode`; nếu nhóm thử tự đăng ký qua giao diện web thì cần quyết định hoặc cấp tài khoản trước (`AllowRegistration=false`), hoặc bảo vệ thêm bằng Basic Auth ở Reverse Proxy, hoặc bổ sung ô nhập mã mời trên UI đăng ký.

---

## 6. Quy trình Bảo trì & Rollback an toàn

### Trước khi cập nhật bản mới
1. Backup PostgreSQL (`pg_dump -Fc`) và sao lưu thư mục key ring `DataRoot/keys`.
2. Bật chế độ bảo trì qua kênh quản trị:
   ```sh
   curl -X POST https://<domain>/api/admin/ops/maintenance \
     -H "X-Admin-Key: <ADMIN_KEY>" \
     -H "Content-Type: application/json" \
     -d '{"enabled":true,"reason":"Máy chủ đang cập nhật bản mới"}'
   ```
3. Kiểm tra `GET /api/admin/ops/status` cho đến khi `safeToStop: true` (`selectingRooms == 0 && activeMatches == 0`).
4. Dừng container/service, chuyển sang image/release mới, kiểm `GET /health/ready` trả `200 OK`, rồi tắt bảo trì (`"enabled": false`).

### Khi cần Rollback
- **Rollback code:** quay lại image/commit trước (`38ae3b7` hoặc `c537f20`) mà **không cần xóa/hạ schema PostgreSQL** (bảng `balance_overrides` là bổ sung tương thích ngược, không phá 6 bảng nghiệp vụ cũ).
- **Không tự restore DB cũ** khi rollback code vì sẽ làm mất các giao dịch/tiến trình người chơi phát sinh sau thời điểm backup.
