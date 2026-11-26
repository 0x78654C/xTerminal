/*
 Class made for manage parent processes.
Made with help of Codex Astra 6
 */

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Core.SystemTools
{
    public class ProcessHelper
    {
        /// <summary>
        /// Find process parent name by child process id.
        /// </summary>
        public ProcessHelper() { }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry
        {
            public uint Size;
            public uint Usage;
            public uint ProcessId;
            public UIntPtr DefaultHeapId;
            public uint ModuleId;
            public uint ThreadCount;
            public uint ParentProcessId;
            public int BasePriority;
            public uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string ExeFile;
        }

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(
            uint flags, uint processId);

        [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern bool Process32FirstW(
            IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern bool Process32NextW(
            IntPtr snapshot, ref ProcessEntry entry);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr OpenProcess(
    uint access, bool inheritHandle, uint processId);

        [DllImport("kernel32.dll", ExactSpelling = true,
            CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageNameW(
            IntPtr process, uint flags, StringBuilder path, ref uint size);

        /// <summary>
        /// Get parrent process name.
        /// </summary>
        /// <param name="processId"></param>
        /// <returns></returns>
        public string? GetParentProcessName(int processId)
        {
            if (processId <= 0)
                return null;

            const uint TH32CS_SNAPPROCESS = 0x00000002;
            IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);

            if (snapshot == new IntPtr(-1))
                return null;

            try
            {
                var processes = new Dictionary<uint, (uint ParentId, string Name)>();

                var entry = new ProcessEntry
                {
                    Size = (uint)Marshal.SizeOf<ProcessEntry>()
                };

                if (!Process32FirstW(snapshot, ref entry))
                    return null;

                do
                {
                    processes[entry.ProcessId] =
                        (entry.ParentProcessId, entry.ExeFile);
                }
                while (Process32NextW(snapshot, ref entry));

                // Find the requested process and its parent's PID.
                if (!processes.TryGetValue((uint)processId, out var process))
                    return null;

                if (process.ParentId == 0 || process.ParentId == (uint)processId)
                    return null;

                // Look up the parent's name in the same snapshot.
                return processes.TryGetValue(process.ParentId, out var parent)
                    ? parent.Name
                    : null;
            }
            finally
            {
                CloseHandle(snapshot);
            }
        }

        /// <summary>
        /// Get parrent process id.
        /// </summary>
        /// <param name="processId"></param>
        /// <returns></returns>
        public uint? GetParentProcessId(int processId)
        {
            if (processId <= 0)
                return null;

            const uint TH32CS_SNAPPROCESS = 0x00000002;
            IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);

            if (snapshot == new IntPtr(-1))
                return null;

            try
            {
                var processes = new Dictionary<uint, (uint ParentId, string Name)>();

                var entry = new ProcessEntry
                {
                    Size = (uint)Marshal.SizeOf<ProcessEntry>()
                };

                if (!Process32FirstW(snapshot, ref entry))
                    return null;

                do
                {
                    processes[entry.ProcessId] =
                        (entry.ParentProcessId, entry.ExeFile);
                }
                while (Process32NextW(snapshot, ref entry));

                // Find the requested process and its parent's PID.
                if (!processes.TryGetValue((uint)processId, out var process))
                    return null;

                if (process.ParentId == 0 || process.ParentId == (uint)processId)
                    return null;

                // Look up the parent's name in the same snapshot.
                return process.ParentId;
            }
            finally
            {
                CloseHandle(snapshot);
            }
        }

        /// <summary>
        /// Get parrent process path by process id.
        /// </summary>
        /// <param name="processId"></param>
        /// <returns></returns>
        public string? GetProcessPath(int processId)
        {
            if (processId <= 0)
                return null;

            const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

            IntPtr handle = OpenProcess(
                PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);

            if (handle == IntPtr.Zero)
                return null;

            try
            {
                var path = new StringBuilder(32768);
                uint size = (uint)path.Capacity;

                return QueryFullProcessImageNameW(handle, 0, path, ref size)
                    ? path.ToString()
                    : null;
            }
            finally
            {
                CloseHandle(handle);
            }
        }
    }
}
