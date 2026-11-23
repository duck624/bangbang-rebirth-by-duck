# Tiếng Việt

Yêu cầu của người dùng: chữ Trung trong giao diện và source mới phải chuyển sang tiếng Việt. Không thay ID, numeric formula hoặc khóa giao thức vì dịch văn bản.

Importer dùng `m81331_locale_catalog.json` và các bảng Gettext MO tiếng Việt trong source đã có. Các mục dịch đã kiểm thêm được lưu bằng hash nguồn → văn bản Việt trong `tools/BangBang.Migration/vietnamese-reviewed.json`; không nhúng literal Trung vào C#.

Sáu chuỗi skill còn thiếu ở bảngSkillTemplate được dịch bổ sung, giữ macro số/chỉ số và không thay công thức thực thi. Tên và mô tả skill có bản dịch không có nghĩa logic skill đã port.

Văn bản chưa có bản dịch không bị dịch đoán hoặc để rơi về tiếng Trung. Trong các bảng tham chiếu chưa chạy ởM1, nó được ghi rõ `Chưa có bản dịch tiếng Việt (mục…)`. `content/localization-todo.json` giữ filename,ordinal,field,SHA256 để tra nguyên văn trong DBPython gốc còn nguyên. Đây là **các mục chờ dịch**, không gọi là “đã dịch hoàn chỉnh”. Những phần lớn như sự kiện/nhiệm vụ/vật phẩm chưa được bật trong C#M1.

Các bảng tĩnh xuất ra không còn là bản raw byte-for-byte ở các field chữ: đã được bản địa hóa. Giá trị ID/số giữ nguyên. Khi đối chiếu source, dùng bảng nguồnreadonly và manifest, không dùng bản địa hóa để chứng minh nguyên văn. Metadata/art tham chiếu được giữ để port tiếp; icon hoặc ảnh có chữ ghép sẵn cần kiểm ảnh riêng, chưa được chứng nhận là đã dịch hết.

Kiểm tra tự động: scan Unicode Han trong string của JSON đã xuất và C#/JS/HTML/CSS/Markdown của source mới; kiểm catalog không có `Chưa có bản dịch` ở các tank/skill đang xuất hiện trong preview. Tệp runtimebuild/asset nhị phân không dùng scan text để phán đoán chữ vẽ trong ảnh.
