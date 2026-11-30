# Nghiệm thu BA-002 & Đề xuất chốt đặc tả đợt tiếp theo (BA-003)

- **Nhánh thực hiện:** `feat/mailbox-and-settings` (tách từ `main` `1b5d20a`)
- **Tài liệu kỹ thuật & DB/Rollback cho SA & DevOps:** `docs/MAILBOX-AND-SETTINGS.md`
- **Đối tượng đọc:** BA (nghiệm thu BA-002 + chốt phạm vi BA-003) và SA/DevOps (đối chiếu SHA review)

---

## Phần 1 — Bảng nghiệm thu nhanh BA-002 (Đã code & kiểm thử đạt)

| Hạng mục BA-002 | Yêu cầu đã chốt với BA | Trạng thái thực tế | Bằng chứng kiểm thử |
|---|---|---|---|
| **1. Tài nguyên game** | Không import thêm từ `BangBang_Offline\www\`, giữ nguyên `assetSetSha256`, không đụng nhánh PvE | **Đạt** (`0` byte thay đổi trong `client/www/`) | `git status` + `--beta-ops` PASS |
| **2. Hòm thư — Nguồn phát** | Đợt 1 chỉ Admin gửi qua API nội bộ loopback + `X-Admin-Key`, bắt buộc `requestId` chống gửi trùng; chưa có thư chào mừng tự động / thưởng sau trận | **Đạt** (`POST /api/admin/mail/send` + `deploy/send-mail.sh` LF; retry cùng nội dung trả `replayed: true`, khác nội dung trả `409`) | `--mailbox-settings`, `--postgres` (96/96), Live HTTP E2E PASS |
| **3. Hòm thư — Allowlist quà** | Tiền tệ `cash`/`golden`/`gift` (`currency[0..2]`) + vật phẩm túi `cont {2,3,4,5,7,9,10}` (`nAutoUse=0`, không thời hạn/thẻ thuê); chặn tank/skin (`cont 0/6`) | **Đạt** (đã kiểm chặn `nAutoUse`, `cont=6` skin và `kind=tank`) | `--mailbox-settings` PASS |
| **4. Hòm thư — An toàn nhận quà & sức chứa** | Tối đa 30 thư (đầy từ chối, không tự xóa thư chưa nhận); dọn thư đã nhận sau 12h; nhận quà atomic (túi đầy rollback toàn bộ); chặn nhận khi chọn tank/tải trận/trong trận (`409`); `delete-read` giữ thư còn quà | **Đạt** | `--mailbox-settings`, `--postgres`, Live HTTP E2E PASS |
| **5. Database & Rollback** | Thêm bảng additive `player_mails`, `player_mail_sends` (`CREATE TABLE IF NOT EXISTS`), tài liệu migration & rollback rõ cho SA/DevOps | **Đạt** (ghi chi tiết trong `docs/MAILBOX-AND-SETTINGS.md`, mốc rollback `1b5d20a`) | `--postgres` 96/96 PASS trên PostgreSQL 16 thật |
| **6. Bánh răng Cài đặt (7 phím)** | Mở 5 phím (`Tự động bắn 1001`, `Thông tin chiến trường G/71`, `Tín hiệu Z/X/C` chỉ hiện cho đồng đội + chống spam `2.5s`, lưu `keyBoardSet`); giữ khóa `Skill Guild Q` và `Phun sơn F` kèm chú thích | **Đạt** | `--mailbox-settings` + `mailbox-settings-ui.test.mjs` PASS |
| **7. Nút Đổi mật khẩu** | Đưa gọn vào Tab `Khác` trong Bánh răng Cài đặt, gỡ nút rời ngoài Sảnh, giữ nguyên luật khóa theo pha & bảo mật BA-001 | **Đạt** | `mailbox-settings-ui.test.mjs` + `change-password-ui.test.mjs` + `--change-password` (32/32) PASS |

**Tổng hợp kết quả kiểm thử trước khi bàn giao:**
- Build `BangBang.sln`: `0 Warning(s), 0 Error(s)`.
- C# checks: `--mailbox-settings` PASS, `--change-password` 32/32 PASS, `--community-quota` 74/74 PASS, `--beta-ops` PASS.
- PostgreSQL 16 thật (`--postgres`): **96/96 PASS**.
- JS UI tests: **5/5 bộ PASS** (`mailbox-settings-ui`, `change-password-ui`, `pre-match-ui`, `native-match-ui`, `skill-icons`).
- Live HTTP E2E (`BangBang.Server.dll`): **PASS** toàn bộ luồng gửi thư Admin → đọc → chặn xóa khi còn quà → nhận quà nguyên tử → chặn nhận trùng → xóa thư đã đọc.

---

## Phần 2 — Đề xuất các hướng làm tiếp cho BA chốt (BA-003)

Để chuẩn bị đợt phát triển tiếp theo mà không ảnh hưởng nhánh PvE đang chạy song song, Dev đề xuất **4 ứng viên** dưới đây để BA chọn **1 hạng mục ưu tiên** và chốt các câu hỏi nghiệp vụ tương ứng:

### Lựa chọn A (Dev khuyến nghị ưu tiên cho Beta 10–20 người): Chat Sảnh / Phòng chờ & Mời bạn bè
- **Giá trị thực tế:** Giúp cộng đồng Beta 10–20 người dễ rủ nhau ghép phòng PvP `2v2–5v5` ngay trong game thay vì phải nhắn ngoài.
- **Phạm vi đề xuất (Đợt 1 gọn):**
  - Chat kênh **Sảnh** và kênh **Phòng chờ** (realtime qua WebSocket hiện có, giới hạn độ dài, chống spam cooldown, lọc ký tự điều khiển/XSS).
  - Nút gửi **lời mời nhanh vào phòng** (hiện mã phòng / nút "Vào phòng" nếu phòng còn chỗ).
- **Tác động DB:** Không bắt buộc thêm bảng nếu chỉ giữ lịch sử chat trong RAM (50 tin gần nhất).
- **Câu hỏi cần BA chốt nếu chọn A:**
  1. Có cần **chat trong trận** (đồng đội / toàn trận) ngay ở đợt này không, hay chỉ làm **Sảnh + Phòng chờ** trước?
  2. Có cần lưu lịch sử chat vào PostgreSQL để hậu kiểm không, hay chỉ lưu tạm trong RAM?
  3. Độ dài tối đa 1 tin nhắn (đề xuất: `200` ký tự) và cooldown chống spam (đề xuất: `1.5–2 giây`)?

### Lựa chọn B: Lịch sử đấu & Bảng xếp hạng PvP
- **Giá trị thực tế:** Lưu kết quả sau mỗi trận PvP để tạo động lực thi đấu và theo dõi tiến độ cộng đồng.
- **Phạm vi đề xuất:**
  - Ghi nhận kết quả trận PvP kết thúc hợp lệ: bản đồ, chế độ (`1v1..5v5`), kết quả Thắng/Thua, K/D/A, thời lượng, danh sách người chơi.
  - Màn hình **Lịch sử 20 trận gần nhất** của cá nhân + **Bảng xếp hạng Top 20** (theo số trận thắng / điểm PvP).
- **Tác động DB:** Additive — thêm bảng `match_history` (và/hoặc `player_pvp_stats`), không sửa bảng cũ.
- **Câu hỏi cần BA chốt nếu chọn B:**
  1. Trận **Co-op với Bot** có tính vào Bảng xếp hạng không, hay **chỉ tính trận PvP người vs người**? (Dev khuyến nghị: chỉ tính PvP vào BXH, Co-op chỉ ghi lịch sử nếu cần).
  2. Trận bị bỏ dở / đối thủ thoát sớm trước mốc X giây có tính điểm không?
  3. Tiêu chí xếp hạng ưu tiên: **Tổng trận thắng**, **Điểm Elo/RP**, hay **Tỉ lệ thắng (tối thiểu N trận)**?

### Lựa chọn C: Hòm thư Đợt 2 (Tự động hóa & Quà Tank/Skin)
- **Giá trị thực tế:** Hoàn thiện phần đã hẹn ở BA-002.
- **Phạm vi đề xuất:**
  - **Thư chào mừng tự động** (gửi 1 lần duy nhất khi tài khoản mới đăng nhập lần đầu, có `requestId` cố định theo user).
  - **Thư thưởng sau trận** (tùy chọn giới hạn số lần/ngày chống farm).
  - **Tặng Tank/Skin qua thư** (kèm luật xử lý khi tài khoản đã sở hữu tank/skin đó).
- **Tác động DB:** Dùng lại bảng `player_mails` & `player_mail_sends` hiện có (có thể thêm cột/bảng nhỏ nếu giới hạn thưởng ngày).
- **Câu hỏi cần BA chốt nếu chọn C:**
  1. Nội dung & gói quà cụ thể của **Thư chào mừng** (nếu acc Beta đã sẵn 91 tank lv6 thì tặng tiền tệ/nguyên liệu gì)?
  2. Nếu nhận thư chứa Tank/Skin **đã sở hữu** thì: (a) chặn nhận, (b) đánh dấu đã nhận & bỏ qua món trùng, hay (c) quy đổi sang Xu/Bạc?
  3. Thưởng sau trận có giới hạn tối đa bao nhiêu trận/ngày và áp dụng cho PvP hay cả Co-op Bot?

### Lựa chọn D: Điểm danh hàng ngày (Daily Check-in)
- **Giá trị thực tế:** Giữ chân người chơi đăng nhập mỗi ngày, tận dụng ngay Hòm thư & Túi đồ đã có.
- **Phạm vi đề xuất:** Điểm danh 7 ngày / chu kỳ tháng theo múi giờ `Asia/Ho_Chi_Minh` (`UTC+7`), nhận quà trực tiếp hoặc gửi qua Hòm thư.
- **Tác động DB:** Additive — thêm bảng `player_checkins`.
- **Câu hỏi cần BA chốt nếu chọn D:**
  1. Chu kỳ điểm danh **7 ngày lặp lại** hay **theo tháng (28–31 ngày)**?
  2. Quà điểm danh cộng thẳng vào ví/túi hay gửi qua Hòm thư?
  3. Danh sách quà cụ thể cho từng ngày?

---

## Phần 3 — Chốt nhanh của BA (để điền & gửi lại Dev)
1. **Nghiệm thu BA-002:** `[ ] Đồng ý chuyển SA & DevOps review/merge` / `[ ] Cần chỉnh thêm: ...`
2. **Chọn hạng mục BA-003 ưu tiên:** `[ ] A (Chat & Mời phòng)` / `[ ] B (Lịch sử đấu & BXH)` / `[ ] C (Hòm thư Đợt 2)` / `[ ] D (Điểm danh ngày)`
3. **Các lưu ý nghiệp vụ bổ sung cho BA-003:** *(điền theo các câu hỏi ở mục đã chọn)*
