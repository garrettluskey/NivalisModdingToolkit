# A2 — Quest brief: Two Ends of the Stacks (r1)

**Slug:** `two-ends-of-the-stacks` · **Scene:** `13_Stacks` · **Dossier:** `A1-dossier.r1.md`

## Pitch

Rollant Rakes hasn't seen his brother Damian in weeks and is sure he did something wrong. Walk to the far end of the Stacks and Damian swears it's *Rollant* who stopped showing up. Each brother has been loyally waiting every night at "our spot": the stairs at his own end of the district. The payoff is a small laugh and a fix (meet halfway), in a district the base game frames as gang-run and wary.

## Roles

| Role key | Who (role and place; a name only for `person` NPCs) | Identity kind expected | Why this NPC fits |
|---|---|---|---|
| `giver` | Rollant Rakes, a local on the lower floor near the chef and waiters' tables, close to where the player arrives in the Stacks | `person` (`72ff6c16-…`) | Eligible named crowd NPC, stayed in place across captures, shares a surname with Damian (`PEOPLE`). |
| `brother` | Damian Rakes, a waiter at the far (south-east) end of the Stacks, among the other waiters and cooks | `person` (`feca64e4-…`) | Eligible named crowd NPC in a `Waiter_2` uniform, about 120 units away (a real walk, same scene). |

## Flow

Linear, 3 steps. All lines are 140 characters or fewer, with at most 4 per step.

| Step id | Role | Lines (verbatim) | How the player knows where to go next |
|---|---|---|---|
| `start` | giver | "Got a minute? My brother Damian hasn't turned up to our spot in weeks. Not a word." / "Every night after his shift we'd meet by the stairs, split a bowl, and complain about the gangs." / "He waits tables at the far end of the Stacks. Ask him what I did wrong. Damian Rakes. Can't miss the apron." | Named target (Damian Rakes), job (waiter, apron) and place (the far end of the Stacks). |
| `visit` | brother | "Rollant sent you? He's the one who stopped coming!" / "I've stood by our stairs every night after close. Every single night. Nobody." / "…Wait. The stairs at MY end. He's been waiting at the stairs at HIS end, hasn't he?" / "Tell him: halfway. Tomorrow. I'm bringing the bowls." | Explicit hand-back ("Tell him") to Rollant, whom the player has already met. |
| `finish` | giver | "His end? I've been glaring at strangers on my stairs for a month." / "Halfway, then. Thanks, friend. Round here you learn to love whoever actually shows up." | Completes. |

## Grounding

- The Stacks is a dense residential/business district, framed as gang-run and liked that way by its residents (`LOCATIONS: The Stacks`; `Dlg_9E238D64`/`DFr_6EFDC3D0`). The gang complaint and the "whoever actually shows up" line lean on this without inventing gang lore.
- Rollant Rakes and Damian Rakes are real, name-only, same-surname KB persons (`PEOPLE`). The brothers relation and the waiter job are flagged assumptions (A1) and proposed as KB gaps.
- Both were live, eligible, non-story, non-vendor `person` NPCs in `13_Stacks` (`/quest-candidates @ 2026-11-14T19:18:14`, `@ 19:18:55`).
- Unlike `Dlg_79BBF40C`/`Dlg_2C6F2215` (Harper's brother: CorpSec danger, address-seeking), this is a mutual missed meeting with no danger.

## Capabilities

- `overhead-line`: show each step's lines on the resolved NPC. **Gated: G3** (playback not implemented; needs approval).
- `session-progress`: advance step state for the session. **Gated: G3.**
- `mod-progress` is **not requested**: G2 is open (no loaded-save key).

## Changes since r0

First revision.
