# Icon kỹ năng đổi nhánh — 28/11/2026

Nhánh `fix/skill-recast-icons`, nền `f2410ea`. Chỉ sửa phần hiển thị icon trong lớp tích hợp C#, không sửa Python hoặc client nguồn được ghim SHA.

## Nguyên nhân và cách sửa

Danh mục HUD sau khi ghép các bản bổ sung có 63 bản ghi mang ảnh thật trong `skill.asset`, nhưng bảng `resources[skill.logical]` bị thiếu hoặc vẫn trỏ ảnh cũ. Bộ chọn icon gốc tra theo `logical` nên không tìm được ảnh. Sasuke Space đổi sang 368320 là trường hợp này; Ghost Rider skin Space 623301 cũng vậy. Đây là lỗi nối dữ liệu hiển thị, không phải mất toàn bộ ảnh kỹ năng.

`src/BangBang.Server/wwwroot/html5/csharp_skill_icons.js` chạy sau loader HUD trận và menu đã ghép xong dữ liệu, nối lại đường tra đến descriptor cuối cùng. Bọc loader một lần; dùng WeakMap để không duyệt lại hàng nghìn dòng khi chuẩn bị gói tin tiếp theo. Chỉ ghi `logical`, `szIconPath1`, `asset` và bảng đường tra tài nguyên. Giữ nguyên ID skill, cooldown, lượt dùng, tên, sát thương, cách kích hoạt và quyền sở hữu skin.

18 nhánh chưa có icon riêng dùng lại icon nguồn của cùng ô kỹ năng. Đây là phương án giữ ô có hình, **không phải 18 ảnh mới được tìm thấy hoặc thiết kế**. Nếu nguồn bổ sung ảnh riêng hợp lệ sau này, loader ưu tiên ảnh riêng. Cấu hình ở `csharp_skill_icons.json`:

| Tank | ID nhánh → ID icon nguồn |
| --- | --- |
| Thiên Thần | 336601→336201; 336701→336301; 336501→336101 |
| Baymax, gồm skin | 347421→347401; 453421→453401 |
| Thủy Tinh skin | 478501→478201 |
| Natsu skin | 603501→603201; 603601→603301 |
| Sasuke, gồm skin | 368410→368401; 608410→608401 |
| Lạc Long Quân, gồm skin | 387231→387201; 609231→609201; 387321/387331→387301; 609321/609331→609301 |
| Hoa Mộc Lan, gồm skin | 374411→374401; 674411→674401 |

Không gán icon cho đạn, buff, hiệu ứng nội bộ hoặc ô Q chưa có skill. Không tạo ảnh thay thế theo tên gần giống. Con số 63 là số bản ghi đường tra cần sửa, không phải 63 tank hoặc 63 chiêu đang chơi bị thiếu.

## Phạm vi kiểm tra

- 91 tank nền; 323 ngoại hình được danh mục hiện tại đánh dấu sẵn sàng; 101 bảng ánh xạ hiệu ứng skin.
- 1.483 trường hợp ô skill/nhánh theo Status và ánh xạ skin. Dùng reducer `skillCooldown`/`skillChanged` và selector HUD thật; kiểm ID, endTime, count và trạng thái chưa được dùng không đổi.
- 672 file icon nguồn duy nhất: byte count/SHA khớp. Kiểm ảnh riêng bằng Pillow: đọc được tất cả, kích thước đúng, có nội dung alpha.
- Kiểm loader trận/menu thật, cài hook hai lần không lồng nhau, danh mục đã sửa không bị dựng lại, cấu hình lỗi không ghi nửa chừng, gọi lại không đổi kết quả.
- Các placeholder 1×1 nội bộ vẫn giữ nguyên; không tính chúng thành kỹ năng hiển thị thiếu icon.

`docs/skill-icon-audit.json` chứa danh sách trường hợp, nguồn lớp tank và SHA. Nếu lớp tank đổi, kiểm thử yêu cầu rà lại `Slots`, `Status`/`SkillId`/`Skill`/`Id` và cập nhật đúng nhánh trong audit; không chỉ thay SHA cho hết lỗi. Danh mục mới cần kiểm riêng đường ánh xạ skin và ảnh thật. Audit này không chứng nhận gameplay đầy đủ của mọi skin.

## Kết quả thực tế

Full `tools/Smoke.ps1` PASS tại `.run/smoke-701753e1bd094c02a2e5e0c31fbf8cce`: 2.837 kiểm tra C#, hai build 0 warning/error, bộ UI/account/portrait/icon/restart/session, 89 vòng trận tank gốc và 23 vòng map (bao gồm các lượt lặp/guard có sẵn trong runner). Test icon mới đã được nối vào Smoke. Provider SQLite với dữ liệu thử riêng; không chuyển DB thật về SQLite, không gọi đây là lượt kiểm PostgreSQL mới.

Kiểm trình duyệt bằng tài khoản thử trên backend loopback riêng:

- Phòng 255778: Sasuke vào trận Robo, Space Susanoo→Mũi Tên Indra (368320), ảnh nguồn 50×50 tải thành công; dùng tiếp trở về Susanoo đang hồi vẫn có hình. Đã quan sát ảnh HUD trực tiếp.
- Phòng 152804: Ghost Rider nền vào trận, icon R/E/Space đều tải 50×50. Lần thử Space chưa chọn được mục tiêu hợp lệ, nên **không nghiệm thu cast/recast Ghost Rider hoặc skin 623301 qua trình duyệt**. Các ID skin nằm trong kiểm tự động ở trên.
- Không thấy console error trong phiên thử. Rời trận, đăng xuất, đóng tab, khôi phục viewport và dừng đúng backend thử; dữ liệu cá nhân không dùng.
- Ghi nhận ngoài phạm vi: tại phòng thử 450581, nút thêm bot trực tiếp tạo Captain rồi bị chính sách bot cấp 6 chặn ở bước chốt. Không chỉnh quy tắc để vượt kiểm tra; tạo phòng mới với Zoro cấp 6 đã vào trận được. Cần rà luồng thêm bot riêng nếu tiếp tục xử lý lỗi này.

## Chạy lại và triển khai

```powershell
node --experimental-vm-modules .\tests\skill-icons.test.mjs .
.\tools\Smoke.ps1
```

Thay đổi FE override và kiểm thử/tài liệu. Không đổi DB/schema, backend gameplay, biến VPS hay byte asset/vendor. Khi SA & DevOps triển khai bản này, cần mang theo hai file `csharp_skill_icons.js`/`.json` và `app.js` đã cập nhật trong publish output; tải lại trang để nạp module mới. Chưa tự deploy, đóng ZIP hoặc push nhánh icon.
