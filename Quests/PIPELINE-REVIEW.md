# Pipeline cohesion review - 2026-11-17

Scope: independent post-implementation review and minimal offline fixes. No deployment, runtime requests, menus, movement, resets, save operations, commits or KB edits. Historical quest A0-A6 artifacts preserved.

## Findings and fixes

- **Redundant handoffs and incompatible template.** The former Quests/README and five role briefs required per-revision A0-A6 files, verbatim lines in both brief and spec, plus a per-step test plan. The spec template supplied evidence blocks although `API/Quests/QuestSpec.cs:29` defines QuestNpc as Role + Identity and `QuestSpecValidator.cs:141` limits NPC fields accordingly. Fixed the template and made context/spec/review the only required new artifacts (`Quests/README.md:5`). Retired historical markdown templates explicitly; independent design/implementation reviews, lore/duplication checks and bounded loops remain mandatory.
- **Stale live gate produced false failures.** The former PHASE0 G3 and root README said playback was unimplemented; `Tests/Integration/quest_pipeline_smoke.py:34` unconditionally required Playable=false. Actual `Modules/ClickToHello/QuestStatusReport.cs:42` calculates playability from current capability/gameplay/role state. Updated guides and smoke assertions to distinguish implemented playback, current playability and pending manual acceptance. No claim of save persistence or completed live playthrough.
- **Unknown-field validation disagreed with parsing.** `QuestSpec.cs:10` enables case-insensitive parsing, while nested scanner traversal used case-sensitive TryGetProperty and did not inspect near coordinates. A PascalCase NPC container could carry ignored evidence; coordinate typos could be ignored. `QuestSpecValidator.cs:147` now traverses case-insensitively and checks coordinate fields. Regression: `Tests/QuestSpecTests.cs:37`. No schema version or runtime API change.
- **Redeploy comment overstated compatibility.** QuestSession.SetSpecs checks whether the current step/index fits, not whether text stayed identical. Corrected its comment and documented this existing behavior in `Quests/README.md:59`; testing revised content requires an authorized reset, not an automatic reset during play.

## Minimal agent handoff

Input: Quests/README.md, the relevant _roles brief, and Quests/<slug>/.
Authoritative executable input: A4-spec.json only. context.md owns request, rationale and source-evidence index. review.md owns hash-bound review verdicts, verification outputs and pending gates. Optional raw evidence is linked, never copied into executable input. No new framework or migration; existing filenames, validator and deployment commands remain.

## Offline demonstration and verification

`dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release --nologo`: 175 passed, 0 failed, 0 skipped.
`.\build.ps1` without Deploy: all five projects built, zero warnings/errors.

The distinct Lost Umbrella in-memory fixture exercises validation (`QuestSpecTests.AcceptsValidSpec`), temporary-folder deployment loading (`LoadsDeployedFolderAndRequiresFileNameToMatchId`) and complete giver/witness/return playback (`QuestSessionTests.PlaysTheFullQuestInOrder`, line 26), plus resolution, precedence and hotreload/epoch cases. No second quest was deployed. `FilledTemplateUsesOnlySupportedExecutableFields` (QuestSpecTests.cs:179) also fills the actual template and validates it. These checks prove offline mechanics, not lore quality or live rendering. The read-only live smoke script was corrected but deliberately not run during the protected play-test.

## Changed files

- README.md; Quests/README.md; Quests/PHASE0.md; this record.
- Quests/_roles/{designer,design-reviewer,implementer,implementation-reviewer,orchestrator}.md.
- Quests/_templates/A4-spec.json; new context.md and review.md.
- Retirement notice only: Quests/_templates/{A0-request,A1-dossier,A2-brief,A3-review,A4-testplan,A5-verification,A6-review}.md.
- API/Quests/QuestSpecValidator.cs; API/Quests/QuestSession.cs (comment only).
- Tests/QuestSpecTests.cs; Tests/Integration/quest_pipeline_smoke.py.

## Pending live work / deployment

> Superseded 2026-11-18: steps now play in the native dialogue menu (`dialogue-menu`); `overhead-line` and rendered bubbles below are historical. Current contract: `Quests/README.md`, `Quests/PHASE0.md` G3.

No blocking offline finding remains within this review scope. Full manual Two Ends playthrough, rendered bubbles, reachability and gameplay-manager epoch behavior across save loads/district transitions still require authorized live evidence (G1/G3). G2 save-scoped persistence and G5 native integration remain gated.

The validator is compiled into ClickToHello and LocalApi. After the protected play-test, deploy those modules to apply stricter validation in game. Offline authoring validation already uses the fix. No spec redeploy is required for these changes. Runtime execution remains generic; no Two Ends special case was introduced.
