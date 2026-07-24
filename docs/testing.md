# Testing

Unit tests use xUnit. Application tests cover validation, orchestration, and result mapping without real processes or files. Infrastructure tests will use controlled fakes or temporary resources and must never depend on installed Git/AWS tools, cloud accounts, or user configuration.
Focused tests cover output redaction, AWS profile parsing, profile and CodeCommit URL validation, package-manager preference, structured approved commands, duplicate Git helper detection, literal `$@` preservation, executable allowlisting, and dry-run behavior. Infrastructure dry-run tests never start a process.

Prerequisite-installation tests verify that Windows 11 App Installer uses the official Microsoft `aka.ms/getwinget` source and that supported x64 PowerShell, Git, and AWS CLI fallbacks can be constructed without App Installer.

Repository-clone tests verify structured `git clone` construction and reject unreplaced `<YourValue>` templates and filesystem-root destinations.
Configuration tests verify that an optional default IAM Identity Center Start URL is loaded from JSON and restricted to HTTPS, and that a missing runtime configuration uses safe defaults. User-settings tests cover persistence of the explicitly saved repository and IAM Identity Center URLs without using a real user profile directory.
Focused reset tests verify that clearing local WASHCBAR settings leaves no saved values and that Git reset commands are constrained to the selected CodeCommit host.

Run all tests:

```sh
dotnet test
```

For the CI-equivalent sequence, restore once, build with `--no-restore`, then test with `--no-build --no-restore`. Add focused tests with every behavior change; reserve integration and UI tests for later phases where they provide clear value.
