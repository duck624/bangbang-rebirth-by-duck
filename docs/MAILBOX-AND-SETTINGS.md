# Hòm thư (Đợt 1) & Bánh răng Cài đặt (BA-002)

- **Nhánh:** `feat/mailbox-and-settings` (tách từ `main` `1b5d20a`)
- **Đặc tả gốc:** `docs/ba/PHAN-HOI-BA-TAI-NGUYEN-HOM-THU-CAI-DAT.md`
- **Tài nguyên game (`client/www/`):** **Không thay đổi** (0 byte sửa trong `client/www/`, giữ nguyên `assetSetSha256`, không đụng PvE `feat/pve-first-twenty`).

---

## 1. Hòm thư (Mailbox Đợt 1)

### API & Quy tắc nghiệp vụ
- **Admin gửi thư nội bộ (chỉ loopback + `X-Admin-Key`, không mở ra Internet):**
  - `POST /api/admin/mail/send` (kèm script vận hành `deploy/send-mail.sh`, LF).
  - Bắt buộc `requestId` (`1–64` ký tự) + SHA-256 `payload_hash` lưu ở bảng `player_mail_sends` (retry cùng nội dung trả `replayed: true` không tạo thư trùng; trùng `requestId` khác nội dung trả `409`).
- **API người chơi (`.RequireAuthorization()`, `Cache-Control: no-store`, CSRF Origin):**
  - `GET /api/mail?offset=0&limit=5&filter=all|unread` — tự dọn thư đã nhận quá 12 giờ (`43200s`), trả badge `unread` & `pending`.
  - `GET /api/mail/{id}` — đánh dấu `read_at` và trả chi tiết thư.
  - `POST /api/mail/{id}/claim` — chặn `409` nếu đang chọn tank/tải trận/trong trận; chạy atomic trong transaction hồ sơ (`game_profiles` + `game_receipts` `mail-claim-<id>`), **kiểm tra sức chứa túi trước khi cộng** (túi đầy → rollback toàn bộ, không cấp nửa gói, giữ nguyên thư chưa nhận).
  - `DELETE /api/mail/{id}` — chặn xóa nếu còn quà chưa nhận.
  - `POST /api/mail/delete-read` — chỉ xóa thư đã đọc và đã nhận quà (hoặc không có quà), giữ nguyên thư còn quà.
- **Allowlist quà Đợt 1 (`MailRules.cs`):**
  - Tiền tệ: `cash` (`currency[0]` Xu), `golden` (`currency[1]` Bạc), `gift` (`currency[2]` Xu khóa), tối đa `2.000.000.000`.
  - Vật phẩm túi: chỉ `nContType` trong `{2, 3, 4, 5, 7, 9, 10}`, `nAutoUse = 0`, không có thời hạn/thẻ thuê (`iTimeLimit = 0`, `nUseTime = 0`). Chặn tank/skin (`cont 0/6`, hoãn sang Đợt 2).
- **Giới hạn & Dọn tự động:** tối đa **30 thư** / tài khoản (đầy 30 thư sẽ từ chối gửi mới, không tự xóa thư chưa nhận); thư đã nhận quà tự dọn sau **12 giờ**.

### Migration DB & Rollback Plan (cho SA & DevOps)
- **Thay đổi DB (Additive — không sửa/xóa 9 bảng cũ, giữ `bb_schema.version = 1`):**
  - Thêm 2 bảng mới bằng `CREATE TABLE IF NOT EXISTS` trong `PostgresDatabase.Initialize` và `SqliteMailbox.Initialize`:
    1. `player_mails(id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt)` + index `player_mails_user_idx`, `player_mails_claimed_idx`.
    2. `player_mail_sends(request_id, payload_hash, username, mail_id, created_at)`.
  - **Kiểm trước khi chạy production:** kiểm quyền `CREATE TABLE` của role runtime `bb_game` trên schema `public` (hoặc chạy DDL 2 bảng mới trước bằng role admin trên bản clone DB giống production).
- **Rollback Plan:**
  - Bật maintenance (`POST /api/admin/ops/maintenance`) → chờ `safeToStop=true` → quay lại image từ SHA `1b5d20afd6e445350ea28b06e41882a8540556e4` (giữ nguyên DB/volume, giữ nguyên RAM `1536m`/`512m`/`384m`).
  - Bản `1b5d20a` không đọc 2 bảng mới nên không cần `DROP TABLE` và không mất dữ liệu người chơi.
  - **Lưu ý:** Rollback code không tự thu hồi tiền/vật phẩm người chơi đã nhận từ hòm thư vào `game_profiles`.

---

## 2. Bánh răng Cài đặt & Nút Đổi mật khẩu
- **Mở 5 phím mới trong Tab `Chiến đấu`** (`csharp_battle_controls.js`, `csharp_ui.js`, `NativeRooms.cs`):
  - `Tự động bắn (1001 - Chuột phải)`: kết nối trực tiếp bộ điều khiển nguồn `battle_input.js`, tôn trọng `iFireInterv` của server.
  - `Thông tin chiến trường (71 - phím G)`: giữ phím để xem bảng đội hình/HP 2 phe, nhả phím để đóng mà không gián đoạn di chuyển.
  - `Tín hiệu chiến thuật: Công (90 - Z) / Rút lui (88 - X) / Tập hợp (67 - C)`: gửi qua GATE action `signal` → server phát gói `60009` **chỉ tới đồng đội cùng phe** (không lộ phe địch) kèm **cooldown 2.5 giây** chống spam.
  - Lưu tùy chỉnh phím vào `PlayerState.options.keyBoardSet` qua `C79`/`C88` như 4 phím cũ.
  - **Giữ khóa 2 phím:** `Skill Guild (81 - Q)` (*"Mở khi có hệ thống Guild"*) và `Phun sơn xe (70 - F)` (*"Chưa mở trong bản beta"*).
- **Nút Đổi mật khẩu:** chuyển gọn vào **Tab `Khác`** của Bánh răng Cài đặt, bỏ nút rời ở Sảnh để giữ nguyên bố cục art gốc; khóa (`disabled`) + ghi chú rõ khi đang ở phòng chờ hoặc trong trận, giữ nguyên toàn bộ bảo mật BA-001.
