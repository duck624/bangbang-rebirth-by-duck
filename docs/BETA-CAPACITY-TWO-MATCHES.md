# Beta: hai trận đồng thời, mười người thật toàn server

Ngày cập nhật: **28/11/2026**. Nhánh: `chore/beta-two-matches-ten-players`.
Base: `d6f831b76312329eb22c1b788f357ea748ff5063`.

## Cấu hình phát hành

```ini
BangBang__Beta__MaxActiveMatches=2
BangBang__Beta__MaxWaitingRooms=1
BangBang__Beta__MaxConnectedPlayers=10
BangBang__Beta__MaxHumansPerRoom=5
BangBang__Beta__AllowRegistration=false
```

Mẫu `.env.example` và fallback `deploy/docker-compose.yml` được đồng bộ. Không đổi giá trị mặc định local/dev trong `BetaRuntimeOptions`; quota được bind qua Options như trước. Giữ `deploy.replicas: 1`, giới hạn tài nguyên container và các cấu hình bảo mật hiện có.

## Hành vi và cách tính suất

- Có tối đa hai suất trận, tính từ `selecting` qua loading tới trận đang chạy. Đặt suất trước khi tải ngăn nhiều phòng vượt giới hạn đồng thời; trận đã kết thúc không còn chiếm active slot.
- Có thêm tối đa một phòng `waiting`. Vì chỉ có một phòng chờ, tạo phòng A, đưa A sang chọn tank, rồi mới tạo phòng B. Hai phiên có thể chờ tải và chạy đồng thời; không yêu cầu hai phòng cùng tồn tại ở trạng thái waiting trước đó.
- Mỗi phòng tối đa năm người thật; chọn đội hình5v5 để server bù bot đồng minh khi thiếu người. Bạn vào phòng chờ sẽ thay bot đồng minh, rời lúc chờ sẽ được bù bot lại. Giữ nguyên preflight, AI, gameplay và điều kiện tải trận chỉ chờ ACK người thật.
- Toàn server tối đa mười người thật kết nối GATE, bao gồm sảnh, phòng chờ, chọn/tải và đang đánh. Bot không có socket/tài khoản giả và không tính vào quota người thật. Chỉ mở trang/đăng nhập HTTP mà chưa kết nối GATE không tự chiếm một slot chơi.
- Người bị ngắt mạng trong trận còn hoạt động được giữ suất trong thời gian reconnect hiện có (120giây). Suất giữ này ngăn người mới chiếm chỗ; reconnect không cộng thêm một slot. Sau hết grace, xử lý dọn theo logic hiện tại.
- Hai trận đủ5người/phòng dùng hết mười slot; khi đó không còn người ngoài để đứng thêm một phòng chờ. Hỗ trợ một phòng chờ là giới hạn phòng, không cho phép người thứ11. Trường hợp hợp lệ:5người ở trận A +3người ở trận B +1chủ phòng chờ +1người ở sảnh; bot bù phần thiếu trong các trận.

## Phạm vi thay đổi

| Mảng | Thay đổi |
| --- | --- |
| Cấu hình | `.env.example`: active2, connected10. Compose fallback tương ứng2/10; waiting1 và per-room5 giữ nguyên. |
| Runtime | Không đổi Domain/Application/Server. Logic quota, reconnect, auto-fill và khóa phòng hiện tại đã đáp ứng. |
| Kiểm thử | Thêm `BetaTwoMatchCapacityChecks.cs`, gọi từ `BetaOpsChecks.Run` để có trong cả suite mặc định và `--beta-ops`. |
| Tài liệu | Báo cáo này và liên kết/cảnh báo cấu hình trong runbook Gói C. |
| DB | Không migration, không đổi schema, không sửa tài khoản/save, không reset tiền/tank; không cần restore DB. |
| Frontend/asset | Không đổi JS/CSS/UI, vendor client, catalog, ảnh/âm thanh hoặc asset manifest; không cần thay byte asset. Pipeline vẫn yêu cầu release manifest khớp SHA phát hành; xem lưu ý dưới đây. |

## Kiểm chứng

Bộ capacity dùng `NativeRooms`/`NativeBattleSession` thật và frame native, hồ sơ thuần RAM; không ghi DB người chơi, không mở game/trình duyệt. Đọc quota từ chính `.env.example` và kiểm khớp Compose fallback.

Các ca:

1. Mười người ở sảnh được nhận, người thứ11 bị chặn.
2. Người thứ6 bị chặn vào phòng đã có5người thật.
3. Người vào/rời phòng chờ thay và bù đúng bot đồng minh.
4. Hai final-lock chạy từ hai task đồng thời tạo hai session; hai ACK vào trận cuối chạy đồng thời tạo hai world; tất cả người thật nhận entry1550 và hai world thực sự tick.
5. Hai trận vẫn chạy trong khi một phòng chờ tồn tại; bắt đầu trận thứ3 bị chặn, tạo phòng chờ thứ2 bị chặn.
6. Kịch bản8người đang đánh +1phòng chờ +1sảnh có tổng10;12bot không chiếm quota người thật.
7. Kịch bản hai phòng đủ5người thật mỗi phòng cùng10bot tổng cộng.
8. Disconnect người đang đánh giữ đủ10suất; reconnect tranh đồng thời với người thứ11 vẫn nhận đúng người cũ, không vượt quota. Entry phục hồi giữ actor/phòng cũ; teardown socket cũ không ngắt phiên mới.
9. Một người ở sảnh rời sẽ nhả suất; hai người mới tranh suất cuối chỉ một người được nhận.

Kết quả ngày **28/11/2026**:

- Full `tools/Smoke.ps1`: **PASS**, exit0; hai build kiểm/server đều0warning,0error.
- **ALL 2837 CHECKS PASSED**, gồm27assertion quota mới qua frame native, dùng hồ sơ RAM.
- WebSocket framing/close; pre-match UI; native-match UI; survival reducer; account adapter; portrait audit; restart persistence;91kit/89trận; result return; session lifecycle và23vòng22map native: **PASS**.
- `docker compose --env-file .env.example -f deploy/docker-compose.yml config --quiet`: **PASS**, chỉ parse cấu hình, không chạy container.
- Log local: `.run/smoke-f73dde0402f9488a8ff33aa49c55ea07/result.json` và các log suite cùng thư mục. Log điều phối: `.run/beta-capacity-faf6340176124bc3a947ddf24b543fed/smoke-resumed.log`.
- Lượt smoke đầu bị dừng theo yêu cầu tạm ngưng, không tính là PASS; kết quả trên là một lượt full smoke chạy lại và hoàn tất. Dữ liệu SQLite smoke tách riêng; không mở/sửa DB PostgreSQL cá nhân. Không có thay đổi storage nên không chạy lại PostgreSQL cutover/migration.

Đây là kiểm đúng chức năng/đồng bộ trên máy Windows, không phải chứng nhận VPS đủ CPU/RAM cho hai trận5v5 hoặc Internet mượt. SA/DevOps vẫn cần đo tick p99, bộ nhớ và queue trên VPS thật theo Gói E; không tự tăng quota tài nguyên hoặc thuê dịch vụ.

## Các biến cần sửa trên VPS

Trong file riêng `deploy/.env` đang dùng, đặt đủ bốn biến2/1/10/5 ở trên và giữ `BangBang__Beta__AllowRegistration=false`. Không copy đè `.env` thật bằng `.env.example`: phải giữ domain, kết nối DB, key và các secret hiện có. Giá trị `.env`/biến môi trường shell đang export có thể ghi đè fallback Compose; pull code một mình không cập nhật cấu hình riêng đã có.

SA/DevOps kiểm `docker compose config --quiet` và các giá trị quota đã resolve mà không đưa output chứa secret vào chat/log công khai. Khi được phép triển khai, dùng image/release từ SHA bàn giao, drain theo runbook rồi recreate app để Options nhận giá trị mới; `docker compose restart` đơn thuần không nạp environment mới vào container. Giữ một replica. Không cần dừng/xóa volume PostgreSQL. Nội dung asset không đổi, nhưng `verify-assets.sh` vẫn kiểm `release-manifest.json.gitSha` với SHA phát hành. SA/DevOps cần xuất bundle/manifest theo SHA mới bằng quy trình hiện có (có thể đồng bộ tăng dần các byte không đổi), không dùng manifest mang SHA cũ rồi bỏ qua bước xác minh.

**Chưa deploy lên VPS trong công việc này.**
