> **Hướng dẫn tiếp nhận hiện tại25/11/2026:** đọc [TECHNICAL-OVERVIEW.md](TECHNICAL-OVERVIEW.md) và [NEXT-STEPS.md](NEXT-STEPS.md). Các mục dưới lưu bằng chứng từng mốc, không phải trạng thái đầy đủ của source hôm nay.

# Current acceptance — session lifecycle, 23/11/2026

Branch fix/session-lifecycle from f2a8248. Full PostgreSQL Smoke PASS2015C#/HTTP/account/UI,91kits89matches,23mapcycles plus real process-restart persistence and room/loader/reconnect/normal-close cases;93PGcontracts PASS. Logs .run/postgres-80f3259bf59349a79562abcc729bd79b and .run/smoke-6882fbf610d64ceea87506a287860215. Fixed runtime stale-session busy/state/room preflight callbacks and close-before-cancel order, with bounded zero-timer frame coalescing. Custom test TCP parser separately fixed exact127-byte frame misparse; do not attribute every historical Internet disconnect to this harness bug. No personal profile writes, rules/art/skill changes, browser pixel/Internet/load acceptance, ZIP or push. See [SESSION-LIFECYCLE.md](SESSION-LIFECYCLE.md).

---

# Current acceptance — PostgreSQL storage, 23/11/2026

Branch feat/postgresql-storage from1337c21. Real SQLite data migrated with exact six-table checksums to project-local PostgreSQL16/55432; 2accounts/2profiles/12receipts/1grant preserved. IDs/password hashes/raw JSON/history copied, sequence advanced, SQLite+keys+pg_dump retained. Atomic config published only after fenced-source/target verification and backup. Post-startup comparison PASS; server health reports Postgres.93PGcontracts and1965offlinechecks PASS, plus composite PostgreSQL Smoke2015C#/HTTP/account/UI/91kits89matches and separate23native-mapcycles PASS. Initial full Smoke failed at existing GATE1006map1; no network fix claim. Full details, actual logs and recovery conditions: [POSTGRESQL.md](POSTGRESQL.md). No push/ZIP/new art/gameplay changes. Historical milestones below retain original scope.

---

# Current acceptance — pre-match UI, 23/11/2026

Map baseline3cbc9a0 pushed to feat/map-modes. Separate feat/pre-match-ui overrides room/map selection,91-tank selection and per-player loading. Restored native presentation generation binding in C# sessions; no protocol/domain/vendor/account migration. Chrome1vs1/Robo create/search/select/confirm/load/enter observed with isolated accounts.1965offlinechecks, DOMcontracts/accountadapter/portraitaudit and23native-mapcycles PASS; scope and known earlierGATE1006 rerun are recorded in [PRE-MATCH-UI.md](PRE-MATCH-UI.md). No Internet/fullskins/PvE/AI acceptance or packaging. Historical milestones below retain their original scope.

---

# Current acceptance — all22PvP controllers,23/11/2026

Completed last7maps1/17/19/21/30/40/70 on feat/map-modes. Composite acceptance: Full Smoke PASS2012checks/91kits89nativecycles/23mapcycles in `.run/smoke-d4d042278cfa473383ff49d52c96e76c`; final mascot-only delta then passed21sourcecases7790states+6contracts/129survivalcontracts and rebuilt23native-mapcycles in `.run/map-native-49e0f350069d4d158b9655473a9ddc57`. All22PvP open for2..10human players, AIguard retained. See MAPS.md for exact stages; do not imply a single full2015check run. No freshpixel/Internet/complete commercialserver claim. Remaining49PvE+1boss and44hard aliases, permanent rewards/checkpoints/AI awaitlater. Source237modules unchanged;142partial95pending0complete. NoZIP/push/userDB/vendor mutation.

---

# Current acceptance — six more PvP maps23/11/2026

15realPvP maps accepted backend on feat/map-modes: previous4/7/9/10/18/20/34/36/37 plus12/14/35/50/169/170. Full Smoke PASS1793C#checks/account/garage/91kits89nativecycles/16actualasset-gatedmapcycles `.run/smoke-71accb31abe74ad28c6b5fd33d86c8e9`.14new actualPython cases2782states, plus12directcontracts. Four source base maps include battle-only progression, map50authored Robot waves;35patrol+portals;170tornadoes. Queue overflow on large map14entry fixed with atomic128batch/2MiBpending-byte publication; native frames preserved. Builds0warnings/errors.

User specifically prioritizes PvP; remaining7PvP before49PvE+1boss and44hardaliases. AI for tank players, Internet, disk checkpoints/full skins remain pending. User reports ownmap18one-on-one okay. Agent browser check stopped before input because Windows helper could not verify Chrome URL, so no pixel QA claimed. Source237Python modules unchanged; audit136partial101pending0complete. No ZIP/push/personalDB/source/vendor/grant changes. See MAPS.md; sections below are historical evidence.

---

# Accepted six additional maps — 23/11/2026

Branch `feat/map-modes`: maps9/10/37/18/20/36 added to the previous4/7/34. Actual source turret flights/streaks, chain explosions and damage credit, totem stats/color/30second respawn, cow/mine-cart routes/herding/reset and source map bonuses are ported. Native entry restores NPCs before their buffs. C613 result acknowledgement and a new match using the same peers are verified for each new map.

Full Smoke PASS: `.run/smoke-cfa7f744ba9949359f926e3999a76a4a/result.json`, exit0. 1695 C# checks, original-JS account adapter and static garage audit, 91kit/89native battle cycles, plus ten map cycles covering all9maps and repeated map7. Objective reconnect tests18/20/36 PASS. Independent builds0warnings/errors. New source goldens:15cases/7031state checkpoints, including homing target disappearance and source friendly/enemy chain-explosion credit. Original237Python modules unchanged; sourceaudit131partial/106pending/0complete.

Remaining63main layouts:13PvP,49PvE,1WorldBoss, plus44hard PvE request aliases. AI/visual browser battle/Internet/complete skins remain unaccepted. Tests execute original JS reducers over real local WebSockets without browser pixel QA. Map101 missing-art guard stays enabled. No packaging, pushes, paid services, source/vendor/userDB mutations or grant reset. See `MAPS.md` for current map scope. Tank milestones below are retained as history.

---

# Latest accepted batch91 — 23/11/2026

All12remaining main-factory base kits implemented: LacLongQuan, Magneto, TimeGoddess, QuanVu, Zhuge, Erlang, Noel, Dracula, Doraemon, CaoCao, Daredevil, Kakashi. Registry91/268active slots, level6/map101backend scope. Full Smoke PASS1370.NET checks, original-JS account adapter, garage static audit and89native match entry/damage/leave cycles: `.run/smoke-cd3285916f8241b9a3de22a8b72aa79e`. Builds0warnings/errors;252sourcegolden cases/28692states and29directchecks. Includes90canonical donorE kits onKakashi, with private cooldowns/stock state, generation-bound events/pen snapshots, donor-passive exclusion and bounded copied-effect lifetime.

Full game port remains incomplete. Skins with separate mechanics/effects, other levels, AI, PK/PvE controllers and browser battle rendering are not certified. Map101M6artguard stays enabled. Sourceaudit237unchanged125partial112pending0complete. No packaging or personal account/save changes. Older sections below retain historical evidence.

---

# Latest scope — M3, Bang Bang Rebirth

Current correction: map101 exists in the server's local test geometry, but NOT in the original M6 battle-art/dependency map allowlist. Its menu thumbnail is insufficient. A user selecting tanks hit a blank screen because old M4 acknowledged an unsupported renderer and the outside shell hid. C# overrides now refuse unsupported preparation before C605/C552, preserving the loading/error/leave flow. Headless original-JS socket regression is backend/protocol acceptance only. User explicitly prioritizes tank integration before completing a visually playable map.

SourceKitRegistry now has ninety-one scoped executors: Zoro, Ichigo, Gundam, human Iron Man, Panda, Chopper, Teddy, Pea Shooter, Captain, Groot, Spider Man, Ghost Rider, Thor, Pikachu, Legolas, Giong, Assassin, Son Tinh, Thach Sanh, Panther, Sponge, Scorpion, Star Lord, Natsu, Mermaid, Ox King, Hikari, Fire God, Chu Du, Hulu, Baymax, Athena, Hulk, Time Hunter, Pegasus, Phoenix, Diao Chan, Thuy Tinh, Transformer, Superman, Medusa, Joker, Fox, Falcon, Wukong, Luffy, Edwina, ZhaoYun, LuBu, Mikasa, Gilgamesh, Kirito, Mulan, Sniper, Saitama, SonGoku, SwordGod, Minion, Optimus, Nezha, Naruto, Angel, Deadpool, Kaneki, Hades, Sasuke, Pumpkin, Kurumi, DarkKnight, Wolf, Shadowblade, StoneGod, Aquaman, NightWing, Apocalypse, Strange, Simayi, Elsa, Tsubasa, LacLongQuan, Magneto, TimeGoddess, QuanVu, Zhuge, Erlang, Noel, Dracula, Doraemon, CaoCao, Daredevil, Kakashi. Each has actual-source state fixtures both with/without frozen military/crystals. Mixed pairs cover Panda/Gundam, Chopper/Panda, Teddy/Chopper, Pea/Panda, Captain/Pea, Groot/Captain, Spider/Groot, Ghost/Spider, Thor/Ghost, Pikachu/Thor, Legolas/Pikachu, Giong/Legolas, Assassin/Giong, SonTinh/Assassin and ThachSanh/SonTinh. Edge scenarios cover interrupted windup, shield recovery, aim, death/respawn and stationary-photo movement. This does not certify all skins, AI, PK/PvE or unknown original-server balance. Teddy and Sponge deliberately have only two active skills. Human Iron Man supports C514 aim and cancellation; its bot executor refuses activation until AI rotation is ported.

Custom source projectile paths preserve Chopper wave134contact radius/object-once/push and Teddy timed detonation216damage/144debuff radii. Pea armed traps have camp-filtered live and reconnect presentation; activity invalidates photosynthesis by epoch and death removes traps/carried bombs. No raw Buff/Effect row invents damage by itself. Groot uses signed expiring stat loans gated by live attack/armor buffs; field defense removal follows the source list rather than deleting every shield. Spider preserves MP-gated dash, charged webs, delayed empowered pull, periodic web damage, field cooldown acceleration and dependent hotbar changes. New fixtures also compare actual combat stats and form maxHP. Ghost lethal interception keeps a living generation at150percent health, allows walking while sealing manual attacks and distinguishes ember revival from actual death/death-flame/respawn. Presentation emits source maxHP updates; channel target death immediately releases control. Thor keeps the source five-victim chain, interrupted hammer and owner-death-surviving field; visual cue500ms and strike600ms remain separate. Pikachu has five-mark detonation, mobile contact, charged piercingR/refill and five-second Space. Legolas preserves per-caster mark ownership, delayed blast, push, root/rain phases and released-field lifetime. New fixtures compare live object presentation identity/owner/camp/position without inventing damage from art metadata. Giong counts casts including misses, has three consumed enhanced basics and an interceptable homing Space. Assassin separates isolation damage from stats, uses owner/version-bound marks and recast roll/track/pierce with root/interruption lock recovery. SonTinh preserves one-hit-per-volley scatter, original saved HP across stone form, gathering floor1 and persistent curses. Common hooks retain defaults for older kits; off-map aim is accepted only for explicit finite self/recast cursors. ThachSanh uses one225percent raw budget per victim across five arrows before shields/armor, snapshots basic crit/vamp without a second crystal roll/vamp contribution and extends existing Space remaining time by5seconds per kill. Its roll selectively removes negative control while preserving unrelated marks. Source RNG call consumption is compared explicitly.

The verified batch adds10source kits with29real active slots (Sponge lacks R in source), bringing the explicit registry to29kits/85actives. Each new kit has324own/324mixed source-state checkpoints both naked and with frozen builds, plus source edge fixtures and41direct multi-actor checks. Panther uses a bounded E carry, R aim/bombs and non-damaging visual Space flights. Scorpion/FireGod/ChuDu guard their refreshed DOT clocks with identity, version and target life. StarLord's sweep remains mobile and survives ordinary interruption; Natsu consumes its fourth active for the source cooldown refund. Mermaid refunds R once per cast and its committed geyser survives caster death. Ox thresholds count HP loss rather than shield absorption. Hikari's three pulses start cooldown on completion. ChuDu keeps an independent MP/beam clock and bounded contagion; untargeted orbs carry native HP/buff instance metadata in live/recovery presentation. Common optional defaults are retained for older kits. Full regression PASS:498.NETchecks, originalJSaccountadapter,29kit/27actualsocket matches in `.run/smoke-350eeee9ff8747c5a51f84af5f4af89b`. Audit237sourcefiles unchanged,63partial/174pending/0complete. This is source-backend scope, not full browser/mode/AI/skin acceptance.

A second10-kit batch passed scoped backend acceptance: Hulu, Baymax, Athena, Hulk, Time Hunter, Pegasus, Phoenix, Diao Chan, Thuy Tinh and Transformer. Shared hooks preserve source ordering: Athena shield-absorption refunds before shield removal; basic-HP-loss responses after committed damage; Pegasus wards consume an attack identity once across a pellet group; Baymax emergency checks run after damage resolution. Hulu summons use independent NPC object identities and captured combat stats; reconnect replays them, never re-executes a summon. Dynamic water rectangles affect native grid walking, forced movement, blink endpoints and projectile callbacks before a blocked endpoint. Finite NPC timers retain tombstones while pending typed events/flights refer to them. Original player defaults remain. Full regression PASS:610.NETchecks, original-JSaccount/economyadapter and39kit/37actualsocket matches in `.run/smoke-1452a1a50f934922866b4a22ef87ac7c`. New66golden cases cover14694state checkpoints (naked/builds, mixed, allied and actual NPC snapshots), plus46direct multi-actor contracts. Audit237unchanged/73partial/164pending/0complete. This does not establish full modes/AI/skins, PK results or browser appearance.

Previously accepted batch49 adds10source executors (Superman/Medusa/Joker/Fox/Falcon/Wukong/Luffy/Edwina/ZhaoYun/LuBu),28actual active slots, total49kits/143slots. Superman and Luffy have no nativeR.64new source golden cases cover14102state checkpoints, plus46direct multi-actor checks. Captured-life guards, resource clocks, interruption, finite NPC shadows, bounded bounce/foxwave counts, nondamaging Zhao Space, LuBu one-shot E recast and one basic-volley reward are compared rather than invented from templates. SourceGaze uses its literal hidden-target policy. Falcon/Groot exposed unwrapped Python28digit/half-even stat/loan operations; C#now preserves those separately from deterministic60digit damage math.

Accepted evidence is composite:720.NETchecks and originalJSaccount adapter in `.run/smoke-3b9437de1f0b43dea3a1f0e77c788e13`, plus49kit/47native match cycles in `.run/native49-094a4d60f0be4e078d963b7277f248fc` using the same server DLL. The full Smoke invocation reached the old out-of-range native fixture after the C#/account stages passed; only source-reaching test skill choices were corrected, then the native stage passed separately. Source gameplay range/damage was not changed for the fixture. Build0warning/errors. Sourceaudit237unchanged/83partial154pending0complete. Map101M6art remains missing; preserve asset guard. No browser pixel, all-mode/AI/skin/Internet acceptance or full-game completion is implied.

Historical accepted batch59 added Mikasa/Gilgamesh/Kirito/Mulan/Sniper/Saitama/SonGoku/SwordGod/Minion/Optimus:59kits/172active slots, SonGoku has no R.62new source golden cases compare13,518state checkpoints;56direct multi-actor checks cover captured lives, lethal precommit rejection, one-shot resource refunds, independent NPC turret decay/pickups, form cooldown and owned displacement.838.NET checks and original-JS account/garage audits PASS in `.run/smoke-6e6ffacda825499f89368b09ff00ab28`;57actual socket matches PASS in `.run/native59-dbed6bff9ef84e8291c63f7758dedab0` against that same DLL. This is composite acceptance: full Smoke ended at Kirito's out-of-range dash fixture; switching that fixture to its source-reaching basic attack allowed the native stage to pass. No gameplay range/damage change. Build0warnings/errors. Audit237unchanged/93partial144pending/0complete.

Garage correction:13 default lv6 external IDs lack art in merged catalogs. The Python `tank_skins.base_external` uses per-tank `temporary_*_visuals` settings; the C# override now applies those same verified aliases only for the exact tank and missing external ID. Saved identity, skin ownership, stats and explicit unrelated skins remain untouched. A prototype load hook is installed BEFORE original UI construction because `super()` starts asset loading.91menu entries and their files passed a static regression; browser QA of the actual M8Garage with synthetic13tank data showed all13tiles and selected Groot/Kirito/Tsubasa large portraits. It does not certify the authenticated whole-shell login flow, battle appearance, every skin/level or original-server balance. No user account/DB was used for visual QA.

The original Python game has NOT been fully ported. Sections below describing M1/M1.1 are historical. Current code adds owner-scoped persisted game profiles, native-shaped profile commands over authenticated HTTP, source-priced207offer/25box shop transactions, crystal operations, garage recipes/skin/halo checks, cosmetic purchases and helper progression.

M3 adds real authenticated binary GATE WebSockets, shared ten-seat waiting rooms, source selection/loading and a narrowly enabled map101 executor: exactly two humans, one per camp, only the explicit registry kits, no bots. SourceBattleArena owns typed events, projectile contact, damage/buff lifetimes and respawn; NativeBattlePresentation serializes committed facts. Source state is compared at252Zoro and324Ichigo checkpoints both without builds and with frozen military/crystal/regen/vamp builds. Real sockets and original DOM-free JS reducers verify load barrier, remote damage and a second match without restart. This does not establish pixel quality, all-mode/skin parity or original commercial-server formulas. Other kits, mode controllers, AI, PvE, Guild and mail remain pending.

Recovery snapshots reuse live object/projectile IDs and current projectile position without re-running casts; private Zoro reflection aim is sent only to its owner. Full recovery of every readying effect/motion and durable server-restart restoration remain pending. The HTML5 map101 adapter deliberately sends the existing emptyS1561 objects-ready marker after its snapshot: old Python map101 entry omitted this newer renderer barrier. No score or result is fabricated.

Source remains immutable. No account captures/Python bridge are used to conceal gaps. Read `port-progress.json` and `port-audit-result.json` for per-module scope and open work. Some modules have partial ports; none is called complete solely from file/asset coverage.

Differences explicitly retained: C# test starter grants catalog tanks at lv6, zero currency, no historical captured inventory; source booster starter is one-time. Display translations prefer original Vietnamese. New C# session/proof and SQLite layouts use own records rather than replaying captured packets. Combat arithmetic uses60-significant-digit base10 and source rounding with differential vectors; this is parity with the local Python provisional model, not evidence of unknown original-server balance.

---

# Lịch sử M1 — Phạm vi chuyển Python → C#

## Đã chạy bằng C#

- Đăng ký/đăng nhập/đăng xuất và cookie session. SQLite mới, lựa chọn tank lưu qua lần mở lại.
- Danh mục91tank mà `tank_catalog.json` của nguồn đang hỗ trợ, chỉ số cấp6 lấy TankUpTemplate. Skill/name/description import tham chiếu, không tự tuyên bố logic đã port.
- Import98bảng cấu hình tĩnh theo XML order, giữ field thiếu/duplicate. Skill lookup last-wins theo combat_data.py; table khác ambiguous thì lỗi. Các ảnh và metadata map được copy độc lập. Field chữ được bản địa hóa tiếng Việt theo `LOCALIZATION.md`; không coi bản xuất là raw nguyên văn.
- Tạo/vào/rời/phân quyền phòng, bắt đầu, sân lab cho1–2người và bia tập, WebSocket điều khiển/snapshot.
- Di chuyển có normalized vector, range/CD/damage server-side, chặn sequence lặp/NaN, dừng input stale, đấu lại sau khi hạ bia.
- Sixcube codec: handshake00 00, little endian length+message ID+reserved header, fragmented/concatenated frames. Chưa dispatch native login/gate/lobby/battle packets.

## CHƯA chuyển — không che bằng hành vi thay thế

- Giao diện JavaScript gốc đã gắn vào C# bằng HTTP adapter cho đăng nhập, sảnh và garage preview. Giao thức Sixcube AUTH/GATE/CHAT/battle vẫn chưa dispatch; KHÔNG coi việc mở được UI là toàn bộ native client đã tương thích. Lab cũ ở `/dev-lab/`.
- Chưa port bất kỳ active skill/passive đầy đủ nào. Zoro/Ichigo chỉ bật trong lab bắn cơ bản, không tính là port trọn tank.
- Chưa projectile/animation/rig body-cannon/skin/timing gốc; icon hiển thị không phải full sprite tank.
- Metadata10mapPK/ảnh nguồn đã nhập, chưa mở map vào trận vì collision, spawn, portal, vật thể và luật riêng cần port.
- Chưa inventory/shop/mail/guild/PvE/boss/bot AI, economic transactions hoặc import save cũ.
- Chưa lưu room/trận đang đánh hoặc tăng completed_matches. Profile chỉ lưu tank chọn. Không reset hoặc thay DB nguồn.
- Chưa native TCP/Flash policy server, game original client/WASM, Tailscale/firewall/remote deployment, pack ZIP.

## Thứ tự tiếp tục

1. Chốt golden traces cho1tank nguồn (đánh thường +4slot +passive, buff, event/move/cancel/death) và1map. Kiểm cả Python hiện tại lẫn bằng chứng nguyên tác; source đang ghi công thức V1 provisional.
2. Implement native protocol auth/gate/lobby + typed state; giữ API mới cho tooling. Cùng bài test, so packet payload/tick/event-order.
3. Nối renderer client gốc, art/anchors/clock nguồn, native map geometry rồi kiểm trực tiếp. Không tự thay art thiếu bằng vòng tròn rồi gọi là hoàn chỉnh.
4. Lặp lại từng tank/skin, mở runtime flag từng bộ đã qua kiểm. Cuối cùng mới online co-op/PvP public và tải nhiều phòng.

## Nguồn và tính tái lập

Importer là C#, dùng Microsoft.Data.Sqlite ReadOnly và deferred read transaction để giữ snapshot. Trên Windows source DB đangWAL có thể yêu cầu OS cho phép đọc shared-memory; không đổi database schema/data và không mở connection ReadWrite. Không dùng immutable=1 để bỏ qua WAL đang sống. Chưa hash DB đang ghi liên tục để làm bằng chứng không sửa; manifest xác định phạm vi bảng tĩnh.

`content/import-manifest.json` ghi số hàng từng bảng và SHA256 ảnh. `content/catalog.json` là danh mục đã chuẩn hóa. Giữ file tham chiếu/tác giả/license của tài nguyên nguồn khi đóng gói về sau. Không suy đoán rằng quyền truy cập source cấp quyền phát hành thương mại tài nguyên.

## M1.1 — giữ giao diện JavaScript gốc

Default `/` → `/html5/`, bộ gốc nằm trong `client/www`, lớp adapter nằm trong `src/BangBang.Server/wwwroot/html5`. Account/profile dùng C# cookie và SQLite riêng; schema2 thêm bảng `player_ids` với migration giữ nguyên password hash, tank đã chọn và completed_matches của schema1.

Garage 91tank là catalog preview cấp6. Ngoại hình lấy externalId thật từ level6 của catalog gốc (ví dụ Ichigo463), chỉ tank xuất chiến lưu qua API/profile. Đây chưa phải ownership/economy. Không dựng packet native giả, không lấy nhân vật/tài khoản capture làm người chơi mới. Các thao tác chưa port được chặn và có thông báo Việt.

Không thay renderer/trận gốc bằng lab dưới ảnh map; luồng trận nguyên tác vẫn cần port và kiểm riêng. Tài nguyên full client được copy không có nghĩa logic skill/skin/shop/PvE đã hoạt động bằng C#.


Historical accepted batch79 added the one-time20-kit group: Nezha, Naruto, Angel, Deadpool, Kaneki, Hades, Sasuke, Pumpkin, Kurumi, DarkKnight, Wolf, Shadowblade, StoneGod, Aquaman, NightWing, Apocalypse, Strange, Simayi, Elsa and Tsubasa. Registry79kits/232actives. Full Smoke PASS1089.NET checks, original-JS account adapter, static garage audit and77actual native WebSocket matches in `.run/smoke-722fdaafca3d46c4b34cfaa0bde845e0`;0build warnings/errors. Source fixtures120cases/27,452states include own/mixed/edge and live NPC snapshots, with131direct checks. Manifest `tests/fixtures/batch79-source-manifest.json` pins fixture and original-script SHA. Sourceaudit237unchanged/113partial124pending0complete.

New source mechanics include independent stocks/form cooldowns, finite roots/poison/fields, chakra/energy, Deadpool live lethal rescue, Nezha health-pool restoration, Sasuke substitution, explicit Pumpkin/Kurumi/Sasuke/SimaYi NPC lifecycles, Wolf forced basics, Naruto cleanseable hit-counter and Tsubasa owner-only reflection requests. Reflection uses existing custom projectile contacts; stationary NPCs retain their anchors. Kurumi virtual passive370101 is omitted from entry exactly as battle_entry.py; its actual R remains. All20kits have native self/other entry coverage at an epoch clock. Native Angel test first uses its actual form dash to approach; source attack range is never increased for acceptance. Runtime does not call Python.

The one-time20-kit request is complete; next batch returns10. No new browser/game window or ZIP was created. Full-battle AI/PK/PvE/skins/levels and map101 visual playability remain outside this evidence. Original source, vendor bytes, personal accounts and one-time aiduc0602 grant were not changed.
