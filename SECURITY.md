# Security

VariantLens includes deterministic sample payloads only. Do not commit production experiment exports, customer identifiers, API keys, or analytics tokens.

Before publishing changes, run a secret scan such as:

```powershell
rg -n "(sk-[A-Za-z0-9]{20,}|ghp_[A-Za-z0-9_]{20,}|github_pat_[A-Za-z0-9_]{20,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z_-]{35}|xox[baprs]-[A-Za-z0-9-]{20,})"
```
