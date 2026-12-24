using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Core.SystemTools
{
    public sealed partial class ProcessListingUI
    {
        private double?[] _coreUsage = Array.Empty<double?>();
        private int _logicalProcessors;
        private int _corePage;
        private int _corePages = 1;

        private readonly record struct CpuCore(ushort Group, ulong Mask);

        // SYSTEM_PROCESSOR_PERFORMANCE_INFORMATION has three time counters
        // followed by two reserved LARGE_INTEGERs and a padded ULONG.
        [StructLayout(LayoutKind.Sequential, Size = 48)]
        private struct ProcessorTimes
        {
            public long Idle, Kernel, User;
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetLogicalProcessorInformationEx(int relationship,
            [Out] byte[] buffer, ref int length);

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformationEx(int informationClass,
            in ushort group, int groupSize, [Out] ProcessorTimes[] buffer, int length, out int returned);

        private static CpuCore[] ReadCpuCores()
        {
            const int relationProcessorCore = 0;
            int length = 0;
            GetLogicalProcessorInformationEx(relationProcessorCore, null, ref length);
            if (length <= 0) return Array.Empty<CpuCore>();
            var buffer = new byte[length];
            if (!GetLogicalProcessorInformationEx(relationProcessorCore, buffer, ref length))
                return Array.Empty<CpuCore>();

            var cores = new List<CpuCore>();
            // Each variable-length core record has an 8-byte header and a
            // 24-byte PROCESSOR_RELATIONSHIP prefix before its GROUP_AFFINITY.
            const int affinityOffset = 8 + 24;
            for (int offset = 0; offset < length;)
            {
                var record = buffer.AsSpan(offset, length - offset);
                int minimumSize = affinityOffset + IntPtr.Size + sizeof(ushort);
                if (record.Length < minimumSize) return Array.Empty<CpuCore>();
                int size = BitConverter.ToInt32(record[4..]);
                if (size < minimumSize || size > record.Length) return Array.Empty<CpuCore>();
                ulong mask = MemoryMarshal.Read<nuint>(record[affinityOffset..]);
                ushort group = BitConverter.ToUInt16(record[(affinityOffset + IntPtr.Size)..]);
                cores.Add(new CpuCore(group, mask));
                offset += size;
            }
            return cores.OrderBy(c => c.Group).ThenBy(c => BitOperations.TrailingZeroCount(c.Mask)).ToArray();
        }

        private static ProcessorTimes[] ReadCoreTimes(CpuCore[] cores, int count)
        {
            const int systemProcessorPerformanceInformation = 8;
            var times = new ProcessorTimes[count];
            // Keep individual thread counters after the physical core totals.
            int thread = cores.Length;
            var processors = new ProcessorTimes[64];
            int stride = Marshal.SizeOf<ProcessorTimes>();
            ushort group = ushort.MaxValue;
            int bytes = 0;
            for (int i = 0; i < cores.Length; i++)
            {
                // Read all logical processors in each group in one call. A
                // physical core can have a different sibling count from its peers.
                if (cores[i].Group != group)
                {
                    group = cores[i].Group;
                    if (NtQuerySystemInformationEx(systemProcessorPerformanceInformation, in group, sizeof(ushort),
                        processors, processors.Length * stride, out bytes) != 0)
                        return null;
                }
                for (ulong mask = cores[i].Mask; mask != 0; mask &= mask - 1)
                {
                    int index = BitOperations.TrailingZeroCount(mask);
                    if (index >= bytes / stride) return null;
                    times[thread++] = processors[index];
                    times[i].Idle += processors[index].Idle;
                    times[i].Kernel += processors[index].Kernel;
                    times[i].User += processors[index].User;
                }
            }
            return times;
        }

        private static double?[] SampleCores(CpuCore[] cores, ref ProcessorTimes[] previous)
        {
            var usage = new double?[cores.Length + cores.Sum(c => BitOperations.PopCount(c.Mask))];
            ProcessorTimes[] current;
            try { current = ReadCoreTimes(cores, usage.Length); }
            catch (EntryPointNotFoundException) { return usage; }
            if (current != null && previous != null)
            {
                for (int i = 0; i < usage.Length; i++)
                {
                    if (TryCalculateSystemCpu(previous[i].Idle, previous[i].Kernel, previous[i].User,
                        current[i].Idle, current[i].Kernel, current[i].User, out double load))
                        usage[i] = load;
                }
            }
            previous = current;
            return usage;
        }

        private string CoreSummary(int count, int logicalProcessors, bool compact = false)
        {
            if (count == 0) return string.Empty;
            if (compact)
                return $"  {count}C/{logicalProcessors}T" + (_corePages > 1 ? "  F6 ›" : "");

            string cores = count == 1 ? "1 core" : $"{count} cores";
            string threads = logicalProcessors == 1 ? "1 thread" : $"{logicalProcessors} threads";
            return $"  ·  {cores} / {threads}" + (_corePages > 1 ? "  F6 next" : "");
        }

        private static (int Rows, int Columns, int Pages) CoreLayout(int width, int height, int count)
        {
            if (count == 0) return (1, 1, 1);
            int digits = (count - 1).ToString().Length;
            // Limit the panel to about a third of the process area. Drop the
            // bars before paging so small windows can still show every load.
            int maxRows = Math.Max(1, (height - 8) / 3);
            int columns = (width - 1) / (17 + digits);
            if (columns * maxRows < count) columns = (width - 1) / (8 + digits);
            int rows = Math.Min(maxRows, (count + columns - 1) / columns);
            columns = Math.Min(columns, (count + rows - 1) / rows);
            int capacity = rows * columns;
            return (rows, columns, (count + capacity - 1) / capacity);
        }

        private void DrawCoreUsage(int width, double?[] usage, int physicalCount, (int Rows, int Columns, int Pages) layout)
        {
            int digits = Math.Max(0, usage.Length - 1).ToString().Length;
            int cellWidth = (width - 1) / layout.Columns;
            int barWidth = cellWidth - (13 + digits);
            int index = _corePage * layout.Rows * layout.Columns;
            for (int row = 0; row < layout.Rows; row++)
            {
                _fb.Append(At(0, 2 + row)).Append(BgReset);
                for (int column = 0; column < layout.Columns && index < usage.Length; column++, index++)
                {
                    double? load = usage[index];
                    bool logical = index >= physicalCount;
                    string number = (logical ? index - physicalCount : index).ToString();
                    _fb.Append(B(BG_TOPBAR)).Append(F(FG_DIM));
                    if (barWidth >= 4)
                    {
                        _fb.Append(logical ? "  Thr  " : "  Core ").Append(number.PadRight(digits)).Append(' ')
                           .Append(SparkBar(load ?? 0, barWidth, BG_TOPBAR));
                    }
                    else
                    {
                        _fb.Append(logical ? "  T" : "  C").Append(number.PadRight(cellWidth - 8));
                    }
                    _fb.Append(F(load.HasValue ? LoadColour(load.Value) : FG_DIM)).Append(' ')
                       .Append(load.HasValue ? load.Value.ToString("0").PadLeft(3) + "%" : "   —");
                }
                _fb.Append(R).Append(EOL);
            }
        }
    }
}
