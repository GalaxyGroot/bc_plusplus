using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

class Gbc
{
    // ANSI colors, cycled per curve (same palette/order as LineForge's ansi.go)
    static readonly string[] Colors = {
        "[37m", "[31m", "[32m", "[33m",
        "[34m", "[35m", "[36m",
    };
    const string Reset = "[0m";

    class Curve
    {
        public string Expr;
        public int ColorIndex;
    }

    static readonly List<Curve> curves = new List<Curve>();
    static double highVal = 10;
    static double dx = 0;
    static double dy = 0;
    static bool graphMode = false;

    // bc statements that change state (assignments, define blocks). Every
    // gbc input runs in a fresh sbc process, so these are replayed in front
    // of each run - that is what makes "a=5" then "a*2" and "y = f(x)" work.
    static readonly List<string> session = new List<string>();
    static readonly Regex AssignRe = new Regex(@"(?<![=<>!])=(?!=)");

    static string sbcExePath;
    static string helpPath;

    static int Main(string[] args)
    {
        string exeDir = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".")) + Path.DirectorySeparatorChar);
        bool isWindows = Path.DirectorySeparatorChar == '\\';
        sbcExePath = Path.Combine(exeDir, isWindows ? "sbc.exe" : "sbc");
        helpPath = Path.GetFullPath(Path.Combine(exeDir, "..", "share", "bc", "gbc.help.txt"));

        if (!File.Exists(sbcExePath))
        {
            Console.Error.WriteLine("gbc: cannot find sbc next to gbc (" + sbcExePath + ")");
            return 1;
        }

        foreach (var a in args)
        {
            if (a == "-l" || a == "--list")
            {
                PrintHelp();
                return 0;
            }
        }

        Console.WriteLine("bc++ gbc - terminal graphing calculator (type 'help' or 'quit')");
        Console.WriteLine();

        string line;
        while (true)
        {
            Console.Write("gbc> ");
            line = Console.ReadLine();
            if (line == null) break;
            line = line.Trim();
            if (line.Length == 0) continue;

            // let a define { ... } span several lines
            while (BraceBalance(line) > 0)
            {
                Console.Write("...> ");
                string more = Console.ReadLine();
                if (more == null) break;
                line += "\n" + more.Trim();
            }

            if (line == "quit" || line == "exit") break;
            else if (line == "help" || line == "-l" || line == "--list") PrintHelp();
            else if (IsCmd(line, "zoom")) HandleZoom(line);
            else if (IsCmd(line, "translate")) HandleTranslate(line);
            else if (line == "reset") HandleReset();
            else if (line == "status") HandleStatus();
            else if (line == "forget") { session.Clear(); Console.WriteLine("Forgot all variables and functions."); }
            else if (line == "clear") { curves.Clear(); Console.WriteLine("Graph cleared."); }
            else if (IsPlotLine(line))
                HandlePlot(line.Substring(FirstEquals(line) + 1).Trim());
            else
                HandleEvalOnce(line);

            Console.WriteLine();
        }
        return 0;
    }

    static int BraceBalance(string s)
    {
        int n = 0;
        foreach (char ch in s) { if (ch == '{') n++; else if (ch == '}') n--; }
        return n;
    }

    // lines worth remembering: "a=5", "scale=4", "define f(x) { ... }"
    static bool IsStateful(string expr)
    {
        string t = expr.TrimStart();
        return t.StartsWith("define ") || t.StartsWith("define\t") || AssignRe.IsMatch(expr);
    }

    static int FirstEquals(string s)
    {
        return s.IndexOf('=');
    }

    // true only for the whole command word ("zoom 5", "zoom"), so bc
    // variables such as "zoomlevel=5" or "translate_x" are not hijacked
    static bool IsCmd(string line, string cmd)
    {
        return line == cmd || line.StartsWith(cmd + " ") || line.StartsWith(cmd + "\t");
    }

    // "y = expr" plots; "y == 3" (comparison) and "y=" (empty) do not
    static bool IsPlotLine(string line)
    {
        int eq = FirstEquals(line);
        if (eq < 0) return false;
        if (eq + 1 < line.Length && line[eq + 1] == '=') return false;
        return line.Substring(0, eq).Trim() == "y";
    }

    static void PrintHelp()
    {
        if (File.Exists(helpPath)) Console.Out.Write(File.ReadAllText(helpPath));
        else Console.Error.WriteLine("gbc: cannot find gbc.help.txt (" + helpPath + ")");
    }

    static void HandleZoom(string line)
    {
        if (!graphMode) { Console.WriteLine("Plot a curve first (e.g. y = sin(x))."); return; }
        string rest = line.Length > 4 ? line.Substring(4).Trim() : "";
        double n;
        if (!double.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out n) || n <= 0)
        {
            Console.WriteLine("Usage: zoom <n>   (n must be > 0)");
            return;
        }
        highVal = n;
        Redraw();
    }

    static void HandleTranslate(string line)
    {
        if (!graphMode) { Console.WriteLine("Plot a curve first (e.g. y = sin(x))."); return; }
        string rest = line.Length > 9 ? line.Substring(9).Trim() : "";
        string[] parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        double ddx, ddy;
        if (parts.Length != 2
            || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out ddx)
            || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out ddy))
        {
            Console.WriteLine("Usage: translate <dx> <dy>");
            return;
        }
        dx += ddx;
        dy += ddy;
        Redraw();
    }

    static void HandleReset()
    {
        if (!graphMode) { Console.WriteLine("Plot a curve first (e.g. y = sin(x))."); return; }
        highVal = 10;
        dx = 0;
        dy = 0;
        Redraw();
        Console.WriteLine("Zoom level and translation reset.");
    }

    static void HandleStatus()
    {
        Console.WriteLine("Curves:");
        for (int i = 0; i < curves.Count; i++)
            Console.WriteLine("  y = " + curves[i].Expr + "  [" + ColorName(curves[i].ColorIndex) + "]");
        if (curves.Count == 0) Console.WriteLine("  (none)");
        Console.WriteLine("Remembered definitions: " + session.Count + (session.Count > 0 ? "  (type 'forget' to clear)" : ""));
        Console.WriteLine("Zoom level: " + highVal.ToString(CultureInfo.InvariantCulture));
        Console.WriteLine("Translation: dx=" + dx.ToString(CultureInfo.InvariantCulture) + " dy=" + dy.ToString(CultureInfo.InvariantCulture));
    }

    static string ColorName(int i)
    {
        switch (i % 7)
        {
            case 0: return "white";
            case 1: return "red";
            case 2: return "green";
            case 3: return "yellow";
            case 4: return "blue";
            case 5: return "purple";
            default: return "cyan";
        }
    }

    static void HandlePlot(string expr)
    {
        if (expr.Length == 0) { Console.WriteLine("Usage: y = <expression in x>"); return; }
        var c = new Curve { Expr = expr, ColorIndex = curves.Count };
        curves.Add(c);
        bool firstCurve = !graphMode;
        graphMode = true;
        Redraw();
        if (firstCurve)
            Console.WriteLine("Now you can use 'zoom <n>', 'translate <dx> <dy>', 'reset', 'status', 'clear'.");
    }

    // one-off scalar evaluation for anything that isn't a gbc command,
    // e.g. typing "fact(6)" behaves just like it would in sbc
    static void HandleEvalOnce(string expr)
    {
        var lines = new List<string>(session);
        lines.Add("print \"@@\\n\"");   // everything before this is replay output
        lines.Add(expr);
        lines.Add("quit");
        string output = RunSbcBatch(lines, captureOutput: true);
        int mark = output.IndexOf("@@");
        if (mark >= 0)
        {
            int nlAt = output.IndexOf('\n', mark);
            output = nlAt >= 0 ? output.Substring(nlAt + 1) : "";
        }
        Console.Write(output);
        if (lastStderr.Trim().Length == 0 && IsStateful(expr)) session.Add(expr);
        // bc's runtime/syntax errors arrive on stderr; show them instead of
        // swallowing them (plot redraws still ignore stderr - bad samples
        // just become gaps)
        if (lastStderr.Trim().Length > 0) Console.Write(lastStderr);
    }

    // --- sampling / rendering ---

    static void Redraw()
    {
        int cols, rows;
        GetGridSize(out cols, out rows);

        // Reverted: an attempted aspect-ratio correction here (deriving
        // the y half-range from highVal * (rows-1)/(cols-1) * CharAspect,
        // CharAspect=2.0 as an assumed terminal character height:width
        // ratio) made real-terminal rendering visibly worse, not better -
        // the assumed 2.0 constant apparently doesn't hold for the
        // terminal it was tested in. Back to equal numeric x/y range
        // until this can be tuned against an actual terminal rather than
        // guessed. See GBC_PLAN.md / README.md "Aspect-ratio correction"
        // for the attempted fix and why it was reverted.
        double xmin = -highVal + dx, xmax = highVal + dx;
        double ymin = -highVal + dy, ymax = highVal + dy;

        // build one combined batch script for every curve's samples
        var script = new List<string>(session);
        script.Add("print \"|\\n\"");   // first marker: ends the replayed lines
        script.Add("scale=10");
        foreach (var c in curves)
        {
            for (int i = 0; i < cols; i++)
            {
                double xi = xmin + i * (xmax - xmin) / (cols - 1);
                script.Add("x=" + xi.ToString("F10", CultureInfo.InvariantCulture));
                script.Add(c.Expr);
                script.Add("print \"|\\n\"");
            }
        }
        script.Add("quit");

        string raw = RunSbcBatch(script, captureOutput: true);
        double[][] samples = ParseMarkedSamples(raw, curves.Count, cols);

        RenderGrid(cols, rows, xmin, xmax, ymin, ymax, samples);
    }

    static void GetGridSize(out int cols, out int rows)
    {
        cols = 61;
        rows = 21;
        try
        {
            int w = Console.WindowWidth - 2;
            int h = Console.WindowHeight - 8; // leave room for prompt/help text above
            if (w >= 21 && w <= 200) cols = w | 1;   // force odd, so there's a true center column
            if (h >= 11 && h <= 80) rows = h | 1;    // force odd, so there's a true center row
        }
        catch { /* stdout/console not a real console (e.g. redirected) - keep defaults */ }
    }

    // stderr text of the most recent RunSbcBatch call
    static string lastStderr = "";

    // runs bc script through sbc.exe non-interactively; when captureOutput is
    // true, stdout is captured and returned instead of going to the console
    static string RunSbcBatch(List<string> scriptLines, bool captureOutput)
    {
        var psi = new ProcessStartInfo
        {
            FileName = sbcExePath,
            Arguments = "-q",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = captureOutput,
            RedirectStandardError = true,
        };
        // never let bc wrap long numbers with "\" + newline: the sample
        // parser expects exactly one number per line
        psi.EnvironmentVariables["BC_LINE_LENGTH"] = "0";

        using (var p = Process.Start(psi))
        {
            // drain stderr on its own thread: reading stdout to the end and
            // stderr afterwards can deadlock once the stderr pipe fills up
            // (e.g. one runtime error per sample on a bad expression)
            var err = new StringBuilder();
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); };
            p.BeginErrorReadLine();

            p.StandardInput.NewLine = "\n";
            foreach (var l in scriptLines) p.StandardInput.WriteLine(l);
            p.StandardInput.Close();

            string stdout = captureOutput ? p.StandardOutput.ReadToEnd() : null;
            p.WaitForExit();
            lock (err) lastStderr = err.ToString();
            return stdout;
        }
    }

    // splits sbc's batched stdout on "|" marker lines; each of the
    // curveCount*pointsPerCurve slots gets its value, or NaN if that
    // point's bc statement errored (see GBC_PLAN.md for why this scheme
    // is safe against a single bad sample aborting the whole batch)
    static double[][] ParseMarkedSamples(string raw, int curveCount, int pointsPerCurve)
    {
        var flat = new List<double>();
        double? pending = null;
        var lines = raw.Split('\n');
        foreach (var rawLine in lines)
        {
            string l = rawLine.TrimEnd('\r');
            if (l.Length == 0) continue;
            if (l == "|")
            {
                flat.Add(pending ?? double.NaN);
                pending = null;
            }
            else
            {
                double v;
                if (double.TryParse(l, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                    pending = v;
            }
        }

        flat.RemoveAt(0); // marker that ended the replayed session lines
        var result = new double[curveCount][];
        for (int c = 0; c < curveCount; c++)
        {
            result[c] = new double[pointsPerCurve];
            for (int i = 0; i < pointsPerCurve; i++)
            {
                int idx = c * pointsPerCurve + i;
                result[c][i] = idx < flat.Count ? flat[idx] : double.NaN;
            }
        }
        return result;
    }

    static void RenderGrid(int cols, int rows, double xmin, double xmax, double ymin, double ymax, double[][] samples)
    {
        var chars = new char[rows, cols];
        var colorIdx = new int[rows, cols]; // -1 = no color (axis/blank)
        double xInc = (xmax - xmin) / (cols - 1);
        double yInc = (ymax - ymin) / (rows - 1);

        for (int r = 0; r < rows; r++)
        {
            double y = ymax - r * yInc;
            bool nearY = Math.Abs(y) < yInc / 2.0;
            for (int cIdx = 0; cIdx < cols; cIdx++)
            {
                double x = xmin + cIdx * xInc;
                bool nearX = Math.Abs(x) < xInc / 2.0;
                chars[r, cIdx] = nearX && nearY ? '+' : nearX ? '|' : nearY ? '-' : ' ';
                colorIdx[r, cIdx] = -1;
            }
        }

        for (int c = 0; c < curves.Count; c++)
        {
            for (int i = 0; i < cols; i++)
            {
                double yv = samples[c][i];
                if (double.IsNaN(yv) || double.IsInfinity(yv)) continue;
                int row = (int)Math.Round((ymax - yv) / yInc);
                if (row < 0 || row >= rows) continue; // off the top/bottom of the view
                chars[row, i] = '*';
                colorIdx[row, i] = curves[c].ColorIndex;
            }
        }

        var sb = new StringBuilder();
        for (int r = 0; r < rows; r++)
        {
            for (int cIdx = 0; cIdx < cols; cIdx++)
            {
                int ci = colorIdx[r, cIdx];
                if (ci >= 0) sb.Append(Colors[ci % Colors.Length]).Append(chars[r, cIdx]).Append(Reset);
                else sb.Append(chars[r, cIdx]);
            }
            sb.Append('\n');
        }
        Console.Write(sb.ToString());
    }
}
