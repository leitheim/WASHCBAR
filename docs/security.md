# Security

- Apply least privilege and default to read-only inspection.
- Require clear, explicit user confirmation immediately before every state-changing operation.
- Invoke trusted executables directly with structured arguments; never interpolate untrusted input into shell command strings.
- Validate executable identity, inputs, paths, and outputs. Use timeouts, cancellation, bounded output capture, and sanitized errors.
- Never log credentials, access keys, secret keys, session tokens, passwords, raw credential files, authorization headers, or complete environment-variable sets.
- Redact sensitive values before diagnostics cross a trust boundary. Treat process output and configuration files as potentially sensitive.
- Avoid persisting secrets. If a future feature must do so, use operating-system credential storage and document its threat model.
- Keep dependencies minimal, pinned centrally, and sourced from trusted official NuGet feeds.

The implemented process boundary accepts only Git, AWS CLI, PowerShell, and the documented package managers. Commands use `ArgumentList`, output is bounded and sanitized, and dry runs stop before process creation. Profile names and regions are validated before command construction. AWS configuration discovery reads only profile section names from `~/.aws/config`; credential and SSO cache files are never read. Host-specific Git repair uses `--replace-all` and does not remove unrelated helpers.

Windows 11 App Installer remediation downloads only from Microsoft's `https://aka.ms/getwinget` endpoint and relies on `Add-AppxPackage` package validation. Direct Windows prerequisite fallbacks use fixed official publisher URLs and require a valid Authenticode signature before installation. The URLs, product names, and installer arguments are fixed in Application; no UI-provided value is included in a PowerShell script.

Repository cloning requires immediate confirmation because it writes to the user-selected local destination. The destination must be a normalized absolute non-root path and is passed as one Git argument, never interpolated into a shell command. WASHCBAR follows a successful clone only with the read-only `git status --short --branch` command.

CodeCommit repair first sets the host-specific helper list to an empty value, which resets inherited Git Credential Manager helpers for that CodeCommit host only, then adds the AWS helper. It also sets host-specific `credential.interactive=false` and removes the host-specific provider override. This prevents a generic username/password dialog without disabling Credential Manager for other Git hosts.

Diagnostics exclude repository URLs, raw command output, credentials, tokens, and environment-variable sets. They include only tool versions, selected profile and region, validated account/ARN, helper status, and remediation guidance.

Company-specific configuration is never committed: `appsettings.example.json` contains only generic placeholders, while the deployer-provided `appsettings.json` is ignored by Git. It may contain a default IAM Identity Center URL and optional organization-specific SSO guidance. Deployment controls must restrict write access to the runtime configuration file.

The IAM Identity Center Start URL and repository URL are persisted only after the user selects **Save Settings** and confirms the local write. The exact entered values, including empty strings, are stored in per-user application data to prefill the fields at the next start. They are excluded from diagnostics.

**Reset View** is an in-memory UI action only. **Reset Managed Settings** requires confirmation and deletes WASHCBAR's per-user settings file and the selected region's host-specific CodeCommit Git helper keys. It does not uninstall tools or remove AWS profiles, SSO sessions, credentials, or unrelated Git configuration, because their origin cannot be safely determined.
