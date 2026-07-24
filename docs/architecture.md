# Architecture

WASHCBAR uses a layered, MVVM-oriented solution:

- `Domain` contains platform-neutral models, value objects, enums, and business rules. It has no project dependencies and must not reference UI, Avalonia, processes, shells, filesystems, or infrastructure.
- `Application` contains use cases, interfaces, validation, workflow orchestration, and result models. It references only `Domain` and does not directly execute processes or access files.
- `Infrastructure` implements Application interfaces for platform detection, allowlisted process execution, AWS configuration-name discovery, and diagnostics persistence. It references `Application` and `Domain`.
- `App` contains Avalonia views, MVVM view models, confirmation/file-picker view services, dependency injection, and the composition root. It references `Application` and wires `Infrastructure` implementations only at the composition root.

Dependency direction is `App -> Application -> Domain` and `Infrastructure -> Application + Domain`. Tests reference only the layer under test and its transitive dependencies.

Application startup configuration is loaded from deployer-provided `appsettings.json` by Infrastructure and injected into the App view model as typed Application options. A missing file uses safe, generic defaults; an invalid configured URL fails startup with a clear error instead of silently using a hard-coded fallback. The source-controlled `appsettings.example.json` contains no company identifiers.

Cross-platform behavior belongs behind Application interfaces. Platform-specific implementations will remain in Infrastructure and be selected at composition time. Shared projects target `net10.0` and must not assume a particular shell, path format, package manager, or operating system.

Commands are immutable executable/argument models constructed and validated in Application. Infrastructure enforces a second executable allowlist and launches processes directly with `ProcessStartInfo.ArgumentList`. AWS CLI remains the authentication owner. Diagnostics deliberately omit repository URLs and raw process output.

On Windows 11, Application constructs a fixed PowerShell command to download Microsoft App Installer only from the official `https://aka.ms/getwinget` source and install it with `Add-AppxPackage`. If `winget` is unavailable, Application can instead construct fixed direct-installer commands for supported x64 PowerShell, Git, and AWS CLI prerequisites. These scripts accept no UI input, validate installer signatures before execution, and remain subject to the App-layer confirmation dialog.

Repository cloning is an Application workflow: it validates and normalizes the CodeCommit URL and an absolute non-root local destination, invokes Git with separate arguments, and runs `git status --short --branch` only after a successful clone. The App owns the confirmation dialog and exposes clone and status results separately.
