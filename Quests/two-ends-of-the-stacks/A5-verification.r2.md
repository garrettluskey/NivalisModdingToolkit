# A5 — Verification: two-ends-of-the-stacks (r2)

- **Build/module IDs:** `GET /health @ 19:27:57` → `ModuleBuilds.Api` = `014c8719` (Inspector `29466eed`, Greeting `2319b380`); `ActiveScene` = `13_Stacks` ([evidence/health-192757.json](evidence/health-192757.json))
- **Test save slot:** **none**. These are read-only checks on the user's own save; the user travelled back to the Stacks themselves. Nothing loaded, saved, restored, teleported or navigated native dialogue. · **Baseline manifest:** `G:\.tmp\nivalis-saves\two-ends-20261114\manifest.json` (`@ 19:24:23`)
- **`dotnet test`:** `Passed!  - Failed: 0, Passed: 148, Skipped: 0, Total: 148` (re-run after the r2 spec edit); `build.ps1 -Quest` filtered run 35/35.
- **Spec:** `A4-spec.json` SHA256 `C94E0A575F5EC2FBEBCD883A82667D85BABB7C1EBC10E485D8F6F326AC3E279D` (r1 was `C0D703C5…68D9`; only the two `role` strings changed, see Fixes).

## Results

| Plan # | Result (pass / fail / gated Gn / not run) | Evidence (path or captured value) | Notes |
|---|---|---|---|
| 1 | pass | `dotnet test` summary above | — |
| 2 | pass | Redeployed: "Published two-ends-of-the-stacks.json." Repo and deployed SHA256 both `C94E0A57…E279D` | The deploy tool kept `two-ends-of-the-stacks.json.previous` (the r1 copy) beside it, by design (`Publish-Dll`). |
| 3 | **pass** | [evidence/mod-quests-192757.json](evidence/mod-quests-192757.json) (r1 spec), [evidence/mod-quests-192812.json](evidence/mod-quests-192812.json) (r1 spec), [evidence/mod-quests-192849.json](evidence/mod-quests-192849.json) (r2 spec, after redeploy): `ActiveScene: 13_Stacks`, `Valid: true`, `giver: resolved`, `brother: resolved` (`Matches: 1`, `Ineligible: 0`), `AllRolesResolved: true`, `Playable: false` | Closes the stage-4 gate. The raw `/mod-quests` captures include the resolver's session `InstanceId` diagnostics as returned by the API. They are evidence, not identities, and the spec contains none. |
| 3b | pass | [evidence/mod-quests-192430.json](evidence/mod-quests-192430.json) (`1_Lowtown`): both `absent`, `Valid: true` | Unchanged from r1. |
| 4 | **pass (live)** | [evidence/live-roles-13_Stacks-return.json](evidence/live-roles-13_Stacks-return.json) (`@ 19:27:57`, `@ 19:28:12`): both GUIDs present, `Eligible: true`, `HasStory: false`, `Vendor: false`, `InConversation: false`; same prefabs as the first capture (`Random Male 05_2`, `Waiter_2`) | Re-read live against the resolver, not only the pre-deploy capture. |
| 5 | gated (G1) | — | Needs a reload of a dedicated test save. |
| 6 | pass (in-session round trip) | First visit `@ 19:18` ([evidence/giver.json](evidence/giver.json), [evidence/brother.json](evidence/brother.json)); the user then went `13_Stacks` → `2_Meridian_Market` → `1_Lowtown` → `13_Stacks`; both GUIDs re-resolved `@ 19:27:57` | Same Person GUIDs after a district round trip within one game session. A save reload is still unverified (row 5), so G1 stays partial. **Finding:** positions changed a lot (table below). |
| 7a–7d | gated (G3) | `/mod-quests` capabilities: `"gated: playback not implemented (Quests/PHASE0.md G3)"` | No playback exists. No line was shown and no progress advanced. |
| 8 | pass (guard) / partial (save) | `NativeWriteGuardTests` pass. [evidence/save-compare-r2.json](evidence/save-compare-r2.json): 14 unchanged; an autosave pair `AUTOSAVE_2026_11_15_01_24_47.{sav,png}` added and the oldest `AUTOSAVE_2026_11_13_16_41_18.{sav,png}` removed | The autosave was written at 19:24:47 local, while the user was travelling between districts. Not attributed (G2): the game rotates autosaves itself, and the mod requested no native capability. |
| 9 | not run | — | No role NPC entered a conversation during the visit. Forcing one would need native dialogue (G4). |
| 10 | pass | `grep -ci instanceid A4-spec.json` → `0`; validator `ScanSessionIds` | — |
| — | pass (extra) | [evidence/quest_pipeline_smoke-r2.txt](evidence/quest_pipeline_smoke-r2.txt): `PASS quest pipeline: 200 NPCs, 160 eligible, 59 with Person; 1 deployed specs` (in `13_Stacks`) | Read-only. |

### Position finding (affects place descriptions, not the lines)

| Capture | Rollant (x, z) | Damian (x, z) | Distance | Notes |
|---|---|---|---|---|
| `@ 19:18:14` | (37, -97) | (71, -213) | ~121 | Damian among waiter/chef/cleaner prefabs, south-east |
| `@ 19:18:55` | (37, -98) | (57, -236) | ~140 | Damian moved ~27 units (r1 said "about 25"; corrected) |
| `@ 19:27:57` | (82, -85) | (8, -103) | ~76 | In-game 10:55 (screenshot); Damian on the west side near police and other crowd NPCs |
| `@ 19:28:12` | (68, -86) | (8, -103) | ~62 | Rollant walking; Damian stationary |

Both brothers are at opposite sides of the district on both visits, so the spoken directions still hold ("He waits tables at the far end of the Stacks"; "Tell him…" back to Rollant). The fixed place ("south-east end among the waiters") does not hold across visits; NPC placement appears to vary with time of day or the spawn (cause unverified). The spec `role` text was corrected to match what was observed. The `role` strings are author-facing metadata; no spoken line changed. Screenshot: [evidence/screenshot-192812.png](evidence/screenshot-192812.png) shows the Stacks at in-game 10:55. Neither brother is identifiable in frame, so it is scene and time evidence only.

## `/mod-quests` excerpt (after r2 redeploy)

```json
{
  "CapturedAt": "2026-11-14T19:28:49",
  "ActiveScene": "13_Stacks",
  "Quests": [{
    "Id": "two-ends-of-the-stacks", "Valid": true, "Errors": [],
    "Roles": {
      "giver":   { "Status": "resolved", "Matches": 1, "Ineligible": 0 },
      "brother": { "Status": "resolved", "Matches": 1, "Ineligible": 0 }
    },
    "AllRolesResolved": true,
    "Capabilities": {
      "overhead-line": "gated: playback not implemented (Quests/PHASE0.md G3)",
      "session-progress": "gated: playback not implemented (Quests/PHASE0.md G3)"
    },
    "Playable": false
  }]
}
```

## Save comparison

`-Compare` at 19:28:52: 14 unchanged files; one autosave added (19:24:47 local) and the oldest autosave rotated out. Differences are **not attributed** (autosave and manual saves write here too). The user's save was not overwritten or restored.

## Deviations from brief

- **Role descriptions (spec `role` only):** the brief's roles table places Rollant "on the lower floor near the chef and waiters' tables" and Damian "at the far (south-east) end". Live captures show both positions vary between visits (table above), so the spec now says the spot varies, with Damian across the district from Rollant. The spoken lines are still verbatim from `A2-brief.r2.md` (9/9).
- **Design risk for the playback phase:** "He waits tables" is flavour. On the second visit Damian was not among waiters. If playback is approved, consider a design round that adds a location hint mechanism, or accepts that players find Damian by his name display.
- **Not taken (unchanged from r1):** `A3-review.r2.md` suggestion to reword `start` line 2.

## Fixes (fix rounds only)

| A6 item | Change |
|---|---|
| A6 r1 Blocking 1 (stage-4 gate unmet) | Row 3 now passes: three `/mod-quests` captures in `13_Stacks`, both roles `resolved`, `AllRolesResolved: true` (r1 and r2 spec). Row 4 re-read live. |
| A6 r1 suggestion: rows 5/6 labels | Row 5 is `gated (G1)`. Row 6 now has an observed in-session round trip. |
| A6 r1 suggestion: "about 25" | Corrected to ~27 units. |
| New (found during the live check) | Spec `role` strings corrected to match observed placement. Retested 148/148, redeployed, hashes equal, `/mod-quests` re-read after redeploy: still both `resolved`. |
