# gbc — graphing bc: development plan

Status: **v1 implemented** (`usr/bin/gbc.exe`, `usr/bin/gbc`,
`src/gbc.cs`). This document is kept as the design record — the
architecture decisions below (bc-as-evaluator, one batch process per
redraw, explicit `y=f(x)` only) are what v1 actually does, not just what
was proposed. See `README.md`'s "gbc" section for user-facing docs,
rebuild instructions, and the regression checklist. Remaining/open items
are called out inline below and in "Possible future work" at the end.

## Goal

Let a user type something like:

```
gbc
> y = sin(x) + log10(x)
> zoom 30
> f[x] = tan(x)
```

and see an ASCII/ANSI plot in the terminal, using the **same math
vocabulary `sbc` already understands** — bc syntax plus everything in
`scilib.bc` (`tan`, `asin`, `log10`, `fact`, `pi`, ...). No new expression
language to learn on top of what `sbc -l` already documents.

## Prior art already sitting in this folder

`LineForge-master/` (a third-party Go project, unrelated to this package,
that happened to already be in `the original bc package folder`) is
a complete terminal graphing calculator:

- `mathstring/funcs.go` — its own hand-rolled PEMDAS expression evaluator
  (float64, string-based, supports `+ - * / ^`, `abs/sin/cos/tan`, stored
  single-letter functions like `f[x] = ...`)
- `graph/point.go` + `graph/axisgraph.go` — a 41x41 `Point` grid; each
  point substitutes its own (x,y) into the equation string and checks
  "close enough" to decide whether to plot `*`, including a recursive
  asymptote-refinement step for division-by-zero regions
- `ansi/ansi.go` — 7 hardcoded ANSI color codes, cycled per curve so
  multiple graphs are visually distinguishable
- `main.go` — the REPL: `zoom [n]`, `translate [x] [y]`, `reset`, `status`,
  `clear`, storing functions as `f[x] = ...`, implicit-equation graphing
  (`y = x^2`, not just explicit `y = f(x)`)

**Worth stealing:** the grid/zoom/translate/color model in
`axisgraph.go`/`point.go`, and the REPL command set in `main.go` — these
are UI/rendering concerns, well-scoped and already working.

**Not worth reusing as-is:** `mathstring/funcs.go`. It's a second,
independent expression evaluator (float64, hand-rolled PEMDAS, ~10
functions) that would compete with bc/`scilib.bc` instead of building on
it. Using it would mean `gbc` understands a different, smaller math
vocabulary than `sbc` does (no `asin`, no `fact`, no `pi` shortcut, no
arbitrary precision), which defeats the point of this being a companion to
`sbc`. Also note it's Go, and nothing else in this package touches Go —
adding it means either shelling out to a `go build` step or vendoring a
compiled binary, versus `sbc.exe`'s existing zero-extra-toolchain approach
(`csc.exe`, bundled with Windows).

## Architecture decision: bc is the evaluator, not a new parser

`gbc` samples `y = f(x)` by piping a generated bc script into **`sbc.exe`
itself** (not `bc.exe` directly) — `sbc.exe` already owns loading
`-l scilib.bc` and the `1e9` scientific-notation filter, so `gbc` reuses
that instead of re-deriving bc's install layout a second time. Concretely:
`gbc.exe` spawns `sbc.exe -q` with stdin/stdout redirected, writes a batch
script, closes stdin, and reads back the results. Then it hands the
sampled points to a renderer modeled on `axisgraph.go`/`point.go`.

**One `sbc.exe`/`bc.exe` process per redraw, not one call per point** —
`LineForge`'s point-by-point model (spinning up one evaluation per grid
cell, 41×41 = 1681 cells, with recursive asymptote refinement calling
itself up to 4x per cell) is fine when the evaluator is an in-process Go
function, but process-spawn overhead makes that model wrong for a
subprocess evaluator. v1's grid is 1-D sampling (one evaluation per
column, ~61 by default) rather than LineForge's full 2-D membership test,
so the point count is already an order of magnitude smaller — and all of
those points are still batched into one process per redraw.

**Not a bc `for` loop, though — per-point statements instead.** The
naive design (one `for` loop over all x, printed inside the loop) has a
correctness bug: a runtime error partway through a bc statement (e.g.
`1/0` at one sample) unwinds bc's *entire current statement*, which
includes the whole enclosing loop — so one bad sample would silently
truncate every point after it. Confirmed empirically (`README.md`'s
"Modifying scilib.bc" section documents bc's per-statement error recovery
in general). The actual scheme instead emits each point as its own
independent top-level statement group, so a domain error at one point
can't take out any others:

```
scale=10
x=-10.0000000000
sin(x)
print "|\n"
x=-9.6721311475
sin(x)
print "|\n"
...
```

- `x=<literal>` — a plain assignment, can never error.
- the bare expression (e.g. `sin(x)`) — bc auto-prints its value with a
  trailing newline on success; on a runtime error it prints **nothing**
  and execution resumes at the next top-level line (verified: bc's error
  recovery is per top-level statement, not per script).
- `print "|\n"` — an explicit marker after every point, always safe, so
  the parser can tell "this point had 0 output lines" (error/gap) from
  "this point had 1 output line" (value) purely by counting lines between
  markers — no dependence on knowing in advance which points would fail.

**Gotcha worth remembering:** a bare `"|\n"` statement (no `print`
keyword) does **not** interpret `\n` as a newline in bc — it prints the
literal two characters backslash-n. Only the `print` statement (a GNU bc
extension) interprets backslash escapes. Using a bare string here was the
actual bug hit while building this: markers ran together with the next
point's output on one physical line, breaking every downstream line-based
parse. `print "|\n"` is required, not `"|\n"` alone.

## Scope for v1: explicit `y = f(x)` only

`LineForge` graphs *implicit* equations (either side can contain both x
and y, e.g. conics) via the "close enough" membership test in
`point.go:closeEnough`. That's a nice feature but a much bigger surface:
it needs the recursive asymptote handling, and it only works at all
because Go can afford to evaluate the equation at up to 4 sub-points per
grid cell, per redraw — the same cost problem noted above, worse.

v1 of `gbc` should support **explicit function plotting only**
(`y = f(x)`, one independent variable, sampled left-to-right), which
covers the large majority of "graph this scientific function" use cases
and maps directly onto a single bc sampling loop. Implicit-equation
support (circles, `x^2 + y^2 = r^2`, etc.) is an explicit **stretch
goal / v2**, ported from `point.go`'s approach if there's demand, not a v1
requirement.

## Phases (status)

1. **Sampler — done.** `Redraw()`/`RunSbcBatch()`/`ParseMarkedSamples()`
   in `src/gbc.cs`. Per-point error isolation confirmed working (a `1/x`
   plot shows a clean gap at `x=0`, both branches otherwise intact — see
   `README.md`'s gbc testing checklist).
2. **Renderer — done, simplified from the original proposal.**
   `RenderGrid()` builds a `char[rows,cols]` + per-cell color-index grid:
   axis glyphs (`+`/`|`/`-`) first, then one `*` per curve per sampled
   column, colored via `curves[c].ColorIndex`. As anticipated, this is
   "which row is closest to this column's sampled y", not LineForge's
   per-cell membership test — there is no sub-cell refinement.
3. **REPL / CLI — done, with a scope change from the original plan.**
   `gbc.exe` (compiled via `csc.exe`, same as `sbc.exe`) is the real
   implementation. `gbc` (POSIX `sh`) turned out **not** to need
   independent logic, unlike `sbc`'s shell version: since gbc's evaluation
   already goes through a subprocess (`sbc.exe`) rather than filtering
   live keystrokes, and .NET Framework (hence `gbc.exe`) runs identically
   from Git-Bash/MSYS/cmd/PowerShell alike, `gbc` is just a one-line
   `exec "$dir/gbc.exe" "$@"` shim — porting the ~330 lines of grid/REPL
   logic into POSIX shell would have been pure duplication for no benefit.
   Commands implemented: `y = <expr>` to plot, `zoom <n>`,
   `translate <dx> <dy>`, `reset`, `status`, `clear`, a bare expression
   (routes to a one-off `sbc` eval), `help`/`-l`/`--list`, `quit`/`exit`.
4. **Multi-curve support — done.** Each `y = ...` appends a `Curve`
   (expression + color index); `Redraw()` batches every curve's samples
   into one combined script per redraw and colors each curve distinctly.
5. **Docs + tests — done.** See `README.md`'s gbc section.

**Not implemented in v1** (deferred, not started): `x = g(y)` plots,
stored named functions (`f[x] = ...`), implicit equations (v2 stretch
goal per the scoping decision above).

## Open questions — resolved for v1

- **Grid size / terminal size.** Resolved: `GetGridSize()` reads
  `Console.WindowWidth`/`WindowHeight` when available (real console),
  clamped to sane bounds and forced odd (so there's a true center
  row/column for the axes); falls back to a fixed 61x21 when the console
  size can't be read (e.g. output redirected to a file), inside a
  `try/catch` since `Console.WindowWidth` throws in that case.
- **Aspect ratio.** Not originally called out as an open question, but
  should have been: v1 samples x and y over the same numeric range and
  maps them straight onto `cols`/`rows` with no correction, which makes
  `y = x` render visibly flattened (found via user report, not the
  testing checklist — a straight-line plot "looking a little off" isn't
  something a pass/fail correctness check catches). **Still unresolved**:
  a fix was attempted (deriving the y half-range from `highVal` via
  `yHalfVal = highVal * (rows-1)/(cols-1) * CharAspect`, `CharAspect=2.0`
  as an assumed character height:width ratio) and looked right in piped/
  non-interactive testing, but made real-terminal rendering visibly worse
  and was reverted — see `README.md`'s "Aspect ratio (attempted fix,
  reverted)" for the writeup. The mistake wasn't the general approach,
  it was validating it only through the piped test path, which hits
  `GetGridSize()`'s 61x21 fallback rather than real detected terminal
  dimensions — never actually exercised against a real console before
  being called done. Next attempt needs the real `cols`/`rows` a user's
  terminal reports (e.g. temporarily print them) before picking/tuning
  `CharAspect`, not an assumed constant.
- **Sample count vs. grid resolution.** Resolved: kept equal for v1 — one
  bc sample per terminal column, no separate resampling/interpolation
  step.
- **Color support on Windows consoles.** Not yet verified interactively
  (this was built/tested through piped, non-interactive `gbc.exe` runs).
  Still open: confirm `ENABLE_VIRTUAL_TERMINAL_PROCESSING` behavior in a
  real `cmd.exe` window, and consider a monochrome fallback if it's off by
  default anywhere still in use.
- **Error/asymptote display.** Resolved: a gap, not a drawn asymptote line
  — matches the "not worth reusing" call on `point.go`'s recursive
  sub-cell refinement (this is the simpler, cheaper behavior that
  decision implied, made explicit here).

## Non-goals for now

- Reusing `LineForge`'s Go code or build (would introduce a second
  toolchain and a second, weaker expression evaluator into this package).
- Implicit-equation graphing (v2 stretch goal, not v1).
- 3D or parametric plots.

## Possible future work

- `x = g(y)` plots (currently only `y = f(x)` is supported).
- Stored named functions, e.g. `f(x) = x^2`, then `y = f(x) + 1`.
- Implicit-equation graphing (the deferred v2 stretch goal).
- Verify ANSI color rendering in a real interactive `cmd.exe` window (only
  piped/non-interactive runs have been tested so far); add a monochrome
  fallback if needed.
- Decouple sample count from terminal width (currently 1:1).
