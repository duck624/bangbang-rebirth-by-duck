# Công cụ full skin theo phiên bản phát hành

Công cụ điều phối từ gói SA `bangbang-full-skins-d6f831b` nay được quản lý tại `deploy/grant-full-skins.py`. Giữ quy trình backup/maintenance/stop/transaction/restart và CLI C# có sẵn; không sửa SQL profile bằng tay. Chỉ dành cho người vận hành VPS Linux, Python 3.10+, Docker Compose project `deploy`, repo `/srv/bangbang/repo`. Không chạy trong bước chuẩn bị gói ở máy dev.

Phiên bản không còn ghi cứng SHA cũ trong script. `bundle-manifest.json` của **gói được dựng từ commit đã chốt** ghi full SHA, hash toàn bộ script/README/DLL. Wrapper kiểm checksum, Git HEAD của VPS, OCI revision của app và manifest asset thực sự bind vào app phải khớp full SHA này. Nếu lệch, dừng trước maintenance hoặc DB. Không dùng cách sửa SHA bằng tay/bỏ guard để vượt kiểm tra. Hash dùng kiểm tính toàn vẹn/truyền file, không thay chữ ký nhà phát hành.

Gói phát sinh bởi:

```powershell
.\tools\Prepare-BetaRelease.ps1 -OutputDir 'D:\source game\BangBang-CSharp\artifacts\beta-<sha>'
```

Từ thư mục release, chuyển `bangbang-full-skins-<sha12>.tar.gz` và `.sha256` cho người vận hành. Giải nén **ngoài repo**, không chép DB, `.env` hoặc asset vào gói tool. Giữ nguyên các file trong bundle để kiểm checksum. .NET 10 runtime đã có trong image app; CLI publish sẵn không cần SDK/restore trên VPS.

Người vận hành xác minh hash rồi tự chạy trên VPS qua SSH tương tác:

```sh
sha256sum -c bangbang-full-skins-<sha12>.tar.gz.sha256
tar -xzf bangbang-full-skins-<sha12>.tar.gz
python3 /srv/bangbang/bangbang-full-skins-<sha12>/grant-full-skins.py
```

Script hỏi username của **một tài khoản đã đăng nhập và khởi tạo profile**, không hỏi mật khẩu. Khi server chưa maintenance và `safeToStop=true`, tool backup DB+keys một lần, dừng app, cấp skin qua transaction/revision/receipt của CLI, xác nhận worker dừng rồi mở app, chờ healthcheck và tắt maintenance. Caddy/PostgreSQL vẫn chạy; người ở sảnh sẽ mất kết nối khi app dừng. Healthcheck hiện là liveness; người vận hành kiểm thêm `/health/ready` sau đó theo runbook.

323 ngoại hình canonical đang được catalog hỗ trợ; giữ skin vĩnh viễn đã có, tiền, trang bị, tiến trình và tài khoản khác. Không tự mặc skin. Chạy lại không cấp trùng item vĩnh viễn nhưng CLI vẫn ghi receipt/tăng revision. Không gọi đó là retry hoàn toàn không ghi dữ liệu. Khi timeout/lỗi không tự retry grant; nếu chưa xác nhận worker dừng thì giữ app dừng, tránh ghi đồng thời. Mất điện/SIGKILL/Docker lỗi vẫn cần xử lý thủ công. Backup phải được SA diễn tập restore riêng.

Đợt này chưa làm cấp nhiều tài khoản trong một lượt. Không cấp thử vào tài khoản cá nhân/VPS. Kiểm điều phối bằng mock và kiểm CLI bằng DB SQLite giả riêng không thay kiểm PostgreSQL/Docker thực tế của SA.
