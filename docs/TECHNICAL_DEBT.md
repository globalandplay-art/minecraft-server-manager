## Phase 2 restic beta follow-ups

- P3 legacy schedule timing identity. The advisory lookup uses the normal
  validated catalog after the backup journal commits. If a settled-generation
  catalog cannot be verified, the reader may still mark that instance for
  inspection. The completed backup remains and receives no advisory UUID.
  The existing world verification flow remains the way to resolve the gate.

- Persistent Windows credentials remain deferred. The PowerShell DPAPI
  candidate has an unclosed trust issue and a five-second observation failure.
  Reenter the password on each Manager session. Retain the original evidence.
- P3 engine copies from abrupt termination or failed preparation. Graceful
  shutdown now waits for the restic children and removes the owned copy
  (about 40 MB). Orphaned copies are retained for inspection.
- Restic ZIP export uses one bounded, private workspace. Normal shutdown drains
  and cleans it. An abrupt interruption can leave `restic-export-workspace`
  in the Manager data directory. The Tasks and History tab now offers explicit
  quarantine of that workspace so the user can export again. Quarantined
  files remain in a private `restic-export-quarantine-*` directory for
  inspection and count toward available disk space.
- P2 direct legacy restore to the V2 catalog. The queued legacy restore recovered
  the expected bytes in real Vanilla 26.3, then the V2 catalog returned
  `identity-unverified` because the active directory object changed.
  New direct restores now reject when that instance has a catalog or retained
  identity anchor, including before queued execution. Supported backups use
  guarded V2 staging. Existing legacy recovery remains available under its
  original ownership checks. Already invalidated catalogs keep their gate and
  protection backups. A repair needs current directory and history evidence
  that the old restore journal alone cannot supply. Backup staging now
  accepts up to 2 GiB within the existing per-file and entry limits.
  Large-world performance remains below the browser gate. The 515 MiB browser
  case staged successfully but hit the 30 s full-flow deadline after
  replacement admission. A preflight optimization improved the response
  times, but the 30 s deadline still expired during guard preparation.
  The original active directory was retained and the isolated attempt
  stayed recovery-required. A separate 515 MiB trace reached installation
  and committed journal state, then exceeded its 120 s observation while
  the catalog head was still pending. Prioritize repeated post-install
  proof reads, preserving journal ordering, physical identity and
  recovery gating. A narrower first-replacement proof passed the 515 MiB
  functional browser diagnostic in 76.58 s from admission to completion
  plus 33.86 s for explicit verification. The 30 s gate has not passed,
  and the large world's Minecraft load/save was not run. Backups
  outside the new bounds still need separate handling.
  The latest unchanged Chrome run cleared backup creation and staging,
  then expired before the verification button appeared. At shutdown,
  replacement was preparing its guard and the live world had yet to move.
  The recorded 96.590 s direct HTTP diagnostic also shows distinct later
  costs at publication and recovery release. Treat these as separate
  performance phases when evaluating a change. See PROGRESS for reports.
- Same-slot repeated replacement passed backend reconstruction and the
  browser flows for restoring the same snapshot twice and for two new
  backups followed by two restores. Real isolated Vanilla passed four
  normal lifecycle cycles and graceful independent Manager process reopen.
  Earlier combined timeouts remain documented in PROGRESS. A targeted exit
  after the latest recovery receipt save passed. An exit after the second
  old-world move and before installation also retained both trees and
  guards and blocked launch/verification across a fresh process. Recovery
  was initially inspection-only in the public API. The backend reverse move is
  covered by isolated tests, including exact catalog restoration and
  recovery from missing completion checkpoints and terminal journal
  acknowledgement loss, plus durable operation receipt preservation.
  In-process acceptance can release the verified operation's lock.
  Startup revalidation after a compatible save passed in separate Manager
  processes against one isolated Vanilla 26.3 same-slot rollback. A prior
  committed replacement still requires its existing explicit confirmation.
  The public API/UI now supports the proven pre-install rollback with
  explicit approval and browser retry. The existing rollback panel offers
  the prior-transaction confirmation. A new browser session can discover
  the accepted rollback again while its committed predecessor is gated.
  Other move boundaries, mixed activation
  and repeated replacement of generated-origin worlds remain open.
- Windows VSS hot backup remains disabled. The read-only host preflight
  found VSS and swprv registered with manual startup. The current Manager
  shell is not elevated, and `vssadmin list providers` returned exit 1
  for insufficient permissions. Snapshot creation and Minecraft save
  coordination were not exercised. Keep the save-on recovery and explicit
  snapshot-ready acceptance requirements.

## Worlds V2 Phase 1 Beta follow-up

The public Beta uses the reviewed protected operations and authenticated
generation path. Broader loader/version coverage, repeated generation in
headed histories, complete browser-to-real-Java coverage and the final
diagnostics review remain deferred. The previously failed combined
first-managed settlement timing report remains in the evidence history.
Recovery locks remain mandatory for incomplete evidence; same-instance
operations which depend on the affected active world stay behind that lock.

## Worlds V2 first managed lifecycle (2026-11-13) — historical checkpoint

The opt-in generation API and result page can explicitly start the verified
initial world and stop the same live launch. Fake runtime, authenticated HTTP
and full buildApp composition passed. UI restoration preserves known stop
and unknown-result states after refresh or instance switching. A stop timeout
retains its completion owner until the task drains. Independent Sol High
service/API/UI delta reviews accepted 0/0/0. Main still leaves the generation
execution opt-in disabled. Synthetic-HTTP Chrome checks passed at three
widths. Isolated real Java generation/publication/first managed start and stop
passed with independent evidence review 0/0/0; recovery stayed locked. A separate
Node buildApp/read-only HTTP reopen also passed 0/0/0 without Minecraft launch.
Recovery settlement and real HTTP/UI integration remain
required before phase delivery. Diagnostics were not waived. See the
latest PROGRESS entry for exact reports and historical failures.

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
# 2026-10-27 Worlds V2 delivery boundaries

## Next readiness design accepted, implementation pending (2026-10-29)

Mature catalog/genesis preservation and normal owned-stop revision policy are
independently accepted design directions, not implemented capabilities. Preserve
generation origin, genuine transition seed and all evidence; unknown/offline
content drift remains inspection. Normal start/stop use separate operation IDs,
so the generation-only same-operation witness cannot be reused unchanged.
See WORLDS_V2_GENERATION_READINESS_2026-10-29.md. No ready/API Gate passed.

## Generation completion evidence (2026-10-29)

Append-only completion + strict generation raw-receipt startup stability accepted:
fresh150PASS/affected27PASS, independent8hashes/0/0/0, build/static PASS. Original
100/1 retained, 5s unchanged. Unknown/partial evidence still blocks; no raw receipt
is rewritten. Remaining: successful result projection, final readiness and normal
subsequent-save/lifecycle policy, then API/UI/OS-crash/real Minecraft acceptance.
Completion existence alone is never a readiness signal. P7 STOPPED; no upload.

## Dedicated generation slot lease integration (2026-10-29)

Final independent readback7/7hashes and140PASS accepted,0/0/0. The pending
checkpoint below is historical; remaining settlement/readiness work is not done.

Backend-only writer now holds existing instance mutation lease and owner drain;
readonly entry does not expose write guard. Fresh140PASS, static/build PASS,
independent source0/0/0, final7hash readback PENDING. No receipt/ready/API opened.
Next settlement must preserve explicit continuation across partial persistence:
current CAS intent binds original receiptDigest, so naive receipt overwrites are
not a safe implementation. Review final-evidence policy before writes. See
generation-slot-lease doc. Prior87 is subset; no real Java/crash acceptance added.

## Generation slot CAS primitive (2026-10-29)

Limited primitive accepted with87PASS/5hashes/independent0/0/0. CAS interruption
artifacts can be explicitly inspected/continued, but the primitive is unmounted
and requires a future dedicated instance mutation lease plus drain. No normal
snapshot/receipt/ready is updated. Old82/86reports retained; real OS-process crash
and actual recovery integration remain unverified. See generation-slot doc.

## Protected generation startup composition (2026-10-29)

Final independent readback completed:8/8hashes,0/0/0,limited ACCEPT. Earlier
pending checkpoint below superseded for classification/no-import-work only;
remaining user-facing recovery work below is still incomplete.

Known generation-slot classification and narrow no-import compatibility implemented.
Fresh72PASS, unaffected46+114 reused; source independent0/0/0; final8hash readback
PENDING at checkpoint. Unknown/external stays blocked; startup never promotes.
Next required work remains resumable CAS/receipt settlement, completion/lifecycle
evidence policy (including legitimate subsequent saves), explicit HTTP/UI and
scoped real acceptance. Do not treat inspection success as a usable world feature.
Original65/1,226/1,231/1 reports retained; see generation-startup evidence doc.

## Leased inspection final evidence (2026-10-29)

Independent Sol High accepted4/4hashes and corrected292PASS report;0/0/0.
Earlier pending checkpoint is superseded only for read-only inspection. Startup
known-slot classification, actual resumable recovery and readiness/lifecycle
policy remain incomplete; no API or real Java acceptance added. V2 IN PROGRESS.

## Leased generation inspection (2026-10-29)

Read-only instance-lease composition implemented, unmounted. Two initial review
P2 findings fixed; independent delta source review0/0/0. Fresh corrected-candidate
four-suite report and final evidence signature PENDING at this checkpoint.
No recovery release implemented; resumable slot/receipt settlement and future-save
policy remain required before API/UI and new real acceptance. Initial57/290PASS
results are historical pre-correction evidence, not final acceptance.
See WORLDS_V2_GENERATION_INSPECTION_2026-10-29.md. P7 STOPPED; no Git upload.

## Current-state proof independent acceptance (2026-10-29)

Independent GPT-6.1 Sol High: limited ACCEPT, P1/P2/P3=0/0/0; 7/7 candidate
hashes verified. Affected 21 files: 639 PASS/0 FAIL; focused 49 is included.
Original 638 PASS/1 FAIL and deliberate Fake CLEANUP_BLOCKED evidence retained.
The proof/classification unit is accepted; earlier PENDING checkpoints below are
historical. Delivery still requires dedicated leased, resumable slot/receipt
settlement, final readiness invalidation and legitimate future-save policy,
followed by real API/UI and scoped actual acceptance. No unlock is implemented
or certified by this review. V2 IN PROGRESS; P7 STOPPED; no Git upload.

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


Generation coordinator implemented but NOT production enabled:300affectedPASS,
final13runnerPASS (overlap), staticPASS. Required independent Sol High review
PENDING after two same-model capacity failures. No actual Minecraft generation
acceptance, durable birth/publication or startup integration. These remain
MUST_FIX; do not treat clean child exit as world publication or clear inspection.
See WORLDS_V2_GENERATION_RUN_2026-10-28.md.


Exact owned-child exit checker accepted independently0/0/0;86affectedPASS,
5/5 frozen hashes. Ephemeral observation only, not actual child cleanup or world
birth. MUST_FIX remains the owned lifecycle/cleanup coordinator, sealed physical
prelaunch proof, controlled execution and final world publication. No Java run.
See WORLDS_V2_GENERATION_OWNED_EXIT_2026-10-28.md.


Generation admission accepted independently0/0/0:384affectedPASS, final46PASS
(overlap),5/5 frozen hashes. Dedicated backend-only path, no production start.
MUST_FIX: owned-child cleanup retention, controlled execution, stopped birth and
catalog publication; app startup external cause must remain fail-closed until
specifically verified. Generic recoveryOwner is not a generation bypass.
See WORLDS_V2_GENERATION_ADMISSION_2026-10-28.md.


Execution evidence storage/startup closure332affectedPASS (24execution included),
independent0/0/0 accepted,6/6 hashes. Dedicated execution admission, failed owned
child retention/cleanup, actual run and final publication remain OPEN.

Committed preparation proof now239affectedPASS and independent0/0/0 accepted,
9/9 hashes. Read-only only; explicit execution still requires orphan-receipt
no-resend, one-time catalog intent, startup masking and owned-child cleanup.
Do not use prepared proof or ordinary world-create recoveryOwner as a shortcut.

Generation latest-only runtime observation44PASS, independent delta0/0/0;
normal exit facts no longer need to be guessed from stopped status. Durable
birth evidence, explicit continuation and final catalog publication still OPEN.
This internal observation is not by itself a production feature or recovery grant.

2026-10-28 full first/stopped V2 preparation internal branch accepted0/0/0:
226affectedPASS, OS3boundaries/6closedNodechildren, Java0; candidate12/12 and
OS35/35 hashes. No production caller. Owned lifecycle witness, stopped birth
binding, final publication and explicit recovery remain MUST_FIX for generation.
App must drain V2 creator before adapter disposal when it is eventually mounted.
See [preparation checkpoint](WORLDS_V2_GENERATION_PREPARATION_2026-10-28.md).

2026-10-28 candidate observation116affectedPASS, static checks and independent
0/0/0 acceptance,5/5 hashes matched. Metadata snapshot P2 closed; this does not
prove actual owned generation. Lifecycle provenance/final catalog binding and
production generation remain MUST_FIX/OPEN. No new product feature enabled.

New-world immutable generation remains MUST_FIX for V2: current legacy creator
does not publish a new V2 catalog identity. Synthetic test confirms fail-closed
catalog rather than UUID rebinding. A universal catalog-presence block regressed
HTTP creation and was withdrawn (failure report retained). Unmounted proposal
and observation classifier10PASS. Schema14 storage119affectedPASS/delta21PASS,
replacement110PASS and independent storage0/0/0 accepted; final readback10/10 matched.
Unmounted catalog reservation now59affectedPASS+legacy14PASS, independent
delta0/0/0 accepted; final hash readback7/7 matched. Dedicated birth proof and
startup/lifecycle integration remain OPEN, not product enabled.
Dedicated initial reservation readback now77affectedPASS and independent
source/evidence review0/0/0; metadata only, no birth/start/recovery authority.
See [generation checkpoint](WORLDS_V2_GENERATION_IDENTITY_2026-10-27.md).

Ordinary imports plus the first replacement now have bounded group receipt
settlement with focused16PASS/Fastify1PASS and independent0/0/0 review. Actual
OS group recovery2boundariesPASS/4childrenclosed and affected integration224PASS;
final independent evidence readback0/0/0 accepted, candidate10/10 matched.
Main stays off; this closes only the ordinary-import/first-replacement group
settlement blocker, not general mixed transitions or V2 delivery.
Arbitrary mixed transitions/repeated replacement remain OPEN. Earlier frozen
candidate evidence is historical after these product changes. See
[group recovery](WORLDS_V2_IMPORT_GROUP_RECOVERY_2026-10-27.md).

## Current actual replacement continuation

Current: first-transition runtime/HTTP/UI candidate accepted independently0/0/0,
HTTP212PASS/Web49PASS, real React+Fastify synthetic-browser3PASS; final browser
readback accepted0/0/0. Main remains default-off (no write routes). Real isolated
Vanilla first-replacement business PASS (2normal starts/stops); independent
evidence accepted0/0/0, diagnostics NOT_ASSESSED. Full Web334PASS/Contracts34PASS,
root static/build PASS. Mixed histories and retained ordinary import causes still
block. These are delivery boundaries, not waived checks. See replacement HTTP/UI
2026-10-27 evidence. Earlier unmounted checkpoint below is historical.

Current-state readonly proof now allows normal active saves while checking exact
catalog/journal, immutable protections and all retained birth sources/claims;
179PASS and independent Sol High0/0/0. Dedicated settlement final115PASS and
independent acceptance0/0/0; earlier113PASS/2default5s failures retained.
Executor shutdown76PASS and independent0/0/0. New OS explicit recovery5PASS
without replay, with all owned children closed. These are bounded unmounted
backend checks, not full Manager startup/close or Minecraft acceptance.
Strict replacement approval contract/full Contracts33PASS; independent final
bounded delta review0/0/0,33source/test plus4report hashes verified.
No routes/startup authority enabled.

Mixed immutable prefix checks60PASS and independent Sol High0/0/0. First-transition
UNMOUNTED executor now performs real isolated filesystem replacement with pinned
guard and preserved original; affected280PASS and independent0/0/0 after exact
owned-journal and reached-point fixes. Five owned OS crash/restart boundaries
passed gated/no-replay reconstruction (not recovery acceptance or Minecraft).
Remaining MUST_FIX before exposure: mixed live admission, app integration for
dedicated recovery/shutdown, HTTP/UI and actual Minecraft replacement. Restic/new-world/schedule/
queue/retention/final UI remain open. Old27-file candidate is historical after
these source changes. See WORLDS_V2_REPLACEMENT_EXECUTION_2026-10-27.md.

## Latest 06:18 continuation checkpoint

Versioned13 admission, immutable snapshot semantics/original-file binding,
pending-head identity CAS, installed-file proof, metadata completion/invalidation
and exact journal freshness now implemented as UNMOUNTED primitives. Independent
Sol High accepted bounded current259PASS candidate0/0/0; API build/scoped lint/diff
PASS. Historical408PASS predates final deltas. MUST_FIX before exposure: actual
executor, whole-prefix physical protection, shutdown/startup/explicit recovery,
HTTP/UI, OS-process failure and actual isolated replacement acceptance. No V2
FINAL PASS; restic and remaining product features still open. See
[publication evidence](./WORLDS_V2_REPLACEMENT_PUBLICATION_2026-10-27.md).

Additional test-only authority delta44PASS (five new cases), independently
accepted0/0/0; earlier259 report excludes additions and overlaps this delta.
Final API typecheck/scoped test lint/diff exit0;27-file candidate/report hash
artifact saved. Independent Sol High verified27file/two-report hashes and
accepted checkpoint0/0/0. This closes only
the bounded proof/publication prerequisite checkpoint, not replacement exposure
or any required executor/recovery/real-Minecraft Gate listed above.

08:18 test-only activation/replacement rejection guard26PASS and independent
Sol High0/0/0 accepted; no product change. Does not close mixed physical history,
executor or recovery debt. Original27file/two-report candidate hashes unchanged.

## 06:18 replacement dependency continuation

Replacement upload ownership/discard guard now repaired, including uppercase
UUID aliases;62PASS and independent0/0/0 acceptance. Exact durable head CAS
invalidation implemented with final94PASS and independent0/0/0 acceptance.
MUST_FIX immutable approval
snapshot proof, new-world/source verification, completion, execution and recovery
before exposure. Existing11-marker schema12 remains preparation-only, not new
execution approval. See [current publication evidence](./WORLDS_V2_REPLACEMENT_PUBLICATION_2026-10-27.md).

## 2026-10-27 replacement delivery boundary

MUST_FIX before replacement exposure: complete physical new/live-world and
approval-snapshot proof, mixed consumers, protected executor, shutdown/restart
and explicit recovery. Structural mixed-history/inverse catalog validation and
old-world guard protection now have51 focused PASS and independent Sol High
P1/P2/P3=0 scoped acceptance. Pending-only reservation and retained properties
copy also independently accepted0/0/0; final combined72PASS, earlier affected272PASS
predates last9 cases/source delta. Independent combined evidence accepted0/0/0,
including15source/test hash and report hash checks; preparation only.
These do not authorize clearing schema12 recovery. No replacement
write route exists. Restic, minute scheduling/queue/retention, new-world creation
and final unified UI remain open; hot backup stays disabled. See
[current evidence](./WORLDS_V2_REPLACEMENT_PROTECTION_2026-10-27.md).

Replacement execution remains open. A read-only replacement preflight now
binds immutable current identity and source revisions but explicitly returns
execution unavailable. Final affected155PASS, Contracts32PASS and source review
P1/P2/P3=0 with final evidence review accepted. No protected replacement, same-name
lineage retirement or crash-recovery execution acceptance is claimed. See
[replacement preparation](./WORLDS_V2_REPLACEMENT_PLAN_2026-10-26.md).

## Latest actual checkpoint

Real Vanilla26.3 activation/return business PASS after Attempt1 exact
DataVersion5023 standard-dimension layout fix (46 focused /180 affected PASS).
Independent OS startup recovery and fresh three-width browser PASS. Independent
Sol High accepted scoped evidence P1/P2/P3=0. Main local entry delta accepted
after148 focused PASS and API build/scoped lint/diff PASS; no V2 final claim.
Strict diagnostics NOT_ASSESSED: Perflib/COM,
service discovery and Java warnings remain separate limitations, not new waivers.
Replacement/new-world integration, restic, scheduling/queue/retention and unified
UI remain open. Hot backup disabled. See
[real activation](./WORLDS_V2_REAL_ACTIVATION_2026-10-26.md).

The following entries describe earlier checkpoints and pending intervals, not
the latest real-run status.

Latest checkpoint: execution UI with exact confirmation, persisted original
request, unknown-result handling and fresh result/catalog checks now exists.
Actual synthetic React/Fastify browser3widths PASS, not real Minecraft. Permanent
world-activation idempotency closes the prior24h replay gap; old colliding scopes
fail closed. A further untouched-import/first-only-hook mismatch was fixed;
independent delta signoff completed after the reviewer's stated reset:
P1/P2/P3=0. Main remains disabled pending real loading/stage acceptance.
Final affected133PASS and current-source OS-process recovery4boundaries PASS
now recorded. Required next: real world loading and stage acceptance. Earlier
entries below are historical checkpoints, not the current completion statement.
See [execution UI](./WORLDS_V2_ACTIVATION_EXECUTION_UI_2026-10-26.md).

Real-loading harness pre-execution review is PENDING: last independent Sol High
call returned model-at-capacity. Source preflight and script syntax/lint passed;
no actual Java run. Two preflight P2 findings are independently closed; final
adapter-cleanup P3 fix awaits delta signoff. This is an acceptance dependency,
not a Windows ACL/CommandStore issue. Resume from
[real preparation](./WORLDS_V2_REAL_ACTIVATION_PREPARATION_2026-10-26.md), retaining
the current test grant and default-off main entry.

Latest timing disposition:100 affected tests PASS,exit0,3files; three-transition
roundtrip4720ms within unchanged5000ms after same-inspection proof reuse with
fresh head/journal/payload validation. The earlier94PASS/1FAIL report is preserved.
This is one module checkpoint, not a general performance guarantee or final V2
acceptance. No checks removed, timeouts raised, or worker limits changed.
See [timing evidence](./WORLDS_V2_TIMING_2026-10-26.md).
MUST_COMPLETE remains: exact multi-transition startup/supersession proofs,
OS-process interruption recovery, bounded startup/cancellation, strict activation
API/UI and real world-loading acceptance. The repeated executor remains unmounted.
User-approved future advanced/final reviewer is independent GPT-6.1 Sol High;
Astra disabled for subsequent LT acceptance, historical attribution unchanged.

Latest disposition: complete first-activation recognition and precise import
supersession are now implemented and mounted READ-ONLY at startup. This closes
the committed-first-activation verification gap, not the whole activation feature.
Intact committed evidence can recover success; partial/missing/contradictory
evidence stays gated. Historical active slots are never automatically repaired.
Source/delta reviews0/0/0;142 focused API tests and6 OS-process boundaries pass.
See [latest scope/evidence](./WORLDS_V2_ACTIVATION_RECOVERY_2026-10-26.md).

MUST_COMPLETE before write UI: repeated activation and original-world return,
exact legacy/archive-history support or explicit unavailable capability, strict
API/UI, partial-operation explicit recovery and real Minecraft acceptance.
No write executor is mounted. No unconditional skip of imported hashes exists.

First-activation executor candidate is now implemented/tested in isolation, with
verified pinned guard and config copies; still unmounted. The five real Node
crash cases intentionally leave every activation result gated on restart.
MUST_COMPLETE before production wiring: committed-history/supersession verifier,
explicit unknown recovery, repeated world switching, API/UI and real loading.
Do not claim that crash-gating PASS means functional recovery PASS. Three reviewed
P2 execution findings are fixed/closed; historical failed reports remain linked.

Schema10 durable intent and mandatory restart gating are now implemented and
independently reviewed within scope. This closes the intent-format gap only.
Actual chain continuity/guard validation, protected activation writer, recovery
and API/UI remain MUST_COMPLETE. No raw committed activation record authorizes
mutable content or bypasses original import verification. Initial failed tests
and review findings/repairs are retained in the activation checkpoint.

Read-only first-activation preparation and shared committed import verification
are implemented/reviewed, scoped P1/P2/P3=0. They do not enable switching.
MUST_COMPLETE: durable activation chain with explicit original-import linkage,
protection guards, config/active-pointer transaction and recovery; only verified
activation evidence may supersede the inactive full-tree hash requirement.
Previous active targets require that future chain, not a relaxed first-import
check. No automatic restart or unrelated recovery-cause clearing is allowed.
See [current evidence](./WORLDS_V2_ACTIVATION_2026-10-26.md). V2 IN PROGRESS.

# 2026-10-25 Worlds V2 identity integration — active implementation

## Current disposition after inactive-import integration

The temporary independent-review capacity block and schema-9 inactive-import
executor gap below are CLOSED within their reviewed scope. The new UI preserves
unknown requests even when later confirmation returns401/403. Independent Sol
High and advanced safety scoped reviews report P1/P2/P3=0. Earlier evidence and
the original transient failure record remain below.

MUST_COMPLETE for V2: activation/replacement and explicit interrupted-import
recovery; lineage-aware historical transaction supersession after legitimate
world changes; restic and protected credentials; durable schedules/queue and
per-world retention; four-tab UI and full localization; real browser/Vanilla
delivery acceptance. Consumed upload evidence currently remains protected and
occupies the existing three-slot staging budget; do not remove it until a
separately verified evidence/retention lifecycle exists. Unknown or missing
catalog/journal evidence stays gated. Legacy backup linkage remains unverified.

Folder transport is implemented using bounded stored ZIPs and the existing
server revalidation path. Browser support requires directory-selection support;
ordinary ZIP upload remains available. No arbitrary local filesystem API added.
No old LC2 experiment, P7 or unrelated component becomes a V2 prerequisite.

## Historical checkpoint (retained)

Schema9 journal preparation now persists future installation identity/bindings
and protects source ownership. Final journal-delta safety review is PENDING due
to independent reviewer usage limit; last persisted-state parser fix has95
affected tests PASS but is not independently re-signed. Keep mutations closed.
Actual inactive installation, catalog rollback reconciliation, OS crash tests
and activation/replacement remain implementation work, not completed features.

Random persistent lineage observation and read-only API are implemented, with
mutations explicitly unavailable. Remaining MUST_FIX before V2 write authority:
journal-persisted IDs before install; catalog rollback/loss cross-check outside
the sidecar; exact instance/world/revision/guard bindings; inactive import,
activation/replacement and crash reconciliation. Directory identity alone does
not prove content lineage; the current revision only observes level.dat.
Legacy backup association remains unverified and no historical records are
rewritten. These gaps do not reopen M3 or block unrelated local management.
See [V2 implementation and review bounds](./WORLDS_BACKUPS_V2_2026-10-25.md).

# 2026-10-25 Performance/shared locale follow-up

Navigation/Servers/common headings and Performance copy are fixed and verified;
demo Settings no longer queries protected stopped remote endpoints. This is not
full L1 delivery; untranslated remaining workflow bodies retain their active
tracking below. Upcoming UI/interaction feedback takes priority over repetitive
checks. Existing build/dependency warnings and historical evidence are retained.
See [current checkpoint](./PERFORMANCE_UI_I18N_2026-10-25.md).

# 2026-10-25 L1 continuation checkpoint

Console/lifecycle/readiness translation integration is verified in focused tests
and three-width Fake-data browser workflows. This does not resolve remaining
L1 whitelist/add-ons/worlds/backups/crash/error-copy work or full final review.
Source inventory682 Chinese literal candidates is lexical, not a translated
percentage. See [current L1 slice](./L1_CONSOLE_LIFECYCLE_2026-10-25.md).
No deferred native LC2 or remote feature was reactivated.

# 2026-10-25 UI2 appearance boundaries

UI2 implements two semantic palettes and runtime System/Light/Dark preferences.
Its visual/mock-browser evidence does not expand Minecraft, remote-access or M3
risk acceptance. No extra log subsystem, desktop packaging or business operation
was added. See [UI2 evidence](./UI2_WORKSPACE_THEMES_2026-10-25.md).

Existing L1 full-workflow translation remains MUST_COMPLETE: Japanese/Chinese UI2
controls and theme independence are verified, but older unlocalized workflow and
paused-remote text is not certified as complete. English preferences are retained.
Existing dependency audit/build warnings and old LC2 experiments remain tracked;
UI2 neither resolves them nor authorizes new risk waivers. Independent final UI2
evidence signoff is recorded in its report, separately from L1/M3 decisions.

# 2026-10-25 L1 active completeness and dependency notes

L1 is IN PROGRESS, not FINAL PASS. Remaining workflow translation, broad
three-language/browser coverage and independent Sol High final Review are
ACTIVE MUST_COMPLETE items, not an approved scope reduction or deferred delivery.
The independent reviewer returned a usage-limit error; do not substitute writer
self-signoff or another model. See [L1 checkpoint](./L1_I18N_2026-10-25.md).

Read-only dependency audit found existing advisory reports including critical
concurrently/shell-quote entries. All8 reported affected package versions match
pre-L1 HEAD; no i18next/react-i18next finding in that response. This is not a
risk waiver or security guarantee. Preserve audit/baseline evidence for separate
triage; do not force-upgrade unrelated runtime or suppress warnings. Production
build >500kB advisory remains visible. Prior M3 risks/evidence are unchanged.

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

# 2026-10-24 M3 restore deadline attempt2

Fixed-width4 fresh-proof I/O candidate implemented after read-only phase
attribution and independent Sol High design review. Both passes/limits/digest
order remain. Binding93 targeted tests plus updated quota-file36PASS; full
same-physical-fixture binding equality confirmed. Source review P1/P2/P3=0.
Formal360 PASS (m12-real-92214e67-2246-42e4-a476-f5ccd18225e6), including
original30000ms restore and actual persistent Manager worker rebuild. Formal
768/1440 also PASS (m12-real-4f0947b2-7914-4956-ad70-fc2eb3c93736), with
original30000ms, real persistent replay and clean Manager shutdown. All3
widths verified; final independent Sol High source/evidence review P1/P2/P3=0
closes the startup replay and restore browser blockers for this tested scope.
Affected API133PASS, latest binding36PASS, typecheck/lint/build/diffPASS.
No M3 FINAL PASS:
real NeoForge loading/frozen stage regression remain outstanding. No third
repair was used. New evidence is in
[bounded binding record](./M3_BOUNDED_BINDING_2026-10-24.md); all previous
failures remain. P7 STOPPED; no old CommandStore experiment or Git upload.

# 2026-10-24 M3 two-blocker candidate update (previous checkpoint)

`M3-STARTUP-RECONCILIATION-DEADLINE-001`: bounded pending-admission candidate
implemented; actual preserved Forge proof passed in39475ms while Fastify ready
in657ms and instance API stayed503 until verified. No global timeout extension.
Cancellation/monotonic-deadline/close-join checks and scheduler-after-ready
were independently reviewed (Sol High source P1/P2/P3=0). Fresh durable replay
acceptance is still required; the narrow historical-proof run uses memory
operation projection and leaves historical receipts unchanged.

`M3-RESTORE-UI-DEADLINE-001`: new diagnosis CONFIRMED backend transaction itself
took35714ms. Failure trace preserved under m12-real-659fd7b2-3828-477f-8b36-355c542bf10c.
Minimal repair attempt1 reuses operation-scoped pure NeoForge metadata facts
without caching physical evidence; related142 tests pass in batches after
correcting a fixture missing registration. Post-repair diagnostic backend
31687ms still fails original30000ms visible-success check; fix not complete.
Formal360 failed earlier at installation30000ms with TraceSAVED; no restore
or768/1440 formal PASS. Both failed runs closed owned Managers, zero Minecraft,
sources unchanged/ports released. No second speculative repair. Narrow the
remaining repeated fresh-proof cost before selecting another change; do not
weaken checks or raise deadlines. Latest candidate is not a stage PASS.
No M3 FINAL PASS, no wider classifier rule, no old LC2 experiment rerun.

# 2026-10-24 M3-F integration follow-up (historical checkpoint)

Current MUST_FIX before M3 FINAL:

- `M3-STARTUP-RECONCILIATION-DEADLINE-001`: Forge's six actual marker scenes
  passed, but final same-process reconstruction failed with
  `FST_ERR_HOOK_TIMEOUT` in app.ts onReady. A separate read-only profile proves
  fullchain + consumed proof alone exceeded the default 10s hook budget.
  Root conflict CONFIRMED; exact original-hook internal timing UNKNOWN. No
  repair attempt (0), no timeout extension or skipped identity checks. A bounded
  explicit startup architecture decision is needed; no repeated real run.
- `M3-RESTORE-UI-DEADLINE-001`: latest real HTTP 360px restore backend succeeded
  in about28.48s, but final visible success missed unchanged30000ms. Exact extra
  terminal verification/UI segment UNKNOWN (no failure trace). No repair
  attempt (0), no speculative rerun; 768/1440 and final broad API still pending.
  This is not the historical already-repaired install deadline issue.

Complete Web243/runtime39/focusedUI41 and static/build checks pass. Review's
source-only zero findings does not close either observed integration blocker.
NeoForge real marker lifecycle remains NOT RUN. All seven Forge/Vanilla test
children stopped normally, ports released, originals unchanged. Strict Perflib/
JVM diagnostic BLOCKED is retained independently. See the linked M3-F record
for exact run IDs, errors, evidence and scope; no M3 FINAL PASS is asserted.

Missing-consent restart tests have now been added (27 PASS at that checkpoint).
Forge/NeoForge lifecycle implementation and its committed-successor recovery
proof are under final validation; do not treat the old unimplemented status as
the latest code state. Final M3 status remains IN PROGRESS.

New browser findings: duplicate query keys and StrictMode abort/restart collided
with unchanged backend scan/read locks. Two local UI repairs and a 39-test
checkpoint established single delayed reads; the next run reached upload 201
and installation 202/verified bytes after correcting upload/read admission.
That run then exposed stale status timestamps after repeated unchanged runtime
probes. A minimal timestamp/stream-snapshot correction passed 39 runtime tests.
Independent review also required a shared fresh install proof to avoid competing
query/raw scans; cached and pending cases pass in the 41-test UI candidate.
Independent Sol High delta: P1/P2/P3=0. Final browser and stage evidence pending.

History is retained in [M3-F record](./M3_LOADER_LIFECYCLE_2026-10-24.md).
Old LC2 native stress failures remain DEFERRED and are not rerun or relabeled.
No generic diagnostic allowlist, larger timeout or weaker assertion is used.

# 2026-10-24 M3-INSTALL-RECONCILE-REGISTRY-001 — P2 fixed

Independent integrated review confirmed historical extended-loader installation
could skip restart physical verification after registration removal/type change.
One minimal repair retains strong checks from the persisted confirmation marker.
Six drift/missing-registration combinations preserve recovery/operation ID and
original bytes/journal. Final affected150 PASS/10 files; SolHigh delta P1/P2/P3=0.
Initial new-test contract mismatch52PASS/6FAIL is retained; corrected exact
interrupted/recovery contract is verified, no product weakening. Broad baseline
2788PASS excluded3 deferred LC2 native files and preceded this repair, so no
whole-repository PASS is claimed. Web236/contracts28/static checks PASS.
Nonblocking recommendation: explicit current-loader/missing-confirmation restart
test. Whole-M3 full regression/advanced Gate and real mod loading remain pending.
See [repair and evidence](./M3_INSTALL_RECONCILIATION_2026-10-24.md).

# 2026-10-24 M3-E deadline gate: fresh PASS after authorized attempt3

Explicit user approval authorized one extra bounded round for the SAME
M3-INSTALL-BROWSER-DEADLINE-001; count=3. Operation-local pure-content reuse
retains all eight full physical checks and owner/recovery/abort guards.
Final135 affected tests and static/build checks PASS; independent SolHigh code
delta P1/P2/P3=0. Fresh NON-TIMING run
`m12-real-1d6fc400-4dcb-4bc5-a9d7-0db7785dc934`:360/768/1440 PASS under
original30000ms, normal seven-manager cleanup, source unchanged, ports free,
no Minecraft. Specific deadline gate has fresh passing evidence; final
independent evidence review subsequently PASS, P1/P2/P3=0: all three original
30000ms trace assertions and persisted/restart/cleanup proofs independently
confirmed. Specific deadline blocker RESOLVED FOR CURRENT CANDIDATE.
Whole-M3 full regression/advanced Gate
remain PENDING; lifecycle extensions and actual mod loading are not claimed.
Prior failures and diagnostic-only run below remain historical, not rewritten.
No additional automatic repair/rerun. See [attempt3 report](./M3_OPERATION_SCOPE_2026-10-24.md).

# 2026-10-24 M3-E reviewed next implementation option

Operation-scoped successful pure-content reuse is conditionally accepted as
a design; every physical/authorization/transaction boundary must remain fresh.
No implementation or performance gain is claimed. This would be a further
round of the SAME deadline issue, requiring explicit exception to the two-round
stop; count remains2 until authorized implementation. No alternative root-cause
label, global cache, parallel physical reads or deadline relaxation.
See [concrete scope and bounded validation](./M3_INSTALL_OPTIMIZATION_DECISION_2026-10-24.md).

# 2026-10-24 M3-E single diagnostic: old failure not reproduced

One opt-in inert timing run `m12-real-1d913f05-d570-46ff-94ac-bb5cffe505e5`
passed unchanged360/768/1440 completion assertions, but is explicitly not
delivery acceptance.241 product source hashes unchanged; no third product
repair. Backend execution26.45–26.76s versus terminal save4–9ms and final
addons HTTP observation28–29ms does not support a long terminal-save stall
in this sample. Historical failure phase remains UNKNOWN; count2/HARD BLOCKER
is retained. Do not add another optimization or change30s based on one
non-reproduction. No second sampling run. See
[bounded timing evidence and next decision](./M3_COMPLETION_TIMING_2026-10-24.md).

# 2026-10-24 M3-E completion timeline clarification

Read-only review confirms browser polling responses continued at768; no
separate frontend defect is established. Operation updatedAt precedes durable
save completion and in-memory publication, so29.682s is a recorded timestamp
span, not precise browser/API-observable success latency. Failed768 trace and
response-state timing were not retained. Do not infer a new cause or reset
the two-repair counter. Next is a bounded diagnostic design review, not a third
repair or timeout change. No new tests/server/browser run was performed.
See [completion review](./M3_COMPLETION_REVIEW_2026-10-24.md).

# 2026-10-23 M3-E deadline — HARD BLOCKER, STOPPED AFTER 2 FIX ATTEMPTS

M3-INSTALL-BROWSER-DEADLINE-001 remains MUST_FIX for M3-E delivery. Attempt1
removed three adjacent identity captures; Attempt2 added one-identity-only,
role/hash-keyed bounded content validation reuse while retaining every physical
read/hash/stability gate. Final123 affected tests and static checks pass;
independent SolHigh code review found no new P1/P2/P3.

Fresh browser `m12-real-8047946f-a5b2-4a7b-8221-89ee59a7bab6` is BLOCKED:
360 PASS,768 failed unchanged30000ms UI completion assertion,1440 NOT RUN.
Backend operations succeeded28150/29682ms, but this does not satisfy UI gate.
Exact admission/poll/verification/render breakdown UNKNOWN; no independent
new root cause is asserted to reset the counter. Stop further source repairs
and reruns for this root pending technical-owner/architecture decision.

No data-integrity failure was demonstrated:768 target hash/stage consumption,
pinned guard and committed journal were verified separately.3 owned Managers
closed normally, recorded PIDs absent, zero Minecraft, unchanged source, free
ports. Original evidence and both historical BLOCKED runs remain preserved.
Do not revive LC2 native experiments or P7. See [M3-E report](./M3_PROTECTED_INSTALL_2026-10-23.md).

# Historical Attempt1 checkpoint — installation performance gate

M3-INSTALL-BROWSER-DEADLINE-001: real NeoForge install received202 but exceeded
unchanged30s browser completion assertion. Backend later succeeded86.740s;
protection/target hashes and source invariance independently verified. Browser
and normal-cleanup receipt stay BLOCKED. Scope: M3-E delivery blocker, not
proof of Minecraft crash, not a reason to revive LC2 experiments.
Nested backup payload was approximately2.9s; repeated identity closure scans
are a probable contributor, exact internal attribution UNKNOWN. Product
performance fixes1 (reviewed adjacent-proof deduplication; end-to-end effect
NOT RUN). Three repeated identity captures were removed inside execution;
fresh stage verification and all mutation/recovery boundaries remain.
Scoped57 tests PASS, independent SolHigh delta has no open findings.
Read-only inert-fixture timing: full identity3691.031/3676.308ms, one complete
binding1186.044ms. These are current isolated samples, not historical per-call
costs or a new browser PASS. Next assess internal duplicate closure parsing;
do not replace a complete proof with detection-only metadata or omit final
stability verification. No timeout/assertion relaxation or blind reruns. Details/raw evidence:
[M3-E](./M3_PROTECTED_INSTALL_2026-10-23.md).

New-loader private identity now binds argv and disabled directory. Older D
stages without these fields are intentionally rejected, not upgraded or
deleted; the existing3-record quota remains a limitation. Install code is a
candidate, not final engineering acceptance. Lifecycle writes and full-M3
advanced Gate remain pending. P7 STOPPED; no Git upload.

# 2026-10-23 M3-D staging boundary

New-loader inert upload validation and its private full-metadata revalidation
are implemented; actual protected installation/lifecycle/recovery and
compatibility admission remain open. Existing3-stage-per-instance quota
includes failed records; no new auto-cleanup/discard action exists. UI states
this bound explicitly. Do not confuse readable stages with consumable stages.
Real browser validates NeoForge upload-only, not Minecraft loading. Existing
audit/core-ZIP/strict-diagnostic/legacy failures remain unchanged. See
[M3-D checks and preserved intermediate failures](./M3_VALIDATION_STAGING_2026-10-23.md).

# 2026-10-23 M3-C private identity groundwork

Exact Forge/NeoForge registered dependency-closure capture is now implemented
and independently reviewed (zero open findings), with72 final delta tests.
This closes the private identity groundwork item only, not the entire M3
write gap. Mutation-time plan/environment/directory validation, persisted
staging/receipt metadata, compatibility admission and guarded transaction/
recovery integration remain required before opening writes. Existing profile
and API501 guards remain. No old native experiment was introduced or rerun.
See [M3-C delivery](./M3_ADDON_IDENTITY_2026-10-23.md).

# 2026-10-23 M3-B metadata delivery and release limitations

Read-only Forge/NeoForge declared TOML metadata is now bounded-engineering
PASS; compatibility evaluation, trusted write identity integration and real
user-mod load acceptance remain open. This supersedes only the older
"metadata NOT IMPLEMENTED" checkpoint, not historical failures.
See [M3-B evidence](./M3_MOD_METADATA_2026-10-23.md).

- RELEASE TRIAGE REQUIRED: root npm audit exit1,16 existing locked-package
  findings (2 critical/11 high/2 moderate/1 low), including critical
  concurrently/shell-quote. New smol-toml1.9.1 is not named in this audit.
  No audit fix/unsafe upgrade performed; preserve `m3-metadata-audit.json`.
  Assess actual build/dev/production exposure and apply reviewed upgrades
  with affected tests before claiming release/security Gate PASS.
- DEFERRED compatibility investigation: optional installed NeoForge universal
  core JAR probe rejected409 ADDON_JAR_UNSAFE by unchanged ZIP validation.
  Exact ZIP condition UNKNOWN, fix attempts0; raw log retained. Do not bypass
  scanner or infer all user mods invalid. Revisit with an identified actual
  mod fixture before expanding artifact compatibility/write acceptance.
- Existing old LC2/native and M2.1 strict diagnostic failures remain separate;
  none was rerun or rewritten by this read-only slice. P7 STOPPED.

# 2026-10-23 M3-A read-only delivery

Forge/NeoForge mod file inventory is now implemented and bounded-engineering PASS; metadata and all writes remain NOT IMPLEMENTED, not silently enabled. The readonly query cache issue and StrictMode429 were corrected and independently reviewed; original failed browser receipt is retained. Actual three-width final browser PASS, API scoped109PASS plus6-test mutation delta, fullWeb228PASS and static/build/diff evidence are in [M3-A report](./M3_READONLY_MODS_2026-10-23.md). M3 overall remains IN PROGRESS. The next work is loader-specific metadata/version validation, not LC2 native experiments or host counter repair. P7 STOPPED, no Git upload.

# 2026-10-23 NeoForge lifecycle checkpoint

Final-closure update: [M2.1 gate](./M21_FINAL_GATE_2026-10-23.md) records API2677PASS/148files with six explicitly deferred suites excluded, complete Web224PASS, contracts26PASS, lint/typecheck/build and 360/768/1440 real registration browser PASS. Adapter-final independent source gate has zero open findings; browser final independent evidence review subsequently PASS/zero findings after actual trace/session inspection by the independent Adapter reviewer; the initial reviewer quota failure remains historical. Strict real diagnostics and full-repository complete gate remain BLOCKED. [M3 inventory](./M3_SCOPE_2026-10-23.md) identifies Forge/NeoForge Addon support as a separate missing capability; existing Paper/Fabric functions should be reused.

Exact NeoForge26.3.0.95 adapter/real lifecycle is now BUSINESS PASS; previous missing-artifact and NOT IMPLEMENTED statements below are historical. See [real evidence](./M21_NEOFORGE_REAL_2026-10-23.md). Strict Perflib/OSHI, terminal and Log4j diagnostics remain BLOCKED; no classifier/system changes. Broader versions, stage/full repository gates and Adapter-final signoff are not implied. Deferred LC2 native failures remain independent; P7 STOPPED. No Git upload.

# Technical debt register

## 2026-10-23 M21 NeoForge offline supply resolves dependency blocker

User-supplied desktop files matched the three missing official checksums;
all30 metadata dependencies rechecked and official isolated install exited0.
The TLS download blocker below is resolved by verified offline supply, with
all old failure records preserved. No network/system workaround was applied.
Installed66-classpath plus2-game-artifact inventory is available, but complete
runtime closure remains PENDING_REVIEW. NeoForge production launch integration
and actual lifecycle acceptance remain open; installation is not lifecycle
PASS. See [new checkpoint](./M21_NEOFORGE_INSTALL_2026-10-23.md).

## 2026-10-22 M21 NeoForge preparation — BLOCKED precondition / NOT IMPLEMENTED adapter

NeoForge26.3.0.95's official installer/profile was statically verified;27 cache
dependencies are checksum-matched and3 remain missing after two TLS transport
failures (PowerShell WebException, curl35). A separate PowerShell long-path
failure was avoided with a fresh short test directory; no system change.
No NeoForge installer/server execution or production launch support is claimed.
Complete verified cache and the loader's full runtime closure before adapting
existing registration/runtime to its dedicated Server/classpath entry. This is
independent of Forge26.3's validated normal shutdown and the old LC2 native
debt. Raw logs, partial scenes and exact missing URLs remain in ignored
evidence. See [bounded checkpoint](./M21_NEOFORGE_PREFLIGHT_2026-10-22.md).

## 2026-10-22 M21 Forge bounded replacement validated

OfficialForge26.3/66.1.0 normal stop/restart now has REAL BUSINESS PASS, with
three normal Java exits and zero-launch Manager replay. This safely supersedes
the failing59.0.5 artifact route for the new bounded delivery; it does not repair
59.0.5 or rewrite its failed run. Exact59.0.5 managed launch is now refused while
identification/registration remain. M21-FORGE-COMMON-WATCHER-EXIT-001 no longer
blocks26.3/66.1.0 business delivery; support for59.0.5 stays unavailable.
Strict diagnostic/whole-repository gates remain BLOCKED, including separately
retained Log4j/Netty and network evidence. NeoForge's trusted native-main/
classpath integration is still NOT IMPLEMENTED, independent of this upstream
Forge issue. See [actual evidence and review](./M21_FORGE26_REAL_2026-10-22.md).

## 2026-10-22 M21 upstream candidate — prior limited scan corrected

Inspecting `.java.patch` as well as `.java` establishes a concrete repair
candidate: installed59.0.5 calls COMMON forceUnload in showGui, while official
26.3/66.1.0 places it at exit cleanup. The previous three-archive Java-only
search below did not cover this patch caller and is superseded on that point.
Exact26.3 binding support and negative tests passed65tests/3files, independent
SolHigh delta review P1/P2/P3=0. Official installer checksum/profile inspected,
not executed. Fresh install/preflight/real normal-stop/restart still pending;
M21-FORGE-COMMON-WATCHER-EXIT-001 remains open, original run remains BLOCKED.
Do not upgrade original worlds or claim static source evidence as real PASS.

## 2026-10-22 M21 watcher follow-up — cleanup closed, lifecycle blocker open

Captured isolated PID25020 was identity-checked and ended under the user's
continuation authorization; separate receipt records exitCode=-1/exited=true.
No Java processes were observed afterward. This closes the residual-process
cleanup action only, not the failed normal stop/restart or historical report.
The pending-cleanup wording below is historical and superseded here.
Official26.3/66.1.0 fmlcore/forge/fmlloader source inspection does not establish
an upstream-fixed normal shutdown path: SERVER-only normal unload remains,
and no forceUnload caller was found within those three archives. Other launch
dependencies and actual newer runtime remain unverified. Do not claim an
upgrade fix or rerun the known failing artifact without a concrete repair.
M21-FORGE-COMMON-WATCHER-EXIT-001 remains MUST_FIX for Forge lifecycle delivery;
artifact repair attempts remain0. See [follow-up](./M21_FORGE_REAL_BLOCKER_2026-10-22.md).

## 2026-10-22 M21-FORGE-COMMON-WATCHER-EXIT-001 — MUST_FIX before Forge lifecycle delivery

真实Forge59.0.5在freshUUID中启动/RCON正常，但stop后COMMON config watcher非daemon scheduler阻止JVM退出；重启进入RECOVERY_REQUIRED，本轮business/cleanup BLOCKED。已用debug.log将pool3归属到forge-common.toml，并静态确认关闭链只处理SERVER。与Perflib独立，不能延期后声称Forge生命周期可交付。需要已验证上游修复产物或另行审查的退出集成，不继续Native/CommandStore路线。已确认测试PID25020保留待明确清理授权；修复次数0。见 [精确证据](./M21_FORGE_REAL_BLOCKER_2026-10-22.md)。

## 2026-10-22 M2.1 Forge shim 适配更新

Forge shim精确依赖绑定与现有注册/启停链路已实现并通过134项受影响API测试、静态检查；本机81文件只读预检通过。**不等于真实Forge运行PASS**：freshUUID实际验收等待明确授权；NeoForge仍待实际产物/独立启动适配，不因官方ServerStarterJar可能自动安装而直接开放。见 [M2.1检查点](./M21_FORGE_SHIM_2026-10-22.md)。历史“Forge完全未实现”仅按此受限路径更新，旧Bootstrap/JVM args脚本路径仍不支持，不改写此前失败。

## 2026-10-21 M1.2 Servers 实际交付边界

添加/即时加载与仅注销登记的移除已完成真实前后端三档浏览器闭环，修正了Mock误标本地、Java缺失提示、最后实例移除后Java丢失、移除时选择/订阅/观察器/缓存收尾。最终run、测试和Review见 [M1.2](./M12_SERVERS_2026-10-21.md)。不再将“没有移除功能”列为当前缺口。

仍有明确边界：首个可信Java配置不是网页初始化；旧ID历史不删除，重新添加请使用新ID；不能证明停止的pending实例拒绝移除；Forge/NeoForge实际启动属于下一阶段M2.1。此处未扩展注册为任意文件删除，也未重新优化旧LC2原生路径。历史完整回归和严格宿主诊断失败全部保留，不因此阻塞独立M1.2功能，也不改写仓库Final Gate为PASS。

## 2026-10-21 M2 已验证类型业务交付更新

Vanilla26.3/Paper26.2/Fabric26.2真实多实例启停、双方各自重启不扰对端、RCON/seed/PID隔离、同键重放及三个新Manager进程重开均业务PASS；现有类型的M2功能可交付。严格诊断与全仓最终Gate仍BLOCKED：Perflib009/0x80070057、OSHI Process系统信息缺失、Paper版本提示/JOML警告保留；未修系统、未修改classifier，不能称无条件M2整体PASS。Forge/NeoForge仍是未完成M1受信启动描述前置，不伪称已支持。旧CommandStore技术债不重启、不阻塞独立功能，历史全API2510PASS/12FAIL不改写。完整范围/已解决脚本P2/真实run/限制见 [M2交付](./M2_DELIVERY_2026-10-21.md)，下方旧“真实多实例未验证”是历史记录。

## 2026-10-21 M2 重启与双协议实例更新

双Node协议实例隔离PASS、授权Vanilla真实start/restart/stop业务PASS，独立源码/证据Review均0 findings；原Perflib009/0x80070057严格诊断BLOCKED未改变。真实多Minecraft、新Paper/Fabric验收、Forge/NeoForge支持及完整阶段Gate仍待完成。新增双freshUUID验收脚本需明确新增实例授权后执行；不扩大原实例授权。见 [双协议](./M2_MULTI_PROTOCOL_2026-10-21.md) 和 [真实重启](./M2_RESTART_REAL_2026-10-21.md)。旧API2510PASS/12FAIL与全部历史原生现场保留，不因此重跑CommandStore。

## 2026-10-21 当前 Perflib 与 M1 分类

- M2游戏状态连接归属现已补齐，并完成授权Vanilla单实例真实启停/RCON业务PASS；双角色连接均核验到同一实际JavaPID。严格真实Gate仍因既有Perflib009/0x80070057 BLOCKED，未改classifier/系统，不能冒称M2完整PASS。多Minecraft实例、Paper/Fabric新真实验收及Forge/NeoForge仍独立待完成。见 [M2真实回归](./M2_GAME_REAL_2026-10-21.md)；下方“游戏端口未实现”保留为前一切片历史。

- M2已连接RCON socket的Windows进程归属检查已实现：发密码前精确核对服务端连接tuple/PID，实际隔离TCP正负例通过。其余游戏端口归属、跨Manager竞争与真实多实例验收继续待完成；旧“全部OS归属未实现”由此按角色细分，不改写历史证据。见 [RCON归属记录](./M2_RCON_PEER_2026-10-21.md)。

- M2同Manager游戏/RCON端口仲裁及发送代次保护已实现并通过专项/独立Review；原“多实例端口检查待完成”现在分为已完成的进程内互斥与仍待完成的OS监听者归属、外部竞争、真实多实例验收。不能将前者冒称后者。详见 [M2端口隔离](./M2_PORT_ISOLATION_2026-10-21.md)。

- 当前M1即时加载/隔离切片已完成，取代下面历史“热加载未实现”的状态；安全失败保留pending，不自动覆盖历史证据。详见 [M1即时加载](./M1_INSTANT_LOADING_2026-10-21.md)。
- M2首个Paper/Fabric热加载后启停集成已验证；真实多实例端口/进程/RCON归属、Forge/NeoForge启动描述与新鲜真实验收仍独立待完成，不能由Fake验证替代。见 [M2首片](./M2_LIFECYCLE_INTEGRATION_2026-10-21.md)。旧LC2原生路线不成为这些任务前置条件。

- `LC12-REAL-HOST-PERFLIB-001`：**ENVIRONMENT / DEFERRED**，非致命OSHI初始化异常；Minecraft Done/RCON/业务及正常exit0/null已证实。严格harness历史BLOCKED保持原样；此环境问题不再阻塞LC1/LC2业务或独立M1。修Windows次数0，指标可用性不作无证据推断。见 [专项调查](./PERFLIB_INVESTIGATION_2026-10-21.md)。
- 历史首次M1登记切片：完整Web220PASS；当时Forge/NeoForge启动描述、首次Java配置向导和热加载尚未实现。热加载已由上面的新切片完成，其他范围仍保留，不宣称M2整体完成。见 [M1历史记录](./M1_REGISTRATION_2026-10-21.md)。
- 下方旧“宿主阻塞M1”是此前顺序决定，现已由用户明确解除依赖；历史 full API失败、原生技术债和真实严格诊断失败不删除、不改写PASS。

## 2026-10-21 LC1/LC2 actual functionality vs host acceptance

LC1 actual configuration save/restart/effect and LC2 native RCON add/delete/
duplicate/missing/candidate checks PASS. Complete real acceptance remains
**BLOCKED — LC12-REAL-HOST-PERFLIB-001**, OSHI/JNA ServerMain Perflib009 ERROR/WARN,
explicit `0x80070057`; no Windows repair attempted (0). This is a host acceptance
blocker, not evidence of a failed LC2 mutation. New affected API232PASS;
independent SolHigh evidence review0 findings. Old native CommandStore remains
DEFERRED, unused and not retested. M1 not started under this request's sequence.
See [actual evidence](./LC12_REAL_VALIDATION_2026-10-21.md); all old failures remain.

Current checkpoint: 2026-10-21. Historical validation documents remain unchanged snapshots. This register and PROGRESS distinguish current blockers from deferred features and platform limits. A source review PASS does not resolve a failed runtime Gate.

## Current LC2 simplified contract (2026-10-21; supersedes old write prerequisites)

Standing authorization is now granted for real functional testing of registered Vanilla test instance `vanilla-26-3`, including its files/worlds/configuration/RCON and owned processes. No per-operation approval is needed there; see [scope and target binding](./TEST_INSTANCE_AUTHORIZATION_2026-10-21.md). Earlier approval requirements below describe prior checkpoints or other, ungranted instances. Actual real acceptance remains NOT RUN until performed; this authorization does not turn a test result into PASS.

The user explicitly authorized local single-send RCON add/remove, without the old native CommandStore/GuardStore/ACL chain or cross-crash exactly-once guarantees. The new production API and UI are implemented and scoped-tested, with final independent source review P1/P2/P3=0. See [current implementation and validation](./LC2_LOCAL_MVP_2026-10-21.md). Real Vanilla acceptance remains NOT RUN; full-repository green is not claimed. This does not resolve or remove any old failed test.

- Current local MVP: saved/live lists, selected-instance historical candidates, manual/candidate add, remove, result checks, UNKNOWN/no automatic resend, visible-page refresh and instance isolation. No on/off or denial-log candidate extraction in the final simplified scope.
- Still necessary: correct registered/owned instance and RCON generation, current local API guards, strict names/fixed commands, instance exclusion, one attempted send, verified response/file/runtime/log evidence, no automatic resend/replay. Configured authentication remains active.
- Real acceptance: use the already authorized registered Vanilla test instance; do not repeatedly request permission. Fake tests and static artifact text inspection do not prove actual RCON timing or real-server persistence.
- Old native route: DEFERRED, including its stronger durable receipt/guard/crash/capacity experiments. Earlier `MUST_FIX before any online write release` wording below describes that older contract; it is not a prerequisite for this newly authorized, deliberately weaker single-send contract. Historical NATIVE_OBSERVATION_DEADLINE/CLEANUP_BLOCKED scenes are retained and are not force-cleaned or reclassified PASS.
- LC1 Settings and LM1/LM2 remain independent. P7 remote remains STOPPED / OUT OF CURRENT SCOPE.

## Earlier local-first decision (2026-10-20; LC2 implementation status superseded above)

- Product scope: local, single-user-first server management. Phase 7 remote work is **STOPPED / OUT OF CURRENT SCOPE**, not PASS. Preserve existing remote code and evidence; do not activate or continue it without explicit renewed authorization.
- LC1 / Settings: reuse the existing configuration editor and its instance-bound safe save path. LC2 CommandStore, GuardStore and RCON are not Settings dependencies.
- LC2 old native CommandStore: **DEFERRED**. Preserve timeout, `CLEANUP_BLOCKED`, and historical regression records; do not routinely rerun the old interruption stress test. Whitelist read remains separate from online mutation.
- LC2 future local MVP direction: evaluate a bounded RCON add/remove path without a generic exactly-once transaction framework. Keep local request/origin checks, registered-instance and runtime checks, input validation, shared operation exclusion, no stdin fallback, and no automatic resend after uncertain response. Report `UNKNOWN` and allow manual refresh. Offline JSON editing is separate and requires trusted UUID data, confirmed stopped state, and protected saving. Neither write path is currently claimed delivered.
- Validation policy: run focused checks for small changes, affected-module checks at integration, and full regression/lint/typecheck/build at stage delivery. Preserve failures; never change assertions or timeouts to manufacture PASS.
- Current server-management work: existing registry supports the current registered-instance selection and Phase 5 Paper/Fabric integrations are historical deliverables. Forge/NeoForge launch targets and first-class registration UI are not implemented. Detection alone never authorizes launch.
- M1 read-only increment (2026-10-20): exact Forge 26.3 `ForgeBootstrap` marker is displayed as a medium-confidence detected type; lifecycle remains unavailable and NeoForge remains unrecognized. This does not close the M1 registration/launch debt.

## Historical LC2 native-gate snapshot (retained; superseded as current roadmap status below)

| ID | Work | State recorded at that historical checkpoint |
| --- | --- | --- |
| 1 | CommandStore dispatch-intent persistence and interruption | BLOCKED. The fresh dispatch selection reached command intent publication at 28.485s; by 32.057s directory creation had taken 2.421s and ACL-many was active. It hit the unchanged 50s deadline before a durable dispatch checkpoint. Exact inner await remains UNKNOWN. The fixture reported `NATIVE_OBSERVATION_DEADLINE` and correctly retained its scene with `CLEANUP_BLOCKED`; no command dispatch or recovery-reader failure was proven. |
| 2 | GuardStore crash/restart | Direct isolated selection now PASS (1 test, 41.82s; original 50s and zero-resend/recovery assertions retained). This closes only the guard checkpoint scenario, not CommandStore dispatch interruption. |
| 3 | Production RCON endpoint/managed-child binding | Candidate dedicated transport exists; concrete production observation/binding remains open. |
| 4 | Vanilla 26.3 whitelist response/save rules | Real command-response and durable-file behavior NOT VERIFIED. Fake results are insufficient. |
| 5 | Production member-write composition | Main supplies no member factory; mutations remain unavailable until dependencies pass. |
| 6 | Final integrated durability/security Gate | PENDING; independent source reviews do not substitute for runtime evidence. |
| 7 | Real isolated LC2 acceptance | NOT RUN; requires separate authorization. |
| 8 | Fresh green project baseline | BLOCKED. The LC1.1 full run remains historical at Contracts 18 PASS / API 2510 PASS + 12 FAIL / Web 207 PASS. Later focused repairs and passes do not replace that run; a fresh full regression is still required after the remaining LC2 blocker is addressed. |

## 2026-10-20 formal CommandStore stop-loss decision (historical checkpoint)

| Area | Current status | Meaning |
| --- | --- | --- |
| Saved-whitelist read | **ENGINEERING PASS** | Keep the verified read-only API and UI. This is not a claim that online member mutation works. |
| Online add/remove | **BLOCKED** | Do not expose production member mutations; LC2 overall is not PASS. |
| Existing native CommandStore route | **DEFERRED** | Stop repeated ACL/helper/native-writer/capacity optimization and the old interruption test loop. Preserve implementation, failed records, and the retained `CLEANUP_BLOCKED` fixture. |
| Replacement online-operation design | **NOT IMPLEMENTED** | No safe replacement has been selected or proven. Do not silently substitute ordinary file writes or assume SQLite is safe. |
| CommandStore failure | **Unresolved; exact inner point UNKNOWN** | `NATIVE_OBSERVATION_DEADLINE` and `CLEANUP_BLOCKED` remain factual historical outcomes. Namespace receipt was published; command receipt remained staged; no evidence proves RCON dispatch occurred. |

### Dependency boundary

The unresolved CommandStore route blocks only the current, unshipped LC2 online-write candidate. It is not a prerequisite for M1 server-type discovery/registration/switching, M2 controlled modded-server lifecycle, existing Phase 5 Mods / Plugins delivery, LC1.1's independent isolated acceptance, LM1 monitoring acceptance, or LM2 trusted-metric work. Settings uses its existing Properties API / `PropertiesGuardStore` / transaction journal path; that is distinct from LC2 `WhitelistGuardStore` / CommandStore and RCON, so no LC2 transaction subsystem is introduced into normal Settings editing. Do not gate those independent slices on CommandStore. A whole-project final gate still needs an honest treatment of the retained full-regression failures; independence does not turn those failures into PASS.

### Earlier LC2 reopening gate (superseded by current local-first decision above)

If online writes are reconsidered, first perform one bounded feasibility evaluation of a deliberately selected persistence design. Before any production wiring it must demonstrate: authenticated and validated request; registered instance and runtime-generation binding; shared lifecycle exclusion; durable pre-send intent; exactly-once dispatch behavior with no automatic resend after uncertainty; restart recognition of unfinished work; trustworthy outcome evidence; and UNKNOWN/recovery-required when evidence cannot prove the result. Assess Windows identity, permissions, crash consistency, and publication guarantees for any candidate such as SQLite. If these properties cannot be shown within the limited feasibility slice, stop and retain read-only behavior. This decision does not authorize that future implementation or real Minecraft acceptance.

### Next local-server roadmap

1. **M1 — Modded server discovery and registration:** inspect the current registry/adapter boundaries; implement controlled add, detect, register, and switch for Fabric / Forge / NeoForge one type at a time; define supported versions and capability flags; test invalid roots, identity changes, unsupported versions, and isolation between registered instances.
2. **M2 — Modded server lifecycle:** only for types whose M1 identity/runtime contract is verified, reuse the existing process supervisor, operation lock, startup/recovery gates, and stop handling; test launch identity, readiness, stop, premature exit, and restart reconciliation without changing user worlds.
3. **Mods / Plugins integration:** Phase 5 add-on management already has a historical Phase 5 Final PASS. Do not repeat it; run only compatibility checks needed for newly supported M1/M2 server types.
4. **LC1.1 independent acceptance:** verify the Vanilla configuration path in an isolated fixture; keep unknown fields read-only and preserve existing safe write rules. This is not gated by LC2.
5. **LM1 monitoring acceptance:** verify sources, freshness, and bounded history behavior for the implemented performance UI. Do not infer TPS/MSPT.
6. **LM2 trusted metrics:** continue source-specific TPS/MSPT and alert evaluation; leave unsupported metrics N/A.
7. **LC2 feasibility:** revisit only after the independent local-server work or on explicit reprioritization; old CommandStore remains deferred meanwhile.

The roadmap is ordered work, not a claim that M1/M2 have started or passed. The current Phase 7 status is STOPPED / OUT OF CURRENT SCOPE as stated at the top of this register. No Git publication, real-server operation, world mutation, or cleanup of retained evidence is authorized here.

## Deferred native and capacity research

| ID | Work | Current state / trigger |
| --- | --- | --- |
| 9 | Detached helper executes no script | The test-only detached bridge now passes its owned-parent-survival selection; this does not establish a production-equivalent helper-survival mechanism. |
| 10 | Helper survives parent termination | Requires execution identity and owned-child proof before any production use. |
| 11 | Default-parent/idle-handoff combination | Unverified current combination; not a substitute for ordinary native Gate. |
| 12 | Maximum 10000 command records | A later complete physical-capacity selection passed all 3 tests under the existing per-case limits. The earlier Attempt2 timeout remains historical; this narrow pass is not a fresh whole-project baseline. |
| 13 | Maximum root entries | Later physical-capacity selection passed all 3 cases; earlier dependent-stop evidence remains historical. |
| 14 | Native guard maximum-history cold open | Original deadline failure retained; research deferred outside MVP unless actually required by its path. |
| 15 | Combined maximum history/chunks/interruption | Not proven by separate successful small tests. |
| 16 | Compiled ACL D3 returned-index/WVT Gate | Deferred; required before selecting compiled path. |
| 17 | Compiled artifact provenance/native integration | Deferred with compiled path; no unreviewed binary substitution. |

## Configuration and whitelist scope

| ID | Work | Current state / closure requirement |
| --- | --- | --- |
| 18 | whitelist/enforce-whitelist configuration writes | Read-only until version-specific behavior and protected save are verified. |
| 19 | view/simulation distance writes | Read-only support boundary; no assumption all versions/loaders match. |
| 20 | Other versions/Paper/Fabric property writes | Unsupported rules remain unavailable. |
| 21 | Offline whitelist.json writes | Deferred outside online MVP; requires UUID identity, backup/publication/recovery evidence. |
| 22 | Batch/Paper/Fabric whitelist mutations | Outside MVP; independent future scope. |
| 23 | Configuration guard download/explicit rollback UI | Not implemented; no automatic rollback advertised. |
| 24 | Pending property receipt across navigation | Implemented session-cache receipt, same-key replay, attempt-aware rejection CAS, monotonic acceptance and Router Link. Final validation recorded in PROGRESS; full reload remains explicitly outside memory-cache retention. |

## Monitoring and world/addon scope

| ID | Work | Current state / closure requirement |
| --- | --- | --- |
| 25 | Live players in performance history | N/A until bounded trusted source integrated; separate Players API is not historical evidence. |
| 26 | Trusted TPS/MSPT | N/A; requires actual loader/version-specific verified source, never inferred from CPU. |
| 27 | Thresholds/notifications | Observation notices implemented, configurable threshold/notification policy not implemented. |
| 28 | Persistent monitoring history | Session-only bounded history; durable bounded retention not implemented. |
| 29 | Latest configuration/monitor real acceptance | NOT RUN; separate isolated authorization required. |
| 30 | Archived world reactivation/restore | Absent; archive data/guard retained. |
| 31 | Unsupported world layouts/loaders | Explicit support boundary; do not silently broaden Vanilla transactions. |
| 32 | Permanent addon deletion/automatic trash cleanup | Deliberately absent; restoration/evidence retention remain available. |

## Remote, tooling and platform boundaries

| ID | Work | Current state / closure requirement |
| --- | --- | --- |
| 33 | Tailscale remote | PAUSED, default off; real network changes not authorized. |
| 34 | Cloudflare remote | PAUSED, default off; domain/deployment and separate security Gate required. |
| 35 | Windows Playwright webServer teardown | Workaround: directly owned Vite process and explicit close; shell-tree root cause remains open. |
| 36 | Main frontend chunk over 500kB | Route-level lazy loading and error boundary implemented; final build size recorded in PROGRESS. |
| 37 | jsdom navigation/environment notices | Low-priority tooling debt; distinguish from product/browser failures. |
| 38 | Historical/current documentation ambiguity | This register + latest PROGRESS are current index; old FAIL/BLOCKED reports are preserved, never rewritten as PASS. |
| 39 | Windows directory fsync/arbitrary power loss | Platform limitation; no absolute durability guarantee claimed. |
| 40 | Hostile same-OS-user filesystem writer | Threat-model limitation; local evidence cannot prove deletion of all evidence never occurred. |
| 41 | Unknown binary/unstructured secret detection | Bounded capability, not a guarantee every arbitrary secret can be detected. |
| 42 | npm optional Vitest peer resolver | Existing legacy-peer-deps installation workaround; resolver root cause not fixed by application changes. |

## 2026-10-20 native evidence update

Capacity Attempt2 expanded independent full read-chain batching from two to eight while preserving ACL/identity/hash/chain validation, drain-before-release, order and original deadline. Focused command/receipt/coordinator: 42 PASS. Physical file: 1 PASS / 2 FAIL, exit1; command stages prepare2ms, open6540ms, admit19326ms, replay44310ms, then original 50s deadline. Dependent root-entry body stopped. Evidence: ignored `test-results/debt-closure-2026-10-20/capacity-attempt2.{log,json}`. Two repairs exhausted; no success claim or third blind repair.

Separate isolated owner observation: acquire4086ms, release2069ms, reacquire3916ms, release2056ms, exit0. This disproves a universally stuck release, not the failing cumulative test. Evidence: ignored `test-results/lc2-api-repair-2026-10-20/owner-release-timing.json`. It is diagnostic, not another repair.

No real Minecraft/world/remote/system modifications, Git publication, historical evidence deletion or green full-project claim is authorized by this register.

## 2026-10-20 reviewed native debt path update

Three direct gates now PASS without extending their deadlines: detached retained-parent survival 1 PASS (27.78s total); default scoped GuardStore roundtrip 1 PASS (39.75s test / 40.09s total); complete physical-capacity file 3 PASS (60.54s file total, original per-case limits unchanged). These supersede the corresponding unresolved direct checks, not historical failures or whole-project results.

Implementation: test-only detached Node bridge preserves the actual PowerShell PID/protocol and real survival/exit assertions; default GuardStore reuses the existing bounded ACL scope with quiescence before private publication; CommandStore read batches retain full physical namespace gates before and after drained batches plus every per-file identity/ACL/hash check. Independent scoped source review P1/P2/P3=0. Affected deterministic suite 67 PASS; API typecheck and changed-file lint PASS. Historical repair counters retained; new ordinary/capacity path is recorded as total historical repair 3, not a reset.

Affected crash validation remains BLOCKED: guard writer reached its durable checkpoint around 40s; a new reader reached stores-open at 6844ms, then the shared original 50s observation deadline expired. Raw error NATIVE_OBSERVATION_DEADLINE at apps/api/test/whitelist-native.test.ts:104. Cleanup refused deletion with CLEANUP_BLOCKED at line47 because the reader had not produced its terminal ownership/closure proof. Dispatch body was not executed (PRIOR_NATIVE_FAILURE_STOP); its reported failure is a dependent stop, not a distinct observed product fault. No claim that background helpers are all closed; fixture evidence retained. No further native run or destructive cleanup after this safety stop.

Evidence (ignored/local): test-results/lc2-debt-path-2026-10-20/{detached-survivor,native-scoped-roundtrip,capacity-batch-gate,native-scoped-crash}.log and corresponding result JSON. Original full regression 2510 PASS /12 FAIL remains historical; no new full-project PASS. Remaining work is cumulative crash/restart storage-path cost and safe reader closure evidence; exact internal bottleneck UNKNOWN. LC2 production and LC1.1 final Gate remain BLOCKED, remote PAUSED, real Minecraft NOT RUN; no commit/push/PR.

2026-10-20 cumulative crash timing investigation completed without rerun: writer checkpoint >40.066s; reader owner acquisition6844ms, stores-opened not observed before shared50s. Exact internal call and eventual owned reader/helper closure UNKNOWN; CLEANUP_BLOCKED retained. No proof recovery algorithm failed or dispatch ran. See LC2_CRASH_TIMING_2026-10-20.md. Next prerequisite is identity-bound prior closure evidence, then bounded stage observation; no speculative native repair or unsafe cleanup.

2026-10-20 new checkpoint: guard crash/restart now1PASS41.82s after formal request normalization fixture fix Attempt1; independent SolHigh0findings. Newly exercised dispatch path still50sFAIL before confirmed boundary, CLEANUP_BLOCKED retains fixture. Inner command publication step UNKNOWN, no unsafe shortcut/rerun. See LC2_CRASH_TIMING_2026-10-20.md. Whole debt NOT CLOSED.

## 2026-10-20 stop-loss classification (historical checkpoint; superseded by current local-first decision above)
Current production whitelist is readonly; candidate online CommandStore remains a real write dependency, not offline-only. MUST_FIX before enablement: durable intent/dispatch evidence, restart-safe idempotency, no resend, verified outcomes, production endpoint/rules/acceptance. DEFERRED outside readonly/monitoring delivery: current native dispatch50s optimization, offline writer/D3/unselected native modes and extreme combinations. SUPERSEDED: no unresolved storage path, because no safe replacement exists. Tests/evidence retained and no whole-projectPASS. Readonly API16PASS/Web8PASS. Details [decision](LC2_COMMANDSTORE_DECISION_2026-10-20.md); this classification supersedes blanket LC2 prerequisite statements above, not historical failures.

## 2026-10-20 dispatch default-scope validation
The dispatch fixture now opens `WhitelistCommandStore` with its production default collaborators; the previous run had injected timing wrappers and therefore did not exercise the scoped default. API typecheck and CommandStore unit tests pass (29/29). The one native dispatch test still fails at its unchanged 50s observation deadline: it entered `intent-publish` at 29.467s and did not emit the durable checkpoint. Error `NATIVE_OBSERVATION_DEADLINE` at `apps/api/test/whitelist-native.test.ts:104`; fixture cleanup reports `CLEANUP_BLOCKED` at `:47`. The exact child PID 8760 was absent on the subsequent exact-PID query. The test-owned temporary root remains preserved; read-only inspection found the namespace receipt and a staged command receipt, but no published command receipt. This narrows the unfinished work to `commands.admit()` / private publication, but does not prove which awaited call stalled or that a command was sent. No ACL compliance defect is established. The new default-scoped CommandStore candidate is not validated for native crash/restart; LC2 writes remain unwired and blocked. No repeat run, process termination, or evidence cleanup was performed. `git diff --check` passed; full regression and build were not run.
