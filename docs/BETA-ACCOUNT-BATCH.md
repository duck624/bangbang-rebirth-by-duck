# Tạo một lượt 5 tài khoản beta qua SSH

Script: `deploy/create-beta-accounts.py`. Nhánh `feat/beta-account-batch`, tách từ main `a2117681885974876e71a4241e38951281dc3af7`. Đây là công cụ quản trị do SA/chủ máy chạy khi cần; chưa chạy tạo tài khoản trên production.

## Cách chạy

Yêu cầu: Linux, Python 3.10+, Docker Compose v2, quyền truy cập Docker local và đọc thư mục deploy hiện hành. App phải đang chạy đúng một container, có Bash/coreutils và `BangBang__AdminKey` tối thiểu 16 ký tự **đã cấu hình trong container**. Đăng ký public tiếp tục `BangBang__Beta__AllowRegistration=false`; Caddy tiếp tục chặn `/api/admin*`.

Sau khi lấy script đã được review về máy qua quy trình bàn giao, chạy **một lần** trên SSH:

```sh
sudo python3 /srv/bangbang/repo/deploy/create-beta-accounts.py \
  --deploy-dir /srv/bangbang/repo/deploy \
  --project-name deploy \
  --output-dir /srv/bangbang/private/beta-accounts
```

Nếu script được chuyển riêng, thay đường dẫn script ở lệnh trên bằng vị trí thực tế; deploy-dir vẫn trỏ deployment đang chạy. Không cần checkout code game mới, build image, restart, maintenance hoặc sửa.env để chạy công cụ này trên bản đã có endpoint nội bộ. Không chạy `docker compose up` hoặc script cấp skin.

Không nhập username/password/admin key ở command line. Script tự sinh đúng 5 slot, username `tk_` + 8 ký tự hex ngẫu nhiên; từng mật khẩu riêng 32 ký tự ASCII từ `secrets.token_urlsafe(24)` (192 bit ngẫu nhiên). Chỉ có username dùng dấu `_`, không dùng `-`. Không cần cài thêm thư viện pip.

## Output và quyền truy cập

Khi bắt đầu, stdout chỉ có **một đường dẫn tuyệt đối** dạng:

```text
/srv/bangbang/private/beta-accounts/batch-<ngẫu-nhiên>/credentials.json
```

Đây là file chứa mật khẩu thật; không đẩy lên Git, gửi vào log/ticket hoặc đặt trong webroot. Mở/tải file bằng quyền quản trị qua SSH/SFTP và chỉ gửi riêng từng tài khoản cho đúng người nhận. Không dùng `cat` trong terminal đang ghi transcript hoặc stream.

- Thư mục output gốc và thư mục batch mới: quyền 700, chủ sở hữu là tài khoản chạy script.
- File credentials: quyền 600. Mỗi lần ghi dùng file tạm 600 + atomic replace + fsync; mỗi lần chạy tạo thư mục batch mới, không ghi đè file cũ.
- Nếu output đã tồn tại với quyền rộng, script từ chối; không tự chmod thư mục có sẵn. SA cần chọn thư mục mới/đúng quyền do mình sở hữu.
- Từ chối output trong repo, deploy-root, các mount app đã inspect (gồm asset/persistent), webroot thông dụng hoặc đường có symlink/cha cho người khác ghi. Output mặc định nằm ngoài repo/webroot.
- Lỗi trước khi có file: exit2, không có request tạo tài khoản và không in raw error. Kiểm prerequisite/path/quyền/Compose mà không bật trace hoặc in.env. Tùy biến webroot riêng không phải app mount phải được SA loại trừ khi chọn output.

Kiểm quyền mà không in mật khẩu:

```sh
sudo stat -c '%a %U %n' /srv/bangbang/private/beta-accounts
# Thay bằng đường dẫn chính xác script vừa trả về:
sudo stat -c '%a %U %n' /srv/bangbang/private/beta-accounts/batch-<id>/credentials.json
```

Mẫu `batch-<id>` là placeholder, phải thay bằng tên thật; không chạy nguyên mẫu này.

## Đọc kết quả và lỗi một phần

File JSON có `requested=5`, `created`, trạng thái cả lượt và 5 dòng `accounts`. Mỗi dòng có `slot`, `username`, `password`, `status`, lịch sử `attempts` và `reason` khi cần. Lịch sử chỉ lưu username/HTTPstatus; không giữ mật khẩu của tên trùng đã bỏ.

| Trạng thái dòng | Ý nghĩa |
| --- | --- |
| `created` | Endpoint trả 201 xác nhận tạo thành công. Dùng password ở đúng dòng này. |
| `failed` | Đã có phản hồi từ chối rõ (ví dụ409 hết số lần thử,400/401/403/404/405/429). |
| `unknown` | Timeout/mất phản hồi/HTTPkhông xác nhận: tài khoản có thể đã tạo. Giữ nguyên file để đối chiếu; script không tự POST lại tên đó hoặc cấp bù. |
| `skipped` | Chưa gửi request vì lượt đã dừng. |
| `in_flight` | Nếu process bị SIGKILL/máy tắt giữa chừng, xem như chưa xác định; credentials đã ghi trước khi POST. |

Exit 0: đủ 5 tài khoản `created`. Exit 1: lượt chưa đủ 5; xem từng dòng trong file. Exit 2: lỗi preflight/IO ngoài vòng xử lý; nếu đã có đường dẫn thì giữ file và xem trạng thái cuối. Khi IO bị lỗi sau khi request đã gửi, bản file đã ghi trước đó là căn cứ; không suy ra tài khoản chưa tạo từ exitcode.

Khi409, sinh username/password khác và thử lại tối đa 20 lần/slot. Chỉ 409 mới tự thử tên mới. HTTP từ chối/quyền sai hoặc phản hồi không chắc chắn sẽ dừng các slot còn lại. Không xóa/đổi mật khẩu tài khoản đã tồn tại, không rollback các tài khoản đã tạo thành công.

**Chạy lại script sẽ tạo một batch mới**, không tiếp tục batch trước. Không chạy lại ngay chỉ để bù lỗi `unknown`; SA đối chiếu tài khoản đã tồn tại trước, tránh cấp dư. Không có chức năng reset password/resume/xóa account trong công cụ này.

## Cách xử lý và bảo vệ mật khẩu

1. Chọn đúng deployment từ Compose `.env`, bỏ caller override `COMPOSE_*`, `DOCKER_*`/các key trong.env. Kết nối Docker Unix socket local, lấy đúng một app đang chạy, chốt containerID cho cả batch. Không tự tạo/start/restart container.
2. Ghi credentials và `in_flight` vào file riêng **trước mỗi POST**. Username/password chỉ đi qua stdin của `docker exec -i`, không vào argv, shell history hay host environment.
3. Bash cố định trong container lấy key từ environment hiện có và POST `http://127.0.0.1:5091/api/admin/accounts`; không qua Caddy/publicAPI. Key không được đọc/trả về host.
4. Endpoint giữ nguyên kiểm direct-loopback +key và dùng `AccountService.RegisterAsync`/`PasswordService` hiện có (PBKDF2-SHA512/210.000, salt riêng), không có hàm hash mới, SQL trực tiếp hoặc mở đăng ký public.
5. Exec stdout chỉ chứa HTTPstatus; stderr/body được capture/suppress, không relay ra terminal. Không attach primary app stdout và không chạy `docker logs`. App hiện có log username/thành công/thất bại, không log password/key/requestbody.

Không bật `set -x`, debug HTTP/body logging hoặc session-recording chứa file credentials. Quyền700/600 là bảo vệ file trên máy, không phải mã hóa file. Script tắt core dump cho process host; không sửa chính sách log hay cấu hình production.

## Kiểm thử và phạm vi

Lệnh logic không dùng Docker/API thật:

```sh
python3 -B tests/beta-account-batch.test.py
```

Trên Linux, bộ này chạy cả quyền file POSIX thật và CLI với Docker giả (bao gồm stderr giả có credentials để kiểm không bị relay). Trên Windows hai ca POSIX được skip có nhãn, không giả lập chmod để gọi là LinuxPASS.

Kiểm API thật local, dữ liệu SQLite/key ngẫu nhiên riêng, app test riêng:

```powershell
dotnet build src/BangBang.Server/BangBang.Server.csproj --no-restore -m:1 --output .run/beta-account-batch-server-bin
python -B tests/beta-account-batch-live.test.py .run/beta-account-batch-server-bin/BangBang.Server.dll
```

Live test chạy cùng Bash HTTP exchange, thay bridge Docker bằng subprocess Bash local tới port test riêng. Kiểm 201/409 thật, đúng 5 account, PBKDF2/salt/login, tài khoản cũ không đổi, public 403, không cookie từ admin create, cùng app PID và password/key không trong app log. Test dừng **chỉ app test do nó tạo** và xóa dữ liệu thử; không dừng app dev hay production.

Chưa nghiệm thu batch qua Docker → app thực tế trên VPS/PostgreSQL; test Linux dùng image có sẵn, root filesystem read-only, network none và tmpfs thử, không volume DB/game thật. Không thay code runtime C#, schema/DB, FE, asset, env hoặc full-skin tool. Chỉ khi SA chủ động chạy trên VPS, endpoint mới tạo 5 user mới bằng cơ chế hiện có.

Kết quả local ngày 29/11/2026: 16/16 ca Linux PASS (không skip); kiểm API/Bash thật với dữ liệu riêng PASS; build server 0 warning/error. Log: `.run/beta-account-batch-posix.log`, `.run/beta-account-batch-live.log`, `.run/beta-account-batch-build.log`. Windows chạy cùng suite: 14 PASS, 2 ca POSIX skip có nhãn. `tools/Check.ps1` đạt **30.434 checks PASS**, build 0 warning/error tại `.run/beta-account-batch-full-check.log`. Hai bộ operator cũ cũng PASS: 11 test release/performance và 13 ca orchestration full skin (mock, không cấp đồ). Không chạy lại toàn bộ Smoke HTTP/91-kit trong đợt tools-only này; endpoint/Bash đã được kiểm riêng như trên. Không gọi các log này là nghiệm thu production.
