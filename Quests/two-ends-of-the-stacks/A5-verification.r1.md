# A5 — Verification: two-ends-of-the-stacks (r1)

- **Build/module IDs:** `GET /health @ 19:24:30` → `ModuleBuilds.Api` = `014c8719` (Inspector `29466eed`, Greeting `2319b380`); `ActiveScene` = `1_Lowtown` ([evidence/health-192430.json](evidence/health-192430.json))
- **Test save slot:** **none**. No dedicated slot was created. The game was running on the user's own loaded save, and creating or loading slots is a manual, user-owned step (PHASE0 G2). Nothing in this verification loaded, saved, restored or navigated native dialogue. · **Baseline manifest:** `G:\.tmp\nivalis-saves\two-ends-20261114\manifest.json` (16 files, backup copies, `@ 19:24:23`)
- **`dotnet test`:** `Passed!  - Failed: 0, Passed: 148, Skipped: 0, Total: 148`, including `QuestSpecFileTests.AuthoredSpecIsValid(slug: "two-ends-of-the-stacks")` [41 ms]. The deploy-time filtered run (`build.ps1 -Quest`) gave 35/35.

## Results

| Plan # | Result (pass / fail / gated Gn / not run) | Evidence (path or captured value) | Notes |
|---|---|---|---|
| 1 | pass | `dotnet test` summary above | The authored-spec theory ran on this slug (`--logger console;verbosity=normal`). |
| 2 | pass | `.\build.ps1 -Quest two-ends-of-the-stacks -Deploy` → "Published two-ends-of-the-stacks.json." SHA256 of repo `A4-spec.json` and deployed `BepInEx/NpcInspector/quests/two-ends-of-the-stacks.json` both `C0D703C586AA4B5DB2AAA35B73906FBC7346E31E4914E060D9C5485F9FF368D9` | This is the only file in the deployed `quests/` folder. |
| 3 | **not run** | — | After deploy the player was in `1_Lowtown`, having moved `13_Stacks` → `2_Meridian_Market` → `1_Lowtown` while the user played. The implementer did not travel or teleport on the user's live save. **The README stage-4 gate ("every role resolved") is unmet** until someone re-reads `/mod-quests` in `13_Stacks`. |
| 3b | pass | [evidence/mod-quests-192430.json](evidence/mod-quests-192430.json): `Valid: true`, `Errors: []`, `giver`/`brother` `Status: absent` ("No loaded character matches…"), `AllRolesResolved: false`, `Playable: false` | Expected out-of-scene behaviour. |
| 4 | pass (pre-deploy capture) | [evidence/giver.json](evidence/giver.json), [evidence/brother.json](evidence/brother.json) (`/quest-candidates @ 19:18:55`, `13_Stacks`); [evidence/research-candidates-13_Stacks.json](evidence/research-candidates-13_Stacks.json) (`@ 19:18:14` and `@ 19:18:55`) | Both rows show `Eligible: true`, `HasStory: false`, `Vendor: false`, `InConversation: false`, and GUIDs equal to the spec. They were captured before deploy, not re-read against the resolver. |
| 5 | not run (G1) | — | Needs a test-save reload. |
| 6 | not run (G1) | — | Needs a district round trip into `13_Stacks`. Damian's two positions so far: (71, -4, -213) and (57, -4, -236), about 25 units apart in 40 s. |
| 7a–7d | gated (G3) | `/mod-quests` capabilities: `"overhead-line": "gated: playback not implemented (Quests/PHASE0.md G3)"`, same for `session-progress` | No playback exists, so no line was shown and no progress advanced. |
| 8 | pass (guard) / partial (save) | `NativeWriteGuardTests` are in the 148 passing tests. [evidence/save-compare.json](evidence/save-compare.json): 16 unchanged, 0 differences, from 19:24:23 to 19:24:39 (deploy and `/mod-quests` reads ran in that window) | There was no test slot and the window was short, and the user kept playing afterwards. Differences would not be attributed in any case (G2). |
| 9 | not run | — | Needs the player in `13_Stacks` while a role NPC is in conversation. |
| 10 | pass | Validator `ScanSessionIds` (row 1); `grep -ci instanceid A4-spec.json` → `0` | — |
| — | pass (extra) | `python Tests/Integration/quest_pipeline_smoke.py` → `PASS quest pipeline: 131 NPCs, 127 eligible, 5 with Person; 1 deployed specs` ([evidence/quest_pipeline_smoke.txt](evidence/quest_pipeline_smoke.txt)) | Read-only, run in `1_Lowtown`. It asserts `Playable=false` and that `POST /mod-quests` is rejected (405). |

## `/mod-quests` excerpt

```json
{
  "CapturedAt": "2026-11-14T19:24:30.9218132-06:00",
  "ActiveScene": "1_Lowtown",
  "Count": 1,
  "Quests": [{
    "File": "two-ends-of-the-stacks.json", "Id": "two-ends-of-the-stacks", "Title": "Two Ends of the Stacks",
    "Valid": true, "Errors": [],
    "Roles": {
      "giver":   { "Status": "absent", "Matches": 0, "Ineligible": 0, "Pinned": false },
      "brother": { "Status": "absent", "Matches": 0, "Ineligible": 0, "Pinned": false }
    },
    "AllRolesResolved": false,
    "Capabilities": {
      "overhead-line": "gated: playback not implemented (Quests/PHASE0.md G3)",
      "session-progress": "gated: playback not implemented (Quests/PHASE0.md G3)"
    },
    "Playable": false
  }]
}
```

## Save comparison

`save-baseline.ps1 -Compare G:\.tmp\nivalis-saves\two-ends-20261114\manifest.json` reported 16 unchanged files and no differences ([evidence/save-compare.json](evidence/save-compare.json)). This covers only the deploy and read window, on the user's live save rather than a test slot. Differences are **not attributed** (autosave and manual saves write here too).

## Deviations from brief

- None. Spec lines are copied verbatim from `A2-brief.r2.md` (checked by script: 9 of 9 lines found verbatim; longest 111 chars). Role descriptions match the brief.
- Not taken: the `A3-review.r2.md` suggestion to reword `start` line 2 ("we're meant to meet"). The loop ended at approve, and changing a line would need another design round. The suggestion to list Damian's move as an assumption in A1 is noted here instead (A1 r1 stays unedited as audit history).

## Fixes (fix rounds only)

| A6 item | Change |
|---|---|
| — | r1 |
