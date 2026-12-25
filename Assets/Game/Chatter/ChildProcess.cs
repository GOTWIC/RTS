using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Rts.Chatter
{
    /// <summary>
    /// A process that can't outlive this one, even when this one crashes or is killed. On Windows a job object sees to that,
    /// elsewhere a small shell loop that watches both.
    /// </summary>
    internal abstract class ChildProcess : IDisposable
    {
        public abstract int Id { get; }
        public abstract bool HasExited { get; }
        /// <summary>Kills the process and waits until it is gone.</summary>
        public abstract void Dispose();

        public static ChildProcess Start(string file, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment) =>
            Environment.OSVersion.Platform == PlatformID.Win32NT ? (ChildProcess)new WindowsChild(file, arguments, environment) : new UnixChild(file, arguments, environment);

        private sealed class UnixChild : ChildProcess
        {
            // The loop runs beside the server, which takes the place of the shell and so keeps its process id
            internal const string Script =
                "game=$1; shift; me=$$; (while kill -0 $game 2>/dev/null && kill -0 $me 2>/dev/null; do sleep 1; done; kill -9 $me 2>/dev/null) </dev/null >/dev/null 2>&1 & " +
                "exec nice -n 5 \"$@\" </dev/null >/dev/null 2>&1";

            private readonly Process process;

            public UnixChild(string file, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment)
            {
                var info = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(file) };
                info.ArgumentList.Add("-c");
                info.ArgumentList.Add(Script);
                info.ArgumentList.Add("sh");
                using (Process self = Process.GetCurrentProcess()) { info.ArgumentList.Add(self.Id.ToString(CultureInfo.InvariantCulture)); }
                info.ArgumentList.Add(file);
                foreach (string argument in arguments) { info.ArgumentList.Add(argument); }
                foreach (KeyValuePair<string, string> pair in environment) { info.EnvironmentVariables[pair.Key] = pair.Value; }
                // The shared libraries lie next to the program
                info.EnvironmentVariables["LD_LIBRARY_PATH"] = Path.GetDirectoryName(file);
                process = Process.Start(info);
            }

            public override int Id => process.Id;
            public override bool HasExited => process.HasExited;

            public override void Dispose()
            {
                try { if (!process.HasExited) { process.Kill(); process.WaitForExit(3000); } }
                catch (Exception e) when (e is InvalidOperationException || e is Win32Exception) { }
                process.Dispose();
            }
        }

        // CreateProcess by hand: the process has to be in the job before it runs, and Unity's IL2CPP has no Process class
        private sealed class WindowsChild : ChildProcess
        {
            private const uint CreateSuspended = 0x4, NoWindow = 0x08000000, UnicodeEnvironment = 0x400, BelowNormal = 0x4000;
            private const uint KillOnJobClose = 0x2000, WaitTimeout = 0x102;

            private IntPtr job, process;
            private readonly int id;
            private readonly object gate = new object();

            public WindowsChild(string file, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment)
            {
                job = CreateJobObjectW(IntPtr.Zero, null);
                if (job == IntPtr.Zero) { throw new Win32Exception(); }
                var limits = new ExtendedLimits();
                limits.Basic.LimitFlags = KillOnJobClose;
                if (!SetInformationJobObject(job, 9, ref limits, (uint)Marshal.SizeOf<ExtendedLimits>())) { Fail(); }

                var command = new StringBuilder(Quote(file));
                foreach (string argument in arguments) { command.Append(' ').Append(Quote(argument)); }
                IntPtr block = Marshal.StringToHGlobalUni(Environment(environment));
                var startup = new StartupInfo { Size = (uint)Marshal.SizeOf<StartupInfo>() };
                try
                {
                    if (!CreateProcessW(file, command, IntPtr.Zero, IntPtr.Zero, false, CreateSuspended | NoWindow | UnicodeEnvironment | BelowNormal, block,
                            Path.GetDirectoryName(file), ref startup, out ProcessInfo info)) { Fail(); }
                    process = info.Process;
                    id = (int)info.ProcessId;
                    bool safe = AssignProcessToJobObject(job, process);
                    int error = Marshal.GetLastWin32Error();
                    if (safe) { ResumeThread(info.Thread); } else { TerminateProcess(process, 1); }
                    CloseHandle(info.Thread);
                    if (!safe) { Close(); throw new Win32Exception(error); }
                }
                finally { Marshal.FreeHGlobal(block); }
            }

            private void Fail()
            {
                var error = new Win32Exception();
                Close();
                throw error;
            }

            public override int Id => id;

            public override bool HasExited { get { lock (gate) { return process == IntPtr.Zero || WaitForSingleObject(process, 0) != WaitTimeout; } } }

            public override void Dispose()
            {
                lock (gate)
                {
                    if (process == IntPtr.Zero) { return; }
                    TerminateJobObject(job, 1);
                    WaitForSingleObject(process, 3000);
                    Close();
                }
                GC.SuppressFinalize(this);
            }

            ~WindowsChild() { Close(); }

            private void Close()
            {
                if (process != IntPtr.Zero) { CloseHandle(process); process = IntPtr.Zero; }
                // Closing the last handle of the job ends everything in it
                if (job != IntPtr.Zero) { CloseHandle(job); job = IntPtr.Zero; }
            }

            private static string Environment(IReadOnlyDictionary<string, string> extra)
            {
                var all = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (DictionaryEntry pair in System.Environment.GetEnvironmentVariables()) { all[(string)pair.Key] = (string)pair.Value; }
                foreach (KeyValuePair<string, string> pair in extra) { all[pair.Key] = pair.Value; }
                var block = new StringBuilder();
                foreach (KeyValuePair<string, string> pair in all) { block.Append(pair.Key).Append('=').Append(pair.Value).Append('\0'); }
                return block.Append('\0').ToString();
            }

            /// <summary>The way Windows programs take their command line apart.</summary>
            private static string Quote(string argument)
            {
                if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) { return argument; }
                var result = new StringBuilder("\"");
                int slashes = 0;
                foreach (char c in argument)
                {
                    if (c == '\\') { slashes++; continue; }
                    result.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
                    slashes = 0;
                }
                return result.Append('\\', slashes * 2).Append('"').ToString();
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct StartupInfo
            {
                public uint Size;
                public string Reserved, Desktop, Title;
                public uint X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
                public ushort ShowWindow, Reserved2Size;
                public IntPtr Reserved2, Input, Output, Error;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct ProcessInfo { public IntPtr Process, Thread; public uint ProcessId, ThreadId; }

            [StructLayout(LayoutKind.Sequential)]
            private struct BasicLimits
            {
                public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
                public uint LimitFlags;
                public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
                public uint ActiveProcessLimit;
                public UIntPtr Affinity;
                public uint PriorityClass, SchedulingClass;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct ExtendedLimits
            {
                public BasicLimits Basic;
                public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
                public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
            }

            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern IntPtr CreateJobObjectW(IntPtr attributes, string name);
            [DllImport("kernel32", SetLastError = true)]
            private static extern bool SetInformationJobObject(IntPtr job, int kind, ref ExtendedLimits limits, uint size);
            [DllImport("kernel32", SetLastError = true)]
            private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
            [DllImport("kernel32")]
            private static extern bool TerminateJobObject(IntPtr job, uint code);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern bool CreateProcessW(string file, StringBuilder command, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags,
                IntPtr environment, string directory, ref StartupInfo startup, out ProcessInfo info);
            [DllImport("kernel32")]
            private static extern uint ResumeThread(IntPtr thread);
            [DllImport("kernel32")]
            private static extern bool TerminateProcess(IntPtr process, uint code);
            [DllImport("kernel32")]
            private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
            [DllImport("kernel32")]
            private static extern bool CloseHandle(IntPtr handle);
        }
    }
}
