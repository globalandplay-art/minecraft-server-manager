## Worlds & Backups V2 — switch restic repositories without restarting Manager

Backup settings can disconnect an idle repository, clear its session password,
and connect another repository. The route rejects stale repository bindings
and keeps the existing local request protection. API 48/48, Web 7/7, scoped
lint and typecheck passed. Independent GPT-6.1 Sol High found no issues at
the disconnect boundary. Chrome/Fastify and real restic passed one isolated
test that connected A, switched to B, rejected stale and untrusted requests,
and reopened A with its original configuration bytes. An earlier browser
attempt asserted before initialization returned. The test now checks the HTTP
response before asserting the connected view. Local evidence:
`test-results/worlds-v2-browser-cleanup-71461a62-8004-4f03-8e14-8af07b21270a.json`.

## Worlds & Backups V2 — measure the installed-world change on the isolated 515 MiB fixture

The same-volume Fastify diagnostic completed backup, guarded replacement and
explicit verification in 64.755 s. Instrumented events fell from 260 to 250
against the previous 66.611 s run. Manager exited 0. Run-to-run variation
limits the timing comparison. This is an HTTP diagnostic. The original
30 s browser gate remains failed. Local report:
`test-results/backup-515-api-timing-2026-12-02/run-8ANhbW/result.json`.

## Worlds & Backups V2 — reuse the first installed-world protection check

The opening installed-world proof now checks the source first and reuses the
initial approval and protection checks. The final installed-world checks and
the later recheck still run at their existing boundaries.

Protection tests passed 63/63. The replacement service run on C: recorded
145 failures and two skips. Five selected integration cases still hit
`RESTORE_STORAGE_LOW` at ZIP admission when retried on C:, then passed 5/5
on the isolated D: fixture with the same assertions. API typecheck, scoped
ESLint and diff passed. Independent GPT-6.1 Sol High found P1/P2/P3 = 0/0/0
for this change. The 515 MiB browser deadline was not rerun.

## Worlds & Backups V2 — read restic connection status after response loss

Backup settings can now re-read the Manager's repository connection
without resending a password or initialization request. The browser
clears the submitted password as before. Chrome/Fastify with real restic
deliberately withheld a successful initialization response, recovered
the connection with the new read action, then completed snapshot creation,
export, restore staging and schedule setup. Web 5/5, typecheck, scoped
ESLint and diff passed. Browser data was isolated and synthetic.
Report: `test-results/worlds-v2-browser-cleanup-7f0f6683-ebf5-4beb-abfe-cf964bd81a8a.json`.

The DPAPI integration failure was cross-checked against the retained
per-call observations: four sequential PowerShell operations each took
about 2.6 s. The helper remains outside production with its original
5 s test failure and unresolved trust review. It was not rerun for this
UI change.

## Worlds & Backups V2 — integration regression after recovery discovery and schedule updates

Web full suite passed 412/412 and Contracts passed 35/35. Full lint,
typecheck, production build and diff passed. The build emitted the
existing Vite large-chunk advisory. API Worlds & Backups integration
ran 31 files: 982 passed and one Windows DPAPI round-trip timed out at
the existing 5 s limit. The two composed Fastify app and redaction cases
passed separately. Exit 1 and the DPAPI failure are retained. The DPAPI
helper is still disconnected from the session-password production path.

Reports: `test-results/worlds-v2-integration-api-2026-12-03.json`,
`test-results/worlds-v2-integration-web-2026-12-03.json`, and
`test-results/worlds-v2-integration-app-2026-12-03.json`.
This was an affected-module API run. The old LC2 native experiments,
online backup and the 515 MiB browser gate were not rerun.

## Worlds & Backups V2 — rediscover committed recovery in a fresh Manager process

The real isolated Vanilla 26.3 and restic repeated-restore acceptance now
checks the public discovery route after an OS-process restart. With two
committed replacements, the fresh Manager refused startup, found the
latest committed operation through the read-only route, and still refused
startup until explicit verification. The discovery entry cleared after
verification. The child Manager exited normally and never launched Java.
Across the original acceptance process, all four Vanilla runs loaded or
saved as expected and stopped, with zero live Java children.

The first invocation stopped at the restic binary path check because the
shell reported a workspace alias. The rerun used the known canonical
artifact path with the existing ownership check intact. Node syntax,
scoped ESLint and diff passed.
Reports: `test-results/restic-world-vm1Pls/result.json` and
`test-results/restic-world-vm1Pls/restart-result.json`.

## Worlds & Backups V2 — rediscover a committed replacement before final verification

A fresh browser session can now find the latest eligible committed
replacement on a gated instance and run the existing explicit verification.
The page checks the receipt against that operation and confirms the new
active world and retired original via the catalog. The History panel also
links a completed but unverified task to this control. No replacement is
resubmitted when the browser receipt is missing.

API 5/5 and Web 41/41 passed. Typecheck, scoped ESLint and diff passed.
Chrome/Fastify at 360 px cleared browser storage after commit and then
verified from the recovered entry point. Independent GPT-6.1 Sol High
closed one P2 (stale verification during a new request) and one P3
(rolled-back discovery candidate), with no remaining findings.
Reports: `test-results/replacement-committed-discovery-final-2026-12-03.json`
and `test-results/worlds-v2-browser-cleanup-76e791f9-1bb3-4cb2-813f-a96c2a46a874.json`.
The 515 MiB timing gate was not rerun.

## Worlds & Backups V2 — open world recovery from task history

An interrupted replacement with a recovery-required error now offers a
direct link to the same instance's Import world recovery panel while that
instance is gated. The navigation leaves inspection and rollback under
their existing explicit controls.

Web workspace and replacement tests passed 40/40. Scoped typecheck, lint
and diff passed. Chrome/Fastify at 360 px opened recovery from task history
after session storage was cleared, inspected the retained world, and
read back rollback after the successful HTTP response was withheld.
The browser used synthetic worlds, with zero Java launches.
Reports: `test-results/world-recovery-history-2026-12-03.json` and
`test-results/worlds-v2-browser-cleanup-41564338-22b4-4580-b877-af7217f7e5d4.json`.

## Worlds & Backups V2 — verify first-replacement protection once when opening the final proof

For a first replacement without earlier import or generation evidence,
current-state verification now captures the guard and preserved world
after the opening live-world read. That capture fully verifies both
protected trees. Later receipt-boundary rechecks and the grouped-history
path retain their existing checks.

Replacement API targeted cases passed 22/22, including late changes,
revoked sessions, and reconstruction. API typecheck, scoped ESLint and
diff passed. Independent GPT-6.1 Sol High found P1/P2/P3 = 0/0/0.
Report: `test-results/replacement-first-guard-proof-2026-12-03.json`.

The same-volume 515 MiB HTTP diagnostic completed and confirmed the new
world. Instrumented events fell from 270 to 260, removing one read of
each of the five guard and five preserved region files. Explicit
verification fell from 19.364 s to 16.904 s in this run. Total time was
66.611 s versus 66.271 s because earlier phases varied. Manager exited 0.
The 30 s browser gate remains failed and was not rerun.
Report: `test-results/backup-515-api-timing-2026-12-02/run-EmhM8X/result.json`.

## Worlds & Backups V2 — full 515 MiB timing on the December 3 candidate

An isolated Fastify process on D: completed the full synthetic Legacy
backup, staging, replacement and explicit identity verification in
66.271 s. The world catalog was ready with the old world retired. Manager
exit was 0. This is a direct HTTP diagnostic with an observation window;
the unchanged strict 30 s browser gate remains failed.

| Phase | Wall time | Instrumented region-file reads |
| --- | ---: | ---: |
| Backup, staging, plan and admission | 10.441 s | 30 |
| Replacement admission to move phase | 9.060 s | 30 |
| Move phase through installed-file verification entry | 11.803 s | 51 |
| Installed-file verification and publication | 15.560 s | 64 |
| Explicit final verification | 19.364 s | 80 |

Publication and confirmation account for 34.924 s combined. Confirmation
opens each of the five large regions four times in each of the guard,
preserved world, retained upload and live world. This gives a concrete
target for revisiting the repeated proof passes across publication and
receipt settlement. The previous 84.576 s run used the C: fixture, so the
timing difference cannot be assigned solely to source changes. The new run
recorded 270 instrumented events versus 330 previously.
Report: `test-results/backup-515-api-timing-2026-12-02/run-5H54tS/result.json`.

## Worlds & Backups V2 — real scheduled backups and retention on Vanilla 26.3

The isolated `restic-world.mjs --scheduled` acceptance generated and
normally stopped a real Vanilla 26.3 world. A manual restic snapshot was
created, then the real Fastify Manager's wall-clock timer took two automatic
snapshots at 03:20 and 03:21 UTC using a one-minute interval. Retention set
to one removed only the older automatic snapshot. The newer automatic
snapshot and the manual one remained. World bytes and the verified source
inputs were unchanged. The test disabled its schedule, closed the Manager
and left zero live Java children.

This verifies the stopped-world timer and retention flow. Browser timing
for 515 MiB replacement and online backup remain outside this evidence.
Node syntax, scoped ESLint and diff passed.
Report: `D:/LT-Codex-Worlds-V2-Test-2026-11-27/restic-world-WDOCrp/result.json`.

## Worlds & Backups V2 — show the next scheduled backup time

Enabled daily and interval plans now show their next scheduled local date
and time with the saved time zone. The API derives it from the same saved
anchor and daily claim history the scheduler uses. Reading the preview
does not claim a slot, submit a backup, or change persisted settings.
The time is a schedule preview. The scheduler can still skip a slot when
the Manager or backup prerequisites are unavailable.

API schedule 38/38, Web schedule 14/14 and Contracts 35/35 passed.
Typecheck, scoped ESLint and diff passed. Chrome/Fastify with real restic
verified the next slot after saving a 30-minute schedule, using an isolated
synthetic world. Reports: `test-results/backup-next-slot-api-2026-12-03.json`
and `test-results/worlds-v2-browser-cleanup-270e5a63-062c-45fa-ba5e-063f3b23c539.json`.

## Worlds & Backups V2 — explain what blocks an enabled backup schedule

Backup settings now reports a disconnected or mismatched restic repository,
an unavailable target world, or a runtime that must stop. It also shows a
registered instance's pending recovery for enabled schedules. These hints
reflect the saved configuration. Editing the repository binding keeps its
warning visible until the new setting is saved.

Web integration tests passed 32/32, with four focused cases rerun after
correcting an exact-optional-property type error in the test helper.
Final Web typecheck, scoped ESLint and diff passed. Chrome/Fastify with
real restic passed explicit repository rebinding and verified that the
warning appeared, remained during editing, and cleared after saving.
Reports: `test-results/backup-saved-readiness-2026-12-03.json` and
`test-results/worlds-v2-browser-cleanup-6a6783f7-f269-46b0-a48e-75782d90d2a0.json`.

## Worlds & Backups V2 — show the saved schedule and retain unsaved settings on reload errors

Backup settings now summarizes the saved engine and cadence in all three
languages, separately from the draft form. The schedule and Legacy retention
forms discard their drafts only after a successful explicit reload. A failed
read keeps the entered schedule or limits available.

Web tests passed 32/32. The first run was 30/32 because the simulated
transient errors retried and succeeded instead of reproducing a failed
reload. The final fixtures used a rejected read that the existing client
does not retry. Scoped typecheck, ESLint and diff passed. Chrome/Fastify used
real restic and isolated synthetic worlds to create, export and stage a
snapshot and verified the saved 30-minute schedule summary. No Java ran.
Reports: `test-results/backup-saved-settings-2026-12-03.json`,
`test-results/backup-saved-settings-final-2026-12-03.json`,
and `test-results/worlds-v2-browser-cleanup-069962d3-f295-4fd7-8f2b-d4cc83ed22d4.json`.
The 515 MiB browser timing gate was not rerun.

## Worlds & Backups V2 — refresh remaining recovery after a lost rollback response

When a rediscovered rollback is confirmed by either the POST response or a
fresh matching operation receipt, the page refreshes the instance, world
catalog, and predecessor discovery. If a preceding replacement still needs
verification, its existing explicit action appears without reloading;
the page does not resend rollback or clear any server recovery gate.

Web replacement tests passed 21/21, including a lost response followed by
discovery of a pending predecessor. Scoped Web typecheck, ESLint and diff
passed. Chrome/Fastify passed the 360 px rollback with its successful HTTP
response deliberately withheld from the page, and the separate
predecessor-rediscovery case passed. Both used isolated synthetic worlds.
Reports: `test-results/worlds-v2-browser-cleanup-f76c5d5b-4dee-4ca8-b169-9a1796bac8c4.json`
and `test-results/worlds-v2-browser-cleanup-2e0ed4d8-0342-48ff-bf64-a1ea2a95ee95.json`.
The 515 MiB browser timing gate was not rerun.

## Worlds & Backups V2 — rediscover and resume a displaced-world rollback

After browser session data is lost, the import page finds a uniquely
interrupted replacement at the old-world-preserved checkpoint. The user
inspects the files through the existing endpoint and explicitly confirms the
existing protected rollback. An original-in-place result continues to offer
inspection only. The browser saves the instance-scoped rollback approval
before submitting, reads the known operation on reload, and resumes only
after a fresh matching interrupted receipt and user confirmation.

API 4/4 and Web 20/20 passed. Chrome/Fastify synthetic browser cases passed
at 360, 768 and 1440 px. The 360 px scenario cleared session storage before
inspection and completed rollback. The first Web run failed on the fixture
expecting a raw transport message instead of the localized error. The
corrected test asserts the displayed error and explicit remount/resume.
The initial independent GPT-6.1 Sol High review found one P2 for missing
resume after reload. The final independent review closed it with no remaining
P1/P2/P3 findings. Typecheck, scoped ESLint and diff passed.
Reports: `test-results/replacement-displaced-discovery-2026-12-03.json`,
`test-results/worlds-v2-browser-cleanup-898d3cae-8648-42b9-a493-ea2ab5c81207.json`.
No Java ran in this browser fixture. The 515 MiB timing gate remains open.

## Worlds & Backups V2 — reuse the guard copy's live-content check

Before guard publication the executor checks the original directory and
layout and verifies the full guard against the approved bytes. It omits the
additional live-world hash at this point. Full live-content verification
still runs before the original directory moves. A same-length external
change after copying can leave a published guard of the approved original,
and the move remains blocked.

Nine focused API tests, API typecheck, scoped ESLint and diff passed.
Independent GPT-6.1 Sol High found P1/P2/P3 = 0/0/0.
Report: `test-results/replacement-guard-publish-layout-2026-12-03.json`.

The unchanged 515 MiB Chrome test on D: again hit 30 s before the verify
button. HTTP staging, plan and admission took 3.328 s, 2.695 s and 2.654 s.
After transaction intent, guard verification took 3.579 s and the first
move intent was reached in 9.575 s. The previous candidate reached that
intent in 9.930 s, so the individual read removals have not materially
changed the observed first-move timing. The original directory remained
in place, recovery remained required and the Manager closed with zero Java
attempts. Future performance work should assess the complete sequence
through staging, both moves, publication and explicit verification before
another isolated read removal or timing rerun.
Trace: `test-results/worlds-v2-replacement-browser-321cf531-430b-484b-b4b3-6c6f3dd85a6b-artifacts`.
Shutdown: `D:/LT-Codex-Worlds-V2-Test-2026-11-27/worlds-v2-replacement-browser-nFwPDD/closed.json`.

## Worlds & Backups V2 — reuse the upload inventory when claiming a replacement

Replacement now claims the upload using the inventory already verified under
the upload lease. The claim still checks ownership, layout, revision and
version. The staging copy checks file contents against the approved inventory
before either move. Other upload claim callers continue using full validation.
Same-length mutations before claim and after guard publication both stopped
in private staging with the original world in place and recovery required.

15 focused API tests passed. API typecheck, scoped ESLint and diff passed.
Independent GPT-6.1 Sol High found P1/P2/P3 = 0/0/0.
Ordinary Chrome/Fastify Legacy restore passed in 5.7 s. Fresh isolated
Vanilla 26.3 passed Legacy staging, guarded replacement and restored-world
load/save/stop. All three Java runs exited, with zero live children.
Reports: `test-results/replacement-copy-inventory-2026-12-03.json`,
`test-results/worlds-v2-replacement-browser-mZZ6DT/closed.json`, and
`D:/LT-Codex-Worlds-V2-Test-2026-11-27/restic-world-6ubbWp/result.json`.
This change removes one complete upload read at claim time. The 515 MiB
timing gate remains open and was not rerun for this change.

## Worlds & Backups V2 — read the installed world once per publication check

The installed-file proof reads the target after checking the retained upload,
approval snapshots, protection and stopped runtime. It skips the earlier
full target read inside that same proof. The final byte, claim, control and
directory checks still run before and after catalog publication.

Replacement and protection API suites passed 209/209. API typecheck, scoped
ESLint and diff passed. Independent GPT-6.1 Sol High found P1/P2/P3 = 0/0/0.
Report: `test-results/replacement-installed-once-2026-12-03.json`.

The unchanged 515 MiB Chrome acceptance on D: exceeded 30 s waiting for
the verification button. At shutdown the journal was recovery-required at
`replacement-displace-intent`, 9.930 s after intent creation. Guard
verification was recorded at 6.480 s and staging at 9.900 s. The active
world was still in place. This run did not reach the changed publication
path. The Manager closed, with zero Java attempts.
Trace: `test-results/worlds-v2-replacement-browser-da062665-2a45-46e1-88ea-6c285539f510-artifacts`.
Shutdown: `D:/LT-Codex-Worlds-V2-Test-2026-11-27/worlds-v2-replacement-browser-lJxw6W/closed.json`.

## Worlds & Backups V2 — avoid rehashing live regions before catalog reservation

Replacement checks the world directory identity, file paths and sizes before
reserving the catalog. The guard copy checks exact bytes against the approved
inventory. Added files are still rejected before reservation. A same-length
change during snapshot preparation is rejected before a guard is published
or the world moves, with recovery evidence retained.

Final focused API tests 4/4, API typecheck, scoped ESLint and diff passed.
Independent GPT-6.1 Sol High found P1/P2/P3 = 0/0/0. The ordinary Legacy restore
passed in Chrome against Fastify in 5.7 s with synthetic data. Reports:
`test-results/replacement-pre-reservation-layout-2026-12-03.json` and
`test-results/worlds-v2-replacement-browser-9j226F/closed.json`.
This removes one full read of the existing world before reservation.
The 515 MiB timing gate remains open and was not rerun.

## Worlds & Backups V2 — find a pre-move interruption from a new browser session

The import page can find one interrupted replacement after browser session
storage is cleared. Discovery returns its operation ID. The existing explicit
inspection checks the retained files and keeps the recovery lock in place.
The API passed five focused tests and Web passed 18. Typecheck, scoped
ESLint and diff passed. Independent GPT-6.1 Sol High found P1/P2/P3 = 0/0/0
in the discovery change. The 360 px real UI and Fastify case passed in 3.8 s
with small synthetic world files. The initial browser run failed because
the request passed a wrapper object instead of its abort signal. The passing
run used the corrected call with the same assertion and deadline.
Reports: `test-results/replacement-inspection-discovery-2026-12-03.json`,
`test-results/worlds-v2-replacement-browser-8a032377-f7bd-4acc-8001-ca7477aa6f65.json`.
The 515 MiB timing case was not rerun for this change.

## Worlds & Backups V2 — reopen a pre-move interruption in a separate Manager

A new Node process reopened the isolated synthetic fixture left by the
360 px browser case, using the real Fastify app and persisted operation
store. Inspection reported `original-in-place`; startup returned
`RECOVERY_REQUIRED` and rollback returned HTTP 409. No Java was
attempted. The journal, catalog and original world bytes were unchanged,
and the Manager closed normally.

The first probe incorrectly expected the operation receipt to remain
byte-identical across startup. Startup updates the interrupted receipt to
`physical-recovery-required`. The corrected probe captured the receipt
after startup and verified that inspection and the rejected requests did
not change it. Report:
`test-results/replacement-original-in-place-reopen-2026-12-03.json`.

## Worlds & Backups V2 — browser inspection survives a refresh

Chrome at 360 px passed the first-move interruption flow in 3.8 s. The
browser submitted the replacement, refreshed, and obtained
`original-in-place` for the same world through the actual Fastify route.
It displayed that recovery was still required, offered no rollback button,
and stayed within the viewport. The isolated Manager closed cleanly with
zero Java attempts. Its journal remained recovery-required at
`replacement-displace-intent`. The fixture seeded a small staged world via
the real staging service, independently of ZIP upload.
Report: `test-results/worlds-v2-replacement-browser-637824b3-50b1-4d6a-8196-64245a4803f0.json`.
Scoped ESLint and diff passed. The 515 MiB timing gate remains open.

## Worlds & Backups V2 — inspect interruption before the first move

Replacement inspection can now report `original-in-place` at the exact
first-move intent when the original directory and its contents remain at the
active path. It reuses the existing guard, stage, upload, controls and
pending-catalog verifiers. The page reports that recovery remains required
and suppresses rollback for this state. Rollback and startup remain gated.

Three focused API tests, 17 Web replacement tests, 35 Contracts tests,
full typecheck, scoped ESLint and diff passed. Independent GPT-6.1 Sol High
review found P1/P2/P3 = 0/0/0. The retained 515 MiB synthetic timeout fixture
returned `original-in-place` through the read-only verifier, with journal
bytes unchanged and no Java launch. This was not a timed browser run.
Reports: `test-results/replacement-original-in-place-2026-12-03.json`
and `test-results/replacement-original-in-place-retained-2026-12-03.json`.

## Worlds & Backups V2 — reuse the full read before catalog reservation

After catalog reservation, replacement rechecks the stopped runtime,
control and journal records, directory identities and reserved catalog.
It omits a second full live-tree scan before guard copying. Copying still
checks approved hashes, and full live and guard checks remain before
publication. Same-size content corruption and an unlisted file added
after reservation both leave the original world intact, prevent guard
publication and keep recovery required. The claim and private staging
remain as failure evidence.

Nine focused tests on D:, API typecheck, scoped ESLint, diff and independent
GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0). Report:
`test-results/replacement-post-reservation-2026-12-02.json`.
The new candidate passed isolated real Vanilla 26.3 Legacy staging,
guarded restore and restored-world load/save/stop. Three Java runs exited.
Report: `D:/LT-Codex-Worlds-V2-Test-2026-11-27/restic-world-gNNxUl/result.json`.
The original 515 MiB browser gate remains open.

## Worlds & Backups V2 — verify staged upload bytes during replacement copy

The replacement staging step checks upload ownership, claim, revision,
version and actual file layout using the prior verified inventory.
The existing streaming copy checks every source hash and verifies the
destination. Both directory moves retain full retained-source verification.
A same-size gzip header mutation preserves the readable Minecraft version
but fails during copying, before a staged-world checkpoint or displacement.
Seven focused tests, API typecheck, scoped ESLint, diff and independent
GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0). Report:
`test-results/replacement-staging-source-2026-12-02.json`.
Both complete replacement and protection suites passed on D: (206/206).
Report: `test-results/replacement-integrated-d-2026-12-02.json`.
An isolated real Vanilla 26.3 Legacy restore on D: passed staging,
guarded replacement and restored-world load/save/stop. Three Java runs,
zero owned Java processes left live. Report:
`D:/LT-Codex-Worlds-V2-Test-2026-11-27/restic-world-SKmqwW/result.json`.

The original 515 MiB browser test exceeded 30 s on the D: isolated volume
with sufficient capacity. Trace HTTP times: staging 3.256 s, plan 2.563 s,
admission 2.731 s. The Manager closed cleanly at
`replacement-displace-intent`. Read-only hashes matched the original
world, pinned guard and incoming stage. The original directory had not been
moved, and the journal still required recovery. No Java launch or forced
cleanup occurred. Report and audit:
`test-results/worlds-v2-replacement-browser-fd6069f2-e361-4719-9d74-31ad5a60b11f.json`
and `test-results/replacement-timeout-d-audit-2026-12-02.json`.
The D: journal measured 4.471 s from upload claim to verified guard
and 4.417 s from guard manifest verification to staged world.

## Worlds & Backups V2 — browser recovery after a lost staging response

The test fixture preloads one unrelated small stage through the real
staging service, with a synthetic restic source identifier. This preserves
the occupied-slot precondition without reserving maximum ZIP upload space
for unrelated setup. The test and the production checks are unchanged.

Chrome passed the legacy lost-response scenario in 3.3 s. The browser
found the exact staged upload from the first request, sent only one
mutation request, and retained the original active world. The Manager and
owned browser fixture closed with zero Java attempts and no forced
cleanup. ESLint and diff passed. Report:
`test-results/worlds-v2-replacement-browser-0e505e13-ae73-4309-9d14-b5ee2d2d89b8.json`.
The 515 MiB browser deadline remains open.

## Worlds & Backups V2 — integrated candidate timed browser and build checks

The unchanged 515 MiB Chrome acceptance still exceeded the 30 s limit.
This candidate completed backup, staging and pinned guard publication.
It reached `replacement-displace-intent` before clean Manager shutdown.
A read-only digest audit matched the live world and pinned guard to the
approved content and the staged tree to the intended import. The live
directory never moved and the journal remained `RECOVERY_REQUIRED`.
No Java launch or forced cleanup occurred. Report and audit:
`test-results/worlds-v2-replacement-browser-ca5bd67e-5089-4940-86cc-9b37c775bd8c.json`
and `test-results/worlds-v2-replacement-browser-gmEgmL/timeout-evidence-audit.json`.

Full lint and typecheck passed. Full build initially failed because Vite
used the Windows workspace alias as its build root while the entry point
resolved to the canonical path. The Web config now uses its existing
module-relative root. The unmodified full build command then passed, with
the existing large JavaScript chunk advisory. Scoped lint on the Web config
and diff passed. Web 399/399 and Contracts 35/35 passed.

The ordinary Legacy browser test then passed in 5.4 s after removing an
unrelated preseeded ZIP from that test's fixture mode. Its first setup had
correctly rejected the unused ZIP reservation at 1.43 GiB free. The
lost-response mode asserts a preexisting ZIP slot. A trial that removed
its seed failed that assertion, so its original setup is preserved.
No assertion, production capacity check or timeout was changed.

## Worlds & Backups V2 — verify guard bytes just before publication

Replacement hashes the complete guard at the end of private staging, then
checks that the published directory object and manifest match the staging
objects across the same-volume rename. Publication no longer immediately
hashes the same payload again. Full guard content checks remain before
displacement, installation and commit. A fault changes a published guard
during staging and verifies that the original world is not moved and the
recovery gate remains in force.

44 targeted API tests, API typecheck, scoped ESLint, diff and independent
GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0).
Report: `test-results/replacement-guard-publish-2026-12-02.json`.
Isolated real Vanilla 26.3 Legacy staging, guarded replacement, and
restored-world load/save/stop passed. All three Java runs exited.
Report: `test-results/restic-world-BQpLtG/result.json`. The 515 MiB
browser gate remains open and was not rerun for this change.

## Worlds & Backups V2 — check first-replacement contents once per recheck

On a first replacement without predecessor, generation or import history,
the recovery recheck verifies the current catalog, stopped runtime and
directory binding first. It compares the full live tree after reading the
retained source and guard, before the closing journal check. Histories
with predecessors, generation or imports retain their existing flow.
21 affected API tests, API typecheck, scoped ESLint, diff and independent
GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0). Report:
`test-results/replacement-closing-live-2026-12-02.json`.
The new candidate passed the isolated real Vanilla 26.3 Legacy restore,
recovery confirmation and restored-world load, save and stop. All three
Java runs exited. Report: `test-results/restic-world-eqZI8V/result.json`.
The original large-world browser timing gate was not rerun here.

A read-only chunk-size diagnostic used the same five 103 MiB region
files, with four alternating rounds per size. Median SHA-256 scan times
were 1,181.5 ms (1 MiB), 1,201 ms (4 MiB) and 1,202.5 ms (8 MiB). All
digests agreed. The 1 MiB production buffer remains.
Report: `test-results/restore-hash-chunk-timing-2026-12-02.json`.

## Worlds & Backups V2 — hash the Legacy source during staging copy

Legacy staging checks the source tree's paths and sizes up front, then
hashes its contents while copying. The receiving service still compares
the destination with the original backup manifest before publication.
Direct restore and recovery retain their full source-content checks.
Unlisted files fail before allocating an upload. Same-length corruption
fails during the copy, leaves an unpublished failed stage, and preserves
the live world.

132 affected API tests passed, including the HTTP regressions.
API typecheck, scoped ESLint, diff and independent GPT-6.1 Sol High review
passed (P1/P2/P3 = 0/0/0). Reports:
`test-results/legacy-stage-layout-2026-12-02.json` and
`test-results/legacy-stage-layout-http-2026-12-02.json`.
An isolated Vanilla 26.3 Legacy backup and guarded restore passed. The
restored world loaded, saved and stopped. All three Java runs exited.
Report: `test-results/restic-world-usfKOq/result.json`.
The 515 MiB HTTP staging diagnostic completed with five source and five
destination region reads, down from ten each in the earlier full-flow
diagnostic. Isolated staging took 4.406 s versus 5.406 s in those individual
runs. The comparison includes the earlier destination scan change.
Report: `test-results/backup-515-api-timing-2026-12-02/run-15YlD5/result.json`.
The diagnostic stopped after staging. The original browser gate remains
open.

## Worlds & Backups V2 — one capacity estimate for stopped servers

Legacy backup skips the second directory estimate when the server is
already stopped. It still checks free space against the actual inventory
before creating the payload, using the same reserve calculation. An
initially running server retains the extra capacity check immediately
before stop. The new test simulates space running out after admission.
No payload is created or listed, and the journal retains recovery-required.

Backup and export tests 61/61, API typecheck, scoped ESLint, diff and
independent GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0).
Report: `test-results/legacy-capacity-2026-12-02.json`.
No Minecraft run or new timed 515 MiB browser run was made for this change.

## Worlds & Backups V2 — read the backup version from its own payload

Legacy Vanilla backup now gets its Minecraft version from the copied
`level.dat`. It no longer inventories the live world for that one value.
The regression changes the live `level-name` after backup intent, then
verifies that the manifest version and copied bytes still describe the
selected world. Backup and export tests 60/60, API typecheck, scoped ESLint,
diff and independent GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0).
The first run failed in the new test's missing UUID import. The initial
and corrected reports are retained separately:
`test-results/legacy-backup-copied-version-2026-12-02.json` and
`test-results/legacy-backup-copied-version-final-2026-12-02.json`.
An isolated real Vanilla 26.3 Legacy backup and guarded restore passed.
The restored world loaded, saved and stopped. All three Java runs exited.
Report: `test-results/restic-world-mywGDu/result.json`. The unchanged
515 MiB browser timing gate was not rerun for this metadata-only change.

## Worlds & Backups V2 — one destination scan for Legacy staging

Legacy restore copies to private staging and supplies the verified
backup's file list to the receiving service. The receiving service scans
the destination once, compares it with that list, and records validation
only after its existing format and ownership checks. The normal verified
copy helper still verifies its destination. Restic staging retains its
existing destination inventory path.

A fault rewrites a staged region without changing its length. The receiving
service rejects it, preserves the failed staging record and leaves the
source intact. Five focused API tests, the standalone restic staging test,
API typecheck, scoped ESLint and diff passed. Independent GPT-6.1 Sol High
review found P1/P2/P3 = 0/0/0. Report:
`test-results/legacy-stage-single-verify-2026-12-02.json`.

Fresh isolated Vanilla 26.3 accepted Legacy backup staging, guarded
replacement and normal load/save/stop. All three Java runs exited.
The first harness invocation used a relative artifact path and was rejected
before launch under the Windows workspace alias. The canonical absolute
artifact path passed the unchanged check. Real-run report:
`test-results/restic-world-MFodLI/result.json`. No new timed 515 MiB
browser run was made for this change.

## Worlds & Backups V2 — read live contents at the move boundary

After publishing the pinned guard, replacement keeps runtime, directory and
catalog checks before private staging. It now reads the live world's full
contents at the existing pre-displacement boundary instead of both places.
A fault changes the live file after guard publication. Temporary staging
may finish, then the operation stops before moving the world. The changed
live file, approved bytes in the pinned guard, and recovery lock remain.
Seven targeted API tests, API typecheck, scoped ESLint, diff, and independent
GPT-6.1 Sol High review passed. Report:
`test-results/replacement-private-staging-2026-12-02.json`.

The current 515 MiB direct HTTP diagnostic completed in 84.576 s and logged
330 instrumented region-file operations versus 345 in the earlier candidate.
That comparison includes the intervening post-publication simplification.
The new run's backup flushes took 376 ms versus 5.080 s previously, so the
wall-clock difference cannot be attributed to the code alone. Replacement
took 49.299 s after admission and explicit verification took 22.559 s.
The original 30 s browser gate remains open. Diagnostic:
`test-results/backup-515-api-timing-2026-12-02/run-Y2sd2F/result.json`.

## Worlds & Backups V2 — cooperative shutdown during replacement copies

Replacement's guard and incoming-world copies now observe the existing
shutdown signal between chunks and during destination verification. The
copy still closes both file handles and retains partial staging evidence.
A pending Windows filesystem call must return before shutdown can proceed.

25 focused tests passed, including interruption after the first chunk, the
unaltered source and retained partial data. API typecheck, scoped ESLint,
diff and independent GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0).
The normal-size Legacy restore browser test passed in 6.0 s.

An isolated 515 MiB real Fastify process was closed on the first guard
region write. In this run it exited cleanly 36 ms after the parent's
close request. The staged region retained 2 MiB, the original region
remained 103 MiB, no guard was published, and the replacement journal
retained `RECOVERY_REQUIRED` at the claimed-upload checkpoint.
No Minecraft ran in this synthetic fault probe. The unmodified 30 s
browser performance gate remains open. Evidence:
`test-results/backup-515-api-timing-2026-12-02/run-fLUS6B/result.json` and
`test-results/replacement-copy-cancellation-2026-12-02.json`.

## Worlds & Backups V2 — measured large-backup flushes and recovery scans

The post-publication installed proof now reads the pinned guard and approval
snapshots once in its closing pass. Pre-publication proof remains separate.
The new fault corrupts a guard after catalog publication and confirms that
only the matching head returns to pending, the committed journal and fault
evidence stay intact, and recovery remains gated. Independent GPT-6.1 Sol
High review found P1/P2/P3 = 0/0/0. API typecheck, scoped ESLint and diff
passed. The replacement service file passed 139 tests before the pause.
The resumed protection suite passed all 63 tests.
Report: `test-results/replacement-guard-protection-resume-2026-12-02.json`.
Fresh isolated Vanilla 26.3 also passed the actual Legacy LT staging and
guarded restore flow on this candidate. The restored world loaded, saved
and shut down normally. All three owned Java runs exited. Older snapshot
identities remained separate. Report: `test-results/restic-world-alXnP6/result.json`.

The unchanged 515 MiB Chrome test reached replacement after backup and
staging, then exceeded the overall 30 s limit while waiting for the
verification button. The Manager closed during guard preparation. The
original world remained at the active path, the operation and journal
retained `RECOVERY_REQUIRED`, and the partial guard stayed in private
staging. No Minecraft launch or forced cleanup occurred. The post-publication
optimization operates later than this timeout. Report and retained trace:
`test-results/worlds-v2-replacement-browser-5b8b2386-3cfa-4f9f-82e8-a34ca2604b79.json`
and `test-results/worlds-v2-replacement-browser-d3ae7646-3233-4237-a1be-3df9040d7452-artifacts`.

The isolated 515 MiB HTTP diagnostic completed staging, guarded replacement
and explicit verification with the original world retired. The API accepted
the backup in 109 ms and exposed the completed history at 6.862 s. Five
destination flushes took 5.080 s of that span. The earlier diagnostic
observed only 377 ms in those flushes and a persisted successful operation
after 1.981 s. Its harness initially read the response's operation ID from
the wrong level, so it recorded no terminal HTTP observation. The retained
operation file and clean shutdown independently establish backend success
for that run.

The full diagnostic reached verified identity at 96.590 s. From acceptance
of replacement, execution took 50.876 s. The subsequent explicit
verification response took about 22.9 s. File I/O observation recorded 85
large region reads during the installed-file phase and 90 more after the
operation completed. This was direct HTTP on a synthetic workspace. The
original browser acceptance and Java limits were unchanged.
Evidence: `test-results/backup-515-api-timing-2026-12-02/run-zMUlKt/result.json`
and `test-results/worlds-v2-replacement-browser-DfVwX6/closed.json`.

## Worlds & Backups V2 — final tree reads at the two replacement moves

Replacement now reads the live and staged trees once at the final
pre-displacement boundary and reads the staged tree once before installation.
Guard, approval and retained-source verification precede those checks. The
journal checkpoints, preserved-world verification and post-install checks
remain in place. Two faults mutate the live or staged world during the source
read. Both stop before the corresponding move, keep the pinned guard and
leave recovery required. Five focused tests, API typecheck, scoped ESLint,
diff and independent GPT-6.1 Sol High review passed (P1/P2/P3 = 0/0/0).
The affected API regression passed all 258 tests across service, protection,
journal and approval. Report: `test-results/replacement-pre-rename-regression-2026-12-02.json`.
The Chrome/Fastify synthetic-world flow passed at 360, 768 and 1440 px.
The Manager closed with zero Java attempts. Browser report:
`test-results/worlds-v2-replacement-browser-a49c5618-625c-43d8-86ed-20a42d836051.json`.
The separate standard-size Legacy backup browser flow passed in 5.6 s.
Report: `test-results/worlds-v2-replacement-browser-911e5617-7036-4c17-9675-6415c9df7e3b.json`.

The revised code passed a fresh real Vanilla 26.3 run with the verified
Windows restic executable. Two snapshots transferred 203,693 and 11,719
bytes with a verified parent link. Two guarded restores included the
snapshot of a retired world. A separate Manager process rejected early
startup with `RECOVERY_REQUIRED`, made zero Java launch attempts and
verified the current identity. The restored world loaded, saved and
stopped. All four owned Java processes exited and the registered source
remained intact. This run used Fastify injection.
Evidence: `test-results/restic-world-MrKe1B/result.json` and
`test-results/restic-world-MrKe1B/restart-result.json`.
A read-only recomputation matched both pinned guards to the preserved
world files and their journal approval digests.

A second fresh Vanilla 26.3 fixture passed Legacy LT backup staging and
guarded replacement through the actual API. Staging kept the active world
intact. The restored world loaded, saved and stopped after its new UUID
was verified. Restic snapshots stayed bound to their respective world
UUIDs. All three owned Java processes exited. Evidence:
`test-results/restic-world-P27FOi/result.json`.
Independent GPT-6.1 Sol High reviewed both new real-run reports and their
harness with no blocking findings. Browser and real acceptance are separate.

A separate I/O diagnostic on the existing 515 MiB synthetic fixture
measured 1,676–1,686 ms for sequential copy, sync and destination hash,
and 1,705–2,514 ms with two workers. Destination hashes matched. The
diagnostic excludes API admission, backup publication and browser polling.
The retained slow browser run spent 7.821 s between backup intent and
payload verification, then 0.042 s from payload verification to terminal
operation visibility in the operation store. That narrows the first stall
without attributing it to an individual file operation.
The sequential implementation stays and the original browser timing
gate remains open. Evidence: `test-results/backup-copy-timing-4yfrBv/result.json`.

## Worlds & Backups V2 — real repeated restic restoration and process reopen

The current candidate also passed two native restic snapshots and two
guarded restores in a second fresh isolated Vanilla 26.3 fixture.
Restic reported the first snapshot as the second's parent, with 203,788
and 11,699 bytes written. The first snapshot's staged tree matched the
original fixture bytes. Both guards retained their respective previous
worlds, and a retired world's snapshot could be restored again under a
new active identity.

An independent Node process rebuilt Fastify and rejected early Minecraft
startup with `RECOVERY_REQUIRED`, with zero launch attempts in that
process. After verifying the full replacement chain, it reopened the
selected identity and exited with code 0. The owner then loaded, saved and
normally stopped the restored world. Four owned Java launches, zero still
live. Source authorization, registry, JAR and EULA matched their originals.
Evidence: `test-results/restic-world-M1GrdL/result.json` and
`test-results/restic-world-M1GrdL/restart-result.json`.

This local fixture uses Fastify injection, the pinned Windows restic
engine and a session password. Independent GPT-6.1 Sol High reviewed
the retained evidence, recomputed both guards and found no blockers.
The large-world browser timing gate,
persistent credentials and online hot backups remain separate.

## Worlds & Backups V2 — real legacy restore on the current candidate

The authorized isolated Vanilla 26.3 fixture passed the Legacy LT backup
through LT API staging, guarded replacement and explicit
verification. Staging left the active world unchanged. Replacement restored
the original world bytes and published a new UUID. The prior and new UUIDs
each exposed only their own restic snapshot. The restored world started,
saved and stopped. Three owned Java launches, zero still live, and the
source JAR, EULA and Manager registration inputs matched their originals.

A separate read-only check verified the committed journal and receipt.
The pinned guard's payload matched the preserved prior world and the
approved prior content digest. Results:
`test-results/restic-world-5EFIcN/result.json` and
`test-results/restic-world-5EFIcN/protection-check.json`.
Independent GPT-6.1 Sol High reviewed the bounded evidence with no
blocking findings. This is real Minecraft acceptance on the ordinary
isolated fixture through Fastify injection. The separate authenticated API
and Chrome results are recorded below. The unchanged 515 MiB Chrome
30 s gate remains open.

## Worlds & Backups V2 — one current-world scan per replacement preflight

Replacement preflight now re-reads its controls and catalog before taking
one current-world inventory rather than hashing the same tree before and
after those control reads. Admission still compares the resulting revision
with the approved content, and queued execution does fresh preflight.
Independent import keeps its existing path. A fault changes region
contents during the final catalog read and verifies that admission rejects
the approval without persisting a receipt or intent.

Legacy backup now reads the synced destination in chunks of at most 1 MiB
for SHA-256. A read-only 515 MiB backup sample yielded matching checksums
at 64 KiB and 1 MiB. The samples had 8,240 and 515 chunks respectively,
with 1,369–1,559 ms and 1,115–1,180 ms observed scan times. This compares
hash I/O only. API replacement 13/13 and backup/export 59/59 passed.
API typecheck, scoped ESLint and diff passed. Both changes received
independent GPT-6.1 Sol High review with no blocking findings.

The strict 515 MiB Chrome/Fastify flow stopped at the original 5 s
backup-visibility assertion on both the D: preflight run and C: run with
the backup stream change. The backups completed in 6.030 s and 7.939 s,
respectively. Neither run invoked replacement. Different volumes prevent
a performance comparison. The standard-size flow passed in 6.2 s on the
final candidate. No Minecraft ran. The strict 30 s large-restore gate
remains open. Evidence: `test-results/replacement-single-preflight-inventory.json`,
traces `worlds-v2-replacement-browser-42ccf63d-2bf2-4410-bbb6-b3ac8c7b5c27-artifacts`
and `worlds-v2-replacement-browser-46be6f3c-6323-4afa-9cec-f3f52c4c0ef7-artifacts`
under `test-results`, and `worlds-v2-replacement-browser-AuO3vY/closed.json`.

## Worlds & Backups V2 — reuse the audited import and installed inventory

Mixed replacement recovery now compares the inactive world's existing
inventory checksum to the committed import checksum. The preceding birth
audit already verifies the retained source and its claim against that
checksum. The final source, journal and live-tree rechecks remain. An
added case changes a valid inactive world's installed contents and confirms
recovery rejects it. AGENTS now explicitly prohibits speculative defensive
code and duplicate checks while keeping the required boundary validation.

Targeted API cases passed 11/11, then the complete mixed recovery group
and two journal boundary faults passed 19/19 under their original limits.
On the profiled run, authenticated verification made HTTP 200 visible at
3,580 ms from test start and closed at 3,601 ms. These results supersede
the targeted mixed recovery timeouts for this candidate; the prior reports
remain. API typecheck, scoped ESLint, diff and independent GPT-6.1 Sol High
review (P1/P2/P3=0/0/0) passed. The test fixtures used a Fake runtime, with
no real Minecraft launch. The 515 MiB 30 s acceptance remains open.
Reports: `test-results/mixed-replacement-reuse-inventory.json` and
`test-results/mixed-replacement-reuse-inventory-group.json`.

## Fastify startup — reuse the shared error serializer

Fastify now compiles the exact shared error-response contract once per
serializer factory. Other response schemas still use the same default
compiler, and request validators are unchanged. The direct dependency
pins the compiler Fastify was already using (5.1.0). A regression
verifies identical allowlisted error output across statuses and an
independent route-specific error schema.

A mock-app probe saw 352 compilations of the same error contract, reduced
to one in the compiler's scope. An alternating startup benchmark on the
real app measured app-ready time after construction at 503–651 ms with
the default uncached compiler and 159–203 ms with the candidate (three
observations each). Each probe returned the expected structured 404.
Evidence: `test-results/shared-error-serializer-startup.json`.

API application, startup and WebSocket tests 34/34 passed. Chrome/Fastify
synthetic replacement and explicit verification passed at 360, 768 and
1440 px. API typecheck, scoped ESLint and diff passed. Independent
GPT-6.1 Sol High P1/P2/P3=0/0/0.

Both mixed-history recovery cases still timed out under the original 5 s
limit in the post-change run. The authenticated case reached app-ready
at 4,546 ms and recorded a 409 only after the test deadline (5,046 ms).
That response does not establish the verification outcome within the limit.
The unchanged 515 MiB acceptance remains open, and no Java was attempted.
Mixed-history report: `test-results/mixed-replacement-shared-error-compiler.json`.

## Worlds & Backups V2 — keep replacement journal checks at receipt boundaries

The operation service removes two journal scans that immediately preceded
equivalent scans under the operation mutation lock. The locked scans still
run before the first receipt write and before terminal visibility or
recovery release. Both full physical checks remain. New faults change the
journal after each physical pass. Both were rejected; the pre-write fault
also retained the original receipts. Independent GPT-6.1 Sol High
P1/P2/P3=0/0/0. API typecheck, scoped ESLint and diff passed.

The authenticated mixed-history case's optional monotonic profile observed
fixture ready at 834 ms, replacement complete at 2,202 ms, Fastify build
and ready at 2,758 and 4,048 ms, and Manager recovery ready at 4,092 ms.
The verification request spanned 4,209–5,045 ms. Measured Manager recovery
stages totaled about 48 ms, so the test deadline isn't a measurement of
the HTTP verification alone. On the post-change grouped run, startup
alone brought the test past its original deadline, with Fastify ready at
6,434 ms. This variability does not establish a speedup.

Post-change group: 4 PASS (including both new faults), 5 FAIL (all the
unchanged 5 s test deadline). Failures include the authenticated mixed
reconstruction, partial group persistence retry, and three final-failure
paths. The 5 s grouped recovery gate remains open. JSON evidence:
`test-results/mixed-replacement-startup-stage-profile.json` and
`test-results/mixed-replacement-journal-boundary.json`.

## Worlds & Backups V2 — reuse the first live-world observation

For one replacement with no generation or import history, the initial
current-state proof uses the live tree it just inventoried after stopped
runtime and root checks. It still rechecks the journal, retained protection
and import source, then freshly verifies live files, controls and identities
before returning. Subsequent rechecks and complex histories retain their
existing boundaries. Cancellation now reaches source and tree hash reads.
The new fault case changes the live world during the second retained-source
read and verifies that the mutation is retained and recovery remains gated.

The first affected API group ran 52 PASS / 2 FAIL. Both failures were
existing 5 s deadlines in mixed import/replacement tests. The opening
runtime read was then limited to the simple path. The focused D: rerun
passed the two simple-path cases, while both mixed cases timed out again.
On the default C: temporary volume, reused import idempotency keys passed;
the authenticated reconstruction of both receipts still exceeded 5 s.
No deadline or assertion changed. Independent GPT-6.1 Sol High reviewed
the first change and the narrower condition, both P1/P2/P3=0/0/0.
API typecheck, scoped ESLint and diff passed.

The 515 MiB Chrome/Fastify diagnostic observed 82.325 s from HTTP 202 to
replacement success. The explicit verification request was sent at
114.738 s on its monotonic timeline but no HTTP response was observed
before the 150 s overall diagnostic deadline. The isolated disk receipt
reached `replacement-verified-recovery`, which is written before the
final physical/journal check. It does not establish that recovery was
released or the browser confirmed the new identity. The unchanged 30 s
acceptance remains open. Both owned fixture processes exited, the Manager
closed normally, and no Java was attempted. Evidence:
`test-results/large-restore-live-closure-diagnostic/timings.json` and
isolated fixture `worlds-v2-replacement-browser-jgjnPl`.

## Worlds & Backups V2 — construct the publication proof at the catalog boundary

The catalog writer now invokes the installed-file and scoped-journal proof
factory immediately before the pending-head CAS. It no longer accepts an
already verified proof and repeats its full scan before publishing. The
instance and upload leases cover the factory and publication. The catalog
writer checks that the expected revision and catalog file identity survived
the outside-lock proof. A fresh post-publication proof and scoped invalidation
remain. A new pre-publication fault substitutes a byte-identical catalog
file and verifies that publication is rejected and recovery stays locked.

API replacement protection 62/62 and focused executor/inspection 23/23,
API typecheck, scoped ESLint and diff passed. Independent GPT-6.1 Sol High
P1/P2/P3=0/0/0.

The comparable 515 MiB Chrome/Fastify diagnostic measured 91.966 s from
HTTP 202 to operation success, including 34.901 s in installed-file
verification. The preceding diagnostic observed 95.068 s and 45.468 s,
respectively. These are single runs, with slower pre-verification phases
in the newer run, so they do not establish a repeatable end-to-end gain.
The catalog committed with the old identity retired and the new one present.
The explicit verification result was still absent at the separate
diagnostic's 150 s overall deadline. The original 30 s gate remains
unpassed and its evidence unchanged. Both owned browser-fixture processes
closed and the Manager recorded zero Java attempts and no forced cleanup.
Evidence: `test-results/large-restore-publication-proof-diagnostic/timings.json`
and isolated fixture `worlds-v2-replacement-browser-INHLwg`.

## Worlds & Backups V2 — avoid rehashing before private approval snapshots

The replacement executor uses a single bound observation for both world
directory identities. Immediately after the intent checkpoint, it checks
live controls and identities before writing private approval snapshots.
It hashes the full world before reserving the catalog head or consuming
the upload, and keeps the existing checks before both world renames.
A fault injected after the intent proves that new world contents leave
the catalog byte-identical, the upload unclaimed and recovery required.

API replacement integration and fault cases 32/32, API typecheck,
scoped ESLint and diff passed. Independent GPT-6.1 Sol High reviewed the
delta with P1/P2/P3=0/0/0. Standard-size Chrome/Fastify legacy restore
passed in 9.3 s. The strict 515 MiB case failed at the unchanged 5 s
backup visibility assertion; its backup reached a successful receipt
after 6.360 s. Replacement did not start in that run. Evidence:
`test-results/worlds-v2-replacement-browser-8458566a-e3bf-41b9-b2f4-08c2f6ab9e40-artifacts`.
Both isolated Managers closed with zero Java attempts and no forced
cleanup.

The separate 515 MiB diagnostic reached the committed catalog with the old
identity retired and the new identity present. Browser observations from
HTTP 202 to guard preparation, staging, installed-file verification and
operation success were 10.920 s, 18.621 s, 49.600 s and 95.068 s,
respectively. The final explicit verification request had no observed
response when the diagnostic's 150 s overall limit expired. Chrome and
Manager closed cleanly, with zero Java attempts or forced cleanup. This is
partial functional evidence. It establishes neither a speedup nor acceptance
at the unchanged 30 s gate. The longest measured phase was installed-file
verification (45.468 s), and the pre-verification phases already exceeded
30 s after admission. Further performance work needs a design review of
repeated full-tree checks across those phases, with the existing trust
and recovery boundaries preserved. Evidence:
`test-results/large-restore-admission-diagnostic-2026-12-01/timings.json`
and the isolated `worlds-v2-replacement-browser-rEMVhP` fixture.

## Worlds & Backups V2 — surface completed Legacy LT backups sooner

The Legacy LT backup panel polls at 500 ms while an operation is active,
matching the other backup panels. It still stops polling on terminal
states. Web 18/18, Web typecheck, scoped ESLint and diff passed.

The strict 515 MiB Chrome/Fastify run passed the original first-backup
visibility assertion. Its backup took 2.627 s. Restore staging returned
HTTP 200 in 5.522 s, replacement planning returned 200 in 3.700 s, and
admission returned 202 in 3.526 s. The original 30 s test still timed out
waiting for verification. The UI was preparing the protection backup.
Controlled shutdown retained `replacement-upload-claimed` as the last
journal checkpoint and marked the operation interrupted/recovery-required.
This run did not reach installed-file verification. The shorter initial
backup also prevents attributing the earlier visibility difference solely
to the poll interval.

Trace and screenshot:
`test-results/worlds-v2-replacement-browser-5791ad85-e44b-4136-a2d7-8125a579cb60-artifacts`.
The D: fixture `worlds-v2-replacement-browser-99taXw` retains shutdown and
transaction evidence. Zero Java attempts or forced cleanup. Future
performance work needs to account for the full admission/guard path before
tuning the installed-file phase further.

## Worlds & Backups V2 — reuse the opening installed-file protection proof

The initial installed-file proof opens with runtime and live-control
checks, then uses the already completed checks of the guard and approval
proof factories. It still closes with fresh guard and snapshot checks,
runtime, claim, source and installed-file verification. Subsequent rechecks
retain their previous sequence. The new fault test changes the guard after
the opening proof and confirms rejection.

API protection tests: 60 existing PASS and one initial failure caused by
the new test's undefined spy helper. The corrected fault case passed on
focused rerun. API typecheck, scoped ESLint and diff passed. Independent
GPT-6.1 Sol High review P1/P2/P3=0/0/0. Standard-size Chrome/Fastify
legacy restore PASS, including catalog verification, in 6.7 s. The
synthetic Manager closed with no Java attempts or forced cleanup.

The strict 515 MiB browser case failed before staging or replacement.
The first backup completed in 4.717 s; the last browser status request
preceded the terminal receipt by 542 ms. The page still showed Running
when its unchanged 5 s visibility assertion expired. That run did not
exercise the installed-file optimization and provides no evidence of
passing the 30 s recovery gate. Browser trace and screenshot:
`test-results/worlds-v2-replacement-browser-19771c75-912f-4c3e-a531-6acc9757adf0-artifacts`.
The source protection record and clean shutdown remain under the isolated
`worlds-v2-replacement-browser-AUDuey` fixture.

## Worlds & Backups V2 — bind both generation directory identities

The stopped generation proof computes its path and physical directory
identities from one bounded observation at each existing verification
boundary. It checks the canonical path and matches device, inode and
birth time around that lookup. Persisted hashes retain the same format.
A regression moves the original files into a substitute directory and
proves both fresh verification and recheck reject it.

The current-state, finalization and slot CAS group passed 37/37.
The direct finalizer took 4,142.39 ms and authenticated HTTP took
4,066.07 ms from request to response. API typecheck, scoped ESLint and diff
passed. Independent GPT-6.1 Sol High review P1/P2/P3=0/0/0.
The previously failing finalization and initial maturity group also
passed 55/55 under its original limits. Direct finalization took
4,181.60 ms and authenticated HTTP took 4,299.94 ms. This clears the
targeted finalization/maturity rerun. It does not supersede the broader
consolidated failures outside that filter or the 515 MiB browser limit.
The original failure remains in the historical entries. Evidence:
`test-results/worlds-v2-direct-finalizer-20a2af27-0266-4aec-931c-4787d6148612.json`
and `test-results/worlds-v2-consolidated-2026-11-27/http-finalizer-bound-directory-maturity-group.json`.
No real Minecraft ran.

## Worlds & Backups V2 — measure direct generation finalization

The existing 5 s direct finalizer test now captures its nested spans in
memory and writes the trace in teardown. The test still executes real
metadata writers and asserts the same recovery state and runtime calls.
The source was untouched. Two initial diagnostic attempts failed because a
spy targeted the wrong module and then captured itself. The corrected unit
passed in isolation, with the finalizer call taking 4,190.80 ms.

Of that call, completion and Genesis sealing took 2,469.92 ms and included
five full current-state verification calls totaling about 1,092 ms. Initial
maturity publication took 1,005.59 ms and reference issuance 484.49 ms.
The trace bounds the next investigation to completion/Genesis and its
verification boundaries. It does not isolate the reason the earlier group
run exceeded 5 s. Retain that failure and keep the timing gate open until
the grouped acceptance is established. Evidence:
`test-results/worlds-v2-direct-finalizer-5713bcf0-69a6-409e-ae74-389c38bfd00d.json`.

The interruption and authenticated HTTP cases also passed (2/2), with
4,198.70 ms from HTTP request begin to response, retained in
`test-results/worlds-v2-consolidated-2026-11-27/http-finalizer-direct-timing-followup.json`.
Scoped ESLint and diff passed. All runs used the D: isolation directory
and the Fake runtime. No real Minecraft ran.

## Worlds & Backups V2 — group independent maturity observations

Initial generation maturity now reads independent directory identities,
staging and target controls, and the installed catalog and intent in
parallel within their existing verification phases. Durable writes, syncs,
authorization and synchronous fences around the catalog rename retain
their existing order. Independent GPT-6.1 Sol High source review
P1/P2/P3=0/0/0. API typecheck, scoped ESLint and diff passed.

The D: targeted regression finished with 54 PASS, one FAIL, and 265
outside the filter. The direct finalizer still exceeded its unchanged
5 s limit. The authenticated HTTP case passed, with 4,442.23 ms from
request begin to response. The direct trace reached initial maturity
publication but did not record successful completion. The earlier HTTP
pass already met the limit, so these observations do not establish an
end-to-end speedup. Both new traces are retained separately in
`test-results/worlds-v2-consolidated-2026-11-27`. The timing gate stays
open. Further work needs a breakdown of the remaining critical path
before another change to the publication chain. No real Minecraft ran.

## Worlds & Backups V2 — interrupt long replacement verification reads

The replacement executor now cooperates with its existing shutdown and
operation cancellation check while reading retained source, staged,
installed, preserved and guard trees for verification. Reads stop at the
next tree entry or completed hash chunk. File handles close on interruption.
The successful path retains its full hashes and the existing publication
and recovery fences. This change does not cover copy operations.

A read-only probe of the existing 515 MiB D: browser fixture hashed five
region files twice with each buffer size. The SHA-256 results matched.
1 MiB took 1,015–1,087 ms, 4 MiB took 1,021–1,029 ms, and 8 MiB took
1,073–1,077 ms. We kept the existing buffer size. This is a cached-host
file-read observation and does not change the open 30 s browser gate.

The interruption regression checks that cancellation during a multi-chunk
file hash propagates and that a fresh full scan still verifies. Restore and
replacement protection API tests passed 124/124 on the D: test volume.
API typecheck, scoped ESLint and diff passed. Independent GPT-6.1 Sol High
source review P1/P2/P3=0/0/0. No real Minecraft was launched.

## Worlds & Backups V2 — explain scheduled backup outcomes

The schedule and its read-only history show localized guidance for
credentials, repository access and contention, stopped-server requirements,
missing active worlds, recovery locks and interrupted results. The original
codes are still displayed. Completed restic runs show bytes written using
the recorded restic metric.

Web schedule and i18n checks 26 PASS, Web typecheck, scoped ESLint and diff
PASS. The first UI check failed because its expected byte unit was KB while
the shared formatter correctly emits KiB. The corrected check verifies the
displayed value. No backend, repository or Minecraft state changed.

## Worlds & Backups V2 — preserve legacy retention review across rebinds

Older schedules recorded an uncertain restic cleanup target only in run
history. The scheduler now recovers that original binding when it loads
such a record and persists it with the next normal write, before updating
settings or trimming history. A rebind does not retarget an outstanding
cleanup review. Unverifiable legacy records remain blocked.

The regression rebinds the schedule, reopens the scheduler, and rolls the
original event out of its 30-entry history. It verifies the original
repository and preserves the new backup binding. API affected 50 PASS,
API typecheck, scoped ESLint and diff PASS. Independent GPT-6.1 Sol High
P1/P2/P3=0/0/0. The repository response was simulated in this regression.

## Worlds & Backups V2 — rebind a restic schedule explicitly

Backup settings now identifies a mismatch between the connected repository
and the saved schedule. When the same logical world is verified, a user can
confirm a new repository binding in the draft, then save it separately.
The interval, world and retention settings carry over. A changed draft can
be saved only while its repository and world are visible in the current
connection and catalog.

Web 27 PASS, Web typecheck, scoped lint and diff PASS. Chrome with Fastify
and pinned restic passed the combined flow on an isolated D: fixture.
The schedule retained its original binding after confirmation and used
the exact new directory identity only after Save. Browser evidence:
`test-results/restic-schedule-rebind-2026-11-28`. No Minecraft ran.

## Worlds & Backups V2 — generation completion verification timing

The combined Genesis writer now takes one fresh observation after completion
and binds it to the retained durable proof. Reference issuance reuses the
current proof just obtained by its caller under the same lease. Evidence
identity checks, authority checks and post-write revalidation remain exercised.
The combined fault matrix includes equal-byte replacement of the active slot.
Independent GPT-6.1 Sol High reviewed both deltas, P1/P2/P3=0/0/0.

First delta 5 PASS / 2 timeout FAIL. Second delta 26 PASS / 5 timeout FAIL.
Authenticated HTTP finalization passed with the original 5 s deadline
(response at 4,778.50 ms), as did all six between-writer faults. Direct
finalization and four standalone snapshot cases still exceeded 5 s. Static
API typecheck, scoped ESLint and diff passed. Original logs and the separate
timing records are retained in `test-results/worlds-v2-consolidated-2026-11-27`.
The generation completion timing gate remains open. No Java ran in this check.

## Worlds & Backups V2 — current offline restic acceptance

The standalone real Windows restic acceptance runner can use a fresh
isolated fixture on a separate volume. It validates its fixture parent and
rejects directories within registered server roots. The artifact still
comes from the pinned workspace distribution.

Current local candidate on `1d3f878`: a fresh authorized D: Vanilla 26.3
fixture generated and saved a world, created two native restic snapshots
with an incremental parent, staged the first snapshot byte-for-byte,
completed the guarded replacement and published its new UUID after
explicit verification. The packed bytes were 203,036 then 11,214.
The recovered world started, saved and stopped. The run recorded three
Java starts and zero owned Java still live. Source JAR, EULA, authorization
and registry hashes matched, and the prior world protection backup
remained intact. Read-only independent GPT-6.1 Sol High reviewed this
bounded evidence with P1/P2/P3=0/0/0. Evidence:
`<isolated-test-root>/restic-world-jVvDbt/result.json`.
This acceptance covers the single replacement and session password path.

The consolidated release-scope check ran 55 Worlds/Backup/Restic API
files. Original result remains 1,827 PASS / 22 FAIL, including two
secondary fixture cleanup errors attached to timed-out cases. The full
Web suite had 398 PASS and Contracts had 35 PASS. Repository lint,
typecheck, build and diff passed. The build emitted a chunk-size warning.
The test selection did not include the unrelated legacy LC2 native tests.

Serial follow-up passed the guarded world round trip and protected
generation reservation cases. The startup deadline/shutdown test could
not reach its held-proof hook because the fixture lacked the required
preexisting admission. It now uses the same verified admission fixture
as the neighbouring startup cases. The shutdown test, exact/no-anchor
cases and one slot-install case passed with their unchanged assertions.
Authenticated HTTP finalization still failed its 5 s deadline, with the
recorded response at 5,022.93 ms. DPAPI also timed out in the consolidated
run. Original and focused results are preserved in
`test-results/worlds-v2-consolidated-2026-11-27`. The V2 Final Gate remains open.

## Worlds & Backups V2 — stage using the selected backup size

ZIP uploads reserve for both the uploaded archive and its maximum expansion.
Backup staging now relies on the verified manifest or restic snapshot size
before allocating a slot, and on the existing capacity check immediately
before writing. Builds still retain the disk headroom and restore size,
entry, path and identity limits.

API affected 73 PASS and authenticated legacy staging 1 PASS. The latter
injected a capacity budget that fits the exact backup only, verified no slot
was created when short by one byte, and checked that the ZIP reservation
still rejects the same budget. API typecheck, scoped ESLint and diff PASS.
Independent GPT-6.1 Sol High P1/P2/P3=0/0/0. Both lost-staging-response
browser cases passed against Fastify and disk on the authorized D: fixture,
including pinned native restic. C: had less than the existing 1 GiB floor,
so the exact capacity boundary was tested by injection. No Java launch.

## Worlds & Backups V2 — resume ZIP exports after interrupted staging

When an interrupted restic export leaves the fixed workspace behind,
the local UI now offers an explicit quarantine action. The API verifies
the Manager root and workspace, holds the export lease, and moves the
directory to a private same-volume sibling. The retained contents stay
available for inspection. A new export remains an explicit user action.

API export suite 34 PASS including owned export conflicts, denied
admission, abandoned evidence preservation and junction rejection.
Web 5 PASS, Contracts 35 PASS, types, scoped ESLint and diff PASS.
Independent GPT-6.1 Sol High review P1/P2/P3=0/0/0. Chrome/Fastify
with pinned real restic passed the recovery workflow, cancellation of
the confirmation, rejection of confirm=false, and a subsequent ZIP
download. Manager shutdown confirmed the original evidence intact
and no Java attempted. Output: `test-results/restic-export-quarantine-2026-11-27`.

## Worlds & Backups V2 — identify a prepared restore after response loss

New legacy and restic restore staging records retain the source backup
ID or world UUID/snapshot ID in the existing owner record. The staging
list exposes this optional display metadata only after root and staging
identity verification for the owning instance. Older records are still
readable. Selecting a staged restore uses the existing import/replace
confirmation and evidence checks.

API 65 PASS including service reconstruction, isolation and rebound-root
redaction. Web 31 PASS, Contracts 35 PASS, contract build, API/Web typecheck,
scoped ESLint and diff PASS. Independent GPT-6.1 Sol High P1/P2/P3=0/0/0.
Chrome/Fastify passed both lost-staging-response flows with real disk
staging and a pinned real restic engine for the restic case. Both showed
the original source ID and kept the active world UUID. Test outputs:
`test-results/legacy-stage-provenance-browser-2026-11-27` and
`test-results/restic-stage-provenance-browser-2026-11-27`. Owned Managers
exited normally. No Minecraft launch or user world access.

## Worlds & Backups V2 — recover manual restic submission after response loss

The browser stores the original restic backup request key before dispatch,
scoped to the selected instance, world UUID, repository ID and directory
identity. The repository identity is also checked by the POST route. After
response loss and page reload, explicit confirmation reuses the same key.
Once the 24-hour window expires, inspecting the task list and acknowledging
the expired request are separate from submitting anything new.

Independent GPT-6.1 Sol High found a P2 in late-response cleanup. Cleanup
now removes only a record with the captured request key. Review closed P2,
and the React remount regression passed. Web 5 PASS, Contracts 35 PASS,
Contracts build, API/Web typecheck, scoped ESLint and diff PASS.

With pinned real restic and Fastify, Chrome confirmed a deliberately dropped
202 response after reload. The same key and operation ID returned a single
snapshot, and a mismatched repository binding returned 409. The affected
browser suite also passed snapshot creation, queue cancellation, ZIP export
and restore staging. Its initial connection wait and selector failures
remain recorded, as does the C: drive space failure in export. The suite
passed 2/2 on the authorized D: fixture with the original time limits and
disk-space gate. Evidence: `test-results/restic-receipt-regression-d-2026-11-27`
and `test-results/worlds-v2-browser-cleanup-a258eb91-264a-477f-9ca5-786306bc503a.json`.
No real user world was accessed and the fixture forbade Java.

## Worlds & Backups V2 — restic disk-space failure

Restic 0.20.0 JSON commands now classify a disk-full failure from the
matching terminal stderr error. Earlier item messages and permission errors
with disk-related filenames do not qualify. Interruption and output-limit
checks run before storage classification. The UI gives localized low-space
guidance and retains the stable code in task and schedule history.

API initial run 70 PASS / 2 FAIL. Two restore staging cases hit the real
C: drive space gate before reaching their fault injection. Retesting only
the provider suite in the existing isolated D: temp root passed 8/8 with
the same assertions. The schedule regression confirms the failed run records
`BACKUP_STORAGE_LOW` and never starts retention. Web affected 33 PASS with
8/8 on the final schedule suite. API/Web typecheck, scoped lint and diff PASS.
Independent GPT-6.1 Sol High source review P1/P2/P3=0/0/0. Disk-full command
output was injected. No actual volume was filled and no Minecraft ran.

## Worlds & Backups V2 — tasks available during inventory errors

The local Tasks and History tab loads its operation queue and schedule
history independently of the Legacy LT backup inventory request. The queue
can display and cancel waiting work while inventory reads fail. QUEUE_FULL
now shows retry guidance in the selected interface language and preserves
the original error object and HTTP contract.

Web focused suites 31 PASS, Web typecheck, scoped ESLint and diff PASS.
The first run exposed an incomplete schedule mock and typed operation
fixture; both were corrected to the response contract. React exercised
cancellation during the inventory outage. Chrome at 360 px injected
only the inventory failure and verified that real Fastify returned 200
for both queue and schedule requests. Playwright 1 PASS, exit 0. Its
owned test listeners were stopped after the test passed. No Java started.

## Worlds & Backups V2 Phase 3 — Legacy LT retention by world

The old Legacy LT retention policy previously counted manual and automatic
backups together across the instance. It now counts verified automatic
backups by world UUID, preserving the existing count-or-age policy.
An automatic run only checks the world of the new successful backup.
Explicit runs apply the saved limits separately to each verified world.
Manual, pinned, transaction-referenced and unbound backups are preserved.
Previously created backups without durable UUID evidence remain readable
and are retained without migrating or inferring ownership from a world name.
The backup settings explain retention reasons in Chinese, English and Japanese.

API affected 60 PASS and final retention suite 19 PASS, including reopening
the JSON operation store. Web 3 PASS, API/Web typecheck, scoped ESLint and
diff PASS. Independent GPT-6.1 Sol High found 0 P1, 0 P2 and one fixture-only
P3 (UUID format), corrected with contract-shaped IDs and a reopen test.
Chrome/Fastify passed at 360/768/1440 using synthetic instances and verified
that all three manual backups remained visible through the list API.
Original locale/label failure traces were preserved; the corrected run is in
`test-results/legacy-retention-v2-verified-2026-11-27/`. The two owned test
listeners were stopped after the assertions passed because Playwright
teardown did not stop them automatically on this host. Runner exit 0.
No Java startup or user world/backup operations.

## Worlds & Backups V2 Phase 2 — offline restic beta

Backup settings now offers explicit recovery for uncertain automatic
restic snapshot cleanup. The Manager retains the affected world/repository
binding, checks repository structure using restic, and rechecks schedule
revision, authorization and instance scope before clearing the future
cleanup latch. It preserves the original unknown history. The review
itself does not delete snapshots or prune the repository.

API affected 47 PASS plus the route suite 6 PASS after adding its
admission check. Web 11 PASS, Contracts 35 PASS, API/Web typecheck,
scoped ESLint and diff PASS. Independent GPT-6.1 Sol High
P1/P2/P3=0/0/0. Pinned real restic passed an isolated lost-cleanup-result
scenario: it retained the unknown history, allowed future cleanup only
after verification, left the snapshot set unchanged during review, and
preserved both manual and unverified snapshots. No Java starts or
remaining engine directory. Evidence: `test-results/restic-scheduled-bPSCZ6/result.json`.

The live scheduler also recovers a claimed record whose operation link
failed to save. An exact waiting or running receipt is reattached before
the next slot is evaluated. A terminal result is recorded without replay
or inferred retention. The tested injected schedule-write failure left one
queued operation, consumed the next interval as BACKUP_SCHEDULE_OVERRUN,
then produced exactly one backup after the instance lease was released.
API 37 PASS, focused fault rerun PASS, API typecheck, scoped ESLint and
diff PASS. The filesystem test used an isolated Fake Minecraft adapter.
Independent GPT-6.1 Sol High review P1/P2/P3=0/0/0.

Schedule startup can recover a backup outcome if the claim was stored
but its operation ID was not. It looks up a single durable same-server
backup receipt by claim ID and exact automatic request fingerprint.
Successful restic recovery also requires the receipt's exact world UUID,
repository ID and directory identity. Unmatched claims remain interrupted.
Recovery projects the existing outcome and metrics without submitting
backup work or invoking retention. API 35 affected PASS, then four focused
JsonOperationStore reconstruction cases PASS, including request and restic
directory mismatches. API typecheck, scoped ESLint and diff PASS.
Independent GPT-6.1 Sol High P1/P2/P3=0/0/0.

Scheduled legacy and restic backups now share the instance FIFO used by
manual operations. Scheduled work rechecks world revision, registered
root, schedule revision and enablement before dispatch. Another due slot
records BACKUP_SCHEDULE_OVERRUN while the earlier run is waiting or active,
for both daily and interval plans. A stopped scheduler will not dispatch
its waiting requests, and restart does not replay interrupted claims.
Affected API 58 PASS, API typecheck, scoped ESLint and diff PASS.
Independent GPT-6.1 Sol High review P1/P2/P3=0/0/0.

Pinned restic with the real interval timer passed queueing behind a held
instance lease, completing two backups, reporting two missed slots and
applying retention. It preserved manual and unverified snapshots in the
isolated repository. No Java starts.
Evidence: `test-results/restic-scheduled-211W8B/result.json`.

Scheduled legacy backups can now attach the verified active world UUID
to offline timing results. The source directory is observed before copying
and checked around the catalog read after journal commit, under the existing
operation lease. Advisory measurements do not reassign legacy archives.
The page recommends an interval only for stopped-only
plans with at least five successful measured backups of the current
verified world. Older unscoped and stop/restart measurements are excluded
from that recommendation. Restic keeps its separate comparison.

API initially 54 PASS / 1 FAIL after the task projection returned the
intended UUID. The exact expectation was updated to include it. Final
affected API 55 PASS. Web 27 PASS, Contracts 35 PASS, API/Web typecheck
and scoped lint/diff PASS. Backup tests use isolated files and Fake runtime.
Independent GPT-6.1 Sol High review P1/P2/P3=0/0/1. The documented P3
preserves the normal catalog recovery reaction after backup commit.

Successful legacy backups now record elapsed monotonic time, bytes copied
and whether the server was running. The task queue displays duration and
copied size, and schedule history preserves both values when reconciling
a completed run after restart. Older records without measurements remain
readable. The interval recommendation still uses restic runs tied to the
same verified world and repository. Legacy history does not yet carry
that world identity evidence. Backup API 50 PASS, Web 26 PASS and Contracts
35 PASS. Tests used isolated filesystem data and Fake runtime. API/Web
typechecks, scoped ESLint and diff passed. The first Web typecheck caught
two unsupported Testing Library role options in the earlier response-loss
test. Anchored accessible names preserve the exact matching behavior.
The focused test passed again after that correction.
Independent GPT-6.1 Sol High source review P1/P2/P3=0/0/0.

Legacy and restic staging errors can open the Import world panel to check
the existing staged records. The list reloads on return to the panel even
when it was already visited. Unknown responses, quota and storage failures
have localized explanations. This navigation issues no new staging request.
Web 37 affected tests and the new cached-panel fault regression passed.
Web typecheck, scoped ESLint and diff passed. In real Chrome/Fastify, a
proxy dropped the successful legacy stage response. The page reported
the unknown outcome, reread the existing stage and kept the original world
active. Exactly one stage request reached the Manager. Manager closed
normally and did not attempt Java:
`<isolated-test-root>/worlds-v2-replacement-browser-qEp8sn/closed.json`.

Restic snapshot staging now checks scope, full snapshot ID, restore size,
entry count and actual free space before allocating an upload slot. When
writing starts, it rechecks the staging parent, repository and destination
capacity. Legacy backup staging also checks the manifest size against free
space before slot allocation. A rejected preflight leaves capacity available
for another attempt. A failure after creation retains the existing receipt.
Provider/service 9 PASS, two affected staging cases PASS, API typecheck,
scoped ESLint and diff PASS. Independent GPT-6.1 Sol High P1/P2/P3=0/0/0.
Chrome/Fastify with the pinned real restic
binary passed snapshot creation and restoration under a new world UUID
with the original world remaining active. The D: fixture shut down with
no Java attempts or restic leftovers:
`<isolated-test-root>/worlds-v2-replacement-browser-LY38fk/closed.json`.

Replacement now runs the post-publication fault hook before the catalog
store's existing mandatory post-publication proof. The executor no longer
repeats that proof immediately on return. Full before/after verification,
exact catalog invalidation and recovery remain required. API seven focused
cases passed, including target mutation after publication and both
publication interruption boundaries. Typecheck, scoped ESLint and diff
passed. Independent GPT-6.1 Sol High P1/P2/P3=0/0/0.

The first test run returned three `RESTORE_STORAGE_LOW` failures with
1.24 GiB free on C:. The original checks and retained artifacts remain.
The focused tests passed after redirecting their temporary data to the
approved D: isolation directory. The 515 MiB Chrome/Fastify diagnostic
then completed on that volume: admission to completion 70.01 s,
installed-file verification 31.77 s, explicit verification 22.75 s.
The prior C: observation was 76.28 s / 41.43 s / 22.70 s. Volumes differ,
so the comparison is observational. The 30 s performance gate remains
unpassed. Manager exited cleanly with no Java attempts or forced cleanup.
Evidence:
`test-results/large-restore-timing-768cdc4e-ad15-4a70-a952-e527043b3fa7/timings.json`,
`<isolated-test-root>/worlds-v2-replacement-browser-hkvcUw/closed.json`.

Explicit current-state verification now avoids the opening repeated
guard/source pass on first replacements with no generation or import
history. It still verifies full guard, preserved world, source and claim
between the two live observations, checks the scoped journal on both sides,
and keeps all settlement and recovery gates. A fault test mutates the guard
in the first live observation and confirms that proof fails and recovery
remains required. Affected API 39 PASS and the new fault case PASS. API
typecheck, scoped ESLint and diff PASS. Independent GPT-6.1 Sol High source
review P1/P2/P3=0/0/0.

A real Chrome/Fastify diagnostic on the 515 MiB synthetic fixture confirmed
replacement and the new active identity. Explicit verification took 22.70 s
in this run, compared with 33.86 s in the prior run. Admission to completed
operation took 76.28 s, including 41.43 s of installed-file verification.
This change affects the explicit verification leg. The large 30 s
performance gate remains unpassed. Manager and the owned test children
closed without forced cleanup or Java attempts. Evidence:
`test-results/large-restore-timing-2aca7831-064a-484f-ab5e-8bacb273a3e4/timings.json`,
`test-results/worlds-v2-replacement-browser-J8klPo/closed.json`.

First replacement now reuses the full initial installed-file proof between
the opening and closing journal reads. Later rechecks run one full installed
proof per journal bracket. The predecessor-history sequence is unchanged.
Catalog publication still verifies before and after its compare-and-swap,
and the recovery gate still requires explicit verification. Replacement
protection tests 60 PASS, API typecheck, scoped ESLint and diff PASS.
Independent GPT-6.1 Sol High source review P1/P2/P3=0/0/0.

The 515 MiB Chrome/Fastify diagnostic completed the whole legacy restore on a
synthetic world. HTTP 202 to operation completion took 76.58 s, including
41.58 s of installed-file verification. The explicit verification completed
in a further 33.86 s. The catalog was committed with the old UUID retired
and the new UUID present. The old world directory and its pinned
540,016,739 byte guard remained. The operation was
`succeeded / replacement-verified-recovery`. No Java attempts or forced
process cleanup. Evidence:
`test-results/large-restore-timing-7b4fc7bc-ebc9-4c0d-8a5e-c0f85a951253/timings.json`,
`test-results/worlds-v2-replacement-browser-jzWjLu/closed.json`.
The standard-size Chrome gate also passed
(`test-results/worlds-v2-replacement-browser-N5d9Ij/closed.json`).
The 515 MiB 30 s performance gate remains failed. This separate diagnostic
is functional evidence and does not replace that gate or real Minecraft
load/save acceptance for large worlds.

Backup staging uses a separate 2 GiB aggregate bound for legacy and restic
sources. The ZIP upload and extraction limits remain 128 and 512 MiB.
The private stage owner binds the source to its revision. Older receipts
keep the prior limit. File count, per-file and layout limits remain in place.
Both engines check available disk space against actual restore bytes.
The 515 MiB synthetic service fixture passed staging and readback after
reconstruction. API 149 PASS, then 64 affected PASS after the contract
correction, Contracts 35 PASS, API typecheck, scoped ESLint and diff PASS.
Independent GPT-6.1 Sol High initially found a P2 in the shared HTTP/Web
response cap. The schema now shares the backup bound with the service.
Delta review closed the P2, with P1/P2/P3=0/0/0.

The first large Chrome trial timed out in the 5 s visual assertion while
staging was in progress. After waiting for the actual stage response, a
second real Fastify/Chrome trial proved HTTP 200 with exact size and the
UI handoff. Trace timings were roughly 7.04 s for staging, 7.16 s for
replacement plan, and 7.00 s for replacement submission (HTTP 202).
Verification was still unavailable when the unchanged 30 s test expired.
The isolated Manager closed with zero Java attempts. The saved operation
ended as WORLD_REPLACEMENT_NOT_STARTED and had no replacement journal.
Large-world installation remains unverified. The tests retained both traces
under `test-results/large-legacy-restore-8850e632-575d-4a74-b07e-8aa316f30ee3`
and `test-results/large-legacy-restore-ceab17e1-f6b6-44d6-8737-f675490de921`.
The standard-size Chrome replacement regression passed on the corrected
candidate (`test-results/worlds-v2-replacement-browser-ZGnEbU/closed.json`).

World replacement now publishes running phases for protection backup,
installation staging, installation and installed-file verification. The
web panel shows these phases for its bound operation in Chinese, English
and Japanese. Verification remains gated by the existing terminal outcome.
API 3 focused cases, Web 19, API/Web typecheck, scoped ESLint and diff
passed. Independent GPT-6.1 Sol High source review found P1/P2/P3=0/0/0.

A separate diagnostic run used Chrome and real Fastify against a 515 MiB
synthetic backup. Relative to HTTP 202, guard preparation began at 8.7 s,
staging at 14.0 s, installation at 19.4 s and installed-file verification
at 34.4 s. The journal reached committed with
`replacement-identity-installed`. After 120 s of diagnostic observation
the operation was still verifying and the catalog head was pending. The
owned Manager closed without Java attempts and recorded the operation as
interrupted / recovery-required. The largest observed delay is now the
post-install proof, which repeatedly reads the installed tree, preserved
world, guard and claimed source. The original 30 s browser gate is still
failed. No timeout or assertion in that gate changed. Timing and trace:
`test-results/large-restore-timing-afb2c6c5-db1f-49fb-b919-010d6b183073`.
Close evidence: `test-results/worlds-v2-replacement-browser-Ozhlyv/closed.json`.

The next performance pass removed two duplicate reads from replacement
preflight and used adaptive buffers up to 1 MiB for tree hashing and copying.
Closing active-world checks and execution-time source, guard and installation
checks remain. The large Chrome retry measured 5.30 s for staging, 3.50 s
for replacement planning and 3.60 s for admission. These are observations
from individual runs, not benchmark guarantees. The unchanged 30 s test still
timed out before verification. Inspection after controlled shutdown found the
last checkpoint at `replacement-upload-claimed`, a retained guard staging
directory, no published guard and the original active path still present.
The transaction retained `recovery-required`. No Java was attempted.
Failure Trace: `test-results/large-legacy-restore-performance-71991116-0dc1-4f8a-b717-5d648984ee80`.
Manager evidence: `test-results/worlds-v2-replacement-browser-f9uXRJ/closed.json`.
Focus further diagnosis on guard preparation and transaction execution.

The affected API suite reported 248 PASS / 1 FAIL. The failing configuration
mutation fixture was tied to the removed second source read. Moving the
injection to the remaining read preserved the conflict assertion and passed
on focused rerun, as did the 515 MiB staging/readback case. API typecheck,
scoped ESLint and diff passed. Independent GPT-6.1 Sol High source review
reported P1/P2/P3=0/0/0. Standard-size Chrome replacement passed again on
the final code (`test-results/worlds-v2-replacement-browser-ruVBlh/closed.json`).

Protected world catalogs now reject new direct legacy restores before a
restore intent or directory swap. Queued requests are rechecked when starting.
Backup history still exposes supported legacy backups through guarded staging
and separate confirmation. Catalogs for other instances do not affect the
decision. Existing invalidated catalogs retain their inspection status.

API restore suite initially reported 62 PASS / 1 FAIL when it loaded the
Contracts build from before the new response field. After rebuilding
Contracts, the five API cases covering queued admission and the HTTP
boundary passed. Web 29 and the added stage-only case passed. Typecheck,
scoped ESLint and diff passed. Independent GPT-6.1 Sol High source review
reported P1/P2/P3=0/0/0 for the guard. Chrome with real Fastify rejected
direct restore, staged the same backup, confirmed replacement, and verified
a new active UUID plus retirement of the original UUID. This browser case
used synthetic data and did not start Java.
Shutdown evidence: `test-results/worlds-v2-replacement-browser-CM7VAe/closed.json`.

Tasks and history now shows restic snapshots for the selected world and
legacy LT backups for the selected instance in one chronological list.
Rows retain their engine-specific download and restore actions. Restic
query and export display state are scoped to the repository identity.
The legacy history remains available when restic is disconnected.

Restic snapshot rows now distinguish manual, scheduled and unverified
origin. A known origin requires matching tags and a succeeded LT receipt
for the exact snapshot ID, instance, logical world and repository. A tag
alone cannot establish origin. Retention still uses its own eligibility
checks. API 9, Web 5, Contracts 35, API/Web typechecks, focused lint and
diff passed. Independent GPT-6.1 Sol High review: P1/P2/P3=0/0/0.

Real restic and the isolated scheduler verified the automatic label and
the unknown fallback for native snapshots without LT receipts
(`test-results/restic-scheduled-xsxsSA/result.json`). Chrome with real
Fastify and restic verified the manual label alongside a legacy backup,
and rechecked ZIP export and restore staging. Cleanup evidence:
`test-results/worlds-v2-browser-cleanup-76e480ab-39d9-465b-a310-4f658fb288cc.json`.
Both runs used synthetic worlds and did not launch Java.

Chrome against real Fastify and restic created one snapshot and one
legacy backup, saw both in order, downloaded the restic ZIP and opened
its guarded restore preparation. The same run checked layout at all three widths.
It used a synthetic world and shut down without Java or restic leftovers
(`test-results/worlds-v2-browser-cleanup-defea4eb-92a3-489d-a844-2d5cd003c18e.json`).
The first independent review found one P3 where cached world data kept
restic creation controls visible after disconnect. The delta requires a
current connection and a Web regression checks the disconnected cache.
Affected Web suites passed 20 cases before the correction and 5 focused
cases passed after it. Web typecheck, scoped lint and diff passed. The
Web build passed with the existing bundle-size warning. Independent
GPT-6.1 Sol High re-review closed the P3 with P1/P2/P3=0/0/0.

The optional local restic panel accepts an existing absolute repository
directory and a session password. Set `MCSM_RESTIC_EXECUTABLE` to the
absolute path of the pinned Windows AMD64 v0.20.0 executable before starting
Manager. The engine runs from a private copy created from the verified bytes.
Initialize only an empty directory, or open an existing repository. Manager
checks the repository identity throughout the session. A restart requires a
new explicit connection and password. No repository password is persisted.

The local Vanilla 26.3 path creates restic snapshots under the existing
operation lock. It lists snapshots by logical world UUID, including read-only
history after a world is retired. Restoring stages the snapshot, then uses
the existing world replacement confirmation, pinned protection backup and
explicit verification. Consecutive same-slot replacements are supported
within the accepted history scope and the existing Vanilla import layout
and size limits. The legacy backup list and engine remain available. P7
remains STOPPED.

Restic can also restore a snapshot as a separate world. The stopped Vanilla
26.3 path accepts verified current and retired source identities, stages
within the existing restore limits, then uses the independent-import plan
and confirmation to allocate a fresh world identity. The active world stays
in place.

Chrome, Fastify and real restic passed snapshot creation, offline staging,
independent installation, and catalog readback of the new identity and
unchanged active identity. The fixture used synthetic files without Java
and reported normal shutdown (`test-results/worlds-v2-replacement-browser-cxTKiQ/closed.json`).
Failed browser traces were preserved: initial repository startup exceeded
the visible-state observation window, and the next attempt matched text
in both tab panels. The passing case waits for the real connection response
and checks the text in the visible Backup settings panel without extending
the test deadline. Focused API coverage checks retired-source admission,
stopped-instance policy and a revoked request. Independent GPT-6.1 Sol High
source review reported P1/P2/P3=0/0/0 for this flow.
Affected API tests passed 128 cases, Web passed 29 and Contracts passed 35.
API/Web typechecks, targeted ESLint and diff checks passed.

Same-slot in-place replacement now binds each new intent to its predecessor
and verifies the retained guards, approvals, uploads and physical identities
across the existing schema 13 chain. The latest explicitly verified outcome
can settle that exact group after Manager reconstruction. Mixed activation
history and repeated replacement of generated-origin worlds remain gated.
Failures before intent publication are classified as not started. An
ambiguous publication keeps recovery protection.

The two-replacement filesystem test passed with distinct identities, both
displaced worlds preserved, an older verification rejected and the latest
chain settled after OperationService reconstruction. Initial attempts to
combine initial fixture setup and the whole chain in one default 5-second
unit case timed out. A timing probe recorded first commit 1.646 s, first
settlement 2.187 s, second commit 4.309 s and reconstruction 4.321 s. The
fixture now establishes the predecessor before the separately bounded
second-operation test. The replacement/protection run passed 171 cases
before the final admission corrections. Six affected final cases passed,
including proven pre-intent rejection and ambiguous intent publication.
The affected Web run passed 14 tests. Independent GPT-6.1 Sol High closed
the orphan-recovery finding, with P1/P2/P3=0/0/0 for the source delta.

The combined Chrome/Fastify/restic acceptance remains FAIL at the
unchanged 30-second test deadline. Both attempts committed two replacement
journals with 15 checkpoints each. In both traces the first verification
returned HTTP 200 and the second verification request had no response
before the test ended. Traces remain in `test-results/restic-repeated-restore`
and `test-results/restic-repeated-restore-admission`. Both synthetic
Managers exited normally with no restic leftovers and no Java attempts
(`test-results/worlds-v2-replacement-browser-kw4UxD/closed.json` and
`test-results/worlds-v2-replacement-browser-L3phPy/closed.json`).

A retired same-slot restic snapshot can now be selected for in-place
restore. The provider keeps the snapshot bound to its original world ID;
the user separately confirms the current target revision. Other-slot
snapshots still require the separate-world flow. One focused API case
covered same-slot admission, different-slot refusal, stopped state and
authorization. Four Web cases, scoped lint, typechecks and diff passed.
Independent GPT-6.1 Sol High source review recorded P1/P2/P3=0/0/0.

Real Chrome, Fastify and restic restored one snapshot twice in 26.7 seconds
within the unchanged 30-second test case. The second restore selected the
original retired identity. Browser readback confirmed two distinct successor
IDs and two retired predecessors. The two committed journal records each
have 15 checkpoints. The same-case test of two backups followed by two
restores remains separate and still has its prior timeout evidence. In its
latest trace the second verification started 27.954 seconds after the
repository connection request, with both backup and staging cycles already
complete. That trace did not capture the second response. The historical-slot
fixture exited normally with zero Java attempts and zero restic leftovers
(`test-results/worlds-v2-replacement-browser-2iHwyh/closed.json`).

The replacement panel now refreshes the world catalog without also
invalidating immutable restic snapshot lists on every replacement event.
The focused Web regression passed. In the same two-backup/two-restore
scenario, snapshot list GETs dropped from 10 to 5. The second verification
returned HTTP 200 in 913 ms with a succeeded receipt, and the final catalog
read also returned 200 with the matching active ID and both older identities
retired. The DOM snapshot taken on failure contains the verified success
message. The unchanged 30-second Playwright assertion still timed out before
observing it. Retain FAIL for the combined scenario and preserve the trace
in `test-results/restic-repeated-catalog-only`. Manager shut down with zero
Java attempts and zero restic leftovers
(`test-results/worlds-v2-replacement-browser-Db9kf9/closed.json`).

Replacement status polling now reads recently started, non-waiting jobs
every 250 ms for the first ten seconds. Waiting and older jobs retain the
one-second interval, and reading stops at terminal status. The view still
requires the explicit verification response and a fresh catalog before
displaying success. The unchanged two-backup/two-restore Playwright case
passed on 2026-11-25. The runner reports 30.3 seconds including its test
overhead, with its 30-second test deadline unchanged. The retained run trace
is in `test-results/restic-repeated-prompt-state`. Both owned subprocesses
closed with zero forced fallbacks, and Manager recorded zero Java attempts
and zero restic leftovers
(`test-results/worlds-v2-replacement-browser-KN8J6X/closed.json`).
The two affected Web suites passed 12 tests, and Web typecheck, scoped
ESLint and diff checks passed.

The opt-in real Vanilla acceptance ran two restic backups and installed
both snapshots in succession from the original logical world. The second
restore selected that now-retired source ID. Both pinned guards matched
their respective displaced data. Fastify Manager was closed and rebuilt
inside the same Node process before second settlement. Startup held the
instance recovery lock and rejected a start request. Explicit verification
then settled the complete chain, and Minecraft loaded the final world,
saved, and stopped normally. Four owned Java launches completed, no Java
process remained, and the source JAR, original EULA and private registration
evidence matched their original hashes. The second restic snapshot wrote
11,733 bytes versus 201,952 for the first and named it as parent. The
isolated business report is `test-results/restic-world-6RuaKM/result.json`.

The separate-process run also passed on a new isolated copy. After the
second commit, the original Manager closed and an owned Node child rebuilt
Fastify from the same persisted instance. It observed `RECOVERY_REQUIRED`
for an early start, verified the latest replacement, confirmed the active ID
and closed with zero Java launch attempts. The parent observed distinct
process IDs and exit code 0, reopened Manager and finished the real
Minecraft load/save/stop check. The run ended with four normal Java cycles
and none live. Evidence is `test-results/restic-world-4e6uUU/result.json`
and `test-results/restic-world-4e6uUU/restart-result.json`. This was a
graceful process handoff. Abrupt interruption of this complete repeated
real-Minecraft sequence and mixed histories are separate checks.
Independent GPT-6.1 Sol High reviewed the Web polling and both real test
evidence scopes with P1/P2/P3=0/0/0.

Targeted interruption passed on a fresh Vanilla 26.3 fixture. The owned
verification process exited with code 91 after saving the latest successful
receipt and before the response or recovery lock release. Disk readback
found the latest receipt succeeded and its predecessor still interrupted.
A distinct successor process rejected an early launch, then explicitly
verified the chain and exited 0. The final world loaded and saved normally,
both pinned protection backups remained valid, and no Java child remained
after the four owned lifecycle cycles. Evidence:
`test-results/restic-world-idQLtf/result.json`,
`restart-interruption.json` and `restart-result.json` in that same fixture.
This covers process exit after receipt publication. World-move interruption,
partial file writes and power loss remain distinct checks.
Independent GPT-6.1 Sol High closed the source and saved-evidence reviews
with P1/P2/P3=0/0/0.

The second replacement was also interrupted after moving the old world
aside and persisting `replacement-old-world-preserved`, before installing
the staged world. The owned Manager exited 92 after three normal Java
cycles. A new Manager process used the same persisted fixture and rejected
both startup and replacement verification with `RECOVERY_REQUIRED`. It
closed normally with zero attempts to launch Java. Before and after the
reopen, the active slot was absent, the preserved and staged world
checksums matched their expected content, both pinned backup payloads
verified, and neither journal changed. No Java child remained. Evidence:
`test-results/restic-world-21Cpeg/move-result.json`, `move-interruption.json`
and `restart-result.json` in the same fixture. Independent GPT-6.1 Sol High
source and evidence reviews reported P1/P2/P3=0/0/0. The interrupt fixture
remains in its original inspection state. No rollback was performed.

The replacement panel now offers a read-only inspection of the interrupted
operation. At the supported pre-install checkpoint it verifies the preserved
world, staged tree, pinned guard, original control files and pending
catalog. It returns the protection backup ID, retains the original browser
receipt and leaves the instance gated. Other or changed evidence is rejected.
The first HTTP test reached deferred startup before Manager readiness and
returned 503. The fixture now waits for the normal recovery-readiness
promise and passed, including CSRF denial and staged-world tamper rejection.
The affected API coverage passed the new case and 60 protection cases,
Web passed 15, and Contracts passed 35. API/Web typechecks, scoped lint and
diff passed. Independent GPT-6.1 Sol High source review was P1/P2/P3=0/0/0.
The fresh Vanilla move-interruption run passed again with the new inspection
endpoint: it returned the exact previous world and guard IDs for the second
replacement, and a subsequent start was still blocked. Evidence:
`test-results/restic-world-4lkBr4/move-result.json` and its
`restart-result.json`. No rollback or replay occurred.

The trusted backend can now return the original directory object to the
vacant active slot at the supported pre-install interruption point. It
binds approval to the original world ID, name and protection backup, saves
a rollback-intent checkpoint before the move, then validates the original
directory identity and contents before recording the reverse move. Any
uncertain failure keeps recovery active. A second request does not replay
the rename. The replacement catalog and public recovery state are still
pending, so the reverse move is not exposed through HTTP or the browser.
The four affected tests passed, covering read-only inspection, reverse
move, a foreign active slot appearing after intent, and moved files with
an unsaved completion checkpoint followed by Manager reconstruction.
API typecheck and scoped lint passed. Independent GPT-6.1 Sol High source
review reported P1/P2/P3=0/0/0 for the physical move scope. Real Minecraft
and separate-process rollback acceptance remain open.

Backend rollback also restores the exact pre-replacement catalog bytes
after verifying the returned directory and protected source. It records a
catalog intent before publication and a completion checkpoint only after
readback. If the reverse move or catalog publication happened before its
completion checkpoint was saved, the backend can recognize the proven
result after reconstructing OperationService and record the missing
checkpoint without repeating the rename or rewriting the catalog. The
original operation remains interrupted and recovery remains required.
Six affected API cases passed, including both missing-checkpoint cases.
API typecheck, scoped ESLint and diff passed. Independent GPT-6.1 Sol High
catalog and reverse-move readback reviews reported P1/P2/P3=0/0/0.
Terminal rollback acceptance and API/UI wiring remain open.

The backend now records a terminal `rolled-back` transaction after
rechecking the returned world, restored catalog, protected copies and
scoped journal. Exactly four ordered rollback checkpoints are required.
The transaction remains in the journal and is excluded from the world
identity timeline, so it does not create a replacement identity. A test
persisted the terminal state and then dropped its acknowledgement. Manager
reconstruction retained recovery, and explicit re-observation found the
same terminal journal without rewriting it. A truncated checkpoint
sequence was rejected. Seven focused API cases and 151 affected journal,
protection and activation-head cases passed. API typecheck, scoped lint
and diff passed. Independent GPT-6.1 Sol High source review was 0/0/0.
The operation receipt still reads interrupted, and this backend step
does not release recovery or expose a rollback route.

The original operation can now persist a rollback receipt only after the
terminal journal and restored physical state are rechecked under the
owned instance and upload leases. The internal receipt records
`failed / rolled-back` with the original world ID and preserves the
original request fingerprint and idempotency key. Recovery causes still
project `interrupted / RECOVERY_REQUIRED` to callers. A save-then-throw
test proved that Manager reconstruction preserves the receipt and that
re-observation does not rewrite it. Two targeted API cases and 57 storage
and journal regressions passed. API typecheck, scoped ESLint and diff
passed. Independent GPT-6.1 Sol High source review was P1/P2/P3=0/0/0.
Recovery gate settlement, subsequent-restart admission and API/UI wiring
remain open.

Trusted backend rollback acceptance now removes only the original operation's
three recovery causes after exact receipt readback and a final physical and
catalog recheck. The original world ID becomes available again when no
independent recovery cause remains. Later replacement settlement will only
exclude retained rollback journals whose receipts have been verified in this
Manager. Tests passed with and without an unrelated instance recovery cause.
Manager reconstruction deliberately reestablishes recovery until the
persisted outcome is checked again. Four focused API cases, API typecheck
and scoped ESLint passed. Restart after legitimate changes to the restored
world and public HTTP/UI rollback remain open.
Independent GPT-6.1 Sol High reviewed scoped lock release and the
subsequent replacement proof changes with P1/P2/P3=0/0/0.

The durable rollback receipt now distinguishes a staged `rolled-back` result
from `rollback-verified`. Independent GPT-6.1 Sol High reviewed this receipt
change with P1/P2/P3=0/0/0. An internal reopen check consumes only the verified
receipt, checks the original world directory, controls, catalog and retained
protection, and permits compatible saved world contents. Three focused API
cases, API typecheck and scoped lint passed, including rejection of a
replacement directory and a staged receipt. Startup now runs this check
under the existing Manager recovery deadline. A failed proof leaves its
instance gated. Fastify with a fake runtime accepted an explicit Start
after restart and did not rewrite the rollback receipt, catalog, journal
or world. The first test returned HTTP 500 because its adapter fixture
lacked the lifecycle methods. The fixture was completed and the same
assertions passed. Independent GPT-6.1 Sol High approved the reopen proof
and startup integration, both P1/P2/P3=0/0/0. Separate-process real
Minecraft save/restart and public rollback remain open.

The first fresh real rollback run proved the pre-install interruption
and accepted rollback receipt, then received HTTP 409 `RECOVERY_REQUIRED`
on Start. The earlier committed replacement in the same slot still held
its own startup recovery cause. No Java spawn was attempted by the
rollback test worker. The first-run fixture and its original interruption
evidence are retained in `test-results/restic-world-NpV1Ef/`.

The subsequent bounded run explicitly verified that committed predecessor
using its existing confirmation endpoint. Vanilla booted, saved the
restored world and exited 0. The next Manager initially gated the accepted
rollback because Vanilla rewrote the comment timestamp in
`server.properties`. The file settings, catalog and active state bytes
matched their approved values. Reopening now permits only the observed
Vanilla timestamp change on the same file object. A setting change still
blocks reopening. The second Manager then loaded the same world UUID and
the exact saved `level.dat`, and Vanilla saved and stopped again with exit
0. The two Manager PIDs differ and no Java process remained. Evidence:
`test-results/restic-world-NpV1Ef/rollback-accepted.json` and
`rollback-reopened.json` in the same isolated fixture. Seven affected
API cases passed before the timestamp correction, with three focused
cases, API typecheck, scoped lint and diff passing after it. Independent
GPT-6.1 Sol High timestamp exception and separate-process evidence
reviews: P1/P2/P3=0/0/0.

The supported pre-install rollback now has a local API and a three-language
browser control. The user first inspects the interrupted operation, then
confirms restoring the original world. The API checks the original world
UUID, name and pinned guard in the same instance/upload lease. An explicit
same-request retry can resume a verified move or reconcile a missing
checkpoint. The page stores the exact approval across reload, reads the
original operation outcome and never retries a write automatically.
Eight affected API cases, 17 Web and 35 Contracts tests passed. API/Web
typechecks and scoped ESLint passed. Independent GPT-6.1 Sol High found two
P2 issues in the intent-before-rename and browser-resume paths. Both were
fixed and the independent re-review reported P1/P2/P3=0/0/0.

Chrome with actual Fastify and synthetic worlds verified rollback at
360/768/1440. It showed confirmation and the previous-world outcome,
checked the original active UUID and removed the acknowledged browser
receipt. Java was forbidden in this browser run. The first setup hit the
three-upload shared limit; the dedicated rollback fixture now stays within
that limit. The next attempt used an outdated translated label and timed
out before clicking the staged upload. The failure trace remains under
`test-results/worlds-v2-rollback-browser-2026-11-26-retry/`. Successful
screenshots are under
`test-results/worlds-v2-rollback-browser-2026-11-26-responsive/`.
Cleanup evidence:
`test-results/worlds-v2-browser-cleanup-03abee20-c10b-4671-858d-9e2db303b449.json`.
The normal replacement and explicit verification regression also passed
at all three widths. Its first run expected the generation controls on
the Import tab after the tab split. The test now checks those same
controls on the Worlds tab and then switches to Import. The original
failure traces remain in
`test-results/worlds-v2-replacement-browser-2026-11-26-regression/`.
The production workspace build passed with the existing Vite chunk-size
warning.
When a committed predecessor retains a separate startup recovery cause,
its existing independent confirmation is still required. The rollback
panel now submits the accepted rollback ID to find that predecessor. It
keeps the browser receipt until the explicit check succeeds. The server
binds the match to the original world UUID and current journal, and uses
the committed-replacement verifier to settle the predecessor. Mixed and
generated-origin rollback histories remain outside this acceptance.

The first combined predecessor integration test exceeded its existing
five-second test limit while also creating and rolling back the fixture.
Preparing that fixture in the suite setup kept the limits unchanged, and
two focused API cases passed. Web 17, Contracts 35, API/Web typechecks and
scoped lint passed. Independent GPT-6.1 Sol High found one UI P2 for early
acknowledgment. The correction keeps Done disabled until the explicit check
succeeds, and independent re-review reported P1/P2/P3=0/0/0.
Chrome at 360 px verified the explicit check and disabled Done with the
real Fastify API and synthetic data. The fixture has no committed
predecessor; the two-replacement API test covers that branch after
Manager reconstruction. No new Java lifecycle was run.
Browser cleanup:
`test-results/worlds-v2-browser-cleanup-ab9f8b1a-122a-4de0-8fee-2c3d7795525c.json`.

The Import panel can now find a pending predecessor after browser session
data is gone, using the accepted rollback receipt and journal from the
registered instance. Discovery requires an authenticated read and publishes
no receipts. The UI allows a read retry and displays a fresh candidate
after another Manager restart. Verification remains an explicit action.
Two API cases and 33 Web cases passed, including a sessionless browser
state, transient read failure and same-mount rediscovery. API/Web
typechecks, scoped ESLint and diff passed. Web typecheck first caught an
optional prop forwarded as explicit undefined; the default is now resolved
at the outer component. Independent Sol High review found two UI P3 issues,
both closed on re-review with P1/P2/P3=0/0/0.
Chrome with real Fastify passed discovery and explicit verification with
empty session storage and a two-replacement synthetic fixture. The
discovery endpoint returned no candidate after verification. Cleanup:
`test-results/worlds-v2-browser-cleanup-a14ef8cc-949b-4b67-bdd1-623f80f419e9.json`.
No Java lifecycle was run for this browser change.

Restic restore now checks the exact selected snapshot's native
`stats --mode restore-size` result before launching restore. Staging rejects
over 512 MiB or 10,000 entries under the existing import limits, and checks
available space on the staging volume. Missing or malformed size evidence
blocks restore. The existing post-restore layout, version and payload
verification still runs. Chrome/Fastify with pinned restic v0.20.0 passed
normal staging in the synthetic Vanilla fixture. Both test processes
closed without forced fallback
(`test-results/worlds-v2-browser-cleanup-49579d6f-b0c1-4db9-9ccf-31d728143f56.json`).
Independent GPT-6.1 Sol High reviewed this change with P1/P2/P3=0/0/0.

Restic snapshot rows now offer **Prepare ZIP export** and **Download world
ZIP**. Export uses the pinned restic binary and the existing Vanilla ZIP
path, secret-scan and integrity checks. It supports up to 2 GiB / 60,000
entries, including eligible retired-world snapshots, and uses one private
workspace per Manager. An abrupt interruption that leaves the workspace
requires inspection before the next export. No live world or backup
repository files are changed by export.

The initial review found two P2 issues in restart and shutdown cleanup.
After the fixed workspace and shutdown drain changes, independent GPT-6.1
Sol High recheck was P1/P2/P3=0/0/0. The affected API suites passed 40 tests,
Contracts 35, and Web locale 3. Focused lint and API/Web typechecks passed.
The workspace production build and whitespace checks passed. Vite retained
its bundle-size warning.
The combined Chrome/Fastify test downloaded and checked the ZIP, including
cross-instance refusal, and exercised restore staging, the schedule and
repository maintenance using real restic and synthetic world files.

Manager now drains restic work before removing the verified private engine
copy. It removes only its executable and the empty working directory.
Independent GPT-6.1 Sol High reviewed disposal with P1/P2/P3=0/0/0. The
combined browser test passed in 26.4 seconds without launching Minecraft.
`test-results/worlds-v2-replacement-browser-yLx4mN/closed.json` records
zero engine/export leftovers and zero Java attempts. Both owned children
closed without forced fallback
(`test-results/worlds-v2-browser-cleanup-847486ef-ed0c-4027-b02c-37ce39c4ac33.json`).

The independent execution review closed failed-stage cleanup and recorded
P1/P2/P3=0/0/1. The engine-copy disposal P3 is closed for graceful shutdown
by the later change above. The
independent bounded integration review closed browser JSON/headers, staging
cancellation and retired-snapshot visibility, with P1/P2/P3=0/0/0.
DPAPI remains out of the production path. Its original native test recorded
5/6 and an unchanged 5-second observation deadline
(`test-results/restic-dpapi.json`). An isolated timing probe succeeded for
protect (2,624 ms) and unprotect (2,732 ms), and rejected the other repository
(2,666 ms) and corrupt ciphertext (2,688 ms). The sequential calls explain
the observation failure. The PowerShell helper trust issue remains open.

The first protected HTTP run created both snapshots and preserved the updated
world in a pinned protection backup, then correctly refused to start before
explicit replacement verification (`test-results/restic-world-FIQXez/result.json`).
The subsequent run included verification and passed three real isolated Java
lifecycle cycles, including restored-world startup, save and normal stop
(`test-results/restic-world-8IfgBK/result.json`). Snapshot 2 used snapshot 1 as
its parent, with 11,698 packed bytes compared with 204,077 for the first.
The repeat after retired-world listing and cancellation changes passed
(`test-results/restic-world-cV3hO9/result.json`), including read-only listing
of both snapshots under the original UUID. Snapshot writes were 203,092 and
11,689 bytes. There was no live test Java at the end. The harness used actual local Fastify
routes via injection and a real Java process. Web tests separately exercised
the UI and HTTP client contract. Real Chrome and Fastify then passed
repository initialization, snapshot creation and staging up to the existing
replacement prompt at 360/768/1440 widths, using real restic and a synthetic
world with Java forbidden. Earlier browser failures and traces are retained:
list/write lock conflict (`test-results/restic-browser-first-failure`), HTTP
backup elapsed just over the unchanged 5-second UI assertion window
(`test-results/restic-browser-second-failure`), and the test fixture's three
preloaded ZIPs exhausting the intended staging quota
(`test-results/restic-browser-staging-quota-fixture`). The passing fixture
cleanup is `test-results/worlds-v2-browser-cleanup-1ceb5644-0f0c-4e9a-9043-5808e7b8210b.json`.
No release-level full regression is claimed.

## Worlds & Backups V2 Phase 3 — interval scheduling started

The existing scheduler now offers 15, 30, 60 and 120 minutes or a
custom 1–1440 minute interval alongside the daily schedule. Existing daily
records remain compatible and new schedules default to disabled. The
persisted interval cursor advances past missed slots without a backlog.
A still-running scheduled backup produces `BACKUP_SCHEDULE_OVERRUN` and
keeps its operation record. A restic plan pins the repository and its local
directory identity plus the logical world UUID. It runs only when that
repository is connected for the session and the target instance is stopped.
There is no fallback to the legacy engine. Scheduled runs persist the
monotonic backup duration and the restic byte counts. The page recommends an
interval only after five comparable successful runs, based on the longest
of the latest ten multiplied by 1.5 and rounded up to a minute.

After an interval gap, the scheduler records a single skipped history row
with the number of missed slots and the last missed slot's local time.
An exact-boundary return still dispatches the current slot once. An
off-boundary return records missed slots and waits for the next due slot.
Changing the backup engine, world or repository starts a new interval
anchor. Tasks and history shows the localized skip count and the
overrun reason.

The two affected API suites passed 25 cases, Web passed 23, and Contracts
passed 35. Typechecks, scoped ESLint and diff passed. Independent Sol High
reported P1/P2/P3=0/0/0. The isolated Windows run with pinned restic
recorded two missed intervals and verified there were only two actual
scheduled backups across the run. Retention and repository verification passed.
Evidence: `test-results/restic-scheduled-VuDRjP/result.json`. No Java ran.

Daily schedules now aggregate missed local calendar dates as well. Existing
schedules establish their first observable eligible date on upgrade. The
record keeps the consumed date for each time zone and excludes days when
the schedule was disabled. DST gaps are recorded as missed, and a repeated
wall-clock minute cannot submit a second operation. API schedule and route
tests passed 27 cases. Independent GPT-6.1 Sol High review: P1/P2/P3=0/0/0.
API typecheck, scoped lint and diff passed. The isolated Windows daily
run used the actual scheduler timer and pinned restic with an injected
clock. It reported two missed dates, submitted two real backups over
the complete run, and passed retention and full repository verification
with no Java launches (`test-results/restic-scheduled-AdguDu/result.json`).

Independent GPT-6.1 Sol High reviewed the interval and repository-binding
changes with no findings. Chrome saved a 30-minute restic plan with its
world and repository binding through real HTTP and Fastify
(`test-results/worlds-v2-browser-cleanup-1b62b86c-c7a0-4c4f-a3dc-487516fb10c2.json`).
The actual 15-second scheduler timer dispatched one due backup with a
synthetic Vanilla fixture and real restic, recorded 4,182 ms and published a
snapshot tagged automatic. No Java lifecycle action ran
(`test-results/restic-scheduled-CqbhBZ/result.json`).

Manual restic backups now use an opt-in FIFO in the existing instance
operation lock. Each instance can wait on five backups. A sixth gets
`QUEUE_FULL`. The Backups page lists and cancels waiting jobs. The dispatch
checks the original logical world and revision and respects the instance
recovery gate. A Manager restart marks jobs that were still waiting as
interrupted without replay or a new recovery cause. Scheduled backups
continue to skip overruns instead of joining the manual queue. Legacy and
world-changing endpoints still use their existing admission behavior.

The queue, scheduler, lifecycle admission and operation store regression
passed 40 tests. A real Chrome/Fastify run created a snapshot, queued and
cancelled a second request, and proceeded to the guarded restore prompt
(`test-results/worlds-v2-browser-cleanup-33c96c0f-67de-4fc0-a909-5ace79336d39.json`).
The isolated actual scheduler still dispatches one automatic restic snapshot
(`test-results/restic-scheduled-n4ncYn/result.json`). Independent GPT-6.1 Sol
High verified the shutdown and queue-error fixes with no open findings in
the manual backup queue scope.

The restic schedule now offers opt-in retention of 1–100 verified automatic
snapshots for its bound world. Cleanup runs only after a successful new
automatic backup and uses exact snapshot IDs matched to their durable LT
operation results. Manual, pinned, unverified and other-world snapshots are
kept. Unconsumed staging blocks cleanup, and an uncertain outcome blocks
further automatic cleanup without stopping scheduled backups. Independent
GPT-6.1 Sol High found no open P1/P2/P3 in this scope. The isolated real
restic run removed exactly one old automatic snapshot, retained manual and
unverified snapshots and passed the repository check
(`test-results/restic-scheduled-fBTsx3/result.json`).

The connected repository now offers separately confirmed space reclamation.
LT holds a repository-wide maintenance reservation across native prune and
the subsequent integrity check. Restic's native lock remains enabled.
Maintenance does not change Minecraft state, world files or snapshot IDs.
LT records an inspection marker before dispatch. An interrupted or failed
operation keeps the marker across Manager restart, and the explicit full
data check can clear it. The prune and full check commands each have a
24-hour ceiling. A run that exceeds the ceiling remains inspection-required.
The isolated Windows restic run reclaimed 262,962 bytes from the repository
data tree, preserved all remaining snapshot IDs, and passed full data
verification (`test-results/restic-scheduled-PSGwTp/result.json`). The
interruption/reopen/recheck path passed a focused fixture. Independent
GPT-6.1 Sol High closed the maintenance timeout and error-code findings
with P1/P2/P3=0/0/0 for this slice.

Manual restic backups, independent world imports, activation and replacement
now share the same per-server FIFO and five waiting slots. Worlds and Backups
show the shared queue and allow cancellation before dispatch. Queued world
changes recheck their original approval and world revision under the instance
lock. Restart marks undispatched requests interrupted without replaying them
or creating a world recovery lock. Started operations retain their existing
journal-based recovery paths.

The first API run reported 237 passes and one failed restart assertion. The
corrected queue and affected restart tests passed 54 cases, and both queued
import integration cases passed on the updated source. The affected Web suite
passed 52 cases. Chrome at 360/768/1440 exercised the shared queue with real
restic and an isolated synthetic world, including cancellation and cleanup
(`test-results/worlds-v2-browser-cleanup-1e3410d8-c27d-4616-892e-df6a57740384.json`).
Independent GPT-6.1 Sol High closed the restart-classification P2 and reported
P1/P2/P3=0/0/0 within that reviewed queue scope.

World archive now joins the same FIFO. The Worlds page permits archive
submission while another operation owns the instance, provided the Vanilla
capability, ownership and recovery checks permit it. Dispatch revalidates
the original session, world ID, revision and stop consent before the existing
protected archive transaction. A cancelled or undispatched archive can be
dismissed and requires fresh confirmation for a new request.

Archive and queue API tests passed 50 cases. The 3-case queue suite passed
again after adding an explicit undispatched archive restart assertion. Web
passed 19 cases, and affected typecheck, lint and diff checks passed. GPT-6.1
Sol High identified the initial busy-instance UI blocker and closed it after
the scoped eligibility fix. The archive source review ended at P1/P2/P3=0/0/0.
This archive change has no new real Minecraft or browser acceptance run.

Ordinary legacy backup restore now joins the same FIFO. Restore previews
bind the registered root, target directory identity, world revision and
verified backup checksum. Dispatch rechecks the original approval and session;
a same-name replacement directory with identical bytes still invalidates
approval. The existing guard, journal, and explicit recovery owner checks
remain in force. A waiting restore can be cancelled and a new request
requires a fresh confirmation. Explicit rollback retains its existing
recovery-owner execution path.

Restore and queue API tests passed 65 cases, including unchanged target,
same-bytes directory replacement and session revocation at dispatch. Web
passed 20 affected cases and a subsequent focused cancellation test. Affected
typecheck and lint passed. Independent GPT-6.1 Sol High reported
P1/P2/P3=0/0/0 for this source delta.

Chrome and real Fastify passed the legacy restore queue at 360 px. The
isolated synthetic fixture held an ordinary backup, queued a restore,
cancelled it, then required fresh confirmation before queuing again.
The synthetic region marker remained unchanged until the backup released
the instance; dispatch restored the saved marker with no Java attempts. Cleanup:
`test-results/worlds-v2-browser-cleanup-b4adf621-f9d8-4b64-9312-00bac8e1c6a0.json`.

A new isolated real Vanilla 26.3 run also queued an ordinary legacy
restore behind a held backup. The world stayed unchanged while waiting,
then restored byte-for-byte and retained the pre-restore guard payload.
The restored world loaded, saved and stopped. Three owned Java
starts finished and no Java remained. Evidence:
`test-results/restic-world-MODvEe/result.json`.
Post-stop inspection confirmed the guard manifest remains pinned, its
checksum matches the committed checkpoint and its entire payload matches
the manifest (`test-results/restic-world-MODvEe/queued-restore-guard-check.json`).

The follow-up read of the same isolated fixture returned
`inspection-required / identity-unverified` from the V2 world catalog.
The legacy restore swaps the directory object, while the previous V2
catalog binding still points to the old object. The legacy restore and
Java load evidence pass. Combined legacy-restore-to-restic compatibility
is open. The gate requires transaction and backup identity evidence
before publishing a new or preserved logical identity.

The supported Vanilla 26.3 V2 restore path now also accepts legacy
world-set backups. Backup history offers staging, then opens the existing
Import panel with the registered instance's validated upload selected.
The user confirms an independent import or a replacement. Stage validates
backup ownership and bytes, exact server version, stopped state and the
existing import limits. It changes no live world. Direct legacy restore
remains behind an explicit disclosure and retains the preceding caveat.

Restore staging now validates the registered world or legacy source
under the existing instance and staging locks before allocating a
private slot. An unknown legacy backup ID or running instance rejects
without consuming quota. Successful preparation still creates the owner
and lifecycle records before writing any payload. A failure during copy
retains the existing failed-staging evidence. Upload, restic and focused
legacy staging API tests passed 72 cases. API typecheck, scoped lint
and diff passed. Independent GPT-6.1 Sol High review: P1/P2/P3=0/0/0.
Both Chrome flows passed on the revised staging service: legacy backup
to verified V2 replacement and real restic snapshot/export/restore
staging. Both used synthetic worlds. Cleanup:
`test-results/worlds-v2-browser-cleanup-480bb2f6-5409-4823-aa3f-75e480953822.json`
and `test-results/worlds-v2-browser-cleanup-e244155d-d312-4003-815f-072e0cc54ebf.json`.

Chrome with real Fastify and synthetic files verified staging, unchanged
identity before confirmation, replacement, and a ready catalog with a new
active UUID and retired original. Cleanup evidence:
`test-results/worlds-v2-browser-cleanup-23acc5ba-c931-40b4-85cc-67eec26f5bc4.json`.
API restore suite 62 and focused staging 1 passed, Web 31 passed,
API/Web typechecks, scoped lint and diff passed. Independent GPT-6.1 Sol
High source review: P1/P2/P3=0/0/0.

Isolated real Vanilla 26.3 and pinned restic also passed the V2 legacy
restore. Staging changed no active files. Replacement restored exact
legacy bytes and published a new world UUID. A snapshot captured before
replacement remained under the original retired UUID, and a new restic
snapshot appeared only under the new UUID. Three owned Java starts
closed with no live process, including load, save and stop of the restored
world. Evidence: `test-results/restic-world-y8mZIo/result.json`.

The ordinary manual world-set backup form now uses the shared FIFO as
well. It binds the registered root, world name, directory identity and
`level.dat` revision at admission and rejects a changed target before the
existing backup transaction. A missing `level.dat` is recorded explicitly
so remaining world files can still be backed up. Waiting backups may be
cancelled. Automatic schedules keep their skip-on-conflict behavior, and
private snapshots retain their previous admission path.

Backup and queue API tests passed 28 cases on the final target logic.
Route admission, authentication and schedule regression passed 26 cases.
Web passed 12 tests, and affected typecheck, lint and diff checks passed.
Independent GPT-6.1 Sol High closed the missing-metadata P2 and reported
P1/P2/P3=0/0/0 for this queue delta. No new real browser or Minecraft
acceptance has run for the ordinary manual backup queue.

New-world preparation now uses the shared FIFO. Waiting requests bind
the original approval, registered root and current world directory, and
revalidate before dispatch. Cancelled preparation can be dismissed in the
form. The 26.3 generation launch remains a separately authorised operation;
committed preparation still exposes a protected outcome until generation is
settled.

The affected API run returned 88 passes and one failure from a new test
that incorrectly expected a public success for committed 26.3 preparation.
After correcting it to assert the committed record, pending-generation
state and retained recovery lock, both queued preparation cases passed.
The 3-case queue suite passed with an undispatched preparation restart
assertion. Web passed 10 cases. API and Web typecheck, affected ESLint and
diff checks passed. Independent GPT-6.1 Sol High reported
P1/P2/P3=0/0/0 for the source changes. Real Minecraft and browser acceptance
for the new queue path remain unrun.

Legacy ZIP import and switch now joins the shared FIFO. Preview can run
while an independent instance operation owns the lock, provided the upload
lease is available. A waiting import captures the original root and current
directory identity, then rechecks the confirmation, session and staged
upload revision before claiming it. Cancellation and pre-dispatch rejection
do not create a recovery transaction or consume the staging upload. Explicit
recovery retains its existing owner-only entry point.

API import and queue tests passed 53 cases, and the 3-case queue suite
passed again with a legacy import restart assertion. Web passed 18 cases.
Affected typechecks, ESLint and diff checks passed. The independent
GPT-6.1 Sol High source review reported P1/P2/P3=0/0/0. No real Minecraft
or browser run has exercised this queue path yet.

## Worlds & Backups V2 — four-tab local workspace

Both existing local navigation entries now open the same workspace.
`/worlds` defaults to Worlds and `/backups` defaults to Tasks and history.
Import and switch controls live under Import world. The restic connection
and maintenance, schedules, and retention live under Backup settings.
Visited tabs retain drafts and in-progress confirmations until the selected
instance changes. Tabs support keyboard navigation and keep the server
query parameter. The tab labels follow the English, Chinese and Japanese
preferences and use the existing light and dark theme tokens. Embedded
legacy form strings still need translation. Online backup remains unavailable.

Initial browser attempts identified ambiguous hidden-panel text,
duplicate React keys on the queue and restore history on data refresh, and
an imprecise theme selector. Original traces are retained in
`test-results/restic-browser`, `test-results/worlds-workspace-browser` and
`test-results/worlds-workspace-browser-verified` respectively.

Chrome then passed against real Fastify and restic with synthetic Vanilla
worlds and Java forbidden. It exercised all four tabs at 360/768/1440,
restic snapshot creation and queue cancellation, preservation of the staged
restore prompt across tabs, schedule save, repository maintenance, and
switching language and theme. Cleanup evidence:
`test-results/worlds-v2-browser-cleanup-863c48dc-f5fb-466a-b79d-16da1e0f6e1a.json`.
The four affected Web suites passed 25 tests, and the final workspace suite
passed 13 cases including keyboard navigation and retained draft. Web
typecheck, build, affected ESLint and diff checks passed. This is workspace
integration evidence. Whole V2 acceptance remains in progress.

World inventory, manual backup, legacy backup history and ZIP export,
automatic scheduling, and retention controls now use the shared
Chinese/English/Japanese resources. The UI keeps world names, seeds, IDs
and backend codes verbatim. English file counts pluralize; counts, sizes
and backup timestamps use the current language. A Web regression switches
from Chinese to English and Japanese with a backup draft in place.

The initial static-key scan flagged a valid plural-only key. The checker
now accepts plural resources only for a call with a count option and all
English plural categories present. The inventory, backup and locale suites
passed 23 cases. The schedule/retention batch initially had one obsolete
English state assertion in the Chinese UI; the corrected retention test
checks the localized partial state and original inspection code, and all
three retention cases passed on rerun. Web typecheck, build, affected ESLint
and diff checks passed. At this checkpoint, legacy import, archive and
explicit restore dialogs still had untranslated text.

The localized ZIP export passed real Chrome/Fastify downloads at
360/768/1440 using synthetic backups. The old Playwright webServer harness
left its two owned listeners running after the assertions, so they were
closed by verified PID. The fixture now uses the existing owned-child
harness with graceful API shutdown. All three widths passed again and
both children closed with zero forced fallbacks
(`test-results/worlds-v2-browser-cleanup-e30e183e-5cc9-4a9a-91aa-bd395470bdc1.json`).
No Minecraft process or user world was used.

Legacy import, staging, archive, restore and explicit rollback now use the
same Chinese, English and Japanese messages as the four-tab workspace.
Changing language preserves confirmation fields, selected files, consent,
and operation receipts. User data and backend identifiers remain verbatim.
The first affected Web run reported 59 passes and one missing version-label
assertion. Restoring that label in all locales brought the final Web run to
60/60. The localized restore confirmation test retained the world name and
consent on switching to Japanese with no request sent.

Six real Chrome/Fastify cases passed at 360/768/1440 with synthetic worlds,
covering staged upload, deliberate discard, guarded legacy import and its
persisted upload state. The 360px import case kept confirmation and consent
while switching to Japanese. The fixture uses the owned-child harness and
both subprocesses closed with zero forced fallbacks
(`test-results/worlds-v2-browser-cleanup-08ca047b-d5e5-448b-a2da-5e92c8cdcb83.json`).
This does not revalidate Java lifecycle, hot backup or the final V2 Gate.

Tasks and history now shows the current world/backup task, the five-slot
waiting queue and up to twenty recent outcomes for the selected registered
instance. Restic tasks show duration and transferred bytes when available.
Inspection-required, cancelled and restart-interrupted outcomes remain
visible after reload. The old restic queue response remains items-only.

The first queue test run had one overly strict nested error matcher.
Independent GPT-6.1 Sol High also found a P2 where raw queued or running
generation receipts were dropped before projecting their recovery state.
After applying the public projection first, the queue and protected receipt
API suites passed 49 cases. Web passed 18 cases, and contracts build,
affected typechecks, ESLint and diff checks passed. Independent delta review
closed the P2 with P1/P2/P3=0/0/0.

Real Chrome/Fastify/restic passed the task history reload, cancellation,
completed snapshot, second-instance isolation and unknown-instance 404
checks. Both isolated subprocesses closed without forced fallback
(`test-results/worlds-v2-browser-cleanup-1d2ce154-330a-4e13-9302-272a5c183df7.json`).
The fixture used synthetic worlds without starting Java.

## Worlds & Backups V2 Phase 1 — BETA / PARTIAL PASS

The new-world preview now uses the existing Beta eligibility checks before
offering creation. A running 26.3 generation instance remains preview-only.
The actual write still rechecks eligibility under the instance operation lock.
The page explains an unavailable plan in Chinese, English and Japanese.
The focused HTTP fixture exercised both stopped and running states without
changing the world or invoking the runtime.

The user's Beta authorization supersedes the earlier Phase 1 deferral. The
normal local UI exposes the protected ZIP import, replacement and activation
flows. Local Managers with configured authentication enable experimental
generation preparation, dispatch, first managed start/stop and explicit stop
settlement. The new flow is for a stopped Vanilla 26.3 instance with one
eligible original world and no retained instance transaction history. Other
create profiles and legacy journal identity validation keep the legacy path.
The three-language Worlds notice identifies the Beta scope. The UI disables
new generation target reads without the required sign-in and profile.

Session, CSRF, Origin, idempotency, file identity, pins and physical recovery
checks remain. Incomplete evidence does not release the affected instance's
lock. Affected active-world mutations on that instance remain gated; unrelated
instances keep their existing per-instance availability.

Targeted authenticated API 5/5 PASS (including explicit settlement), legacy
recovery 1/1 PASS, recovery scope 5/5 PASS, affected Web 51/51 PASS. API/Web
typecheck, scoped lint and diff passed. Chrome with real React/Fastify and the
synthetic replacement fixture passed 360/768/1440, with no Java and no forced
cleanup (`test-results/worlds-v2-beta-browser`, cleanup
`worlds-v2-browser-cleanup-c24de4e1-c618-4bd6-b190-609150d4e7a4.json`).
The API run used Vitest with no timeout override; the earlier settlement
timeout is retained. Independent GPT-6.1 Sol High source/evidence review
reported P1/P2/P3=0/0/0 for this Beta scope.

Authenticated production browser-to-Java generation across the whole
lifecycle, broader compatibility and final diagnostics remain open. Phase 1
is not Final PASS. Phase 2 resumes without waiting for those follow-ups.
The restic DPAPI candidate still has an unclosed system-helper trust finding
and a separate native timeout. The Windows host's system-directory helper
was observed present, non-reparse and Authenticode-valid; that observation
does not yet bind the production launcher. P7 remains STOPPED.

## Earlier Worlds & Backups V2 Phase 1 deferral and Phase 2 start

The user asked to skip Phase 1. Its Final Gate remains incomplete and the
existing local replacement/recovery evidence is retained. The new authenticated
first-managed-stop settlement contract, API and Web controls remain in the
working tree. Production generation dispatch is still disabled. The affected
Web tests passed 14/14 and API/Web typecheck, scoped lint and diff passed. The
first full HTTP settlement fixture failed the unchanged 5-second test limit
(`test-results/world-generation-managed-settlement-http.json`), so dynamic
approval of this endpoint remains open. Its static backend review had
P1/P2/P3=0/0/0. No corresponding production code was switched on.

Phase 2 pinned the official restic Windows AMD64 release v0.20.0.
The upstream archive SHA-256 is
`bba9061c3dce081701ab353ec8cb73a78be73b71a538aad560f2d1067602b7fe`.
The verified extracted executable is 40,002,560 bytes, SHA-256
`2683eb2b061f11568b9132ac0242f183ba4b3a0ed7630f1186a57e889c82a0e2`.
The BSD-2-Clause license is retained in `docs/third-party/restic/LICENSE`.
The archive and executable are in ignored test results only.
The verified CLI initialized a disposable local repository, produced one
snapshot, and verified a staged 27-byte restore with exact content match
(`test-results/restic-offline-dqrYIo/result.json`, exit 0). No Minecraft or
existing backup was touched. This is an engine smoke check, not a Minecraft
backup or restoration acceptance.

Independent GPT-6.1 Sol High review found one P2 in the initial standalone
probe: a file-hash check followed by pathname-based execution did not bind
the verified executable. Executable dispatch was removed from product code.
The product candidate only inspects release identity and the follow-up scope
review was P1/P2/P3=0/0/0. The ignored isolated CLI smoke retains its separate
scope. Production execution still requires protected executable/path binding,
repository identity and credentials, and the existing stopped-world/restore
transaction integration. No backup provider routing or hot backup was enabled.

The Phase 2 result reader now requires a successful restic exit, exactly one
terminal backup summary and one full snapshot ID with the expected operation
tag. It maps repository and credential failures to stable codes and rejects
partial/cancelled jobs, dry runs, excluded items, ambiguous snapshots and
unsafe statistics without exposing raw CLI output. Dedicated tests passed
25/25 and API typecheck, scoped lint and diff passed. The released Windows
binary also exercised this reader during a fresh isolated backup/restore:
one file, 27 processed bytes, 705 packed bytes and an exact verified restore
(`test-results/restic-offline-yQftfl/result.json`, exit 0). The reader is not
an execution or restore authority. A future caller must prove local repository
identity and validate the stopped world and staged restore independently.

Independent GPT-6.1 Sol High review found one P3: the pinned release always
emits both byte counters, so a missing field must not produce zero. Both
counters are now mandatory, and uncertain integrity errors require recovery.
The delta review closed the finding (P1/P2/P3=0/0/0). Final tests passed
27/27 (`test-results/restic-backup-result.json`, exit 0); the repeated actual
restic round-trip passed with verified 27 processed and 704 packed bytes
(`test-results/restic-offline-aqi3Rd/result.json`, exit 0).

The repository identity observer now checks the approved storage boundary,
rejects overlap with protected roots, and binds the canonical directory,
directory/file identities, encrypted config checksum and decrypted repository
ID. It rejects a same-byte config replacement before invoking its trusted
reader and rechecks the physical binding after the read. This remains a
read-only observation; the caller must hold repository ownership, verify the
local volume and supply a successful protected `cat config` invocation.
The binding and result suites passed 33/33 (exit 0,
`test-results/restic-repository-binding.json`). A verified real restic
fixture kept the repository binding stable across snapshot and restore
(`test-results/restic-offline-pqVveL/result.json`, exit 0). API typecheck,
scoped lint and diff passed. Independent GPT-6.1 Sol High review reported
P1/P2/P3=0/0/0 for the read-only scope. Provisioning, credential storage
and protected production launching remain open.

## Local Manager replacement and recovery entry

The ordinary local Manager now registers the protected replacement executor
and verifies admitted generated-world settlements at startup. The shared
Manager lock, existing local API/authentication guards, approval fields,
idempotency keys and exact recovery evidence remain in use. Mock composition
and new-world generation dispatch retain their prior behavior.

Chrome against actual React and Fastify passed the replacement and explicit
verification flow at 360, 768 and 1440px (3/3, exit 0). The isolated synthetic
fixture forbids Java dispatch. Both owned service processes closed with zero
forced cleanup (`test-results/worlds-v2-browser-cleanup-641b1bbf-6667-450c-a804-df4ecfe6fc30.json`).
Run with `node node_modules/@playwright/test/cli.js test --config tests/e2e/worlds-v2-replacement.playwright.config.ts`.

The actual local `main.ts` also reopened the previously accepted Vanilla 26.3
mixed-history fixture. The API exposed the exact active replacement and return
operation, enabled activation/mutations and returned 400 for an invalid
replacement approval. The smoke probe performed no world operation. The
Manager exited normally with code 0 and no signal. Evidence:
`test-results/worlds-v2-generation-real-7e56a6b4-bbdd-4b05-aad8-ba41e397f229/production-entry-16276.json`.
The smoke used the preexisting local compatibility profile. The affected
authenticated route tests separately passed 7/7 (exit 0), covering session,
CSRF, Origin, revocation/expiry, authenticated replacement settlement and
generation without credentials (`test-results/worlds-v2-production-auth-guards.json`).
API typecheck, scoped lint and diff passed. Independent GPT-6.1 Sol High
source and evidence reviews reported P1/P2/P3=0/0/0. The production probe
verified startup, projections, malformed approval rejection and normal close;
it did not submit a valid replacement or exercise authenticated main startup.

Production replacement and historical recovery now have an entry-point smoke
check. Fresh authenticated generation through the production entry and whole
Phase 1 acceptance remain open. P7 remains STOPPED.

## Mixed replacement and activation on isolated Vanilla 26.3

The owned fixture `test-results/worlds-v2-generation-real-7e56a6b4-bbdd-4b05-aad8-ba41e397f229` passed
real world generation and ordinary managed start/stop (`result.json`, exit 0).
Three baseline Java children closed normally. The authorized source was
hash-checked and left unchanged. The settled candidate then passed independent
initial catalog publication (`settlement-finalize-15968.json`) and replacement
from the fixture's pinned original-world ZIP via Fastify
(`settlement-mixed-prepare-4504.json`). The displaced generated world's tree
was preserved with its original checksum.

The first independent switch attempt failed before mutation. Source review
identified that the harness could select the retired UUID sharing the same level name
(`settlement-mixed-switch-7100.json`, exit 1). Five terminal projections had
already been verified, no activation was submitted, and no Minecraft launched.
The corrected harness selects a present entry and verifies the final slot
and return guard (`settlement-mixed-switch-19228.json`, exit 0). No product
source or acceptance deadline changed between the two candidate manifests.
The replacement, original activation and return left a committed
`[13, 15, 11]` sequence. The retired UUID's activation plan was rejected.

Independent startup succeeded before and after the Java save
(`settlement-mixed-recover-1084.json` and `settlement-mixed-recover-22384.json`,
exit 0). Each check exposed seven generation/transition terminal projections,
retained raw receipt file witnesses and preserved the active slot and world
contents. The isolated lifecycle between the two reopens
(`settlement-mixed-lifecycle-22360.json`, exit 0) launched one owned Java
child. It loaded the replacement, wrote changed `level.dat`, and exited
normally with code 0 and no signal. Transition journals, original world and
prior receipt witnesses were unchanged. No Java process remained afterward.
Output retains ten WARN events and one ERROR event from Windows host
diagnostics, including Perflib 009. The business PASS does not validate host
performance counters or strict diagnostics.

Current evidence manifest:
`test-results/worlds-v2-settlement-candidate-b88d4160-2346-4107-891b-a9fd06b7d638.json`.
All 219 hashes match. Independent GPT-6.1 Sol High evidence review
reported P1/P2/P3=0/0/0 for this business scope and confirmed lineage, live
world/save/exit, raw receipts and logs. The original blocked report contains
only ERR_ASSERTION and cannot independently localize the early failure.
Node syntax, scoped ESLint and diff checks passed. The real runner uses
explicit test-only composition; production route availability, browser
verification and Phase 1 Final Gate remain open. P7 stays STOPPED.

## Activation after a generation replacement

The Windows Fake-runtime round-trip now also reconstructs Manager after
returning to the replacement world. It exercises schema13 replacement →
schema15 activation → schema11 activation, rejects the displaced UUID, and
checks the latest departure checksum, predecessor, pinned guard and unchanged
raw receipts. No Minecraft startup was dispatched. Independent GPT-6.1 Sol
High delta review reported P1/P2/P3=0/0/0 for the test and for awaiting both
independent read-only verifiers in the installed replacement check.

The single-switch timing baseline passed (1 test, exit 0). From HTTP
acceptance, journal commit was at 6,987 ms, catalog publication started at
7,309 ms and finished at 8,948 ms, and terminal storage completed at 9,580 ms.
The expanded round-trip remains FAIL (1 test, exit 1): all final business and
restart assertions ran successfully after diagnostic observation, but the
replacement and both activations missed the original API visibility deadline.
Replacement terminal storage was measured at 9,977 ms and the failed terminal
observation at 10,010 ms. Both activations had committed their journals while
the operation endpoint still reported `running`. Reports are
`test-results/world-generation-replacement-activation-stage-times.json` and
`test-results/world-generation-replacement-activation-return.json`.
API typecheck, targeted ESLint and `git diff --check` passed. Phase 1 Final Gate
remains blocked; the API timing and real cross-process/Vanilla checks remain open.

The follow-up timing run captured the first and return activations' catalog
publication at 9,232 ms and 9,545 ms, terminal receipt storage at 10,019 ms
and 10,399 ms, and API observation at 10,074 ms and 10,440 ms. The round-trip
still failed the original 10-second waits
(`test-results/world-generation-replacement-activation-return-stage-times.json`).
Parallelizing the three immutable tree reads in the activation's post-commit
checks also failed, with terminal storage at 10,105 ms and 10,952 ms
(`test-results/world-generation-replacement-activation-return-parallel-trees.json`).
This does not isolate the internal cost of final history proof and operation
publication. Both current-session timing optimizations were reverted because
neither demonstrated an improvement at the deadline. The earlier mixed
history proof implementation, diagnostic measurements, assertions and reports
remain. The independent Sol High reviewer found no P1/P2/P3 for the measurement
and parallel read deltas. No real Java process or production route was exercised.

The next activation candidate removed a redundant post-commit intent-only
read by requiring the exact committed journal record in the stopped-state
check. Publication now requires that the server-scoped final scan itself
contains that exact record and consumes the observed scan unchanged. The
bracketing journal read, source receipt, physical checks and recovery path
remain. Ten interruption and publication corruption cases passed (exit 0,
`test-results/world-activation-exact-final-scan-faults.json`), with API
typecheck, targeted ESLint and diff checks all exiting zero. Independent
GPT-6.1 Sol High delta review reported P1/P2/P3=0/0/0.

The exact-scan candidate's round-trip still failed (exit 1,
`test-results/world-generation-replacement-activation-return-exact-scan.json`).
Replacement terminal storage completed at 9,621 ms and the first activation
was visible through the API at 9,904 ms. On the return activation, the journal
committed at 8,492 ms and catalog publication finished at 9,914 ms. At the
10,000 ms deadline the API still reported `running`. Terminal storage completed
at 10,749 ms and the API observed it at 10,765 ms. The business and same-process
reconstruction assertions completed during the diagnostic observation. The
stricter scan check is retained for integrity, with no timing PASS claimed.

An additional one-shot fault changes only the final scan's returned checksum
while leaving the persisted checkpoint bytes alone. Publication fails closed,
the head remains pending and no lifecycle command is dispatched. The targeted
suite including this case passed 11/11 (106 unselected, exit 0,
`test-results/world-activation-exact-final-scan-all-faults.json`). Independent
GPT-6.1 Sol High delta review reported P1/P2/P3=0/0/0. The earlier name filter
selected zero cases and is excluded from passing evidence.

The follow-up profile distinguished catalog readback from operation storage.
On the return activation, catalog readback took 753 ms (9,960–10,713 ms from
acceptance); the two receipt writes took 6 ms and 4 ms. The measured run
failed the original deadline, with the API observing the terminal operation
at 10,766 ms. Evidence:
`test-results/world-generation-replacement-activation-return-readback-profile.json`.
The combined published catalog verification now leaves the middle revision
read to the immediately following full catalog list, which must match the
same revision and active UUID. Both world directory/level checks, the outer
metadata fence and standalone resolve verification remain. The two final
fence rebinding cases passed (exit 0,
`test-results/world-activation-published-catalog-combined-fence.json`).
API typecheck, scoped ESLint and diff passed. The independent GPT-6.1 Sol High
reviews of the profiling and source delta each reported P1/P2/P3=0/0/0.

After consolidation, catalog readback took 488 ms on the first activation and
518 ms on return, compared with 704 ms and 753 ms in the previous run.
The full timing gate still failed (exit 1). Both activations had committed
their journals and published their catalog by the deadline but were visible
through the API only at 10,322 ms and 10,313 ms. The replacement receipt was
saved at 9,639 ms. The identity, historical receipt and Manager reconstruction
assertions completed in the diagnostic observation. Evidence:
`test-results/world-generation-replacement-activation-combined-catalog-readback.json`.
The consolidated reader is retained. The next timing investigation should
distinguish execution preflight, journal checkpoints and guard verification
before commit, rather than rerunning the unchanged candidate or changing the
operation timeout. No Minecraft or separate Manager process was exercised.

The pre-commit profile measured about 4.2 seconds from acceptance to intent
persistence on each switch (4,316 ms and 4,203 ms). The return then reached
guard verification at 6,311 ms and journal commit at 8,651 ms. The operation
receipt reached the API at 10,683 ms. This failed the existing deadline
(`test-results/world-generation-replacement-activation-precommit-profile.json`).
The activation preflight now combines the catalog head audit and the
source/target binding read when its observed generation history exactly
matches the latest transaction scan. It still verifies that same journal
prefix, directory identities, expected catalog revision and retained
protection. Unmatched and legacy history use the original checks. Independent
GPT-6.1 Sol High reviews of the timing and source deltas reported P1/P2/P3=0/0/0.
API typecheck, scoped ESLint and diff checks passed.

The focused metadata-rebinding suite now also exercises the audited binding
pair: 3 passed, 0 failed, 315 unselected, exit 0
(`test-results/world-activation-combined-head-binding-fences.json`).
In the mixed round-trip, intent persistence improved to 3,511 ms and
3,800 ms. The first activation reached the operation API at 9,425 ms. The
return's catalog publication finished at 9,420 ms, but its readback finished
at 10,029 ms and the API observed the terminal state at 10,091 ms. Replacement
terminal storage completed at 9,808 ms. The strict test still failed (exit 1,
`test-results/world-generation-replacement-activation-combined-head-binding.json`);
the original deadline, raw receipts and failed evidence remain. Real
cross-process mixed-history acceptance and the isolated Java run remain open.

Historical replacement validation now acquires the detached generation seed
from the same fresh catalog read that checks the early durable history head.
The later head audit, scoped journal comparison and protection rechecks run
unchanged. API typecheck, scoped ESLint and diff passed. Independent GPT-6.1
Sol High source review reported P1/P2/P3=0/0/0.
The strict mixed round-trip passed (1 test, exit 0, 317 unselected,
`test-results/world-generation-replacement-activation-audited-seed.json`).
Replacement terminal storage completed at 9,707 ms. The first and return
activation were visible through the API at 9,271 ms and 9,714 ms. The unchanged
10-second deadline now has measured passing evidence. This run used isolated
files and a Fake runtime, with Manager reconstruction in the same process.

The mixed round-trip also passed with an independent Node reopen after the
return switch (1 test, exit 0, 317 unselected,
`test-results/world-generation-replacement-activation-cross-process.json`).
The child was confined to the synthetic temp fixture, used a distinct PID and
observed the exact replacement UUID as active and the return operation as
succeeded. Both child and parent checked that the raw stored receipts were
unchanged. No runtime dispatch was attempted. Replacement terminal storage
completed at 9,921 ms, and activation terminal observations were at 9,380 ms
and 9,709 ms, within the original per-operation deadline. Independent
GPT-6.1 Sol High review found a missing Fake revalidation method (one P2)
before execution; adding the read-only registration-root check closed it
with final P1/P2/P3=0/0/0. This establishes independent Manager process
recovery on isolated files with Fake runtime. Mixed-history Vanilla 26.3
start/save/stop and reopen on the current candidate remain unverified.

The opted-in mixed path now accepts a single first schema13 replacement
followed by activations. It uses the unified ordered journal, chooses target
evidence from the latest departure or the original generation guard, and
refuses a displaced UUID. The activation executor and startup observer recheck
the replacement's preserved tree, pinned guard, approval copies, retained
upload claim and installed object. Mixed startup uses the replacement-aware
birth audit for ordinary imports and the existing generation admission fence.

The first isolated Fastify test switched successfully from the replacement to
the original world, but restart retained the gate when the ordinary birth
auditor treated the replacement as an independent import. Its report is
`test-results/world-generation-replacement-activation-startup-first.json`.
After the auditor was corrected, the test observed both operation projections,
raw receipts unchanged and library mutations available on restart. The
activation still missed the original 10-second operation deadline, so the
test returned FAIL in
`test-results/world-generation-replacement-activation-startup.json`.
The additional observation window diagnoses the terminal result and does not
waive the operation deadline. No runtime start was dispatched.

Parallel read-only verification of the replacement guard and approval
shortened the checked path while awaiting both readers before proceeding.
The same mixed operation and restart then passed within the original
deadlines (`world-generation-replacement-activation-parallel-read.json`).
Independent GPT-6.1 Sol High source and evidence review returned
P1/P2/P3=0/0/0. The evidence covers a same-process Manager reconstruction
with Fastify, actual isolated files and Fake runtime.

A follow-up lineage regression found two legacy selector failures caused
by applying the mixed event decoder to an already ordered legacy descriptor.
Both failure results remain in
`world-generation-replacement-activation-lineage-regression.json`. Reading the
ordered descriptors directly preserves legacy selection and keeps the mixed
decoder at mixed-history admission. The four lineage/journal suites then
passed all 131 tests (`world-generation-replacement-activation-lineage-final.json`).
The corresponding mixed end-to-end rerun passed its restart, receipt and
world assertions after observing both operations complete. The replacement
itself was still running at 10 seconds in that run, with journal committed
and checkpoint `replacement-identity-installed`, so the final candidate's
timed test is FAIL (`world-generation-replacement-activation-final.json`).
The earlier timing PASS applies to the preceding source candidate. Phase 1
Final Gate remains open for stable operation timing, the return into the
replacement, alternate replacement ordering, separate processes, real Vanilla
and production UI.

## Startup settlement after the first generation replacement

With both generation settlement and replacement explicitly enabled, startup
now routes a first committed schema13 replacement to its dedicated physical
observer. It binds the replacement and any committed independent imports to
the original generation admission and the exact original receipts. The former
generation record stays retired, and the replacement UUID becomes active.
Only the verified operation causes and the matching replacement cause can
be cleared. The raw receipts stay on disk.

Review found that the same-name replacement was bypassing the original active
slot file-object check. Recovery now matches both checksum and object identity
against the generation admission and applies the final metadata fence.
Independent GPT-6.1 Sol High re-review returned P1/P2/P3=0/0/0. The first
integration run reached the library view but failed in a detail-route fixture
assertion. Its report is preserved as
`test-results/world-generation-replacement-startup-first.json`.

The next run passed every recovery assertion: clean startup projected the
replacement and reopened library mutations, a same-byte active slot rebind
retained the gate, and damage to the retained original world also blocked
recovery. In all cases the raw operation receipts and slot bytes were preserved.
The test still failed at its original 10-second replacement operation deadline
(`test-results/world-generation-replacement-startup-slot-bound.json`).

Catalog publication now returns the verified write-readback revision and file
identity to the replacement owner and checks both again after the installed-file
proof. The post-publication generation history check uses one fenced read
snapshot. Independent Sol High static review returned P1/P2/P3=0/0/0. This
change keeps the final proof and the original time bound.

The revised candidate passed the full replacement-and-startup scenario within
the unchanged operation deadline
(`test-results/world-generation-replacement-startup-publication.json`, 1 PASS).
Six selected legacy replacement and original generation startup cases also
passed (`world-generation-replacement-startup-regression.json`).
Both runs used isolated files and a fake runtime. API typecheck, scoped ESLint
and diff checks passed. Mixed replacement-plus-activation histories, separate
process acceptance for replacement, and production API/UI remain open.

## First replacement of a generated world

The opt-in replacement workflow preserves the original world's UUID and
directory. Read-only current-state verification checks that directory against
the immutable generation binding and the pinned generation guard. It checks
the guard again alongside the replacement protection, approval snapshots and
retained source. The generated world being replaced keeps its historical UUID
as a retired entry. The replacement receives a distinct UUID.

The first three HTTP attempts missed the 10-second operation deadline. The
diagnostic and fenced attempts had reached a committed journal and
`replacement-identity-installed` while the API still reported `running`.
Their reports remain in `test-results` as
`world-generation-first-replacement-live-proof.json`,
`world-generation-first-replacement-diagnostic.json` and
`world-generation-first-replacement-fenced.json`. The follow-up diagnostic
checks the same deadline and would still fail if its additional observation
window were needed. It succeeded (1 PASS, 314 unselected) in
`world-generation-first-replacement-terminal-diagnostic.json`.

The passing case used Fastify with a fake runtime and isolated actual files.
It verified the replacement and the original-world guard, then changed the
retained original world's bytes and observed rejection of both a proof recheck
and a newly acquired proof. Raw operation records were unchanged. No Minecraft
was launched. API typecheck, scoped ESLint and diff passed. Independent
GPT-6.1 Sol High static review returned P1/P2/P3=0/0/0 for the physical proof and
the metadata read optimization.

Four affected existing replacement tests passed (106 unselected). They cover
preserved original data and pinned protection, retained import evidence,
legitimate post-replacement saves and late journal/target drift.
Report: `test-results/world-generation-first-replacement-legacy-regression.json`.

The generation startup consumer still needs to bind this replacement proof to
the original generation admission and atomically settle the exact recovery
causes. Mixed follow-on replacements/activations, independent-process real
acceptance and production API/UI remain pending. Phase 1 Final Gate is open.

## Generation activation terminal timing and replacement lineage

The activation executor now shares one fenced, read-only generation metadata
snapshot across the final published pair check and catalog listing. Both world
directories and their level data remain fresh reads. The final active-slot and
journal comparisons still run. The legacy verification path is unchanged.

The import-to-original scenario passed with its original 10-second operation
wait, and Manager reconstruction retained the resulting `[10, 15]` history
(`test-results/world-generation-import-first-original-published-snapshot.json`).
Both earlier timeout reports remain. Three follow-up regressions passed,
covering the existing round trip and equal-byte catalog rebinding during both
pair-only and published verification (`test-results/world-generation-published-activation-snapshot-regression.json`).
Independent GPT-6.1 Sol High review of the snapshot change returned P1/P2/P3=0/0/0.

The journal projector now verifies schema15 source references across both
activation-first and replacement-first histories against the two authenticated
genesis directory bindings. It rejects missing or mismatched genesis, the wrong
parent and reuse of the generation source after a later departure. It retains
the original journal objects for digest comparison. The three affected journal
and projection suites passed 106 tests, including six new mixed-history cases
(`test-results/worlds-v2-generation-mixed-replacement-lineage.json`). API
typecheck, scoped ESLint and diff passed. Independent GPT-6.1 Sol High
structural review returned P1/P2/P3=0/0/0. This evidence is structural. The
mixed replacement writer and startup recovery still require live and retained
guard evidence. The first replacement of a generated active world must also
verify the unchanged original world against its generation guard, rather than
requiring an independent import receipt for that retained directory. Phase 1
Final Gate remains open.

## Independent import before the first world switch

An opted-in settled generation instance can reconstruct a committed independent
import even with no activation head. The recovery path verifies the generated
active UUID from genesis and checks both the checksum and file-object identity
of the active slot against historical admission. It still verifies the imported
directory, retained upload, journal, receipts and exact recovery causes.
An equal-byte rebinding of the active slot retains the recovery gate.

The local API exercised import, restart, the first activation into the imported
world, and a second restart. The first activation is schema10 and binds the
committed import as its source. The final active UUID and both operation
projections match the imported world. The original operation receipts remained
unchanged. Two focused cases passed with a fake runtime and isolated filesystem
(`test-results/world-generation-first-switch-to-import.json`). The earlier
preflight-only run also passed both cases. No Minecraft was launched.

Switching from the imported world to the original world for the first time
now uses the verified generation protection proof when no departure exists.
The latest departure guard still takes precedence when present. The two new
source and revision checks received independent Sol High static review at
P1/P2/P3=0/0/0. Dynamic verification remains open. The first run timed out
while the operation was running. The diagnostic run, using the same 10-second
deadline, committed the journal and catalog head but reached the result receipt
write at approximately 10.017 seconds after acceptance. Neither run observed a
terminal success before its deadline. Both reports remain in `test-results`
under `world-generation-import-first-then-original.json` and
`world-generation-import-first-original-fenced.json`. Typecheck, scoped ESLint
and diff checks passed. Phase 1 Final Gate remains open.

On the latest source, the affected regression suite passed 4 selected tests
with 309 unselected (`test-results/world-generation-headless-and-headed-import-regression.json`):
first activation to an import and restart, equal-byte slot rebind refusal,
import after activation and restart, and catalog-pair rebind refusal. The
isolated test runtime did not launch Minecraft. The two timeout reports above
still apply to the separate subsequent switch to the original world.

## Generated world with an independent import

An opted-in instance that already has a committed generation-origin activation
now verifies its committed schema9 import receipts together with its activation
history on startup. The dedicated consumer binds the import journal, original
operation receipt, retained upload and installed directory to the exact recovery
cause. The generic import reconciler leaves this history to the dedicated
consumer. Operation projection is in memory and preserves the original receipts.

The first API integration failed after `independent-world-installed` with
`recovery-required`. The schema8 catalog reader was requiring detail payloads
on two intent checkpoints whose writer deliberately emits none. The reader now
checks their actual shape and independently verifies the workspace, installed
directory and recorded checksums. Both failure reports are retained in
`test-results/world-generation-headed-mixed-import-first.json` and
`test-results/world-generation-headed-mixed-import-diagnostic.json`. The same
upload, import, Manager reconstruction and subsequent activation-plan workflow
passed after the correction (`world-generation-headed-mixed-import-recovery.json`).
GPT-6.1 Sol High static reviews returned P1/P2/P3=0/0/0 for recovery routing and
for checkpoint validation. The final selected suite reported 6 PASS, 0 FAIL,
304 unselected in `test-results/world-generation-headed-mixed-import-final.json`.
It verifies the two-switch regression, import and reboot, withholding activation
and terminal status after tampering with the retained upload, catalog rebind,
late journal issue and other-instance isolation. Both mixed cases retain raw
operation records and dispatch zero Minecraft launches. The Manager
reconstruction uses Fastify with a fake runtime and real isolated filesystem;
no separate process or live Java was run for this mixed chain. API typecheck,
scoped ESLint and diff checks exited 0.

Imports before the first activation, replacement in this history, and mixed
history independent-process/production UI acceptance remain open. The next
startup case needs to verify the generated active slot against historical
admission when the journal contains a committed import but no activation head.

## Durable activation head process interruption

Frozen candidate `9e124eb6-ad4d-449b-bff1-edf4fb349d39` (219 files) exercised
the next activation in the owned `worlds-v2-generation-real-de4cbbe9-1b84-4bfd-96b7-d8c2e114ab21`
fixture. The API wrote the sequence-3 schema11 transaction and published its
committed catalog head. The dedicated acceptance runner exited its Manager
process (PID 21776, exit 86) before operation result persistence. Its synced
`activation-head-crash.json` marker binds the candidate, transaction, head,
active slot, preexisting receipts and both world inventories. The raw receipt
was verified as `running` with a null result at the interruption boundary.

The parent checked that the first PID had exited. A distinct Manager (PID 708)
then completed recovery, as recorded in `settlement-recover-crash-708.json`.
All seven projected operations succeeded, including the interrupted activation
with the correct target UUID. The crash receipt remained unchanged on disk,
as did all 11 receipt witnesses, the active slot and both world trees. An
unrelated recovery cause was rejected. Both processes reported zero Minecraft
launches. This proves the specified process-exit boundary and independent
recovery. Abrupt power loss and other interruption boundaries were outside
this run. Independent GPT-6.1 Sol High source and evidence reviews returned
P1/P2/P3=0/0/0 after adding cross-boundary world checksum verification.

The latest product candidate also passed five selected legacy guarded
round-trip and exact-history recovery tests (0 failed, 111 unselected), report
`test-results/worlds-v2-activation-legacy-bound-pair-compat.json`. The original
broader 213 PASS / 1 FAIL report is retained. Runner syntax, scoped ESLint and
diff checks passed. Phase 1 Final Gate remains open for mixed histories and
normal production API/UI availability. These runs do not mount the production
generation routes or cover world replacement combined with activation history.

## Generated-world return activation

The opted-in local API uses the original generation guard for the first switch
and the latest verified departure guard for a return. Directory identity and
content checks remain tied to the approved revision. Unrelated journal updates
no longer invalidate the generation source, while local or unattributable issues
remain blocking. The catalog pair reader reuses generation metadata only within
one read cycle, checks both directories again and runs the final file fence.
An equal-byte catalog rebind at the fence withdraws the affected instance's
settlement projection. Independent GPT-6.1 Sol High static review closed that
P2 and returned P1/P2/P3=0/0/0.

Fake-runtime API verification with real filesystem data passed the two switches
and same-process Manager reconstruction once. A repeat on the reviewed source
passed the catalog rebind, unrelated-instance and late local journal cases
(3 PASS), but the round trip exceeded its unchanged 10-second operation wait
(1 FAIL). On that run, catalog-head publication completed 9.279 seconds after
acceptance. Result receipt persistence had not started by the deadline.
Reports remain under `test-results/world-generation-activation-api-reviewed.json`,
`test-results/world-generation-activation-api-terminal-timing.json` and
`test-results/world-generation-activation-api-paired-snapshot-final.json`.
API typecheck, scoped ESLint and diff checks passed. The earlier missing import
that caused typecheck and fixture setup to fail was corrected.

The real acceptance runner supports a fresh, explicitly frozen managed candidate
and a `switch-generated` mode. It verifies the first departure's protection,
the return operation and successor linkage without launching Minecraft during
the switch. A separate `recover-successor` process can verify either active
world after the switch. Independent static runner review P1/P2/P3=0/0/0.

Candidate `79acf136-8edd-4640-ac5b-820cc74511fa` ran on fresh Vanilla 26.3
fixture `worlds-v2-generation-real-de4cbbe9-1b84-4bfd-96b7-d8c2e114ab21`.
`result.json` records three successful managed Java launches, normal exit,
unchanged source, and no access to the original world. Independent reports
`settlement-finalize-2928.json` and `settlement-switch-original-6924.json`
passed. `settlement-switch-generated-21696.json` records a successful API
return with a committed schema11 successor and verified protection, followed
by `ERR_ASSERTION` in final runner verification. The original result remains
BLOCKED and the return was not repeated. `settlement-recover-successor-7264.json`
passed independent startup with six projected operations. The returned world
then loaded and saved in `settlement-lifecycle-10956.json` (one owned Java
launch, exit 0 and changed `level.dat`). A separate process passed after that
save in `settlement-recover-successor-15000.json`: all six projections,
unchanged preexisting receipt objects and active slot, and unrelated recovery
cause rejected. No Java processes remained. Later runner-only diagnostics mark
the final verification stage without changing assertions or this candidate's
recorded results.

Independent evidence audit traced the return runner's final assertion to the
old library reader's pinned revision. The runner now verifies the final catalog
through the Manager instance that performed the mutation. Candidate
`ada42860-4661-4f0f-af8e-4ec227d1c67f` passed the amended read-only startup check
in `settlement-recover-successor-18300.json` with six terminal projections,
unchanged slot and receipt witnesses, and zero Minecraft launches. Sol High
runner and evidence re-sign P1/P2/P3=0/0/0. This verifies the amended check on
reopen. The original return runner report still records its failure.

The final source delta obtains both activation bindings from one fenced
generation catalog read, preserving directory checks and ordinary legacy
reads. `test-results/world-generation-activation-api-bound-pair.json` records
4 PASS, 0 FAIL, 304 unselected with the original 10-second polling deadline;
API typecheck, scoped ESLint and diff checks exited 0. Independent static
Sol High delta P1/P2/P3=0/0/0. The new binding delta has fake-runtime and real
filesystem coverage. The frozen real Java runs precede this final source delta.

Phase 1 Final Gate remains open. The separate process crash check is recorded
above. Mixed histories and normal production API/UI availability remain pending.

## Generation successor startup recovery

With explicit settlement recovery enabled, Manager startup now verifies the
committed generation and activation chain, projects its result in memory, and
releases only the corresponding recovery causes. Original operation receipts
remain unchanged. The committed head can determine the activation result after
a crash that left a running receipt, and file witnesses support the full journal
record limit without retaining one open descriptor per receipt.

Candidate f141d4c5-a721-444d-914b-fa212243cfa7 passed independent-process Manager
startup. Report settlement-recover-successor-15000.json records five successful
API projections, rejection of an unrelated recovery cause, unchanged active
slot and original receipts, and zero Minecraft launches. Fourteen focused
tests passed, including file fencing beyond 32 switches and late receipt drift.
API typecheck, scoped lint and diff checks passed. Independent Sol High static
re-sign returned P1/P2/P3=0/0/0 after two findings were corrected.
Three focused initial recovery regressions also passed. A runner-only change
added separate before/after checksums for the inactive generated world and
confirmed both world trees unchanged on candidate 41da37fb-853f-4551-9cf2-7bcb1bfc9ad9,
report settlement-recover-successor-19900.json. The earlier product candidate
and its execution evidence received independent review at P1/P2/P3=0/0/0.

The exercised chain contains one completed switch back to the original world.
Real crash timing, mixed histories, a controlled switch back to the generated
world followed by save and restart, and public API/UI completion remain open.
Phase 1 remains in progress.

## Combined successor recovery evidence (2026-11-20)

A dedicated lease-bound inspection now binds the current activation observation
to historical admission at the same catalog revision. It rereads both proofs,
checks the world inventory, and fences the current slot and configuration plus
the original admission and receipt files before returning. On the isolated
headed fixture, candidate 6b973790-a6eb-4833-8198-49f6e990b3b3 passed a repeat
inspection and rejected revoked authorization. The report is
settlement-inspect-generation-history-14040.json. Nine existing operation files
and the active slot stayed intact. Minecraft launches: zero.
Independent GPT-6.1 Sol High static review returned P1/P2/P3=0/0/0 for the
combined read-only proof.

The operation consumer still needs to bind successor receipts and journal
ownership to the startup cause set before projecting results or releasing it.
The inspector performs no such release. Phase 1 remains in progress.

## Generation successor historical admission (2026-11-20)

The headed catalog can now verify the existing admission against the original
settlement, initial publication and completion, immutable genesis, protection
guard and four original operation records. The historical slot checksum is
checked against the issuer evidence. The successor slot is observed separately.
The final read fence covers the admission file and the original receipts.
The initial settlement path retains its requirement for the original active slot.

The independent Node fixture passed the combined successor and admission
inspection on candidate 53c84e51-681d-4f1e-b48c-5c27b474f043 in
settlement-inspect-generation-history-12932.json. A mismatched catalog revision
was rejected, the current slot and nine preexisting receipt files stayed intact,
and the run recorded zero Minecraft launches. A separate test confirmed that a
committed successor without durable admission is rejected. Twenty publication
and admission tests passed. Independent Sol High static review P1/P2/P3=0/0/0.

The startup release consumer remains pending. It must recheck this admission
together with the successor filesystem proof, bind the activation receipts to
the committed journal head, and clear only the verified recovery causes.
Additional successor-specific drift cases and return-switch acceptance remain open.

## Generation successor filesystem inspection (2026-11-20)

The dedicated read-only observer now checks a committed generation activation
history, the selected slot and configuration, the registered Vanilla 26.3
profile, and current world trees. Inactive worlds use their latest verified
departure checksum when available. The original import recovery entry retains
its existing evidence scope. Eleven selected import-history regression cases
passed, as did API typecheck and scoped lint.

The isolated headed fixture passed in an independent Node process on candidate
06dc29fd-c1a6-4184-9fae-643da542c46e. The report
settlement-inspect-generation-history-9704.json confirms unchanged active slot,
nine original receipt witnesses, both world trees and registration. The run
recorded zero Minecraft launches and did not invoke a recovery consumer.
Independent Sol High static review closed the runner initialization finding
at P1/P2/P3=0/0/0 after the read-only mode stopped initializing operations and
protected the existing slot before state initialization.
Independent runtime evidence review also passed at P1/P2/P3=0/0/0. The
reviewer matched all 218 candidate file hashes and the nine recorded receipt
witnesses. The report SHA256 is
23643b3178ebabac777aaff36aed0caccbb89e11de7c85fb95ac7c71f1d574e9.

The release path still requires a dedicated consumer that binds the historical
admission anchor and initial raw receipt group to the checked successor state
and releases only the exact owned recovery causes. The return switch, restart
acceptance and public API/UI remain open. Phase 1 remains in progress.

## Historical generation protection (2026-11-14)

First schema15 service-layer switch obtained independent Sol High0/0/0.
Subsequent source/history role separation10 selected tests passed; independent
review0/0/0. The optional genesis-aware history consumer and source selection
remain unmounted in app. Read-only real-filesystem inspection30228 passed on
candidate29043701 (218files): parent/activation protections verified, inactive
generated target selects latest departure,9 raw receipt file witnesses and both
worlds/config unchanged, recovery gate remains held,0Minecraft. Final read-only
evidence review passed independently at P1/P2/P3=0/0/0. This is NOT
return-switch/startup/Phase1 Final PASS.
Next: dedicated successor recovery proof/consumption and version/layout anchor,
then return-switch/save/reopen and public API/UI completion.

## First generated-world return to original (2026-11-14)

First schema15 activation to the original world passed a service-layer, real
isolated-filesystem acceptance with zero Minecraft launches. Existing plan,
operation lock, pinned protection and catalog CAS were used; app/HTTP/UI does not
yet inject the new source provider. Final evidence review requested. Candidate
1c6e732e (218files), settlement-switch-original-40888.json. All8 pre-existing
receipt files retained SHA256/object identity; both world trees and registration
config unchanged. Exactly one new pinned protection backup was created and
verified. Task terminal succeeded; no Java remained. Not a roundtrip/startup Gate.

Current affected compatibility report is213 PASS/1 FAIL (old guarded roundtrip,
5035.98ms, STACK_TRACE_ERROR). Preserve that failure. Single diagnostic passed
4933.79ms; after removing new empty awaits and adding strict provider mismatch
rejection, focused admission/scheduling3 PASS (roundtrip4745.02ms). Root cause
of the original failure remains UNKNOWN; do not claim full compatibility PASS.
API typecheck/scoped lint/diff passed for the current executor delta. Source
helper8 selected cases and its independent Sol High review0/0/0 passed.
Next: generation-aware historical protection, return-switch, successor startup
acceptance, then public settlement/switch UI completion. Phase1 IN PROGRESS.

## Real ordinary save and independent-process recovery (2026-11-14)

Isolated Vanilla26.3 ordinary start/save/stop PASS, followed by independent Node
Manager recovery PASS with the same admitted UUID. Java PID27412 closed/exit0;
read-only CIM found no java/javaw. Original world, generation raw receipts and
registry unchanged. Candidate1cc8a05b:217 runtime/source/metadata files. Final
evidence re-sign pending. Runner path-redaction fix has lint PASS and separate
derived logs/hash records; originals retained, no repeated Java. Product review
P1/P2/P3=0/0/0. See [checkpoint](WORLDS_V2_CHECKPOINT_2026-11-14.md).
Next: generation-aware switching provenance/successor recovery, then settlement
API/UI. Phase1 remains IN PROGRESS, not Final PASS.

## Latest generated-world admission checkpoint (2026-11-13)

The admitted-current read cycle obtained independent Sol High P1/P2/P3=0/0/0.
Focused reports: 57 compatibility, 9 catalog and 13 current-content cases PASS
(overlapping coverage, not additive). A durable admission anchor is mandatory;
startup cannot mint it. Same admitted headless identity can establish a fresh
current-content baseline; final properties/level.dat and directory witnesses
fail closed on drift. This is not a full region-tree commit-time byte fence.
API typecheck/scoped lint/diff passed. One ordinary isolated Java save/stop plus
independent-process reopen acceptance is being prepared; not yet PASS. Successor
histories, switching, explicit settlement API/UI and Phase1 final remain open.
Earlier strict/failing evidence and unrelated working-tree changes are retained.
## Settled generation continuation (2026-11-13)

Later continuation: Genesis propagation, service-owned schema8 publication,
terminal projection and initial internal recovery release each obtained
independent Sol High P1/P2/P3=0/0/0. Service fresh/retry/rename-gap3, negative
publication2, terminal projection6 then active-slot fault9, initial release3,
active-memory6, old maturity22, receipt/lifecycle51 and admission27 passed.
The17-case integrated settlement suite passed before subsequent HTTP flag test
and final slot-window additions; it is not an all-current final run. Earlier
pending reviews below are historical and superseded within their stated scope.
No new HTTP write entry or main opt-in is enabled. Unknown active-state recovery
is rejected. Detected raw drift invalidates the entire chain and reinstates a
dedicated recovery cause even after initial release. The startup consumer for
later ordinary saves/transitions, API/UI completion and new isolated acceptance
remain open. Phase1 Final Gate is NOT PASSED.

Schema8 catalog protocol/readers and genesis-aware successor validation are
implemented in the uncommitted candidate. Compatibility checks passed 211;
replacement service/approval passed 122; managed stop handoff passed 39 lifecycle
and 2 focused generation cases. Latest review found a missing genesis propagation
P2; a fix is implemented, but independent re-sign is PENDING due to reviewer
usage limit. No terminal projection or recovery release is certified. Phase1
remains IN PROGRESS. See WORLDS_V2_SCHEMA8_2026-11-13.md for exact scope, evidence
and next actions. No real Java launch or Git upload in this continuation.

## Managed-world start dispatch (2026-11-06)

Service/API continuation (2026-11-13). WorldGenerationService retains the
exact first-launch witness and builds its matching stop receipt from the
verified world name and original start record. A stop timeout retains the
background completion owner; close reports CLEANUP_BLOCKED until it drains.
Independent Sol High closed the retained-owner P2 and reviewed the new
explicit first-managed-start/stop HTTP routes at P1/P2/P3 0/0/0. The routes
require explicit confirmation, UUID/key and Session/CSRF under the existing
generation execution opt-in. Main does not enable that opt-in. Real Fastify
with actual authentication and Fake runtime completed the service roundtrip.
Expanded API checks passed 4/4 and existing lifecycle 39/39
(`world-generation-managed-http-final.json`,
`world-generation-managed-http-compat.json`). Full buildApp startup and
route composition passed 1/1 (`world-generation-managed-buildapp.json`).
The generated-world result page now offers explicit first start and matching
stop after finalization. Requests persist before send; lost responses block
automatic replay. Parent-level remount and instance-switch tests preserve
the stop/unknown entry without permitting another start. Web 20/20 passed
(`world-generation-first-managed-ui-resume.json`). Earlier UI failures and
the stop-owner P2 reports remain retained. Independent Sol High service,
HTTP and UI delta reviews accepted P1/P2/P3 0/0/0. API/Web typecheck and
build, scoped lint and diff passed; Web retains its chunk-size warning.
Chrome UI acceptance now passed 360/768/1440, including explicit start/stop,
refresh restoration, three languages and horizontal overflow checks. This
browser suite uses synthetic HTTP, independently of the real buildApp/Fake
runtime test above. Evidence is in
`worlds-v2-first-managed-browser-360` and
`worlds-v2-first-managed-browser-wide`. Initial browser failures from missing
Host and an inconsistent Mock/local fixture remain in the earlier output
directories. The fixture now uses finally cleanup even on setup failures.
The Vite shutdown required ending the exact WebServer PID reported by each
successful run; both runners exited 0 and those observed server PIDs have
exited (primary executor observation; no persisted independent process audit).
Independent Sol High browser evidence review: P1/P2/P3 = 0/0/0 within this
synthetic-HTTP scope. Recovery settlement and isolated real Minecraft
acceptance remain open. The first real attempt generated and stopped two
isolated worlds normally, then hit a legacy reader in the harness; it remains
BLOCKED. The corrected published-evidence reader passed independent review;
a fresh-UUID attempt passed the service-layer real-Java generation/publication
and first managed start/stop checks. Three Java children saved and closed
normally; no forced cleanup, source unchanged, recovery gate retained.
Independent Sol High evidence review: P1/P2/P3 = 0/0/0. This does not certify
real HTTP/UI, diagnostics or Phase 1 completion. A subsequent independent
Node process reopened the same isolated manager: buildApp plus read-only
HTTP retained inspection-required, activeWorldId null and writes/activation
disabled, with zero Minecraft launches. The pinned Java version probe was
permitted. `reopen-13568.json` passed independent Sol High evidence review
0/0/0; this is not an OS reboot or recovery unlock. See
`WORLDS_V2_MANAGED_REAL_2026-11-13.md` for preserved evidence and boundaries.

Next implementation: dedicated generated-world recovery settlement, together
with the settled catalog's ordinary-reader acceptance and legal successor
semantics. Independent Sol High requires these coupled boundaries before any
unlock; clearing only OperationService causes or globally accepting schema7
is not permitted. Preserve raw receipts and expose verified terminal status
through a consistent projection. Design findings and minimum targeted cases
are recorded in the real-acceptance report. Settlement data/storage is now
implemented. Historical evidence issuance is also implemented and reviewed;
schema8 publication, terminal projection and recovery release remain open.
`world-generation-settlement-store.json`: 59/59 passed
(8 new settlement, 12 operation-store, 39 lifecycle). API typecheck, scoped
lint and diff passed. Independent Sol High storage review: P1/P2/P3 = 0/0/0.
The write-once sidecar preserves raw receipts and confers no admission.
Its matcher checks lifecycle/schema2 confirmation/revision bindings; the
future same-lease issuer/consumer must independently prove preparation,
execution, catalog/genesis objects and exact causes. Real-Java evidence
predates this OperationStore edit and is not current whole-tree acceptance.

Paused upload checkpoint (2026-11-13): explicit user authorization covers this
development-branch upload only; it does not resume development or authorize
main merge. Historical settlement issuance uses the existing inspection lease,
strict schema2 confirmation and post-write physical/catalog checks. Independent
Sol High closed the schema1 callback-contract P3: P1/P2/P3 = 0/0/0.
`world-generation-settlement-issuance-v2.json`: 2 passed / 247 filtered;
`world-generation-settlement-confirmation-version.json`: 39/39 passed.
Genesis-aware original-record history checks: 70/70; immutable snapshot/journal
integration: 1 passed / 248 filtered. These are targeted runs, not full-regression
PASS. API typecheck and scoped lint passed. The new no-Minecraft-launch
`--record-settlement` real-fixture acceptance mode has not executed; its final
preflight review remains PENDING after the pause. No Phase 1 or V2 Final PASS.

Resumed first-managed-stop integration (2026-11-13). A live first-start
handoff retains its exact generation/lifecycle recovery cause set. The
existing owned stop can admit only the matching launch, adds its own stop
cause, and checks the persisted one-start/one-stop scope before stopping
and sealing the revision. The ephemeral handoff is cleared on initialization.
Fake first-start/stop tests passed 2/2
(`world-generation-first-managed-stop.json`), and existing lifecycle tests
passed 39/39 (`world-generation-first-managed-stop-compat.json`).
API typecheck, scoped lint and diff passed. Independent Sol High source review
accepted P1/P2/P3 0/0/0. A follow-up negative case rejects an extra lifecycle
receipt before stop without increasing runtime calls or writing the stop
receipt. Its first report failed because the spy included generation-era
calls; the corrected call-count comparison passed and was independently
reviewed (`world-generation-first-managed-stop-scope-recheck.json`, 2/2).
The final fixture also reloads OperationService and finds the exact sealed
start/stop pair, with recovery still required
(`world-generation-first-managed-stop-restart.json`, 2/2).
Production routes, recovery release and real acceptance remain open.

The internal first-start path can now dispatch through the existing runtime
within the same generation recovery lease. It creates a running intent,
checks the exact scoped receipt and physical baseline before spawn, and
reads back the launch seal. The Fake runtime covers both successful launch
and a second same-instance receipt blocking spawn. The no-dispatch path
still stages a queued intent. Review identified a final read ordering issue,
a missing shutdown cancellation signal, and late runtime capability
validation. The census now follows the exact receipt read; the owner signal
cancels the runtime wait; capability is checked before intent creation.
First-start 4/4 and shared lifecycle 39/39
(`world-generation-first-start-dispatch-recheck.json`,
`world-owned-start-shared-dispatch-recheck.json`) passed, along with API typecheck,
scoped lint and diff. Independent Sol High delta review accepted P1/P2/P3
0/0/0. Matching stop, production
routes and real Vanilla acceptance remain open.

First-start staging now rechecks the physical and publication baseline after
the intent is written and read back, under the same generation lease. The
baseline reader allows only the exact newly persisted lifecycle receipt in
its otherwise closed scope. If publication evidence disappears during
creation, the call fails and preserves the intent and recovery causes.
Independent review found a final receipt drift window. The lease now
rechecks the exact persisted lifecycle scope after the physical check.
Targeted 4/4 (`world-generation-managed-start-post-write-final.json`), API
typecheck, scoped ESLint and diff passed. Independent Sol High delta review
accepted P1/P2/P3 0/0/0.
This checkpoint remains staging only.

The existing owned-start runtime path now separates runtime preparation
from receipt admission and dispatch. The dispatcher pins the exact expected
recovery causes; the runtime preparation rejects a mismatched operation ID.
The existing lifecycle tests passed 39/39
(`world-owned-launch-dispatch-boundary.json`), with API typecheck, scoped
lint and diff passing. Independent Sol High source review accepted
P1/P2/P3 0/0/0. The generated start path
still stages its receipt; scoped admission and matching stop remain open.

The internal first-managed-start path now writes and reads back a queued
lifecycle intent inside the generation recovery lease. It derives the
registration, world directory, catalog and stopped-tree bindings from the
verified published baseline, rechecks it before writing, and retains the
generation causes alongside the new lifecycle cause. The fixture rejects a
second attempt without dispatching Java. Independent review found that a
confirmed receipt could remain unindexed if authorization expired during
creation. The receipt is now indexed after exact readback and before the
final authorization check. Tests cover that window and restart without replay
(`world-generation-managed-start-stage-restart.json`, 2/2). API typecheck,
scoped ESLint and diff passed. Independent Sol High delta review accepted
P1/P2/P3 0/0/0. Runtime dispatch remains open.

WorldGenerationService now inspects the first managed start inside the
existing generation recovery lease and shutdown owner. It checks the
execution ID and returns the verified world, registration, catalog and
stopped-tree digests without exposing a lease callback. The fixture
rejects a foreign execution ID and confirms that no launch is dispatched.
Targeted 2/2 (`world-generation-managed-start-lease.json`), API typecheck,
scoped lint and diff passed. Independent Sol High source review accepted
P1/P2/P3 0/0/0 for this inspection method.
The existing owned-start dispatcher still requires a clean recovery set.
Its handoff must preserve generation causes and admit only the exact
new start receipt during the final physical recheck.

Added a read-only baseline verifier for the first managed start. It combines
the initial physical maturity proof with the published catalog object and
intent fence, and keeps its own publication binding for rechecks. The
isolated fixture accepts the published baseline. Independent review found
that rechecks also needed to pin the intent object's identity. The verifier
now retains that identity and checksum, and the fixture rejects both a
missing intent and a byte-identical replacement
(`world-generation-managed-start-intent-fence.json`, 2/2). API typecheck,
scoped lint and diff passed. No start admission or recovery release uses
this baseline yet. Independent Sol High delta review accepted P1/P2/P3
0/0/0.

New stop confirmations require a protected journal and use schema2.
They bind the exact stop chain plus the journal location and scoped records,
so a new Manager baseline cannot silently rebind a confirmation to a
replacement journal. Schema1 stays readable for inspection. A newly created
schema2 receipt cannot read back as schema1. The restart fixture rejects an
alternate location with identical records. Targeted schema7 1/1 and
lifecycle/store 51/51 passed (`world-stop-confirmation-v2-final-restart.json`,
`world-stop-confirmation-v2-final-compat.json`). API typecheck, scoped ESLint
and diff passed. Independent Sol High found and closed a P2 for missing
scanner permitting schema1 writes. Final delta review accepted P1/P2/P3
0/0/0. No recovery release.

Stop confirmation now binds the Manager and transaction directory identities
captured at OperationService startup. A replacement directory is rejected
even if its records match. The first implementation added directory reads to
ordinary initialization; the mature journal tampering case failed at its
existing time boundary in both the combined and isolated runs. The final
implementation limits startup identity capture to OperationService and
preserves the ordinary scan path. Targeted API 2/2 and journal/lifecycle
50/50 passed (`world-stop-journal-location-final.json`,
`world-stop-journal-location-final-store.json`). API typecheck, scoped lint
and diff passed. Independent Sol High delta review accepted P1/P2/P3 0/0/0.
This remains confirmation evidence with recovery held.

Stop confirmation now checks the current scoped journal against the startup
baseline while holding the inspection lease. A missing historical parent
blocks confirmation before a receipt is written. The new read-only
`scanExisting` checks journal directory identities and uses bounded
identity-checked record reads. The initial review found an unsafe linked
journal read in the proposed path; the protected reader and junction case
closed it. Independent Sol High delta review accepted P1/P2/P3 0/0/0.
Confirmation and lifecycle tests passed 40/40
(`world-stop-confirmation-protected-journal.json`); journal tests passed
10/10 (`world-stop-protected-journal-store.json`). API typecheck, scoped
lint and diff passed. This remains confirmation, with recovery still held.

Stopped-world observations now reread `level.dat` after tree inventory and
compare its checksum and file identity. Replacing it with identical bytes
during the second observation fails closed. Lifecycle tests passed 39/39
(`world-stop-level-identity-recheck.json`); API typecheck, scoped ESLint and
diff passed. Independent Sol High source review accepted P1/P2/P3 0/0/0.
Recovery release and isolated real acceptance remain open.

The authenticated generation fixture now observes completion after the
terminal receipt has been saved and then reads the persisted receipt once.
This removes the test's concurrent polling of the file being rewritten.
The combined run passed both HTTP generation variants and reported 54
passed / 1 failed (`world-generation-terminal-observer.json`). The schema7
case failed in its setup hook and passed in isolation under its existing
limit (`world-generation-terminal-observer-schema7.json`). Scoped lint and
diff passed. The earlier intermittent preparation failure has no confirmed
root cause. The existing isolated real runner only covers generation
business behavior and requires extension for recovery release acceptance.

The in-flight generation controls digest now binds the preparation workspace
directory identity and the verified guard checksum. Its persisted non-slot
digest format is unchanged. The new failure injection moves the original
properties file into a replacement directory after owned stop; generation
retains recovery. The first run passed 4 of 5
(`world-generation-workspace-binding.json`); the same-Manager HTTP case
again stopped after `stop-confirmed`, before guard verification. A bounded
diagnostic rerun passed all 5 (`world-generation-guard-probe.txt`) and did
not reproduce that failure. Temporary diagnostics were removed. Typecheck,
scoped lint and diff passed. Independent Sol High delta review accepted
P1/P2/P3 0/0/0 for the in-flight digest change. The intermittent HTTP failure
remains open.

The scoped diagnostic rerun passed 54 cases
(`world-generation-control-probe.txt`), so it did not isolate either
intermittent cause. Temporary probes were removed. A deterministic fixture
now replaces the active-slot file with byte-identical contents after owned
stop and verifies that generation stays interrupted, both files remain and
recovery stays active. The focused run passed all four cases
(`world-generation-active-slot-drift.json`), including both authenticated
HTTP variants. Scoped lint and diff passed. This covers one rejection path;
the historical intermittent failures remain unexplained.

The same-Manager authenticated generation diagnostic distinguished two
failure boundaries. The structured fixture report
(`world-generation-live-preparation-diagnosis.json`) ended with
`RECOVERY_REQUIRED` after `generation-reserved` and `stop-confirmed`, before
guard verification. A separate isolated run reached one Fake start and stop,
then failed the post-stop preparation control/record digest comparison in
`WorldGenerationService.execute`. Three subsequent single-case runs passed.
The differing failures remain unresolved. Temporary product diagnostics were
removed; the test retains terminal error code and journal checkpoint names
for future failures. No real Minecraft acceptance or unlock was attempted.

The stop-confirmation lease now checks the current persisted lifecycle scope
before trusting the startup pair. A third same-instance receipt invalidates
confirmation reads and writes even if it appeared after startup. Independent
Sol High source review accepted P1/P2/P3 0/0/0. Recovery release still needs a
durable settlement that preserves the immutable pair and handles generated
catalog admission separately.
API typecheck, scoped lint and diff passed. The two targeted runs reported
72/1 and 53/1 (`world-stop-confirmation-scope-census.json` and
`world-stop-confirmation-scope-recheck.json`). Both reproduced the same
same-Manager authenticated generation failure before stop confirmation:
the preparation operation was interrupted rather than succeeded. The
new scope case and schema7 stop inspection passed. Investigate the
preparation operation's error before isolated real acceptance.

After restart, stopped-world inspection now reports whether the confirmation
still matches the exact evidence chain. The UI displays an existing
confirmation without submitting a write. Independent review found an ENOENT
ambiguity; the read-only path now rechecks the chain before reporting an
absent confirmation. Moving the entire isolated operations directory during
readback returns 409. API 51/51 and Web 4/4 passed
(`world-stop-confirmation-reopen-final.json`,
`world-stop-confirmation-reopen-web-reviewed.json`), with contracts build,
typecheck, scoped ESLint and diff passing. Independent Sol High delta review
accepted P1/P2/P3 0/0/0.
Recovery release still requires a separate transaction.

World library now offers an explicit action to record a successful stop
inspection. It sends the inspected stop ID, checks the response binding and
keeps the recovery warning. Schema7 can advertise a separate inspection
target without setting an active world. The Web test covers an in-flight
confirmation while switching servers. Web 4/4 and API/Contracts 22/22 passed
(`world-stop-confirmation-web.json`, `world-stop-confirmation-target-api.json`).
The initial root test invocation used a Node environment for Web and failed
on missing sessionStorage (`world-stop-confirmation-ui.json`); the Web
workspace run uses the configured browser-like environment. Contracts build,
API/Web typecheck, scoped ESLint and diff passed. Independent review found a
P3 where a pending-generation slot could advertise inspection. The route now
requires a matching active slot and rechecks the binding before returning a
target. API/Contracts recheck passed 22/22
(`world-stop-confirmation-target-active.json`). Independent Sol High delta
review accepted P1/P2/P3 0/0/0.

The stopped-revision endpoint now accepts explicit confirmation of the current
stop operation ID. It persists and rereads the immutable receipt under the
inspection lease. Same-evidence repeats succeed, and stale IDs or mismatched
receipts return 409. Independent review found and closed one P2 in the order
of the final evidence and confirmation reads. Final source review accepted
P1/P2/P3 0/0/0. Lifecycle and operation-store suites passed 51/51
(`world-stop-confirmation-final-readback.json`); API typecheck, scoped ESLint
and diff passed. UI confirmation, restart consumption and recovery release
remain open.

Added the immutable stop-confirmation sidecar to the operation store. Its
digest binds both lifecycle intents and both seals. Tests reopen the store,
verify the receipt, reject duplicate publication and distinguish changed
stop evidence. Lifecycle and operation-store suites passed 51/51
(`world-stop-confirmation-store.json`), with API typecheck, scoped ESLint and
diff passing. Independent Sol High source review accepted P1/P2/P3 0/0/0.
The inspection endpoint remains
read-only. Explicit confirmation under the inspection lease, restart
consumption and recovery release remain open.

The schema7 stopped-revision path now reuses the startup publication verifier
under its inspection lease. It checks the published catalog object and its
intent after rereading generation and lifecycle evidence. A missing intent
after startup returns HTTP 409 with recovery still required. Targeted API
tests passed (`world-owned-schema7-publication-recheck.json`), as did API
typecheck, scoped ESLint and diff. Independent Sol High source review accepted
P1/P2/P3 0/0/0. This is point-in-time inspection evidence only. Durable revision
confirmation and recovery release remain open.

Startup auditing and the explicit stopped-revision inspection now recognize an
exact schema7 start/stop pair alongside its linked historical generation
recovery causes. Both paths reread the sealed evidence. Inspection leaves all
recovery causes in place. The first HTTP test used a placeholder registration
root digest and failed with 409 (`world-owned-schema7-stop-http.json`). The
fixture now uses the production directory identity helper. The recheck passed
7 tests with 229 unselected (`world-owned-schema7-stop-http-recheck.json`);
API typecheck, scoped ESLint and diff checks passed. Independent Sol High found
one P2: the historical-generation branch could accept an ordinary ready
catalog. The route now requires the schema7 inspection projection with the
matching world and revision for that branch. The regression checks that an
ordinary ready projection returns 409. Seven targeted tests passed with 229
unselected (`world-owned-schema7-stop-http-scope.json`), along with the same
static checks. Independent Sol High source re-review accepted P1/P2/P3 0/0/0.
Publication-object revalidation and recovery release remain outside this check.

Schema7 read-only catalog projection now accepts the exact startup lifecycle
pair bound to its generated UUID, revision, root, directory and registration.
The pair's two raw receipts must match, with no extra scoped lifecycle tags
or unrelated pending operations. Launch and stop seals are reread before the
projection is returned. Five targeted tests passed in
`test-results/world-owned-schema7-catalog-reviewed.json`, including physical
seal drift and an extra terminal lifecycle tag. API typecheck, scoped lint and
diff passed. Independent Sol High re-review accepted 0/0/0. The catalog remains inspection-only;
generated lifecycle admission, revision consumption and real acceptance remain
open. Prior catalog readback and inspection UI review accepted 0/0/0.

World library UI now shows a stopped-revision check when the opt-in API
advertises matching startup evidence for the active UUID/revision. The
explicit action uses authenticated POST and displays that recovery is still
required. It binds the result to the selected server and world. Guarded
ordinary catalog reads now re-read revision and file identity after physical
checks, rejecting even a same-byte file replacement. API54 and Web10 passed
(`world-owned-stop-catalog-ui-api.json`, `world-owned-stop-catalog-ui-web.json`
under test-results), contracts build, workspace typecheck, scoped lint and
diff passed. Independent catalog and UI delta review pending. Normal managed
lifecycle admission and generated schema7 integration remain open.

Stopped-revision HTTP inspection now also checks the active slot against the
current catalog UUID and exact catalog revision before and after physical
verification. The legacy catalog fixture uses a real persisted catalog and
rejects a mismatched revision. `test-results/world-owned-stop-catalog-http.json`
records 53PASS, API typecheck passed. Prior HTTP route independent review
accepted 0/0/0. Catalog delta review pending. Generated schema7 maturity and
startup leases still reject unrelated lifecycle records/causes. Integration
needs a dedicated admission policy binding the exact verified lifecycle pair.

Authenticated opt-in API now mounts `POST /worlds/stopped-revision-inspection`
under the server scope. It derives the level name from the pinned active slot,
uses the exact stop inspection lease, and projects only server/world/stop IDs
and inspection/recovery flags. Route injection checks authorization denial,
successful no-store response and retained recovery. 74PASS in
`test-results/world-owned-stop-inspection-http.json`; API typecheck passed.
The startup physical lease independent review was ACCEPT0/0/0. HTTP delta
review pending. Ordinary lifecycle and catalog revision admission remain open.

Restart inspection now uses an exclusive read-only lease for exactly the
matching start and stop recovery causes. It revalidates the registered runtime,
reads the stopped world twice using the same physical checks as live stop, and
compares both observations to the saved revision. It rereads the evidence chain
before handoff. Matching evidence is inspection-only. Drift, external process
status and additional recovery causes fail closed. Independent review found
that release could wait behind a competing mutation. Finalization now checks
authorization and the exact scope within the serialized release, with a test
that introduces a recovery cause while release is queued. Final report
`test-results/world-owned-stop-startup-physical-closed.json` has 74PASS;
API typecheck, scoped lint and diff passed. Independent Sol High accepted both
the structural chain and physical inspection source deltas 0/0/0. Catalog admission
and product route integration remain open.

Operation startup now identifies a single coherent persisted start/stop chain
as an inspection candidate. Both intent digests, the world binding, the launch
seal and the stopped revision seal must match. Candidate use rereads the files
and compares the startup snapshot digest. Invalid or changed evidence is left
for inspection and no recovery cause is released. The matching rule is shared
with live stop admission. Report `test-results/world-owned-stop-startup-chain-final.json`
records 74PASS, 0FAIL; API typecheck, scoped lint and diff passed. Independent
review pending. A structurally matching chain can still contain a stale world
revision. Physical startup verification and catalog admission remain open.

The ordinary stop bridge now persists a separate exclusive `.stop.json` seal
bound to the immutable stop intent digest and verified saved-world checksums
and identities. Physical and receipt checks run around the write, with the
seal readback and synchronous ownership/witness checks before handoff.
The independent reviewer found that consumer recheck did not reread the seal.
It now rereads the exact seal last and keeps its expected copy private.
`test-results/world-owned-stop-seal-reviewed.json`: 74PASS, 0FAIL, including
fresh-store readback and disk drift after publication or handoff. Restart still
projects recovery required for intact and drifted evidence. API typecheck,
scoped lint and diff passed. Independent Sol High accepted the bounded source
delta (P1/P2/P3=0/0/0). Startup evidence consumption,
catalog revision admission and ordinary product routes remain open.

Internal stop now observes the saved world under the same stop lease. It
checks normal owned exit, current stopped status, safe level-name, registered
root/world directory identities, properties and Level NBT, then compares
two bounded tree observations before handing off the revision. Recovery stays
held. The independent reviewer found a stale receipt window during the final
tree scan. Handoff now rereads the stop/start/seal after the scan and rechecks
ownership and stopped witness synchronously. Final report
`test-results/world-owned-stop-revision-reviewed.json` has 60PASS, including
saved content changes, changed level-name refusal and seal drift during scan.
API typecheck, scoped lint and diff passed. Independent Sol High accepted
the stop and revision observation source delta (P1/P2/P3=0/0/0).
Durable revision publication and product routing remain open.

Internal ordinary stop now creates a distinct immutable intent under the exact
start recovery cause. It verifies the original intent, launch seal, and live
child, then rechecks the records after RCON authentication or stdin preparation.
The synchronous transport guard consumes that verification once. A normal
exit and close produce an internal stop witness. Both recovery causes remain
held pending revision verification. Test report `test-results/world-owned-stop-reviewed.json`
records 123PASS, 0FAIL including new stop receipt and parent seal drift, distinct
stop authorization, and RCON/stdin dispatch checks. API typecheck, scoped lint
and diff passed. The reviewer found a stale parent-seal readback gap. The code
now reads the stop receipt before the parent intent and launch seal. The
reviewer reached its usage limit during re-review, so signoff remains pending.
Post-stop revision publication and product routing remain open.

Ordinary launch witness is now sealed in a separate exclusive operation-store
file, bound to the original immutable intent digest and observed launch UUID.
The bridge verifies the live runtime before and after writing, then hands the
read-back seal to its internal consumer. Recovery remains held. Independent
Sol High closed two findings (async witness acceptance and seal readback order),
P1/P2/P3=0/0/0 for the bounded source delta. Final focused report
`test-results/world-owned-launch-seal-reviewed.json`: 68PASS, 0FAIL, including
actual seal drift during intent recheck, async witness rejection, live launch
drift and collision preservation. API typecheck, scoped lint and diff passed.
Next: a distinct stop intent must reread the start intent and launch seal,
bind the same process, and verify the stopped world revision before release.

Independent Sol High reviewed the ordinary start bridge and closed the spawn
findings (P1/P2/P3=0/0/0). Runtime rejects observed external or uncertain
ownership immediately before spawn. The bridge rechecks the stopped world
and exact disk receipt after asynchronous runtime preparation. The synchronous
guard consumes that verification once and rejects a runtime that skips it.
Final report `test-results/world-owned-spawn-verification-closed.json` records
99PASS, 0FAIL. API typecheck, scoped lint and diff passed. Launch/stop sealing,
verified world revision publication and ordinary route wiring remain open.

Internal ordinary-start composition now binds the durable intent to a registered
Vanilla runtime, verifies the stopped world during admission and before start,
and forwards the ownership and authorization guard to the actual spawn boundary.
It hands the live launch witness to a trusted consumer while retaining the
recovery gate. The receipt/observer suites passed 51 tests, including composed
launch and last-moment authorization refusal. API typecheck, scoped lint and
diff passed. Independent source review pending. Durable launch and stop seals,
verified revision publication and ordinary route wiring remain open.

Spawn admission review follow-up: generation requires a runtime that honors
the synchronous spawn guard. The generation owner becomes responsible for
child cleanup only once the guard succeeds. Closing while startup is still
preparing therefore releases the owner and retains recovery evidence. Local
runtime emits starting after child ownership is established and propagates
admission errors without changing the stopped state. Runtime/receipt 71PASS,
generation targeted 5PASS (`test-results/world-generation-spawn-admission.json`),
API typecheck, scoped lint and diff passed. Independent Sol High closed the
remaining review findings (P1/P2/P3=0/0/0). Capability is checked in preflight
and before saving the execution receipt. A refused request leaves the receipt
set intact and can be retried with the same key after capability is restored.
Final targeted report: `test-results/world-generation-spawn-preflight.json`.

The immutable dispatch candidate below passed independent Sol High source
review (P1/P2/P3=0/0/0). A subsequent delta adds synchronous admission at the
runtime spawn boundary after asynchronous preparation. Generation rechecks
authorization and its registered adapter/runtime there. Rejected admission
releases the no-child generation owner while keeping durable recovery evidence.
The ordinary dispatch callback now receives a synchronous guard for the same
boundary. Runtime/receipt tests 71PASS and generation revocation tests 2PASS
(231 not selected). API typecheck, scoped lint and diff checks passed. Source
review of the spawn delta is pending. No ordinary lifecycle route or durable
launch/stop seal yet.

Review follow-up: independent Sol High identified two P2 findings in the
initial experiment below. Operation subscriptions now share the inspection
projection used by GET. The read-then-replace race prompted a change to an
exclusive, immutable running intent. Dispatch rereads that intent and checks
the active operation and authorization immediately before the internal callback.
Neither success nor failure of the callback replaces the receipt or releases
recovery. A test mutates the real file after admission readback and verifies
that dispatch is refused and the bytes are preserved. The replacement candidate
passed 37 focused tests (`test-results/world-lifecycle-immutable-dispatch.json`).
Re-review pending. Normal lifecycle routing and observed-launch/stop sealing
remain open. The prior create-form interruption retention passed source review.

Initial experiment, superseded by the immutable intent above:

The existing owned-start intent path can hand off to the operation executor
after the queued and running receipts are persisted and checked. The dispatch
boundary rechecks authorization, registration, active operation ownership and
the exact recovery cause. Lifecycle receipt updates verify the previous record
first, preserving mismatched evidence for inspection. 37 focused tests passed
(`test-results/world-lifecycle-start-dispatch.json`). API typecheck, scoped lint
and diff check passed. Independent review pending. The callback has no route
caller yet. Next bind verified world identity and the observed launch, then
verify an owned stop and its resulting world revision before any recovery release.

## Initial generated catalog visibility (2026-11-05)

Follow-up 2026-11-06: the create form now clears a pending request only for
the canonical preflight HTTP status/code pairs. Independent Sol High closed
the defensive 5xx finding (P1/P2/P3=0/0/0 for that predicate). The form also
retains an interrupted operation ID across remount and suppresses the reset
button while inspection is required. Create/generation component suites passed
17 tests. Scoped ESLint and diff checks passed. Interrupted-state delta review
remains pending. Ordinary managed lifecycle integration remains open.

Initial schema7 catalogs can now be listed as inspection-required after explicit
registration/legacy-slot binding and strict metadata/directory rechecks. Public
entries retain generated UUIDs and old backup associations; null activeWorldId,
no activation/mutation permission, no recovery release. Ordinary1–6 writers stay
unchanged. Independent Sol High source/evidence ACCEPT, P1/P2/P3=0/0/0.
Reports: visible-list1PASS, refusal4PASS, library compatibility150PASS, separate
counts. APItypecheck/scopedlint/diff0. See
WORLDS_V2_GENERATION_UI_2026-11-05.md. No Java or Git publication.

Generation UI/client also have independent bounded source ACCEPT0/0/0. Browser
and Vanilla acceptance for this integration remain NOT RUN. Existing create-plan
UI now uses the same three-language resources. Switching languages preserves
the name and seed without submission. The form retains the pending request on
authorization loss and other uncertain HTTP errors. Latest create-plan report
7PASS/0FAIL, Web typecheck/scoped lint exit0. Safety delta review PENDING.
Next coherent task remains ordinary owned lifecycle + generated active identity
admission; do not treat read-only display or a test batch as Phase1 completion.
Reuse existing lifecycle dispatch, instance locks and receipts for a durable
open-run intent, observed launch binding, distinct owned stop and verified
post-stop revision. World identity remains stable during normal saves. The
offline-drift gate compares the last verified stopped revision before next use.

## Explicit generation client and UI checkpoint (2026-11-05)

The earlier HTTP finalization timeout remains historical. The later bounded
diagnostic report verifies 1 PASS / 0 FAIL / 227 NOT RUN, measured body 4835ms;
independent Sol High accepts this route evidence only (real session/CSRF,
real finalizer and Fake runtime, not full buildApp or real Minecraft).

Added typed generation target/dispatch/inspection clients through existing
authentication. Independent client review P1/P2/P3=0/0/0 ACCEPT. Local Worlds
page now has an explicit generation panel: server-issued target, confirmation,
session request write/readback before dispatch, no automatic resend/reset,
bound operation/finalization responses and retained recovery messaging.
Worlds is local-only for this panel; default backend opt-in flags remain off.
New UI plus client and existing create-plan tests: 19 PASS / 0 FAIL.
Contracts build, Web typecheck, scoped lint and diff checks pass at this
checkpoint; subsequent UI delta source review ACCEPT0/0/0 (no browser/real Java
signoff). No real Java run, no Git publication.

Phase 1 is NOT complete. Next integrate verified schema7 catalog/active UUID
mapping with ordinary owned-run persistence and post-stop world revisions.
Do not clear generation recovery causes alone: ServerService generic start
would otherwise open before that protocol is ready. Readiness and real Vanilla
acceptance remain required. No Phase 2/restic completion is claimed.

## Generation finalization HTTP checkpoint

Retained completion reuse independent source ACCEPT0/0/0. Five between-writer
faults pass. Fresh restored-controls fullchain report passes default5s body.
Authenticated finalization POST added under existing opt-in route composition.
Positive HTTP finalization test hit default5s and remains FAIL. Do not extend
the deadline or claim HTTP acceptance. Sol High found pre-AJV strict-field gap;
added exact single-string preValidation, API typecheck passes. Final HTTP
positive/retry/cross-instance and strict-field evidence remain pending.
Recovery held, no realJava. Next measure HTTP setup vs finalizer phases and
remove proven duplicate work within the reviewed lease boundary.
## Generation finalizer continuation checkpoint

Finalizer recognizes a fully verified installed schema7 and confirms using its
stored issuer and exact publication intent. Fresh-app confirmation test passed
with default5s body and separately bounded5s setup. API typecheck/scopedlint
passed. Added no-rename assertion awaiting rerun. Independent review pending.
Full chain integration twice exceeded default5s. A20s diagnostic completed but
is NOT acceptance under AGENTS. Restored default5s, retain failure and investigate
phase timing before exposing finalizer via HTTP. Recovery remains held.
## Worlds V2 pending generation catalog via HTTP

Target lookup independent ACCEPT 0/0/0. Enabled existing schema6 pending
publication in the trusted opt-in HTTP composition. Three focused tests pass
including generated UUID readback and inspection-required GET. The earlier
interrupted attempt remains unexplained; latest intermediate run completed
publication but failed when the fixture still used the schema5 birth reader.
Scope review pending. Next compose slot commit, genesis/reference sealing and
maturity publication with protected continuation. Recovery remains held.
## Worlds V2 generation target and pending publication

Target lookup uses a pre-await registration digest and rejects in-place
identity drift. Three focused cases pass, including authenticated HTTP
preparation/dispatch/replay and reconstructed refusal. API typecheck passes.
Independent target delta review pending. Opt-in publication experiment
(09:23:54) ended interrupted in the composed HTTP fixture. Reverted the
publication toggle only. Next locate the first failing publication boundary
with the same fixture and preserve its recovery evidence. V2 in progress.
## Worlds V2 Phase 1 authenticated generation HTTP

Sol High source ACCEPT 0/0/0 for opt-in route composition. Two isolated HTTP
cases pass with real session/CSRF, JsonOperationStore and Fake runtime. Same
Manager prepares and dispatches once, stops the owned child, seals birth and
replays the same operation ID. Reconstructed prepared-only Manager returns
409 generation-owner-unverified with no launch. Tests use a fixture-derived
execution target. Next add reviewed client target acquisition and complete
publication/recovery admission, then isolated Vanilla acceptance. No real Java
run or production flag change. V2 remains in progress.
## Worlds V2 Phase 1 dispatch and HTTP preparation

Independent Sol High accepted the running-only dispatch gate, P1/P2/P3 0/0/0.
Seven selected Fake runtime cases passed. Added trusted app option
worldGenerationPreparation to connect the existing create HTTP route to durable
generation preparation. Default remains off. API typecheck and the 77 existing
create-service tests passed. New opt-in HTTP test passed separately after fixing
its fixture to use a fresh reader and the committed preparation reader.
Composition review pending. No Java run. Next verify app shutdown ownership and
connect the authenticated generation execution entry, then verify publication,
recovery and isolated Vanilla acceptance. V2 remains in progress.
## Lifecycle receipt storage (2026-10-30) — bounded ACCEPT

Private worldLifecycle descriptors now use existing OperationStore; strict
validation, all-state raw restart preservation, dedicated unverified cause and
expired/case-normalized replay blocking implemented. No dispatch/seal/revision
writer or unlock. Final30PASS/0FAIL (17new+4admission+9store); separate52PASS
compatibility. Standalone typecheck/scopedlint/diff0; aggregate77049exit1 remains
historical non-PASS, internal cause UNKNOWN. Independent Sol High4/4hashes,
sameHEAD,P1/P2/P3=0/0/0 bounded ACCEPT. See
WORLDS_V2_LIFECYCLE_RECEIPTS_2026-10-30.md. Next coherent actual dispatch +
frozen launch/stop receipts + revision publication/consumption + compatible
catalog/history/active admission; keep all recovery causes until verified.
All owned sessions done; no realJava/world/system/Git changes. V2 IN PROGRESS;
P7 STOPPED. Near-limit checkpoint: weekly99%used,5h38%used, ordinary allowed,
not exhausted; no reset redeemed. Resume actual tree, do not repeat finished tests.
## Ordinary owned lifecycle observer (2026-10-30) — bounded ACCEPT

Added unused read-only start(A)/normal-stop(B) witness reusing registered runtime.
Final53PASS/0FAIL (23new+30old); API typecheck/scopedlint/diff exit0. Sol High
2/2hashes+same HEAD, P1/P2/P3=0/0/0 bounded ACCEPT. No revision writer, readiness
release or runtime changes. Additional startup compatibility145PASS/0FAIL; not
full regression. See WORLDS_V2_NORMAL_LIFECYCLE_2026-10-30.md. Next integrate
durable open-run/exact lifecycle receipts + one-revision-per-launch publication
with catalog/history/active admission. Generic current receipts have no world/
launch binding; normal exit alone cannot authorize changed bytes or restart.
V2 IN PROGRESS; P7 STOPPED; no realJava/world/system/Git changes.
## Initial maturity startup classification (2026-10-30) — bounded ACCEPT

Metadata-only startup classification now recognizes an exact issued schema7
publication without marking durability, clearing recovery or opening ordinary
start/write. Missing/damaged/unscoped evidence stays closed. Fixed an import
cycle by extracting unchanged strict reference schemas into a leaf module.
Integrated51PASS/0FAIL; corrected explicit5s setup-hook startup10PASS/0FAIL
(overlapping, not summed). API build/scopedlint/diff exit0. Independent Sol High
7/7hashes+same HEAD, P1/P2/P3=0/0/0 bounded ACCEPT. Original2/8 and9/1 reports
retained; separate setup/body timing is not an original combined5s PASS.
See WORLDS_V2_MATURITY_STARTUP_2026-10-30.md. Next ordinary owned normal-stop
revision policy, then integrated readiness/API/UI/real acceptance. New read-only
normal-lifecycle observer is in development, not a permission or revision writer.
V2 IN PROGRESS; P7 STOPPED; no Git/realJava/system/world mutation this unit.
## Initial maturity6→7 metadata publication accepted (2026-10-30)

Actual backend CAS + explicit same-intent continuation/read-confirm implemented;
full6/7 proofs, immutable intent/stage, bigint/content/version+directory closing
fences, same-device, both-dir sync. Source/target failures preserve evidence.
Final22PASS/0FAIL,182NOT RUN; independent6/6hashes,unchanged HEAD,0/0/0 ACCEPT.
Historical4/4 nativeESM-spy failure retained. No receipt/snapshot/cause changes;
all ordinary/start/write gates stay closed. Fresh app test provesclosed only,
NOT successful production startup continuation. Next read-only7classification,
then owned-stop revision policy + integrated ready/API/real acceptance. See
WORLDS_V2_MATURITY_PUBLICATION_2026-10-30.md. P7 STOPPED;no Git/realJava.
## Initial schema7 physical verifier (2026-10-30) — IN PROGRESS

Implemented private immutable snapshot view with old exact birth/guard/stopped/
registration/tree verifier. Active installedslot + originalbirthproof required;
fresh recheck compares ORIGINAL full baseline; no view/oldrecheck escapes.
Actual7 controls separate from original6snapshot; publicationVerified staysfalse.
Source Sol High0/0/0; fresh33PASS/0FAIL,149NOT RUN; independent8/8hash readback,0/0/0 bounded ACCEPT.
Bounded phase diagnostic shows sample3.68s setup vs0.194s physical, not a product
perf PASS. No publishers/ready/startup/clear/API added. Historical11/1 and24/7 retained. Reviewed manual protocol physical fixture isolation
under independent review. See WORLDS_V2_INITIAL_MATURE_PHYSICAL_2026-10-30.md.
All owned test sessions completed. P7 STOPPED;no Git/Java/system/world changes.
## Initial mature catalog READ/PREPARE (2026-10-29)

Separate schema7 candidate/explicit inspector implemented; ordinary schema/type/
read/head remain1..6. Exact original2entries and issued proof preserved; original
parent/checkpoints/raw receipts reverified. Both results inspectionOnly/recovery
required/catalogPublicationVerified:false. No7publisher, migration, startup/clear.
Focused17PASS/0FAIL,149NOT RUN; build/typecheck/scopedlint/diff PASS. Sol High
source0/0/0; final229PASS/0FAIL/0pending, independent4/4hashes ACCEPT. Old session43073 completed;
report worlds-v2-initial-maturity-integration-2026-10-29.json; do not duplicate.
Final READ/PREPARE evidence ACCEPT. See WORLDS_V2_INITIAL_MATURITY_CATALOG_2026-10-29.md.
V2 IN PROGRESS;P7 STOPPED;no Git upload or real Java this unit.
## Durable genesis reference issuance (2026-10-29)

Backend-only issuer now seals deterministic v2 references under existing lease
and full active proof, existing completion/snapshot only. Six immutable objects
are strongly bound from issuance onward. Fixed-anchor reader requires external
checksum+bigint identity; raw v2 data grants no issuer authority. No mature
catalog/ready/clear/receipt/API change. Final18PASS plus confirmation2PASS (one
case overlaps), remaining tests NOT RUN; static/build PASS. Sol High source0/0/0,
final6/6hashes matched, bounded ACCEPT. Old23/1 UNKNOWN and pre-issuance limitations
retained. See WORLDS_V2_GENESIS_ISSUER_2026-10-29.md. V2 IN PROGRESS;P7 STOPPED.
## Historical genesis reference reader (2026-10-29)

Read-only, pathless immutable-evidence link inspector implemented, independent
of mutable catalog/active slot. Full birth execution matches permanent execution
anchor; original completion/CAS/birth/anchor links and fixed stage are verified.
Reference-local bigint read witnesses reject actual replacement even if legacy
IDs alias. Fresh15PASS/0FAIL,115NOT RUN; parser14PASS separately. Build/static PASS;
Sol High8/8hashes, unchanged HEAD,0/0/0, bounded ACCEPT. Original23/1 retained,
root UNKNOWN; later PASS is not its explanation. Older numeric pre-entry identity
provenance remains unverified and must be addressed by future authenticated
mature reference issuer. No mature catalog/ready/clear/API or real Minecraft Gate.
See WORLDS_V2_GENESIS_REFERENCE_2026-10-29.md. V2 IN PROGRESS;P7 STOPPED;no Git.
## Genesis-aware history projection (2026-10-29)

Pure structural projection now starts with actual generated UUID and the original
world, without an invented activation. Same-name replacement retains retirement
and immutable genesis metadata. Original generation operation/transaction/guard
identifiers cannot be reused. Existing unseeded core remains compatible.
Compatibility223PASS/0FAIL; focused37 includes36 overlapping tests; guard fix1PASS
with114NOT RUN. API build/typecheck/scopedlint/diff exit0. Sol High source0/0/0;
final6/6hashes matched, limited ACCEPT. No mature catalog or ready/clear/API authority.
See WORLDS_V2_GENESIS_TRANSITION_PROJECTION_2026-10-29.md. Next: mature snapshot
reference and ordinary owned-stop revisions before integrated admission. No Java,
Git upload or P7 work. V2 IN PROGRESS.
## Genesis snapshot preservation (2026-10-29)

Backend-only append-only snapshot writer implemented under existing mutation
lease/lifetime. Existing completion required; original schema6 bytes retained,
with exact identity/hash and post-write full proof/link checks. No mature catalog,
ready release, HTTP route, raw receipt changes or recovery-cause clearing.
Independent Sol High6/6hashes, unchanged HEAD,0/0/0; limited evidence ACCEPT.
Fresh integration161PASS/0FAIL/0pending (service115/execution46). Historical
5/1(assertion error category) and8/1(default5s) preserved. Build/typecheck/scoped
lint/diff passed. See WORLDS_V2_GENERATION_GENESIS_PERSISTENCE_2026-10-29.md.
## Generation genesis metadata inspector (2026-10-29)

Pure bounded schema-6 snapshot inspector implemented; deterministic frozen seed
binds original catalog SHA, world UUID, preparation/execution identity and origin.
Targeted1PASS/0FAIL;104NOT RUN. API typecheck/scopedlint/diff exit0. Independent
Sol High limited ACCEPT, P1/P2/P3=0/0/0. No snapshot persistence/mature catalog/ready unlock implemented.
See WORLDS_V2_GENERATION_GENESIS_2026-10-29.md. Latest quota primary8%used,
weekly63%used, execution allowed; no reset redeemed. No Java or Git upload.
# 2026-10-27 Worlds & Backups V2 — IN PROGRESS

## Next readiness architecture checkpoint (2026-10-29)

Independent Sol High accepted the bounded design, not an unlock permit. Need a
distinct mature catalog with immutable genesis snapshot/reference; real genesis
seed for later transition history; observed revisions after owned normal stop,
with unknown/offline drift still blocked. Reuse runtime ownership/launch UUID;
do not misapply the same-operation generation stop witness to normal start/stop.
No implementation added. See WORLDS_V2_GENERATION_READINESS_2026-10-29.md.
Last quota read primary86%used/weekly60%, execution allowed; later read aborted
before dispatch, so no exhaustion claim or reset redemption. All owned test
runner sessions completed; no Java started. Historical intentional Fake
CLEANUP_BLOCKED fixtures remain retained; no unknown process cleanup performed.

## Append-only generation completion evidence accepted (2026-10-29)

Dedicated completion record now preserves original CAS-bound receipts; both
entry points fence existing/late completion against pending-slot replay. Startup
keeps strict generation raw receipts unchanged, with causes/interrupted projection
and nonterminal denial intact. Advancing-clock new Manager/service re-read passes;
ordinary backup normalization unchanged. Fresh150PASS plus affected27PASS;
API build/typecheck/scopedlint/diff PASS. Independent Sol High8/8hashes,0/0/0,
limited ACCEPT. Initial100/1(default5s) retained; repeated full CAS scans replaced
by one complete post-write proof plus exact metadata checks, deadline unchanged.
No success projection, recovery clear, ready or API is enabled. Next: reviewed
normal post-generation lifecycle/save policy and final readiness projection,
then actual HTTP/UI and isolated real acceptance. V2 IN PROGRESS;P7 STOPPED.
See WORLDS_V2_GENERATION_COMPLETION_2026-10-29.md. No Git upload.

## Dedicated generation slot lease integration (2026-10-29)

Final independent Sol High acceptance:7/7hashes,140PASS/0FAIL/0pending,
P1/P2/P3=0/0/0, limited ACCEPT. Pending checkpoint below superseded only for
backend lease/owner composition. No API/ready/receipt/real Java gate passed.

Backend commitPublishedSlot now owns a dedicated mutation lease and close-drain
lifetime, distinct from read-only inspection. Pending typed descriptor remains
strict; installed active requires its original durable intent. Write guards
cannot escape or be reused by later leases. No snapshots/receipts/causes/cache
are changed, and no route is mounted. Fresh140PASS (service94+execution46);
API build/typecheck/scopedlint/diff PASS; source independent0/0/0; final7hash
readback PENDING at checkpoint. Prior87 is an overlapping subset, not added.
Next: crash-resumable final evidence/receipt protocol (original receiptDigest
is bound by immutable CAS intent), then readiness/lifecycle policy and HTTP/UI.
See WORLDS_V2_GENERATION_SLOT_LEASE_2026-10-29.md. P7 STOPPED; no Git upload.

## Generation slot CAS primitive accepted (2026-10-29)

Unmounted backend slot writer now binds a dedicated immutable intent, opened
stage/intent identities, old-slot CAS, fresh pre/post physical proofs and all
non-slot controls. Explicit pre-rename continuation and post-rename read-only
confirmation tested; orphan/drift evidence retained. Final87PASS; API build/lint/
diff PASS; independent Sol High5/5hashes, P1/P2/P3=0/0/0, limited ACCEPT.
No production mutation lease/API/receipt settlement/ready or real OS crash
acceptance. Original82/86reports retained. Next: dedicated write-lease/lifetime
composition before settlement and lifecycle-ready policy. V2 IN PROGRESS.
See WORLDS_V2_GENERATION_SLOT_2026-10-29.md. P7 STOPPED; no Git upload.

## Protected generation startup composition (2026-10-29)

Final independent Sol High evidence readback:8/8hashes, P1/P2/P3=0/0/0,
limited ACCEPT. The pending checkpoint below is historical. New72PASS and reused
160 remain separate; this is Fastify/Fake evidence, not actual Minecraft. No
slot CAS, receipt settlement, ready or recovery API is signed off.

Real app startup now classifies the known pending generation descriptor into a
reserved cause without deleting external/unknown gates. Dedicated inspection
receives that exact cloned descriptor and performs full physical proof. The old
import auditor recognizes only fully evidenced schema6 with no import work;
other/failed/missing/mixed evidence remains blocked. Fresh state-store and cached
state-store Fastify reconstruction covered, actions closed, no slot promotion.
Fresh72PASS; unchanged execution46/import114 reused separately. Earlier65/1,
226/1,231/1 retained; no fresh232PASS claim. Source review0/0/0, API build/static
PASS; final8hash independent evidence readback PENDING at this checkpoint.
See WORLDS_V2_GENERATION_STARTUP_2026-10-29.md. V2 IN PROGRESS;P7 STOPPED.

## Leased inspection accepted (2026-10-29)

Independent Sol High final readback:4/4hashes,4files292PASS/0FAIL/0pending,
P1/P2/P3=0/0/0, limited ACCEPT. Build/typecheck/scopedlint/diff PASS.
Prior review quota failure and initial57/290reports retained. No recovery unlock,
slot/receipt settlement or Java/API acceptance. Next: accurately classify the
known protected-generation startup cause without waiving unknown/external causes,
then compose resumable recovery. No Git upload; P7 STOPPED.

## Leased generation inspection checkpoint (2026-10-29)

Implemented unmounted runGenerationInspection / inspectPublished: existing
instance lease covers read-only current-state proof and recheck; exact owner
receipts/journal/causes, repeated sync authorization and close-drain checks.
No slot/receipt settlement, recovery unlock, startup permission or HTTP wiring.
Independent Sol High initial review found two P2s (release-await cause drift,
unrelated historical receipts wrongly rejected); both fixed, delta source review
P1/P2/P3=0/0/0. Fresh evidence signature still PENDING at this checkpoint.
Initial focused57PASS and affected290PASS preserved; neither certifies the later
two corrections. Fresh four-suite reviewed report is running; do not overlap it.
API build/typecheck/scopedlint PASS; final report must be read before signoff.
Five-hour usage99%, weekly47%, ordinaryUsageAllowed=true; not claimed exhausted.
No reset redeemed. See WORLDS_V2_GENERATION_INSPECTION_2026-10-29.md.

## Current-state proof independent acceptance (2026-10-29)

Independent GPT-6.1 Sol High: limited ACCEPT, P1/P2/P3=0/0/0; 7/7 candidate
hashes verified. Affected 21 files: 639 PASS/0 FAIL; focused 49 is included.
Original 638 PASS/1 FAIL and deliberate Fake CLEANUP_BLOCKED evidence retained.
Supersedes the earlier PENDING checkpoints below only for read-only current-state
proof and typed startup explanation. No recovery unlock, slot/receipt settlement,
startup permission or real Java acceptance. Next: dedicated leased, resumable
recovery composition and legitimate post-generation save policy before API/UI.
V2 remains IN PROGRESS. No Git upload. P7 STOPPED.

## Current-state proof fresh checks (2026-10-29)

Affected21files639PASS/focused49PASS(overlap);API build/typecheck/scopedlint/diff
PASS. Original638/1fixture setup observation timeout retained, resource cause
UNKNOWN. Event-driven fixture wait/owner-drain independently approved, no timeout
or business assertion relaxation; deliberateFakeCLEANUP_BLOCKED evidence retained.
Global startup classificationP2closed; final7hash/evidence signature PENDING.
Still read-only: no slot/receipt settlement, cause replacement, clear or API recovery.
See WORLDS_V2_GENERATION_CURRENT_STATE_2026-10-29.md. V2 IN PROGRESS;P7 STOPPED.


## Latest: generation current-state proof (2026-10-29)

Read-only first published generation proof now binds birth actual config bytes,
slot, oldguard, exact newborn level/identities and stable complete current tree.
Typed startup pending descriptor preserves unknown/global-failure recovery and
never promotes/clears; app external causes untouched. Focused49PASS; staticPASS.
Affected integration/final independent evidence review PENDING at checkpoint.
No new Java, slot/receipt writes, recovery endpoint or startup permission.
Next: explicit leased recovery with resumable slot CAS and lifecycle-ready policy.
See WORLDS_V2_GENERATION_CURRENT_STATE_2026-10-29.md. V2 IN PROGRESS;P7 STOPPED.


## Latest: pending generated catalog publication (2026-10-29)

Schema6 preserves old entry and adds the same generated UUID with immutable birth
binding. Dedicated history-backed inspection is available through GET/API/UI:
inspection-required, nullactive, no mutation/activation;3language pending badge.
No old slot promotion or generation writer production enablement.
API624affectedPASS/Web25PASS/contracts7PASS;typecheck/scopedlint/build/diff PASS.
Independent Sol High0/0/0 bounded ACCEPT,16/16 hashes. Newrace fixes and historical
failed reports retained. No Java/real browser in this unit; old realPASS not reused.
Next: completion/recovery/startup verification and actual create/generate UI wiring.
See WORLDS_V2_GENERATION_PUBLICATION_2026-10-29.md. V2 IN PROGRESS;P7 STOPPED.


## Latest: birth evidence safety closure (2026-10-29)

Immutable inspection-only birth evidence independently accepted Sol High0/0/0,
6/6 hashes.13files327PASS;focused25PASS overlaps. Typecheck/scopedlint/diff PASS.
Both P2 fixed/tested: synchronous guard after directory IO/before wx and strict
final readback after live callback. No new Java or production mutation gate opened.
Next: completed birth consumption/catalog publication with scoped recovery/startup
integration. Old real PASS belongs to earlier candidate; never retroactively bind.
See WORLDS_V2_GENERATION_BIRTH_2026-10-28.md. V2 IN PROGRESS;P7 STOPPED.


## Latest: immutable generation birth evidence (2026-10-28)

Strict same-UUID/operation/candidate/live-exit birth evidence writer implemented
in internal runner. Exclusive persisted receipt; read inspectionOnly, no catalog
entry/recovery release. Focused PASS; affected integration and independent Sol
High review PENDING at checkpoint. Typecheck/scoped lint PASS. No Java in unit;
prior real candidate PASS is historical for its earlier code, not this writer.
Next: finish review/fault evidence, then birth consumption/catalog publication.
See WORLDS_V2_GENERATION_BIRTH_2026-10-28.md. V2 IN PROGRESS;P7 STOPPED.


## Latest: real candidate generation business PASS (2026-10-28)

Timestamp-only fix independently accepted0/0/0,12/12 hashes;316affectedPASS.
New fresh56d1b65c real run businessPASS:2normalownedJava closed/force0, oldtree
unchanged, samekey no resend, manager/generation drain complete, sources unchanged.
Diagnostics NOT_ASSESSED; historical48288d5f BLOCKED/BOM Java0 retained. Independent
new real-evidence readback accepted0/0/0 (limited candidate business only). No birth/catalog publication or recovery release.
Next: durable birth binding/publication, then startup/API/UI integration.
See WORLDS_V2_GENERATION_TIMESTAMP_2026-10-28.md. V2 remains IN PROGRESS;P7 STOPPED.


## Latest: real generation timestamp incompatibility (2026-10-28)

Runner independently accepted0/0/0; actual fresh-copy run BLOCKED after2normal
owned Java exits/force0/sourceUnchanged. Confirmed only properties generated-date
comment changed;69values unchanged, old inventory equals pinned guard. First
BOM-only prelaunch failureJava0 and actual failed scene both retained.
Narrow same-file/date-only post-owned-exit fix:316affectedPASS/115focusedPASS
(overlap), staticPASS. Independent fix review PENDING; new real validation pending.
See [actual evidence and fix](WORLDS_V2_GENERATION_TIMESTAMP_2026-10-28.md).
No replay of consumed scene; no world birth/publication or production enablement.


2026-10-28 follow-up: independent GPT-6.1 Sol High is now available and accepted
the unmounted generation runner P1/P2/P3=0/0/0,6/6 frozen hashes. Prior capacity
failures retained as historical. Actual Minecraft generation, birth/publication
and production integration remain OPEN; preparing one bounded isolated run.


## Latest: unmounted controlled generation coordinator (2026-10-28)

Coordinator implemented: one-attempt receipt/seal, sealed physical recheck,
registered identity, owned start/stop, exact exit/close, candidate-only observation.
Unsafe cleanup retains owner/CLEANUP_BLOCKED; no replay/kill/recovery release.
12files300PASS; final13runnerPASS overlaps; typecheck/scoped lint/diff PASS.
Required independent Sol High review PENDING (two Sol High capacity failures; no substitute).
No Java/production route/birth publication. Do not enable before mandatory Gate.
See [runner checkpoint](WORLDS_V2_GENERATION_RUN_2026-10-28.md).


## Latest: exact owned-child exit verification (2026-10-28)

Read-only in-process launch binding now checks the same adapter/runtime/launch/PID,
ready/spawn, execution owner, owned stop completion and actual exit0/null-signal/
close without errors. No stopped-status inference or reconstructed witness.
86affectedPASS (Fake closure30/candidate12/owned Node runtime44), static PASS;
independent Sol High0/0/0 bounded ACCEPT,5/5 hashes. No Java/start/stop or recovery
release added. Next: compose an owned lifecycle/cleanup coordinator with sealed
physical proof before controlled start, then stopped birth/catalog publication.
See [owned exit checkpoint](WORLDS_V2_GENERATION_OWNED_EXIT_2026-10-28.md).


## Latest: dedicated generation admission (2026-10-28)

Backend-only admission now persists strict one-attempt receipts before callback,
rechecks exact parent/causes/store after preflight, requires runtime authorization
and owner callbacks, and preserves permanent replay/unknown gates. Affected17files
384PASS; final strengthened46PASS overlaps. API typecheck/scoped lint/diff PASS.
Independent GPT-6.1 Sol High0/0/0 ACCEPT,5/5 hashes. No Java or production route.
Next: owned-child lifecycle/cleanup retention, controlled run and birth publication.
See [admission checkpoint](WORLDS_V2_GENERATION_ADMISSION_2026-10-28.md).


## Latest: one-time execution storage (2026-10-28)

Strict execution receipt metadata + orphan/startup masking + permanent replay,
schema5 seal/anchor/closed receipt set implemented. Affected13files332PASS,
execution24PASS included; static PASS, independent Sol High0/0/0 ACCEPT,
6/6 candidate hashes. No execution admission/start/birth/recovery opening.
Next: dedicated admission binding and owned-child cleanup, then controlled run.
See [execution evidence](WORLDS_V2_EXECUTION_STORAGE_2026-10-28.md).

## Latest: complete preparation proof (2026-10-28)

Dedicated committed14/seven-checkpoint metadata and physical guard/controls
verifier implemented, still read-only/no execution permission. Existing initial
readback remains strict. Affected nine-suite239PASS/0FAIL; lint/typecheck/diff
PASS. Sol High0/0/0 proof ACCEPT,9/9 frozen hashes matched. Execution marker,
orphan-receipt protection, owned-child cleanup and actual start/birth/publication
are still OPEN. See preparation document's follow-up section.

## Latest: private owned launch facts (2026-10-28)

Existing runtime latest-only internal launch observation implemented; separate
spawn/error/exit/close and exact owner/child/ready/stop facts, no success inference.
Runtime44PASS, lint/typecheck/diff PASS; independent Sol High delta0/0/0 ACCEPT,
frozen readback5/5 matched. No generation caller or real Java run. Next: explicit
generation lifecycle coordinator and same-UUID birth/publication, retaining
inspection on lost witness. See [owned launch](WORLDS_V2_OWNED_LAUNCH_2026-10-28.md).

## Latest 2026-10-28: complete V2 preparation (default not mounted)

Existing creator now has a stopped/first-only internal V2 branch: one UUID14,
catalog4 reservation, pinned guard, config/pending slot, committed preparation.
Live GET/replay/events stay gated; app startup cannot promote generation pending.
Nine affected suites226PASS; OS3boundariesPASS/6ownedchildrenclosed/Java0.
Static checks PASS; independent Sol High0/0/0 ACCEPT, candidate12/12 and
OS35/35 hashes matched. No production caller, actual birth/start/publication or
recovery clearance. Next: dedicated owned lifecycle evidence and birth binding.
See [preparation acceptance](WORLDS_V2_GENERATION_PREPARATION_2026-10-28.md).

## 2026-10-28 continuation

Unmounted read-only generation candidate observation implemented; bounded
NBT metadata is parsed from exact captured file bytes. Independent review P2
race closed. Affected six-suite116PASS/0FAIL, static checks PASS; Sol High
final0/0/0 ACCEPT,5/5 candidate hashes matched. No actual birth/loading/start/
publication/recovery authority or production caller. Next: creator/controlled
lifecycle continuation using same UUID and existing protections. See
[candidate observation](WORLDS_V2_GENERATION_OBSERVATION_2026-10-28.md).
Earlier quota-exhaustion entries below are historical; latest query allowed use.

Dedicated initial reservation metadata readback17PASS, Sol High0/0/0 ACCEPT;
unchanged gates, no physical birth/start permission. Typecheck/scoped lint/diff
PASS; affected head/store/readback integration77PASS/0FAIL. Current quota weekly99% used,
ordinary allowed. Next: physical birth verification and constrained lifecycle
continuation, not a relaxation of initial reservation readback.

Generation catalog schema4 reservation implemented but UNMOUNTED: exact UUID
from persisted14, no new present entry/physical identity, old consumers closed.
Affected head/catalog59PASS + legacy store14PASS; lint/typecheck/diff PASS.
Independent Sol High delta0/0/0 accepts bounded unit, final hash readback7/7 matched.
No production caller/start/birth confirmation; next is dedicated reservation
readback and stopped-world birth verification, then lifecycle/startup integration.

Generation schema14 journal storage now preserves/binds the exact reserved UUID;
generic startup/confirmation keeps it gated. Unmounted: no catalog/start writer.
Affected five-suite119PASS and strengthened delta21PASS (overlapping); scoped
lint/typecheck/diff PASS. Sol High delta0/0/0 accepts storage; replacement
regression110PASS. Final Sol High frozen readback10/10 hashes,0/0/0 ACCEPT.
Previous group freeze is historical after these shared changes. See generation
identity checkpoint below; Phase1/V2 remains IN PROGRESS.

New-world identity continuation: rejected a catalog-presence guard after
76PASS/4FAIL; exact rollback restored legacy77PASS. Synthetic gap test1PASS;
unmounted strict reservation proposal/classifier10PASS, API typecheck/scoped
lint/diff PASS. No durable generation identity or new startup authority yet.
Independent Sol High pure-data review0/0/0 ACCEPT. See
[generation identity](WORLDS_V2_GENERATION_IDENTITY_2026-10-27.md).

Latest continuation: first replacement + ordinary import group settlement now
has 16 focused PASS and 1 authenticated Fastify reconstruction PASS; independent
Sol High bounded review0/0/0. This changes the older frozen runtime candidate.
Affected integration224PASS and OS group recovery2boundariesPASS/4childrenclosed;
final Sol High readback0/0/0, candidate10/10 and OS source31/31 matched.
Bounded checkpoint ACCEPT. Production main stays
disabled. Mixed activation/replacement histories remain gated. See
[group recovery checkpoint](WORLDS_V2_IMPORT_GROUP_RECOVERY_2026-10-27.md).

## Current continuation: mixed protection and actual replacement executor

Latest runtime/HTTP/UI continuation: app-owned startup/close accepted0/0/0;
HTTP212PASS, Web49PASS and independent bounded review0/0/0. Broader Web334PASS,
Contracts34PASS; root lint/typecheck/build/diff PASS. Real frontend+
Fastify synthetic-browser360/768/1440 all3PASS, owned children closed/forced0,
Java0; browser readback accepted0/0/0. Default production main flag stays absent and
write routes are not mounted. Mixed histories/import causes remain gated.
Real isolated Vanilla replacement business PASS:2normal Java starts/stops,
source/world boundaries preserved, no forced cleanup. Independent result
readback accepted0/0/0; diagnostics NOT_ASSESSED, existing host/network warnings kept.
Same-process Manager reconstruction is distinct from the5OS-boundary checks. See
[HTTP/UI evidence](./WORLDS_V2_REPLACEMENT_HTTP_UI_2026-10-27.md).
The following earlier UNMOUNTED checkpoint is preserved historical evidence.

Current candidate: test-results/worlds-v2-replacement-runtime-candidate-2026-10-27.json.
Independent final bounded readback0/0/0 accepted52source/test+15report/log hashes,
67/67matched. This is not Phase1/V2 Final or production enablement.
This continuation's owned tests/browser/Java processes all exited; isolated data,
guards and logs are retained. No commit/push. Next: mixed transition/import
recovery and new-world immutable identity, before broad production enablement;
then restic/scheduling/queue/retention/final UI. Do not reset to old HEAD or
repeat the completed first-replacement acceptance without a source-related need.

Safe continuation checkpoint: latest quota primary98%used/2%remaining,
weekly78%used/22%remaining, ordinary use allowed. No reset redeemed. All tests
started in this continuation exited; owned OS child close confirmed. No Java or
real world mutation. Next writer resumes application recovery/close integration
from this dirty tree and accepted execution candidate; do not restart Phase0.

Latest: current-state/birth proof179PASS and dedicated outcome settlement115PASS
accepted independently by Sol High0/0/0. Historical113PASS/2default5s failures and
focused2PASS (68notrun) remain preserved; no deadlines/assertions weakened.
Executor shutdown76PASS, independent Sol High0/0/0: close waits for owned work,
deadline reports CLEANUP_BLOCKED without releasing leases; late close blocks both
world renames. Fresh independent OS reconstruction/explicit settlement5PASS;
four incomplete boundaries stay gated, only complete publication can explicitly
settle, no file replay. Latest report71585dae-604a-49e6-bd44-57c135aaa706.
Strict replacement approval contract added; full Contracts33PASS. Independent
Sol High final bounded review0/0/0;33source/test and4report hashes matched.
All new replacement execution/recovery
remains UNMOUNTED: app shutdown/startup, mixed live history, HTTP/UI and real
Minecraft replacement acceptance remain open. No overall recovery or V2 PASS.

Mixed immutable prefix integration60PASS, independent Sol High0/0/0 after the
late-phase test coverage fix. Actual first-transition replacement backend now
implemented as an UNMOUNTED candidate, with live inspection retained even after
publication. First executor24PASS/6FAIL exposed owned active-journal classification;
minimal correction and mandatory reached-point assertions now under validation.
Fresh affected280PASS and independent Sol High0/0/0 now close that bounded
executor correction. Five owned OS interruption/restart cases passed with
retained data/guards, stable replay ID and recovery still closed, all children
closed, Java0; independent process evidence readback pending.
No runtime write endpoint or user-facing replacement availability. Earlier hashes
are historical for this changed candidate. See
[execution continuation](./WORLDS_V2_REPLACEMENT_EXECUTION_2026-10-27.md).

## 2026-10-27 06:18 continuation: publication prerequisites

Quota naturally reset; no competing test runner found. Upload journal ownership
now includes replacement references and canonical UUID matching; independent
P2 case mismatch fixed Attempt1, final62PASS and Sol High0/0/0 accepted.
Exact revision/history CAS invalidation implemented; final94PASS and independent
Sol High source/evidence0/0/0 acceptance (metadata gate tightening only).
At the start of this continuation completion/executor/recovery were unavailable.
The completion primitive is now implemented below; executor/recovery remain open.
Mandatory immutable approval and full physical verification requirements remain.
See [publication continuation](./WORLDS_V2_REPLACEMENT_PUBLICATION_2026-10-27.md).

Latest follow-up: explicit schema13 approval storage accepted100PASS; retained
file-copy proof accepted63PASS after active/archive P2 fix. Pure catalog approval
and combined immutable snapshots accepted72PASS after mixed-schema downgrade P2
fix,0/0/0 each. Original-file admission binding now has72PASS and static checks;
its independent review subsequently accepted0/0/0. New schema13 pending admission
requires exact first5 markers/digest/phase and original catalog identity through
the final commit read. Corrected CAS/race focused130PASS; final delta review
subsequently accepted0/0/0. Bounded installed-file29PASS and completion83PASS
primitives also accepted0/0/0; post-publication failure keeps recovery closed.
Latest journal freshness/current focused candidate259PASS across8suites accepted
by independent Sol High0/0/0. API build/scoped lint/diff PASS. Broader408PASS is
predelta, not current full-suite proof. Executor/HTTP/UI/startup recovery and
actual replacement acceptance remain open; these new primitives are unmounted.

Final test-only journal-authority delta:44PASS, independent Sol High0/0/0;
five added cases are not included in the earlier259 report. Reports overlap,
so do not sum them as one run. Final API typecheck/scoped test lint/diff exit0.
27-file candidate/report hash artifact saved under test-results as
worlds-v2-replacement-publication-candidate-2026-10-27.json; independent Sol High
verified all27file/two-report hashes and accepted bounded checkpoint0/0/0.
Continue executor/prefix physical integration and
dedicated recovery next, not a new Phase0. V2 remains IN PROGRESS.

08:18 test-only follow-up: activation-only projector rejects schema12/13
replacement kind/payload/both without mutation. Focused26PASS, API typecheck,
scoped lint/diff exit0; independent Sol High0/0/0 accepted. Product unchanged;
original27file/two-report hashes rechecked. This is a rejection guard, not mixed
history integration. Latest quota3% primary/38% weekly remaining; checkpoint safe.

## 2026-10-27 current: replacement history and protection

Mixed structural history/catalog checks implemented, including inverse retirement
bindings. Added unmounted immutable old-world guard/preserved-tree verifier,
with correct distinct manifest-prefix and world-relative digests. Final focused
51PASS/0FAIL, API typecheck/scoped lint PASS; independent old-world protection
review P1/P2/P3=0 accepted. Pending-only reservation review closed its P3 coverage
gap, accepted67PASS. Properties-copy delta accepted17PASS; both independent Sol
High reviews P1/P2/P3=0. Latest combined72PASS/0FAIL, API typecheck/build/scoped
lint/diff PASS; independent combined evidence accepted0/0/0 after15hash/report
readback. Earlier affected272PASS
predates last9 tests/source delta and is not current full-suite acceptance.
Replacement remains unavailable and schema12 recovery remains closed.
No Minecraft started in this unit; existing real activation evidence is separate.
See [protection checkpoint](./WORLDS_V2_REPLACEMENT_PROTECTION_2026-10-27.md).

## 2026-10-27 current: replacement intent inspection

Schema12 strict intent and permanent world-replace request evidence implemented;
all states remain recovery gated, no executor or writable route. Two independent
P2 startup/receipt findings repaired with actual buildApp and stored-evidence
tests. Focused32PASS, affected106PASS, Contracts32PASS; API/Web typecheck, API
build/scoped lint/diff PASS. Sol High source/final evidence P1/P2/P3=0; inspection
checkpoint accepted. Mixed-transition structural reading is now under review;
physical retired-world proof and all replacement execution remain unavailable.
See [replacement intent](./WORLDS_V2_REPLACEMENT_INTENT_2026-10-27.md).

## 2026-10-27 current: unified transition preparation

01:16 scheduled continuation resumed after natural quota reset. Explicit
retirement projection, old activation adapter and strict catalogschema3 unified
head compatibility implemented; replacement execution remains absent.
Focused64PASS, affected192PASS; API typecheck/build/scoped lint/diff PASS.
Fresh4boundary OS recovery PASS(23hashes/eightclosedchildren/zeroJava), browser
360/768/1440 all3PASS with gracefulownedcleanup. Independent Sol High final
source/evidence review P1/P2/P3=0 for activation-only schema3 compatibility.
Actual replacement intent/execution and full V2 remain incomplete. See
[transition checkpoint](./WORLDS_V2_TRANSITION_HEAD_2026-10-27.md).

## Current development: replacement preflight

Read-only replacement-plan API and strict contracts are implemented, binding
current immutable lineage and uploaded source. Execution explicitly unavailable;
no replacement data writes, backups or new identity allocation. Final affected
155PASS/0FAIL, Contracts32PASS; API typecheck/scoped lint/diff PASS.
Independent GPT-6.1 Sol High source/final evidence review P1/P2/P3=0; bounded
read-only preflight checkpoint accepted. Actual replacement remains unavailable.
Next is protected replacement execution and its identity/history/recovery safety
design review; do not infer execution authority from the preview. See
[replacement checkpoint](./WORLDS_V2_REPLACEMENT_PLAN_2026-10-26.md).

## Latest: activation confirmation and execution UI — IN PROGRESS

Real pre-execution review subsequently closed P1/P2/P3=0. First real run
identified Vanilla26.3/DataVersion5023 standard namespaced dimensions rejected
by the conservative old layout gate. Attempt1 repaired this exact case;
custom/unknown/mixed layouts remain blocked. Focused46PASS, affected180PASS.
Real retry PASS: original/imported/returned worlds loaded in three normal
Minecraft starts/stops, both dormant worlds intact, source unchanged. A separate
OS Manager recovery observation PASS with unchanged world/config bytes and no
Minecraft start. Fresh synthetic browser360/768/1440 all3PASS. Independent Sol
High accepted these scoped business/evidence results with P1/P2/P3=0.
Main local activation composition is now wired. Final entry/API/auth checks:
148PASS/0FAIL/0pending across3files; API build, scoped main lint and diff PASS.
Independent GPT-6.1 Sol High accepted local exposure P1/P2/P3=0 after parsing
the final report and reviewing the one-line local-only composition delta.
Strict diagnostics NOT_ASSESSED; V2 remains IN PROGRESS.
See [real activation](./WORLDS_V2_REAL_ACTIVATION_2026-10-26.md). Prior unavailable
review and first blocked run remain historical evidence, not erased.

Exact name/dialog confirmation, persisted original approval/key, manual same-key
unknown checks, GET-only operation resume, fresh operation+catalog verification
and instance/language isolation are implemented. Frontend31PASS; affected API
148PASS/5files before final untouched-import fix; final affected133PASS/3files.
Current-source independent OS interruption4boundaries PASS, all children closed,
partial2gated/complete2confirmed, zero Java. Actual React+Fastify synthetic
browser360/768/1440 PASS, no Java, graceful owned fixture exit0. Historical failed
reports/traces preserved. Independent Sol High final delta review completed after
the reported quota reset: P1/P2/P3=0, including current22/22hash OS evidence.
Earlier unavailable/PENDING interval remains recorded. Those interruption
results predate the standard-layout repair; they are historical, not a fresh
current-source crash signoff. V2 final remains incomplete. See
[execution UI](./WORLDS_V2_ACTIVATION_EXECUTION_UI_2026-10-26.md).

## Previous: read-only activation UI preparation — IN PROGRESS

Library now exposes a separate default-off activation capability for Vanilla
26.3; frontend target selection and three-language preflight use existing APIs.
No activation mutation is sent by the UI. Contracts31PASS, affected web12PASS,
API composition/default2PASS; typecheck/scoped lint/diff PASS. Independent Sol
review version-capability P3 corrected; final delta2PASS, independent Sol High
P1/P2/P3=0 for this checkpoint. Confirmation,
durable UI request/unknown handling, browser and real loading remain incomplete.
See [UI checkpoint](./WORLDS_V2_ACTIVATION_UI_2026-10-26.md).

## Previous: explicit return-world source provenance — repeated writes still pending

Latest shared composition: trusted buildApp flag worldActivationExecution
(defaultabsent/false, main does not supply it) composes activation with the same
OperationService used by standard GET and WebSocket. No request/env activation
switch. Explicit construction mounts executor after local dependencies; plan
availability reflects executor presence, loadVerified staysfalse. Full composed
GET/WS/replay scenario1PASS and composed authentication negative1PASS. Contracts31
PASS, API typecheck/build/scoped lint/diff PASS after mechanical test DTO cleanup.
Independent Sol High source/composition delta P1/P2/P3=0 within this checkpoint.
Final affected4suites132PASS/0FAIL,exit0,123.39s (world102,app27,WS1,stream2).
After mechanical unused-variable test DTO cleanup, three composition/auth/default
off cases PASS again,exit0. Full report and delta report retained separately:
`test-results/worlds-v2-shared-composition-final-2026-10-26.json`,
`test-results/worlds-v2-shared-composition-delta-2026-10-26.json`.
These are affected modules, not full API/repository regression or real Minecraft.
See [shared composition](./WORLDS_V2_SHARED_COMPOSITION_2026-10-26.md).
Main activation remains closed pending UI/capability/browser and real world
loading acceptance. Not final V2 or full repository PASS; no Git/P7/Java actions.

Previous HTTP execution test checkpoint: manually mounted candidate now exercises
actual WorldActivationService through real Fastify/auth/session, durable head,
journal and isolated files. Covers success/replay/conflict, stale revision,
8negativewritevariants, revoked/expired sessions after source awaits, and unknown
result replay protection. Final affected HTTP/startup selection10PASS/89filtered,
exit0; not a full API run. API typecheck/scoped lint/diff PASS. Independent Sol
High candidate test/evidence review P1/P2/P3=0, limited to this fixture.
See [HTTP execution evidence](./WORLDS_V2_HTTP_EXECUTION_2026-10-26.md).
Production GET/WS still uses the app's own service while the candidate executor
fixture has a separate service. MUST_COMPLETE: one shared production operation
composition, event/query tests, truthful availability, then route/UI exposure.
No production activation write route, Java/real loading, final V2 or Git upload.

Previous startup checkpoint: production read-only startup now uses head-aware
history recovery under the existing coordinator, preserving schema1 first-only
compatibility, phase order, closed admission, cancellation before confirmations
and close/join behavior. Affected138PASS/4files,exit0; strengthened close proof
and API preparation2PASS/91filtered. Independent Sol High startup/source/evidence
P1/P2/P3=0 after closing one close-test P3.

Strict activation plan/approval contracts and an UNMOUNTED route candidate now
exist. Contracts31PASS; API typecheck/scoped lint/diff PASS. Plan explicitly
executionAvailable=false; absent executor rejects without journal/config changes.
Independent Sol High candidate review P1/P2/P3=0, not positive execution signoff.
See [startup/API checkpoint](./WORLDS_V2_STARTUP_API_2026-10-26.md).
Next: actual executor HTTP integration with stale/session/CSRF/unknown-result
tests, then truthful availability and UI. No production activation writer or UI,
real Java acceptance, final V2 PASS, Git publication or P7 change.

Previous continuation: importer optional whole-history recovery consumes exact
server/operation/transaction/journal-digest proof and synchronously confirms only
owned imports/activations. Failure preserves gates; unrelated causes are never
cleared. Fresh actual4OS-process cases: partial2interrupted/gated; complete2
succeeded with exactworldId and no own gate. No replay,0Java,allchildrenclosed.
Independent Sol High source/process delta P1/P2/P3=0;22/22hashes match.
Final affected2suites97PASS/0FAIL,exit0,94.38s; roundtrip4225ms/5000ms.
API typecheck/build/scoped lint/diff PASS. See
[history consumption](./WORLDS_V2_HISTORY_CONSUMPTION_2026-10-26.md).
Production startup option remains unmounted: next is bounded startup/order and
cancellation integration with real Fastify verification, then strict API/UI.
Not full V2 PASS; P7 STOPPED; no Git publication.

Previous continuation: unmounted live-history reader verifies durable head,
protections, persistent active slot/config, original import sources and
active/inactive world contents. It performs no operation confirmation/repair.
Four actual owned Node process interruption/restart boundaries PASS across
three transitions each; partial heads reject, complete heads physically verify,
all operation recovery gates remain closed.0Java starts; children closed.
Source hashes22/22 match, independent GPT-6.1 Sol High scoped P1/P2/P3=0 after
three source-validation P2s were fixed; seven focused cases PASS.
Final affected2suites93 PASS/0FAIL,exit0,93.30s; roundtrip4151ms under unchanged
5000ms. API typecheck/build/scoped lint/diff PASS; final report
`test-results/worlds-v2-live-history-final-2026-10-26.json`.
See [live history evidence](./WORLDS_V2_LIVE_HISTORY_2026-10-26.md).
Importer proof consumption, exact final operation confirmation and full startup
integration remain pending. This is not production recovery or final V2 PASS.

Previous checkpoint: bounded timing diagnosis and same-inspection proof reuse
completed. Fresh affected regression100 PASS/0FAIL/3files,exit0,89.03s; three-hop
roundtrip4720ms under unchanged5000ms with maxWorkers2. API typecheck/build,
scoped lint/diff PASS. Report:
`test-results/worlds-v2-sol-timing-final-2026-10-26.json`.
The earlier94PASS/1FAIL result remains historical evidence, not overwritten.
Two fresh source checks plus late journal/head/physical checks remain; no
cross-request cache or public proof DTO. New stale-proof/fresh unfinished-journal
negative tests pass. Independent GPT-6.1 Sol High source delta P1/P2/P3=0.

User2026-10-26 disabled Astra for subsequent LT acceptance. Applicable advanced
and final Gates now use independent GPT-6.1 Sol High, with all checks and prior
attribution preserved; AGENTS/model routing updated. No Astra invocation here.
See [timing/routing evidence](./WORLDS_V2_TIMING_2026-10-26.md).
This clears the current module timing check only, not performance under every
load or repeated startup recovery. Next: multi-transition OS-process recovery,
then bounded startup/cancellation and confirmation API/UI. V2 IN PROGRESS,
activation writer/UI unmounted, no Java or Git publication; P7 STOPPED.

Previous execution checkpoint: historical physical protection is shared with the
existing first reconciler. An optional, unmounted repeated executor now binds
guard provenance, reserves/completes the catalog head, and checks both live trees
and protection at publication boundaries. Final-check failure persists pending
inspection without rewriting terminal journals. No production writer/API/UI or
repeated restart acceptance is enabled.

Latest affected validation:94 PASS /1 FAIL across3 files, exit1; the three-step
roundtrip exceeded unchanged5000ms (5042ms). Report:
`test-results/worlds-v2-repeated-executor-final-2026-10-26.json`.
Earlier targeted7PASS included4598ms roundtrip and6 publication corruption cases,
but does not override this failure. API typecheck/build/scoped lint/diff PASS.
Subsequent independent review also closed full-journal publication integrity:
the actual committed snapshot is compared before/after physical checks and used
for the head. Two targeted checkpoint-corruption cases PASS; the latest matrix
is separately retained, not a replacement for the failed affected run. Scoped
source reviews have no remaining P1/P2/P3; timing Gate remains failed.
Repeated activation remains BLOCKED for timing and unfinished startup proof.
Next: bounded cumulative-time diagnosis preserving all checks and5000ms, then
exact multi-transition startup recovery. No Git upload or real Java execution.

Current continuation: catalog schema2 adds a durable activation head using the
existing protected publication/revision mechanism. Reservation persists pending;
completion pins the full ordered history, preceding prefix and exact intent.
Pending heads gate list readiness/new imports. Structural audits reject missing
tails, altered history or a catalog-only rollback. Schema1 remains unchanged;
old activation history is not silently adopted. No head writer is mounted.

Affected5 suites122 PASS before the final revision-binding fix; the six head
tests passed again after it. API typecheck/scoped lint/diff PASS. Independent
Sol High and advanced reviews found no remaining P1/P2/P3 in their source scope;
one stale journal-approval P2 was fixed and independently closed. This is not
crash/repeated-activation/real Minecraft acceptance. Coordinated rollback of both
catalog and journal, or total evidence deletion, cannot be disproved locally.
See the durable-head section of the history checkpoint. Next is guarded history
physical verification and repeated executor wiring, still not activation UI.

Schema11 now persists activation-guard provenance with explicitly null import
fields; schema10 import evidence remains compatible. A source selector binds
an inactive world to its latest departure guard or unique original import.
History validation verifies exact prior guard transaction, identity and content
bindings. No activation writer/API/UI is enabled. Durable head and full repeated
physical recovery remain pending, not waived by structural checks.

Focused source/history/journal/operation tests55 PASS; affected import/journal
integration78 PASS before the final guard cross-reference extension. Reports:
`test-results/worlds-v2-source-final-2026-10-26.json` and
`test-results/worlds-v2-source-provenance-2026-10-26.json`.
Independent source delta reviews P1/P2/P3=0 after closing a masked-test P3.
No real Minecraft or new browser acceptance. Changes after bd0f932 are local;
no further Git publication is authorized.

## Previous: structural activation-chain checks added; repeated writes still pending

Sequence/predecessor validation now rejects gaps/forks, inconsistent permanent
world/name/directory bindings and reused operation/guard evidence. First-only
physical recovery remains enforced; no activation API/UI or repeated executor
is enabled. Independent source delta reviews P1/P2/P3=0 within this scope.
Final focused tests: 85 PASS / 3 files, exit 0; API typecheck, scoped lint and
diff PASS. No new browser/Java/full-regression claim.
See [history continuation](./WORLDS_V2_ACTIVATION_HISTORY_2026-10-26.md).
The prior six-process crash report remains prior-candidate evidence, not fresh
validation of the changed reconciler. A valid history prefix alone cannot prove
that its final transition was not deleted; durable head evidence is still needed.

## Previous: first-activation physical recovery integrated

Read-only startup recovery now verifies complete first activation and exact
import supersession. Normal target save/settings changes are accepted only with
intact lineage, source, guard, copies and active-slot evidence. No write endpoint
or activation executor is mounted. Unknown/partial states remain gated.

Final affected module56 PASS plus86 PASS across5 related suites; API build,
typecheck, scoped lint and diff PASS. Six independent Node-process boundaries
PASS: four precommit cases stay unknown, two committed cases physically recover
the exact world result without replay. No Java/real loading or browser result is
claimed. Independent Sol High and advanced source/delta review P1/P2/P3=0 within
this integration scope. Missing/anomalous slots are never repaired by startup;
two consecutive boots and corrupt-journal/missing-operation cases are covered.

See [current recovery evidence](./WORLDS_V2_ACTIVATION_RECOVERY_2026-10-26.md).
Next is repeated activation/history and confirmation API/UI, not restic yet.
Archive-history activation is explicitly unsupported pending exact chain support.
V2 remains IN PROGRESS; P7 STOPPED; no Git publication. The checkpoints below
are historical where superseded by this entry.

Latest execution candidate: first-activation backend now creates/verifies a
pinned Legacy world guard, persists protected before/approved configuration,
switches level-name, updates active slot and commits while preserving both
world trees. It does not auto stop/start. It is deliberately NOT constructed
by app.ts and has no production route/UI; committed-history supersession and
restart physical verification must precede exposure. Subsequent activations
are currently rejected explicitly.

Affected importer/preflight/executor tests38 PASS, API typecheck/scoped lint/diff
PASS. Independent source/delta reviews P1/P2/P3=0 within this unmounted candidate.
Five actual owned Node-process interruption/restart boundaries PASS; all children
closed, no Java starts. All activation outcomes deliberately remain gated after
restart until its missing reconciler is implemented. This is safe unknown-state
acceptance, not completed activation recovery. Final report:
`test-results/worlds-v2-activation-crash-5e889bc2-f93a-4c88-88f4-0ba6bfae3c99/result.json`.
See activation checkpoint for retained failed run, review findings and repairs.

Latest continuation: existing journal schema10 now persists activation bindings,
guard/config evidence and explicit predecessor/sequence. Reserved world-activate
operations require physical confirmation on restart even if a saved success has
lost its journal. No activation executor/API/UI is enabled. Initial missing
terminal-pass recovery check was caught by an unchanged test and fixed; later
self-predecessor/fixture findings were independently closed. Journal/operation55
PASS, Contracts30 PASS, API typecheck/scoped lint/diff PASS. Two existing import
Node crash/restart boundaries passed after these core changes. Independent Sol
High and advanced delta reviews scoped P1/P2/P3=0. Full activation-chain checks,
protection backup and config/state switch still need implementation and review;
do not treat persisted intent support as usable world switching.

Read-only first-activation preflight is implemented in
`WorldActivationPlanService`: immutable current/target IDs, original import
proof, full trees, version profile, stopped state and properties file identity
are rechecked under instance read admission. No activation HTTP/UI or writer is
mounted; executionAvailable=false and loadVerified=false remain explicit.

Latest affected executor/preflight/API suite23 PASS, exit0. Added same-content
properties replacement regression and preserved original file in the fixture.
API typecheck/scoped lint/diff PASS. Independent Sol High and advanced safety
delta review report P1/P2/P3=0 within this read-only/refactor scope. The advanced
reviewer's transient capacity failure was resolved by retry; no claim is made
about account-wide remaining usage.

Shared committed-import verification retains all original checks. After this
refactor, two real owned Node-process interruption/restart boundaries passed:
`test-results/worlds-v2-import-crash-7994c753-969a-4d07-a679-92ec835501ef/result.json`.
Independent review matched its10 source hashes and confirmed child close.
This is not Minecraft acceptance. No real instance/world/backup was modified.

Next: journal-bound activation lifecycle and protection guard, then configuration
switch, active-state update and explicit recovery. A verified activation chain
must distinguish legitimate post-activation world writes from tampered inactive
imports; simply skipping old hashes is prohibited. Activation/replacement,
restic/schedules/queue/retention and V2 final acceptance remain incomplete.
See [activation checkpoint](./WORLDS_V2_ACTIVATION_2026-10-26.md).
P7 STOPPED; no Git commit/push/PR.

# 2026-10-25 Worlds & Backups V2 — IN PROGRESS

## Latest continuation — inactive import and folder transport implemented

Independent inactive-world installation now uses a preassigned immutable ID,
schema-9 intent, shared operation/upload leases, full-tree verification and
startup catalog/journal reconciliation. Strict authenticated plan/import APIs
and a three-language explicit-confirmation UI are connected. ZIP and browser
folder selection share the existing server-side ZIP validation pipeline.
The active world/configuration remain unchanged; activation/replacement are
still unavailable. This is not Worlds & Backups V2 FINAL PASS.

Latest executor/API integration:18 PASS, including actual folder-generated ZIP
through real staging and installation (Fake Minecraft). Other affected API
modules124 PASS/6files; Web43 PASS/4files; focused Contracts2 PASS. API/Web build
and typecheck, scoped ESLint and diff PASS. Final JSON reports are linked in
the V2 report. No full delivery
regression or new three-width browser acceptance is claimed.

Independent Sol High integration/folder reviews and advanced safety delta review
are complete within scope: P1/P2/P3=0. The transient reviewer quota failure below
was resolved by retry. A UI P2 (later401/403 discarding a prior unknown request)
was fixed and independently closed; original body/key persist across remount.

Seven real owned Node-process crash boundaries passed on an earlier candidate;
two affected boundaries passed again on the final backend candidate with10/10
source hashes independently checked. Reports and limits are linked in the V2
checkpoint. These are not Java/Minecraft loading tests. All children closed;
isolated evidence retained. No real Minecraft/world/backup/restic operation.

Next implementation: controlled activation/replacement with lineage-aware
recovery, then restic, schedules/queue/retention and final four-tab UI. Hot backup
remains disabled. P7 STOPPED; no Git publication.

## Historical checkpoints below (superseded where noted above)

Latest continuation: schema-9 inactive-import identity intent and upload-reference
protection implemented, plus mandatory physical confirmation for new terminal
outcomes. Final affected journal/upload/operation-store tests95 PASS/4files;
API typecheck, scoped lint and diff PASS. No executor or V2 mutation API enabled.
Final advanced safety delta review is PENDING: reviewer returned usage-limit
error after the persisted-state type-check fix. Earlier read-only identity/GET
slice signoff remains valid within that scope. No V2 final PASS.

Resume with independent journal delta review, then actual inactive import and
startup catalog/journal cross-check. Tests so far reconstruct stores in-process;
they do not establish OS crash/restart acceptance. See exact resume steps in
[V2 checkpoint](./WORLDS_BACKUPS_V2_2026-10-25.md). No additional permission needed.

Continuation: persistent random lineage sidecar and authenticated read-only
`GET /api/v1/servers/:serverId/world-library` are implemented. Same-name
replacement records retain the previous lineage; missing/corrupt/partial
identity evidence is not silently adopted. Historical backup association stays
unverified; legacy files and behavior are unchanged. V2 mutations remain false.
Affected legacy/API tests 207 PASS; latest identity14 PASS; Contracts30 PASS;
API typecheck, final scoped lint and diff PASS. Independent Sol High and scoped
advanced safety review each P1/P2/P3=0, limited to observation/GET.

Next: journal-bound preassigned identity, catalog rollback/loss reconciliation,
inactive import and activation/replacement crash boundaries. This sidecar is
not yet a mutation authority; directory identity/level.dat revision cannot
replace full-tree and recovery checks. See continuation in the linked report.
No real world/backup/repository changes; no Git publication. V2 stays IN PROGRESS.

The user has authorized phased autonomous V2 implementation and isolated tests.
Existing UI2/L1/M3 uncommitted work is preserved. Baseline and independent
architecture review are complete. Bounded world NBT metadata observation and a
conservative version policy are implemented: focused 30 PASS, API typecheck,
root lint and diff PASS; independent Sol High scoped P1/P2/P3=0.

No new import/activation/replacement write endpoint or four-tab UI is enabled.
Versioned immutable world-library identity and legacy compatibility must precede
those mutations. Restic, queue, minute schedules and VSS remain unimplemented;
online backup stays disabled. No real Minecraft/world/backup/repository changes.
See [V2 checkpoint](./WORLDS_BACKUPS_V2_2026-10-25.md). No V2 final PASS.
P7 STOPPED; no Git publication. Continue the authorized phased implementation.

# 2026-10-25 Performance/shared locale UI checkpoint

Performance now has a compact six-metric strip, one switchable trend, sampling
status and bounded history. Shared navigation/breadcrumbs/Servers/headings use
proper Chinese/English/Japanese resources. Demo Settings no longer requests
protected stopped remote APIs and therefore no longer forces a password login.
Actual auth/401 handling stays intact; raw diagnostics are preserved.

Existing verification: Web276 PASS, Contracts28 PASS, root lint/project
typecheck/build/diff PASS; Chrome360/768/1440 three-language/two-theme3 PASS.
Independent Sol High scoped source/evidence P1/P2/P3=0.586 resource keys match;
full L1 remains IN PROGRESS. See [checkpoint](./PERFORMANCE_UI_I18N_2026-10-25.md).

User asks to avoid excessive repeated validation before upcoming UI/interaction
changes. Stop new check runs/polish; continue from the next concrete UI feedback.
No Git upload or Java launch. P7 STOPPED; M3 historical acceptance unchanged.

# 2026-10-25 L1 continuation — Console/lifecycle integrated, IN PROGRESS

Console presentation and lifecycle confirmation/progress/readiness now use the
shared zh-CN/en/ja resources.518 keys have parity. Raw logs/RCON, command payloads,
auth/stream behavior, lifecycle guards and confirmation semantics are unchanged.
New tests verify draft/socket/dialog preservation and zero automatic operations.

Focused25 PASS/6 files; root lint, Web typecheck/build and diff PASS. Chrome
360/768/1440 workflow tests3 PASS/exit0 using explicitly Fake REST/WebSocket data.
Independent Sol High slice source review has no remaining P1/P2/P3; full L1
translation/final review is still incomplete. This is not a new full-regression
or real Minecraft acceptance claim. See [checkpoint](./L1_CONSOLE_LIFECYCLE_2026-10-25.md).

Continue with whitelist/local-whitelist presentation, then remaining add-on,
world/backup/import/restore and crash workflows. No Git upload, no Java start;
P7 STOPPED and existing UI2/M3 historical acceptance remains intact.

# 2026-10-25 UI2 FINAL PASS — LT Workspace Dual Themes

Implemented the dense LT Manager workspace, shared warm-white/forest-green and
graphite/amber palettes, header/Settings Light/Dark/System selection, early-paint
bootstrap, persistent preference, system listener and instance/API status footer.
Servers now uses a compact table; existing confirmations and business calls stay.
No backend source changed. Existing uncommitted L1/M3 work was retained.

Final Web261 PASS, Contracts28 PASS; lint/typecheck/build/diff exit0. Final
Chrome appearance suite4 PASS at360/768/1440, with zh-CN/ja, both palettes,
system/manual/persistence/focus/no-write and pre-React checks. Real Vite/Chrome
uses injected mock HTTP; this is not renewed Minecraft business acceptance.
Independent GPT-6.1 Sol High final source/evidence/document review confirms
P1/P2/P3=0, UNRESOLVED_REQUIRED_GATES=0, UI2_FINAL_GATE=PASS. See
[UI2 report](./UI2_WORKSPACE_THEMES_2026-10-25.md).

L1 remains IN PROGRESS below. No Git commit/push/PR, no EXE work, no Java launch;
M3 acceptance/history unchanged and P7 STOPPED.

# 2026-10-25 L1 internationalization — IN PROGRESS

Shared i18next/react-i18next core, bundled zh-CN/en/ja, system detection,
explicit persisted preference, runtime header/Settings selectors, locale
formatting and browser-independent preference adapter are implemented.
Shell/auth presentation/common UI, Dashboard/Servers/registration/removal,
Players, Properties workflows/fields/discovery, Performance/notices/trends
and phase/Settings copy are connected. Backend/commands/raw logs unchanged.
405 resource keys have three-language parity; full UI coverage is NOT complete.
Baseline1161/current782 Chinese literal candidates are lexical inventory only.
Remaining Console/lifecycle/readiness, whitelist, add-ons, worlds/backups,
Crash Analysis and paused remote copy remain ACTIVE L1 work, not delivered.

Latest full Web252 PASS; added static-key/locale suite8 PASS overlaps prior
checks and is not summed. Contracts28 PASS. Lint/typecheck/build/diff PASS
for the recorded checkpoint; backend API suite NOT RUN (no backend changes).
Shell language browser360/768/1440:3 PASS/exit0, including persistence and
non-overlap after a real360 layout fix. This is not full workflow acceptance.
Independent Sol High final Review PENDING: requested reviewer hit usage limit;
one earlier removal-notice finding was fixed and regression-tested, but no
completed independent delta/final signoff or final P1/P2/P3=0 is claimed.
L1 FINAL PASS NOT REACHED. See [implementation checkpoint](./L1_I18N_2026-10-25.md).

M3 completed bounded acceptance remains historical and unchanged; original raw
strict BLOCKED retained. No Minecraft start, Windows/network change, Git upload
or EXE work. P7 remains STOPPED. Continue already authorized L1 after checkpoint.

# 2026-10-25 M3 FINAL PASS — Accepted Residual Risks

Current authoritative revised Gate is PASS, with original strictDiagnostics
permanently BLOCKED. Independent GPT-6.1 Sol High final source/evidence signoff:
P1=0, P2=0, P3=0, unresolved required Gates=0. M3 is complete within its
bounded local engineering/real marker-lifecycle acceptance scope.

R1/R2 retain earlier direct project-user approval. A/C/D/E1 are separately
approved by the technical owner's formal decision conveyed in the current
user instruction; no extra personal signature requirement was found. These
are accepted limitations, NOT fixed defects or general ERROR/WARN exemptions.
A excludes live CPU/RAM/full system diagnostics; C excludes online player
authentication/login/secure chat (NOT VERIFIED); D applies only to the exact
hash-bound fixture in three omission phases, never user/content-mod worlds;
E1 excludes interactive terminal/arbitrary stdin. R1 remains partial DEBUG
loss, and R2 historical startup Tick slowdown with root UNKNOWN.
C18 distinct classifier entries versus41 raw stdout WARN occurrences remain
explicit. Every raw log/strict classifier/original failed report is preserved.
Reassess on artifact/JDK/OS/logging/launch changes, new diagnostics, critical
log loss, sustained lag, world/save damage or identity/stop/recovery regression.

Candidate HEAD9f7cf49:33 frozen files + capability delta +18 evidence hashes
match; no source/test changes. Valid API2834/Web243/Contracts28, static/build,
three-width browser and separate Forge/Neo actual-load evidence reused.
Three old LC2 native experiments remain DEFERRED, excluded and NOT PASS.
No seven-launch rerun, registry/network/system change, Git upload, EXE packaging
or next-stage work. P7 remains STOPPED. Earlier BLOCKED notes below are history.
See [current final acceptance](./M3_FINAL_ACCEPTANCE_2026-10-25.md) and decision
artifact `test-results/m3-revised-final-gate-20261025-v2.json`.

# 2026-10-25 M3 remaining dispositions — user decision pending

Read-only evidence review proposes individually bounded A telemetry, C local-only
scope excluding online authentication, D exact controlled marker omission and
E1 pipe-terminal dispositions. None is newly approved; four required categories
remain BLOCKED. No product/classifier/test changes or Minecraft runs.
C18/total59 are classifier entries, not raw occurrence counts; preserved C
stdout has41 WARN occurrences. See [decision proposals](./M3_REMAINING_DISPOSITIONS_2026-10-25.md).

# 2026-10-25 M3 revised final decision — R1/R2 accepted, BLOCKED

The user's final-signoff instruction now accepts ONLY R1 (precise partial Neo
native-probe DEBUG event loss) and R2 (recorded historical startup tick slowdown,
root UNKNOWN). Both are ACCEPTED_RESIDUAL_RISK, not product fixes or universal
log/performance exceptions. Previous pending notes below are historical.

Final candidate audit:33 frozen files unchanged; capability-test delta matches;
no unexpected changed code beyond the two separately reviewed diagnostic tools.
Valid API2834/Web243/Contracts28, static/build and three-width browser evidence
is reused. No product/classifier/test/source changes or Minecraft/test rerun.
Independent Sol High: P1/P2/P3=0; R1=ACCEPT; R2=ACCEPT;
UNRESOLVED_REQUIRED_GATES=4; REVISED_FINAL_GATE=BLOCKED.
A Perflib/SystemReport32, C discovery18, D controlled marker3, E1 no-TTY6
remain59 classified entries without an approved M3 nonblocking disposition.
M1's prior Perflib postponement is not transferred to M3. No additional waiver.
Original Neo business/modLifecycle PASS, strict/overall BLOCKED remain intact;
Forge six real phases pass but its original overall/replay failure is preserved.
M3 is NOT marked complete; next stage/EXE packaging/P7 are not started.
See [final acceptance decision](./M3_FINAL_ACCEPTANCE_2026-10-25.md).
No commit/push/PR/merge. Remaining work is the four specific Gate dispositions.

# 2026-10-25 M3 targeted diagnostics complete — risk decision pending

No new feature or product/dependency/classifier change. Real targeted coverage:
normal fixed logging PASS via offline supplement (original JFR-export failure
report remains BLOCKED); fixed FML constructor/crash path PASS; one warm early
JFR observation PASS with no reproduced lag.53 Tick periods=4 bootstrap zeros+
49 positive averages; no worst-single-tick or sustained-performance claim.
Historical Tick root cause remains UNKNOWN / NOT REPRODUCED.

Non-Minecraft standalone control v2 PASS: identical verified artifacts/original
FML XML reproduce exactly two native availability/DebugFile failures without LT;
post-failure fixed ERROR/FATAL causes still persist. This establishes the precise
upstream interaction; native DEBUG event loss remains an explicit known risk.
Control v1 URI fixture failure preserved; one file:/// correction, no timeout or
assertion weakening. No more Minecraft starts or diagnostic retries planned.
Independent Sol High source/evidence reviews P1/P2/P3=0 for completed scopes.
Bounded B/E2 dispositions and earlier A/C/D/E1 proposals are NOT ACTIVE and
PENDING USER APPROVAL. Original strict Gate and M3 FINAL remain BLOCKED.
Applicable unchanged-candidate API2834/Web243/Contracts28/static/build retained;
no unrelated full regression or old native experiment repeated.
See [targeted evidence and risk boundaries](./M3_TARGETED_DIAGNOSTICS_2026-10-24.md).
P7 STOPPED; no commit/push/PR/merge.

# 2026-10-25 M3 targeted diagnostics checkpoint

No new feature or product/classifier change. Three targeted Minecraft starts
completed: normal logs/60s sampling (offline JFR export overflow preserved),
fixed fatal constructor path PASS, single warm early-JFR observation PASS.
Normal log coverage is confirmed separately by offline supplement; original
failed harness report is not rewritten. Warm JFR covers Done+3s with no lag;
53 period averages contain4 bootstrap zero values and49 positive values.
Historical lag remains NOT REPRODUCED / cause UNKNOWN, not performance PASS.
Independent Sol High evidence review P1/P2/P3=0 for those bounded conclusions.
Standalone non-Minecraft Log4j/Netty control source is prepared, execution/review
PENDING. No additional Minecraft launch or seven-lifecycle rerun is planned.
M3 and original strict Gate remain BLOCKED; no risk waiver is active.
See [targeted evidence](./M3_TARGETED_DIAGNOSTICS_2026-10-24.md).
P7 STOPPED. No commit/push/PR/merge.

# 2026-10-24 M3 final diagnostics and fresh API result

New single API v2 run:2834/2834 PASS,157/157 files, exit0,680.87s.
Original2832 PASS/2 FAIL and focused6 PASS remain separate historical records.
Three deferred LC2 native experiment files remain explicitly excluded, not PASS.
Unchanged frozen candidate: Web243, Contracts28, lint/typecheck/build PASS reused.
No product/classifier/dependency/system changes and no new Minecraft launch.

Strict logs and whole M3 remain BLOCKED. Perflib and no-TTY are observed
environment limitations; marker warning is a bounded controlled artifact;
service-discovery TLS timeout leaves online auth unverified; DebugFile events
are actually missing and full causality/diagnostic coverage remain unresolved;
short tick lag lacks trustworthy attribution. No generic allowance or risk
acceptance is active. Independent diagnostics review P1/P2/P3=0 after count
correction; final independent integration review completed P1/P2/P3=0; no Final release is recommended while B/E2 remain unresolved.
See [final diagnostics](./M3_FINAL_DIAGNOSTICS_2026-10-24.md).
P7 STOPPED. No commit/push/PR/merge. Historical strict runs are not rewritten.

# 2026-10-24 M3 final acceptance checkpoint

NeoForge fresh run m2-loaders-real-1afb966b-8a8a-4bc3-8343-ff5b12de9f9d:
business/modLifecycle PASS, six actual load/omission scenes, seven tracked Java
children normal exit0/null; finalStopped/helpersClosed/portsReleased/sourceInputsUnchanged
true. Strict diagnostics BLOCKED/overall exit1. Perflib, NeoForge DebugFile
appender failures, service-discovery TLS timeout and remaining warnings are
separate unresolved diagnostic Gate items; no classifier/system changes.
Formal browser360/768/1440 PASS and durable Manager worker rebuild PASS.

Final broad API:2832 PASS/2 FAIL, exit1 (157 files). Both failures were stale
Forge/NeoForge mods=false expectations. Only those two test expectations were
corrected to the existing production mods=true contract; focused6 PASS/exit0.
Original broad failure log is preserved; no claim of a new2834-PASS full run.
Exactly three explicitly deferred LC2 native experiment files were excluded;
these are not PASS. Final Web243 PASS, contracts28 PASS, lint/typecheck/build
PASS, git diff --check PASS (all exit0). Original33 frozen files unchanged;
additional test-only delta fingerprint saved separately. Independent Sol High
delta/source/evidence review P1/P2/P3=0; strict Gate remains BLOCKED.

No further Minecraft rerun, no uncertain fixture cleanup, no commit/push/PR.
P7 STOPPED. Whole M3 FINAL remains BLOCKED. Next: bounded read-only triage of
NeoForge logging artifact and host diagnostics, then decide individual fixes or
strictly evidenced diagnostic rules; do not blanket-allow errors or rewrite runs.
See [NeoForge acceptance](./M3_NEOFORGE_REAL_2026-10-24.md).

# 2026-10-24 M3 NeoForge actual acceptance — latest checkpoint

Fresh run m2-loaders-real-1afb966b-8a8a-4bc3-8343-ff5b12de9f9d completed:
business/modLifecyclePASS, six actual marker load/omission states correct,
same-process app/adapter/JsonStore replayPASS. Seven tracked Java children all
normal0/null/non-premature, no crash, originals unchanged, original worlds not
accessed, finalStopped/helpersClosed/portsReleased true. Overall report remains
BLOCKED/exit1 because strict diagnostics did NOT pass. Perflib009/0x80070057,
NeoForge DebugFile kqueue/epoll appender errors, authlib TLS-handshake read
timeout, controlled marker-missing and remaining format/terminal warnings are
recorded separately. No blanket allowlist or system/network change.
Independent Sol High verified real evidence; product-source P1/P2/P3=0 does
not waive strict diagnostics. Frozen33-file broad API regression RUNNING,
explicitly excluding3 user-deferred old LC2 native experiments; no full PASS.
P7 STOPPED, no Git action. See [actual NeoForge evidence](./M3_NEOFORGE_REAL_2026-10-24.md).

# 2026-10-24 M3 bounded closure I/O — previous checkpoint

Restore repair attempt2 now uses fixed batches of4 for independent NeoForge
closure reads while retaining both full passes and all final physical checks.
Read-only phase sampling confirmed warm serial I/O dominates. Same physical
fixture/new-vs-old full binding equality passed; cold1396→1003ms and warm857→603ms.
Three-file focused93PASS, then latest binding36PASS including added quota case;
API typecheck/lint/diffPASS. Independent Sol High source P1/P2/P3=0.
Formal360 run m12-real-92214e67-2246-42e4-a476-f5ccd18225e6 PASS/exit0,
timing/restoreSetup disabled, original30000ms assertions retained. Install,
disable/enable/trash/restore and persistent Manager rebuild pass;3 independent
Manager processes closed,6 addon POSTs/forbidden0, originals unchanged and
ports released. Formal768/1440 run
m12-real-4f0947b2-7914-4956-ad70-fc2eb3c93736 PASS/exit0 with12 addonPOSTs,
5 closed Managers and the same source/port/no-Minecraft checks. All3 widths
pass original30000ms assertions, real HTTP and persistent Manager rebuild.
Registered replay is verified before removal; unregistered historical receipts
then stay fail-closed without adapter identity. Final independent Sol High
source/evidence review P1/P2/P3=0 closes both startup persistent-rebuild and
three-width restore deadline blockers in the tested scope. Affected API133/8
filesPASS; latest binding36PASS plus unchanged loader identity/install tests
PASS; typecheck/lint/build/diffPASS. Previous Web41/Contracts28 evidence retained
without repeat. No new full regression is claimed. M3 FINAL remains BLOCKED
pending real NeoForge loading and final
stage regression, not a new full-project PASS.
Details: [attempt2 evidence](./M3_BOUNDED_BINDING_2026-10-24.md).
P7 STOPPED; no commit/push/PR. Historical checkpoints below are retained.

# 2026-10-24 M3 two-blocker follow-up — previous checkpoint

M3 FINAL remains BLOCKED. User-approved M3-only independent Sol High review
replaces the prospective Astra requirement; historical reviews are retained.
Startup recovery now establishes pending admission and completes a bounded
proof before opening instance APIs. Preserved Forge proof check passed:
Fastify ready 657ms, complete verification 39475ms, pending503, zero Minecraft
launches and unchanged historical receipts. This narrow check uses an in-memory
operation projection, not a fresh durable restart acceptance run.

New restore diagnostic proves backend transaction completion at 35714ms,
exceeding the unchanged30000ms browser assertion before UI work. Failure trace
and all original evidence retained. A minimal NeoForge lifecycle operation
scope now reuses only pure metadata parsing; fresh hashes/physical identities,
ownership/stopped/plan/environment checks remain. Focused candidate142PASS
(first137PASS/5FAIL due missing fixture registration; corrected fixture74PASS,
unchanged assertions). Startup/active-world/schedule27PASS; API typecheckPASS.
Independent Sol High source delta P1/P2/P3=0; final browser/evidence review pending.
Formal360 run m12-real-220200d3-f455-4b33-a54c-999f3c09a684 BLOCKED at
installation30000ms before reaching restore; failure trace saved. Restore-only
diagnostic m12-real-527c33a5-0674-4f44-ad05-a39595e74232 also BLOCKED at its
unchanged30000ms assertion; backend31.69s vs35.71s before attempt1. Both owned
Managers closed, sources unchanged, zero Minecraft launches, ports released.
No second speculative fix;768/1440 NOT RUN. Fresh NeoForge real acceptance,
durable startup replay and final stage regression pending. No commit/push/PR.
P7 STOPPED.
Final affected checks: API142+27+58 in separate batches, focusedWeb41,
Contracts28PASS; lint/typecheck/build/diffPASS (exit0). No new full regression.
Independent Sol High final source/evidence delta P1/P2/P3=0, explicitly no
whole-M3 signoff. Repair attempt1 improved restore timing but did not pass;
remaining inner fresh-proof cost requires attribution before attempt2.
See [M3-F latest evidence](./M3_LOADER_LIFECYCLE_2026-10-24.md).

# 2026-10-24 M3-F Forge / NeoForge 生命周期候选

**最新收尾：M3 FINAL Gate = BLOCKED。** 新Forge真实run
`m2-loaders-real-ff4aa01b-17d9-415b-8507-ccd1abc4e82a` 六种实际加载/省略均通过，
7个Java正常exit0/null、端口释放、来源未变，但最后Manager重建报
`FST_ERR_HOOK_TIMEOUT`（默认10秒onReady），不能称为持久化/整轮PASS。
单次只读分段核对：identity4.20s、全后继链/guard6.18s、consumed4.45s，均成功；
未改期限或略过检查。独立评审认为无证据支持小去重即可满足10秒，需明确启动架构决策。

最新真实HTTP浏览器run `m12-real-3aad0c5b-c02f-4b7c-8af2-a6a5a54d6062`：
360px安装/禁用/启用/回收通过；恢复后台succeeded但页面30秒完成断言失败，原错保留，
精确post-terminal分段仍UNKNOWN。768/1440未运行。5个已受理操作均终态后Manager退出，
零Minecraft、来源未变、端口释放。NeoForge实际模组加载尚未运行，未跨loader重复已知启动失败。

最终局部候选runtime39PASS、UI专项41PASS、完整Web243PASS、lint/typecheck/build/diff通过；
contracts28此前检查点未变化。SolHigh/AstraHigh源码delta零开放P1/P2/P3不等于集成性能Gate通过。
冻结广泛API未重跑：当前仍被真实启动/浏览器Gate阻塞，旧2788不冒充本候选全量PASS。
所有修改及隔离现场保留，未commit/push/PR。详见下方链接。

当前分支 `codex/phase-4-players-properties`，HEAD `d8bb9b4b9dd27d5dd864beae7793c9bc1f4762a7`。
该基线已上传；以下新增生命周期候选尚未提交或上传。旧节的Git状态仅为历史。

已接通Forge/NeoForge停服下启用/禁用/回收/恢复、未知兼容确认、原保护备份/操作互斥及完整后继链物理恢复核验；不新增生命周期监督器，不依赖旧LC2原生实验。独立审查发现的ServerService readiness和操作编号展示两P2源码修复已接受。此前155项集成、此次145项五文件及补充36项三文件PASS；Web完整238/contract28及静态构建为此前候选证据，不冒称最终全量结果。新增最终UI专项39PASS。

真实浏览器新增生命周期验收进行中：历史首轮/第二run扫描429失败保留；统一查询、避免StrictMode取消后后台仍扫描的第二次修复已由延迟读取测试验证。随后run清单GET200，上传409为与回收区只读准入锁冲突的独立问题；新增读取期间禁用上传并测试，不修改后端互斥。真实Minecraft新模组加载尚未运行；最终浏览器、真实加载、冻结回归及最终证据审查未全部通过，**M3整体IN PROGRESS**。详见 [M3-F当前记录](./M3_LOADER_LIFECYCLE_2026-10-24.md)。P7继续STOPPED，无Git操作。

# 2026-10-24 M3-E 整合回归与恢复边界修复完成

独立SolHigh整合审查发现并确认P2：历史Forge/NeoForge安装在重启后同ID改为Paper/Fabric或注册缺失时，当前类型分类可能跳过物理核验。已做一次最小修复：持久化确认标记参与强复核，不改OperationService/journal/写入热路径/时限，补6组合恢复门控、操作ID和原文件证据保留测试。最终独立delta签核P1/P2/P3=0。

本轮先完成冻结广泛API **2788 PASS/155文件**（仅排除用户已延期的3个旧LC2原生实验，非全仓PASS），contracts28PASS；随后修复后的受影响回归 **150 PASS/10文件**，Web236PASS/38文件，lint/typecheck/build/diff通过。新增测试首轮52PASS/6FAIL因恢复后仍期待succeeded而失败；改为既有interrupted/physical-recovery-required/RECOVERY_REQUIRED精确契约后通过，原日志保留，无安全放宽。广泛API为修复前基线，不能宣称修改后全量PASS；旧三档浏览器是此前候选证据，本轮未重跑，不冒充新恢复路径验收。

M3整体仍IN PROGRESS；全仓最终回归/高级Gate/真实模组加载及新loader生命周期扩展尚未完成。缺确认标记恢复负例为非阻塞补测建议。无Minecraft启动、系统/P7操作。Git提交曾因自动审批额度失败未执行，未push；已有暂存及未提交内容均保留，上传仍待完成。详见 [整合复审与修复证据](./M3_INSTALL_RECONCILIATION_2026-10-24.md)。以下为历史检查点。

# 2026-10-24 M3-E 授权第三轮优化：正式三档浏览器 PASS

用户明确“批准执行”，授权同一 `M3-INSTALL-BROWSER-DEADLINE-001` 超出原两轮止损的一次额外实现/验证，计数为3，不是新根因。仅复用一次已受理安装内的 NeoForge 纯内容校验事实；8个身份边界仍完整复读/hash/物理身份/注册绑定/Java/环境/目录检查，操作归属、恢复/取消前后复核，finally释放。默认预检、独立上传及重启恢复保留原路径，未改备份/journal/UI/认证/并发/时限。

最终受影响 API **135/135 PASS（9文件）**，lint/typecheck/build/diff exit0；独立 Sol High 源码及测试 delta Review P1/P2/P3=0。唯一一次正式非计时 Chrome/Vite/Fastify run `m12-real-1d6fc400-4dcb-4bc5-a9d7-0db7785dc934`，**360/768/1440原30000ms均PASS，exit0**，安装hash/保护备份/journal/暂存消费和Manager重启持久化通过。7个Manager正常关闭，零Minecraft启动、源文件不变、端口释放。最终独立证据复核PASS（P1/P2/P3=0）；M3整体仍IN PROGRESS，完整阶段回归及高级Gate PENDING，不能宣称全部M3交付或真实模组加载PASS。

最终独立SolHigh证据复核现已PASS，P1/P2/P3=0：三份trace均保留原30000ms成功断言，持久化操作/committed journal/consumed receipt/pinned guard及重启读回一致，7个记录PID均已退出。**本候选的浏览器deadline具体阻塞解除**；M3整体回归/高级Gate仍PENDING。

本节更新当前状态；下文原两轮BLOCKED和诊断专用PASS完整保留为历史，准确历史故障阶段仍UNKNOWN，不改写失败。详见 [第三轮实现与正式验收](./M3_OPERATION_SCOPE_2026-10-24.md)。无commit/push/PR，P7 STOPPED。

# 2026-10-24 M3-E 下一实现方案评审完成，未开启第三轮修复

已形成有界方案：仅在一次已受理安装执行中，共享现有NeoForge纯内容校验结果；8个关键边界继续完整读取/hash/身份/目录/缺失目标/Java/环境/argv/注册绑定与原批准身份比较。操作、实例及scope生命周期必须严格隔离，异常/退出后销毁；上传和安装各自注入的测试核验器不得被覆盖。预检、单独上传、重启恢复保持原路径。不增加持久化框架，不改备份/journal/UI/认证/并发/30秒断言。

独立SolHigh设计方向为条件接受，收益尚未量化，不承诺达到稳定时限。具体四个现有模块及验证/止损清单见 [下一轮具体方案](./M3_INSTALL_OPTIMIZATION_DECISION_2026-10-24.md)。本轮只更新文档，未修改产品/测试或运行验收。因原问题已两轮止损，后续实施须明确批准本方案的一次额外实现验证，不重置计数、不冒称独立新根因。M3-E仍BLOCKED，P7 STOPPED，无commit/push/PR。

# 2026-10-24 M3-E 单次分段诊断完成：未复现历史超时

已按后续“继续下一步”执行一次隔离诊断，未做第3轮产品修复。run `m12-real-1d913f05-d570-46ff-94ac-bb5cffe505e5`：360/768/1440原30000ms断言均PASS，exit0，但明确diagnosticOnly、NOT_ELIGIBLE_TIMING_RUN，不覆盖历史BLOCKED。241个API/Web/contracts产品源码SHA256前后一致。仅两个测试夹具文件增加可关闭观测，原保存/监听/断言/清理语义保留，执行前独立SolHigh实际delta复审零开放P1/P2/P3。

本次样本：后台队列发布到终态发布观察约26.45–26.76秒，终态保存4–9ms、最终清单请求约28–29ms；页面成功被测试确认约27.20–28.19秒。测试可见确认包含断言采样，不是实际React渲染耗时；不同进程时钟未混用。三档正常trace均保留，失败trace分支因未复现而未执行。7个Manager正常关闭且PID已退出，零Minecraft启动、源文件不变、端口释放，观测零丢弃/溢出。详见 [分段诊断结果](./M3_COMPLETION_TIMING_2026-10-24.md)。

历史768失败的精确阶段仍UNKNOWN；本次不支持继续盲改前端或认定终态保存长期阻塞。修复计数维持2、M3-E HARD BLOCKER保持，不自动重复采样或转成正式交付PASS。下一步是后台验证策略/耗时预算的技术决策；进一步实质修复须明确超越原两轮止损边界。无commit/push/PR，P7 STOPPED。

# 2026-10-24 M3-E 完成路径只读评审完成，HARD BLOCKER 保持

未做第3轮修复、未运行测试/服务器/浏览器。复核失败run发现768安装后仍有30次浏览器操作查询响应（另1次为清理），均HTTP200，并非已证明的轮询停止；未记录安装后addons响应，但响应日志不能证明请求从未发起。成功360 trace显示首次终态响应后，最终状态/清单读取约12/39ms。失败768 trace未保存，响应状态与精确时间均未记录，因此不能认定前端新故障。

重要口径澄清：OperationService先生成updatedAt，再等待终态保存，之后发布内存状态；此前28.150/29.682秒为记录时间跨度，不是API可见成功的精确耗时。原数据及历史BLOCKED保留、不改写。独立SolHigh只读复审同意继续阻塞，不以新根因为名重置两轮计数。下一步限定为审定终态保存/发布/浏览器查询/最终核对/渲染的分段诊断方案；本轮未实施插桩或新采样。见 [完成路径评审及证据](./M3_COMPLETION_REVIEW_2026-10-24.md)。P7 STOPPED、无Git上传。

# 2026-10-23 M3-E 耗时阻塞：两轮修复后停止

M3-INSTALL-BROWSER-DEADLINE-001 = **HARD BLOCKER / STOPPED AFTER 2 FIX ATTEMPTS**。第二轮将成功的NeoForge纯内容校验限定在一次身份核验内复用，仍逐次复读/hash/校验全部文件及目录，角色和classpath分类独立，缓存68项/8MiB上限，INDEX目标每轮重新定位和检查。最终受影响API123/123 PASS，lint/typecheck/build/diff通过，独立SolHigh源码/delta无新开放P1/P2/P3；这不等于耗时验收通过。

新真实Chrome/Vite/Fastify run `m12-real-8047946f-a5b2-4a7b-8221-89ee59a7bab6`：360全流程PASS；768再次在原30000ms页面完成断言BLOCKED；1440 NOT RUN。两个后端操作分别28150ms/29682ms后succeeded，768目标hash匹配、保护备份pinned、journal committed、stage consumed；后端成功不能覆盖页面失败，准确的受理/轮询/核对/渲染耗时分布仍UNKNOWN，不把问题改称新的独立根因。

本轮清理正常：只读观察已受理操作终态，3个测试Manager正常IPC关闭且PID已退出，零Minecraft启动、源文件不变、端口释放，无强制删除/终止。原86.740s失败及本轮失败均保留。**不做第3轮修补、不再次碰运气重跑**；下一步需技术负责人评审完成路径及耗时预算后决定架构或验收策略，不能通过延长时限/降低核验制造PASS。M3-E及整体M3仍未交付PASS，高级Gate PENDING、真实模组加载NOT RUN，P7 STOPPED，无commit/push/PR。见 [详细证据及原始错误](./M3_PROTECTED_INSTALL_2026-10-23.md)。下方为此前检查点。

# 2026-10-23 M3-E 安装候选已实现，浏览器/性能 Gate BLOCKED

Forge/NeoForge 安装已接入现有保护快照、事务、幂等和恢复链。新增逐次未知兼容性/第三方代码风险确认（不等于兼容性验证）、模组ID冲突拒绝、argv及disabled-mods身份绑定、提交前漂移拒绝及成功记录重启复核。UI可确认安装并保留未知结果的操作编号；启用/禁用/回收/恢复仍关闭。此前D阶段暂存缺少新身份字段时拒绝复用，保留证据、不自动迁移。

最终受影响API75PASS/6files、完整Web236PASS/38files、contracts28PASS/7files，lint/typecheck/build/diff通过，独立SolHigh最终源码/delta零开放P1/P2/P3。**M3-E工程交付仍BLOCKED**：真实浏览器run `m12-real-b4dacc05-ebca-4fca-9b50-5e7767c5d52f` 在360档的30秒完成断言失败，768/1440尚未验证。后续只读证明安装实际86.740秒后succeeded，完整pinned保护及committed journal/目标hash匹配；这不覆盖原BLOCKED。正常IPC收尾CLEANUP_BLOCKED后，仅在全部实例停止、操作结束、PID/父进程/子进程身份确认后退出本轮测试Manager，辅助进程已退出、文件未删除，独立清理收据保留，原失败不改写。

后续有界定位及第一轮安全去重已完成：暂存校验返回本次实际身份证明，安装执行入口/保护备份后/准备文件后复验复用同次证明，减少三次紧邻重复扫描；发布前后、提交、消费、恢复检查不变。入口独立检查保留，以保持无效实例原错误响应。新增后备份漂移/证明重新获取测试，最终专项57/57 PASS，独立SolHigh delta零开放P1/P2/P3。只读隔离计时完整身份约3.68秒、单闭包约1.19秒；不能据此断言已达到30秒。原浏览器BLOCKED保持，未碰运气重跑。性能实质修复1轮，端到端效果尚未验证；下一步针对身份函数内部重复闭包解析做有限设计评估，不删除最终稳定性检查，不直接信任detection摘要。不延长时限、不进入新原生框架。M3整体IN PROGRESS、高级Final Gate PENDING，真实Minecraft模组加载NOT RUN，P7 STOPPED，无commit/push/PR。见 [M3-E候选、原始错误及安全收尾](./M3_PROTECTED_INSTALL_2026-10-23.md)。下方D阶段“安装未实现”为历史切片。

# 2026-10-23 M3-D 上传校验已接通，安装仍未开放

Forge/NeoForge 页面现可上传JAR到Manager私有暂存区进行完整声明校验，展示多模组及原始占位版本，明确“尚未安装/兼容性未知”。服务器mods目录不变；保留独立staging profile，原安装/生命周期profile不扩展，新Loader不能consume。已有上传接口新增严格响应变体，暂存重新打开校验完整metadata/身份/hash/revision，64KiB声明和128KiB记录上限。未知结果不自动重传，切换实例隔离旧响应。原有每实例3份暂存配额及失败证据保留。

最终受影响API120PASS/7files、完整Web233PASS/38files、contracts28PASS/7files，lint/typecheck/build/diff通过。独立GPT-6.1 SolHigh源码/最终日志/浏览器证据复审通过，开放P1/P2/P3=0；M3整体高级安全Final Gate仍待后续。真实Chrome/Vite/Fastify run `m12-real-7554c82f-9980-4f9c-87a0-b50953e234c6` 三档360/768/1440 PASS：3次真实上传201且仅入私有暂存，7Manager正常关闭、重启记录保留、零Minecraft启动、服务器源文件不变、端口释放。真实浏览器覆盖NeoForge，Forge为专项覆盖，不冒充真实加载。中间夹具/UUID格式注册失败和首次缺来源参数的运行日志均保留。

**M3整体IN PROGRESS。** 下一步才是兼容准入和保护备份/安装/生命周期/恢复接线，不能把上传校验成功称为安装成功。本轮不声称全API/全仓回归或真实模组加载PASS；审计16项既有告警与核心JAR ZIP限制仍记录，P7 STOPPED，无commit/push/PR。见 [M3-D交付报告](./M3_VALIDATION_STAGING_2026-10-23.md)。下方M3-C“上传501”是此前检查点，仅安装/生命周期现仍关闭。

# 2026-10-23 M3-C 扩展操作身份接线完成（写入仍关闭）

复用原Addon身份核验，接入Forge26.3/66.1.0及精确NeoForge26.3.0.95的完整启动依赖绑定；校验注册目录/启动文件/Java/依赖身份及完整Java版本，不执行run.bat。Paper/Fabric旧身份序列化及digest兼容性有明确断言。受影响六文件110PASS（最终Java比较修正前）；最终身份/共享fixture调用方delta五文件72PASS。最终lint/typecheck/build/diff通过，独立SolHigh设计/源码/delta复审零开放P1/P2/P3。最初夹具EISDIR与错误测试路径的中间日志保留；P2版本比较缺口Attempt1修复关闭。

**M3整体IN PROGRESS，Forge/NeoForge写入仍501。** 这一切片只完成私有身份前置接线，不等于用户可安装模组。下一步补齐现有上传暂存的多模组数据、兼容准入及持久化身份校验，再接保护备份/安装/生命周期/恢复；提交和恢复边界仍需重新验证参数、环境及目录身份。本轮无UI变更，不重复浏览器或旧原生实验，无新的完整回归/真实模组加载声明。依赖审计及ZIP限制未解决，P7 STOPPED，无commit/push/PR。见 [M3-C证据与边界](./M3_ADDON_IDENTITY_2026-10-23.md)。

# 2026-10-23 M3-B 模组元数据只读交付

Forge/NeoForge 的 TOML 声明已接入现有清单/API/页面：支持一个 JAR 多个模组、名称/标识搜索、原始版本与依赖范围；占位版本不展开，兼容性仍 unknown，写入仍关闭。最终专项 delta57PASS，前序受影响API137PASS，contracts27PASS、完整Web229PASS，最终lint/typecheck/build/diff通过；独立SolHigh复审零开放P1/P2/P3。真实Chrome/Vite/Fastify三档浏览器通过，七Manager会话关闭、零Minecraft启动/扩展写入、源文件不变。浏览器早于最终纯表/own-property解析修正，后者以57项专项delta及独立等价性复审覆盖，不重复浏览器、不冒充最终源码新全量API回归。

**M3整体IN PROGRESS**。下一步先审查兼容规则和写入身份接线，再复用已有上传/安装/生命周期事务；不直接开放写按钮。可选NeoForge核心JAR探测被原ZIP读取器以409 ADDON_JAR_UNSAFE拒绝，准确ZIP原因UNKNOWN，未绕过。依赖审计保留16项既有告警（2critical/11high/2moderate/1low），新增smol-toml未列入；发布前必须独立分诊。旧全量/LC2/严格诊断失败保留，P7 STOPPED，无commit/push/PR。见 [M3-B交付与证据](./M3_MOD_METADATA_2026-10-23.md)。以下M3-A为历史切片。

# 2026-10-23 M3-A Forge/NeoForge 模组只读清单交付

已复用 AddonInventory、API 和设计系统，实现 Forge/NeoForge 的 `mods`/`disabled-mods` 文件清单、搜索、刷新、大小和 SHA 展示；导航标注只读。后端仍明确 `writeSupported=false`，原写入 profile 只允许 Paper/Fabric，上传/安装/移除负向请求均501且文件/Manager存储不变；未解析 Forge/NeoForge 元数据，不声称兼容或实际加载。

受影响API109PASS/5files，新增真实写接口拒绝断言后API文件6/6复验；最终完整Web228PASS/38files；lint/typecheck/build/diff exit0。最终真实Chrome/Vite/Fastify run `m12-real-707f4a7f-a9f2-417c-8f3c-b93d9bc80ad7` 三档360/768/1440 PASS，七Manager会话零Minecraft启动、零扩展写入、源文件保留、端口释放。独立SolHigh源/故障修复delta审查零开放问题（6.1容量不可用时按规范使用6Sol High）。最初StrictMode重复读取引发429的BLOCKED现场保留，第一次针对性修复已实际复验通过；手机刷新图标也已补齐并复验。见 [M3-A交付](./M3_READONLY_MODS_2026-10-23.md)。

**M3整体IN PROGRESS**：下一切片验证Forge/NeoForge元数据及版本规则，再复用现有上传/安装/生命周期事务；不直接打开写按钮。M2.1环境/依赖严格诊断、旧完整回归和LC2实验失败均保留，不阻塞独立只读交付；旧实验未重跑。本切片没有新的完整API回归或真实模组加载PASS声明。P7 STOPPED，无commit/push/PR。

# 2026-10-23 M2.1 NeoForge 真实生命周期 BUSINESS PASS

**最终收口更新：** 新阶段基线 API2677PASS/148files（明确排除六项已延期旧LC2原生/容量套件）、完整Web224PASS、contracts26PASS；lint/typecheck/build通过。真实Chrome→Vite→Fastify 的NeoForge登记、立即切换、移除和重启持久化在360/768/1440全部PASS，七次Manager会话零Minecraft启动、源文件及服务端内容保留、端口释放。独立Adapter高级源码Gate零开放P1/P2/P3；浏览器最终独立证据复核也已PASS、零开放问题：初次Sol任务额度失败保留，后续Adapter审查者实际完成三份trace及七会话核验。严格diagnostics与全仓完整Gate仍BLOCKED。见 [收口报告](./M21_FINAL_GATE_2026-10-23.md)。M3已完成只读盘点：Paper/Fabric复用原P5；Forge/NeoForge扩展管理未接通，下一切片先做受控只读清单，不直接开放写入，见 [M3范围](./M3_SCOPE_2026-10-23.md)。无commit/push/PR，P7 STOPPED。

NeoForge26.3.0.95 / Minecraft26.3 / Java25 已接入原注册和生命周期链路；固定直接 Server 启动，不执行脚本或 @argfile。全新隔离 run `m2-loaders-real-7fbbffa3-e1bf-44e9-866b-d3c342b8bbd4` 五项操作成功、三代 Java 正常 exit0/null；独立世界/RCON、重启隔离、同键重放、无 crash、源文件不变、端口释放和最终停服均通过。新 Manager 重开五操作重放且零启动 PASS。

严格 diagnostics 仍 BLOCKED，runner exit1，Perflib/OSHI、terminal、Log4j 异常原样保留；不标记全仓或 M2.1 FINAL PASS。相关验证：受影响 API138PASS（最终 binding24PASS 含额外六负向）、Web4PASS、contracts26PASS；lint/typecheck/build/diff exit0。独立 Sol High pre-real 及最终源码/证据 Review 均无开放 P1/P2/P3；140次源/副本基线文件核验零 Hash 差异。详见 [NeoForge 真实验收](./M21_NEOFORGE_REAL_2026-10-23.md)。下方安装/适配待办是历史检查点；本节仅更新已验证的精确版本范围。无 commit/push/PR；P7 STOPPED，M3 未开始。

## 2026-10-23 M2.1 NeoForge离线依赖补齐，官方隔离安装PASS

用户提供桌面3个缺失JAR，官方校验值全部匹配，已复制到原短路径隔离缓存且桌面源文件未变。30项官方元数据依赖与Vanilla原版包重验通过，官方NeoForge26.3.0.95安装器实际完成安装exit0；未启动Minecraft、未修改原注册/服务端/世界、未新接受EULA。原TLS与长路径失败证据保留，本节解除当前依赖下载阻塞，不改写历史失败。

实际安装静态盘点：官方run.bat/win_args精确匹配，66项classpath加patched Minecraft/universal共68项JAR具备文件身份/SHA记录，MC26.3/Java25匹配。**全运行依赖闭包仍PENDING_REVIEW，NeoForge生产启动适配NOT IMPLEMENTED，真实启停NOT RUN，M2.1整体IN PROGRESS。** 下一步完成依赖闭包审查并接入专用Server/direct-classpath启动描述、复用原注册/生命周期，再做专项与真实隔离验收。无源码/测试改动，不重复Forge或旧LC2验证；无commit/push/PR，P7 STOPPED。见[安装检查点](./M21_NEOFORGE_INSTALL_2026-10-23.md)。

## 2026-10-22 M2.1 NeoForge来源准备检查点：27项已校验，3项下载被TLS阻塞

继续推进至NeoForge官方26.3.0.95：安装包SHA-256/元数据只读核对完成，专用Server/direct-classpath格式与Client入口已区分，SolHigh只读架构审查指出必须先闭合classpath外的运行产物依赖。尚未接入生产或执行NeoForge安装器/服务器。隔离缓存已校验27项，剩余jline-terminal、installertools、universal三项；PowerShell长路径问题以新短目录避开，随后PowerShell/curl均TLS失败，curl exit35，原日志/部分现场保留。未继续重试、未关闭证书校验、未修改Windows网络/系统。

Forge26.3/66.1.0业务PASS与121项专项及最终Review结果保持，strict diagnostics和全仓Gate仍BLOCKED；M2.1整体IN PROGRESS。下一步只续缺失官方缓存→独立安装→完整依赖闭包→NeoForge专用受控启动接线和验收，不重跑Forge或旧LC2实验，不进入M3/P7。无commit/push/PR。详见[NeoForge检查点](./M21_NEOFORGE_PREFLIGHT_2026-10-22.md)。最近额度读取五小时剩余49%、周剩余1%，未声称已耗尽。

## 2026-10-22 M2.1 Forge26.3真实生命周期业务PASS；NeoForge待适配

官方Forge26.3/66.1.0已fresh隔离安装，78文件精确来源预检通过，实际字节码确认COMMON退出清理。初次installer TLS失败exit1保留；按官方元数据校验缓存后安装exit0，未改TLS/系统/原服务器。fresh真实双实例run `m2-loaders-real-42337088-99e4-4685-be67-73a258b8ee87`：Forge正常重启、双方seed/PID/RCON隔离、同键重放、显式正常停服均通过，三代Java exit0/null、5项操作succeeded、无crash/兜底，端口/观察器释放、来源不变。新Manager重放5操作、零Minecraft启动，stopped/none/noactive/recoveryfalse。

**Forge26.3/66.1.0限定生命周期 REAL BUSINESS PASS；strict diagnostics仍BLOCKED、runner exit1。** Perflib/OSHI、authlib网络、Forge Unsafe/native与Log4j/Netty异常原样保留，不认定全部无害，不声明全仓全绿。旧59.0.5原report及单独强制清理收据保持；新增精确旧版启动拒绝和说明，识别/登记保留。最终受影响API121PASS/6files、API typecheck/build及局部lint/diff通过，真实只读预检old denied/new allowed，独立SolHigh证据及delta Review P1/P2/P3=0。

M2.1整体仍IN PROGRESS：NeoForge官方26.3.0.95安装/启动元数据已只读确认，需要专用Server主类/classpath绑定，不能用Client元数据或Forge -jar路径；尚未执行NeoForge安装器/服务器。下一步专用受控启动适配，不进入M3/P7。无commit/push/PR。详见[真实交付和限制](./M21_FORGE26_REAL_2026-10-22.md)。

## 2026-10-22 M2.1 找到上游退出修复候选；补齐26.3格式

扩大只读检索到`.java.patch`后找到关键差异：旧59.0.5实际字节码将`forceUnload`放在showGui而非onServerExit；官方26.3/66.1.0补丁放在退出清理位置。此前仅`.java`检索的“未找到调用”是有限范围结果，由本节更正，不删除历史记录。新版是有源码证据的修复候选，尚无真实运行PASS。

启动绑定仅新增精确26.3格式，保留原依赖/版本/Java/SHA/路径身份约束，拒绝未验证的新格式。专项65PASS/3files、API typecheck、局部lint通过，独立SolHigh delta Review P1/P2/P3=0。官方安装包已校验下载并只读检查清单，未执行、未安装、未启动；原安装未改。下一步fresh隔离安装/精确产物预检/真实正常停服与重启。M2.1真实验收继续BLOCKED，NeoForge未完成；无commit/push/PR，不进入M3/P7。见[候选与证据](./M21_FORGE_REAL_BLOCKER_2026-10-22.md)。

## 2026-10-22 M2.1 隔离残留已清理；上游升级尚无修复证据

用户继续授权后，仅对已捕获的隔离测试PID25020核对命令行/父PID/启动时间/进程句柄后结束，单独收据`forced-cleanup-01.json`记录exitCode=-1、exited=true；随后Java进程查询为空。未删除现场，原验收report仍BLOCKED、当时finalStopped=false，强制清理不算正常停服通过。此节仅取代下方“等待清理授权”的当前状态。

官方Forge26.3/66.1.0三个源码包只读核对：正常停服仍只unload SERVER；`forceUnload`可清理COMMON，但所查三个包没有其调用证据，其他依赖链尚未证明。不能据此认定升级已修好或必然仍失败；没有安装、升级或新启动。无源码/测试修改，不重复已有验证。M2.1真实Forge仍BLOCKED，底层artifact修复0次，NeoForge待实际产物与独立适配；不进入M3。详见[后续证据](./M21_FORGE_REAL_BLOCKER_2026-10-22.md)。无commit/push/PR，P7 STOPPED。

## 2026-10-22 M2.1 真实Forge退出阻塞已定位，仍BLOCKED

用户继续下一步后已执行freshUUID Forge+Vanilla真实验收，run `m2-loaders-real-3067ab7e-cff0-4b47-a92c-95680b0fed5c`。双实例真实启动、RCON/seed/PID归属通过，但Forge59.0.5正常RCON stop/全部世界保存后JVM未退出，重启60秒超时进入interrupted/RECOVERY_REQUIRED；没有第二代启动。Vanilla正常停服，四端口释放、原源文件未变、无原世界访问。原report **business/strict均BLOCKED、finalStopped=false、CLEANUP_BLOCKED** 保留，不得改成PASS。

独立SolHigh与实际debug.log/线程转储/安装JAR字节码共同确认：COMMON配置监视器遗留NightConfig非daemon scheduler `pool-3-thread-1`，退出只关闭SERVER watcher。不是Perflib日志、不是LT没发stop，不改超时或按端口释放算退出。已捕获隔离Forge PID25020仍活，已请求仅此PID的结束授权，未强杀或清理现场；暂停新增Minecraft运行。底层artifact修复次数0。详细原始错误、源码路径、证据及下一步见 [Forge真实阻塞](./M21_FORGE_REAL_BLOCKER_2026-10-22.md)。

M1.2完成事实、M2.1代码/专项/Review结果仍保留，不能冒称真实Forge或整个M2.1 PASS。NeoForge仍待安装产物与独立适配。无commit/push/PR，P7 STOPPED，M3未开始。

## 2026-10-22 M2.1 Forge shim 代码接通；真实验收待授权

已复用原注册/Java profile/生命周期接入Forge Bootstrap shim，绑定实际JAR依赖清单、SHA/路径/Maven坐标、Forge server/universal与Minecraft/Java版本；每次启停链路的启动边界重验身份，不执行run.bat/user_jvm_args或installer、不下载、不放宽原安全门。旧ForgeBootstrap只读识别不获启动权限，NeoForge未套用Forge规则。

本机Forge1.21.9/59.0.5 shim2.1.8 **只读来源预检PASS（81文件），未启动、未修改源**。专项集成73PASS/4files，最终受影响API134PASS/8files，lint/typecheck/build/diff均exit0；Web/contracts未改，不重复跑已有效M1.2结果。独立SolHigh发现的Multi-Release资源覆盖P2已修并加测试，最终审查见 [M2.1 Forge检查点](./M21_FORGE_SHIM_2026-10-22.md)。历史完整API失败及宿主严格诊断仍保留。

**M2.1整体IN PROGRESS：真实Forge验收NOT RUN，NeoForge NOT IMPLEMENTED。** 已请求freshUUID隔离Forge真实运行授权，以及NeoForge测试目录信息；Vanilla长期授权不转移到已有Forge/其他世界。M1.2未提交工作完整保留，无commit/push/PR，P7 STOPPED、M3未开始。

## 2026-10-21 M1.2 添加/移除与真实前后端浏览器闭环

M1.2已实现：显示实际Mock/local模式与添加说明、原注册预检/保存/即时加载复用、移除仅注销LT登记不删除服务器文件、运行/活动/恢复/不确定状态拒绝移除、当前/非当前实例选择及缓存同步、最后实例移除后保留可信Java配置。移除发布未知时隔离旧adapter，观察器收尾失败明确提示重启，不丢历史证据。当前Manager已移除ID预检即拒绝复用；旧ID历史不覆盖。

真实Chrome → Vite → Fastify/local adapters最终run `m12-real-68a9dc73-5490-4fd4-9d0c-912f1305fd50` **360/768/1440 PASS，exit0**，没有HTTP拦截或Fake API。添加/立即选择/刷新、运行中拒绝移除、正常停服后移除、全文件树hash保留、新ID重新添加、五次Manager会话持久化、空列表重启再添加、离线失败无写入、非选中移除保留选择均通过。一代隔离真实Vanilla正常exit0/null；零隐式启动，来源JAR/EULA不变、六端口释放。原注册目录/世界未修改。

最终相关API **135PASS/11files**、contracts **26PASS/6files**、完整Web **224PASS/38files**；lint/typecheck/build/diff均exit0。初次Web旧“Phase1不支持登记”文案断言失败已精确更新，原日志保留。独立SolHigh发现两项P2（旧Java profile遮蔽当前身份、Vite关闭无界等待），各一次修复后源码delta复审P1/P2/P3=0；最终证据签核见 [M1.2报告](./M12_SERVERS_2026-10-21.md)。

历史全API2510PASS/12FAIL、Perflib/OSHI/JOML/Paper严格诊断BLOCKED与原生现场不改写，不声明仓库全绿、不重跑旧CommandStore。本轮无commit/push/PR，P7 STOPPED，不提前进入M2.1/M3。下一阶段为M2.1 Forge/NeoForge受控实际启动支持；本轮收口后停止。

## 2026-10-21 用户授权上传 M1/M2 开发检查点

用户已明确授权将当前M1即时加载、M2已验证类型生命周期、测试与交付文档commit/push到现有`codex/phase-4-players-properties`，不创建PR、不合并main、不改写历史。上传前fetch确认本地/远端同为`d2dadab`，48项候选文件均为源码/测试/文档，凭证模式与8项私密RCON值比对未发现泄漏；`.manager`/runtime/test-results继续忽略，不上传配置/世界/私密证据。实际commit及push结果以随后Git核验为准。M2业务PASS与严格诊断/全仓Final Gate未通过的状态保持，不因上传而变更。下方“无commit/push”均为各自开发检查点当时事实。

## 2026-10-21 M2 当前已验证类型功能交付；真实多实例业务 PASS

**Vanilla26.3 / Paper26.2 / Fabric26.2 的M2本地生命周期业务范围已完成交付、真实业务PASS。严格diagnostics仍BLOCKED，全仓Final Gate未通过，不声明无条件M2 ENGINEERING/FINAL PASS。** M2按原路线仅接入M1受信启动契约已验证的类型；Forge/NeoForge仍为M1前置待办，不能冒称支持。详见 [M2交付矩阵、证据与问题](./M2_DELIVERY_2026-10-21.md)。

本次三个fresh双实例run：Vanilla `m2-multi-real-17d2b11e-e9fa-4d96-9887-4b9533882925`，Paper自身重启 `m2-loaders-real-9772e155-e348-4057-b1c0-b3f0f0375835`，Fabric自身重启 `m2-loaders-real-536f8da3-c95c-4707-a92a-9f9909345ed6`。各5操作succeeded，均验证并行启动、真实独立seed/RCON/PID端口、目标重启不扰对端、同键重放无多开、正常停服；共9代Java exit0/null、无crash/兜底/清理错误，源JAR/EULA及107/51依赖白名单未变，端口释放。三份新Manager进程重开检查PASS，合计15原操作重放、零Minecraft启动，stopped/none/noactive/recoveryfalse。

独立最终源码/全部真实证据Review P1/P2/P3=0（Sol6.1容量不可用后按规则fallback Sol6High）。脚本执行前的逐代异常漏检、重开路径/操作绑定P2均Attempt1修复复审关闭，未改产品语义/断言/时限。API受影响120PASS及现有Web/contracts/browser有效证据保留，最终lint/typecheck/build及diff见交付报告，不冒称全仓绿。

Perflib009/0x80070057、OSHI进程信息采集失败、Paper旧版提示/JOML警告均原样保留为严格BLOCKED，三个真实runner仍exit1，不改classifier或系统；成功业务结果单独成立。旧全API2510PASS/12FAIL和旧CommandStore现场保留，未重跑旧原生实验。测试场景/世界全部保留，P7 STOPPED，无commit/push/PR。下方“多实例/新loader真实NOT RUN、M2整体IN PROGRESS”是此前检查点，由本节按明确范围更新，不改写原报告。

## 2026-10-21 M2 双协议实例通过；Vanilla 真实重启业务 PASS

已补录双Node协议实例run `m2-multi-protocol-05531041-3c54-4f23-8091-49aa99944b70`：A/B并行、命令不串服、A重启/停止不影响B，同键重放无多开，三代exit0/null，四端口释放。独立Review P1/P2/P3=0；这是NODE_PROTOCOL_FIXTURE，真实多Minecraft NOT RUN。见 [双协议验收](./M2_MULTI_PROTOCOL_2026-10-21.md)。

真实重启run `m2-real-ce266a0a-a487-4033-9008-57955b84c8ee`：start/restart/stop均succeeded，两代fresh Done、正确游戏/RCON PID归属及真实list，同键restart重放无多开；两代正常exit0/null，原配置精确还原、端口/应用关闭，无新crash或stdin兜底。**业务PASS，strict diagnostics BLOCKED，exit1**，仅既有Perflib009/0x80070057。API受影响120PASS/8files，最终lint/typecheck/build PASS。Sol6.1容量不可用后按路由fallback Sol6High，源码/真实证据独立Review P1/P2/P3=0。见 [真实重启](./M2_RESTART_REAL_2026-10-21.md)。

M2整体仍IN PROGRESS：真实多实例、新Paper/Fabric验收、Forge/NeoForge启动支持及适用最终Gate未全部完成。已准备freshUUID双实例脚本，未确认新增实例授权前不运行。历史全API2510PASS/12FAIL及严格BLOCKED保留，旧原生实验未复跑，P7 STOPPED，无commit/push/PR。

## 2026-10-21 M2 游戏连接归属完成；授权 Vanilla 真实业务 PASS

游戏状态连接现复用Windows精确ESTABLISHED tuple/PID核验：有受管child时，握手写前、有效响应接受前、runtime采用running结果前均核对同一child/PID/lease。原探测整体时限、取消及安全门控保持；无法验证返回unknown，验证前数据及迟到结果不能冒充启动成功。无child的普通只读探测仍只能标external/none/unknown。相关 **109PASS/6files**，lint/typecheck/build/diff通过；独立SolHigh源码及真实证据Review **P1/P2/P3=0**。

已按长期授权实际运行仅一个`vanilla-26-3`：run **m2-real-ba29c4d7-0beb-4a27-a1db-380c0556a8c5**。fresh Done、游戏及RCON完整连接PID同属受管Java、真实RCON list、显式正常RCON stop均通过；Java exit0/null、无提前退出、无新crash report、无备用stdin；应用关闭、两测试端口释放、原server.properties精确还原及复核均通过。**M2本次Vanilla业务PASS；严格真实Gate仍BLOCKED**，仅保留的Perflib009/0x80070057环境诊断，不是Minecraft启动/启停失败。未修改classifier或Windows系统，未自动重跑。

真实脚本执行前Review两项P2（停服日志遗漏、清理异常可能中断报告）均在第一次真实执行前修复并复审关闭；只有一次实际启动。所有旧失败、忽略的私密证据及配置备份保留。详见 [游戏归属与真实回归](./M2_GAME_REAL_2026-10-21.md)。

M2整体仍IN PROGRESS：本次不是多Minecraft实例、Paper/Fabric新真实验收或Forge/NeoForge启动支持。下一步为支持范围内多实例集成与新鲜真实验收的边界补齐，不扩大当前Vanilla长期授权到其他服务器。旧CommandStore继续延期，P7 STOPPED，无commit/push/PR。

## 2026-10-21 M2 已连接 RCON socket 进程归属验证完成

在前一端口仲裁切片上，新增Windows只读连接归属核验：RCON TCP连接建立后、发送密码前，固定有界netstat查询服务端完整IPv4 loopback ESTABLISHED tuple，要求唯一PID属于当前受管child。每次重连重验；异步验证后、密码读取后及AUTH/命令实际写入边界复核同一socket/child/lease。失败关闭对应连接，零AUTH/零命令，不回退stdin、不自动重发。未改变系统设置或原有超时时限。

专项 **63PASS/3files**，受影响 **151PASS/8files**，最终RCON **19PASS**（套件重叠）。Windows真实隔离TCP正/负PID查询通过；默认运行时指向父进程而非受管child的反例收到零密码/命令。原两个父进程协议fixture显式注入Fake checker，仅用于其既有协议断言，生产默认核验不能通过HTTP/环境变量关闭。独立SolHigh **P1/P2/P3=0**，最终lint/typecheck/build/diff通过，本RCON小切片ENGINEERING PASS。证据见 [RCON socket归属](./M2_RCON_PEER_2026-10-21.md)。

本切片不包含游戏端口PID归属、跨Manager仲裁、真实Minecraft验收或Forge/NeoForge启动，M2整体继续IN PROGRESS。下一步游戏状态连接归属与已授权Vanilla实例真实回归；不自动将Vanilla长期授权扩展到其他实例。历史全量失败保留，旧原生实验未复跑，P7 STOPPED，本轮无commit/push/PR。

## 2026-10-21 M2 同 Manager 端口仲裁与命令代际保护切片完成

已在现有LocalRuntimeFactory/LocalMinecraftRuntime加入共享的游戏/RCON端口保留，同端口及跨角色冲突在新进程创建前拒绝，错误码`INSTANCE_PORT_CONFLICT`；不同端口可同时运行。保留按每次launch唯一身份管理，只在确认子进程退出或未成功spawn时释放；启动超时、关闭observer、活子进程error均不提前释放。RCON端口/启用状态变化不回退stdin；Console、stop、whitelist在实际发送边界复核child/代次/保留归属，阻止旧请求向后来取得同端口的新实例发送。未新增进程监督器、原生helper或持久化框架。

独立SolHigh发现默认buildApp分支缺失共享factory的P2，已最小修复：无法提供与初始adapters相同的factory时，登记仅保存为pending，不创建独立仲裁器。生产main继续共享初始/新增实例factory。最终delta Review **P1/P2/P3=0**。

相关API **139PASS/8files**；修复factory后的三文件 **61PASS**；最终运行时 **35PASS**（这些套件重叠，不合计为完整回归）。最终lint/typecheck/build/diff通过。测试使用真实隔离Node子进程、Fake状态/RCON发送边界和临时文件；没有启动Minecraft或操作真实服务端，没有旧CommandStore专项复跑。详情及代码/日志见 [M2端口隔离](./M2_PORT_ISOLATION_2026-10-21.md)。

**本切片 ENGINEERING PASS，M2整体仍IN PROGRESS**：同Manager内存仲裁不等于OS监听者PID证明，外部进程/其他Manager的端口竞争与真实多实例Minecraft/RCON验收仍待完成；Forge/NeoForge启动仍未开放。不宣称仓库全量绿，历史API2510PASS/12FAIL及Perflib严格验收BLOCKED保留。P7 STOPPED，当前未commit/push/PR，未覆盖已有M1改动。

## 2026-10-21 M1 即时加载/多实例隔离切片完成；已进入 M2

**M1 即时加载与隔离切片 ENGINEERING PASS**：保存后直接加入当前实例列表和选择器，不重启Manager、不自动启动Minecraft、不重建旧adapter；设置、白名单、日志、事件流/重放、操作互斥/恢复和性能历史均按实例隔离。加载失败/关闭竞态/同名历史证据时保留已保存登记与现场，明确返回pending及脱敏原因，不伪称已加载。新实例性能ID遗漏曾被独立Review检出并修复，旧实例样本不重置。受影响API59PASS、流/应用/HTTP认证64PASS、性能集成19PASS（套件重叠，不作为全量合计）；contracts25PASS、新完整Web221PASS、360/768/1440浏览器3PASS；lint/typecheck/build通过。独立SolHigh最终Review **P1/P2/P3=0**。详细日志、初次失败与限制见 [M1即时加载验收](./M1_INSTANT_LOADING_2026-10-21.md)。

**M2 已实际进入首个集成切片**：复用既有Paper/Fabric可信启动链与OperationService，为新即时加载实例补齐HTTP启停/重启、同键重放、JAR/EULA/Fabric库变更负向验证。受影响67PASS/4files，既有loader配置14PASS；独立SolHigh **P1/P2/P3=0**。首次16PASS/2FAIL为Fabric损坏文件按现有语义返回interrupted/RECOVERY_REQUIRED，而新增测试错期望failed；已改为精确恢复码、后续启动409、旧实例无恢复断言，无修改产品恢复逻辑或时限。见 [M2首片](./M2_LIFECYCLE_INTEGRATION_2026-10-21.md)。

本轮全部采用隔离文件/Fake运行时，没有启动真实Minecraft，没有修改真实注册表或世界；不宣称完整M1/M2或真实多实例/RCON端口归属验收。Forge/NeoForge启动描述仍未实现。历史full API2510PASS/12FAIL和严格诊断BLOCKED保留，无新的仓库全API回归、无旧原生实验复跑。Perflib继续独立ENVIRONMENT/DEFERRED，P7 STOPPED。当前基线HEAD `d2dadab4c144e5031490e0d2da4b34556524d366`，改动未提交，**无commit/push/PR**。下方保存后必须重启的M1说明是历史快照，现由即时加载能力取代。

下一步：M2多实例实际端口/进程及RCON归属验证与支持范围补齐；Forge/NeoForge仅在有已核验启动描述后开放，不凭文件名启用。其他实例真实运行仍须在对应授权边界内。

## 2026-10-21 用户授权上传当前开发检查点

本次上传包含 LC2 本地增删、LC1/LC2 实际业务验收记录、Perflib 独立环境归因、M1 添加现有实例切片及对应使用指南/测试。用户已明确授权 commit/push 到现有 `codex/phase-4-players-properties` 分支；不创建 PR、不合并 main，不改写历史。具体上传结果以 Git 提交与远端核验为准。保留全部历史失败及未完成边界，私密 `.manager`/runtime/test-results 不上传；此前“无 commit/push”均描述各自执行时的状态。该上传不代表整个仓库、完整 M1/M2 或远程功能通过。

## 2026-10-21 Perflib 独立归因完成；M1 多实例添加切片已实现

按用户最新指令，**LC1 REAL BUSINESS PASS、LC2 REAL BUSINESS PASS** 独立记录。完整日志证明 Perflib `0x80070057` 位于 Minecraft `SystemReport.ignoreErrors`/OSHI 初始化链，之后有 Done、RCON、实际增删和正常 Java exit0/null；失败的是严格 diagnostics 的验收断言，不是 Minecraft 启动失败。Windows Perflib 归类 **独立 ENVIRONMENT / DEFERRED**，不再阻塞 M1。两次历史 run 的 BLOCKED/exit1 原样保留；LT CPU/RAM 实际样本可用性尚未验证，不因此伪造指标 PASS。见 [环境调查](./PERFLIB_INVESTIGATION_2026-10-21.md)。未修改 Windows 系统、注册表、计数器或 classifier。

M1 已新增 Servers 网页登记流程：已有目录+JAR、可信现有 Java 配置、检测预览、确认保存、待重启加载列表；原配置备份/原子保存、身份/revision 冲突与最终授权复核。保存不启动 Minecraft、不改世界/配置、不热插运行 registry；正常停服后手动重启 Manager，既有加载器读取多个实例，沿用现有切换。API受影响 **98PASS/5files**，contracts **25PASS**，新完整Web **220PASS/37files**，三档浏览器 **3PASS**，lint/typecheck/build通过，独立SolHigh **P1/P2/P3=0**。首次API未知字段被AJV剥离、UI夹具清理与查询测试异步加载失败均已保留并最小修复，无放宽断言/时限。

这是 **M1 添加现有本地实例切片**，不冒称 Forge/NeoForge 启动/M2/全 M1 完成或仓库全量 PASS；无新的全 API 回归、无旧原生实验复跑。旧 full API2510PASS/12FAIL 与真实严格 diagnostics BLOCKED 仍在。未运行真实Minecraft或改当前注册表，无commit/push/PR，P7继续STOPPED。下一步为M1 loader专用识别/启动描述与后续M2，详情见 [M1交付](./M1_REGISTRATION_2026-10-21.md)。下面“不进入M1”的记录已被本次用户新授权取代，保留为历史。

## 2026-10-21 LC1/LC2 真实业务通过；完整验收仍有宿主诊断阻塞

已按长期授权实际启动注册的 `vanilla-26-3` 测试实例。第二 run `lc12-real-bf9f353d-0c10-40e1-9840-1a0c90420a6c`：LC1 动态发现、保护保存、Manager 重开幂等及难度/模式/人数真实生效 PASS；LC2 真实历史候选添加、重复添加、删除、不存在反馈、运行时与磁盘名单一致 PASS。新增合并 API **232PASS/10files**；harness 语法/lint/diff PASS；独立 SolHigh 最终证据 Review **P1/P2/P3=0**。

**完整真实验收仍 BLOCKED**：两次启动均出现 OSHI/JNA `Perflib 009` ERROR/WARN、`0x80070057`，未忽略或改 classifier，最终 foreground exit1。没有 Windows 系统修复（0次）、没有重跑旧 LC2 原生测试、没有产品源码修改。首次 `lc12-real-447e8e00-b204-471d-b217-6b841a70e3d5` 的部分检查/NOT RUN/BLOCKED 记录原样保留。

两次 Java 显式正常停止、exit0/null、关闭；第二次端口释放、应用关闭，原 server.properties/whitelist.json/usercache.json 精确还原，后续三份 Hash 比对均 true。保留原有 crash report 和所有历史现场。未宣布仓库全量 PASS，按本次顺序 **M1 未开始**；P7 继续 STOPPED，无 commit/push/PR。详情及后续最小动作见 [LC1/LC2 实际验收](./LC12_REAL_VALIDATION_2026-10-21.md)。下方旧“真实 NOT RUN/需授权/只读”是历史快照。

## 2026-10-21 已注册 Vanilla 测试实例完整操作授权（当前权限）

用户已长期授权 Codex 自主操作 LT 当前注册的 **`vanilla-26-3` / Vanilla 26.3 测试实例**，包括本地文件/配置/世界/玩家/白名单/备份的读取修改新增删除、启停重启、明确归属的进程管理、Console/RCON 和反复真实功能验证，无需逐次申请确认。已只读核对当前注册映射、无 reparse-point 的目录路径及 JAR version.json=26.3；具体 canonical root/JAR 观察值记录在忽略的 `.manager/test-instance-authorization.json`。授权边界与使用规则见 [长期测试授权](./TEST_INSTANCE_AUTHORIZATION_2026-10-21.md)。

此前“真实 Minecraft NOT RUN/需另行授权”的记录保留为当时事实；未来在这个已授权实例上不再把重复审批作为阻塞。真实验收仍必须实际运行并按证据报告，不能因授权到位直接标为 PASS。优先通过 LT 接口执行，必要时可直接排查测试目录和已确认归属的进程；可行时优先备份破坏性测试现场。

本次只更新授权规范和记录，未启停 Minecraft、未修改其配置/世界/白名单，也未运行真实验收。下一次 LC1/LC2 验证可直接进入该实例真实测试。P7 继续 STOPPED / OUT OF CURRENT SCOPE；其他服务器/项目/Windows 系统和网络不在授权范围，Git commit/push/PR 规则不变。旧原生 CommandStore 技术债继续延期。

## 2026-10-21 LT LC2 本地极简增删（工程检查点；真实测试授权已在上节补齐）

按用户最新指令，LC2 生产路径已改为当前受管 Vanilla 26.3 的固定 RCON 增删，不使用旧 CommandStore / GuardStore / Windows ACL helper，不承诺跨崩溃 exactly-once，不创建持久后台任务，也不自动重发不确定命令。旧代码、原生失败记录和保留现场继续 DEFERRED；下文旧检查点中“增删未接线/只读”是当时事实，现由本节的新实现状态覆盖，不能据此恢复旧原生优化。

已实现：保存名单与运行时名单分别展示；当前实例 usercache.json 历史候选；手动和候选共用一条添加 API；候选一键添加；删除前确认目标；原生命令响应、相关日志窗口、受管进程健康及磁盘成员变化联合核验；成功/明确失败/UNKNOWN；页面可见时 5 秒顺序刷新、隐藏暂停、切换取消旧请求、失败保留旧数据。RCON 不可用/停止/非受管/版本不支持/锁或恢复冲突时保持只读，不自动开服或开启 RCON。保留现有本地入口保护及已配置认证的 Session/CSRF/重认证。

最终受影响 API **170 PASS（9 files）**；contracts **20 PASS**；Web 全套 **217 PASS（36 files）**；三档 Chrome Fake API **360/768/1440 3 PASS**；项目 lint/typecheck/build/diff 通过。独立 Sol High 最终源代码/delta Review **P1/P2/P3=0**，初始日志观测 P2 与键盘导航 P3 已修复。只读核对已有隔离 Vanilla 26.3 JAR 命令文本，未启动 Java。细节和真实验证范围见 [LC2 本地 MVP](./LC2_LOCAL_MVP_2026-10-21.md)。

真实 Minecraft 增删验收 **NOT RUN，需另行授权**；本轮没有执行旧原生/容量专项或新的仓库全量回归。此前 API 2510 PASS / 12 FAIL 仍为历史全量结果，不能由本次专项自动改写为绿。新局部工程实现可验证，不宣称整个项目 Final PASS。白名单开关、拒绝日志候选、离线成员编辑、Paper/Fabric 写入仍不在本轮范围；运行时开关保持未知。

下一步是用户授权后的新鲜隔离 Vanilla 真实验收；没有真实运行授权时可继续 LC1.1 独立验收，不需要重做已完成的 LC2 页面或旧原生基础设施。LC1.1 和 LM1/LM2 仍按各自证据验收，不依赖旧 LC2 CommandStore。P7 **STOPPED / OUT OF CURRENT SCOPE，非 PASS**；本轮未 commit/push/PR。

## 2026-10-20 本地优先路线更新（历史路线；后续 LC2 状态见顶部）

Phase 7 远程访问状态：**STOPPED / OUT OF CURRENT SCOPE，非 PASS**。停止 Tailscale、Cloudflare、公网入口、Native Client/Serve 竞态及真实远程部署开发；保留代码、测试、文档和历史证据，远程入口保持关闭。只有用户明确重新授权后才可恢复。

保留现有代码、测试、文档与历史证据，远程默认关闭。现有本地账号、Session、HTTP/WS 认证、CSRF/Origin、权限和审计继续作为服务器管理的必要依赖，不删除或降级。

当前主线改为本地单用户服务器管理，按实际检查点推进：

1. M1：添加、检测、注册和切换 Fabric / Forge / NeoForge 服务端；当前尚无首类 Forge/NeoForge 注册与启动适配。本轮只推进 Forge 的只读 JAR 类型识别，不授予启动能力。
2. M2：受控管理已支持的模组服务端启动与停止；复用现有进程监督、实例身份、锁和恢复门控，不新建第二套监督器。
3. Mods / Plugins：Phase 5 的插件/模组管理已有历史 Final PASS；不重复实现。只在 M1/M2 集成确有缺口时补做对应的适配验证。
4. LC1.1：完成独立 Vanilla 配置验收。动态发现与受支持字段保存已有专项及浏览器通过记录；全项目回归仍保留 API 失败，因此不得将整体 Final Gate 标为 PASS。LC2 不再是 LC1.1 独立验收的前置条件。
5. LM1：性能页面和历史曲线已有实现与三档浏览器通过记录；继续完成实际监测数据验收，不重新开发已完成 UI。此工作不依赖 LC2 写入。
6. LM2：继续验证可信数据源与告警；没有可信来源的 TPS/MSPT 保持 N/A。此工作不依赖 LC2 写入。
7. LC2 在线增删：旧原生 CommandStore 路线正式 DEFERRED；未来本地 MVP 可评估 RCON 单次发送、结果不确定时 UNKNOWN/手动刷新，不自动重发，也不要求通用 exactly-once 框架；新操作链仍未实现。白名单只读继续保留，离线编辑需可信 UUID 和停止态安全保存。
8. 本地交付收尾：各独立模块可分别推进和验收；全项目 Final Gate 仍须诚实处理历史/当前完整回归失败。真实 Minecraft 验收另需明确授权。

### 2026-10-20 M1 Forge 只读类型识别切片

新增对精确 `net.minecraftforge.bootstrap.ForgeBootstrap` manifest 主类的只读类型识别。接口标记 `type=forge`、提供 `forge-bootstrap-main-class` 证据和“启动配置尚未受支持”提示，置信度保持 medium；现有 lifecycle trust gate 仍拒绝 Forge 启停，能力仍不开放。未识别 NeoForge、未增加注册 UI、未创建或修改服务器配置，也未启动服务端。针对性测试 7/7 PASS，API typecheck、变更文件 lint、`git diff --check` PASS。没有执行完整回归/build/真实验收；工作区原有未提交变更继续保留。该切片不代表 M1 完成。

冻结远程不等于删除代码、解决历史失败或宣布正式稳定版。本次仅更新方向与检查点；不自动 commit/push/PR、不启动真实服务器或变更网络。

### 2026-10-20 Settings / LC1 架构职责核对

确认 Settings 已按本地配置文件编辑器工作：Settings/Properties 页面读取当前选中且已注册实例的实际 `server.properties`；Fastify 仅接收 `serverId`、受限字段和值，不接受任意路径；保存复用 LC1.1 版本规则、revision/外部变化冲突检查、`PropertiesGuardStore`、事务日志、幂等和实例/服务状态门控。Manager 不自动启动、停止或重启服务器。此链路不调用 LC2 CommandStore、白名单 GuardStore、RCON 或命令调度。

已验证可保存范围为本地 Vanilla 26.3 的六项：`motd`、`max-players`、`difficulty`、`gamemode`、`pvp`、`online-mode`。均需保存确认并重启生效；关闭 `online-mode` 需额外确认。未知/敏感/重复字段和其他未验证版本保持只读。其他注册类型的 `server.properties` 可受控发现，但没有继承 26.3 写入权限；Paper/Spigot YAML 与模组配置未实现。

判定：现有 LC1.1 已满足本指令的简化职责边界，无需重复开发或改写保存系统。本次只同步配置编辑边界与适用范围；没有修改产品源码或运行测试。LC1.1 独立最终验收仍待完成；最近全项目完整回归 Contracts 18 PASS、API 2510 PASS / 12 FAIL、Web 207 PASS，保留失败且不宣称整体 PASS。CommandStore 与 Settings 无生产依赖关系，LC2 失败不阻止 LC1 Settings 的独立验收。Phase 7 继续 PAUSED。

### 2026-10-20 LC2 CommandStore 正式止损与路线调整

按用户决定停止旧原生 CommandStore 的重复优化、恢复复测和 helper/ACL 性能扩展。当前状态拆分为：白名单只读 **ENGINEERING PASS**；在线白名单增删 **BLOCKED**；旧原生 CommandStore **DEFERRED**；新在线操作方案 **NOT IMPLEMENTED**。LC2 整体不标 PASS。

最新原生证据仍为 `NATIVE_OBSERVATION_DEADLINE` 与 `CLEANUP_BLOCKED`：`commands.admit()` 进入 intent 持久化后，50 秒期限内未观察到完成凭证；namespace 收据已发布，command receipt 仍为暂存状态。没有证据证明 RCON 已发送。准确内部等待点仍 **UNKNOWN**。隔离现场和历史失败不删除、不强制清理、不改写成 PASS。本次仅更新文档，未重跑测试、启动 Minecraft、清理现场或修改产品代码。

CommandStore 超时优化仅影响当前尚未交付的 LC2 在线写入候选，不阻止独立的 M1、M2、Phase 5 Mods / Plugins 既有交付、LC1.1 独立验收、LM1 或 LM2。全项目 Final Gate 仍受完整回归历史失败影响，不能把“模块不依赖 LC2”误写成“全项目回归通过”。Phase 7 继续 **PAUSED**。

未来 LC2 如恢复，先做范围有限的持久化方案可行性验证；必须证明发送边界前可靠意图、单次发送、重启识别、无不安全重发及无法确认时 UNKNOWN。可评估 SQLite 等方案，但不得直接用普通文件写入替换保护，也不得默认复用旧 CommandStore。方案不能证明安全时，保持只读并停止该路线。

本次止损决定落实只修改 PROGRESS 与技术债文档；工作树中此前已有的未提交源码/测试改动原样保留，未在本任务中调整。没有运行测试、完整回归、lint、typecheck 或 build；未 commit / push / PR；未启动真实服务端或改动真实网络/系统。详细分类见 [技术债登记](./TECHNICAL_DEBT.md) 和 [CommandStore 决策记录](./LC2_COMMANDSTORE_DECISION_2026-10-20.md)。

2026-10-20 LC2 STOP-LOSS DECISION: production remains readonly (main has no member factory); candidate RCON coordinator genuinely depends on CommandStore durable dispatch evidence, no safe drop-in replacement demonstrated. Online mutation delivery DEFERRED/BLOCKED; safety guarantees MUST_FIX before future enablement. No further native optimization/reproduction this slice. Existing readonly API16PASS/Web8PASS; full green/real acceptance NOT CLAIMED. LM1 independent and already implemented history UI: resume remaining actual monitoring checkpoint, do not restart it. See LC2_COMMANDSTORE_DECISION_2026-10-20.md. RemotePAUSED; no product source/test changes, no forced cleanup/Git/server/system actions.

2026-10-20 latest recovery checkpoint: formal request-normalization fixture fix gives guard crash/restart1PASS41.82s, original50s and all recovery/zero-resend assertions intact; independent SolHigh0findings, APItypecheck/changedlintPASS. Newly run dispatch checkpoint case50sFAIL during command intent persistence before boundary, CLEANUP_BLOCKED preserves fixture; no further native run/full regression/overallPASS. See LC2_CRASH_TIMING_2026-10-20. LC2/LC1.1 finalBLOCKED, remotePAUSED, no realserver or Git publication.

2026-10-20 latest native-debt checkpoint: direct detached survivor 1PASS, ordinary default GuardStore roundtrip 1PASS (39.75s), physical-capacity file3PASS; original limits preserved, independent scoped review0findings. Affected crash/restart guard case still hits shared50s NATIVE_OBSERVATION_DEADLINE after durable checkpoint; CLEANUP_BLOCKED preserves fixture, dispatch body stopped. No new native rerun/full regression after safety stop, no overallPASS. Details TECHNICAL_DEBT and LC2_API_FAILURE_REPAIR_2026-10-20; local evidence test-results/lc2-debt-path-2026-10-20. LC2 production/LC1.1 finalGateBLOCKED, remotePAUSED, no realserver/system/network/Git actions.

2026-10-20 LC2 prototype count root RESOLVED Attempt1: strict ordered anonymous ACL trace proves current17queries/51targets after first-pair batching, replacing obsolete23/63 counts without changing ACL/deadline/product logic. New isolated native tests:guard/scope/rotation/retention4PASS94.48s; default-active-parent-death/idle-handoff2PASS48.59s, both exit0. Six distinct targetedPASS, other selectionsNOTRUN; not full9-case/API green. SolHigh source0findings, changed lint/diff0. Detached survivor stillUNRESOLVED; ordinary/capacity2repair stops preserved. Historical full2510PASS/12FAIL not overwritten or arithmetically reduced. LC1.1 finalGateBLOCKED; remotePAUSED; no realserver/system/network/Git actions. See LC2_API_FAILURE_REPAIR_2026-10-20.md and ignored test-results/lc2-prototype-count-repair-0b9b4253-a1f7-44d7-b7e0-dded0e5fef5b.

2026-10-20 LC1.1 final checkpoint (supersedes preceding IN VALIDATION): Vanilla dynamic server.properties end-to-end candidate implemented; scoped source/delta SolHighP1/P2/P3=0, browser360/768/1440 3PASS, final lint/typecheck/all-workspace build/diff PASS. New full check exit1:Contracts18PASS/API2510PASS+12FAIL/Web207PASS. Failures confined to LC2 prototype/native/capacity files (7/3/2); prototype now observes queries17/targets51 versus expected23/63, no assertion relaxation or fix performed. Native cleanup evidence retained; CIM inventory denied0x80041003, global helpersClosed not claimed. ENGINEERING PASS NOT CLAIMED; realMinecraftNOTRUN; YAML/mod configs NOT IMPLEMENTED, remotePAUSED. No Git publication. Details LC11_DYNAMIC_CONFIGURATION_2026-10-20.md; raw test-results/lc11-final-2f864112-b6db-4f90-8a6d-cfc14e79f8dc.

2026-10-20 LC1.1 dynamic configuration candidate IN VALIDATION: Vanilla server.properties discovery + metadata-driven core/known/unknown UI/search; exact26.3 six-field writes reuse existing transaction, missing/duplicate/unsafe targets refused. Unknown versions/types read-only; no YAML/mod config support yet. Bounded privacy projection, identity-bound revision,30s visible-page reads, explicit external comparison, invalidated drafts retained until discard. Independent SolHigh source/deltaP1/P2/P3=0 after review fixes. Browser360/768/1440:3PASS after fixture route correction; final Web refresh-only delta validation PENDING. Full npm.cmd run check currently collecting at ignored test-results/lc11-final-2f864112-b6db-4f90-8a6d-cfc14e79f8dc; known LC2 native/capacity failures reproduced, NOT LC1.1 PASS and no claim whole project green. Do not repeat active tests. RealMinecraftNOTRUN, remotePAUSED, no Git actions. See LC11_DYNAMIC_CONFIGURATION_2026-10-20.md.

2026-10-20 debt closure checkpoint: properties session-navigation receipt and route bundle split IMPLEMENTED. Web frozen suite200PASS/34files/exit0; subsequent Router navigation-only test22PASS/exit0 (one added test, no product change). Browser LC2/LM1/auth360/768/1440:9PASS/exit0. Web/API typecheck, project lint, Web build and diff PASS. Main chunk418.70kB/gzip127.22kB. Independent SolHigh final deltaP1/P2/P3=0. Capacity Attempt2 STILL FAILS:1PASS/2FAIL/exit1 at unchanged50s, command replay reached44310ms; two repairs exhausted, no Attempt3. Separate owner release observation succeeds2069/2056ms, not proof cumulative failure resolved. ProductionLC2 read-only/BLOCKED; remotePAUSED; realacceptanceNOTRUN. Current complete debt index: [TECHNICAL_DEBT](TECHNICAL_DEBT.md). No Git publication or real server/network actions.

2026-10-20 API8FAIL repair remains BLOCKED: ordinary native root Attempt1 .NET ACL reader parity and Attempt2 paired manifest/chunk ACL reads improve guard completion to40320ms but original50s roundtrip still fails at owner-release (native3FAIL/exit1, dependent death bodies stopped). No Attempt3. Physical capacity Attempt1 bounded scan/preparation still29PASS/2FAIL, exact exhausted inner stage UNKNOWN. Retained-parent inert detached launch exit0/null/no script marker; no production-equivalent fix or rerun claimed. Independent source reviews P1/P2/P3=0; focused30PASS, affected70PASS and new synthetic26PASS overlap; API lint/typecheck/build/diff PASS. Shared auth affected regression23files289PASS/exit0/444.08s, including actual native credential/reset/interruption and unsafe-ACL negatives; no new whole-project PASS. Original failed fixtures/evidence retained; LC2 production read-only, remote PAUSED, no Minecraft/system/network/Git actions. See LC2_API_FAILURE_REPAIR_2026-10-20.md.

2026-10-20 LM2-A observation notices delivered: timestamped snapshot crash/recovery/unknown hints, unavailable/stale metric and failed-read notices, explicit unsupported TPS/MSPT semantics. Focused17PASS; fresh Web188PASS/32files; browser360/768/1440 3PASS; Web lint/typecheck/build PASS; independent SolHigh source+type-only delta P1/P2/P3=0. Initial TS2375 type-only issue fixed Attempt1 without changing strictness/runtime. Whole LM2 NOT PASS: no verified TPS/MSPT source or real acceptance. Local players metric remains unavailable; existing list API is separate. Prior API8FAIL/LC2 production BLOCKED retained; remote PAUSED, no Git publication. See LM2_VALIDATION_2026-10-20.md.

2026-10-20 LM1 frontend history delivered: four truthful bounded SVG trends, source timestamps/gap handling, pause/manual refresh, hidden-page resume, range selection and explicit old-snapshot labels. Focused13PASS; fresh complete Web184PASS/31files; browser360/768/1440 3PASS; Web typecheck/changed-file lint/build PASS; independent SolHigh P1/P2/P3=0. See LM1_VALIDATION_2026-10-20.md. This supersedes older LM1 NOT STARTED entries only. Global regression remains BLOCKED with prior API2491PASS/8FAIL; LC2 production remains read-only/BLOCKED, no native rerun. Real monitoring acceptance NOT RUN. LM2 next; remote PAUSED; no commit/push/PR.

2026-10-20 LC2 online RCON MVP candidate implemented (supersedes the earlier same-day read-only/copy-only checkpoint below). Dedicated generation-bound RCON transport; existing OperationService/CommandStore/GuardStore composition; immutable bounded response/after-guard evidence; strict recent-auth member and evidence-only recovery APIs; React confirmation/status/uncertainty UI. Construction-only Fake integration/browser PASS, production main supplies NO member factory and remains read-only. Independent SolHigh final source/delta P1/P2/P3=0; actual durability/production Gates NOT PASS. Frozen22/22 unchanged after the new full check: lint/typecheck PASS, Contracts18PASS, API2491PASS/8FAIL (3 native/prototype/capacity files), Web174PASS, overall exit1. Separate full production build PASS/exit0 (existing chunk-size warning); diff check PASS. Final browser360/768/1440 3PASS/exit0 after two documented fixture corrections, historical failures retained. Ordinary native guard roundtrip failed NATIVE_OBSERVATION_DEADLINE (50s), secondary deliberate CLEANUP_BLOCKED; two dependent cases stopped. This selected storage dependency cannot be waived as extreme capacity. Prototype and physical-capacity failures remain separately DEFERRED; no native repair/rerun, all failed evidence retained. No real Minecraft/credentials/user-world/network/system changes, no commit/push/PR. LC2 IN PROGRESS/production BLOCKED; real acceptance NOT RUN; remote PAUSED. Recommend LM1 independently rather than continuing unrelated helper experiments; LM1 NOT STARTED. See LC2_RCON_MVP_DELIVERY_2026-10-20.md and ignored test-results/lc2-rcon-final-c75fdd6b-73c0-4b67-be9b-ca3c7c702059.
2026-10-20 delivery-policy reset: LC2 is now scoped to local running Vanilla26.3 RCON single-member MVP. Offline editing, compiled-helper D3 and extreme-history research are DEFERRED, not automatic MVP prerequisites; historical failures remain unchanged. Independent SolHigh read-only dependency review confirms reusable OperationService/reader/policy/auth, but dedicated generation-bound RCON dispatch, real response/persistence rules and production durable evidence composition are still missing. Per user-authorized fallback, member mutations remain UNWIRED/BLOCKED and GET-only; no unsafe Console/Fake shortcut. Page now explains the actual limitations; UI4/4 and changed-file lint PASS/exit0. No real Minecraft or native experiment, no full regression claimed, no commit/push/PR. Recommend LM1 next instead of more unrelated native work; LM1 NOT STARTED. Remote PAUSED. See [current delivery decision and technical debt](LC2_RCON_MVP_DELIVERY_2026-10-20.md). Older next-step statements below are historical and do not override this scope reset.

2026-10-20 user-authorized Git publication checkpoint: package the LC2 helper source/test preparation and D3 investigation records on codex/phase-4-players-properties. This is a development checkpoint, NOT LC2/D3 PASS: capacity and actual signer prerequisites remain BLOCKED, compilerTrust pending, member writes UNWIRED, remote PAUSED. Private runtime/.manager/test-results evidence stays ignored and local. Commit identity and push outcome are recorded by Git and the upload response; no main merge or PR is part of this request. Earlier no-publication/dirty-tree statements below describe their historical execution snapshots.

2026-10-20 USER REQUESTED STOP after current small step. D3 actual signer observation4f34e2bb-129b-4496-8814-d49cec52aa81 BLOCKED(wrapperexit1): WVT0 but returned-index gate region did not reach index0 assignment; exact returned index/inner cause UNKNOWN. Helperexit0/null,stateClosed/helperClosedtrue,no compiler/artifact/worker/world. New synthetic22/22PASS(actualprocess0),8files70PASS,lint/typecheck/diff0,independent memory+pre-run review0,candidate19/19posthash. Newline suspicion WITHDRAWN(actualwriteexprJSONparsePASS; originalwrapperunchanged). LC2 capacity stillBLOCKED/memberwritesUNWIRED/remotePAUSED/compilerTrustpending. NEXT separately reviewed bounded actual-index/stage diagnostic, no unchanged retry/no weakened sentinel/no compile. Root-cause substantive repairs0. Branchcodex/phase-4-players-properties,HEAD0ff02f03 unchanged,59dirtyentries/privateevidence tracked0/no commit/push/PR. See LC2_D3_PRERUN_2026-10-20.md. Earlier NOT RUN checkpoint below is historical.

Historical 2026-10-19 D3 safe checkpoint: D2 frozen56 unchanged,9files302PASS/lint/typecheck/build0(6.17s). Offline observation d8abcf38-d7d6-4a18-abac-201f86d9caef actualexit0/WVT0/closed, compilerTrustpending. Signer source candidate6files67PASS/frozen14v3/source reviews0; new signer then NOT RUN. Later2026-10-20 entry above supersedes that pending status without rewriting this historical evidence.

2026-10-19 D1 source-design checkpoint: fixed compiled ACL helper launch/ownership topology and interruption table completed; independent Sol High first review P1=0/P2=2/P3=1, document revisions and delta review close all three, final actionable P1/P2/P3=0. Bootstrap-native terminal witness, Node exact-epoch per-generation permit and terminal-closure resource settlement selected. Existing46-file source/test candidate fingerprints46/46 unchanged; no tests/native/build rerun in this docs-only slice. NEXT D2 source-only protocol/descriptor/bounded handles and deterministic tests. D3 trust/build and later native/capacity remain pending; wholeLC2 capacity BLOCKED, historical179PASS/1FAIL retained, memberwrites UNWIRED, remote PAUSED. No commit/push/PR. See LC2_COMPILED_HELPER_D1_2026-10-19.md and LC2_COMPILED_HELPER_D1_REVIEW_2026-10-19.md.

2026-10-18 source preparation checkpoint: native owner-retention C# extracted byte-identically; pre-edit 32-wrapper parity PASS. Focused179PASS/1FAIL(probe cwd/fixture path mismatch; exact child exit UNKNOWN), lint/typecheck/build/diff0; no native rerun/full regression. Candidate46-file manifest saved; previous frozen manifests historical. LC2 history capacity remains BLOCKED; remote PAUSED/memberwrites UNWIRED. See LC2_RETENTION_EXTRACTION_2026-10-18.md. No commit/push/PR.

2026-10-18 accepted diagnostic checkpoint: read-only real-session timing rune2819fa8-0726-429a-974c-4a1da6c4c3a4 actualexit1/60871ms, open50017.6405ms, exact actionprimarycancelled(released/resources0),31sessionsclosed/961queries/2400targets. First-call bundle43285.6721ms dominates vssteady2694.0943ms/close640.0472ms; purestartup/compile/owner/IPC breakdown UNKNOWN. Original50/5 deadlines unchanged; fixture1000/2000+existinglockidentity/source43 preserved, ownerreleased.8observertests/staticPASS, independentSolHigh source/pre-run/final evidenceP1/P2/P3=0. Capacity remainsBLOCKED/memberwritesUNWIRED/remotePAUSED. NextfixedcompiledACLhelper source-design candidate; artifactnativepins/opaqueownerbootstrap/provenance areOPEN prerequisites; no binarybuild/run/defaulttransportchange. See LC2_HISTORY_TIMING_2026-10-18.md and LC2_COMPILED_ACL_HELPER_PLAN_2026-10-18.md. No full-project/Git publication.

2026-10-18 current BLOCKER LC2-HISTORY-NATIVE-001: corrected seed prepared1000 one-chunk Guards,33helpers0/null; fresh runbca9b9d1-70ac-40d1-984d-e07e548e63b3 real cold-open exceeded original50s(50009.0221ms),WHITELIST_GUARD_UNSAFE/actiondeadline/actualforegroundexit1(110689ms). Confirmedreleasedowner/action/resources0/handles0; source18/frozen40unchanged; retained1000/2000files independentlypostverified unchanged,knownrunnerabsent. No product performance fix yet; exact cost split UNKNOWN. New23files626affectedPASS/static0, priorunchangedproductbuild0. Firstsetupfailurea129f676 andnull-exitreceipt preservedBLOCKED; fixtureJSONFix1resolved. Nextreadonlyevidencereview/justifiedboundedcostattribution, no unchangedretry/timeoutincrease. LC2 memberwrites UNWIRED, remote PAUSED; no full-project/Git publication. See LC2_HISTORY_OPEN_VALIDATION_2026-10-18.md.

2026-10-18 continuation: LC2 history work IN PROGRESS. Product scan hoists identical bounded prefixes only; no ACL/deadline/capacity change. Relocated intact history tests and extracted unchanged fixture:257focused/23files625affected PASS, lint/typecheck/build/diff0, frozen40. First native history run a129f676-da38-4cab-a70c-c93c334d591d BLOCKED in setup before cold-open; actual original runner exit UNKNOWN (PS null), helpers closed/owner released/active0/fixture retained. Read-only JSON-expression repro confirms seed command argument parsing defect; Fix1 parenthesizes InputObject,16seed tests PASS. New40-file frozenv3/affected/delta review pending before new native run. LC2 member writes UNWIRED, remote PAUSED; no full-project/Git publication. See LC2_HISTORY_OPEN_VALIDATION_2026-10-18.md. Previous records below are historical.

2026-10-17 user-authorized GitHub development checkpoint: publish the reviewed LC2 owned publication, bounded groups, six-file stored reader, synthetic/native probes and progress/validation records to the existing feature branch. This is MAX64_CREATE_ONLY component PASS, NOT wholeLC2 completion. Frozen35/native19 still match;236focused/604affected/static/build/finalSolHigh0 evidence remains valid. No new implementation or test run for upload; private runtime/.manager/test-results remain ignored and untracked. Git records and the upload result identify the resulting commit; all previous no-publication statements below describe their historical execution checkpoints. LC2 IN PROGRESS/member writes UNWIRED, remote PAUSED; no merge or Phase transition.

2026-10-17 latest accepted checkpoint: MAX64_CREATE_ONLY empty-history component PASS after wide-only six-file stored reader. Run lc2-wide-capacity-6065f364-947f-486c-a519-2a9a11c5c1f8:productcreate39721.3965ms<original50s,component43745ms,actualforegroundexit0/44449ms,all64chunks+manifest/hash/pinned verified,action+ownerreleased/resources0/active0/root+parentabsent. Frozen35/native19 independentlymatch;finalSolHighP1/P2/P3=0.236focused/new21files604affected PASS,lint/typecheck/build/diff0(build4.72s,existing543.14KiBwarning). P3arrayrowRED preserved/Attempt1closed. Historical1596158c50030msBLOCKED report/fixture unchanged; exact old exhaustedawait stillUNKNOWN. NEXT maximum-history scan and live product interruption/CommandStore/default integration Gates;wholeLC2 IN PROGRESS/memberwrites UNWIRED,Remote PAUSED,no latestfullprojectPASS/noGitpublication. See LC2_STORED_BATCH_VALIDATION_2026-10-17.md. Prior checkpoint statements below are historical.

2026-10-17 safe continuation checkpoint: MAX64 remains BLOCKED (LC2-MAX64-DEADLINE-001); no native rerun or post-failure product repair. Independent failure review confirms actiondeadline/create50030ms/actualexit1, releasedowner+resources0 and unchanged35/19 hashes; exact exhaustedawait UNKNOWN. Next six-file wide-only stored-read design independently approved(P1/P2/P3=0) for SOURCE implementation, not execution; see LC2_WIDE_STORED_READ_NEXT_2026-10-17.md. Current5-hourallowance lastobserved95%used/5%remaining; no new large step opened. Branch codex/phase-4-players-properties,HEAD77881234;35worktreeentries(8modified/27untracked),privateevidence tracked0,no commit/push/PR. Resume from typedwide readChunkBatch + deterministic fault tests;defaultStores/CommandStore/memberwrites UNWIRED,Remote PAUSED.

2026-10-17 current blocker LC2-MAX64-DEADLINE-001: exactone MAX64_CREATE_ONLY native run lc2-wide-capacity-1596158c-21d3-44f2-8fcf-f647afb2e683 BLOCKED, original50s action exhausted(create50030.296ms),WHITELIST_GUARD_UNSAFE/envelope deadline; actualforegroundexit1/54845ms. All64chunks+manifest exist but no successful receipt/finalverification; exact await UNKNOWN. Frozen35/native19 unchanged,action/ownerreleased/resources0/noactiveprojectprocesses. FailedUUIDfixture preserved. WideStore synthetic188focused/556affected/static/build/SolHigh0 acceptedonly. Next wide-only stored-read batching design, not originalrerun/timeoutincrease. LC2 IN PROGRESS/memberwrites UNWIRED/Remote PAUSED,no Git publication. See LC2_MAX64_BLOCKER_2026-10-17.md; prior entries below are historical.

2026-10-17 latest accepted checkpoint: UNWIRED openOwnedWide GuardStore synthetic integration PASS; all64chunks/256KiB under ONE original50s action, original per-file stored readback and manifest-last verification retained.188focused/new21files556affected PASS, lint/typecheck/build/diff0,build4.62s,frozen34/34,independentSolHigh0. Native MAX64_CREATE_ONLY probe source/pre-run review pending; no native capacity claim. Default Stores/CommandStore/member writes unchanged;LC2 IN PROGRESS,Remote PAUSED,no Git publication. See LC2_WIDE_STORE_VALIDATION_2026-10-17.md.

2026-10-17 latest checkpoint: separate UNWIRED wide16 publication component accepted; run lc2-owned-wide-group-daaa0b64-1d8b-4fff-863e-a94ae58ff196,64KiB/16hashes,17.147s/17.565s actualexit0,owner/actionreleased/resources0/rootabsent,frozen34/native14,SolHigh0. New21files545affected/177focused PASS,lint/typecheck/build/diff0. Existing8contract/payload anddefaultStores unchanged. Real64capacity/history,Guard/CommandStorecomposition/defaultmigration,producttransport/Move/NodeIOdeath andwholeLC2 stillpending; memberwrites UNWIRED,Remote PAUSED,no Git publication. See LC2_WIDE_GROUP_VALIDATION_2026-10-17.md.

2026-10-17 latest accepted checkpoint: grouped6+2 held-descriptor readback passed normal8chunk native; run lc2-owned-group-3ee7a650-26da-48f3-ab8d-7bd4eedda2b3,17.986s/18.426s actualexit0,exact32KiB/8hashes,released/resources0/rootabsent,frozen33/native14,SolHigh0. New21files505affected/137focused PASS,lint/typecheck/build/diff0. Metadata-beforeACL P2 preserved2FAIL repro and fixedAttempt1. Direct liveCreate-loop retention primitive earlierPASS; fullproductinterruption/Move/NodeIOdeath,max64/history,Guard/CommandStore/defaultintegration remainpending. LC2 IN PROGRESS/member writes UNWIRED,Remote PAUSED;no Git publication. See LC2_GROUP_READBACK_VALIDATION_2026-10-17.md.

2026-10-17 latest checkpoint: live native Create-loop owner-retention PRIMITIVE accepted; run lc2-group-retention-5e7a7dc5-a645-4f8e-b193-dacfa83af654,19.370s/actualexit0 at19.793s, originalowneractualSIGTERM,newownerBUSY whilehelperlive thenACQUIRED/released afterhelper0/null close;8empty stages/fullsnapshotsverified,all4childrenclosed/IO0/fixtureabsent,frozen33/native15/currentproduct30unchanged,finalSolHigh0. Direct sibling controlled transport only; product cancellation/stdin,Move/NodeIOdeath,maxcapacity/history,Store/defaultintegration remain pending. LC2 IN PROGRESS/member writes UNWIRED;Remote PAUSED;no Git publication. See LC2_GROUP_RETENTION_VALIDATION_2026-10-17.md.

2026-10-17 latest accepted checkpoint: UNWIRED grouped publication normal8chunk component PASS; run lc2-owned-group-fd0c4479-9764-46c6-af7f-fe49d6f78807,32KiB exact,21.293s component/21.758s actualexit0,owner+actionreleased/resources0/rootabsent, frozen30/30/native14/14, final SolHigh P1/P2/P3=0.118focused/20files476affected PASS,lint/typecheck/build/diff0. Existing single-file/default Stores unchanged, no member writes. Active-helper/NodeIO death,max64/history,CommandStore/defaultintegration and wholeLC2 pending; Remote PAUSED. No commit/push/PR. See LC2_GROUP_CONTROLLER_VALIDATION_2026-10-17.md.

2026-10-17 continuation: pure UNWIRED bounded chunk payload component accepted:57focused/20files448affected PASS, frozen29/29, lint/typecheck/build/diff0, independent SolHigh P1/P2/P3=0. Full owner-wrapped command and complete creation-snapshot bounds validated; overlong commands reject before future dispatch. Historical typecheck-v1 exit2 retained, typing-only Attempt1 corrected. Controller whole-group admission/actual I/O ownership and active-helper death remain pending; no native batch or wholeLC2 PASS. LC2 IN PROGRESS/member writes UNWIRED, Remote PAUSED, no commit/push/PR. See LC2_GROUP_PAYLOAD_VALIDATION_2026-10-17.md.

2026-10-16 final continuation checkpoint: 5-hour allowance100% used; stopped new work. Accepted component evidence remains as below. NEXT capacity design independent review has TWO OPEN P2 conditions: finite native-group admission/revocation semantics and worst-case complete command/snapshot bounds. No design Gate PASS or new performance claim. LC2 remains IN PROGRESS/member writes UNWIRED; Remote PAUSED; new changes uncommitted. Resume with docs/LC2_OWNED_CAPACITY_NEXT_2026-10-16.md; do not repeat accepted native components.

2026-10-16 latest accepted checkpoint: controlled manifest pre-open fault + owner death + fresh-reader fail-closed component PASS, run lc2-owned-guard-partial-ee6994b7-dc46-47a0-9477-d7204e94973c (26.753s component/27.825s actual exit0). Real helpers/returned handles closed separately from retained logical resource2; new reader observed exact missing-manifest ENOENT, refused incomplete evidence, released owner/exit0; unchanged partial tree, successful fixture removed. Frozen27/27/internal18/18, final independent SolHigh P1/P2/P3=0. Same product candidate as50focused/408affected/static0; full-project regression NOT RUN. Earlier normal publication, ownedGuard and committed owner-death components accepted; first committed b5fa93ec BLOCKED/EPERM -4048 fixture retained, known processes safely reaped. Active syscall/helper death, CommandStore/default migration, maximum physical capacity and wholeLC2 remain OPEN/BLOCKED; member writes UNWIRED, Remote PAUSED, LM1/LM2 NOT STARTED. Next capacity design only: LC2_OWNED_CAPACITY_NEXT_2026-10-16.md; no new native/module started at low allowance. No commit/push/PR after remote77881234 checkpoint. See LC2_GUARD_PARTIAL_PROCESS_2026-10-16.md. Prior checkpoint entries below are historical.

2026-10-16 latest accepted checkpoint: committed Guard fresh-process owner-death component PASS, run lc2-owned-guard-death-e9d0b2dd-609b-43a4-8053-70daa31e33b1, component33.609s/actual foreground exit0 at34.627s. Writer intentionally SIGTERM only after actual resource closure; new reader acquired owner, scanned/verified same data, released and exited0/null. Frozen26/26/internal18/18, final independent SolHigh P1/P2/P3=0; successful fixture removed. First b5fa93ec run remains historical BLOCKED/EPERM -4048 with fixture retained; identity-bound failure cleanup only, no rewritten PASS. Product candidate unchanged from accepted ownedGuard50focused/408affected/static0. New controlled pre-open partial-Guard test script is source-only, NOT RUN/pre-run review pending. This is not active-helper/NodeIO crash, CommandStore/default integration, maximum native capacity or wholeLC2 PASS. Member writes UNWIRED, Remote PAUSED. No new Git publication. See LC2_GUARD_PROCESS_DEATH_2026-10-16.md; previous checkpoints below retained.

2026-10-16 current checkpoint: UNWIRED GuardStore.openOwned normal component implemented; focused50/new19files408 affected PASS, lint/typecheck/build/diff0 (build5.39s), frozen25/25. Single real Windows run lc2-owned-guard-03da5332-f700-4743-b8ae-c542f0b3dd7b passed: synthetic4096-byte source+manifest, five released open/create/verify/same-owner reopen/scan actions, actual owner release/fixture removal/foreground exit0 at30.355s. Source/delta/pre-run SolHigh0; final independent SolHigh evidence review P1/P2/P3=0; normal component Gate accepted. Default GuardStore/CommandStore remain unchanged; fresh-process crash/maximum native capacity/full-project Gate OPEN or historical BLOCKED. Member writes UNWIRED, Remote PAUSED, LM1/LM2 NOT STARTED. New work not committed/uploaded; remote checkpoint77881234db22e5c17d7372ee00c4da2dc855aa11. See LC2_OWNED_GUARD_VALIDATION_2026-10-16.md. Older current-checkpoint statements below are historical snapshots.

2026-10-16 current checkpoint: UNWIRED owned private publication implemented; final108 focused/new19files392 affected PASS, lint/typecheck/build/diff0, frozen19/19. Single normal real Windows run lc2-owned-publication-2d8eb714-174c-4702-ad9d-247409401ade passed:4096 exact bytes, retained native Create/write/sync/no-replace Move/readback, envelope+owner release, fixture removed, external exit0/18.297s. Source/delta/pre-run SolHigh0; final independent Sol High evidence review P1/P2/P3=0. This is NOT GuardStore/crash/max-capacity or wholeLC2 PASS. Member writes UNWIRED, Remote PAUSED, LM1/LM2 NOT STARTED. New work uncommitted; prior GitHub upload verified77881234db22e5c17d7372ee00c4da2dc855aa11. See LC2_OWNED_PUBLICATION_VALIDATION_2026-10-16.md. Historical snapshots below remain unchanged.

2026-10-16 user-authorized GitHub checkpoint: sync the reviewed LC2 action envelope, dedicated ACL close/controller foundations and shared publication-payload extraction, tests, validation records and next-step plan. This is a development checkpoint, NOT LC2 completion: member mutations remain UNWIRED; complete owned publication/GuardStore integration, controller-native/crash/capacity and fresh whole-project Gate remain pending. Remote PAUSED. Current commit identity and upload result are recorded in Git and the accompanying task response; prior no-upload statements below are historical execution snapshots.

Historical checkpoint retained: 2026-10-16 latest safe checkpoint: LC2 UNWIRED envelope/ACL controller Fake Gate accepted (fresh16files343PASS/18.29s, frozen6/6, independent SolHigh0). Shared publication payload extraction accepted: raw16/16 legacy script bytes unchanged; new25 focused and6files109 affected PASS; existing isolated default native no-replace/store1PASS/158.33s/exit0; frozen12/12, lint/typecheck/build/diff0, final SolHigh P1/P2/P3=0. Existing543.14KiB build warning retained. Session close314PASS and one normal inert-writer native component remain narrower historical evidence. Complete owner-retained create/write/sync/no-replace/readback unit NOT IMPLEMENTED; next detailed plan LC2_OWNED_PUBLICATION_NEXT_2026-10-16.md. LC2 IN PROGRESS/member mutations UNWIRED; original default guard/crash/combined-capacity BLOCKED; real controller ACL/maximum combined NOT RUN. Full-project regression NOT RUN for latest candidate. Remote PAUSED/default closed; LM1/LM2 NOT STARTED. No real credentials/world/server/network/system change; no commit/push/PR. HEAD ecda55f547c0cdfc47e66ad25950c65550465b33;29 working-tree entries (10 modified/19 untracked), private runtime/.manager/test-results tracked0. Readonly post-run inventory empty. Primary allowance last observed remaining5%; reset credits unused. See LC2_PUBLICATION_PAYLOAD_VALIDATION_2026-10-16.md and LC2_ENVELOPE_ACL_VALIDATION_2026-10-16.md.

Historical checkpoint retained: 2026-10-16 LC2 UNWIRED envelope-bound ACL controller Fake Gate: frozen6/6, latest affected16files343PASS/18.29s/exit0, lint/typecheck/build/diff0; independent source/delta/final evidence SolHigh P1/P2/P3=0. Session close precursor314PASS/frozen4 accepted; one earlier normal inert-writer native component PASS retained, not controller-native. Complete create/write/sync/no-replace publication and store integration remain pending; pure script extraction candidate now under review, raw legacy script16/16 identical, focused25PASS. LC2 IN PROGRESS/member mutations UNWIRED; original native/crash/combined-capacity BLOCKED, remote PAUSED, LM1/LM2 NOT STARTED. No Git upload. See LC2_ENVELOPE_ACL_VALIDATION_2026-10-16.md.

Historical checkpoint retained: 2026-10-16 LC2 limited normal owner/envelope/inert-writer component PASS: exactly one native run c6a9cd7c-3862-4db4-ad43-a78c44e5055f, helper0/null, envelope and owner released, fixture absent, foreground exit0/8.231s. Frozen13/13 plus internal10/10 verified; checker v1 BLOCKED preserved and v2 corrected hash-scope mismatch without native rerun. Latest affected15files301PASS/exit0; lint/typecheck/build0, Vite543.14KiB warning retained. Independent SolHigh evidence0. No Create/Move, parent-death, default store/crash/max combined-capacity PASS; publication lifetime P2 OPEN. LC2 IN PROGRESS/member writes UNWIRED; remote PAUSED, LM1/LM2 NOT STARTED. New work uncommitted; no Git action. See LC2_ENVELOPE_WRITER_NATIVE_VALIDATION_2026-10-16.md.

Historical checkpoint retained: 2026-10-16 LC2 UNWIRED owner/context envelope: affected14files283PASS/exit0, lint/typecheck/build0, source/delta SolHigh0; frozen4/4. Real owner-interface binding/ALS/revocation/body+resource shared5s drain implemented, tests Fake only. release-uncertain explicitly not a held/global-exclusion claim; owner-wide quarantine/native writer/borrowedACL/store/default crash/maxcapacity Gates remain open. Member writes UNWIRED/LC2 IN PROGRESS; remote PAUSED; LM1/LM2 NOT STARTED. Prior authorized upload ecda55f succeeded; new slice uncommitted. See LC2_ACTION_ENVELOPE_VALIDATION_2026-10-16.md.

Historical checkpoint retained: 2026-10-16 latest LC2 checkpoint: UNWIRED action resource-accounting core and writer cleanup reentry fixed; affected13files250PASS/exit0, lint/typecheck/build0, independent source/delta P1/P2/P3=0. Whole-action owner/context envelope, borrowed-lease ACL, native writer/publication ownership P2, default guard/crash and maximum combined capacity remain OPEN/BLOCKED. Independent root-entry PASS does not rewrite earlier combined command50s FAIL. Member writes UNWIRED/LC2 IN PROGRESS; remote PAUSED; LM1/LM2 NOT STARTED. Prior GitHub checkpoint7613cf1 uploaded; newer work uncommitted. See LC2_ACTION_RESOURCES_VALIDATION_2026-10-16.md.

Historical checkpoint retained: 2026-10-16 latest LC2 checkpoint: native writer UNWIRED foundation30 Fake PASS; affected12files237PASS, lint/typecheck/build/diff0; independent SolHigh source/delta P1/P2/P3=0 after cleanup-start P2 Attempt1 fix. Independent physical root-entry boundary1selectedPASS/exit0(3f7b9182), superseding earlier NOT RUN only for that case; old combined command50s FAIL retained. Publication-helper lifetime P2 OPEN; native writer/whole-action drain/default guard-crash/max combined resources still pending or BLOCKED. Member writes UNWIRED/LC2 IN PROGRESS; remote PAUSED; LM1/LM2 NOT STARTED. Prior GitHub checkpoint7613cf1 uploaded; newer work uncommitted. See LC2_NATIVE_WRITER_FOUNDATION_2026-10-16.md and LC2_CAPACITY_INVESTIGATION_2026-10-16.md.

Historical checkpoint retained: 2026-10-16 LC2 capacity:2 budget-only PASS; physical guard1000/64chunk/256KiB boundary PASS. Physical combined command workflow hit50s observation deadline(exit1/frozen7), rootlimit NOT RUN after stop. Failed4999pair root retained. Single readonly cold-open PASS25.643s/19999queries/29997targets/publication0/frozen3; old timeout exact stepUNKNOWN, no product fix or timeout increase. Maximum combined resources NOT RUN; default native guard/crash still BLOCKED, member writes UNWIRED/LC2 IN PROGRESS; remote PAUSED. See LC2_CAPACITY_INVESTIGATION_2026-10-16.md.

2026-10-16 LC2 retention exclusion primitive PASS: native1PASS/24.38s/exit0 (ad447e9a-dc31-43a5-ab1d-ad60dc3696ae), frozen8/8 independently matched; source/evidence SolHigh P1/P2/P3=0. Surviving sibling holds exclusion after actual owner death until actual helper0/null close; accepted-before-inspection only, not blocked GetAcl/product transport. Affected11files213PASS/lint/typecheck0. Two new fixture FAIL runs retained and corrections verified. Limited retention P2 closed; maximum history and default native guard/crash remain pending/BLOCKED; member writes UNWIRED/LC2 IN PROGRESS; remote PAUSED. Prior authorized GitHub checkpoint7613cf1 uploaded; this newer slice not committed. See LC2_NATIVE_RETENTION_VALIDATION_2026-10-16.md.

2026-10-15 LC2 inert broker feasibility: pure10PASS/lint/syntax0, one native INERT_BRIDGE_LAUNCH_ONLY PASS2603ms/exit0; actual broker+target close, target exit37/silent, frozen2/2, readonly inventory empty. Source-review P2/P3 fixed before run, delta0; final independent evidence review P1/P2/P3=0. Not active-orphan/realACL/maximum-history proof. Default native Gate BLOCKED/member writes UNWIRED/LC2 IN PROGRESS; remote PAUSED; no Git or real-server action. See LC2_NATIVE_SESSION_INVESTIGATION_2026-10-15.md.

2026-10-15 LC2 owner-retention candidate: UNWIRED exact-epoch private owner capability and real handle-duplication validation implemented without original Acquire/Release or ACL-standard changes. Affected9files192PASS (lc2-retention-affected-2739a570-6951-4365-99db-17e33a1beb3c); standalone lint/typecheck/build/diff exit0. Native normal1PASS/30.57s, default active-parent1PASS/25.23s, idle original-owner handoff1PASS/32.46s; latestfrozen7/7 independently matched; source/evidence SolHigh no newP1/P2, documentationP3 corrected. Two historical active-fixture failures retained, exact old exit/query orderingUNKNOWN. Detached experimental WinPS pipe/command prerequisite BLOCKED; surviving active-orphan P2 OPEN, maximum physical history capacity NOT RUN; original default native guard/crash Gate BLOCKED, entireLC2 IN PROGRESS, member writes UNWIRED. No new full-regression or featurePASS claim;1806 historical only. Remote PAUSED; LM1/LM2 NOT STARTED; no realserver/world/network/system/Git action. See LC2_NATIVE_SESSION_INVESTIGATION_2026-10-15.md.

2026-10-15 LC2 healthy-rotation candidate: dedicated UNWIRED scope implements32-query/20s healthy rotation, quiescence, shared close, one5000ms logical-query deadline and bounded combined budget. Fresh92 focused PASS/lint/typecheck/build/diff exit0 (lc2-rotation-final-cec0a7ef-0510-4017-8946-81951807fee4). Native healthy rotation1selected PASS/4unselected,33.94s,35actual queries/68targets, actual all-child close before owner release, frozen4/4 matched (lc2-native-healthy-rotation-b125dad5-bc1c-41b2-8f83-0d871615ba12). Independent post-run review0. Active-query parent death/new-owner containment remains OPEN P2; maximum physical history capacity NOT RUN; default native store/crash Gate BLOCKED, member mutations UNWIRED, wholeLC2 IN PROGRESS. No new full-regression claim;1806 remains historical. Remote PAUSED, LM1/LM2 NOT STARTED; no Minecraft/network/system/Git publication.

2026-10-15 LC2 native-session investigation: confirmed cumulative native invocation cost exceeds original50s guard budget; default native guard Gate remains BLOCKED. Test-only parser/progress fixes verified40focused (including6 real Windows inert transport cases), lint/typecheck PASS; retained synthetic realACL query PASS/exit0/actualclose, fresh normal+parent prototype2PASS/exit0. Original historical failures unchanged. Test-only actual guard scoped benchmark1PASS/38.23s,all23queries/63targets retained; dedicated UNWIRED scope64focused+native smoke1PASS/20.20s, lint/typecheck/build/diff PASS, independent source/evidence0 current findings; longscan/active-parent-death2designP2 pending at that checkpoint, see later rotation record above; no production session integration/member write/API wiring. Underlying-fix count limit removed by user; safety gates unchanged. Remote PAUSED, LM1/LM2 NOT STARTED, no Minecraft/network/system/Git action. See LC2_NATIVE_SESSION_INVESTIGATION_2026-10-15.md.

2026-10-14 LC2 native diagnostic BLOCKED: one bounded roundtrip exit1; owner acquisition4160ms/stores9ms then guard-create at4170ms;50s deadline without terminal. Errors NATIVE_OBSERVATION_DEADLINE+CLEANUP_BLOCKED preserved separately. Specific helper/performance root UNKNOWN, underlying fixes0/2. Recorded child33144 subsequently absent, only pre-run PS+query/no compilers observed; both test roots retained. Historical Native BLOCKED unchanged. See LC2_NATIVE_DIAGNOSTIC_2026-10-14.md. Production writes closed/LC2 IN PROGRESS, Remote PAUSED, no Git publication.

2026-10-14 LC2 native validation SAFETY BLOCKED: first guard roundtrip reached shared50s observation limit without drained ACK, CLEANUP_BLOCKED, exit1; two dependent death-checkpoint cases stopped/not launched (PRIOR_NATIVE_FAILURE_STOP). Native fixture retained; child/helper ownership/exit UNKNOWN, CIM HResult=-2146233088. Underlying root UNKNOWN/fixes0/2; no retry/full check or real runtime. Prior Synthetic1806PASS preserved but does not establish native Gate. WholeLC2 IN PROGRESS, remote PAUSED, LM1/LM2 NOT STARTED. See LC2_NATIVE_VALIDATION_2026-10-14.md. No Git publication.

2026-10-14 LC2 UNWIRED SYNTHETIC INTEGRATION PASS: exact-byte pinned guard/common OperationService/no-TTL replay/proof-based recovery/Fake causal archived evidence and shared owner activity completed. Focused94/shared affected71 PASS; native owner component3 PASS (not native new-store E2E). New frozen379/379 full exit0 Contracts17/API1619/Web170=1806 PASS; lint/typecheck/build/diff PASS; independent Sol High source/delta/final evidence P1/P2/P3=0,379/379 independently matched. Evidence prefix lc2-synthetic-final-a15278ef-338b-4dbf-9d80-4d4363c17b9b. WholeLC2 IN PROGRESS: native new-store E2E/fresh-process crash/realRCON/API/UI member mutation remain NOT RUN or unwired. Remote PAUSED; LM1/LM2 NOT STARTED. See LC2_SYNTHETIC_INTEGRATION_2026-10-14.md. No real server/world/network/system or Git publication.

2026-10-14 LC2 Synthetic integration candidate: exact-byte guard/common OperationService/no-TTL/recovery/Fake causal evidence and owner activity implemented UNWIRED. Focused94 PASS; shared affected71 PASS; earlier native owner component3 PASS. Sol High owner P2 fixedAttempt1 and delta0; final frozen check/evidence review pending. No real RCON/API/UI mutation wiring; native store E2E/fresh-process crash/real Minecraft NOT RUN. WholeLC2 IN PROGRESS, remote PAUSED. See LC2_SYNTHETIC_INTEGRATION_2026-10-14.md. No Git publication.

2026-10-14 LC2 command-storage candidate: unwired private namespace/anchors/checkpoint witnesses and hashchain, no-TTL replay, exact descriptor+ACL checks and prepublication capacity implemented. Focused70 PASS, lint/typecheck exit0, independent Sol High delta P1/P2/P3=0 after three P2 Attempt1 fixes. Frozen375/375 full exit0 Contracts17/API1595/Web170=1782 PASS, lint/typecheck/build/diff PASS (lc2-command-storage-5c56f069-7eb8-4ba5-b0ca-b90795f4dcd5); final independent Sol High evidence P1/P2/P3=0,375/375 independently matched; UNWIRED Fake storage foundation Gate PASS only. No terminal/dispatch/recovery-clear authorization from stored state. Native store E2E/crash/guard/commonOperation/RCON integration remain NOT RUN or unimplemented. LC2 whole IN PROGRESS, Remote PAUSED, LM1/LM2 NOT STARTED. See LC2_COMMAND_STORAGE_VALIDATION_2026-10-14.md. No real server/world/network/system or Git publication.

2026-10-14 LC2 member-policy candidate: strict server/runtime/file-bound revision, add/remove request and exact set-consistency policy implemented UNWIRED; no command dispatch or production mutation route. Focused43 PASS, independent Sol High source/design P1/P2/P3=0, frozen372/372 full regression exit0 Contracts17/API1568/Web170=1755 PASS, lint/typecheck/build/diff PASS (lc2-member-policy-c762f126-2a08-4b59-9243-feb1da883ccc); final independent Sol High evidence review P1/P2/P3=0,372/372 independently verified; unwired policy Gate ENGINEERING PASS only. Controlled-member receipt/RCON integration not implemented; LC2 whole IN PROGRESS, actual grammar/real acceptance NOT RUN. Remote PAUSED; LM1/LM2 NOT STARTED. See LC2_MEMBER_IMPLEMENTATION_PLAN_2026-10-14.md. No Git publication or real server/network/system actions.

# 实施进度

2026-10-14 LC2 readonly validation: fresh frozen370/370 full1728 PASS (Contracts17/API1541/Web170), lint/typecheck/build/diff PASS; authenticated browser360/768/1440 PASS with zero member mutations and cleanupack/exit0. Per-server stored whitelist API/page and safe member-operation design completed; source/delta/final evidence independentSolHigh P1/P2/P3=0; LC2 readonly Gate ENGINEERING PASS. LC2 overall IN PROGRESS: add/remove not implemented, real Minecraft NOT RUN. Only registered Vanilla26.3/ASCII3-16/UUIDv1-5 stored lists supported; other versions/Paper/Fabric unavailable. Remote PAUSED, LM1/LM2 NOT STARTED, no real server/world/network/system/Git actions. See LC2_WHITELIST_PLAN_2026-10-14.md.

2026-10-14 LC2 readonly candidate: per-server stored whitelist JSON/API/page implemented with registered root and bounded exact descriptor checks, fixed unavailable, saved-config/runtime distinction, no RCON/member writes. API affected72/Web21 and contracts1 PASS; independent source/delta P1/P2/P3=0, browser360/768/1440 PASS with zero member mutations and cleanupack. Fresh frozen regression running; LC2 overall IN PROGRESS, member implementation plan pending, LM1/LM2 NOT STARTED, Remote PAUSED. See LC2_WHITELIST_PLAN_2026-10-14.md. No real server/world/network/system/Git actions.

2026-10-14 LC1 local configuration checkpoint: grouped Properties UI/baseline-draft comparison, exact MOTD display, safe readonly white-list/enforce-whitelist observation implemented. Existing Vanilla26.3 six-field writes and sensitive confirmation/transaction gates retained; distance and whitelist writes remain unavailable, Paper/Fabric config service not expanded. Fresh frozen361/361 full1707 PASS (Contracts16/API1525/Web166), lint/typecheck/build/diff PASS; three-width synthetic authenticated browser PASS with explicit fixture cleanupack/exit0 and portsfree. Source/delta/final evidence independent SolHigh P1/P2/P3=0; LC1 supported subset ENGINEERING PASS, real Minecraft NOT RUN. Phase7 remote PAUSED, historical failures/unfinished candidates retained; LC2/LM1/LM2 NOT STARTED, no real Minecraft/network/Git action. See LOCAL_CONFIGURATION_MONITORING_PLAN_2026-10-14.md.

2026-10-14 direction change: Phase7 remote access (Tailscale/Cloudflare/Native client/Serve/deployment) PAUSED by user, not PASS. Existing authentication, code, uncommitted candidates and historical evidence retained. Remote defaults remain closed. Active work LC1 local Properties reuse and UI; LC2 whitelist, LM1/LM2 monitoring not started in this slice. No real server/world/network/system changes authorized.

2026-10-14 STOP checkpoint: manual Backup/Export source and94+4 focused tests accepted, static Sol High P1/P2/P3=0. Fresh frozen357/357 full check exit1: Contracts13 PASS/API1498 PASS+1 FAIL/Web163 PASS; lint/typecheck PASS, build NOT RUN in failed check. New Fabric physical identity assertion (fabric-launch-binding.test.ts:20:84) BLOCKED, root UNKNOWN, repair0/2. Raw evidence prefix p72b-backup-admission-f18e1b29-6e23-4616-aa53-be643c1688f5. Five-hour remaining4%, no new repair/rerun started. Lifecycle historical frozen1665 PASS preserved. Whole P7.2b BLOCKED/production UNWIRED; next readonly Fabric identity forensics. See P72B_BACKUP_ADMISSION_VALIDATION_2026-10-14.md. No commit/push/PR or real server/network action.

2026-10-14 current checkpoint: Lifecycle final admission accepted, frozen354/354 full1665 PASS, original auth browser360/768/1440 PASS and independent Sol High P1/P2/P3=0. Manual Backup/Export admission now implemented;94 affected +4 HTTP tests PASS, lint/typecheck PASS; source P2 fixes accepted, fresh frozen357 full regression RUNNING (p72b-backup-admission-f18e1b29-6e23-4616-aa53-be643c1688f5). Not final PASS for new candidate. Other business admission/owner drain/native transport remain pending, whole P7.2b BLOCKED/production UNWIRED. No Git publication or real network/Minecraft actions. See P72B_LIFECYCLE_ADMISSION_VALIDATION_2026-10-14.md and P72B_BACKUP_ADMISSION_VALIDATION_2026-10-14.md.

2026-10-14 isolated regression closure: fresh frozen352/352 npm run check exit0, Contracts13/API1479/Web163 =1655 PASS; lint/typecheck/build/diff PASS. Native final ACL test batching and Inventory-only exact bigint descriptor hardening verified; old shared persisted identities/formats unchanged. Historical native timeout and revision-equality FAIL evidence retained with exact causes UNKNOWN, not rewritten. Independent source reviews0 findings; final evidence delta pending. Whole P7.2b BLOCKED/production UNWIRED (native build/session race/shared business admission/drain). See [regression closure](./P72B_REGRESSION_CLOSURE_2026-10-14.md). No current Git publication or real provider/Minecraft operation.


2026-10-13 remote authentication checkpoint: isolated HTTP/WS integration implemented, production UNWIRED. Frozen v1 full check exit1: Contracts13 PASS, API1459 PASS/3 FAIL, Web163 PASS; build NOT RUN within failed check. Enumerable profiles defect fixed Attempt1; current v2 affected165 PASS, standalone lint/typecheck/build and diff PASS, original auth browser360/768/1440 PASS with owned cleanup. Two native credential publication180000ms timeouts remain UNKNOWN, repairs0/2; no rerun or timeout relaxation. Static Sol High review P1/P2/P3=0; no final full-regression signoff. P7.2b BLOCKED. See [remote auth](./P72B_REMOTE_AUTH_2026-10-13.md). Historical evidence retained; no provider/network/Minecraft/Git mutation.


2026-10-13 remote authentication integration candidate: shared account/session/audit/WS controller, server-bound remote profile, Secure host-only cookie and local isolation; remote-only close and irreversible Manager-owner shutdown. Affected152 PASS; cleanup delta13 PASS; frozen full regression pending. See [remote auth](./P72B_REMOTE_AUTH_2026-10-13.md). Production main remains unwired; no real provider/listener/credential operation. Whole P7.2b BLOCKED (native build/session race/business ingress integration). Historical failures preserved, no Git publication.


2026-10-13 ingress request-shape foundation implemented, UNWIRED: fixed immutable MagicDNS authority/HTTPS origin, default-closed admission, duplicate/forwarding/Funnel-marked request checks; no header-derived principal. Affected auth tests139 PASS/exit0; lint/typecheck/build0, chunk warning retained. See [ingress boundary](./P72B_INGRESS_BOUNDARY_2026-10-13.md). This is not remote auth closure; local app/auth/WS untouched, no listener/provider activated. Full P7.2b still BLOCKED by native build, session race and remote HTTP/WS integration. No Git publication or real network/Minecraft action.


2026-10-13 native build preflight: MinGW GCC8.1 and npm-bundled node-gyp found, but supported Visual C++/SDK/Python and Node22.23.1 headers/import library not confirmed in checked locations. No configure/build/download/install attempted; native client NOT BUILT, compatibility UNKNOWN, prerequisite blocker NATIVE-BUILD-001 (no explicit error code, repairs0/2). See [build preflight](./P72B_NATIVE_BUILD_PREFLIGHT_2026-10-13.md). Production remains BLOCKED; independent ingress design can proceed unwired.

Independent Sol High Windows client design delta review PASS, document P1/P2/P3=0. Build/production transport and final gates remain pending; design-only signoff.

2026-10-13 Windows client design checkpoint: proposed in-process native Identification transport, per-connection peer/process identity, bounded cancellation and no fallback to generic Node/CLI. Existing Fake atomic contract and journal unchanged; publication/crash race and ingress still block production. Native build feasibility UNKNOWN (tools not in current command search), no build/test/native operation. See [Windows client design](./P72B_WINDOWS_CLIENT_DESIGN_2026-10-13.md). Real provider and Git mutations remain off.

2026-10-13 isolated pipe identity primitive PASS/native0: Node default Impersonation vs explicit .NET Identification, owned mock-server PID matched. Both helpers stderr0/exit0/signalnull, sockets0. Progress-only probe repair Attempt1 verified; all prior BLOCKED reports retained. See [pipe identity investigation](./P72B_WINDOWS_PIPE_IDENTITY_2026-10-13.md). Real daemon identity/session cleanup/ingress still unverified; complete P7.2b BLOCKED, production repair0/2, no real provider/Git mutation.

2026-10-13 role-specific isolated observation: BLOCKED/OWNED_HELPER_DIAGNOSTIC/native1; both PowerShell helpers emitted393 bytes with CLIXML prefix and detected progress labels only. Full payload semantics UNKNOWN; identity assertions unverified. Both helpers exit0/signalnull, sockets0. Diagnostics only, fixes0/2; no further run. See [pipe identity investigation](./P72B_WINDOWS_PIPE_IDENTITY_2026-10-13.md). Production remains BLOCKED.

2026-10-13 pipe probe address defect resolved at Attempt1: escaped interpolation had selected a literal placeholder. New isolated run BLOCKED on independent OWNED_HELPER_DIAGNOSTIC/native1; Node connect error NOT_OBSERVED, both owned helpers exited0/signalnull and sockets0. Diagnostic source UNKNOWN, new fix count0/2. See [pipe identity investigation](./P72B_WINDOWS_PIPE_IDENTITY_2026-10-13.md). Production still BLOCKED; no real provider or Git mutation.

2026-10-13 isolated pipe identity probe BLOCKED: one execution returned MOCK_NODE_CONNECT_FAILED/native1 before identity measurements; owned helper closed, remaining sockets0. Original OS error was not retained, root cause UNKNOWN, repair0/2. See [pipe identity investigation](./P72B_WINDOWS_PIPE_IDENTITY_2026-10-13.md). No rerun or real provider action; production remains BLOCKED.

### 2026-10-13 P7.2b session boundary — isolated investigation complete, production still BLOCKED

Independent Sol High post-run source/evidence review PASS within investigation scope, actionable P1/P2/P3=0; script fingerprint matches. Main-thread syntax/lint/diff native0, report Git ignored. Production blockers retained; no product source or real provider changed. No new full regression/build/typecheck required or claimed for standalone probe/document slice.

[Boundary investigation](./P72B_SESSION_BOUNDARY_INVESTIGATION_2026-10-13.md): Node22.23.1/libuv1.51.0 source differs from Tailscale1.98.8 identification-SQOS pipe setup; native equivalence/daemon identity remain UNKNOWN. Independent Sol High pre-run safety review remaining actionable P1/P2/P3=0 after static probe cleanup/bound corrections. One abstract-schedule + random mock named-pipe owned-child probe native0: race witness retained entry; child/peer/listener closed, remaining sockets0, deliberate child SIGTERM. Fresh ignored report `p72b-session-investigation-5c104489-2ff5-40aa-9dec-7feb10a62c13.json`; no real daemon/provider calls. This confirms only mock transport cleanup/model counterexample, not real Tailscale cleanup or remote acceptance. Product code unchanged; no full regression rerun claimed. TS-PROD-SESSION-RACE-001 stays HIGH/BLOCKED, underlying repair0/2; no Git publication, network/credentials/Minecraft actions. Independent investigation evidence review PASS; production blockers unchanged.

### 2026-10-13 P7.2b session lifetime selected — investigation design reviewed

Independent Sol High final document delta review PASS, remaining actionable document P1/P2/P3=0; FG-AUTH-ORDER-001 and FG-FAIL-CLOSE-001 corrected and verified at Attempt1. TS-PROD-SESSION-RACE-001 remains HIGH production blocker: pinned watch cleanup and queued publication can interleave. Static possibility, not host reproduction; no explicit error code. Windows transport/crash cleanup/stale target reuse and authenticated ingress remain unproven. Review permits further transport/session investigation only; no production contract substitution or wiring. UTF-8/document checks and diff PASS, no tests run for this document-only slice.

User selected close with Manager and explicit manual re-enable after restart. [Session design](./P72B_FOREGROUND_SESSION_DESIGN_2026-10-13.md) records pinned v1.98.8 watch SessionID/conditional publication/daemon cleanup evidence, separate session-capability contract, admission-first shutdown, conservative restart recovery and Windows named-pipe/parent-crash proof prerequisites. Lifecycle choice is confirmed and investigation design reviewed; native backend and authenticated ingress remain unimplemented. Do not replace the strong Fake bridge or claim complete P7.2b PASS. Baseline upload completed at `d4c0ab3623a64269a224bfe08368d633520d06bd`; this new design checkpoint is uncommitted. No source/test edits, tests, installed CLI/daemon call, real Serve, network/Minecraft operation or Git publication this checkpoint. Repair count0/2; whole P7.2b BLOCKED, real remote NOT RUN/NOT AUTHORIZED. Earlier lifecycle-pending entries below remain historical.

### 2026-10-13 P7.2b production feasibility — architecture decision pending

Pinned Tailscale1.98.8 primary-source investigation confirms content-ETag/If-Match OCC exists; stock inspected endpoint does not supply current Fake bridge's monotonic external-write identity, atomic config/Manager receipt or final Manager auth callback. Do not claim no CAS or all Tailscale designs impossible. Independent Sol High design/delta review remaining actionable P1/P2/P3=0; one scope-wording P2 corrected at Attempt1. [Production feasibility/options](./P72B_PRODUCTION_FEASIBILITY_2026-10-13.md) records exact sources, original-vs-internal contract distinction, foreground-session/native-capability/external-mode alternatives and ingress design. Lifetime semantics question pending (close with Manager vs retained background route); no replacement selected, no product code change. Main-thread code hashes349/349 unchanged, docdiff0; no tests/native/provider calls this slice. C Mock PASS remains; complete P7.2b BLOCKED, real remote NOT RUN. Root implementation repair0/2; no commit/push/PR or system/network/Minecraft operation.

### 2026-10-13 P7.2b-C — MOCK INTEGRATION PASS; complete production implementation BLOCKED

Independent Sol High closed P2 missing web intent header and P3 stale recovery UI/document wording at Attempt1. Real web client-to-authenticated-API integration added; auth/CSRF checks unchanged. New frozen full check Contracts13/API1403/Web163=1579 PASS/native0, lint/typecheck/build/diff PASS; Tailscale read-only/Fake browser6 and auth browser3 PASS at360/768/1440, owned children closed/ports released. Frozen349/349 unchanged; final independent source/evidence signoff remaining actionable P1/P2/P3=0 in implemented Mock scope. Preserve pre-fix full1574 and all historical failures. See [C report and issue ledger](./P72B_C_FINAL_2026-10-13.md). Complete P7.2b ENGINEERING BLOCKED/INCOMPLETE: production atomic mutation backend and authenticated remote ingress are absent, not merely awaiting real acceptance authorization. Production unavailable/default off, URLs null; REAL REMOTE ACCEPTANCE NOT RUN/NOT AUTHORIZED. Carried WMI0x80041003 limitation retained. No Git publication, real credentials/Minecraft/network operation or P7.2c/Phase7 Final Gate. Earlier entries below are historical and do not supersede this scope.

### 2026-10-13 P7.2b-B — MOCK ENGINEERING PASS

Controlled Tailscale adapter/Fake atomic bridge, owning receipts, final-CAS auth, shared preview/mutation exclusion and Settings confirmation/recovery implemented. Affected API145, all Web159, Contracts13; three-width read-only/Fake browser6PASS/native0, owned children closed/port released. Final lint/typecheck/build/diff native0, frozen hashes18/18; independent Sol High final P1/P2/P3=0. Three review findings fixed and verified at Attempt1; complete ledger in [B report](./P72B_B_CONTROL_2026-10-13.md). WMI command-line process query denied HRESULT0x80041003, retained limitation; no unknown process cleanup/system repair. Production no atomic bridge/remote ingress, enable/disable remain unavailable. Actual CLI CAS, native daemon durability and remote acceptance NOT RUN. Fake serialization proves model reconstruction only. Whole P7.2b IN PROGRESS; C fresh full regression/final security signoff pending. No commit/push/PR, Minecraft/network/credential operation; previous dirty changes and historical evidence retained.

### 2026-10-13 P7.2b-A read-only Tailscale — ENGINEERING PASS

Read-only CLI adapter, strict state projection, authenticated cached GET/explicit preflight and Settings presentation implemented. Final required validation: affected API90, all Web156, Contracts12, browser360/768/1440 3PASS; lint/typecheck/build/diff native0. Independent Sol High final source/evidence review P1/P2/P3=0; 18/18 frozen fingerprints match; signoff recorded in [A report](./P72B_A_READONLY_2026-10-13.md). Default off, target unconfigured, no Enable/Disable or verified URL. Actual host lacks Tailscale; native installed CLI and real remote acceptance NOT RUN. P7.2b-B/C pending; no new full-project regression claimed. Historical failed browser fixture run retained unchanged and resolved at Attempt1. No Minecraft/network/credential operation or commit/push/PR. Earlier checkpoints below remain historical.

### 2026-10-12 P7.2a complete foundation loop — ENGINEERING PASS

Durable append-only Manager Access operations/restart idempotency, explicit evidence-only recovery and shared authenticated API/startup integration complete. Production adapters absent: remote mutations refuse before writes; actual remote capabilities remain disabled/unknown. Focused55 + strict DTO delta6 PASS; new full check Contracts10/API1325/Web153=1488 PASS/native0, lint/typecheck/build/diff PASS. Frozen v6 hashes25/25 unchanged. Native crash run `p72a-crash-ce4918b3-0b4f-4d9d-b5ec-5dde958d69e4`: four checkpoints, twelve closed owned processes; fresh-process replay/recovery applyCalls=0. Original auth browser360/768/1440 3PASS/native0, owned children closed/port released. Independent whole-loop Sol High final signoff P1/P2/P3=0. Retain Vite531.32kB warning and Windows power-loss/same-user evidence deletion limits. Earlier partial checkpoints and historical failures below remain unchanged. Real remote NOT RUN; no Minecraft/network/real credential operation or commit/push/PR. Stop here; next separately authorized stage P7.2b-A read-only Tailscale detection/state. See [complete loop / ledger](./P72A_FOUNDATION_LOOP_2026-10-12.md).

### 2026-10-12 P7.2a-6 immutable expectation receipts

Disabled bootstrap now publishes immutable private receipt before config, binding Manager/directory identity, revision and checksum; read-only reopen rejects missing/mismatched config/receipt and retained stages. No silent legacy migration. Initial injected store/codec9 PASS; current Windows production native1 PASS/native0,139.63s (138.96s body), including owner reacquisition and no-replace collision. Independent Sol High scope review P1/P2/P3=0. Final focused15 PASS, lint/typecheck/build/diff native0; Vite531.24kB warning retained. Full operation/recovery and startup/API integration remain pending; same-user deletion of all evidence and power-loss limits explicitly retained. P7.2a IN PROGRESS, remote off, no Git publication. See [expectation receipts](./P72A_EXPECTATION_RECEIPTS_2026-10-12.md).

### 2026-10-12 P7.2a-5 Windows native bootstrap acceptance

Production Windows ACL/store/ManagerLifetimeLock/native no-replace publication verified in one isolated native test:1 PASS/native0,62.77s. Graceful owner release/reacquisition preserved root-bound record; collision rejected without overwriting target or stage. Own fixture removed after known owner release; no remote/Minecraft/credential operation. Independent Sol High test review P1/P2/P3=0. Lint/typecheck/diff native0. No product changes or full regression this slice; prior build remains applicable. Process-crash recovery, durable expected-record ledger and operations remain pending. P7.2a IN PROGRESS, no Git publication. See [native acceptance](./P72A_NATIVE_PUBLICATION_2026-10-12.md).

### 2026-10-12 P7.2a-4 disabled private bootstrap publication

Explicit disabled-only AccessPrivateStore added with existing Manager owner exclusion, private primitives, directory/file/ACL/content checks and native no-replace publication. No startup/API integration. Any provider stage retains evidence and blocks bootstrap; no automatic recovery or overwrite. Injected isolated store/codec/inventory/auth tests13 PASS, lint/typecheck/build/diff native0; initial unused-variable lint failure fixed without semantic change. Independent Sol High first review found two P2 (known-missing reinitialization and absent-read ACL); both fixed at Attempt1 with regressions and delta review P1/P2/P3=0. Native Windows adapter acceptance, expected-record ledger, durable operations and recovery remain pending; this is not a full durable Access PASS. P7.2a IN PROGRESS; remote disabled; no Minecraft or Git publication. See [private store boundary](./P72A_PRIVATE_STORE_2026-10-12.md).

### 2026-10-12 P7.2a-3 Access record contract / pure codec

Added strict opt-in Manager-access operation/resource envelopes without modifying the legacy server operation schema or store. Added disabled-only private bootstrap record and bounded canonical codec; provider/root mismatch, unknown fields/versions, enabled state and ambiguous bytes fail closed. No filesystem publication, startup storage integration, migration, operation execution or recovery is implemented in this slice. Contracts9/API focused7 PASS, lint/typecheck/build/diff native0; existing Vite531.24kB chunk warning retained. Independent Sol High record/codec review PASS, P1/P2/P3=0. P7.2a overall remains IN PROGRESS. Next: reviewed private publication adapter and lock/identity/fault tests. Host process inventory denied HRESULT0x80041003; no host cleanup performed. No Minecraft/remote/Git publication. See [record contract](./P72A_RECORD_CONTRACT_2026-10-12.md).

### 2026-10-12 P7.2a-2 shared recent-reauth admission / durable design

Added synchronous HttpAuthentication.assertRecentMutation seam using shared session/CSRF/recent-reauth/audit gates; callers must recheck after awaited preflight immediately before service admission. New synthetic no-sideeffect tests cover expiry during preflight, audit failure and revocation. Current85PASS/native0, lint/typecheck/build/diff PASS; independent Sol High scope review P1/P2/P3=0. First fixture-only failure TypeError sessions.reauthenticate corrected using formal markReauthenticated (Attempt1), preserved in design issue history. Proposed Manager-wide resource discriminator/private-publication/restart design reviewed as direction only; durable storage, operation migration and recovery are NOT implemented. P7.2a overall IN PROGRESS; next implement/review durable record publication and resource contract. No remote actions or commit/push/PR. See [design and validation](./P72A_DURABLE_ACCESS_DESIGN_2026-10-12.md).

### 2026-10-12 P7.2a-1 read-only Access inventory

GET /api/v1/access/methods now shares existing auth/session/audit and local ingress guards. Strict contracts distinguish actual local auth from unimplemented remote capabilities: desired=false, observed=unknown, URLs/remoteVerifiedAt=null; no CLI or write actions. Affected auth/WS/access tests84PASS, lint/typecheck/build/diff PASS; independent Sol High P1/P2/P3=0. Scoped readonly slice only; full durable Access Coordinator and Tailscale prerequisites remain pending. Prior1429 regression is historical, not reclassified as current new-file full regression. See [access inventory](./P72A_ACCESS_INVENTORY_2026-10-12.md). No Git publication or real-network operation.

### 2026-10-12 P7.2 ENGINEERING FINAL PASS

Independent GPT-6.1 Sol High final signoff P1/P2/P3=0: current source/test frozen hashes 11/11 match; bounded full regression contracts7/API1269/Web153=1429 PASS, lint/typecheck/build/diff PASS. Current browser spec reverified360/768/1440,3PASS,native exit0. Preserve original full-check PowerShell wrapper exit1 (npm native exit uncaptured), historical UNKNOWN performance causes, and manual identity-verified test Vite teardown limitation; owned processes/port3001 confirmed clear. No product/test changes in final review, real credentials/Minecraft/remote changes or Git publication. Authentication slice only; Phase7 remains IN PROGRESS. Next unified Access Coordinator prerequisite inventory before staged Tailscale. See [final signoff](./P72_FINAL_GATE_2026-10-12.md). Historical entries below remain unchanged.

### 2026-10-12 P7.2 bounded regression — all tests PASS, final signoff pending

API test-file concurrency is now bounded to two workers; assertions, original timeouts and product security/transaction behavior are unchanged. New complete run: contracts 7, API 1269, Web 153, all 1429 PASS; lint/typecheck and production build completed. PowerShell redirected wrapper exit was 1 with stderr NativeCommandError records, so npm native exit 0 is not claimed. Separate explicit build exit 0; diff check PASS. Independent Sol High configuration review P1/P2/P3=0. All previous nine failures pass under this configuration; exact historical performance cause remains UNKNOWN. Historical BLOCKED evidence below is retained. No commit/push/PR or remote/Minecraft operation. Final signoff remains pending; see [bounded regression](./P72_BOUNDED_REGRESSION_2026-10-12.md).

### 2026-10-12 P7.2 new frozen Final Gate — BLOCKED

One new npm check exited 1 after 424.26s: contracts 7 PASS, API 1260 PASS/9 FAIL, Web 153 PASS; lint/typecheck PASS, production build NOT RUN. Candidate fingerprints 11/11 unchanged; independent Sol High combined source review P1/P2/P3=0 does not override failing regression. ACL helper-timeout reproduced (audit directory-acl plus two credential targets); addon install three terminal-wait assertions, lifecycle two 5000ms timeouts, archive one 5000ms timeout remain blockers. No ENOTEMPTY/CLEANUP_BLOCKED this run; historical records preserved. No retry/fix, system/network/Minecraft action or Git upload. Details: [frozen regression](./P72_FINAL_REGRESSION_2026-10-12.md).


### 2026-10-11 P7.2 lifecycle fixture cleanup gate

Test-only gate for the restored-tombstone/restart case prevents new fixture mutations during teardown and waits for body, pending calls and owned active operation before deletion; unconfirmed state retains the root with CLEANUP_BLOCKED. Original 5000ms test timeout and assertions unchanged. Helper 3 PASS, original target 1 PASS, affected regression 67 PASS; lint/typecheck and independent Sol High delta review PASS (P1/P2/P3=0). Cleanup repair Attempt 1; historical performance root remains UNKNOWN/0 repairs, ACL root UNKNOWN/0 repairs. No new full regression, no product transaction change, no Git upload or remote work. Final Gate remains BLOCKED. See [cleanup validation](./P72_LIFECYCLE_CLEANUP_2026-10-11.md).


### 2026-10-11 P7.2 serialization / Headers targeted fixes

Authentication runtime-private fields restore the original JSON privacy assertion; legacy apiP2 tests inspect exact Headers values. API focused 93 PASS / Web focused 10 PASS, lint/typecheck/build exit 0. Independent Sol High delta review PASS, P1/P2/P3=0. Each independent repair is Attempt 1; ACL underlying repair count remains 0/2. No new full regression. Historical failures remain preserved; native ACL timeout root UNKNOWN and addon lifecycle timeout/ENOTEMPTY unresolved. P7.2 Final Gate remains BLOCKED, no remote work or Git upload. See [targeted validation](./P72_SERIALIZATION_HEADERS_FIX_2026-10-11.md).


### 2026-10-11 P7.2 Final regression — BLOCKED

Current HEAD c5beb16; resumed from a clean working tree. New full `npm.cmd run check` exited 1; evidence: `test-results/p72-final-check-2026-10-11.log`. Lint/typecheck passed; contracts 7 PASS, API 1247 PASS/5 FAIL, Web 150 PASS/3 FAIL. Production build was not reached. `git diff --check` passed before this documentation checkpoint.

Native credential-writer (2 cases) and audit-native (1 case) returned `AUTH_PRIVATE_UNSAFE`; no ACL relaxation or host change is authorized by this result. Root cause remains unconfirmed; dependent remote work is SAFETY BLOCKED pending diagnosis. Bootstrap serialization assertion expected `{}` but received `{"websocket":{"sessions":{},"audit":{}}}`. Three legacy apiP2 assertions compare a Headers object with plain object fields. Addon lifecycle replay timed out at unchanged 5000ms and cleanup reported ENOTEMPTY. These findings require separate diagnosis; no substantive repair attempted (count 0), no blanket retry and no safety assertions weakened.

No product/test source modified, no Minecraft/Tailscale startup, no account initialization, no commit/push/PR. P7.2 remains IN PROGRESS / Final Gate BLOCKED; Access Coordinator and Tailscale stay behind prerequisites. Next: diagnose AUTH_PRIVATE_UNSAFE at native ACL/audit boundaries, verify serialization privacy, correct Headers contract assertions if proven fixture-only, then targeted verification and a new frozen regression/review. Historical evidence preserved.


### 2026-10-09 P7.2 登录 UI / WebSocket 认证 — IN PROGRESS

从有效P7.1b工程PASS接续，不重做旧1353回归。当前切片为PHASE7_PLAN中的认证UI/WS前置能力，尚不是Tailscale Serve实现。原子智能体额度中断后，父线程接任唯一写入者。认证UI、全部fetch会话/CSRF与晚到响应门控、一次性WS ticket及实际101准入/撤销已接线。后端专项92 PASS、WS日志秘密专项45 PASS、前端18 PASS、360/768/1440浏览器3 PASS、typecheck通过。独立后端SolHigh发现同步prune导致audit失效的P2，限定修复与三条安全回归关闭，源码复审P1/P2/P3=0；前端及最终冻结证据审查、完整回归仍待完成。

候选冻结并独立审查后进行一次新完整回归；当前不标P7.2最终PASS。不设置真实账号、不启动Minecraft/远程服务、不修改系统/网络、不commit/push/PR。同根因最多两次修复，保留配额fixture两次及所有历史失败日志。详见[P7.2验证](./P72_AUTH_UI_WS_VALIDATION_2026-10-09.md)。

### 2026-10-09 P7.1b HTTP 认证 Final Gate — ENGINEERING PASS

新冻结完整单worker回归 contracts7/API1206/Web140，共1353 PASS、exit0，包含原生锁3/凭证发布7/审计1共11项原生用例。最终lint/typecheck/build/diff通过；冻结v3 11文件大小/SHA由父线程和独立审查分别核验一致。独立 GPT-6.1 Sol / High 工程及证据签核PASS，P1/P2/P3=0，已知发现均关闭。保留原fixture/lint失败、两轮安全修复及既有jsdom navigation和519.98kB构建提示，不修改历史结果。详见[P7.1b验证](./P71B_HTTP_AUTH_VALIDATION_2026-10-08.md)。

PASS限定本地HTTP工程切片：显式required、login/session/logout/reauth、解析前和业务开始前权限/CSRF/审计门控。未创建真实账号、未启用认证环境或远程入口；required模式WS仍拒绝。下一切片为登录/退出/会话UI与认证WS ticket/撤销接线，随后统一Access Coordinator；Tailscale前置条件仍不齐备，不执行Serve。测试已结束，3000/8080无监听；不操作未知进程。未commit/push/PR，保留此前Phase6/7工作树修改。下方IN PROGRESS为历史检查点，由本条工程PASS收口。

### 2026-10-09 P7.1b HTTP 认证 — 专项与复审 PASS，全量 Gate 进行中

显式 required 本地认证、login/session/logout/reauth、解析前及业务 handler 前双重权限/CSRF/审计门控已实现。审查发现的一项最终准入竞态与两项响应/审计问题经限定修复收敛；审计 success 等待失效窗口在同根因 Attempt2 关闭，未进行第三次。冻结v3 11文件大小/SHA一致，专项69 PASS、API lint/typecheck/diff PASS，独立 Sol High P1/P2/P3=0。新的完整单worker回归及最终lint/typecheck/build正在运行，尚不能标P7.1b最终PASS。历史fixture/lint失败及两轮审查记录保留在[P7.1b验证](./P71B_HTTP_AUTH_VALIDATION_2026-10-08.md)。

未设置真实账号或启用认证环境；required模式WS一律拒绝，登录UI/WS接线和统一Access Coordinator仍未完成。无Minecraft、原世界、远程或系统配置操作；未commit/push/PR，已有工作树改动保留。下一检查点为新冻结完整回归结果与独立证据签核，不进入Tailscale。

### 2026-10-08 P7.1a 工程 Final Gate — PASS

冻结19文件尺寸/SHA256父线程与独立SolHigh分别核验一致。上次完整回归在中断后正常结束：contracts7/API1147/Web140，共1294 PASS、exit0，包含全部10项Windows原生锁/凭证用例；无需重复已有有效测试。最终lint/typecheck/build均exit0，生产构建由本次续接补齐；保留519.98kB chunk警告和jsdom navigation提示。独立SolHigh工程/证据签核PASS，P1=0/P2=0/P3=0；全部已知审查发现关闭。最终文档收口diff检查exit0；原完整测试已知owner PID均不再存在，3000/8080无管理监听。不操作其他归属不明进程，不因WMI inventory受限声称全宿主无helper。

P7.1a密码/会话/ticket核心、生命周期锁、离线隐藏输入init/reset/recover、原生私有ACL/精确备份/发布及中断恢复工程Gate完成。原180000ms失败和fixture `0x80070005`等历史原文仍保留；各独立根因第一修复通过，不增加时限。Windows断电耐久性、同用户管理员威胁边界、注入TTY验证与实际人工终端验收的区别见[P71A_OFFLINE_VALIDATION](./P71A_OFFLINE_VALIDATION_2026-10-08.md)。

尚未启用真实账号或接入HTTP/WS/UI；凭证存在时旧未认证服务继续安全拒绝启动。下一切片P7.1b认证HTTP路由、全量权限/CSRF/审计门控；其后才处理登录UI/WS及统一Access Coordinator，真实Tailscale仍未授权。未启动Minecraft/网络、未commit/push/PR，既有Phase6/7工作树改动保留。下方IN PROGRESS/待测试均为历史检查点，其工程Gate由本条PASS补齐，不改写旧失败。

### 2026-10-08 P7.1a 离线凭证与生命周期锁 — 最终回归进行中

共享Windows原生生命周期排他锁、隐藏输入离线init/reset/recover、私有ACL创建、精确原字节重置备份和journal显式恢复已实现。Manager持锁直到实际进程退出，不仅是HTTP关闭；有凭证或pending/staged时拒绝旧未认证HTTP启动，返回`AUTH_HTTP_INTEGRATION_PENDING`。未设置真实账号，HTTP/WS/UI认证尚未接入，不启用网络或Minecraft。

原生v1为9 PASS/4 FAIL，保留三项180000ms超时和旧启动断言失败。只读计时确认ACL helper约3秒，多次启动超出原时限；Attempt1合并同一边界检查，保留身份、前后ACL、严格解析和摘要验证。随后独立fixture失败`PrivilegeNotHeldException`/`0x80070005`，仅在临时文件改为DACL-only构造，未提权或改系统；最重用例原180秒内159.79秒PASS。快速注入reader/offline25/25 PASS。各次独立SolHigh delta P1/P2/P3均关闭。

最终19文件候选已冻结，新lint/typecheck/完整单worker回归（含全部原生测试）及build尚待最终结果；不能据上述专项先标整体PASS。详细失败、修复计数与证据见[P71A_OFFLINE_VALIDATION](./P71A_OFFLINE_VALIDATION_2026-10-08.md)。不commit/push/PR，不进入Tailscale或下一认证切片。下方核心PASS/离线待实现为历史检查点，已由本条更新实现状态，保留旧失败证据。

### 2026-10-08 P7.1a 核心验证通过 — 整体仍 IN PROGRESS

恢复中断实现后，密码/会话/ticket/凭证读取/ACL策略共44项专项通过。修复PasswordVerifier参数属性可枚举导致的`expected '{"attempts":{}}' to be '{}'`（Attempt1，保留原断言），同时将CredentialReader路径依赖改为真正私有字段；补ACL flags上界和socketId类型检查。独立GPT-6.1 Sol High对冻结的四模块/三测试文件只读审查PASS，剩余P1=0/P2=0/P3=0。ACL测试使用注入快照，不声称Windows原生权限验收已通过。

`npm.cmd run check`中lint/typecheck通过，但默认并行API为1127 PASS/4项5000ms超时，exit1，日志保留。未修改时限/断言/事务语义；全套单worker复验contracts7/API1131/Web140，共1278 PASS、exit0。独立production build exit0，保留原519.98kB chunk警告及Web jsdom navigation提示；最终diff检查通过。详细证据和完整剩余范围见[P71A_CORE_VALIDATION](./P71A_CORE_VALIDATION_2026-10-08.md)。

当前只完成隔离核心，未接HTTP/WS/UI，未初始化账号。下一步必须实现共享Manager生命周期排他锁、离线隐藏输入init/reset、Windows私有ACL原生验收、原子凭证发布及重置备份/中断恢复；整体P7.1a未PASS。未来P7.2沿用用户Tailscale严格Gate，统一认证/重认证/Access Coordinator先完成，真实网络配置仍未授权。无commit/push/PR、Minecraft或网络操作；既有未提交改动保留。下方中断记录为历史，已由本次核心验证补齐部分Gate，不删除原失败。

### 2026-10-08 P7.1a 凭证/会话核心 — IN PROGRESS，中断待验证

用户授权继续认证前置工作，并要求未来P7.2遵循其Tailscale任务中的安全Gate；真实Serve/Funnel及网络变更仍未授权。新增隔离模块`apps/api/src/auth/password.ts`、`session-core.ts`、`credential-reader.ts`、`windows-private-acl.ts`，以及`apps/api/test/auth/password.test.ts`和`session-core.test.ts`。这些为未验证的部分实现，未接入main/app/HTTP/WS/UI，未设置真实凭证，原本地模式不变。

写入者与独立SolHigh审查者均返回原文`You’ve hit your usage limit`，工具提示`try again at 11:05 AM`；没有显式错误码。初步静态审查只覆盖password/session，不能替代最终独立签核。尚未取得本切片focused/typecheck/lint/build/full regression结果，未审查完ACL/reader，不能标记P7.1a PASS。本次`git diff --check`退出0（不覆盖未跟踪新文件的验证）。未commit/push/PR，无服务器/账户/网络操作，既有未提交修改保留。

明确设计缺口：现有Manager没有与离线init/reset共享的生命周期排他锁；端口空闲不能证明停机。凭证发布/重置和隐藏输入CLI尚未实现，不以手工写credential.json绕过。下一步先读取上述部分实现，完成reader/ACL专项测试及focused/typecheck；修复必须遵守同根因最多两次。完成独立SolHigh review，再实现并验证共享生命周期锁、离线隐藏输入初始化/重置、私有原子发布/重置备份；全部Gate通过后才接入HTTP认证。P7.2b Tailscale仍BLOCKED于认证及统一Access Coordinator缺失，不执行真实CLI配置变更。

### 2026-10-08 P7.0 安全设计 — PASS，Phase7 IN PROGRESS

用户授权继续Phase7。已冻结单管理员/离线凭证初始化、scrypt/有界验证、内存会话cookie/CSRF、HTTP默认拒绝、WS一次ticket/会话撤销、同源HTTPS及精确代理/私有ACL/审计边界，实施切片见[PHASE7_PLAN](./PHASE7_PLAN.md)。未实现认证、未设置密码、未配置任何隧道或网络，监听仍127.0.0.1，remoteAccess=false。

独立SolHigh初审P1=0/P2=1/P3=1：CSRF仅保存摘要与再次返回原值矛盾、Windows ACL验证标准不明确。一次限定设计修正关闭，两项无实际运行错误码；delta PASS P1=0/P2=0/P3=0，最终diff PASS。文档任务不重复产品测试，Phase6的1234回归仍为产品基线；没有业务源码或测试变化。高级Gate使用用户覆盖的SolHigh，不调用Astra。

远程选型仍待定：已解释Tailscale私有访问、Cloudflare Tunnel+Access和先仅本地登录。选型不阻断下一步P7.1a凭证/会话核心实现；不代表部署授权。不commit/push/PR，不操作Minecraft/原世界/系统配置。本轮设计收口停止，Phase7整体未PASS。

### 2026-10-08 Phase6 Final Gate — PASS

P6.0–P6.4按冻结范围完成。新整体冻结 `test-results/p64-final-check-v1.log` exit0：contracts7/API1087/Web140，共1234 PASS，lint/typecheck/production build PASS；最终diff PASS。整体Performance/Crash Analysis浏览器360/768/1440及Mock不可用7/7 PASS、exit0正常teardown，测试helper和3000/8080监听均0。P6.2真实Java资源证据只读复核report SHA一致，两次launch正常exit0/signalnull、finalStopped/sourceInputsUnchanged=true，无原世界访问。无需重复启动Minecraft。

整个Phase6独立SolHigh Review和文档delta PASS，P1=0/P2=0/P3=0。唯一文档P3为旧API/README说明，两次限定文档修正及复审关闭，无产品代码修改。README/USER_GUIDE/API_SPEC现行说明已收口，所有历史BLOCKED/STOP/FAIL原样保留。TPS/MSPT N/A、Windows可信进程范围、>64KiB崩溃来源不分析、未知秘密与同用户文件系统边界、519.98kB bundle/jsdom提示仍明确保留。

完整证据及限制见[Phase6 Final Gate](./PHASE6_FINAL_GATE_2026-10-08.md)。工作树保留全部未提交Phase6改动，HEAD eaf9f8520d507a5de8bac1c17ca5cf6f1c478955、分支codex/phase-4-players-properties，未commit/push/PR。本轮停止，不自动进入Phase7或创建安排；下一产品阶段Phase7认证/远程访问须先冻结安全方案。以下待结果/IN PROGRESS条目为历史检查点，已由本次PASS关闭。

### 2026-10-08 P6.3b / Crash Analysis Final Gate — PASS

只读注册实例API、严格contract、手动读取页面已完成。新冻结 `test-results/p63b-check-v1.log` exit0：contracts7/API1087/Web140，共1234 PASS，lint/typecheck/production build PASS，最终diff PASS。最终宿主浏览器5/5 PASS，包括360/768/1440、Mock不可用和受影响占位入口；正常teardown，辅助进程与3000/8080监听均0。独立Sol High及delta P1=0/P2=0/P3=0。

P6.3a/b均PASS；截断证据不输出片段、无匹配不表示健康、固定路径/注册身份/冷却与失败门控保留。本轮fixture TypeError、TS2322、Review测试缺口和沙箱WMI退出问题已解决，原始错误记录保留于[P63b验证账本](./P63B_VALIDATION_2026-10-08.md)。bundle519.98kB/jsdom提示保留。未启动Minecraft、访问原世界、修改事务或commit/push/PR。Phase6仍IN PROGRESS；下一步P6.4整个Phase6 Final Gate，不进入Phase7。下方待结果条目均为历史检查点。

### 2026-10-08 P6.3b 接线 — Review/浏览器 PASS，新完整回归待结果

注册实例固定路径只读 Crash Analysis GET API、严格 contract 与手动读取页面已接通；Mock 显示不可用、不伪造证据。5秒冷却/并发合并、错误持续返回、原采样时间及 P6.3a 截断来源不输出片段策略保留。API专项4、Web专项6、contracts7 PASS，typecheck/lint PASS；独立 Sol High 初审P3测试缺口补齐后复审P1=0/P2=0/P3=0。

最终宿主浏览器 `test-results/p63b-browser-v2.log` 360/768/1440、真实Mock不可用及受影响占位入口5/5 PASS、exit0正常teardown。沙箱首轮挂起及WMI 0x80041003、Stop-Process NullReferenceException、精确helper清理记录保留于[P63b账本](./P63B_VALIDATION_2026-10-08.md)。新冻结完整 `test-results/p63b-check-v1.log` 尚在运行，不能先标P6.3b Final PASS。未启动Minecraft或访问用户原世界，未改事务/恢复，未commit/push/PR；Phase6 Final Gate尚未开始。

### 2026-10-08 P6.3a Final Gate — PASS

保守输出策略已完成：截断来源仅返回覆盖元数据，不产生 findings/snippets；证据不完整且无 finding 时返回 insufficient-evidence。19 项专项通过，独立 Sol High Review PASS，P1=0/P2=0/P3=0，P63-SECRET-BOUNDARY-001 已关闭。新冻结完整回归 `test-results/p63a-policy-check-v2.log` exit0：contracts 6 / API 1083 / Web 134，共 1223 PASS；lint、typecheck、production build、diff check 通过。既有 jsdom navigation 和 516.08kB bundle 提示保留。

P6.3a 仅为内部安全 reader/分析核心 PASS，P6.3b API/UI 尚未开始，crashAnalysis=false，Phase 6 仍 IN PROGRESS。旧 BLOCKED、两次修复 STOP 和 v1 回归记录均为历史检查点，未改写。未启动 Minecraft、访问用户原世界或 commit/push/PR。下一步 P6.3b：注册实例只读 API、手动刷新页面及三档浏览器验收。

### 2026-10-08 P6.3a 输出策略变更 — Review PASS，新冻结回归待结果

用户在STOP报告与保守建议后明确继续。改为截断来源不生成任何规则finding或原文snippet，仅保留覆盖元数据；完整来源仍可用，partial且无finding返回insufficient-evidence。19专项PASS，实际head/tail跨行秘密边界与混合来源均覆盖。独立SolHigh P1=0/P2=0/P3=0，关闭P63-SECRET-BOUNDARY-001；此前两次修复/STOP历史保留。

新完整 `test-results/p63a-policy-check-v2.log` 尚在运行，不能标P6.3a最终PASS。大于64KiB文件不分析的限制已明确。未接API/UI、未启动Minecraft/访问原世界/commit/push/PR。下一检查点是完整结果；P6.3b尚未开始。

### 2026-10-08 P6.3a 最终安全停止 — 完整回归1220 PASS但Review BLOCKED

此前启动的冻结 `test-results/p63a-check-v1.log` 已结束exit0：contracts6/API1080/Web134，共1220 PASS；lint/typecheck/build PASS，最终diff PASS。16专项PASS。未在最终BLOCKED复审之后开新测试或修复。SolHigh P1=0/P2=1/P3=0，跨行秘密被截断后的前缀披露仍OPEN；不得用现有绿测试关闭该安全问题。

P6.3a BLOCKED，P6.3b未开始；核心尚无API/UI，crashAnalysis=false。完整报告、两次修复、原始静态审查示例和源码保存在[P63a问题账本](./P63A_VALIDATION_2026-10-08.md)。P6.2 PASS不变；没有服务器启动/原世界读取/新增事务/恢复状态/commit/push/PR。已停止，等待针对输出边界的用户/架构决定。

### 2026-10-08 P6.3a BLOCKED — 两次脱敏修复后强制停止

新增内部有界日志/崩溃证据reader、possible规则核心和16项专项；未接API/UI，crashAnalysis仍false。初审4项P2经两轮限定修复后，SolHigh delta仍P1=0/P2=1/P3=0：跨行秘密第二行被64KiB裁剪后，保留的第一行秘密前缀可能进入snippet。NO_EXPLICIT_ERROR_CODE，属于静态安全复审发现，不是实际服务器崩溃。既有16项PASS不覆盖组合情况，不能称P6.3a PASS。

停止第三次修复、新专项测试及P6.3b接线；已启动的完整check `test-results/p63a-check-v1.log` 待最终结果，仅是现有测试基线，不解除安全blocker。完整问题、原始复审示例、源码位置、两次尝试和建议见[P63a验证/问题账本](./P63A_VALIDATION_2026-10-08.md)。没有启动Minecraft、访问原世界或Git上传；无新增事务/恢复/staging。P6.2仍PASS，P6.3整体BLOCKED，等待用户/架构决定。

### 2026-10-08 08:00 P6.2 Final Gate — PASS

用户普通宿主真实run `p62-resources-be2a99dc-294d-4acb-93df-da774276d3b1` 已核对完整报告/两次launch日志/Manager事件；result/resources PASS，finalStopped=true，sourceInputsUnchanged=true。真实CPU基线后0.160167658%及RAM/卷容量正确，停服不可用、重建history清空、新child基线隔离PASS。Done/RCON/list/世界/端口均通过，正常exit0/signalnull、无crash/紧急清理/活动操作/recovery；当前PID及端口均释放。源JAR/EULA/config哈希未变，无原世界访问。

独立SolHigh最终证据Review PASS，P1=0/P2=0/P3=0。产品未改，无需重复有效1204完整回归、30专项、3浏览器及lint/typecheck/build。旧宿主BLOCKED及SHA保留，后续新PASS只关闭对应gate，不改写历史。详见[P62验证记录](./P62_VALIDATION_2026-10-08.md)。

P6.1a/b、P6.2 PASS；下一步P6.3有界本地Crash Analysis，尚未开始。Phase6整体IN PROGRESS，Final Gate未完成；本次证据收口结束，不自动进入P6.3/Phase7，不commit/push/PR。一次续接安排已获用户明确授权停用，状态PAUSED。

### 2026-10-08 06:10 单次续接 — P6.2 宿主预检BLOCKED，未启动Java

P6.2新真实资源harness/wrapper已完成，启动前独立SolHigh PASS（P1/P2/P3=0），lint/JS语法/PS解析/diff PASS，诊断专项78 PASS、缺授权/无效UUID及Windows路径泄漏断言证明PASS。只新增验收文件及文档；既有产品1204完整回归继续有效，不冒称新完整回归。

run `p62-resources-c6154a9d-ea82-4efa-93fe-2d404fa4a4dc` 在Perflib009 registry预检BLOCKED，代码HOST_PERFLIB_UNAVAILABLE / HOST_PRECONDITION_UNAVAILABLE，HResult -2146233087，exit1；CPU counter预检PASS。runtime目录未创建、Java/Manager未启动，无操作或用户原世界访问。修复次数0，无重跑/系统修复/放宽gate。真实验收仍未完成，P6.2不能标PASS。报告/hash/原始诊断/源代码/账本及普通64位PowerShell续做方式见[P62验证记录](./P62_VALIDATION_2026-10-08.md)。

本次一次续接到此停止，不进入P6.3/Phase7，不commit/push/PR。原COUNT=1安排未创建后续；额外设为PAUSED的请求被自动审批拒绝，等待明确停用授权，没有绕过。

### 2026-10-08 P6.2 安全停止 — 剩余5小时额度3%

新冻结完整 `test-results/p62-check-v1.log` exit0：contracts6/API1064/Web134，共1204 PASS；lint/typecheck/production build PASS，diff检查PASS（保存最终证据文档之前）。独立SolHigh P1=0/P2=0/P3=0，Chrome360/768/1440 3/3 exit0。旧bundle516.08kB及颜色环境警告保留。额度工具真实used97%，remaining3%；按本轮授权停止，不开启新实现/测试/验收。

P6.1a/b PASS；P6.2 ENGINEERING REVIEW PASS但真实Minecraft资源验收NOT RUN，不能标最终PASS。没有启动Minecraft或访问用户原世界，已运行check/browser会话均exit0，不commit/push/PR。下次从[P62验证记录](./P62_VALIDATION_2026-10-08.md)的fresh UUID资源验收开始；P6.3未开始。既有2026-10-08 06:05:24一次续接只推进一个切片后停止，不继承持续消耗到3%规则，不进入Phase7。

### 2026-10-08 P6.2 工程 Review PASS — 真实资源验收未运行

Windows受管进程CPU/RAM及注册卷容量已接入，身份、并发、缓存、停服/重启回归30项PASS；typecheck/lint和性能三档Chrome3/3 exit0。独立SolHigh delta PASS，P1=0/P2=0/P3=0。新完整回归 `test-results/p62-check-v1.log` 已启动，结果尚待确认。没有启动Minecraft或访问用户原世界。P6.2不能标最终PASS；P6.3未开始，不进入Phase7，不commit/push/PR。详细边界、账本和下一检查点见[P62验证记录](./P62_VALIDATION_2026-10-08.md)。

### 2026-10-08 P6.1b Final Gate — PASS

新冻结 `test-results/p61b-check-v2.log` exit0：contracts6/API1055/Web134，共1195 PASS；lint/typecheck/production build及最终diff检查PASS。性能Chrome360/768/1440宿主重跑3/3、受影响阶段入口1/1均exit0；只读宿主核验API/Vite/Playwright helper无残留、3000/8080 listener为0。独立SolHigh及两项P2修复delta PASS，P1=0/P2=0/P3=0。首轮失败、沙箱teardown/WMI证据及旧bundle警告保留，详见[P61B_VALIDATION](./P61B_VALIDATION_2026-10-08.md)。下方待结果条目是历史检查点，已由此新PASS关闭。

P6.1a/P6.1b完成，Phase6仍IN PROGRESS。下一步P6.2可信进程CPU/RAM和卷容量采集；先核验支持的平台/数据源，不能用Manager自身资源替代Minecraft指标。TPS/MSPT继续N/A直到可靠来源具备。P6.3 Crash Analysis、整体Phase6 Final Gate尚未开始。未启动Minecraft、访问用户原世界或commit/push/PR。

### 2026-10-08 P6.1b 接线 — Review PASS / 新冻结完整回归待结果

性能GET API、health feature与Performance页面已接入：每注册实例按需单flight采样，单调时钟5秒冷却、120点session history；无请求不采样、不补点，无后台timer或新增Minecraft命令。探测失败保留到下一次成功；保留原来源时间、stale/unavailable。真实CPU/RAM/Disk/TPS/MSPT仍N/A，未进入P6.2。

独立SolHigh及delta PASS，P1=0/P2=0/P3=0；修复失败冷却错误隐藏与磁盘含义两项P2。API专项8、UI专项3、affected app/health/performance 35 PASS；宿主Chrome360/768/1440最终命令exit0，3/3 PASS。首次沙箱browser teardown挂起exit1及WMI 0x80041003保留；只读宿主核验并正常上下文重跑，不改系统/timeout。

全工作区typecheck/lint/build/diff PASS，516.02kB bundle warning保留。首轮check v1 exit1，旧feature断言与修复前采样失败测试记录保留，Web134PASS；因实现修复不能作最终基线。已启动冻结v2 `test-results/p61b-check-v2.log`（会话45905），结果待核验，不能标P6.1b最终PASS。详细问题账本见[P61B_VALIDATION](./P61B_VALIDATION_2026-10-08.md)。不commit/push/PR，未启动Java或访问用户原世界。下一检查点是v2完整结果与浏览器helper最终释放确认，不重复已通过专项。

### 2026-10-08 Phase 6 开始 — P6.1a 未接线历史基础 ENGINEERING PASS

用户授权继续下一步。已确认 Phase 5 Final PASS，开始 Phase 6 Performance / Crash Analysis；计划见 [PHASE6_PLAN](./PHASE6_PLAN.md)。只读盘点确认 Local runtime 当前只有受管 launch uptime，CPU/RAM/Disk/TPS/MSPT 仍 not-collected；不冒充采集能力。

新增每注册实例最多120点的 manager-session history，限制注册ID、深拷贝输入/输出、拒绝无效时间、忽略重复/倒退收集时间，保留 available/stale/unavailable 原始值与来源时间。尚未接线 API/timer/UI；重启清空历史，无持久化或自动启动。

最终专项5/5 PASS；全工作区typecheck/lint/production build PASS，追加测试后API typecheck/lint及diff检查PASS。独立 GPT-6.1 Sol / High Review 与补测delta PASS，P1=0/P2=0/P3=0。旧bundle>500kB警告保留。没有跑新的完整回归，Phase5的1184基线不能称作Phase6最终基线。没有启动Java、访问用户原世界或commit/push/PR。

下一步 P6.1b：固定有界采样、只读performance API、可信时间/空历史/不可用呈现及响应式页面；随后测试和独立Review。Phase6仍IN PROGRESS，不进入Phase7。五小时续接安排应读取此最新检查点，不重复P6.1a。

### 2026-10-08 Phase 5 Final Gate — PASS

P5.0–P5.5 全部切片完成；整体 Adapter/Addon 安全独立 Sol High Review 及容量修复 delta PASS，P1=0/P2=0/P3=2（均非阻断）。审查发现生命周期容量根因：Restore 数量/字节、Enable/Disable 目标条目、Trash retained entries；最小修复在 intent/发布前核验容量，最终路径身份/目标不存在/同卷检查置于容量扫描之后。新增 7 个回归，容量/链接专项 64/64 PASS；原先 fixture 状态及 journal 计数失败保留，没有改变 timeout 或安全断言。

新冻结完整 `npm.cmd run check` v3 exit0：contracts6/API1047/Web131，共 **1184 PASS**；lint/typecheck/production build/diff PASS。验收 helper 145/145 PASS，首轮缺 TS loader 的 ERR_MODULE_NOT_FOUND 保留。P5.5 两个已独立核验的真实 PASS run、14 次显式启动与历史 BLOCKED 报告/SHA 均保留。本轮未启动 Minecraft、未触碰用户原世界，仅最小容量拒绝修复和文档收口。

两项 P3：无可信回执的 unknown 保持人工核验锁；三槽 staging 包含 consumed/failed 且暂未清理。其余 Windows fsync/同用户文件系统边界、无突然断电/玩家会话验收、bundle >500 kB 等限制保留。详见 [Phase 5 Final Gate](./PHASE5_FINAL_GATE_2026-10-08.md)。工作树保留未提交收尾修改；未 commit/push/PR。下一阶段为 Phase 6 Performance / Crash Analysis，本轮停止，不自动进入。

### 2026-10-08 P5.5 真实隔离验收与独立证据 Review — PASS

Paper `p55-paper-bf6c7480-b3c8-481f-937e-d446086a9266`、Fabric `p55-fabric-2fe6b07e-dce6-46ec-9e1d-ba19f0db9232` 均 result/addons PASS、finalStopped=true。各 7 次显式启动及 8 次扩展变更完成；安装/禁用/启用/Trash/恢复 enabled/恢复 disabled 的实际 marker 与原生加载/未加载证据一致。Manager 重建同 key 回放、16 个 committed transaction、22 个 succeeded operation、16 个完整 pinned guard 及 2,240 个 payload 文件独立物理核验通过。107 个 Paper / 51 个 Fabric 来源白名单文件与 Java 身份未变化；用户原世界未访问。

独立 GPT-6.1 Sol / High 最终证据 Review PASS，P1=0/P2=0/P3=0；14 次启动均正常明确停服、exitCode=0/exitSignal=null，端口/helper 释放，无 crash、活动 operation 或 recoveryRequired。此前额度中断的 Review 已于本次完成。旧宿主/诊断 BLOCKED 与 NOT RUN 记录是历史检查点，原报告和 SHA 保留，未改写为 PASS。三项范围限制见问题账本。本轮仅更新文档，未启动 Java、未重跑测试、未 commit/push/PR。

P5.5 PASS 不等于 Phase 5 Final PASS。Phase 5 仍 IN PROGRESS；下一步等待明确授权后执行统一 Adapter / 整体 Phase 5 Final Gate 及所需新冻结回归，本轮停止。

### 2026-10-07 P5.5 Desktop 续接 — 启动前审查 PASS，宿主预检 BLOCKED

恢复 CLI 新冻结 1177 项 PASS（contracts6/API1040/Web131、check exit0）及 focused v4 77/77、manifest v7 44/44，不重跑已有效产品基线。补齐验收脚本两项 P2：当前 session 唯一 marker + 原生加载证据；完整 pinned guard/实际文件效果/无关文件/restartRequired 与 Manager 重建后新 journal/同 key 成功状态复核。新增 helper/wrapper 3/3 PASS；独立 Sol High 启动安全 delta PASS，P1=0/P2=0，仅为启动前签核。

Paper 只读 PreflightOnly 在创建隔离根之前 BLOCKED：`Get-ChildItem Env:` 抛出重复键 `System.ArgumentException`，HRESULT `-2147024809 (0x80070057)`。这是当前宿主上下文前置条件错误；未改系统环境、未启动 Paper/Fabric、未触碰来源世界。真实 7-start matrix 及最终真实证据独立 Review 均 NOT RUN，P5.5/Phase5 未完成。下一步在普通宿主 PowerShell 核验环境枚举及 wrapper 预检，通过后才运行 fresh UUID 验收。无 commit/push/PR，详见 [P5.5 问题账本](./P55_ISSUE_LEDGER_2026-10-07.md)。下方历史检查点保持原状。

### 2026-10-07 P5.4 Final Gate — PASS

两个原 P2（operationId 前错误隐藏、上传重复 admission）及独立复审补充的同步事件竞态、unknown/recovery 全入口锁、三路终态 fresh 核验已修复。Addons focused 22/22、affected Web 23/23、Addon API 79/79 PASS；360 Paper / 768 Fabric / 1440 Paper 浏览器正向六种 POST 各一次及 pending 双 drop、409、网络 unknown 负向 PASS，helpersClosed/portsFree=true。新冻结单 worker check v3 exit0：contracts 6 + API 996 + Web 131 = 1133 PASS；lint/typecheck/build/diff PASS。独立 GPT-6.1 Sol / High 最终 delta Review PASS，P1=0、P2=0、P3=1（无可信回执的 unknown 持续锁定，普通刷新不能证明未提交）；bundle >500 kB 为非阻塞限制。

此前1122基线因新产品修复 INVALIDATED；首轮 TS2367 与 v2 两项旧 Restore 原5000ms超时/exit1保留。未改 timeout/断言/后端事务；四checkpoint定点诊断4/4及v3全套996/996通过，不改写历史失败。真实 Paper/Fabric NOT RUN、用户原世界 UNTOUCHED、Phase 5 IN PROGRESS。未commit/push/PR/merge；本轮结束，下一步仅在新授权任务中进入 P5.5 真实隔离验收准备。见 [P5.4 Final Gate](./P54_FINAL_GATE_2026-10-07.md)。下方保留历史检查点。

### 2026-10-06 P5.4 UI P2 收尾修复 — 工程与浏览器回归通过

针对 P5.4 Review 的两个 P2 完成最小范围修复：失败或结果不确定的生命周期请求即使尚未取得 operationId 也会持续显示错误/恢复提示；上传进行中、确认对话框打开或其他扩展变更忙碌时，拖拽与文件选择均拒绝第二次上传。新增组件边界测试，Addons 专项 11/11 PASS；P5.4 浏览器合成验收 360/768/1440 三档 PASS，helpers 已关闭且端口已释放。新的单 worker `npm.cmd run check`：contracts 6 + API 996 + Web 120 = 1122 PASS，lint、typecheck、production build、`git diff --check` PASS。Build 仅保留既有 bundle size warning。

本轮只修改 `apps/web/src/pages/Addons.tsx` 与 `apps/web/src/pages/Addons.test.tsx`，未修改 P5.2/P5.3 事务语义。P5.4 仍需独立 delta Review 及 Phase 5 P5.5 真实隔离 Paper/Fabric 加载验收，不能标记 Phase 5 Final PASS。

### 2026-10-06 P5.3 Addon Lifecycle Core — ENGINEERING PASS

Disable、Enable、软删除到受控 Trash、从 Trash 恢复（保留原 enabled/disabled 状态）已接入受信 Paper/Fabric 实例的 API 与 durable operation/journal。生命周期写操作在停止且无恢复锁的实例中创建完整 pinned 私有快照；同卷无覆盖 hardlink 发布后受控 unlink，逐步记录意图、物理身份、哈希与回收凭证。没有永久删除、自动清理、隐式启动或重启。Trash 独立查询，恢复记录消费后继续通过 journal 化的后继移动验证。

独立 GPT-6.1 Sol / High delta Review：PASS，审查范围内无 P1/P2/P3；先前提出的读写竞态、junction 越界、旧回收记录后继证明、启动未应用事务发布顺序和覆盖缺口均已修复并复核。P5.3 专项 57/57 PASS。新冻结单 worker 全套：contracts 6 + API 984 + Web 108 = 1098 PASS；lint、typecheck、production build、`git diff --check` PASS。首次默认并行完整检查保留 9 个既有 5 秒事务用例超时/仍运行失败；在不改 timeout 和断言的单 worker 全套中 984 项全部通过。两个机械 lint 问题在最终检查前修正。

真实 Paper/Fabric Minecraft 启动验收 NOT RUN；用户原世界未触碰。P5.3 是核心工程及合成回归 PASS，不代表真实加载 PASS、P5.4 UI PASS 或 Phase 5 Final PASS。当前分支为 `codex/phase-4-players-properties`，工作树还包含此前 P4/P5.1/P5.2 的未提交内容，本轮没有提交或推送。详见 [P5.3 生命周期记录](./P53_ADDON_LIFECYCLE_2026-10-06.md)。下一步是 P5.4 Mods / Plugins UI 与浏览器交互，不在本轮开始。

### 2026-10-05 P5.2 后端核心 PASS

P5.2a–e 后端核心已完成并独立 Sol High delta Review PASS：Paper/Fabric 可信启动身份绑定、完整私有 pinned server snapshot、受限惰性 JAR staging、安装事务、消耗记录及管理器启动 reconciliation。保护快照覆盖注册服务端根目录全部条目（世界/新旧维度、启用/禁用扩展、配置、trash、启动依赖及未知根条目）；备份期间复核根与各目录身份/条目集合。JAR 普通成员均进行有界实际解压、输入消耗、长度与 CRC 校验。安装预检和发布前复核清单 JAR 数/总字节/启用目录条目额度；重启逐次核验 committed 或未应用 rolled-back 的物理状态，证据不符保持 recovery gate。

最终冻结回归：contracts 6 + API 926 + Web 108 = 1040 项 PASS；lint、typecheck、production build、`git diff --check` PASS。初次标准 `npm.cmd run check` 在默认并发下有多个已有 5 秒事务测试和一个 20 秒压力测试超时，另有安装用例等待超时；未改 timeout 或断言。受影响的五套测试受控复跑 225/225 PASS，随后 API 全套以 2 workers 运行 926/926 PASS，contracts/Web 全套分别 6/6、108/108 PASS。四项 P2 及补出的目录条目额度边界均经独立 Sol High 只读审查关闭。未启动 Paper/Fabric Java、未操作用户原世界；未 commit/push。UI、Disable/Restore/Trash 与真实 Paper/Fabric 验收仍未完成；Phase 5 继续 IN PROGRESS。详见 [P5.2 收尾记录](./P52_INSTALL_TRANSACTION_2026-10-05.md)。下方历史检查点保留原状。

### 2026-10-05 P5.1b 只读工程切片 PASS

新冻结check CHECK_EXIT=0：contracts6/API900/Web108共1014PASS，lint/typecheck/production build通过，57专项PASS。独立SolHigh CODE/补测/cleanup delta审查PASS，无未关闭P1/P2。完整回归旧3000端口EADDRINUSE失败保留；首次实质修复及新完整回归通过。P5.1b metadata/GET inventory工程切片PASS，完整Adapter识别/生命周期、上传安装、禁用恢复trash/UI和真实Paper/Fabric仍未完成，Phase5 IN PROGRESS。P5.2前置设计已核验：必须先补版本绑定私有Protection profile、锁内guard入口和可信启动证据，不能仅放宽现有Vanilla门控。详见P51_METADATA_API_2026-10-05.md和P52_PROTECTION_PREREQUISITES.md。未运行Java、未commit/push。下方保留原待验证检查点。

### 2026-10-05 P5.1b 只读元数据/API — 最终回归进行中

Fabric/Paper 安全 metadata reader、固定启用/禁用清单、GET addons API/contracts 已接入，writeSupported=false。57专项PASS，独立SolHigh CODE及补测delta REVIEW PASS。空名称/版本拒绝、有效ZIP到HTTP正向、descriptor CRC、symlink及末尾内容变化已补测。首轮完整check exit1：旧清理测试依赖外部3000端口，EADDRINUSE令2项断言失败；未kill未知进程。首次实质修复将合成测试端口隔离，真实默认3000不变；3专项与独立delta PASS。新完整回归p51-metadata-api-check-v2.log待核验，不能将P5.1b或Phase5标PASS。历史失败保留，详见P51_METADATA_API_2026-10-05.md。下一步P5.2先补可信Paper/Fabric Adapter与完整私有Protection profile，现有Vanilla BackupService不能直接用于安装。未运行Java、未commit/push。

### 2026-10-05 Phase 5 已授权 — P5.0 / P5.1只读基础进行中

用户已提供Fabric26.2与Paper26.2测试来源，顶层JAR及eula=true只读核对；详见P5_TEST_SOURCES_2026-10-05.md。未操作来源世界，未开停服；后续freshUUID验收前仍需内部识别/Java/依赖白名单核验。此前“路径未提供”为历史检查点，现已补齐。

最新：P5.0设计独立SolHigh PASS；P5.1a未接线基础工程Gate PASS，14专项及新冻结970测试、lint/typecheck/build/diff PASS。独立审查P2实际字节配额竞态第1次修复通过并复审关闭。首轮完整源码变化不计最终基线。详见P51_INVENTORY_2026-10-05.md；P5.1完整/API/metadata/上传/禁用恢复trash/UI/真实PaperFabric仍未完成，不能将Phase5标PASS。用户正在准备测试实例，路径未提供。

用户明确授权Mods/Plugins开发并取消本轮额度Gate，Phase4 PASS不变；旧“不进入Phase5”是此前停止点。本轮不commit/push、不调用Astra。建立PHASE5_PLAN，复用现有Adapter/Runtime而不重写生命周期。新增未接线AddonInventory：固定Paper插件/Fabric模组目录、descriptor身份与摘要/根目录双重核验、大小总量与数量限制、禁用目录状态、unsafe文件名/硬链接拒绝，不执行JAR、不解析/伪造metadata、不创建目录、writeSupported=false。12专项/typecheck/lintPASS，新完整check与独立SolHigh审查进行中。还未接公共API/UI/上传/文件变更，Phase5及P5.1整体未PASS。后续先完成有界metadata+可信识别/列表API，再进入上传与受保护的禁用/恢复/trash事务。

### 2026-10-05 Phase 4 Final Gate PASS

P4.0–P4.4全范围独立SolHigh FINAL TECHNICAL SIGNOFF PASS。设计要求的14点配置中断/新journal/真实OperationService重启矩阵已补齐，29专项PASS；新冻结完整check显式exit0，contracts6/API842/web108共956PASS，lint/typecheck/build/diff PASS。原真实宿主run `p44-properties-80690902-6c9b-48ab-98d9-42413ca0788f`证据独立核验，产品源码未变继续适用。无未解决P1/P2或必须测试缺口。P3能力宣告/Settings只读标签残留明确DEFERRED NON-BLOCKER；空玩家样本、进程内重建、无掉电验收/跨导航receipt等边界保留。未commit/push，不进入Phase5。详见 [Phase4 Final Gate](./PHASE4_FINAL_GATE_2026-10-05.md)。以下保留历史待签核状态。

### 2026-10-05 P4.4 宿主真实验收 PASS — Phase 4 Final Gate 待收口

已读取最新宿主run `p44-properties-80690902-6c9b-48ab-98d9-42413ca0788f`原始报告，properties/players/result PASS；两次Java fresh Done/cleanDiagnostics/exit0，私有保护备份、配置保存、生效、Manager重开后同key及三维marker通过，finalStopped/sourceInputsUnchanged与全部finalState=true。未新增Java运行、未commit/push。历史Codex预检BLOCKED保留；真实空名单不等于玩家连接验收，进程内Manager重建不等于断电。下一步Phase4整体独立SolHigh Final Review与最终文档/Gate收口，不进入Phase5。见 [真实验收记录](./P44_REAL_ACCEPTANCE_2026-10-05.md)。

### 2026-10-05 P4.4 真实验收准备 — 宿主预检 BLOCKED

新增fresh UUID的配置/玩家真实验收脚本，Node/PowerShell语法、lint/diff PASS，独立SolHigh PRE-RUN SAFETY REVIEW PASS；绑定/重开后同key/完整终态断言已补。Codex预检run `p44-properties-cddda35f-ab27-423e-9bec-b12fbea98c20` exit1：HOST_PRECONDITION_UNAVAILABLE / HOST_PERFLIB_UNAVAILABLE；Get-Counter PASS，当前会话无法读取Perflib009，HResult -2146233087。未启动Java、未操作配置/原世界、未修系统、未commit/push。需要普通宿主验收，不把环境不可用说成Windows故障，不把946合成基线说成真实PASS。见 [P4.4记录](./P44_REAL_ACCEPTANCE_2026-10-05.md)。

### 2026-10-05 P4.3 配置 UI — 工程切片 PASS

本地 Settings 已接入后端字段规则、差异确认、保护备份保存及 operation 结果核验；202 不冒充成功，不自动启动/重启。独立 Sol High 草稿撤销 P2 已修复；冲突必须成功刷新并重新确认。21 专项 PASS，三宽 HTTP/Chrome SYNTHETIC_PASS，helper/Chrome 关闭、端口释放，无真实 Java。新冻结完整check exit0：contracts6/API832/web108共946 PASS，lint/typecheck/build PASS；独立 Sol High UI CODE/TEST-SOURCE/HARNESS/DOC REVIEW PASS，无未解决P1/P2。P4.3 / Phase 4 未 PASS。跨导航 receipt 不持久是明确限制。未 commit/push。见 [UI 记录](./P43_PROPERTIES_UI_2026-10-05.md)。以下保留历史检查点。

### 2026-10-05 P4.3 API 与启动接线 — 后端工程切片 PASS

收尾额度Gate：五小时剩余8%、周剩余28%，不再开启新大型切片。当前测试和fixture已结束；下次从配置UI/浏览器交互继续，之后fresh isolated Vanilla验收，不重做已通过后端核心。git diff --check exit0；未commit/push。

在已审查切换核心上接入bootstrap物理核验、纯只读JsonOperationStore历史读取、app启动先reconcile后OperationService.initialize，以及配置GET/PATCH/严格contracts。108专项PASS；独立SolHigh CODE/TEST-SOURCE/DOC REVIEW PASS、无未解决P1/P2。新冻结完整check显式exit0，contracts6/API832/Web87共925PASS，lint/typecheck/production build PASS。首轮完整检查因过程中源码变化标INVALIDATED BASELINE且日志保留，不充当最终证据。当前只有Vanilla26.3六字段可改，距离及其他版本只读；202代表accepted，不自动停服或重启。公共API已接，UI/真实JavaGate仍未完成，P4.3/Phase 4整体尚未PASS。Luna只读盘点/机械完整测试，耦合核心单写入者。首次fixture错误码及TS2345失败、纯只读预检修复记录保留。未commit/push、未访问原世界。见 [API/启动记录](./P43_API_STARTUP_2026-10-05.md)；以下是旧冻结检查点，不作为本轮未接线状态。

### 2026-10-05 P4.3 配置切换核心 — IN PROGRESS

未接线后端核心工程检查及独立 Sol High CODE / TEST-SOURCE REVIEW PASS：pinned guard、同卷旧配置保留/安装、提交前后核验、committed 物理确认及严格历史 outcome。89 专项 PASS，包含真实 OperationService 两次重启与合法离线编辑；最终冻结完整 check 显式 exit0，contracts6/API823/Web87 共916 PASS，lint/typecheck/production build PASS。首次核心/fixture 失败及 PowerShell 外层 NativeCommandError exit1 保留，未改写。公共保存 API/UI、bootstrap/app 集成和真实 Java 验收未完成；现有 bootstrap 仍保守拒绝 properties journal，P4.3/Phase 4 尚未 PASS。没有 commit/push、没有访问原世界。详见 [切换核心记录](./P43_PROPERTIES_WRITE_CORE_2026-10-05.md)。

### 2026-10-04 P4 配置事务准备切片 — 工程 Gate PASS

用户授权继续下一高风险内核。新增 properties-write/schema6 的严格 journal、私有 pinned guard、backend-only descriptor bytes reader、配置缺失窗口之前的 bootstrap RECOVERY_REQUIRED 拒绝，并将未确认终态纳入 OperationService recovery gate。最终93专项PASS；私有树隔离P2已修复并获独立SolHigh CODE DELTA PASS。最新冻结check exit0：contracts6/API813/Web87共906PASS，lint/typecheck/build/diff PASS，准备切片工程Gate及独立SolHigh最终PREPARATION GATE SIGNOFF通过，无未解决阻塞发现。历史首次完整运行 exit1（array-world-id assertion）、首次fixture/类型失败及增量前903PASS记录保留。无实际配置切换、配置保存 API、真实 Java 启动；P4.2/P4.3 完整切片及 Phase 4 尚未 PASS。暂时全 API fail-closed 拒绝新 properties journal，不能当作最终恢复 UX。实施范围、首次测试/类型失败及第1次修复证据见 [准备记录](./P43_PROPERTIES_FOUNDATION_2026-10-04.md)。未 commit/push，未触碰原世界。

### 2026-10-04 Phase 4 已授权开始 — P4.0 / P4.1

用户在 Phase 3 Final PASS 后明确要求继续下一步。基于 `39beabc` 创建 `codex/phase-4-players-properties`；Phase 3 PR #1 仍 open/mergeable，main 未改。以下“不进入 Phase 4”是上轮历史停止点，已被本次明确授权解除；Phase 3 验收事实不变。

P4.0 顺序与边界见 [Phase 4 计划](./PHASE4_PLAN.md)。P4.1 实现/合成Gate PASS：受管 Vanilla 固定 RCON `list`与 Players 页面、严格完整名单、unknown/unavailable 区分、opaque ID/uuid=null、admission/recovery/ownership、15秒旧采样门控；冻结完整827PASS、lint/typecheck/build/diffPASS、三档captured Chrome/HTTP合成PASS且helpers/Chrome关闭/端口free、独立SolHigh签核PASS。无玩家写操作/配置写入。历史失败见 [P4.1记录](./P41_PLAYERS_2026-10-04.md)。Phase 4 整体仍 **IN PROGRESS**，真实 Vanilla Gate 尚待本阶段验收，合成 RCON 不冒充真实结果。用户随后要求优先高工作量核心：Properties事务设计独立审查DESIGN PASS，明确bootstrap缺失配置窗口及精确字节patch约束；配置前置核心 reader/精确 patcher/保守 grammar 已实现：44专项PASS，独立SolHigh核心复审PASS；冻结全套867PASS、lint/typecheck/build PASS。两项P2已修复，见 [P4.2核心记录](./P42_PROPERTIES_CORE_2026-10-04.md)。尚未接公共配置API或写入事务，P4.2完整切片未完成。

### 2026-10-04 Phase 3 Final Gate PASS

P3.0–P3.5 切片及整体 Final Gate 均 PASS，不进入 Phase 4。续接重新核验 P3.5 最新真实 PASS 原始报告、12 次 launch 与九份备份/guard 的 360 个文件摘要。独立 Sol High 全阶段 Review 提出的两个 P2（备份源硬链接、operations junction）已修复，28 项专项 PASS；修改后全新 `VITEST_MAX_WORKERS=1 npm.cmd run check` exit0，contracts6/API718/Web82 共 **806 PASS**，lint/typecheck/build PASS；三档 HTTP/Chrome/真实文件事务回归 SYNTHETIC_PASS（明确无新 Java/RCON 实跑），Phase 1 Browser 11/11、Phase 2 只读 Console 1/1 重新 PASS，helpers 退出、端口释放、diff check PASS。独立 Sol High 全阶段技术终态签核 PASS，文档 delta PASS，没有未解决 P1/P2/P3。已有真实 Vanilla/RCON 证据适用理由、历史失败、限制及问题账本见 [Final Gate](./PHASE3_FINAL_GATE_2026-10-04.md)。仅继续安全 Git 提交/feature push/PR 收口，停在 READY TO MERGE；不自动合并 main，不开启下一阶段或新定时任务。

以下按日期保留历史检查点；旧“下一步”和 IN PROGRESS/BLOCKED/NOT RUN 仅描述当时状态，当前状态以本节及 Final Gate 为准。

### 2026-10-04 P3.5真实浏览器验收 PASS

新真实run `p35-browser-441fb968-c099-4892-8560-a58aae9d9fba` PASS；旧run `p35-browser-4c145881-8043-4ca1-9d1d-c231a598e45a` 保持BLOCKED且证据未改写。P3.5 独立精确 warning 分类要求完整 readiness 时序边界、后续 RCON、三维保存、正常退出及端口释放，未知 WARN 继续阻塞。专项 39 PASS；完整 contracts6/API706/Web82 共794 PASS，lint/typecheck/build PASS；独立 Sol High 分类Review PASS；真实run 360/768/1440及全部12次Java启动、shutdown、Restore/Rollback证据通过，最终停服且无recoveryRequired。总项目回归794 PASS、lint/typecheck/build PASS。P3.5真实Gate PASS；Phase3 Final Review/PASS仍待完成，之后再评估Phase4。详见 [修复记录](./P35_WARNING_CLASSIFICATION_FIX_2026-10-04.md)。


更新时间：2026-10-04


## Phase 3 当前检查点

### 2026-10-04 P3.5工具实现检查点（历史，后续真实验收已PASS）

用户确认P3.4提交0a021e0已推同名开发分支、bundle完整，main保持5920f6d；本轮不上传/合并。已完成新的三档真实Browser工具：真实POST备份断响应后同key/body/op查询、A/B/C三维标记区别、停服完整manifest/hash、一次已持久new-installed故障、重启恢复门控、Browser显式Rollback、再次重启及Done/RCON/标记/最终正常停止。仅全新UUID隔离实例，来源只JAR/EULA/config与既有报告，原世界不访问。精确ownedJava/Vite/Chrome清场，独立bounded cleanup/日志上限/原始私有流，ERROR及未知WARN继续阻塞。没有修改产品业务源码或事务语义。

专项52/52 PASS；真实HTTP/Chrome/Backend文件事务的合成三档两轮PASS（明确realAcceptance=NOT_RUN，不冒充Java/RCON）。独立SolHigh CODE/TOOL/TEST-SOURCE及P2 delta Review PASS；最终冻结check exit0：contracts6/API667/Web82共 **755 PASS**，lint/typecheck/build/JS与PS语法/diff PASS。预检run `p35-browser-a2706d2b-0f9c-431f-8814-d6b425c7caa2` exit1：HOST_PRECONDITION_UNAVAILABLE/HOST_PERFLIB_UNAVAILABLE、ItemNotFoundException/HResult -2146233087，当前Codex Perflib009不可见、CPUcounter PASS；只预检一次，serverRoot未创建、无Java/Vite/Chrome启动，无系统修复。普通宿主工具上下文再做一次只读查询仍PathNotFound，未重跑真实测试；不证明用户手动会话或Windows损坏。实际宿主需一次执行新wrapper并返回evidence。该段为历史工具检查点，真实验收后更新见本文件顶部；Phase3 Final仍PENDING。见 [P3.5工具/问题/命令](./P35_BROWSER_ACCEPTANCE_2026-10-04.md) / [独立工具审查](./P35_TOOL_REVIEW_2026-10-04.md)。

### 2026-10-04 P3.4 每日计划 / retention PASS

已实现默认关闭的 IANA 每日计划、日期先持久化 claim、跨重启 / DST / 时钟倒退去重、错过不补跑、root/revision/active/关闭门控；仅明确 allowStop 才停服。默认关闭的并集 retention 保护 pinned、legacy、失败和任意事务/恢复引用；仅停止态运行，新备份私有 owner、全清单校验、外置 durable receipt、有界非递归删除，部分现场跨重启持续显示 inspection-required，不自动续删。

独立 Sol High CODE/TOOL/TEST-SOURCE Review PASS，六项 P2 已闭合；实际 Chrome360/768/1440共3/3 PASS，真实API删除两份旧合成备份保留最新一份，helpers退出/端口释放。最终冻结 `VITEST_MAX_WORKERS=1 npm.cmd run check` exit0：contracts6/API654/Web82共 **742 PASS**，lint/typecheck/production build PASS，git diff --check PASS。首次混合源码check：contracts6/Web82通过，API652通过、1既有Archive测试超时（5秒原时限），整体exit1；保持代码/时限/断言单独复核两分支2/2通过，再完成上述冻结全套，历史失败保留。不调用Astra、不启动Java、不访问原世界、不进入P3.5/Phase4。P3.4 PASS，Phase3仍IN PROGRESS；下一步P3.5独立真实测试世界浏览器备份→修改→恢复→故障→显式回滚和Phase3 Final Review。详见 [P3.4实现与问题账本](./P34_SCHEDULER_RETENTION_2026-10-04.md) / [独立Review](./P34_REVIEW_2026-10-04.md)。用户此前已授权每切片完成后专用GitHub智能体做安全检查/上传，本次在所有Gate通过后执行；源码与运行时证据分离，私有数据不上传。

### 2026-10-04 P3.3 失败上传 / staging 生命周期收尾 PASS

12:24完成：新上传持久化createdAt及identity-bound receiving/failed/validated生命周期；失败/中断保留且计入配额。失败/abandoned24h、validated7d只作为候选；消费、任意终态/非终态journal路径/checkpoint引用、pinned、recovery、身份或元数据不确定全部保留。共享global lease/instance admission，删除前重验root/directory/owner、references、expiry和runtime，复用durable discard receipt及有界非递归删除；partial receipt只允许明确重试。新增本地guarded cleanup API，MCSM_IMPORT_AUTO_CLEANUP默认关闭，显式true仅在新有效上传前执行本实例sweep，无timer/startup扫除。UI显示失败/保留期限/检查及重试信息。

最终冻结源码 `VITEST_MAX_WORKERS=1 npm.cmd run check` exit0，contracts6/API611/Web76共**693 PASS**，lint/typecheck/build PASS；实际Chrome360/768/1440上传/明确丢弃与Import/消费保留**6/6 PASS**，18.7s。捕获的API/Vite helpers全部退出，端口释放，无Minecraft启动或原世界操作。独立SolHigh Review及最终delta PASS，未调用Astra。首次fixture失败、混合源码检查失败、692修复前baseline，以及date-time格式导致的首次Browser6fail均保留，未放宽timeout/断言；首次格式修复后contracts6及Browser6通过，再执行本最终693全套。没有同一问题耗尽三次不同修复。

详见 [生命周期收尾](./P33_STAGING_LIFECYCLE_2026-10-04.md) / [独立Review](./P33_STAGING_LIFECYCLE_REVIEW_2026-10-04.md)。Archive真实PASS不重跑，消费/引用暂存和未知元数据不删除，none重新激活及Windows/E2E边界保留。当前P3.3已知主要切片完成；Phase3仍IN PROGRESS，下一步P3.4计划备份/retention、随后P3.5整体闭环及Final Review。不进入Phase4、不commit/push/PR。

### 2026-10-04 P3.3 World Archive REAL ACCEPTANCE PASS / staging 收尾开始

真实宿主 run `p33-archive-1d0662e9-b2b2-4262-857b-2d60045c0a98`（北京时间11:24–11:25）已只读核验：result/archive=PASS、finalStopped=true。39个文件/9,498,143字节的原始清单、归档和pinned guard逐文件大小/SHA-256一致；三个维度marker region摘要匹配；注册root、归档目录身份、receipt及committed journal一致。Manager重启保留none，Start/Restart实际返回409 NO_ACTIVE_WORLD，无空世界或额外Java启动。报告SHA-256 `d37b2ba46b98cad117860dc5195693476ef56c4fb181f68f5b827f3af18be69e`。结合既有修复后666项回归和独立SolHigh Review，World Archive PASS，保留显式重新激活、Windows fsync及自动E2E teardown限制。

随后11:29 run `p33-archive-0a729596-5834-4331-a50a-f334a80b661a`仍为BLOCKED，保留原报告：Perflib/Get-Counter通过，Minecraft服务发现TLS握手中断产生阻塞WARN，代码ERR_ASSERTION/FINAL_LAUNCH_DIAGNOSTIC_FAILED，发生在Archive前；最终停止。不可将该run改写为PASS，也不推翻此前独立完整PASS。此前Codex预检BLOCKED仅为历史环境记录。

用户授权继续失败上传/staging生命周期收尾。开始时真实额度五小时剩56%、周剩72%，最小56%满足>15% Gate；不调用Astra、不重复已通过真实归档、不进入Phase4、不commit/push。安全清理框架与执行进度另见P33_STAGING_LIFECYCLE_2026-10-04.md。

以下Archive BLOCKED/NOT RUN均为当时的历史检查点，当前状态以本节为准。

### 2026-10-04 P3.3 World Archive IMPLEMENTATION READY / REAL GATE BLOCKED

07:14 一次续接已完成：修复后完整666项及独立Sol High CODE/TOOL Review通过；真实Archive Gate仍BLOCKED/NOT RUN，因此未开始staging或Phase 4。Browser补验前额度快照：五小时剩69%、周剩74%；补验后的最终实查为五小时剩64%、周剩73%，取最小64%，不是额度不足而停。一次性安排已设PAUSED，不创建后续安排；Git保留15个修改文件和14个未跟踪文件，无commit/push。续做需先在健康普通宿主运行隔离Archive验收并核验证据，然后重新检查问题账本和额度Gate。

07:40–07:42 补齐ARC-REVIEW-003修改后的相关Browser Gate：既有Archive E2E隔离合成API，Chrome360/768/1440共3/3 PASS，runner exit0，真实总耗时2.0m。Windows teardown再次挂起，仅核验stdout-owned API/Vite PID2504/2660、node.exe路径与精确启动时间后停止这两个helper；未停止其他Node/worker，不重试或放宽timeout。无源码修改、无Java；666全套不重复。真实Gate仍BLOCKED，staging未开始，上述额度快照与一次安排PAUSED保留。

已实现严格world-ID/name/revision/archive intent/停服确认API、独立归档列表DTO/UI、schema5注册root与world/destination目录身份journal、完整pinned guard、同卷整树rename、persist intent→physical verify→completion、durable none及archiveTransactionId witness。Start/Restart readiness/admission/executor明确NO_ACTIVE_WORLD，包括running Start no-op和Restart停服前拒绝。重启校验所有历史archive/root/guard/receipt；未知committed核验后才确认，非终态/损坏保留全部数据与recoveryRequired，无自动start/rollback/delete。现有Create/Import仍需要active源世界，本切片不添加none激活/归档恢复API。

归档39专项/组件5/Chrome360、768、1440三项PASS；修复前全仓 `npm.cmd run check` 于02:57 exit0：contracts5/API579/Web73共657 PASS，含Archive wrapper11（11/11 PASS），lint/typecheck/build PASS。此前全套646 PASS证据保留。Chrome断言后的Windows helper teardown挂起仅清理本轮身份核验的两个helper，runner最终exit0/3 passed，6.3m真实耗时保留。新helper node --check/PS parser/diff check PASS。独立SolHigh CODE/TOOL Review及P2 delta Review PASS，详见 [独立审查](./P33_ARCHIVE_REVIEW_2026-10-04.md)；writer自检不冒充签核，用户禁用Astra覆盖历史future routing，本轮未调用。

Codex只读preflight run `p33-archive-8e46db7c-561c-4ea7-b3c5-5f9981337eb3` exit1：HOST_PRECONDITION_UNAVAILABLE/HOST_PERFLIB_UNAVAILABLE，ItemNotFoundException/HResult -2146233087，原文 `Cannot find path 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Perflib\009' because it does not exist.` CPU Get-Counter PASS。报告SHA256 `76E429E9129362D48FB3C1892B144AF53A8EBF01878A2C903F49A8DAD3C28952`；没有Java/runtime/world/guard/archive/journal，仅保留新私有报告。当前Codex environment-unavailable/inconclusive，不断言宿主损坏、不修Windows、不重复未变化环境Java。真实Archive BLOCKED/NOT RUN；P3.3/Phase3 IN PROGRESS，既有Import真实PASS不重做。

完整边界、宿主隔离命令、问题与原始错误见 [Archive报告](./P33_ARCHIVE_2026-10-04.md) / [GLOBAL P3.3 ISSUE LEDGER](./P33_GLOBAL_ISSUE_LEDGER_2026-10-04.md)。无commit/push，README保留用户现状。07:34真实额度5h73%、周75%剩余；父任务重新检查Gate再决定staging，writer未进第二阶段/Phase4。07:27 Review修复：旧Restore/Rollback在none时direct plan/admission/executor/swap/start均gate，metadata异常保留recovery，未归档missing-tree rollback不受影响；接受操作确定失败重置归档确认/新key且保留错误，interrupted继续跟踪。独立delta CODE/TOOL PASS、UI7/7 PASS、typecheck PASS；归档46+原Restore59专项105/105 PASS（66.93s，single worker）；最终07:36完整check以VITEST_MAX_WORKERS=1 exit0：contracts5/API586/Web75共666 PASS，lint/typecheck/build/diff check PASS；657为修复前baseline。两个P2均由独立Review及回归闭合。续做：健康普通宿主一次真实Gate→Ledger与额度复核→父任务评估staging；当前安全停止，无重复Codex探针或Java试跑。

### 2026-10-03 P3.3c Real Import Acceptance PASS

真实宿主 run `p33-import-dd5f7bee-e0a0-4920-9dc9-484b0ab66404` 已从结构化报告与 evidence 核验为 **PASS**：result/import/recovery 均 PASS、finalStopped=true、failures=[]。Host preflight（Perflib 10945 项 / Get-Counter）、新隔离 Vanilla 26.3 / Java 25、源/目标世界、API ZIP upload、pinned guard、旧树保留、三维度导入标记哈希、导入后显式启动与 Manager 重启均通过。受控 config-installed 故障触发恢复门控，无自动 retry；显式恢复旧配置/世界引用、保留 8 棵树，再显式启动验证标记通过。4 个受管 launch 均 exit 0、输出管道闭合、无 ERROR/fatal/阻塞或未知 WARN/crash/overflow；1 条精确性能 WARN 在 readiness 证据齐全后分类放行。最终 Manager stopped、无活动操作、恢复门控解除、Java 退出、端口释放，源输入未变。

证据：[验收报告](../.manager/p33-import-dd5f7bee-e0a0-4920-9dc9-484b0ab66404/acceptance-report.json)，SHA-256 `A0E9654D09AEA687424B7B1DA13F3CFAD2CAF2A1CFA913BF732B3AE35BD01B41`；完整范围和历史首次并发 timeout/单 worker 回归结果见 [Harness Review](./P33C_HOST_HARNESS_REVIEW_2026-10-03.md)。修复前 run `p33-import-6a566f55-676b-4019-b674-24673ee9633f` 及其他 BLOCKED 历史均原样保留，未重写。

P3.3c **Real Import Acceptance PASS**，但 Phase 3 尚未完成：P3.3 世界归档尚未实现；P3.4 计划备份与 retention 未实现；P3.5 浏览器端完整备份→修改→恢复→失败→回滚集成验收未完成。故当前不是仅剩 Phase 3 Final Gate，不执行 Phase 3 最终 Review，也不进入 Phase 4。用户要求本轮不使用 Astra；项目主模型未因文档更改。下一步先定义/实现 P3.3 的归档 slice，再按计划推进 P3.4、P3.5 和最终全阶段回归/Review。

以下记录按发生时间保留旧检查点；其中 BLOCKED / NOT RUN / pending 是当时状态，当前状态以本节顶部真实 PASS 记录为准。

### 2026-10-03 P3.3c REAL ACCEPTANCE HARNESS FIX READY（历史检查点）

宿主 run `p33-import-6a566f55-676b-4019-b674-24673ee9633f` 的前置检查和源世界 PASS，目标世界实际启动/RCON/list/世界/双端口具备证据；因一条 3081ms/61 ticks 的性能 WARN 被跨 latest.log/stdout 重复扫描并再次归为未知告警，diagnostics gate BLOCKED，Import/Recovery NOT STARTED，最终停服。原报告及日志保持 BLOCKED/原样。

本轮仅修复 acceptance-only 分类与测试/文档：严格锚定性能警告，结构化摘要完整文本去重并保留来源/occurrence；允许前必须核验完整 managed startup 条件，其他 WARN/ERROR/fatal/overflow 保持阻塞。运行中新捕获和最终关闭后诊断均复核。独立只读 Sol High 发现并复查关闭提前正常退出可沿用历史 readiness 的 P2：永久 prematureExit 标记、明确停服前 owned live child/无提前停止日志核验、最终退出码和管道闭合检查。不改产品、JVM/properties、Windows、原世界，不真实启动、不 commit/push。

完整 npm check 首次 exit 1：已有 Restore 测试超出原 5000ms（其余 API 526 PASS，contracts 5/Web 68 PASS）。保持原 timeout 的第二次单 worker 全套链 exit 0：contracts 5/API 527/Web 68，共 600 PASS，lint/typecheck/build PASS。最后 P2 增量后 203 专项 PASS、lint/两 helper node --check/diff check PASS；完整基线先于该增量，不冒称最终完整 602 已运行。reviewer 独立复审签核代码范围 PASS，历史 6a566 报告 SHA-256 前后相同。见 [工具审查记录](./P33C_HOST_HARNESS_REVIEW_2026-10-03.md)。

本轮达到 **HARNESS FIX READY** 后停止，真实 P3.3c 仍 BLOCKED/IN PROGRESS。下一次必须依 [运行指南](./P33C_HOST_ACCEPTANCE.md) 在宿主普通 64 位 PowerShell 新建 UUID，从源世界到显式恢复全部重验。遵守用户禁用 Astra，不调用或新增 Astra Gate；不进入 P3.4。同一问题连续三次失败即停下并在对话报告问题、错误码、原始错误及下一步。

### 2026-10-03 P3.3c REAL ACCEPTANCE HARNESS READY（历史检查点）

宿主普通 64 位 PowerShell 包装器已就绪：`tests/acceptance/p33c-real-import-acceptance.ps1`，复用 `phase3-import-real.mjs`。本轮仅修改验收工具、合成测试及文档，没有修改产品代码、运行真实 Java、再次探测宿主 Perflib、修复 Windows、访问原世界或执行 commit/push。此前 Codex registry probe 归类为 **environment-unavailable / inconclusive**，不能证明宿主损坏或产品 Import 失败。

工具要求明确隔离恢复授权，创建全新 UUID runtime/private roots，动态选择两个不同 loopback 端口；仅复制此前已验证隔离实例的 JAR/已接受 EULA。生成不同源/目标世界，实际 API 上传 ZIP，校验 pinned guard 和 journal 切换顺序，明确启动、注入既有 config-installed 故障、重启核验与显式恢复，最后正常停服并检查全部进程输出及端口。报告及现场保留；未知结果不自动重试或恢复。

完整回归 **562 PASS**（contracts 5/API 489/Web 68），lint/typecheck/build/diff check PASS。该完整运行先于最后 PowerShell 绝对路径校验修复；修复后 **11/11 专项测试和 lint PASS**，没有冒称完整套件再次执行。独立 **GPT-6.1 Sol / High** 最终增量复核签核 Harness Ready，无剩余具体阻塞；详见 [工具审查记录](./P33C_HOST_HARNESS_REVIEW_2026-10-03.md)。

下一步由用户依 [宿主运行指南](./P33C_HOST_ACCEPTANCE.md) 手动执行并交回脱敏报告/日志。本轮到此停止。**真实 P3.3c 验收 NOT RUN；P3.3c/Phase 3 仍 IN PROGRESS，强制 Import Final Gate pending**。遵守用户禁用 Astra，不调用或用本次 Sol 工具审查替代该 Gate。

### 2026-10-03 P3.3c 实际 Import 接续 — 验证进行中（历史检查点）

已接通 upload ID 导入预检、内容/版本/revision 重验、明确停服授权、pinned pre-import guard、同卷 staging 和 schema 4 独立 Import journal、活动世界切换与显式旧配置恢复。成功保持停服；不自动启动、回滚或清理。消费暂存不可丢弃；journal 引用在消费标记缺失时仍保护目录。早期中断缺少已验证 guard/配置副本时保留人工恢复锁。

完整回归 contracts 5/API 479/Web 68 共 **552 PASS**，lint/typecheck/build 和 diff check PASS。Chrome 360/768/1440 上传/丢弃与实际合成 Import 共 **6/6 PASS**；首次运行首 Chrome 进程在测试开始前退出，其余 5/6 PASS，重复运行全部通过，保留首次失败记录。合成测试不启动 Java。

独立 GPT-6.1 Sol / High 接续审查未发现具体事务核心阻塞，发现确定 4xx 拒绝后沿用失效 UI 确认的 P2；已重置相应计划与确认，并补断言。修复后 Action/Worlds 18 项、lint、Web typecheck PASS，正在等待独立复查；此前两项 UI P2（重复预检确认继承、消费列表不刷新）已修复并有浏览器回归。最新完整回归先于最后这一局部 UI 修复，不冒称全套再次执行。

独立 Sol High 已复查关闭该 P2，签核所审实现范围 PASS；详见 [Import 审查记录](./P33C_IMPORT_REVIEW_2026-10-03.md)。下一步：真实隔离 Vanilla 导入/明确启动/失败恢复验收与报告。用户禁止 Astra，未调用或替代强制 Import Final Gate；**P3.3c / Phase 3 仍 IN PROGRESS，Final Gate pending**。没有访问原世界、commit 或 push。

运行前沙箱外只读 Perflib 009 Counter 查询仍返回实际 `ERROR: The parameter is incorrect.` / exit 1，因此本轮没有重复从该已知异常环境启动 Java。真实 Import 验收 **BLOCKED / NOT RUN**；准备独立审查的新隔离 opt-in 脚本供此前正常的用户交互式 PowerShell 执行。该结果不代表用户普通环境也失败；详见 [Import 验收记录](./ACCEPTANCE_P33C_2026-10-03.md)。

按用户最多三次要求，原生 64 位 reg、cmd 与 .NET Registry64 只读方式均未成功；已停止环境尝试。第二次属于命令语法/编码错误，第三次目标 key 返回 null 后抛出诊断异常，不能据此断言 Windows 注册表损坏或需要管理员权限。真实脚本安全清理复查已通过，但最终所有进程输出管道关闭后的告警重分类仍在补一项 P2；修复复查完成前不将该脚本视为可执行验收交付。

### 2026-10-02 P3.3c 暂存生命周期切片 PASS / 整体 IN PROGRESS

已完成当前实例暂存列表、全局配额、明确丢弃 API/UI，以及注册根目录和暂存目录的 durable identity 绑定。缺少身份的历史上传保持人工检查；私有目录树先完整验证，再逐文件/目录非递归删除。丢弃前原子发布并同步树外身份凭证，最终目录失败后重开管理器可检查并明确重试，不自动恢复或删除。

独立 GPT-6.1 Sol / High Review 发现并复查关闭两项 P2（owner 删除后 rmdir 失败失去归属、非原子凭证/重试跳过同步），最终签核本切片 PASS。未调用 Astra。contracts 5/API 432/Web 59 共 **496 PASS**；lint/typecheck/build/diff check PASS；Chrome 360/768/1440 上传、列表、确认丢弃与配额归零 3/3 PASS。范围、失败记录及平台边界见 [暂存生命周期审查](./P33C_STAGING_REVIEW_2026-10-02.md)。只使用合成测试目录，没有 Java 启动、原世界操作、commit/push。

下一步：实际 Import 的版本/摘要/世界 revision 重验、停服授权、pinned guard、同卷切换 journal、重启核验和显式恢复、确认 UI，再完成隔离真实验收。**P3.3c / Phase 3 仍 IN PROGRESS，完整 Import Final Gate pending**；用户已禁用 Astra，不自行替换关卡或调用该模型。

### 2026-10-02 P3.3c 上传与校验切片 PASS / 整体 IN PROGRESS

用户要求停止使用 GPT-6 Astra 后开始下一步。本轮未调用 Astra；独立 GPT-6.1 Sol / High 只读审查者对上传切片最终签核 PASS，不能替代完整 Import Gate。已接通原始 ZIP 流上传 API、共享公开 contracts、私有随机 staging、接收字节/60 秒超时、全局三槽配额与实例锁，以及 Worlds 点击/拖拽上传与“尚未导入”结果。失败/中断保留且计入配额；没有世界切换或 Java 启动，用户原世界未访问。

最终 contracts 5/API 419/Web 56 共 **480 项 PASS**；lint/typecheck/build/diff check PASS。API 单 worker 全套通过，保留默认并行首次三项旧事务测试超时的 FAIL，不改阈值。实际合成 local API + Chrome 360/768/1440 上传 3/3 PASS；浏览器发现 UUID 格式注册不一致，修复为共享正则并补回归后重验 PASS。独立 Review 与准确范围见 [P3.3c 上传审查报告](./P33C_UPLOAD_REVIEW_2026-10-02.md)。

下一切片：暂存列表/明确丢弃生命周期、消费时 durable 根身份和摘要重验，再接入保护快照与同卷 journal 导入事务、确认 UI、故障/真实隔离验收。**P3.3c 尚未完成，Final Gate pending**；Astra 已被用户停用，不能自行调用或替换必需 Gate。P3.3 / Phase 3 仍 IN PROGRESS，没有 commit/push，保留全部既有改动。

### 2026-10-02 独立最终 Gate — P3.2 / P3.3b PASSED

GPT-6 Astra / High 独立只读 Reviewer 已正式签核 **P3.2 PASS、P3.3b PASS**，无剩余阻塞。重新核对 Restore/Rollback/创建及恢复门控源码，直接核验交互式真实报告、6 次 launch 输出、5 份日志、root-bound journal，独立重算 source 和两份 guard 的各 41/41 文件及 manifest 摘要。明确分类保留 Java 25 的八行 JVM 兼容性 WARNING，并未隐藏告警；未出现此前 Perflib ERROR。签核范围、Windows fsync / 受控异常限制及 Codex 执行环境差异详见 [最终独立 Review](./P32_P33B_FINAL_REVIEW_2026-10-02.md)。

此前真实 PASS、460 项完整 check 和有效浏览器证据与本次独立安全签核共同完成 P3.2 / P3.3b 的关卡。审查者未运行 Java 或修改文件，主任务仅同步文档，无 commit / push，原有工作保留。P3.3 / Phase 3 整体仍 IN PROGRESS。下一步 **P3.3c：受限 ZIP 上传与导入**，接入已有 helper 的上传边界、staging 生命周期、保护/切换事务、UI 与验收；归档和调度/retention 仍为后续切片，本轮未提前实现。

### 2026-10-02 最终独立 Gate 收口进行中

用户要求下一步后，启动一名 GPT-6 Astra / High 只读审查者，检查 P3.2 / P3.3b 的最新真实验收与安全闭环；没有新功能实现、Java 启动或 Git 上传。此前“0 subagent / 暂不跑 Astra”适用于已结束的真实验收轮，本轮是单独的既定独立 Gate 收口。

Reviewer 首先指出证据措辞需要精确：Minecraft 日志 ERROR/WARN 为零，但完整 stderr 存在 Java 25 的 JNA native-access 与 JOML Unsafe 弃用 WARNING。原始输出已保留，Acceptance Report 已分类说明其非阻塞依据，不宣称所有 warning 不存在、不屏蔽 JVM 告警。等待独立结论；P3.2 / P3.3b 的真实验收 PASS 保留，最终独立 Gate 暂仍 PENDING。

### 2026-10-02 交互式普通权限真实验收 — P3.2 / P3.3b 真实 PASS

用户在已验证非管理员且 Perflib 009 可读的普通 PowerShell 中执行同一份 existing-real 脚本，runId `reaccept-b7e1e9b3-372a-4be2-af1d-08a11e179e7b`。主任务核对私有原始 JSON、5 份启动日志、6 次 Java stdout/stderr、相关 journal、guard、活动世界状态与 PID 退出：全部启动输出有新 Done/RCON、无 ERROR/WARN；RCON list / TCP / 世界加载成功。Restore 三维度 marker 恢复、pinned pre-restore guard、after:rename-old 中断、重开 Manager 门控、明确 rollback 逐文件一致和 gold marker、journal 收敛及恢复锁解除都 PASS。P3.3b 新世界 accept-1e179e7b / Seed 987654321、明确启动、旧树不变及 Manager 重启 PASS。finalStopped=true，全部 6 个测试进程均已退出；原世界未被操作。

验收后再次运行全仓 `npm.cmd run check`，exit 0：contracts 4/API 403/web 53 共 460 项；lint/typecheck/build PASS。此前浏览器 11+3 项与真实 360px 验收仍有效，本轮没有 UI / 核心 transaction / restore 代码变更，不重复无变化 E2E。报告已更新为真实验收 PASS，并保留此前 BLOCKED 的历史记录：[Acceptance Report](./ACCEPTANCE_P32_P33B_2026-10-02.md)。

本轮 0 subagent、没有新 Astra Review、没有 commit/push。既有独立源码 Review 署名保留；原始干净启动验收缺口已补齐，P3.2 / P3.3b **真实验收 PASS**。既定最终独立 Gate 的收口仍 **PENDING**（用户暂不再跑 Astra），不能以主任务核对冒称新的独立签核；尚不将整个 Phase 3 或 P3.3 标 DONE，不进入 ZIP 导入/归档。Codex 执行环境与用户普通交互式环境的差异仍未定位，不据此承诺 Codex 内自动真实测试已恢复。

### 2026-10-02 普通交互式 PowerShell 验证 — Codex 执行环境差异待定位

用户明确贴出普通 PowerShell `IsAdministrator=False` 且 `CounterQueryExit=0`。此前 Codex 的沙箱外验收进程同为非管理员但名称表查询 exit 1，因此不能继续将问题概括为 Windows 全机未修复或普通用户必然无权限；具体执行环境/token 差异尚未证明。无需再重复 lodctr 修复。

准备在该已验证普通窗口运行现有 `tests/acceptance/phase3-existing-real.mjs`，仍由 Manager 启动原先已确认的 runtime/p33-create-8b216c11-3aab-46e6-88aa-de2b6eb6892e 隔离实例、使用已授权端口 1610/1611，保留所有 transaction/restore/rollback 门控。调整验收证据采集顺序：记录 TCP、RCON list、世界加载后仍拒绝 ERROR / 待调查 WARN，不以收集证据替代日志 Gate；未修改业务源码。没有从 Codex 重复启动同一失败环境。等待该交互会话实际报告，P3.2 / P3.3b 仍 BLOCKED，0 subagent，无 commit/push。

### 2026-10-02 现有隔离实例重新验收 — 启动日志 BLOCKED

用户授权普通权限下现有隔离 Vanilla 26.3 / Java 25 的完整验收，0 subagent、不再跑 Astra、不 commit/push。写操作前验证并打印 runtime/p33-create-8b216c11-3aab-46e6-88aa-de2b6eb6892e canonical path、配置归属、历史隔离身份及 stopped/none。手动 Java PID 24392 占用标准端口；用户明确批准使用隔离已有端口 1610/1611，未操作该手动进程。

Manager 启动 operation succeeded、PID 26480 存活，20:49:01 出现新的 Done 与 RCON 127.0.0.1:1611；但 20:48:52 的实际 Perflib 009 ERROR / Win32Exception 参数错误仍存在，并有 4 条 OSHI WARN。本轮普通权限、沙箱之外 Perflib 009 查询仍失败而 CPU Get-Counter 成功，不能据此认定名称表已恢复。严格启动验收在日志检查处停止，未执行 RCON list、Restore、故障注入、Rollback 或 P3.3b 新世界步骤；不得冒充 PASS。通过 Manager 正常停止，最终 stopped/none、PID 26480 已不存在，exit 0。

完整 check 退出码 0，contracts 4/API 403/web 53 共 460 项；lint/typecheck/build PASS；Chrome 基础 E2E 11/11、world-set export E2E 3/3 PASS。只新增现有实例验收脚本和 Acceptance Report、更新本进度，没有修改业务源码或 transaction/restore semantics。详见 [Acceptance Report](./ACCEPTANCE_P32_P33B_2026-10-02.md)，原始证据保存在忽略目录 `.manager/p33-create-8b216c11-3aab-46e6-88aa-de2b6eb6892e/reaccept-ac4275d2-3cfb-4859-b9f2-a4962f066efe/`。P3.2、P3.3b 最终验收仍 BLOCKED。

### 2026-10-02 用户手动重建后只读核验 — 仍 BLOCKED

用户贴出手动执行 `C:\Windows\System32\lodctr.exe /R` 的乱码 Info 输出。随后在普通权限、沙箱之外复查 64-bit Perflib 009、0804、CurrentLanguage 的 Counter，仍为参数错误 / exit 1；PerfOS Enabled。不能凭 Info 或控制台当前目录认定修复成功或已取得管理员权限。未再次重建、未执行 SysWOW64 / WMI 同步或重启服务，也未重复无变化环境的真实验收。下一项为在用户同一个 PowerShell 中只读确认管理员身份及 009 Counter 查询结果，再决定额外主机写操作；P3.2 / P3.3b 最终启动 Gate 仍 BLOCKED。

### 2026-10-02 启动环境后续复查 — 等待主机写操作授权

用户要求继续下一步后，只读复查普通权限、沙箱之外的 Perflib 名称表：009、0804、CurrentLanguage 的 64-bit Counter 查询仍均为参数错误 / exit 1。WMI Win32_OperatingSystem 正常，Windows 11 build 26200；PerfOS Enabled。因此不能只归因于沙箱，也未证明单一根因。没有重复未变化环境的真实验收，没有改注册表或系统服务。

已重新保存当前计数器只读导出及系统备份副本到忽略目录 `.manager/perflib-followup-20261002-163441/`，确认输出、大小和 SHA-256。具体管理员 64-bit 重建、逐步验证与回退边界见 [PERFLIB_REPAIR_PLAN.md](./PERFLIB_REPAIR_PLAN.md)。当前停在执行 `C:\Windows\System32\lodctr.exe /R` 前：这是全机注册设置修改，现有“允许智能体和真实服务器测试”不包含此主机操作授权；等待用户明确批准。未进行自动 SysWOW64 / WMI 重同步或服务重启。

本轮仅诊断、备份和修复方案文档，无产品源码改动，不重复 460 项测试；没有 commit / push。P3.2 / P3.3b 最终启动 Gate 保持 BLOCKED，ZIP 导入与归档尚未接入。

### 2026-10-02 P3.3b 实际创建 — 功能 PASS / 最终启动 Gate BLOCKED

用户明确授权本轮使用智能体和真实服务器。主任务作为唯一耦合事务写入者，独立 Sol High 智能体负责测试与只读复审；另一名 Sol High 只写隔离 ZIP 模块及其测试，Astra High 承担 crash-recovery / 数据保护 Gate。未改变账户或主任务模型设置，未创建提交、推送或改动用户原世界。

已交付严格 `POST /servers/:id/worlds`、创建确认 UI、幂等网络断线/刷新重试、共享实例锁、停服授权、pinned world-set guard、私有配置副本、原子世界名/Seed 更新、pending-generation 和 schema-3 journal 根目录绑定。保留旧世界全树；完成后不自动启动或回滚。管理器重启对不确定 committed 做磁盘/guard/配置/进程核验，未完成事务保持人工恢复锁。接口 readiness 和备份 scope 标签与实际功能对齐。Vanilla 26.3 在真实隔离存档中把 Seed 移到 `data/minecraft/world_gen_settings.dat` 的 `data.seed`；已加入有界精确读取，缺失/损坏不冒充配置值。

Review 发现并修复：worldChange journal 序列化遗漏、可用状态/备份标签与缓存不一致、部分 app wiring 漏扫 durable journal、重复 operation journal 的所有权恢复门控，以及已有 restore-owned 原因不能掩盖重复所有权原因。最后一项使用真实 journal 回归：前一 owner 已有 active restore 时仍拒绝恢复 admission；解决其 owned 原因后仍保持重复所有权锁。Sol High 独立最终复审 PASS，Astra High 源码安全审查 PASS；不以主任务自检替代独立签核。

最终 `npm.cmd run check` 退出码 0：contracts 4、API 403、web 53，共 **460** 项测试；lint、typecheck、生产 build 全通过。创建专项 40 项、前端计划/创建 5 项；ZIP 模块 77 项（尚未集成上传）。最后 `git diff --check` 通过。最初两次真实脚本失败分别是验收脚本读取错误 DTO 字段及实际 Seed 布局未支持，均保留失败记录；最后修复与真实重验后才取得以下功能 PASS。

真实报告：忽略目录 `.manager/p33-create-8b216c11-3aab-46e6-88aa-de2b6eb6892e/acceptance-report.json`；脚本 `tests/acceptance/phase3-create-real.mjs` 每次只复制注册 JAR 和已接受 EULA 到全新隔离目录。Vanilla 26.3 / Java 25、360px Chrome 确认/布局、三维度旧树逐文件保留、pinned guard、重开管理器 pending、明确 start 后实际新 Seed `987654321` 和版本全部 PASS；最终 stopped/none，原 JAR/EULA 摘要不变，未读取或写入用户原世界。实际启动仍有 `Unable to locate English counter names in registry Perflib 009` ERROR，报告明确 `creationSemantics=PASS`、`cleanStartupGate=BLOCKED`、整体 `result=BLOCKED`。Astra High 最终验收 Gate 仍 BLOCKED，不能标为 P3.3b 完整完成；不屏蔽 ERROR、不修改注册表。

P3.3c 仅完成受限 ZIP staging 校验基础：77 项测试通过，先正向布局检查再构建路径前缀，含 10,000 个深路径目录的内存放大回归。上传 API、Import 事务/UI、归档、Import 独立 Gate 均未实现。当前待办：完成无 ERROR 的真实启动 Gate；在允许推进后接入 ZIP 导入与归档。P3.2 仍 BLOCKED/PENDING，Phase 3 / P3.3 仍 IN PROGRESS；先前未提交改动全部保留。

### 2026-10-02 用户授权暂跳 P3.2，P3.3a 新世界计划 — PASSED

用户明确要求先跳过 P3.2 进行 P3.3；这是开发顺序例外，P3.2 / Astra High Final Gate 仍 BLOCKED/PENDING，不能标为完成或用于 Phase 3 最终通过。按切片开始 P3.3，已交付只读新世界计划：`POST /api/v1/servers/:serverId/worlds/create-plan`、严格共享 contracts、Worlds 页面名称/Seed 输入与计划结果。后端验证本地 Vanilla、已确认目标版本、安全名称、已有文件/目录冲突（不区分大小写）、signed int64 Seed、恢复门控和受管进程状态；返回现世界 revision 与明确停服需求，不返回本地路径或秘密。前端依据 capabilities 展示功能，编辑输入或切换实例后清除旧计划，明确提示计划不等于世界已创建。

单一主任务写入；GPT-6.1 Sol / High 独立只读 Review 初次发现 P2：AJV 类型转换会把已经损失精度的数字 Seed 接受成字符串。现已在 preValidation 拒绝所有非字符串/数组输入和额外字段，新增五项 HTTP 回归；独立复审及最后样式/能力显示复查均 PASS。首次全仓 check 因新增测试 fixture 缺少 subscribe 方法失败，已补齐 fixture，未掩盖失败。最终 `npm.cmd run check` 退出码 0：contracts 4、API 283、web 50，共 337 项测试；lint、typecheck、生产 build 全通过，`git diff --check` 通过。专项 API 37 / UI 2 项通过。本切片没有真实 Minecraft 或浏览器验收，也不替代后续 P3.3 Final Security Gate。

P3.3 整体仍 IN PROGRESS；本轮没有实际创建世界、上传 ZIP、归档世界、修改服务器配置或启动/停止用户服务器。下一切片是实际创建：明确确认/停服授权、保护当前世界、原子配置和 active-state 提交、pending-generation、实例锁内重验及中断恢复；随后受限 ZIP staging 导入与活动世界归档。每个写功能须保留事务/安全 Gate，最终需 Astra Medium 或按数据损失风险升级 High。没有 commit / push，原有 P3.2 未提交改动保留。

### 2026-10-02 Perflib 只读诊断与修复准备 — BLOCKED

用户要求继续测试后，普通用户权限下 `lodctr /q` 返回 0，PerfOS / PerfProc 已启用，`Get-Counter -ListSet *` 可列出 179 组计数器，WMI 系统运行时间可读；但直接 `reg query .../Perflib/{009,0804,CurrentLanguage} /v Counter` 都失败，009 查询报告“参数错误”，与实际 Java 错误一致。这不是已证明的全系统计数器缺失；之前 PowerShell 路径不可读也不能单独证明键被删除。

已把系统 `PerfStringBackup.INI` 复制到忽略目录 `.manager/perflib-diagnostic-20261002/PerfStringBackup.before.ini`（1,849,730 bytes），并用只导出的 `lodctr /s` 保存 `counters.before.ini`（1,880,276 bytes，退出码 0）。系统备份含 0804 / 011 / 009 三个语言段；摘要和诊断结果写入同目录 `diagnostic-report.json`。未改变主机设置、未重启系统服务、未重复同环境真实验收或改动用户世界。下一步候选为经明确授权后在管理员权限下重建 64-bit 计数器，复核名称表后才重验；不能假定该修复必然成功。P3.2 Gate 仍 BLOCKED/PENDING。

### 2026-10-02 06:00 单次定时验收 — BLOCKED

先完成只读环境诊断：没有项目测试或 Java 进程运行；已有 Node 进程属于 Codex 工具。沙箱内 WMI 查询返回 HRESULT 80041003；普通用户权限下 Win32_Process / Win32_OperatingSystem 查询正常、Winmgmt running，但 Perflib 009 / CurrentLanguage Counter 仍无法读取。未修改注册表或主机设置，未屏蔽 ERROR。

基于权限差异，在普通用户权限下运行已有脚本，创建全新隔离实例 `p32-real-9f238584-5280-44ba-984b-2c1421055219`。只复制原实例 JAR / 已接受 EULA，不访问原世界。三维度准备、360px 浏览器离线恢复及显式回滚通过；恢复后显式启动仍产生实际 Perflib ERROR / Win32Exception 参数错误（0x80070057），本次启动日志不再包含先前 WMI 访问拒绝。原验收报告如实为 FAIL，不能将问题全归因于沙箱。

补充验收如实为 BLOCKED：实际 ERROR 阻止提交并保留恢复门控、优雅停服；pinned guard 保留，显式离线回滚逐文件哈希一致；受控 rename 中断后重开管理器、普通 start 被阻止、显式回滚解除门控均通过。两份报告位于忽略目录 `.manager/p32-real-9f238584-5280-44ba-984b-2c1421055219/{acceptance-report,launch-error-evidence}.json`，最终状态 stopped，已确认没有 Java 进程残留。无产品源码变更，没有重复全套 check，也没有新增独立 Review 签核；P3.2 / Astra High Final Gate 仍 BLOCKED/PENDING，不进入 P3.3，没有 commit / push。本次定时检查结束；后续需经授权诊断/修复主机计数器或在健康环境重新验收，不能仅重复相同环境测试。

### 2026-10-02 用户启动服务器只读检查

用户随后表示真实服务器已启动并要求测试。只读进程检查确认 PID 18404 使用已登记的 Vanilla 26.3 配置和 Java 25，监听本机 Minecraft 25565 / RCON 25575；配置根目录仍是用户给出的真实服务器目录。项目管理器 API 当前未运行，该 JVM 并非本次管理器启动。通过本地 RCON 成功认证并执行只读 `list`，返回 0 / 20 玩家；RCON 密码只在本机内存读取，没有输出。未发送改变世界的命令、未停服、未运行恢复或回滚；用户世界未改动。此结果只证明服务器与 RCON 可达，不构成 P3.2 恢复/回滚验收，也不解除 Perflib 阻塞。

### 2026-10-01 P3.1 最终复审 — PASSED

按用户授权执行两次独立只读 Review：GPT-6.1 Sol / High 对 P3.1 修复、导出和下载实现复审 PASS；GPT-6 Astra / Medium P3.1 Final Gate PASS。两位 Reviewer 均确认此前两个 P1 已修复，没有发现阻塞 P3.1 的新问题。独立真实 Vanilla 26.3 / Java 25 测试世界验收及真实浏览器下载报告已核对为 PASS，覆盖 Overworld / Nether / End、manifest 与 ZIP 摘要、server-snapshot 拒绝、管理器重启后持久性及 360px 实际页面下载。具体范围和限制见 Review 报告及上文真实验收记录。

本次复审只读，没有重跑测试或重新启动 Minecraft。过去的全仓 check、lint、typecheck、build 和专项测试结果仍是原有执行记录，不标作本次重跑。边界说明：无法保证抵御拥有相同 OS 写权限的进程在校验后原地改写下载文件；秘密扫描也不覆盖任意 NBT / region 二进制内容。Review 确认二者属于已记录的本地信任边界限制，不阻塞本 Gate。

Phase 3 的 P3.1 已通过既定实现、测试、真实世界验收与独立 Review Gate。P3.2 Restore / Explicit Rollback 已完成主要实现与单元/集成测试，但仍为 IN PROGRESS：Sol High 独立实现复审通过；Astra High 首审发现两项 P1，已补绑定注册根目录身份及 committed terminal 的物理 reconciliation；后续只读检查未发现新代码阻塞，但 final Gate 因真实 happy-path acceptance 尚未通过而保持 BLOCKED/PENDING。最新全仓 `npm.cmd run check` 经主任务重跑通过：contracts 4、API 246、web 48，共 298 项；lint、typecheck、build 通过，`git diff --check` 通过。新事务绑定注册根目录身份；未确认终态必须物理 reconciliation 后才能报告成功；旧 journal 缺少绑定时保持恢复锁。

历史隔离 Vanilla 26.3 / Java 25.0.4.1 验收 `.manager/p32-real-8e1118bf-4d50-4b6d-8c28-67acf70c3080/acceptance-report.json` 和补充证据均发生在最终 rootIdentity / terminal reconciliation P1 修复之前，不作为最终代码验收；旧 report 中的 transaction journal 没有 root binding。

2026-10-02 已针对最终代码以全新隔离目录 `.manager/p32-real-11742bf7-1f08-4d76-bc57-cecbb4a9492c/` 重验。恢复、三维度世界文件和 360px 浏览器显式恢复/回滚 PASS；显式启动因真实 Vanilla 26.3 / Java 25.0.4.1 Perflib 009 ERROR（并伴 WMI HRESULT 80041003）被 fail-closed 拒绝，原报告如实为 FAIL。补充验收报告如实为 BLOCKED，但确认错误后优雅停服、pinned guard、显式离线回滚、同卷 rename 中断后 manager restart、普通 start 被阻止及显式回滚解除锁均通过；新 run 的六份 restore/rollback journal 均含 rootIdentity，最终 Minecraft 状态 stopped。该受控异常注入不证明 OS kill/断电耐久性。不得忽略 ERROR 或修改主机注册表。成功启动 happy path 及 Astra High Final Gate 仍未通过，P3.2 不得标 DONE。
### 2026-10-01 接续 — P3.1 真实验收与一致性修复

用户要求停止使用子智能体，后续没有派发或续用任何智能体。P3.1 整体独立只读 Review 已于本轮执行并发现两项 P1：运行时预检与正式备份之间的实例状态发生变化时，可能把 `unknown` 当成 stopped 复制活动世界；备份复制 / 验证失败后仍可能自动启动。现已加入共享严格状态校验、停服后与复制前双重核验；failure path 保留 stopped + recovery-required journal，不自动启动。新增状态变化、运行实例未停成、复制前变 unknown、运行实例未授权及失败 journal 留存测试。人工交接时定向 API 两个文件 44 项通过。新增 Nether / End 维度文件的离线服务测试。

真实验收首次发现 Vanilla 26.3 实际写入 `dimensions/minecraft/{overworld,the_nether,the_end}` 和 `data/minecraft/*.dat`，原有导出白名单不包含本地验证出的这些结构，已用正向精确结构规则增加支持，并为实际维度 region、namespaced saved data 与 `players/data/*.dat` 增加专项测试。另有两次验收运行因验收脚本对旧版 DIM-1/DIM1 假设及二进制 HTTP 响应的 JSON 读取假设而未通过；均修复后以全新隔离世界重跑，成功报告为 **PASS**。

成功报告位于忽略的本地运行时目录 `.manager/p31-real-f4f4c812-aeaa-4442-8778-ad3b9baa887a/acceptance-report.json`。真实 Vanilla 26.3 / Java 25.0.4.1 由管理器启动，测试使用新建独立世界，未访问原世界目录。验证了：运行中未授权备份被拒绝且服务器继续运行；授权后管理器停服并校验 manifest 中 38 个文件（包含 Overworld / Nether / End），同幂等键重试复用操作，随后重启；ZIP 在独立解析器内逐条对 manifest 校验、SHA-256 及响应头一致，未包含 RCON sentinel；修改活动测试世界不更改既有备份或导出；停服实例备份后仍停服；server-snapshot 导出和下载为 403；重启管理器后备份、操作状态及导出仍有效；源服务端 JAR 和 EULA 哈希不变。管理器最后确认 stopped。报告含服务器私密测试路径，仅留在被忽略的 `.manager`。

最终产品代码全仓 `npm.cmd run check` 退出码 0：contracts 4、API 186、web 39；lint、TypeScript、构建全部通过。`git diff --check` 通过。Astra High 首次整体审查找出的两项 P1 已修复并有针对性回归；因用户明确要求停止使用智能体，本轮不安排独立 Astra 复审，**P3.1 整体 Review Gate 仍待独立签核**。

在第一份 PASS 证据（API注入真实 Minecraft）基础上，修正 Vite 根目录后，再次全新运行真实隔离实例及真实 Chrome 测试。最终 PASS 报告位于 `.manager/p31-real-a2b43d35-d6cc-4209-972a-ea21392f39a5/acceptance-report.json`，除上述真实 API 验证，还通过 360px 浏览器 Backups 页面为真实 26.3 测试世界创建 world-set 导出、自动下载 ZIP，逐文件哈希匹配，且页面无运行时错误、没有水平溢出。两次浏览器初试分别遇到 Playwright headless 无已安装二进制（切换为项目既有 Chrome channel）及 Vite 根目录配置错误，均在最后 PASS 运行前修复。浏览器 API / Vite / Java 进程均在脚本结束时收尾，报告确认 Minecraft stopped。原用户世界未被读取。

（截至下方 P3.1 Final Gate 通过前的历史状态。）Phase 3 / P3.1 当时保持 IN PROGRESS，不能进入 P3.2，原因仅为独立整体复审仍待完成。按本次未来调度迁移，P3.1 Final Gate 默认 Astra Medium；若复审范围出现高后果数据损失、durability / crash recovery 等风险，按 CODEX_MODEL_ROUTING 升级 High 并记录依据。此前 Astra High 首审与 P1 发现仍为历史事实，没有补签修复后的版本。后续必须在用户仍授权的情况下，由非主写入者只读复审本轮 P1 修复；用户已要求不使用智能体，本次不得擅自再启动智能体。没有提交或推送。

P3.0 事务基础与只读 Vanilla Worlds 盘点已完成并通过 GPT-6 Astra Review。`npm.cmd run check` 全部通过：contracts 4 项、API 141 项、web 29 项测试，以及 lint、TypeScript 检查和生产构建。Review 确认同实例命令、启停与独占写任务互斥；journal 和活动世界身份持久化在管理器私有目录；Worlds GET 不修改服务器目录；状态不一致或持久化失败时会进入恢复门控。当前 `worlds` feature 仍标记为未实现，因为 P3.1–P3.5 的备份、恢复、世界管理 UI 与验收尚未完成。

P3.1a 手动备份核心已通过 GPT-6 Astra Review，代码已在 `c2bbc33` 本地提交。交付包含停服一致性的 Vanilla world-set / 私有 server-snapshot、manifest 校验、停服前空间估算、逐文件 fsync、完整递归目录链同步（Windows 对 Node 不支持的目录 fsync 错误按事务 journal 相同的平台限制处理）、备份列表、同 payload / 同幂等键恢复重试与 24 小时期限、明确拒绝后的 pending 清理、操作轮询、真实 readiness 与 Worlds / Backups 首版页面。世界版本从 level.dat 探测，不可确认时返回 null。最新全仓 `npm.cmd run check` 通过：contracts 4、API 149、web 34，lint、类型检查和三项生产构建均通过。Playwright E2E 本轮未能启动：取得 loopback 权限后，runner 子进程因 `uv_os_get_passwd returned ENOMEM` 在 web server 启动前退出；不得将此记作 E2E 通过。P3.1a 交付时受限 world-set 下载与秘密扫描尚未实现，单列为 P3.1b；当前进展见下方切片记录。真实独立测试世界验收也尚未执行。此 worktree 没有配置 Git remote，不能 push 或建 PR。

### P3.1b — Secure World-set Export and Download（切片 Review 已通过）

2026-10-01 续接 Review：实际调用 GPT-6 Astra / Medium 独立只读审查及复审，P3.1b 签核 PASS。首次审查发现 P1：stats / advancements 白名单允许 `.JSON` / `.Json`，但生成与下载复核使用大小写敏感判断，导致秘密扫描被跳过；现两处统一为大小写无关 JSON 扩展名检查，新增初次生成、伪造匹配 CRC / manifest / artifact 摘要的缓存下载与复用回归。P2 下载诊断缺口已补“重新校验并下载”，新幂等键通过既有 operation 重新校验，失败显示原因并移除下载链接。Ready 明确表示导出已校验；浏览器原生下载的传输结果仍由浏览器下载列表确认，页面不声明下载完成。缓存损坏安全拒绝，不自动修复缓存。

修复后完整 `npm.cmd run check` 退出码 0：contracts 4、API 172、web 39；lint、typecheck、build 全通过。导出 API 专项 23 项与页面专项 9 项通过。专用隔离浏览器测试 360 / 768 / 1440 三档断言通过，新增重新校验后的二次下载与原 ZIP 字节一致检查；该测试仍只使用合成世界，不替代真实 Minecraft 验收。Astra 查看过三档截图；本轮仅主任务写入修复，一名 Astra 子任务只读审查，无 commit / push、无真实服务器操作。

专用浏览器测试最终退出码 0（3 passed）；Windows runner 收尾再次等待其自启服务进程，已核实进程命令行后仅关闭本轮合成测试 API / Vite，未操作真实 Minecraft。新增 E2E 重试断言后 lint 再次通过。

本切片 Review 与实现已完成；以下候选版本记录保留作为历史。下一步是 P3.1 整体 Review 和独立真实测试世界验收，两项仍待完成，Phase 3 / P3.1 保持 IN PROGRESS，不进入 P3.2 Restore / Explicit Rollback。

2026-10-01 已实现候选版本：从 P3.1a 不可变备份读取并验证 manifest，正向 allowlist 校验 Vanilla 世界文件、检查 payload 清单与目录的完整对应关系，拒绝 traversal、Windows ADS / 保留名、symlink / junction 和硬链接；不读活动世界，不导出 server-snapshot，不包含服务器配置或原始 manifest。文本仅允许世界 JSON（2 MiB 上限），解析后扫描包括转义 key 在内的 password / secret / token / apikey；properties / yaml / toml / cfg 等不属于导出白名单，直接拒绝。NBT、region 和 player binary 不当作文本扫描；扫描不是任意二进制秘密检测保证。

使用最小新增 backup-export operation kind，复用现有持久化操作记录、幂等键、每实例互斥；只读导出在管理器重启后标记 interrupted / EXPORT_INTERRUPTED，不误触世界恢复门控。备份 journal 与生命周期执行语义保持不变。后台生成受限的 stored ZIP（2 GiB 世界数据、60,000 文件，不支持 ZIP64、datapack 或未知布局），逐文件重新计算 manifest SHA-256，临时文件 fsync / rename 后才发布 ready 元数据。每个 backup 复用一个固定 artifact；无副作用的状态 GET 只读取已完成备份与缓存状态，不生成或停服。下载前在同一文件描述符重新校验 ZIP 固定结构、manifest 文件摘要与文本秘密，拒绝额外条目、注释及尾部数据，不能用伪造缓存 checksum 绕过。默认不压缩以保持流式有界内存；大文件下载前的完整验证会增加等待时间。

API：POST /api/v1/servers/:serverId/backups/:backupId/exports（JSON {} + intent + UUID Idempotency-Key，202）；GET 同路径查询 available / ready；GET /api/v1/operations/:id 查询 scanning / exporting / failed 等；GET /api/v1/servers/:serverId/backups/:backupId/download 流式 ZIP，系统生成 filename、no-store、nosniff、Content-Length 与 X-Archive-SHA256。服务端快照返回 403 / EXPORT_NOT_SUPPORTED，秘密扫描命中返回 SENSITIVE_ARCHIVE，缺失备份 404，未生成导出 409。Backups 页展示导出状态、错误、相同幂等键确认与 ready 后浏览器下载 / 手动重试入口；私有快照没有下载操作。

最终验证：lint、全仓 TypeScript 检查与生产 build 通过；contracts 4、API 169、web 38 项测试通过（API 中导出专项 20 项，包含取消后关闭与重试）。全仓 check 在 API 168 项时通过；新增一项取消测试后，API 全套 169 项、API typecheck 与 lint 重新通过。最终代码的专用 Playwright 360 / 768 / 1440 三档共 3 项通过，真实下载字节 SHA-256 与 artifact 状态一致，截图记录在 test-results/screenshots/phase3-export-*.png。git diff --check 通过。隔离 Playwright 使用 tests/phase3-export.config.ts，真实管理器 API / Vite + 临时合成世界，不执行 Java 或真实 Minecraft；普通默认 Mock E2E 会跳过此专用测试。初次拦截式浏览器 fixture 下载未被拦截，失败已如实记录并改为独立真实 API fixture，未把失败当成通过。

Review 自检：server.properties / RCON 配置不进入 ZIP；使用 allowlist + manifest + 内容检查，不仅靠 blacklist；拒绝越界与链接；复用既有备份与 operation，不改 Restore / Rollback / 生命周期架构。私有管理器存储仍属于可信本地用户边界；不保证抵御拥有同一 OS 权限、在校验后持续原地写入文件的进程，需 Astra 检查文件竞态与下载断线资源释放。测试 runner 在 Windows 结束时可能滞留自启开发进程，本轮仅关闭自己启动并已识别 PID 的测试 API / Vite。

本轮按用户要求单主任务实现，没有创建子智能体、没有调用 Astra、没有 commit / push、没有修改真实服务器数据。当前主任务无法通过工具自切模型，没有虚构 GPT-6.1 Sol / Medium 执行署名。前轮模型策略文件与 ARCHITECTURE 的未提交变更单独保留，不算本切片业务改动。

下一步：GPT-6 Astra / Medium 独立安全 Review，然后 P3.1 整体 Review 与独立真实测试世界验收；全部通过才允许进入 P3.2 Restore / Explicit Rollback。当前 Phase 3 / P3.1 仍 IN PROGRESS，本轮在候选实现和验证后停止。

## 授权与推进方式

用户已授权按阶段实施、测试和 Review，并在每个阶段通过后自动连续推进，无需在每个 Phase 结束时重复请求确认。每个阶段仍必须完成与风险相称的测试和 Review，真实记录结果；失败、限制或需要扩大既定范围的决策应明确报告。Phase 1 与 Phase 2 已完成测试及 GPT-6 Astra 阶段 Review；下一阶段为 Phase 3 Worlds / Backups。

之前用于续接工作的 heartbeat automation `minecraft-manager` 已按用户要求关闭。本线程由当前任务继续执行，不依赖后台定时任务。

2026-10-01 Model Routing Policy Migration：普通工程默认 GPT-6.1 Sol / Medium，简单任务用 GPT-6 Luna Low / Medium，默认 subagent budget = 0；普通完整 Feature 的独立 Review 默认 Sol High，Astra Low 仅用于有明确价值的额外独立视角。P3.1b 未来实现 Sol Medium / 0 agents、Review Sol High，不单独默认 Astra；P3.1 Final Gate 为 Astra Medium。P3.2 Restore / Explicit Rollback 最终 Gate、Adapter 最终、Auth / Remote、Phase 3 最终与正式发布前高级安全 Gate 为 Astra High；Import / Addons 等里程碑为 Astra Medium，按实际高后果风险升级。完整规则见 [CODEX_MODEL_ROUTING.md](./CODEX_MODEL_ROUTING.md)，入口见根目录 AGENTS.md。6.1 Sol 不可用时临时 6 Sol / 同 effort，下次选择核验后返回 6.1。用户“不使用智能体”的限制继续有效；不修改账户设置，不声称文件切换主模型，不以自检冒充独立 Review。（策略迁移时的历史检查点：当时未推进产品；其待复审状态已由本文件上方 2026-10-01 P3.1 最终复审记录更新。）

## Phase 1：Dashboard 与只读 Servers

状态：已通过。

计划验收范围：

- React + Vite 在 `127.0.0.1:3000`，Fastify 在 `127.0.0.1:8080`，浏览器通过同源 `/api/v1` 真实联通；
- Dashboard 固定八项指标、持续可见的 Mock 标识，以及 TPS / MSPT 的 `N/A` 语义；
- Servers 列表、实例切换、刷新与 `?server=<id>` 保留；
- 后续 Phase 页面只显示范围与阶段说明；
- 未知实例、空列表、API 断线、响应格式异常、不可用指标与超过 15 秒的旧数据状态；
- 360×800、768×1024、1440×900 的响应式布局和主页面横向溢出检查；
- GPT-6 Astra 使用真实浏览器截图完成 Phase 1 UI Review。

验收记录（2026-09-27）：

- `npm.cmd run check` 通过：ESLint、三 workspace typecheck、contracts 3 项、API 26 项、web 9 项单元 / 集成测试及生产构建全部通过；
- `npm.cmd run test:e2e` 通过：Chrome headless 11/11，真实验证 Vite 3000 → Fastify 8080 链路，并直接核对 8080 health；
- E2E 覆盖八项指标、Mock / N/A、实例 query、阶段占位、未知 ID、空列表、schema 错误、Dashboard 断线旧数据、Servers 失败与 pending 超过 15 秒的降级和恢复；
- 360×800、768×1024、1440×900 均无主页面横向溢出，截图位于 `test-results/screenshots/`；
- 使用非敏感临时 sentinel 验证 Vite 不会通过 `/@fs` 暴露 `.manager`，测试结束后 sentinel 已清理；
- GPT-6 Astra 已完成最终源码与 UI 签核，并实际查看三张浏览器截图；Review 通过，无布局、截断、Mock、N/A 语义或源码阻塞项；
- `npm.cmd ls` 通过；全依赖与 production `npm.cmd audit` 均为 0 vulnerabilities。

Phase 1 过程中发现并修复了 Vite workspace 私有目录暴露、Servers 缓存状态长期保持绿色、pending 读取未过期，以及 unavailable 指标未随整张快照标旧等问题。本地提交由主任务完成；仓库仍未配置 remote，因此 push / PR 未执行。

## 后续阶段

Phase 2–7 的边界见 [ARCHITECTURE.md](./ARCHITECTURE.md)、[API_SPEC.md](./API_SPEC.md) 与 [UI_SPEC.md](./UI_SPEC.md)。Phase 2 的真实 Java 生命周期、Console 和 WebSocket 已完成；Worlds / Backups、Players / Properties、Addons、Performance / Crash Analysis 与 Remote Access 仍未实现。

用户已提供独立的真实测试实例目录，JAR 内 version.json 已确认版本 26.3、java_version=25、stable=true；管理器使用已验证的 Java 25.0.4.1 executable。EULA 已为 true。2026-09-28 复核发现，前一次三个文件的“访问被拒绝”来自沙箱缺少该外部目录的写权限；取得该目录的本轮写权限后，三个文件均可用读写方式打开。不能再将先前的错误归因于旧 Java 进程锁。

2026-09-28 已在同一管理器进程中重新完成真实启动、RCON `list`、重启和停止，相关 operation 均成功；停服后已关闭该管理器进程。Console WebSocket 的真实握手、快照、增量日志和浏览器联调已通过。Phase 2 最终 Astra Review 已通过；没有 Git remote，因此不执行 push / PR。

## Phase 2 当前检查点（2026-09-28）

Phase 2 在 `feature/phase-2-lifecycle-console` 完成主要编码并分成独立本地提交：`5429921`（Vanilla 后端与共享契约）、`21679e5`（生命周期控件与 Console）、`07ba0d1`（浏览器测试与文档）、`8484422`（崩溃后安全手动重启修复）。最终 `npm.cmd run check` 以退出码 0 通过：ESLint、三 workspace typecheck、contracts 3 项、API 109 项、Web 29 项测试与生产构建。前端 Console、生命周期确认、WebSocket 重连/gap、命令输入和过期快照保护已实现。

真实 Vanilla 26.3 实例已完成 dry-run 与 apply 测试设置：原 `server.properties` 已备份到私有 `.manager/setup-backups`，仅更新本机监听、RCON 开关、RCON 端口和随机 RCON 密码，密码未输出。后端重新检测到 Vanilla 26.3、Java runtime 25.0.4.1、required Java 25，状态探测可正确识别停服。

真实生命周期验收已在 2026-09-28 复测：启动 `68e4a7ce-b92d-4428-9496-a1d2acf85824`、重启 `393bec52-dc30-47bc-aaf9-202dd854823b`、停止 `efe17e64-b527-4ab9-ba4c-a6c126853bac` 均为 `succeeded`；`list` 经 RCON 返回 0/20 玩家。再次启动/停止也成功，连接期间 WebSocket 收到 118 条增量日志与 starting→running 状态事件。修复 Fastify WebSocket 路由注册顺序后，真实握手收到 hello/snapshot；新管理器进程中的首次快照正确返回 stopped。真实浏览器只读测试 1/1 通过，桌面、768×1024、360×800 Console 无页面横向溢出；日志正文在 Review 截图中已隐藏。RCON 密码未出现在 Servers、Overview、Logs REST 响应中。

Astra Review 已指出并修复：嵌套保留命令旁路、RuntimeError 安全错误契约、WebSocket 快照序列竞态、操作记录超限拒绝截断、历史 stopped 状态覆盖新 unknown 探测、生命周期 2xx 契约错误、启动时 child-exit/probe 竞态、RCON 超时后旧 socket 回调影响重连。start 已运行 / stop 已停止的无副作用 operation 也按 API 设计对齐并有测试。最终复核还发现异常退出后 `crashed` 永久跳过状态探测，造成手动重启被一直禁用；现已修复为无受管进程时重新探测：确认 stopped 后允许用户手动 start，外部 running 与 unknown 均拒绝，`recoveryRequired` 门控不被清除。真实 Runtime + Adapter + Service 联合测试覆盖上述路径。Astra 复审修复和关键测试后明确签核 Phase 2，无剩余阻塞；桌面/平板/手机 Console 截图确认可读。

无副作用 stop 还通过真实 HTTP 验证：当实例为 stopped/none 且 UI readiness.stop=false（already-stopped）时，POST stop 返回 202，操作最终为 succeeded/completed，服务器没有被再次启动或停止。

Phase 1 浏览器回归在 Phase 2 修改后以 11/11、退出码 0 通过。原 Playwright 自动启动命令嵌套 npm/concurrently 时，11 个场景结束后 runner 无法自行退出；改为分别直接启动 API 与 Vite，并构建共享契约后，完整命令以退出码 0 结束，测试服务退出后 3000/8080 端口已释放。

最终崩溃重试修复后，完整 `npm.cmd run check` 再次以退出码 0 通过（contracts 3、API 109、Web 29）。Phase 1 浏览器 E2E 在本轮以 11/11 再次通过；此前真实 Vanilla 26.3 生命周期、RCON、WebSocket 与 Console 浏览器验收结果仍有效。本阶段没有对用户的真实服务器故意制造崩溃，崩溃路径使用合成进程与真实服务层联合回归。阶段状态：**已通过**。

### 2026-10-20 LC1 / LC2 续接结果

LC1.1 Vanilla 动态 `server.properties` 发现、通用展示及经过验证字段的安全保存已实现；其专项测试、三档浏览器验证及静态检查有通过证据。当前没有新的 LC1.1 专项失败，但最终整体 Gate 仍被 LC2 原生持久化阻塞。

为确认 CommandStore 默认安全组合，已将 dispatch 原生探针改为不注入旧计时包装器。API typecheck 与 CommandStore 专项 29/29 通过；单个 Windows dispatch crash/restart 用例仍在原 50 秒期限失败。最后阶段标记为 `intent-publish`（29.467 秒），未收到持久化 checkpoint，报错 `NATIVE_OBSERVATION_DEADLINE`（`apps/api/test/whitelist-native.test.ts:104`），夹具按门控保留现场并报告 `CLEANUP_BLOCKED`（`:47`）。准确卡点仍属 UNKNOWN；只读现场显示 namespace 已发布且 command receipt stage 留存，不能推断 RCON 命令已发送。确切子进程 PID 后续查询不存在；临时现场未删除。

结论：未能完成 LC2 在线成员写入；保持只读。CommandStore 新默认 scope 候选尚未通过原生持久化/中断验证，不能标记修复完成。LC1.1 已完成其当前切片，但 LC1/LC2 整体交付 Gate 仍 BLOCKED。Phase 7 远程访问继续 PAUSED；未运行完整回归/build、未启动 Minecraft、未改真实凭证/网络/系统权限，未 commit/push/PR。详情见 [技术债清单](TECHNICAL_DEBT.md) 与 [LC2 crash timing](LC2_CRASH_TIMING_2026-10-20.md)。
