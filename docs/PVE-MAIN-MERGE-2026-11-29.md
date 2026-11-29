# Bàn giao merge PvE vào main — 29/11/2026

## Phạm vi và lịch sử

Chủ dự án yêu cầu merge `feat/pve-world-boss` tại `66f3618acd5e27532ce4b48b0acd34bd19578014`, push main, giữ phụ bản đóng. Không deploy VPS, không cấp skin/tài khoản/thưởng, không mở game hoặc thay dữ liệu thật.

Đã fetch GitHub trước khi merge: main local và origin/main đều ở `8f23c72bc49687741b181f798a66098a6019f7bf`; feature local và remote cùng ở66f3618. Hai commit PvE2b91d6a/66f3618 đi thẳng từ8f23c72 nên merge fast-forward, không conflict, không squash/rebase/force push. Có thêm commit kiểm guard và tài liệu trên main. Full SHA phát hành là HEAD cuối được báo trong biên nhận bàn giao; không dùng66f3618 thay cho SHA đó nếu HEAD có commit tài liệu/kiểm thử sau merge.

## Mốc VPS dùng đối chiếu

Nhật ký `SA & Devops game` tại workspace `2026-11-22/ba-n/outputs/BANGBANG-VPS-DEPLOY-JOURNAL.md` ghi code/image đang triển khai là **`d6f831b76312329eb22c1b788f357ea748ff5063`**. Runbook các đợt review sau vẫn ghi chưa deploy quota/công cụ/cân chỉnh mới. Đây là mốc có bằng chứng trong tài liệu SA, **không phải xác minh trực tiếp VPS trong lượt merge này**. Nếu SA đã triển khai commit khác, phải đối chiếu lại từ full SHA thực tế trước khi deploy.

Hai phép so khác nhau:

```powershell
git diff --stat 8f23c72bc49687741b181f798a66098a6019f7bf main
git diff --stat d6f831b76312329eb22c1b788f357ea748ff5063 main
```

## Thay đổi so với mốc VPS d6f831b

| Nhóm | Thay đổi |
| --- | --- |
| Quota beta | Mẫu env/Compose:2trận đang đánh,1phòng chờ,10người thật toàn server,5người thật/phòng. Runtime Options/luật đếm và reconnect đã có; không thêm bot vào giới hạn người thật. |
| FE icon | Sửa tra descriptor/icon recast,63resource joins và18fallback cùng ô; giữ skillID/CD/charges. Có app.js và hai file csharp_skill_icons.* trong image. |
| FE preset | Nhãn mức Vừa không còn nói chuẩn nguồn. Không thay giao diện/map PvE để cho người chơi vào. |
| Cân chỉnh PvP có trước nhánh PvE | Vừa reaction/aim0.85/0.80, Khó0.50/0.30; Dễ giữ nguyên. Đạn trụ map bay0.65×, giữ nhịp bắn/sát thương/tầm. Không áp dụng giảm35% lần nữa khi merge. |
| Vận hành | Export/rehash, gói full skin theoSHA, collector tick/lock/DB/queue/WS/CPU/RAM dùng endpoint admin nội bộ sẵn có; không mở endpoint/cổng mới. |
| Nền PvE | Catalog49layout/44hard request, dữ liệu/script typed, cân bằng đóng băng M28, planner nguồn chương1–9, M29grading/HPledger. Không đồng nghĩa49controller hoàn chỉnh. |
| Combat201 | Bốn NPC/vũ khí/laser/burst, M43groundAI/tuần tra/native walk, nhiệm vụ/phục kích/cổng/boss/3mạng/hồi sinh/timeout, build trợ thủ và chốt điểm trong arena. Factory một người riêng; constructor/guard PvP giữ nguyên. |
| Shared code | Tách walker legacy giữ wrapperguard; bind iK từ kit(default PvP300); Daredevil chỉ tách thân dodge sang hook laser, Status/Slots/cast không đổi. Snapshot/round/reset PvP được kiểm hồi quy. |

So với main8f23c72 trước merge, các mục quota/icon/công cụ/cân chỉnh đã có sẵn. Phần mới là nền/arena PvE, helper binding, shared hooks tương ứng và kiểm/tài liệu; không tính lại các thay đổi cũ thành tính năng mới của PvE.

## Đã hoàn thành ở lớp nào, còn thiếu gì

| Thành phần | Trạng thái |
| --- | --- |
| Combat backend map201 | Đã kiểm với Python nguồn: NPC/AI/hình học/nhiệm vụ/HP/hồi sinh/timeout/grade/helper. Chưa chứng nhận trận PvE qua client. |
| Các planner map khác | Đã kiểm lịch/phase; objective/death/hazard/NPC/boss còn thiếu theo chương. |
| Luồng phòng PvE | Chưa hoàn thiện tạo/vào/rời/tải map/kết quả/khôi phục phiên. |
| Lưu PvE | Chưa có transaction progression/unlock/thưởng/receipt theoowner/run/pending khi đầy túi. Không cấp thưởng thật. |
| Boss thế giới | Controller/sự kiện/ranking/store chưa xong. Không dùng luật201 làm fallback. |
| Phụ bản mở public | **0map**. NativeBattleSession.MapIds không chứa93request solo hoặc40002. C600 room_type4 vẫn từ chối trước allocation. Không có env toggle mới để bật PvE. |

Kiểm bổ sung khi merge: gọi preflight với cả93request và40002 dù có hai tank hợp lệ; tất cả phải bị từ chối. Gửi C600 type4 qua WebSocket thật trên server thử phải trả lỗi1501/3997; cùng socket vẫn tạo phòng PvP kế tiếp được. Không sửa runtime để làm các ca này qua.

## DB, FE, asset và cấu hình

| Phạm vi | So với main8f trước merge | So với VPSd6 theo nhật ký |
| --- | --- | --- |
| DB/schema/migration/profile đã lưu | Không | Không |
| FE override trong image | Không | Có icon recast và nhãn Vừa; cần build lại image khi SA triển khai. |
| Art/vendor client/templates gốc | Không đổi byte tracked | Không có thay đổi nguồn tracked; inventory local được so với gói đã review, không chứng nhận file thực tế trên VPS. |
| Runtime content | **Thêm content/maps/pve-balance-source.json(1.809byte)** | Cùng file mới; nằm trong TREES của exporter nên bộ checksum/assetSet thay đổi. Không nói toàn bộ asset bundle giữ nguyên. |
| Env mới riêng PvE | Không | Không |
| Quota mẫu | Giữ2/1/10/5 | Thay các giới hạn cũ bằng2/1/10/5 nếu VPS vẫn ở baseline cũ. |

Đã rehash inventory local:22.051file,21.726import pin hợp lệ. So với manifest/checksums0a8692b đã được SA review khớp exportd6:22.050file cũ giữ nguyênSHA,0removed/0changed, chỉ thêmJSON1.809byte nói trên (SHA256 `0fe4178978e44d9deb0c4acd8411181a09f71f1815f7beecfd2e7e2b065ffd1c`). Báo cáo `.run/main-pve-merge-asset-audit.json` không phải manifest deploy và không xác minh byte đang nằm trên VPS.

Không có script SQL/migration cần chạy. SourceMaps/SourcePveMaps chỉ đọc dữ liệu tĩnh; không thay adapter PostgreSQL/SQLite hay PlayerState. Không truy cập DB/user saves thật. Cấu hình private/domain/secrets/keys/admin endpoint/RAM cap hiện tại phải giữ nguyên; không chép đè.env thật bằng template.

SA triển khai sau này cần giữ một replica, đăng kýpublicfalse và admin nội bộ:

```ini
BangBang__Beta__MaxActiveMatches=2
BangBang__Beta__MaxWaitingRooms=1
BangBang__Beta__MaxConnectedPlayers=10
BangBang__Beta__MaxHumansPerRoom=5
BangBang__Beta__AllowRegistration=false
```

Không đổi.env/VPS trong lượt này. GIT_SHA và BANGBANG_ASSETS_ROOT chỉ cập nhật khi có đợt deploy riêng được chủ dự án cho phép.

## Gói deploy và full skin

**Lượt này chỉ merge/push, chưa xuất gói deploy, manifest phát hành hoặc full-skin bundle mới.** Báo cáo inventory trong.run là phép so local, không phải manifest dùng triển khai. Giữ nguyên artifact0a8692b và gói full skin pin d6 cũ; chúng không đại diện main mới.

Khi được giao chuẩn bị gói, checkout HEAD cuối sạch và lấy đúng baseline VPS thực tế:

```powershell
$finalSha = (git rev-parse HEAD).Trim()
.\tools\Prepare-BetaRelease.ps1 -OutputDir ".\artifacts\beta-$finalSha" -PreviousCommit d6f831b76312329eb22c1b788f357ea748ff5063
```

Thay PreviousCommit nếu SA xác nhận baseline khác. Tool phải tự sinh manifest/hash, publish CLI fullskin từ chính SHA này; không sửa nhãn/SHA của gói cũ. Do có file content mới, nếu tái dùng art cũ trong thư mục phiên bản mới phải bổ sung file1.809byte từ đúng source release rồi verify toàn bộ payload bằng manifest cuối. Chỉ thấy art không đổi không có nghĩa đủ runtime content. Không dùng merge-base với main để suy ra delta so VPS, vì sau merge base sẽ là main hiện tại.

Rollback do SA thực hiện trong đợt deploy riêng: drain/maintenance, quay về đúng image/SHA/asset path đã ghi; giữ DB/keys volumes, không down-v hoặc restore DB chỉ để quay code. Toolfullskin cũ có thể từ chối khi Git/image/assetSHA khác; không bỏ các guard đó.

## Kiểm chứng bản merge

Full `tools/Smoke.ps1` **PASS30.486checks C#/HTTP**, gồm94preflightguard và1guard WebSocket mới. Hai build0warning/error; Node UI/icon/operator/account/restart/session,91kit qua89trận native và23lượt map PvP đềuPASS. Result `.run/smoke-01ea0162a71a45daa11ecbb68537c455/result.json`; log `.run/main-pve-merge-smoke.log`. Kiểm bản source sau fast-forward và sau khi thêm guard; các thay đổi sau Smoke chỉ là ghi tài liệu/kết quả kiểm. Build/kiểm foundation sau commit cuối xác minh lại HEAD trước push.

SQLite thử riêng, không dùng dữ liệu thật; không mở trình duyệt, không nghiệm thu PostgreSQL/VPS/Internet/tải thực/PvE-native hoặc pixel. Audit mới tại `.run/main-pve-merge-audit.log`:237module nguồn không đổi,157partial/80pending/0complete. Không suy diễn full game port từ sốchecks.

Full SHA main và xác minh remote cuối được lưu trong `.run/main-pve-merge-receipt.json` và gửi riêng cho chủ dự án, vì một file trong commit không thể tự chứa SHA của chính commit đó. Chưa xuất manifest hoặc bundle deploy; không dùng kết quả kiểm local như nghiệm thu production.
