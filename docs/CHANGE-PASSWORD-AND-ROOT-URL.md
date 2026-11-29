# Đổi mật khẩu tài khoản (BA-001) & Clean Root URL (`/`)

- **Commit trên `main`:** `3d6b25a` (từ nhánh `feat/change-password`)
- **Phạm vi:** Backend Auth/Cookie/RateLimit, PostgreSQL & SQLite `session_version`, Frontend override `wwwroot/html5/` (không sửa byte trong `client/www`), và bỏ `/html5/` khỏi URL trình duyệt.

---

## 1. Tính năng Đổi mật khẩu (BA-001)

### API & Bảo mật
- **Endpoint:** `POST /api/auth/change-password`
  - Bắt buộc đăng nhập (`RequireAuthorization`), CSRF Origin check, `Cache-Control: no-store`.
  - Rate limit riêng theo tài khoản: policy `"change-password"`, mặc định **5 lần/phút/tài khoản** (`BangBang__RateLimit__ChangePasswordPermitsPerMinute=5`), vượt ngưỡng trả `429` + header `Retry-After`.
  - Request DTO `ChangePasswordRequest(CurrentPassword, NewPassword, ConfirmPassword)` gắn `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]` — tự từ chối (`400`) mọi trường lạ như `username`/`accountId` để chống đổi chéo tài khoản.
- **Quy tắc mật khẩu (`AccountService.ChangePasswordAsync`):**
  - Độ dài `8–128` ký tự, **không `trim()`** khoảng trắng đầu/cuối.
  - Cấm chuỗi toàn khoảng trắng và ký tự điều khiển (`char.IsControl`).
  - Mật khẩu mới phải khác mật khẩu hiện tại và khớp ô xác nhận.
  - Băm PBKDF2-SHA512 giữ nguyên qua `PasswordService`; tương thích mật khẩu 32 ký tự `token_urlsafe(24)` từ `deploy/create-beta-accounts.py`.
  - Không log mật khẩu, hash hay admin key; giữ nguyên `AllowRegistration=false` và 100% dữ liệu nhân vật (`AccountId`, tank, skin, ví, túi, ngọc, trợ thủ, receipt).
- **Chặn theo trạng thái trận (`409 Conflict`):**
  - Chặn đổi mật khẩu khi tài khoản đang ở phòng chờ (`room`) hoặc đang chọn tank/tải trận/trong trận (`selecting`/`loading`/`scene`).
- **Phân biệt mã lỗi:**
  - `400` (`invalid_current_password`, `missing_fields`, `invalid_password_length`, `invalid_password_characters`, `password_mismatch`, `password_unchanged`): giữ nguyên phiên hiện tại.
  - `401`: phiên hết hạn hoặc đã bị thu hồi từ thiết bị khác.
  - `409`: đang ở phòng chờ hoặc trận đấu.
  - `429`: vượt giới hạn tần suất (`Retry-After`).

### Thu hồi phiên đa thiết bị (`session_version`), Chống Race & Migration DB
- **PostgreSQL (`PostgresDatabase.cs`, `PostgresAccounts.cs`):**
  - So với production `f803470195d88cc35b07cbc462bf3ea2899b6ef5`, bản phát hành có **migration schema thêm cột `users.session_version bigint NOT NULL DEFAULT 1`** (`ALTER TABLE users ADD COLUMN IF NOT EXISTS session_version bigint NOT NULL DEFAULT 1;`, giữ `bb_schema.version = 1`).
  - **Lưu ý vận hành trước khi chạy trên production:** không mặc định xem `ALTER TABLE` là zero-downtime. Cần kiểm thử trước trên bản clone DB giống production để xác minh: (1) quyền `ALTER TABLE` của role runtime (`bb_game` là owner bảng hay cần chạy DDL bằng role admin trước), (2) thời gian chờ lock trên bảng `users`, và (3) hành vi fail-fast lúc khởi động nếu `ALTER` thất bại.
  - Transaction atomic: `SELECT password_hash FROM users WHERE username=@u FOR UPDATE` → kiểm mật khẩu hiện tại → `UPDATE users SET password_hash=@h, session_version=session_version+1 WHERE username=@u RETURNING session_version`.
- **SQLite & Cutover (`SqliteAccounts.cs`, `SqliteToPostgresMigration.cs`):**
  - Tự bổ sung cột `session_version INTEGER NOT NULL DEFAULT 1` qua `PRAGMA table_info(users)` nếu DB cũ chưa có; đổi mật khẩu trong `BEGIN IMMEDIATE`.
  - `SqliteToPostgresMigration` copy & kiểm tra SHA-256 đầy đủ cột `session_version`.
- **Chống race Đăng nhập & WebSocket GATE (`Ports.cs`, `Program.cs`, `NativeRooms.cs`, `NativeGameSocket.cs`):**
  - `AccountService.AuthenticateAsync` trả `LoginResult(Authenticated, SessionVersion)` gắn trực tiếp với chính snapshot `UserAccount` chứa `PasswordHash` vừa verify — không đọc lại `GetSessionVersionAsync` rời rạc. Do đó lượt đăng nhập bằng mật khẩu cũ đan xen với đổi mật khẩu chỉ nhận `session_ver` cũ và bị `OnValidatePrincipal` từ chối (`401`).
  - `NativeRooms` lưu mốc `_minSessionVersion[username]` bảo vệ bởi `lock (_guard)`. Khi đổi mật khẩu thành công, `nativeRooms.Logout(username, newSessionVersion)` đồng thời ngắt mọi peer hiện có **và** nâng `_minSessionVersion[username] = newSessionVersion` nguyên tử. Mọi handshake WebSocket GATE vượt qua bước kiểm cookie cũ nhưng đến `rooms.Connect(username, now, cookieSessionVer)` muộn hơn đều bị từ chối `401` (`UnauthorizedAccessException`).
- **Lưu ý Downgrade về trước BA-001 (`f803470195d88cc35b07cbc462bf3ea2899b6ef5`):**
  - Bản `f803470` không đọc/kiểm cột `session_version`, nên các cookie cũ từng bị thu hồi bằng `session_version` có thể được chấp nhận lại nếu còn hạn (`8h` sliding) và vẫn ký bởi cùng DataProtection key ring.
  - Nếu buộc phải downgrade về `f803470`, cần kèm bước vô hiệu cookie có kiểm soát (xoay/thu hồi key ring theo quy trình vận hành đã kiểm thử), **không tự ý xoá key hay khôi phục dump DB cũ như bước mặc định**.

### Giao diện (lớp override `wwwroot/html5/`)
- **File:** `csharp_change_password.js`, `csharp_connection.js`, `csharp_ui.js`, `csharp_pre_match.css`, `app.js`.
- **2 điểm mở:** nút **Đổi mật khẩu** ở **Sảnh (Lobby)** và trong hộp thoại **Cài đặt (Settings)** (tự khoá/hướng dẫn rời phòng khi ở phòng chờ hoặc trong trận).
- **Modal 3 ô:** bật/tắt `Hiện`/`Ẩn` độc lập từng ô, chống bấm lặp (`busy` lock), xử lý chuẩn `200`/`400`/`401`/`409`/`429`/mất mạng (`ERR-14`, không tự retry).

---

## 2. Clean Root URL (Bỏ `/html5` khỏi thanh địa chỉ)
- **File:** `OriginalClientFiles.cs`, `Program.cs`.
- **Cơ chế (không sửa `client/www`):**
  - `GET /` và `GET /index.html` trả thẳng trang game (`200 OK`, kèm CSP `sha256-` của importmap).
  - `GET /html5`, `/html5/`, `/html5/index.html` redirect `302` gọn về `/` (giữ nguyên query string nếu có).
  - Mount static files của `wwwroot/html5` (ưu tiên override C#) và `client/www/html5` ngay tại gốc `/`, đồng thời giữ song song `/html5/*` và cả `/ws` + `/html5/ws` để tương thích tuyệt đối với mọi đường dẫn cứng trong JS gốc và bộ kiểm thử.

---

## 3. Kiểm thử đã chạy
- `dotnet BangBang.Checks.dll . --change-password`: **26/26 PASS**.
- `node --experimental-vm-modules tests/change-password-ui.test.mjs .`: **PASS**.
- Live HTTP E2E trên `BangBang.Server.dll` (`GET /` 200, `/html5/` 302 → `/`, đa thiết bị A/B thu hồi `401`, phòng chờ `409`, rate limit `429`, CSRF `403`, restart persistence, 0 rò rỉ log): **PASS**.
- PostgreSQL 16 (`--postgres` trên DB `bb_test_*`): **94/94 PASS**.
