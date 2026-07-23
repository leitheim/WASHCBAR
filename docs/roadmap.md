# Roadmap

The first functional desktop phase now includes:

1. Prerequisite detection using read-only, cross-platform probes.
2. Package-manager adapters with explicit plans and confirmation before changes.
3. AWS profile and SSO validation without exposing credentials or tokens.
4. CodeCommit Git configuration detection and carefully confirmed repair.
5. Read-only repository access testing with sanitized results.
6. Sanitized diagnostics export with conservative redaction.
7. Windows, macOS, and Linux packaging plus manual platform testing (remaining).

Remaining work includes platform packaging, manual testing on each operating system, richer error classification, cancellation controls in the UI, and integration/UI automation. Each further phase requires a separate design and security review before implementation.
