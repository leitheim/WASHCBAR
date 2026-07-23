Read `AGENTS.md` and all relevant documents under `docs/` before making changes.

The project foundation is now complete. Implement the first functional version of `DevEnvironmentHelper`: a secure .NET 10 Avalonia desktop application that detects prerequisites, validates AWS SSO, and configures the AWS CodeCommit Git credential helper on Windows, macOS, and Linux.

First inspect the current solution, summarize your implementation plan, then implement it. Preserve the existing architecture and project boundaries.

## Scope

Implement these user-facing capabilities:

1. Cross-platform pre-flight checks.
2. Detection of supported package managers.
3. Optional, explicitly approved installation of missing prerequisites.
4. AWS CLI profile discovery and selection.
5. AWS identity validation.
6. AWS SSO re-login.
7. CodeCommit Git credential-helper inspection and repair.
8. Optional read-only CodeCommit repository access test.
9. Sanitized diagnostics export.
10. Dry-run mode and visible command output.

## User interface

Replace the placeholder window with an Avalonia MVVM interface containing:

* Overall status: Ready, Attention Required, Error, or Setup In Progress.
* Current operating system and CPU architecture.
* AWS region selector, defaulting to `us-east-1`.
* AWS profile dropdown.
* A pre-flight status list showing:

  * Package manager
  * PowerShell 7
  * Git
  * AWS CLI
  * AWS profile
  * AWS identity
  * AWS SSO session
  * CodeCommit Git helper
  * Optional repository access
* Buttons:

  * Run Pre-flight Check
  * Install Missing Prerequisites
  * Re-login to AWS SSO
  * Configure / Repair CodeCommit Helper
  * Test Repository Access
  * Verify Setup
  * Export Diagnostics
  * Copy Commands
* A dry-run toggle.
* A read-only output/log panel that shows sanitized commands and command results.
* Confirmation dialogs before installation, Git configuration changes, and repository tests.

Keep the UI simple and functional. Do not add unnecessary visual complexity.

## Safe process execution

Implement a reusable process runner in Infrastructure.

Requirements:

* Use `ProcessStartInfo.ArgumentList`, not shell command strings.
* Allow only approved executables:

  * `git`
  * `aws`
  * `pwsh`
  * Windows PowerShell
  * `winget`
  * `brew`
  * `apt-get`
  * `dnf`
  * `pacman`
  * `zypper`
* Never allow arbitrary commands from UI fields.
* Capture exit code, standard output, standard error, duration, and sanitized error details.
* Support cancellation where practical.
* Support dry-run mode without running the command.
* Do not log secrets, tokens, passwords, credentials, raw configuration files, or full environment variables.

## Prerequisite detection and installation

Detect tool availability and versions.

### Windows

Detect:

```text
winget
pwsh
git
aws
```

When `winget` is available, provide approved commands:

```text
winget install --id Microsoft.PowerShell --exact --source winget
winget install --id Git.Git --exact --source winget
winget install --id Amazon.AWSCLI --exact --source winget
```

If `winget` is missing, provide manual-installation guidance for Microsoft App Installer. Do not download or install it automatically from an unverified source.

### macOS

Detect:

```text
brew
pwsh
git
aws
```

When Homebrew is available, provide approved commands:

```text
brew install --cask powershell
brew install git
brew install awscli
```

If Homebrew is missing, provide manual-installation guidance. Do not install Homebrew automatically.

### Linux

Detect one supported package manager:

```text
apt-get
dnf
pacman
zypper
```

Offer approved installation commands only for the detected package manager. Do not assume `sudo` works non-interactively; show a visible terminal or let the user copy the command when elevation is required.

All installations must require explicit confirmation. Refresh prerequisite status after completion.

## AWS profile and SSO support

Safely discover AWS CLI profile names from local AWS configuration.

* Do not read or display access keys, secret keys, session tokens, or cached SSO tokens.
* Let the user select an AWS profile and region.
* Validate login using:

```text
aws sts get-caller-identity --profile <SelectedProfile>
```

Display only account ID, ARN/role, profile, region, and status.

When login is missing or expired, enable Re-login and execute:

```text
aws sso login --profile <SelectedProfile>
```

Use a visible terminal if browser interaction is needed. After completion, run `aws sts get-caller-identity` again and update the UI.

Do not implement AWS authentication or token management yourself; AWS CLI owns that.

## CodeCommit Git credential helper

Use host-specific Git configuration:

```text
https://git-codecommit.<region>.amazonaws.com
```

Inspect existing values before making changes:

```text
git config --global --show-origin --get-all credential."https://git-codecommit.<region>.amazonaws.com".helper

git config --global --show-origin --get-all credential."https://git-codecommit.<region>.amazonaws.com".UseHttpPath
```

Detect duplicate values and explain the problem clearly.

After confirmation, repair the configuration with:

```text
git config --global --replace-all credential."https://git-codecommit.<region>.amazonaws.com".helper !aws codecommit credential-helper --profile <SelectedProfile> $@

git config --global --replace-all credential."https://git-codecommit.<region>.amazonaws.com".UseHttpPath true
```

Implementation rules:

* Pass `$@` literally; never allow shell expansion.
* Do not remove unrelated Git credential helpers.
* Do not configure an empty helper value.
* Show sanitized before-and-after values.
* Verify configuration after repair.
* Warn Windows users that Git Credential Manager can conflict with the AWS CodeCommit credential helper.

## Repository access test

Add an optional input for a CodeCommit HTTPS repository URL.

* Validate that the URL is a CodeCommit HTTPS endpoint matching the selected region.
* Do not persist the URL by default.
* Do not clone, modify, or push to repositories.
* Test access only with:

```text
git ls-remote <RepositoryUrl>
```

Provide useful error explanations for expired SSO, invalid profile, wrong region, missing permission, unavailable repository, or Git helper conflicts.

## Diagnostics and scripts

Implement sanitized diagnostics export in text or JSON format.

Include:

* Application version
* Operating system and architecture
* Package manager status
* Git, AWS CLI, and PowerShell versions
* Selected AWS profile and region
* AWS account ID and role/ARN only after successful identity validation
* CodeCommit helper status
* Sanitized exit codes and remediation guidance

Add parameterized, safe helper scripts under `scripts/` where they add value. Scripts must be idempotent and must never log secrets.

## Tests and documentation

Add or update unit tests for:

* Platform detection
* Package manager selection
* Approved command construction
* Output sanitization
* AWS profile parsing
* Duplicate-helper detection and repair decisions
* CodeCommit URL validation
* Dry-run behaviour

Update `README.md`, `docs/architecture.md`, `docs/testing.md`, `docs/security.md`, and `docs/roadmap.md` to reflect the implemented functionality and limitations.

Run restore, build, and tests before completing. Report:

* Files changed
* Commands used for verification
* Test results
* Any platform-specific limitations
* Anything intentionally deferred to a later phase
