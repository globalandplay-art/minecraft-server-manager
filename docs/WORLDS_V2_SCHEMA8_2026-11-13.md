# Worlds V2 settled generation catalog checkpoint

Candidate base: 92923d533362f698e70c0bf0e0c5ffbb8a73544b,
branch codex/phase-4-players-properties, plus uncommitted working-tree changes.
Phase 1 remains IN PROGRESS; recovery gates remain closed. P7 STOPPED.

## Implemented boundary

Schema8 read/publication protocol retains the original schema7 inode, immutable
settlement, genesis and publication intent. NTFS staging rename can retain
dev/inode while changing birthtime; the narrow publication window checks the
pre-bound file ID and captures a completion witness. Ordinary readers require
the complete publication evidence and a final synchronous combined fence.
No global file-identity rule was weakened. Interrupted/uncertain files remain.

Ordinary schema8 history uses the verified immutable schema6 genesis rather than
an empty or mutable seed. Imported birth records, retirement, transition heads
and generation lifecycle operation ID reuse are checked. The activation-only
legacy projector rejects generation catalogs.

Matching managed stop now captures its exact closed lifecycle chain and fresh
journal scan for same-Manager settlement inspection. The generation service
checks that exact start/stop handoff before reporting completion. No recovery
cause is cleared and raw receipts are unchanged.

## Review and tests

- Schema8 publication fence: 8 PASS (world-generation-schema8-publication-fence.json).
- Reader/publication combined protocol: 9 PASS / 249 filtered, independently
  reviewed Sol High P1/P2/P3=0/0/0. Manual coherent protocol fixtures exercise
  real readers; they do not certify real Minecraft or service publication.
- Lifecycle handoff: 39 PASS; managed start/stop: 2 PASS / 256 filtered
  (world-generation-live-stop-final.json).
- Catalog/import/history/approval compatibility: 211 PASS
  (world-generation-schema8-mutator-compat.json).
- Replacement service/approval: 122 PASS
  (world-generation-replacement-genesis-compat.json).
- API typecheck and scoped production ESLint passed; diff check passed.

Latest independent delta review found P1/P2/P3=0/1/0: schema8 replacement
approval wrappers did not forward required genesis context. The proposed fix
obtains a copied context from a fully verified catalog and propagates it through
admission, snapshots, installed-file proof, journal proof and live-state checks.
Missing context continues to reject schema8. The reviewer accepted the live-stop
handoff and other earlier delta boundaries, but its follow-up review hit the
platform usage limit. Thus this P2 is FIX IMPLEMENTED / REVIEW PENDING, not closed.
The added reader/replacement-context regression passed 9 / 249 filtered
(world-generation-schema8-replacement-proof.json), including missing/wrong
genesis rejection and independent copied-context reads. Test ESLint and final
diff check passed. This is not full schema8 replacement business acceptance.

## Next executable actions

Bounded initial startup consumer: opt-in
`worldGenerationSettlementRecovery` defaults false and main does not set it.
After operation/active-state initialization, before schedules, the existing
ManagerStartupRecovery owner verifies complete already-published evidence and
applies only projections/initial memory acceptance. It never records/publishes
metadata, generates worlds or starts Minecraft. Generation+opt-in uses the
existing deferred120s budget, not Fastify's hook timeout. On unknown/foreign
state, changed first-stop contents or missing proof it keeps recovery closed.
Full affected settlement suite22/22 passed
(world-generation-settlement-bounded-startup.json), including held proof budget
expiry, HTTP503 and real task drain. Independent Sol High source/evidence
review P1/P2/P3=0/0/0. Typecheck and scoped lint passed.

Independent OS metadata evidence (no Minecraft launch):
- Candidate08402...215 files: finalize14968 PASS, separate inspect22636 PASS
  with startup opt-in not implemented in that historical candidate. Raw/world/
  config unchanged. Independent evidence review0/0/0.
- Candidate59d2c36b-3746-4276-b18d-fd165ffc1468.json215 files: independent
  recover31356 PASS. Real buildApp opted-in first-stop startup consumer and GET
  catalog report correct UUID and activation available. Minecraft launches0,
  raw/world/config unchanged. Await its independent evidence review.
Reports are under the owned
worlds-v2-generation-real-2da13004-fe58-4a92-ab7b-6c88db79ca5d directory.
Do not reuse either candidate for later product edits. Fixed Java version probes
were permitted; the primary's after-run CIM found no java.exe. This is metadata
recovery against an earlier real-Java fixture, not a new Minecraft lifecycle run.

Next substantive gap: the initial consumer intentionally refuses contents that
changed since the first stop. Ordinary gameplay saves and later legal world
transitions need a separately verified historical-completion/current-head
consumer; do not remove the initial drift rejection or claim Phase1 PASS.

Latest internal checkpoint: terminal projection re-sign completed0/0/0. Its
closing boundary now also binds the current active slot to the immutable issuer
installedSlot, with strong-before/private-read/strong-after to reject same-byte
replacement in the witness handoff. The terminal readonly fence holds10 controls
and5 directories; ordinary publication defaults remain unchanged. Slot-specific
window/replacement/modification tests passed9/9
(world-generation-terminal-active-window.json).

Initial recovery release is implemented as a dedicated internal method. It
requires four existing same-chain projections, complete terminal/physical proof
and a prepared ActiveWorldStateStore memory acceptance. Unknown active-state
recovery/protection refuses admission. Acceptance checks and updates memory
without rewriting the slot; only exact generation/lifecycle causes are removed.
Foreign causes refuse release. Detected raw drift invalidates all four views and
reinstates a dedicated recovery cause after release as well. Internal release3/3
and active-memory6/6 passed; independent Sol High reviewed initial release and
slot correction at P1/P2/P3=0/0/0. This is not startup-consumer acceptance.

API capability projection now includes per-instance recovery/busy state. Its
actual buildApp test enables the pre-existing activation option, then verifies
schema8 is readable while activation/mutation remain closed by recovery
(world-generation-settlement-http-recovery-gate.json1/1). Independent review
closed its initial P3 coverage gap. API typecheck, scoped lint and diff passed.

Metadata-only independent OS acceptance is prepared in
tests/acceptance/worlds-v2-settlement-reopen.mjs. Candidate215 includes API source,
contracts source AND actual runtime dist, package exports/lock/tsconfig and runner:
worlds-v2-settlement-candidate-08402e0d-b156-445b-a028-20f20cb4be56.json. Earlier
runner review blocked a src-only candidate; runtime metadata was added before
execution. Preflight CIM found no java.exe. Run only after reviewer closes that
candidate issue. No Minecraft launch is permitted by this runner. It must report
fresh-process startup recovery as still gated until a separate consumer exists.

Continuation: Genesis propagation re-sign is now complete, Sol High
P1/P2/P3=0/0/0; its earlier P2 is closed. Service-owned schema8 publication is
implemented under the existing lifecycle inspection lease. App proof injection
is restricted to local, persisted receipts+journal, matching registered root and
Vanilla26.3 identity. The service rechecks schema2 confirmation, the exact closed
candidate and stopped physical revision at every publication stage, then closes
through the ordinary schema8 reader. No terminal projection or unlock is added.

Initial service integration failed because the old maturity fence rejected the
legitimate empty catalog between renames. Explicit retained-gap inspection now
requires an exactly empty catalog; default6→7 behavior still requires state.json.
Explicit continuation selects retained7 only as read input; canonical pinned
intent and all file controls still govern actual writes. Service fresh,
published retry and retained-gap continuation passed3/3
(world-generation-schema8-owned-publication-continuation.json). Independent
Sol High closed both service P2 findings at0/0/0 within this scope. The original
failed owned-publication, diagnostic and recheck reports remain unchanged.
The recheck reached successful publication but its fixture assertion included
the earlier Fake generation start; corrected assertions compare pre/post counts.
API typecheck and scoped lint passed after these production changes.

Terminal projection continuation: a dedicated backend inspection method now
derives exactly four historical operation IDs. It verifies the committed
preparation, original parent protective-backup result, execution binding,
schema2 confirmation and immutable settlement before publishing all four views.
The private lease finalizer closes the combined9-file/5-directory readonly fence
(publication controls plus raw4 and operations directory), then checks internal
scope and installs all four map entries without an await or authorization callback.
Original disk records and all recovery causes remain unchanged. Query, events,
stored outcomes and generation key replay share the projected view. Detected
raw drift invalidates the whole chain; initialize clears all projections.
This is not a persisted raw receipt rewrite or recovery release.

Initial independent terminal review found P1/P2/P3=0/2/1 (raw4 closing fence,
post-close callback, list/single-view mismatch). Fixes are implemented; re-sign
is pending. Initial5 cases passed, then revised6 cases passed
(world-generation-terminal-projection-views.json). Cases include wrong guard,
missing confirmation, raw replacement after recheck, revoked authorization,
post-publication drift, atomic event visibility, uppercase generation-key replay
and same-process reconstruction that does not auto-install projections. This
does not establish cross-process acceptance. Legacy maturity publication22/22
and buildApp composition1/1 passed. No real Minecraft was started.

1. Read the new owned-publication-safety report (authorization revocation and
   physical-world drift), and verify current buildApp composition. Do not treat
   legacy compatibility tests as full schema8 replacement acceptance.
2. Expose only the explicit reviewed settlement API/UI when terminal projections
   and exact recovery release are complete; do not claim ordinary admission now.
3. Complete generation-aware activation source provenance, including switching
   to the original world; do not forge import or activation-guard evidence.
4. Implement consistent terminal operation projection while retaining all raw
   receipts. Preserve the parent's original protective backup result.
5. Clear only independently verified generation-owned recovery causes, after
   catalog/physical/history checks. Preserve unrelated causes.
6. Then concentrated cross-process, ordinary lifecycle, switch/history and
   isolated Vanilla 26.3 real acceptance. Phase 1 Final Gate remains unpassed.

No Java was launched in this continuation. Elevated read-only process inventory
confirmed no java.exe and identified the owned Vitest processes; no processes
were killed. No real worlds/backups, system settings or Git uploads were changed.
An unrelated existing deletion of whitelist-detached-bridge.cjs remains untouched.
Preserve all earlier failed reports, including fixture deadline and NTFS witness
failures. Never increase timeouts or delete evidence to obtain PASS.

## Current admission read-cycle checkpoint (2026-11-13)

Independent GPT-6.1 Sol High delta review: P1/P2/P3 = 0/0/0 for the
admitted-current consumer, final properties/level.dat witnesses and root/world
directory witnesses, optional observation hook, and per-list bounded snapshot.
Reports read back: snapshot-reader-compat 57 PASS; catalog-shared-read-cycle
9 PASS (286 filtered); admitted-current-content 13 PASS (282 filtered).
These suites overlap; do not sum them into a unique total. API typecheck,
scoped ESLint and diff checks passed. The original startup-required failure
report remains unchanged; no timeout or assertion was relaxed.

A completed, write-once generation-management admission anchor is now required
for read-only startup recovery. Startup never creates or repairs this anchor.
Current content can differ from the historical first-stop revision only within
the same admitted UUID/root/world directory/active slot and no successor head.
Each inspection establishes a fresh stable baseline. Only properties/level.dat
and directory identities are pinned through the final synchronous close; this
is not a claim that every region byte is reread at the exact memory commit.
Per-cycle metadata reuse is bounded and disposed; no cross-request cache or new
launch authority is introduced. Missing anchor or inconsistent evidence remains
fail-closed. Extra journal histories and successor-head recovery remain open.

Next acceptance runner adds explicit one-launch lifecycle mode on the already
owned isolated fixture, then a separate Node recover process. Its runner review
and actual execution are pending at this checkpoint. Earlier metadata-only
candidate runs remain historical, not evidence for the new candidate. Candidate
1b6fc104-c65a-43b6-9613-f3f06d6496fc contains 217 runtime/source/metadata files.
No new Minecraft launch yet in this continuation. Phase1 Final Gate NOT PASSED.
