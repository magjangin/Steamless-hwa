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

namespace Steamless.API.PE32
{
    using PE;
    using System;
    using System.IO;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Helper utilities for 32-bit PE parsing, marshaling, checksum updates, and pattern scanning.
    /// </summary>
    public class Pe32Helpers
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
            return PeCommon.GetStructure<T>(data, offset);
        }

        /// <summary>
        /// Converts the given object back to a byte array.
        /// </summary>
        /// <typeparam name="T">The unmanaged structure type.</typeparam>
        /// <param name="obj">The structure instance to serialize.</param>
        /// <returns>The serialized byte array.</returns>
        public static byte[] GetStructureBytes<T>(T obj)
        {
            return PeCommon.GetStructureBytes(obj);
        }

        /// <summary>
        /// Obtains a section from the given file information.
        /// </summary>
        /// <param name="rawData"></param>
        /// <param name="index"></param>
        /// <param name="dosHeader"></param>
        /// <param name="ntHeaders"></param>
        /// <returns></returns>
        public static NativeApi32.ImageSectionHeader32 GetSection(byte[] rawData, int index, NativeApi32.ImageDosHeader32 dosHeader, NativeApi32.ImageNtHeaders32 ntHeaders)
        {
            var sectionSize = Marshal.SizeOf(typeof(NativeApi32.ImageSectionHeader32));
            var optionalHeaderOffset = Marshal.OffsetOf(typeof(NativeApi32.ImageNtHeaders32), "OptionalHeader").ToInt32();
            var dataOffset = dosHeader.e_lfanew + optionalHeaderOffset + ntHeaders.FileHeader.SizeOfOptionalHeader;

            return GetStructure<NativeApi32.ImageSectionHeader32>(rawData, dataOffset + (index * sectionSize));
        }

        /// <summary>
        /// Updates the given file's PE checksum value. (Path is assumed to be a 32-bit PE file.)
        /// </summary>
        /// <param name="path">The path to the PE file.</param>
        /// <returns><c>true</c> if the checksum was updated; otherwise, <c>false</c>.</returns>
        public static bool UpdateFileChecksum(string path)
        {
            // Obtain the proper checksum for the file..
            var ret = NativeApi32.MapFileAndCheckSum(path, out uint HeaderSum, out uint Checksum);
            if (ret != 0)
                return false;

            var data = new byte[4];

            try
            {
                // Open the file for reading/writing..
                using (var fStream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
                {
                    // Read the starting offset to the file's NT headers..
                    fStream.Position = (int)Marshal.OffsetOf(typeof(NativeApi32.ImageDosHeader32), "e_lfanew");
                    if (fStream.Read(data, 0, 4) != 4)
                        return false;

                    var offset = BitConverter.ToUInt32(data, 0);

                    // Move to the file's CheckSum position..
                    var checksumOffset = (long)offset + 4L + Marshal.SizeOf(typeof(NativeApi32.ImageFileHeader32)) + Marshal.OffsetOf(typeof(NativeApi32.ImageOptionalHeader32), "CheckSum").ToInt64();
                    if (checksumOffset < 0 || checksumOffset + 4 > fStream.Length)
                        return false;

                    fStream.Position = checksumOffset;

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
            return PeCommon.FindPattern(data, pattern);
        }
    }
}