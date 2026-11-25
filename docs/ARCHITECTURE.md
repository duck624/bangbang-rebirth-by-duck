# Kiến trúc Bang Bang Rebirth hiện tại

Cập nhật25/11/2026. Bản tổng quan để người mới tiếp nhận nằm tại [TECHNICAL-OVERVIEW.md](TECHNICAL-OVERVIEW.md); kế hoạch ở [NEXT-STEPS.md](NEXT-STEPS.md). Bản kiến trúc trước ngày này được giữ tại [history/ARCHITECTURE-before-20261125.md](history/ARCHITECTURE-before-20261125.md), chỉ dùng tham khảo lịch sử.

Backend là ASP.NET Core/.NET10; client JavaScript gốc đã copy vào `D:/source game/BangBang-CSharp/client/www`, không proxy Python khi chơi. Override tích hợp ở `D:/source game/BangBang-CSharp/src/BangBang.Server/wwwroot/html5`.

Domain giữ simulation/kit/map/AI thuần; Application điều phối phòng/phiên/participants và packet; Contracts giữ DTO/codec; Infrastructure giữ content và storage; Server giữ HTTP/WebSocket/worker/hosting. Trận dùng binary GATE; dev-lab JSON là đường thử riêng.

Lưu trữ có hai provider dùng chung `TransactionalPlayerProfiles`; máy dự án đã cutover PostgreSQL. Dữ liệu hồ sơ có transaction/receipt/revision; trạng thái trận đang nằm trong RAM, chưa có khôi phục C# sau restart. Chi tiết an toàn dữ liệu ở [POSTGRESQL.md](POSTGRESQL.md).

Source hiện có91combat kit/268ô chủ động,22controller PvP, bot policy theo tank cho Zoro/Ichigo, policy map mở22PvP trong điều kiện1người–1bot legacy cấp6. Đây là mô tả code, không nâng phạm vi nghiệm thu cho mọi skin/level/AI/tải mạng. Xem bảng trạng thái và cách kiểm trong tổng quan.
