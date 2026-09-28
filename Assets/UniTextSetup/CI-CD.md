# UniText in CI/CD

UniText is designed so that **CI requires no secrets, no per-developer auth, and no admin involvement**. If you set up UniText through the in-Editor Setup Tool, everything below already works.

## How it works

When you authenticate with your install token, the Setup Tool writes the token directly into `Packages/manifest.json` as part of the registry URL:

```json
{
  "scopedRegistries": [
    {
      "name": "Light Side",
      "url": "https://registry.lightside.media/t/lst_xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx",
      "scopes": ["media.lightside"]
    }
  ],
  "dependencies": {
    "media.lightside.unitext": "2.0.2"
  }
}
```

The token is part of the registry URL. Anyone who clones the repo gets the package automatically - Unity Package Manager just resolves it. **Nothing needs to be configured on the build machine.**

## Verified to work without changes

- GitHub Actions
- GitLab CI
- Bitbucket Pipelines
- Azure DevOps Pipelines
- CircleCI
- Jenkins
- TeamCity
- Unity Cloud Build
- game-ci/unity-builder@v4 and similar Unity-on-CI actions
- Local builds, Docker images, any other environment running Unity

The package resolves the same way `com.unity.*` packages do. There is no extra step.

## What about the legacy `~/.upmconfig.toml` flow?

Customers who set up UniText with `~/.upmconfig.toml` (Bearer-header auth) before token-in-URL existed still work as before. To migrate: open `Tools → UniText → Setup`, paste your token, click Set Up - the manifest is rewritten with the new URL format and `~/.upmconfig.toml` becomes unnecessary (you can remove it manually if you wish).

## Security & rotation

- **The token in the URL is an install credential.** Like a deploy key, like an npm automation token - it lives in your project so the team and CI can install the package. It is not a personal secret.
- **Public repositories.** If your project is open-source, anyone can read the token from `manifest.json`. They still cannot use it after rotation. Per-token rate limiting and usage audit (`lastUsedAt`) are in place.
- **If a token leaks** - open the [portal](https://unity.lightside.media/en/unitext/portal), revoke the leaked token, issue a new one, paste the new one in Setup Tool. Old token stops working immediately on the registry side. Update committed.
- **Per-seat tokens.** Studio licenses come with multiple tokens (one per seat). You can either share one token across the team and CI, or assign different tokens to different developers/environments - each seat has its own audit trail (`lastUsedAt`).

## Troubleshooting

| Symptom | Cause |
|---|---|
| `401 Invalid or revoked token` | Token was revoked, expired, or has a typo. Get a fresh one from the portal and re-run Setup Tool. |
| `403 Token lacks read scope` | Token has wrong scope. Should not happen with regular install tokens - contact support. |
| `404 Not found` on the package | Wrong package name or version. Check your manifest against the [latest release](https://unity.lightside.media). |
| Package resolves locally but fails on CI | Confirm `Packages/manifest.json` is committed and not in `.gitignore`. |
