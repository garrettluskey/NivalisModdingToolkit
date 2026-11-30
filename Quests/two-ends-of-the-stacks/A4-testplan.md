# A4 — Test plan: two-ends-of-the-stacks

Preconditions: game running, Local API on, **dedicated test save slot `<to be created by the user>`** loaded, and a save baseline taken (`Quests/tools/save-baseline.ps1`; manifest path: recorded in A5). Rows 5–7 and the save comparison need that slot and the player in `13_Stacks`. The implementer must not create, load or switch saves on the user's live game.

| # | Check | How (API call / action) | Expected | Gate |
|---|---|---|---|---|
| 1 | Spec validates | `dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release` | All pass, including `QuestSpec` tests over `Quests/two-ends-of-the-stacks/A4-spec.json` | — |
| 2 | Deployed copy is current | `.\build.ps1 -Quest two-ends-of-the-stacks -Deploy`, then compare SHA256 of the repo spec and `BepInEx/NpcInspector/quests/two-ends-of-the-stacks.json` | Same content | — |
| 3 | Each role resolves | Player in `13_Stacks`: `GET /mod-quests` | Quest `Valid`; `giver` and `brother` both `resolved` | — |
| 3b | Out-of-scene behaviour | Player in another scene: `GET /mod-quests` | Quest `Valid`; roles `absent` (not an error); `Playable=false` | — |
| 4 | Roles are eligible crowd NPCs | `GET /quest-candidates`, find the rows for both Person GUIDs | `Eligible`, `HasStory=false`, `Vendor=false`; GUIDs match the spec | — |
| 5 | Person GUIDs survive a reload | Reload the test save in `13_Stacks`, then `GET /mod-quests` | Both `person` roles resolve to the same GUIDs | G1 |
| 6 | Persons re-resolve after a district round trip | Leave the Stacks and return, then `GET /mod-quests`. Note Damian's position (A3 suggestion). | Both `resolved`; Damian within the far-end venue cluster | G1 |
| 7a | Step `start` → `visit` playback | Click Rollant (playback hook) | `start` lines on Rollant; progress → `visit` | G3 |
| 7b | Step `visit` → `finish` playback | Click Damian | `visit` lines on Damian; progress → `finish` | G3 |
| 7c | Step `finish` completes | Click Rollant | `finish` lines; quest complete for the session | G3 |
| 7d | Out-of-order click | Click Damian before `start` | No quest line; progress unchanged | G3 |
| 8 | No mod-originated native writes | `NativeWriteGuardTests`; save comparison after testing | Guard passes; differences recorded, not attributed | G2/G6 |
| 9 | Negative: role NPC starts a conversation or becomes ineligible | Observe `/mod-quests` while a role NPC is `InConversation` | Status `ineligible` (a person identity has no other match); never resolves to a different Person | — |
| 10 | Negative: no session IDs persisted | Validator `ScanSessionIds` (row 1); `grep -i instanceid` over the spec | No matches | — |
