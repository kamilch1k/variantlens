# Testing VariantLens

Use these commands from the repository root.

## Build

```powershell
dotnet build .\VariantLens.slnx --configuration Release
```

Expected result: build succeeds with zero warnings and zero errors.

## Unit-Style Test Runner

```powershell
dotnet run --configuration Release --project .\tests\VariantLens.Tests\VariantLens.Tests.csproj
```

Expected result:

```text
PASS Analyzer ships a strong, powered lift
PASS Analyzer stops a harmful variant
PASS Sequential looks tighten alpha
PASS Underpowered tests continue
```

## API Smoke Test

Start the API:

```powershell
dotnet run --project .\src\VariantLens.Api\VariantLens.Api.csproj --urls http://127.0.0.1:5109
```

Then call it:

```powershell
Invoke-RestMethod -Uri http://127.0.0.1:5109/health
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:5109/api/analyze -ContentType 'application/json' -InFile .\samples\signup-experiment.json
try {
  Invoke-RestMethod -Method Post -Uri http://127.0.0.1:5109/api/analyze -ContentType 'application/json' -InFile .\samples\revenue-risk.json
} catch {
  $_.Exception.Response.StatusCode
}
```

Expected result: the signup sample returns `ship`, and the revenue-risk sample returns HTTP 422 with `stop`.
