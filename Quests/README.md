# Author a Phase 1 quest

Start here and pass the next agent only this guide, its [_roles](_roles/) brief, and `Quests/<slug>/`. No orchestration framework is required.

## Minimal I/O

- `context.md`: user request/constraints, short hook/payoff rationale, source citations and assumptions. This is the only source-evidence index; link raw captures in `evidence/` when needed. Do not repeat spec lines, identities, or runtime status here.
- `A4-spec.json`: the sole executable design: title, role descriptions/identities, step lines and flow. Keep this filename for the existing validator/deployer. Draft and refine it directly; no separate dialogue brief or test plan.
- `review.md`: append compact design-review, verification and implementation-review entries. Each names the spec SHA256, reviewer, round, verdict, concrete findings and evidence links. Reference role/step keys instead of copying their content. A changed spec needs review of the change; old approvals do not silently transfer.

Templates: [context](_templates/context.md), [spec](_templates/A4-spec.json), [review](_templates/review.md). Existing A0-A6 quest artifacts are historical evidence; leave them intact. Their templates are retired, not additional required inputs.

## Path and gates

1. **Request/research/design:** record the request in context. Read `KNOWLEDGE_BASE.md` and relevant `KnowledgeBase/*.md` (read-only); cite facts and label invented minor fiction/assumptions. Research dialogue tone and overlap via `GET /dialogue?search=<keyword>` and `?id=<id>&includeNodes=true`; record query coverage/unavailable sources. Read `GET /quest-candidates` to bind eligible roles, then author the spec directly.
2. **Independent design review:** another agent reviews context + spec against the rubric below. Compare all other `Quests/*/A4-spec.json` and contexts; also check the latest historical A2 brief per slug where present. Search base dialogue for 2-3 premise nouns. Cite comparisons and hits (or unavailable coverage), spot-check up to three grounding claims (all if fewer). Append the review; no numeric score.
3. **Validate/implement:** correct spec errors using the existing schema/runtime. Run offline tests. Supported specs need no quest-specific code. A capability extension needs separate scope and any required approval, not a special case keyed to a quest.
4. **Deploy/verify:** when deployment and live work are authorized, publish only the spec and run the checks below. Capture observations as outputs in review/evidence, never in the spec. If live work is unavailable or prohibited, finish offline and explicitly leave live acceptance pending.
5. **Independent implementation review:** another agent checks the approved spec hash/change, validation, deployed hash, verification evidence and boundaries. Re-run offline checks; distinguish implementation approval from live acceptance. Never claim a full playthrough from a queued action or role resolution alone.

Each review loop has at most **3 rounds**. Stop on approval; escalate unresolved blockers at the limit or when no new blocking issue is found. Stopping is not approval. Suggestions do not block. Escalate gated capabilities or proposed KB edits; do not edit the KB.

## Design rubric

Require a worthwhile hook/payoff (fun), a distinct premise (uniqueness/duplication), cited lore/tone fit, clear directions and purposeful travel (flow), supported mechanics and reachable eligible roles (feasibility), and readable lines (brevity). Blocking findings must cite a concrete failure; taste is a suggestion.

Prefer 2-6 steps and 1-4 roles. Actual schema limits are 1-12 steps, 1-6 roles, 1-4 lines per step, 140 characters per line, 1-3 replies per step of at most 60 characters, title at most 60 characters. Flow starts at the first array entry, follows `next`, visits every step once, and ends at the only `completes: true` step without `next`.

## Executable contract

Schema 1 root fields: `schema`, `id`, `title`, `phase`, `capabilities`, `npcs`, `steps`. Use Phase 1 and `["dialogue-menu", "session-progress"]`; `dialogue-menu` is the only way steps are presented (the retired `overhead-line` is rejected). Each NPC has only `role` and `identity`; each step has `id`, `npc`, `lines`, optional `replies`, optional `next`, and final `completes`. Unknown fields are rejected.

How a step plays: the NPC of the current step carries the game's speech-bubble name-tag icon (visible within native name-tag range, ~15 m); it moves to the next step's NPC and vanishes on completion. Quest NPCs keep their crowd routine between conversations and may walk or despawn; there is no spot field (PHASE0 G7), so write role text and directions that say where to look. While the menu is open the game's own dialogue AI action holds the speaker (it stops, faces the player and talks) and releases it on close. Clicking the step's NPC opens the game's dialogue menu with the NPC's name. Each line is one page; the player clicks to continue. Under the last line the player picks one of `replies` (player voice, 1-3 short answers), or a single "Continue" when `replies` is omitted. Every reply just continues the linear flow: there is no branching, so write replies that all fit the next step. The step counts as done only when a reply is picked; closing or interrupting the menu replays the step from its first line next time.

Prefer `identity: {kind: person, personGuid: ...}` from `/quest-candidates`. Otherwise use `{kind: selector, prefab: ..., scene: ..., near: {x: ..., y: ..., z: ...}, radius: ...}` with radius >0 and <=25, no `(Clone)` suffix. Selectors describe a role/place, not a unique individual. Never author instance/character/snapshot IDs. Candidate captures belong in evidence and are indexed only in context; `HasStory`, `Vendor`, `Eligible`, and resolution are observations, not schema fields. Eligibility must be rechecked live.

`mod-progress` validates but is **not playable** (G2). Native quest/save writes, native story-dialogue injection, branching choices, items and money are unsupported. The menu shows mod text in the native window without touching story trees (G3). See [PHASE0](PHASE0.md) for live gates.

## Commands and verification

Run from the repository root:

```bash
dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release
./build.sh --quest <slug>              # validate only
./build.sh --quest <slug> --deploy      # publish spec only; no DLL build
sha256sum Quests/<slug>/A4-spec.json
```

Deployment targets `<GameDir>/BepInEx/NivalisModdingToolkit/quests/<slug>.json`; compare its hash to the reviewed spec. The runtime scans for changes every two seconds. For runtime code changes, build offline with `./build.sh --module ClickToHello` (and LocalApi for API changes); deployment is a separate action.

Shared verification checklist (derive expected lines/next roles from the spec, no copied per-step plan):

- Offline validation/session/resolver/native-write guards pass; review spec hash recorded.
- Deployed hash matches; `GET /mod-quests` has `Valid`, live role statuses, capability support and per-quest `Runtime`. Check all roles in their intended locations; missing later roles do not alone make the current step unplayable.
- Follow every step in `next` order: manual click on its resolved NPC, read each page in the menu, pick a reply, and check progress through completion. Record step IDs/results and evidence, not a second authored script. Check out-of-order talks, generic greetings, closing the menu early (no progress) and interruption as applicable. A screenshot of the open menu can support visible rendering.
- Optional test hook: `POST /mod-quests/action?action=talk&quest=<slug>&role=<key>` with `X-Nivalis-Toolkit: 1`. Response means queued only: match its `Nonce` in `GET /mod-quests` - `Runtime.LastCommand` (`step`/`reminder` = menu opened, `nothing-to-say`, `role-not-resolved`, or `suppressed: <reason>`), then inspect `Runtime.Menu` (`MenuOpen`, `CurrentLine`, `LineCount`, `Text`, `Choices`, `Rendered`), `LastEvent` and per-quest progress. It acts like a click on that character, including cross-quest precedence, and bypasses proximity but not menus: it refuses while any window (pause menu, native dialogue) is open. It only opens the menu; there is deliberately no hook to pick replies, so progress always needs a real in-game pick. `python Tests/Integration/quest_playback_smoke.py <slug>` runs these checks for the current step.
- `POST /mod-quests/action?action=reset&quest=<slug>` explicitly resets session progress; omit quest only to reset all. Never reset someone else's active play-test. Test hooks mutate session state and require authorized live testing.
- Check identity re-resolution/district round trip and gameplay-load/hotreload lifecycle only in authorized tests. Record untested cases as `not run` or `gated G<n>`, never pass. Use the G2 disposable-save procedure for save/load tests; never restore user saves without approval. Save diffs cannot establish who wrote them.

Playback is session-only. Click-to-Hello hotreload carries in-memory progress while the gameplay epoch matches (an open menu closes without progress); disabling it or coordinator reload/F7 clears it. A changed gameplay-manager epoch clears progress; district changes clear NPC pins. Live save/load lifecycle remains to verify (G1/G3); this is not save persistence. Redeploy keeps progress where the current step still exists; a menu open during a redeploy ends without progress. Earlier steps are not replayed: use an explicitly authorized reset when testing revised content.

`Playable` means the runtime can play the current step, not that the quest has passed human verification. `Runtime.Marker` lists marked NPCs (`Mode` native-tag/overlay, `Sprite`, `Visible`); `Runtime.Hold` states that spot holding is unsupported and reports the conversation hold in `Speaker` (phase, `InDialogueAction`, `SaveLocked`, refusals). Also inspect `Runtime.Suppressed`; actual clicking can be blocked by menus/dialogue (`quest-dialogue` while the mod menu itself is open). Two Ends is awaiting manual confirmation; neither this guide nor offline tests certify its full live playthrough.
