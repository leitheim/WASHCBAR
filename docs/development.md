# Development

## Prerequisites

- .NET 10 SDK compatible with `global.json`
- Windows, macOS, or Linux with a graphical desktop for running the app
- Git for source control; Git Bash is not required

`NuGet.config` clears inherited feeds and permits packages only from the official NuGet.org v3 source.

## Commands

```sh
dotnet restore
dotnet build --no-restore
dotnet test --no-build --no-restore
dotnet run --project src/WASHCBAR.App
```

Use nullable annotations, keep warnings at zero, prefer small immutable models, and follow `.editorconfig`. Use async APIs for future I/O, accept cancellation tokens, and keep UI logic in view models or Application services. Do not build shell command strings; future process APIs must pass executable paths and arguments separately.
