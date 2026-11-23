# PostgreSQL — Bang Bang Rebirth

Nhánh `feat/postgresql-storage`, phát triển từ giao diện `1337c21`. Đây là thay đổi lưu trữ, không viết lại giao diện hoặc combat.

## Quy tắc giữ dữ liệu

Giữ đủ 6 bảng: `users`, `profiles`, `player_ids`, `game_profiles`, `game_receipts`, `game_grants`. Mật khẩu PBKDF2 không đổi; ID tài khoản, UUID của tank/vật phẩm, tiền, EXP/cường hóa, skin/halo, túi, tinh thể, trợ thủ, cờ nhận quà, thiết lập và lựa chọn phòng nằm nguyên trong JSON. JSON và ngày lịch sử được lưu dưới dạng text để không tự đổi kiểu số hoặc chuẩn hóa lại dữ liệu khi chuyển. Username và mã thao tác dùng collation C, giữ phân biệt hoa/thường như SQLite.

`TransactionalPlayerProfiles` giữ một bản quy tắc dùng chung giữa SQLite và PostgreSQL. SQLite vẫn dùng BEGIN IMMEDIATE. PostgreSQL dùng READ COMMITTED và khóa dòng `profiles` của chủ tài khoản bằng FOR UPDATE trước khi đọc revision/state/receipt. Đây cũng là điểm khóa cho tài khoản chưa có game_profiles, tránh tạo hai bộ starter. Các tài khoản khác nhau không dùng khóa ghi toàn DB. Riêng tạo hồ sơ đầu tiên và đổi tên dùng thêm advisory lock theo transaction cho không gian tên, giữ đúng phép so sánh .NET Unicode/OrdinalIgnoreCase.

Ví/vật phẩm, revision, lựa chọn tank và receipt được ghi chung transaction. Cùng operation ID và fingerprint trả replay, không chạy mutate/RNG lại; cùng ID khác nội dung bị từ chối. Yêu cầu revision cũ bị trả conflict. Lỗi giữa chừng rollback cả tiền/đồ/receipt. Không có vòng tự retry toàn bộ mutation có RNG hoặc tự fallback sang SQLite khi PostgreSQL lỗi.

Khóa mới không được đưa vào domain; không có truy vấn DB thêm trong mỗi tick chiến đấu. Thư viện Npgsql10.0.4 được khóa trong NuGet lockfiles.

## PostgreSQL cục bộ

Cụm dành riêng cho game dùng PostgreSQL16 đã có trên máy, tại `data/postgres`, chỉ nghe `127.0.0.1:55432`. Không thay cụm5432 hoặc DB của ứng dụng khác. Tài khoản runtime `bb_game` không có quyền superuser/CREATEDB/CREATEROLE. Bootstrap dùng tài khoản riêng, mật khẩu ngẫu nhiên; SCRAM được bật từ initdb. Thư mục data/cluster và file quản lý/cấu hình trong `data/postgres-local` có ACL riêng cho Windows user hiện tại và SYSTEM; toàn bộ `data/` bị loại khỏi Git và không được phục vụ qua web.

- Máy này đã có cụm riêng. Chạy game bằng `Start-Dev.ps1` hoặc launcher cũ; launcher kiểm tra và khởi động cụm local trước.
- Máy mới có PostgreSQL16 binaries: chạy `tools/Initialize-LocalPostgres.ps1`. Script từ chối ghi đè cluster lạ. Nếu provisioning bị ngắt giữa chừng, kiểm tra log và sửa có chọn lọc, không xóa/reset cluster.
- Cấu hình local: `data/postgres-local/database.local.json`, không chia sẻ file này. Server đọc sau DataRoot, rồi environment/CLI có quyền override. Provider không được nhận biết hoặc thiếu connection string làm startup thất bại.
- Dùng PostgreSQL quản lý riêng/Linux: đặt `BangBang__Storage__Provider=Postgres` và `ConnectionStrings__BangBangDatabase` trong môi trường server. Không đặt mật khẩu trên dòng lệnh hoặc frontend. Giữ mã hóa/xác thực chứng chỉ phù hợp khi DB không ở localhost.
- Trường hợp không có cấu hình local hoặc override, SQLite vẫn có thể chạy để phát triển/kiểm tra; không phải cơ chế failover tự động.

## Chuyển dữ liệu

`tools/Migrate-Postgres.ps1` yêu cầu server game đã tắt. Công cụ C# giữ khóa ghi SQLite cho đến khi công bố cấu hình mới, tạo snapshot bằng SQLite Backup API (gồm dữ liệu WAL), kiểm integrity/FK/schema và từ chối bảng/cột lạ. Import chỉ vào PostgreSQL đích rỗng; giữ nguyên ID và đặt sequence sau cả high-water mark lịch sử của SQLite.

Mỗi bảng được đối chiếu số dòng và SHA256 của toàn bộ nội dung, gồm hash mật khẩu/JSON/receipt. Import và marker hoàn thành nằm trong một transaction. Chạy lại cùng dataset không import/cộng tiền lần nữa; dataset khác trên DB đã có dữ liệu bị từ chối. Trước khi đổi mặc định: đối chiếu lại nguồn đang được khóa và tạo pg_dump. Sau cùng mới atomically publish file cấu hình.

Bản SQLite cũ vẫn giữ tại `data/bangbang-csharp.sqlite3`. Các snapshot SQLite, keys, PostgreSQL dump và báo cáo chỉ chứa số dòng/hash nằm dưới `data/postgres-local/backups/cutover-*`. Không gửi thư mục data hoặc backup cho bạn bè/GitHub.

**Sau khi game ghi dữ liệu mới vào PostgreSQL, không tự đổi về SQLite cũ:** SQLite lúc đó chỉ là mốc trước chuyển và sẽ thiếu tiến trình mới. Muốn quay lại phải xuất/đối chiếu dữ liệu mới trước. Giữ lại dump cùng khóa DataProtection và cấu hình riêng để phục hồi.

## Kiểm tra và phạm vi

Bằng chứng: 93 ca PostgreSQL PASS tại `.run/postgres-db87461b6f2349cebc3babb3d3a097e1/postgres-checks.log`; 1.965 ca offline SQLite/source PASS `.run/postgres-final-check.log`; lượt Smoke PostgreSQL `.run/smoke-80adc45a6b1546e3a16e5f94fdb4a493` qua 2.015 C#/HTTP, DOM UI/account/portrait và 89 trận/91kit, nhưng dừng tại map1 GATE1006. Lượt native-map tách riêng `.run/postgres-native-only/maps-diagnostic.log` qua 23 vòng/22map (exit0). Không gọi cả lượt Smoke đầu là PASS hoặc coi retry là sửa lỗi mạng. CLI cấp tiền được kiểm dùng PostgreSQL và idempotent, không tạo SQLite phụ: `.run/postgres-cli-check.log`. Audit237module nguồn không đổi,142partial/95pending/0complete.

Dữ liệu thật đã được chuyển và kiểm lại sau startup: users2, profiles2, player_ids2, game_profiles2, game_receipts12, game_grants1. Snapshot/dump/keys/báo cáo nằm ở `data/postgres-local/backups/cutover-20261123-153027-e57f1130`; backup dump đọc được bằng pg_restore --list. `/health` xác nhận storage Postgres; các URL data/config thử trả404. Lệnh quản trị `grant-currency` đọc cùng lựa chọn provider/local config/environment; không tiếp tục ghi SQLite sau khi chuyển. `Protect-LocalData.ps1` dùng icacls chỉ thay DACL, tương thích PowerShell5.1 của launcher và không yêu cầu sửa audit ACL. Smoke/Test-Postgres phục hồi biến môi trường provider khi kết thúc, tránh vô tình để lần chạy sau chọn DB khác. Đã kiểm khởi động nguội bằng Windows PowerShell 5.1 qua chính Start-Dev.ps1: PostgreSQL đang tắt được tự bật, server báo Postgres, ba URL dữ liệu riêng trả404; bằng chứng `.run/postgres-windows-launcher-check.json`. Helper xác thực đúng database sau khi pg_ctl khởi động, thay vì phụ thuộc ExitCode có thể bị mất khi PowerShell5 bàn giao tiến trình nền.

 `tools/Test-Postgres.ps1` tạo DB `bb_test_<GUID>` riêng, chạy cùng bộ economy/profile của SQLite và các ca tranh chấp/rollback/migration. Chỉ xóa các DB thử do chính lượt chạy tạo khi PASS; giữ lại khi FAIL để điều tra. `tools/Smoke.ps1 -Postgres` kiểm HTTP, shop, original JS adapter và native trận/map trên PostgreSQL. SQLite vẫn phải qua kiểm tra hồi quy khi thay phần dùng chung.

Lỗi GATE1006 ở map1 đã xuất hiện trước thay đổi DB; kiểm thử phải ghi rõ lượt nào fail/rerun, không coi chuyển PostgreSQL là đã sửa lỗi mạng. Không có nghiệm thu Internet/nhiều phòng hoặc UI mới trong đợt lưu trữ.

Tham khảo thiết kế: [PostgreSQL16 locking](https://www.postgresql.org/docs/16/explicit-locking.html), [READ COMMITTED](https://www.postgresql.org/docs/16/transaction-iso.html), [sequence](https://www.postgresql.org/docs/16/functions-sequence.html), [Npgsql10](https://www.npgsql.org/doc/release-notes/10.0.html).

Nghiệm thu phiên sau đó đã qua **full Smoke PostgreSQL** trong một lượt, gồm restart server và đối soát giao dịch: xem [SESSION-LIFECYCLE.md](SESSION-LIFECYCLE.md). Các số liệu fail/rerun phía trên là lịch sử của chính đợt chuyển DB, được giữ nguyên để đối chiếu.
