# ProofCV: setup and run guide

Everything below is what a person has to do on their own machine. Nothing here is left to finish in code.

## 1. Prerequisites
- .NET SDK 10 (`global.json` pins 10.0.100, newer 10.0.x is accepted)
- Docker (SQL Server 2022 and smtp4dev)
- Bootstrap, Bootstrap Icons and the Noto PDF fonts are already in the zip (`wwwroot/lib`, `wwwroot/fonts`). No `libman restore` needed for a local run.

## 2. Start dependencies
```
docker compose up -d
```
- SQL Server on `localhost:1433` (sa / `Your_strong_Passw0rd!`, matches `appsettings.json`)
- smtp4dev inbox at http://localhost:3000 (SMTP on 2525)

## 3. Local settings
```
cd src/ProofCV.Web
cp appsettings.Development.json.example appsettings.Development.json
```
This seeds an admin (`admin@proofcv.local` / `ChangeMe-Admin-123`) and demo data (`candidate@proofcv.local`, `recruiter@proofcv.local`, password `ChangeMe-Demo-123`; plus the demo issuer `issuer@demo-academy.example` with org "Demo Academy"). Dev-only values; the file is git-ignored.

Optional, to read mail in smtp4dev instead of `App_Data/emails/*.html`:
```
dotnet user-secrets set "Email:Mode" "Smtp"
dotnet user-secrets set "Email:Smtp:Host" "localhost"
dotnet user-secrets set "Email:Smtp:Port" "2525"
dotnet user-secrets set "Email:Smtp:UseStartTls" "false"
```

## 4. Run
```
dotnet run --project src/ProofCV.Web
```
`Properties/launchSettings.json` makes it listen on **https://localhost:7001** (and http://localhost:5001). First time only: `dotnet dev-certs https --trust`. The database is created on first start (`Database:Strategy = EnsureCreated`). Reset it with `dotnet run --project src/ProofCV.Web -- --reset-db`.

Open https://localhost:7001 for the landing page, `/account/login` to sign in.

## 5. GitHub account linking (the only external URL setup)
Optional. Without it, `/candidate/connections` shows "GitHub linking is not configured".
1. https://github.com/settings/developers > OAuth Apps > New OAuth App
2. Homepage URL: `https://localhost:7001`
3. Authorization callback URL: `https://localhost:7001/signin-github`
4. Generate a client secret, then:
```
cd src/ProofCV.Web
dotnet user-secrets set "Authentication:GitHub:ClientId" "<id>"
dotnet user-secrets set "Authentication:GitHub:ClientSecret" "<secret>"
```
5. Restart. If you run on another port, change `App:PublicBaseUrl` and the callback URL to match.

Details: `docs/GITHUB_OAUTH.md`.

## 6. Checks
```
dotnet build -warnaserror
dotnet test
```
Tests use SQLite in memory, no Docker needed.

## 7. Production notes
Set real values for `Seed:AdminPassword`, `Security:IpSalt`, `Certificates:SigningKey` (user-secrets or environment variables), switch `Email:Mode` to `Smtp` with a real server, and set `App:PublicBaseUrl` to the public HTTPS URL.
