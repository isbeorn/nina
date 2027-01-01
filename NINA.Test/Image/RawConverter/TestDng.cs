#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace NINA.Test.Image.RawConverter {

    /// <summary>
    /// The smallest uncompressed Bayer DNG that LibRaw opens, with the maker notes of a camera
    /// </summary>
    internal static class TestDng {
        public const int Width = 64;
        public const int Height = 48;

        // From the start of the file. Offsets inside of maker notes count from there too
        private const int MakerNotesOffset = 300;
        private const int PixelOffset = 1024;

        private const ushort Bytes = 1;
        private const ushort Ascii = 2;
        private const ushort Shorts = 3;
        private const ushort Longs = 4;
        private const ushort SignedBytes = 6;
        private const ushort Undefined = 7;

        /// <param name="temperature">Null when the camera did not store it</param>
        public static byte[] CreateCanon(int? temperature = null) {
            var shotInfo = new ushort[34];
            shotInfo[0] = (ushort)(shotInfo.Length * sizeof(ushort));
            shotInfo[12] = (ushort)(temperature + 128 ?? 0);

            byte[] directory = CreateDirectory((4, Shorts, shotInfo.Length, MakerNotesOffset + 18));
            return Create("Canon", "Canon EOS 60D", [.. directory, .. MemoryMarshal.AsBytes<ushort>(shotInfo)]);
        }

        public static byte[] CreatePentax(sbyte temperature) {
            byte[] directory = CreateDirectory((0x47, SignedBytes, 1, (byte)temperature));
            return Create("PENTAX", "PENTAX K-5", [.. "AOC\0II"u8, .. directory]);
        }

        public static byte[] CreateSony(sbyte temperature) {
            // The first value tells that the second one is valid
            var temperatures = new byte[32];
            temperatures[4] = 50;
            temperatures[5] = (byte)temperature;

            byte[] signature = [.. "SONY DSC \0\0\0"u8];
            byte[] directory = CreateDirectory(
                (0x9403, Undefined, temperatures.Length, MakerNotesOffset + signature.Length + 30),
                (0xB001, Shorts, 1, 306));
            return Create("SONY", "ILCE-7", [.. signature, .. directory, .. temperatures.Select(Encipher)]);
        }

        /// <summary>
        /// Sony enciphers some of its maker notes with the cube of the value modulo 249
        /// </summary>
        private static byte Encipher(byte value) {
            return value < 249 ? (byte)(value * value * value % 249) : value;
        }

        private static byte[] Create(string make, string model, byte[] makerNotes) {
            const int makeOffset = 208;
            const int modelOffset = 240;
            const int exifOffset = 280;

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            void WriteAt(int offset, ReadOnlySpan<byte> bytes) {
                stream.Position = offset;
                writer.Write(bytes);
            }

            WriteAt(0, "II*\0\x08\0\0\0"u8);
            WriteAt(8, CreateDirectory(
                (254, Longs, 1, 0),
                (256, Longs, 1, Width),
                (257, Longs, 1, Height),
                (258, Shorts, 1, 16),
                (259, Shorts, 1, 1),
                (262, Shorts, 1, 32803),
                (271, Ascii, make.Length + 1, makeOffset),
                (272, Ascii, model.Length + 1, modelOffset),
                (273, Longs, 1, PixelOffset),
                (277, Shorts, 1, 1),
                (278, Longs, 1, Height),
                (279, Longs, 1, Width * Height * sizeof(ushort)),
                (33421, Shorts, 2, 2 | (2 << 16)),
                (33422, Bytes, 4, BitConverter.ToInt32([0, 1, 1, 2])),
                (34665, Longs, 1, exifOffset),
                (50706, Bytes, 4, BitConverter.ToInt32([1, 4, 0, 0]))));
            WriteAt(makeOffset, Encoding.ASCII.GetBytes(make + '\0'));
            WriteAt(modelOffset, Encoding.ASCII.GetBytes(model + '\0'));
            WriteAt(exifOffset, CreateDirectory((37500, Undefined, makerNotes.Length, MakerNotesOffset)));
            WriteAt(MakerNotesOffset, makerNotes);

            stream.Position = PixelOffset;
            for (int i = 0; i < Width * Height; i++) {
                writer.Write((ushort)(i % 4000));
            }

            writer.Flush();
            return stream.ToArray();
        }

        private static byte[] CreateDirectory(params (ushort Tag, ushort Type, int Count, int Value)[] entries) {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            writer.Write((ushort)entries.Length);
            foreach (var entry in entries) {
                writer.Write(entry.Tag);
                writer.Write(entry.Type);
                writer.Write(entry.Count);
                writer.Write(entry.Value);
            }

            writer.Write(0);
            writer.Flush();
            return stream.ToArray();
        }
    }
}
