# Codex setup for Bullet Hero

The project uses universal `AGENTS.md`, `Docs/AgentRules/`, and `.agents/skills/` instructions.
Codex adapters live in `.codex/`; the shared knowledge does not depend on a Claude installation.
Keep existing user model, effort, account, and permission settings. The Rider run configurations
offer High and Medium reasoning effort while inheriting the selected user model.

## First launch

Use the repository root as the normal starting folder. Start a new Codex session after changing
project instructions, skill definitions, or MCP settings; an existing session can retain its old
startup context and tool inventory. The app and CLI should use the same actual project folder.

```powershell
codex --version
node --version
dotnet --version
codex features list
codex mcp list
```

The migration was checked with Codex CLI 0.166.0, Node 24.13.1, and the existing .NET SDK. Project
configuration enables stable multi-agent V2 support, allows three simultaneous child threads, and
sets an instruction-chain budget of 65,536 bytes. It changes no global model or permission setting.
The four project roles are `project-explorer`, `project-worker`, `project-reviewer`, and
`unity-verifier`; their behavior is defined by `Docs/AGENT-WORKFLOW.md`.

The byte budget preserves the existing folder decomposition. It is the budget for automatic
startup instructions, not a model context-window limit or a ban on reading additional files.
Remeasure launch chains after changing folder instructions and verify actual discovery from the
launch directory. A root-launched agent must explicitly read deep-folder context before editing.
See [Codex instruction discovery](https://developers.openai.com/codex/agent-configuration/agents-md).

## Unity Editor MCP

The existing user integration `unityMCP` connects to `http://127.0.0.1:8080/mcp`. Keep one integration
for that server instead of creating a duplicate project entry. On another device, configure this
local integration through its Codex MCP settings after starting the project's Unity MCP server.

Check the server's custom-tool and instance resources, then project identity and Editor state.
The migration connected to Bullet Hero on Unity 6000.6.0f1 with MCP server 3.4.8. Those observations
are evidence for this execution, not mandatory version pins. A configured endpoint alone does not
prove that a live Editor is connected. If an already open Codex session lacks the tools, reconnect
or start a fresh session; an MCP protocol check can distinguish server availability from stale
client tool discovery.

Follow `Docs/AgentRules/mcp-usage.md` for standing permissions and `Docs/TESTING.md` for test modes.
Do not relax approval settings, fabricate metadata, clear a test run that still has an owner, or
interpret a client timeout as proof that the Editor stopped. Check state before retrying.

## Built-game MCP

The project `bullet-hero` stdio adapter replaces a machine-specific path to a missing versioned
build executable. Build the existing source adapter once after checkout or source changes:

```powershell
dotnet build BH.MCP/BH.MCP.csproj
```

The project configuration launches it with Node and `dotnet run --no-build --no-restore`. Its
launcher locates `BH.MCP/BH.MCP.csproj` while walking upward from the session folder, so root and
deep-folder launches use the same checkout without absolute device paths. Node and .NET must be
on PATH. Stdio initialization and tool discovery were verified from both launch locations.

Tool discovery does not launch the game, open a level, or authorize mutations. The game must be
running and connected for game-state operations. Use its read-only session status before deciding
what additional setup is needed; keep author permissions for application and level changes.

## Skills, submodules, and local references

Eight root skills are under `.agents/skills/`. DocsPublic owns two additional skills under its own
`.agents/skills/`: `bullet-hero-text-style` and `compare-translations`. Verify those from a fresh
standalone DocsPublic session; do not assume the parent skill catalog defines standalone behavior.
SDK and DocsPublic have local `AGENTS.md` context and do not require the parent checkout to read
their rules. References to the parent identify optional Unity-project context.

Curated knowledge is indexed in `MEMORY_INDEX.md` in this directory. Private board references and
machine output preferences are in ignored `.agents/local-context.md` when available. They are
optional local context and cannot override project permissions. New devices need their own local
values rather than someone else's absolute paths. Raw session transcripts are not a dependency.

## Recheck the pipeline

```powershell
node --test Tools/AgentPipeline/validate.test.mjs
node Tools/AgentPipeline/validate.mjs --phase cutover
dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj
```

Static checks account for sources, target links, GUIDs, and instruction byte budgets. They do not
replace a fresh runtime discovery check. From the root and a deep folder, ask Codex to report the
instructions it received at startup and those it read afterward. Ask an explorer and reviewer for
two bounded independent reports and verify both finish. For Unity, run the required test modes and
record discovered counts; no tests discovered is not a passing test suite.

## Recover a migrated source

Use the execution's private acquisition record and `manifest.json` source IDs to locate original
bytes and their hashes. Recover only the selected migration-owned files, preserving any newer
author work. A Unity-managed instruction move must retain its recorded GUID and follow the same
authorized asset workflow. Restore a client setting only from its own recorded backup; do not
reset a whole repository or submodule to roll back a documentation change. The original curated
Claude memory and raw session history remain on the device unchanged.
