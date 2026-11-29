> **Main29/11/2026:** đã merge combat backend201 từ66f3618 theo yêu cầu SA; vẫn0phụ bản public. Luồng vào/rời, persistence/thưởng và các chương còn thiếu không được xem là hoàn tất. [Bàn giao merge/deltaVPS](PVE-MAIN-MERGE-2026-11-29.md).

# Chuyển phụ bản PvE và boss thế giới

Ngày bắt đầu: **28/11/2026**. Nhánh phát triển: `feat/pve-world-boss`, tách từ `8f23c72bc49687741b181f798a66098a6019f7bf`. Chủ dự án yêu cầu hoàn thiện toàn bộ phụ bản, ghi tài liệu trong quá trình làm; chỉ push/merge phần đạt kiểm thử, không tự deploy VPS.

## Điểm xuất phát và Git

- `main` và `feat/bot-difficulty-tuning` đã push ở `8f23c72bc49687741b181f798a66098a6019f7bf`.
- `feat/beta-release-performance` đã push ở `0a8692bf00b71010a4aee6e222ce1756f1950e78` sau khi chủ dự án gửi review SA. Main fast-forward giữ SHA, không force push.
- Gói SA `beta-0a8692b...` vẫn thuộc đúng commit đó. Cân chỉnh bot/đạn trụ ở `8f23c72` không có trong gói cũ; không sửa nhãn/hash của gói cũ để gọi nó là bản mới.
- Source Python chỉ đọc tại `D:/source game/BangBang_Offline/server`. Client gốc giữ byte tại `client/www`; integration FE nằm trong `src/BangBang.Server/wwwroot/html5`.

## Danh mục cần hoàn thành

| Chương | Layout thường | Số màn |
| --- | --- | ---: |
| 1 | 201, 204, 205, 203, 206 | 5 |
| 2 | 211, 212, 213, 401, 402, 403 | 6 |
| 3 | 404, 405, 406, 301, 302, 303 | 6 |
| 4 | 701, 702, 703, 304, 305, 306 | 6 |
| 5 | 501, 502, 503, 504, 505, 506 | 6 |
| 6 | 601, 602, 603, 30101, 30102, 30103 | 6 |
| 7 | 31201, 31202, 31203, 31301, 31302, 31303 | 6 |
| 8 | 31401, 31402, 31403, 31501, 31502, 31503 | 6 |
| 9 | 31601, 31602 | 2 |
| Boss thế giới | 40002 — controller và lưu sự kiện toàn server riêng | 1 |

Có thêm 44 request khó trỏ về 44 layout chương 2–9, dùng chất lượng map khó riêng. Không cộng 44 vào số layout mới. Bản Python offline dùng lại wave/layout/controller thường; đây không phải chứng cứ khôi phục nguyên vẹn script khó của máy chủ thương mại.

Trạng thái từng màn và SHA nguồn nằm ở [pve-port-progress.json](pve-port-progress.json). Phân biệt dữ liệu, cân bằng, controller, NPC, native, phần thưởng và hình ảnh. Không tính một màn hoàn thành vì có ảnh hoặc đọc được metadata.

## Đã thực hiện và kiểm chứng

**Nền dữ liệu:** `SourcePveCatalog` giữ nguyên 49 stage, city ID, tên Việt và 44 ánh xạ khó literal. `SourceMaps.ReadPve` đọc đầy đủ spawn/wave/zone/path/logic/prop/barrier/respawn, gồm cấu trúc riêng map201. Các collection nguồn là read-only; mỗi lượt chơi phải có trạng thái mutable riêng.

**Cân bằng:** `SourcePveBalance` đóng băng năm hàng level theo `role * 100000 + MapTemplate.nQuality` và bộ hệ số M28. Giữ sentinel HP âm của bẫy/con tin, không nhân HP/sát thương địch lên đồng minh. Hệ số iK thuộc NPC nhận sát thương; không đổi công thức tank/PvP. File `content/maps/pve-balance-source.json` là bản sao tĩnh nguyên byte từ Python. Chưa gắn vào trận đang mở.

**Đối chiếu:** `tools/Generate-PveFoundation-Golden.py` thực thi hàm `pve_balance.py` gốc với adapter chỉ đọc template JSON đã nhập, không mở SQLite hay tài khoản nguồn. Fixture giữ SHA các file/hàng nguồn. Kiểm riêng đạt **2.619 checks**, bao gồm 93 request và 2.312 dòng NPC/camp. Build 0 warning/error. Log `.run/pve-foundation-checks.log`; full logic mốc nền PASS 5.655 checks. Smoke dữ liệu + wave chương một PASS 5.950 C# cùng các bộ Node/Python/account/persistence/session/91 kit qua 89 trận/23 lượt map PvP tại `.run/smoke-0b6b01161c174cbca9729963dc3d03dd/result.json`. Các component bổ sung sau Smoke được ghi ở đoạn sau, không cộng số rồi gọi là một lượt Smoke mới.

**Planner chương một:** `SourcePveChapterOneWaves` đã khớp 240 trạng thái + 4 ca trạng thái trận mới (244 checks). Kiểm delay âm, wave, trigger, repeat, cầu map205 và dừng viện quân. Chỉ lịch quái; chưa phải NPC hoặc điều kiện thắng đầy đủ của bốn map.

**Planner chương 2–9:** `SourcePveChapterWaves` đã khớp 4.436 trạng thái trên 44 map + 44 ca tách trạng thái (4.480 checks). Fixture thực thi AST schedule/scripts/stage/stop của Python gốc, tách adapter vật thể/actor rõ ràng. Giữ delay âm từng chương, stop vĩnh viễn, replay vùng khi đổi phase, bỏ marker không chiến đấu và boss31402 chờ hai lượt hộ tống. Chưa port death/repeat-after-death, điều kiện mục tiêu/chiến thắng, hazard hay AI của các chương này.

**Nhiệm vụ map201:** `SourcePveAmbushMission` khớp 48 chuyển trạng thái và thứ tự effect (100 checks), gồm vùng phục kích, callback vật thể, mở cổng22–24, bốn lính + boss, hết3mạng/timeout/kết thúc đúng một lần. Fixture stub actor/AI/wire/thưởng có chủ đích: không phải nghiệm thu trận PvE thực tế.

**Chấm điểm:** `SourcePveGrading` và `SourcePveHpLedger` khớp 2.690 ca điểm + 26 bước ngân sách HP + 4 ca input sai (2.720 checks). Giữ công thức M29, các ngưỡng/SSS, trường hợp thua, sát thương môi trường, hồi máu, quái vô hạn, con tin, đồng minh và actor đã bị gỡ. Chưa nối vào settlement/DB thật.

Build các component trên đều 0 warning/error. Full Check bản gộp PASS **13.199 checks**, kèm pre-match UI contracts PASS (`.run/pve-foundation-current-checks.log`, `.run/pve-foundation-current-ui.log`). Sau lượt đó, phép nhân chỉ số PvE được ghi rõ 28 chữ số/half-even theo Decimal ambient của Python; bản thay đổi cuối đã build lại và qua 2.619 foundation checks tại `.run/pve-final-foundation.log`. Không gọi đây là một lượt full Smoke 13.199. Ở mốc component nền chưa có thay đổi shared combat/PvP. Audit mốc đó xác nhận237file Python nguyên vẹn,154module partial/83pending/0complete; số module không phải tỷ lệ game đã làm xong.

## Tiếp tục 29/11/2026 — NPC và arena map201

Đã lưu nền trước tại `2b91d6a` trên `feat/pve-world-boss`. Bổ sung bốn NPC1102/1109/1115/1120: chỉ số/iK đóng băng M28, laser chặn tường/nước/khiên và loạt ba phát boss có kiểm đời actor/khống chế. Bộ đối chiếu thực thi `PveNpc`/collision Python thật đạt3.757 checkpoints trên14ca vũ khí.

AI map201 dùng đúng M43: cảm nhận200ms, lập kế hoạch tối đa16ứng viên mỗi800ms ở cuối bước đi, nhớ điểm thấy cuối1.800ms, tuần tra tuyến nguồn và tránh thân đồng đội.9ca/1.809trạng thái trên hình học map201 gốc khớp; cùng một kiểm guard tạo1.810checks. Bộ đi24px legacy được tách thành `SourceNpcWalkerCore`; wrapper PvP giữ guard cũ, wrapper PvE chỉ chấp nhận201.

`SourceBattleArena.CreatePve201` dựng một người thật, không thêm đối thủ giả và không nới constructor PvP. `SourcePve201Controller` nối intro3s, vật thể phục kích, tháo cổng22–24 không roll đồ/ghi kill, bốn lính/boss, AI, chết/hồi sinh5s, giới hạn3mạng,900s và kết quả M29 bất biến.4kịch bản Python thực chạy arena/NPC/AI/map_objects/scoring cho52checkpoints, cùng guard/snapshot/finalization thành79checks PASS. Phần thưởng/DB/helper bị loại rõ khỏi fixture này; không gọi nó là kiểm WebSocket hoặc trận trên trình duyệt.

Đã nối iK từ kit vào damage state; Daredevil dùng chung hook né đạn thường và laser tức thời, không đổi RNG/xác suất PvP. Những thay đổi shared phải qua full regression trước khi merge. Log kiểm riêng: `.run/pve-npc201-checks.log`, `.run/pve-ai201-checks.log`, `.run/pve-controller201-final.log`; build đều0warning/error.

Build trợ thủ được đóng băng bằng `FrozenBuildRules.PveHelper`: giữ UUID/cấp/rank/cường hóa và năm chỉ số nguồn; cộng đủ HP, sát thương vật lý/năng lượng, hai giáp và hai xuyên giáp vào actor solo, dùng đúng điểm trợ thủ trong grading.3.830hồ sơ từ `boosters.attributes/apply_flat` đã đối chiếu, kèm kiểm không mang bonus qua PvP hoặc đổi build giữa trận. Không thêm trợ thủ thành một actor chiến đấu. Source helper fixture chỉ đọc template JSON, không mở DB.

**Chưa mở map201 trong game.** Native preflight vẫn giữ nguyên. Chưa có chuyển DB/schema/FE/asset, chưa dùng tài khoản thật, chưa mở cửa sổ game, chưa đóng gói/deploy. Cần hoàn thiện build trợ thủ + room/native entry/result + transaction unlock/thưởng trước khi cho người dùng vào map. Các map khác và boss toàn server vẫn đang làm.

## Các lớp tiếp theo

1. Domain: controller riêng cho mỗi nhóm chương; NPC và vũ khí, boss, đường đi, bẫy, mở cổng, hộ tống/giải cứu, giới hạn mạng sống, timeout và kết thúc đúng một lần. Không dùng luật PvP làm fallback.
2. Application: chủ dự án đã xác nhận giữ **solo đúng source trước**. Cần đóng băng build trợ thủ PvE riêng, không dùng chỉ số helper chỉ để chấm điểm rồi quên phần combat. Phòng solo đúng `room_type=4`, một người thật phe 1; request khó giữ ID và difficulty riêng. World boss `room_type=7` theo vòng sự kiện riêng. Không tự biến phụ bản solo nguồn thành chế độ co-op.
3. Profile/storage: unlock theo thứ tự màn, clear thường/khó tách biệt, điểm đánh giá, stamina, thưởng chờ khi túi đầy và biên nhận theo owner/run. Receipt, kho và progression phải cùng transaction; retry A,B,A không được nhận thưởng hai lần. Không reset profile hoặc đọc SQLite cũ thay PostgreSQL.
4. Native/FE: dùng packet/menu/chọn tank/tải map/kết quả PvE nguồn; giữ nút thoát và reconnect. Không coi một POST tạo phòng hoặc scene load thành bằng chứng chơi được.
5. Kiểm chứng: fixture trạng thái/packet từ Python, kiểm ngắt skill/chết/hồi sinh/thoát/kết nối lại, vòng đời trận tiếp theo, persistence và thưởng; hồi quy PvP/tank. Kiểm hình trên trình duyệt tách biệt và báo trước chủ dự án trước khi mở.

## Giới hạn nguồn cần giữ rõ

Python offline đã ghi nhiều luật là local/provisional. Dùng đúng nguồn hiện có và nêu giới hạn, không tự khẳng định giống 100% máy chủ nguyên bản. Nhánh boss thế giới còn có lịch/ranking/checkpoint DB (`world_boss_store.py`), không phải chỉ thêm một NPC HP lớn.

Ở mốc nền dữ liệu, **chưa map PvE nào được mở chơi bằng C#**. Native preflight và menu vẫn chặn phụ bản đang thiếu controller. Chưa thay schema/DB thật, chưa cấp thưởng người thật, chưa kiểm hình, chưa đóng gói hoặc deploy.

## Điểm bắt đầu cho lượt code tiếp

Ưu tiên hoàn tất một luồng phụ bản thật trước khi mở hàng loạt: NPC201/AI/vũ khí → controller201 trong arena → solo room/native entry/result → transaction progression/thưởng → kiểm WebSocket và hình. Sau đó ghép planner đã kiểm với objective/hazard/NPC từng chương2–9 và cuối cùng boss thế giới. Các planner là building block, không dùng chúng làm lý do bật 49 màn trống.

Guard hiện tại: constructor PvP vẫn yêu cầu ít nhất2actor; factory solo/adapter vật thể/walker201 chỉ mở đúng201. iK đã gắn vào kit NPC. Chưa có room/progression/reward PvE C# nào đang hoạt động; không thêm201 vào native allowlist trước khi hoàn thiện các lớp này.

Sau khi ghép helper, đã giữ hook cuối frame cho timeout201: `BattleArena.tick` nguồn chạy `actor.update` ở mốc deadline trước khi kết thúc. Kiểm riêng cuối đạt79controllerchecks và build0warning/error. Đây là thay đổi sau lượt full Check18.844; không gọi lượt18.844 là kiểm bản helper/hook cuối.

## Giao diện tích hợp bước tiếp theo

Entry phải freeze từ một `PlayerProfileSnapshot`: quân hàm/tinh thể hiện có + `FrozenBuildRules.PveHelper(state, layout)`; dùng chính `build.Attributes.Score` cho `SourcePveGradingProfile.Freeze`. Factory `CreatePve201` kiểm combat/grade không lệch trợ thủ. Actor không dùng helper ở PvP và build không giữ tham chiếu item mutable.

Các điểm chặn cụ thể còn lại:

- `NativeRooms` lệnh600 vẫn từ chối room_type4; không bỏ guard riêng lẻ. Room solo phải giới hạn một người phe1, không bot/fake socket và không thêm địch để vượt kiểm ít nhất2người của PvP.
- `NativeBattleSession.Preflight/MapIds` và `NativeBattleParticipants` hiện theo luồng PvP. Cần nhánh PvE rõ ràng, giữ barrier theo người thật, request khó riêng, asset/preload và snapshot intro/NPC/lives/result. Chưa xử lý `SourcePveLivesFact`/`SourcePveResultFact` trong presentation codec; không chỉ bật map201 rồi bỏ các fact đó.
- Kết quả nguồn gửi EXIT_END1707, reward packet, settlement1708 với5bytegrade và runID. Cần chốt thưởng trước publish reply; mất kết nối/retry không được tạo run hoặc thưởng mới.
- `PlayerState` chưa có progression PvE. Dùng transaction/owner-scoped receipt sẵn có trong `IPlayerProfiles.Execute`, không tự mở SQLite hoặc đổi provider. Theo `pve_progress.py`: mở thường theo thứ tự49màn, khó cần qua đúng màn thường; rewardV3 haichip3700002 cùng3800001/3800002/4400001/4400002/3900002/4000001, pet4300000 một lần ở201. Đầy túi phải giữ pending nguyên vẹn, không cấp nửa gói. Receipt A,B,A vẫn không lặp thưởng.
- `pve_stamina.py` cho mua100thể lực bằng1Xu, nhưng nguồn chưa tiêu/tái tạo thể lực khi vào màn. Không tự thêm luật tiêu stamina.
- Dùng menu/chọn/tải/kết quả PvE nguồn; override ở Server/wwwroot/html5 nếu cần. Các codec PvE JS nguồn hiện có trong client, chưa chứng minh adapter C# đầy đủ. Kiểm owner/result/return/new-match và checkpoint/reconnect trước khi mở public; kiểm hình báo trước chủ dự án.

Sau201, giữ lớp data/balance/wave planner đã kiểm và port objective/NPC/hazard từng chương. World boss còn cần state/ranking/store toàn server, không dùng controller201 cho40002.

## Nghiệm thu cuối đợt 29/11/2026

Full `tools/Smoke.ps1` **PASS30.391checks C#/HTTP**, build0warning/error; thêm Node/Python/account/skin-icons/persistence restart/session lifecycle,91kit qua89trận native và23lượt map PvP. Kết quả: `.run/smoke-8d6534c45ffc45a2bc3927a019afdd6b/result.json`, log tổng `.run/pve-final201-smoke.log`. SQLite thử riêng; không mở UI, không test PostgreSQL/VPS/load hoặc trận PvE bằng WebSocket.

Lượt Smoke đầu dừng đúng tại pin hash Daredevil cũ sau khi đã qua30.390checks. Đã chứng minh byte của cả file chỉ đổi đúng phép tách hàm dodge, Status/Slots/cast giữ nguyên, cập nhật các pin tương ứng trong `docs/skill-icon-audit.json` rồi chạy lại toàn bộ Smoke. Không bỏ/giảm assertion icon, không sửa art hay manifest runtime icon.

Audit hiện tại:237module nguồn nguyên vẹn,157partial/80pending/0complete. Không có phần PvE nào được công bố hoàn thiện toàn game. Không đổi schema/DB/FE/asset/VPSenv; native allowlist và main ổn định vẫn giữ nguyên. Source original/vendor/user saves và gói SA cũ không bị sửa.
