# Bàn giao cập nhật và đo hiệu năng beta — 28/11/2026

Mục1/2 được làm tại `feat/beta-release-performance`, commit `0a8692bf00b71010a4aee6e222ce1756f1950e78`, đã push và nằm trong main. Các bước bên dưới là quy trình chuẩn bị/triển khai do SA thực hiện; không chứng nhận đã deploy. Gói `beta-0a8692b...` là artifact lịch sử của đúng commit đó, không dùng cho main mới. Bàn giao merge hiện tại: [PVE-MAIN-MERGE-2026-11-29.md](PVE-MAIN-MERGE-2026-11-29.md). Luôn lấy full SHA cuối để xuất manifest và publish lại full-skin tool.

## Phạm vi thay đổi

- Công cụ xuất asset nay bắt buộc tính lại SHA của mọi file được xuất, gồm cả file bổ sung ngoài import manifest cũ; kiểm byte/SHA mọi dòng import trước khi công nhận release. Không đổi byte asset gốc.
- Công cụ chuẩn bị release sinh manifest theo **HEAD sạch**, checksum FE override và gói full skin publish lại từ chính commit đó. Không ghi cứng SHA cũ hoặc bỏ khóa đồng bộ.
- Công cụ thu thập metric chỉ đọc endpoint có sẵn, không thêm endpoint/cổng, không sửa Caddy/quyền quản trị, không đổi backend gameplay/tick/network hay DB/schema.
- FE thay đổi trong bản trước là icon recast. Hai file `csharp_skill_icons.js/.json` đi trong `wwwroot` image, **không** nằm trong mount vendor `client/www`; nhớ build lại image, không chỉ thay manifest asset.

## Chuẩn bị gói tại máy dev

Commit các thay đổi đã kiểm tra trước; gói release từ chối source chưa commit để tránh manifest nói một SHA nhưng DLL chứa code khác. Python 3.10+, SDK đã pin trong `global.json`, dependency đã restore theo lockfile. Chạy từ root repo:

```powershell
$sha = (git rev-parse HEAD).Trim()
.\tools\Prepare-BetaRelease.ps1 -OutputDir ".\artifacts\beta-$sha"
```

Mặc định không chép lại khoảng 3 GB art. Gói có:

- `handoff-manifest.json`: full source SHA, loại gói, hash từng file bàn giao.
- `assets/release-manifest.json`, `assets/release-checksums.sha256`: SHA mới của release và hash thực tế toàn bộ asset được yêu cầu; `assetSetSha256` độc lập Git SHA, cho biết bộ byte asset có đổi hay không.
- `server-source-checksums.sha256`: byte của FE override và dữ liệu reference đi cùng image; không phải checksum của Docker image đã build trên VPS.
- `bangbang-full-skins-<sha12>.tar.gz` và `.sha256`: CLI publish lại + wrapper + manifest SHA từng file.
- `DEPLOY-HANDOFF.md`: bản tài liệu này.
- `source-review.patch`: diff source công cụ/test/tài liệu so với merge-base của `main`, để SA review phần chưa push; base SHA ghi trong handoff manifest. Không tự áp vào production.

Nếu biết commit đang chạy trên VPS, thêm `-PreviousCommit <full-SHA-cũ>` để source-review.patch và phân loại thay đổi so đúng mốc. Mặc định dùng merge-base với main, không tự nhận đó là phiên bản đang deploy. Các cờ thay đổi trong manifest chỉ xác nhận so với mốc này: `false` khi source liên quan không đổi, `null` là cần review chứ không tự đoán schema/gameplay; tài liệu hiện tại xác nhận đợt công cụ không đổi DB/runtime.

Đây là **gói metadata + công cụ**, không phải gói asset đủ để chạy ở máy trống. Khi cần full asset, thêm `-CopyAssets`; hoặc chỉ xuất asset bằng `tools/Export-BetaAssets.ps1 -OutputDir <new-dir>`. `-ManifestOnly` chỉ xuất manifest/checksum. `-RehashClient` vẫn nhận để tương thích lệnh cũ nhưng nay luôn rehash dù có cờ đó hay không. Chỉ có manifest không chứng minh đủ asset trên VPS.

## Cấu hình SA cần giữ/cập nhật

Trong `deploy/.env` thật, giữ nguyên domain, secret, DB/provider, key ring và các giới hạn CPU/RAM đã chỉnh trên VPS. Không chép đè bằng `.env.example`.

```ini
GIT_SHA=<full SHA từ handoff-manifest.json>
BANGBANG_ASSETS_ROOT=/srv/bangbang/assets/<full SHA này>
BangBang__Beta__MaxActiveMatches=2
BangBang__Beta__MaxWaitingRooms=1
BangBang__Beta__MaxConnectedPlayers=10
BangBang__Beta__MaxHumansPerRoom=5
BangBang__Beta__AllowRegistration=false
```

Giữ một replica app, không mở đăng ký public; không mở `/api/admin*` qua proxy. Không có biến metric mới phải thêm. Admin key vẫn chỉ ở `.env`/env container như hiện tại.

## Tái dùng asset cũ và triển khai (SA thực hiện)

1. Ghi lại full Git SHA/image tag cũ, immutable asset path cũ, cấu hình hiện hành và backup DB+keys. Mốc đang chạy phải lấy từ VPS, không mặc định là mốc local nói trên.
2. Nếu gói metadata-only: tạo **thư mục phiên bản mới** ngoài thư mục đang mount. Chép/reflink bộ `client` và `content` từ release cũ vào đó; không hard-link file có thể bị sửa, không đổi manifest trong asset release đang phục vụ. Chép hai file metadata mới vào thư mục mới. Nếu thiếu file hoặc hash khác, lấy payload full từ máy dev; không tự sửa checksum cho qua.
3. Chạy verifier sẵn có với **full SHA**: `sh ./verify-assets.sh /srv/bangbang/assets/<sha> <sha>`. Chỉ tiếp tục khi toàn bộ import manifest và release checksums PASS. `manifestOnly=true` chỉ nói gói bàn giao không kèm payload; verifier vẫn bắt buộc có payload thật. SHA checksum không thay xác minh nguồn tin cậy.
4. Qua SSH nội bộ, bật maintenance, chờ `safeToStop=true` (không còn selecting/active match); backup theo runbook cũ. Không tự cắt trận nếu chưa thống nhất người chơi.
5. Checkout đúng commit đã được chủ dự án cho push/đã bàn giao; cập nhật các biến nêu trên, build image với cùng full `GIT_SHA`/OCI revision. Recreate **app** với asset path mới, không scale thêm replica hoặc xóa volume. Backend hiện lưu trận trong RAM; restart không bảo toàn trận đang chạy.
6. Kiểm readiness PostgreSQL, đăng nhập/cookie, phòng/reconnect/kết quả/lobby, icon Sasuke/Ghost Rider; public `/api/admin/ops/metrics` vẫn phải bị chặn. Tắt maintenance khi sẵn sàng. Full skin là thao tác tùy chọn riêng; không tự cấp trong deploy.

Source công cụ đã push. Gói deploy phải được tạo lại từ HEAD sạch/full SHA cuối sau merge; không sửa nhãn/hash của gói lịch sử. Merge/push không đồng nghĩa đã được phép deploy VPS.

## Quay lui

Bản này không đổi schema/data migration. Khi có lỗi, bật maintenance/drain, giữ logs và mẫu metric, trỏ `.env` về **đúng SHA/image tag và asset path cũ đã ghi**, recreate app bằng image cũ có sẵn, kiểm readiness rồi tắt maintenance. Giữ volume PostgreSQL và keys hiện hành; không `down -v`, không tự restore DB chỉ để quay lui code. Không dùng image cũ cùng metadata mới. Nếu đã chạy full-skin grant, rollback code không thu hồi đồ đã cấp; cần quyết định dữ liệu riêng với backup/receipt. Không tự retry grant hoặc ghi SQL đảo ngược.

## Thu thập hiệu năng (SA chạy trên VPS)

Python stdlib, không cần package pip. Chạy trong SSH, từ repo đúng phiên bản; output là đường dẫn **mới** và nằm ngoài webroot:

```sh
cd /srv/bangbang/repo
python3 deploy/collect-performance.py \
  --deploy-dir /srv/bangbang/repo/deploy --project-name deploy \
  --duration-seconds 900 --interval-seconds 5 \
  --output /srv/bangbang/reports/two-matches-<unique-stamp>
```

Tool đọc GET `/api/admin/ops/metrics` bằng `docker compose exec -T app` qua loopback bên trong container. Admin key được đọc trong container, không đưa vào argv/host/stdout/file report. Host env không được âm thầm ghi đè `.env` Compose. Không có POST, maintenance, restart hoặc DB write trong collector. Yêu cầu đúng một app; nếu recreate giữa hai lần đọc identity, bỏ mẫu đó. Báo cáo chỉ ghi allowlist số liệu, không raw HTTP/header/error/username/connection string. Đo mỗi 5 giây có chi phí riêng; không nên chạy nhiều collector đồng thời.

Output: `samples.jsonl` (UTC bắt đầu request, nhận xong và requestMs để nhận biết collector/API đọc chậm; không gọi requestMs là tick time), `summary.json`, `report.md`. Exit 0 khi không lỗi; exit 1 khi thiếu/lỗi mẫu; Ctrl+C exit 130 vẫn giữ báo cáo đã thu. Ba lỗi liên tiếp thì dừng; không làm mất dữ liệu đã đo. Thư mục Linux quyền 700. Không ghi đè báo cáo cũ.

Nếu muốn đo ổn định sau khởi động, chờ ít nhất 30 giây để cửa sổ tick không còn các mẫu startup/JIT. Ghi rõ đo startup hay steady state. Chạy 3–15 phút với **hai phòng thực sự đang đánh**, ghi lại thời điểm người chơi thấy khựng. Báo cáo chứa tick tổng/sim/presentation/per-match/lateness p50/p95/p99/max; Outside lock wait/hold và DB inside/outside; queue byte tại lúc đo, socket timeout/disconnect/rate-limit delta; CPU/RSS/GC/allocation; số phòng/người/bot cùng mẫu. Mốc tick p99 cao nhất in cả snapshot để đối chiếu các yếu tố cùng lúc.

Giới hạn: metric backend là rolling 1024 mẫu (tick 50 Hz khoảng 20,48 giây; per-match và Outside có tốc độ phát sinh khác). Cửa sổ có thể chứa dữ liệu trước lúc bắt đầu collector; DB ít hoạt động giữ các mẫu cũ lâu hơn. Nếu counter lockedCalls/unlockedDbCalls không tăng, đừng coi DB percentile đó là truy vấn vừa xảy ra. Không cộng các cửa sổ chồng nhau, không trung bình p95/p99; summary chỉ ghi **maxObservedWindowStatisticsMs**, không gọi percentile toàn phiên. Counter delta loại mốc đầu mỗi runtime và phát hiện reset; peak chỉ là đỉnh đã lấy mẫu. Chưa đo mọi SQL/PG lock wait; Outside DB là đoạn thao tác có DB kể cả lỗi. Chưa tách riêng tick guard wait; CPU thấp không chứng minh máy/network khỏe. Queue không gồm toàn bộ bytes đang in-flight hoặc spike giữa mẫu. Không tự suy diễn nguyên nhân hoặc giảm tick/skill/hiệu ứng chỉ để số đẹp.

`--local-url http://127.0.0.1:<port>` cùng biến `BANGBANG_METRICS_TEST_KEY` chỉ dành cho backend thử loopback ở máy dev; không nhận host public, localhost mơ hồ, redirect hoặc proxy môi trường. Không đưa secret vào lệnh shell history. Không dùng cờ này để mở admin ra Internet.

## Kiểm chứng và việc để sau

Chạy `python tests/release-performance.test.py` và `python tests/full-skins-orchestration.test.py`; test CLI thật nhận thư mục DLL publish: `python tests/full-skins-cli.test.py <published-tool-dir>`. Test chỉ dùng fixture/SQLite giả riêng. Các số đo local và mock Docker không chứng nhận VPS chạy mượt; SA vẫn thử hai phòng 15–30 phút và tự kiểm backup/restore.

Chưa làm bulk grant nhiều account hoặc sửa lỗi beta không có repro. Ưu tiên sau khi có log: vào/rời phòng, reconnect, kết thúc trận, lưu dữ liệu, skin; giữ phạm vi gameplay gốc. Công cụ thêm bot Captain bị policy cấp6 chặn đã được ghi trong `SKILL-ICONS.md`, chưa sửa trong đợt công cụ này.

## Bằng chứng kiểm local của đợt này

11 kiểm thử operator bằng unittest PASS; 13 kịch bản điều phối full skin mock PASS, gồm lệch Git/image/asset và các nhánh lỗi/khôi phục. CLI publish mới chạy SQLite giả: canonical323, thêm322 khi có sẵn1permanent, lần hai thêm0, giữ ví/túi khác/tài khoản khác và từ chối owner không tồn tại. `tools/Test-Performance.ps1` build0warning/error và đọc thật6mẫu/10giây từ hai phòng/tổng2người2bot tại `.run/performance-496d3dce2bcc4ca8b87945d2855a48cd`. Đây là kiểm tích hợp collector, không phải benchmark VPS hoặc tải10người; cửa sổ ban đầu có startup/JIT. CLI/collector không gọi VPS hoặc dữ liệu thật.

Full Smoke cuối PASS tại `.run/smoke-7549ec90a45a41e2872e7f2a43a48030`: 2.837 kiểm tra C#, UI/icon/operator/account/portrait/restart/session, 89 vòng trận tank và 23 vòng map theo runner; hai build0warning/error. Provider SQLite thử riêng, không phải lượt nghiệm thu PostgreSQL/VPS mới.
