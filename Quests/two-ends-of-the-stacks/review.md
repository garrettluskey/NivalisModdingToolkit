# Review and verification: two-ends-of-the-stacks

Append entries; do not overwrite previous verdicts. Earlier rounds are in the historical A3/A5/A6 files.

## Implementation change: dialogue-menu migration - 2026-11-18

Spec SHA256: `E7484A9CABF8BD851996DEC5560F4801C8B0D4B0E93F782030A60436EDDFE4C3` (previous deployed: `928D5E6AFE140D64176AE377CE03584BE132581C456A1C39A02E1C242546213C`); author: implementation sub-agent; round: 1
Verdict: pending review and live; scope: offline + deploy

- Change: capabilities `overhead-line` → `dialogue-menu` (the old value is now rejected by the validator). Added player `replies`: two on `start`, two on `visit`, one on `finish`. Lines, roles, identities, step ids and flow are unchanged. Diff of the deployed `.previous` against the new spec: 4 hunks, only those fields.
- Why the replies: menu steps end in player replies. These are short answers in the player's voice, and none implies a branch: every reply continues to the existing next step. They need design-review sign-off; old approvals do not cover them.
- Checks: `dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release` 192/192 passed (`QuestSessionTests.PlaysTheShippedTwoEndsSpecStepByStep` plays this spec step by step). `.\build.ps1 -Quest two-ends-of-the-stacks -Deploy`: 47 spec tests passed; published, and the deployed hash matches the hash above.
- Live (2026-11-18 ~07:22, read-only apart from two talk-hook calls): `/mod-quests` Valid, `dialogue-menu`/`session-progress` implemented, `Runtime.Menu.MenuOpen=false`. giver ineligible, brother resolved. Talk hook: giver `role-not-resolved`, brother `nothing-to-say`; no menu opened, progress unchanged (`not-started`).
- Session note: before any change was deployed, the runtime already reported `not-started` with no LastEvent/LastCommand. The earlier in-progress state (at the brother's first line) was not present to preserve. The new runtime restores the former per-line hotreload format at the start of its step.
- Unrun/gated checks: menu rendering of these lines, reply picks and full playthrough. Not run: the user's pause menu was open, the menu refuses to open over other windows, and the giver was ineligible. Pending manual confirmation (G3).
- Blocking findings: none known offline.

## Design review: dialogue-menu replies - 2026-11-18

Spec SHA256: `E7484A9CABF8BD851996DEC5560F4801C8B0D4B0E93F782030A60436EDDFE4C3`; reviewer: independent review sub-agent (not the author of this change); round: 1
Verdict: approve (change-scoped: `replies` on `start`, `visit`, `finish` and the capability rename); scope: offline

- Checks: each reply is in the player's voice, 14-21 characters (limit 60), and fits the existing `next` step whichever is picked; validator accepts the spec (`AuthoredSpecIsValid`). No new mechanic: every reply continues the linear flow (`QuestSession.Finish` ignores the index), and no items, money, flags or native writes are added. Lines, roles, identities, steps and flow are unchanged from the approved design, so premise, lore and duplication checks carry over; no new base-dialogue search was needed for three short replies. Reminders still replay the previous step's last line with a single Continue.
- Blocking findings: none.
- Suggestions: (1) `start`, "Maybe he's just busy?" asks Rollant a question that the menu closes on without an answer. A statement reads cleaner, e.g. "Maybe he's just busy. I'll ask." (2) `visit`, "Halfway it is." makes the player sound like part of the brothers' meeting. "I'll pass it on." keeps the messenger role. (3) A0 asked for "no choices". These replies don't branch, but two buttons still look like a choice. Tell the requester, or use one reply per step if they want the original feel.
- Evidence: `dotnet test Tests/NivalisNightsMod.Tests.csproj -c Release` 194/194 passed after this review's runtime fixes (`PlaysTheShippedTwoEndsSpecStepByStep` covers this spec).
- Unrun/gated checks: how the replies look in the live menu (button wrap, speaker name for crowd NPCs) has not been seen (G3, pending manual confirmation).
- Prior findings addressed: n/a (first review of this change).
