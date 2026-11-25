# Kiến trúc C# — hiện tại M3

Mốc mới: `SourceKitRegistry` là danh sách executor rõ ràng cho91tank/268ô skill chủ động; lookup catalog không tự bật kit chưa chuyển. `SourceBattleKit` giữ logic riêng, các hook vỡ khiên/nhận và gây sát thương/di chuyển và đường đạn riêng được domain gọi theo thứ tự đã đối chiếu. `ObjectAddedFact.AlliesOnly` lọc bẫy Pea ngay ở serializer, gồm snapshot nối lại. Source golden fixtures chạy Python chỉ khi tạo dữ liệu test; runtime C# không gọi Python. Map101 chưa có art trận trong renderer M6, nên hiện không có nghiệm thu chơi trực tiếp trên trình duyệt.

Đợt cuối12tank bổ sung bộ xử lý chiêu riêng và `SourceBorrowSession` cho Kakashi. Chiêu sao chép dùng state/cooldown/stock riêng; HP, MP và quyền sở hữu vẫn thuộc Kakashi. Các sự kiện, đường đạn và NPC giữ generation/phiên sao chép để không cộng nội tại độc lập của tank cho mượn. Chỉ ba nhóm memory theo nguồn được giữ qua lần sao chép; dữ liệu đời cũ được dọn sau khi hiệu ứng kết thúc. Đã đối chiếu 90 chiêu E ở cả hai cấu hình trang bị. Full Smoke `.run/smoke-cd3285916f8241b9a3de22a8b72aa79e` kiểm1370C#/89vòng native; không chứng nhận hình trận hoặc mọi skin.

Đợt49 thêm10executor riêng và giữ domain độc lập với socket/DB. MP, kho lượt dùng, token ngắt chiêu và đời mục tiêu do kit quản lý; Joker clone là NPC với chỉ số chụp lúc gọi, không phải người chơi mới. Các vòng lặp literal trong nguồn (ví dụ Medusa gaze) giữ đúng chính sách đánh mục tiêu ẩn; không đồng nhất với bộ lọc melee. `combat_stat` trong Python nằm ngoài decorator60chữ số: C# làm tròn28chữ số/half-even ở từng bước chỉ số và khoản mượn Groot, còn công thức damage trong `combat_math` vẫn60chữ số/half-up. Test chỉ dùng lại bảng/index bất biến; arena, actor, đồng hồ và RNG luôn tạo riêng từng fixture.

Phạm vi hiện tại: giữ nguyên giao diện JavaScript gốc, tài khoản/kinh tế C# và phòng native qua WebSocket; 22 map PvP (1/4/7/9/10/12/14/17/18/19/20/21/30/34/35/36/37/40/50/70/169/170) mở cho 2–10 người thật, map101 vẫn là bài thử backend hai người. AI chưa mở. Các mục M1/M1.1 bên dưới ghi kiến trúc lab và giai đoạn trước. Trận native dùng `SourceBattleArena` riêng, không dùng hitscan của `TrainingMatch`.

`NativeRooms` hiện tuần tự hóa điều khiển bằng một khóa chung, worker20ms xử lý lịch sự kiện theo thời gian tường minh; mỗi peer có hàng đợi ra128batch với giới hạn2MiBdữ liệu đang chờ. Entry và tick được xuất nguyên batch để map nhiều NPC không bị đứt giữa snapshot; socket vẫn gửi từng frame native theo đúng thứ tự. Chưa có benchmark nhiều phòng. DB chỉ đọc lúc chốt build và xử lý use case ngoài trận; domain không truy cập SQLite hoặc socket. Nguồn cấu hình và hình học73map được nạp bất biến; controller runtime chỉ mở 22 map PvP đã kiểm cùng map101 thử backend. Không suy ra mọi map đã chơi được từ số metadata.

Việc chuyển PostgreSQL về sau nằm ở Infrastructure/repository, schema và công cụ chuyển dữ liệu. Cần bảo toàn revision, transaction, operation receipt, unique key và account identity; không chỉ đổi connection string. Domain và JavaScript không phụ thuộc SQLite. Hiện vẫn dùng SQLite, không cài PostgreSQL hay thuê dịch vụ.

`SourceMatchController` tách luật trận khỏi kit và transport. `SourceMapObjects` quản lý scenery/trụ/đạn/nổ; `SourceMapObjectives` giữ state vật tổ, bò và xe mỏ theo từng instance. Lookup actor dùng dictionary O(1), cùng một helper cập nhật các đường thêm/xóa actor. Damage gốc của vật thể và người nhận công hạ gục là hai giá trị riêng, tránh mượn xuyên giáp/hút máu của người phá vật thể. Quyền chọn mục tiêu và lịch đạn giữ generation để callback cũ không đánh nhầm đời tank mới. Serializer tạo NPC trước buff lúc nối lại, không kích hoạt lại skill/mục tiêu.

Nghiệm thu mới: Full Smoke1695C#/89vòng tank/10vòng map PASS trong `.run/smoke-cfa7f744ba9949359f926e3999a76a4a`, cộng15source goldens7031trạng thái. Chưa kiểm pixel, AI hoặc tải nhiều phòng/Internet; không hứa không lag dựa trên kiểm logic.

Một solution, một tiến trình ASP.NET Core. Chưa tách microservice: giao dịch tài khoản và vòng lặp trận có nhu cầu khác nhau nhưng chưa cần gánh chi phí vận hành nhiều dịch vụ.

```text
BangBang.Server          HTTP/auth cookie/WebSocket/static preview/hosted workers
        ↓
BangBang.Application     use cases, room lifecycle, bounded input/snapshot channels
        ↓
BangBang.Domain          pure simulation, source stats, math, no DB/socket/clock

BangBang.Infrastructure  SQLite account repository, PBKDF2, immutable file catalog
BangBang.Contracts       wire DTO + native Sixcube frame codec (not full protocol)
tools/BangBang.Migration static-only read-only importer
tests/BangBang.Checks    executable regression + real HTTP/WebSocket checks
```

Infrastructure implements Application ports; Domain never calls transport or SQLite. Dependencies point inward. The Server is the composition root. No Python subprocess, HTTP proxy or runtime fallback exists.

Vật thể scene mặc định vẫn giữ payload cũ. Quả cầu Chu Du là vật thể nguồn riêng dùng ID loại5, HP10 và các instance buff cố định; không đưa vào danh sách tank có thể nhắm. Snapshot chỉ gửi lại trạng thái, không chạy lại chiêu. `BurningCount` mặc định0, riêng Fire God đếm dấu còn hiệu lực theo chủ/người nhận và phiên sống để cấp đúng hệ số sát thương/phòng thủ. Skill scheduling vẫn dựa đồng hồ truyền vào, không tạo timer/task riêng cho từng DOT.

Đợt hỗ trợ mới bổ sung `SourceActorInfo.Summon` để phân biệt NPC triệu hồi với tài khoản người chơi. Trụ Hồ Lô dùng chỉ số đã chốt lúc triệu hồi, đứng cố định và có lịch tấn công/hết hạn riêng. Nó được gửi dưới dạng native scene object, không gửi nhầm thành tank người chơi; snapshot giữ cùng ID. Sau khi chết, chỉ giữ bản ghi khi lịch đạn/hiệu ứng còn tham chiếu, rồi thu hồi.

Hook nhận đòn thường chỉ chạy khi thực sự mất HP; bộ đếm khiên Athena chỉ lấy phần hấp thụ bởi đúng khiên Athena. Dấu khóa theo phiên sống/phiên bản tránh callback cũ tác động lên lần hồi sinh. Tường nước Thủy Tinh cung cấp hình chữ nhật động cho đường đi, đạn và chuyển vị; khi xóa/hết hạn thì gỡ cùng một nhóm object. Phép triệu hồi và tường không mở bot toàn trận hoặc controller map khác.

## Phòng và hiệu năng

- Mỗi phòng một simulation, một writer, nhịp cố định 20 ms. Thời gian game là số tick, không lấy DateTime ở từng skill.
- Input có actor được suy ra từ session, sequence tăng dần, kiểm số hữu hạn. Client không được gửi damage/HP/speed.
- Hàng đợi input giới hạn 256, tối đa 256 lệnh/tick. Snapshot queue 1 phần tử/subscriber, bỏ snapshot cũ khi socket chậm. Không bỏ input skill để giả vờ giảm lag: skill chưa port thì không nhận lệnh skill.
- Mỗi phòng chạy task riêng; lỗi một task được log, không làm dừng server. Registry giới hạn 32 phòng, 2 người/phòng ở M1. Đây là giới hạn bảo vệ, KHÔNG phải benchmark 32 phòng.
- Không đợi SQLite hoặc send socket bên trong simulation. Tick bị lỡ không bù vô hạn: có thể chậm game time nếu CPU quá tải. Chưa có số liệu tải để hứa không lag.
- Ngắt input quá250ms tự ngừng di chuyển/bắn. Disconnect chưa xóa thành viên; có thể mở lại socket của cùng phòng đang chạy. Phòng chỉ nằm trong RAM, mất khi server restart. Chưa resume trận từ disk.
- Lab dùng hitscan, bia bất động và không có passive: chỉ để kiểm authoritative damage/CD/movement, chưa tương đương đạn/skill của Zoro/Ichigo nguồn. Không gọi lab là tank đã port hoàn chỉnh.

## Nâng cấp về sau

1. Giữ `TrainingMatch` để kiểm nền; thêm engine native riêng với projectile swept collision, scheduler theo tick, effect/skill handlers có source contract và generation khi respawn. Không nhét mọi tank vào một switch.
2. Port theo từng tank cùng golden traces Python/C#: thứ tự effect, damage, cooldown, interruption, death/respawn. Tên/mô tả có trong bảng không có nghĩa skill đã chạy.
3. Native Sixcube adapter dịch packet sang command Application; simulation không cần biết message ID. Decoder M1 chỉ chứng minh framing.
4. Một tiến trình chịu nhiều phòng. Khi có benchmark mới cân nhắc shard phòng theo process; mỗi room có một owner. Shared DB/session và directory/route room cần thiết trước khi scale nhiều máy; chưa làm ởM1.
5. Tách SQLite bằng repository khi cần PostgreSQL. Không tăng số replica HTTP rồi để registry RAM mỗi máy tự tạo một phiên bản cùng phòng.

## Dữ liệu và bảo mật

- `content` chỉ cấu hình tĩnh và ảnh nguồn, đã copy độc lập. Không link runtime sang thư mục Python.
- `data` là DB tài khoản C# mới và cookie data-protection keys. Không nằm trong webroot, không đưa Git/ZIP công khai. Không import users/sessions/mail/key quản trị cũ.
- Mật khẩu PBKDF2-SHA512 có salt ngẫu nhiên, kiểm constant-time; login/register có giới hạn tốc độ. Session cookie HttpOnly/SameSite Strict, Secure khi HTTPS. M1 localhost HTTP, chưa mở cổng Internet, Tailscale hay firewall.
- Cookie auth, origin check, endpoint permission và actor ownership là bốn lớp riêng. Không coi kết nối WebSocket là quyền điều khiển tùy ý.
- Dependency từ nuget.org, version/lock file giữ trong source. Gói chính thức Microsoft.Data.Sqlite 10.0.13. Không có tải tài nguyên tự động từ mirror, không tắt TLS verification như nhánh Python cũ.

## Giới hạn cần xử lý trước phát hành online

Quotas theo phòng/player phải đo với tải thực; message fanout/delta, room TTL/cleanup/disconnect leases, identity/session revocation, metrics tick lag/queue drops, backup/migration DB, HTTPS và phục hồi phiên chưa hoàn thiện. Cookie keys hiện được lưu bằng cơ chế DataProtection mặc định thư mục: cần bảo vệ filesystem của host; không gửi thư mục data cho bạn bè.

## Original JavaScript interface adapter (M1.1)

Browser `/html5/` serves the source UI/art copied to `client/www`. A small shadow layer in `Server/wwwroot/html5` replaces only app imports and connects the original connection-state model to typed C# account/profile APIs. `OriginalClientFiles` owns static hosting and source importmap CSP. It exposes public art, not Python's admin/config/database root.

Native Sixcube transport is not emulated. The adapter never creates packet captures, calls native reducers with invented acknowledgements or feeds training snapshots into the original battle renderer. Pending native flows are blocked. Catalog-preview UUIDs are explicitly `preview:<tankId>`; these are presentation references, not owned tank instances.

Account schema2 adds independent auto-increment player identity; migration fills it for existing C# users without resetting password hashes, selection or match counts. Game logic/domain remains unchanged. Existing JSON lab is at `/dev-lab/` for protocol-independent simulation regression.

Client importer uses C# directory traversal with link/file-type checks and SHA256 verification. It only processes `www/html5` and `www/rez`; it never imports accounts or Python runtime. Existing equal files are verified without copying again; changed files are staged and checked before per-file replacement. The complete manifest is written after successful verification. Stop the C# server before import; this is not a transactional replacement of the entire client tree.

Đợt59 thêm precommit lethal-rejection trước khi ghi shield/HP, inverse-armor theo loại damage, fire-interval và defense-strip hook có mặc định giữ bộ cũ. Minion triệu hồi NPC với chỉ số chụp lúc tạo, chết/hết hạn và nhặt linh kiện theo đời chủ; không gửi nhầm như người chơi. Garage chỉ áp dụng13 ánh xạ ảnh tạm từ nguồn ở lớp trình bày sau khi nạp catalog; không rewrite instance externalId hoặc catalog gốc. Kiểm838C#/57vòng client và13ô garage được ghi trong MIGRATION; không suy ra map101 chơi có hình.


Đợt79 bổ sung 20 executor riêng và các hook mặc định giữ hành vi cũ: giới hạn sát thương theo lượt đánh, trạng thái điều khiển, thay chỉ số khi biến hình, chặn hồi máu, vị trí đính kèm, dấu ấn được giải và phản đạn. Lính triệu hồi có factory/đời chủ/chỉ số chụp/lịch hữu hạn riêng; khiêu khích không biến ụ súng tĩnh thành tank di chuyển. Dữ liệu đạn phản lại giữ chỉ số lúc bắn và gửi yêu cầu ngắm riêng cho chủ. Full Smoke1089kiểm tra/77vòng client PASS; chi tiết trong MIGRATION. Không có thay đổi transport hoặc phụ thuộc database trong domain.

`SourceBattleLevels` chỉ giữ cấp/EXP trong arena, không ghi hồ sơ. `SourceMapRobots` quản lý Robot map35 và các đợt map50, quan sát trễ/tuyến nguồn; `SourceNpcNavigation` giữ cache theo arena và giới hạn4500lượt mở rộng. `SourceWindKit` dùng timeline/tick chung cho lốc map170, không tạo timer/thread riêng. AI tank người chơi còn khóa. Nghiệm thu cuối1793C#/89vòng tank/16vòng15map trong `.run/smoke-71accb31abe74ad28c6b5fd33d86c8e9`; không có kiểm pixel mới hoặc benchmark nhiều phòng.


## Vòng sinh tồn và mục tiêu PvP cuối

`SourceSurvivalController` giữ cúp/thống kê trận, khóa 5 giây, so HP bằng phân số và lịch hazard. Hết vòng gọi `SourceBattleArena.ResetRound`: xóa lịch/đạn/đối tượng, dựng actor qua factory kit gốc và geometry mới; không đặt lại dải object ID. `MatchRoundResetFact` được adapter phát thành remove/self/others/NPC/intro/round theo ABI sẵn có, không gửi scene-enter lần hai. Lookup vẫn trỏ actor mới; input lấy actor sau khi advance để không dùng tham chiếu vòng trước.

`SourceMayaController`, `SourceEnergyKit`, `SourceBombCartKit` tách quy tắc mục tiêu khỏi serializer. NPC cast có context riêng để damage AoE giữ cùng một action identity. Shared team vision chỉ dùng người chơi; kit NPC có `Observable` riêng khi source yêu cầu. Mascot dùng sync tốc độ của tank, các NPC nguồn override-no-op khác giữ chính sách cũ. Queue vẫn128batch/2MiB mỗi peer, không cắt bỏ hiệu ứng để làm test đạt.

Nghiệm thu tổng hợp22map được ghi chi tiết trong MAPS.md: bản nền full2012checks, sau delta mascot là21sourcecases7790states+6contracts/129survivalcontracts và build mới23native-mapcycles. Chưa pixel/Internet/AI/load benchmark; không tuyên bố chuyển toàn bộ game.
