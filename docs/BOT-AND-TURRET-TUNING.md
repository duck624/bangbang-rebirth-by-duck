# Cân chỉnh bot và đạn trụ — 28/11/2026

Theo yêu cầu chủ dự án: tăng nhẹ mức Vừa, tăng tiếp mức Khó và giảm **35% tốc độ bay** đạn trụ trên map. Nhánh `feat/bot-difficulty-tuning` tách từ `0a8692b`; đã commit/merge/push tại `8f23c72bc49687741b181f798a66098a6019f7bf`. Đây là thay đổi trước nhánh PvE, không giảm tốc thêm lần nữa khi merge PvE. Chưa có xác nhận triển khai VPS cho cân chỉnh này.

## Bot

| Preset | Thời gian chờ phản ứng × nguồn | Sai số ngắm × nguồn | Thay đổi so với preset cũ |
| --- | ---: | ---: | --- |
| Dễ | 1,45 | 1,80 | Giữ nguyên |
| Vừa | 0,85 | 0,80 | Chờ ngắn hơn 15%, sai số giảm 20% |
| Khó | 0,50 | 0,30 | Chờ ngắn hơn khoảng 23%, sai số giảm khoảng 33% so với Khó cũ 0,65/0,45 |

Nhịp nguồn 180–350 ms → Vừa khoảng 153–298 ms, Khó 90–175 ms, còn lượng tử theo tick mô phỏng hiện có. Không tăng tick rate hoặc thêm vòng lặp AI riêng. Giữ thứ tự quyết định trên quan sát cũ rồi mới quan sát tiếp, giới hạn tối thiểu 60 ms và cách dùng RNG nguồn. Không thêm HP/giáp/sát thương/MP, không giảm cooldown, không mở PRO/elite_v1 hoặc nhìn xuyên tường/sương.

`SourcePvpBotDifficulty` giữ nguyên key `easy/normal/hard`; profile không cần migrate. Phòng native luôn truyền preset đã chọn vào runtime và bộ ngắm; áp dụng cho bot đồng minh và bot địch trên 22 map PvP hiện hỗ trợ. Các phép so sánh Python thuần không truyền preset tiếp tục dùng nhịp nguồn 1×, tách khỏi cân chỉnh live. Giao diện mức Vừa bỏ nhãn “chuẩn nguồn”, vì preset mới đã được thay đổi có chủ đích.

Tham số nằm trong `src/BangBang.Domain/SourcePvpBotDifficulty.cs`; đường truyền preset nằm trong `src/BangBang.Application/NativeBattleSession.cs`.

## Đạn trụ map

`SourceBattleBalance.MapTurretProjectileSpeedMultiplier = 0.65`. Application truyền vào arena khi tạo mọi trận native, không phụ thuộc phòng có bot hay chỉ người thật. Bộ mô phỏng nguồn thuần giữ multiplier mặc định 1 để tiếp tục đối chiếu golden Python nguyên vẹn; các bài kiểm riêng phải xác nhận cân chỉnh live thực sự được áp dụng.

Chỉ `SourceMapObjectKit` của NPC map Type 4 dùng multiplier này khi tạo projectile. Giữ `nInterval`, raw damage, range, hướng ngắm, chọn mục tiêu và loại homing nguồn. Đạn tự do có thời gian bay dài hơn để giữ range; thời điểm kết luận bắn trượt không được xảy ra trước khi viên đạn chậm kết thúc. Đạn bám mục tiêu giữ cơ chế chase/lifetime refresh sẵn có. Không đổi template/ảnh nguồn, không đổi tốc độ đạn tank hoặc trụ được triệu hồi bằng skill Minion/Hồ Lô.

Đây là thay đổi vật lý server: `ProjectileFact.Speed` và snapshot reconnect mang cùng tốc độ đã giảm; client gốc nội suy vị trí theo speed đó. Không chỉ kéo chậm animation rồi gây sát thương ở thời điểm cũ. Bản thân đạn homing vẫn giữ khả năng bám mục tiêu như trước; không tự biến nó thành đạn thẳng.

## Kiểm chứng

- Preset đi qua runtime thật: chưa tới hạn thì không quyết định, tới 153 ms / 90 ms thì quyết định; bộ ngắm nguồn với preset mới có sai số nhỏ hơn.
- Native battle nhận multiplier 0,65; kiểm các template trụ lấy từ toàn bộ map PvP đang hỗ trợ bằng sân thử tách terrain để kiểm đường bắn/va chạm.
- Kiểm speed thực, packet fact/snapshot, thời gian trúng muộn hơn, sát thương lần trúng đầu và interval giữ nguyên, đạn tank dùng chung template giữ tốc độ cũ. Đạn thẳng còn bay qua mốc lifetime cũ khi cần giữ range.
- Build PASS, 0 warning / 0 error. Full Smoke PASS: **3.087 kiểm tra C#**, các bộ Node/Python, 91 bộ kỹ năng qua 89 trận, persistence restart, session lifecycle và 23 lượt native map. Log: `.run/smoke-19fdff552b81483cbcac736b1e5718c1/result.json`.
- Kiểm riêng **25 template trụ map** qua 241 assertion. Golden Python giữ nguyên. Các lần chạy dùng SQLite và tài khoản thử tách biệt; không chứng nhận PostgreSQL/VPS hoặc cảm giác chơi bằng hình ảnh.
- Không mở game hay kiểm hình trực tiếp trong đợt này. Cảm giác độ khó cuối cùng cần chủ dự án chơi thử.

## Cách thử và phạm vi bàn giao

Sau khi dùng build mới, khởi động lại backend local, tải lại trang rồi **tạo trận mới** để nhận các preset. Chọn Vừa/Khó tại màn tạo phòng. Đợt này không đổi DB/schema, không đổi biến VPS, không thay byte vendor/art.

Gói SA trước tại `artifacts/beta-0a8692bf00b71010a4aee6e222ce1756f1950e78` vẫn là bản cũ và **chưa chứa cân chỉnh này**. Không sửa manifest của gói đó để giả là bản mới. Khi chủ dự án yêu cầu phát hành, cần commit/build/gói manifest và công cụ full skin theo SHA mới rồi mới để SA triển khai.
