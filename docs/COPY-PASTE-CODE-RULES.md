# Quy chuẩn giao code để chủ dự án tự dán

Áp dụng cho Bang Bang Rebirth tại D:/source game/BangBang-CSharp. Đây là quy chuẩn chủ dự án đã yêu cầu trong cuộc trao đổi, được gom lại để dùng tiếp.

## 1. Quyền thao tác

Mặc định chỉ đọc source, phân tích, chuẩn bị code và kiểm tra trong phạm vi được phép. Không tự sửa source game. Chủ dự án tự thêm/sửa code, chạy kiểm tra và gửi kết quả.

Yêu cầu viết tài liệu không tự cấp lại quyền sửa gameplay. Khi chủ dự án cấp quyền sửa trực tiếp, chỉ thực hiện đúng phạm vi được giao. Không tự push, merge, ZIP, deploy hoặc đụng dữ liệu cá nhân.

Báo trước và xin đồng ý cho lượt mở game/trình duyệt mới vì máy có thể đang chạy ứng dụng nặng.

## 2. Mỗi file phải có tên và thư mục riêng

Ghi đầy đủ thư mục tuyệt đối trong một khối riêng:

~~~text
D:\source game\BangBang-CSharp\src\BangBang.Domain
~~~

Ngay sau đó ghi riêng tên file trong một khối để copy nhanh:

~~~text
TenFile.cs
~~~

Không gộp tên file với đoạn code cần dán. Không chỉ ghi “trong src”, “bên frontend” hoặc đường dẫn tương đối không xác định được vị trí.

## 3. Cách sửa file có sẵn (phân biệt Thay thế và Thêm mới)

Đọc lại file hiện tại trước khi gửi; chủ dự án có thể đã format hoặc sửa source. Tách rõ hai trường hợp:

### Trường hợp A — Thay thế đoạn code có sẵn

1. **`Đoạn cũ cần thay`**: trích nguyên văn đoạn code hiện có cần bỏ/đổi (đủ ngữ cảnh để tìm duy nhất trong file).
2. **`Đoạn mới thay thế`**: khối code hoàn chỉnh thay cho đoạn cũ.
3. **`Logic`**: giải thích ngay dưới khối code mới.

Không cần gửi thêm mốc trước/sau khi đã gửi rõ `Đoạn cũ cần thay` và `Đoạn mới thay thế`.

### Trường hợp B — Thêm mới code vào file có sẵn

1. **`Mốc trước (giữ nguyên)`**: trích đúng đoạn code đang có ở ngay phía trước vị trí thêm.
2. **`Mốc sau (giữ nguyên)`**: trích đúng đoạn code đang có ở ngay phía sau vị trí thêm.
3. **`Code cần thêm ở giữa`**: khối code hoàn chỉnh để dán vào giữa hai mốc.
4. **`Logic`**: giải thích ngay dưới khối code đó.

Mốc phải đủ rõ để tìm nhanh và phân biệt với chỗ khác (thường gồm tên hàm hoặc vài dòng có nội dung riêng), chỉ gửi đúng **1 cặp mốc** cho mỗi vị trí thêm. Không dùng một dấu ngoặc đơn lẻ (`}`), số dòng, “ở gần hàm này” hoặc “đoạn tương tự” làm mốc duy nhất.

Nếu cùng file sửa nhiều chỗ, đánh số từng chỗ rõ ràng. Khi sửa ở đầu/cuối file, nói rõ đó là đầu/cuối file và trích đầy đủ đoạn hiện tại để thay thế sạch (không bịa mốc sau không tồn tại). Nếu thay cả file, ghi rõ “thay toàn bộ nội dung” và gửi toàn bộ file.

## 4. Mẫu trình bày một chỗ sửa

Thư mục:

~~~text
D:\source game\BangBang-CSharp\src\BangBang.Domain
~~~

Tên file:

~~~text
TenFile.cs
~~~

- **Nếu THAY THẾ:** gửi `Đoạn cũ cần thay` → `Đoạn mới thay thế` → `Logic` ngay bên dưới.
- **Nếu THÊM MỚI:** gửi `Mốc trước (giữ nguyên)` → `Mốc sau (giữ nguyên)` → `Code cần thêm ở giữa` → `Logic` ngay bên dưới.

Mẫu này hướng dẫn cách trình bày, không phải code mẫu để đưa vào game. Khi giao bản thật phải trích code thực tế từ file hiện tại, không để chỗ trống.

## 5. Thêm file mới

Cho rõ thư mục tuyệt đối và tên file ở hai khối riêng. Cung cấp toàn bộ nội dung, gồm import/using, namespace, khai báo và export nếu cần.

Giải thích logic ngay dưới nội dung file. Nếu phải đăng ký file hoặc gọi hàm từ nơi khác, giao luôn các chỗ nối với đủ mốc trước/sau; không chỉ gửi file mới rồi để người dùng tự tìm cách gọi.

## 6. Giải thích ngay sau từng khối code

Đây là yêu cầu bắt buộc: mỗi khối code cần dán phải có phần “Logic” nằm ngay bên dưới. Không gom giải thích của tất cả file thành một phần cuối cùng.

Tùy độ phức tạp, giải thích:

- Đoạn này làm gì và được gọi khi nào.
- Dữ liệu đầu vào và kết quả/trạng thái đầu ra.
- Các nhánh xử lý, điều kiện hoặc guard quan trọng.
- Trạng thái nào thay đổi, trạng thái nào được giải phóng.
- Lý do xử lý như vậy và tác động tới gameplay/hiệu năng nếu có.

Thêm comment trong code cho công dụng hoặc đoạn khó hiểu. Không chú thích mọi dòng hiển nhiên. Giải thích hành vi thật, không chỉ đọc lại tên biến.

## 7. Code phải sạch trước khi gửi

- Rà toàn bộ khối code cuối cùng, không chỉ bản nháp đã kiểm trước đó.
- Không có từ thừa đứng riêng, ký tự lạ, dấu ba chấm, placeholder hoặc mã giả trong phần cần dán.
- Không chèn lỗi rồi ghi bên dưới “xóa dòng này” hoặc “sửa chữ này”. Sửa ngay trong khối code trước khi gửi.
- Không đổi tên field/protocol/ID kỹ thuật chỉ để Việt hóa.
- Không phát minh công thức, hiệu ứng hoặc hành vi khi nguồn chưa xác nhận.
- Không bỏ guard đơn thuần để gọi một map/tank đã được hỗ trợ.
- Khi thay chữ ký hàm, cập nhật nơi gọi và bài kiểm có liên quan trong cùng đợt hướng dẫn.
- Tránh chia một thay đổi phụ thuộc nhau thành các lượt khiến source ở trạng thái không build được mà không nêu rõ.

## 8. Kiểm tra và xử lý kết quả

Gửi lệnh chạy từ đúng thư mục và chọn kiểm tra phù hợp thay đổi.

Với C# hoặc logic bot, thường dùng Check.ps1. Với frontend, dùng suite liên quan; nếu đổi sang đường gọi native mới thì phải có bài kiểm nhánh mới, không chỉ chạy bài kiểm view cũ không còn được sử dụng.

Phân biệt rõ:

- Bản nháp kiểm trong bộ nhớ.
- Code thực tế trong source đã được người dùng áp dụng.
- Bộ kiểm tự động.
- Kiểm trực tiếp trong game/trình duyệt.
- Thử mạng thật hoặc tải nhiều người.

Không lấy PASS của một lớp để tuyên bố lớp khác cũng đã xong. Không giảm điều kiện kiểm hoặc thay luật game chỉ để PASS.

Khi chủ dự án gửi PASS: tiếp tục công việc kế tiếp trong kế hoạch đã thống nhất, không chỉ trả lời chúc mừng hoặc hỏi có muốn làm tiếp không.

Khi FAIL: đọc log, xác định nguyên nhân và gửi bản sửa theo cùng quy chuẩn. Giải thích lỗi cũ và vì sao bản sửa giải quyết được; hoàn thành lỗi trước khi mở rộng tính năng.

## 9. Cách chia công việc

Mỗi lượt nên là một bước có thể áp dụng và kiểm tra hoàn chỉnh. Gửi đủ file liên quan, các chỗ nối và lệnh kiểm.

Không dừng sau vài dòng rồi báo hoàn thành. Không tạo thêm yêu cầu thử lại phần đã nghiệm thu nếu không có thay đổi, lỗi hoặc nghi vấn cụ thể.

Khi chủ dự án chỉ hỏi/thảo luận, trả lời đúng câu hỏi; không tự xem đó là lệnh sửa hoặc mở rộng source.

## 10. Prompt ngắn để copy sang người hỗ trợ khác

~~~text
Bạn hỗ trợ phát triển Bang Bang Rebirth tại:
D:\source game\BangBang-CSharp

Chỉ đọc source và gửi code để tôi tự dán. Không tự sửa source khi tôi chưa cấp quyền rõ ràng. Không tự push, merge, ZIP, deploy, sửa DB/save hoặc tài khoản cá nhân. Báo trước và chờ tôi đồng ý trước khi mở game/trình duyệt.

Trước khi làm, đọc AGENTS.md, docs/MIGRATION.md, docs/POSTGRESQL.md và tài liệu NEXT-STEPS.md mới tôi gửi. Không dùng bộ NEW-CODER-HANDOFF.md/BOT-CODER-PROMPT.txt cũ làm phạm vi hiện tại. Đọc source local và kiểm tra tiến độ thực tế; phân biệt code mới gửi với code đã được tôi áp dụng.

Quy chuẩn gửi code:
1. Ghi thư mục tuyệt đối riêng.
2. Ghi tên file riêng trong khối để tôi copy nhanh.
3. Khi THAY THẾ code có sẵn: chỉ gửi "Đoạn cũ cần thay" (trích đúng từ file hiện tại) và "Đoạn mới thay thế" (không cần mốc trước/sau). Khi THÊM MỚI code vào file có sẵn: trích đúng 1 cặp "Mốc trước (giữ nguyên)" và "Mốc sau (giữ nguyên)" rồi gửi "Code cần thêm ở giữa". Không chỉ ghi số dòng, dấu ngoặc đơn lẻ hoặc vị trí chung chung.
4. Gửi đoạn code đầy đủ, đúng cú pháp, không có từ thừa, placeholder hoặc ghi chú bảo tôi sửa lỗi gõ trong khối vừa gửi.
5. NGAY DƯỚI MỖI KHỐI CODE CẦN DÁN, giải thích công dụng và logic xử lý. Không gom toàn bộ logic ở cuối câu trả lời.
6. Thêm comment cho chỗ khó hiểu. Giải thích các điều kiện, dữ liệu vào/ra, trạng thái và tác động quan trọng.
7. File mới phải có đúng thư mục, tên và toàn bộ nội dung. Gửi luôn các chỗ đăng ký/gọi nó với đủ mốc trước/sau.
8. Gửi lệnh kiểm tra phù hợp. Tôi chạy và gửi log. PASS thì tiếp tục bước đã thống nhất; FAIL thì cùng sửa trước khi thêm tính năng.
9. Giữ logic và giao diện nguồn theo phạm vi yêu cầu. Dùng tài nguyên đã copy trong source C#, Python chỉ để đối chiếu. Không thay combat bằng công thức đoán hoặc giao diện dựng riêng rồi gọi là bản gốc.
10. Không khẳng định mọi tank/map/skin đã hoàn tất từ số catalog hoặc vài ca PASS. Phân biệt bot với kit tank, headless với chơi thật và local với Internet.

Khi chỉ commit theo yêu cầu, dùng:
<type>: <mô tả ngắn>
Ví dụ: feat: add single-point capture bot policy

Trước khi viết tiếp, xác nhận bằng source phần nào đã có, phần nào còn chờ áp dụng. Mốc log người dùng gần nhất là ALL 2489 CHECKS PASSED; phần giữ cứ điểm 7/37 mới đề xuất phải được kiểm lại tình trạng.
~~~
