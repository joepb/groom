# Groom

An opinionated, authoritative source formatter.

> **Status: early development. Nothing is usable yet.**

Groom is built around one rule: the output depends on the structure of your code, not on how you happened to lay it out. Add or remove whitespace in the input and the output stays the same. The only layout choice left to you is blank lines between statements inside method bodies (at most one is kept).

The first target is C#. JSON and XML are the first small languages used to build and test the pipeline. XML is also useful for project files such as `.csproj`.

## Goals

- One command that fixes a whole source tree, suitable for a pre-commit hook and a CI check.
- Very few options. A single, consistent style.
- A library that can be called from inside C# source generators, so generated code can be formatted without hand-tuning whitespace.
- Fast, with no dependencies in the core library.

## Not a goal

Groom is not a formatter orchestrator. Tools like dprint, treefmt and pre-commit already run many formatters; Groom is meant to work well under them.

## Design

See [`docs/design.md`](docs/design.md) for the decisions, constraints and plan.

## License

[MIT](LICENSE)
