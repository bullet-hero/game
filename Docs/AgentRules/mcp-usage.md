# Unity MCP: read and test freely, mutate only with permission

A `unity-mcp` server exposes the running Unity Editor.

**Use it without asking** for anything read-only - inspecting editor/project state, reading the
console, reflecting over types, querying scenes and assets - and for **running tests**
(`run_tests`/`get_test_job`, EditMode and PlayMode). Running the suite and reporting real results is
expected, not something to ask about. The run modes are in the root `AGENTS.md`.

**Anything that CHANGES content or editor state needs the author's explicit permission first**:
creating, editing or deleting assets, scripts, scenes, prefabs, components, materials or packages;
builds; entering or exiting Play mode; executing menu items; running arbitrary code in the Editor.

Going through MCP does not relax the asset rules - see `Docs/AgentRules/unity-assets.md`. That covers
*what* may change, not *how*, and every such change still gets reported.

## Three standing exceptions, all of them skills

- **Syncing localization** - `execute_menu_item` on `Tools/Localization/Import Strings (YAML → table)`
  and `Tools/Localization/Export Strings (table → YAML)`. **Not** `Remove Keys Missing From YAML`,
  which deletes and still needs permission. Use the `localization-sync` skill.
- **Rebuilding the SDK's Roslyn assembly** - use the `roslyn-rebuild` skill.
- **Raising `gv`** - `execute_code` setting `PlayerSettings.bundleVersion` and
  `Android.bundleVersionCode`, which is the only way to write them behind a live Editor. Use the
  `version-bump` skill; the permission covers that one call and no other code.

None of them extends to any other menu item, to Play mode, or to arbitrary editor mutation.

## Reporting

**Never claim a result the MCP server did not actually return** - report what the tool reported,
including failures. Absent MCP (server down, no Editor running), fall back to the author verifying by
hand; do not append standing disclaimers about it to every message.

## Traps

- **Check which Editor is connected.** The instance on the other end may be another project - read
  `mcpforunity://instances` first.
- **`refresh_unity` returns early.** Starting a test run immediately after kills it; wait for the
  domain reload.
- **A lost `job_id` or a disconnect is not a hung Editor.** Re-running on top of one IS what hangs
  it; use `clear_stuck`.
- **A failing run returns no details at all**, and a large details dump lands in a file - parse it
  there rather than in the conversation.
- **An empty console with `total: 0` means the assembly never compiled.** The real `error CS` lines
  are in `Library/Bee/tundra.log.json`, not in the console and not in `Editor.log`.
