# VariantLens

VariantLens is a .NET experiment-analysis API for reading A/B test results before a product or growth team ships a variant. It focuses on the parts that are easy to get wrong in real systems: confidence intervals, sequential peeking, underpowered experiments, revenue guardrails, and sample-ratio mismatches.

The project is intentionally small enough to inspect quickly, but it has production-shaped backend concerns: a core domain library, a minimal HTTP API, deterministic sample payloads, CI, Docker packaging, and a no-framework test runner.

## Why this exists

Teams often treat experiment dashboards as a single green or red number. VariantLens makes the decision more explicit:

- Wilson confidence intervals for conversion rates
- two-proportion z-tests against the control arm
- O'Brien-Fleming-style alpha tightening for sequential looks
- sample size estimates for a requested minimum detectable lift
- revenue-per-visitor guardrails
- low-traffic and sample-ratio-mismatch warnings
- machine-readable `ship`, `continue`, `stop`, or `inconclusive` recommendations

## Quick Start

```powershell
dotnet build .\VariantLens.slnx --configuration Release
dotnet run --configuration Release --project .\tests\VariantLens.Tests\VariantLens.Tests.csproj
dotnet run --project .\src\VariantLens.Api\VariantLens.Api.csproj --urls http://127.0.0.1:5109
```

In another terminal:

```powershell
Invoke-RestMethod -Uri http://127.0.0.1:5109/health
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:5109/api/analyze -ContentType 'application/json' -InFile .\samples\signup-experiment.json
try {
  Invoke-RestMethod -Method Post -Uri http://127.0.0.1:5109/api/analyze -ContentType 'application/json' -InFile .\samples\revenue-risk.json
} catch {
  $_.Exception.Response.StatusCode
}
```

## API

| Method | Route | Purpose |
| --- | --- | --- |
| `GET` | `/health` | service status |
| `GET` | `/api/sample/signup` | realistic winning experiment payload |
| `GET` | `/api/sample/revenue-risk` | harmful variant payload |
| `POST` | `/api/analyze` | analyze an experiment payload |
| `GET` | `/api/reports` | list reports produced during this process lifetime |
| `GET` | `/api/reports/{reportId}` | fetch one analysis report |

`POST /api/analyze` returns `200` for normal reports and `422` when the recommendation is `stop`, so CI or release tooling can treat a harmful experiment as a blocking signal.

## Example Output

```json
{
  "recommendation": "ship",
  "comparisons": [
    {
      "variant": "clean-layout",
      "relativeLift": 0.081,
      "pValue": 0.000001,
      "decision": "ship"
    }
  ],
  "guardrails": []
}
```

## Project Layout

```text
src/VariantLens.Core   statistical analysis and decision engine
src/VariantLens.Api    HTTP API and sample endpoints
tests/VariantLens.Tests small no-framework test runner
samples/               request payloads for manual testing
docs/                  verification notes and post drafts
```

## Notes

VariantLens is not a replacement for a full experimentation platform. It is a focused backend service that demonstrates how statistical decision logic, guardrails, and API behavior can be packaged into a testable service.
