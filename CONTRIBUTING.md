# Contributing

Groom is in early development and currently has a single maintainer. Contributions are welcome in principle, but please open an issue and discuss before starting anything larger than a small fix, because the design is still taking shape.

Read [`docs/design.md`](docs/design.md) first. It explains the decisions and the constraints that every change has to respect.

## Principles that shape contributions

- **Output depends on the syntax tree, not on source layout.** Changes must not let the printer see source whitespace.
- **Opinionated by design.** Requests for new options or per-rule toggles will not be accepted. Style questions are decided in the spec.
- **No dependencies in the core libraries.** They run inside source generators.
- **Every style rule has examples** (input and expected output) and tests, including the idempotence and perturbation checks.

## Reporting a bug

A useful formatter bug report contains the input, the actual output and the output you expected. Please include all three.

## Pull requests

- Work on a branch and open a pull request against `main`. Direct pushes to `main` are not possible.
- One topic per pull request. Squash merge is the only merge method.
- Add or update tests. All checks must pass.

## Commit messages

All commits follow [Conventional Commits](https://www.conventionalcommits.org/). Commits that do not will not be accepted.

```
<type>[optional scope][!]: <description>
```

- Types: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`, `revert`.
- Use the imperative mood and a lowercase description without a trailing period, for example `fix(printer): keep comments attached to the next member`.
- Mark breaking changes with `!` after the type or scope, or with a `BREAKING CHANGE:` footer.
- Because squash merge is the only merge method, the pull request title becomes the commit message on `main`. The title must follow this convention.

## Building and testing

You need the .NET 11 SDK (see `global.json`).

Run from the `src/` folder, where the solution (`Groom.slnx`) and all projects live:

```sh
cd src
dotnet build
dotnet test
```

Warnings do not fail local builds but do fail CI. Run `CI=true dotnet build` to reproduce CI.

## Security

Please report vulnerabilities privately; see `SECURITY.md`.
