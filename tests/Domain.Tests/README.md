# Existing-code test baseline

## Scope and reproducibility

First small test package: SharedKernel pagination/value equality and Course constructor validation/catalog filtering. No production changes, databases, HTTP requests, real users, gateway calls, or native media processing. The example.invalid URLs are values only; tests do not fetch them.

Development base: local master 9f6962f. Its two unpublished ancestor commits are NOT authorized for publication in this package. Staged, unstaged and untracked changes in the original checkout are excluded. Publication is on hold pending safe synchronization of the base.

Run only the isolated project (do not run the whole solution's existing seed tests):

```powershell
dotnet test tests/Domain.Tests/Domain.Tests.csproj --settings tests/Domain.Tests/coverage.runsettings --collect:"XPlat Code Coverage" --logger "trx;LogFileName=domain.trx" --results-directory TestResults/domain
```

For offline operation, restore first with `--source` pointing to an existing local NuGet package cache and `-p:NuGetAudit=false`, then add `--no-restore` to the test command. No machine configuration changes are required. Results remain ignored under TestResults.

## Measured results

Local run: 19 passed, 0 failed, 0 skipped on .NET 8 with SDK 9.0.308. Coverlet reports 58/255 executable lines (22.74%) and 8/14 branches (57.14%) for the two included assemblies. SharedKernel line coverage: 42.62%; Course.Core: 16.49%. These are NOT whole-solution percentages or a claim of completed behavioral coverage. No percentage gate is imposed. Generated/compiler-generated code is excluded; untested handwritten code in these assemblies remains in the denominator.

Existing API.Tests baseline: offline restore succeeded, but compilation failed with CS0246 for CourseAppDbContext at UnitTest1.cs:25. No existing API test executed and no baseline coverage was produced. Its sole test body is Assert.Pass. Course.Infrastructure.Tests and Identity.Tests invoke EnsureCreated and DataSeeder.Seed before Assert.Pass; they were deliberately not executed because they are not isolated behavior tests.

The domain build reports existing CS0649 warnings for CourseDefinition collections (_sections, _comments, _rates). This package does not change or normalize those behaviors. A separate reviewed regression/fix package is needed for aggregate operations.

The workflow runs only this isolated project and uploads TRX/Cobertura. Hosted CI has not run; publication is blocked.

## Inventory and remaining packages

| Area | Existing meaningful behaviors to cover | Type / isolation | This package / next gap |
|---|---|---|---|
| SharedKernel | Pagination, active filtering, value equality; event/result conventions and reflection utilities | Unit, in-memory objects | Pagination and Blob equality covered; remaining utilities need contract review |
| Course | Constructor constraints, category filtering, sections/comments/rates/content, mapping, persistence | Unit first; EF integration only in disposable synthetic DB; media via fake adapter | Constructor boundaries and catalog covered; aggregate collection initialization/event dispatch and DTO maps next |
| Identity | Signup/login outcomes, profile claims, instructor lookup and mapping | Unit with fake managers; isolated host/DB integration; no external provider | Existing tests are seed routines; replace with behavior tests in a later package |
| Order | Order state, item addition, save events and repository behavior | Unit; synthetic DB integration; fake payment service | Not covered; baseline model differs from uncommitted checkout changes |
| API | Filter/get/create results, validation errors, mapper contracts, event dispatch, payment result handling, video response metadata | Unit with fake repositories/services; isolated host integration | Existing API test does not compile; fix fixture/dependency boundary in a separate reviewed package |
| Admin | Page handler validation, client failures, category/course mapping and upload outcome | Unit with fake HTTP/storage; limited rendering tests | No behavioral suite found; do not count template markup as behavior |
| Web/BFF | Cart add/remove/deduplication, client errors, auth state and component loading/navigation | Unit/component tests with fake local storage and HTTP; isolated host tests for routes | No behavioral suite found; do not contact Identity/API/gateway |

Uncommitted original-checkout OrderController, payment, order DTO, cart/client and BFF route changes are a separate future coverage scope, not part of this baseline. New quiz/progress/submission/entitlement features are not included because they are not yet implemented. Suggested activity ordering is a product preference, not a rule to enforce in tests.

After review of this package: (1) regression tests for existing domain/event/map defects, (2) isolated repository/API tests, (3) Identity/Admin/Web behavior tests. Do not start the next package before review. For subsequent feature or behavior changes, write the expected failing test first (TDD), implement the smallest fix, then refactor with tests green.

## Publication hold and safe synchronization proposal

Metadata inspection confirms the two unpublished commits introduce a signing-key candidate JSON blob and a 176,754,636-byte archive; another signing-key candidate was deleted. No key/archive content was inspected. Identity startup calls AddIdentityServer, but an explicit reference to the new key filename or proof of runtime use was not established. Treat it as sensitive pending owner review; do not infer it is safe from the absence of a filename reference.

Do not push this branch: it inherits both unpublished commits. Do not rewrite local master or touch its index/worktree. After the owner's decision, prepare two replacement commits on the verified remote base, selecting reviewed source changes and excluding key material, the private archive, and other unreviewed personal/binary files at EVERY commit (deleting them in a third commit would still publish their history). Inspect both commit trees and cumulative diff. Check existing remote history separately for previously tracked key candidates without reading their contents. Establish key lifecycle/rotation needs with the owner if they were used. Publish only after authenticated repository ownership/permissions and base synchronization are confirmed; no force push. Then transfer only the test commit onto that clean synchronized base, rerun tests, and open a draft PR. Do not merge it.

Remote configured in the original checkout: HamidRezaMaherian/Education-Infinite. Authenticated ownership/permissions and current remote default branch were not verified. gh is unavailable. No push, remote CI, or PR has occurred.

## Priority comparison on fixed source commit 9f6962f

Structural inventory only: C# lines after removing blank lines, comments, using/namespace lines and standalone braces. Includes declarations; NOT uncovered executable lines. Excludes test code, migrations, generated/designer files, wwwroot, all Razor/HTML template markup, Config.cs and SeedData.cs. Identity C# page handlers remain included because they contain executable authentication/account flows even where template-derived. Method candidates are a syntax heuristic, not a count of business rules. Application projects contain no C# source in this snapshot.

| Layer | Files | Structural C# lines | Method/constructor candidates | Runtime coverage |
|---|---:|---:|---:|---|
| Identity.API | 50 | 1244 | 89 | Not measured |
| Identity.Shared | 1 | 17 | 1 | Not measured |
| Web.Client | 15 | 351 | 47 | Not measured |
| API | 8 | 309 | 31 | Not measured; old fixture fails compilation |
| Admin | 12 | 210 | 27 | Not measured |
| Course.Core | 19 | 204 | 35 | Partial, 16.49% executable line coverage |
| Course.Infrastructure | 17 | 179 | 29 | Not measured; old seed suite not run |
| API.Contracts | 26 | 157 | 5 | Not measured |
| Order.Infrastructure | 8 | 96 | 15 | Not measured |
| SharedKernel | 16 | 94 | 12 | Partial, 42.62% executable line coverage |
| Web.Host | 2 | 72 | 2 | Not measured |
| Order.Core | 5 | 34 | 6 | Not measured |

Module totals using this same structural metric: Identity 1261, API including contracts 466, Web including Host 423, Course 383, Admin 210, Order 130, SharedKernel 94. Do not subtract the Coverlet line counts from these structural totals: their denominators differ. No meaningful behavioral assertions were found in existing Identity tests; this is not proof of 0% runtime coverage. A precise all-project uncovered-line ranking is unavailable.

Next priority: Identity, with moderate confidence based on structural size plus missing behavioral tests, not on a fabricated coverage percentage. First bounded package after review: (1) Instructor-to-DTO mapping and reverse mapping using synthetic fields and avatar values, (2) requested-claim selection in CustomProfileService using fake user/claims services, (3) instructor lookup for an existing or missing synthetic user in an isolated fixture, including the actual query/mapping contract. User/Instructor classes themselves are mostly properties; do not invent business validation rules or getter/setter tests to inflate coverage. Database integration must use a disposable local synthetic database and never the existing seed connection. Its setup is deferred until isolation is verified; no installation has been authorized. Login/signup success and ordinary validation failures follow in the same module's later packages. No attack tests, live providers or new product functionality.

This prioritization records the next package only. It does not claim that package was implemented, or change the 19-test result. All other layers remain in scope. New feature/behavior changes follow TDD; activity ordering remains advisory.

## Clean synchronization candidate (not published)

Separate branch codex/sync-clean starts at the live-verified origin master a29f1a391977887aa274b6eaa568bbf94adb6c2b, which was also the remote default HEAD at inspection. Replacement commits: 06411db and ee0e858. Original master, its index and uncommitted files were not changed.

Known signing-key paths and archives were excluded before applying patches. Unreviewed added/deleted image/video assets were also excluded, preserving remote-base media. A hardcoded client credential in BOTH intermediate source snapshots was replaced with the external configuration lookup Authentication:Oidc:ClientSecret. .gitignore now discourages newly adding archive/key files; it does not remove already tracked historical keys.

Both replacement commits and all new reachable object paths were checked: no newly introduced archive/signing-key paths and no matches from the local credential-pattern scan of changed text blobs. This is a limited pattern scan, not a complete secret-detection guarantee. Metadata inspection of the remote master ancestry found two signing-key candidate JSON files already present and no matching archive paths. Their contents were not read; no remote history was rewritten. Other remote branches were not audited.

Publication remains blocked: a source reference to excluded sample.mp4 remains in Details.razor; external OIDC client-secret configuration is now required; runtime independence of omitted assets/keys is unverified; authenticated repository write permission is unverified. Candidate is a fast-forward descendant of the observed remote master, but has not been built or run. No push/PR occurred. Existing source whitespace warnings are not represented as functional validation.

Before publication, owner decisions are needed on sample media and external secret provisioning/key lifecycle. Recheck the live remote base and authenticated permission, review each candidate commit and only then decide whether to sync. Do not push codex/test-baseline, which still inherits the original unsafe local ancestry; transfer its test-only changes to the approved synchronized base later.
