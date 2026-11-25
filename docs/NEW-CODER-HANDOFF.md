> **Tài liệu bàn giao cũ đã ngừng dùng.** Phạm vi và hướng dẫn checkout bên dưới là lịch sử, không phải tiến độ hiện tại. Dùng [NEXT-STEPS.md](NEXT-STEPS.md) và [COPY-PASTE-CODE-RULES.md](COPY-PASTE-CODE-RULES.md) để tiếp tục. Tài liệu chuyển đổi vẫn ở [MIGRATION.md](MIGRATION.md).

# Bàn giao cho người code tiếp — Bang Bang Rebirth

Ngày 24/11/2026. Tài liệu dành cho developer/AI mới tiếp nhận dự án. Công việc đề xuất tiếp theo là bot chơi PvP; đây là **đặc tả bàn giao để triển khai**, không phải thông báo bot đã có. Đợt viết tài liệu này không thay gameplay hoặc dữ liệu người chơi.

## 1. Lấy đúng source và đọc theo thứ tự

Repo: https://github.com/duck624/bangbang-rebirth-by-duck

Code đã đẩy nằm trên `fix/result-return-flow`, commit `7b90aa8` gồm tài liệu DevOps; runtime đã kiểm là `dcc335e`. Không bắt đầu từ `main` vì thiếu các thay đổi mới. Nhánh `docs/bot-coder-handoff` chỉ bổ sung bộ tài liệu này ở local cho tới khi có yêu cầu push.

```sh
git clone --branch fix/result-return-flow --single-branch https://github.com/duck624/bangbang-rebirth-by-duck.git
cd bangbang-rebirth-by-duck
git switch -c feat/pvp-bots
```

Nếu nhận tài liệu này bằng file riêng, copy nó cùng manifest vào checkout của bạn; không cần chuyển sang nhánh local của người bàn giao. Trước khi code, đọc:

1. [AGENTS.md](../AGENTS.md): quy tắc bắt buộc trong repo.
2. [README.md](../README.md): cách chạy, cấu trúc và giới hạn hiện tại.
3. [MIGRATION.md](MIGRATION.md), [port-progress.json](port-progress.json): phần đã/chưa chuyển.
4. [SESSION-LIFECYCLE.md](SESSION-LIFECYCLE.md), [LIVE-DUEL-QA.md](LIVE-DUEL-QA.md): phòng, load, reconnect, kết quả và bug C613 đã sửa.
5. [POSTGRESQL.md](POSTGRESQL.md): khóa, revision, transaction, receipt và dữ liệu thật.
6. Tài liệu này và [BOT-REFERENCE-MANIFEST.json](BOT-REFERENCE-MANIFEST.json): file nguồn, SHA256 và symbol/line đã rà.
7. [SA-DEVOPS-HANDOFF.md](SA-DEVOPS-HANDOFF.md) khi cần hiểu deployment. Deploy hiện để sau và do chat SA & DevOps phụ trách, không phải phạm vi tự động của người làm bot.

Local của chủ dự án:

```text
D:\source game\BangBang-CSharp         C# đang phát triển
D:\source game\BangBang_Offline\server Python tham chiếu, chỉ đọc
D:\source game\BangBang-CSharp\client\www  client/asset đã import, không trong Git
D:\source game\BangBang-CSharp\content     catalog/templates/public/maps
```

Clone Git không có toàn bộ client/asset khoảng 3 GB hoặc catalog khoảng 55 MB. Cần nhận gói sạch theo tài liệu SA & DevOps. Nếu không có nguồn Python/asset được yêu cầu, ghi rõ thiếu tài liệu và nhờ chủ dự án cung cấp; không tự đoán thuật toán hoặc thay hình bằng placeholder rồi tuyên bố hoàn tất.

## 2. Mục tiêu và điểm dừng của đợt bot đầu tiên

Ưu tiên **một người thật đấu một bot trên map Robo (19), bot Zoro hoặc Ichigo cấp 6**. Chọn Robo làm mốc đầu vì là map PvP thật, có art và geometry, đã kiểm UI; không dùng map101 thiếu art để nghiệm thu hình ảnh. Đây là đề xuất phạm vi rõ ràng để tránh mở đồng loạt 91 tank trước khi nền bot đúng.

Người làm cần hoàn thiện actor bot, chọn tank, tìm đường, chọn mục tiêu, đánh/skill, chết/hồi sinh, kết quả và trận kế tiếp. Bot dùng cùng luật combat với người. Độ khó Dễ/Thường/Khó là yêu cầu phát triển tiếp đã thảo luận; xem mục 7 để phân biệt với hai policy gốc đang có. Không tự mở PvE, ranked, Guild, 2vs2/3vs3 hoặc bot mọi map trong đợt này. Chỉ mở rộng sau khi phạm vi đầu được kiểm và chủ dự án chấp nhận.

Từ bản hiện tại phải giữ nguyên PvP người với người và mọi UI/art đang hoạt động. Người nhận có thể chia công việc thành các commit nhỏ, nhưng không gọi bot hoàn thành chỉ vì đã có menu hay một trận không crash.

## 3. Nguồn nào được dùng làm căn cứ?

Phân biệt ba lớp:

- **Yêu cầu sản phẩm của chủ dự án:** quyết định phạm vi, trải nghiệm và những thay đổi muốn thêm.
- **Python local và template đã import:** căn cứ để chuyển hành vi đang có. Đây là bản offline đã được chỉnh sửa, không tự coi mọi dòng là hành vi game thương mại nguyên bản 100%.
- **C# và test đã nghiệm thu:** hợp đồng hồi quy phải giữ. Thay đổi có chủ đích phải giải thích và thêm test, không sửa fixture để khớp code mới khi chưa tìm nguyên nhân.

Khi nguồn và yêu cầu xung đột: ghi file/symbol, biểu hiện và đề xuất; hỏi BA/chủ dự án nếu phải quyết định hành vi mới. Với thiếu hình/animation thì mô tả đúng cái thiếu cho design; không tự vẽ hoặc lắp asset khác rồi gọi là thiết kế gốc. Không gửi tin nhắn sang chat khác nếu chưa được người dùng yêu cầu gửi.

## 4. Đọc ở đâu để chuyển bot?

Các đường dẫn Python dưới đây tính từ `D:\source game\BangBang_Offline\server`. Các đường dẫn C# tính từ root repo. Manifest kèm theo giữ SHA256 của 39 file và line của các symbol Python; line chỉ đúng với SHA đó. Đây là danh sách điểm bắt đầu, không phải toàn bộ đồ thị dependency: tiếp tục đọc import/helper mà nhánh bot sử dụng trước khi chuyển.

| Nguồn Python | Đọc để làm gì |
| --- | --- |
| `bot_ai.py` | `Navigation`; cảm nhận `observe/observable/team_visible`, tránh đạn, `walk`, `decide`, `perform/_native_perform`, `tick` |
| `bot_policy.py` | `legacy` và `elite_v1`; chốt policy khi bắt đầu, theo phe; không đổi policy do respawn/reconnect |
| `bot_ai05.py` | Nhánh `tank==10000077` trong `choices`: quyết định riêng của **Zoro**, range/mark/scatter, phản đạn, di chuyển và Space |
| `bot_ai11.py` | Nhánh `tank==10000064` trong `choices`: **Ichigo**, Bankai/recast, mục tiêu bị hất, trạng thái chiêu, lướt và ngắm |
| `bot_elite.py` | Policy PRO: quyết định chiến thuật dựa trên quan sát trễ, không viết combat engine thứ hai |
| `bot_execution.py` | `prepare/tick`: kế hoạch giữ bắn hợp lệ từ quan sát trước; không coi mỗi tick là một lần cảm nhận mới |
| `bot_engagement.py`, `bot_teamwork.py` | Khoảng cách giao tranh, phân công, phối hợp; phần đội nhiều bot để sau |
| `bot_obstacles.py` | Nhận diện kẹt/chướng ngại và mục tiêu liên quan; không chỉ đảo hướng qua lại |
| `bot_pro_navigation.py`, `bot_pro_hazards.py` | Tìm đường PRO và xử lý nguy hiểm; không nhầm với Navigation legacy |
| `bot_setup.py`, `bot_loadouts.py` | Chọn roster, cấp, loadout và điều kiện áp dụng; không tự buff đồ bot |
| `battle_participants.py` | Human/bot và packet chỉ gửi cho viewer phù hợp |
| `battle_entry.py`, `prebattle_selection.py` | Roster, chốt, tải và đưa actor vào trận |
| `battle_runtime.py`, `battle_map.py`, `combat_geometry.py` | Scheduler, actor, đi/chặn địa hình, va chạm |
| `zoro_actions.py`, `ichigo_actions.py` | Executor kỹ năng, không thay bằng hành vi dự đoán của bot |
| `combat_math.py`, `combat_protocol.py`, `pk_rules.py` | Công thức, wire và kết quả trận |

`bot_ai01.py` đến `bot_ai20.py` chia theo tập tank, không phải 20 mức khó. Khi thêm tank sau này, tra tập `TANKS` bằng đúng tank ID; không chọn file theo tên gần giống hoặc sao chép policy Zoro cho mọi tank.

Nguồn `bot_ai.tick` hiện dùng quan sát của lần trước để quyết định, rồi mới lấy mẫu tiếp; cadence legacy 180–350 ms, elite 180–220 ms. Đây là hành vi đã đọc từ nguồn, không phải số mới tự đặt. RNG lấy từ arena; `prepare_match` không tiêu thụ combat RNG. Nếu thay cadence để tạo độ khó mới, phải tách thành quyết định thiết kế có test, không gọi là parity legacy.

## 5. C# hiện có gì và còn thiếu gì?

| File/nhóm | Hiện trạng và chỗ cần xem |
| --- | --- |
| `src/BangBang.Domain/BotSetup.cs` | Có mode, cấp bot, policy `legacy/elite_v1`; Allies/Enemies hiện là mảng **cấp**, không phải tank ID. Chưa có hợp đồng chọn tank cố định cho từng bot |
| `src/BangBang.Domain/MatchRoom.cs` | Có `RoomPlayer.Bot`, seat, ready, owner, revision, `RuntimeIds`; phải giữ phân biệt human và occupied |
| `src/BangBang.Application/NativeRooms.cs` | Có tạo/thêm/xóa bot ở sảnh, nhưng `Bot()` đang chọn tank ngẫu nhiên; snapshot profile/peer chỉ lấy human |
| `src/BangBang.Application/NativeBattleSession.cs` | **Preflight chặn mọi bot**. Constructor chỉ tạo actor từ `room.Humans`; load/enter đợi các account binding. Bỏ điều kiện chặn là chưa đủ |
| `src/BangBang.Domain/SourceNpcNavigation.cs` | Đã chuyển một phần Navigation legacy cho NPC: grid24, tie order, budget4500, cache theo arena. Không phải bộ AI PvP hoàn chỉnh; không chứng minh có PRO navigation |
| `src/BangBang.Domain/SourceMapRobots.cs` | AI cho NPC/robot map, không phải policy tank người chơi. Không thay bot PvP bằng robot map rồi gọi là đã chuyển |
| `src/BangBang.Domain/SourceBattleArena.cs` | `Advance`, `Move`, `Cast`, reset vòng và các event nguồn. Dùng đường điều khiển có kiểm luật thay vì sửa trực tiếp HP/motion/cooldown |
| `SourceActorState.cs`, `ZoroSourceKit.cs`, `IchigoSourceKit.cs`, `SourceKitRegistry.cs` trong Domain | Executor đã có. Registry ready cho người không đồng nghĩa bot decision đã được chuyển/kiểm |
| `NativeRoomWire.cs`, `NativeBattlePresentation.cs`, `NativeMatchPresentation.cs` trong Application | Roster, self/others, cooldown/buff, kết quả và viewer filtering; kiểm bot được trình bày đúng cho người xem |
| `src/BangBang.Server/NativeBattleWorker.cs` | Worker tick20ms; không tạo timer/task riêng theo từng bot |
| `src/BangBang.Server/wwwroot/html5/` | Override tích hợp C# và UI; sửa tại đây khi cần, giữ `client/www` nguồn nguyên byte |

### Các bẫy phải xử lý trong thiết kế

- **Human account khác bot actor:** bot không có cookie, socket, user DB hoặc `NativePeer` giả. ID phải theo quy tắc roster/runtime, không xung đột object ID của NPC/projectile, không leak sang trận khác.
- **Load barrier:** mọi actor gồm cả bot phải có mặt trong world, nhưng chỉ người thật tải asset/gửi ACK. Không đợi bot gửi C605/C552; cũng không cho trận chạy trước khi các human cần thiết sẵn sàng.
- **Roster/snapshot:** phải đưa đúng tank bot vào scene characters, geometry và dependencies. Không để renderer tìm art của human thay cho bot hoặc coi bot tank là NPC static.
- **Profile/loadout:** chỉ lấy profile account thật cho human; bot có loadout được chốt riêng theo nguồn. Không tạo account DB hoặc sao chép wallet của chủ phòng.
- **Ngắm tự động:** Zoro có nhánh human dùng `AutoBulletFact` và phản hồi từ client. Bot phải lấy hướng từ decision server và đi đúng executor nguồn; không chờ một socket không tồn tại hoặc gửi yêu cầu tự ngắm cho chủ phòng thay bot.
- **Presentation:** rà OnlyViewer/ExcludeViewer và cooldown của bot. Bot không có viewer riêng để nhận self packet; người thật phải thấy HP/buff/chiêu hợp lệ mà không giả làm chủ actor bot.
- **Vòng đời:** brain/path/observations/fire plan gắn actor generation và match; xóa/reset khi chết, hồi sinh, kết thúc, rời phòng hoặc tạo trận mới. Reset được timer/event cũ để bot không tiếp tục đánh ở trận sau.
- **Scheduler:** không gọi lại `Advance` đệ quy khi đang xử lý event bot bên trong `Advance`; thiết kế command boundary/scheduler rõ ràng. Giữ thứ tự event và điều kiện control lock/intro/result.

## 6. Quy tắc code bắt buộc

1. Giữ Domain độc lập HTTP/WebSocket, DB, DI và wall-clock. Dùng `now`/RNG được truyền vào; test có clock và random tape cố định.
2. Bot chỉ quyết định input. Sát thương, giáp, kháng, range, hit test, cooldown, charge, MP, channel, stun, chết/hồi sinh dùng executor/luật hiện có. Không sửa HP/stats/cooldown để bot thắng hoặc test qua.
3. Không biết địch ẩn ngoài điều kiện nguồn; không đọc trực tiếp vị trí thật từ toàn arena để né đạn/tàng hình nếu observation policy chưa cung cấp. Biết bản đồ tĩnh không đồng nghĩa biết mọi tank.
4. Dùng geometry/footprint thật. Không xuyên tường, cắt góc chéo, teleport chống kẹt hoặc snap tới mục tiêu chỉ để đường đi trông ổn.
5. Mỗi component theo vai trò: sensor → observation → decision → legal command. Tên class/interface mới là đề xuất, không phải API đã tồn tại. Không viết toàn bộ AI vào HTTP controller hoặc UI.
6. Không tính A* toàn map mỗi20ms cho mỗi bot. Có cadence, giới hạn tìm đường, cache theo geometry/generation, replan có điều kiện và phát hiện kẹt có giới hạn. Đo trước khi gọi là tối ưu.
7. Giữ wire/schema ID và module vendor. Hiển thị tiếng Việt bằng bản dịch đã có; không đổi technical key như `elite_v1` hoặc tank/skill ID để dịch source.
8. Không lặp tính HP/skill ở JavaScript. UI phản ánh packet server, không tự tăng tiến độ tải của bot bằng dữ liệu human giả.
9. PostgreSQL/profile không truy vấn mỗi tick. Giữ operation ID/fingerprint, revision và transaction; không đổi provider hoặc chạy migration/reset/grant tài khoản thật trong task bot.
10. Không nới hoặc xóa guard cho mọi bot/map. Chỉ allowlist tổ hợp tank/map/policy đã được kiểm; những tổ hợp khác phải có lỗi tiếng Việt rõ ràng.
11. Không gọi “giống nguyên tác100%” khi chỉ đối chiếu bản offline hoặc mới có catalog/ảnh. Tách gameplay, visual, source parity và Internet acceptance.
12. Nhánh riêng, commit `<type>: <mô tả ngắn>`; ví dụ `feat: add source-backed Zoro bot policy`, `fix: reset bot decisions after respawn`, `test: cover bot navigation around obstacles`. Không sửa source Python, merge/push/ZIP/deploy nếu chưa được yêu cầu.

## 7. Độ khó và chọn tank — phải tách khỏi dữ liệu cũ

Hiện source chỉ nhận hai **policy** `legacy` và `elite_v1`. Nhãn Bot gốc/PRO không tự bằng Dễ/Thường/Khó. Không gán ba nhãn đó vào hai key cũ một cách tùy tiện hoặc sửa nghĩa saved settings của người dùng.

Lộ trình đề xuất:

- Trước hết chuyển và kiểm `legacy` cho Zoro/Ichigo trên Robo; đó là baseline có nguồn.
- Nếu chuyển PRO, đọc đủ sensor/teamwork/navigation/execution liên quan và ghi rõ phần chưa chuyển.
- Sau đó đề xuất bảng Dễ/Thường/Khó cho chủ dự án: reaction delay, sai số ngắm, quyết định rút lui, mức dùng combo và ngân sách planning. Không tăng damage/HP/MP hoặc giảm cooldown để gọi là độ khó; con số cụ thể chưa được chốt trong tài liệu này.
- Nếu cần key/field mới, thiết kế tương thích BotSetup JSON hiện có: old missing field có default được xác định, key lạ bị từ chối, không làm account cũ mất lựa chọn. Lưu chọn tank bot bằng ID sở hữu/allowlist đúng hợp đồng mới, không nhét tank ID vào mảng cấp cũ.
- Chủ phòng được đổi bot/tank/policy ở waiting phase với revision/owner guard. Khi chọn/đang trận, chốt cấu hình; reconnect/respawn không random lại roster hay độ khó.

Có thể tiếp tục làm phần baseline không phụ thuộc các quyết định độ khó. Chỉ báo chặn ở đúng phần thiếu quyết định, không dựng hành vi mới âm thầm.

## 8. Cách đối chiếu nguồn và làm test

Đọc [BOT-REFERENCE-MANIFEST.json](BOT-REFERENCE-MANIFEST.json) để biết file/symbol/SHA. Nếu SHA nguồn thay đổi, rà delta trước khi dùng lại line hoặc golden. Manifest chỉ chứng minh những byte đã được kiểm kê, không tự chứng nhận logic đầy đủ.

Tham khảo generator `tools/Generate-Duel-Golden.py`, `Generate-MapCombat-Golden.py`, `Generate-Control-Golden.py`, `Generate-Combat-Golden.py`. Chúng cô lập phần nguồn cần thiết với clock/static tables. Không import/chạy nguyên `server/app.py`, không khởi động Python game/server/DB nguồn để tạo fixture. AST parse trong manifest không thực thi module.

Với bot mới cần fixture riêng có:

- File/symbol/nhánh nguồn, SHA, tank ID, map ID, loadout, clock, random tape và đầu vào quan sát.
- Mỗi checkpoint: mục tiêu, observation age, quyết định/command, path, hướng/aim, skill slot, HP/MP/cooldown/charge, buff, actor generation và result.
- Đối chiếu policy với Python nguồn; riêng gameplay/HP dùng cùng executor C# đã có, thêm invariance test để chứng minh không bị thay do loại human/bot.
- Nếu tách RNG cho policy để giữ combat RNG, phải ghi quyết định thiết kế và test; không vừa thay thứ tự RNG vừa tuyên bố parity nguồn.

Kiểm bắt buộc cho đợt đầu:

| Nhóm | Tình huống cần nghiệm thu |
| --- | --- |
| Identity/load | Một human + một bot vào đúng phe; chỉ human cần ACK; bot có đúng art/tank/level; human không điều khiển được bot qua packet giả |
| Navigation | Mục tiêu sau tường, hành lang hẹp, góc chữU, chéo sát góc, mục tiêu không tới được; replan khi vật cản đổi; không lắc vô hạn hoặc teleport |
| Perception | Target ngoài tầm/ẩn/mất quan sát/chết/đổi generation; không giữ aim vào identity cũ |
| Combat | Tất cả active slot của Zoro/Ichigo, đánh thường, charge, MP, cooldown, mark, Bankai/recast, channel/interrupt; không spam skill khi thiếu điều kiện |
| Lifecycle | Intro, stun/death/respawn, host rời, hủy chọn/tải, reconnect human, kết quả, C613, mở trận tiếp; không event/brain leak |
| Persistence | Account cũ đọc được BotSetup, cấu hình mới lưu/khôi phục, reject key/ID sai; không ghi hồ sơ mỗi tick |
| Performance | Ghi CPU/RSS/GC và p50/p95 tick/decision/pathfinding; một phòng rồi nhiều phòng trong phạm vi máy; không chạy game nặng nếu chưa báo người dùng |
| Regression | PvP hai human, map NPC, 91kit, room/reconnect/load, C613 và shop/profile không bị ảnh hưởng |

Các file kiểm hiện có cần xem: `NativeRoomChecks.cs`, `NativeMatchChecks.cs`, `MapCombatChecks.cs`, `MapNextChecks.cs`, `ControlChecks.cs`, các fixture Ichigo/Zoro trong `tests/fixtures/`, cùng `tests/native-client-match.test.mjs`, `native-map.test.mjs`, `session-lifecycle.test.mjs`, **`result-return.test.mjs`** và `client-adapter.test.mjs`.

```powershell
# Từ root checkout, sau khi có đủ asset và dependencies
.\tools\Check.ps1
.\tools\Audit-Port.ps1
# Dùng đúng setup local và DB bb_test riêng; không chỉ vào DB thật
.\tools\Test-Postgres.ps1
```

Suite Node nhận `<projectRoot> <isolatedServerUrl>`; xem `tools/Smoke.ps1` để dựng server/data thử và thu dọn đúng PID. Không dùng URL cá nhân đang chơi để đăng ký hàng loạt. Auth limiter 15/IP/phút vẫn giữ; chia server/test phase thay vì tắt limiter. Không lặp toàn bộ suite khi chỉ sửa tài liệu; khi đổi bot/physics chung phải chạy hồi quy phù hợp.

## 9. Quy trình bàn giao kết quả của người code

- Trước sửa: kiểm branch/status và ghi mốc baseline; liệt kê source đã đọc, khoảng thiếu và phạm vi allowlist đợt đầu.
- Làm domain/decision và tests trước; tích hợp roster/load/viewer/UI sau khi hợp đồng actor rõ. Có thể điều chỉnh thứ tự nếu phát hiện phụ thuộc, nhưng phải giữ từng commit kiểm được.
- Chạy fixture nguồn và test tình huống; ghi số ca, log path, lệnh và kết quả PASS/FAIL. Rerun riêng thì gọi composite, không gộp thành một full run PASS.
- Trước mở browser/game phải báo người dùng vì máy dễ lag. Dùng account/DB thử riêng. Kiểm bằng UI có hình: chọn bot/tank, vào trận, di chuyển/chiêu/HP/CD, chết/hồi sinh, kết quả và trận tiếp. Headless PASS không thay thế nghiệm thu hình ảnh.
- Không tự sửa artwork để chữa lỗi design. Gửi mô tả về BA nếu thiếu rule, design nếu thiếu hình; chỉ gửi thực tế khi được người dùng cho phép.
- Cập nhật README, checkpoint, progress và tài liệu bot; danh sách phần còn thiếu phải cụ thể theo map/tank/skill/policy.
- Thu dọn server/test DB do chính lượt chạy tạo, không kill game cá nhân hoặc xóa asset/save/source. Không ZIP, deploy hoặc tạo cloud service trong task này.

**Định nghĩa xong đợt đầu:** 1vs1 human-bot trên Robo với Zoro/Ichigo đã được kiểm gameplay + lifecycle + UI; guard vẫn chặn tổ hợp chưa được kiểm; cấu hình chọn bot lưu đúng; không giảm trải nghiệm PvP human; có bằng chứng nguồn/test và các giới hạn rõ ràng. Nếu mới xong legacy thì ghi legacy, không gắn nhãn ba mức khó đã hoàn thiện.

## 10. Những thứ không được giao kèm cho người code khác

Không gửi `data/`, keys, connection settings, management.json, DB dump, backup người dùng, mật khẩu hay cookie từ `.run/`. Không dùng tài khoản `aiduc0602` làm fixture. Người nhận cần code, asset sạch và phần source tham chiếu liên quan; không cần thông tin đăng nhập cá nhân. Không thay đổi public/private repo hoặc tải toàn bộ dữ liệu lên dịch vụ khác để hỗ trợ code.

## 11. Prompt copy/paste cho người code mới

```text
Bạn tiếp nhận Bang Bang Rebirth để làm bot PvP. Chỉ triển khai bot, chưa deploy hoặc đóng gói.

Repo: https://github.com/duck624/bangbang-rebirth-by-duck.git
Baseline: nhánh fix/result-return-flow, commit 7b90aa8; runtime đã kiểm dcc335e.
Tạo nhánh feat/pvp-bots. Đọc AGENTS.md, README.md, docs/NEW-CODER-HANDOFF.md,
docs/BOT-REFERENCE-MANIFEST.json, POSTGRESQL.md, SESSION-LIFECYCLE.md và LIVE-DUEL-QA.md.
Hai tài liệu bàn giao mới cần nhận riêng từ chủ dự án nếu chưa có trong checkout.

Local C#: D:\source game\BangBang-CSharp
Nguồn Python chỉ đọc: D:\source game\BangBang_Offline\server
Client/asset và catalog chưa có đủ trong Git: nhận bộ sạch trước khi test.

Phạm vi đầu: một người thật đấu một bot Zoro hoặc Ichigo cấp 6 trên map Robo 19.
Bot chỉ quyết định input; dùng đúng executor, geometry, HP/MP, cooldown và control hiện có.
Đọc bot_ai.py, bot_policy.py, bot_execution.py, bot_obstacles.py và policy riêng:
Zoro ở bot_ai05.py; Ichigo ở bot_ai11.py. PRO cần đọc bot_elite và các dependency.
Không coi bot_ai01..20 là 20 mức khó. legacy/elite_v1 là hai policy nguồn,
chưa tương đương Dễ/Thường/Khó. Đề xuất tham số độ khó để chủ dự án chốt;
không tăng HP/damage hoặc bỏ cooldown để làm bot khó hơn.

C# đang chặn bot ở NativeBattleSession.Preflight và tạo actor/load từ human.
Phải xử lý đủ actor identity, load barrier chỉ human ACK, profile/loadout bot,
viewer/cooldown/aim server, reset brain theo generation và guard tổ hợp hỗ trợ.
Không chỉ bỏ guard. Không tạo user DB/socket giả hoặc combat/skill giả trên JavaScript.

Giữ source Python và vendor client nguyên byte. Thiếu rule hỏi BA; thiếu art báo design;
không gửi tin nhắn sang chat khác nếu chưa được phép. Giữ UI gốc, PvP human,
C613 về sảnh, profile transaction/revision/receipt. Không truy vấn DB mỗi tick,
không tìm đường toàn map mỗi 20 ms, không đọc vị trí địch ẩn ngoài observation policy.
Có clock/RNG cố định, fixture đối chiếu nguồn và đo performance thực tế.

Kiểm navigation khi kẹt/góc/tường, skill/MP/CD/charge/Bankai, chết-hồi sinh,
hủy tải, reconnect, kết quả-về sảnh-trận tiếp và hồi quy hai human.
Báo trước khi mở game/browser; dùng DB/account thử, không đụng account/save thật.
Không tuyên bố full game/100% nguyên tác/Internet PASS từ headless hoặc catalog.
Commit theo <type>: <mô tả ngắn>. Cuối cùng báo file đã sửa, nguồn đã dùng,
test/log PASS hoặc FAIL, phạm vi hỗ trợ và phần còn thiếu.
Không push, merge, ZIP hoặc deploy khi chủ dự án chưa yêu cầu.
```
