# Map PvP trong bản C# — 23/11/2026

Nhánh `feat/map-modes`. Đã hoàn thành đợt 7 map PvP còn lại: hiện **22/22 map PvP có controller backend được kiểm theo source Python offline cục bộ**. Chưa triển khai PvE đợt này. Không coi việc có ảnh hoặc metadata là đã xong gameplay.

## Bảy map vừa bổ sung

| ID | Map | Cơ chế đã nối |
|---|---|---|
|1|Maya|Tù trưởng, thử thách 90 giây, nhện mìn theo ổ, tầm nhìn bụi cây|
|17|Fast Food|Mascot tuần tra, hồi máu theo chu kỳ, khống chế và hồi sinh|
|19|Robo|Robot tuần tra, quan sát trễ, ngắm và bắn ba phát, hồi sinh|
|21|Năng Lượng|Tháp cấp buff, phòng thủ điện, đạn đuổi và sét chuyền tối đa 5 mục tiêu|
|30|Sinh Tồn Mỏ|Hai cúp thắng trận, nghỉ 5 giây giữa vòng, hòa đấu lại, sụp mỏ và vùng an toàn|
|40|Sinh Tồn Thành Phố|Luật nhiều vòng, địa hỏa cảnh báo/nổ/đốt, phóng xạ tăng dần, cổng dịch chuyển|
|70|Hộ Tống Bom|Tuyến xe theo phe, người hộ tống/tốc độ, tranh chấp, giảm sát thương, phá xe và hồi sinh|

Các map trước vẫn giữ: 4, 7, 9, 10, 12, 14, 18, 20, 34, 35, 36, 37, 50, 169, 170. Mỗi phe tối đa 5 người thật; bot tank vẫn bị chặn. NPC mục tiêu của map có logic riêng, không đồng nghĩa đã chuyển toàn bộ AI tank.

## Những điểm đã kiểm kỹ

- Maya: hai tù trưởng địch cho thưởng đúng phe; hết hạn thử thách thưởng phe phòng thủ. Bốn nhện giữ ID từ lúc chưa kích hoạt, chỉ xuất hiện khi ổ mở và có chỗ hợp lệ; nổ gây sát thương rồi tự hủy, không cộng nhầm điểm hạ tank.
- Fast Food/Robo: giữ tuyến, nhịp cảm nhận trễ và luật mục tiêu của từng map. Robo không chọn nhầm trang trí map19 làm mục tiêu. Mascot hồi 300 + 5% HP tối đa, chịu khống chế đúng nhánh nguồn; hồi sinh tạo đúng một snapshot trước buff màu.
- Năng Lượng: phân biệt đồng hồ tháp buff và tháp điện. Sét có mã đời mục tiêu/phiên buff, dừng khi mất mục tiêu/tàng hình/vách nước; không đánh trúng đời tank đã hồi sinh hoặc tự thêm sát thương từ hiệu ứng.
- Hộ tống: tối đa 5 người tăng tốc 50/60/70/75/80; phe địch đủ người làm xe dừng. Giảm sát thương được tính ngay theo người đang hộ tống, không đợi hình buff. Xe bị phá hồi lại sau đúng 10 giây; hết tuyến/hết giờ so tiến độ đúng chế độ.
- Sinh tồn: kết quả chỉ xét sau khi xử lý hết sự kiện cùng thời điểm, giữ hòa khi cùng bị hạ. Khi bằng số người sống, so tổng tỷ lệ HP bằng phân số chính xác. Nghỉ 5 giây khóa điều khiển/lịch cũ; vòng mới dựng lại actor, kit, địa hình, NPC và timer, giữ điểm/thống kê của trận. Đã thử dựng lại 91 bộ kit, gồm biến hình, chiêu tích lượt, mượn chiêu và nội tại theo đời. Không cần thoát game để sang vòng hoặc tạo trận mới.
- Tầm nhìn đội chỉ lấy người chơi; ụ Minion, phân thân Kurumi và ma Pumpkin vẫn giữ khả năng quan sát riêng theo source, tránh suy giảm tank cũ. Trận kết thúc xóa lịch/đạn đang chạy và không phát kết quả lần hai.

## Bằng chứng kiểm tra

Nghiệm thu tổng hợp, phân biệt rõ bản nền và sửa cuối:

1. Full `tools/Smoke.ps1` PASS tại `.run/smoke-d4d042278cfa473383ff49d52c96e76c/result.json`: 2.012 kiểm tra C#, tài khoản/garage gốc, 91 kit qua 89 vòng trận WebSocket và 23 vòng vào/rời map (22 map + lặp map7). Có native result/return/new-room, sát thương từ xa và nối lại mục tiêu. Build 0 lỗi/0 cảnh báo.
2. Sau đó rà thêm nhánh mascot: bỏ snapshot trùng, giữ đồng bộ khống chế và reset tốc độ lúc hồi sinh. Chạy lại **bản cuối**: 21 golden source/7.790 trạng thái + 6 contract riêng, log `.run/map-last-current-checks.log`; 129 contract sinh tồn, log `.run/map-last-current-survival.log`. Không suy ra tổng 2.015 là một lượt full test đã chạy.
3. `tools/Test-NativeMaps.ps1` build lại bản cuối, 23 vòng client gốc/WebSocket thật PASS tại `.run/map-native-49e0f350069d4d158b9655473a9ddc57/result.json`; nối lại giữ ID/HP tháp điện và xe bom, ngoài các mục tiêu18/20/36. Giải mã gói reset hai map sinh tồn bằng reducer JavaScript gốc đạt (`tests/native-survival.test.mjs`).
4. Audit 237 module Python nguyên vẹn, 142 module partial/95 pending/0 complete. Runtime không gọi Python; source và vendor giữ nguyên. Không reset tài khoản, không ZIP hoặc push.

Một lượt native-map trước đó (`.run/map-native-fe7d578d5985462894f5bcb8e6b3acaf`) đóng GATE khi đi qua nhiều map; log cũ chưa giữ được lỗi giao thức gốc. Đã thêm ngữ cảnh lỗi vào test và chạy lại toàn bộ 23 vòng thành công, nhưng chưa xác định được nguyên nhân lần rớt đó; không tuyên bố đã sửa một lỗi mạng chưa tái hiện.

Các kiểm tra JavaScript trên không có DOM/pixel. Chưa kiểm hình trực tiếp hoặc chơi qua Internet/Tailscale lượt này, chưa benchmark nhiều phòng. Các công thức NPC/hazard tạm trong source offline được giữ đúng source; không coi đó là bằng chứng cân bằng 100% máy chủ thương mại nguyên tác. Người dùng đã tự chơi 1vs1 map18 và phản hồi ổn ở đợt trước.

## Cách thử bản mới

1. Dừng server C# cũ bằng Ctrl+C; chạy lại `Bang-Bang-Rebirth.cmd` trong `D:\source game\BangBang-CSharp`, rồi tải lại trang.
2. Tạo phòng, chọn một trong 22 map PvP; để bot hai phe về 0. Mỗi người đăng nhập tài khoản riêng.
3. Bạn bè vào mã phòng, sẵn sàng; chủ phòng bắt đầu, mọi người chọn/chốt tank rồi chờ khóa đầu trận hết.
4. Map30/40 tự sang vòng sau khi hết 5 giây; sau kết quả chung có thể về sảnh và tạo trận khác.

Map101 vẫn chỉ thử backend, renderer chặn vì thiếu art trận. Nếu tài nguyên tải lỗi phải giữ thông báo và đường rời phòng, không thay luật/ảnh bằng bản giả.

## Phần còn lại

Không còn map PvP trong danh sách 22 cần dựng controller mới. Vẫn còn **49 map PvE + 1 boss thế giới**, ngoài ra 44 lựa chọn PvE khó dùng lại layout/controller với difficulty riêng. AI tank, thưởng/rank lâu dài, lưu trận xuống disk, mọi skin/level, pixel QA và tải Internet là các phạm vi tiếp theo; toàn bộ game chưa chuyển xong.
