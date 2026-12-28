#region "copyright"

/*
    Copyright © 2016 - 2026 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System.Runtime.InteropServices;

namespace NINA.Benchmark.ImagePipeline {

    internal static class ProbeMeasurement {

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

        [StructLayout(LayoutKind.Sequential)]
        private struct LogicalProcessorInformation {
            public ulong ProcessorMask;
            public int Relationship;
            public ulong Reserved0;
            public ulong Reserved1;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLogicalProcessorInformation(nint buffer, ref uint length);
    }
}
