# Bàn giao beta đầu tiên — SA & DevOps game

Ngày 24/11/2026. Chủ dự án yêu cầu server miễn phí, không phát sinh phí. Tài liệu bàn giao hiện trạng và công việc triển khai còn lại; chưa có cloud server được tạo trong đợt này.

## 1. Lấy đúng code

Repo: https://github.com/duck624/bangbang-rebirth-by-duck

Nhánh bàn giao: **`fix/result-return-flow`**. Runtime đã kiểm tại **`dcc335e`**, gồm đủ lịch sử UI, PostgreSQL và sửa vòng đời trận. Commit tài liệu tiếp theo không thay gameplay. `main` chưa có các thay đổi mới; không deploy nhầm `main`. Chưa merge hoặc force-push.

```sh
git clone --branch fix/result-return-flow --single-branch https://github.com/duck624/bangbang-rebirth-by-duck.git
cd bangbang-rebirth-by-duck
git log -5 --oneline
```

| Commit | Nội dung |
| --- | --- |
| `3cbc9a0` | Controller cho 22 map PvP |
| `1337c21` | Tạo phòng/chọn map, chọn tank, chờ tải |
| `f2a8248` | PostgreSQL và chuyển dữ liệu local |
| `adf420f` | Vòng đời phiên, đóng WebSocket, gom frame gửi |
| `dcc335e` | Sửa nút Về sảnh: lệnh C613 đi qua GATE |

## 2. Phạm vi beta

Mở cho nhóm nhỏ chơi **PvP 1vs1** trước. Backend có 91 kit cấp 6, 268 ô skill chủ động và 22 map PvP; phòng cho 2–10 người theo guard hiện có. Giới hạn trong code không phải kết quả đo khả năng phục vụ 10 hoặc 100 người trên server miễn phí.

Chưa nghiệm thu đầy đủ: bot/AI, PvE, mọi skin/cấp 1–5, các nhánh thắng/thua/phần thưởng và toàn bộ tính năng game gốc. Map101 chỉ dành cho kiểm backend, thiếu tài nguyên trận nên không quảng bá là map chơi được.

Tài khoản mới đang nhận 91 tank cấp 6 để thử, ví ban đầu 0. Giữ chính sách này hoặc chốt lại với chủ dự án; không tự reset/cấp tiền cho account thật. Grant một lần cho `aiduc0602` đã có marker, không thực hiện lại. Tiền trong game là tiền ảo; chưa tích hợp nạp tiền thật.

## 3. Kiến trúc và giới hạn vận hành

```text
Trình duyệt: JavaScript gốc + override C#
       | HTTPS /api/* và WSS /html5/ws?role=GATE
Reverse proxy/TLS, cùng origin
       | HTTP/WebSocket nội bộ
Một tiến trình ASP.NET Core (.NET 10)
       | Npgsql / transaction / khóa theo account
PostgreSQL + key ring DataProtection lưu bền vững
```

- Domain giữ combat/luật; Application giữ phòng/command; Infrastructure giữ DB/catalog; Server giữ HTTP/WebSocket/static. Runtime không chạy hoặc proxy Python.
- Worker tick 20 ms. Input GATE giới hạn 100 frame/giây/peer; hàng đợi 128 batch/2 MiB; deadline gửi 3 giây. Gom frame đang có sẵn với mục tiêu 32 KiB, không thêm timer chờ hoặc bỏ hiệu ứng.
- **Phòng, lời mời và trận nằm trong RAM của một tiến trình.** PostgreSQL không lưu snapshot trận. Restart/redeploy làm mất trận; reconnect chỉ tiếp tục được khi tiến trình và trạng thái trận cũ còn sống, trong hạn giữ phiên. Không hứa khôi phục trận qua crash/redeploy.
- Chạy **một replica** cho beta. Chưa có room authority dùng chung, phân phối trận hoặc failover. Chỉ bật sticky session không đủ để chia sẻ thế giới giữa các replica.
- Profile/shop/receipt lưu PostgreSQL. Cookie dùng key ring ở `DataRoot/keys`, application name `BangBang.CSharp.M1`; cần giữ qua restart. Token xem trước shop nằm trong RAM: sau deploy cần xem trước lại; biên nhận đã commit vẫn lưu bền vững.

## 4. Clone repo chưa đủ tài nguyên để chạy

Bị loại khỏi Git: `client/www/`, `client/import-manifest.json`, phần lớn `content/`, `data/`, `.run/`, secrets, backup và output build.

Số đo local ngày 24/11: `client/www` có 21.726 file, khoảng **3.101 MiB**; `content` có 324 file, khoảng **55,3 MiB**. Đây không phải kích thước container cuối. Cần dự trù cả dung lượng build/cache và băng thông tải ảnh/âm thanh. Không tự cắt tài nguyên để ép quota khi chưa kiểm dependency.

SA & DevOps cần nhận **gói asset/catalog sạch riêng**:

- `client/www/`: thư mục `html5` và `rez` đã import.
- `client/import-manifest.json`: manifest kiểm hash.
- `content/catalog.json`, `content/templates/`, `content/public/`; giữ đúng `content/maps/` đã có trong repo.
- `client/reference/` đã có trong Git cũng là dữ liệu runtime, không bỏ khi publish.

Không upload cả ổ D, toàn bộ nguồn Python hoặc SQLite nguồn để deploy. Nếu cần import lại trên máy Windows có `D:\source game\BangBang_Offline`, restore/build rồi dùng `tools/Import-Content.ps1` và `tools/Import-Client.ps1`. Importer nội dung chỉ đọc bảng static; importer client dùng allowlist/hash. Account/admin không phải tài nguyên cần bàn giao.

Giữ nguyên byte và tên asset/catalog đã pin SHA; kiểm phân biệt hoa/thường trên Linux. Runtime không tự tải lại asset từ website game bên ngoài. Không thay đổi quyền truy cập của repo/gói asset khi chuyển giao. Tài nguyên và JavaScript gửi xuống browser có thể được người chơi tải; không cam kết giấu toàn bộ client.

## 5. Build và bố trí runtime

Cần SDK **.NET 10** ở máy build; ASP.NET Core Runtime 10 nếu publish framework-dependent. Npgsql 10.0.4 và lockfiles đã pin. PostgreSQL local đã kiểm phiên bản 16; phiên bản cloud phải được chốt và kiểm tương thích.

```sh
dotnet restore BangBang.sln --locked-mode
dotnet publish src/BangBang.Server/BangBang.Server.csproj -c Release --no-restore -o /srv/bangbang/release/server
```

Đây là mẫu lệnh, chưa nghiệm thu Linux/ARM. Publish không tự chép bộ asset hoặc catalog bị ignore. Layout đề xuất:

```text
/srv/bangbang/release/server/             DLL + wwwroot override từ publish
/srv/bangbang/release/client/www/         client và asset sạch
/srv/bangbang/release/client/reference/   reference runtime từ repo
/srv/bangbang/release/content/            catalog/templates/public/maps
/srv/bangbang/persistent/                 key ring và dữ liệu riêng ngoài webroot
```

Đặt biến môi trường bằng secret store hoặc service environment riêng, không commit giá trị bí mật:

| Biến | Giá trị hoặc ý nghĩa |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `BangBang__ProjectRoot` | `/srv/bangbang/release` |
| `BangBang__ContentRoot` | `/srv/bangbang/release/content` |
| `BangBang__DataRoot` | `/srv/bangbang/persistent` |
| `BangBang__Storage__Provider` | `Postgres` — bắt buộc cho beta |
| `ConnectionStrings__BangBangDatabase` | Secret kết nối DB; TLS/chứng chỉ đúng theo provider |

Chạy sau khi đã đặt môi trường:

```sh
cd /srv/bangbang/release/server
dotnet BangBang.Server.dll --contentRoot /srv/bangbang/release/server --urls http://127.0.0.1:5091
```

Binding loopback chỉ phù hợp proxy cùng host. Nếu nền tảng container yêu cầu `0.0.0.0` và cổng `PORT`, SA & DevOps cấu hình theo nền tảng. Không coi cổng PostgreSQL local `55432` là mặc định của DB cloud.

**Chưa có Dockerfile, pipeline cloud, service Linux hoặc manifest hạ tầng beta được nghiệm thu.** SA & DevOps triển khai phần này trên nhánh riêng. Các script bootstrap PostgreSQL Windows không phải script provisioning Linux.

## 6. DB, account và backup

- Dữ liệu nghiệp vụ: `users`, `profiles`, `player_ids`, `game_profiles`, `game_receipts`, `game_grants`; schema/marker ở `bb_schema` và `bb_migrations`. JSON/date lưu text; username/operation ID dùng collation C.
- Runtime hiện tự khởi tạo schema trong transaction có advisory lock, cần quyền CREATE tương ứng lúc bootstrap. Role local không có superuser/CREATEDB/CREATEROLE. Muốn tách migrator/runtime role phải thiết kế và kiểm lại startup, không chỉ thu hồi DDL rồi làm app lỗi.
- Mutation khóa dòng `profiles` trước khi đọc revision/state/receipt. Tiền, đồ, revision và biên nhận ghi chung transaction. Không bỏ operation ID/fingerprint, không tự retry callback có RNG, không fallback SQLite khi PostgreSQL lỗi.
- DB thật trên máy dev ở `127.0.0.1:55432`, **không có trên GitHub**. Mốc cutover giữ đủ 6 bảng: 2 users, 2 profiles, 2 IDs, 2 game profiles, 12 receipts, 1 grant. Đây là số liệu mốc chuyển, không phải quota hay seed beta.
- Đề xuất beta dùng DB mới và account thử. Nếu chủ dự án muốn giữ account local lên cloud: bàn giao dump/key ring qua kênh riêng, dừng ghi nguồn lúc cutover, kiểm bảng/sequence/receipt và chốt một DB chuẩn. Không tự chuyển account cá nhân vì có quyền deploy.
- Không quay sang SQLite cũ: đó là snapshot trước PostgreSQL, thiếu mọi tiến trình phát sinh sau chuyển.
- DB dump, key ring, connection settings và khóa quản trị không lên Git hoặc thư mục static. Backup trước deploy, thử restore vào DB riêng. Rollback code cần kiểm tương thích schema/dữ liệu, không tự restore DB cũ làm mất tiến trình mới.

## 7. Các việc bắt buộc kiểm ở HTTPS/proxy

1. UI, API và WSS cùng origin. Proxy giữ host, cookie, query `role=GATE` và WebSocket upgrade. Không tắt Origin check hoặc mở wildcard CORS để làm kết nối qua.
2. Source kiểm Origin scheme/authority với `Request.Scheme/Host`, cookie dùng `SameAsRequest`, nhưng **chưa cấu hình ForwardedHeaders/trusted proxy**. Khi TLS kết thúc ở proxy, app có thể thấy HTTP và từ chối HTTPS Origin hoặc tạo cookie không Secure. Cần sửa đúng header, KnownProxy/Network và thứ tự middleware; không tin forwarded header từ mọi IP.
3. Auth limiter hiện 15 yêu cầu/IP/phút. Proxy sai RemoteIp có thể gom mọi người thành một IP. Sửa cấu hình trust, không tắt limiter vì test bị 429.
4. Kiểm cookie HttpOnly/SameSite/Secure, CSP importmap và Origin sai. Không đưa secrets vào JS/frontend hoặc dòng lệnh/log công khai.
5. `/health` hiện chỉ báo tiến trình/provider, **không kiểm DB trong mỗi request**. Cần readiness DB có timeout và giám sát lỗi sau startup; `ok=true` không chứng minh DB đang dùng được.
6. Chốt quyền truy cập `/dev-lab/` và thông tin diagnostic trước khi mở beta. Không xóa tùy tiện `/api/migration`: adapter dùng endpoint này lấy allowlist map/tank.
7. Chỉ phục vụ public assets, không serve ProjectRoot/data/.run/secrets. Kiểm URL DB/config trả 404. PostgreSQL không mở công khai.

## 8. Tiêu chí chọn server miễn phí

SA & DevOps xác nhận quota và billing thực tế của tài khoản, không chỉ dựa vào nhãn Free:

- Không dùng credit trial ngắn hạn như phương án miễn phí lâu dài; không tự nâng PAYG hoặc bật add-on tính phí.
- Đủ asset khoảng 3 GB, build space và RAM/CPU runtime. Đo RSS/tick lag thực tế; số tank không cho biết RAM cần dùng. Instance giữ trận trong RAM không được tự ngủ giữa trận.
- Hỗ trợ WebSocket lâu, HTTPS, PostgreSQL bền vững và key ring bền vững. Không đặt DB/keys chỉ trên filesystem ephemeral; xem rõ thời hạn DB free.
- Kiểm quota egress, build, log, DB connections, storage và backup. Cảnh báo chi phí không phải hard cap 0 đồng. Nếu không bảo đảm thì báo chủ dự án trước khi tạo dịch vụ có thể tính phí.
- Region gần nhóm chơi, nhưng vẫn phải đo trên hai máy khác mạng. Không cam kết server miễn phí luôn ít lag.

Chat SA & DevOps phụ trách lựa chọn và triển khai; đợt này chỉ đẩy code và bàn giao tài liệu, chưa tạo dịch vụ cloud.

## 9. Bằng chứng và giới hạn nghiệm thu

| Kiểm tra | Kết quả |
| --- | --- |
| `adf420f` | Full PostgreSQL Smoke: 2.015 C#/HTTP, 93 PG contracts, 89 trận/91 kit, 23 vòng map, restart persistence và session PASS |
| `dcc335e` | Sau sửa C613: route regression, 89 trận, session, 23 vòng map, account adapter PASS; không gọi là chạy lại 2.015/93 |
| Browser thật | Hai tab/account cùng máy; map7 10:00 và map18 3:30; reload/drop/reopen, HP/MP/CD, kết quả, về sảnh và phòng kế tiếp PASS sau sửa |
| Source audit | 237 module không đổi, 142 partial, 95 pending, 0 complete theo tiêu chuẩn audit; không suy ra toàn bộ game đã hoàn tất |
| Chưa nghiệm thu | Linux/container/ARM, HTTPS proxy cloud, hai máy khác mạng, tải nhiều phòng, mọi skin/cấp/reward, PvE/AI |

Log/screenshot/DB test ở `.run/` local, bị loại khỏi Git. Clone repo không có các log đó. Có thể bàn giao bằng chứng QA tổng hợp riêng khi cần, không gộp database người dùng hoặc secrets.

## 10. Checklist mở beta trên server thật

1. Chốt quota 0 đồng/region; một instance, DB/key ring bền vững; nhận asset sạch và đối chiếu manifest.
2. Kiểm provider Postgres, readiness DB, TLS/cookie, Origin đúng/sai, private URL 404 và WebSocket upgrade.
3. Hai account thử trên hai thiết bị khác mạng: mời/join đúng phe, đổi/chốt tank, tiến độ tải riêng, di chuyển, đánh/skill, HP/MP/cooldown.
4. Chơi đến kết quả → Về sảnh C613 → tạo/join trận mới ít nhất 3 lượt. Không reload để che bug. Kiểm Việt Dã, Vật Tổ, Robo rồi các map khác.
5. Rời lúc chọn/tải, refresh và reconnect trận còn sống; thông báo rõ restart server làm mất trận.
6. Mua/nâng trên account thử, làm mất ACK rồi đối soát; restart giữ ví/đồ/revision/receipt/key ring, không trừ tiền hoặc cấp đồ lặp.
7. Đo CPU, RSS, GC, tick delay, queue, send timeout, RTT, tải asset và egress ở một phòng, sau đó 2–3 phòng nếu quota đủ. Guard 100 người không phải kết quả đo capacity.
8. Diễn tập backup/restore, bảo trì/drain trước deploy và rollback tương thích dữ liệu. Chốt lỗi/capacity trước khi tăng người chơi.

Dùng `tools/Check.ps1`, `tools/Test-Postgres.ps1`, `tools/Smoke.ps1 -Postgres` và script Node trong `tests/` khi có đủ asset/test DB. Test-Postgres hiện phụ thuộc management file Windows local; cần harness Linux/test DB tương ứng, không đưa admin credential production vào CI. Không chạy suite auth dồn dập trên server đang có người chơi.

## 11. Tài liệu tham chiếu

- [README](../README.md): chạy Windows và phạm vi chung.
- [PostgreSQL](POSTGRESQL.md): locking, cutover, backup và dữ liệu hiện tại.
- [Phiên/trận](SESSION-LIFECYCLE.md): close handshake, gom frame và restore.
- [Kiểm hai client](LIVE-DUEL-QA.md): lỗi C613 và bằng chứng browser.
- [Map](MAPS.md), [UI trước trận](PRE-MATCH-UI.md), [tiến độ](port-progress.json): phạm vi đã/chưa làm.

## 12. Đoạn copy sang chat SA & DevOps game

> Nhờ lập phương án và triển khai beta đầu Bang Bang Rebirth bằng server miễn phí, không phát sinh phí. Repo duck624/bangbang-rebirth-by-duck, nhánh fix/result-return-flow; runtime baseline dcc335e. Đọc docs/SA-DEVOPS-HANDOFF.md trước. Stack C#/.NET10 + PostgreSQL16 + JavaScript HTML5/WebSocket GATE, một instance. Asset client khoảng3GB và catalog khoảng55MB không nằm Git, cần nhận gói sạch riêng. Phòng/trận ở RAM, restart mất trận; profile/receipt/key ring phải lưu bền vững. Cần xử lý trusted forwarded headers, HTTPS/Origin/cookie, DB readiness, backup, quota0đ và test hai máy khác mạng. Đã kiểm native/PG và hai client trên cùng máy; chưa nghiệm thu Linux cloud/Internet/load/PvE/AI. Không upload secrets/database/backup cá nhân, không tự di chuyển account thật lên cloud hoặc bật dịch vụ tính phí. Hãy chốt cấu hình và tiêu chí nghiệm thu trước khi mở beta.
