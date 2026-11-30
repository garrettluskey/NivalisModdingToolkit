> Historical template, retired for new quests. Use context.md, A4-spec.json and review.md per [README](../README.md); do not follow the old stage contract below.

# A4 — Test plan: <slug>

Preconditions: game running, Local API on, **dedicated test save slot `<name>`** loaded, and a save baseline taken (`Quests/tools/save-baseline.sh`; manifest path: …).

| # | Check | How (API call / action) | Expected | Gate |
|---|---|---|---|---|
| 1 | Spec validates | `dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release` | All pass | — |
| 2 | Deployed copy is current | `./build.sh --quest <slug> --deploy`, then compare hashes | Same content | — |
| 3 | Each role resolves | `GET /mod-quests` | `Valid`, every role `resolved` | — |
| 4 | Roles are eligible crowd NPCs | `GET /quest-candidates`, find the resolved rows | `Eligible`, `HasStory=false`, `Vendor=false` | — |
| 5 | Person GUIDs survive a reload | Reload the test save, then `GET /mod-quests` | Same `person` roles resolve | G1 |
| 6 | Selector re-resolves after a scene round trip | Leave and return, then `GET /mod-quests` | `resolved` (the individual may differ) | G1 |
| 7 | Step `<id>` → `<next>` playback | (Playback hook) | Line shown on resolved NPC; progress advances | G3 |
| 8 | No mod-originated native writes | `NativeWriteGuardTests`; save comparison after testing | Guard passes; differences recorded, not attributed | G2/G6 |
| 9 | Negative: role NPC starts a conversation or becomes ineligible | Observe `/mod-quests` | Pin drops; status `ineligible` or another eligible match | — |
