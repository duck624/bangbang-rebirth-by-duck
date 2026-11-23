# Kiểm trực tiếp hai client — 24/11/2026

Nhánh `fix/result-return-flow`, dựa trên `adf420f`. Người dùng cho phép mở cửa sổ kiểm thử. Dùng hai tab IAB với hai cookie/storage origin riêng (`127.0.0.1` và `localhost`) trên cùng một server PostgreSQL thử; đây không phải hai máy vật lý hoặc mạng Internet. Tài khoản qa_live_1123_host/guest và DB bb_test_ đều được tạo riêng cho lượt kiểm, không dùng tài khoản cá nhân.

## Lỗi tìm thấy và bản sửa

Bảng kết quả trận đã xuất hiện ở cả hai phía, nhưng bấm Về sảnh báo “Hãy rời phòng và về sảnh để đổi trang bị hoặc mua sắm.” `M4Connection.closeResult()` dùng opcode613. Danh sách lệnh trận của C# adapter thiếu613, nên `request()` gửi nó vào HTTP profile-command handler thay vì GATE. Guard hồ sơ từ chối đúng, nhưng người chơi bị kẹt ở bảng kết quả.

Thêm riêng613 vào danh sách chuyển qua GATE. Quyền quyết định kết thúc vẫn ở `NativeRooms`: từ chối ACK khi trận chưa có kết quả; trả về sảnh sau kết quả; ACK lặp khi đã ở sảnh không tạo giao dịch hồ sơ. Không đổi skill/sát thương/giá/reward, DB schema hoặc source JavaScript gốc.

`tests/result-return.test.mjs` tái hiện sai trước sửa và PASS sau sửa, dùng socket thật + codec opcode613 nguồn. Test kiểm room authority từ chối khi chưa có kết quả, ACK khi ở lobby và xác nhận không có HTTP profile-command613. Nó không tự tạo kết quả hoặc tua thời gian. Smoke gọi regression này; nghiệm thu hoàn tất trận thực tế được thực hiện qua giao diện bên dưới.

## Những gì đã quan sát trên giao diện

- Phòng227714, Việt Dã (map7): mời đúng phe, sẵn sàng, chọn Zoro/Ichigo cấp6, chốt, tải và vào cùng map. Điều khiển WASD, chuột và Space/R hoạt động. Space Zoro làm Ichigo4510→3517HP; Bankai/R Ichigo làm Zoro5455→4686HP và MP150→120; MP sau đó hồi150. Tên chiêu biến thể, cooldown, số lượt và khóa chiêu đang thi triển đều hiện trên HUD.
- Reload tab chủ phòng giữa trận; đóng rồi mở lại tab khách: trở lại cùng trận, thời gian/HP không reset. Đây là gián đoạn tab/transport, không giả là kiểm mất Wi-Fi thật.
- Chờ đủ deadline nguồn10:00, không tua đồng hồ. Cả hai nhận kết quả Hòa. Bắt lỗi Về sảnh, sửa adapter, reload hai tab để nạp bản sửa và phục hồi nguyên bảng kết quả; sau đó cả hai về sảnh thành công.
- Cùng phiên đó tạo phòng529896, Vật Tổ (map18), chọn lại Zoro/Ichigo, vào trận mới với HP5455/4510 và MP150. Không reload sau khi đã nạp bản sửa. Chờ đủ3:30 nguồn; cả hai nhận kết quả, bấm Về sảnh thành công.
- Sau trận thứ hai tạo tiếp phòng723278 và mời client khách vào thành công, cùng hiển thị2người/0bot. Rời phòng, logout hai tài khoản, đóng tab kiểm và phục hồi viewport tạm1280×800. Không còn cửa sổ QA mở.

Console sau sửa không có error/warning ở hai tab. Hai trận có kết quả hòa/điểm0; đây không phải nghiệm thu nhận thưởng, tăng hạng hay mọi trường hợp thắng/thua. Phần game chưa chuyển vẫn giữ phạm vi cũ.

## Hồi quy sau sửa

Build server thử riêng0warning/0error. Trên tiến trình PostgreSQL thử khác, lần lượt PASS: result-return routing,91kit/89trận native, session lifecycle,23vòng22map và original-class account adapter. Không nới so sánh HP hoặc cooldown. Lượt này không chạy lại toàn bộ2015C#/HTTP và93DBcontracts vì không đổi backend/schema; mốc đó đã PASS ở `adf420f` và được ghi riêng trong SESSION-LIFECYCLE.md.

Bằng chứng dưới `.run/live-duel-81c4dccb96a042c1b4df3be0bf9054f2`: `result-return-before.log`, `result-return-after.log`, `regression-result.json`, `result-route.log`, `native-duels.log`, `session-lifecycle.log`, `native-maps.log`, `account-adapter.log`, `browser-proof.json` (AX snapshots/diffs), `browser-combat.jpg`, `browser-first-result.jpg`, `browser-second-result.jpg`, `browser-next-room.jpg`. Thư mục này bị loại khỏi Git; chỉ chứa QA tổng hợp, không phải dữ liệu người chơi thật.

Không chứng nhận latency khác Wi-Fi/Tailscale, mất mạng vật lý, tải nhiều phòng, tất cả hình ảnh91tank/skin, AI hoặc PvE. Không phát sinh dịch vụ trả phí, push hoặc ZIP.
