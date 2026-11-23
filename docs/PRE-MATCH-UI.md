# Giao diện trước trận — 23/11/2026

Nhánh `feat/pre-match-ui`, dựa trên mốc map đã đẩy GitHub `3cbc9a0` (`feat: add controllers for all PvP maps`). Thay đổi nằm trong override C#; client JavaScript nguồn, Python, tài khoản cá nhân và combat domain giữ nguyên.

## Ba màn

1. **Tạo phòng/chọn map:** ảnh xem trước từ nguồn, tìm không dấu, lọc 6 nhóm chế độ, thông tin mục tiêu và sức chứa. Chỉ liệt kê 22 map server đã mở; không tự chuyển sang map101. Lưu lựa chọn được server xác nhận trước khi tạo. Không gửi bot mặc định vào server chỉ hỗ trợ người thật. Khóa nút trong khi gửi, bỏ phản hồi từ phiên/tài khoản/màn đã thay đổi.
2. **Chọn tank:** đủ 91 tank backend đã hỗ trợ, tìm/lọc vai trò, ảnh cấp hiện tại, mô tả kỹ năng từ catalog gốc. Đội bạn/đối thủ và trạng thái chốt lấy từ native reply. Chọn/chốt phải được server xác nhận; countdown chỉ hiển thị deadline nguồn, không tự bắt đầu trận.
3. **Chờ vào trận:** map và hai đội, tên/tank/cấp từng người, tiến độ S1709 riêng. Không có số liệu thì ghi Đang chờ; máy mình tải xong không đánh dấu người khác xong. Có thông báo lỗi và nút rời phòng. Không thêm thời gian chờ vào sản phẩm.

Bố cục xanh thép tối, nhấn vàng nhạt, ảnh gốc, khung gọn; vẫn dùng stage gốc và cơ chế thu nhỏ theo cửa sổ. Portrait lưới/đội hình tĩnh và được dispose khi đổi màn để tránh giữ timer/menu animation không cần thiết. Vùng cuộn riêng cho danh sách và mô tả. Modal giữ focus và phục hồi khi đóng; chrome cũ không đè lên ba màn mới.

## Lỗi phát hiện khi kiểm tra

- Bộ lọc nguồn cũ gắn deferred cho 3 tank đã chuyển xong, khiến chỉ thấy 88/91. Danh sách mới lấy allowlist tank runtime từ server làm quyền quyết định; giữ loại tank sở hữu và bộ lọc vai trò.
- Phiên C# tăng connection generation nhưng chưa dựng lại flow presentation. Native reducer bỏ qua toàn bộ room/selection/loading packet vì khác generation: tên map null, đội hình trống, đồng hồ trống. C# adapter nay tạo flow cùng generation trước khi mở GATE. Không tự tạo ACK, sửa packet hay nới kiểm tra generation.
- Browser QA bắt được thumbnail row bị co khi ảnh lazy chưa tải và native footer/status đè lên modal. Đã đặt chiều cao hàng và scope ẩn chrome trong flow mới.
- Entry import có version mới để không dùng lại module C# cũ từ cache; khi đang mở tab cũ, tải lại trang bằng Ctrl+F5.

## Kiểm tra đã thực hiện

- `tools/Check.ps1`: 1.965 kiểm tra C# offline PASS, build không cảnh báo/lỗi; `.run/pre-match-checks.log`.
- `tests/pre-match-ui.test.mjs`: model map/tank, tìm kiếm, tạo phòng chống trùng, phản hồi cũ, busy/đóng/focus, chốt tank, countdown, loading không giả tiến độ, dispose portrait PASS; `.run/pre-match-ui.log`. Smoke nay gọi suite này.
- `tests/client-adapter.test.mjs`: HTTP/WebSocket tài khoản, ví/kho/shop, chọn tank, restore generation, guard và đăng xuất PASS; `.run/pre-match-client-adapter.log`.
- `tests/native-map.test.mjs`: 23 vòng qua 22 map PvP, thêm assert generation/map/đội hình/deadline/localLoad, entry/move/damage/rời/nối lại PASS trên server thử riêng; `.run/pre-match-native-final.log`.
- `tests/garage-portraits.test.mjs`: 91 portrait và 13 alias nguồn, không đổi identity trang bị/skin PASS; `.run/pre-match-portraits.log`.
- `tools/Audit-Port.ps1`: 237 module nguồn không đổi, 142 partial/95 pending/0 complete; `.run/pre-match-audit.log`.
- **Chrome thực tế:** một cửa sổ, tài khoản tổng hợp và DB riêng. Tạo phòng, ảnh thumbnail, tìm không dấu Điện Chớp, đổi về Robo, 91 tank có ảnh, tìm/chọn Ichigo, deadline60s, 1/2 chốt, loading0/2 → 1/2 khi client mình tải xong còn bạn chưa xong, cuối cùng vào trận Robo. Rời trận về sảnh và mở lượt mới đã quan sát. Companion dùng real socket; riêng test cố ý trì hoãn loader25giây để quan sát màn chờ, không sửa loader sản phẩm. Đã đóng cửa sổ và tiến trình QA; không dùng tài khoản cá nhân.

Lượt native đầu chạy đồng thời browser/companion trên server thử cũ dừng ở map1 với GATE1006; lượt server sạch đã chạy đủ23vòng. Đây là biểu hiện lỗi ngắt GATE đã ghi ở mốc map trước, chưa xác định nguyên nhân; không coi rerun PASS là đã sửa lỗi mạng. Không kiểm thêm Internet, tải nhiều phòng hoặc toàn bộ skin. Browser QA lần này xác nhận ba màn với1vs1/Robo; không chứng nhận hình của tất cả map hoặc đội10người.

## Chạy thử

Chạy `Start-Dev.ps1` như README, tải lại trang. Vào Đấu trường PK → Tạo đội PK → chọn map → Tạo phòng. Mời bạn bằng mã phòng, mọi người sẵn sàng, chủ phòng bấm Vào game → chọn/chốt tank → chờ tải. Cần hai người thật; AI, PvE và mode khác chưa được mở trong đợt giao diện này. Không có ZIP mới.
