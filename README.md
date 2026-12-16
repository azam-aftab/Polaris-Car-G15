# Polaris CAR

Local .NET 10 CAR workflow application with a SQL Server database and Angular client.

## Build the Angular client

The Angular build outputs the API-hosted SPA to the ignored `src/Car.Web/wwwroot`
directory. Build it before running or publishing the API:

```powershell
Push-Location src/Car.Web/ClientApp
npm ci
npm run build
Pop-Location
```

## Local seed import

Apply the checked-in EF migrations explicitly before importing:

```powershell
dotnet ef database update --project src/Car.Infrastructure --startup-project src/Car.Web
```

Configure `Jwt:SigningKey` in the `Car.Web` user-secrets store before starting the
web project. The SQL Server connection is configured as
`ConnectionStrings:CarDatabase` in `src/Car.Web/appsettings.json`; the CSV contains
only synthetic CAR snapshots and `@acme.test` user aliases, never passwords.

From the repository root, run the Development-only importer with:

```powershell
dotnet run --project src/Car.Web -- --import-seed
```

The command reads `data/car-seed.csv`, inserts missing CAR numbers without
overwriting existing CARs, and prints inserted, skipped, and conflict counts. An
existing CAR with the same number but different seed values is reported as a
conflict and left unchanged. Synthetic aliases are mapped to matching application
users; missing synthetic users are provisioned without passwords and can be
completed separately through the protected local-user bootstrap process. No
notification outbox rows are created. Each inserted snapshot receives one
`SeedImport` history row, not fabricated workflow history. The SQL Server CAR
number sequence is reconciled so the next number follows the highest existing
`CAR-<year>-NNNN` number (at least 21).

Run the import command again to verify idempotency; exact existing snapshots are
reported as skipped.
