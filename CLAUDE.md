# CLAUDE.md

Operational guide for working in the `OriginalCircuit.Mech.GLTF` repository. Read this fully
before starting work, and re-read it after any context compaction.

`OriginalCircuit.Mech.GLTF` is a pure-managed **C# (.NET 10)** library for reading and writing
**glTF 2.0** (`.gltf` + `.glb`), and for translating between glTF and the
`OriginalCircuit.Mech.STEP` tessellation output. MIT licensed. No native dependencies, no
P/Invoke. Must build and run on Windows, Linux, and macOS.

Its primary job is to **export** the mesh/material/node contract produced by
`OriginalCircuit.Mech.STEP.Tessellation` to glTF 2.0 (so STEP/CAD models — e.g. PCB
components — can be viewed and shared in the glTF ecosystem). A secondary, lower-priority job
is **importing** a glTF mesh back into a faceted STEP solid.

The full design, milestone plan, and the detailed translation mapping live in `dev/` — read
those next:
- `dev/CLAUDE_CODE_BRIEF.md` — mission, scope, architecture, milestones, first task.
- `dev/TRANSLATION_LAYER.md` — the verified, exact STEP ↔ glTF mapping reference.

This file governs *how* to work; the `dev/` docs govern *what* to build.

---

## Non-Negotiable Project Invariants

These mirror the sibling `OriginalCircuit.Mech.STEP` repo and override convenience. If a
change would break one of these, stop and ask rather than working around it.

- **Pure managed, zero native dependencies.** No P/Invoke, no native binaries. The writer
  uses only the .NET 10 BCL (`System.Text.Json`, `System.IO.BinaryWriter`). Before adding any
  NuGet dependency, verify it is pure-managed AND its license is MIT-compatible; prefer a
  hand-rolled implementation and note the decision. (Decision already made: **hand-roll** the
  glTF writer — see the brief. `SharpGLTF` is a license-cleared fallback, not a default.)
- **The glTF core has no STEP dependency.** `OriginalCircuit.Mech.GLTF` is a general glTF 2.0
  library and must not reference any `OriginalCircuit.Mech.STEP.*` package. The STEP coupling
  lives only in the bridge project `OriginalCircuit.Mech.GLTF.Step`. Keep this split clean —
  it mirrors STEP's Core-vs-Schema separation.
- **Spec-correct output is the defining test.** Every emitted `.gltf`/`.glb` must pass the
  Khronos **glTF-Validator** with zero errors. This is the golden gate; build it first (see
  Milestone 0) and keep it green for every fixture at every step. The validator is a dev/CI
  tool (Node/Dart) — it is NOT a runtime or library dependency and does not violate the
  zero-native invariant.
- **Deterministic output.** Given the same input and options, the writer produces byte-stable
  bytes (stable ordering, invariant-culture number formatting), so snapshot tests are reliable.
- **Do not invent data.** glTF attributes are 32-bit float; STEP positions are double. Narrow
  faithfully, recompute `POSITION` min/max from the narrowed floats, and re-normalise normals.
  Never fabricate normals/UVs/materials the source did not provide.

---

## Relationship to OriginalCircuit.Mech.STEP

This library consumes the **public tessellation contract** from the sibling repo at
`D:\src\OriginalCircuit.Mech.STEP` (namespaces `OriginalCircuit.Mech.STEP.Tessellation` and
`OriginalCircuit.Mech.STEP.Geometry`): `SceneNode`, `TriangleMesh`, `MeshPart`, `Material`,
`Rgba`, `Vec3`, `Matrix4`. Treat it as a stable external contract — consume it through its
public API; do not reach into STEP internals.

- During development, reference the STEP projects either via their NuGet packages
  (`OriginalCircuit.Mech.STEP.Tessellation`, which transitively brings `.Geometry/.Schema/
  .Core`) or, before they are published, via a `ProjectReference` to the sibling repo's
  `.csproj` files / a local package feed. The bridge project documents which.
- If the bridge needs something the contract does not expose (e.g. per-face transparency, or
  raw `Matrix4` elements), that is **upstream work in the STEP repo** — note it in the
  progress file and raise it, do not fork the contract.

---

## Git Commit Strategy

Commit after completing each logical unit of work, each bug fix, each feature, each test
addition, and final documentation.

- **Never reference AI/LLM/agent usage in commit messages** — not Claude/Anthropic, and not
  the *process* either (no "agent", "multi-agent", "workflow", "adversarially verified", etc.).
  Describe the change and the technical reasoning only. Do not add `Co-Authored-By` lines. Use
  the default system git user.
- Concise, imperative subjects ("Add GLB binary writer", "Map STEP materials to PBR"). Body
  only when the change needs explanation.
- One logical change per commit; do not bundle an unrelated refactor into a feature commit.
- Never commit with a failing build or failing tests. The glTF-Validator gate and the build
  must be green before every commit.
- Obey `.gitignore`. Do not commit `bin/`, `obj/`, generated artifacts, exported sample
  `.glb/.gltf` scratch, or planning/review/progress markdown. The committed markdown is only
  real end-user/project documentation (README, CONTRIBUTING). The `dev/` planning docs are
  gitignored.

---

## Context Window Management

Your context window will compact as needed. Do not stop working because context is getting
full, do not warn about token limits, do not ask to "continue in a new session", do not
preemptively summarise. Keep working continuously until the entire task is complete, across as
many compaction cycles as it takes.

After a compaction, re-read this file, `dev/CLAUDE_CODE_BRIEF.md`, `dev/TRANSLATION_LAYER.md`,
and the progress file, then continue from where you left off.

Maintain a working progress file (`dev/PROGRESS.md`, gitignored — do NOT commit it). After
each completed unit of work, update it with what is done and what is next, so re-reading it
after a compaction re-establishes where to resume.

---

## Working Method

- **M0 gates everything.** Build the glTF document model and a writer that emits a minimal,
  **glTF-Validator-clean** `.glb` (and `.gltf`) for a hand-built triangle FIRST. Do not start
  the STEP bridge until a validator-clean round-trip is solid. Report the validator result.
- Work milestone by milestone as laid out in the brief. Within a milestone, work in small,
  test-backed units and commit each.
- Write the test alongside (or before) the code. The acceptance test for any writer change is
  "the validator still reports zero errors", plus targeted unit tests (e.g. the Z-up→Y-up
  matrix maps STEP (0,0,1) → glTF (0,1,0); POSITION min/max equal the narrowed float extents).
- When a glTF spec detail is ambiguous, consult `dev/TRANSLATION_LAYER.md` first (it carries
  the verified constants and citations); if still unclear, check the Khronos glTF 2.0 spec and
  record the finding as a code comment.
- Prefer clarity over cleverness; comment the binary-layout and coordinate-conversion math
  with the spec reference so it is maintainable.

## Build, Test, Run

- Target framework: .NET 10. `dotnet build` / `dotnet test`. Keep both green cross-platform.
- `nullable` enabled, analyzers on, `.editorconfig` enforced. Public API gets XML docs.
- CI runs build + full test suite on Windows, Linux, macOS, AND runs the Khronos
  glTF-Validator over the exported fixtures, asserting zero errors.

## Repository Layout (target)

Multiple projects / NuGet packages so consumers can take the glTF core without the STEP
bridge. All under the `OriginalCircuit.Mech.GLTF` root namespace:

```
OriginalCircuit.Mech.GLTF          glTF 2.0 document model + writer (.gltf/.glb) + reader.
                                   Pure glTF; NO dependency on OriginalCircuit.Mech.STEP.
OriginalCircuit.Mech.GLTF.Step     The translation layer. References OriginalCircuit.Mech.GLTF
                                   AND OriginalCircuit.Mech.STEP.Tessellation/.Geometry.
                                   STEP SceneNode/TriangleMesh/Material -> glTF, and back.
tests/                             xUnit projects; glTF-Validator CI gate; fixtures.
```

## Documentation

- Public API gets XML doc comments.
- README and CONTRIBUTING are committed; CONTRIBUTING must explain the GLTF-core-vs-Step-bridge
  split and the zero-dependency / validator-gate rules.
- Planning notes, the brief, the translation working-doc, and `dev/PROGRESS.md` are NOT
  committed (they live in the gitignored `dev/`).
