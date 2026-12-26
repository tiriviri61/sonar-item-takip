using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Sonar
{
    // Build with Style.cs, Setup.cs, /main:Sonar.UpgradeTests and the new
    // executable embedded as Tracker. Pass the released 0.9 and 0.10 EXEs,
    // optionally followed by 0.11, 0.12, 0.13, 0.14 and 0.15. Inputs are never launched.
    internal static class UpgradeTests
    {
        static int checks;

        static void Verify(bool success, string label)
        {
            if (!success) throw new Exception(label);
            checks++;
        }

        static void Reject(Action operation, string label)
        {
            try { operation(); }
            catch (IOException) { checks++; return; }
            throw new Exception("Unexpectedly allowed " + label);
        }

        static void Test(string root, string fixture, string version, string other)
        {
            string folder = Path.Combine(root, version);
            Directory.CreateDirectory(folder);
            string target = Package.Exe(folder);
            string sentinel = Path.Combine(folder, "user.txt");
            File.WriteAllText(sentinel, "unchanged");
            byte[] original = File.ReadAllBytes(fixture);
            Verify(Package.Inspect(folder) == Package.State.Missing, "Empty folder");
            Reject(() => Package.Upgrade(folder, version), "upgrade without an existing exe");
            File.Copy(fixture, target);
            string detected;
            Verify(Package.Inspect(folder, out detected) == Package.State.Previous &&
                detected == version, "Incorrect release fixture for " + version);
            Reject(() => Package.Install(folder, null), "implicit upgrade");
            Reject(() => Package.Remove(folder, null), "uninstall previous version");
            Reject(() => Package.Upgrade(folder, other), "version change after user confirmation");
            using (File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read))
                Reject(() => Package.Upgrade(folder, version), "replacement of a locked file");
            Verify(File.ReadAllBytes(target).SequenceEqual(original), "Locked original changed");

            // Force post-replacement verification to fail without shipping a test hook.
            string staged = Path.Combine(folder, "invalid.tmp");
            File.WriteAllText(staged, "bad candidate");
            bool failed = false;
            try
            {
                typeof(Package).GetMethod("Swap", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] {folder, staged, version});
            }
            catch (TargetInvocationException error) { failed = error.InnerException is IOException; }
            Verify(failed && File.ReadAllBytes(target).SequenceEqual(original), "Rollback lost original");
            Verify(File.ReadAllText(Directory.GetFiles(folder, "*.recovery").Single()) ==
                "bad candidate", "Unrecognized data was not preserved");

            Package.Upgrade(folder, version);
            Verify(Package.Inspect(folder) == Package.State.Current &&
                File.ReadAllBytes(target).SequenceEqual(Package.Bytes()), "New payload mismatch");
            Reject(() => Package.Upgrade(folder, version), "second upgrade");
            Verify(Package.Install(folder, null) && Package.Match(folder), "Reinstallation failed");
            Verify(!Directory.GetFiles(folder, "*.bak").Any() &&
                !Directory.GetFiles(folder, "*.tmp").Any(), "Stale update files");
            Package.Remove(folder, null);
            Verify(!File.Exists(target) && File.ReadAllText(sentinel) == "unchanged", "Uninstall failed");
            Verify(Package.Install(folder, null) && Package.Match(folder), "Fresh install failed");
            Package.Remove(folder, null);

            original[1024] ^= 1;
            File.WriteAllBytes(target, original);
            Verify(Package.Inspect(folder) == Package.State.Blocked, "Single-byte edit not detected");
            Reject(() => Package.Upgrade(folder, version), "upgrade of altered file");
            Reject(() => Package.Install(folder, null), "overwrite of altered file");
            Reject(() => Package.Remove(folder, null), "removal of altered file");
            Verify(File.ReadAllBytes(target).SequenceEqual(original) &&
                File.ReadAllText(sentinel) == "unchanged", "Foreign data changed");
            Console.WriteLine("{0} -> {1} passed, including rollback and file preservation.", version, Package.Release);
        }

        static int Main(string[] args)
        {
            try
            {
                if (args.Length < 2 || args.Length > 7)
                    throw new ArgumentException("Usage: UpgradeTests.exe <0.9 exe> <0.10 exe> [0.11 exe] [0.12 exe] [0.13 exe] [0.14 exe] [0.15 exe]");
                string build = Path.GetFullPath("build");
                if (!Directory.Exists(build) || (File.GetAttributes(build) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Run from the project directory with a local build folder.");
                string root = Path.Combine(build, "upgrade-tests-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                Test(root, args[0], "0.9", "0.10");
                Test(root, args[1], "0.10", "0.9");
                if (args.Length >= 3) Test(root, args[2], "0.11", "0.10");
                if (args.Length >= 4) Test(root, args[3], "0.12", "0.11");
                if (args.Length >= 5) Test(root, args[4], "0.13", "0.12");
                if (args.Length >= 6) Test(root, args[5], "0.14", "0.13");
                if (args.Length >= 7) Test(root, args[6], "0.15", "0.14");
                Console.WriteLine("{0} upgrade checks passed.", checks);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }
    }
}
