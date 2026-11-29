> **Tạo5tài khoản beta một lượt:** [BETA-ACCOUNT-BATCH.md](BETA-ACCOUNT-BATCH.md), qua endpointloopback/key hiện có, không restart app/không cấp skin; file mật khẩu riêng700/600. Chỉ chủ máy/SA chạy khi được yêu cầu.

# Bang Bang Rebirth — Gói C: Bộ Chạy Linux, Asset Release & Runbook Vận Hành Beta

Tài liệu triển khai và vận hành cho **Gói C** theo yêu cầu trong `BANGBANG-BETA-CODE-HANDOFF-2026-11-26.md`.
Chọn duy nhất một phương án triển khai chuẩn hóa: **Docker Compose** (1 replica ASP.NET Core + PostgreSQL 16 + Caddy HTTPS/WSS trên cùng VPS Linux).

---

> **Quota beta cập nhật 28/11/2026:** 2 suất trận (gồm chọn tank/chờ tải), 1 phòng chờ, tối đa 10 người thật toàn server và 5 người thật/phòng. Giữ một replica và khóa đăng ký public. Xem [BETA-CAPACITY-TWO-MATCHES.md](BETA-CAPACITY-TWO-MATCHES.md) để cập nhật đúng `deploy/.env`, kiểm chứng và biết phạm vi không thay đổi. Các báo cáo A/B/D/E cũ giữ nguyên bằng chứng lịch sử.

## 1. Kiến trúc & phân tách mạng

```text
Internet (HTTPS 443 / HTTP 80 -> tự động chuyển HTTPS)
   │
   ▼
[caddy]  (caddy:2.8-alpine, ports 80/443, mạng: proxy)
   │  - TLS tự động, same-origin cho UI + API + WSS (/html5/ws?role=GATE)
   │  - Chặn /api/admin* và /dev-lab* từ Internet (trả 404)
   │  - Tự động strip X-Forwarded-* giả từ client
   ▼
[app]    (BangBang.Server .NET 10 Release, 1 replica, UID 1654 non-root, mạng: proxy + backend)
   │  - KHÔNG publish cổng ra host/Internet
   │  - Root filesystem read_only: true, cap_drop: [ALL], no-new-privileges
   │  - Mount :ro cho client/www và content; volume bền vững cho /srv/bangbang/persistent/keys
   ▼
[postgres] (postgres:16-alpine, mạng: backend [internal: true])
      - KHÔNG publish cổng 5432 ra host/Internet, không có đường ra Internet
      - Tách role quản trị (POSTGRES_ADMIN_USER) và role runtime (POSTGRES_APP_USER, NOSUPERUSER)
```

### Quy ước bất biến vs bền vững
- **Ảnh container (`Dockerfile`):** build Release bằng `.NET SDK 10.0.402` (`global.json`), `dotnet restore --locked-mode` (không nâng dependency), chạy trên `mcr.microsoft.com/dotnet/aspnet:10.0` dưới user non-root `APP_UID` (`1654`), gắn OCI label `org.opencontainers.image.revision=${GIT_SHA}`. Chứa `/app/server` (DLL + `wwwroot` override) và `/srv/bangbang/release/client/reference` (khóa theo commit).
- **Asset bất biến (`:ro`):** `${BANGBANG_ASSETS_ROOT}/client/www` và `${BANGBANG_ASSETS_ROOT}/content` (gồm `catalog.json`, `templates/`, `public/`, `maps/`, `skin-effects.json`). Không chép nguồn Python, không chép DB cá nhân hay `.env`.
- **Dữ liệu bền vững (Docker volumes):**
  - `postgres_data`: toàn bộ dữ liệu PostgreSQL (`users`, `profiles`, `player_ids`, `game_profiles`, `game_receipts`, `game_grants`, `balance_overrides`, `bb_schema`, `bb_migrations`).
  - `bangbang_data` (`/srv/bangbang/persistent`): giữ key ring DataProtection (`/srv/bangbang/persistent/keys`, `chmod 700`, ngoài webroot, `ApplicationName = BangBang.CSharp.M1`) để cookie đăng nhập còn hiệu lực qua container recreate.
  - `caddy_data`, `caddy_config`: chứng chỉ TLS tự động.

---

## 2. Chính sách Cache-Control & tương thích Linux

- **HTML/bootstrap (`/html5/`, `/html5/index.html`) và override C# (`wwwroot/*`, `/html5/*.js`, `/html5/*.json`):** `Cache-Control: no-cache` (ETag/Last-Modified revalidation → tránh lệch FE/BE/catalog sau mỗi lần deploy).
- **Asset hình/âm thanh đã pin SHA (`/rez/*`, `/content/*`):** `Cache-Control: public, max-age=86400` (không đổi byte asset gốc, giảm băng thông tải lại ~3.1 GB).
- **API, WebSocket và Health (`/api/*`, `/ws/*`, `/html5/ws`, `/health*`):** `Cache-Control: no-store` (không bao giờ lưu shared-cache).
- **Tương thích đường dẫn Linux:** `SourceMapInventory` dùng `BangBang:ContentRoot` thống nhất; kiểm tra đuôi file `/rez` không phân biệt hoa/thường; toàn bộ script `deploy/*.sh` dùng định dạng LF (`\n`).

---

## 3. Đóng gói asset trên máy build & xác minh trên Linux VPS

Cập nhật 28/11/2026: dùng [BETA-RELEASE-PERFORMANCE.md](BETA-RELEASE-PERFORMANCE.md) cho gói manifest + full-skin tool cùng full SHA và collector metric nội bộ. Exporter nay luôn rehash trực tiếp, cần Python3.10+; `-RehashClient` chỉ giữ để tương thích lệnh cũ. Có chế độ metadata-only, không thay việc xác minh đủ payload trên VPS.

### Bước 1 — Xuất gói asset sạch (trên máy Windows dev)
```powershell
Set-Location -LiteralPath 'D:\source game\BangBang-CSharp'
$sha = (git rev-parse HEAD).Trim()
.\tools\Export-BetaAssets.ps1 -OutputDir "D:\releases\bangbang-assets-$sha"
# Script luôn kiểm tồn tại + kích thước và xuất đầy đủ SHA-256 cho toàn bộ file trong content/ và client/import-manifest.json (cả html5/ lẫn rez/).
# SHA-256 luôn được tính lại trực tiếp cho mọi file; không tin checksum cũ mà bỏ qua rehash.
```

Chuyển thư mục `bangbang-assets-<sha>` lên VPS (ví dụ `/srv/bangbang/assets/<sha>`) và trỏ symlink `/srv/bangbang/assets/current -> /srv/bangbang/assets/<sha>` với quyền chỉ đọc cho user container (`chmod -R a+rX`).

### Bước 2 — Kiểm tra asset trên Linux VPS trước khi chạy
```sh
cd /srv/bangbang/repo/deploy
./verify-assets.sh /srv/bangbang/assets/current "$GIT_SHA"
```
Script kiểm tra:
1. Đủ toàn bộ file bắt buộc đúng chữ hoa/thường trên Linux (`index.html`, các file `m8*_catalog.json`, `content/catalog.json`, `content/skin-effects.json`, `content/maps/*`, `content/templates/`, `content/public/`) và `client/www/rez/` không rỗng.
2. Đối chiếu `gitSha` trong `release-manifest.json` khớp với `GIT_SHA` của bản đang triển khai.
3. Không có file bí mật/DB lọt vào gói asset (`.env`, `*.sqlite*`, `*.db`, `*.key`, `*.pem`).
4. Toàn bộ ~21.726 file khai báo trong `client/import-manifest.json` (cả `html5/` và `rez/`) cùng mọi file trong `release-checksums.sha256` đều tồn tại và khớp SHA-256 100%.

---

## 4. Khởi tạo cấu hình & triển khai lần đầu

```sh
cd /srv/bangbang/repo/deploy
cp ../.env.example .env
chmod 600 .env
# Sửa .env: điền BANGBANG_DOMAIN, BANGBANG_ASSETS_ROOT, GIT_SHA,
# POSTGRES_ADMIN_PASSWORD, POSTGRES_APP_PASSWORD,
# BangBang__Proxy__AllowedHosts__0, BangBang__Beta__RegistrationInviteCode, BangBang__AdminKey.
```

> **Lưu ý tách quyền & môi trường:**
> - Khi volume `postgres_data` khởi tạo lần đầu, `deploy/postgres/init-roles.sh` dùng `psql -q -v` + `\o /dev/null` + `SELECT set_config(...) IS NOT NULL` + `format(%I/%L)` (an toàn với mật khẩu chứa dấu `'`, không bao giờ in secret ra stdout/log container) để tạo role runtime `POSTGRES_APP_USER` (`NOSUPERUSER NOCREATEDB NOCREATEROLE`) với quyền `CONNECT` + `USAGE, CREATE ON SCHEMA public`.
> - Trong `deploy/docker-compose.yml`, container `app` **không dùng `env_file: .env`** mà chỉ nhận các biến runtime tường minh; `POSTGRES_ADMIN_USER` và `POSTGRES_ADMIN_PASSWORD` không bao giờ đi vào container `app`.
> - `Program.cs` ghi nhận kết nối loopback gốc (`DirectLoopback`) **trước `UseForwardedHeaders`** (khi `RemoteIpAddress` là loopback và không có `X-Forwarded-For`/`X-Forwarded-Proto`/`Forwarded`). Request đi qua trusted proxy dù mang `X-Forwarded-For: 127.0.0.1` vẫn bị coi là không phải loopback trực tiếp và phải khớp đúng `AllowedHosts`.

Build và chạy stack:
```sh
export GIT_SHA="$(git rev-parse HEAD)"
export BUILD_DATE="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
docker compose build --pull
docker compose up -d
```

### Kiểm tra sau khi lên dịch vụ
```sh
# 1. Trạng thái container (app chỉ dùng /health/live cho Docker HEALTHCHECK)
docker compose ps

# 2. Readiness (kiểm kết nối PostgreSQL thực tế)
docker compose exec -T app bash -c 'exec 3<>/dev/tcp/127.0.0.1/5091 && printf "GET /health/ready HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n" >&3 && cat <&3'

# 3. Kiểm tra cookie sống sót sau khi recreate container app
# (Đăng nhập trước trên trình duyệt -> chạy lệnh dưới -> gọi lại /api/game/profile phải vẫn 200)
docker compose up -d --force-recreate --no-deps app

# 4. Kiểm tra /api/admin/* và /dev-lab/ bị chặn từ Internet (phải trả 404)
curl -i "https://${BANGBANG_DOMAIN}/api/admin/ops/status"
curl -i "https://${BANGBANG_DOMAIN}/dev-lab/"
```

---

## 5. Vận hành hằng ngày, bảo trì & cập nhật

### Xem log & trạng thái
```sh
docker compose logs -f --tail=200 app
docker compose logs -f --tail=100 caddy
docker compose logs -f --tail=100 postgres
```

### Truy cập kênh quản trị nội bộ (qua SSH trên VPS)
Vì Caddy chặn `/api/admin/*` từ Internet, gọi trực tiếp từ bên trong mạng container hoặc qua SSH:
```sh
# Xem trạng thái phòng/trận & safeToStop
docker compose exec -T app bash -c 'exec 3<>/dev/tcp/127.0.0.1/5091 && printf "GET /api/admin/ops/status HTTP/1.1\r\nHost: localhost\r\nX-Admin-Key: %s\r\nConnection: close\r\n\r\n" "$BangBang__AdminKey" >&3 && cat <&3'

# Bật chế độ bảo trì (từ chối trận mới, giữ trận đang chạy & reconnect)
docker compose exec -T app bash -c 'BODY="{\"enabled\":true,\"message\":\"Server dang bao tri cap nhat.\"}"; exec 3<>/dev/tcp/127.0.0.1/5091 && printf "POST /api/admin/ops/maintenance HTTP/1.1\r\nHost: localhost\r\nX-Admin-Key: %s\r\nContent-Type: application/json\r\nContent-Length: %d\r\nConnection: close\r\n\r\n%s" "$BangBang__AdminKey" "${#BODY}" "$BODY" >&3 && cat <&3'

# Cấp tài khoản beta mới (đăng ký public tắt mặc định với BangBang__Beta__AllowRegistration=false)
# Script dùng Bash (#!/usr/bin/env bash), hỏi mật khẩu ẩn (stty -echo) có xác nhận lại, chặn mọi ký tự điều khiển (kể cả NUL), không nhận mật khẩu qua tham số dòng lệnh và chỉ gọi qua loopback nội bộ.
bash ./create-account.sh
```

### Quy trình cập nhật bản mới an toàn
1. Bật chế độ bảo trì (`POST /api/admin/ops/maintenance` với `enabled: true`).
2. Theo dõi `/api/admin/ops/status` cho đến khi `safeToStop: true` (`activeMatches: 0`) hoặc hết `maintenanceDrainTimeoutSeconds` (nếu buộc dừng khi còn trận, thông báo rõ trận đang chạy trong RAM sẽ kết thúc).
3. Chạy `./backup.sh` để sao lưu PostgreSQL + key ring trước khi nâng cấp.
4. Giữ lại tag image cũ (`bangbang-rebirth-server:<old_sha>`) để rollback nhanh nếu cần.
5. Nếu có gói asset mới: chạy `./verify-assets.sh` và cập nhật symlink `/srv/bangbang/assets/current`.
6. Cập nhật `GIT_SHA` trong `.env`, chạy `docker compose build && docker compose up -d app`.
7. Kiểm tra `/health/ready` trả `200`, tắt chế độ bảo trì (`enabled: false`).

---

## 6. Backup, diễn tập Restore & Rollback

### Backup định kỳ (PostgreSQL + DataProtection key ring)
```sh
cd /srv/bangbang/repo/deploy
./backup.sh /srv/bangbang/backups
```
- Chụp `backup-manifest.txt` và chạy `pg_dump --snapshot` từ **cùng một PostgreSQL exported snapshot** (`BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY` + `pg_export_snapshot()`), đảm bảo manifest và dump nhất quán 100% ngay cả khi có thao tác ghi đồng thời.
- Quyền tệp được khóa bằng `umask 077` (`chmod 700` thư mục, `600` file dump/key).
- `BACKUP_RETENTION_DAYS` (mặc định 14 ngày) và `BACKUP_AGE_RECIPIENT` nhận từ biến môi trường host hoặc fallback đọc từ `deploy/.env`. Nếu `BACKUP_AGE_RECIPIENT` được cấu hình nhưng máy thiếu CLI `age`, script **dừng lỗi ngay (fail-fast)** thay vì âm thầm bỏ qua mã hóa.

### Diễn tập phục hồi trên DB tạm (không chạm DB đang chạy)
```sh
cd /srv/bangbang/repo/deploy
./restore-test.sh /srv/bangbang/backups/<timestamp>/postgres.dump
```
Script đọc thông số trực tiếp từ container `postgres` (`printenv`, khớp 100% với parser `.env` của Docker Compose), tạo DB tạm `bb_restore_verify_*` bằng `CREATE DATABASE` độc lập (ngoài `DO`/transaction), chạy `pg_restore --exit-on-error`, **assert fail-fast** đủ 9 bảng, `bb_schema.version = 1` và `pg_hba_file_rules` không cho phép `trust` trên TCP (`POSTGRES_INITDB_ARGS="--auth-host=scram-sha-256 --auth-local=trust"`), đối chiếu chính xác từng số dòng + `max_profile_revision` + `max_player_id` đã sắp xếp (`LC_ALL=C sort` + `diff -u`) với `backup-manifest.txt`, và kiểm xác thực mật khẩu SCRAM-SHA-256 qua TCP (`-h 127.0.0.1`) với cả ca mật khẩu sai (bắt buộc bị từ chối) lẫn mật khẩu đúng (đăng nhập `POSTGRES_APP_USER`, thử ghi/đọc + cấp ID từ sequence `player_ids` trong transaction rollback sạch), rồi xóa DB tạm bằng heredoc `DROP DATABASE` (báo lỗi nếu cleanup thất bại).

### Nguyên tắc Rollback
- Rollback code: đổi lại `GIT_SHA` về image cũ (và symlink asset cũ nếu có), chạy `docker compose up -d --no-deps app`.
- **Không tự động restore DB cũ khi rollback code** (vì sẽ làm mất giao dịch/receipt mới phát sinh). Chỉ restore DB khi có sự cố hỏng dữ liệu đã xác nhận.
- Lưu ý: trận đang đánh nằm trong RAM; mọi lượt restart/redeploy/rollback đều làm mất trận đang đánh nhưng vẫn giữ nguyên tài khoản/ví/kho/receipt trong PostgreSQL.

---

## 7. Lưu ý kiến trúc ARM64 & kiểm quota VPS miễn phí

- **ARM64 vs x64:** các base image (`mcr.microsoft.com/dotnet/sdk:10.0.402`, `mcr.microsoft.com/dotnet/aspnet:10.0`, `postgres:16-alpine`, `caddy:2.8-alpine`) đều hỗ trợ multi-arch (`linux/amd64` và `linux/arm64`). Tuy nhiên **PASS trên Windows x64 không chứng minh PASS trên Linux x64 hoặc Linux ARM64** — bắt buộc chạy `docker compose build`, `verify-assets.sh`, kiểm tra `/health/ready` (DB down/up) và hồi quy thực tế trên đúng VPS đích ở Gói E.
- **Checklist quota gói miễn phí (trước khi mở beta):**
  - Ổ đĩa trống tối thiểu ~8–10 GB (~3.1 GB `client/www` + ~55 MB `content` + ~1 GB Docker images + log rotation tối đa ~150 MB + backup PostgreSQL).
  - RAM tối thiểu 1.5–2 GB (mặc định compose cap: `app` 768m + `postgres` 384m + `caddy` 128m = ~1.28 GB; điều chỉnh qua `.env` theo VPS thực tế).
  - Băng thông egress: 1 người tải mới có thể dùng hàng trăm MB asset nếu chưa cache; kiểm tra hạn mức egress của nhà cung cấp.
  - Không bật PAYG tự động, không dựa vào credit trial hết hạn làm cam kết miễn phí lâu dài.
