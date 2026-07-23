# Repository instructions

These instructions apply to the entire repository.

- Read this file and the relevant files under `docs/` before implementing changes.
- Keep all shared code cross-platform. Do not introduce Windows-only assumptions into shared code.
- Use Avalonia UI and MVVM; keep code-behind limited to view concerns.
- Preserve the dependency boundaries documented in `docs/architecture.md`.
- Prefer direct executable invocation with structured argument lists over shell command strings.
- Never log or expose credentials, AWS access keys, secret keys, session tokens, passwords, raw AWS credential files, or complete environment-variable sets.
- Require explicit user confirmation immediately before any future state-changing operation.
- Add or update focused tests for every behavior change.
- Run `dotnet build --no-restore` and `dotnet test --no-build --no-restore` before completion.
- Keep documentation current whenever architecture or security boundaries change.
