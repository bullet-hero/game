# Universal project instructions and Codex pipeline implementation plan

> For agentic workers: follow the project's `execute-plan` procedure, execute the checked steps in order, and use subagents for independent work and review. The coordinator owns integration. No particular agent plugin is required to understand this plan.

**Goal:** Make the project's maintained instructions and knowledge independent of Claude, retain the existing documentation decomposition, and provide a verified Codex workflow with subagents and integrated curated project memory.

**Architecture:** Preserve the current folder hierarchy and knowledge boundaries. Move general rules and procedures to neutral locations, use `AGENTS.md` for folder instructions, and keep Codex configuration and role definitions in `.codex/`. Reconcile curated Claude memory into the closest existing authoritative documents instead of creating a second competing knowledge base.

**Tech stack:** Markdown, PowerShell, Node.js built-in modules, Codex CLI/app, TOML, Unity MCP, Unity Test Framework, and the existing .NET SDK tests. No new package dependency is required.

**Spec:** The accepted design and scope below are the specification for this plan. Execution began on 2026-11-01; checked steps have verification evidence in `Docs/AgentMigration/VERIFICATION.md`.

## Accepted design and scope

The author approved these decisions on 2026-11-01:

- Make project files universal where possible; use Codex-specific integration where portability is not possible.
- Keep the existing decomposition that was optimized with Claude. Do not use the migration as a reason to rewrite, shorten, merge, or further split all instruction files.
- Integrate curated local Claude project memory. Do not inspect or mine raw session transcripts.
- Use subagents for the work.
- Target a universal foundation plus Codex. Continued Claude compatibility is not required; obsolete project-local Claude configuration can be retired after verification.

Three approaches were considered. Rewriting the documentation hierarchy would discard prior optimization and is rejected. Maintaining two complete client-specific instruction trees would create duplicate authorities and is not required. The selected approach preserves the hierarchy and adapts discovery, references, skills, and runtime configuration.

Normal task autonomy remains the existing project's autonomy. Permission to plan this migration does not execute it or expand author-only operations. Do not add routine approval stops beyond the current rules, and do not ask again for an action already covered by an explicit author instruction.

## Context and measured baseline

The read-only audit found:

| Surface | Observed baseline | Migration treatment |
|---|---|---|
| Folder instructions | 116 `CLAUDE.md`: root 1, `Assets/Code` 88, `Assets/Addressables` 1, SDK 25, DocsPublic 1 | Preserve responsibilities and locations; map each to its universal destination |
| Unity metadata | 114 visible instruction `.md.meta` companions | Preserve GUIDs through the permitted Unity asset workflow |
| Rules and procedures | 7 root `.claude/rules` files, 8 root skills, and 2 DocsPublic skills | Preserve useful behavior; replace client paths and discovery assumptions |
| Claude hook | `.claude/hooks/plan_mode_autoapprove.mjs` | Retire; it relies on Claude's `permission_mode === "plan"` and is not a portable authorization policy |
| Curated memory | 63 Markdown files, 122,766 bytes: index plus 62 topics | Reconcile every topic and account for the index |
| Related documentation memory | 2 curated files in the Bullet Hero documentation-site alias: one index and one scoped feedback topic | Reconcile only into DocsPublic; keep the website-specific condition |
| Raw history | About 1 GB of session JSONL | Excluded, including bulk search or extraction |
| Codex | Installed CLI `0.166.0`; no project `.codex/` or `.agents/` at audit time | Verify installed capabilities again at execution time |
| Unity connection | `unityMCP` exists in user configuration, but Unity tools were not exposed in the planning session | Diagnose and verify connection; configuration presence is not proof of availability |
| Working tree | Existing unrelated changes, including Discord SDK, uninstaller, AvatarKit, and plans | Capture a fresh baseline and leave unrelated work intact |

The 32 KiB Codex default is a startup instruction-chain limit, not the model context window, a limit on ordinary file reads, or the total size of all 116 documents. See the [Codex instruction discovery documentation](https://developers.openai.com/codex/agent-configuration/agents-md). The root file is 29,163 bytes. A conservative static calculation over the current repository-root ancestor chains gives a maximum of 53,688 bytes. No measured chain exceeds 65,536 bytes. This calculation does not establish actual submodule root discovery or future memory integration size.

Start by validating `project_doc_max_bytes = 65536` in project-scoped Codex configuration. Remeasure the final chains, including applicable user guidance and separators, and observe actual runtime loading. If the budget is insufficient, adjust the measured project budget before proposing content changes. Do not silently raise a machine-wide limit or load every folder's instructions into every task.

The current `new-claude-md` skill already provides the desired policy: non-obvious knowledge, explicit parent pointers, links instead of duplicated facts, and detailed material in `Docs/`. Its roughly 60-line local-file guideline remains guidance; migration does not impose a new blanket line-count target or retroactively rewrite existing documents to satisfy it.

## Global constraints

- Preserve all 11 root project rules and the three standing MCP exceptions for localization sync, Roslyn rebuild, and the narrowly defined version update.
- Only the author commits unless explicitly instructed otherwise. This plan contains no commit, push, release, or publishing step.
- Repository prose and comments are English; conversation with the author is Russian.
- Preserve the SDK's first-class status, author-only assembly creation, UI placement rules, test attributes, naming contracts, and format generation/migrator requirements.
- Preserve current Unity mutation permissions. An agent role or a Codex hook cannot grant itself permission. If a required action lacks authorization, identify that concrete action and continue independent authorized work.
- Do not hand-write `.meta` files or invent GUIDs. Plan asset moves with their existing metadata; execute them through the authorized Unity workflow. Do not delete old instruction assets merely to make a rename appear complete.
- No changes to gameplay, serialization, generated models, frozen format snapshots, dependency versions, or package behavior are required by this migration.
- Do not touch credentials, account databases, or Codex SQLite memory/session internals. Do not ingest unrelated projects or raw Claude transcripts.
- Apply project-owned documentation changes separately within each submodule. Do not rewrite third-party vendor files to remove factual mentions of an AI product.

## Files and ownership

Paths in this table are execution deliverables; only this plan is created during planning.

| Destination | Responsibility |
|---|---|
| `AGENTS.md` and corresponding existing instruction folders | Existing root and local instructions with universal wording and working parent/context links |
| `Docs/AgentRules/{code-comments,dependencies,mcp-usage,sdk-format,tests,ui-toolkit,unity-assets}.md` | The seven existing rules, including their file applicability and standing permissions |
| `Docs/AGENT-WORKFLOW.md` | Context discovery from a root session, task handoffs, subagent ownership, shared Unity access, and maintenance rules |
| `.agents/skills/` | The eight existing procedures; `new-claude-md` becomes `folder-instructions`, with the other names retained |
| `DocsPublic/.agents/skills/{bullet-hero-text-style,compare-translations}/SKILL.md` | The documentation repository's two existing procedures, kept local for standalone discovery |
| `.codex/config.toml` | Portable project-scoped Codex settings verified against the installed runtime |
| `.codex/agents/{project-explorer,project-worker,project-reviewer,unity-verifier}.toml` | Thin Codex role adapters; general workflow remains in the universal documentation |
| `Docs/AgentMigration/manifest.json` | Source-to-destination accounting, repository ownership, expected metadata, and memory disposition |
| `Docs/AgentMigration/MEMORY_INDEX.md` | Searchable pointers to reconciled knowledge; no duplicated memory dump |
| `Docs/AgentMigration/VERIFICATION.md` | Actual static checks, runtime smoke results, evidence, and remaining limitations |
| `Docs/AgentMigration/CODEX-SETUP.md` | Reproducible local setup, capability checks, MCP connection, and instruction-budget reasoning |
| `Tools/AgentPipeline/validate.mjs` and `validate.test.mjs` | Narrow migration accounting, active-link, metadata, and static instruction-budget checks using Node built-ins |
| `.agents/local-context.md`, ignored | Only applicable machine-specific paths or private references; read conditionally and never treated as overriding project rules |
| Existing `Docs/Architecture/*`, `Docs/Issues/*`, `Docs/TESTING.md`, and `Docs/TROUBLESHOOTING.md` | Authoritative destinations for reconciled memory according to topic |

Instruction moves inside `Assets/Plugins/BH.SDK` and `DocsPublic` belong to those repositories. Inspect `BH.MCP`, `Assets/Plugins/UnityIntervalTree`, and `Assets/Plugins/UnityCollisionDetection2D` as separate roots for applicable maintained instructions and active links. Only migrate what actually exists there. Standalone submodule use must remain self-contained; no unconditional dependency on the parent repository's `Docs/` is permitted.

## Review focus

1. A root-launched session or child agent edits a deep file without reading its folder context. Task 3 defines discovery, and Task 8 observes it in fresh sessions.
2. A structurally valid instruction tree is truncated at startup. Tasks 2 and 7 measure static chains; Task 8 verifies actual loading.
3. Moving Markdown assets changes Unity GUIDs or breaks source diagnostics. Tasks 2 and 3 check mapping, metadata, and active references.
4. A remembered workaround becomes an unconditional current rule. Task 5 retains conditions and evidence and reconciles against current code.
5. Multiple agents race on one file or the live Unity Editor. Task 6 establishes ownership and a single Unity operator; Task 8 checks the handoff behavior.

## Ordered implementation tasks

### Task 1: Freeze source accounting and repository boundaries

**Files:** Create `Docs/AgentMigration/manifest.json`; inspect the old instruction/rule/skill paths, `.gitmodules`, project-local Claude settings, and relevant project integration entries in user configuration.

**Consumes:** Existing files, author decisions above, and the current working-tree state. **Produces:** A complete migration ledger used by every later task.

- [x] Record current Git status for the parent and each populated submodule without staging or resetting anything. Save the private source backup outside the repository; include only the instructions, rules, skills, configuration needed for recovery, and the curated memory files listed below.
- [x] Enumerate maintained files with `rg --files --hidden`, then inspect each populated submodule independently. Exclude generated/cache directories and third-party package contents from bulk editing. Inventory active references in source comments and diagnostic strings as well as Markdown.
- [x] For each instruction/rule/skill source, record `source`, `target`, `repository`, `sha256`, `disposition`, and applicable `metaGuid`. For rules, retain the original applicability patterns. Initialize target accounting before any move.
- [x] Inspect project-related global Claude MCP/hooks/skills only to identify required capabilities. Do not migrate all global preferences or modify Claude configuration used by other projects. A scheduled-task lock file alone is not evidence of a live scheduled automation.
- [x] Before scheduling Unity-managed instruction moves, verify read-only access to the correct Editor through the existing MCP integration. Resolve a missing project connection during preflight when possible; record an unavailable Editor as a concrete prerequisite for those moves. Task 7 performs the final integrated setup check, not the first connection diagnosis.
- [x] Record the 63 main memory inputs and the two curated documentation-site memory inputs by basename and hash; the private acquisition record can hold machine paths. Verify the site alias belongs to DocsPublic before using its scoped feedback. Do not enumerate session content to search for additional knowledge.

**Verification:** Every audited source has one explicit destination or a reasoned retired/local/duplicate disposition. Counts and hashes are regenerated from disk. Parent and submodule boundaries are explicit; no task depends on an unpopulated submodule being silently ignored.

### Task 2: Add narrowly scoped migration validation

**Files:** Create `Tools/AgentPipeline/validate.mjs` and `Tools/AgentPipeline/validate.test.mjs`.

**Consumes:** Task 1's manifest. **Produces:** `node Tools/AgentPipeline/validate.mjs --phase baseline|cutover`, returning exit code 0 for a satisfied phase and 1 with file-specific diagnostics otherwise.

- [x] Use only Node built-ins. Implement source/target accounting, active instruction/rule/skill reference checks, preserved-GUID comparisons, and static ancestor-chain byte measurement. Allow historical and migration-source references only by an explicit manifest disposition, not a blanket ignored directory.
- [x] Keep static byte calculations distinct from claims about actual Codex discovery. Accept an explicit repository root for standalone submodule checks and include applicable global guidance when evaluating a runtime launch case.
- [x] Add meaningful fixtures for a missing parent target, an unaccounted memory topic, a changed GUID, an active legacy link, and a chain that is over budget only when ancestor sizes are combined. A source-only reference in historical evidence must remain valid without masking an active broken link.
- [x] Run `node --test Tools/AgentPipeline/validate.test.mjs`, then `node Tools/AgentPipeline/validate.mjs --phase baseline`.

**Verification:** All named negative fixtures fail for the intended reason, their repaired counterparts pass, and baseline validation accounts for the existing source tree without requiring future targets to exist already.

### Task 3: Migrate instructions and rules without restructuring their knowledge

**Files:** Map existing `CLAUDE.md` to corresponding `AGENTS.md`; move the seven rules to `Docs/AgentRules/`; create `Docs/AGENT-WORKFLOW.md`; update active links, `.gitignore`, and affected source references.

**Consumes:** The source ledger and permitted asset-move workflow. **Produces:** One authoritative universal instruction hierarchy with the existing folder responsibilities intact.

- [x] Preserve each file's substantive content, parent relationship, and knowledge boundary. Change client names and loading claims only where they describe current operations. Do not rewrite historical statements that accurately describe past Claude work.
- [x] Before each Unity-managed move, account for its existing `.meta` and permission coverage. Preserve its GUID and verify the resulting asset/metadata pair. If Unity access is unavailable, prepare external rules and mappings first; leave affected moves pending rather than fabricating metadata.
- [x] Keep all seven rule scopes explicit in the root map and workflow: before editing a file, read the relevant rules and the nearest maintained folder context plus its parent pointers. Do not claim that a root Codex session automatically loads every nested `AGENTS.md`.
- [x] Replace active links in Markdown, skills, source comments, and diagnostics. Specifically update `Assets/Code/Shared/Tests/CommentLimitTests.cs` and `Assets/Code/Shared/Utils/LocalizationKeyFormat.cs` without changing their enforcement or runtime behavior.
- [x] Preserve completed plan contents and statuses. If a maintained navigation link needs correction, change only that link; do not replace historical tool names indiscriminately. Keep historical source references accounted for in the ledger.
- [x] Complete SDK and DocsPublic mappings within their own repositories. Store any rules needed for standalone use locally or use already authoritative local documentation; do not introduce parent-repository-only instructions.

**Verification:** Review semantic diffs for all 11 root rules and three standing exceptions. Run the validator's unit suite and accounting checks. All active targets exist, every moved asset retains its recorded GUID, and no gameplay or format snapshot change appears in the diff.

### Task 4: Port the eight root and two documentation procedures

**Files:** Create `.agents/skills/{version-bump,roslyn-rebuild,folder-instructions,localization-sync,kostya-churakov-style,execute-plan,changelog,add-test-assembly}/SKILL.md` from their existing equivalents; create `DocsPublic/.agents/skills/{bullet-hero-text-style,compare-translations}/SKILL.md` from `DocsPublic/.claude/skills/`; update `Docs/Plans/README.md` and DocsPublic's active references where necessary.

**Consumes:** Universal rules and the existing procedure behavior. **Produces:** The same eight root workflows and two DocsPublic-local workflows without a Claude runtime dependency. Local discovery follows the [Codex repository skill documentation](https://developers.openai.com/codex/skills).

- [x] Preserve triggers, preconditions, verification commands, and permission exceptions. Replace `.claude` paths and Claude-only tool names with a portable operation description and a Codex mapping where an exact tool is necessary.
- [x] Port `new-claude-md` as `folder-instructions`, retaining its non-obvious-knowledge threshold, parent pointer, registration, size guidance, and `Docs/` destinations. Do not turn it into a new mass-restructuring policy.
- [x] Keep `execute-plan` compatible with the established filename status lifecycle, author-only commits, and current format migration rules. Subagents receive bounded tasks and update the coordinator; optional installed plugins must not become new repository prerequisites.
- [x] Ensure `add-test-assembly` does not grant agents permission to create `.asmdef` files. Keep personal style references local where appropriate while preserving the skill's useful portable guidance.
- [x] Preserve the two skill contracts currently required by `DocsPublic/CLAUDE.md`: `bullet-hero-text-style` and `compare-translations`. Port their local references and register them in DocsPublic's universal instructions; do not make standalone discovery depend on the parent repository.

**Verification:** Start fresh root and standalone DocsPublic sessions. Confirm all eight root skills and both DocsPublic skills are discoverable in their intended scopes with the correct names and descriptions. Review `folder-instructions`, `execute-plan`, and `add-test-assembly` by asking for their procedure without executing mutations. No skill invokes the retired Claude hook or assumes unsupported tools exist.

### Task 5: Reconcile curated memory into project knowledge

**Files:** Update the existing topic documentation; create `Docs/AgentMigration/MEMORY_INDEX.md`; update the manifest and, if needed, ignored `.agents/local-context.md`.

**Consumes:** Only curated Markdown: the 63 main files under `C:\Users\vertoker\.claude\projects\C--Projects-Unity-Bullet-Hero\memory\` and the two documentation-site files under `C:\Users\vertoker\.claude\projects\D--Projects-Web-bullet-hero-docs\memory\`. **Produces:** Accounted, referenced knowledge with one authoritative home per fact and the original repository scope preserved.

- [x] Classify the 62 main topics and one DocsPublic-specific topic as integrated, already covered, superseded with evidence, or machine/private context; account for both original indexes. Record basename, hash, disposition, destination, and the reason. Nothing is discarded merely because it originated in Claude.
- [x] Compare each factual claim with the relevant current code, configuration, architecture document, or issue history. Keep dates and conditions for incidents, measurements, future plans, and rejected hypotheses. Prefer current evidence when a memory disagrees.
- [x] Put testing/import lifecycle and corpus recipes in `Docs/TESTING.md` or `Docs/TROUBLESHOOTING.md`; SDK, dependency direction, and prefab knowledge in the existing subsystem documentation; measured investigations in the relevant `Docs/Issues/*_HISTORY.md`. Locate a current level-authoring document before creating a missing topic document.
- [x] Preserve the distinction between corpus runs whose results should be read from disk and other EditMode runs that may need status polling. Do not generalize either observation into a universal polling rule. Do not confuse `Docs/TESTING-LOCKS.md` behavior contracts with exclusive access to the live Unity Editor.
- [x] Keep machine paths, obsolete tool quirks, private reference-board links, incidental quotations, and session UUIDs out of shared instructions. Retain applicable local context in the ignored file; keep full provenance in the private backup, not Codex database internals.
- [x] Add only genuinely missing, broadly applicable constraints to folder instructions. Link detailed knowledge rather than attaching all memory to the root instruction file. Keep the DocsPublic `no-speculative-constraints.md` feedback scoped to its website: hypothetical future in-game Markdown import must not constrain the current documentation site. Do not generalize it into a global rule, mine transcripts, or import unrelated project aliases.

**Verification:** All 62 main topics, the DocsPublic topic, and both original indexes have a recorded disposition. Every integrated destination is readable from the relevant repository's topic index and applicable folder map; keep DocsPublic's topic pointer in its own repository. Inspect the proposed superseded/local decisions and the known polling/future-plan cases explicitly. Search the shared additions for leaked session identifiers or machine-specific paths.

### Task 6: Define bounded multi-agent work and thin Codex roles

**Files:** Update `Docs/AGENT-WORKFLOW.md`; create `.codex/agents/{project-explorer,project-worker,project-reviewer,unity-verifier}.toml`.

**Consumes:** Preserved author permissions, universal context discovery, and current supported Codex role schema. **Produces:** A reusable task handoff contract and four thin role definitions.

- [x] Keep the parent agent as coordinator: it clarifies intent, assigns ownership, checks evidence, integrates changes, and reports to the author. Delegate independent investigations and disjoint edits; keep dependent short work local.
- [x] Give each child the task goal, repository/worktree, owned paths, relevant instruction/rule references, input facts, expected deliverable, verification command, and explicit boundaries. Do not assume it inherits the entire coordinator conversation or already knows the project rules.
- [x] Define `project-explorer` for bounded reading, `project-worker` for owned changes, `project-reviewer` for independent evidence-based review, and `unity-verifier` for serialized live-Editor checks. These are operating contracts, not independent sandbox permission grants.
- [x] Permit parallel edits only on disjoint owned paths. One operator at a time controls the live Unity instance; no worker changes C# files during a corpus run. The coordinator integrates shared root instructions, rule indexes, and migration manifests sequentially.
- [x] Use standalone TOML role files with supported `name`, `description`, and `developer_instructions` fields, following the [Codex custom agent schema](https://developers.openai.com/codex/subagents/). Point to universal workflow documentation rather than duplicating it. Do not pin an unverified model alias or introduce arbitrary per-role model/effort changes; existing model selection stays in effect unless the author changes it.
- [x] Reuse an existing isolated checkout if one is available. If isolation is needed for future execution, establish it through supported repository tooling after recording the dirty tree; do not move or reset the author's current work.

**Verification:** In a fresh runtime, ask an explorer and reviewer to inspect two disjoint instruction topics and report the files they read. Verify the coordinator can receive and integrate both reports. Inspect that role files parse and all paths resolve. Review a simulated overlapping-path or Unity request and confirm it is routed to one owner without performing a destructive operation.

### Task 7: Configure and document actual Codex capabilities

**Files:** Create `.codex/config.toml` and `Docs/AgentMigration/CODEX-SETUP.md`; adjust user-level integration only if a necessary setting cannot be scoped to this project.

**Consumes:** Final instruction sizes, installed Codex capabilities, existing Unity MCP configuration, and the role definitions. **Produces:** Reproducible setup without machine credentials in the repository.

- [x] Check `codex --version` and `codex exec --help` against the documentation linked below. Verify project configuration trust and precedence in the actual CLI and app rather than assuming one runtime's behavior proves the other's.
- [x] Start with project-scoped `project_doc_max_bytes = 65536`; remeasure all relevant launch chains after memory integration. Include any user guidance actually loaded. If more space is needed, choose and record a sufficient measured project value rather than changing the content hierarchy by default.
- [x] Enable or verify subagent capabilities using supported configuration for the installed runtime. Preserve existing user model, reasoning effort, sandbox, and approval settings. Do not add a Claude-style plan-mode auto-approval hook or weaken permissions to resolve a connection issue.
- [x] Verify the existing `unityMCP` endpoint, Editor package, running Editor connection, exposed tools, and project identity. Repair only the missing project integration. Avoid duplicating an already configured server under a second name.
- [x] Document environment checks, restart requirements, reading the ignored local context file, and the headless SDK fallback. Do not claim that successful headless SDK tests cover Unity-dependent behavior.

**Verification:** The configuration is accepted by the installed runtime; roles and skills are visible after restart; final startup chains fit the effective budget. A Unity read-only query identifies the correct Bullet Hero instance and a real test job is available. If unavailable, record the exact failure and keep Unity-dependent acceptance pending.

### Task 8: Verify discovery, preserved behavior, and memory use

**Files:** Populate `Docs/AgentMigration/VERIFICATION.md`; update the manifest with actual evidence.

**Consumes:** Tasks 2-7. **Produces:** Evidence that the migrated pipeline works in realistic fresh sessions.

- [x] Run `node --test Tools/AgentPipeline/validate.test.mjs` and `node Tools/AgentPipeline/validate.mjs --phase cutover`. Expected: all fixtures pass, every source is accounted for, no broken active link or unexpected GUID change, and reported chains fit their configured budgets.
- [x] Run fresh instruction checks from the repository root, `Assets/Code/Services/GameEditor/Agent`, `Assets/Plugins/BH.SDK`, and `DocsPublic`. For example, from the parent root use `codex exec --ephemeral -C . "Read only. Report the project rules, relevant context paths, and permissions for a change in Assets/Code/Services/GameEditor/Agent. Do not edit files or run mutations."` Use each listed directory as the working directory in its own launch case.
- [x] In the deep-folder case verify both ancestor and local rules are visible. In standalone submodule cases verify no parent-only link is required. In the root-launched case and a fresh child verify the explicit folder-context reading procedure works. Record observed files and constraints, not merely an agent's claim that it has context.
- [x] Ask fresh sessions for headless SDK testing, format-change obligations, corpus-result handling, and a known memory-derived subsystem trap. Check answers against their authoritative destination documents and require concrete source paths. Do not embed the expected answer in the question.
- [x] Run `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj`. Expected: a nonzero discovered test count, zero failures, and an actual recorded result. `dotnet test BH.SDK.csproj` is not an acceptable substitute.
- [x] Through the verified Unity connection, run the modes and exact category/assembly filters required by `Docs/TESTING.md` for affected project code. Include the comment-limit enforcement tests after their diagnostic path change. Run vendored package suites only if those packages were actually modified. Record passed, failed, skipped, and discovered counts.
- [x] Recheck moved Markdown assets in Unity for preserved GUIDs and missing references. Give the author concrete manual checks for opening the moved instruction assets, following their parent/rule links, and launching the normal project workflow. Do not claim a UI/gameplay check that was not performed.

**Verification:** Every acceptance row has a command or observed runtime result. Unavailable Unity tests stay explicitly pending; successful static checks alone do not close the migration.

### Task 9: Retire Claude-only project integration and complete the handoff

**Files:** Remove accounted obsolete project `.claude` configuration, old instruction paths, and obsolete hook registration; finalize `Docs/AgentMigration/*` and this plan's execution record.

**Consumes:** Verified replacement paths and the private source backup. **Produces:** One operational universal-plus-Codex pipeline with no active dependency on Claude.

- [x] Remove the project-local Claude hook/settings/rule/skill remnants only after their destinations pass verification. Preserve any not-yet-migrated source until its specific dependency is resolved. Leave global Claude installations, other projects, and raw session history untouched.
- [x] Repeat the active-reference scan after removal. Remaining Claude mentions must describe historical facts or explicit migration sources, not executable paths, current rules, required tools, or misleading diagnostics.
- [x] Compare parent and submodule diffs with Task 1's baseline. Include only migration changes in the handoff; do not stage, revert, publish, or reset unrelated changes. The author remains responsible for commits and submodule revision integration.
- [x] Finalize the source/target and memory ledgers, setup instructions, rollback instructions, and actual verification record. On verified completion, rename this plan with `_COMPLETED`; otherwise leave unchecked work active or use the established failed/cancelled convention with the reason.

**Verification:** Fresh Codex sessions and the affected test checks still pass without `.claude`. Every retired source is recoverable from the private backup and accounted for. The final report separates completed checks from pending author or environment-dependent checks.

## Parallel execution and review order

Task 1 precedes all content moves and records the initial connection state. After validation exists, instruction/rule migration, skill migration, and memory reconciliation can use separate workers with disjoint ownership. The coordinator integrates their shared links and manifest entries sequentially. Role/setup work consumes the resulting universal interfaces; final smoke checks follow integration. One independent reviewer checks semantic rule preservation, memory dispositions, and the final parent/submodule diff before retirement.

Do not run several Unity operators or have a child overwrite another child's instructions. Assign one repository root per worker where practical. A blocking asset permission or missing Editor connection does not prevent independent documentation and source-accounting work.

## Rollback and recovery

Recover only the migration's owned files from the recorded source snapshot and mapping, preserving Unity GUIDs and unrelated working-tree edits. Disable or remove only newly added project Codex settings and roles; restore the original project-local Claude paths if a rollback is requested. Do not use `git reset --hard`, `git clean`, blanket checkout, or submodule resets. Back up any user-level setting before a necessary local integration edit and restore only that setting.

## Out of scope

- Mining the approximately 1 GB of Claude session transcripts or importing unrelated project memory.
- Redesigning the existing documentation decomposition or enforcing a new global line-count target.
- Maintaining a second operational Claude pipeline after verified cutover.
- Changing gameplay, serialized formats, dependency versions, release infrastructure, global model policy, or account authentication.
- Committing, pushing, publishing, deploying, or uninstalling Claude from the device.
- Writing directly to Codex's memory/session databases or treating a private transcript archive as startup instructions.

## Source guidance

- [Codex instruction discovery and configurable byte budget](https://developers.openai.com/codex/agent-configuration/agents-md)
- [Codex repository skill discovery](https://developers.openai.com/codex/skills)
- [Codex custom subagents and inherited capabilities](https://developers.openai.com/codex/subagents/)
- [Codex configuration reference](https://developers.openai.com/codex/config-file/config-reference)
- Existing project contracts: `CLAUDE.md`, `.claude/rules/*`, `.claude/skills/*`, `Docs/Plans/README.md`, `Docs/TESTING.md`, and `Docs/TESTING-LOCKS.md`. These source references intentionally identify the pre-migration baseline; implementation updates active consumers through the manifest.

## Execution outcome

Executed and verified on 2026-11-01; see `Docs/AgentMigration/VERIFICATION.md` and
`Docs/AgentMigration/CODEX-SETUP.md`. The optimized 116 instruction locations and 114 Unity GUIDs are
preserved; 10 skills, seven rules, four Codex roles and 65 curated memory inputs are accounted for.
Final cutover: 203 sources, zero errors. Tests: 14 Node, 2354 SDK, 990 Unity Shared, plus the
post-retirement comment fixture.
Independent final content review approved; no commits, pushes or publications were performed.
The old configuration files are absent. Empty legacy directory placeholders remain because their
cleanup was blocked by automatic approval policy; they contain no files and are not Git artifacts.
One recovered collaboration thread-store diagnostic in the post-retirement CLI smoke is recorded
in the verification file rather than represented as a clean runtime log.
