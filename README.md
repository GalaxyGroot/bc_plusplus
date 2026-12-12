# bc++

**bc++** is an upgraded version of the classic Unix calculator `bc`.
It keeps the real GNU `bc` and `dc` untouched and adds two friendly tools on top:

| Command | What it is | Good for |
|---|---|---|
| `sbc` | **s**cientific `bc`: `sin`, `log10`, `fact`, `1e9` ... all built in | everyday and scientific calculations |
| `gbc` | **g**raphing `bc`: type `y = sin(x)` and see a plot in your terminal | quickly looking at a function |
| `bc` | the original GNU bc 1.08.2 (arbitrary precision) | exact, any-size numbers |
| `dc` | the original GNU dc (reverse-polish calculator) | stack-style calculating |

> **New to `bc`?** The name means *basic calculator*. It does math with as many
> digits as you want: `2^1000` prints all 302 digits exactly.

---

## 1. Install

You need Windows with **Git for Windows** (Git Bash) or **MSYS2** installed.
The bundled `bc.exe` needs the MSYS runtime DLLs, which those provide.

1. Download `bc-plus-plus-1.09.0-1-x86_64.pkg.tar.zst`
   from the repo's **Actions** tab (latest run, *Artifacts*), or from
   **Releases** once a version tag such as `v1.09.0` has been published.
2. Pick one:
   - **MSYS2:** `pacman -U bc-plus-plus-1.09.0-1-x86_64.pkg.tar.zst`
     (it replaces the stock `bc` package).
   - **Any folder:** unpack it (`tar -xf bc-plus-plus-1.09.0-1-x86_64.pkg.tar.zst`,
     in PowerShell or cmd; Windows 11's `tar` understands `.zst`), then open
     **Git Bash** in that folder and run the commands from `usr/bin`:
     ```
     cd usr/bin
     ./sbc.exe
     ```
     To use them from anywhere, add the `usr/bin` folder to your `PATH`.

### Linux and macOS

**Not supported yet.** `bc.exe`, `dc.exe`, `sbc.exe` and `gbc.exe` in this package are
Windows programs, and `gbc` is a .NET Framework app, so none of them run
natively on Linux or macOS. What does work today is the math library:

```
# needs GNU bc 1.07 or newer (on macOS: brew install bc)
BC_LINE_LENGTH=0 bc -l usr/share/bc/scilib.bc
```

That gives you the `sbc` function set (`sin`, `log10`, `fact`, `pw`, ...). It
has no banner or `sbc>` prompt and no `1e9` rewriting, and there is no `gbc`.
This route is untested on those systems. A proper cross-platform `sbc`/`gbc`
is on the to-do list.

## 2. Try it in one minute

### `sbc` - the scientific calculator

```
$ sbc
bc++ sbc - scientific bc calculator (scale=20, math lib + scilib.bc loaded)
Type 'help' for the function list, 'quit' to exit.

sbc> 2^100
1267650600228229401496703205376
sbc> sin(pi/6)
.49999999999999999999
sbc> fact(10)
3628800
sbc> 1e9 * 3
3000000000
sbc> help
sbc> quit
```

One-off calculation without the interactive prompt:

```
echo 'sqrt(2)' | sbc -q
```

### `gbc` - the graphing calculator

```
$ gbc
gbc> y = sin(x)         <- draws the curve
gbc> y = x^2 / 10       <- adds a second curve in another color
gbc> zoom 5             <- show x and y from -5 to 5
gbc> translate 2 0      <- pan 2 to the right
gbc> status             <- list curves, zoom and pan
gbc> clear              <- remove all curves
gbc> reset              <- back to zoom 10, no pan
gbc> a=2                <- variables and functions are remembered
gbc> y = a*sin(x)       <- ...and can be plotted
gbc> fact(6)            <- anything else is a normal calculation
gbc> quit
```

Use a terminal with colors (Windows Terminal, PowerShell 7 or Git Bash).
A gap in a curve means the function can't be calculated at that x.

### `bc` and `dc` - the originals

```
$ bc -l                  $ dc
scale=4                  4 k          <- 4 decimal places
10/3                     10 3 / p     <- postfix: operands first, then operator
3.3333                   3.3333
```

**bc vs dc in one line:** `bc` reads math the way you write it (`2+3*4`);
`dc` is a stack calculator where you type numbers first and the operator last
(`2 3 4 * + p`). Most people want `bc` or `sbc`.

---

## 3. Function cheat sheet (`sbc` and `gbc`)

Type `help` inside `sbc` or `gbc`, or run `sbc -l`, for the full list.

| Area | Functions |
|---|---|
| Trigonometry | `sin cos tan asin acos atan atan2` (radians) |
| Angles | `deg(x)` radians to degrees, `rad(x)` degrees to radians |
| Logs and powers | `ln log10 log2 logb(x,b) exp(x) exp10(x) pow(x,y) sqrt` |
| Counting | `fact(n) ncr(n,r) npr(n,r)` |
| Utility | `abs max min gcd lcm floor ceil round(x,d) isint` |
| Constant | `pi` |
| Number entry | `1e9`, `6.022e23`, `.5e-3` work (plain `bc` rejects these) |

Short single-letter names from bc itself also work: `s c a l e`.
Out-of-range input (like `ln(-1)` or `fact(2.5)`) prints a short message and a
"Divide by zero" error instead of a wrong number.

---

## 4. How the pieces fit together

```mermaid
flowchart LR
    you(["You at the terminal"])

    subgraph custom["bc++ additions"]
        gbc["gbc<br/>graphing calculator"]
        sbc["sbc<br/>scientific launcher"]
        lib[("scilib.bc<br/>extra math functions")]
    end

    subgraph gnu["Stock GNU tools"]
        bc["bc<br/>arbitrary-precision math"]
        dc["dc<br/>reverse-polish calculator"]
    end

    you -->|"gbc&gt;"| gbc
    you -->|"sbc&gt;"| sbc
    you -->|"bc"| bc
    you -->|"dc"| dc
    gbc -->|"sbc -q: batch of sample points"| sbc
    sbc -->|"your line (1e9 rewritten)"| bc
    lib -.->|"loaded at start"| bc
    bc -->|"answers"| sbc
    sbc -->|"values"| gbc
```

- **`bc` does all the math.** Everything else only feeds it text and shows what comes back.
- **`sbc`** starts `bc` with the math library and `scilib.bc`, rewrites `1e9` to
  `(1*10^9)`, and adds the banner and `sbc>` prompt.
- **`gbc`** asks `sbc` for many sample points of your function, then draws them as a grid.
- **`dc`** stands alone; none of the custom tools use it.

A printable version of this diagram is in [`doc/architecture.html`](doc/architecture.html)
(download the file and open it in a browser).

---

## 5. Good to know

- `gbc` remembers your assignments and `define` blocks (`a=2`, then `y = a*x`).
  It does this by replaying them in front of every run, so very slow
  definitions slow every redraw. Type `forget` to clear them.
- `gbc` plots explicit curves `y = f(x)` only (not `x^2 + y^2 = 1`).
- Plain `bc` has no prompt. The `sbc>` / `gbc>` prompts come from the wrappers.
- `sbc` handles input line by line, so bc's own line-editing shortcuts
  (such as Ctrl+R search) are not available inside `sbc`.
- The stock `bc.exe` and `dc.exe` are unmodified. Only `.PKGINFO` was changed
  (package name `bc-plus-plus`, version `1.09.0-1`, so it can't be mistaken for
  upstream bc, which has no 1.09.0 release).

## 6. Build it yourself

Every push to `main` builds the package in GitHub Actions
(`.github/workflows/build-pkg.yml`): it compiles `sbc.exe` and `gbc.exe` from
`src/*.cs` and writes the `.pkg.tar.zst`. Locally:

```
pip install zstandard
python scripts/build_pkg.py
```

Compiling the launchers needs the C# compiler that ships with Windows:
`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:exe /out:usr\bin\sbc.exe src\sbc.cs`

## 7. What's in this repo

```
usr/bin/            bc.exe dc.exe (stock) + sbc, gbc (custom, .exe and sh versions)
usr/share/bc/       scilib.bc and the help texts printed by `help` / `-l`
usr/share/man,info/ original bc and dc manuals
src/                C# sources for sbc.exe and gbc.exe
scripts/            build_pkg.py (packages everything as .pkg.tar.zst)
doc/                bc.txt, dc.txt manuals, architecture.html, DEVELOPER_NOTES.md
.github/workflows/  CI that builds the package
```

Deeper technical notes (prompt synchronisation, scientific-notation rewriting,
design history) live in [`doc/DEVELOPER_NOTES.md`](doc/DEVELOPER_NOTES.md) and
[`GBC_PLAN.md`](GBC_PLAN.md).

## License

GPL, see [`LICENSE`](LICENSE). GNU `bc` and `dc` are copyright the Free Software Foundation.
