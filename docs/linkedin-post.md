# LinkedIn Post Draft

I built VariantLens, a small .NET backend for analyzing A/B experiments before a product team ships a variant.

The goal was to make an experiment report less like a single dashboard number and more like a decision artifact:

- conversion confidence intervals
- two-proportion z-tests
- sequential-look alpha adjustment
- sample-size estimates
- revenue-per-visitor guardrails
- sample-ratio-mismatch warnings
- API responses that can block a risky rollout

It is intentionally not a giant platform. It is a compact backend service with a core domain library, HTTP API, sample payloads, Dockerfile, CI, and a no-framework test runner.

Repo: https://github.com/kamilch1k/variantlens

#dotnet #backend #experimentation #softwareengineering #datascience
