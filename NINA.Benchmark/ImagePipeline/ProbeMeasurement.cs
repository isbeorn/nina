#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;

namespace NINA.Benchmark.ImagePipeline {

    internal readonly record struct Sample(double WallMs, double CpuMs, long AllocatedBytes, int Gen0, int Gen1, int Gen2, double GcPauseMs);

    internal static class ProbeMeasurement {
        private static readonly nint ProcessHandle = GetCurrentProcess();
        private static readonly double CyclesPerMs = CalibrateCycles();

        public static async Task<(Sample Sample, object? Output)> RunAsync(ProbeStage stage, object? input) {
            var allocated = GC.GetTotalAllocatedBytes(precise: true);
            var gen0 = GC.CollectionCount(0);
            var gen1 = GC.CollectionCount(1);
            var gen2 = GC.CollectionCount(2);
            var pause = GC.GetTotalPauseDuration();
            var cycles = GetProcessCycles();
            var start = Stopwatch.GetTimestamp();

            object? output;
            try {
                output = await stage.Run(input);
            } catch (Exception ex) {
                // Failing on an input is observable behavior as well, so it is recorded instead of ending the run.
                output = ex;
            }

            var wall = Stopwatch.GetElapsedTime(start);
            cycles = GetProcessCycles() - cycles;
            var sample = new Sample(
                wall.TotalMilliseconds,
                cycles / CyclesPerMs,
                GC.GetTotalAllocatedBytes(precise: true) - allocated,
                GC.CollectionCount(0) - gen0,
                GC.CollectionCount(1) - gen1,
                GC.CollectionCount(2) - gen2,
                (GC.GetTotalPauseDuration() - pause).TotalMilliseconds);
            return (sample, output);
        }

        /// <summary>
        /// Releases garbage and finalizable native bitmaps of earlier work, so that they are not charged to the next stage.
        /// </summary>
        public static void Settle(bool releaseMemory = false) {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (releaseMemory) {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            } else {
                GC.Collect();
            }
        }

        public static (long PrivateBytes, long WorkingSet, long PeakPrivateBytes, long PeakWorkingSet) GetMemory() {
            var counters = new ProcessMemoryCounters { Size = (uint)Marshal.SizeOf<ProcessMemoryCounters>() };
            if (!K32GetProcessMemoryInfo(ProcessHandle, ref counters, counters.Size)) {
                throw new InvalidOperationException($"GetProcessMemoryInfo failed: {Marshal.GetLastWin32Error()}");
            }
            return ((long)counters.PrivateUsage, (long)counters.WorkingSetSize, (long)counters.PeakPagefileUsage, (long)counters.PeakWorkingSetSize);
        }

        /// <summary>
        /// Counts the physical cores reachable through the process affinity.
        /// </summary>
        public static int CountPhysicalCores(ulong affinity) {
            uint length = 0;
            GetLogicalProcessorInformation(0, ref length);
            var buffer = Marshal.AllocHGlobal((int)length);
            try {
                if (!GetLogicalProcessorInformation(buffer, ref length)) {
                    return -1;
                }

                var entrySize = Marshal.SizeOf<LogicalProcessorInformation>();
                var cores = 0;
                for (var offset = 0; offset < length; offset += entrySize) {
                    var entry = Marshal.PtrToStructure<LogicalProcessorInformation>(buffer + offset);
                    if (entry.Relationship == 0 && (entry.ProcessorMask & affinity) != 0) {
                        cores++;
                    }
                }
                return cores;
            } finally {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static ulong GetProcessCycles() {
            QueryProcessCycleTime(ProcessHandle, out var cycles);
            return cycles;
        }

        private static double CalibrateCycles() {
            var thread = GetCurrentThread();
            QueryThreadCycleTime(thread, out var before);
            var start = Stopwatch.GetTimestamp();
            while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < 100) {
            }
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            QueryThreadCycleTime(thread, out var after);
            return (after - before) / elapsed;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessMemoryCounters {
            public uint Size;
            public uint PageFaultCount;
            public nuint PeakWorkingSetSize;
            public nuint WorkingSetSize;
            public nuint QuotaPeakPagedPoolUsage;
            public nuint QuotaPagedPoolUsage;
            public nuint QuotaPeakNonPagedPoolUsage;
            public nuint QuotaNonPagedPoolUsage;
            public nuint PagefileUsage;
            public nuint PeakPagefileUsage;
            public nuint PrivateUsage;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LogicalProcessorInformation {
            public ulong ProcessorMask;
            public int Relationship;
            public ulong Reserved0;
            public ulong Reserved1;
        }

        [DllImport("kernel32.dll")]
        private static extern nint GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern nint GetCurrentThread();

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryProcessCycleTime(nint process, out ulong cycles);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryThreadCycleTime(nint thread, out ulong cycles);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool K32GetProcessMemoryInfo(nint process, ref ProcessMemoryCounters counters, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLogicalProcessorInformation(nint buffer, ref uint length);
    }

    /// <summary>
    /// Polls process memory while a stage runs. GDI+, WIC and cfitsio buffers are invisible to the managed counters.
    /// </summary>
    internal sealed class MemoryPeakSampler : IDisposable {
        private readonly Thread thread;
        private readonly long startPrivate;
        private readonly long startWorkingSet;
        private long peakPrivate;
        private long peakWorkingSet;
        private volatile bool stop;

        public MemoryPeakSampler() {
            (startPrivate, startWorkingSet, _, _) = ProbeMeasurement.GetMemory();
            peakPrivate = startPrivate;
            peakWorkingSet = startWorkingSet;
            thread = new Thread(Poll) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        public long PeakPrivateBytes => peakPrivate - startPrivate;

        public long PeakWorkingSetBytes => peakWorkingSet - startWorkingSet;

        public void Dispose() {
            stop = true;
            thread.Join();
        }

        private void Poll() {
            while (!stop) {
                Record();
                Thread.SpinWait(500);
                Thread.Sleep(0);
            }
            Record();
        }

        private void Record() {
            var memory = ProbeMeasurement.GetMemory();
            peakPrivate = Math.Max(peakPrivate, memory.PrivateBytes);
            peakWorkingSet = Math.Max(peakWorkingSet, memory.WorkingSet);
        }
    }

    /// <summary>
    /// Attributes large and pinned object heap allocations to stages through the runtime's allocation ticks.
    /// The runtime raises one tick per 100 KB and heap, so totals are accurate to roughly that amount.
    /// </summary>
    internal sealed class HeapAllocationListener : EventListener {
        private const EventKeywords GcKeyword = (EventKeywords)0x1;
        private const string RuntimeEventSource = "Microsoft-Windows-DotNETRuntime";

        private readonly List<(DateTime Time, uint Kind, long Bytes)> ticks = new();
        private EventSource? source;

        public void Start() {
            if (source != null) {
                EnableEvents(source, EventLevel.Verbose, GcKeyword);
            }
        }

        public void Stop() {
            // Native runtime events reach the listener through a polling dispatcher thread.
            Thread.Sleep(500);
            if (source != null) {
                DisableEvents(source);
            }
        }

        public (long Loh, long Poh) GetBytes(DateTime startUtc, DateTime endUtc) {
            lock (ticks) {
                var inRange = ticks.Where(tick => tick.Time >= startUtc && tick.Time <= endUtc).ToList();
                return (inRange.Where(tick => tick.Kind == 1).Sum(tick => tick.Bytes), inRange.Where(tick => tick.Kind == 2).Sum(tick => tick.Bytes));
            }
        }

        protected override void OnEventSourceCreated(EventSource eventSource) {
            if (eventSource.Name == RuntimeEventSource) {
                source = eventSource;
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData) {
            if (eventData.EventName?.StartsWith("GCAllocationTick", StringComparison.Ordinal) != true || eventData.Payload == null) {
                return;
            }

            var names = eventData.PayloadNames!;
            var kind = Convert.ToUInt32(eventData.Payload[names.IndexOf("AllocationKind")]);
            if (kind == 0) {
                return;
            }

            lock (ticks) {
                ticks.Add((eventData.TimeStamp.ToUniversalTime(), kind, Convert.ToInt64(eventData.Payload[names.IndexOf("AllocationAmount64")])));
            }
        }
    }
}
