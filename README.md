# WASHCBAR

WASHCBAR is a lightweight, secure, cross-platform developer environment helper. The Avalonia desktop application detects prerequisites, discovers AWS CLI profiles, validates AWS SSO identity, inspects or repairs host-specific AWS CodeCommit Git credential-helper settings, performs an optional read-only repository test, and exports sanitized diagnostics.

State-changing operations require confirmation immediately before execution. Dry-run mode displays approved commands without executing them. The application never manages AWS credentials or tokens itself.

For first-time IAM Identity Center setup, enter a new profile name and the organization's HTTPS Start URL, then choose **Create / Configure SSO Profile**. WASHCBAR displays the selected Start URL and region and launches the official interactive `aws configure sso` wizard. AWS CLI owns browser authentication, account/role selection, and configuration persistence.

Copy `src/WASHCBAR.App/appsettings.example.json` to `appsettings.json` beside the executable to configure a default IAM Identity Center Start URL and optional SSO guidance. `appsettings.json` is intentionally ignored by Git. The configured Start URL must be absolute HTTPS when supplied; the app otherwise starts with generic placeholders.

Choose **Save Settings** to explicitly save the current IAM Identity Center Start URL and repository URL to per-user application data. This saves the text exactly as entered, including empty values, and the saved values take precedence on the next start. They are never included in exported diagnostics.

Use **Reset View** to clear the on-screen log and check results without changing the machine. **Reset Managed Settings** requires confirmation and deletes only WASHCBAR's saved local values plus the selected region's host-specific CodeCommit Git helper values; it does not uninstall tools or modify AWS profiles or SSO sessions.

Enter a CodeCommit repository URL and a full local destination path to use **Clone Repository**. The application confirms the write before running `git clone`, then runs `git status --short --branch` in the newly cloned repository. The default text values contain `<YourValue>` and must be replaced before the action can run.

## Quick start

Prerequisites: the .NET 10 SDK and a supported Windows, macOS, or Linux desktop.

```sh
dotnet restore
dotnet build --no-restore
dotnet test --no-build --no-restore
dotnet run --project src/WASHCBAR.App
```

See `docs/` for architecture, development, testing, security, AI workflow, and roadmap guidance.

## Current limitations

- Linux package installation may require elevation; WASHCBAR does not assume `sudo` can run non-interactively.
- On Windows 11, WASHCBAR can install Microsoft App Installer from Microsoft's official `aka.ms/getwinget` source after confirmation. If it remains unavailable, it can still install supported x64 PowerShell, Git, and AWS CLI prerequisites from their official signed installers; the App Installer check remains **Attention Required** or **Error**.
- Homebrew must be installed manually when absent.
- SSO login opens the AWS CLI interactively and depends on its browser flow.
- Repository tests use only `git ls-remote`; no repository is cloned or modified.
