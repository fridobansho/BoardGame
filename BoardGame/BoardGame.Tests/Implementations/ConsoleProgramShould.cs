namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class ConsoleProgramShould
    {
        private static string ResolveConsoleDll()
        {
            // AppContext.BaseDirectory is .../BoardGame/BoardGame.Tests/bin/<Config>/net8.0/
            var baseDir = new DirectoryInfo(AppContext.BaseDirectory);
            var config = baseDir.Parent?.Name ?? "Release";
            var tfm = baseDir.Name;
            var repoBoardGameDir = baseDir.Parent?.Parent?.Parent?.Parent?.FullName
                ?? throw new InvalidOperationException($"Could not locate BoardGame solution dir from {AppContext.BaseDirectory}");
            var dll = Path.Combine(repoBoardGameDir, "BoardGame", "bin", config, tfm, "BoardGame.dll");
            if (!File.Exists(dll))
            {
                var fallback = Path.Combine(repoBoardGameDir, "BoardGame", "bin", "Release", tfm, "BoardGame.dll");
                if (File.Exists(fallback)) return fallback;
            }
            return dll;
        }

        private static (int ExitCode, string StdOut, string StdErr) RunConsoleApp(string args, string stdinText = "")
        {
            var dll = ResolveConsoleDll();
            File.Exists(dll).ShouldBeTrue($"Expected console binary at {dll}. Build BoardGame.sln first.");

            var dotnetHost = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (string.IsNullOrWhiteSpace(dotnetHost))
            {
                dotnetHost = "dotnet";
            }

            var psi = new ProcessStartInfo
            {
                FileName = dotnetHost,
                Arguments = $"\"{dll}\" {args}",
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start console process.");
            if (!string.IsNullOrEmpty(stdinText))
            {
                proc.StandardInput.Write(stdinText);
            }
            proc.StandardInput.Close();

            var stdOutTask = proc.StandardOutput.ReadToEndAsync();
            var stdErrTask = proc.StandardError.ReadToEndAsync();
            proc.WaitForExit(15000).ShouldBeTrue($"Console process timed out for args: {args}");
            return (proc.ExitCode, stdOutTask.Result, stdErrTask.Result);
        }

        [Test]
        public void PrintHelpAndExitZero()
        {
            var (exit, stdout, stderr) = RunConsoleApp("--help");
            exit.ShouldBe(0, stderr);
            stdout.ShouldContain("Usage");
            stdout.ShouldContain("sudoku");
        }

        [Test]
        public void RunStreamModeTicTacToeDemoCleanly()
        {
            var (exit, stdout, stderr) = RunConsoleApp("--stream --game tictactoe --delay 0");
            exit.ShouldBe(0, stderr);
            stdout.ShouldNotBeNullOrWhiteSpace();
            stdout.ShouldContain("Tic-Tac-Toe");
        }

        [Test]
        public void ReturnExitCodeOneForUnknownGame()
        {
            var (exit, stdout, stderr) = RunConsoleApp("--game nonexistent_xyz");
            exit.ShouldBe(1);
            (stdout + stderr).ToLowerInvariant().ShouldContain("unknown");
        }

        [Test]
        public void ExitCleanlyOnImmediateEofInInteractiveMode()
        {
            var (exit, _, stderr) = RunConsoleApp("--interactive", stdinText: "");
            exit.ShouldBe(0, stderr);
        }
    }
}
