using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

class Sbc
{
    // Matches bc-illegal scientific notation like 1e9, 6.022e23, 1.5e-3, .5e2
    // Deliberately lowercase 'e' only: uppercase E is a legal hex digit in bc
    // when ibase > 14, so leaving it alone avoids breaking that use.
    // Uses lookbehind/lookahead instead of \b: \b would refuse to match a
    // bare ".5e2" at the start of a line, since \b requires a \w char on one
    // side and '.' isn't one.
    // The first alternative swallows "string literals" whole so numbers
    // inside print "..." are left untouched.
    static readonly Regex SciNotation = new Regex(
        "\"[^\"]*\"|(?<![\\w.])(\\d+\\.\\d+|\\.\\d+|\\d+)e([+-]?\\d+)(?!\\w)");

    static string RewriteSci(string line)
    {
        return SciNotation.Replace(line, m =>
            m.Groups[1].Success
                ? "(" + m.Groups[1].Value + "*10^" + m.Groups[2].Value + ")"
                : m.Value);
    }

    static bool IsWindows { get { return Path.DirectorySeparatorChar == '\\'; } }

    // Windows: the bc.exe shipped next to sbc.exe. Linux/macOS: GNU bc from
    // the SBC_BC environment variable or from PATH (bc is not bundled there).
    static string FindBc(string exeDir)
    {
        if (IsWindows) return Path.Combine(exeDir, "bc.exe");
        string fromEnv = Environment.GetEnvironmentVariable("SBC_BC");
        if (!string.IsNullOrEmpty(fromEnv)) return fromEnv;
        string path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(':'))
        {
            if (dir.Length == 0) continue;
            string cand = Path.Combine(dir, "bc");
            if (File.Exists(cand)) return cand;
        }
        return Path.Combine(exeDir, "bc"); // not found; reported by the caller
    }

    // bc 1.06 and BSD bc lack the print statement and -q handling scilib needs
    static void WarnIfNotGnuBc(string bcPath)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = bcPath, Arguments = "--version",
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(3000);
                if (o.IndexOf("GNU bc", StringComparison.OrdinalIgnoreCase) < 0)
                    Console.Error.WriteLine("sbc: warning: " + bcPath + " does not look like GNU bc (needs 1.07+; macOS: brew install bc)");
            }
        }
        catch (Exception) { }
    }

    static int Main(string[] args)
    {
        string exeDir = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".")) + Path.DirectorySeparatorChar);
        string bcPath = FindBc(exeDir);
        string libPath = Path.GetFullPath(Path.Combine(exeDir, "..", "share", "bc", "scilib.bc"));

        if (!File.Exists(bcPath))
        {
            Console.Error.WriteLine(IsWindows
                ? "sbc: cannot find bc.exe next to sbc.exe (" + bcPath + ")"
                : "sbc: cannot find GNU bc on PATH (install it: apt install bc / brew install bc, or set SBC_BC)");
            return 1;
        }
        if (!IsWindows) WarnIfNotGnuBc(bcPath);
        if (!File.Exists(libPath))
        {
            Console.Error.WriteLine("sbc: cannot find scilib.bc (" + libPath + ")");
            return 1;
        }

        string helpPath = Path.GetFullPath(Path.Combine(exeDir, "..", "share", "bc", "scilib.help.txt"));

        // sbc repurposes -l/--list as "print the scientific function cheat
        // sheet", instead of forwarding it to bc as --mathlib: sbc always
        // auto-loads the math lib + scilib.bc regardless of flags, so bc's
        // own meaning of -l is never actually needed here. Checked as a
        // startup flag here (exits immediately, like `sbc -l` from the
        // shell); the interactive loop below checks the same names again
        // as typed commands ("help" too, matching gbc), which print and
        // then keep the session going instead of exiting.
        foreach (var a in args)
        {
            if (a == "-l" || a == "--list")
            {
                if (File.Exists(helpPath))
                {
                    Console.Out.Write(File.ReadAllText(helpPath));
                    return 0;
                }
                Console.Error.WriteLine("sbc: cannot find scilib.help.txt (" + helpPath + ")");
                return 1;
            }
        }

        bool quiet = false;
        foreach (var a in args)
        {
            if (a == "-q" || a == "--quiet") { quiet = true; break; }
        }

        var sb = new StringBuilder();
        sb.Append("-l \"").Append(libPath).Append("\"");
        // always force -q onto the real bc.exe: sbc owns the startup
        // banner now (see below), so bc's own banner would just duplicate
        // it. Harmless if the user also passed -q themselves (repeated
        // flags are a no-op to bc's arg parser).
        sb.Append(" -q");
        foreach (var a in args)
        {
            sb.Append(" \"").Append(a.Replace("\"", "\\\"")).Append("\"");
        }

        // Skipped under -q/--quiet so scripted/piped use (including gbc,
        // which drives sbc.exe -q internally to sample plot points) gets
        // clean stdout with nothing to strip out.
        if (!quiet)
        {
            Console.WriteLine("bc++ sbc - scientific bc calculator (scale=20, math lib + scilib.bc loaded)");
            Console.WriteLine("Type 'help' for the function list, 'quit' to exit.");
            Console.WriteLine();
        }

        // Both stdin and stdout are redirected now (stderr stays
        // inherited). Stdout used to be left inherited too, which was
        // simpler, but it meant sbc had no way to know when bc had
        // actually finished answering a line before printing the next
        // "sbc> " prompt - the prompt reliably raced ahead of bc's output
        // (e.g. "sbc> sbc> 4" instead of "sbc> 2+2" / "4" / "sbc> "). A
        // background thread now relays bc's stdout to the console itself,
        // line by line, and the main loop waits for a brief quiet period
        // after that relay before printing the next prompt - see below.
        var psi = new ProcessStartInfo
        {
            FileName = bcPath,
            Arguments = sb.ToString(),
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        // bc wraps long numbers at 70 columns with a trailing "\"; turn that
        // off unless the caller chose a width (BC_LINE_LENGTH=0 disables it)
        if (Environment.GetEnvironmentVariable("BC_LINE_LENGTH") == null)
            psi.EnvironmentVariables["BC_LINE_LENGTH"] = "0";

        using (var p = Process.Start(psi))
        {
            // bc treats \r as an illegal character, so force \n-only line
            // endings on the pipe regardless of platform WriteLine default.
            p.StandardInput.NewLine = "\n";

            int lastOutputTick = Environment.TickCount;
            var outputDone = new ManualResetEventSlim(false);

            var relay = new Thread(() =>
            {
                string outLine;
                try
                {
                    while ((outLine = p.StandardOutput.ReadLine()) != null)
                    {
                        Console.WriteLine(outLine);
                        Interlocked.Exchange(ref lastOutputTick, Environment.TickCount);
                    }
                }
                catch (IOException) { }
                catch (ObjectDisposedException) { }
                outputDone.Set();
            });
            relay.IsBackground = true;
            relay.Start();

            const int QuietMs = 80;   // how long output must go silent before we consider bc "done"
            const int MaxWaitMs = 1500; // safety cap in case bc never goes quiet

            string line;
            while (true)
            {
                if (!quiet) Console.Write("sbc> ");
                line = Console.In.ReadLine();
                if (line == null) break;
                if (p.HasExited) break;

                string trimmed = line.Trim();
                if (trimmed == "help" || trimmed == "-l" || trimmed == "--list")
                {
                    if (File.Exists(helpPath)) Console.Out.Write(File.ReadAllText(helpPath));
                    else Console.Error.WriteLine("sbc: cannot find scilib.help.txt (" + helpPath + ")");
                    continue; // don't forward this line to bc
                }

                try
                {
                    Interlocked.Exchange(ref lastOutputTick, Environment.TickCount);
                    p.StandardInput.WriteLine(RewriteSci(line));
                    p.StandardInput.Flush();
                }
                catch (IOException)
                {
                    break; // bc's stdin pipe closed (e.g. after "quit")
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                // Only wait under a visible prompt: the whole point is
                // keeping the prompt lined up with bc's answer, so -q (no
                // prompt shown, e.g. gbc driving sbc.exe -q to sample
                // hundreds of plot points per redraw) skips the wait
                // entirely and streams through at full speed. Forgetting
                // this gate is what made gbc's plots take ~80ms *per
                // script line* to render - a real regression, not just a
                // missed optimization.
                if (!quiet)
                {
                    int waitStart = Environment.TickCount;
                    while (Environment.TickCount - Volatile.Read(ref lastOutputTick) < QuietMs
                           && Environment.TickCount - waitStart < MaxWaitMs
                           && !p.HasExited)
                    {
                        Thread.Sleep(15);
                    }
                }
                // bc exits right after processing "quit"/"exit" with no
                // further output - stop now instead of printing one more
                // dangling "sbc> " prompt for input bc can no longer read.
                if (p.HasExited) break;
            }
            try { p.StandardInput.Close(); } catch { }
            p.WaitForExit();
            outputDone.Wait(500); // let the relay thread flush any trailing output
            return p.ExitCode;
        }
    }
}
