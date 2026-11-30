# Chat Sảnh / Phòng chờ & Mời phòng (BA-003)

- **Nhánh:** `feat/lobby-room-chat-invite` (tách từ `main` `1b5d20a`)
- **Đặc tả gốc (BA-003):** [BA-003-CHAT-VA-MOI-PHONG.md](ba/BA-003-CHAT-VA-MOI-PHONG.md) (`docs/ba/BA-003-CHAT-VA-MOI-PHONG.md`)
- **Tài nguyên game (`client/www/`):** **Không thay đổi** (`0` byte sửa trong `client/www/`, giữ nguyên `assetSetSha256`, độc lập với nhánh PvE `feat/pve-next-twenty` và nhánh Hòm thư `feat/mailbox-and-settings`).
- **Database / Schema:** **Không thêm bảng DB, không migration** (toàn bộ lịch sử chat lưu tạm trong RAM bằng ring-buffer cố định; khởi động lại server sẽ xóa lịch sử RAM).

---

## 1. Tóm tắt triển khai kỹ thuật

### Backend (`NativeChat.cs`, `NativeRooms.cs`, `MatchRoom.cs`)
- **Kênh & giao thức GATE WebSocket (không ảnh hưởng vòng tick 50 Hz):**
  - Request qua `60006` (`chat_history`, `chat_send`, `chat_invite`, `chat_join_invite`) → phản hồi `60007` kèm mã lỗi chuẩn `CH-01..CH-10` nếu bị từ chối.
  - Push realtime qua gói **`60010`** (`type: "history" | "message"`, chọn ID `60010` tách biệt hoàn toàn với `60009` của tín hiệu chiến thuật BA-002 để merge sạch không xung đột).
  - Các lệnh chat (`chat_history`, `chat_send`, `chat_invite`) không gọi `Notify()` broadcast snapshot phòng, tránh tải thừa cho máy chủ.
- **Lưu trữ RAM (BR-CH-06):**
  - Kênh Sảnh: `ChatRingBuffer(50)` giữ tối đa 50 tin gần nhất; người đăng nhập sau tự nhận ngay lịch sử 50 tin.
  - Kênh Phòng chờ: `Dictionary<int, ChatRingBuffer>` giữ tối đa 50 tin/phòng; tự giải phóng ngay khi phòng giải tán hoặc không còn người thật (`CleanupRoomChat`).
- **Xác thực, lọc nội dung & chống spam (BR-CH-01..05):**
  - Tên người gửi luôn lấy authoritative từ `PlayerState.Name` (fallback `Username`), bỏ qua tên từ client.
  - Loại bỏ ký tự điều khiển (`\r`, `\n`, `\t`, `\0`, ...), `Trim()`, chặn tin rỗng (`CH-01`) và quá `200` ký tự (`CH-02`).
  - Cooldown server authoritative: **2 giây** / tin nhắn thường (`CH-03`), **10 giây** / lần gửi lời mời phòng theo cả phòng và chủ phòng (`CH-05`).
  - Lời mời nhanh vào phòng (`chat_invite`): chỉ Chủ phòng ở pha `waiting` (`CH-04`/`CH-10`), phòng không mật khẩu (`CH-07`), còn ít nhất 1 chỗ người thật kể cả slot bot đồng minh thay thế (`CH-06`). Server tự dựng thẻ lời mời từ trạng thái phòng thật.
  - Vào phòng qua lời mời (`chat_join_invite`): kiểm tra lại phòng còn tồn tại (`CH-08`), chưa bắt đầu (`CH-10`), không mật khẩu (`CH-07`), còn chỗ (`CH-09`), rồi đi qua đúng luồng `Join` chuẩn (bảo toàn quota và cơ chế thay thế bot đồng minh 2v2–5v5).
  - Người đang trong pha `selecting`/`battle` không nhận broadcast chat Sảnh và không gửi được chat.

### Frontend (`csharp_chat_panel.js`, `csharp_connection.js`, `app.js`, `csharp_pre_match.css`)
- Khung chat thu gọn/mở rộng ở góc dưới trái (`z-index: 42`, không che nút tạo phòng, chọn chế độ, Bánh răng Cài đặt hay Hòm thư).
- Chỉ hiện ở pha `lobby` và `room`; tự ẩn và xóa bộ đệm phòng ngay khi rời phòng hoặc vào `selecting`/`loading`/`scene`.
- Nút **"Mời vào phòng"** chỉ hiện với **Chủ phòng** khi đang ở phòng chờ; thẻ lời mời ở Sảnh hiện nút **"Vào phòng"** (ẩn với chính chủ phòng hoặc người đang ở trong phòng).
- **Chống XSS tuyệt đối (BR-CH-02):** Toàn bộ tên người gửi, nội dung chat, thẻ lời mời và thông báo lỗi render bằng `textContent` / `createElement`, **0 sử dụng `innerHTML`/`outerHTML`/`insertAdjacentHTML`** (đã có kiểm tra tự động trong test JS).

---

## 2. Bảng nghiệm thu cho BA (TC-CH-01..TC-CH-07)

| Ca test | Nội dung nghiệm thu | Trạng thái | Kiểm thử tự động |
|---|---|---|---|
| **TC-CH-01** | Chat Sảnh realtime, đúng tên nhân vật (fallback `username`), người vào sau nhận tối đa 50 tin gần nhất trong RAM | **PASS** | `--chat-invite` |
| **TC-CH-02** | Chat Phòng chờ tách biệt hoàn toàn với Sảnh & Phòng khác; giải tán phòng dọn sạch bộ đệm RAM | **PASS** | `--chat-invite` |
| **TC-CH-03** | Chặn rỗng (`CH-01`), chặn 201 ký tự (`CH-02`), cho phép 200 ký tự, cooldown 2s (`CH-03`) & 10s mời phòng (`CH-05`) | **PASS** | `--chat-invite`, `chat-invite-ui.test.mjs` |
| **TC-CH-04** | Chuỗi XSS `<img src=x onerror=alert(1)>` & `<script>` hiển thị nguyên văn dạng text, không tạo thẻ/chạy JS; ký tự điều khiển bị loại | **PASS** | `--chat-invite`, `chat-invite-ui.test.mjs` |
| **TC-CH-05** | Chủ phòng `5v5` Bot bấm Mời vào phòng → Sảnh nhận thẻ chuẩn → Người B bấm Vào phòng → vào Phe 1 thế chỗ 1 bot đồng minh | **PASS** | `--chat-invite`, `chat-invite-ui.test.mjs` |
| **TC-CH-06** | Khách không gửi được lời mời (`CH-04`); phòng đầy (`CH-06`/`CH-09`), đã bắt đầu (`CH-10`), đã giải tán (`CH-08`) trả lỗi chuẩn, không rớt GATE. Riêng guard phòng có mật khẩu (`CH-07`, `MatchRoom.HasPassword`) đã được kiểm tự động cho cả `chat_invite` và `chat_join_invite` (lưu ý: luồng tạo phòng `C600` hiện chưa mở đặt mật khẩu trên UI) | **PASS** *(22/22 ca)* | `--chat-invite`, `chat-invite-ui.test.mjs` |
| **TC-CH-07** | Ẩn/chặn chat trong trận; không thêm bảng DB; `0` byte sửa trong `client/www/`; hồi quy đầy đủ PASS | **PASS** | `--chat-invite`, `--change-password`, `--community-quota`, `--beta-ops`, `--postgres`, 5/5 JS tests |

---

## 3. Lưu ý triển khai & Rollback cho SA / DevOps
- **Schema DB:** Không đổi (`0` bảng mới, `0` cột mới, giữ `bb_schema.version = 1`).
- **Tài nguyên tĩnh:** Không đổi `client/www/` (`assetSetSha256` giữ nguyên).
- **Rollback:** Quay lại bản `1b5d20afd6e445350ea28b06e41882a8540556e4` trực tiếp sau khi bật maintenance (`safeToStop=true`), không cần thao tác DB hay volume.
