# Engine2: comparison with the old engine and possible improvements

Status: 2026-11-23, branch `user_data`. Engine2 is the attribute-driven search engine in
`Unite.Indices.Search/Engine2`; the old engine is `Unite.Indices.Search/Services/*SearchService.cs`
with `Unite.Indices.Search/Engine/`.

## Verification

- 404 tests in `Unite.Indices.Search.Tests`:
  - unit tests on generated queries (criteria JSON, registry, plans, access, key paging, results);
  - 30 integration tests against a disposable Elasticsearch 7.17 in Docker, with a small fixture
    dataset indexed by the `Unite.Indices.Context` index services (`Integration/Dataset.cs`);
  - 236 comparisons: old services and Engine2 on the same index, 18 criteria cases × 9 targets ×
    root user and project member.
- 230 comparisons return identical totals and IDs. 6 differ, all on the projects target. Each of
  these is asserted with the results of both engines and a reason; all are defects of the old engine
  (see below).

## Advantages of Engine2

### Correctness

1. **No silent truncation.** The old engine collects linked IDs with a terms aggregation limited to
   1000 values per stage and drops the rest without notice. Engine2 pages through all keys with
   composite aggregations (`after_key`) and splits key sets larger than `index.max_terms_count` into
   several terms queries.
2. **Same-specimen correlation everywhere.** The old projects search matches donor IDs and specimen
   IDs on different elements of `donors[]` (a female donor and a DEL mutation of another donor match
   the same project). Engine2 keeps the correlation for every target.
3. **Consistent access.**
   - The old projects search is not personalized: criteria on other documents also find projects
     the user has no access to, which reveals that data of hidden projects exists.
   - The old engine restricts by project *name*, uses a `"-"` placeholder for "no projects", and
     blocks with `Task.Wait()` inside async code.
   - Engine2 restricts by project ID through a replaceable `IAccessService`, as the first stage,
     including `Get` and `Stats`. The project list stays public and is marked with `IsAccessible`.
4. **One meaning of exclusion.** In the old engine, "not" on donor criteria acts as a negated
   include in all services except projects. Personalization adds a positive project filter, so the
   donor criteria are never "all negative". Engine2 has explicit `include` and `exclude` criteria per
   document and negated groups for "is not".
5. **Errors are visible.**
   - Old services return an empty result when a request fails.
   - Engine2 key collection throws on invalid responses.
   - Invalid criteria (unknown fields, wrong value types, unknown JSON properties) are rejected
     when the JSON is read.

### Capability

6. **Arbitrary criteria.** And/or trees, negated groups, exists, typed values and ranges on any
   searchable field of any document. The old engine has a fixed criteria shape with AND only and a
   "not" per field.

### Maintenance

7. **One generic service instead of ten copies.** The old engine has ten hand-written services of
   about 150–200 lines each with repeated stage code. In Engine2, stage order, joins and bridges are
   derived from attributes on the index models (`[SearchableDocument]`, `[Searchable]`, `[EntityKey]`,
   `[References]`, `[SearchOrder]`, `[ExcludedFromGet]`). A new filter is a `[Searchable]` attribute
   instead of changes to a criteria class, base filters, every filters collection and the docs.
8. **Tested.** The old engine has no tests.

### Efficiency

9. **Fewer requests.** One request per stage collects several keys at once (for example specimens
   and genes); identity joins need no request.
10. **Stats runs the stages once.** The old `Stats` reruns the whole search, with all stages, for
    every page of 499 documents.
11. **Working free text.** The old `multi_match` without fields fails on numeric fields. Engine2
    searches only the text fields of the target, leniently.

## Possible improvements, ranked by impact and value

| # | Improvement | Impact | Effort | Why |
| --- | --- | --- | --- | --- |
| 1 | **Deep paging in `Stats`** with `search_after` (or a point in time) instead of `from`/`size` | High | Low | `Stats` pages with `from`, which Elasticsearch refuses beyond `index.max_result_window` (10,000). The engine's index services return an empty result on failure, so stats of large result sets (variants) end up silently incomplete. The old engine has the same defect. Totals are exact: `SearchQuery` sets `track_total_hits`. |
| 2 | **Read only `id` and `data` in `Stats`** (`_source` includes) | Medium–high | Very low | `Stats` loads whole documents (variants with all specimens) to read two fields. |
| 3 | **Remove UNITE specifics from the engine**: typed result handlers (`IResultsHandler<T>`) instead of `IAccessService.Annotate`; `Stats` merging `DataIndex` moved to the UNITE layer on top of a generic "all matches" enumeration; explicit document registration instead of scanning the attributes' assembly | High | Low | The engine should not know `ProjectIndex`, `DonorIndex` or `DataIndex`; any set of index models with the attributes should work. |
| 4 | **Connect to consumers**: `SearchCriteria` → `CriteriaContainer` converter (keeping the old meaning of donor "not"), DI registration, `SearchScope` from user claims (root → `All`), side-by-side run of both engines on development data with logged differences | Very high | Medium | Required before Composer and Analysis can switch; the side-by-side run is the proof on real data. |
| 5 | **Own query builder behind a backend interface**, removing the old `Engine/` (filters, `SearchQuery`, per-collection index services) | High | Medium | Engine2 builds queries through the old `IFilter` tree, which drops empty filters silently (an empty key set would match everything; callers guard against it today). One generic index service per document, named by `[SearchableDocument]`. Basis for other databases. |
| 6 | **Stage metrics**: timing, key counts and requests per stage in logs | Medium | Low | Needed before performance work and for the side-by-side run. |
| 7 | **Documentation**: `Docs/search-criteria*.md`, `Docs/search-engine.md`, `AGENTS.md` (test project, Docker for integration tests, CI) | Medium | Low | The docs describe the old engine only. |
| 8 | **Wider comparison**: all searchable fields, CNV profiles and expressions as targets, queries used by Analysis | Medium | Low–medium | Closes the remaining coverage gaps. |
| 9 | **In-memory backend** (LINQ over objects with the compiled field expressions) | Medium | Low–medium | Proves the backend interface is independent of the database; unit tests can check results instead of query JSON; Elasticsearch and in-memory results can be compared like old and new engines today. |
| 10 | **Selective stages first**: order stages by estimated result size where correctness allows | Medium | Medium | Smaller key sets make later stages faster. Only after #6 shows the need. |
| 11 | **Keys as handles instead of sets** (subqueries in SQL, possibly terms lookup in Elasticsearch) | Medium (later) | High | Only needed for a SQL backend or very large key sets. |
| 12 | **Explain results**: which stage matched or excluded what | Low–medium | Medium | Debugging, possibly a portal "why is this here" view. |

**Suggested order:** #1 and #2 (quick, #1 is a real defect), then #3, then #4 and #5 (the path to
replacing the old engine), with #6–#8 during the side-by-side run.

## Decoupling from Elasticsearch

The criteria model, field registry (typed expressions), entities and references, the search plan and
access are database-neutral. Specific to Elasticsearch are the `.keyword` term property, the query
building, the terms limit, composite key paging, `multi_match` and similarity queries, and the index
services. With the backend interface of #5, a SQL backend (Postgres JSONB with the same documents,
tables mirroring the documents, or the normalized source database) becomes possible; staged key
collection works there but SQL could combine the whole plan into one query (#11). A SQL backend, like
a move to Elasticsearch 8, needs the owner's agreement (see `AGENTS.md`).
