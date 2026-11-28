> Cập nhật28/11/2026: theo yêu cầu chủ dự án, Vừa đổi thành0,85/0,80 và Khó0,50/0,30 (reaction/aim error). Bảng hệ số và nghiệm thu25/11 bên dưới là lịch sử. Xem [cân chỉnh bot/đạn trụ mới](BOT-AND-TURRET-TUNING.md).

# Bang Bang Rebirth — Báo cáo hoàn thiện PvP Bot 91 Tank, Phòng 2v2–5v5, Độ Khó & Sửa Lỗi Ngoại Hình M6

Ngày cập nhật: **25/11/2026**  
Nhánh đang làm việc: `perf/pvp-bots-5v5` (tách từ `main` sau commit `3302e56`)  
Mốc kiểm chứng: **ALL 2703 CHECKS PASSED** (`0 Warning(s), 0 Error(s)`) + `pre-match-ui.test.mjs` **PASS** + `native-match-ui.test.mjs` **PASS** + **Live Browser QA 5v5 thực tế PASS**.

---

## 1. Tổng quan phạm vi đã hoàn thành

| Hạng mục | Trạng thái | Phạm vi chi tiết |
| --- | --- | --- |
| Map PvP đấu bot | **22 / 22 map** | PK, Cứ điểm (đơn/đa cờ), Clear Path / Portal, Maya / Vật Tổ, Bò / Năng Lượng, Phá nhà, Sinh tồn BO3 (Mỏ & Thành phố), Hộ tống Bom, Cát lún |
| Tank người thật đấu bot | **91 / 91 tank** | Toàn bộ 91 combat kit trong `SourceKitRegistry` |
| Tank bot AI legacy | **91 / 91 tank** | Khớp 1:1 với `SourceKitRegistry` qua `SourcePvpBotTankRegistry` (`Zoro`, `Ichigo`, `AiCore`, `Ai01..Ai20`) |
| Đội hình phòng đấu bot | **1v1, 2v2, 3v3, 4v4, 5v5** | Hỗ trợ 1–5 người thật đấu tối đa 5 bot địch; thiếu người ở Phe 1 tự động bù bot đồng minh, bạn bè vào tự thế chỗ bot, rời phòng lúc chờ tự bù lại |
| Độ khó bot | **Dễ / Vừa / Khó** | `easy`, `normal` (mặc định chuẩn nguồn), `hard` — chỉ chỉnh nhịp phản ứng & độ chuẩn ngắm, **không gian lận sát thương/chỉ số/tầm nhìn** |
| Ngoại hình mặc định M6 | **91 / 91 tank sẵn sàng** | Sửa lệch mã `ExternalId` cho 13/91 tank giữa `TankUpTemplate_table` (lv6) và `m6_asset_catalog.json` (`baseByExternal`) |

---

## 2. Cơ chế phòng 2v2–5v5 & tự bù bot đồng minh

### 2.1. Quy tắc phòng (`MatchRoom` & `NativeRooms`)
- **File liên quan:**
  - `src/BangBang.Domain/MatchRoom.cs`
  - `src/BangBang.Application/NativeRooms.cs`
  - `src/BangBang.Application/NativeBattleSession.cs`
  - `src/BangBang.Domain/BotSetup.cs`
- **Cơ chế tự bù (`AutoFillTeamSize`):**
  - Khi chủ phòng tạo phòng bằng chế độ `2v2`, `3v3`, `4v4`, hoặc `5v5` (`Allies.Length == Enemies.Length - 1` và `Enemies.Length` trong `2..5`), server bật `room.AutoFillTeamSize = Enemies.Length`.
  - **Lúc tạo phòng:** Phe 1 gồm Chủ phòng + `(N - 1)` bot đồng minh cấp 6; Phe 2 gồm `N` bot địch cấp 6 (bốc ngẫu nhiên không trùng tank trong cùng phe từ đủ 91 tank có AI legacy).
  - **Khi người thật mới vào phòng (`Join` không chỉ định phe):** `MatchRoom.JoinSlot` ưu tiên xếp vào Phe 1 (trong giới hạn `N` ghế), tự động **thay thế 1 bot đồng minh** (ví dụ 5v5: 1→2→3→4→5 người thật đấu 5 bot địch).
  - **Khi người thật rời phòng lúc chờ (`Detach`) hoặc trước lúc bắt đầu (`case 610`):** `NativeRooms.RefillCoopBots` tự bù lại bot cấp 6 cho đủ `N` vs `N`.
- **Preflight an toàn (`NativeBattleSession.Preflight`):**
  - Chấp nhận `2..10` xe, mỗi phe tối đa `5` xe, bắt buộc có ít nhất `1` người thật và đủ `2` phe.
  - Giữ nguyên guard: map thuộc 22 map PvP đã mở, toàn bộ bot cấp 6, cường hóa 0, AI `legacy`, độ khó hợp lệ (`easy`/`normal`/`hard`), không tạo tài khoản/socket giả cho bot.
  - `NativeBattleParticipants` chỉ yêu cầu người thật gửi ACK tải trận; bot không làm kẹt màn loading.

---

## 3. Cơ chế độ khó bot công bằng (`SourcePvpBotDifficulty`)

- **File liên quan:**
  - `src/BangBang.Domain/SourcePvpBotDifficulty.cs`
  - `src/BangBang.Domain/SourcePvpBotLegacyReaction.cs`
  - `src/BangBang.Domain/SourcePvpBotRuntime.cs`
  - `src/BangBang.Application/NativeBattleSession.cs`
  - `src/BangBang.Server/wwwroot/html5/csharp_pre_match_model.js`
  - `src/BangBang.Server/wwwroot/html5/csharp_pre_match.js`

| Mức độ | Giá trị | Hệ số nhịp phản ứng (`ReactionScale`) | Hệ số sai số ngắm (`AimErrorScale`) | Ghi chú |
| --- | --- | --- | --- | --- |
| Dễ | `easy` | `1.45x` (chậm hơn ~45%) | `1.80x` (ngắm lệch hơn) | Thân thiện cho người mới |
| Vừa (mặc định) | `normal` | `1.00x` (giữ nguyên nguồn) | `1.00x` (giữ nguyên nguồn) | Tương thích 100% với bộ golden legacy |
| Khó | `hard` | `0.65x` (nhanh hơn ~35%, sàn tối thiểu `60ms`) | `0.45x` (ngắm chuẩn hơn, vẫn có sai số tự nhiên) | Không gian lận damage, giáp, HP hay nhìn xuyên tường/sương |

- **Giao diện & mở rộng phòng chờ:**
  - Màn tạo phòng (`CreateRoomView`) có dropdown **Đối thủ** (`Không dùng bot`, `2v2`, `3v3`, `4v4`, `5v5`, `1v1 ngẫu nhiên`, và 91 tank cố định) cùng dropdown **Độ khó bot** (`Dễ` / `Vừa` / `Khó`, tự khóa khi chọn `Không dùng bot`).
  - Trong phòng chờ, chủ phòng có thể đổi độ khó qua extension `bot_difficulty` (`{ difficulty, revision }`).

---

## 4. Lỗi ngoại hình M6 phát hiện qua Live Browser QA & cách sửa

### 4.1. Triệu chứng khi test thật 5v5
Trong lần chạy thử 5v5 đầu tiên trên trình duyệt (`http://127.0.0.1:5099/html5/`), màn tạo phòng và phòng chờ 5v5 đều PASS, nhưng khi vào màn `Đang tải trận`, client HTML5 (`client/www/html5/m6_assets.js`) chặn tải với lỗi:
- Lần 1: `Ngoại hình 880 của tank 10000109 chưa được hỗ trợ trong M6.`
- Lần 2: `Ngoại hình 781 của tank 10000096 chưa được hỗ trợ trong M6.`

### 4.2. Nguyên nhân gốc
- Server gán `ExternalId` mặc định từ bảng `TankUpTemplate_table` ở `nLevel = 6`.
- Đối chiếu toàn bộ 91 tank với `client/www/html5/m6_asset_catalog.json` và `m81319_tanks_catalog.json`, có đúng **13/91 tank** mà `baseByExternal` sẵn sàng (`nativeSupport: "ready"`) của M6 dùng mã khác với `nExternal` cấp 6:

| Tank ID | `nExternal` cấp 6 cũ | Mã `baseByExternal` M6 sẵn sàng |
| --- | --- | --- |
| `10000002` (Groot) | `483` | `833` |
| `10000060` (Minion) | `10504` | `10507` |
| `10000063` (Thạch Sanh) | `452` | `453` |
| `10000082` (Nezha) | `641` | `642` |
| `10000084` (Gia Cát Lượng) | `661` | `662` |
| `10000090` (Natsu) | `721` | `723` |
| `10000096` (Kirito) | `781` | `782` |
| `10000098` (Tư Mã Ý) | `867` | `869` |
| `10000103` (Ngưu Ma Vương) | `823` | `825` |
| `10000105` (Hỏa Thần) | `870` | `872` |
| `10000107` (Hikari) | `864` | `866` |
| `10000109` (Thạch Thần) | `880` | `882` |
| `10000111` (Tsubasa) | `886` | `887` |

### 4.3. Cách sửa (thuần phía C# server, không sửa `client/www`)
- Thêm hàm chuẩn hóa duy nhất `SourceKitRegistry.NormalizeDefaultExternalId(int tankId, int externalId)` trong `src/BangBang.Domain/SourceKitRegistry.cs`: chỉ ánh xạ khi `externalId` đúng bằng mã cấp 6 cũ, **không ghi đè skin người chơi đã mua/trang bị**.
- Áp dụng đồng bộ tại:
  1. `src/BangBang.Application/NativeRooms.cs` (`Bot(...)` khi tạo bot)
  2. `src/BangBang.Infrastructure/TransactionalPlayerProfiles.cs` (khi khởi tạo tài khoản mới)
  3. `src/BangBang.Application/NativeRoomWire.cs` (`Other(...)` và `Selected(...)` để cả tài khoản cũ đã lưu trong DB cũng gửi mã M6 hợp lệ)
- Thêm bài kiểm chứng hồi quy trong `tests/BangBang.Checks/BotCoopRoomChecks.cs` đọc trực tiếp `m6_asset_catalog.json` + `m81319_tanks_catalog.json` và xác nhận **đủ 91/91 tank** đều phân giải ra `nativeSupport == "ready"`.

---

## 5. Kết quả kiểm chứng (Automated + Live Browser QA)

### 5.1. Kiểm chứng tự động
- `tools/Check.ps1`: **ALL 2703 CHECKS PASSED** (`0 Warning(s), 0 Error(s)`).
- `node --experimental-vm-modules tests/pre-match-ui.test.mjs`: **PASS**.
- `node --experimental-vm-modules tests/native-match-ui.test.mjs`: **PASS**.

### 5.2. Kiểm chứng thực tế trên trình duyệt (`http://127.0.0.1:5099/html5/`, dữ liệu SQLite tách biệt)
- **Tạo phòng & Phòng chờ:** Đăng ký `qa_5v5_live`, chọn `Robo – Star Wars` (Map 19), `5v5 đấu bot (tự bù bot đồng minh)` + `Khó` (`hard`). Phòng `837796` hiển thị đủ `1 người · 9 bot` (Phe 1: `qa_5v5_live`, `Tư Mã Ý`, `Kirito`, `Thủy Tinh`, `Ngưu Ma Vương`; Phe 2: `Pea Shooter`, `Kaneki - Ghoul`, `Phượng Hoàng Lửa`, `Star Lord`, `Kiếm Thần` — trong đó có 3 tank thuộc nhóm 13 tank vừa sửa M6).
- **Vào trận & Chiến đấu 5v5 thực tế:**
  - Tải vào canvas trận (`1000x624`) thành công, **0 lỗi M6**, **0 lỗi console**, **0 HTTP error (`status >= 400`)** trên 50 request.
  - Quan sát liên tục **>85 giây** trong trận (`3:58` → `2:34`): cả 9 bot di chuyển, giao tranh, dùng kỹ năng, ăn mạng (`0-0` → `4-6` → `9-9` → `13-14`), hiện banner Double Kill và hồi sinh liên tục không đứng hình hay mất kết nối.
  - Điều khiển người thật (`WASD`, bắn thường, `E` Asura Trảm, `R` Cửu Thuật Kiếm) phản hồi mượt cùng lúc với 9 bot, hiển thị cooldown và tụt HP (`5455/5455` → `4364/5455`) chính xác.
- **Ghi chú về đo FPS bằng script:** Sandbox trình duyệt tự động không bật `page.evaluate()` / `requestAnimationFrame`, nên số liệu tick server được đo trực tiếp bằng harness C# Release ở mục 5.3 bên dưới.

### 5.3. Benchmark & Tối ưu hiệu năng Server 5v5 Bot (Việc 4)

#### Lệnh chạy benchmark (Release, 1000 tick = 20s mô phỏng/kịch bản sau 150 tick warmup, ngưỡng tick 20 ms = 50 Hz)
```powershell
dotnet run -c Release --project tests\BangBang.Checks\BangBang.Checks.csproj -- . --bench
```
Harness: `tests/BangBang.Checks/BotPerfBenchmark.cs` (máy đo 12 nhân CPU).
*(Lưu ý phạm vi đo: các kịch bản 5/10 phòng trong harness chạy tuần tự trong cùng một vòng lặp để đo CPU/GC thành phần và chỉ serialize `Present` cho 1 viewer/phòng — không thay thế phép đo toàn hệ thống với nhiều socket thật trên VPS đích.)*

#### Điểm nghẽn đã tìm thấy & tối ưu (giữ nguyên 100% toán học, RNG, thứ tự hòa và kết quả trận)
1. **Hình học & chỉ mục va chạm (`SourceGeometry.cs`, `SourceBattleMap.cs`):**
   - Thay `Finite(params double[])` (cấp phát mảng + LINQ trên mọi phép kiểm va chạm) bằng các overload không cấp phát; bỏ cấp phát mảng tuple trong `ClipMotion` và `CanWalkStep`.
   - Phẳng hóa lưới spatial bin `Index` thành mảng 1 chiều `MapRectangle[]?[]`, duyệt trực tiếp theo bin và loại bỏ hoàn toàn `new HashSet<MapRectangle>()` trên mỗi lần gọi `WallContact` / `CanWalkTo` / `WalkContact`.
2. **Tìm đường A\* (`SourceNpcNavigation.cs`):**
   - Bỏ cấp phát mảng + LINQ trong `Clear`, `Nearest`, vùng tìm kiếm 13×13 và vòng lặp kiểm `blockers`/`threats` trong `Path`.
   - Cache mảng lân cận `(MapPoint, Cost)[]` theo ô trong `_neighbors` (tự xóa khi tường đổi) và tái sử dụng bộ đệm `_queue`, `_costs`, `_parents` trên mỗi đấu trường.
3. **Tra bảng cấu hình, buff & vòng tick arena (`SourceCombatData.cs`, `SourceControlRules.cs`, `SourceActorState.cs`, `SourceBattleArena.cs`):**
   - Thêm overload `Row(table, key)` và `Row(table, k1, k2)` + cache `BuffEffectType(id)` không cấp phát chuỗi khóa hay `params[]`.
   - Bỏ cấp phát `HashSet<int>`, `List<double>`, `int[]` lặp lại mỗi tick trong `ControlState()`, `Speed()`, `FireInterval()`, `AttributeBonus()`, `CrystalBonus()`, `ExpireStatLoans()`, `WaterRectangles()` và dùng lại bộ đệm `_tickActors` trong `Arena.Advance`.

#### Bảng so sánh Trước vs. Sau tối ưu (Build Release, 1000 tick / kịch bản)

| Kịch bản (5v5, Hard) | Advance avg (Trước → Sau) | Advance p95 (Trước → Sau) | Advance p99 (Trước → Sau) | Tick > 20ms (Trước → Sau) | Present avg | Cấp phát GC/tick (Trước → Sau) |
|---|---:|---:|---:|---:|---:|---:|
| **1 phòng Map 19 (Robo)** | 5.31 ms → **2.92 ms** (-45%) | 10.69 ms → **6.83 ms** (-36%) | 23.37 ms → **16.45 ms** (-30%) | 12 → **6** / 1000 | 0.028 ms | 879 KB → **283 KB** (**-68%**) |
| **1 phòng Map 70 (Escort)** | 4.44 ms → **2.93 ms** (-34%) | 11.97 ms → **6.80 ms** (-43%) | 47.90 ms → **15.77 ms** (-67%) | 27 → **6** / 1000 | 0.015 ms | 1199 KB → **255 KB** (**-79%**) |
| **1 phòng Map 170 (Quicksand)** | 1.89 ms → **1.33 ms** (-29%) | 4.09 ms → **2.69 ms** (-34%) | 14.27 ms → **5.62 ms** (-61%) | 8 → **7** / 1000 | 0.012 ms | 984 KB → **227 KB** (**-77%**) |
| **5 phòng song song (45 bot)** | 6.90 ms → **5.00 ms** (-28%) | 12.28 ms → **9.05 ms** (-26%) | 31.44 ms → **16.29 ms** (-48%) | 27 → **6** / 1000 | 0.061 ms | 4039 KB → **1384 KB** (**-66%**) |
| **10 phòng song song (90 bot)** | 12.54 ms → **10.09 ms** (-20%) | 24.85 ms → **16.38 ms** (-34%) | 46.55 ms → **37.17 ms** (-20%) | 90 → **29** / 1000 | 0.102 ms | 7966 KB → **2772 KB** (**-65%**) |

**Kết luận hiệu năng:**
- Đóng gói & gửi gói tin (`Present`) chỉ tốn **0.01–0.10 ms/tick**, không phải điểm nghẽn.
- Mọi kịch bản **1 phòng 5v5** lẫn **5 phòng 5v5 song song (45 bot)** đều đạt **p99 < 16.6 ms** (dưới ngưỡng 20 ms / 50 Hz); **10 phòng 5v5 song song (90 bot)** đạt **avg 10.1 ms, p95 16.4 ms**.
- Sau tối ưu, kiểm chứng hồi quy chạy lại đạt đủ **ALL 2703 CHECKS PASSED** (`0 Warning, 0 Error`) và cả 2 bộ test JS UI đều **PASS**.

---

## 6. Việc tiếp theo đề xuất
1. Commit & merge nhánh `perf/pvp-bots-5v5` (gồm bản sửa 13 tank M6, benchmark + tối ưu Việc 4 và tài liệu này) vào `main`.
2. Chuyển sang **Việc 5** theo từng gói độc lập (Skin & level 1–6, Tài khoản/kinh tế ngoài trận, Guild/Mail, PvE/Boss, Lưu/khôi phục trận).
