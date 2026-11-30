# A3 — Design review: two-ends-of-the-stacks (r1, round 1/3)

**Reviewed:** `A2-brief.r1.md` · **Verdict:** approve

## Duplication check

- Briefs compared: no other briefs (`Quests/*/A2-brief.r*.md` returns only `Quests/two-ends-of-the-stacks/A2-brief.r1.md`, checked 2026-11-14).
- Dialogue queries (`GET /dialogue?search=…&limit=25`, matches ID/name/description/arc only):
  - `search=brother` → 22 hits, all story. The sibling-seeking ones are `Dlg_79BBF40C`, `Dlg_2C6F2215`, `Dlg_8A58A3D1` ("Harper's Brother 1 help/nohelp", "Harper's Brother 2 nohelp"). `Dlg_98B78062` ("Brother Brother") and `Dlg_9DC37CDA` ("Brother Why") were read with `includeNodes=true`: Sea2Sea corporate run-around, no sibling reunion premise.
  - `search=stairs` → none. `search=halfway` → none. `search=Rakes` → none.
  - `search=meet` → 25 hits, all named story meetings ("Meeting Sal", "Harmony Fifth meeting", …), none about a missed meet-up.
  - `search=Stacks` → `Dlg_22651814`, `Dlg_9E238D64`, `Dlg_D9414C99`. `search=waiter` → `Dlg_B579D256` (staff hiring; not touched by the brief).
- Overlap found: thematic only. `Dlg_79BBF40C` has a brother who "haven't heard a word for three days" about his sister, but its premise is a CorpSec danger and the player is asked for an address. This brief is a mutual, no-danger missed meeting with a comic reveal. Not a duplicate; the brief already acknowledges it in Grounding.

## Fact spot-checks (≥3)

| Claim | Source checked | OK? |
|---|---|---|
| Rollant Rakes and Damian Rakes are real, name-only KB persons with the same surname | `KnowledgeBase/PEOPLE.md` lines 345 and 1314 ("Name-only NPC record; role not established") | Yes. Brothers relation and waiter job are correctly flagged as assumptions, not KB facts. |
| The Stacks is framed as gang-run, and residents like it that way | `Dlg_9E238D64` node text: "Be careful in The Stacks, it's mostly run by the gangs here. The residents seem to like it that way too." `COMPANIES: The Dirty 3:30` corroborates. `LOCATIONS: The Stacks` says only "densely built district of residences and businesses" | Yes (the gang framing comes from the dialogue, not the LOCATIONS entry; the brief cites both). |
| Both NPCs were eligible, non-story, non-vendor `person` NPCs in `13_Stacks`; Damian in `Waiter_2`, about 120 units away | `evidence/research-candidates-13_Stacks.json`: Rollant `72ff6c16-…` (`Random Male 05_2`) and Damian `feca64e4-…` (`Waiter_2`) Eligible=true, HasStory=false, Vendor=false in both captures. Distance 121 (19:18:14) and 140 (19:18:55) | Yes ("about 120" is the low end; Damian roams). |
| Harper's brother premise is CorpSec danger and address-seeking | `Dlg_79BBF40C` nodes: "My sister. She's in trouble…", "Can you give me her address?" | Yes. |
| All lines ≤140 chars, ≤4 per step | Measured: 82/96/107, 50/77/83/52, 65/86 | Yes (max 107; 3/4/2 lines). |

## Rubric

| Criterion | Score 1–3 | Justification |
|---|---|---|
| Fun | 2 | Clear hook and a genuine comic reveal ("the stairs at MY end"), but the payoff is a single beat and the twist rests on an unexplained change (they used to meet at one spot). |
| Uniqueness | 3 | No other brief; no base-game dialogue found about a missed sibling meet-up; Harper's brother differs in stakes and mechanic. |
| Fit | 2 | Tone matches the wry/friendly crowd register and the gang framing is cited; the brothers relation and waiter job are minor, flagged inventions on name-only NPCs. |
| Flow | 3 | Linear 3 steps; step 1 names target, job and place; step 2 hands back to an NPC already met; the return trip is the purpose. |
| Feasibility | 2 | Two eligible `person` NPCs, same scene, no story/vendor/items/choices; playback is G3-gated by design and G1 is partial; live API now reports `2_Meridian_Market`, so reachability relies on the saved capture. |
| Brevity | 3 | 9 lines, longest 107 chars, max 4 per step. |

## Blocking

No blocking issues. (Round 1: no rubric 1s, no factual errors, no gate violations. Requesting `overhead-line`/`session-progress` under open G3 is expected for Phase 1.)

## Suggestions (non-blocking)

- Internal consistency: Rollant says "in weeks" (start) and then "for a month" (finish). Pick one.
- The twist implies they once met at one shared "stairs". Consider a half-line on why each switched to his own end (e.g. one of them moved shifts or flats), or make "our spot" deliberately vague from the start so the mix-up reads as plausible.
- "Can't miss the apron" may not hold: `Waiter_2` is also worn by Ianus Baines (and Aska Hosaka) in the same area, and the apron is unverified on the prefab. The full name already carries the identification; consider dropping or softening the apron cue.
- Damian roams about 25 units among several other waiters; A4/A5 should confirm his position after a district round trip (open part of G1) and record the resolved distance, since the live game is currently in `2_Meridian_Market` and could not be re-checked.
