# Publishing to NuGet.org (Trusted Publishing)

Repository: `saraff-9EB1047A4BEB4cef8506B29BA325BD5A/Saraff.Twain.Aux`
Workflow: `.github/workflows/publish.yml`

Publishing uses NuGet.org **Trusted Publishing** (OIDC) — no long-lived NuGet API key is stored in GitHub.

## 1. NuGet.org policy

Sign in to nuget.org, open **Account → Trusted Publishing** (`https://www.nuget.org/account/trustedpublishing`) and create a policy:

| Field | Value |
|---|---|
| Policy name | `Saraff.Twain.Aux release` |
| Package owner | your nuget.org account or organization |
| Repository Owner | `saraff-9EB1047A4BEB4cef8506B29BA325BD5A` |
| Repository | `Saraff.Twain.Aux` |
| Workflow File | `publish.yml` (file name only) |
| Environment | `nuget` |
| Package scopes | `Saraff.Twain.Aux`, `Saraff.Twain.Aux.Contracts` (or a `Saraff.Twain.Aux*` glob) |

The workflow uses `environment: nuget`; leave the policy environment empty only if you also remove that line from the workflow.

For private repositories the policy may remain temporarily active for 7 days until the first successful publish; the first successful publish permanently binds it to the repository/owner IDs.

## 2. GitHub secret

Add the NuGet.org **profile name** (not email):

- Repository secret `NUGET_USER`, or
- Environment secret `NUGET_USER` on the `nuget` environment.

No `NUGET_API_KEY` secret is needed. The workflow exchanges a GitHub OIDC token for a temporary NuGet key valid for about one hour.

## 3. Release flow

1. Bump `Version` in both:
   - `src/Saraff.Twain.Aux/Saraff.Twain.Aux.csproj`
   - `src/Saraff.Twain.Aux.Contracts/Saraff.Twain.Aux.Contracts.csproj`
2. Commit and push.
3. Create and push a tag matching the version:
   ```powershell
   git tag v2.1.0
   git push origin v2.1.0
   ```
4. The workflow:
   - extracts the version from the tag (`v` prefix removed) or the manual input;
   - verifies it matches both project versions;
   - builds, tests, packs;
   - obtains a short-lived key with `NuGet/login@v1`;
   - pushes `Saraff.Twain.Aux.Contracts` and `Saraff.Twain.Aux` with `--skip-duplicate`.

`Saraff.Twain` is strong-named and `1.1.0` uses assembly version `1.1.0.0` (previously `1.0.33.756`). Deploy host folders wholesale with the matching `Saraff.Twain.dll`; for net48, regenerate binding redirects to `1.1.0.0`.

Manual run: **Actions → Publish to NuGet → Run workflow**, enter the version (for example `2.1.0`).

## 4. Troubleshooting

- `401 No matching trust policy`: check repository owner/repository, workflow file name, environment `nuget`, and that the policy is active; the `NUGET_USER` must be the profile name.
- `403` from `NuGet/login`: the job must have `permissions: id-token: write`.
- `409 Conflict` / duplicate: the version is already published; bump the version. `--skip-duplicate` keeps re-runs idempotent.
- Version mismatch: tag/manual input must exactly match `Version` in both csproj files.
- Workflow triggered from a fork: OIDC publishing is not available there.
- The temporary key expires after about one hour; keep login immediately before push.

## 5. Package IDs

- `Saraff.Twain.Aux`
- `Saraff.Twain.Aux.Contracts`

The Aux package depends on the Contracts package; both are pushed by the same workflow.
