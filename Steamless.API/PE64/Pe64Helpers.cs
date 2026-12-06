/**
 * Steamless - Copyright (c) 2015 - 2024 atom0s [atom0s@live.com]
 *
 * This work is licensed under the Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 International License.
 * To view a copy of this license, visit http://creativecommons.org/licenses/by-nc-nd/4.0/ or send a letter to
 * Creative Commons, PO Box 1866, Mountain View, CA 94042, USA.
 *
 * By using Steamless, you agree to the above license and its terms.
 *
 *      Attribution - You must give appropriate credit, provide a link to the license and indicate if changes were
 *                    made. You must do so in any reasonable manner, but not in any way that suggests the licensor
 *                    endorses you or your use.
 *
 *   Non-Commercial - You may not use the material (Steamless) for commercial purposes.
 *
 *   No-Derivatives - If you remix, transform, or build upon the material (Steamless), you may not distribute the
 *                    modified material. You are, however, allowed to submit the modified works back to the original
 *                    Steamless project in attempt to have it added to the original project.
 *
 * You may not apply legal terms or technological measures that legally restrict others
 * from doing anything the license permits.
 *
 * No warranties are given.
 */

namespace Steamless.API.PE64
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Helper utilities for 64-bit PE parsing, marshaling, checksum updates, and pattern scanning.
    /// </summary>
    public class Pe64Helpers
    {
        /// <summary>
        /// Converts a byte array to the given structure type.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="data"></param>
        /// <param name="offset"></param>
        /// <returns></returns>
        public static T GetStructure<T>(byte[] data, int offset = 0)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (offset < 0 || offset >= data.Length)
                throw new ArgumentOutOfRangeException(nameof(offset));

            var size = Marshal.SizeOf(typeof(T));
            var copySize = Math.Min(size, data.Length - offset);
            var ptr = Marshal.AllocHGlobal(size);

            try
            {
                if (copySize < size)
                {
                    // Zero-initialize unmanaged memory when the source buffer is shorter than the structure..
                    Marshal.Copy(new byte[size], 0, ptr, size);
                }

                Marshal.Copy(data, offset, ptr, copySize);
                return (T)Marshal.PtrToStructure(ptr, typeof(T));
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        /// <summary>
        /// Converts the given object back to a byte array.
        /// </summary>
        /// <typeparam name="T">The unmanaged structure type.</typeparam>
        /// <param name="obj">The structure instance to serialize.</param>
        /// <returns>The serialized byte array.</returns>
        public static byte[] GetStructureBytes<T>(T obj)
        {
            var size = Marshal.SizeOf(obj);
            var data = new byte[size];
            var ptr = Marshal.AllocHGlobal(size);

            try
            {
                Marshal.StructureToPtr(obj, ptr, true);
                Marshal.Copy(ptr, data, 0, size);
                return data;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        /// <summary>
        /// Obtains a section from the given file information.
        /// </summary>
        /// <param name="rawData"></param>
        /// <param name="index"></param>
        /// <param name="dosHeader"></param>
        /// <param name="ntHeaders"></param>
        /// <returns></returns>
        public static NativeApi64.ImageSectionHeader64 GetSection(byte[] rawData, int index, NativeApi64.ImageDosHeader64 dosHeader, NativeApi64.ImageNtHeaders64 ntHeaders)
        {
            var sectionSize = Marshal.SizeOf(typeof(NativeApi64.ImageSectionHeader64));
            var optionalHeaderOffset = Marshal.OffsetOf(typeof(NativeApi64.ImageNtHeaders64), "OptionalHeader").ToInt64();
            var dataOffset = dosHeader.e_lfanew + optionalHeaderOffset + ntHeaders.FileHeader.SizeOfOptionalHeader;

            return GetStructure<NativeApi64.ImageSectionHeader64>(rawData, (int)dataOffset + (index * sectionSize));
        }

        /// <summary>
        /// Updates the given file's PE checksum value. (Path is assumed to be a 64-bit PE file.)
        /// </summary>
        /// <param name="path">The path to the PE file.</param>
        /// <returns><c>true</c> if the checksum was updated; otherwise, <c>false</c>.</returns>
        public static bool UpdateFileChecksum(string path)
        {
            // Obtain the proper checksum for the file..
            var ret = NativeApi64.MapFileAndCheckSum(path, out uint HeaderSum, out uint Checksum);
            if (ret != 0)
                return false;

            var data = new byte[4];

            try
            {
                // Open the file for reading/writing..
                using (var fStream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
                {
                    // Read the starting offset to the file's NT headers..
                    fStream.Position = (int)Marshal.OffsetOf(typeof(NativeApi64.ImageDosHeader64), "e_lfanew");
                    if (fStream.Read(data, 0, 4) != 4)
                        return false;

                    var offset = BitConverter.ToUInt32(data, 0);

                    // Move to the file's CheckSum position..
                    offset += 4 + (uint)Marshal.SizeOf(typeof(NativeApi64.ImageFileHeader64)) + (uint)Marshal.OffsetOf(typeof(NativeApi64.ImageOptionalHeader64), "CheckSum").ToInt32();
                    fStream.Position = offset;

                    // Overwrite the file checksum..
                    data = BitConverter.GetBytes(Checksum);
                    fStream.Write(data, 0, 4);

                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Scans the given data for the given pattern.
        /// 
        /// Notes:
        ///     Patterns are assumed to be 2 byte hex values with spaces.
        ///     Wildcards are represented by ??.
        /// </summary>
        /// <param name="data">The byte buffer to scan.</param>
        /// <param name="pattern">The hex pattern string (e.g. "55 8B EC ?? ??").</param>
        /// <returns>The zero-based offset of the first match, or -1 if not found.</returns>
        public static long FindPattern(byte[] data, string pattern)
        {
            if (data == null || string.IsNullOrWhiteSpace(pattern))
                return -1;

            try
            {
                // Trim the pattern from extra whitespace..
                var trimPattern = pattern.Replace(" ", "").Trim();
                if (trimPattern.Length == 0 || (trimPattern.Length & 1) != 0)
                    return -1;

                var patternLen = trimPattern.Length / 2;
                if (patternLen > data.Length)
                    return -1;

                var patternData = new byte[patternLen];
                var patternMask = new bool[patternLen];
                var firstConcrete = -1;

                for (var i = 0; i < patternLen; i++)
                {
                    var c1 = trimPattern[i * 2];
                    var c2 = trimPattern[i * 2 + 1];
                    if (c1 == '?' || c2 == '?')
                    {
                        patternMask[i] = false;
                    }
                    else
                    {
                        patternMask[i] = true;
                        patternData[i] = Convert.ToByte(trimPattern.Substring(i * 2, 2), 16);
                        if (firstConcrete < 0)
                            firstConcrete = i;
                    }
                }

                // Pattern is all wildcards..
                if (firstConcrete < 0)
                    return 0;

                var firstByte = patternData[firstConcrete];
                var limit = data.Length - patternLen;

                // Scan the given data for our pattern without per-byte allocations..
                for (var x = 0; x <= limit; x++)
                {
                    if (data[x + firstConcrete] != firstByte)
                        continue;

                    var matched = true;
                    for (var y = 0; y < patternLen; y++)
                    {
                        if (patternMask[y] && patternData[y] != data[x + y])
                        {
                            matched = false;
                            break;
                        }
                    }

                    if (matched)
                        return (uint)x;
                }

                return -1;
            }
            catch
            {
                return -1;
            }
        }
    }
}