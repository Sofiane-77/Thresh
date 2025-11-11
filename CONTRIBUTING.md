# Contributing to Thresh

Thank you for your interest in contributing to **Thresh**.

## Ways to Contribute

- Report bugs
- Propose improvements
- Improve documentation
- Submit pull requests for fixes or features

## Before You Start

1. Search existing issues and pull requests to avoid duplication.
2. Open an issue first for significant changes.
3. Keep changes focused and minimal.

## Development Setup

Use the SDK version pinned in `global.json` (currently .NET 10 feature band) so `net8.0` and `net10.0` targets restore consistently.

```bash
git clone https://github.com/Sofiane-77/Thresh.git
cd Thresh
dotnet restore Thresh.slnx
dotnet build Thresh.slnx -c Debug
dotnet test Thresh.slnx -c Debug
```

## Coding Guidelines

- Runtime packages target `net8.0` and `net10.0`.
- Follow repository formatting and analyzer settings (`.editorconfig`).
- Keep APIs consistent with existing naming/style.
- Prefer small, testable units and explicit cancellation support.

## Pull Request Checklist

- [ ] Build succeeds locally (`dotnet build`)
- [ ] Tests pass locally (`dotnet test`)
- [ ] Changes keep Windows and macOS support intact (or document any temporary limitation)
- [ ] Tests added or updated for behavior changes
- [ ] Documentation updated when behavior changes
- [ ] User-visible changes are clearly described in the PR
- [ ] Breaking behavior changes include concise migration notes
- [ ] No unrelated refactoring in the same PR
- [ ] Commit messages are clear and scoped

## Commit and PR Quality

- Use descriptive titles and concise commit messages.
- Explain the **what** and **why** in the PR description.
- Keep release-note-ready wording in the PR for user-visible changes.
- Apply release labels where relevant (`feat`, `fix`, `security`, `docs`, `maintenance`, etc.) to improve draft release categorization.
- Add screenshots/logs only when they materially help review.

## Release Guidance

- Draft release notes are generated automatically with Release Drafter (`.github/workflows/release-drafter.yml`).
- NuGet publishing is triggered from a published GitHub Release (`.github/workflows/publish.yml`).
- Keep the process lightweight: no mandatory changelog PR workflow is required.
- For release preparation and setup requirements, follow `docs/articles/release-process.md`.

## Code of Conduct

Be respectful and constructive in all interactions.

## Questions

If you are unsure about an implementation direction, open an issue and discuss first.
