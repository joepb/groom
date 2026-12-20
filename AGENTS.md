# AGENTS.md

Instructions for coding agents (and humans) working in this repository.

## Read first

Read `docs/design.md` before making any change. It records the decisions behind this project, the hard constraints and the open questions. If this file or any other file disagrees with it, `docs/design.md` wins until changed on purpose.

## What this project is

Groom is an opinionated, authoritative source formatter. Output depends only on the syntax tree plus a short list of allowed input facts, never on how the input happened to be laid out. First target is C#; JSON is the first vertical slice, XML the second.

## Do not invent

- Do not make up project facts, features, install commands, badges, roadmaps or claims in any document. If it is not in `docs/design.md` or confirmed by the maintainer, do not write it down as true.
- The project is in early development and nothing is usable yet. Documents must say that plainly. Do not write a README, CONTRIBUTING or other public-facing text beyond what already exists without asking.
- If something is marked **Open** in `docs/design.md`, or a decision is missing, stop and ask the maintainer instead of choosing.

## Hard rules

1. **Printing code must never read source line breaks or whitespace layout.** Layout comes from the syntax tree, the allowed input facts and the width. Do not add any path that lets the printer see source whitespace.
2. **Core libraries target `netstandard2.0` and have no package dependencies.** Polyfill types are internal files. Do not add a package reference to a core library without asking.
3. **One public entry point:** `Formatter.Format`, on the formatters listed in `Formats`. Do not add parallel entry points that bypass the pipeline.
4. **Do not add options or rule toggles.** The only options are line width, indent size, tabs vs spaces, line endings, final newline and trim trailing whitespace, plus the style edition.
5. **Every style rule has an ID, a one-line description and input to expected-output examples,** and ships with tests. Examples must pass the idempotence and perturbation checks.
6. **Language-agnostic code goes in `Groom.Core`.** Each language gets its own assembly. Do not build a plugin framework or abstraction layer for hypothetical languages.
7. **Do not publish anything.** No NuGet pushes, no release workflows that publish, until the maintainer asks.
8. **Keep files byte-exact.** Test fixtures must not be touched by line-ending conversion. Respect `.gitattributes`.

## Working style

- Make small, reviewable changes. One topic per pull request.
- Work on a branch and open a pull request. `main` is protected; do not push to it directly or try to bypass the rules.
- Squash merge is the only merge method. Write the PR title as the final commit message.
- All commits and PR titles use Conventional Commits (`type(scope)!: description`); see `CONTRIBUTING.md`. Never write a commit message that doesn't.
- Add or update tests with every behavior change. Run the full test suite before opening a PR.
- Pin third-party GitHub Actions to full commit SHAs. Workflows declare `permissions: contents: read` and widen per job only when needed. Never use `pull_request_target`.
- When a decision is a style question (how should this construct be formatted), do not decide silently. Propose the rule with examples and ask.
- Keep comments in code short and about why, not what.

## Layout of the repository

Described in `docs/design.md` sections 3 to 5 and 12. If a project or folder mentioned there does not exist yet, it is planned, not forgotten.

## Commands

Requires the .NET 11 SDK (pinned in `global.json`).

Run from the `src/` folder, where the solution (`Groom.slnx`) and all projects live:

```sh
cd src
dotnet build
dotnet test
```

Warnings fail the build only when `CI=true` (set by GitHub Actions); locally they do not. Run `CI=true dotnet build` to see what CI will see.
