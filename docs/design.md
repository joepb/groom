# Groom: design and handover

This is the source of truth for the decisions made so far. If code, README or any other file disagrees with this document, this document wins until it is changed on purpose. Where something is marked **Open**, it has not been decided: ask the maintainer instead of choosing.

## 1. What Groom is

An opinionated, authoritative source formatter, in the spirit of `gofmt`, `rustfmt` (`cargo fmt`) and Prettier. The first real target is C#. JSON comes first as a small vertical slice, XML second. Other languages may follow later, but the project is not committed to becoming a general Prettier replacement.

The defining rule: **the output is a pure function of the syntax tree plus a short, explicit list of input facts.** Adding or removing whitespace in the input must not change the output, except through those allowed facts.

Allowed input facts (C#):
- Comments, and their position relative to tokens.
- Preprocessor directives.
- The contents of string, character and raw-string literals.
- Whether there is a blank line between two statements inside a method body (at most one is kept; more collapse to one; leading and trailing blank lines in a block are removed).

In every language, one more fact is read when the line ending option is `auto`, its default: which line ending comes first in the input. It decides only which characters end the output's lines, not where lines break, and printers never see it.

Everything else, including where the author put line breaks, is ignored. For example `[a,b,\nc,d]`, `[a,b,c,d]` and `[a,b,c,d\n]` all format identically.

(Allowed facts for JSON and XML are **Open**; see section 8.)

## 2. Why this exists

- CSharpier is close to what we want, and the maintainer agrees with most of its choices, but it lets some input line breaks decide layout (for example a collection breaks or collapses depending on where the closing bracket was). Groom removes that.
- Source generators usually build code by string concatenation. A formatter that can be called from inside a generator, on fragments, with no dependencies, lets generator authors "write it any ugly way" and get readable output. We found no formatter that works as a drop-in inside generators. Existing helper libraries only handle indentation.
- Goal for workflows: one command fixes a whole repo, usable as a pre-commit hook and a CI check, so reviews are about semantics only.

Groom is **not** an orchestrator. Tools such as dprint, treefmt and pre-commit already run many formatters. Groom should be easy to run under them (stdin to stdout, `--check`, stable exit codes) and should not compete with them.

## 3. Hard constraints

1. **Layout never reads source line breaks.** The printer receives a layout-free document built from the syntax tree and the allowed facts. This is enforced by structure, not discipline: nothing in the printing code can see source positions of whitespace.
2. **Width decides.** A group prints flat if it fits in the remaining width (counting the starting indentation); otherwise it breaks, and when a list breaks every element goes on its own line. A language rule may also force a break based on the syntax tree, such as a maximum number of items on one line.
3. **Core libraries target `netstandard2.0` and have no package dependencies.** This is so they can run inside Roslyn source generators. Needed polyfill types (for example `IsExternalInit`) are internal files in the library, not a package. Do not add `System.Memory`, `System.Text.Json` or similar to the core without asking. If spans are wanted for speed, benchmark first and ask.
4. **The CLI targets `net11.0`.** Libraries stay `netstandard2.0`.
5. **One public entry point.** `Formatter.Format(source, options)` is the single way in, one formatter per language, all listed in `Formats`. The caller picks the language: `Formats.FromFilename` chooses it from a file name, and for a string or fragment it is named explicitly (for example `Formats.Json`). The language is never guessed from the text. The CLI, any daemon and the tests all call it. A reader must be able to find the entry point within a minute and follow one file through the pipeline in a straight line.
6. **Language-agnostic parts are separate from language parts.** Document model, renderer, verification and options live in `Groom.Core`. Each language lives in its own assembly that depends on `Groom.Core`. Do not build a plugin framework or language abstraction layer until a second language needs one.
7. **Very few options.** Offered, named after their `.editorconfig` keys: maximum line length, indent size, indent style (spaces or tabs), end of line (`auto`, the default, or `lf`, `crlf`, `cr`; `auto` takes the first line ending of the input, or LF when there is none), insert final newline, trim trailing whitespace. Rules are not individually toggleable. Contested style questions are decided in the spec. A `style` edition setting (for example `style = 1`) exists from the start so defaults can improve later without reformatting everyone overnight. Each language has its own defaults, which library callers can read from `Formatter.DefaultOptions`: a maximum line length of 120, spaces, and an indent size of 2 for JSON (4 for C#), with `auto` line endings, a final newline and trimmed trailing whitespace.
8. **The spec lives in the code.** Each style rule is a named unit with an ID, a one-line description and input to expected-output examples. Tests run every example, and also run it through the idempotence and perturbation checks. A readable style guide is generated from the same rules (`groom spec`, later). The exact way to attach examples (attributes next to the rule, or example files linked by rule ID) is **Open**; try attributes first on the first few rules and see how it reads.

## 4. Pipeline

```
source text
  -> Parse          (language parser -> syntax tree)
  -> Extract facts  (comments, directives, allowed blank lines; discard all other layout)
  -> Build document (one printer per node kind -> layout-free Doc tree)
  -> Order members  (C# only: usings, type members; works on the tree before printing)
  -> Render         (Doc -> text at the configured width)
```

Code layout: one file per stage, named for what it does, in this order. One printer file per construct family. The Doc type is small and closed (text, line, group, indent and a few more). The renderer is one self-contained file.

## 5. Verification (built before the printers)

These checks run in the test suite, not as a step of formatting. The tests must therefore cover each language broadly, with generated input as well as written examples.

- **Token-stream check:** after formatting, the sequence of non-trivia tokens must equal the input's. Formatting may only change whitespace, comment placement and explicitly allowed ordering. This works without a second parser and is the safety net against a misparse.
- **Idempotence:** formatting the output again changes nothing.
- **Perturbation test:** take a corpus, randomly insert and remove line breaks and spaces at token boundaries outside comments, strings, directives and the allowed blank lines, format both versions, and require identical output. This is the permanent test for "add or remove any whitespace and the output is identical". Every rule must pass it.
- **Benchmarks:** a benchmark suite exists from the start. Formatting cost matters inside the compiler (one source generator author reported most of its time going to Roslyn's `NormalizeWhitespace`).

## 6. Fragments (for generators)

`Formatter.FormatFragment(code, kind, baseIndent, options)`:
- `kind` is required (members, statements, expression, type body). Do not guess from the text; parsing depends on context.
- A fragment must have balanced brackets: it never contains more closing than opening brackets, so indentation never goes below the base. The lexer checks this first (ignoring strings, characters, comments and inactive `#if` branches) and returns a clear error otherwise.
- Every output line is indented at least `baseIndent`; the starting indentation counts toward the line width.
- A generator that emits `namespace X {` and `}` in separate pieces should format the assembled file, not the pieces.
- Invalid code throws a `FormattingException` carrying the offset, line and column of the problem (line and column are zero-based). The first error stops the run and no partial output is returned. This holds for whole files as well as fragments.
- **Open:** whether the outermost container of a fragment is forced to expand, as a document root is (`JSON-003`). A fragment may be inserted into a larger file. The caller has to say; the printer cannot tell from the tree. What a JSON fragment is has not been decided either.

## 7. Parser decision for C#

**Open, leaning towards our own hand-written recursive-descent parser** (no Roslyn dependency), because:
- Roslyn as a dependency inside a source generator is awkward: the host's Roslyn version is what actually runs, and the core cannot reference one that is both old enough to load everywhere and new enough to know the latest syntax.
- A tree designed for formatting attaches comments and trivia the way the printer wants, and fragments are natural.
- Third-party C# grammars for other formatters have historically stalled behind the language.

Risks: C# is hard to parse (generics vs comparison, casts vs parentheses, lambdas, contextual keywords, interpolated and raw strings, query expressions, preprocessor branches), and it gains syntax every year.

Mitigation: a **time-boxed spike** before committing. Build the lexer and a parser for a subset, run it against a large corpus with a differential test against Roslyn (Roslyn is a test-only oracle, not a product dependency), and measure how many files parse identically. Decide from the data.

Unknown node kinds (if Roslyn were ever used in a generator host) would be printed verbatim with indentation adjusted, with a strict mode that fails instead.

The parser is hand-written. Generating the AST node types and visitors from a compact description is a reasonable later dogfooding project, using Groom's fragment API on the output.

## 8. JSON and XML (vertical slices)

### JSON (first)

Purpose: exercise the whole pipeline (lex, parse, document, render, verify, CLI, perturbation test) on the smallest useful language. Its spec is tiny, and .NET projects carry `appsettings.json` and similar files.

Scope: JSON as in RFC 8259, checked for structure and not for content. Anything that is not punctuation or a string (numbers, `true`, `NaN`, a misspelled word) is kept as written, and so are bad escapes or control characters inside a string; checking those is the job of an editor or language server. An unterminated string is an error. Comments and trailing commas (which .NET configuration files allow) are rejected; they belong to JSONC, a separate language with its own lexer, to follow. Apart from the line ending (section 1), there are no allowed input facts.

Layout rules. These are provisional: they are to be reviewed against real output. Numeric limits are constants in the code, not options. Examples use JSON's default indent of 2.

- `JSON-001` An object or array below the root stays on one line if it has at most 4 direct items and fits the width.

  ```json
  [
    { "a": 1 },
    { "b": [1, 2, 3, 4] }
  ]
  ```

- `JSON-002` With 5 or more items, every item goes on its own line, and so every enclosing object or array breaks too.

  ```json
  [
    [
      1,
      2,
      3,
      4,
      5
    ]
  ]
  ```

- `JSON-003` A non-empty root object or array is always expanded.

  ```json
  {
    "Logging": { "Level": "Debug" }
  }
  ```

- `JSON-004` Objects have spaces inside their braces, arrays have none inside their brackets, and empty ones are `{}` and `[]`.

  ```json
  {
    "a": [1, { "b": 2 }],
    "c": {},
    "d": []
  }
  ```

- `JSON-005` Blank lines are removed.
- `JSON-006` Strings, numbers and literals are printed exactly as written. Number cleanup may be considered later.

### XML (second)

Purpose: exercise the whole pipeline (parse, document, render, verify, CLI, perturbation test) on a small language, and format `.csproj`, `.props` and `.DotSettings` files, which live in the same repos.

Starting scope: strictly well-formed XML. Elements with only element children (and whitespace) are whitespace-insensitive and fully re-laid-out. Text nodes and CDATA are preserved. `xml:space` is respected. Comments, processing instructions and DOCTYPE are preserved. Exact rules (attribute wrapping, empty-element form, blank lines between elements) are **Open** and must be written as rules with examples before the printer is implemented. Ask the maintainer.

Mixed content (text between elements) is where whitespace can be significant; the first version should leave such content untouched rather than guess.

## 9. C# style baseline

Baseline: Allman braces, 4-space indent, about 120 columns. Starting point is CSharpier's choices, which the maintainer mostly agrees with; Groom differs where CSharpier lets the input decide.

Rules agreed so far:
- `LAYOUT-001` Width decides everything (see section 3.2).
- `LAYOUT-002` When a collection or initializer breaks, each element ends with a comma, including the last. Argument and parameter lists never do.
- `BLANK-001` Inside bodies, zero or one blank line between statements is preserved; more collapse to one; leading and trailing blank lines in a block are removed. This is the only input-dependent rule.
- `BLANK-002` Between members: exactly one blank line, except consecutive single-line fields or auto-properties without attributes or doc comments, which stay together with none.
- Object initializers: width only, like collections. (Assumption made by the assistant on behalf of the maintainer, not confirmed. Raise it again if it looks wrong in practice.)

Not yet decided (next batches): braces, member chains, lambdas, arguments and parameters, attributes, expression-bodied members, comments, preprocessor directives, using and member ordering.

Member and `using` ordering is a separate pass that works on the tree before printing and will read rules related to the maintainer's Type Members Layout preferences. Details are **Open**.

## 10. CLI contract

| Command | Behavior |
|---|---|
| `groom <file>` | Prints the formatted file to stdout and leaves the file alone. |
| `groom --check <paths>` | Lists the files that would change and writes nothing. |
| `groom --fix <paths>` | Rewrites those files in place and lists them. |
| `groom --format json` | Reads stdin and writes stdout. Also works with `--check`. |

- Paths are files, directories or globs (`*` and `**`). Without `--check` or `--fix`, only a single file is accepted.
- `groom` without arguments prints the help and exits with 2.
- `groom init` writes an `.editorconfig` in the current directory with one section per format, holding its default options. It never overwrites: if the file exists, nothing changes and the exit code is 2. It adds `root = true` only when no parent directory has an `.editorconfig`. `end_of_line` is left out, which keeps `auto`. A file or directory named `init` is given as `./init`.
- Anything starting with `-` is an option, and an unknown one is an error. After `--`, everything is a path.
- The language comes from the file name, or from `--format`. `--format` also applies to named files, but not to directories or globs. Stdin requires `--format`.
- Directories and globs pick up supported files only, and skip symbolic links and `.git`.
- Directories and globs leave out what `.gitignore` and `.groomignore` exclude, also when the directory itself is named. There is no built-in list of skipped folders.
- `.groomignore` also applies to a file named explicitly, `.gitignore` does not. A skipped file is not an error; without `--verbose` a note on stderr says so. `--force` processes named files anyway, and is an error with a directory, a glob or stdin. A wildcard the shell has already expanded counts as named files. There is no option that turns `.groomignore` off as a whole.
- Both files use `.gitignore` syntax and are read from the file's folder and its parents, up to the repository root. Outside a repository the search stops at the current directory. Closer files win, and any `.groomignore` outranks every `.gitignore`, so a `!` line there brings files back. As in Git, a file cannot be brought back while its folder is excluded.
- `--verbose`, with `--check` or `--fix`, prints `path [STATUS]` for each file instead of the list of changes: `OK`, `CHANGE`, `FIXED`, `INVALID`, `UNKNOWN` (unsupported type) or `EXCLUDED`, the last with the ignore file and line. An excluded folder is listed once. A glob reports the files it matches and the folders it could not search. Unsupported files found by a directory or glob, excluded or not, are reported only with `--show-unknown`; a named one always is. `UNKNOWN` files found by a directory or glob do not change the exit code.
- Exit codes: 0 success, 1 `--check` found changes, 2 error. A file that fails is reported, the others are still processed.
- Files are read as UTF-8. A byte order mark is kept.
- No color for now.
- Libraries: `System.CommandLine` and `Microsoft.Extensions.FileSystemGlobbing`.
- Must work as a formatter under dprint (process plugin), treefmt and pre-commit. `--stdin-filepath` may be added if an integration needs a file name for stdin.
- Configuration comes from `.editorconfig`, searched in the file's folder and its parents until `root = true`, closer files and later sections winning per key. The keys read are `indent_style`, `indent_size`, `tab_width`, `max_line_length` (`off` for no limit), `end_of_line`, `insert_final_newline` and `trim_trailing_whitespace`. A key that is not set keeps the language's default. A value Groom cannot use is warned about and the default used; the warning goes to stderr and does not change the exit code. Stdin gets the settings of a file of its language in the current directory. Custom keys will cover what `.editorconfig` lacks, such as the style edition. Library calls do not read it.
- `--no-editorconfig` reads no `.editorconfig` and formats with Groom's defaults. Ignore files still apply.
- `--no-gitignore` reads no `.gitignore`. `.groomignore` still applies.
- Later: a daemon or language-server mode for edit-time formatting. A Roslyn analyzer or code fix is the wrong tool for a whole-file formatter.
- Distribution (later): a `dotnet tool` (`Groom.Cli`) for current SDKs, plus self-contained single-file binaries for older projects and machines without the runtime.

## 11. Repository and process

- Public GitHub repository, MIT license, solo maintainer for now.
- `main` is protected by a ruleset: pull requests required (0 approvals), no force pushes, no deletions, linear history. Required status checks are added after the first CI run.
- Squash merge only. Head branches are deleted after merge.
- Actions: read-only default token, workflows declare `permissions: contents: read` and widen per job only when needed, third-party actions pinned to full commit SHAs, never use `pull_request_target`, no self-hosted runners.
- Dependabot is configured for `nuget` and `github-actions`.
- CI must not publish anything yet. NuGet publishing will use Trusted Publishing (OIDC) from a release workflow gated by a `release` environment. This is set up later, when there is something to publish.
- Release tags are `vX.Y.Z`. Versions will come from tags (MinVer or similar).
- Layout: the solution and all projects, tests included, live under `src/`. Folders and project files have no prefix (`src/Core/Core.csproj`); `src/Directory.Build.props` prefixes the assembly name and root namespace with `Groom.`, including the CLI (`Groom.Cli`), whose command is `groom`. An assembly named `groom` would clash with `Groom.dll`, because assembly names are case-insensitive. Docs and repository files stay in the root.
- Build: SDK .NET 11, pinned in `global.json`. Libraries target `netstandard2.0`; the CLI and tests target `net11.0`. Nullable reference types are on everywhere. Packages use central package management (`src/Directory.Packages.props`). Tests use xUnit v3 on Microsoft.Testing.Platform.
- Warnings never fail local builds. They fail CI: `Directory.Build.props` sets `TreatWarningsAsErrors`, `ContinuousIntegrationBuild` and `Deterministic` only when `CI` is `true`.
- CI runs on Ubuntu only for now. Windows is added when fixtures exist.
- `.gitattributes` must keep fixtures byte-exact: `* text=auto eol=lf`, and test fixture directories marked so Git never rewrites their line endings. Tests covering CRLF carry their CRLF explicitly.
- `.git-blame-ignore-revs` exists (empty for now) for later bulk reformat commits.
- When Groom can format files, CI runs it in check mode on its own repository.

## 12. Milestones

- **M0 Scaffold:** solution and projects (`Groom.Core`, `Groom.Xml`, `Groom.Cli`, `Groom.Tests`), build and test CI, `.gitattributes`, `.editorconfig`, empty `.git-blame-ignore-revs`. Nothing is published.
- **M1 Verification harness:** idempotence test, token-stream check, perturbation test, snapshot tests, benchmark project skeleton.
- **M2 JSON vertical slice:** lexer, parser, printer, CLI with `--check` and stdin, on the harness. JSON rules written with examples first.
- **M3 XML vertical slice:** the same for XML. XML rules written with examples first.
- **M4 C# parser spike:** lexer and subset parser, differential test against Roslyn on a corpus, report the numbers, decide.
- **M5 C# printing:** constructs in batches, each batch starting with rules and examples; fragment API.
- **M6 Ordering:** `using` and member ordering pass.
- **M7 Packaging:** `dotnet tool`, self-contained binaries, NuGet Trusted Publishing, orchestrator integration docs.
- **Later:** editor daemon, `groom spec`, other languages, source-generator dogfooding.

## 13. Reference points

- CSharpier (MIT) is a useful reference for layout choices and a source of test inputs; keep its copyright notice with anything copied.
- Prettier's Doc model is the design reference for the document IR and printer.
- rustfmt is the reference for the user experience: one command, `--check` for CI, minimal configuration, a pinned style edition.
