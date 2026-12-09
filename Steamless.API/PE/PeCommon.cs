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

namespace Steamless.API.PE
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Shared PE structure marshaling and pattern scanning utilities for both 32-bit and 64-bit PE helpers.
    /// </summary>
    public static class PeCommon
    {
        /// <summary>
        /// Converts a byte array slice to the given unmanaged structure type.
        /// </summary>
        /// <typeparam name="T">The unmanaged structure type.</typeparam>
        /// <param name="data">The source byte buffer.</param>
        /// <param name="offset">The zero-based offset to read from.</param>
        /// <returns>The marshaled structure instance.</returns>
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
                    Marshal.Copy(new byte[size], 0, ptr, size);

                Marshal.Copy(data, offset, ptr, copySize);
                return (T)Marshal.PtrToStructure(ptr, typeof(T));
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        /// <summary>
        /// Converts the given unmanaged structure back to a byte array.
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
                Marshal.StructureToPtr(obj, ptr, false);
                Marshal.Copy(ptr, data, 0, size);
                return data;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        /// <summary>
        /// Scans the given data for the given hex pattern (wildcards represented by <c>??</c>).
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
                var trimPattern = pattern.Replace(" ", "").Trim();
                if (trimPattern.Length == 0 || (trimPattern.Length & 1) != 0)
                    return -1;

                var patternLen = trimPattern.Length / 2;
                if (patternLen > data.Length)
                    return -1;

                var patternData = new byte[patternLen];
                var patternMask = new bool[patternLen];
                var firstConcrete = -1;
                var lastConcrete = -1;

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
                        lastConcrete = i;
                    }
                }

                if (firstConcrete < 0)
                    return 0;

                var firstByte = patternData[firstConcrete];
                var lastByte = patternData[lastConcrete];
                var limit = data.Length - patternLen;
                var searchEnd = limit + firstConcrete;

                var pos = Array.IndexOf(data, firstByte, firstConcrete, searchEnd - firstConcrete + 1);
                while (pos >= 0)
                {
                    var x = pos - firstConcrete;
                    if (data[x + lastConcrete] == lastByte)
                    {
                        var matched = true;
                        for (var y = firstConcrete + 1; y < lastConcrete; y++)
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

                    var nextStart = pos + 1;
                    if (nextStart > searchEnd)
                        break;

                    pos = Array.IndexOf(data, firstByte, nextStart, searchEnd - nextStart + 1);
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
