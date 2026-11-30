# A2 — Quest brief: Two Ends of the Stacks (r3)

**Slug:** `two-ends-of-the-stacks` · **Scene:** `13_Stacks` · **Dossier:** `A1-dossier.r1.md` · **Spec (lines, roles, flow):** [`A4-spec.json`](A4-spec.json)

From r3 on, the spoken lines, roles and flow live only in `A4-spec.json`, the executable spec. This brief holds the rationale. It doesn't repeat the lines (see the pipeline change in `Quests/README.md`).

## Pitch

Rollant Rakes hasn't seen his brother Damian at their nightly meet-up in weeks and thinks he did something wrong. Find Damian somewhere in the Stacks: he swears it's *Rollant* who stopped coming. Since Damian moved out, each brother has been waiting at "the stairs" by his own place. The payoff is a small laugh and a fix (meet halfway), in a district the base game frames as gang-run and wary.

## Roles

See the spec's `npcs`. Both are `person` identities (Person GUIDs from `/quest-candidates`), so the game's name display, not a costume or place, identifies them.

## Why r3 (design pass required before playback)

`A6-review.r2.md` (first suggestion) and `A5-verification.r2.md` ("Design risk") required this pass before G3 playback. Live captures show that neither brother has a fixed place:

| Capture | Rollant (x, z) | Damian (x, z) | Distance |
|---|---|---|---|
| 2026-11-14 19:18:14 | (37, −97) | (71, −213) | ~121 |
| 2026-11-14 19:28:12 | (68, −86) | (8, −103) | ~62 |
| 2026-11-14 19:29:54 (A6 r2) | (35, −97) | (−9, −102) | ~44 |
| 2026-11-17 10:44 (this pass) | (33, −104) | (−8, −105) | ~41 |

| r2 claim | Problem | r3 |
|---|---|---|
| "He waits tables at the far end of the Stacks" | Not supported: the brothers are 41–140 units apart and often in the same band. | "He's out somewhere in the Stacks; never stays put. Find Damian Rakes…": no direction. The name is the identifier. |
| "Since he moved across the Stacks" (start 2) | Implies a geography, and A3 r2 found it ambiguous (suggestion 1). | "Since he moved out, the plan is the stairs after his shift": no geography. The arrangement itself is what's failing (A3 r2 suggestion 1 taken). |
| "The stairs at MY end / HIS end" (visit 3), "His end?" (finish 1) | Depends on the "far end" geography. | "the stairs by MY place / by HIS" and "His stairs? … on mine". The misunderstanding no longer needs a map: each brother assumed "our stairs" meant the ones by his own home. |
| Role text: "a waiter … far (south-east) end" | Placement and costume aren't stable facts. A5 r2 had already corrected the `role` strings. | `role` says "no fixed spot" and "spot varies". `Waiter_2` was observed on every capture, but the lines no longer depend on it. |

Kept: the core story, the gang-complaint flavour, "whoever actually shows up", "bringing the bowls", and the 3-step shape (`start` → `visit` → `finish`).

## How the player finds each target

- **Start:** Rollant, somewhere in the Stacks. Out of game, `GET /mod-quests` returns `Runtime.Next` with the target's live position.
- **Visit:** the start lines name "Damian Rakes" and "somewhere in the Stacks". Talking to Rollant again during `visit` repeats his last line ("Find Damian Rakes…"), with no progress change.
- **Finish:** Damian's last line hands back explicitly to Rollant, whom the player already met.

Because the positions move, the brief makes no promise of a walking distance. The quest stays in one scene.

## Grounding

Unchanged from r2 (cited in `A1-dossier.r1.md`): Stacks gang framing (`Dlg_9E238D64`, `LOCATIONS: The Stacks`), and Rollant and Damian Rakes as name-only same-surname persons (`PEOPLE`). Assumptions, proposed as KB gaps rather than lore: they are brothers, Damian works shifts, and Damian moved out. "His shift" no longer names a job.

## Capabilities

`overhead-line` and `session-progress`. Both are delivered by the session-only playback runtime (PHASE0 G3, approved 2026-11-17). `mod-progress` is not requested (G2 open).

## Changes since r2

There were no blocking A3 items. This pass is the carry-forward condition from A6 r2 (see the table above). It also takes A3 r2 suggestion 1 ("the plan is").
