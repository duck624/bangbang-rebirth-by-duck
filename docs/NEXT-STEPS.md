# Bang Bang Rebirth — công việc tiếp theo

Cập nhật theo source local ngày **25/11/2026**. Đọc [tổng quan](TECHNICAL-OVERVIEW.md) trước. Tài liệu này thay kế hoạch 24/11 và các prompt bàn giao bot cũ; không yêu cầu làm lại phần code đã tồn tại.

## 1. Mục tiêu gần nhất

Hoàn thiện trải nghiệm đấu bot trên nền đã có, sau đó mở thêm chính sách AI tank và tổ hợp phòng theo từng bước có kiểm chứng. **Chưa ưu tiên deploy, đóng gói, PvE hoặc viết lại giao diện.** Chủ dự án tự dán code; không tự sửa gameplay khi chưa được cấp quyền.

Hiện có 91 combat kit, 22 controller PvP và AI tank Zoro/Ichigo. Code bot objective đã bao phủ các nhóm22map nhưng cần baseline nghiệm thu hiện tại. Preflight chỉ mở1người–1bot cấp6, cường hóa0, policy `legacy`; mở thêm tank bot khác với mở thêm slot/phòng.

## 2. Thứ tự đề xuất

| Thứ tự | Việc | Kết quả phải bàn giao | Vì sao làm trước/sau |
| --- | --- | --- | --- |
| 0 | Chốt baseline checkout hiện tại | Nhánh/HEAD/diff, log kiểm mới, phạm vi PASS/FAIL | Tài liệu/log cũ không bao trùm mọi thay đổi trên đĩa |
| 1 | Nghiệm thu và sửa lỗi bot22map hiện có | Bộ ca mục tiêu + vòng đời, lỗi được tái hiện và sửa | Tránh mở rộng số tank khi nền di chuyển/round/session còn lỗi |
| 2 | Mở thêm AI tank theo nhóm nguồn | Registry/policy/fixture/UI allowlist khớp nhau | Tái sử dụng combat kit, không viết lại91tank |
| 3 | Mở cấu hình phòng bot và cân nhắc độ khó | Luật room/preflight, UI, test đúng tổ hợp đã duyệt | Không thể chỉ thêm ô dropdown rồi bỏ guard |
| 4 | Đo tải, kiểm nhiều client và làm mượt | Chỉ số tick/queue/latency và hồi quy không đổi gameplay | Đo nguyên nhân trước khi tối ưu |
| 5 | Đóng các khoảng trống còn lại của bản port | Danh mục có nguồn/thiếu nguồn và từng đợt nghiệm thu | Skin/level, kinh tế, PvE là các gói riêng |

Không cần làm tất cả một lượt. Mỗi đợt nên là một thay đổi hoàn chỉnh, có kiểm thử và điểm dừng review được. Không dùng số lượng assertion làm thước đo duy nhất cho độ hoàn thiện.

## 3. Việc0 — chốt baseline trước khi code tiếp

**Đầu vào:** source local thực tế, `AGENTS.md`, `CHECKPOINT.md`, log gần nhất chủ dự án gửi. Kiểm nhánh/diff; không tự đổi nhánh có thay đổi chưa lưu.

**Thực hiện:** build/checks; hai bộ UI contract trong tổng quan; nếu cần full HTTP/native thì smoke trên dữ liệu thử. Ghi lệnh, checkout, ngày, mã thoát và log. So SHA Python với manifest trước khi dùng fixture.

**Đầu ra:** bảng phạm vi gồm combat kit, AI tank, AI map, room/UI, DB và live QA. Ghi rõ test nào chưa chạy hoặc bị chặn. Mốc2489 trong chat chỉ là baseline do chủ dự án cung cấp, không chứng minh các thay đổi sau đó PASS.

**Xong khi:** build và bộ kiểm liên quan chạy được; mọi FAIL có nguyên nhân/được sửa trước khi mở rộng. Không yêu cầu sửa hết mọi tính năng chưa port để chốt baseline.

## 4. Việc1 — kiểm bot22map và vòng đời hiện có

Code cần đọc tại `D:/source game/BangBang-CSharp/src/BangBang.Domain`:

- `SourcePvpBotRuntime.cs`, `SourcePvpBotStrategy.cs`: orchestration, quan sát, tick, mục tiêu.
- `SourcePvpBotWalker.cs`, `SourcePvpBotFiringPosition.cs`, `SourcePvpBotObstacleProbe.cs`, `SourcePvpBotPortalRouting.cs`: tìm đường, góc bắn, vật cản và portal.
- `SourcePvpBotMapScope.cs`, `SourcePvpBotCaptureObjective.cs`, `SourcePvpBotMapObjectives.cs`, `SourcePvpBotBaseObjective.cs`, `SourcePvpBotEscortObjective.cs`, `SourcePvpBotSurvivalObjective.cs`, `SourcePvpBotQuicksandHazard.cs`: điều kiện map/objective.
- `SourcePvpBotRepairPlanner.cs`, `SourcePvpBotSurvivalPolicy.cs`, `SourcePvpBotSkillContext.cs`, `SourcePvpBotKitBridge.cs`: tự sửa, sống sót, đọc trạng thái và thực thi skill.

Ở Application đọc `NativeBattleSession.cs`, `NativeBattleParticipants.cs`, `NativeRooms.cs`, `MatchRoom.cs`. Python tham chiếu là `bot_ai.py`, các `bot_aiXX.py`, `bot_obstacles.py`, `bot_engagement.py`, `bot_execution.py` cùng module map trong tổng quan.

### Ma trận map cần chạy

| Nhóm | Map ID | Ca cần chú ý | Checks đã có trong `tests/BangBang.Checks` |
| --- | --- | --- | --- |
| PK | 4,17,19 | Chọn địch, né/đuổi, bắn bị chắn, hồi máu | `BotPkMapChecks.cs`, `BotRoboMovementChecks.cs`, `BotRoboStrategyChecks.cs` |
| Cứ điểm | 7,37; 9,10,170 | Đến cờ đúng mục tiêu, giữ cờ, chuyển mục tiêu, không đứng lắc | `BotCaptureChecks.cs`, `BotMultiCaptureChecks.cs` |
| Clear Path/portal | 34,35 | Không kẹt góc, dịch chuyển không dùng path/observation cũ | `BotPortalClearPathChecks.cs` |
| Maya/Vật Tổ | 1,18 | Mục tiêu/NPC đúng pha, không đánh mục tiêu đã mất | `BotMayaTotemChecks.cs` |
| Bò/Năng Lượng | 20,21,36 | Đổi mục tiêu theo map, đường đi và tương tác mục tiêu | `BotCowEnergyChecks.cs` |
| Phá nhà | 12,14,50,169 | Mục tiêu sống/chết, ưu tiên nhà/NPC theo luật nguồn | `BotBaseModeChecks.cs` |
| Sinh tồn | 30,40 | Không cast lúc freeze; round2/3 dùng actor/map mới | `BotEscortSurvivalChecks.cs`, `MapSurvivalChecks.cs` |
| Hộ tống | 70 | Đủ xe/mục tiêu hai phe, vị trí và diễn tiến trận | `BotEscortSurvivalChecks.cs` |
| Hazard riêng | 170 | Né/đổi đường trước hazard, quan sát không gian đúng | `BotQuicksandChecks.cs` |

Đây là bản đồ nơi tìm test, không phải báo cáo tất cả ca trong bảng đã PASS hôm nay. Kiểm cả `NativeBotSessionChecks.cs`, `BotRuntimeChecks.cs`, `BotKitBridgeChecks.cs`, `BotSurvivalChecks.cs` cho đường nối chung.

### Ca xuyên suốt bắt buộc

Intro/freeze không cast và không tiêu stock; hết intro mới hành động. Mục tiêu chết/ẩn/khác đời phải bỏ đúng. Hồi sinh xóa ý định cũ; portal và reset round không tái dùng path sai. Bot không làm loading đợi một socket không tồn tại. Người thật disconnect/reconnect không tạo thêm bot. Kết quả → về sảnh → trận mới không cần thoát game.

**Xong khi:** logic checks + native flow trên dữ liệu thử PASS, kiểm trực tiếp các nhóm hành vi rủi ro khi được phép mở game, lỗi quan sát được đã có regression. Nghiệm thu đủ22map cần ma trận từng map; kiểm một map đại diện không tự chứng nhận cả nhóm.

## 5. Việc2 — thêm AI tank còn lại, không viết lại combat kit

Đọc `D:/source game/BangBang-CSharp/src/BangBang.Domain/SourcePvpBotTankRegistry.cs` làm điểm mở rộng. Nó đăng ký hai policy trả về lựa chọn/ý định; `SourcePvpBotKitBridge` đưa ý định vào kit thật. 91kit đã có chỗ thực thi damage/buff/cooldown, nên tránh nhân bản một bộ combat riêng cho bot.

**Cách chia đợt:** chọn một nhóm hành vi có trong `bot_ai01.py`…`bot_ai20.py`, đối chiếu các tank ID cụ thể và dependency của nhóm rồi mới chọn phạm vi. Chưa chốt thứ tự91tank bằng tên hoặc số; nhiều file AI dùng helper chung. Ưu tiên nhóm ít dependency; nhánh cần bot rotation/guild/elite chưa port phải giữ chặn hoặc tách việc riêng.

**Mỗi đợt cần làm:**

1. Trích điều kiện nguồn: tầm đánh, tự buff, hồi phục, truy đuổi/rút lui, nhánh chiêu/recast, phản ứng và dữ liệu được nhìn thấy.
2. Viết policy qua interface hiện có; chỉ thêm helper dùng chung khi thực sự có cùng contract. Không tạo một bản runtime/timer/bộ pathfinding mới cho mỗi tank.
3. Thêm golden từ nguồn đúng SHA, thêm ca biên có ý nghĩa. Kiểm ý định được chọn và cast thực tế qua bridge, không chỉ khả năng khởi tạo class.
4. Đăng ký tank sau khi ca kiểm đạt; nối allowlist/API/UI tương ứng. Không bật toàn catalog trước rồi dùng generic policy cho mọi tank.
5. Kiểm một vòng chọn tank → tải → đấu → chết/hồi sinh → kết quả → trận kế tiếp, kèm tương tác với tank khác nếu có phản đạn/kéo/biến hình.

**Ca biên:** không có mục tiêu; trong/hết tầm; địch khuất/tàng hình; HP/MP thấp; đang thi triển; cooldown/charge; interrupt; chết; hồi sinh; support khi không có địch; cast thất bại không tiêu stock.

**Xong khi:** có bảng ID → Python function/class → policy C# → fixture/check → giới hạn; backend và UI chỉ cho chọn phạm vi đó. Không gọi tank hoàn thiện nếu chỉ có policy đánh thường nhưng nhánh skill nguồn bị bỏ qua.

## 6. Việc3 — cấu hình bot, số người và độ khó

Source hiện đã có thiết lập bot qua `src/BangBang.Domain/BotSetup.cs`, API `/api/bots/get`/`save`, preflight và giao diện opt-in. Trước khi sửa hãy đọc toàn đường đó; không làm một cấu hình tách rời chỉ lưu trên frontend.

Tổ hợp mới như2vs2/3vs3 có bot cần quyết định số người thật/bot, camp, slot, quyền chủ phòng, thời điểm khóa setup, disconnected slot, và participant nào phải báo tải. Sau đó sửa cùng lúc validation phòng, snapshot build, tạo bot, target/team policy, UI và kiểm vòng đời. Không mở bằng cách xóa điều kiện `seats.Length == 2` đơn lẻ.

Độ khó đang giới hạn `legacy` trong native preflight. Nếu muốn thêm dễ/vừa/khó, BA/chủ dự án cần chốt khác biệt: reaction, độ chính xác, lựa chọn mục tiêu hay chỉ số. Không tự tăng damage/cho nhìn xuyên sương để gắn nhãn khó. Thay đổi này là tính năng mới, tách khỏi yêu cầu giữ parity nguồn.

**Xong khi:** ma trận tổ hợp cho phép/bị từ chối được test; bot không có account/socket giả, không mượn trang bị người thật, setup được server xác nhận và UI không cho gửi tổ hợp ngoài phạm vi.

## 7. Việc4 — tối ưu sau khi đo

Đo riêng server simulation, tìm đường/AI, serialize/fanout, pending bytes của socket, thời gian client tải/render. Dùng cảnh nhiều actor/projectile/objective và nhiều phòng; lưu số liệu trước/sau trên cùng kịch bản. Máy cùng host chưa đại diện Internet.

Điểm cần xem: khóa chung `NativeRooms`, tick20ms, số lần pathfinding khi mục tiêu không đổi, tái sử dụng geometry bất biến, giới hạn queue và xử lý client chậm. Queue hiện có128batch và ngân sách2MiB; không tăng vô hạn hoặc bỏ frame trạng thái chiến đấu để làm đẹp số đo. Gửi có gom frame sẵn theo thứ tự; không thêm khoảng chờ tùy tiện gây delay input.

**Xong khi:** có số đo tái lập, không tăng delay/đổi thứ tự hoặc kết quả combat, test lifecycle/recipient/cooldown còn PASS. Nếu chưa đo được thì ghi là giả thuyết, chưa gọi tối ưu thành công.

## 8. Việc5 — các gói riêng để hoàn thiện bản port

| Gói | Cách bắt đầu | Điều kiện nghiệm thu |
| --- | --- | --- |
| Skin và level1–6 | Đối chiếu template/cosmetic và nhánh hành vi từng kit, tách skin chỉ art với skin đổi logic | Không dùng một test lv6 để chứng nhận mọi level/skin; mỗi khác biệt có ca đối chiếu |
| Tài khoản/ngoài trận còn lại | Lập inventory command Python → endpoint/use case C# → storage/receipt | Quyền owner, atomic currency/items/progression, retry không double-charge; không reset dữ liệu thật |
| Guild/mail | Đọc `guilds.py`, `guild_protocol.py`, `offline_mail.py`, `mail_rewards.py`; phối hợp BA chốt phạm vi | Quà chỉ nhận một lần, quyền người dùng đúng, transaction/replay đầy đủ |
| PvE/boss | Có49layout PvE,1boss và44hard alias trong inventory; ưu tiên PvP hiện tại nên chưa mở | Port controller/NPC/reward/persistence trước khi enable; geometry không phải gameplay |
| Lưu/khôi phục trận | Đọc Python `multiplayer_battle.py`/`battle_persistence.py`, thiết kế schema/version/clock riêng cho C# | Restart khôi phục actor/event/RNG/owner đúng, không phát damage/reward hai lần |
| Nghiệm thu hình ảnh | So màn chọn/chờ/trận với client nguồn và checklist từng art/phase | Dùng UI gốc, đúng pivot/clock/anchor; có asset không đồng nghĩa đúng trigger |
| Deployment | Làm sau, phối hợp SA/DevOps và đọc `SA-DEVOPS-HANDOFF.md` | Tách secrets/DB/assets, HTTPS/WSS, backup/quota và test Internet; không tự tạo cloud lúc này |

Đây là backlog định hướng, chưa phải cho phép triển khai đồng loạt. Nếu cần sửa thiếu art hãy đưa ticket đúng cho Design; BA xác định nghiệp vụ, Code nối và kiểm logic. Không bắt Design quyết định công thức sát thương/điều kiện nguồn chưa rõ.

## 9. Quy chuẩn làm và bàn giao từng đợt

- Đọc source hiện tại, không dán bản patch cũ theo số dòng.
- Theo [COPY-PASTE-CODE-RULES.md](COPY-PASTE-CODE-RULES.md): thư mục và tên file riêng; đủ hai đoạn mốc trước/sau; code sạch; giải thích logic ngay dưới từng khối code; thêm file phải giao cả chỗ nối.
- PASS thì tiếp tục việc đã thống nhất; FAIL thì sửa cùng chủ dự án trước. Không hỏi lại để tiếp tục một bước đã được giao, cũng không tự mở rộng sang deploy/ZIP/push.
- Giao rõ: đã thay gì, nguồn tham chiếu, cách kiểm, kết quả thật, giới hạn còn lại. Không gộp code presence, test contract, browser pixel và Internet thành một nhãn “xong”.
- Khi được yêu cầu commit: `<type>: <mô tả ngắn>`, ví dụ `fix: reset bot navigation after round restart`. Không commit DB, cookie keys, secret, config quản trị hoặc tài liệu chứa thông tin đăng nhập.

**Điểm bắt đầu đề xuất cho người nhận:** làm Việc0, tiếp Việc1 để chốt nền22map, rồi nhận một nhóm AI tank cụ thể ở Việc2. Không quay lại làm giao diện mới hoặc triển khai lại capture/portal đã có.
