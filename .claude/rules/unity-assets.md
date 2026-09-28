---
paths:
  - "**/*.asset"
  - "**/*.prefab"
  - "**/*.unity"
  - "**/*.meta"
  - "**/*.mat"
---

# Editing Unity serialized assets

`.cs` code and text content (mostly `.md`) stay the primary medium - write a change there whenever it
can live there. This file governs the case where it cannot.

## What is allowed without asking

Only **small, inconsequential** edits: wiring up a reference, repairing a broken or dangling
reference, correcting a number, setting one field or array element.

**Report every such edit explicitly** - name the file and what changed, every time, no exceptions.

## What needs the author's permission first

Creating or deleting an asset, restructuring a scene or prefab hierarchy, bulk edits across many
assets, or any change whose effect is not obvious from a one-line description.

Going through the `unity-mcp` server does not relax this. The allowance covers *what* may change, not
*how*.

## Never create a `.meta` file

Unity creates them. A hand-written `.meta` invents a GUID and detaches the asset from everything that
referenced it.

## A write behind a live Editor is undone

Any write to a `.asset` while the Unity Editor is running - `git checkout` as much as `Edit`/`Write` -
is reverted by the Editor's next `SaveAssets`. Go through the Editor instead, and check the enum's
real values rather than assuming the ordinals.

## Measure the asset, not the comment

Before claiming what a preset or settings asset contains, read its YAML. Comments and docs drift;
the asset does not.
