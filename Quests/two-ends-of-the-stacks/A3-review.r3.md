# A3 — Design review: two-ends-of-the-stacks (r3, round 3/3)

**Reviewed:** `A2-brief.r3.md` and the lines, roles and flow in `A4-spec.json` (as of r3 they live only in the spec) · **Verdict:** approve

This round is the design pass that `A6-review.r2.md` (first suggestion) and `A5-verification.r2.md` ("Design risk") asked for before G3 playback. I compared it with the r2 spec text (`G:\.tmp\two-ends-spec-r2.json`, full `diff`).

## Duplication check

- Briefs compared: no other briefs. `Quests/*/A2-brief.r*.md` returns only `two-ends-of-the-stacks/A2-brief.r1–r3.md` (checked 2026-11-17).
- Dialogue queries (`GET /dialogue?search=…&limit=25`, 2026-11-17 10:48, catalog 1815):
  - `search=stairs` → 0. `search=halfway` → 0. `search=moved out` → 0. `search=his place` → 0. `search=Rakes` → 0.
  - `search=shift` (a new r3 noun now that the waiter job is gone) → 1: `Dlg_7B3EB1DA` "Learn about Staff Shifts" (story, arc "Noodle Bar"). It's an unrelated work-scheduling story beat, not a missed-meeting premise.
  - Relied on r1/r2 for `brother` (22 hits, Harper's brother `Dlg_79BBF40C` is thematic only), `meet`, `Stacks`.
- Overlap found: none beyond the thematic Harper's-brother overlap already recorded in r1/r2.

## Fact spot-checks (≥3)

| Claim | Source checked | OK? |
|---|---|---|
| Rollant and Damian Rakes are name-only KB persons with the same surname, and no job or residence is on record | `KnowledgeBase/PEOPLE.md:345`, `:1314` ("Name-only NPC record; role not established"). A third Rakes, Emilia (`:466`), is unused, as the dossier already notes. | Yes. Dropping "waits tables" removes the one job claim. "Moved out" and "his shift" are flagged in Grounding as KB-gap assumptions, not lore. |
| The Stacks is gang-run and residential | `LOCATIONS.md:102` ("densely built district of residences and businesses"), `Dlg_9E238D64` (r2 check, unchanged) | Yes. "His place" / "my place" fit a residential district. |
| Neither brother has a fixed spot, so directional hints are unreliable | Live `GET /quest-candidates` @ 10:48 (`13_Stacks`): Rollant (34.6, −92.2), Damian (−7.9, −91.0), ~43 units apart, both `Eligible: true`, `HasStory: false`, `Vendor: false`, `InConversation: false`. This matches the brief's 10:44 row (~41) and A6 r2 (~44). | Yes. This supports removing "far end" and "across the Stacks". |
| Both roles still resolve | Live `GET /mod-quests` @ 10:48: `Valid: true`, `giver`/`brother` `resolved` (`Matches: 1`, `Pinned: true`), `Playable: false` (gated G3) | Yes. |
| r3 changes are as stated in the brief's "Why r3" table | `diff` of the r2 spec against the current spec: start 2–3, visit 2–4, finish 1 and both `role` strings changed. Start 1, visit 1, finish 2, the step shape and the capabilities are unchanged. The per-role `evidence` blocks were also removed, which the brief doesn't mention (see Suggestions). | Yes, for the lines. |
| All lines ≤140 chars, ≤4 per step | Measured: start 82/99/98, visit 50/80/90/60, finish 61/86. ASCII only (the `…` became `...`). | Yes (max 99; 3/4/2 lines). |

## Removal of misleading claims

| r2 phrase | r3 status |
|---|---|
| "far end of the Stacks" (start 3) | Gone. Replaced by "out somewhere in the Stacks; never stays put". |
| "waits tables" (start 3), "after close" (visit 2), "a waiter" (role) | Gone. Replaced by "his shift" / "my shift", which names no job and no costume. |
| "moved across the Stacks" (start 2), "seen across the district" (role) | Gone. Replaced by "moved out". |
| "MY end / HIS end" (visit 3), "His end?" (finish 1) | Gone. Replaced by "by MY place / by HIS" and "His stairs? … on mine". |
| Remaining geography | None in spoken lines. Only the quest **title** "Two Ends of the Stacks" still says "ends" (see Suggestions). |

## Twist readability

The setup and the reveal still connect. Rollant says "the plan is the stairs" without saying which stairs. Damian says "our stairs" and then corrects himself: "I mean the stairs by MY place". "Since he moved out" now *causes* the misunderstanding: before the move there was one set of stairs, and after it each brother took "the stairs" to mean his own. That's tighter than r2's "ends", which needed a map. Rollant's "His stairs? I've been glaring at strangers on mine" lands the joke. "Halfway between. Tomorrow. I'm bringing the bowls" is the fix, and it ties back to "split a bowl". The core light misunderstanding is intact.

## Rubric

| Criterion | Score 1–3 | Justification |
|---|---|---|
| Fun | 3 | The reveal reads clearly without geography, and "moved out" now motivates it. The bowls and "whoever actually shows up" payoff is kept. |
| Uniqueness | 3 | No other brief. `stairs`, `halfway`, `moved out`, `his place`, `Rakes` are all empty. The `shift` hit is an unrelated story beat. |
| Fit | 2 | Gang framing and tone are cited, and the uncited waiter job is gone. Brothers, "moved out" and "shift" are still small, flagged assumptions on name-only NPCs. No base-game canon is invented. |
| Flow | 2 | Linear and 3 steps, with clear hand-offs ("Find Damian Rakes", "Tell him…"). Moving targets get honest guidance (full name, "never stays put"), but no in-world locator. The player has to sweep a dense district and relies on the name display. That's usable because the observed spread is about 41–140 units in one scene. |
| Feasibility | 2 | Two eligible, non-story, non-vendor `person` NPCs, resolved live now. Playback is G3. The brief says G3 was "approved 2026-11-17", but `PHASE0.md` still lists G3 as "open (needs approval)", and `/mod-quests` reports `Playable: false`. |
| Brevity | 3 | 9 lines, longest 99 chars, max 4 per step. |

## Blocking

No blocking issues. **No new blocking issues versus r2.** The A6 r2 carry-forward condition (remove the unstable place hint before playback) is met.

## Suggestions (non-blocking)

- **Title:** "Two Ends of the Stacks" is the last directional claim. If the title is shown to players at playback, consider a title without geography (for example "Our Stairs" or "Halfway Between"). Renaming means a slug and spec `id` change, so this is the user's call. As a metaphor it is harmless.
- **Locator help (optional):** Damian sat at Y≈9.5 against Rollant's Y≈−4 in today's capture, but one capture doesn't show a stable "upper level" habit. Don't add a spoken hint unless more captures confirm it. If playback finds the sweep tedious, a non-spoken aid (for example a nameplate highlight on the current target) would be better than any line.
- **Spec `evidence` blocks removed:** the r3 spec drops both `npcs.*.evidence` entries (`hasStory`, `vendor`, `source`), but `Quests/README.md:55` says to reference `evidence/<role>.json` from `evidence.source`. The brief also says "see the pipeline change in `Quests/README.md`" for lines living only in the spec, and I found no such text in the README. A4/A6 should restore the evidence blocks or document the change. This is not a design issue.
- **G3 status wording:** align the brief's "approved 2026-11-17" with `PHASE0.md` (still "open (needs approval)"), or update PHASE0 with the approval record. The brief's re-talk behaviour ("repeats his last line … no progress change") is a runtime claim that A5 should verify once playback exists.
- Carried, still open: confirm the Person GUIDs after a save reload (G1 partial, A5 row 5).
