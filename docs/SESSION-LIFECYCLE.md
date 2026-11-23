# Ổn định phiên và vòng đời trận — 23/11/2026

Nhánh `fix/session-lifecycle`, dựa trên `f2a8248`. Dùng PostgreSQL đã chuyển; không import lại, reset hay cấp tiền cho tài khoản thật. Giao diện/art gốc, tank, skill, sát thương, cooldown, mục tiêu map và phần thưởng không thay đổi trong đợt này.

## Các lỗi runtime đã tái hiện và sửa

- Kết nối lại trong lúc thao tác trước còn chờ: phiên mới kế thừa `play.busy`, khiến yêu cầu trạng thái phòng bị chặn. Adapter tạo state/view mới, bỏ tham chiếu scene/loader cũ và kiểm generation của callback. Mã đối soát giao dịch trong localStorage vẫn giữ theo tài khoản. Phản hồi thiết lập hoặc finally của thao tác cũ không được ghi vào phiên mới.
- Server chủ động kết thúc phiên: hủy ReceiveAsync trước close handshake làm ManagedWebSocket bị abort và client nhận1006. Server dừng producer, chờ sender có giới hạn, gửi close frame trước rồi mới hủy phần còn lại. Không chồng hai sender hoặc chờ peer vô hạn. Disconnect lặp không phát thay đổi hiện diện lần nữa.
- Dữ liệu map có nhiều frame nhỏ: sender gom các frame đang sẵn, mục tiêu32KiB mỗi lượt WebSocket; một frame nguồn lớn hơn được gửi riêng. Không thêm timer chờ, bỏ frame, rút bớt hiệu ứng hoặc đổi tần suất mô phỏng. Hàng đợi2MiB và deadline gửi3giây vẫn giữ. Lỗi gửi/nhận có log hướng lỗi và số byte chờ; không ghi credential/payload người chơi.

## Phân biệt lỗi trong công cụ kiểm thử

TCP WebSocket client tại `tests/native-websocket.mjs` đọc sai payload đúng127byte: sau khi giải mã nhánh length126 thành127, một `if` độc lập lại coi nó là nhánh header64bit. Điều này tự tạo lỗi Frame too large rồi ngắt1006, làm HP của hai client kiểm thử không còn khớp. Đổi thành hai nhánh loại trừ nhau; thêm kiểm header chia đoạn với125/126/127/128/32768byte. Không nới so sánh HP hoặc sửa damage để làm test qua.

Bộ TCP kiểm thử cũng dừng xử lý sau close frame và chuyển ngay sang CLOSING, tránh phản hồi vào stream đã end. Đây là sửa harness, không phải thay bộ đọc WebSocket của trình duyệt. Log map1 cũ không có nguyên nhân TCP chi tiết, nên không thể quy mọi lần1006 trong quá khứ cho duy nhất lỗi127byte. Mất mạng thật vẫn có thể ngắt kết nối.

## Kiểm tra

`tools/Test-Postgres.ps1` dùng DB `bb_test_<GUID>` riêng. `tools/Smoke.ps1` nay còn kiểm:

1. Tạo tài khoản tổng hợp, chọn Ichigo, lưu thiết lập, trang bị/nuôi trợ thủ, mua đồ rồi cố ý làm mất phản hồi sau commit.
2. Tắt tiến trình server thử và mở lại với cùng DB/khóa DataProtection. Cookie vẫn xác thực, toàn bộ profile/revision khớp, đối soát được giao dịch, gửi lại apply cũ không trừ tiền/cấp đồ lần hai.
3. Kết nối lại khi action cũ chưa xong; ba vòng vào trận/đánh/rời trên cùng socket; ba vòng Maya có tải geometry và chạy map; hủy chọn tank; rời lúc loader còn chờ rồi hoàn tất loader cũ; vào trận mới; nối lại cùng trận; logout server đóng1000; input native sai đóng1007 rồi vẫn kết nối lại được.
4. Giữ toàn bộ kiểm C#/HTTP, UI model/account adapter,91kit/89vòng trận và23vòng vào/rời22map PvP. Các contract NativeRooms hiện có đi qua kết quả thật, C613, về sảnh và mở trận tiếp bằng đồng hồ mô phỏng; không tạo endpoint tua thời gian trong sản phẩm.

Bằng chứng tập trung: `.run/session-focus/before.log` (lỗi busy trước sửa), `after-busy.log` (logout1006 trước sửa), `after-batching.log` (luồng sau sửa), `persist-write.log`/`persist-read.log` (restart thật); `.run/session-diagnostic/ws127-before.log`/`ws127-after.log` và `mermaid-fixed.log` (10trận HP hai observer khớp).

Bộ nghiệm thu cuối **PASS toàn bộ trong một lượt** tại `.run/postgres-80f3259bf59349a79562abcc729bd79b` / `.run/smoke-6882fbf610d64ceea87506a287860215`:93PostgreSQL contracts,2015C#/HTTP checks, UI/account/portrait/reducer suites,91kit/89trận, các ca persistence/session mới và23vòng22map. Build0cảnh báo/lỗi. Ba vòng đo truyền219native frame qua87WebSocket message; đây là giảm số lần gửi, không giảm nội dung gameplay. Ba vòng Maya riêng cũng PASS. Test DB cuối được runner thu dọn sau PASS; dữ liệu thật không bị ghi. Lượt trước tại `.run/smoke-b27b38cfe6f7427c85203c3e06b78114` qua2015C#/HTTP và persistence restart, dừng ở89-match suite vì parser127byte của harness; không gọi lượt đó là full PASS.

Phạm vi là localhost với tài khoản/DB thử và reducer JavaScript gốc. Không phải nghiệm thu pixel, Internet, nhiều phòng tải cao, PvE hoặc AI. Không mở trình duyệt/game trong đợt này. Không ZIP hoặc push.

## Chạy bản mới

Dừng server cũ bằng Ctrl+C trong cửa sổ của nó, mở `Bang-Bang-Rebirth.cmd` như cũ, rồi tải lại tab bằng Ctrl+F5. PostgreSQL local tự bật khi cần. Dữ liệu thật và bản sao lưu vẫn ở thư mục riêng; không đưa `data/` hoặc `.run/` lên Git.

## Bổ sung kiểm giao diện 24/11/2026

Kiểm hai browser client đến kết quả thật phát hiện adapter thiếu route613 cho nút Về sảnh. Các contract backend C613 trước đó đúng, nhưng chưa bắt được lỗi đường gửi từ nút giao diện. Đã bổ sung regression và nghiệm thu hai trận tự kết thúc, quay về sảnh rồi tạo phòng tiếp; xem [LIVE-DUEL-QA.md](LIVE-DUEL-QA.md). Không coi các kiểm leave509 trước đó là thay thế cho kiểm nút kết quả613.
