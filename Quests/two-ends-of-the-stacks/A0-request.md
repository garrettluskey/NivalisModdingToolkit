# A0 — Request: two-ends-of-the-stacks

- **Requested by / date:** User, 2026-11-14 ("Can we have spin up a quest using an opus agent?"). The user did not specify a story; the orchestrator (Opus agent) chose the premise below.
- **Premise (1–3 sentences):** A Stacks local, Rollant Rakes, asks the player to find out why his brother Damian, a waiter at the far end of the Stacks, stopped turning up to their nightly meet-up. Damian says *Rollant* is the one who stopped coming. Each has been waiting at "our spot" at his own end of the district. The player carries back the fix: meet halfway.
- **Where (district/scene, if known):** The Stacks, scene `13_Stacks` (the scene loaded when work started).
- **Constraints:** Phase 1 only: linear talk-to flow, 2 named crowd NPCs (`person` identities), short overhead lines, no choices, items, money or native quest log. The tone is light and warm against the Stacks' gang reputation. The quest is modest: one round trip across one district.
- **Out of scope for this quest:** native quest/save writes; `/debug/action` dialogue navigation; knowledge-base edits; playback runtime (G3), which is not implemented.

## Explicit assumptions (orchestrator, not the user)

1. **Story choice:** the user delegated it. A small personal misunderstanding was chosen over gang or CorpSec plots so it doesn't collide with story arcs.
2. **Brothers:** Rollant and Damian Rakes share a surname in the KB (`PEOPLE: Rollant Rakes`, `PEOPLE: Damian Rakes`, both name-only). Making them brothers is a mod assumption, not established lore. It is proposed as a KB gap in A1, not written to the KB.
3. **Scene:** `13_Stacks`, because it was live and both NPCs were captured there. Other districts were not surveyed.
4. **Independent review:** `_roles/orchestrator.md` requires a different agent for reviews than for authoring, so A3 and A6 are written by separate reviewer subagents. The author (this agent) writes A0, A1, A2, A4 and A5.
5. **Game state:** the game was running with the Local API on, a user save loaded, and the player in `13_Stacks`. No dedicated test save slot was created (that's a manual, user-owned step; PHASE0 G2).
