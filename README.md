# bc++ (bc-plus-plus)

Advanced version of the basic calculator: **bc++**. Package name `bc-plus-plus`
(it `provides`/`conflicts` with the stock `bc` package).

An MSYS2 pacman package built on GNU `bc`/`dc` 1.08.2-1, with a custom
scientific-calculator layer (`sbc`) and a terminal graphing calculator
(`gbc`, built on top of `sbc`) added on top for terminal use on Windows.

## What's in here

```
.BUILDINFO, .PKGINFO, .MTREE   - MSYS2 pacman package metadata. .PKGINFO's
                                  pkgver is deliberately bumped to 1.09.0-1
                                  to identify this as the custom package
                                  (not upstream bc 1.09.0 鈥?no such release
                                  exists; the bc/dc binaries themselves are
                                  still literally 1.08.2, unchanged 鈥?see
                                  below). .MTREE on disk right now still
                                  reflects the pre-bump .PKGINFO; run
                                  build-pkg.ps1 to regenerate it against
                                  current file contents before treating it
                                  as authoritative again.
usr/bin/bc.exe                 - GNU bc (unmodified, from MSYS2 CI build)
usr/bin/dc.exe                 - GNU dc (unmodified, from MSYS2 CI build)
usr/bin/sbc.exe                - scientific bc launcher (native exe, custom)
usr/bin/sbc                    - scientific bc launcher (POSIX shell script, custom)
usr/bin/gbc.exe                - terminal graphing calculator (native exe, custom)
usr/bin/gbc                    - graphing calculator dispatcher (POSIX shell script, custom)
usr/share/bc/scilib.bc         - extra math functions loaded by sbc (custom)
usr/share/bc/scilib.help.txt   - cheat sheet printed by `sbc -l` (custom)
usr/share/bc/gbc.help.txt      - cheat sheet printed by `gbc -l` (custom)
usr/share/info/*.info.gz       - original bc/dc info docs
usr/share/man/man1/*.1.gz      - original bc/dc man pages
src/sbc.cs                     - source for sbc.exe (custom)
src/gbc.cs                     - source for gbc.exe (custom)
build-pkg.ps1                  - builds <pkgname>-<pkgver>-<arch>.pkg.tar.zst
scripts/build_pkg.py           - the actual packaging logic build-pkg.ps1 runs
.build-venv/                   - uv-managed venv build-pkg.ps1 creates on first
                                  run (has zstandard installed); not part of
                                  the package payload, safe to delete/rebuild
```

`bc.exe`/`dc.exe` and the docs are untouched upstream MSYS2 build output.
`.PKGINFO` is the one exception 鈥?its `pkgver` line was deliberately
edited (see above); everything else in it is original. Everything under
"custom" above was added locally and is NOT covered by `.MTREE`/pacman
signing. Re-run `build-pkg.ps1` to get a `.MTREE` that actually matches
current file contents (it regenerates it as part of building the
`.pkg.tar.zst` 鈥?see "Packaging" below).

## `bc` / `dc` (the base package)

`bc.exe` is GNU bc 1.08.2, an arbitrary-precision calculator language;
`dc.exe` is GNU dc, its stack-based ("reverse Polish") companion desk
calculator. Both are unmodified MSYS2 CI build output (see "What's in
here" above) 鈥?this package's only original content is the `sbc`/`gbc`
layers on top.

From `.PKGINFO`: license GPL, upstream <https://www.gnu.org/software/bc>,
depends on `libreadline` and `ncurses` (see "Runtime dependency" below),
built 2025-05-27 by MSYS2's CI (`msys2/msys2-autobuild`).

Plain `bc.exe` on its own is the base language only 鈥?no math library, no
scientific notation, `scale` (decimal places) defaults to `0`:

```
$ bc.exe
2+2
4
10/3
3
scale=4
10/3
3.3333
sqrt(2)
1.4142
quit
```

`bc.exe -l` additionally loads bc's own built-in math library (`s`, `c`,
`a`, `l`, `e`, `j`, `scale=20`) 鈥?see "What does `bc -l` mean?" context
in `sbc`'s section below for why `sbc` exists on top of that. Full
reference docs ship with the package as compressed man/info pages:
`usr/share/man/man1/bc.1.gz`, `dc.1.gz` and `usr/share/info/bc.info.gz`,
`dc.info.gz` (both are original MSYS2 build output; no `man`/`info` viewer
is bundled here, so read them with any gzip-aware tool, e.g.
`gzip -dc usr/share/man/man1/bc.1.gz | less`).

`dc.exe` uses postfix notation (operators after operands, no parentheses):

```
$ dc.exe
2 2 + p
4
3 4 * 5 + p
17
```

## Why `sbc` exists

Stock `bc -l` only gives you `s()`, `c()`, `a()`, `l()`, `e()`, `sqrt()`, and
integer `^`. `sbc` loads `scilib.bc` on top, which adds:

- `tan(x)`, `asin(x)`, `acos(x)`, `atan2(y,x)`
- `deg(x)`, `rad(x)` 鈥?degree/radian conversion
- `log10(x)`, `log2(x)`, `logb(x,b)`, `exp10(x)`
- `pw(x,y)` 鈥?real (non-integer) exponent, e.g. `pw(2,0.5)` = sqrt(2)
- `fact(n)`, `ncr(n,r)`, `npr(n,r)`
- `abs`, `max`, `min`, `gcd`, `lcm`, `floor`, `ceil`, `round(x,d)`
- `pi` predefined

Spelled-out aliases for bc's single-letter built-ins, since `s`/`c`/`a`/
`l`/`e` aren't obvious names to reach for: `sin(x)`, `cos(x)` (bc has no
native `sin`/`cos` at all 鈥?only `s`/`c` 鈥?so these didn't exist before
and calling `sin(x)` was a runtime error, "Function sin not defined");
`atan(x)`/`arctan(x)` and `arcsin(x)`/`arccos(x)` (both alongside `asin`/
`acos`, since both naming styles are common); `ln(x)` for natural log;
`exp(x)` for `e(x)`; `pow(x,y)` for `pw(x,y)`. Every alias just calls
straight through to the underlying function 鈥?same precision, same
behavior, purely a naming convenience.

`sbc.exe` / `sbc` are launchers roughly equivalent to:

```
bc.exe -l usr/share/bc/scilib.bc
```

`sbc.exe` is a compiled .NET console app (source in `src/sbc.cs`, see
"Rebuilding sbc.exe" below) so it runs from `cmd.exe`/PowerShell without
needing `PATHEXT` tricks. `sbc` is a POSIX `sh` script for Git-Bash/MSYS
shells. Both resolve `bc.exe` and `scilib.bc` relative to their own location,
so the whole `usr/` tree can be moved as a unit.

Both launchers also rewrite `1e9`-style scientific notation into
`(1*10^9)` before bc sees it 鈥?see the next section.

### Startup header and prompt

`sbc`/`sbc.exe` print a short banner before handing off to bc, matching
`gbc`'s style, and then an `sbc> ` prompt before every input line
(matching `gbc>`'s per-line prompt too):

```
bc++ sbc - scientific bc calculator (scale=20, math lib + scilib.bc loaded)
Type 'help' for the function list, 'quit' to exit.

sbc> 1e9
1000000000
sbc> quit
```

Both are printed by `sbc` itself, not by `bc.exe` 鈥?plain `bc.exe`/`dc.exe`
are untouched and keep whatever banner/prompt (or none) they'd normally
show. `-q`/`--quiet` suppresses both, same meaning as vanilla bc's own
`-q`. That suppression is load-bearing, not cosmetic: both launchers now
always force `-q` onto the underlying `bc.exe` call too (regardless of
what the caller passed), since `sbc` owns the banner/prompt now and a
duplicate from bc itself would be redundant. Anything that pipes into
`sbc`/`sbc.exe` for scripted output 鈥?including `gbc`, which drives
`sbc.exe -q` internally to sample plot points 鈥?depends on `-q` producing
completely clean stdout, with no banner or prompt text mixed into the
values being parsed. If you ever change the default (e.g. making the
banner/prompt unconditional), `gbc`'s sampler will break silently by
picking up that text as if it were a bc value.

Typing `help` (or `-l`/`--list`) **during a session** prints the function
list and keeps the session going 鈥?it doesn't exit, matching `gbc`, where
`help` works mid-session too. This is separate from `sbc -l` as a
command-line flag (which still exits immediately after printing, for
`sbc -l | less`-style one-shot use from the shell).

**Prompt/answer synchronization: fixed in both `sbc.exe` and the `sbc`
shell script.** The first version of this feature had a real bug, not
just a cosmetic one: `sbc` forwarded input to bc but never waited for
bc's response before printing the next prompt, so prompts could visibly
race ahead of answers (`sbc> sbc> 4` instead of `sbc> 2+2` / `4` /
`sbc> `) 鈥?confirmed this happened even at realistic interactive typing
speed, not just under piped/scripted input.

- **`sbc.exe`** redirects bc's stdout too (previously only stdin was
  redirected), relays it to the console line-by-line from a background
  thread, and the main loop waits for a short quiet period (80ms, capped
  at 1500ms) after forwarding each line before printing the next prompt.
  **Gated on `!quiet`** 鈥?`-q` skips the wait entirely and streams through
  at full speed.
- **`sbc` (the POSIX shell script)** does the shell equivalent: bc.exe's
  stdout is redirected into a `mkfifo` fifo, a backgrounded reader loop
  relays the fifo to the real stdout line-by-line and stamps a timestamp
  file after each line, and `prompt_stdin` polls that timestamp file
  (same 80ms/1500ms quiet/cap values as `sbc.exe`) after forwarding each
  line, before printing the next prompt. Also gated on `!quiet`.

**Regression this gate fixed:** the first pass at `sbc.exe`'s fix forgot
the `!quiet` gate entirely 鈥?the wait ran after *every* line regardless of
`-q`. Invisible in isolated testing (a couple of quick manual `-q` checks
looked fine), but `gbc` drives `sbc.exe -q` with ~180+ script lines per
redraw (61 columns 脳 3 lines/point), so every redraw was serialized at
~80ms/line: a single-curve plot took several seconds instead of instant.
Caught from a user-reported "gbc is slow" symptom, not from the launcher
tests themselves 鈥?worth remembering that a quiet-mode regression in
`sbc` shows up as a *performance* bug in `gbc`, not a correctness one, so
it won't fail a normal correctness check. Fixed by wrapping the wait in
`if (!quiet)`; verified a single-curve plot back to ~0.24s and a
two-curve plot to the same, both rendering correctly.
- Both were also fixed for a related but separate ordering bug: an
  earlier version printed the prompt *after* `read` returned rather than
  before it (shell version), meaning no prompt would show until after
  you'd already typed a line.
- Both now exit cleanly on `quit`/`exit` instead of printing one dangling
  extra prompt afterward: `sbc.exe` checks `p.HasExited` directly; the
  shell version's reader touches a "done" marker file when bc.exe's fifo
  hits EOF, which `prompt_stdin` checks after each line.
- Verified on both: realistic typing pacing, worst-case zero-delay piped
  input, `help` mid-session, and (shell version specifically) that
  temp directories (`mkfifo`/timestamp/done files) get cleaned up via an
  `EXIT INT TERM` trap 鈥?no leftovers after repeated runs.

### Listing functions: `sbc -l`

`bc -l` means "load the predefined math routines" (`--mathlib`) 鈥?it does
**not** print a function list; plain `bc --help` confirms there's no listing
flag in this bc at all. `sbc -l` (and `sbc --list`) is a deliberate
divergence from that: since `sbc` already auto-loads the math lib +
`scilib.bc` unconditionally on every run, bc's original meaning of `-l` is
never actually needed as a flag here, so `sbc` repurposes it to print
`usr/share/bc/scilib.help.txt` 鈥?every scilib.bc function with a worked
example 鈥?and exit, without starting bc at all. Typing `help` (or `-l`)
mid-session prints the same file but keeps the session open instead (see
"Startup header and prompt" above). Keep that file in sync with
`scilib.bc` when functions are added, renamed, or removed.

### Scientific notation (`1e9`, `6.022e23`, `.5e-3`, ...)

bc's grammar has no scientific notation at all: `1e9` tokenizes as the
number `1` followed by the identifier `e9`, which is a syntax error (not
`10^9`). Neither `bc.exe` itself nor `scilib.bc` was changed to work around
this 鈥?instead, both `sbc` and `sbc.exe` sit in front of bc as an input
filter and rewrite matching numbers before bc ever parses them.

- Only **lowercase** `e` is rewritten. Uppercase `E` is left alone on
  purpose, because it's a legal hex digit in bc when `ibase > 14` (e.g.
  `1E9` could be a real base-16 literal); rewriting it would silently break
  that.
- The rewrite only touches numbers that aren't part of a larger identifier
  (`abc123e5` stays untouched, since it's a valid bc variable name), and it
  handles a bare leading dot (`.5e2`) as well as digit-led numbers (`5e9`,
  `5.0e9`).
- **Trade-off:** to filter live keystrokes, `sbc.exe` redirects bc's stdin
  through itself line-by-line instead of letting bc read the console
  directly 鈥?bc's own GNU readline session is no longer attached to the
  real console, so `sbc` loses bc's built-in Ctrl+R reverse-search and
  Emacs-style kill-ring editing. In practice this is milder than it sounds:
  `sbc.exe` itself still reads via .NET's `Console.In`, and on Windows that
  goes through the same console-host line editor `cmd.exe` uses (so
  backspace, Left/Right, and Up/Down history recall all still work) 鈥?you
  just don't get bc/readline's extra Emacs bindings on top. `sbc` (the sh
  script) has the same trade-off, via a `sed` filter piped into bc.
- `bc.exe`/`dc.exe` themselves are untouched 鈥?running them directly still
  gets full native readline, but without `1e9` support.

Two regex gotchas hit while building this filter, worth knowing before
touching it again:

- **`\b` doesn't match before a bare `.`.** `\b` requires a word char on one
  side; at the start of `.5e2` neither the start-of-string nor `.` is a word
  char, so `\b\.[0-9]+` never matches there. `sbc.exe`'s regex uses
  `(?<![\w.])` / `(?!\w)` lookaround instead. The `sed` version (no
  lookaround in POSIX/GNU ERE) instead captures the preceding character (or
  start-of-line) explicitly: `s/(^|[^0-9A-Za-z_.])\.([0-9]+)e.../\1(.\2.../`.
- **Pass ordering matters in the `sed` version.** It runs two substitutions
  (dot-led numbers, then digit-led numbers). If the digit-led pass runs
  first, its `\b` matches the boundary *inside* `.5e2` (between `.` and `5`,
  since `.` is non-word and `5` is word) and mangles it into `.(5*10^2)`
  before the dot-led pass ever sees it. The dot-led substitution must run
  first.
- **Keep `scilib.help.txt` plain ASCII.** `sbc.exe` prints it with
  `Console.Out.Write` against the default console output encoding; an
  em-dash or other non-ASCII punctuation renders as mojibake (`??`) in
  `cmd.exe`/PowerShell even though the file itself is valid UTF-8. Use `-`
  instead of `鈥擿, `...` instead of `鈥, etc.

## `gbc` 鈥?terminal graphing calculator

`gbc` plots `y = <expr>` as an ASCII/ANSI graph in the terminal, using the
same bc/scilib syntax `sbc` already understands (`tan(x)`, `log10(x)`,
`pi`, ...). Design record and open items: [`GBC_PLAN.md`](GBC_PLAN.md).

```
gbc> y = sin(x)
gbc> y = x^2 - 3      (adds a second curve, different color)
gbc> zoom 20
gbc> translate 2 0
gbc> status
gbc> fact(6)          (no 'y =' -> one-off calculation, same as sbc)
gbc> quit
```

Commands: `y = <expr>` (add a curve), `zoom <n>`, `translate <dx> <dy>`,
`reset`, `status`, `clear`, a bare expression (routed to `sbc` for a
one-off eval), `help`/`-l`/`--list`, `quit`/`exit`. v1 only plots explicit
`y = f(x)` 鈥?no implicit equations, no stored named functions yet (see
`GBC_PLAN.md`'s "Possible future work").

**`gbc.exe` does not talk to `bc.exe` directly 鈥?it drives `sbc.exe`**,
the same way you would by hand: for each redraw, it spawns `sbc.exe -q`
with stdin/stdout redirected, feeds it a generated batch script, and
parses the results back out. This reuses `sbc.exe`'s existing
`-l scilib.bc` loading and its `1e9` filter instead of re-deriving them.
`usr/bin/gbc` is a one-line POSIX shim (`exec "$dir/gbc.exe" "$@"`) so
`gbc` works as a bare command from Git-Bash/MSYS too 鈥?unlike `sbc`,
`gbc.exe` didn't need an independent shell implementation, since its
evaluation already goes through a subprocess rather than filtering live
keystrokes, and `gbc.exe` (a .NET console app) runs identically from any
shell on Windows.

### How a redraw samples points

Naively you'd sample with a bc `for` loop. That's broken: a runtime error
partway through *any* bc statement (e.g. `1/0` at one sample) unwinds the
whole current statement, including an enclosing loop 鈥?one bad sample
would silently truncate every point after it. Instead, `Redraw()` in
`src/gbc.cs` emits each sampled point as three independent top-level
lines:

```
x=-10.0000000000
sin(x)
print "|\n"
```

- `x=<literal>` 鈥?a plain assignment, can't error.
- the bare expression 鈥?auto-prints its value with a trailing newline on
  success; prints **nothing** on a runtime error, and execution resumes
  at the next line (bc's error recovery is per top-level statement).
- `print "|\n"` 鈥?an unconditional marker, so the parser can tell "zero
  output lines for this point" (error/gap) from "one output line" (value)
  purely by counting lines between markers.

**The gotcha that actually broke this while building it:** a bare
`"|\n"` statement (no `print` keyword) does not interpret `\n` as a
newline in bc 鈥?it prints the two literal characters backslash-n. Only
GNU bc's `print` statement interprets backslash escapes. Using a bare
string here made every marker run onto the same physical line as the
next point's output, corrupting every downstream parse. Use
`print "|\n"`, not `"|\n"` alone, for any future marker-style output.

A sample point that errors (or evaluates to something outside the current
y-range) shows as a **gap** in the curve, not an asymptote line 鈥?e.g.
`y = 1/x` renders as two branches with a clean break at `x=0`.

### Aspect ratio (attempted fix, reverted)

`y = x` renders as flattened, staircase-like horizontal steps instead of
a clean diagonal 鈥?not a math error (every sampled point genuinely
satisfies y=x), a rendering one. `Redraw()` samples x and y over the same
numeric range and maps them onto `cols` columns / `rows` rows via
`GetGridSize()`, but cols and rows aren't equal, and monospace terminal
character cells are themselves not square (typically taller than wide).
Neither is corrected for, so a mathematically 45-degree line renders
visibly shallower than 45 degrees.

**An attempted fix was tried and reverted** 鈥?worth recording so it isn't
tried again the same way. It derived the y half-range from the x
half-range (`highVal`) using an assumed character aspect ratio:

```
yHalfVal = highVal * (rows - 1) / (cols - 1) * CharAspect   // CharAspect = 2.0
```

This looked correct in isolated testing (piped, non-console output, so
`GetGridSize()` was hitting its 61x21 fallback rather than a real
terminal's actual dimensions) but made real-terminal rendering visibly
**worse**, not better, when tried interactively. Likely cause: the
assumed `CharAspect = 2.0` doesn't hold for whatever terminal/font it was
tested in, and/or real terminal `cols`/`rows` proportions differ enough
from the 61x21 fallback that the correction over- or under-compensates.
Reverted back to equal numeric x/y range (`ymin/ymax = 鈭揾ighVal + dy`,
same as `xmin/xmax`) rather than ship a "fix" that wasn't actually
validated against a real terminal before landing.

**Lesson, not just a rollback:** this class of fix can't be validated
through piped/non-interactive testing alone, since that's exactly the
code path that bypasses real `Console.WindowWidth`/`WindowHeight`
detection. Any future attempt needs to be checked in an actual terminal
window, with the real detected `cols`/`rows` logged or printed, before
being declared fixed 鈥?the same way the timing/prompt-sync fixes earlier
in this document were checked against realistic conditions, not just the
easiest-to-automate ones.

### Rebuilding `gbc.exe`

Same toolchain and caveat as `sbc.exe` (see "Rebuilding sbc.exe" above 鈥?run this from `cmd.exe`/PowerShell, not Git-Bash):

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:exe /out:usr\bin\gbc.exe src\gbc.cs
```

### Testing checklist

```
y = x                    straight diagonal line through the origin
                          (currently flattened/staircase-y - see
                          "Aspect ratio (attempted fix, reverted)" above;
                          that's a known, not-yet-fixed limitation, not a
                          regression to chase)
y = x, y = s(x)*5        two curves, distinct colors, both correct
y = 1/x                  two branches, clean gap at x=0, no crash
zoom 15                  redraws at the new range
translate 2 0            redraws, shifted
reset                    back to zoom 10, no translation
status (no curves)       "(none)", zoom 10, dx=0 dy=0
clear                    curves list empties, zoom/translate untouched
fact(6)                  720 (one-off eval path, same as sbc)
zoom / translate / reset (before any curve)   "Plot a curve first..."
zoom abc, y=, translate oops                  clean usage messages, no crash
```

**Timing, not just correctness:** a single-curve redraw should take well
under a second (~0.2-0.3s observed) 鈥?`time (printf 'y = x\nquit\n' |
gbc.exe)`. If it takes several seconds instead, suspect `sbc.exe -q` has
regressed and stopped skipping its interactive quiescence-wait (see
"Startup header and prompt" above) 鈥?that's a `gbc`-visible *performance*
symptom of an `sbc`-side bug, not something `gbc`'s own correctness checks
would catch on their own.

## Runtime dependency (important)

`bc.exe` (and therefore `sbc`, and therefore `gbc`, which drives `sbc.exe`)
needs these DLLs discoverable on `PATH`:

- `msys-2.0.dll`
- `msys-readline8.dll`
- `msys-ncursesw6.dll`

They are **not bundled** in this package (that's normal 鈥?MSYS2 ships them
in separate `msys2-runtime`/`libreadline`/`ncurses` packages). On this
machine there's no standalone MSYS2 install; Git for Windows' `usr\bin`
happens to carry compatible copies, so in practice `bc`/`sbc` only work if
`C:\Program Files\Git\usr\bin` (or a real MSYS2 install's `usr\bin`) is on
`PATH`. Without that, `bc.exe`/`sbc.exe` fail to launch.

This package's own `usr\bin` is **not** currently on the system `PATH`, so
today you must `cd` into it (or use a full path) to invoke `bc`/`sbc`.

## Rebuilding `sbc.exe`

No compiler is bundled in this package. `sbc.exe` was built with the C#
compiler that ships with the .NET Framework (no separate SDK install
needed):

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:exe /out:usr\bin\sbc.exe src\sbc.cs
```

Run that from `cmd.exe` or PowerShell. If you run it from Git-Bash/MSYS,
the shell mangles `/nologo` and `/out:...` into fake paths (MSYS's automatic
`/` -> Windows-path conversion) 鈥?either call it via `cmd //c "..."`-style
escaping, or just use a native Windows shell for this one command.

`src/sbc.cs` is a small wrapper: it locates `bc.exe` and `scilib.bc` next to
itself, then runs `bc.exe -l <scilib.bc> <passed-through args>` with
`UseShellExecute=false`. Stdout/stderr are left inherited (bc writes
straight to the console), but stdin is redirected: `sbc.exe` reads each
console line itself, rewrites any `1e9`-style scientific notation
(see above), and forwards the result into bc's piped stdin. Exit code is
bc's own. Edit `src/sbc.cs` and re-run the command above to rebuild
`usr/bin/sbc.exe` after any change 鈥?and remember to set
`p.StandardInput.NewLine = "\n"` if you touch the write loop, since the
.NET default is `\r\n` and bc treats a bare `\r` as an illegal character.

## Modifying `scilib.bc`

bc gotchas worth remembering if you extend this file:

- **`%` (modulus) is scale-sensitive.** At `scale > 0`, `a % b` computes
  `a - (a/b)*b` using a truncated division, which silently corrupts integer
  algorithms like `gcd`. Force `scale = 0` locally before doing modulus-based
  integer math, then restore it.
- **`else` cannot follow a newline after a brace-less `if`.** GNU bc's
  grammar reduces the `if` statement at the newline, so
  `if (x) y = 1\nelse y = 2` is a syntax error. Either put both branches in
  the same statement/braces on one line, or avoid `else` entirely with two
  guarded `if`s (see `round()`/`floor()`/`ceil()` in `scilib.bc`).
- **`^` only accepts integer exponents.** For real exponents use
  `pw(x,y) = e(y*l(x))` (already defined).
- Division by zero on domain edges is easy to hit (e.g. naive
  `asin(x) = a(x/sqrt(1-x*x))` blows up at `x = 卤1`). Prefer formulations
  that route through `atan2`, which already handles the axis cases.

After editing, sanity-check with:

```
printf 'your_test_here\nquit\n' | usr/bin/sbc.exe -q
```

## Testing checklist

Known-good reference values (used to catch regressions):

```
tan(pi/4)      ~ 1
asin(1)        = pi/2
acos(0)        = pi/2
atan2(1,1)     = pi/4
log10(1000)    = 3
log2(8)        = 3
fact(6)        = 720
ncr(6,2)       = 15
npr(5,2)       = 20
gcd(48,18)     = 6
lcm(4,6)       = 12
round(3.14159,2)  = 3.14
round(-3.14159,2) = -3.14
floor(-2.3)    = -3
ceil(-2.3)     = -2
```

Alias regressions to watch for (each pair must match exactly, not just approximately 鈥?they're the same function, so `sin(1)` and `s(1)` should return identical digits):

```
sin(1) == s(1)         cos(1) == c(1)         tan(pi/4) == t(pi/4)
atan(1) == a(1) == arctan(1)
asin(0.5) == arcsin(0.5)   acos(0.5) == arccos(0.5)
ln(2) == l(2)          exp(1) == e(1)
pow(2,10) == pw(2,10)
gbc: y = sin(x)        renders a sine wave, not a blank plot (this was
                        the actual bug that prompted adding these aliases
                        鈥?sin/cos didn't exist at all before, so a curve
                        using them silently rendered as all-gaps)
```

Scientific-notation filter regressions to watch for (run through `sbc`/`sbc.exe`, not `bc.exe` directly):

```
1e9            = 1000000000
6.022e23       = 602200000000000000000000.000
1.5e-3         = .00150000000000000000
.5e2           = 50.0            (leading-dot case 鈥?the one that broke twice)
abc123e5=7 ; abc123e5   = 7      (identifier containing digit+e must NOT be rewritten)
```

Startup-header / prompt regressions to watch for:

```
sbc            (no args)     banner printed, then "sbc> " before each line
sbc -q         (or --quiet)  no banner, no "sbc> ", stdout is exactly what
                              bc printed - nothing else
sbc -l         (or --list)   no banner, no prompt, just the function list, exits
help (typed mid-session)     function list prints, session stays open,
                              "sbc> " keeps appearing afterward (both sbc
                              and sbc.exe)
sbc/sbc.exe, 1e9 then 2+2    "sbc> 1000000000" then "sbc> 4" then "sbc> " -
                              answer always follows its own prompt, on
                              both launchers, even with zero delay between
                              piped lines (the worst case)
sbc/sbc.exe, ...quit          no extra "sbc> " printed after quit, exits
                              cleanly (no hang) on both launchers
sbc (shell), repeated runs   no leftover /tmp/sbc.* temp dirs afterward
gbc, y = x     (any plot)    still renders correctly - proves sbc.exe -q
                              stayed fully clean for gbc's sampler to parse
```

## Packaging

`build-pkg.ps1` builds `<pkgname>-<pkgver>-<arch>.pkg.tar.zst` from the
current contents of this directory (reads `pkgname`/`pkgver`/`arch`
straight from `.PKGINFO`, so it'll pick up the `1.09.0-1` bump above
automatically 鈥?the output filename becomes
`bc-plus-plus-1.09.0-1-x86_64.pkg.tar.zst`).

```
powershell -ExecutionPolicy Bypass -File build-pkg.ps1
```

What it does:

1. Creates a `uv`-managed venv at `.build-venv` (if it doesn't already
   exist) and installs the `zstandard` Python package into it 鈥?no
   system-wide install. This exists because neither a standalone `zstd`
   binary nor the installed 7-Zip (21.07, vanilla 鈥?confirmed via `7z i`,
   no zstd codec listed) can produce real zstd output on this machine.
2. Runs `scripts/build_pkg.py` through that venv's Python, which:
   - **Regenerates `.MTREE`** from the actual current file contents
     (`.PKGINFO`, `.BUILDINFO`, everything under `usr/`) 鈥?this is what
     makes the shipped `.MTREE` accurate for the `sbc`/`gbc` additions
     and the `.PKGINFO` version bump, not just the original bc/dc files
     the extracted package started with.
   - Builds an uncompressed tar (GNU format, matching real `makepkg`
     output) of that same payload 鈥?`.PKGINFO`, `.BUILDINFO`, the fresh
     `.MTREE`, and `usr/` 鈥?deliberately excluding dev-only files
     (`README.md`, `GBC_PLAN.md`, `src/`, `scripts/`, `.build-venv/`),
     same as a real pacman package never ships its own build scripts.
   - Compresses that tar with `zstandard.ZstdCompressor(level=19)` and
     writes the `.pkg.tar.zst`.

**Known gap:** an archive was built and produced valid output (7z listed
it as containing one member; `7z i`'s missing-zstd-codec finding is why
7z can't actually decode zstd itself, so that listing came from treating
the outer container generically, not from reading the real content) but
full content verification 鈥?decompressing with `zstandard` and confirming
every expected file round-trips correctly 鈥?was started and not finished
before other work took priority. That archive no longer exists on disk
(this directory has changed substantially since 鈥?aliases, prompt fixes,
the `.PKGINFO` bump 鈥?so it was stale anyway). Re-run `build-pkg.ps1` and
verify the *current* output before trusting it, rather than assuming the
mechanism still works exactly as last observed.

## Possible future work

- Add this package's `usr\bin` to `PATH` (or install into a real MSYS2 tree)
  so `bc`/`sbc` work from any terminal without `cd`'ing in first.
- Vendor the three MSYS runtime DLLs directly into `usr\bin` so the package
  is self-contained and doesn't depend on Git for Windows being present.
- `gbc` v2 items tracked in [`GBC_PLAN.md`](GBC_PLAN.md): `x = g(y)`
  plots, stored named functions, implicit-equation graphing, verifying
  ANSI color in a real interactive `cmd.exe` window.
- `gbc`'s aspect-ratio flattening on `y = x`-style plots (see "Aspect
  ratio (attempted fix, reverted)" above) 鈥?needs a fix validated against
  a real terminal's actual `cols`/`rows`, not just piped/non-interactive
  testing.
- Finish verifying `build-pkg.ps1`'s output (see "Packaging" above): build
  a fresh `.pkg.tar.zst` and confirm with `zstandard` that every expected
  file decompresses and round-trips correctly.
