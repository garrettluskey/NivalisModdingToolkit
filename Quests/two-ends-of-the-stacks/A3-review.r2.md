# A3 — Design review: two-ends-of-the-stacks (r2, round 2/3)

**Reviewed:** `A2-brief.r2.md` · **Verdict:** approve

## Duplication check

- Briefs compared: no other briefs. `Quests/*/A2-brief.r*.md` returns only `two-ends-of-the-stacks/A2-brief.r1.md` and `A2-brief.r2.md` (checked 2026-11-14).
- Dialogue queries (`GET /dialogue?search=…&limit=25`, re-run this round at 19:22, catalog 1815):
  - `search=brother` → 22 hits, same set as r1. Sibling-related ones are `Dlg_79BBF40C`, `Dlg_2C6F2215`, `Dlg_8A58A3D1` (Harper's Brother). The rest are story beats (Salma meetings, Miso/John Doe/Idlehands, `Dlg_98B78062` "Brother Brother", `Dlg_9DC37CDA` "Brother Why"; r1 read the last two: no sibling reunion).
  - `search=stairs` → none. `search=halfway` → none. `search=moved` → none (new r2 noun).
  - Relied on r1 for `meet`, `Rakes`, `Stacks`, `waiter` (r2 adds no premise change).
- Overlap found: thematic only, with Harper's brother (`Dlg_79BBF40C`: CorpSec danger, address-seeking). Not a duplicate, and the brief acknowledges it in Grounding.

## Fact spot-checks (≥3)

| Claim | Source checked | OK? |
|---|---|---|
| Rollant Rakes and Damian Rakes are real, name-only KB persons with the same surname | `KnowledgeBase/PEOPLE.md` lines 345 and 1314 ("Name-only NPC record; role not established"). No other KB file mentions "Rakes", so no residence or workplace is on record. | Yes. The new "Damian moved across the Stacks" detail is an invention on a name-only NPC, but contradicts nothing. It's minor and in the same class as the flagged brothers/waiter assumptions. |
| The Stacks is gang-run and residents like it that way | `GET /dialogue?id=Dlg_9E238D64&includeNodes=true` (re-run): "…run by the gangs here. The residents seem to like it that way too." `LOCATIONS.md:102`: "densely built district of residences and businesses" | Yes. "Moved across the Stacks" fits a residential district. |
| Both NPCs eligible, non-story, non-vendor `person` NPCs in `13_Stacks` | `evidence/research-candidates-13_Stacks.json` (r1 verified both captures). Live `/quest-candidates` at 19:22:49 reports `ActiveScene=2_Meridian_Market`, so neither GUID is present; no re-check possible. | Yes, on saved evidence (unchanged from r1). |
| r2 line changes are as stated in "Changes since r1" | `diff A2-brief.r1.md A2-brief.r2.md`: only the pitch clause, `start` lines 2–3, the `start` next-step note, `finish` line 1, and the changes section differ. Roles, flow shape and capabilities are unchanged. | Yes. |
| All lines ≤140 chars, ≤4 per step | Measured: start 82/111/92, visit 50/77/83/52, finish 63/86 | Yes (max 111; 3/4/2 lines). |

## Rubric

| Criterion | Score 1–3 | Justification |
|---|---|---|
| Fun | 3 | The move now explains why "the stairs" means a different place to each brother, so the "MY end / HIS end" reveal lands as a fair, comic payoff. |
| Uniqueness | 3 | No other brief; no base-game missed-meeting premise (`stairs`, `halfway`, `moved` all empty); Harper's brother differs in stakes. |
| Fit | 2 | Tone and gang framing are cited. The brothers relation, waiter job and now Damian's move are small inventions on name-only NPCs, consistent with the KB but uncited. |
| Flow | 3 | Linear, 3 steps; `start` still names target, job and place; `visit` hands back explicitly; dropping the apron leaves the full name as the identifier, which is enough. |
| Feasibility | 2 | Unchanged from r1: two eligible `person` NPCs in one scene, G3-gated playback by design, G1 partial; the live game is in another scene, so reachability rests on the saved capture. |
| Brevity | 3 | 9 lines, longest 111 chars, max 4 per step. |

## Blocking

No blocking issues. No new blocking issues versus r1. (The r2 edits stay within limits, keep the flow, and add no lore that contradicts the KB or dialogue.)

## Suggestions (non-blocking)

- `start` line 2, "Since he moved across the Stacks we meet by the stairs after his shift", can read as "we've been meeting fine since the move", which sits awkwardly next to the pitch's "ever since Damian moved" no-shows. A phrasing such as "we're meant to meet" or "the plan was" would make it clearer that the arrangement itself is what failed. Taste only.
- The A1 dossier could list "Damian moved across the district" next to the other flagged assumptions (brothers, waiter) so the KB-gap record stays complete.
- Carried from r1, still deferred: A4/A5 should confirm Damian's position after a district round trip (G1 open part) and record the resolved distance.
