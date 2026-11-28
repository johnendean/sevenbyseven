# A record Discogs does not list is described by hand

Some records I own are on no catalogue at all: white labels, test pressings, private presses, a local band's self-release. Until now such a record could not enter the Collection, because every Release was a Discogs entry. We now let me describe it myself as an Unlisted Release, which lives in the Catalogue beside the Discogs Releases. This narrows docs/adr/0001: Discogs is still the only *external* source, but it is no longer the only way a Release comes to exist.

Describing a record is the last resort, not the first. When a search finds nothing, or nothing right, I first correct what the photograph was read as, or paste a Discogs link, and search again. Describing is offered only once Discogs has actually been searched and has nothing. It is not offered while Discogs is unreachable, because that record is most likely on Discogs, and describing it would leave a duplicate with nothing linking it to the real entry.

## Considered Options

**Leaving such records out** keeps the Catalogue a pure mirror, but then the Collection is no longer every Copy I own. It also leaves out exactly the records most likely to be played out, and they could never be a Play.

**A separate store for hand-described records** keeps the mirror pure in storage, but everything that reads a Release (the Collection, Gigs, Repeats) would then have to look in two places for one concept.

**Copying the nearest Discogs candidate's details** as defaults was rejected. Those candidates were offered and turned down because they are the wrong pressing.

## Consequences

- A Release no longer always has a Discogs id. Anything keyed on it, such as fetching, refreshing or linking out, has to allow for an Unlisted Release, and a refresh never touches one.
- An Unlisted Release has no Master, so Repeats and play counts are judged on the Release alone. A second copy of the same record must join the existing Unlisted Release rather than create another, so my existing Unlisted Releases are offered as Match Candidates before a new one is described.
- Fields I leave empty take the placeholders Discogs itself uses for an unknown ("Not On Label", "none", "Unknown"; year left empty), so an Unlisted Release reads like a sparse Discogs entry in every listing.
- The Scan's photograph is kept as an Unlisted Release's sleeve image. This is a deliberate exception to docs/adr/0002, where photographs are discarded, because there is no catalogue image to fall back on.
- If a record later appears on Discogs, its Unlisted Release could be linked to that entry and its Copies moved across. That is not built, and nothing here should rule it out.
