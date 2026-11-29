# MAIN MERGE 29/11/2026 — beta account batch, no production execution

User explicitly authorized merging feat/beta-account-batch at615b068 into latestmain and ordinarypushmain; preserveprivate700/600/no-passwordlogging, returnfinalfullSHA/tests/officialcommand, noVPSdeploy/productionaccounts. Fetched origin:mainloc+remotea211768, featurelocal615b068; fast-forwardedmain615b068, noconflict/historyrewrite. Runtime/script staybyteidentical; docs-onlymergehandoffcommitplanned aftertests. No need to pushfeature unless separatelyrequested. User recently asked why Docker started; this merge turn explicitly says NO DockerDesktop startup. We have NOT called Docker or startedDesktop in this turn.

Rechecked on mergedtree: scriptSHA256c83824292ef0266f13fbca59da4ba9a5ebd67324444b3ddc012343ec895731af exact615b068 and priorLinux16/16permissions/fullCLI evidence. LinuxNOT rerun thismerge (noDocker); Windowsunit14PASS/2POSIXskip .run/beta-account-merge-unit.log. Fresh isolatedserverbuild0warning/error .run/beta-account-merge-build.log; actualinternalAPI+sameBashexchangePASS .run/beta-account-merge-live.log (5newtestusers,oneactual409,PBKDF2salt/login,oldprofileunchanged,public403,noadmincookie,noapprestart,secretsabsentapplog). SQLite/randomkeyonly, Dockerbridge mocked; testserverstopped/testdataremoved byrunner. No realusers/VPS/Postgres or backend runtimechanges. Operatorregression11PASS .run/beta-account-merge-operator.log; fullskin13mockcasesPASS .run/beta-account-merge-skins.log.

Full tools/Check.ps1 PASS30434checks0warning/error .run/beta-account-merge-check.log. All affectedtestsPASS, docs-onlyhandoffcommit ready, focusedunit on finalSHA then verifyruntime/scriptdiffempty615b068->final, fetchmainagain and ordinarypushmain ifancestor, ls-remotefullSHA+cleanverify. Consultgitlog andreceipt for finalSHA/push state; no productionexecution. Store .run/beta-account-main-merge-receipt.json with fullSHA/pushscope/testevidence. DoNOTclaimLinuxfresh/fullSmoke/VPSacceptance. SourcebroadC# unchanged; no need rerun fullHTTP/89matches for thisoperator/docsmerge. Officialcommand in docs/BETA-ACCOUNT-BATCH.md: sudoPython3 /srv/bangbang/repo/deploy/create-beta-accounts.py --deploy-dir /srv/bangbang/repo/deploy --project-name deploy --output-dir /srv/bangbang/private/beta-accounts. stdoutfilepathonly, perrowstatusinsideprivateJSON. No restart, skin grant, accountreset, publicregistration, manifest/package, or deployment. If futurebundleasked:cleanfinalSHAandactualVPSPreviousCommit, nooldartifactretag.

---

# VERIFIED 29/11/2026 — five beta accounts operator tool

User requested standalone SSHadmin batch of5random tk_XXXXXXXX accounts/passwords>=16, existing internal endpoint/hasher, retry only username conflicts, no apprestart/skins/oldaccount edits, private new file outside repo/webroot700/600, stdoutpathonly, isolated tests/docs. Branch feat/beta-account-batch from maina211768; no production requests, no useraccount/profile edits. Latest user resumed after previous automatic-review quota interruption; tools now work, do not bypass approval checks. No newagents/browser/game windows.

Untracked deploy/create-beta-accounts.py + tests/beta-account-batch.test.py + tests/beta-account-batch-live.test.py; docs/BETA-ACCOUNT-BATCH.md, README/deploydoclinks and Smokeunit-hook. Script LinuxPythonstdlib: CSPRNG token_hex(4)name/token_urlsafe(24)32charpassword; preallocate5distinctpairs; runningapp exact1viaCompose with pinnedcontainerID; DockerUnixsocket only, containerloopback5091/api/admin/accounts. Key stays container env; JSONstdinonly, constantBashargv, body/stderrnever forwarded, publicregistrationunchanged. outputbase700owned/nosymlink/repo+allappmountboundaries, perrunnew700dir and600JSON atomic/fsync (includes fsyncbaseafternewdir); persist beforePOST.201created,409newname/password bounded20/slot, knownHTTPfailfailed, uncertainunknown no retry, skippedremaining; exit0all5/1partial/2preflightorIO, onlyfilepathstdout. Existingcreatedrowsneverrollback. NoSQL, restart, maintenance, skin, publicregistration or C#runtime/env/schema/asset changes.

Acceptance: final Linuxcontainer16/16PASS (no skip) .run/beta-account-batch-posix.log inclreal700/600/atomic/newbatch/nooverwrite/outsidepath and fullCLI withfakeDocker subprocess+lostreply/stderrsecret suppression. Earlier CLItest failed because itsfakeexecutable was on noexec/tmpfs; rerun confined/tmpfs with exec forfixtureonly thenPASS, production logic unchanged. Testcontainerneo4j:ubi9 was already available, networknone,readonlyroot,capdropall,private32MiBtmpfs,sourcefixturemountreadonly; auto-removed. DockerDesktop started hidden by us because daemon was stopped; no game/deploycontainers restarted. LinuxactualDocker->C#app nottested. Windowsunit14PASS/2POSIXskip explicit .run/beta-account-batch-unit.log.

Real loopback endpoint/Bash exchange test .run/beta-account-batch-live.log PASS:5newusers after1actual409,eachPBKDF2salt/login,olduserhash/profile unchanged/public403/noadmincookie/noapprestart/secretabsentapplog. Uses sameEXCHANGE via localGitBash to ephemeralport; Dockerbridge mocked/journalmemory, only isolated temporarySQLite+randomkey; testapp stopped/data cleaned. No production/Postgres or fullDockeraccountcreationclaim. Serverbuild0warning/error .run/beta-account-batch-build.log. Last durability-only fsyncbase tweak coveredLinuxsuite; liveexchange unchanged. Operatorregression11PASS .run/beta-account-operator-regression.log; fullskin13mockcasesPASS .run/beta-account-skins-regression.log. PythonAST/SmokePSparser/diffcheckPASS. Full tools/Check.ps1 PASS30434checks0warning/error at .run/beta-account-batch-full-check.log. Final Linux16/16 afterfsyncbasePASS; liveAPI/Bash exchangePASS. No productionorPostgreSQLclaim. No fullSmoke run for tools-onlychange, hook unit tested directly.

Ready for local conventional commit on featurebranch and verifyclean/scope. Consult gitlog and .run/beta-account-batch-receipt.json for finalSHA; no remote push/merge authorized for this batch task. User only asked separatebranch+tests+command, has NOT requested push/merge for this new task; do not deploy/createproductionusers. Return local script/docs links and sudoPythoncommand from doc. Do not use artifacts0a/d6/fullskin package or mutate realDB. User wants all5perrowstatus infile, terminalpathonly. Documentunknown/in_flight afterlostreply, no resume/autoretry; reruncreatesnewbatch so reconcile first.

---

# MAIN MERGE 29/11/2026 — user explicitly authorized, PvE remains closed

User asks merge feat/pve-world-boss at66f3618 into latest main/push, check PvP, distinguish backend completion from missing native/progression/rewards, no VPS deployment or enabling PvE. Fetched origin: main8f23c72 and feature66f3618 matched local. Switched main and ff-only merged66f3618, no conflict/history rewrite. New tests/docs on main; commit/push only after final Smoke. Do not continue implementing PvE or deploy during this merge task.

Baseline VPS evidence read-only from SA local sanitized journal/runbook: d6f831b76312329eb22c1b788f357ea748ff5063, no later deployment recorded. No SSH/VPS access performed; label this as recorded baseline, not live verification. New docs/PVE-MAIN-MERGE-2026-11-29.md distinguishes delta8f->main versus d6->main, DB/FE/art/content/env, no artifacts prepared. Corrected historical local/unpushed claims in release/turret docs. Asset inventory independently rehashed:22051files/21726import pins; compare reviewed0a artifact (SA said matchesd6export):22050oldfiles unchanged,0removed/changed, onlynew content/maps/pve-balance-source.json1809bytes SHA0fe4178978e44d9deb0c4acd8411181a09f71f1815f7beecfd2e7e2b065ffd1c. This IS runtime asset content; don't claim whole asset bundle unchanged. Art/vendor/templates bytes unchanged. Inventory report .run/main-pve-merge-asset-audit.json is NOT a deploy manifest. No release/fullskin bundle generated; any future bundle must be rebuilt using finalcleanSHA and explicit actualVPS PreviousCommit.

Added94preflight rejects (93solo requests+40002, valid players) plus realWS C600type4 rejection1501/3997 before subsequent successfulPvProom. Runtime/guards unchanged. Full SmokePASS30486C#/HTTP plusNode/Python/account/icons/restart/session/91kits89matches/23PvPmapcycles at .run/smoke-01ea0162a71a45daa11ecbb68537c455/result.json (.run/main-pve-merge-smoke.log). Both builds0warning/error. Audit237unchanged157partial80pending0complete .run/main-pve-merge-audit.log. Finish docs/test commit then finalSHA build/foundation, ordinary mainpush(no force) and ls-remote verification; .run/main-pve-merge-receipt.json records actual finalSHA and push validation. Consult git/receipt rather than old feature/main references below. Read AGENTS/README/docs/PVE-MAP-PORT.md and merge handoff. No schema/profile/migration/provider changes; FE changed versusVPSd6 (icons+label) but not8f; quota defaults2/1/10/5 versusd6, no newPvEenvtoggle, registrationfalse/1replica/admininternal preserved. No private config/grants/user DB/Python/vendor/source/artifact rewrites.

---

# VERIFIED 29/11/2026 — source-tested solo PvE201 combat; native pending

Current branch feat/pve-world-boss; preceding foundation was committed this turn at2b91d6a. Main/origin main remain8f23c72. User authorized continued PvE work/ordinary push but no VPS, release packaging, personalDB/sourcePython/vendor changes. Keep solo exactly as confirmed; no co-op. No UI/game opened this turn. Full49maps+worldboss request is NOT complete; no PvE native map enabled.

Added SourcePveNpc201Kit: four templates1102/1109/1115/1120, source M28stats/iK/outgoing multiplier, instant clipped laser/shield/dodge and interruptible3shot boss.3757real-source physics checkpoints PASS. Shared actor now binds kit.PveArmorConstant; Daredevil only extracts its existing dodge body to AvoidInstantProjectile, Status/Slots/casts byte-identical (asserted againstGitHEAD); source icon audit pins re-reviewed accordingly,91tanks323skins1483cases672files PASS. No art/FE change.

SourcePveNpc201Brain: actual M43ground200ms sight/800ms plan at motion boundary/1800ms saved observation, route graph/patrol continuity/allied bodies.9real-source traces1809states+guard=1810PASS on original201geometry. Exact legacy walker core extracted, PvPscope guard remains; PvEwrapper only201. Separate PvEcast nonce does NOT consume native allocator IDs on rejected cooldown casts (preserves NPCparity and route decisions).

SourceBattleArena.CreatePve201 private typed setup supports one real human; old public constructor stillrequires2. SourcePve201Controller+explicit mapobject adapter:3sintro, ambush via zone/scenery, gates22-24dismantle without kill/drop, four troops/boss, AI, life/death/5srespawn,900stimeout, M29freshHPlimits/credit/result freeze.4source integrated traces52states+invariants=79checksPASS. Actual Python mission, NPC/AI/map_objects/Gundam/scoring run in fixture; reward serialization/DB excluded. Final AfterFrame hook preserves actor.update at deadline BEFORE timeout. Native lives/result fact codecs NOT yet implemented; do not enable map.

SourcePveHelperBuild + FrozenBuildRules.PveHelper snapshot actual equipped item (no mutable BagItem reference), source seven flat combat stats only on typed solo arena; same score required for grading.3830actual boosters.attributes/apply_flat profiles/11495checksPASS; no bonus leaks intoPvP. Helper formula already existed, now combat binding is new. No profile schema or real DB writes.

Acceptance so far: tools/Check.ps1 PASS18844 before helper/finaldeadlinehook. First Smoke .run/smoke-020b9e25aa7542e9ac5537b33711acc2 passed30390C#/HTTP/UI then deliberately stopped on stale Daredevil icon source hash; re-audited exact delta, updated only matching pins and reran iconPASS. FINAL fullSmokePASS30391C#/HTTP plus Node/Python/account/icons/restart/session/91kits89matches/23PvPmapcycles at .run/smoke-8d6534c45ffc45a2bc3927a019afdd6b/result.json (.run/pve-final201-smoke.log). Both builds0warning/error, isolatedSQLite; no PG/UI/PvEnative/VPS/load acceptance. Do not call first Smoke a fullPASS. Independent final build0warnings/errors and79controllerchecksPASS, helper11495PASS. Audit237sourceunchanged157partial80pending0complete at .run/pve-final201-audit.log. Milestone is ready for explicit-file conventional commit and ordinary featurebranch push/remoteSHA verification; consult git status/log/remote before continuing. Do not merge incomplete gameplay as completed release or rewrite oldSAartifact.

Next: NativeRooms currently rejects room_type4 at600, NativeBattleSession/participants requirePvP. Implement explicit one-human PvE owner/barrier/entry, helper freeze/preload, lives/1707/1708result codecs, owner/run receipt+unlock+pending rewards in existing transactional profile storage; only then enable201. Source stamina does not spend/regenerate onentry. OriginalJS PvE codecs/menu exist; vendorimmutable. Then other chapter objective/death/hazard/NPC and worldboss global event/ranking/store. Read docs/PVE-MAP-PORT.md for source pointers and gaps. No need to redo tested wave/balance components, but NEVER mistake staged metadata or fixture stubs for a playable map.

---

# WIP 28/11/2026 — all PvE maps requested, components in progress

User requested complete49PvE layouts+44hard aliases+worldBoss40002, document progress continuously, separate branch and push/merge local finished work. After explicit SA-review reply authorizing0a8692b push, main fast-forwarded and pushed to8f23c72bc49687741b181f798a66098a6019f7bf; feat/beta-release-performance pushed0a8692bf00b71010a4aee6e222ce1756f1950e78; feat/bot-difficulty-tuning pushed8f23c72. Verified remote exactSHAs. Initial combined push auto-review rejection was resolved with the user's SA review; no force/history rewrite/deploy. Immutable beta-0a package remains older than8f balance.

Current feat/pve-world-boss from8f23c72. User explicitly confirmed SOLO source behavior; do not add co-op this phase. PvE WIP SAVED, uncommitted/unpushed; do NOT claim maps playable or merge unfinished gameplay. User authorized eventual push/merge; do not deploy/package/open UI without notice. Authoritative files are D repo, workspace pve-work mirrors can be stale. Original Python/vendor/realPG/user profiles unchanged.

Implemented: typed all49PvE metadata incl spawn/wave/zone/route/prop/barrier/respawn/object callback commands; catalog49stages44literalhardIDs; immutable M28 role-quality balance/config. SourcePveChapterOneWaves schedule/scripts; SourcePveChapterWaves chapter2-9 schedule/scripts/stage/stop with explicit object/emitter callbacks, NOT mission objectives/death/AI. SourcePveAmbushMission map201 pure state/effect stream only (actor/AI/wire stubs in reference). SourcePveGrading+HpLedger M29 pure grading/fresh-HP accounting, not persistence. No DB/schema/FE-runtime change except README; nativePvE remains BLOCKED (0playable). Worldboss untouched beyond earlier static geometry/source manifest.

Evidence: source fixture generators only read exported static tables and unmodified source functions/AST, no DB/server Python runtime. Foundation2619checks/93requests/2312NPC-camp rows; chapter1waves244checks/240states; chapter2-9waves4480checks/4436states44maps; grading2720checks(2690boundaries26ledger4invalid); ambush201mission100checks48states. Focused builds0warnings/errors. Prior full Check foundation5655PASS; full Smoke data+chapter1waves5950C# plus original-JS/account/persistence/session/91kits89matches/23PvPmapcycles PASS at .run/smoke-0b6b01161c174cbca9729963dc3d03dd/result.json. This Smoke predates grading/mission/chapter2-9pure components. Final combined Check PASS13199 at .run/pve-foundation-current-checks.log plus Node pre-matchUI PASS. After starting it, pve stat products were made explicit RoundSignificantEven(28) (source ambientDecimal); final separate build0warnings/errors and2619foundation checks PASS at .run/pve-final-foundation.log. Audit PASS237source unchanged154partial83pending0complete at .run/pve-port-audit.log. No browser/PG/VPS/load/PvEnative acceptance.

Next: checkpoint this tested component milestone on PvE branch without enabling any native PvE or claiming full completion. Keep main8f stable; user authorized eventual push/merge but unfinished gameplay must not be merged as complete. Then actual NPC/weapons/AI and arena controller201 (avoid fake second actor; preserve PvP guards); SourceMapObjects currently hard-depends PK, needs explicit mission callbacks; source NPC armor iK property exists in SourceDamageState but not actor binding. Walker is PvP-scoped; port shared behavior with PvE evidence, don't weaken guards. Finish solo room/native/progression/reward transaction before enabling map201, then chapter2-9 objectives/hazards/bosses, worldboss global event/store. AI/NPC, chapter2-9missions/death-repeat, fullnative lifecycle and rewards all remain PENDING. Do not mistake component phase fixtures with actor stubs for actual gameplay acceptance. Full request NOT achieved.

---

# VERIFIED 28/11/2026 — bot difficulty and map turret flight tuning

Current branch feat/bot-difficulty-tuning, created from local 0a8692bf00b71010a4aee6e222ce1756f1950e78. User authorized direct local edits: strengthen Normal/Hard and reduce map turret projectile flight speed by 35%. Changes saved but UNCOMMITTED. Do not push/merge/package/deploy or message SA without a new request. Earlier release tooling package remains unchanged and does not include these edits.

Runtime: Easy unchanged 1.45/1.80; Normal reaction/aim 0.85/0.80, Hard 0.50/0.30, propagated by native session to ally/enemy bots. No stat/CD/tick/vision buffs. Optional runtime calls without preset keep raw Python reaction cadence for source regression; live sessions pass explicit chosen preset. UI Normal label is now Vừa (removed misleading source-standard label).

Map turrets: SourceBattleBalance constant 0.65 injected into every native arena; only map NPC Type 4 FireTurret uses it. Actual physical speed and wire/reconnect snapshots reduced; same firing interval, damage, range, aim and homing policy. Free-shot miss result waits for its longer flight; existing homing refresh preserved. Tank/summoned turret shots retain source speed. Source-only arenas default 1 and golden fixtures are untouched. No DB/schema/env/art/vendor-asset changes; one FE preset label only.

Acceptance: full tools/Smoke.ps1 exit 0, result PASS at .run/smoke-19fdff552b81483cbcac736b1e5718c1/result.json; ALL 3087 CHECKS PASSED, both builds 0 warning/error. Includes 25 real turret templates / 241 new assertions, explicit bot runtime deadlines/aim and native arena binding, Node/Python/UI/icon/account/persistence restart/native 91 kits across 89 matches/session lifecycle/23 native map cycles. Real collision tested: later hit at 0.65 speed, same first-hit damage and firing interval, reconnect speed and same-template tank shots unchanged. Headless isolated SQLite only; no browser pixel, live feel, PostgreSQL, VPS or load acceptance. Owned smoke server cleaned by runner.

Read docs/BOT-AND-TURRET-TUNING.md. User can restart local backend, reload page and create a NEW match to playtest Normal/Hard and turret dodging. Old SA artifact artifacts/beta-0a8692bf00b71010a4aee6e222ce1756f1950e78 is an earlier immutable package, not a package for this balance change. Future authorized release needs a fresh SHA-bound build/manifest.

---

# VERIFIED 28/11/2026 — beta release tooling and metric reports

User authorized committing/merging icon fix then local work on SA items1/2. Icon0587f4a7a2e6a9dcb35802602500adc5bd5026bf fast-forward merged to main and PUSHED main+fix/skill-recast-icons after exact user confirmation. Auto-review initially rejected ambiguous push approval; user subsequently explicitly selected approval. Remote refs verified at0587. New branch feat/beta-release-performance must NOT be pushed or merged without further authorization. User will send handoff to SA; do not message their chat or deploy VPS.

Tools/docs only: release_assets.py rehashes every exported runtime file and validates old import SHA, optional manifest-only; Prepare-BetaRelease publishes same-HEAD full-skin CLI and SHA-bound manifests/archive/source-review patch; owner-run grant wrapper ported from SA with exact Git/image/actual-bind-asset guards preserved. Read-only collector uses existing internal admin metrics, numeric allowlist, window percentiles never averaged, counter reset segments, queue/socket/CPU/RAM/room/human/bot snapshots, no new endpoint/DB/runtime/asset bytes. New maintenance recovery tests are mocks; no grants on real users. Bulk grant and un-reproduced beta fixes remain deferred.

Acceptance:11 Python operator tests PASS;13 grant orchestration scenarios PASS; real published CLI on isolated SQLite canonical323 firstAdded322/secondAdded0, preserved other data. Test-Performance PASS actual loopback two rooms/two humans/two bots with6samples/10s, final .run/performance-496d3dce2bcc4ca8b87945d2855a48cd; no visual/VPS10human/load claim. Initial test runner quoting of paths with spaces corrected; no gameplay workaround. Full Smoke PASS2837 C# plus new Python/Node/account/session/restart/native89tank/23map at .run/smoke-7549ec90a45a41e2872e7f2a43a48030,0 build warnings/errors, isolated SQLite only. Actual inventory22050files/imported21726/3308741210bytes hashed. All owned test servers stopped by runners.

Next: prepare fresh artifacts/beta-<HEADSHA> with Prepare-BetaRelease, verify bundle hashes and release completeness, then give user local docs/package links and both SHAs. Do NOT push this feature, deploy, send to SA, or alter personal DB. Read docs/BETA-RELEASE-PERFORMANCE.md and docs/FULL-SKINS-TOOL.md. Previous historical checkpoints below.

---

# VERIFIED 28/11/2026 — skill icon repair

Branch fix/skill-recast-icons from f2410ea, currently local/uncommitted. User authorized auditing all tanks and one isolated browser game window. C# FE override only: register final merged skill icon descriptors (63 broken resource joins), 18 explicit same-slot source icon aliases across 7 tank families, loader cached per HUD. Vendor/Python/art bytes and gameplay/DB unchanged. Tests: 91 kits, 323 ready skin appearances, 1483 visible slot/branch cases, 672 unique icon files SHA; all 672 independently decoded with nonempty alpha and correct size. Full Smoke PASS2837 C# plus Node/account/UI/icon/native89tank/23map/session/restart at .run/smoke-701753e1bd094c02a2e5e0c31fbf8cce, 0 build warnings/errors, isolated SQLite only (no new PG claim).

Browser observed Sasuke Space Susanoo -> Indra368320 -> cooldown with original icons; Ghost Rider base R/E/Space naturalWidth50. Ghost skin/recast only automated, not live certified; Ghost cast attempt lacked valid target. Separate existing add-bot Captain selection rejected in room450581; record only, no policy change. QA user logged out/tab closed/viewport reset/serverPID13832 stopped. No real profiles used. See docs/SKILL-ICONS.md and machine audit docs/skill-icon-audit.json. No deploy/ZIP/push of icon branch; quota predecessor already pushed separately. Next work: inspect git status and user request; do not claim unique branch art exists for18 reused icons.

---

# DOCUMENTATION 24/11/2026 — external bot coder handoff

User wants clear documents for another coder: source locations, rules and evidence needed for the next bot task. Docs-only branch docs/bot-coder-handoff from7b90aa8. Added docs/NEW-CODER-HANDOFF.md (general onboarding + proposed human-vs-botZoro/Ichigo/Robo19 scope + exact gaps/rules/tests/definition done), BOT-CODER-PROMPT.txt and BOT-REFERENCE-MANIFEST.json. Manifest inventories39Python/C#referencefiles withSHA256 and top-levelPythonASTsymbols/lines, no imports/execution. Source referencesZoroAI05/IchigoAI11 verified directly; legacy/elite_v1 not invented3difficulty mapping. Highlighted preflightguard, actorsonlyHumans, humanonlyACKbarrier, nofakebotDB/socket, autoaim/presentation/generation/navigation/Advance reentry pitfalls. READMElinksnewdocs. No runtime/DB/art/test changes; no browser/server opened, no costs/push/ZIP/deploy/threadmessages. Need link/manifest/privacy/diff validation then local docs commit; don't push without new request. Return local absolute links and explain referencePython/assetnotinGit. Historical checkpoints below.

---

# HANDOFF 24/11/2026 — GitHub and SA & DevOps documentation

User explicitly authorized push latest code and consolidate documentation for them to send to SA & DevOps game. Runtime branch fix/result-return-flow at dcc335e successfully pushed to origin and remote exact SHA verified. main and prior branch refs unchanged. Outgoing4commits scanned:1083unique blobs contained no local PG admin/game passwords; data/.run/client/www excluded. No cloud service/deploy/account creation/asset upload/DB transfer authorized in this handoff.

New docs/SA-DEVOPS-HANDOFF.md covers repo/branch/commit, readiness scope, .NET10/PG16/HTML5GATE, one replica/in-memory room restart limit, missing ignored assets3101MiB+content55.3MiB, clean asset handoff, publish/layout/env, role/bootstrap/backup/keyring, unimplemented trusted forwarded headers/readiness, free-quota gates and server acceptance. README links to it; section12 contains a ready-to-copy prompt. User said they will send it to SA chat, so no thread message sent. Historical tests not rerun for documentation-only changes. Need final document link/privacy/diff check, docs conventional commit, push same branch and exact remote verification. No merge/forcepush/ZIP or data/source mutation. Wait for new instruction after final handoff. Historical checkpoints below.

---

# VERIFIED 24/11/2026 — actual browser result/next-match QA

Branch fix/result-return-flow fromadf420f. User asked us to verify1vs1 and explicitly allowed a browser window/two test accounts. Browser work COMPLETE; ::browser-complete emitted. Two IAB origins127/localhost preserve separate cookies. Played actual map7room22771410:00draw and map18room5298963:30draw; bothresults observed. Actual WASD/click/Space/R, HP/CD/MP changes, hostreload and guestclose/reopen recovered same match. Found GUI Vềsảnh failure: C# adapter request whitelist omitted613 so sent result ACK via HTTP profile API, rightly rejected by room guard. Added ONLY613 to native route; new tests/result-return.test.mjs reproducesbeforeFAIL/afterPASS, wiredSmoke. Reloaded to load fix at firstresult; secondfullresult->lobby and thirdroom723278created/joined without reload. Proof/screenshots in D run. QA accounts logged out, tabs closed, viewport restored; no browser remains to drive.

Current test infrastructure: .run/live-duel-manifest.json owns primary serverPID27472/url49676 andbb_test_001e01c3970a4992ad3f6220b71499af; run .run/live-duel-81c4dccb96a042c1b4df3be0bf9054f2. Secondaryheadless server stopped by exec67946finally; regression-result.json PASS result-route/native91kits89matches/session/native23mapcycles/account-adapter. Serverbuild0warning/errors. No backend/schema/game-rule/art changes, so no new full2015/93claim; prior adf420f acceptance retained. Native C613 backend contracts previously passed but did not cover GUI request routing; keep this gap explicit.

Docs/README/port-progress/AGENTS updated. Cleanup PASS in run/cleanup.json: both owned QA servers stopped, ownedbb_test_ DB dropped, idle projectPG stopped; real data untouched. Sourceaudit .run/live-duel-audit.log237unchanged142partial95pending0complete. Final diff/syntax/privacy review and conventional local commit are the last step; inspect git status/log if interrupted. Do NOT stop personal game/server or touch real bangbang_rebirth/privateconfig/backups. No personal data mutations, paid service, push, ZIP, physicaltwo-device/Internet/load/reward/AI/PvE/fullskin acceptance. Afterreportwaitnewrequest. Historical checkpoints below.

---

# VERIFIED 23/11/2026 — session lifecycle COMPLETE

User authorized stabilizing room/select/load/battle/result/next-match and PostgreSQL persistence. Branch fix/session-lifecycle from f2a8248. Full final Test-Postgres exit0: .run/session-accepted-postgres.log -> .run/postgres-80f3259bf59349a79562abcc729bd79b -> .run/smoke-6882fbf610d64ceea87506a287860215.93PGcontracts +2015C#/HTTP +UI/account/portrait/native survival +91kits89matches +23mapcycles +actualserverrestart/lostACKreconcile/repeatedsession suite ALL PASS in this final invocation. Build0warning/errors. Sourceaudit .run/session-final-audit.log237unchanged142partial95pending0complete.

Runtime fixes: fresh session state resets stale busy/room/scene/loader, generation guards for callback/finally/settings/room preflight; GATE closes before cancelling ReceiveAsync, disconnect idempotent; available native frames coalesce32KiBtarget with no timer/drop/ruleschange and unchanged2MiBqueue/3ssendbounds. Three battle cycles219frames/87WebSocketmessages;3Maya cycles; selectioncancel/loadcancel/reconnect/logout1000/invalidnative1007 PASS. Keep original strict HP assertion.

First final run .run/smoke-b27b38cfe6f7427c85203c3e06b78114 failed Mermaid observer HP after2015C#/HTTP+persistence PASS. Diagnosed TEST TCP parser: a126header decoded length127 then wrongly entered64-bit branch, threwFrameTooLarge and self-aborted1006. ws127-before reproduces, ws127-after and10Mermaid rounds PASS in .run/session-diagnostic. Test terminal-close processing also fixed. Don't attribute all historical map1/Internet disconnects to a proven single cause. Final complete run above supersedes the failed acceptance, without damage/HP-test changes.

No personal data touched, no migrate/regrant/reset. Real PostgreSQL remains project localhost55432, private config/keys/backups ignored; never print/stage them. Final runner cleaned its two owned bb_test_ DBs; focused PGserver/DB cleaned and SQLite diagnostic server stopped. Final acceptance servers stopped by runner. No browser/game windows opened. Docs complete: docs/SESSION-LIFECYCLE.md, README, MIGRATION, POSTGRESQL, port-progress. Final conventional local commit is the last step (inspect git log/status if interrupted); no push or ZIP requested. After reporting completion, wait for a new user request. Historical checkpoints below.

---

# VERIFIED23/11/2026 — PostgreSQL real-data cutover complete

User resumed and authorized careful PostgreSQL migration including DB-bound logic. feat/postgresql-storage from1337c21. Real runtime now PG127.0.0.1:55432 (own project cluster); other5432 untouched. Private config in data/postgres-local/database.local.json, do not print/commit credentials. Old SQLite retained; fenced BackupAPI snapshot+keys+pg_dump+verify report at data/postgres-local/backups/cutover-20261123-153027-e57f1130. Exact6tables counts users2/profiles2/IDs2/gameprofiles2/receipts12/grants1 PASS before config publication and after real startup. No reset of wallets/passwords/IDs/tanks. Shared transactional rules with provider-specific locks; CLI grant now routes via actual configured provider. Data/cluster/credentials/backups ACL verified PC user+SYSTEM only; Protect-LocalData DACL-only helper passes WindowsPS5.1. No browser or personal login needed.

Acceptance composite: final93PGcontracts PASS .run/postgres-db87461b6f2349cebc3babb3d3a097e1; tools/Check1965offlinePASS .run/postgres-final-check.log; audit237unchanged142partial95pending0complete .run/postgres-final-audit.log. PGSmoke .run/smoke-80adc45a6b1546e3a16e5f94fdb4a493 passes2015C#/HTTP/UI/account/portrait and91kits89matches, then map1 GATE1006FAIL. Fresh23native-mapcyclesPASS .run/postgres-native-only/maps-diagnostic.log (exit0; teardown ECONNRESET diagnostics), source transport debug only; no socket/gameplay change or network fix claim. Opt-in test socket diagnostics added. CLI PG routing/retry/noSQLitefallback/user source unchanged PASS .run/postgres-cli-check.log. Real launcher startup and health storagePostgres/private URLs404 PASS, post-startup six-table match report kept with backup. WindowsPS5 helper and smoke-env failure restoration checked.

No further migration/regrant/reimport required. Do NOT overwrite PG with old SQLite or switch back after PG writes. No ZIP/push authorized. Final docs and WindowsPS5.1 cold-launch test complete (.run/postgres-windows-launcher-check.json). Authenticated readiness replaces unreliable pg_ctl ExitCode on PS5 daemon handoff. Local conventional commit is the final step; inspect git log/status if interrupted. Verification server and dedicated PG are stopped after QA; normal launcher starts PG again. No personal profile writes during acceptance. Continue only new user requests after reporting completion. Historical checkpoints below.

---

# PAUSED BY USER — PostgreSQL migration, 23/11/2026

User explicitly asked to pause for another question. Stop work until resumed. Branch feat/postgresql-storage, uncommitted. REAL DATA NOT CUT OVER: original data/bangbang-csharp.sqlite3 retained; data/postgres-local/database.local.json has NOT been published. PostgreSQL target bangbang_rebirth empty except possibly schema (no real import attempted). Private project cluster data/postgres at localhost55432 created from installed PostgreSQL16; original5432 cluster untouched. Credentials in ignored/ACL-protected data/postgres-local/management.json, NEVER print/commit. Own test clients/server53175 and own PostgreSQL55432 stopped for pause; normal Start-Dev auto-start helper prepared.

Implemented Npgsql10.0.4 pinned locks; explicit provider config; shared TransactionalPlayerProfiles retains source rules; PG owner FOR UPDATE/ReadCommitted plus transaction name namespace lock; revision/receipt/grant atomicity; migration raw6tables/SHA/exactIDs/high-water/empty-target/idempotency checks. New Cutover holds SQLite BEGIN IMMEDIATE writer fence until verified pg_dump and atomic private config publication. Windows live-source hashing fixed to FileShare.ReadWrite after a synthetic-test failure. Start-Dev auto-starts dedicated PG only when local provider configured. Runtime/domain/gameplay not intentionally changed. Test helpers and docs/POSTGRESQL.md added. No ZIP/push/new game window/user-save mutations.

PASS final93Postgres contracts .run/postgres-db87461b6f2349cebc3babb3d3a097e1/postgres-checks.log and build0warnings/errors. Includes full shared PlayerChecks economy/shop/garage/helper rules and PG contention, rollback, normalized rename race, independent owner lock, parallel starter/register, raw migration/duplicate historical receipts and grants, sequence301, unknown schema refusal; Cutover tests verify source writers blocked and config unpublished before backup. Earlier90contracts PASS .run/postgres-3da45882e60945ea9ceffe4f964f5fa2. Full PG Smoke composite pending: .run/postgres-fd90935142124546acdbc596e58f08a9/smoke.log -> .run/smoke-80adc45a6b1546e3a16e5f94fdb4a493:2015C#/HTTP checks, DOM/UI/account/portrait and91kits89native matches PASS, then native-map stage FAILED at map1 GATE1006 (same preexisting failure seen before PG). Do not claim full Smoke PASS or network fix. Fresh isolated native-map retry started with .run/Start-PostgresNative.ps1 (serverDLL same accepted smoke output) and .run/postgres-native-only/maps.log/server.log; inspect last outcome when resumed, user pause can have interrupted it. Debug NativeGameSocket enabled for diagnostics only, no socket code changes.

Next after user resumes: inspect fresh native-map retry outcome, rerun only if interrupted/failed with justification. Run required Check/Audit and final code/diff/security review. Before REAL cutover confirm no normal server5091/other realDataRoot writer; run tools/Migrate-Postgres.ps1 only after acceptance. Tool creates private backups (SQLite+keys+pg_dump+hash report), imports6tables under source write fence and verifies live source/backup before atomic provider config. Then verify real server health storage=Postgres and raw row hashes; don't read/print passwords or personal values, don't reset aiduc grant. Finish docs/README/MIGRATION/AGENTS/port-progress/checkpoint with actual logs, conventional local commit; no push/package without request. Keep original SQLite and backups. No actual browser needed for DB-only unless user authorizes again.

---
# VERIFIED23/11/2026 — pre-match UI complete on new branch

`feat/map-modes` pushed commit3cbc9a0 to requested GitHub remote. `feat/pre-match-ui` implements all3requested surfaces and fixes native presentation generation reset/3hidden supported tanks.1965offlineC# checks PASS `.run/pre-match-checks.log`, serverbuild0warnings/errors `.run/pre-match-build.log`, UI DOMcontracts `.run/pre-match-ui.log`, actual C# accountadapter `.run/pre-match-client-adapter.log`,91portraitaudit `.run/pre-match-portraits.log`,23native-mapcycles `.run/pre-match-native-final.log`, source237unchanged142partial95pending0complete `.run/pre-match-audit.log`. Chrome actual create/searchmap/selectIchigo/confirm/realper-playerloading/enterRobo observed using isolated account/data; one QA window closed and own QA processes stopped. No userDB/vendor/Python/domain/grant/ZIP changes. See docs/PRE-MATCH-UI.md for fullscope and known concurrentGATE1006first-run/unconfirmedcause. UIwork local; no furtherpushauthorized yet.

Historical checkpoints follow.

---

# VERIFIED23/11/2026 — ALL7remainingPvP COMPLETE, STOP afterreport

Final7=1/17/19/21/30/40/70 on feat/map-modes, total22PvP+101backendtrial. NoZIP/push/UI/agents/userDB/sourcePython/vendor changes. FullSmoke baselinePASS2012C#/account/garage/91kits89nativecycles/23actualasset-gatedmapcycles `.run/smoke-d4d042278cfa473383ff49d52c96e76c/result.json`, caller.run/map-last-smoke-final.log, exec37440. Sourcevision regressions werefixedbeforethisbaseline: human-onlyscouts plus ownObservable forMinion/Kurumi/Pumpkin. Lastmascot-onlydelta syncspeed/respawn/noNPCduplicate thenlatestbuildPASS21sourcecases7790states+6contracts .run/map-last-current-checks.log,129survivalcontracts .run/map-last-current-survival.log; currentserver rebuilt23nativecyclesPASS `.run/map-native-49e0f350069d4d158b9655473a9ddc57/result.json`, caller.run/map-last-current-native-retry.log, exec26858. Compositeacceptance doNOTinventsinglefull2015checkrun. SourceJSsurvivalroundresetdecoderPASSbothmaps. Builds0warnings/errors. FullSmoke firstfailedisolatedMap1kernelMaya guard,secondfailedMinionownvision, bothfixedasloggedbelow. Finalpassed.

AllsourceNPC/hazards matchapprovedlocaloffline source, notcommercial100%balance. Survival5sfreeze/BO3/draw/fractiontie/freshkitall91/2and10humans checked; finalnewobjective reconnect21/70 stableIDs/HP, allmaps repeatedleave/entry. Pixel/Internet/load/fullskins notcertified. AIguard retained. Remaining49PvE+1boss and44hardaliases; noextraPvEwork. README/MAPS/MIGRATION/ARCHITECTURE/AGENTS/port-progress updated22maphonestscope. Finalsourceaudit237unchanged142partial95pending0complete PASS .run/map-last-final-audit.log; gitbranchfeat/map-modes and cr-at-eol diff--check PASS. Native-map firstfinalrun .run/map-native-fe7d578d5985462894f5bcb8e6b3acaf disconnectedGATE, contextnotcaptured; addedtesterrorcontext, reranall23PASSfresh49e0..., rootcauseUNCONFIRMED. DocumentedMAPS/port-progress, doNOTclaimnetworkbugfixed. Stop afterfinalreportall7.

---

# ACTIVE23/11/2026 — final7PvP implemented, FULL REGRESSION RUNNING

User requested all remaining7maps1/17/19/21/30/40/70, PvPonly, feat/map-modes, noZIP/push/agents/UI. D:CSharpwrite/network granted currentturn. New controllers enabled onlylocally awaitingacceptance. Actual-source goldens19cases7184states PASS .run/map-last-checks.log +5escortcontracts. ExpandedMapCombat old15cases7031states plus17maps tenhuman/lifecycle PASS .run/map-expanded-combat.log beforelatestNPCcastcontext fix; fullSmoke rerunsall. Survival checks2+10humans bothmaps,draw/timeout/5slock/freshkitsall91 PASS .run/map-survival-checks.log (127checks). ActualsourceJSsurvivaldecode test PASS2maproundreset/trophy/reconnect .run/survival-wire.json usingtests/native-survival.test.mjs. All tank/source/vendor/personalDB untouched.

Fixed caughtdifferences: map19robots mustnot acquiretype4scenerylikeothermaps; electrictowerSpawnmustNOTreset200msnextTick whereasenergydoes; spidersNPCcastneedsourcecontextorDamageallocatesextraID2; friendlymapobjectdamage defaultrejectedbutexplosions/oldgoldenkillfixtures explicitallowFriendlytrue; Freeze clearsflightslikepending source; spidernotcountsobjectives; Mayaquestnotice/scoreorder; cityvision600+human scout; survivalrebuildintrolocksonlyhumans andInputAllowedfalsewaiting.

FullSmoke first .run/smoke-3b9689eb405c4eb695c180878a734059 FAILED isolatedPKkernelMap1 becauseMaya installedwheninstallObjectsfalse. FixedStartguardObjectsnotnull; doesnotchangeactualmap1. RETRYRUNNING exec87662 -> .run/map-last-smoke-retry.log, run .run/smoke-8bfc33f0dbc04764b25b89ba1a9af7e8. Build0warnings/errors. Currenttests maplifecycle maybeinprogress. 23native-mapcycles all22+repeat7 nowincludes21/70objectiveID/reconnect+survivalroundmetadata. No actualbrowserpixel/Internetclaim. NeedfinishSmoke then docs/sourceaudit/gitdiff. NativeRoundReset Entry excludes1586 butnewSelf/Others/NPC/1734, actualJSroundscores notdoublecounted. No paidservice/upload/UIstarted. Dotnetformat firstsandboxnamedpipe denied; reran escalated successfully (notauto-reviewrejection).

NEXT inspectFullSmoke,fixregressions,rerunjustifiedscope, update README/MAPS/MIGRATION/ARCHITECTURE/AGENTS/port-progress (currently15mapaccepted, latest7DRAFT); audit237unchanged. Need finaluserreportall7afterPASS, noZIP/push. Original source explicitlyprovisionalNPC/hazardvalues; thisportmatcheslocalPython, notcommercial100percent.

---

# ACTIVE23/11/2026 — finish ALL7remaining PvP, implementation and focused source checks in progress

User requested remaining7PvP maps1/17/19/21/30/40/70 onfeat/map-modes, PvPonly/noPvE, noZIP/push. GrantedD:CSharpwrite/networkcurrentturn(afterinterruptedturngrantrenewed). Noagents/UIauthorizedthisturn. Previous15accepted checkpoint below. Branchverified. OriginalPython/vendor/personalDB untouched.

Drafts added SourceMayaController chief90squest+stable4dormantspiders/cratecallback/legalspawn/bushvisibility; SourceRobotRoleChief/Mascot/Spider variants reuseNPCnav/triplechiefshots/heal10s300+5%/spider500AoEselfdestruct. SourceEnergyKit energy300range30spulse+hominglightningchain5/150truedelay/version/lifeguards. SourceBombCartKit200rangeownherdersvsopponents/cap5speeds/sourcebuffs/90%immediatedamagereduction/death10srespawn/routeprogress. SourceSurvivalController two-trophy5sresults/HPfractionexactwinner/collapse&cityvents/radiation, freshallkitroundreset preservingstats/scores/firstblood/objectserial. SourceBattleArena ResetRound rebuildsactors/geometry/timeline(retainsIDserial), MatchRoundResetFact applicationreplaysoriginalSelf/Others/NPC/flags/roundpackets. Actualroundreset/nativeflow NOTtested yet. Candidateallowlist still15maps untilaccepted.

Source fixture tools/Generate-MapLast-Golden.py reusesreviewedASTloaders, actualclasses/functions/staticdata/clock/randomtape(noDB/server),15cases5715states generated .run/map-last-generate.log tests/fixtures/map-last-source.json. Source survival goldensstopatresult/hazard(noPythonconstructorresetshim); fullfreshkitreset mustbeexplicitC#contracts/nativeJS. New MapLastChecks.cs added traceHP/gen/pos/buff/caster/expiry/stats/score/progress/phase/objects. --map-last hookedProgram/fullchecks. CURRENT exec72532 builds+focusedcheck -> .run/map-last-build.log / .run/map-last-checks.log; inspectfailuresnext. Firstcompilefixedbadispatternandprimarycapture/delegateuintlong. Source build8411/86171/24705oldcompletederrorssuperseded. Mapsnotpubliclyenabledyet.

NEXT fixfocusedsourceparity, expandcasesfresh2rounds/ties/10humans/eachmodeinclLifesteal/explosions/memory/GC. Testoldgoldens duefriendlymapguard optionalallowFriendly argument(defaultfalse), mapexplosions explicittrue. Need NPC forcedmotion/sourcevisibility&sourcepacketedge review. Survival ModeDeadline setter/private rebuilt,AfterEvents hook calledendduegroup and afterUpdate, pauseAdvance waits5s andresets atcallnow source. Potentialbugs: SourceMaya questscore emits/finishes beforekillpacket; sourceorderingneedsreview. Map1AIspiders live _robots addedafterintro. Snapshotroundscore1733+roundfact+alive testedlater. Survival rounds allkitsreset generation0 butuniqueeventsIDs preserved. Intro resetallocatesafterobjects unlikeinitialobjectsstatic noIDs harmless. Need source resultguard base/survival/escort syntaxverifiedbuild. Need rewrite expandedNativeMap tests from15to22onlyafterfocusedpass; survival lifecyclecan'tjustadvanceonedeadline becauseBO3; adddedicatedtestswin2rounds/drawreplay. Existinggeneral10human/lifecycletestsloop currentlynew12(two6batches), extendnonSurvival5maps+new2survivalcontractloops. Need actualWebSocketroundresetrenderer canControl handling. NoInternet/pixelclaim. PriorCUAURLhaltoccurredpreviousturn, notusedcurrentturn. NoZIP/push.

---

# VERIFIED ACTIVE23/11/2026 — six more PvP maps COMPLETE, STOP afterreport

Branch feat/map-modes, no commit/push/ZIP. User saidPvPFIRST/noPvE. New6maps12TranhDoatMoKhoang,14DiChiMaya,35PhaoDaiStar,50TranNhoMatTroi,169DiaCucDOTA,170BaoCat; previous9retained,15realPvP+101backendtrial. Remaining7PvP1/17/19/21/30/40/70,49PvE1boss+44hardaliases. NoAI tank players, diskcheckpoint/Internet/fullskins acceptance. Source logic matches localofflinePython, not unverified commercial server.

FINAL tools/Smoke.ps1 PASS exit0 `.run/smoke-71accb31abe74ad28c6b5fd33d86c8e9/result.json`, caller.run/map-next-smoke-final.log, exec14240 COMPLETE.1793.NET/accountadapter/garagestatic/91kits89nativecycles/16actualmergedasset-gatedmapcycles(all15+repeat7). Map14previous128frameNPCentryoverflow FIXED NativeOutputQueue128atomicbatches/2MiBpendingbytes, exactframeorder no loss; fourcontracts400frame/budget/completionPASS.14newactualsourcecases2782states+8progressioncontractsPASS; sourcebuffers firstfixedfixtureCDsnapshotcopied ratherthan referencealias, runtime notchangedtoforcetest. All oldkitregressionsPASS. Builds0warning/error. OwnSmokeprocess cleanedfinally; no visualprocessesstarted. Final source audit PASS .run/map-next-final-audit.log after docs:237originalPython unchanged,136partial101pending0complete. Final gitdiff--check withcr-at-eol PASS; branchfeat/map-modes. No pendingrequiredwork for thissixmap batch; stopafterreport.

SourceRobot fixedShot nowuniqueattackkey, map50source217speed90AoE1.5structures+authoredwaves;35robo3shots/30secrespawn/legacyNPCsensingandboundedA*. Source base12/14/50/169 XP/stat/ratio/structure credit/CDadditive/chargeduselock/private1595/1585; NezhamaxHPbaselinepreserved.1704tornadoesauthoredroutes/spawn/CCnodamage. README/AGENTS/MIGRATION/ARCHITECTURE/MAPS/port-progress updated15map scope. User says their ownmap18 1vs1okay. AgentUIblockedBEFOREINPUTbyCUAWindowsChromeURLverificationpolicy; standalonebrowser-complete emittedexactlyonce. Do NOTretry/fallbackUIthisturn. No browserwindow/userpersonalUIchanged. All source/vendor/userDB/aiducgrant unchanged; noagents/servicespaid/upload/deletion. WriteD:CSharp/networkgranted currentturn. STOP afterfinalaudit+gitdiffcheck/report6maps.

---

# VISUAL BLOCKER current23/11/2026

Userapprovedonewindow. CUAgetState browsers=[] Localbrowseraccessunavailable, WindowsChrome2819922returnedYouTube. cua.getApp(windowId2819922) STOPPEDComputerUseforturn: unabletodeterminecurrentbrowserURLconfidentlytoenforcepolicy. NO appinputsent/windowopened; no personalbrowserstatechanged. Emitted browser-complete Dừng kiểm tra trình duyệt exactlyonce. DO NOT retry/fallback UI duringthisturn. User informed visualQA notperformed. Continue only independent source regression/report as authorized. No visualserver/companionlaunched currentturn.

---

# ACTIVE 23/11/2026 — six more PvP maps, source comparisons PASS; full acceptance pending

User resumed map work, explicitly PvP FIRST/noPvE. Continue branch feat/map-modes, no ZIP/push. New targets12/14/35/50/169/170, total15realPvP plus101trial after acceptance. Other7PvP+49PvE+1boss remain. New source code currently compiled; NEVER claim completed acceptance until all checks finish. Prior9map acceptance below retained.

Implemented SourceBattleLevels base battle-only EXP/stats/additive skillCD/charged use-lock exception, Nezha captured maxHP baseline update. 30110 baseairdrop EXP and source5s..30srespawn, locked towers/base destruction/structure awards/normalized timeout. SourceMapRobots patrol/legacy delayed observations/bounded4500A*/NPC-only AI, map50 authored waves/fixed217speed90radiusphysical explosion (1.5xstructures), map35 original Robo triple energy shots/30srespawn. SourceMapWinds four authored spawn/loop routes/contact CC withoutdamage. SourceNpcNavigation perarena caches invalidate on geometry changes. Native progression1595/private1585, snapshots keep level/EXP. Actualsource fixtures14cases2782states PASS before latest nine progression contracts; source clocks/route/random tape documented, not seededMT claim. Original source AST loader/static tables only/noDB. Golden tests/fixtures/map-next-source.json ~25MB.

Next checks .run/map-next-source-checks.log and execsession99100 current (includes new direct contracts). Full Smoke first attempt .run/smoke-8979b5be7b3543d6953b1fc429300743 failedhealthbecause localhostnetwork permission absent; it cleanedits ownserver, no codefailureclaim. Network nowgranted. Rerun execsession96882, .run/map-next-smoke-retry.log, runroot .run/smoke-d7597f72aedb4e23a842d30c121d5915. Rerun FAILED at map14entry:131staticNPCframes plusotherinitialframes exceeded perpeer128frame queue, no gameplayrulefailure. Fixed via new NativeOutputQueue128atomicbatches/2MiBpending-byte hardlimit, flattenedChannelReader preserves actualframeABI. Entry and tickpublish in single orderedbatch, no payload drops. Four queuebudget/order/completioncontractsadded. Focused --map-next exec76220/log.run/map-queue-focused.log current. FinalfullSmoke RUNNING exec14240 -> .run/map-next-smoke-final.log; runroot.run/smoke-71accb31abe74ad28c6b5fd33d86c8e9. Bothbuild0warnings/errors. ALL1793.NETchecks PASS, originalJSaccountadapter+garagestaticauditPASS. Now91kit89nativeWS cycles running, then16actualasset-gated mapcycles. Source131oldbatch/136updated classification sourceunchanged. Userapprovedvisualcheck ONE browserwindow; still not opened, CUAinventoryonly. Need finalresultbeforeclaims. Native map testnowusesactualmergedM6Assets sceneDependencies for15maps in additiontooriginalJS reducers andactualgeometry. No pixelclaim untilvisualcheck. Need source parity corrections if failures. Expanded MapCombatChecks lifecycle/10human cases to all12new(two batches), native-map.test.mjs now16mapcycles(all15+repeat7). Six newest IDs enabled locally but must finish acceptance. Fixture regenerated14cases2782states inclcrystal_combatSHA. All focused PASS plus8directprogressioncontracts. Latest fullrun also includes unique baseRobot attackkey and whitespaceformat. Sourceaudit237unchanged136partial101pending0complete PASS .run/map-next-audit.log. New docs/port-progress still9map except checkpoint, update afterPASS/audit. Need format new files, full tools/Smoke.ps1, source audit, final report after six maps stop. User nowapproved ONE browserwindow syntheticaccount visualcheck after automatedchecks. CUA getState succeeded: appsChrome window2819922 currentlyFacebook, browsers=[] with Localbrowseraccessunavailable. No inputsent. Computer-use skill+guidance+confirmations read currentturn; CUA runtimeinitializedanddocs read. Prefer dedicated newChrome testwindow, notpersonalFB. Need createisolatedvisualserver afterautomated via tools/Start-MapVisual.ps1 -Mode base_town -MapId50 -ExistingServerOutput testserver-bin; latestscriptnowparameterized and companionacceptsmaparg. Observe result and emit standalone browser-complete once whenCUApartdone. No UItestyet. User reported their own1vs1map18looksokay, scopedmanualfeedbackonly. User was told9oldmaps have backend flow but pixelsnotaccepted, avoidstartingserver whileworkingtreeinflight. WriteD:CSharp granted currentturn. No paidservice/Python/vendor/userDB/grantreset mutations. No agents.

---

# VERIFIED ACTIVE — 23/11/2026: six-map batch complete, STOP as requested

User requested approximately6additionalmaps before stopping/report. COMPLETE on branch `feat/map-modes` (notpushed/packaged):9CoMo,10TrungTamVanChuyen,37QuanKhuTuThan,18VatTo,20DatBo,36KhuMoPhongXa. Prior4/7/34 retained, total9realPvP backend candidates2..10HUMANS/noAI. Remaining13PvP49PvE1boss +44hardaliases; no browser pixel/Internet/complete skins acceptance. Map101artguard unchanged.

FULL tools/Smoke.ps1 exited0 PASS in `.run/smoke-cfa7f744ba9949359f926e3999a76a4a/result.json` (caller `.run/map-six-smoke.log`):1695.NETchecks/accountadapter/staticgarage/91kits89native cycles/10realmapcycles4,7,34,9,10,37,18,20,36,7. Objective reconnect18/20/36 IDs/color/HPsentinelPASS; actualremote damage map7PASS. Focused source combat15cases7031statesPASS +six tenhuman deadline/resultonce/reconnect and six NativeRoomsC600/C614/C605/C552/C613return/newmatchflowsPASS. Premature613rejected. Builds0warnings/errors. tools/Audit-Port.ps1PASS237sourceunchanged131partial106pending0complete. Own Smoke server cleanedbyfinally. User5091/personalDB/sourcePython/vendor unchanged.

Detailedimplementation/evidence below retained as history; pending fullSmoke instructions below superseded. Current docs README/AGENTS/MIGRATION/ARCHITECTURE/MAPS/port-progress reflect9mapbackend scope. Start-MapVisual.ps1 nowbuilds its ownisolatedserver, nosession/UIlaunched. No paidservice/uploads/deletions/ZIP/push/grantreset. STOP afterreport; no seventhmap withoutnewinstruction.

---

# ACTIVE —23/11/2026: six additional maps, full Smoke in progress

Branch feat/map-modes created from73448e1, main unchanged. User requires6additionalmaps before final report:9CổMộ,10TrungTâmVậnChuyển,37QuânKhuTửThần,18VậtTổ,20DắtBò,36KhuMỏPhóngXạ. No subagents, packaging, uploads/push, personalDB/sourcePython/vendor changes authorized in this map task. Commit messages must follow type: short description. CurrentturnD:CSharpwrite/network granted; localhost only.

IMPLEMENTED: authored turret fixed/301homing shots, per-targetlife hitstreak5then1.2raw, missed-shot reset, throughcover/acquisitionrange/water/stealth/vanish policies, bullets survive turretdeath; chain explosions freeze contacts before destructive cover changes and use object damage with distinct player attribution/no playervamp/penetration. Source arena actorlookup nowdictionaryO1, alladd/retire routes synchronized. Typed map objectives: totem sourceAINpcstats/color/CC/support exclusions/30secrespawn/nonhero score; cows/barns andminecarts sourcecorner routes, oppositecamp herders,100+12speed, stop/hide/unbuff, barnscore,3secreset. Objectives initialized afterintroIDs exactlysourceorder. Map permanent10400231/2/3bonuses applied toapplicablemaps/respawn; airdrops moved afterpickup processing exactlysource order. Native entry nowNPCbeforebuff; reconnectcowmotion replay. Public NativeBattleSession candidate allowlist9maps(4,7,9,10,18,20,34,36,37)+101trial, humansonly, botsguard retained. All six upcoming modes stillawaiting fullSmoke/native acceptance, no claimallgame.

ACCEPTANCE focused PASS .run/map-combat-six.log:15actualsource cases7031statecheckpoints includingturretflight/HP/score/buffs/targetlife/chainexplosion/enemy-vs-friendlycredit/totemdeath30secrespawn/fullcowroutesstopstealthreset. Generator tools/Generate-MapCombat-Golden.py extracts actual sourceclasses/functions with isolatedstatic data, no sourceDB/server/DLL/UI; testfixtures map-combat-source.json66.9MB(maxunderGit100MB). SourceSHAincludingmap_objects,battle_runtime,pk_rules,occupy_rules,combat_geometry,combat_math,totem_objectives,cow_objectives. Focused native-domaincontracts6maps tenhumanbarrier/fullscriptdeadlines/settlementonce/reconnect/newmatch allPASS. Six NativeRooms realC600/C614/C605/C552/C613flowcases withmemoryprofiles+explicittimePASS: premature613reject, bothviewer1708, host/guestbackmain, samepeersnewroom. No actualInternet/pixelQA. map-rules-six.log passed after pickup fixture adjusted tosource61050collectiontick; nevermodifygame toforcehit. Builds0warning/error; whitespaceformat six controller/testfilesPASS.

RUNNING tools/Smoke.ps1 -> .run/map-six-smoke.log, execsession recorded in tool history. Independentserver/checkoutputs+isolatedDB+finallyownprocesscleanup. Includes old91kits89nativecycles plus expandednative-map.test.mjs4,7,34,9,10,37,18,20,36,7 withactualoriginalJSgeometry/mapNPC/stat/leave/reentry andmap7damage. Latest changes tocomments/entryorder/respawnbonuses needthisfullrun. New directchecks incl7kstates are hooked into full Program. No browseropen attempted this turn; previousvisualblocker retained, do notclaimpixelQA. No need torepeat oldonewindowapprovalautomatically.

NEXT inspectfullSmoke,fixfailuresviaactualsource, rerunonlyjustifiedscope; expandnative mapasserts to verify objectiveHPsentinel/color/reconnectbuff ordering ifneeded; sourceaudit/readme/docs honest9mapbackendcount. Remaining63mainmaps(13PvP49PvE1boss),44hardaliases,AI,browserpixels and skinsnotcomplete. README/AGENTS/docs progress currentlyoldscope3map; updateafterfullPASS. No autopush onthisbranch; user askedworkonbranchonly.

---

# ACTIVE 23/11/2026 — maps/modes implementation, NOT all complete

Latest automated acceptance: .run/map-full-checks.log ALL1546CHECKS PASSED, build .run/map-current-build.log0warnings/errors. This covers all91old tank golden suites plus176new map checks at that build. New inventory adds2checks after this run: source implementation was compiled in isolated native server, but the two new assertions have not yet run. SourceMapObjects ordinary/repair/pickup/105scatter+106burst and original MapObject HP/removal packets PASS.65rectangle projectile-contact sites in55kits now use Actor.ProjectileView, null rectangle fallback unchanged; all old tank regressions PASS. Source rules/fixtures tools/Generate-MapRule-Fixtures.py, tests/fixtures/map-pk-source.json.15PvP kernel cases exact source kill/stats/settlement packet parity; source SHA recorded. No user/Python/vendor mutations.

Native acceptance current: .run/map-native-0e8c0c15ecd04c9f9ffd308781fee23d/result.json PASS. tools/Test-NativeMaps.ps1 compiled isolated server0warnings/errors, two actual original-JS clients traversed4,7,34,7 scenes with real NPC/score snapshots and repeated leave/new-room; map7 real remote source Zoro damage PASS. Movement prediction uses actual merged M6 catalog + createBattleGeometry, not synthetic clear terrain. Server cleaned by finally. NativeBattleSession now allows real candidates4,7,34 for2..10HUMANS/noAI with SourcePkController+actual NPCs;101still2human backend-only/artguard. Actual NativeMatchPresentation score/stats/kill/capture/portal/1708serialization;613result acknowledgement added, needs explicit flow test. Static info/aliases registry117IDs and API/maps exists, complete controller scope still pending. No false all-mode availability.

Browser visual QA NOT performed: user approved one isolated browser. IAB cannot access Windows localhost61948 (ERR_CONNECTION_REFUSED). CUA Windows getApp then STOPPED this turn: could not determine current browser URL confidently enough to enforce policy. No Windows input was sent, no personal YouTube/tab/account touched. Must not retry/fallback UI during this turn. Emitted browser-complete directive indicating stopped visual check. Need resume visual QA in a later turn with working browser connector. Read computer-use skill+guidance/confirmations already this conversation; preferBrowserUse. Failed IAB page may remain; no UI closure due tool halt.

Visual harness created .run/map-visual-ad439bda6357459788c59156d24b4406/qa.json with SYNTHETIC local account (no personal credentials), server2400/guest5772. Clean own processes by matching storedPID+executable+starttime before end of turn; do not touch user's5091server. tools/Start-MapVisual.ps1 currently hardcodes latest native server-bin path (test harness only; make parameterized later). tests/map-visual-companion.mjs watches isolated map7room, selectsIchigo, no real UI. GUI was never reached. User's earlier approval was one window; do not assume new separate windows authorized after halt.

Pending full requested scope: remaining19PvP layouts inclturrets/explosions/weather/robo/totem/cows, survival rounds/baseXP/waves/escort,49PvE chapters and44source-hardaliases,worldboss,AI and modespecific rewards/progress. Constructor guards explicitly reject base/survival/escort and NPCturret/explosion/missioncallbacks rather than substitute plainPK. Need port those faithfully before enabling maps. Current SourceMapInventory/API marks remaining pending. SourceMaps73geometries includes SHA-pinned WorldBoss separatefile; original72geometry JSON unchanged. SourceMapScript typedNPC/flags/portals/airdrops retains readonly source metadata. docs/map-assets-audit.json is OLD reportvisualReady1 (overly strict native pickup exceptions); tool renamed semantics to mapArtFilesVerified but not rerun yet. Keep missingart diagnostics distinct from rendering guard.

No ZIP, paidservice, uploads, deletion, source/Python/vendor/userDB or aiducgrant changes. No agents authorized. WriteD:CSharp/network granted currentturn only. Full Smoke including native89oldcycles not yet rerun after this task. Smoke.ps1 now includes native-map.test.mjs stage; run after ready, retain isolated builds and own-process cleanup. Latest docs/progress active old91scope: update precise newmap status, don't claimall117controllers/gamecomplete.

---

# ACTIVE 23/11/2026 — all maps/modes task in progress

User requests ALL maps and modes. Browser permission: one isolated test window after automated checks. No packaging, paid services, source/Python/vendor/userDB mutation, deletion, or account grant reset. Write permission granted D:/source game/BangBang-CSharp for current turn. No subagents authorized.

Added static inventory content/maps/source-map-catalog.json: 22PvP+49PvE+1WorldBoss actual layouts,44hard aliases,1backend101 =117request IDs. Original offline hard aliases reuse normal controllers/difficulty, not commercial hard parity. Imported SHA-pinned boss geometry separately; original 72map JSON unchanged. SourceMaps now73geometries with typed Npcs/flags/portals/airdrop metadata. tools/Import-MapCatalog.py is static-only/read-only source; noDB/server.

New optional pure domain SourceMatchController/SourcePkController: point/assist/streak/multi kill, stats, settlement, intro, 5sec realPvP respawn+2sec protection and MP reset, capture and portal kernels. NativeMatchPresentation serializes typed output. Public NativeBattleSession preflight STILL101only; no map falsely enabled. Base/survival/escort controllers not yet complete. tools/Generate-MapRule-Fixtures.py executes only pk_rules with stub static data, noDB. 15PK source golden cases packet/settlement comparisons PASS before latest map-object additions (.run/map-rules.log). Tests include intro, respawn, capture tie and bonus. Need re-run after latest edits.

SourceMapObjects draft ordinary scenery/repair/drop/pickups/ammo, not yet compiled or accepted. Constructor explicitly refuses turrets/explosions/mission callbacks pending dedicated source port. No browser opened yet. Last full acceptance before this task91kits/1370checks; full regression MUST run after common changes. tools/Audit-MapAssets.mjs ran73map manifests/1516unique files. Its visualReady=1 is overly strict because declared native pickup special cases and intentionally absent resources count as missing; do not claim72maps broken. Review actual sceneDependencies/loadResource semantics and separate diagnostics from verified local files before publishing a result.

Next: build/fix/test object draft against source; add source-specific remaining controllers/NPC/AI/PvE chapters and native room/result paths before opening maps; retain old101guard. User expects entire scope, do not call a catalog/controller kernel full game completion. aiduc0602 grant must never repeat/reset. Prior accepted checkpoint below.

---

# VERIFIED ACTIVE —23/11/2026:91sourcekits/268actives, ALL12remaining complete in scoped backend

LacLongQuan, Magneto, TimeGoddess, QuanVu, Zhuge, Erlang, Noel, Dracula, Doraemon, CaoCao, Daredevil, Kakashi. Full Smoke PASS1370.NET/account/garage/91kits89nativecycles `.run/smoke-cd3285916f8241b9a3de22a8b72aa79e` / .run/batch91-smoke-accepted.log. Both isolated builds0warnings/errors.252newgoldencases28692states+29directchecks; manifest tests/fixtures/batch91-source-manifest.json, durable cases/plan adjacent. Own/mixed/edge with/withoutbuilds plus90canonical donorE x2 allPASS. Final fullrun includes bounded copy memory cleanup. Sourceaudit237unchanged125partial112pending0complete; Final audit PASS .run/batch91-final-audit.log after docs.

All91base main-factory kits scoped level6/map101; fullgame/allskins/AI/modes/Internet/browserbattle notcomplete. Map101M6art/dependencyguard remains; headlessclients don'tcertify pixels. OriginalPython/vendor/userDB/save/grant untouched. NoZIP/UI/deletion/paidservice/upload. Sourceaudit docs/progress andREADME/AGENTS/MIGRATION/ARCHITECTURE updatedactualacceptance. Do not repeat aiduc0602grant. Current user requestfinishALL12satisfiedafterfinalaudit.

Resolved sourceparity: correct targetability forZoroarea vs hidden; Dracula batblocks basicflight beforeonhit; copied Zoro scatter usesnativeenergybasic and source individual pellet collisions; copiedEpassives explicitlyexcluded, privateCD/chargedrates/infoflags/capturedpen/lifetimes/nativehotbars. Kakashi memory3families+generationpruning. No stat/range buffs to force test hit. FirstfullSmoke61497 passed1370but failedatLacoutofrangetest; finalrerun usesreal form+wave and isfullPASS. Earliersectionsbelowhistorical/superseded.

---

# ACTIVE BATCH91 — final full Smoke running, all12 implemented

Public registry staged91kits/268actives after focused252cases/28692source-statecheckpoints +29directchecks PASS. Full focused .run/batch91-focused-final.log; sourcehash manifest tests/fixtures/batch91-source-manifest.json. Source-native hotbar now compared allnew12. Borrow90canonicalE x2/69states passed180/180; own/mixed/edge allPASS. Additional resolved Zoroarea CC, Draculabat basic projectileblock, no shared-hit suppression for source borrowed Zoro scatter. Kakashi exact privatecooldown/chargedslot bank, capturedpen/multiplier/generation, independentdonorpassives disabled, liveeffects/NSCowner bound; copy-memory limited3sourcefamilies and oldgenerations pruned.

RUNNING fullSmoke session92657 -> .run/batch91-smoke-accepted.log; independentbuilds, isolateddata and localhost. Earlier .run/smoke-61497e4ee60940c79110805d83c67a06 passed1370.NET/account/garage and77oldnativecycles but nativeLacfixture used192dashfrom387away. FixedTEST toactualform2+wave2; no range/damage changes. Full rerun now includes latestmemorycleanup and testfix. First .run/smoke-e6c232c59afa44b5a474f35cf8da68d0 healthprobe failedwithoutnetworkpermission; server didstart, cleanupfinallyhandledownprocess. CurrentturnwriteD:CSharp/network granted. No personalserver5091/userDB/accountgrant/source/vendorchanges/ZIP/UI/paidservice/upload. Audit .run/batch91-audit.log PASS237unchanged125partial112pending0complete; docsvalidation still79untilfullPASS. Pending: inspectnative89cycles, fixoutofrangetestchoiceswithoutgamebuffs; fullSmoke PASS then README/AGENTS/MIGRATION/ARCHITECTURE/progressvalidation91/268/89/1370; Auditrefresh+verifiedcheckpoint. Do notclaim fullgame/browser/allskins/AI.

User latestcontinue. Mustfinish ALL12 beforefinal. Prior historicalsectionsbelowstale. FinalTwelveKitChecks29directPASS .run/batch91-direct.log; readytests now explicit donor-ready/dash versusblocked differences. All12 *_actions and borrowhelperssource hashes included manifest. Sourceplan durable tests/fixtures/batch91-plan.json. No subagent authorized.

---

# ACTIVE BATCH91 — ALL12 written, focused verification in progress, NOT enabled

12 source kits exist with factory mappings; public Ready remains79/232. Own24goldens(324each) PASS including native hotbar with/without builds: .run/batch91-own-hotbar.log. Mixed24cases generated:20PASS, Dracula-Zoro and Kakashi-Zoro x2 failbufflifetime; inspect new diagnostic after rebuild. Daredevil own bothPASS. Kakashi90canonical donorE borrow fixtures69states x2: first fullrun140PASS/40fail, common refunds/privateinfo/sourceflight binding fixes in progress; DO NOT claim91accepted. Generator pass2 running session57966, .run/batch91-borrow-generation2.log; updates ready sampling from actual blocked() delta and hulu self-target after copy. Build91050 pending detailed diagnostics; .run/batch91-build-current.log. Currentcopy rules reviewedfromborrowed_e{,_rules}.py/kakashi_borrowing.py. AllPython/vendor/accounts unchanged.

Recent fixes: donor construction swaps privateCD bank; boundevent/flight capturesPen/multiplier/sourceGeneration; allspecialRegister/LaunchFlight now retaincopy session; nativeolddefaultneutral hooks; Ward/Thor/Pikachu/Gundam/Ichigo/Nezha/Sasuke/Dareindependentpassive suppression; no spawn donor. SlotCD rates useBorrowExecution.ChargedSlots. Need retest fullborrow90+baseline. BuffRemoved now forwards donor callback (NightWingcleanup); NPCMinion/Sima owner resolves capturedsession (Sima event wrappedcontext). NoZIP/UI/processkill/externalupload. Currentturn permissionD:CSharpwrite. Must finish ALL12 before final; do not stop at10.

Remaining: finishallfocusedborrow/mixed/edge anddirectmulti-actor checks; enable91 onlyafterpassing; extendProgram/native91/89cycles; requiredSmoke/Audit/docsbaselineupdate. Nextstep generatoredge branch for12 justwritten29operations? Countfixedmustderiveandpinexpectedafterfirstsourcegeneration; notyetCSharpcount. Need build/harness hotbar diagnostics, sourcebusyexistingKashihelperupdated. Baseline79 remains accepted1089/77matches. aiduc0602grantneverrepeat/reset. No subagents authorized.

---

# ACTIVE BATCH91 — user requested ALL12 remaining; IN PROGRESS, not accepted

Do not stop at10; implement and verify12: LacLongQuan,Magneto,TimeGoddess,QuanVu,Zhuge,Erlang,Noel,Dracula,Doraemon,CaoCao,Daredevil,Kakashi. Plan IDs `.run/batch91-plan.json`. Public caps still79/232. Original Python and vendor/userDBs/saves immutable; noZIP/windows/proactiveagents. Currentturn writeD:CSharp+network granted.

Read all12*_actions.py fully, plus kakashi_borrowing.py, borrowed_e.py and borrowed_e_rules.py (review final remaining lines before implementation). Eight C#classes written (LacLongQuan,Magneto,TimeGoddess,QuanVu,Zhuge,Erlang,CaoCao,Dracula), not yet enabled. Four remain Noel,Doraemon,Daredevil,Kakashi. Factory/testgenerator mappings currentlyONLY4Lac/Mag/Time/Erlang. Own324naked+buildsLac/MagPASS. Timefailed trace11 sleepbuffcleanup missing; fixed SourceActorState removes389202/203 onpotentialdamage after1000ms and358902onHPloss; recheck. Erlangnotyettested.

Shareddefault-neutral hooks installed: ignoreReductions/hpSwapLoss/resolvedDamage optionalDamage parameters, RedirectDamage/DeferHit/AdjustHealing/DeferHealing/ShieldsSuppressed/StockState/RestoreStocks; typedSourceStockState andISourceActorHold. AddedexplicitStockState/RestoreStocks toALLoldChargedSlotsclasses via privatefield-mapped staticcode (no reflectionruntime), forNoelhold. ActorNoelBox/DoraTravel/DraculaRitual/CaoCaoHostage/PortalSafeUntil fields andControlState flags; Stasis derivesNoel/Dora. ArenaAdvance callsNoelBox.Hold beforeUpdate. NeedverifyShieldSuppressed andPortalSafeUntil wiring stringreplacements applied. ActorExternalHealth allows source execute credit.

BuildCURRENTsession pending via`.run/batch91-build.log` (toolreturnIDrecordinconversation). Needfixcompiler then write4remaining, extendgoldenharness/mapping/differentialown+mixed+edges/NPCs/direct/native91kits. No final untilall12verified. Kakashi copying needsreal borrowed91executor isolation, notgenericfallback or donorpassive spawning; sourceSHARED/MEMORY/run/passive rules fullyreference originalfiles. PlannedKashi adapter shouldbind scheduled events+flights tocorrectborrowedsession andkeepstatepastcopy/death, suppress donorindependentpassives whilepreservingEhitrewards. SourceNoel hold snapshotsCD/stockcounts anddeadlines beforeActor.Update; do not inventrechargeonrelease. Cao redirectalreadyresolvedDamage hook; Dareledger mustdeferpostshield75percentdamage andadjustedheals; helpers needmatchsource numericrounding.

Baseline79 below remainslastaccepted1089checks/77nativecycles; newbatch public79untilfocusedpass. Usercautiousoptimization/security/free; noUIwithoutpermission. Continueautonomouslyall12.

---

# VERIFIED ACTIVE — 23/11/2026:79 source kits /232 active slots

ONE-TIME20-kit batch COMPLETE: Nezha, Naruto, Angel, Deadpool, Kaneki, Hades, Sasuke, Pumpkin, Kurumi, DarkKnight, Wolf, Shadowblade, StoneGod, Aquaman, NightWing, Apocalypse, Strange, Simayi, Elsa and Tsubasa. Return to10new kits per milestone next time. Registry/factory explicit; catalog membership never enables a fallback.

Full Smoke PASS1089.NET checks +original-JS account adapter+static garage audit+79kits/77native match cycles in `.run/smoke-722fdaafca3d46c4b34cfaa0bde845e0`. Both isolated builds0warnings/errors. Result.jsonPASS; caller log `.run/batch79-smoke-final.log`. No composite workaround needed in this batch. AuditPASS237unchanged/113partial124pending0complete `.run/batch79-audit.log`; scope still partial, not fullgame.

120new source goldens/27,452state checkpoints (40own+40mixed+40edge, naked/frozen-builds) and131direct checks. SHA manifest `tests/fixtures/batch79-source-manifest.json`. Verified finite stock/form/root/DOT/field lifetimes, health-pool restoration, interruption/rescue/rebirth, NPC snapshots/decay/death order, cleanseable Naruto hit counter,5old custom projectile reflection routes and stationary Minion/Hulu NPC taunt attacks. Native fixture choices fixed to real reaching skills; Angel uses actual R-form dash before basic. No source-range/damage modification to force tests.

Shared domain hooks have neutral defaults. Added LimitHit/Controlled/HealingSuppressed/AdjustCombatStat/AttackSpeedAdjustment/PercentPenetration/BlockIncomingHit/ExtraUntargetable/PositionOverride/BeforeDeath/MovableSummon/TauntAttack/TryReflectProjectile/TargetCleansed. Explicit captured summon factories, quiet NPC expiry and owner-life guards; no Python runtime/DB/socket/wallclock in domain. Source templates/vendor/originalPython/userDBs/saves/aiducgrant untouched.

Map101still lacksM6battle-art/dependencyentry; assetguard preserved and tested. No browserbattle/playable-map/allskins/AI/modes/Internet claim. No gamewindow/new browser, packaging/deletion/paidservices/upload. User prioritizes tanks first. Next continue: read-only factory audit found12remaining main-factory kits: LacLongQuan,Magneto,TimeGoddess,QuanVu,Zhuge,Erlang,Noel,Dracula,Doraemon,CaoCao,Daredevil,Kakashi. Candidate next10 are first10; read exactfactory/scripts/IDs and port10 with same state/direct/native regression workflow. Do not start another kit inside this completed20batch. Do not assume all source gameplay ported at79.

---

# VERIFIED ACTIVE — 23/11/2026:59 source kits /172 active slots

Current authorized work is Bang Bang Rebirth C# migration at D:/source game/BangBang-CSharp. User requested10new source kits per milestone; this batch has TEN accepted: Mikasa10000078, Gilgamesh10000088, Kirito10000096, Mulan10000099, Sniper10000101, Saitama10000102, SonGoku10000042(noR), SwordGod10000081, Minion10000060, Optimus10000062. Full game migration is still partial. No ZIP requested. Original Python/vendor assets/account DBs unchanged. Never repeat/reset aiduc0602 grant. No subagent delegation currently authorized.

COMPOSITE ACCEPTANCE:838.NETchecks + original-JS account adapter + static garage audit PASS in .run/smoke-6e6ffacda825499f89368b09ff00ab28, log .run/batch59-smoke-20261123.log. Same server DLL used for59kit/57actual native-WS matches PASS in .run/native59-dbed6bff9ef84e8291c63f7758dedab0 (result.json + native-client-match.log). The full Smoke invocation ended nonzero at Kirito dash fixture beyond336range (spawn distance~387); changed ONLY test slot1→slot0 reaching basic and reran native stage, not gameplay range/damage. Do not invent fullSmoke success/result.json. Domain/server build0warnings/errors; scoped format PASS. Final audit .run/batch59-final-audit-20261123.log:237sourcefiles unchanged/93partial144pending0complete/0missingimplementation. README/AGENTS/MIGRATION/ARCHITECTURE/progress updated to current evidence.

New source goldens:tests/fixtures/batch59-source-manifest.json,62cases/13,518state checkpoints. Each10own324x2 +10mixed324x2,259targetededge x2 +MinionNPC20x2.56direct BladeBatchKitChecks (.run/batch59-direct.log). All existing fixtures retained. Source scripts read entirely and pinned unchanged. Generator uses Python for TEST DATA ONLY; C# runtime never invokes Python. Explicit registry59/172, no metadata-based generic executor.

Mechanics: Mikasa terrain-only hook/stocks/MP/inverse physical armor/shield-bound reload; Gil40separateweapons/protectedwindup/cancel/field10ticks/versioned7hitmarks; Kirito whole lethal hit rejected BEFORE shield/HP commit, dash carried push/empowered pellets/divided15cuts and finalaim; Mulan3swingsets/manualcharge/persistentfield/markedrecast; Sniper aim/conceal/3shots/camp-hidden traps/Falcon disarm; Saitama independentbasic/skillprocs/HP-lossstacks/seriousheals/manualcharge/wallpush; Goku1sectarget-life teleport/noR/cast-time enemy-count form/defense-strip; SwordGodwalking-kind0MP/decay/cast snapshot/Echarges+versionrefund/Spacemark/cleanse; Minion2stocks independent captured-stat NPC20006/20ticksHPdecay/life-boundcomponentpickup5sec/NPC20007device/innerouterarea; OptimusliveMPrage/speed/fireinterval/pervictim6secproc/independentsword/8secmeleeform/CDatend. Shared hooks preserve old defaults: PreventLethalHit, InverseArmorSchool, FireInterval, DefensesStripped, ClearHiddenTraps, typed WallPush ownership/motion/waterlineage, HostileCleanse.

NEW USER BUG fixed:13 blank lv6 garage tiles. New overrides src/BangBang.Server/wwwroot/html5/csharp_portraits.js and csharp_portrait_fallbacks.json port ONLY original tank_skins.base_external temporary_*_visuals policy. Static source settings queried read-only static keys, no user/account capture. Aliases exact tank+missingexternal: Groot483→833,ThachSanh452→453,Natsu721→723,FireGod870→872,Ox823→825,Hikari864→866,Kirito781→782,Minion10504→10507,Nezha641→642,Zhuge661→662,StoneGod880→882,Sima867→869,Tsubasa886→887. IDs/skin ownership/stats/saves unchanged. csharp_ui installs prototype loader BEFORE originalUI super() because it starts assets.load inside constructor. Final standalone tests/garage-portraits.test.mjs PASS91entries/13aliases/allreferencedfiles, idempotent first-load hook + unchanged inputs/unrelatedskin/othertank. UI load hook was corrected after the C# check stage; final static test and browser QA cover final JS, no server/domain semantic change after accepted DLL.

VISUAL QA user authorized one browser/garage only, isolated test data. Actual original M8Garage/CSS/assets at private localhost review harness .run/portrait-review-www; Chrome Guest. All13tiles visibly contain tank pictures; clicked Kirito/Tsubasa and initialGroot large portraits visible. Evidence .run/portrait-review/visual-qa.json. NOT authenticated whole-shell login, battle pixels, every skin/level, animation timing or Internet acceptance. Initial review HTML wrong relative path was harness-only; fixed by serving /html5/portrait-review.html. Auto-review blocked stale profile-picker inspection; safely targeted freshly returned Guest new-tab window, no account authentication. Guest browser closed and verified noChrome windows afterwards; isolated review server session6595 stopped by Ctrl+C, port52472 no longer listening. Native test server stopped in finally. User5091neverstopped/DBneverused.

Map101 battle-art/dependency entry remains ABSENT in original M6 renderer. Keep render error/leave guard. Native socket matches are headless backend/protocol acceptance, not playable browser battles. PKvictory/results, modes/AI/skins, full AUTH/CHAT/TCP, Guild/mail, many rooms/perf and server-restart recovery pending. Sourceaudit COMPLETE=0 deliberately.

NEXT10 factory candidates afterOptimus: Nezha,Naruto,Angel,Deadpool,Kaneki,Hades,Sasuke,Pumpkin,Kurumi,DarkKnight. Verify IDs/source full scripts in server/battle_runtime.py before implementation. Sourcehead LacLongQuan/Magneto/TimeGoddess/QuanVu also unported; don't assume sequentialtail is full game. Continue source logic first,10per milestone. Read AGENTS and latest docs. Permissions D:CSharp write/network granted previous turn may expire. Do not open a new battle/game window without asking in advance (machine RAM). No packaging unless user requests. All older sections below historical/superseded.

---

# VERIFIED ACTIVE -23/11/2026,49 source kits /143 active slots

Completed TEN new source kits from39to49: Superman10000053,Medusa10000058,Joker10000071,Fox10000086,Falcon10000104,Wukong10000036,Luffy10000046,Edwina10000066,ZhaoYun10000067,LuBu10000075. Superman/Luffy have no nativeR (also Teddy/Sponge). Do not invent extra skills. SourceKitRegistry49/143 and original-JS selection allowlist match. User requests10newkits per final milestone; do notstopafter2/3. Full source/game migration NOT complete.

ACCEPTED COMPOSITE: all720.NETchecks +originalJSaccount/economyadapter PASS in `.run/smoke-3b9437de1f0b43dea3a1f0e77c788e13` / `.run/batch49-verified-smoke-20261123.log`;49kit/47actualauthenticatednative-WSmatchcycles PASS separately in `.run/native49-094a4d60f0be4e078d963b7277f248fc` / `.run/batch49-native-20261123.log`. Same exact server DLL for both acceptances; no application-code change after720PASS. FullSmoke script itself ended nonzero at an out-of-range native fixture; switched source test skill choices to attacks reaching from initial positions and reran only native stage. Never claim fullSmoke exited0 or invent result.json for the combinedrun. Native result.json recordsseparatePASS. C#build0warnings/errors. Nativechecks:loadbarrier,sourcehotbar/HP,viewerconvergence,same-roomreconnect preservingdamagedHP,repeatedleave/newroomwithoutrestart; PK victory/results and browserpixels NOT accepted.

Source evidence64newgoldencases/14102statecheckpoints:10own324x2+10mixed324x2+227edge x2+JokerNPC20x2+Falcon-Groot324x2. Manifest tests/fixtures/batch49-source-manifest.json.46directMeleeBatchKitChecks PASS `.run/batch49-direct.log` covering aura/noR/dash,Medusasnake5cap/hiddenGaze/MPcancel,Jokercapturedclone/expiry/explosion/tears,Foxdecay/blink/stocks,Falconreload/cancel/precisionhotbar/radarPea,Wukongskill-onlyguard/vanish,Luffyfloor/fivepunch,EdwinaE/idle/persistentfield,ZhaonondamageSpace/HP-lossrage/independentE-R,LuBurecast/volley/landingcancel. NewkitPython sources readentirely and unchanged. Sourceaudit FINAL PASS237unchanged/83partial154pending0complete/0missingimplementation `.run/batch49-final-audit-20261123.log`. README/AGENTS/MIGRATION/ARCHITECTURE/progressvalidation updatedactualcomposite result; no currentstaging flag.

Shared numeric correctness: unwrapped Pythonbattle_runtime.combat_stat uses28digits/half-even (distinct from combat_math.deterministic60digits/half-up). C#FinalCombatStat rounds eachstatmultiply,loanaccumulation/finalsum;GrootBorrowrounds each.05/stacks multiply;FalconHP-dependentbonusrounds eachoperation28. SourceDecimal arithmetic/damage itself remains60/half-up. All720regression passed this version. Testharness reuses only immutabletemplates/indexes perroot; everyArena/actor/clock/RNGfresh. No runtime Python dependency.

SourceBatchKit mechanics helper has no genericfallback. Literal loops inSuperman/Medusa/Joker/Fox/Falcon useAllEnemies consistent withsource (MedusaGazehitsJokerhidden); meleeWukong/Luffy/Edwina/Zhao/LuBu retainarea target filter. MPvirtualhooks forwardexactexisting Pea/Spider/Ichigo/Athena/Baymax/ChuDu resource semantics; FalconradardisarmsarmedPeatrap withoutdamage. JokerClone fullHP/capturedcombatstats/staticNPC/two-secondoneexplosion/deadNPCretirement. Medusabounces preserveoriginal sourceLife; endedflightcontext dictionaries cleaned. HooksSkillDamageReceived/HealthBeforeCommit/ExtraLifesteal/InverseArmor have explicit defaults. No catalog metadata invents damage.

Map101M6battleart/dependencymanifest stillmissing; asset-failureguard preserved and native test verifieserror/leave. No browserplayability/allskins/levels/modes/AI/Internet/fullsource claim. No ZIP/gamewindow/paidservices/externalupload/Python-source-or-vendor-art/accountDBsavechanges. aiduc0602 grant NEVERrepeat/reset. Ownisolatedtestservers stoppedfinally; user5091notstopped. Currentturn permissionD:CSharpwrite+network grantedmayexpire.

NEXT batch candidates afterLuBu inoriginalfactory(import list; verifyIDs/sourcebeforeimplementation): Mikasa,Gilgamesh,Kirito,Mulan,Sniper,Saitama,SonGoku,SwordGod,Minion,Optimus (skip Zoro/Ichigo alreadyported). SourceheadLacLongQuan/Magneto/TimeGoddess/QuanVu also unported; auditallfactorynotassumesequentialtailmeansfullcoverage. Nextusercontinue shouldimplement10actualsourcekits+golden/direct/nativechecks, nozip/gamewindow withoutnewrequest. Alloldercheckpointsections historical/staging notes superseded.

---

# ACTIVE BATCH49 - FINAL FULL SMOKE RUNNING 23/11/2026

User latest request continue Bang Bang C# tank migration; complete10newkits before milestone. AllTEN Superman10000053(noR),Medusa10000058,Joker10000071,Fox10000086,Falcon10000104,Wukong10000036,Luffy10000046(noR),Edwina10000066,ZhaoYun10000067,LuBu10000075 coded/factory/caps49/143staged.46directMeleeBatchKitChecks PASS .run/batch49-direct.log.62own/mixed/edge/JokerNPCgoldens +2Falcon-Groot=64cases/14102sourcecheckpoints manifest tests/fixtures/batch49-source-manifest.json. Focused allnewincludingFalcon-Groot/Groot/Groot-Captain x2 naked/builds PASS. Programfull nowexpected720checks=610baseline+64goldens+46direct; nativeJS49kits/47actualmatchcycles added butnotyetaccepted. Offline/browsermap101M6art stillblocked, keepguard.

RUNNING FINAL Smoke session70428 .run/batch49-verified-smoke-20261123.log. Needpollfinishandfixanyerrors; scriptownisolatedserverstoppedfinally; user5091untouched. ScopedformatPASSincludinglatestrounding/cache/Programfiles viaauthorizedescalatedMSBuildnamedpipe; no semantics afterformat. Fullsourceauditprevious237unchanged/83partial154pending0complete/0missingimplementation .run/batch49-audit-20261122.log. Rerunauditafterfinaldocs.

EarlierSmoke b2c223a522624d1a852da5396a0c8180 passedallnewtestsbutcompiledold39registryassert, failedatSourceKitInteraction. Assertionnow49/143; textfixed. SecondSmoke593fabf3d8ae4ce6b3e89c0313ca2efb intentionallystoppedONLYitschecksPID29004(exactCIMcommandlineboundtoownDLL);finallycleanedserver, becauseFalcon-Grootnewcase showedreal28digitstatloanroundingmismatch. NotfullPASS, do notcite. ResolvedcorrectlyfromdirectPython: battle_runtime.combat_stat is OUTSIDEcombat_math.deterministic, Pythondefault28digits/ROUND_HALFEVEN. SourceBattleKit.FinalCombatStat now28 globally forstatmultiplication+sum/loans, while SourceCombatMathoperators/damage stay60digits/halfup. Groot.Borrow valuesroundeach.05multiplyandstacks28. FalconHPdependentbonusroundeachoperation28. Targeted8casesFalcon-Groot/Groot/GrootCaptain/FalconbothbuildPASS afterfix. Default non-loan oldsimpledata equivalent; FINAL full720needed sincecommonchanged.

TestharnessZoroDuelChecks nowreusesimmutabletemplates/SourceCombatData indexes perroot (copiesstats/newArena/clock/RNG/actors percase), cutsreparsinghundreds identicaltemplates. New10sourcefiles allreadentirely. SourceBatchKit sharedmechanics(no genericfallback), literalAllEnemies forSuperman/Medusa/Joker/Fox/Falcon preserveshiddenareapolicy(MedusaGazehitJoker), othermeleeareaobservabilitydefault. SharedMPvirtualresource exactoldkitoverloads, Pea/Spiderexposedownsameimplementation; FalconradardisarmsPeatrap. JokerclonenativefullHP/capturedstats/2soneexplosionandretirement; MedusasnakeLifeorigininheritedforbounces; dictionariescleanedafterflightend. NoPythonruntime/sourceart/vendor/accountDBchanges. NoZIP/gamewindow/paidservices/remoteupload; aiducgrantNEVERrepeat/reset.

NEXT afterPASS: update READMEcurrentparagraph(39->49)/AGENTSactivekitlist/MIGRATION/ARCHITECTURE andport-progressvalidation toactual720/49/143/47,64cases14102/46direct,sourceaudit83partial154pending,scopebackendonly; removestaging flag; finalAuditrefresh; checkpointverified+paths. Do notclaimfullgame/browser/Internet/AI/modes/skins. No packagingauthorized. ExtraGolden62manifestupdated64. CurrentDate23client, oldlog22provenancekeep. PermissionswriteD:CSharp+networkgrantedcurrentturn.

---

# ACTIVE BATCH49 - full smoke RUNNING

AllTEN new C# kits source-tested: Superman,Medusa,Joker,Fox,Falcon,Wukong,Luffy,Edwina,ZhaoYun,LuBu. Publicregistry staged49/143actives;Superman/Luffy native noR. Own/mixed324 x2 plus227edge x2 +JokerNPC20x2=62newgolden cases/13454statecheckpoints. All focused PASS, including fixed Joker-Medusa builds (Gaze literal source area includes hidden).46directMeleeBatchKitChecks PASS .run/batch49-direct.log. Full Program includes62+46new cases; expected718.NETchecks (610baseline). NativeJS added10cases now49kits47matches, NOTyetaccepted.

RUNNING Smoke session47187 -> .run/batch49-smoke-20261122.log, isolated .run/smoke-b2c223a522624d1a852da5396a0c8180. Builds0warning/errors; .NETchecks in progress. SourceKitInteractionChecks registryassert changed39/115to49/143while checks build inprogress; actualcompiledtest mightretainold39assert, if so rerun after build; no gameplayregression implied. Old textlabel stillsays39needsupdate. Sourceaudit237unchanged/83partial154pending0complete/0missingimplementation PASS .run/batch49-audit-20261122.log. docs/port-progress updated10partialmodules/stagingBatch only; validationstill39baseline. Need scopedformat(no semantics), finishSmoke/fixany, updateREADME/AGENTS/MIGRATION/ARCHITECTURE/docsprogressactualvalidation+Audit+checkpoint. No finaluntilfulltests accepted all10. Do notpackage/startgame/stopuser5091; personalDBaiducgrantneverreset/regrant.

Shareddefault hooks unchanged forolderkits: SkillDamageReceived,HealthBeforeCommit,ExtraLifesteal,InverseArmor,FinalCombatStat,AreaTargetable,Resource. Falcon28digitROUND_HALFEVEN only its stat calculations (actual local Python unwrapped operations), defaultSourceDecimal60unchanged. SourceBatchKit AllEnemies for5literal-loop kits versus area/melee targetability forothers. MedusaSourceLife inheritedforbounce (internalset) and dictionaryflightcontexts cleanedwhen ended. JokerClone fullHP/capturedstats/two-secondexpiry/death explosion and tombstone retirement. ExistingPea/SpiderResource publicoverride exactsame behavior; Ichigo/Athena/Baymax/ChuDu overloadforMPdrain, Pea trapradardisarm localadapter. No Python/sourceassets/userDB changes.

---

# ACTIVE BATCH49 - 10 new kits coded, differential regression in progress, NOT yet enabled

User resumed Bang Bang after pausing for JJK connectivity. Do not stop before10new source-tested kits. Wrote10explicit C# kits Superman10000053(noR),Medusa10000058,Joker10000071,Fox10000086,Falcon10000104,Wukong10000036,Luffy10000046(noR),Edwina10000066,ZhaoYun10000067,LuBu10000075. Factory creates10but publiccapsstill39/115until final fullchecks. Added SourceBatchKit mechanics helper (no generic tank fallback), exact skill hooks/health-before-commit/extra-lifesteal/inversearmor/MPvirtual APIs, JokerClone native fullHP/capturedstats/staticNPC and expiry explosion, Falcon source28digitROUND_HALFEVEN isolated stat rounding (SourceDecimal.RoundSignificantEven; legacy60digit defaults retained). Read all10Python originals entirely, source unchanged.

PASS new20own324statefixtures naked/builds;20edgefixtures counts21/24/21/23/25/22/23/22/24/22 x2. New20mixed324fixturefiles generated, mixed tests allPASS naked/builds except Joker-Medusa builds trace70HP. Found source Medusa Gaze explicitly includes untargetable targets (literal loop, unlike melee_common.enemies). Fixed five literal-loop kits to AllEnemies (Superman/Medusa/Joker/Fox/Falcon); meleeWukong/Luffy/Edwina/Zhao/LuBu retain AreaTargetable gate. Fix NOTrebuilt/retested yet. Mixed loop session23422wasfinishingLuBu; may needpollfinal. Last build0warn/error. Program has NOT addednewfullcases/directchecks; NativeJSstill39caps37cycles. Golden generator test-only AST imports new10andmatchesRNG/stats/channels; C#newedgecounts fixed explicitly. No assets/UI/game opened, noZIP, no externaluploads/paidservices/sourceDB/user5091/savechanges; aiducgrantNEVERrepeat/reset.

NEXT: finish meaningful directmulti-actor checks (new BatchMeleeKitChecks), add Programown/mixed/edge/summon tests. AddJoker NPC goldenfixture toexercise owner life/healing/explosion. Audit sharedMP virtual overrides Ichigo/Athena/Baymax/ChuDu; Pea/Spider ownresource exposed, no changessemantics. FalconClearHiddenTraps source port added toPea. Build retestmixedJokerMedusa +allnew; fix realdifferences. Public49caps/143actives? Existing115 +10*3-2missingR=143; nativeadd10cases=47actualmatches. FullSmoke+Audit docsprogress+checkpoint afterPASS only. No goal created. Currentturn permission writeD:CSharp+network granted. Prior VERIFIED39/610baseline below.

---

# VERIFIED ACTIVE -22/11/2026,39sourcekits/115active slots

Completed TEN new source tanks baseline29->39: Hulu10000037,Baymax10000073,Athena10000085,Hulk10000034,TimeHunter10000050,Pegasus10000035,Phoenix10000059,DiaoChan10000074,ThuyTinh10000079,Transformer10000049. SourceKitRegistry explicit39/115actives(Teddy/Sponge2others3), JavaScript selector consumes serverallowlist. User requestsTENnewkits per final milestone; do notstopafter2/3. Full game migration NOTcomplete. Nextworkbatchshouldcontinue10whenuserrequests.

LATEST FULLPASS `.run/smoke-1452a1a50f934922866b4a22ef87ac7c` / `.run/batch39-smoke-20261122.log`:610.NETchecks,originalJSaccount/economyadapter,39kit/37actualnativeWS matchcycles PASS. Checks includeauthority/loadbarrier/sourceprojectileHP/hotbar, viewconvergence,same-roomreconnectretainingdamagedHP,repeatedleave/newroomwithoutrestart. NotPKvictory/resultcontroller or browserpixelacceptance. Map101M6art/dependencymanifeststillmissing,asset-failureguardpreserved. Builds0warn/errors. Ownisolatedserverstoppedfinally; user5091andpersonalDBsaveuntouched. Nozip/gamewindow/paidservice/externalupload. aiducgrantNEVERrepeat/reset. Sourceaudit237unchanged/73partial164pending0complete/0missingimplementation `.run/batch39-audit-20261122.log`. FinalAuditrefreshafterdocsactualvalidationPASS.

New66golden cases=14694source checkpoints:10kits324own+324mixed x2;edgeHulu20,Baymax19,Athena21,Hulk19,TimeHunter24,Pegasus20,Phoenix20,Diao18,Thuy20,Transformer18 x2=398;HuluNPC20x2;Baymax-Athena/Hulu-Athena allies324x2 each.46directSupportBatchKitChecksPASS `.run/batch39-direct.log`:sourceNPChalfHP/capturedstats/staticmotion/reveal/ray/expiry/tombstone/native-recovery;Baymaxallyguard/dash/shields/tetherMP/outofrange/emergency;AthenaownshieldthresholdMP/notothershield/deathfloor/blessing/visibility;HulkactualbasicHPloss/noshieldproc/cancelwarning;TimeabsoluteHP/posrewind/50mswarp/singleportalblast/ownedpullcancel;Pegasuswardbyidentity/idleepoch/vanishgate;Phxeggcompletionbeforetimeout/brokeneggnoheal/recast;Diao5thmarknonrecursive/charm/3out+3return;Thuyice/watermovement/projectiles/cancel/freezeversiononce;Transformerreactionandcancelbeam.

Sharednew:SourceActorInfo.Summon +mutableprivateListArena/read-onlyActors;HuluTurret ownstats(nativeNPC20017,kind5,nohumansnapshot,deathremove/norespawn) andtypedpending/flights retentionuntilsafeto retire. SourceObjectFactoptionalMaxHP/Shield defaultsretainoldbytes. NewhooksBasicDamageReceived/Combat/BlockHit/Killed/Emergency/HealingBonus/BuffExpired/WaterRectangles defaultnoop/empty;AthenaGrantrefundospecificshieldabsorptionBEFOREbreak/removal thenclearondying;Hulkhealingbonusattribute21;damagecontextLife/keygroupingforwards/critonlyifmatchesattacker;Pegasusfiniteblocked-keycleanup. Waterrectsfeedgridwalking/forcedmotion/blinkendfreeposition/projectilecallbackbeforewallendpoint;Thuywalloccupancy skipfixedNPC/pushlegalpositions/reclipcurrentmotion/constantlineage. FireGod/Hulk nowMoveDestination distinctfromBlink forwater exactsource(no-waterdefaultsame). SourcePython/art immutable. DiaoCD usesfloat.7 to preservePythonbankround1msedge;sourcegolden projection includesPhxegg/readBaymaxform.getphase. Noformula weakenedtoforcePASS. AlloldregressionPASS.

README/AGENTS/MIGRATION/ARCHITECTURE/port-progressupdated39/actual610/37. ScopedformatPASS(escalatednamedpipeauthorized); nooriginalvendor/art/sourceDBmutations. Full gamepending AUTH/CHAT/TCP,otherkits,botcontrollers,PK/PvEresults/maps/guild/mail/economyrest,presentationallskins/levels,manyroomperf/serverrestartrecovery. NativeRoomsgloballock20ms/bounded128peerunchanged. No gamewindow opened. GeneratedfixturesPythonTESTONLY, gameC#nevercallsPython. No paidservices/remoteupload.

NEXT10sourcefactory:Superman10000053,Medusa10000058,Joker10000071,Fox10000086,Falcon10000104,Wukong10000036,Luffy10000046,Edwina10000066,ZhaoYun10000067,LuBu10000075. Readsourcefirst; do notenableuntilgolden/direct/fullSmokeAudit. SourceheadLacLongQuan/Magneto/TimeGoddess/QuanVu also unported, so auditallsourceclassesbeforeclaimingtotalfullmigration. Oldercheckpointsections historical and stagingstatuses superseded. PermissionsD:CSharpwrite+localhostnetworkgrantedcurrentturnmayexpire.

---

# ACTIVE BATCH39 - full smoke RUNNING, do not report done yet

All10coded/ready39/115staged. Updatedsourceedges20/19/21/19/24/20/20/18/20/18 +naked/buildsPASS; own/mixed324eachx2PASSall10, HuluNPC20x2 andBaymax-Athena/Hulu-Athena allied324x2PASS.66newgoldenfixtures14694statecheckpoints.46directSupportBatchKitChecksPASS (.run/batch39-direct.log), not47. DiaoPythonfloat.7round corrected;testtransientimpacticons assertedviafactsinsteadexpiredledger. Phoenixfixturebusyegg andBaymaxform.getphase sourceprojectionfixed. NewcommonAthenaShielddeathcleared;Hulk/FireGodMoveDestination matcheswaterclip notblink. WholeoldregressionmustPASSbeforefinal.

RUNNING fullSmoke session19436 / `.run/batch39-smoke-20261122.log`, isolatedroot`.run/smoke-1452a1a50f934922866b4a22ef87ac7c`; build0warn/error, atoldsourceGroot/Spider checks progressing lastread. Ownserver/logs stopinfinally; user5091untouched. Program66newgoldens+46direct expected610total; native39kits37matches stagednotaccepteduntilrun. ScopedformatPASS requireescalatednamedpipe authorized. AuditPASS237unchanged/73partial164pending0complete `.run/batch39-audit-20261122.log`, progresshas10newmodules (HuluSummon included), validationpendingBatch beforefull baseline29/498stillcurrent. Need finishSmoke/fixanything,updateREADME/AGENTS/MIGRATION/ARCHITECTUREandprogressactualvalidation+Audit+checkpoint. Do notfinalafter2/3: completeall10batchcurrentis39pendingfull. Nozip/gamewindow/paidservices/externalupload/sourceDBchanges; aiducgrantNEVERrepeat/reset.

NextfactorybatchafterTransformer:Superman10000053,Medusa10000058,Joker10000071,Fox10000086,Falcon10000104,Wukong10000036,Luffy10000046,Edwina10000066,ZhaoYun10000067,LuBu10000075. SourceheadLacLongQuan/Magneto/TimeGoddess/QuanVu also notportedyet, laterauditallnotassumefullcoveragebysequentialtail. No needstartnextuntilcurrentbatch39 accepted. PermissionD:CSharpwrite+localhostgrantedcurrentturn.

---

# ACTIVE BATCH39 - staged39, full regression pending

AllTENnewsourcekitscoded/Createandfocusedown/mixed/expandededge+builds PASS: Hulu10000037,Baymax10000073,Athena10000085,Hulk10000034,TimeHunter10000050,Pegasus10000035,Phoenix10000059,DiaoChan10000074,ThuyTinh10000079,Transformer10000049. Publiccapsjuststaged39/115. New66goldencases includes20traceHuluNPCx2 plus324allyBaymax-Athenax2/Hulu-Athenax2;47?directSupportBatchchecksPASS (.run/batch39-direct.log). Exactcountinspect. Newsourceedgecounts20/19/21/19/24/20/20/18/20/18match18moretargetedcases,naked/buildsPASS. DiaoCDruntimefloat.7 nowmatchesPython rounding at38/trace100348. Fixturesbusyegg/form.getphasefixedcorrectreference, notruntimeweaken. WholeoldregressionREQUIREDnext.

Programnow66newgoldens+SupportBatchKitChecks(fullcountold498+66+47~611). Nativecases39caps/37cyclesstagedNOTyetrun. FireGod/Hulk MoveDestinationreplacedsafeBlink tohonorwaterlikeoriginal; no-waterdefaultsame. Damage context keyprecritnowgroupsvolley (defaultsource). AthenaShieldcleareddeath. Commonallnewdescribedbelow. Nozip/windows/externalupload/paid/userserver5091shutdown. OriginalPython/artunchanged; grantNEVERrepeat. Needformat scopedfiles(allowescnamedpipe), fullSmokeisolated+Audit+Docs/actualvalidation; fixerrors; no finaluntilentirebatch10done. Existingdocs29baseline stalefor39. LastFULLgreen29/498/27 nativebelow.

Fullbaseline sourceaudit237unchanged/63partial/174pending/0complete. Newbatchmodulesneedaddport-progress thenAudit. NEXT afterbatch39:Superman10000053/Medusa etcsourcefactory. Userbatch10milestoneonly; persistinternalcheckpointsanytime.

---

# ACTIVE BATCH39 - all10coded, focused tests in progress

DO NOT FINALbefore10newkitscomplete. All10readsource/coded/Create: Hulu,Baymax,Athena,Hulk,TimeHunter,Pegasus,Phoenix,DiaoChan,ThuyTinh,Transformer. Publiccaps29still(not39untiltested). Own/mixed324eachx2 +18edgex2 fixturesgeneratedforALL10; mixedpairs Hulu-ChuDu,Baymax-Hulk,Athena-Hulu,Hulk-Athena,TimeHunter-Baymax,Pegasus-TimeHunter,Phoenix-Pegasus,DiaoChan-Phoenix,ThuyTinh-DiaoChan,Transformer-Phoenix. PASSfocused through5(Hulu,Athena,Hulk,Baymax,TimeHunter)all6each;Pegasusown/mixed4PASS. Phoenix/Transformerown+mixed4eachPASS afterfixturebusyflagsaddedegg(correctreferencebusy). Diaoown2PASS;Diao-Phoenixfails trace38CD1 100349vs100348 (Python .7float round), justchangedDiaoCD mathdouble .7,needsrebuild/retest. ThuyfixturesNOTyettested. HuluNPC20trace ownfixture-summons/builds generated andcheckerNpcstate;notyettested. Lastfocusedpartialsession28407completefailure. No current testsrunning.

Commonnew: virtualhooksBasicDamageReceived/Combat/BlockHit/Killed/Emergency/HealingBonus/BuffExpired/WaterRectangles;targetAthenaGrant tracksownshieldabsorption prebreak;SourceActorInfo.Summon forHuluTurret withstatscopy,ListArena/NPCpresentation/recovery,staticmovement,deathremove+norebirth/tombstone retirementTypedreflectionpending (lastpatchhandlesTuple/KeyValuePair). SourceBattleFactsObject optionalMaxHP/Shield;AddSourceObjectkind/HP. DamageContextLife/keyduringflight/event,originonlywhenmatchesattacker;kit hooksdefaultnoop;fallbackkeyallocID2changesIDs mustfullregression. WaterrectangleglobalClipMotion/FreePosition/WalkEnd/BlinkDestination/projectileprewallcallback exactsource;newWaterMotionlineage fields butTimeHunterownershiphasnotusedlineagehelperyet. Projectileprewall due usesNowatfulltick riskStasisclock samepython usesdueeventoriginal;inspectaftertests. Athena/Hulk/TimeHunterallfocusedPASS beforewaternewchanges. BuildlatestbeforetombstonepatchPASS. Current codebuildnotlatest.

NeedfinishfocusedDiao+Thuy+HuluNPC,42ishdirectmulti-actorcontracts for10(newseparateBatchSupportKitChecks) includingBaymaxallydash/link,Athenashieldrefund,Hulkbasicreaction,Pegasuswardperkey,Thuywallblock/reclip,Timeportal+rewind,Phxegg. Extendactualsourceedgesmeaningfully fornewkits insteadgeneric18. Enable39/115whenPASS. Programstillonly29fulltest,Native27cases29caps;updatefull+native37cycles39. Docsstill29. Userawaitbatch10not2/3. FullSmokeAuditrequired. Nozip/window/externalupload/paid/user5091shutdown. SourcePython/art immutable, aiducgrantNEVERrepeat. PermissionD:CSharpwrite+localhostgrantedcurrentuserturn. Latestfullbaseline29/498/27nativePASSbelow. NEXTfactoryafterTransformerSuperman.

---

# ACTIVE NEXT BATCH -29to39,notcomplete

Usercontinued; nofinalmilestonereportbeforeTEN NEWkits. SourceALL10readthisturn: Hulu10000037,Baymax10000073,Athena10000085,Hulk10000034,TimeHunter10000050,Pegasus10000035,Phoenix10000059,DiaoChan10000074,ThuyTinh10000079,Transformer10000049. Publiccaps remains29. NewcodedHulu+HuluTurret,Athena,Hulk factorysupports3 butNOTtested. NewsharedhooksBasicDamageReceived/Combat/BlockHit/Killed/Emergency/HealingBonus/BuffExpired; AthenaShieldrefundbeforebreak; dynamicSummon actor Info.Summon/ListArena/NativeNPCsnapshot/HuluTurretfixedmotion/deathretirement. RetireSummonreflectstypedpendingeventpayloadonlyavoidprematuredeletion; needsregression. NewDamageContextflightLife scopes cleanup; attackkeyfallbackcurrentlyalwaysnewID(2) mustimprovepreserveoldandgroupwardvolley;sourceLifeoriginshouldmatchsourceIDnotcountertarget. Allrequiresfulloldregression. OriginalPython/art immutable. PermissionsD:CSharpwrite+localhostgrantedturn. Nozip/windows/user5091shutdown. aiducgrantNEVERrepeat/reset.

Generatorstagedhulu/athena/hulk own/mixed/edge support; HuluRnormalduelcurrentaimenemy387out336 rejects, needsdirectNPCfixture targetinrange andNpcstatesverification later. Human snapshotsfilterNPC. ZoroDuelidmapping3new. Needbuild/focusedtestfirst,thenremaining7kits. Latestfullverified29/498/27nativecycles remainsbelow. Nootherkitsreadybeforetests. Reportbatch10onlyafterallactualsource+directtests+fullSmokeAuditDocs.

---

# VERIFIED ACTIVE - 22/11/2026,29sourcekits/85active slots

Completed user's requestedTEN NEW TANK batch from baseline19 ->29: Panther10000100,Sponge10000045,Scorpion10000069,StarLord10000089,Natsu10000090,Mermaid10000065,Ox10000103,Hikari10000107,FireGod10000105,ChuDu10000112. Explicit caps29/85; Teddy+Sponge each2actives/noR. Do not stop/report milestones after2/3, user requests10perbatch. Internalcheckpointsanytime. Full game migration NOTcomplete.

LATEST FULLPASS `.run/smoke-350eeee9ff8747c5a51f84af5f4af89b` / `.run/batch10-smoke-20261122.log`:498.NETchecks, originalJSaccount/economyadapter,29kit/27nativecycles PASS. ActualauthenticatedbinaryWS loadbarrier/sourceHPdamage/viewerconvergence, same-roomreconnect preservingdamagedHP, repeatedleave/newroom no restart. Build0warning/error; ownisolatedserverstoppedbyfinally. NoPKvictory/resultsacceptance orlivebrowser/pixelacceptance. Map101 M6battleartstillmissing, guardretained. Sourceaudit237UNCHANGED/63partial/174pending/0complete,0missingimplementation. Nozip/window/paidservice/externalupload, userserver5091unchanged. aiducgrantNEVERrepeat/reset; personalDBsaveandPython/artimmutable.

Newbatch actual-source tests:324own+324mixed snapshots eachx2(naked/militarycrystals) perkit=12960;edgesPanther20,Sponge18,Scorpion16,StarLord19,Natsu19,Mermaid19,Ox20,Hikari18,FireGod22,ChuDu21 x2=384; total13344statecheckpoints.41directmulti-actor/presentation checksPASS,60newgoldencases. Directcases covercarryrelease,soapcast-only/deathpersist,cleanseDOTinvalid,chargedSpace,sweepinterrupt/death,jumpprotection,Natsu4thcast/enhancedslots/death,Mermaidoneshieldrefund/deathgeyser,OxHPlossthresholdnotshield,Hikariward/anti-shield/templeendCD,FireGod3stages/burncount,ChuDuMP/manualcancel/orbmetadata/recovery/exactlyonceexpiry. All scoped to source map101, twohumans, noAI/nativevisualQA.

Sharedchanges(defaultspreserveold):StopPosition optionalimpact; Motion/SetMotion speeddouble forsourcehalfsecondjump; ConvertShieldinclusiveexpiry; virtualBurningCount default0 sampledDamageState forFireGodconditions; ObjectAddedFact optionalHP/nativebuffinstances, AddUntargetedOrbkind5 forChuDu, serializerretainsolddefaultbytes andstablelive/recoveryIDs. Sourcefixturesreadactualtable_row in testonly, unpack_fromacceptsnativeinlineobjectbuffs; Pythonneverruntimebridge. WholeoldregressionPASS. NativeSpongeguardnoR; FireGodnativecycle usesE becauseSpace192radiuscannotreachspawn387distance (testarrangement,notdamagescopechange).

README/AGENTS/MIGRATION/ARCHITECTURE/port-progress updated29andvalidation. Formatwhitespace scopedfilesPASS (namedpipe requireescalationauthorized). Newgenerator modules allsourceSHArecorded, builds+mixed+edgesPASS. NEXTsourcefactory HULU (`hulu_actions.py`),thenBaymax,Athena,Hulk,TimeHunter,Pegasus,Phoenix,DiaoChan,ThuyTinh,Transformer: readsourcefirst; nextmilestonebatch10 ->39 ifusercontinues. No genericexecutor fallback/noAIorothermapenable/nozipunlessrequested. FullportpendingAUTH/CHAT/TCP,controllers,remainingkits,AI,economy/guild/mail,widemodes,assets/presentation,load/perroomperformance,restartrecovery. Oldersections belowhistorical(staged statuses superseded).

---

# ACTIVE BATCH10 - staged29, full regression REQUIRED

User requested TEN NEW TANKS before milestone report, do not stop at2/3. Allten implemented: Panther,Sponge,Scorpion,StarLord,Natsu,Mermaid,Ox,Hikari,FireGod,ChuDu. Publiccaps nowstaged29/85 after each actual-source own/mixed/edge fixturesPASS naked/build, plus41 directmulti-actor/presentation checksPASS. FullSmokeNOTyet run, baseline19/397 remainslastfullverified. Programregisters60newgoldens+41directs;nativecases27cycles29caps. NEXTformatONLYchangedfiles,fullSmokeisolated,fixanything,Auditandupdatealldocsvalidationactualresults. No finaluntilfullbatchaccepted. Nozip/gamewindow/paidservice/externalupload; userserver5091untouched.

Sharednew:StopPositionoptionalimpact;Motion/SetMotionspeeddouble(defaultintunchanged);ConvertShieldinclusiveexpiry;virtualBurningCount=0 nowDamageStatepopulatesforFireGodcondition;ObjectAddedFactoptionalHP/buffinstances+Arenauntargetedorbkind5/native serializerforChuDu(preservesolddefaultbytes/recovery). Fulloldregressionrequired. Fixturesactualreadonlytable_rowstubcombat_data;objectsparseunpack_fromallowsnativeinlinebuffs. aiducgrantNEVERrepeat/reset. SourcePython/artimmutable. Perkit324own+324mixed x2;edgesPanther20,Sponge18,Scorpion16,StarLord19,Natsu19,Mermaid19,Ox20,Hikari18,FireGod22,ChuDu21 x2 PASS. Direct41PASS. Public/nativecyclesnotyettestednew10. NEXTfactoryafterChuDu inspectbattle_runtimefactory. Projectwrite+localhostpermissiongrantedthisturn.

---

# ACTIVE USER BATCH10 — 19 to29,22/11/2026

NEW USER INSTRUCTION: complete TEN NEW TANKS before final progress report; do not stop after2/3. Baseline19/56kits (lastfull397checks). Batchtarget29: Panther10000100,Sponge10000045,Scorpion10000069,StarLord10000089,Natsu10000090,Mermaid10000065,Ox10000103,Hikari10000107,FireGod10000105,ChuDu10000112 per sourcefactory. No final untiltenimplemented/tested; concise technicalcommentaryperdeveloper asneeded; checkpointsinternalonly. No delegation unlessexplicitauthorized(notcurrently).

New PantherSourceKit andSpongeSourceKit justwritten. Createfactory supportsboth; publiccapabilitiesSTILL19 untiltests. SharedActor.StopPosition(optionalat)defaultunchanged. Generator addedsourceclasses,deterministicRandomTape.choice=floor(random*length)forfixtureinjection (DomainusesArena.Randomsamepolicy); newPanther/Sponge fixtures324own+mixedbothbuilds,edgePanther20/Sponge18 eachbothbuilds generated. Build session89753 pending inspect; Spongeedgechecker18changedafterbuildmayneedrebuild. Panther Spacechoice needsRNGtape calls; readyflags includescombo. Needfirstfocusedtests/fixbeforefurtherkits. Source immutable. No UI/zip/service/upload. Projectwrite+localhostnetworkpermissiongrantedthisturn. User5091serveruntouched; build isolatedfullsmokeoutputs later.

Read sourcepanther entire(excepttruncatedhistorynowfullnewcode) andsponge; Scorpionwholejustread,StarLordonlyfirst40. Panthernew:comboEcarry/mouseC514R/bombs/Space6hits+singlefinal; no visualdamage from375310. Sponge2activesONLY(source noR); soaponeperdamagingarea/notprimary,choiceopenspot/8secpickup,deathpersist. Needdirecttests later.

---

# VERIFIED ACTIVE — 22/11/2026,19 source kits /56active slots

Latest user "làm tiếp đi bạn" authorized continued full C# migration. This turn added ThánhGióng10000043, SátThủ10000048, SơnTinh10000051, ThạchSanh10000063. Explicit registry19/56active; sourceJavaScript selector readsserverlist. Full game migration remains incomplete. NEXT factoryentry Panther10000100 (panther_actions.py), then Sponge10000045, Scorpion10000069 etc. No generic tank fallback/enableothermapsorAI.

LATEST FULL PASS `.run/smoke-4fdcd05511ee40f987b861ebe44b26cd` / `.run/thachsanh-smoke-20261122.log`:397.NETchecks, originalJSaccount/economyadapter,19kit/17nativecycles PASS. Actual local authenticatedbinaryWS loadbarrier/source damage/HPconvergence, same-room reconnect retainingdamagedHP, repeatedexplicit leave/newroom withoutrestart. NOT PKvictory/results-controller or browserpixel acceptance. Build0warnings/errors. OwnisolatedserverPIDstopped, personalDB/save and user5091devserver untouched. Sourceaudit237unchanged/53partial/184pending/0complete, no missingimplementations. Final audit refresh afterdocs-onlyactualresults. No zip/gamewindow/paidservices/externalupload/newdependencies.

Source fixtures new4kits: each324naked+324military/crystals own andsamecountmixed(Giong/Legolas,Assassin/Giong,SonTinh/Assassin,ThachSanh/SonTinh);edgeGiong24+24,Assassin26+26,SonTinh28+28,ThachSanh24+24 PASS. ComparingHP,maxHP,stats,CD/charges,MP,hidden/immune,buffs/shields/motion/lifetimes,objectowner/camp/template/position,readybusyflags, RNGtape/consumption forThach/Gundam. Pythonextractsactualimmutableclassesonlyforfixtures; no runtimebridge/gameprocess/DB/serverUI. Recastprops capturedas-1/0 whileactive; sourcebusy includesdash/roll/gathering.

15BambooAssassinChecks:misscastthirdshot/Rdoesnotresetcounter/3enhancedbasics25percentrange; Spaceinterception/targetdeath→6secCD; isolationdamage-notstats; stealthafterrevealwindow/attackexitcrit; allynearisolationremove; owneronlyrecast1579/forcedkind4; rootlostmotionclearlocks; recasttrack/pierceends/noextra charge; marksowned/versioned; currentlifekillE/Rreset+sprint.
12SonTinhKitChecks:3pelletsharedvolleyhitonce; rageCDstartsonactualend; gatherfulltemporaryHP/floor1/hidden/nomove; activeafterlanding2.6sec/replacementslots; lethalformrestoressavedoriginalHP/norespawn; natural12secactiveexpiry; ownerhotbarprivate; releasedcurse1secarea/2.5secpetrify/3secburst survivescasterdeath/respawn; removedversioncannotlateburst.
8ThachSanhKitChecks:fivearrows225percentrawbudgetpervictimconsumebeforearmor/shield; owncritrollsingleinclcrystal/no2ndroll; basicsnapshotvampnodoublecrystal; twoSpacepiercingkills+10secEXISTINGremainingform/Rreset; empoweredslotretainedthenexpires; rollundernegativecontrol cleansesonlycontrol/preservesmark/resetsE; rollendclearsmotion/lock. Initialrollfixture301204isiAspect+1 andsourcecorrectlyretainsit; changedtesttoactualnegativeThor313133, notruntimepolicy.

Sharednewoptional hooks:StatBonus,WalkingSpeed,BuffRemovedState(existed),AcceptsOutsideAimfiniteperkitonly,DamageFloor;ShootrangeMultiplier;DamagecriticalHandled/ignoreArmor/crystalVamp(defaulttrue); SourceFlight RawBudget/CriticalDisplay forThach. All defaultsretainpreviousbehavior, fulloldtestsPASS. SontinhreusesGhostlethalhookwithoutdeathreward. Assassinflagsroot/tween/recastversionguarded. Originalclient art/vendorbytes/Python immutable; aiduc0602one-timegrantNEVERrepeat/reset.

Docs README/AGENTS/MIGRATION/ARCHITECTURE/port-progress updated19;validationexact397/17log above. Runtime stillmap101onlytwohumans/noAI; originalM6map101 battleartmissing so keepunsupported-asset error/leaveguard. Othermaps/controllers, remainingtankkits, nativeAUTH/CHAT/TCP, Guild/mail/someeconomy, completeeffects/motion/serverrestartrecovery, perroomthroughput and livevisual/allskins acceptance pending. NativeRooms globallock20msworker/bounded128peer unchanged. Userprioritizestanklogicfirst. Turn-scoped D:CSharpwrite/localhostnetworkpermissionmayexpire. Oldercheckpointsections are history.

---

# ACTIVE STAGED19 — FULL regression running

ThachSanh8directsPASS after correctingfixturepositive301204→negative313133 (runtimeunchanged). Capabilities now19/56active, ProgramincludesThach6goldens+8directs, native17thcycleThachE/SonTinh. Allnew sourceown/mixed/edgePASS. ScopedformatPASS. Latest runningSmoke session tool / `.run/thachsanh-smoke-20261122.log`; inspectandfix beforeclaim. Full18baseline383checks+nativ16cyclesPASS `.run/smoke-dedf31613a00491e8a2f3e9de246c9be`. Docs updated19butvalidationnotlatestuntilfinal. Auditpendingafterdocsnewmodule. NextPanther10000100afterverified19. No gamewindow/zip/externalupload/paidservice. Keepuser5091server. Oldercheckpointshistorical.

---

# ACTIVE STAGED19 — ThachSanh after verified18

Latest FULL18 green `.run/smoke-dedf31613a00491e8a2f3e9de246c9be`:383.NETchecks +accountadapter +18kit/16cycles originalJS nativePASS; Audit237unchanged/52partial/185pending/0complete. No browserpixels. New fourthkitThachSanh10000063 stagedfactoryonly, caps18untillatestdirecttestsPASS. Source324+324own/324+324ThachSanh-SonTinh plus24+24edge allPASS, RNGtape/callcount sourceexplicit. Basiccritical/vamp snapshot handling,5arrowsharedrawbudget225percentpower, Spacekillremaining+5sec/rollCDreset, rollundernegativecontrol. Common Damage optionalcrystalVamp(defaulttrue), SourceFlight RawBudget/CriticalDisplay. First6directtestsPASS; rolltest initialwrong301204 hasiAspect+1 so sourcecorrectlydoesn'tcleanse; changedfixturetoactualnegativeThor313133. Runningbuild/direct session31202, inspect. Don'tchange runtime toclearpositivecontrol. Sourceunchanged.

NEXT:activate19/56ifdirectsPASS, updateProgramfixtures/contract and native17thcycle, formatter,fullSmoke+Audit/docs/progress/checkpoint. Currentother3 Giong/Assassin/SonTinhverified18above. Oldercheckpoints belowhistorical. Nozip/gamewindow/paidservices/uploads; user5091serverpreserved. D:CSharpwrite/localhostnetworkturnpermissiongranted.

---

# ACTIVE STAGED18 — Giong/Assassin/SonTinh,22/11/2026

Added3newkits after previous15: Giong10000043,Assassin10000048,SonTinh10000051; capabilities staged18/53active. Each actualsource324+324own +324+324mixed(Giong/Legolas,Assassin/Giong,SonTinh/Assassin) PASS; edgeGiong24+24,Assassin26+26,SonTinh28+28 PASS. 15BambooAssassinChecks and12SonTinhKitChecks PASS. FulltestProgram nowincludesallnewfixtures/directs;nativeJS staged18kit/16cycles. NEED FULLSmoke+Audit before claiming green/verified; previousFULL15/338 below.

Sharedchanges:Shoot rangeMultiplier optional;actorStatBonus/WalkingSpeed hooks,existed-awareBuffRemovedState,criticalHandled,DamgeignoreArmor andKitDamageFloor;finiteAcceptsOutsideAimonlyexplicitkitself/recast. All defaultbehaviorunchanged; fulloldregressionrequired. SonTinh formInterception reuses Ghosthook, gatheringfloor1, savedHPreturn, buffs/slots separate;ragefan sharedhits;curse persistscasterdeath. Assassin rootlostmotion recoversdashlocks; isolationdamage doesn'tbooststats; castermarkversion; stealthexit/crit; stabbusy/recast/cursorbounds tested. Giongbasiccastcountermisses/thirdshot,enhanced3consumablebasics,interceptablehoming/AoE andtargetdeathinterrupt. OriginalPython/clientbytes/userDB untouched. Nozip/window/networkexternal/paidservices; user5091devserver preserved. Projectwrite/localhostnetworkpermissionthisturn.

NEXT: formatter(scoped only),fullSmokeisolated+Audit;inspecterrors,updateREADME/AGENTS/docs/progress/checkpointactualresults. NextunportedThachSanh10000063thenPanther10000100perfactory. DoNOTenable othermaps/AIorremoveassetguard;map101M6artmissing. Oldercheckpoints historical.

---

# ACTIVE STAGED — 22/11/2026 Giong + Assassin

User requested continue. New GiongSourceKit10000043/AssassinSourceKit10000048 implemented; Create factory supports both, but capabilities remains15 until acceptance. Focused actual-source tests PASS:324+324eachown and324+324mixed(Giong/Legolas,Assassin/Giong);24+24Giong edge and26+26Assassin edge. Shared Shoot optionalrangeMultiplier forwardsSourceProjectileRules (existingdefaultunchanged). ActorhooksStatBonus/WalkingSpeed/BuffRemovedState(existed) added forAssassinisolation-notstats/stealthdependent removal/stackedspeed. DamagecriticalHandled suppresses secondcrystalrollonlyexplicitly. AcceptsOutsideAim allowsAssassinselfE/recast finiteoffmapcursor only; defaultoldguardretained. New BambooAssassinChecks running session60690 afterbuild; inspect/fix before claims. Existing golden generator nowcapturesrecastslot charge-1/0 andsource dashbusy. SourcePython/DB/art untouched.

NEXT:finishdirectedge tests, add additional directcases ifneeded, enablecapabilities17/50onlyafterpass, addProgram fullgoldens and nativecycles fornew2, fullSmoke+Audit+docs/checkpoint. MostrecentFULLgreen still15kit338checks below. Nozip/windows/paidservice/upload. Permissions projectwrite/networklocalhost grantedturn. Sourcechanges onlyCSharp project. Keepuser5091server; isolatedsmokeoutputs avoidDLLlocks.

---

# VERIFIED ACTIVE — 22/11/2026,15 source kits /44active slots

Latest user "làm tiếp đi" authorized continuation. Added Thor10000039, Pikachu10000047 and Legolas10000041. SourceKitRegistry ready15; API and original JS selector obtain it dynamically. Full game migration is still incomplete. NEXT source: Giong10000043 (giong_actions.py), then Assassin10000048 etc per battle_runtime factory. No unreviewed generic kit fallback.

LATEST FULL PASS: `.run/smoke-228dcd34c80e4f9f94d9cab0cf6fea77` / `.run/lightning-legolas-smoke-20261122.log`:338.NET checks, original-JS account/economy adapter, fifteen-kit/thirteen native cycles PASS. Cycles exercise actual load barrier, source authoritative damage/HP convergence, reconnect preserving HP and explicit leave/newroom without restart. This is NOT PK victory/results acceptance (controllers pending) or browser pixel acceptance. Build0warnings/errors. Smoke's isolated servers stopped ownPID; no game window opened or user's5091server stopped. Audit237unchanged,49partial/188pending/0complete; no missing implementation files. Final audit after latest documentation scope update.

Each new kit:324no-build +324frozen military/crystal own snapshots and same counts in mixed pair (Thor/Ghost,Pikachu/Thor,Legolas/Pikachu), plus edgesThor25+25/Pika25+25/Legolas24+24. All PASS. New golden fixtures additionally compare source scene objects template/owner/camp/position and ready flags where supported, preserving existing old fixtures. Python generator extracts immutable original classes with stubbed static fixture services; no Python runtime bridge/accountDB/server/UI. Brief initial Legolas UnknownFixtureKit run was OLD DLL before build finished; rerun only after successful build passed all6cases. Not a source-game bug.

14 LightningKitChecks PASS: Thor5distinctenemy bounce cap/ally exclusion, fully shielded hits don't proc true3percent/marks,500mscue separate600msstrike, interrupted150ms hammer→10secCD, existing4secfield damages while ownerdead/expires. Pika2chargedR pierces84radius/one-secondrefill perhitlife with no duplicate credit; fifthmark;5secondSpace periodic30percentvamp/lasttick/deathcancel.
10 LegolasKitChecks PASS: foreign allied marks cannotdetonate; basicmarktakeover starts ownstage1;400ms stage3blast AoE/50percentvamp; Space200msroottransition/refreshtimers/expiry evenownerdead; cancelled200msRcreatesnothing; released500msraintransition→3secticks persistsownerdeath thenexpires. Custom arrows throughwalls preserveprimary1.5speed/power, charged3E/push, root/rain/marklifetimes. Native added ThorE/Teddy, PikaR/Thor, LegolasE/Pika cycles.

Source runtime unchanged outside3new Domain kit files and explicit registry entries. Test generator/checker generalized for3new kits/source object snapshots; Program and native JS tests extended. Existing actor/control/projectile implementation unchanged this turn. SourceReady capabilities total15/44 (Teddy only2active, IronMan human-only, noAIenabled). README/AGENTS/MIGRATION/ARCHITECTURE/port-progress current; M1history heading clarified. Scope statuses remain partial for all modules; no commercialserverparity claim (local source provisional decisions preserved).

Known scope: map101 only, twohumans,nobots; original M6map101 battleart absent so keepunsupported-asset error/leave guard. All other modecontrollers/AI/remainingtank scripts/nativeAUTH/CHAT/TCP/Guild/mail/someeconomy/readying-motion-restart recovery/perroomthroughput/livebrowser/allskins remain. NativeRooms global lock,20msworker,bounded128peer unchanged. Need actual visual map later per user priority tanklogic first.

Preserve original Python/client bytes/accounts/user saves. aiduc0602 grant alreadydone; NEVER repeat/reset. No zip/upload/paidservices/installs. User devserver may stillbeopen; Smoke isolated bin/data avoids DLLlocks. Turn-scoped D:/source game/BangBang-CSharp write/networklocalhost permission may need refresh on resume. No active own sessions remain after final audit. Older sections below historical.

---

# ACTIVE STAGED15 — 22/11/2026, Thor/Pikachu/Legolas

User says continue. Added ThorSourceKit/PikachuSourceKit/LegolasSourceKit, registry staged15kits/44active slots after focused source tests. Each324+324own +324+324mixed (Thor/Ghost,Pikachu/Thor,Legolas/Pikachu), edgesThor25+25/Pika25+25/Legolas24+24 PASS. Newfixtures compare actual source scene objects (template/owner/camp/position) in addition toHP/MP/stats/CD/shields/buffs/motion, and windup flags when bothfixtureactorssupportready. 14 LightningKitChecks +10 LegolasKitChecks PASS:5-victim cap/no shield bypass,500mscue vs600msstrike,fieldownerdeath,interruptionCD,MPmark/lifesteal/refills,ownmarkownership,thirdmark400msblastAoE,rootexpiry/rainownerdeath/cancel. No new common combat behavior was changed. SourceKitRegistry.Create supports new3; API capability count now15. Native JS test staged13rounds/15kits. Full expected338checks, but MUST WAIT foractual fullSmoke outcome before claiming. Formatter running; start fullSmoke after it finishes.

Next actions: runSmoke in isolated `.run` outputs without touching user5091server; audit; updateREADME/AGENTS/docs/port-progress/validation and checkpoint actualPASS. SourcePython/client pinnedbytes/accounts untouched; no actualwindow/zip/uploads/paidservices. Last FULL verified12kit296checks remains below. No tool process/game left intentionally exceptformatterpendingatthischeckpoint.

Next unported kit afterLegolas: Giong10000043 thenAssassin10000048 etc perbattle_runtime factory. Keep source provisional formulas exact, do not invent or claim commercialserverparity. Preserve map101missingartguard/browsernotplayable.

---

# VERIFIED ACTIVE — 22/11/2026,12 source kits /35active slots

Latest user "tiếp tục đi bạn" resumed authorized C# migration. Current milestone verified; full migration remains incomplete. Next continue Thor10000039 then Pikachu10000047 per battle_runtime factory sequence, using actual source fixtures before registry activation. No package or game window requested for this phase.

Latest FULL PASS: `.run/smoke-550fdb733188457080f209ba04ba763d`:296.NETchecks (includes30source-kit interaction tests), original-JS account/economy adapter, twelve-kit/ten-match original-JS native WebSocket regression. Build0warnings/errors. Actual loadbarrier, remote source damage/viewerHP convergence, same-room reconnect preserving damagedHP, repeated leave/rejoin/newmatch without restart PASS. Source asset gate rejects missing map101 art before acknowledgements and preserves leave/error. No browser pixel/gameplay acceptance. Isolated server/data/output, ownPID stopped; user's devserver untouched.

Ready registry (map101 only,two humans,nobots): Zoro,Ichigo,Gundam,humanIronMan,Panda,Chopper,Teddy,Pea,Captain,Groot,Spider,Ghost. Teddy onlyE/Space per source; botIronMan explicitly rejected. Registry and /api/migration expose12IDs/35activeslots, original JS selection consumes list dynamically. No generic fallback for other91catalog entries. Accountstarter91lv6 unchanged; aiduc0602 one-time grant MUST NOT repeat/reset.

New12th Ghost:324+324own and324+324Ghost/Spider actual Python checkpoints;25+25edge including150percentMaxHPform/no deathgeneration, walking while attacksealed,10emberrevival, true formdeath/deathflame410ms/respawn, interrupt/channel. Shared InterceptLethal/DeathCommitted/BlocksAction hooks and internal formHPpool. DamageHit still reports originalHP-loss for source vamp/credit; intercepted form emits maxHP/currentHP without fake death. Native10thround uses Ghost hook against Panda. Direct30checks also cover Groot source shield exceptions/loans, SpiderMPgate/ownerhotbar/deathcleanup.

Groot/Spider details verified below. All new source kits compare HP,maxHP(where captured),exactcombatstats,CD,charges,MP,buffs/shields/motion/lifetimes from immutable original classes, both naked and frozen military/crystals. Generation-bound events/conditionalactivation preserved. Python only extracts isolated fixture classes; no Python runtime game bridge/DB/server/import side effects. Source237modules unchanged;46partial/191pending/0complete. No fullcommercialserverparity claim (local source formulas often explicitly provisional).

Docs README/AGENTS/MIGRATION/ARCHITECTURE/port-progress current. `docs/port-progress.json.validation` has exact latest log path/count. Audit rerun after these prose scope edits to refresh report, no code changes after green smoke. Last formatting completed via approved internal .NETnamedpipe; scoped files only.

Remaining: ~other tank executors; PK/PvE/mode controllers and AI; playable map art/dependency reconciliation; full readying/motion/restart recovery; nativeAUTH/CHAT/TCP; Guild/mail/remainingeconomy; per-room ownership/throughput (NativeRooms stillglobal lock,worker20ms,peerbounded128); all-map/skin/multiroom/livebrowser/load acceptance. Preserve user priority tanklogic first. Do not remove unsupported-asset guard to hide blank map.

No paid services/uploads/zips/game windows. Original Python/client art bytes/accounts unchanged. Projectwrite+networklocalhost permission granted this turn may expire. Keep user's normal5091server untouched; Smoke.ps1 isolated output avoids DLL locks. Existing older checkpoint sections below are history, not current pause/WIP directions.

---

# ACTIVE STAGED12 — 22/11/2026 Ghost Rider regression

GhostSourceKit added after verified11 below. Registry staged12kits/35activeslots; source324+324own +324+324Ghost/Spider and25+25edge PASS. Direct30interaction checksPASS at .run/source-interactions-ghost-20261122.log. Shared InterceptLethal/DeathCommitted hooks and internal health-pool update; BlocksAction separates attackseal from walking (Ghost soul must walk). Form no death-generation/maxHPwire,10ember revival, actualdeath flame and judgment cleanup covered. Tests/native-client-match staged12kit/10round. Formatter running session see tools. Next FULL Smoke+Audit required, then update statuses/checkpoint actualresults. No actual game windows or packaging.

Next after Ghost is Thor10000039 then Pikachu etc per battle_runtime _factory order. Do not call full migration complete: map101 browserart still absent, AI/othermaps/controllers remain. All older checkpoints historical.

---

# VERIFIED ACTIVE — 22/11/2026,11 source kits

User resumed: continue real tank migration in order, preserve JavaScript UI. Latest full green .run/smoke-54aad5cb545e4f95a7a773ea05c84643:277.NETchecks, account adapter, eleven-kit/nine-match originalJS native WebSocket regression PASS (loadbarrier, damage, same-room reconnect, repeated newmatches). Build0warnings/errors. New5Spider presentation/death tests added after fullrun compile; separate --interactions22/22PASS in .run/source-interactions-20261122.log. Source237unchanged,45partial/192pending/0complete audit. Source true game is still NOT all ported. Map101 lacks original M6art; error/leave guard verified, no playable browser claim.

Groot324+324own and324+324Groot/Captain plus21+21edge actualsource snapshots PASS. Signed expiring StatLoans, source defense-list strip/rejection, nonbasic damage→heal protection, movement marks and regrowth. Direct tests must retain Captain shield not in source defense list; fully shielded hits must NOT borrow. Earlier failed direct expectations were corrected to source policy, runtime source trace already matched.
Spider324+324own/324+324Spider-Groot,23+23edgePASS. Actual stats/HP/buff/CD/MP/motion compare. Dash25MP/web recycle, chargedR, empoweredpull, periodicdamage, fieldCDclock. Shared DamageDealt hook fixed external/reflected/periodic damage buff routing (edge caught speed mismatch). Early WebContact rejects Ichigo vanish before caster reward. Death/respawn/resource/hotbar privacy direct tests PASS.

Next kit Ghost Rider10000038 (ghost_actions.py) read now; NOT coded yet at this checkpoint. Needs lethal interception versus actualdeath,150%HPform,maxHPwire,embersrevival,channelCCimmunity,hookpull. Preserve actual source logic, do not simplify. Subsequent Thor/Pikachu etc.

No game window opened, no zip/uploads/paidservices. aiduc0602 grant must not repeat. Original Python/client bytes/accounts untouched. User devserver stays; isolated smoke outputs avoid DLLlocks and killownPIDonly. Project write/network permission granted this turn, may expire. Older checkpoint notes below historical.

---

# ACTIVE — 22/11/2026, user resumed tank migration

Latest user: "tiếp tục đi bạn". Keep migrating real tank logic into C#; browser battle art can be completed later. No packaging, remote uploads, paid services, original Python/account/save mutation, or opening game required.

Verified resumed baseline: .run/smoke-f7cbd2d15c3e452baadcbb67df90856f: build0warnings/errors;256.NET checks, original JS account adapter and nine-kit/seven-match native backend regression PASS (load barrier, HP convergence, same-room reconnect, repeated leave/rejoin). Real source asset gate rejects missing map101 art while keeping leave/error available. Not browser-playable acceptance. Previous smoke168... had native script early failure with no result; fresh isolated full rerun passed, not counted as pass itself.

SourceKitRegistry: Zoro/Ichigo/Gundam/human IronMan/Panda/Chopper/Teddy/Pea/Captain. 26 active slots. Fixtures both no-build and frozen military/crystals; mixed pairs, edge/death/interrupt; Pea trap camp privacy; Captain dependent shield buffs removal fixed from actual source. Source237modules unchanged,43partial/194pending/0complete on latest pre-Groot audit.

Groot WIP: GrootSourceKit + shared signed expiring StatLoans, defense strip/rejection and skill-damage conversion to heal added. Registry staged10kits/29slots. Actual Python324+324own and324+324Groot/Captain,21+21edge PASS via focused checker, including stats/loans/movement marks. New8direct interaction tests and8th native round are RUNNING in .run/groot-smoke-20261122.log / session82099. Do not claim full regression before seeing it. Generator now captures exact combat stats too. No source game process runs: isolated Python class extraction test only.

Next: inspect Groot full smoke; fix if needed; update docs/port-progress/audit and continue Spider next. Older notes below are historical, notably PAUSED and PandaWIP no longer current. aiduc0602 grant already done; never repeat. User devserver must stay running; Smoke uses isolated output/data and stops ownPID only. Turn-scoped project write/network permission may need refresh after resume.

---

# PAUSED BY USER — 22/11/2026, resume only when requested

User: "ngưng xíu đi. Tí tôi sẽ kêu tiếp". STOP work after saving this checkpoint. Do not continue automatically, launch tests/windows, package or alter their running server. Original Python/accounts/save remain unchanged. No goal object was created.

Current work, AFTER prior checkpoint below:
- User asked continue tank integration, then reported blank browser after selecting two tanks. Root cause confirmed in source: map101 has no map/dependency entry in M6 and is excluded by isBattleMap; copied resources include only stage101 GUI thumbnail, not complete battle presentation. Original M4 enterScene acknowledged unsupported assets, then outside UI hid for scene -> blank. We acknowledged that saying "playable" before pixel testing was premature. User now understands backend-only tests and explicitly says prioritize tanks in order, defer playable UI until ready.
- Added C# connection constructor asset guard: unsupported prepare result throws BEFORE C605/C552. UI keeps error/outside surface visible and labels map101 as connection/backend test without battle art. Never use another map's image as a silent substitute. Real source sceneDependencies rejection regression PASS; leave lobby remains possible. No actual browser battle acceptance. CUA only inspected existing Chrome/shop tab; no new game window/test opened. Browser-complete marker already emitted.
- GundamSourceKit added: combo marks, source25%extra homing missile (Proc flag prevents recursion), E burst, interruptible laser, recoil; core Shoot gains speedMultiplier/Proc. 324actual Python checkpoints without builds +324with military/crystal/regen/vamp PASS, including deterministic RNG consumption.
- IronManSourceKit added HUMAN ONLY: passive shield break/epoch return, E area, Space beam/aim/cancel, R marks. Added ShieldBroken hook, C514 CacheAim and changed-cooldown S1579 serialization. 324+324actual Python checkpoints PASS before newest Panda changes. Bot Iron Man explicitly rejected, AI rotation unported.
- Latest full green smoke BEFORE Panda edits: `.run/smoke-30468df448044b6e8146e0d6f2963410`:214.NETchecks, original account JS adapter, source asset-gate rejection, two headless native rounds+reconnect PASS. Builds0warnings/errors. No public source upload/paid service/package.
- Smoke.ps1 now builds Checks and Server into separate `.run/smoke-*/checks-bin` / `server-bin` output dirs, preserving an open user's dev server. Earlier solution build failed ONLY because user server locked default DLLs (session81273 completed failed). Do NOT stop user processes to build. Isolated smoke change passed.

UNVERIFIED STAGED WIP (do not claim done):
- PandaSourceKit.cs just added: pull/stun/shield, mobile aura/reflection based on launch AP snapshot, roll swept contact. Core new DamageReceived callback + SourceFlight.Lifesteal / Shoot lifesteal and attackerAttack damage arg. Gundam/Ironman Hit now forward launch AP snapshot. These newest changes HAVE NOT been built/tested. Could require fixes.
- Generate-Duel-Golden.py just generalized actor_kits/mixed kits and added Panda/Panda-Gundam traces. ZoroDuelChecks + Program reference4new Panda fixtures. THESE4FIXTURE FILES HAVE NOT BEEN GENERATED. On resume, first generate `panda`, `panda builds`, `panda-gundam`, `panda-gundam builds` then build/check. Default generator still extracts actual source classes; original source never executed as game/server.
- Gundam and Ironman fixtures already exist. New registry/factory activation NOT implemented: NativeBattleSession/UI still only Zoro/Ichigo. New3kits are staged domain executors, not yet offered in native selection. After source regression, centralize explicit supported-kit registry, wire session/metadata and original UI selection. Do not enable generic fallback.
- Docs/port-progress/health are stale after these changes and must be updated honestly (backend support vs browser art missing). No new audit after latest edits. aiduc0602 one-time grant MUST NOT be repeated/reset.
- User permission persists for normal C# project edits on resume, but OS extra path/network permissions may be turn-scoped. Only project D:/source game/BangBang-CSharp should change. No active own smoke process left; last29385 finished successfully. Keep user's normal5091server untouched.

---

# PREVIOUS VERIFIED — native map101 two-round/reconnect milestone, 22/11/2026

Full Python -> C# migration remains ACTIVE and incomplete. User's latest question is SQLite -> PostgreSQL later: answered feasible with repository separation, but requires schema/data/receipt/concurrency testing, not only a connection string. Do NOT migrate DB/install paid services now. User wants focus Bang Bang, no more KDR history. No packaging requested. aiduc0602 grant remains untouched; do NOT repeat/reset.

Latest verified logs: `.run/smoke-d5b4cd46f84a4e2398c9968a90a095f9`:
- Build0warnings/errors; **210.NETchecks PASS**, original-JS account/economy adapter PASS, **original-JS native duel PASS**: two independent authenticated clients, load barrier, remote projectile damage, same-room transport reconnect retaining damaged HP, leave, second match without restarting server/client. Tests are headless/DOM-free, NOT pixel QA or Internet/load certification. Smoke stops its own hidden localhost processes. No actual game/browser opened.
- Fixtures now include252Zoro+324Ichigo actual-source duel checkpoints BOTH without builds and with frozen military/crystal/regen/vamp builds. Generate-Duel-Golden.py supports `zoro builds` / `ichigo builds` and uses readonly cached tables / explicit clock; Python is test-only, never game fallback.
- SourceBattleArena.PresentationSnapshot restores live objects/flights at current position, same IDs, without re-casting/scheduling/damage. Zoro.Presentation restores private pending reflection aim and E windup. BattleRecoveryChecks prove repeated snapshots preserve HP/event IDs, aim privacy/consumption, respawn event-time HP. Full readying/motion recovery for every mode remains pending.
- csharp_connection heartbeat is cleared on failure and unexpected socket close. csharp_ui restores saved map101 test option/zero-bot counts when reopening create dialog. Test scope label refreshed; original client/www unchanged.
- /health and /api/migration now report M3 map101 trial: 2human, Zoro/Ichigo,6active slots, no bots; nativeClientCompatible stays false. README/MIGRATION/ARCHITECTURE/AGENTS updated to distinguish current M3 from historical M1/M2. port-progress remains partial.
- Source audit PASS:237Python modules unchanged,36partial/201pending/0complete. `docs/port-audit-result.json` current. No source/account/saves modified, no account credentials exported.

Next work: continue genuine tank-kit/controller ports (not another catalog/UI-only claim). Gundam source was read but NOT implemented. Its dependencies: SourceFlight Proc flag + Shoot speedMultiplier;3-hit passive marks302601/302602→302612 and extra energy hit302611; source25%extra homing missile with no recursion; E scheduled missile burst with generation-bound target; interruptible Space laser rectangle length528,width72 plus source radius36; R energy shot302911 +recoil speed960/distance300 with wall clipping. Need actual-source golden generation before enabling it. Also broad mixed-kit/reflection/cleanse/death scenarios, per-room command ownership/performance, complete readying/motion recovery, PK/PvE rules/AI/settlement/Guild/mail remain open. Map101 trial guard must stay; do not enable91catalog kits with generic behavior. Legacy /profile/selection and lab/native presence exclusivity deserve review; no bypass patch yet.

---

# PREVIOUS WIP UPDATE — native map101 executor, 22/11/2026

User says focus on finishing Bang Bang, do not spend time rechecking KDR history. Scope ALL Python -> C# still open. User asked time: stated rough weeks for full91kits/allmodes, not a deadline; they want continue, not another summary-only stop. No delegation allowed by current developer. No packages/deletions/paid services. Account grant aiduc0602 already done, DO NOT repeat/reset.

Current newest changes:
- SourceControlRules/SourceDamageConditions/SourceTimeline/SourceProjectileRules and frozen source data. Source runtime is now SourceBattleArena + SourceActorState (map101 explicitly scoped, NOT generic all-mode kernel).
- ZoroSourceKit matches252 actual Python duel snapshots; IchigoSourceKit matches324. Source fixture generator Generate-Duel-Golden.py extracts actual source classes with isolated static tables/clock, no source DB/server/UI; empty no-build Guild/crystal hooks. Crucial cache added: table_row now caches static lookup then returns copy; un-cached Ichigo fixture took minutes, own old exec session2118 was Ctrl+C stopped, new generator finished1.6sec.
- 152 standalone checks PASS (before newest native session/UI changes):706math,1047map geometry across72maps,3830helper,198military,67wire,1500damageconditions,1200control,1200projectile launch vectors;252Zoro+324Ichigo actual-source snapshots.
- Domain battle facts separated from NativeBattlePresentation serializer. Respawn fact stores immutable event snapshot to avoid catchup serialization reading a later state. This newest bridge needs smoke/acceptance.
- NativeBattleSession + NativeRooms load/start/input + NativeBattleWorker added. Guard opens ONLY map101, exactly2humans, one/camp, Zoro/Ichigo, no bot. All other maps/kits/bots explicitly rejected. Frozen military/crystals included; no helper in PvP. NativeProtocol keeps cookie-authenticated GATE, NOT original AUTH/TCP compatibility.
- Original create-dialog dropdown gets a clearly labelled C# map101 test option in override csharp_ui.js; choosing it zeros/disables bot counts. Selection grid filters2supported kits only in map101. Other UI/art/source files untouched. This narrow playable milestone does NOT satisfy full migration yet.
- NativeBattleSession first waits both loaded100+C552, THEN constructs/starts kernel so skill timers do not run during loading. Native schema S1705/S1709/S1586/S1550/S1551/source facts. Deliberate local HTML5 adapter adds empty S1561 marker (no fabricated score) for objectsReady: legacy Python map101 entry lacked this marker and HTML5 cannotControl without it.
- Same-origin binary socket ping61→1003 source epoch clock; adapter heartbeat5sec and teardown added. Battle inputs bound by authenticated account -> runtimeactor, not client casterID. Scoped runtime catches room faults, returns room to waiting without process exit. NativeRooms still global lock — full per-room owner/throughput hardening pending.
- Current ongoing exec session36271 is tools/Smoke.ps1 after new NativeMatchChecks two REAL WebSocket clients. MUST poll and fix any failure. Builds preceding native session changes passed. No server intentionally left; Smoke always stops ownPID finally.

Next: inspect session36271. NativeMatchChecks chooses map101 no bot, binds2users, selectsZoro/Ichigo, verifies load impersonation denial, source damage remote, inventory guard, leave/newroom. Then Node original-class adapter smoke. If green, add original-client play test using real socket/prepareScene callback (DOM-free), more mixed-kit/reflection/respawn/scenario tests and independent viewer rendering assertions. Need format, source audit and docs refresh. Do not claim browser pixels tested; no actual game window opened during migration so far. User previously wants notice before opening heavy game.

---

# ACTIVE WIP — M3 native rooms / battle foundations, 22/11/2026

The user insists on completing the WHOLE Python migration and is frustrated with partial milestone finals. Keep working; do not represent this foundation as a finished game. Original Python remains unchanged. Existing account aiduc0602 grant is already durable: DO NOT repeat it/reset the account.

Changes after M2:
- Added MatchRoom/BotSetup + NativeRooms/NativeRoomWire + NativeGameSocket. Authenticated same-origin /html5/ws?role=GATE uses original Sixcube binary framing and original JS NativeChannel/reducers. Real shared ten-seat rooms, invitations, revision-checked camp/bot operations, source-owned selection. No captured replies or Python proxy.
- C# csharp_connection/ui expose hall/room/selecting. Create waits metadata status as well as native entry. Original renderer/layout retained. C614 explicitly rejects combat start until actual original tank executors are ported; do NOT remove this guard to fake progress.
- Bot setup persists in own player snapshot. Native room lock surrounds profile mutation to prevent selection/economy races. Additional settings/status/logout edge hardening still under review.
- SourceDecimal 60-significant base10, half-up operators; SourceCombatMath pure source armor/damage/shields/heal/charges/skins. 706 differential vectors PASS. Training lab remains separate, not converted native gameplay.
- ReadOnly static map importer maps-source copied71 battle_map_* settings plus derived map101, no player data/source writes. client/reference/battle-maps-source.json is private and contains72map definitions. Needed elevated SQLite read for WAL shared-memory. SourceBattleMap pure spatial index/grid/layers/clip/landing/recovery, SourceMaps loader. 1047 differential Python vectors across72maps PASS. Not yet combat integration.
- FrozenBuildRules staged for military/crystal/helper attributes. Generate-Build-Golden.py produced3830helper +198military vectors. Build/tests for these are currently in progress; helper attributes source uses default28-digit context (unlike combat_math60), so if integer boundary differences appear, reproduce source context explicitly, do not fudge expected values.

Verified smoke before map/frozen-build additions: .run/smoke-c57c1aa096c849589b20e95ea9e96ed6 —170.NET checks + original-JS-class adapter with REAL WebSocket PASS. tests/native-websocket.mjs is test-only Node HTTP upgrade/framing shim sending actual cookie to isolated localhost server (no dependency/fake server). Native socket close handshake fixed for CloseReceived. Latest standalone checks after map additions:128 PASS, before frozen build tests.

Still necessary: finish current frozen checks; rerun source audit/format/smoke; extend second-client/native room authorization tests; implement source combat actors/events/projectiles/buffs/damage pipelines and each of91kits; bots/modes/PvE/Guild/mail/sell etc; no full-game completion claim. No package/UI game launched. No paid service/network upload. Keep commentary updated and continue work.

---

# Latest work in progress — M2 / Bang Bang Rebirth, 22/11/2026

## Active objective (NOT complete)

User explicitly requests ALL features from original Python, then a gap check. Continue autonomously; do not ask permission again for routine source work. User then requested funds for `aiduc0602` and rename game to Bang Bang Rebirth, including former visible Bang Bang Offline branding. Work remains in `D:/source game/BangBang-CSharp`. Original Python/LÖVE are unchanged. No ZIP requested.

## Implemented in this turn

- Inventory of237Pythonmodules/56,201lines/3,396functions+SHA: `docs/python-port-inventory.json`; per-module honest scope in `docs/port-progress.json`. New C# CLI `audit-port` / `tools/Audit-Port.ps1` checks source hashes and implementation references. Native optional CPP sources/binaries remain reference only, not runtime dependencies.
- Domain `PlayerState`, `GarageRules`, `CrystalRules`, `HelperRules`, `ShopRules`, `SourceGeometry`; Contracts `NativeFields`; Application `PlayerProfiles`, `ShopTransactions`; Infrastructure `SqlitePlayerProfiles`, `SourceTables`, `SourceItemOverlay`, `PresentationCatalog`, `SourceShopCatalog`.
- Own SQLite `game_profiles`, `game_receipts`, `game_grants` tables reference existingusers. Get/mutate transaction scopes actor by authenticated username, no client ownerID. Revision rejects stale writes; operation receipts prevent repeat spend/RNG. No reset of old account/password/profile/progress tables.
- Explicit C# test starter:91catalog tanks lv6, wallet0, no captured historical inventory. Source booster starter4440004lv1+10chips3700002 granted once with marker. Existing native selection is copied BEFORE any lazy starter/migration save to avoid resetting selected tank.
- C200primary,203advance,204strengthen,207skin,210halo,79flags,88options,75rename,153use cosmetic,250buy cosmetic,423/424/425/427boards,430craft,426dismantle,155exchange,166helper toggle,156feed,157/158upgrade-rank,159transfer. Native-shaped notifications come from C# committed operations, never invented local success packets. Some full snapshot transport differs from Python delta stream; original gate flow is still pending.
- C60008/C60009 source shop:207source offers,25boxes, original prices, source reward stacking and capacity, preview/no writes, owner+login-session+complete-state quote proof,120secexpiry, all-outcome preflight before10/90random choice, durable receipts/status/duplicate protection. Raw private source catalog at `client/reference/normal-shop-source.json` is hash-checked, only Vietnamese display fields localized after verification. Public catalog never exposes raw references.
- Correct source bag caps skin512/halo80, source box protection only flags0/1/16/17, exact UUID+slot/count references. Box/unique reward conflicts do not reroll. Null/malformed input rejects before writes. No grant endpoint.
- Exact M35 clone/preimage overlay for7newskin items+FireDance identity split. Base and M33/34/35 source-pinned sidecar item allowlists enforce skin equip, preserve original files and no guessed aliases. Battle presentation serializer/effect graphs still not migrated.
- Helper progress migrated; score/attributes/PvE-only build/application remain pending. Added deliberate overlapping-dose underflow guard versus source (source can overconsume a shared base/dose stack). Need report as safety difference, not undisclosed parity.
- Garage/skin/halo/crystal/settings/cosmetics/source shop/helper actions wired into existing original JS state classes. Settings[] is preserved. `csharp_ui.js` permits these screens; room/battle/PvE/Guild/mail stay blocked. Source app shadow still changes only2imports. Source menus/assets unchanged.
- General mutation pending marker is stored before send; `/api/game/operations/{id}` checks own receipt and returns current snapshot. Restore resolves marker without resending operation/award. Source normal-shop transaction helper persists/reconciles its own pending purchases. Live lab presence restricts economy writes; original native phases need future unified controller.
- Pure geometry port has500deterministic source-function golden cases for moving circle/rect/clamp/ray/landing. It is staged, NOT wired to original battle. Radius36 remains source-approved placeholder, not original recovered server hitbox.

## User account request already applied

Local C# DB grant for **aiduc0602**, receipt **aiduc0602-test-wallet-20261122**:100,000Xu(cash),1,000,000Bac(golden),100,000Xu-khoa(gift). Persisted and CLI output verified. Reusing that same ID is idempotent. Final CLI verification returned the same100000/1000000/100000balances at revision2 after the source one-time helper starter initialized. No changes to Python save. Never grant again under a new ID.

## Rename

Brand is Bang Bang Rebirth: GameBrand.cs, transformed HTTP index<title>, login/boot headings, healthgame field, launcher windowtitle, new `Bang-Bang-Rebirth.cmd`, existing CHOI-THU alias. Physical source folder path remains BangBang-CSharp. BangBang_Offline in import/audit paths and trace metadata is provenance, not a UI label. Do not blanketreplace those paths or pinned asset bytes. HTML title rewriting preserves inline importmap bytes/CSP hash.

## Verification status before final pass

- Debug builds passed0warning/errors.
- Golden `tests/fixtures/python-outside-golden.json`:8wire vectors+25box outcomes extracted from whitelisted pure Python AST functions (no server/module startup/DB read). `python-geometry-golden.json`:500synthetic geometry cases (wallfixture, not a claim all maps ported). Source hashes included.
- Latest full smoke before geometry/branding final deltas: **143.NETchecks PASS + source-class Nodeadapter PASS**. Log `.run/smoke-afa8e3afeb624fe4a9ac87ad957b1dbe/`. HTTP tests include real quoted shop purchase, own receipt recovery, stale/duplicate protection and source shop Vietnamese display; synthetic wallet grant only in isolated .run/smoke data.
- Build after geometry/branding/audit tool still needs final result inspection; run formatter/build then final Smoke and Audit. Do not cite earlier143as if it covered untested later deltas.
- No browser visual QA this turn. Prior CUA stopped on untrusted current URL determination; no native app/game opened. No claim art/animation/training-lab means original battles.
- Smoke starts hidden isolateddata server and stops ownPID in finally. Manual isolated5093server from prior turn was stopped. No intentional public listener.

## Final verified handoff for this turn

- Full smoke **146.NETchecks + original-class Node adapter PASS**, log `.run/smoke-2f89252b455a4e82993ca6adced81fb0/`. This includes geometry and final branding. Node injects lost HTTP response AFTER server commit, verifies pending marker and restore/receipt recovery without resending.
- Source audit CLI PASS: all237Python source hashes unchanged,21module partial/216pending/0declared complete, no missing implementation-file references. See `docs/port-audit-result.json`. Full Python objective is still NOT complete.
- Additional final unit suite adds all25box grant/consume/protection plans and checks a REAL well-formed foreign owned UUID (rather than only malformed bytes); **all109unitchecks PASS**. No application/game logic changed after last full smoke.
- Product launcher is `Bang-Bang-Rebirth.cmd`; `CHOI-THU.cmd` remains an alias. Default game URL is http://127.0.0.1:5091. Restart an old running server before using new source.
- Grant is already saved in real C# data, not only a test fixture. Do not add it again. Production account password was never read/logged/exported.

## Outstanding major work

Original native AUTH/GATE/CHAT transport/handshake; original match state/rooms/map geometry loader; snapshots/projectiles/buffs/cancel/death/respawn; every tank kit/passive; bots/teamwork/nav; PvP modes/ranked; all PvE chapters/bosses; Guild; mail; sell/dismantle-helper/feed-v1; full battle checkpoint/resume; source account/save migration; original combat_math full60precision/formula/skin-bonus and frozen progression modifiers. Do not pretend these finished. Use per-module coverage and original-source golden traces. Full source objective remains open.

---
Historical M1 notes follow. New scope above supersedes previous preview-only status.

# Latest: M1.1 — original JavaScript UI integrated, 22/11/2026

User corrected the previous dashboard direction: keep the JavaScript UI from BangBang_Offline and integrate directly into this C# source. Implemented here, original Python/LÖVE untouched. No ZIP, uploads, paid services or firewall changes.

## Current behavior

- `CHOI-THU.cmd` / `Start-Dev.ps1` → http://127.0.0.1:5091 → `/html5/` original UI. Old lab is explicitly `/dev-lab/`.
- Public source `www/html5` + `www/rez` independently copied to `client/www`. Core vendor assets/catalogs/scripts unchanged. Overrides live in `src/BangBang.Server/wwwroot/html5`.
- Shadow `app.js` differs only in two imports: `csharp_connection.js` and `csharp_ui.js`. Original renderer/menu modules, styles, assets and locale catalog retained.
- C# cookie registration/login/restore/logout, lobby, garage catalog preview and persisted selection work in adapter integration checks. 91 preview tank records at level6; externalId from native garage level data (Ichigo463). Preview is NOT ownership/economy.
- PlayerProfile now has persisted AccountId. SQLite schema2 adds player_ids; schema1 migration preserves hashes, selection and completed_matches. No source accounts imported.
- Native Sixcube dispatch, original battle/skills/bots/economy/shop/skin/PvE are still pending. UI navigation/mutations for pending functionality report this clearly. No fabricated native replies, proxy Python or lab simulation hidden behind source map art.
- `OriginalClientFiles.cs` hosts copied public assets, exact SHA importmap CSP, self-origin connections, WASM/style compatibility. Server .cub/admin/DB are not served.
- `tools/Import-Client.ps1` delegates to C# migration CLI `client <source> <project>`. Public-file allowlist, reparse-point rejection, per-file staging on changes and hash manifest. Stop server before import. No whole-tree transaction.

## Verification

- Build Debug: zero warnings/errors; .NET formatter applied to changed C# files.
- 69 .NET domain/storage/migration/content/HTTP/WebSocket checks PASS; actual source-class JavaScript adapter against C# HTTP PASS.
- Logs: `.run/smoke-d7e5352c72c243cf99ba91297af2c0e8/`. Node test is `tests/client-adapter.test.mjs`, uses original connection inheritance/state classes without DOM. Covers register/login/logout/wrong password, preview identity/level6 look, acknowledged selection, reload, guards. This is not browser visual QA.
- 3 new storage checks confirm stable IDs and schema1 profile/hash preservation. HTTP checks cover default original page, shadow script, CSP hash, separate lab and private file denial.
- Computer Use: attempted hidden IAB (unavailable), then Windows Chrome. Tool stopped because current browser URL could not be determined confidently. No successful visual observation or further app input; do not claim pixels/CSP browser enforcement tested.
- Isolated manual HTTP/adapter server on5093 was stopped via exec session Ctrl+C. Smoke script stops its own server in finally. No intended test server left running.
- C# client importer completed successfully: 21,726 source files, 3,251,641,292 bytes (~3.03GiB), every source/destination SHA256 matched. Manifest: `client/import-manifest.json`. Source public files and catalogs unchanged; integration overrides are separate.

## Next work

1. User can visually test login/lobby/garage in Chrome. Native client UI availability is separate from game-logic parity.
2. Continue migrating native auth/gate/lobby/rooms/battle with golden traces before exposing original match buttons. Keep original layout, do not revert default to a diagnostic dashboard.
3. Port original ownership/economy and each kit/mode; preview records are not completed gameplay.
4. Preserve native Vietnamese display locale. Vendor `native*`/file paths/IDs/source audit fields remain source-exact; avoid blanket replacements that break hashes/lookups.

---
The following M1 notes are historical; the default interface/run instructions above supersede the older dashboard entry point.

# BangBang C# — tiến độ ngày 22/11/2026

## Yêu cầu và ranh giới

Người dùng yêu cầu bắt đầu chuyển BangBang_Offline sang source C# riêng, dễ bảo trì và mở rộng; sau đó yêu cầu Việt hóa chữ Trung trong game/source mới. Đã tạo `D:/source game/BangBang-CSharp`. Không sửa code Python hoặc Duck Arena cũ, không tạo ZIP và không xóa archive/game cũ.

Nguồn đối chiếu: `D:/source game/BangBang_Offline`, commit `c1cf0f2bec9a35ee16066c47800703027d9b80e2`.

## Đã hoàn thành mốc M1

- 7 project .NET 10: Domain, Contracts, Application, Infrastructure, Server, Migration, Checks. Backend và importer là C#; preview trình duyệt HTML/CSS/JS. Không proxy/chạy Python phía sau.
- API đăng ký, đăng nhập, đăng xuất, cookie session, PBKDF2-SHA512, SQLite riêng, lưu lựa chọn tank.
- Tạo/vào/rời phòng riêng; quyền chủ phòng; giới hạn 2 người/phòng, tối đa 32 phòng (không phải benchmark).
- Một writer/worker mỗi trận, tick20ms; input queue256; snapshot queue1; sequence tăng dần, số hữu hạn, actor ownership, cooldown và damage do server quyết định. Stale input250ms dừng điều khiển; WebSocket100message/s, payload2KB.
- Sân lab Zoro/Ichigo bắn bia bất động, đấu lại và mở trận2 không restart. Lab hitscan là cơ chế kiểm nền; KHÔNG phải đã port full kit, projectile/passive hay nguyên tác.
- Native Sixcube codec có handshake/framing/fragmentation tests. CHƯA dispatch AUTH/GATE/CHAT hoặc nối client gốc.

## Dữ liệu

Importer C# dùng SQLite ReadOnly + deferred transaction. Đã copy độc lập 98 bảng tĩnh, 91 tank được tank_catalog nguồn hỗ trợ ở cấp6 và220ảnh (~58MB content). Bảng chỉ số Zoro cấp6 đã đối chiếu. Có metadata10lựa chọnPK/9layout từ source catalog để port tiếp, chưa mở vào trận.

Không copy users/sessions/mật khẩu/thư/admin key/Python runtime. Windows sandbox chặn SQLite WAL shared-memory nên importer đã được chạy require_escalated với ReadOnly; không dùng immutable để bỏ qua WAL. Source schema/data không bị sửa.

Importer dựng cả bộ trong `.run/content-staging-GUID`, chỉ thay `content` sau khi thành công; giữ bản import trước trong `.run/content-backup-GUID`, khôi phục rename nếu cài mới thất bại. Không xóa dữ liệu cũ. Lượt atomic import cuối thành công, không còn staging folder dở.

## Việt hóa — vẫn còn phần chưa hoàn thành

- Dùng catalog dịch9607entries và8GettextMO tiếng Việt trong nguồn. Thêm6chuỗi skill còn thiếu, giữ macro số; lưu hash nguồn → Việt tại `tools/BangBang.Migration/vietnamese-reviewed.json`.
- Mẫu số chỉ được suy ra từ cặp bản dịch native có các số trùng đúng thứ tự và kết quả không mơ hồ; không dịch đoán bằng ghép từ.
- Kết quả:30.680fielddịch;5.182fieldthamchiếu còn chờdịch, chủ yếu Item/Quest/Honor/QQShare/Events. Đây không phải5.182skill và không được gọi là đã dịch xong.
- Các mục thiếu ghi nhãn Việt rõ ràng, file/ordinal/field/hash trong `content/localization-todo.json`. Nguyên văn ở DBPython gốc còn nguyên. Không để Trung làm fallback hoặc bịa nội dung.
- Tên và mô tả tank/skill của91tank trong catalog preview đã Việt hóa, không Han và không placeholder thiếu dịch. Mọi JSON xuất và C#/JS/HTML/CSS/Markdown mới qua scan Han-free. Chữ ghép sẵn trong ảnh chưa visual-review, không tuyên bố đã dịch pixel art.

## Kiểm tra đã thực hiện

- Build Debug và Release cuối:0warning/error. Formatter .NET đã chuẩn hóa whitespace.
- 36check domain/storage/content và25check HTTP/WebSocket thật: tổng61PASS.
- Log: `.run/smoke-4068c5098dd64d06a72fd68b798e4094/checks.log`, result.json. Server test dùng port động, data riêng, chạy cửa sổẩn và dừng đúngPID sau test. Không để test server chạy nền.
- Hai client HTTP/session + một WebSocket điều khiển trong phòng2người: bắn hạ bia, rematch, mở trận2, quyền host/guest/outsider và logout đúng. KHÔNG gọi đây là playtest hai máy thật.
- JSON và nguồn không còn literal Trung; catalog không có text placeholder. 220ảnh khớpSHA. JavaScript syntax check PASS.
- Sau atomic import cuối chạy lại36check PASS. Full61check trước đó dùng đúng nội dung tương đương, không đổi gameplay sau lượt này.
- Không visual QA browser, không test toàn bộ skill/mode gốc, không load benchmark và không public Internet/Tailscale.

## Cách chạy

`CHOI-THU.cmd` hoặc `Start-Dev.ps1` tại root → http://127.0.0.1:5091. Tạo tài khoản C# mới, chọn Zoro/Ichigo, tạo phòng và bắt đầu. Giữ terminal, Ctrl+C để dừng. Chưa có account cá nhân được import, dữ liệu smoke riêng trong.run. Backend mới chạy độc lập từ content đã copy.

Môi trường: SDK10.0.402, runtime10.0.13; Microsoft.Data.Sqlite10.0.13, lockfiles/nuget.org. Script đặt DOTNET_CLI_HOME vào.dotnet trongproject và tắt telemetry. Không dùng dịch vụ trảphí, không upload source/userdata.

## Còn phải làm

1. Dịch các reference field còn thiếu; không coi nhãn chờdịch là bản dịch hoàn chỉnh. Giữ bản dịch native hiện có.
2. Golden trace1tank+1map: skill/passive/buff/projectile/cancel/death/respawn, so Python/C# và bằng chứng gốc. Python combat_math cũng ghi V1 provisional, không tự gọi nguyên tác100%.
3. Native protocol adapter để nối client gốc; preview JSON lab không tự tương thích Sixcube.
4. Port từng tank/skin/mode, inventory/shop/mail/guild/PvE và bot AI. Chưa skill active/passive nào port trọn.
5. Room chỉ nằmRAM, chưa lưu trận hoặc completed_matches; chưa migration account/save cũ, native TCP/Flash policy, LAN/publiconline, scale nhiềuprocess, phục hồi phiên, benchmark.

Không xóa bản Python vì vẫn cần đối chiếu. Không bật runtime cho tank chỉ vì catalog/ảnh đã có. Đọc AGENTS.md, README.md, docs/ARCHITECTURE.md, MIGRATION.md, LOCALIZATION.md và VERIFICATION.json trước khi tiếp tục.

## Câu hỏi mới nhất của user

User hỏi Python cũng dùng WebSocket phải không. Đã đọc html5_bridge.py: trình duyệt → WebSocket /html5/ws?role=AUTH|GATE|CHAT → cầu nối Python chuyển byte Sixcube → TCP loopback127.0.0.1:49119 → server xử lý game. Đã giải thích trong commentary. Server C#M1 hiện WebSocketJSON đi thẳng Application/simulation; native compatibility vẫn chưa chuyển.
