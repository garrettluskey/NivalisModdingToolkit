# A1 — Research dossier: two-ends-of-the-stacks (r1)

Every row cites a source: a KB entry, a dialogue ID, or an API capture. Captures are saved, trimmed, in [`evidence/research-candidates-13_Stacks.json`](evidence/research-candidates-13_Stacks.json) (`/quest-candidates @ 2026-11-14T19:18:14` and `@ 19:18:55`). Uncited rows are marked *assumption*.

## Lore and setting

| Fact | Source |
|---|---|
| The Stacks is a densely built district of residences and businesses. | `LOCATIONS: The Stacks` (41774878…; Dlg_22651814/DFr_534418D7) |
| The Stacks is described as mostly run by gangs, and the residents seem to like it that way. | `Dlg_9E238D64` / `DFr_6EFDC3D0` (Ava, "Be careful in The Stacks, it's mostly run by the gangs here…") |
| The Dirty 3:30 gang is reported to have taken on informal governing functions in parts of the Stacks. | `COMPANIES: The Dirty 3:30` (Txt_A23C1882) |
| Steam from the Stacks is part of the city's texture (Saban on light at the Docks). | `Dlg_22651814` / `DFr_534418D7` |
| Rollant Rakes is a name-only NPC record, with no role established. | `PEOPLE: Rollant Rakes` (loc:61464252…) |
| Damian Rakes is a name-only NPC record, with no role established. | `PEOPLE: Damian Rakes` (loc:24cd52fa…) |
| A third Rakes, Emilia, is also a name-only record. Not used. | `PEOPLE: Emilia Rakes` (loc:81271421…) |
| Rollant and Damian are brothers. | *assumption* (shared surname only) |
| Damian works as a waiter. | *assumption*, supported by his `Waiter_2` prefab and his position among other waiter/chef/cleaner prefabs (`/quest-candidates @ 19:18:14`) |
| The two meet nightly at "our spot", by the stairs at each brother's own end. | *assumption*, mod-invented and minor. It names no real venue. |

## Base-game dialogue tone and overlap

| Dialogue ID | Speaker | Relevance (tone sample or overlap risk) |
|---|---|---|
| `Dlg_9E238D64` (DFr_6EFDC3D0) | Ava (`Ntt_DC270F89`) | Tone: wry, wary of gangs. The quest's last line echoes "residents like it that way" without restating it. |
| `Dlg_22651814` | Saban Greggs (`Ntt_FF9CE953`) | Tone: friendly crowd chatter ("Hey, good to see you again", "Take care!"). The register to match. |
| `Dlg_79BBF40C`, `Dlg_2C6F2215` ("Harper's Brother 1 help/nohelp") | `Ntt_BB92D958` | **Overlap risk:** a brother looking for a sibling. That is a dark CorpSec threat ("They might kill her!"), with the player asked for an address. This quest is a light, mutual missed meeting with no danger and no secrets disclosed. Different premise, but the reviewer should judge. |
| `Dlg_B579D256` ("Hire a waiter", Noodle Bar) | `Ntt_A23B2702` | Native staff hiring exists. The quest doesn't hire, recruit or reference Damian's employer. |
| `Dlg_7B3EB1DA` ("Learn about Staff Shifts") | — | Native shift mechanics exist. "Shift" here is flavour only; no mechanic is implied. |

Queries run (`GET /dialogue?search=…&limit=25`, which matches IDs, names, descriptions and arcs, not full text): `Rakes` (0), `brother` (22, all story; the Harper brother pair above is the only sibling-seeking premise in names), `Stacks` (3: Dlg_22651814, Dlg_9E238D64, Dlg_D9414C99 "Go to Stacks Murder Scene"), `pier` (4, the Cassius arc), `waiter` (1), `shift` (1), `sibling` (0), `family` (1: Dlg_2D500E37), `apology` (0).

## Live NPC candidates (scene: `13_Stacks`)

Captures `@ 19:18:14` and `@ 19:18:55`: 128 characters, 87 eligible, 59 with a Person.

| Candidate | Identity kind | PersonAsset or prefab | Eligible | Approximate place |
|---|---|---|---|---|
| Rollant Rakes | person `72ff6c16-0976-4a1c-ae13-6249abab2c98` | `Random Male 05_2` | yes (HasStory=false, Vendor=false) | Lower floor near the chef/waiter cluster at about (37, -4, -97). Moved under 1 unit between captures. |
| Damian Rakes | person `feca64e4-b833-4cc7-8bcf-e328e8369f9b` | `Waiter_2` | yes (HasStory=false, Vendor=false) | Far (south-east) end, among waiter/chef/cleaner prefabs at about (71, -4, -213) → (57, -4, -236). He roams about 25 units. About 120 units from Rollant. |
| Maira Yeung | person | `Chef-1` | yes | Next to Rollant. Not used. |
| Caroline David, Ianus Baines | person | `Waiter_1`, `Waiter_2` | yes | Other waiters in Damian's cluster. Not used. They are why Damian is named in the lines. |
| Aska Hosaka | person | `Waiter_2` | **no** (has-story) | Near Rollant. Excluded. |

## Existing quest briefs checked

- None. `Quests/` contains no other `<slug>/A2-brief.r*.md` (checked 2026-11-14).

## KB gaps (proposals only; do not edit the KB)

- Rollant Rakes and Damian Rakes: proposed relation "brothers"; Damian's role "waiter in the Stacks" (prefab evidence only). User decision.
