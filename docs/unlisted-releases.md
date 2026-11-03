# When Discogs has nothing

A handoff note for letting me supply a record's details when a Scan finds nothing, or
nothing right. It records the plan and where the work stands, not why. The reasons are in
[ADR 0011](adr/0011-unlisted-releases-are-described-by-hand.md), and the vocabulary
(Unlisted Release, and the widened Release, Catalogue and Confirmation) is in
[CONTEXT.md](../CONTEXT.md).

Delete this file once the last step has merged.

## What was agreed

Two features, built in this order.

**1. Search again.** The details the photograph was read as are shown as fields I can
correct and fill in, and Discogs is searched again on them.

- Offered on every "No match", on "Discogs couldn't be reached", and, through a
  "None of these" action, beside Match Candidates that are all the wrong pressing.
- The fields are those of `SleeveDetails`: barcode, artist, title, label, catalogue number
  and year. The search takes the same route, in the same order, as one from a photograph
  (barcode, then catalogue number with label, then artist and title), and honours the
  Format, widening to any vinyl in the same way. The only difference is that the read is
  skipped.
- A pasted Discogs release link, or a bare release number, goes straight to that one
  Release as the only Match Candidate.
- It works the same for a Scan that stands alone and one in a Stack. In a Stack the new
  candidates replace that Scan's old ones, for every device watching.

**2. Unlisted Releases.** A last resort, offered only once Discogs has actually been
searched and had nothing. It is never offered while Discogs is unreachable.

- **Required:** artist, title, and at least one Track (position and title). The Track list
  starts with one row filled in, position "A" with the record's title, so on a 7" accepting
  it is enough.
- **Optional:** label, catalogue number, country, year, Format and a free-text pressing
  description, filled in from what the Scan read and from the Stack's Format. Fields left
  empty take Discogs' own placeholders: "Not On Label", "none", "Unknown". The year stays
  empty, because Discogs leaves it empty too.
- Before describing a new one, my existing Unlisted Releases that fit what I typed are
  offered as Match Candidates, so a second copy joins the same Release.
- Describing one is a Confirmation: it ends the Scan and creates a Copy, with the Stack's
  defaults when there is a Stack.
- The Scan's photograph is kept as its sleeve image.
- It can be edited afterwards, as Discogs Releases cannot, but its last Track can never be
  removed.
- It is never re-fetched, and refreshes never touch it.
- Reachable only from a Scan for now. There is no "add by typing" on the Collection page.
- Not built: linking an Unlisted Release to a Discogs entry that turns up later. Nothing
  should rule it out.

## Steps

| Step | PR |
| --- | --- |
| ADR 0011, the CONTEXT.md changes and this note | |
| Search again: API and Web, for a Scan alone and in a Stack | |
| Unlisted Releases in the model: `Release.DiscogsReleaseId` optional, migration, kept sleeve image, at least one Track | |
| Describing an Unlisted Release from a Scan, with existing ones offered first | |
| Editing an Unlisted Release from its Copy page | |
| README and a last pass over ADR 0011 against the code; delete this file | |

### Search again, in outline

- `ISleeveIdentifier` gains a search from `SleeveDetails` and a Format, sharing the route
  order with `IdentifyAsync` (steps 2a to 2c), and a lookup by Discogs release id that fetches
  the one release and offers it as the only candidate.
- `POST /identifications/searches` for a Scan alone. For a Stack,
  `POST /stack/scans/{scanId}/search`, which replaces that Scan's result. It is refused when
  the Scan is over or being confirmed, as Confirmation is.
- Web: one search-again form shared by the Scan and Stack pages, filled in from the
  result's `Details`. Parsing a Discogs link to a release id belongs in a contracts project,
  so it can be tested and shared.

### Unlisted Releases, things to watch

- Everything keyed on `DiscogsReleaseId` must allow for it being absent: the unique index,
  `EnsureAsync`, `MatchCandidate`, `ConfirmScanRequest`, the `collection/add/{id}` route,
  and anywhere that links out to Discogs.
- The Stack's Confirmation currently checks that the release was one of the Scan's
  candidates (`TryBeginConfirmation`). Describing an Unlisted Release is a Confirmation with
  no candidate to check against, so it needs its own claim.
- Repeats and play counts fall back to the Release when there is no Master, which already
  covers Unlisted Releases. Check that `SameRecord` agrees.
