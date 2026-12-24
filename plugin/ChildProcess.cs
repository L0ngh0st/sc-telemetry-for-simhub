// Starts a program that gets none of SimHub's handles: used for the bridge.
// Why not Process.Start: on .NET Framework, with UseShellExecute = false, it always asks Windows to pass the new
// program every handle that can be passed, and .NET Framework's sockets can be. So the bridge held SimHub's UDP ports
// too: the plugin's 127.0.0.1:61710 and SimHub's own 61711. While SimHub runs nobody notices. When SimHub ends without
// closing (a crash, or ended from Task Manager), the bridge lives on and keeps both ports, and the next SimHub
// cannot use them ("Another application is (or was) already using UDP port 61711").
// Why not UseShellExecute = true: Windows' shell then checks the file the way Explorer does, and a bridge downloaded
// from the internet can show a security prompt each time SimHub starts. CreateProcess, used here, never did.
// No SimHub here: tested in plugin.Tests.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace StarCitizenTelemetry
{
    /// A program we started, now or before a crash. Waiting on it waits for it to end; disposing it lets go of it,
    /// and does not stop it.
    sealed class ChildProcess : WaitHandle
    {
        /// Windows' number for the program, as Task Manager shows it.
        public readonly int Id;

        /// When it started, in Windows' own count (100 ns steps); 0 when Windows does not say.
        /// Windows reuses numbers, so only the number and this time together name one program for good.
        public readonly long StartedAt;

        ChildProcess(IntPtr process, int id)
        {
            // Owned: disposing closes our handle on the program.
            SafeWaitHandle = new SafeWaitHandle(process, true);
            Id = id;
            long started, ended, kernel, user;
            StartedAt = GetProcessTimes(process, out started, out ended, out kernel, out user) ? started : 0;
        }

        /// True once the program has ended.
        public bool HasExited { get { return WaitOne(0); } }

        /// Waits up to this long for the program to end. True when it did.
        public bool WaitForExit(int milliseconds) { return WaitOne(milliseconds); }

        /// Starts exe with these arguments, in this folder, passing it none of our handles.
        /// Throws Win32Exception when Windows cannot start it, as Process.Start does.
        public static ChildProcess Start(string exe, string arguments, string workingDirectory)
        {
            // The program's own path comes first on its command line, in quotes in case it holds a space.
            var commandLine = new StringBuilder("\"" + exe + "\"");
            // Then its arguments, if any.
            if (!string.IsNullOrEmpty(arguments)) commandLine.Append(' ').Append(arguments);
            // Windows reads only the size of this one: everything else is left as Windows' defaults.
            var startup = new StartupInfo { cb = Marshal.SizeOf(typeof(StartupInfo)) };
            // No folder given: ours, as Process.Start does. Windows refuses an empty one.
            if (string.IsNullOrEmpty(workingDirectory)) workingDirectory = null;
            ProcessInformation started;
            // exe is also given apart, so Windows runs that file and never searches for one with a similar name.
            // inheritHandles false is the fix. Flags 0 and no environment: the same as Process.Start gave the bridge.
            if (!CreateProcessW(exe, commandLine, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero,
                    workingDirectory, ref startup, out started))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            // The handle on its first thread is not needed: only the one on the program is kept.
            CloseHandle(started.hThread);
            return new ChildProcess(started.hProcess, started.dwProcessId);
        }

        /// Takes hold of a program that already runs. Null unless the one with this number started at exactly this time.
        public static ChildProcess Open(int id, long startedAt)
        {
            // Nothing was noted: nothing to look for.
            if (id == 0 || startedAt == 0) return null;
            // Only the rights to wait for it and to read its start time.
            IntPtr process = OpenProcess(Synchronize | QueryLimitedInformation, false, id);
            if (process == IntPtr.Zero) return null;
            var found = new ChildProcess(process, id);
            if (found.StartedAt == startedAt && !found.HasExited) return found;
            // Another program that got the same number, or one that has just ended.
            found.Dispose();
            return null;
        }

        const int Synchronize = 0x00100000, QueryLimitedInformation = 0x1000;

        // Windows' own description of how to start a program, field by field (STARTUPINFOW).
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct StartupInfo
        {
            public int cb;
            public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        // What Windows hands back: a handle on the program and on its first thread, and their numbers.
        [StructLayout(LayoutKind.Sequential)]
        struct ProcessInformation
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern bool CreateProcessW(string applicationName, StringBuilder commandLine,
            IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, int creationFlags,
            IntPtr environment, string currentDirectory, ref StartupInfo startupInfo,
            out ProcessInformation processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int access, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetProcessTimes(IntPtr process, out long started, out long ended, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);
    }
}
