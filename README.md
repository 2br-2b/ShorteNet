# ShorteNet

Minimal link shortener. Short links (`/{code}`, random or a custom code you choose) are public; creating, deleting and viewing click logs (time + IP) requires SSO.

## Configuration (environment variables)

| Variable | Default | Meaning |
|---|---|---|
| `Oidc__Authority` | — | OIDC issuer, e.g. `https://auth.example.com/application/o/shortenet/` |
| `Oidc__ClientId` | — | OIDC client id |
| `Oidc__ClientSecret` | — | OIDC client secret |
| `DataDir` | `/data` | SQLite database and Data Protection keys |
| `TrustedProxies` | `10.42.0.0/16` | CIDRs allowed to set `X-Forwarded-For`/`-Proto` |
| `AllowedHosts` | `*` | Semicolon-separated hostnames to answer; the chart sets it from `ingress.host` (or `allowedHosts`) |

## Authentik

Create an OAuth2/OpenID provider (confidential client, scopes `openid profile`) with redirect URI `https://<host>/signin-oidc`, and an application using it. Bind the application to the group that may manage links.

## Install

```bash
kubectl create namespace shortenet
kubectl -n shortenet create secret generic shortenet-oidc --from-literal=client-secret='<secret>'
helm install shortenet oci://ghcr.io/2br-2b/charts/shortenet -n shortenet \
  --set oidc.authority=https://auth.example.com/application/o/shortenet/ \
  --set oidc.clientId=<client-id> --set oidc.existingSecret=shortenet-oidc \
  --set ingress.enabled=true --set ingress.host=s.example.com
```

## Development

```bash
dotnet test
docker build -t shortenet:dev .
```

## Releases

Dependabot PRs (minor/patch) auto-merge once CI passes. A daily workflow releases a new patch version (image + chart on GHCR) when `main` has new commits. Pushing a tag such as `v0.2.0` releases that version right away, which is how to bump minor/major.

Auto-merge only waits for CI if `main` has a branch protection rule requiring the `test` check, and "Allow auto-merge" is on in the repo settings.
