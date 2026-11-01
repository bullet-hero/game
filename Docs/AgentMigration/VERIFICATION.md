# Agent pipeline migration verification

The migration preserves the existing instruction hierarchy and makes its maintained operational
paths independent of Claude. This record distinguishes observed results from static checks and
the final retirement stage. No commit, staging operation, push, or publication is part of this work.

## Scope and source preservation

- 116 existing instruction locations map to `AGENTS.md`: 90 in the parent, 25 in SDK, one in DocsPublic.
- All 114 Unity-managed Markdown assets moved through `AssetDatabase.MoveAsset`; all 114 recorded
  GUIDs were independently compared afterward and preserved.
- All 11 root rule headings, the seven rule applicability scopes, and the three standing MCP
  exception bodies were compared with the frozen source. No new author permission was added.
- Eight root and two DocsPublic skill definitions passed frontmatter checks. The author-only
  `.asmdef` rule remains; drafts stay outside imported roots until the author creates the assembly.
- Source recovery is private and byte-exact: 200 initially inventoried sources, 314 backup files
  including metadata, with source hashes and GUIDs independently verified by a reviewer. Follow-up
  IDE and run-configuration snapshots were acquired before their replacement or retirement.
- Curated memory accounting covers 65 Markdown inputs: 62 main topics, one website topic, and two
  indexes. Dispositions are 46 integrated, 12 already covered, five superseded with evidence, and
  two device-local. No raw transcript content was read or imported.
- The initial parent working tree contained 112 unrelated staged additions with missing working
  copies; all 112 original `AD` entries remain intact. The execution uses
  `chore/codex-pipeline-migration`. Additional new-file index entries were observed during the final
  check; their origin is not assumed and they were not reset or rearranged. No staging command was
  issued by the migration agents. SDK and DocsPublic changes remain separately reviewable in their
  repositories.

## Observed automated results

| Check | Command or observation | Result |
|---|---|---|
| Validator unit tests | `node --test Tools/AgentPipeline/validate.test.mjs` | 14 passed, zero failed or skipped |
| Frozen pre-move inventory | `node Tools/AgentPipeline/validate.mjs --phase baseline` | 200 sources, zero errors before asset moves |
| SDK before migration | `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj` | 2354 passed, zero failed or skipped |
| SDK after source-reference edits | Same SDK test project | 2354 passed, zero failed or skipped |
| Unity EditMode assembly | `Shared.Tests`, categories `1_very_easy`, `2_easy`, `3_normal`, `4_hard` | 990 passed, zero failed or skipped |
| Unity after retirement | `BH.Shared.Tests.CommentLimitTests`, EditMode pinpoint | One passed, zero failed or skipped |
| Built-game MCP source | `dotnet build BH.MCP/BH.MCP.csproj` | Build succeeded, zero errors |
| Built-game MCP transport | MCP initialize and tools/list through the configured adapter from root and deep folder | Both succeeded; no game launch or mutation |
| Project Codex config | `codex features list`, `codex mcp get bullet-hero --json` | Config accepted; stable multi-agent V2 enabled |

The SDK baseline and MCP build report three existing XML-comment warnings in SDK enum files. They
were present before migration and were not changed into an unrelated source cleanup.

The first Unity test-start client was terminated by its 20-second caller timeout. Editor state
subsequently showed no running job; its previous result had no retrievable counts. No stuck-run
clear was issued. The subsequent controlled run returned job `5b736932be4a4b9280cdb7f833ede2da` and
its completed summary supplied the 990/990 result above. A lost client response was not reported as
a passing run or used as permission to interrupt an owned run.

## Fresh Codex session observations

All four initial cases completed without edits, mutations, or test execution:

- Root: an explorer and independent reviewer completed the bounded checks. They reported the
  deep-folder context chain, eight root skill names, no-commit rule, author-only assembly creation,
  and exactly three standing Unity mutation exceptions.
- Deep GameEditor Agent folder: the runtime supplied the root, GameEditor parent, and local
  instruction texts at startup; the response distinguished that from files opened afterward.
- Standalone SDK: the runtime used local SDK instructions, identified `Tests/BH.SDK.Tests.csproj`,
  and explained the global format-generation obligation. Parent sources were recognized as optional
  Unity-project context. A pre-existing explanatory contradiction in `Versions/README.md` was then
  corrected to the already authoritative single global `ModelGenerations.Current + 1` counter.
- Standalone DocsPublic: the runtime found both local skills and the website-scoped lesson that
  hypothetical future in-game Markdown support does not constrain the current site.

These observations establish actual startup/context behavior. The validator's byte sums establish
only static size bounds. Current instruction chains remain below the configured 65,536-byte
budget without shortening or splitting the optimized folder documents.

## Independent review and corrections

Task review independently verified the initial acquisition hashes and metadata, skill semantics,
and source-supported corrections to stale changelog cross-references. Three Important findings
were fixed and scoped re-review marked all three addressed:

1. Historical-source exceptions must not hide an operational instruction/rule/skill target or a
   broken current link inside historical evidence.
2. Current rule links under `Docs/AgentRules/`, including documented inline paths, need validation.
3. Draft test source must remain outside imported Unity roots before the author-created assembly
   and its references are ready.

The corresponding negative fixtures demonstrated the broken cases before the validator fixes;
the current suite has 14 passing tests. The additional optional-context fixtures verify that a
fresh checkout can omit private local memory while required instructions cannot be exempted.
Historical source names remain factual evidence rather than becoming broken active dependencies.

## Final retirement acceptance

Final independent branch review approved the content gate with no new Critical or Important
finding. All five exact obsolete configuration paths were independently checked absent after
removal, and all 24 retired project-local files matched private backup hashes before removal.
The post-retirement cutover validator passes with 203 sources and zero errors; Node tests pass
14/14 and the SDK passes 2354/2354 again. The Unity comment-limit fixture passes 1/1 after the old
rule files were removed. Fresh post-retirement root and DocsPublic sessions both exited zero and
reported the new instructions, skills, permission boundaries, and correctly scoped memory lessons.
The root session returned explorer and reviewer reports covering the three key procedures and
corpus versus ordinary result handling. Its stderr recorded one early collaboration thread-store
spawn error before recovery; the successful final reports do not imply a warning-free runtime.
No project configuration was weakened to conceal that client-side diagnostic.

The empty legacy directory placeholders contain zero files. Automatic approval review rejected
their directory cleanup with `blocked by policy`; no further removal workaround was attempted.
These empty on-device directories carry no configuration and are not Git file artifacts. Global
Claude installations, other projects, curated source memory, and raw session history remain intact.

## Manual checks for the author

1. Start a new Codex session in Bullet Hero. Confirm the project roles and eight root skills are
   available; ask which rules govern a deep GameEditor change and verify the returned paths.
2. Open a moved `AGENTS.md` in Unity and follow its parent/rule pointers. Existing asset references
   should resolve to the same GUID; no new metadata should need to be authored.
3. In Rider, use `Codex High` or `Codex Medium`; confirm the terminal starts in the project and
   inherits the model selected in user settings.
4. Run standalone SDK or DocsPublic sessions when working there. Check the SDK local test command
   or the two documentation skills without relying on a parent checkout.
5. Review both staged and working-tree changes before the author's commit, including the completed
   plan rename. Existing index entries were preserved rather than reset or rearranged.

No gameplay visual result, store output publication, or live level edit was claimed for a migration
of instructions and documentation. Those product operations retain their ordinary author workflow.
