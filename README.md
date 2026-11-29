> **Quản trị beta:** [tạo 5 tài khoản một lượt qua SSH](docs/BETA-ACCOUNT-BATCH.md) đã merge main; giữ đăng ký public tắt, không restart app. Chưa chạy tạo tài khoản trên production.

> **PvE đang phát triển (29/11/2026):** [tiến độ, nguồn đối chiếu và các bước còn lại](docs/PVE-MAP-PORT.md). Combat từ nhánh `feat/pve-world-boss` đã merge main; chưa mở phụ bản trong game.

> **Merge main29/11/2026:** combat backend201 được đưa vào main nhưng phụ bản vẫn đóng; xem [delta so VPS, guard và giới hạn nghiệm thu](docs/PVE-MAIN-MERGE-2026-11-29.md). Không deploy hoặc xuất gói trong lượt merge.

> **Cân chỉnh 28/11/2026 (đã merge/push main tại `8f23c72`):** [bot Vừa/Khó mạnh hơn và đạn trụ map bay chậm35%](docs/BOT-AND-TURRET-TUNING.md). Chưa đóng gói cân chỉnh này.

> **Công cụ bàn giao beta (đã push tại `0a8692b`):** [gói release, full skin, rollback và đo metric](docs/BETA-RELEASE-PERFORMANCE.md); giữ admin nội bộ và không tự deploy. Nhánh `feat/beta-release-performance`.

> **Icon kỹ năng đổi nhánh (28/11/2026):** đã sửa tra icon HUD và giữ icon cùng ô cho 18 nhánh chưa có ảnh riêng. Phạm vi kiểm 91 tank/323 skin và giới hạn kiểm trực tiếp ghi tại [SKILL-ICONS.md](docs/SKILL-ICONS.md).

> **Điểm bắt đầu hiện tại (25/11/2026):** [tổng quan kỹ thuật](docs/TECHNICAL-OVERVIEW.md), [công việc tiếp theo](docs/NEXT-STEPS.md), [quy chuẩn gửi code để chủ dự án tự dán](docs/COPY-PASTE-CODE-RULES.md). Các mốc bên dưới là lịch sử với phạm vi nghiệm thu riêng; AI đã có code mới hơn phần giới thiệu cũ.

# Bang Bang Rebirth — C# / ASP.NET Core

Source riêng tại `D:\source game\BangBang-CSharp`. Bản Python và Duck Arena cũ giữ nguyên.

**Bàn giao người code bot (24/11/2026):** [hướng dẫn và quy tắc](docs/NEW-CODER-HANDOFF.md), [manifest nguồn đã rà](docs/BOT-REFERENCE-MANIFEST.json) và [prompt copy/paste](docs/BOT-CODER-PROMPT.txt). Đây là tài liệu cho công việc tiếp theo; bot chưa được triển khai trong đợt này.

**Bàn giao SA & DevOps (24/11/2026):** code beta mới nhất ở nhánh `fix/result-return-flow`, runtime đã kiểm tại `dcc335e`. Đọc [tài liệu bàn giao triển khai](docs/SA-DEVOPS-HANDOFF.md) để lấy đúng nhánh, chuẩn bị bộ asset riêng và kiểm các yêu cầu HTTPS/proxy, PostgreSQL, key ring, backup và quota miễn phí. Clone Git chưa gồm asset khoảng 3 GB; chưa có dịch vụ cloud được tạo trong đợt bàn giao.

**Kiểm trực tiếp hai client (24/11/2026):** đã chơi đến kết quả thật trên Việt Dã/Vật Tổ và tạo phòng tiếp theo. Phát hiện và sửa nút Về sảnh gửi nhầm lệnh613 qua API hồ sơ; nay dùng đúng GATE. Hồi quy adapter/phòng/91tank/22map PASS trên PostgreSQL thử. Xem [biên bản và phạm vi nghiệm thu](docs/LIVE-DUEL-QA.md). Đây là hai client trên cùng máy, chưa chứng nhận kết nối khác Wi-Fi.

**Ổn định phiên (23/11/2026):** nhánh `fix/session-lifecycle` sửa kết nối lại bị kẹt thao tác, đóng GATE đúng handshake và gom frame đang sẵn khi gửi. Đã kiểm rời/chọn/tải map rồi vào trận tiếp, kết nối lại cùng trận và giữ nguyên profile/mua đồ qua restart PostgreSQL. Bộ kiểm TCP cũng sửa lỗi đọc payload127byte gây ngắt1006 giả. Full Smoke PostgreSQL PASS2015C#/HTTP,93DBcontracts,89trận/91kit và23vòng22map; [xem phạm vi và bằng chứng](docs/SESSION-LIFECYCLE.md). Sau khi khởi động lại server, dùng Ctrl+F5 trên tab game.

**Lưu trữ (23/11/2026):** đã chuyển dữ liệu thật sang PostgreSQL local trên nhánh `feat/postgresql-storage`. Đối chiếu khớp đủ 6 bảng, giữ 2 tài khoản, mật khẩu/ID và hồ sơ hiện có; không reset tiền/tank. Launcher cũ tự khởi động PostgreSQL riêng khi cần. SQLite cũ, snapshot, khóa đăng nhập và dump PostgreSQL được giữ tại thư mục data riêng, không đưa lên Git. Xem [hướng dẫn lưu trữ và khôi phục](docs/POSTGRESQL.md).

**Tiến độ map hiện tại (23/11/2026):** đã làm nốt 7 map PvP: Maya 1, Fast Food 17, Robo 19, Năng Lượng 21, Sinh Tồn Mỏ 30, Sinh Tồn Thành Phố 40 và Hộ Tống Bom 70. Tổng **22/22 map PvP có controller backend được kiểm**, mở cho 2–10 người thật. Đã kiểm 21 ca nguồn mới/7.790 trạng thái, 129 ca vòng sinh tồn và dựng lại 91 kit; client JavaScript gốc đi qua 23 vòng vào/rời tất cả 22 map. Mốc map đã đẩy lên nhánh `feat/map-modes` tại commit `3cbc9a0`. Chưa làm PvE hoặc đóng gói. Nghiệm thu hình ảnh map và Internet vẫn có phạm vi riêng. Xem [phạm vi và bằng chứng kiểm tra](docs/MAPS.md).


**Giao diện trước trận (23/11/2026):** nhánh riêng `feat/pre-match-ui` làm lại tạo phòng/chọn map, chọn tank và chờ tải trận. Có 22 map để lọc/tìm kiếm, đủ 91 tank được backend hỗ trợ, đội hình và đồng hồ từ server, tiến độ tải riêng từng người. Đã kiểm trực tiếp trên Chrome bằng tài khoản thử: tìm map không dấu, đổi tank Zoro → Ichigo, chốt, chờ người còn lại rồi vào trận Robo. Giữ menu/art gốc và logic chiến đấu; xem [phạm vi và hướng dẫn](docs/PRE-MATCH-UI.md).

**Tên game: Bang Bang Rebirth. Mốc M3: đã chuyển thêm logic từng tank và kiểm trận qua backend; việc chuyển toàn bộ game Python CHƯA hoàn thành.** Không chạy hoặc proxy Python phía sau. Map101 hiện thiếu tài nguyên trận trong renderer gốc, nên chưa chơi trực tiếp bằng giao diện này được.

**Mốc tank trước đợt map: 91 tank / 268 ô skill chủ động đã kiểm backend.** Đã hoàn tất đợt 12 tank còn lại: Lạc Long Quân, Magneto, Time Goddess, Quan Vũ, Gia Cát Lượng, Nhị Lang Thần, Noel, Dracula, Doraemon, Tào Tháo, Daredevil và Kakashi. 1.370 kiểm tra C#, adapter tài khoản JavaScript gốc, kiểm ảnh garage tĩnh và 89 vòng trận bằng hai client gốc đều PASS trong `.run/smoke-cd3285916f8241b9a3de22a8b72aa79e`. Đợt này có 252 bộ đối chiếu với 28.692 trạng thái từ Python nguồn và 29 kiểm tra tình huống riêng; bao gồm Kakashi mượn chiêu E của 90 tank khác. Build không có cảnh báo/lỗi. Phạm vi là tank cấp6 và backend map101; chưa nghiệm thu toàn bộ skin, AI, chế độ chơi hoặc trận có hình trên trình duyệt.

Đã sửa 13 ô tank cấp6 bị trống ảnh: bổ sung đúng ánh xạ ảnh tạm đã có trong nguồn Python, không đổi tank/skin hoặc dữ liệu đã lưu. Đã rà đủ91 bản ghi menu và kiểm hình 13 ô bằng garage gốc với dữ liệu thử riêng; ảnh lớn Groot, Kirito và Tsubasa hiển thị khi chọn.

## Chạy thử giao diện gốc

```powershell
Set-Location -LiteralPath 'D:\source game\BangBang-CSharp'
.\Start-Dev.ps1
```

Hoặc nhấp `Bang-Bang-Rebirth.cmd` (hoặc `CHOI-THU.cmd`), rồi mở **http://127.0.0.1:5091**. Địa chỉ này chuyển đến `/html5/`, dùng menu, bố cục, ảnh và chuyển động menu từ bản JavaScript gốc. Giữ terminal server mở; Ctrl+C để dừng.

Ở màn đăng nhập, nhập tên mới (3–32 ký tự a-z/A-Z/0-9/_) và mật khẩu 8–128 ký tự, bấm **Tạo tài khoản C#**. Với tài khoản đã có, bấm **Vào game**. Tài khoản Python không được chép sang. Nếu server cũ đang chạy, dừng bằng Ctrl+C và chạy launcher lại để dùng code mới; tải lại trang sau khi server khởi động.

Đã nối C#: tài khoản/phiên, sảnh, kho, chọn tank/ngoại hình, công thức nâng cấp tank, tinh thể, avatar/nền, thiết lập phím và các thao tác nuôi trợ thủ. Garage nay lưu instance theo tài khoản. Chính sách khởi đầu của bản C# là **91 tank cấp6 để thử, ví0 và túi trống**; sau đó nguồn cấp một trợ thủ khởi đầu cùng10chip một lần. Không sao chép ví/vật phẩm của nhân vật đã capture trong bản Python.

Cửa hàng dùng207offer và25hộp được allowlist trong `normal_shop_catalog.json`: giữ giá nguồn, xem trước chỉ đọc, ký xác nhận, trừ tiền/cấp đồ cùng transaction, lưu biên nhận để đối soát khi mất phản hồi. Không bán lại món vĩnh viễn đã sở hữu, không quay lại hộp để né phần thưởng trùng. Các lựa chọn trên garage, kho, tinh thể và trợ thủ được server xác nhận trước khi hiển thị kết quả.

Tài khoản `aiduc0602` đã nhận một lần100.000Xu,1.000.000Bạc,100.000Xu khóa theo yêu cầu để thử mua sắm. Grant có receipt riêng, không tự cộng lại mỗi lần đăng nhập.

Phòng **Kiểm tra kết nối C# · Map101 · Chưa có hình trận** chỉ dùng kiểm kết nối/chọn tank. Bộ renderer M6 không có map101 và manifest phụ thuộc của nó; chỉ có ảnh nhỏ ở bước chọn map. Client đã chặn xác nhận vào scene khi thiếu tài nguyên, giữ thông báo lỗi và đường rời phòng. Không coi việc hai client test trao đổi được đạn/sát thương là người dùng đã chơi được trên trình duyệt. Theo yêu cầu hiện tại, ưu tiên chuyển tank trước, nối map có hình và kiểm trực tiếp sau.

Các executor đã được đưa vào danh sách kiểm backend: **Zoro, Ichigo, Gundam, Iron Man, Panda, Chopper, Teddy, Pea Shooter, Captain, Groot, Người Nhện, Ghost Rider, Thor, Pikachu, Legolas, Thánh Gióng, Sát Thủ, Sơn Tinh, Thạch Sanh, Panther, Sponge, Scorpion, Star Lord, Natsu, Mermaid, Ox King, Hikari, Fire God, Chu Du, Hồ Lô, Baymax, Athena, Hulk, Time Hunter, Pegasus, Phoenix, Điêu Thuyền, Thủy Tinh, Transformer, Superman, Medusa, Joker, Fox, Falcon, Wukong, Luffy, Edwina, Triệu Vân, Lữ Bố, Mikasa, Gilgamesh, Kirito, Mulan, Sniper, Saitama, Songoku, SwordGod, Minion, Optimus, Nezha, Naruto, Angel, Deadpool, Kaneki, Hades, Sasuke, Pumpkin, Kurumi, DarkKnight, Wolf, Shadowblade, StoneGod, Aquaman, NightWing, Apocalypse, Strange, Simayi, Elsa, Tsubasa, Lạc Long Quân, Magneto, Time Goddess, Quan Vũ, Gia Cát Lượng, Nhị Lang Thần, Noel, Dracula, Doraemon, Tào Tháo, Daredevil và Kakashi**. Từng bộ có golden trace lấy từ đúng class Python, gồm bộ không trang bị và bộ quân hàm/tinh thể; một số cặp tank được kiểm tương tác chéo. Có thêm ca ngắt chiêu, vỡ khiên, đổi hướng tia, chết/hồi sinh. Các golden tank riêng dùng map101; kiểm thử tích hợp map hiện mở 22 map PvP cho 2–10 người, chưa mở bot toàn trận. Trụ triệu hồi Hồ Lô có bộ xử lý NPC riêng, đã kiểm vòng đời, tấn công, không bị kéo đi và snapshot kết nối lại. Teddy, Sponge, Superman, Luffy và Songoku chỉ có2chiêu chủ động theo nguồn. Iron Man bot chưa có bộ xoay tia, vì vậy executor từ chối bot. Chưa chứng nhận toàn bộ skin/map/AI hoặc cân bằng của máy chủ thương mại nguyên bản.

**Chưa chuyển xong:** toàn bộ Sixcube AUTH/CHAT/TCP, bot, tank/NPC đặc thù của các chế độ khác, PvE/boss và phần thưởng sau trận lâu dài, Guild, mailbox và một số giao dịch kho. GATE hiện dùng WebSocket với cookie C# cùng origin, không phải tương thích đầy đủ dịch vụ gốc. Trận thử có chỉ số tinh thể/quân hàm được đóng băng lúc bắt đầu; các hook Guild, trợ thủ PvE, skin đặc biệt và kiểm hình trực tiếp vẫn còn việc. Bản Python vẫn dùng để chơi toàn bộ và đối chiếu. Khôi phục phòng đã kiểm cả map101 và map mục tiêu18/20/36; chưa phục hồi từ disk sau khi server tắt.

Sân kiểm tra backend trước đây vẫn ở **http://127.0.0.1:5091/dev-lab/**, tách khỏi giao diện game mặc định. Đây là lab Zoro/Ichigo bắn bia, chưa phải trận nguyên tác. WASD di chuyển, giữ chuột trái bắn. Phần này chỉ kiểm simulation, quyền phòng và WebSocket C#.

## Build và kiểm tra

```powershell
$env:DOTNET_CLI_HOME = 'D:\source game\BangBang-CSharp\.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore .\BangBang.sln --locked-mode
dotnet build .\BangBang.sln --no-restore -m:1
.\tools\Check.ps1
```

Test executable kiểm simulation/domain, protocol framing, permissions và SQLite bằng DB tạm. Có thể thêm URL server vào cuối lệnh test để kiểm HTTP/WebSocket thật; dùng data directory riêng như `tools/Smoke.ps1`, không tạo user test trong DB đang chơi.

## Import lại tài nguyên tĩnh

Đã import sẵn vào `content`. Khi dữ liệu Python có cập nhật:

```powershell
.\tools\Import-Content.ps1 -SourceDirectory 'D:\source game\BangBang_Offline'
```

Công cụ C# đọc database nguồn readonly, chỉ xuất static template tables và ảnh. Không copy tài khoản/mật khẩu/sessions/admin key; không gọi modulePython game. Không chạy import trong lúc server C# đang dùng catalog cũ; restart server sau import. Không xóa bản Python vì vẫn cần đối chiếu skill/mode chưa port.

## Tổ chức source

```text
src/
  BangBang.Domain/          Logic thuần, stats, training simulation, math
  BangBang.Contracts/       DTO và codec khung giao thức
  BangBang.Application/     Use cases, port repository, room/session
  BangBang.Infrastructure/  SQLite, password hash, file catalog
  BangBang.Server/          ASP.NET Core API, WebSocket, hosting và adapter UI
client/www/                Bản sao giao diện/tài nguyên gốc, không phụ thuộc Python runtime
tools/BangBang.Migration/   Import tĩnh từ nguồn bằng C#
tests/BangBang.Checks/      Kiểm tra logic/storage/protocol/HTTP
content/                   Cấu hình và ảnh đã copy, tái tạo bằng importer
data/                      DB mới + cookie keys riêng; không gửi công khai
docs/                      Kiến trúc, phạm vi, việc tiếp theo
```

Xem [kiến trúc](docs/ARCHITECTURE.md) và [phạm vi chuyển đổi](docs/MIGRATION.md). Cấu hình mặc định bindlocalhost, không mở router/firewall, không chạy dịch vụ trả phí. Không đưa `data/`, `.dotnet/`, `bin/obj/` vào Git. Khi chia sẻ source có thể import lại `content` từ bản nguồn; content hiện được giữ ngoài Git để tránh nhầm code với asset.

## Tiếng Việt

Tên và mô tả tank/skill đang xuất hiện trong danh mục đã dùng bản dịch Việt có sẵn và các bổ sung đã kiểm. Import hiện có30.680fielddịch,5.182fieldthamchiếu chưa cóbảndịch (không phải5.182skill). Các fieldchưa dịch được đánh dấu chờdịch bằng thamchiếu, không đưa chữTrung làm fallback. Xem [quy tắc Việt hóa](docs/LOCALIZATION.md) và `content/localization-todo.json`. Đây chưa phải cam kết đã dịch trọn mọi nội dung sựkiện/nhiệmvụ/vậtphẩm hoặc chữ ghép sẵn trongảnh.

## Bộ giao diện JavaScript gốc

`client/www/html5` và `client/www/rez` chứa tài nguyên tĩnh đã sao chép độc lập. Bộ này khoảng 3,03 GiB, không phải Python server, tài khoản hay dữ liệu admin. Tài nguyên nguồn được giữ nguyên để không làm hỏng SHA trong các catalog và ngoại hình/animation. `client/import-manifest.json` ghi SHA256 từng file. Không chạy importer khi đang phục vụ giao diện.

```powershell
.\tools\Import-Client.ps1 -SourceDirectory 'D:\source game\BangBang_Offline'
.\tools\Smoke.ps1
```

Các thay đổi frontend nằm trong `src/BangBang.Server/wwwroot/html5`: `app.js` chỉ đổi hai import sang `csharp_connection.js` và `csharp_ui.js`. HTTP server ưu tiên lớp này trước tài nguyên gốc. Import lại client không ghi đè adapter. `OriginalClientFiles.cs` quản lý static hosting/CSP, không trỏ toàn bộ thư mục Python ra web.

Importmap inline dùng CSP theo SHA256 chính xác; không bật script inline tùy ý. WASM và inline style được cho phép để renderer/menu gốc hoạt động. CSP chỉ cho kết nối cùng origin; không có cơ chế tải tài nguyên thiếu từ server ngoài. Cấu hình `.cub` của server cũ, admin và DB không được phục vụ.

Smoke cần Node (máy hiện có Node24) để chạy test adapter không DOM, ngoài các kiểm tra .NET. Node không phải runtime của backend khi chơi. Kiểm HTTP/test adapter không chứng minh bố cục, Ruffle hay hình ảnh đã đạt; cần mở trình duyệt kiểm trực tiếp.

Bản dịch tiếng Việt gốc `m81331_locale_catalog.json` vẫn đi theo giao diện. Trường tham chiếu `native*`, tên file, ID và hash nguồn trong bộ vendor được giữ nguyên; không thay chữ hàng loạt làm hỏng lookup. Những phần còn thiếu bản dịch vẫn phải được rà tiếp, không tính là đã Việt hóa trọn bộ.

## Rà thiếu sót khi chuyển toàn bộ

```powershell
.\tools\Audit-Port.ps1
```

`docs/python-port-inventory.json` thống kê237modulePython,56.201dòng/3.396hàm kèmSHA256. `docs/port-progress.json` ghi phạm vi đã chuyển và phần còn thiếu từng module; `docs/port-audit-result.json` đối chiếu hash nguồn với fileC# thực có. Không suy ra phần trăm hoàn thiện từ số ảnh hay số dòng.

Bộ golden fixtures lấy bằng cách trích đúng hàm Python thuần để sinh kết quả; quá trình chơi và kiểm tra thường ngày không chạy Python. Tests kiểm wire tank/vật phẩm/bảng tinh thể,25hộp,500bộ dữ liệu hình học, giao dịch/rollback/idempotency và HTTP với dữ liệu riêng. Đây chưa phải kiểm thử hình ảnh hoặc trận nguyên tác.

Thư mục source vẫn là `BangBang-CSharp`; tham chiếu `BangBang_Offline` trong importer/audit chỉ đường dẫn bản nguồn gốc, không phải tên hiển thị game. Tiêu đề HTML và màn đăng nhập là **Bang Bang Rebirth**; launcher mới `Bang-Bang-Rebirth.cmd`, launcher cũ vẫn dùng được. Tài nguyên/pinned catalog nguồn không bị thay byte chỉ để đổi thương hiệu.

## Source trên GitHub

Repo chứa code C#, lớp tích hợp JavaScript, tài liệu và golden fixtures. Không chứa DB tài khoản, mật khẩu người chơi, khóa cookie, file build hoặc bộ ảnh/âm thanh `client/www` và phần dữ liệu sinh tự động trong `content`. Hai cấu hình map tĩnh trong `content/maps` được quản lý cùng code.

Sau khi clone, cần .NET SDK theo `global.json`, Node để chạy kiểm thử và bản nguồn được giữ cục bộ để nhập lại tài nguyên:

```powershell
.\tools\Import-Content.ps1 -SourceDirectory 'D:\source game\BangBang_Offline'
.\tools\Import-Client.ps1 -SourceDirectory 'D:\source game\BangBang_Offline'
.\Start-Dev.ps1
```

Giữ repo riêng tư khi chia sẻ source trong nhóm. Không thêm `data/`, `.run/` hoặc các khóa vào Git. Chỉ clone repo này chưa đủ ảnh/âm thanh để chạy giao diện game.
