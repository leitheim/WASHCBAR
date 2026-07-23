# AI workflow

1. Read `AGENTS.md` and the documentation relevant to the requested change.
2. Inspect only the necessary repository areas and state assumptions or security implications.
3. Plan changes that preserve layer boundaries and cross-platform behavior.
4. Implement the smallest complete change without adding unrelated capabilities.
5. Add or update focused tests and documentation.
6. Restore when dependencies change, then build and test with warnings treated as errors.
7. Review the diff for secrets, unsafe command construction, platform assumptions, and accidental scope expansion.
8. Report the outcome, verification performed, remaining risks, and any user action required.
