# Bang Bang Rebirth — tổng quan kỹ thuật để tiếp nhận dự án

Cập nhật theo source local ngày **25/11/2026**. Mục tiêu của tài liệu là giúp người mới tìm đúng nơi để làm tiếp, không phải mô tả từng dòng code. Đọc [công việc tiếp theo](NEXT-STEPS.md) sau tài liệu này và tuân thủ [quy chuẩn giao code](COPY-PASTE-CODE-RULES.md).

## 1. Dự án đang làm gì?

Chuyển backend của bản BangBang Offline từ Python sang **C#/.NET 10, ASP.NET Core**, giữ giao diện JavaScript và tài nguyên gốc đã nhập vào source C#. Tên sản phẩm là **Bang Bang Rebirth**.

Đối tượng đối chiếu là **bản Python local này**, không phải mã nguồn máy chủ thương mại. Có chỗ chính Python ghi công thức là `balance_v1_provisional`; vì vậy đối chiếu giống Python chưa chứng minh giống 100% máy chủ Bang Bang nguyên bản. Chỗ chưa có chứng cứ phải ghi rõ, không tự bịa hành vi.

| Thành phần | Đường dẫn tuyệt đối | Vai trò |
| --- | --- | --- |
| Bản đang phát triển | `D:/source game/BangBang-CSharp` | Backend C#, client đã nhập, tests, công cụ |
| Python tham chiếu | `D:/source game/BangBang_Offline/server` | Đọc logic, tạo fixture đối chiếu; giữ nguyên |
| Client đã copy | `D:/source game/BangBang-CSharp/client/www` | JavaScript, art và tài nguyên gốc |
| Lớp nối client với C# | `D:/source game/BangBang-CSharp/src/BangBang.Server/wwwroot/html5` | Đăng nhập, kết nối, UI và vòng đời C# |
| Dữ liệu tĩnh đã nhập | `D:/source game/BangBang-CSharp/content` | Template, catalog, bản đồ, tài nguyên public |
| Dữ liệu riêng | `D:/source game/BangBang-CSharp/data` | DB/config riêng, cookie keys, backup; không gửi công khai |
| Tài liệu | `D:/source game/BangBang-CSharp/docs` | Tổng quan, kế hoạch và bằng chứng lịch sử |

Backend C# **không chạy Python phía sau** và không gọi server Python để tính trận. Python cần cho việc đối chiếu, không phải dependency runtime. Clone Git chưa chắc có toàn bộ asset bị loại khỏi Git; cần nhận thêm bộ `client/www` và `content` đúng phiên bản.

## 2. Hiện có gì và chưa nên kết luận điều gì?

| Mảng | Những gì xác nhận được từ source | Giới hạn cần giữ |
| --- | --- | --- |
| Tank chiến đấu | `SourceKitRegistry` đăng ký 91 kit, tổng 268 ô chủ động | Không suy ra mọi level, skin riêng, NPC hoặc bot đều hoàn thiện |
| Map PvP | `SourcePkRules` có 22 map; native session còn có map101 dùng kiểm backend | Map101 thiếu art trận trong client gốc, phải giữ guard tải tài nguyên |
| Bot theo tank | `SourcePvpBotTankRegistry` đăng ký Zoro và Ichigo | Có 91 kit chiến đấu không có nghĩa có 91 chính sách AI |
| Bot theo map | `SourcePvpBotMapScope.Supports` hiện mở 22 map PvP; có các lớp objective/hazard tương ứng | Có code và tests chưa thay thế việc chạy nghiệm thu trên checkout hiện tại |
| Tổ hợp bot | Native preflight cho 1 người đấu 1 bot, khác phe, bot cấp6/cường hóa0, policy `legacy` | Chưa mở 2vs2/3vs3 có bot; người thật dùng kit được registry hỗ trợ, không chỉ Zoro/Ichigo |
| Tài khoản/kinh tế | Auth, profile, ví, kho, shop, biên nhận, nâng cấp và nhiều thao tác đã có adapter | Không coi toàn bộ hệ thống ngoài trận Python đã chuyển xong |
| Storage | Có SQLite và PostgreSQL; máy hiện tại đã cutover PostgreSQL theo biên bản cũ | Không đổi lại SQLite cũ sau khi PostgreSQL có dữ liệu mới |
| Giao diện | Có shell JavaScript gốc; override C# có chọn tank và chờ tải dùng UI nguồn | DOM test không chứng minh mọi ảnh/animation đều đúng |
| Vòng đời | Đã có reconnect trong tiến trình, kết quả và về sảnh | Chưa có checkpoint trận C# để phục hồi khi server tắt |
| Chưa hoàn tất | PvE/boss, nhiều AI tank, skin/level ngoài phạm vi đã kiểm, Guild/mail và nhánh tài khoản còn lại | Không lấy số file/asset/skill catalog để tính phần trăm hoàn thiện |

**Phạm vi kiểm tài liệu:** đã lập chỉ mục AST 237 module Python (56.201 dòng), so SHA với inventory cũ: 237 file khớp. Chỉ mục C# có 191 file `src`, 59 file C# trong bộ checks và 8 file override JS/CSS. Đây là số lượng phục vụ tra cứu, không phải tỷ lệ port hay xác nhận đọc thủ công mọi nhánh skill. Các luồng trọng yếu được đọc trực tiếp để viết tổng quan này.

Log mới nhất chủ dự án cung cấp trong chat là **ALL 2489 CHECKS PASSED** cùng bộ pre-match UI. Đợt viết tài liệu không chạy lại toàn bộ game/tests và không nâng mốc PASS. Source trên đĩa có thay đổi mới hơn một số tài liệu cũ, nên phải tạo baseline mới trước khi code tiếp.

## 3. Kiến trúc Python cần hiểu trước khi chuyển tiếp

Python dùng HTTP để phục vụ web/đăng nhập và native TCP để xử lý game. Cầu WebSocket đưa dữ liệu client trình duyệt sang TCP local; nó không phải một bản simulation riêng.

| Nhóm file trong thư mục Python tham chiếu | Chức năng và điều cần đọc |
| --- | --- |
| `app.py`, `auth_store.py` | HTTP, phiên đăng nhập, khởi động dịch vụ phụ |
| `html5_bridge.py`, `sixcube_server.py` | WebSocket → native TCP, framing và dispatch lệnh tài khoản/phòng |
| `multiplayer_rooms.py`, `multiplayer_gate.py` | RoomHub, thành viên, revision, chọn tank, nối socket vào trận |
| `multiplayer_battle.py` | Worker trận authoritative, mailbox, tải trận, ngắt kết nối, checkpoint |
| `battle_runtime.py` | BattleArena, TankActions, clock/RNG, lịch sự kiện và factory tank |
| `zoro_actions.py`, `ichigo_actions.py`, các `*_actions.py` | Hành vi thật của từng tank: skill, trạng thái, callback, ngắt chiêu |
| `combat_math.py`, `combat_geometry.py` và các module điều kiện sát thương | Công thức, làm tròn, hình học và điều kiện nhận đòn |
| `battle_entry.py`, `battle_participants.py` | Snapshot đầu trận, payload, phân biệt người xem/chủ sở hữu/NPC |
| `pk_rules.py`, `occupy_rules.py`, `base_mode.py`, `death_mode.py`, `escort_mode.py` | Luật thắng/thua, cứ điểm, phá nhà, sinh tồn và hộ tống |
| `map_portals.py`, `quicksand_map.py`, `cow_objectives.py`, `totem_objectives.py` | Cơ chế riêng của map, portal, hazard và mục tiêu |
| `bot_ai.py`, `bot_ai01.py` đến `bot_ai20.py` | Hạ tầng AI và nhóm hành vi theo tank; 20 file không phải 20 độ khó |
| `bot_engagement.py`, `bot_execution.py`, `bot_obstacles.py`, `bot_teamwork.py` | Chọn mục tiêu, thực thi ý định, vật cản và phối hợp |
| `storage.py`, `battle_persistence.py` | Lưu hồ sơ/trận; cấu trúc snapshot Python không tự dùng được trong C# |

Khi chuyển một tính năng, đi từ nơi nhận lệnh đến nơi đổi trạng thái, lập lịch, gửi phản hồi và dọn trạng thái. Chỉ đọc hàm có tên skill thường bỏ sót passive, nhánh hồi sinh, điều kiện map hoặc callback.

## 4. Kiến trúc C# và chỗ đặt code

Đường dẫn bên dưới đều tính từ `D:/source game/BangBang-CSharp`.

| Lớp | Thư mục | Trách nhiệm |
| --- | --- | --- |
| Domain | `src/BangBang.Domain` | Simulation, actor, kit, damage, timeline, map/controller, AI; không DB/HTTP/DI/đồng hồ hệ thống |
| Application | `src/BangBang.Application` | Use case, phòng/phiên, participants, đóng băng build, fact → packet, interface repository |
| Contracts | `src/BangBang.Contracts` | DTO, Sixcube framing và field codec |
| Infrastructure | `src/BangBang.Infrastructure` | Đọc content, nguồn map, tài khoản, SQLite/PostgreSQL và transaction |
| Server | `src/BangBang.Server` | ASP.NET hosting/API/auth, WebSocket, worker, static client |
| Migration tooling | `tools/BangBang.Migration` | Nhập dữ liệu tĩnh/client, audit; không chạy trong vòng tick trận |

Luồng chính:

```text
JavaScript gốc + override C#
  → HTTP auth/profile/command hoặc binary GATE WebSocket
  → NativeRooms → MatchRoom → NativeBattleSession
  → SourceBattleArena → actor/kit/controller/AI
  → SourceBattleFact → NativeCombatWire → hàng đợi từng người
  → JavaScript reducer/renderer gốc

Thao tác hồ sơ: API → use case → TransactionalPlayerProfiles → PostgreSQL/SQLite
```

Hai đường sau khác nhau: `/html5/` là game mặc định dùng binary GATE; `/dev-lab/` cùng đường JSON thử nghiệm là lab cũ. Không sửa lab rồi coi đó là sửa trận native.

### Các file trọng tâm cần đọc

1. `src/BangBang.Server/Program.cs`: provider storage, DI, route, cookie và static files.
2. `src/BangBang.Application/NativeRooms.cs`, `src/BangBang.Domain/MatchRoom.cs`: quyền phòng, phase, membership, chọn/chốt tank và dispatch.
3. `src/BangBang.Application/NativeBattleSession.cs`, `NativeBattleParticipants.cs`: preflight, tải/vào trận, định danh người gửi, vòng đời bot.
4. `src/BangBang.Domain/SourceBattleArena.cs`, `SourceActorState.cs`, `SourceTimeline.cs`, `SourceBattleFacts.cs`: simulation và contract mở rộng kit.
5. `src/BangBang.Domain/SourceKitRegistry.cs`: danh sách kit được thực thi; đọc `ZoroSourceKit.cs`, `IchigoSourceKit.cs` làm ví dụ.
6. `src/BangBang.Domain/SourceMatchController.cs`, `SourceBattleMap.cs` và `SourceMap*.cs`: luật/map động.
7. `src/BangBang.Domain/SourcePvpBotRuntime.cs`, `SourcePvpBotStrategy.cs`, `SourcePvpBotTankRegistry.cs`: cách AI nối vào trận hiện tại.
8. `src/BangBang.Infrastructure/TransactionalPlayerProfiles.cs`, `PostgresPlayerProfiles.cs`: quy tắc transaction/idempotency và khóa provider.

### Các ranh giới không được phá

- `NativeBattleWorker` cấp thời gian bên ngoài; Domain nhận `now` tường minh. AI không tự tạo timer hoặc gọi `Advance` lồng nhau. Sự kiện cùng thời điểm cần giữ thứ tự ổn định.
- `ActorLife`/generation phân biệt cùng actor qua các lần hồi sinh. Callback từ đời cũ không được gây đòn hoặc hiệu ứng lên đời mới. ID object không tái sử dụng tùy tiện.
- Tính skill phải đi qua kit/damage pipeline thật. Bot chỉ đưa ý định qua bridge; không tự trừ máu, bỏ CD, bỏ điều kiện hoặc tiêu stock trước khi biết cast hợp lệ.
- `SourceDecimal` mô phỏng độ chính xác/làm tròn cần thiết. Không thay toàn bộ bằng `double` hay `.NET decimal`; kiểm riêng nhánh công thức và điểm làm tròn nguồn.
- Freeze build trước trận; tick không đọc DB hồ sơ. Bot không mượn kho/tinh thể của người thật và không có tài khoản/socket giả.
- `NativeRooms` hiện dùng khóa chung; đó là giới hạn cần đo khi tăng tải, không phải bảo đảm phục vụ được một số lượng người chơi chỉ vì có giới hạn kết nối trong code.

## 5. Các luồng cần giữ hoạt động

**Vào trận:** đăng nhập bằng cookie → mở GATE → tạo/vào phòng → chủ phòng bắt đầu → chọn tank → chốt → server freeze participants/build → client chuẩn bị asset → báo tiến độ riêng từng người → xác nhận vào → tạo/khôi phục world. Không tự đánh dấu bạn chơi đã tải xong, không gửi ACK khi asset lỗi.

**Điều khiển:** C501 di chuyển, C503 cast, C510 hướng phản đạn, C514 ngắm. `NativeBattleSession.Input` ràng buộc account đã xác thực với actor, kiểm scene rồi mới gọi Domain. Server quyết định sát thương/CD; client không tự xác nhận kết quả chiến đấu.

**Kết thúc:** controller quyết định kết quả → fact/packet gửi client → C613 về sảnh chỉ khi có kết quả chính thức → dọn membership/session đúng đời → tạo trận kế tiếp không cần reload. C509 là đường rời scene. Không biến nút về sảnh thành lệnh chỉnh hồ sơ.

**Reconnect:** trong cùng tiến trình có giữ trận và cơ chế kết nối lại; snapshot là phục dựng để xem tiếp, không cast lại skill. Khi server tắt, profile vẫn lưu trong DB nhưng trận C# chưa có khả năng khôi phục từ checkpoint như Python.

**Sinh tồn:** sau reset round, map/actor thay đổi; runtime bot phải gắn lại đúng map/actor mới. Code hiện có `_botMap` để nhận biết việc này; khi sửa AI cần kiểm round2/3, không chỉ round đầu.

**Profile/shop:** operation identity + fingerprint + revision → khóa owner → kiểm receipt → áp dụng cùng transaction → lưu trạng thái và biên nhận → commit rồi phản hồi. Gửi lại cùng thao tác không được mua hai lần hoặc quay lại RNG. PostgreSQL khóa dòng owner và khóa tên riêng; không retry tự động callback có random/side effect.

## 6. Client, art và giao thức tra ở đâu?

Trong `src/BangBang.Server/wwwroot/html5`: `app.js` điều phối phiên; `csharp_connection.js` nối C#; `csharp_ui.js`/`csharp_pre_match*.js` xử lý UI; `csharp_native_match.js` nối màn chọn/chờ tải nguồn; `csharp_portraits.js` xử lý portrait. Tệp vendor trong `client/www` giữ nguyên byte đã pin; override nằm ở Server.

Map geometry tham chiếu ở `client/reference/battle-maps-source.json`; inventory chế độ ở `content/maps/source-map-catalog.json`. Có geometry/thumbnail không đủ mở trận: cần controller, dependency manifest và art. Catalog chứa cả mục chưa được runtime mở.

Frame native: length u16 LE, message ID u16 LE, flags u32, payload; handshake `00 00`. Tra `SixcubeCodec.cs`, `NativeFields.cs`, `NativeRoomWire.cs`, `NativeCombatWire.cs` và bộ JS native test. Không thay bằng JSON chỉ để dễ implement. AUTH/CHAT/TCP gốc chưa tương thích đầy đủ; C# đang dùng cookie + binary GATE.

Khi thiếu hình/animation: ghi đúng asset ID, phase phát, owner/anchor, pivot, clock, loop và sự kiện nguồn. Không lấy asset trùng tên để bind hoặc dùng hình ảnh làm bằng chứng cơ chế damage.

## 7. Tiếp nhận và chạy an toàn

Đọc `AGENTS.md`, `CHECKPOINT.md`, tài liệu này và `NEXT-STEPS.md`; xem diff/nhánh hiện tại trước. Chat gần nhất dùng `feat/pvp-bots`; không coi đó là xác nhận HEAD/remote hiện giờ. Kiểm bằng Git local và không tự checkout hoặc ghi đè thay đổi của người khác.

SDK pin ở `global.json` là .NET 10.0.402, `rollForward=latestPatch`; restore theo lockfile/NuGet.Config. Có Node để chạy test client; Python dùng khi cần tạo fixture từ nguồn. Không đổi runtime chỉ vì máy mới thiếu SDK.

Tại thư mục C#:

```powershell
Set-Location -LiteralPath 'D:\source game\BangBang-CSharp'
dotnet restore .\BangBang.sln --locked-mode
.\tools\Check.ps1
node --experimental-vm-modules .\tests\pre-match-ui.test.mjs
node --experimental-vm-modules .\tests\native-match-ui.test.mjs
```

Các lệnh kiểm logic/UI contract, chưa chứng minh pixel hay Internet. Xem script trước khi chạy trên máy khác; lưu cả log/lệnh/checkout. `ExperimentalWarning` của VM Modules không phải một kết quả FAIL nếu các assertion đều PASS.

Khi cần kiểm HTTP/WebSocket đầy đủ, dùng `tools/Smoke.ps1` với data thử do script tạo. `tools/Test-Postgres.ps1` dùng cấu hình PostgreSQL local riêng và tạo DB thử; đọc `POSTGRESQL.md` trước. Không cấp tài khoản thử trong DB cá nhân chỉ để chạy smoke.

Chạy giao diện bằng `Start-Dev.ps1`, mở `http://127.0.0.1:5091/html5/`. Hỏi chủ dự án trước khi mở cửa sổ mới. Không lấy đăng nhập thành công làm bằng chứng toàn trận đã chạy.

## 8. Tài liệu sâu và thứ tự tin cậy

`NEXT-STEPS.md` là kế hoạch hiện tại. `MIGRATION.md`, `MAPS.md`, `POSTGRESQL.md`, `SESSION-LIFECYCLE.md`, `LIVE-DUEL-QA.md`, `PRE-MATCH-UI.md` lưu chi tiết theo từng mốc, không tự biến thành nghiệm thu cho HEAD mới.

`python-port-inventory.json` là chỉ mục nguồn. `port-progress.json` ghi audit lịch sử 23/11 và nhiều dòng đã cũ (ví dụ storage/AI); không tự suy ra module đã complete. `BOT-REFERENCE-MANIFEST.json` hỗ trợ tìm nguồn nhưng phải so SHA trước khi tạo golden. `NEW-CODER-HANDOFF.md`/`BOT-CODER-PROMPT.txt` đã được thay, không dùng làm backlog hiện tại.

Ưu tiên: yêu cầu mới nhất của chủ dự án → quy tắc repo áp dụng → hành vi code hiện tại được kiểm → source Python đúng phiên bản → bằng chứng test/biên bản có phạm vi → tài liệu lịch sử. Nếu mâu thuẫn, ghi lại và xác minh; không âm thầm đổi luật.

Lưu ý đã thấy: comment đầu `SourcePvpBotMapScope.cs` còn nói map170 đóng, trong khi `Supports` mở170 và có `SourcePvpBotQuicksandHazard.cs`/checks. Dùng điều kiện thực thi để hiểu phạm vi code, sau đó chạy kiểm trước khi công bố nghiệm thu.
