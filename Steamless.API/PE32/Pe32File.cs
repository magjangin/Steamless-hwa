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
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Portable Executable (32bit) Class
    /// </summary>
    public class Pe32File
    {
        /// <summary>
        /// Default Constructor
        /// </summary>
        public Pe32File()
        {
        }

        /// <summary>
        /// Overloaded Constructor
        /// </summary>
        /// <param name="file"></param>
        public Pe32File(string file)
        {
            this.FilePath = file;
        }

        /// <summary>
        /// Parses a Win32 PE file.
        /// </summary>
        /// <param name="file"></param>
        /// <returns></returns>
        public bool Parse(string file = null)
        {
            // Prepare the class variables..
            if (file != null)
                this.FilePath = file;

            this.FileData = null;
            this.DosHeader = new NativeApi32.ImageDosHeader32();
            this.NtHeaders = new NativeApi32.ImageNtHeaders32();
            this.DosStubSize = 0;
            this.DosStubOffset = 0;
            this.DosStubData = null;
            this.Sections = new List<NativeApi32.ImageSectionHeader32>();
            this.SectionData = new List<byte[]>();
            this.OverlayData = null;
            this.OverlayOffset = 0;
            this.TlsDirectory = new NativeApi32.ImageTlsDirectory32();
            this.TlsCallbacks = new List<uint>();

            // Ensure a file path has been set..
            if (string.IsNullOrEmpty(this.FilePath) || !File.Exists(this.FilePath))
                return false;

            // Read the file data..
            try
            {
                this.FileData = File.ReadAllBytes(this.FilePath);
            }
            catch
            {
                return false;
            }

            // Ensure we have valid data by the overall length..
            if (this.FileData.Length < (Marshal.SizeOf(typeof(NativeApi32.ImageDosHeader32)) + Marshal.SizeOf(typeof(NativeApi32.ImageNtHeaders32))))
                return false;

            // Read the file DOS header..
            this.DosHeader = Pe32Helpers.GetStructure<NativeApi32.ImageDosHeader32>(this.FileData);
            if (!this.DosHeader.IsValid)
                return false;

            // Validate e_lfanew before reading NT headers or computing DosStubSize..
            var dosHeaderSize = Marshal.SizeOf(typeof(NativeApi32.ImageDosHeader32));
            if (this.DosHeader.e_lfanew < dosHeaderSize || this.DosHeader.e_lfanew > this.FileData.Length - Marshal.SizeOf(typeof(NativeApi32.ImageNtHeaders32)))
                return false;

            // Read the file NT headers..
            this.NtHeaders = Pe32Helpers.GetStructure<NativeApi32.ImageNtHeaders32>(this.FileData, this.DosHeader.e_lfanew);
            if (!this.NtHeaders.IsValid)
                return false;

            // Read and store the dos stub if it exists..
            this.DosStubSize = (uint)(this.DosHeader.e_lfanew - dosHeaderSize);
            if (this.DosStubSize > 0)
            {
                this.DosStubOffset = (uint)dosHeaderSize;
                this.DosStubData = new byte[this.DosStubSize];
                Array.Copy(this.FileData, this.DosStubOffset, this.DosStubData, 0, this.DosStubSize);
            }

            // Validate section header table bounds before reading sections..
            var sectionHeaderSize = Marshal.SizeOf(typeof(NativeApi32.ImageSectionHeader32));
            var optionalHeaderOffset = Marshal.OffsetOf(typeof(NativeApi32.ImageNtHeaders32), "OptionalHeader").ToInt64();
            var sectionTableOffset = (long)this.DosHeader.e_lfanew + optionalHeaderOffset + this.NtHeaders.FileHeader.SizeOfOptionalHeader;
            var sectionTableEnd = sectionTableOffset + ((long)this.NtHeaders.FileHeader.NumberOfSections * sectionHeaderSize);
            if (sectionTableOffset < 0 || sectionTableEnd > this.FileData.Length)
                return false;

            // Read the file sections..
            for (var x = 0; x < this.NtHeaders.FileHeader.NumberOfSections; x++)
            {
                var section = Pe32Helpers.GetSection(this.FileData, x, this.DosHeader, this.NtHeaders);
                this.Sections.Add(section);

                if (section.PointerToRawData > (uint)this.FileData.Length || section.SizeOfRawData > (uint)this.FileData.Length - section.PointerToRawData)
                    return false;

                // Get the sections data..
                var alignedSize = this.GetAlignment(section.SizeOfRawData, this.NtHeaders.OptionalHeader.FileAlignment);
                var sectionData = new byte[Math.Max(alignedSize, section.SizeOfRawData)];
                if (section.SizeOfRawData > 0)
                    Array.Copy(this.FileData, section.PointerToRawData, sectionData, 0, section.SizeOfRawData);
                this.SectionData.Add(sectionData);
            }

            try
            {
                // Obtain the file overlay using the highest raw section end (handles trailing BSS/unsorted sections)..
                if (this.Sections.Count > 0)
                {
                    ulong maxRawEnd = 0;
                    foreach (var s in this.Sections)
                    {
                        if (s.SizeOfRawData == 0)
                            continue;
                        var end = (ulong)s.PointerToRawData + s.SizeOfRawData;
                        if (end > maxRawEnd)
                            maxRawEnd = end;
                    }

                    if (maxRawEnd > 0 && maxRawEnd < (ulong)this.FileData.Length)
                    {
                        var overlayLen = this.FileData.Length - (int)maxRawEnd;
                        this.OverlayOffset = maxRawEnd;
                        this.OverlayData = new byte[overlayLen];
                        Array.Copy(this.FileData, (int)maxRawEnd, this.OverlayData, 0, overlayLen);
                    }
                }
            }
            catch
            {
                return false;
            }

            // Read the files Tls information if available..
            if (this.NtHeaders.OptionalHeader.TLSTable.VirtualAddress != 0)
            {
                // Get the file offset to the Tls data..
                var tls = this.NtHeaders.OptionalHeader.TLSTable;
                var addr = this.GetFileOffsetFromRva(tls.VirtualAddress);
                if (addr >= (uint)this.FileData.Length || addr > int.MaxValue)
                    return true;

                // Read the Tls directory..
                this.TlsDirectory = Pe32Helpers.GetStructure<NativeApi32.ImageTlsDirectory32>(this.FileData, (int)addr);

                if (this.TlsDirectory.AddressOfCallBacks == 0 || this.TlsDirectory.AddressOfCallBacks < this.NtHeaders.OptionalHeader.ImageBase)
                    return true;

                // Read the Tls callbacks..
                addr = this.GetRvaFromVa(this.TlsDirectory.AddressOfCallBacks);
                addr = this.GetFileOffsetFromRva(addr);
                if (addr >= (uint)this.FileData.Length || addr > int.MaxValue)
                    return true;

                // Loop until we hit a null pointer or reach end of file data..
                var count = 0;
                while ((ulong)addr + ((ulong)count * 4UL) + 4UL <= (ulong)this.FileData.Length)
                {
                    var callback = BitConverter.ToUInt32(this.FileData, (int)addr + (count * 4));
                    if (callback == 0)
                        break;

                    this.TlsCallbacks.Add(callback);
                    count++;
                }
            }

            return true;
        }

        /// <summary>
        /// Determines if the current file is 64bit.
        /// </summary>
        /// <returns><c>true</c> if the PE machine type is x64; otherwise, <c>false</c>.</returns>
        public bool IsFile64Bit()
        {
            return this.NtHeaders.FileHeader.Machine == (ushort)NativeApi32.MachineType.X64;
        }

        /// <summary>
        /// Determines if the file has a section containing the given name.
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        public bool HasSection(string name)
        {
            return this.Sections != null && this.Sections.Any(s => string.Compare(s.SectionName, name, StringComparison.InvariantCultureIgnoreCase) == 0);
        }

        /// <summary>
        /// Obtains a section by its name.
        /// </summary>
        /// <param name="name">The section name.</param>
        /// <returns>The matching section header, or default if not found.</returns>
        public NativeApi32.ImageSectionHeader32 GetSection(string name)
        {
            return this.Sections == null
                ? default(NativeApi32.ImageSectionHeader32)
                : this.Sections.FirstOrDefault(s => string.Compare(s.SectionName, name, StringComparison.InvariantCultureIgnoreCase) == 0);
        }

        /// <summary>
        /// Obtains the owner section of the given rva.
        /// </summary>
        /// <param name="rva">The relative virtual address.</param>
        /// <returns>The owning section header, or default if not found.</returns>
        public NativeApi32.ImageSectionHeader32 GetOwnerSection(uint rva)
        {
            if (this.Sections == null)
                return default(NativeApi32.ImageSectionHeader32);

            foreach (var s in this.Sections)
            {
                var size = s.VirtualSize;
                if (size == 0)
                    size = s.SizeOfRawData;

                if ((rva >= s.VirtualAddress) && (rva < s.VirtualAddress + size))
                    return s;
            }

            return default(NativeApi32.ImageSectionHeader32);
        }

        /// <summary>
        /// Obtains the owner section of the given rva.
        /// </summary>
        /// <param name="rva"></param>
        /// <returns></returns>
        public NativeApi32.ImageSectionHeader32 GetOwnerSection(ulong rva)
        {
            if (this.Sections == null)
                return default(NativeApi32.ImageSectionHeader32);

            foreach (var s in this.Sections)
            {
                var size = s.VirtualSize;
                if (size == 0)
                    size = s.SizeOfRawData;

                if ((rva >= s.VirtualAddress) && (rva < s.VirtualAddress + size))
                    return s;
            }

            return default(NativeApi32.ImageSectionHeader32);
        }

        /// <summary>
        /// Obtains a sections data by its index.
        /// </summary>
        /// <param name="index"></param>
        /// <returns></returns>
        public byte[] GetSectionData(int index)
        {
            if (this.Sections == null || this.SectionData == null || index < 0 || index >= this.Sections.Count)
                return null;

            return this.SectionData[index];
        }

        /// <summary>
        /// Obtains a sections data by its name.
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        public byte[] GetSectionData(string name)
        {
            if (this.Sections == null || this.SectionData == null)
                return null;

            for (var x = 0; x < this.Sections.Count; x++)
            {
                if (string.Compare(this.Sections[x].SectionName, name, StringComparison.InvariantCultureIgnoreCase) == 0)
                    return this.SectionData[x];
            }

            return null;
        }

        /// <summary>
        /// Gets a sections index by its name.
        /// </summary>
        /// <param name="name">The section name.</param>
        /// <returns>The zero-based index, or -1 if not found.</returns>
        public int GetSectionIndex(string name)
        {
            if (this.Sections == null)
                return -1;

            for (var x = 0; x < this.Sections.Count; x++)
            {
                if (string.Compare(this.Sections[x].SectionName, name, StringComparison.InvariantCultureIgnoreCase) == 0)
                    return x;
            }

            return -1;
        }

        /// <summary>
        /// Gets a section's index by its header.
        /// </summary>
        /// <param name="section">The section header to locate.</param>
        /// <returns>The zero-based index, or -1 if not found.</returns>
        public int GetSectionIndex(NativeApi32.ImageSectionHeader32 section)
        {
            return this.Sections?.IndexOf(section) ?? -1;
        }

        /// <summary>
        /// Removes a section from the files section list.
        /// </summary>
        /// <param name="section">The section header to remove.</param>
        /// <returns><c>true</c> if removed; otherwise, <c>false</c>.</returns>
        public bool RemoveSection(NativeApi32.ImageSectionHeader32 section)
        {
            if (this.Sections == null || this.SectionData == null)
                return false;

            var index = this.Sections.IndexOf(section);
            if (index == -1)
                return false;

            this.Sections.RemoveAt(index);
            this.SectionData.RemoveAt(index);

            return true;
        }

        /// <summary>
        /// Rebuilds the sections by aligning them as needed. Updates the Nt headers to
        /// correct the new SizeOfImage after alignment is completed.
        /// </summary>
        /// <param name="realign">Whether to realign section virtual/raw sizes and offsets.</param>
        public void RebuildSections(bool realign = true)
        {
            if (this.Sections == null || this.Sections.Count == 0)
                return;

            for (var x = 0; x < this.Sections.Count; x++)
            {
                // Obtain the current section and realign the data..
                var section = this.Sections[x];

                if (realign)
                {
                    section.VirtualAddress = this.GetAlignment(section.VirtualAddress, this.NtHeaders.OptionalHeader.SectionAlignment);
                    section.VirtualSize = this.GetAlignment(section.VirtualSize, this.NtHeaders.OptionalHeader.SectionAlignment);
                    section.PointerToRawData = this.GetAlignment(section.PointerToRawData, this.NtHeaders.OptionalHeader.FileAlignment);
                    section.SizeOfRawData = this.GetAlignment(section.SizeOfRawData, this.NtHeaders.OptionalHeader.FileAlignment);
                }

                // Store the sections updates..
                this.Sections[x] = section;
            }

            // Update the size of the image using the maximum virtual end across all sections..
            ulong maxVirtualEnd = 0;
            foreach (var s in this.Sections)
            {
                var virtualExtent = Math.Max(s.VirtualSize, s.SizeOfRawData);
                var sectionEnd = (ulong)s.VirtualAddress + virtualExtent;
                if (sectionEnd > maxVirtualEnd)
                    maxVirtualEnd = sectionEnd;
            }

            var ntHeaders = this.NtHeaders;
            ntHeaders.OptionalHeader.SizeOfImage = maxVirtualEnd > uint.MaxValue
                ? ntHeaders.OptionalHeader.SizeOfImage
                : this.GetAlignment((uint)maxVirtualEnd, this.NtHeaders.OptionalHeader.SectionAlignment);
            this.NtHeaders = ntHeaders;

            // Clear invalidated Authenticode signature directory after PE modification..
            this.StripInvalidCertificateTable();
        }

        /// <summary>
        /// Clears the PE Authenticode CertificateTable directory (which becomes invalid after unpacking)
        /// and trims trailing certificate bytes from OverlayData while preserving any preceding game overlay.
        /// </summary>
        public void StripInvalidCertificateTable()
        {
            var ntHeaders = this.NtHeaders;
            var cert = ntHeaders.OptionalHeader.CertificateTable;
            if (cert.VirtualAddress == 0 && cert.Size == 0)
                return;

            if (this.OverlayData != null && this.OverlayOffset > 0)
            {
                var overlayEnd = this.OverlayOffset + (ulong)this.OverlayData.Length;
                var certEnd = (ulong)cert.VirtualAddress + cert.Size;
                if ((ulong)cert.VirtualAddress >= this.OverlayOffset && certEnd == overlayEnd)
                {
                    var keepLen = (int)((ulong)cert.VirtualAddress - this.OverlayOffset);
                    if (keepLen == 0)
                    {
                        this.OverlayData = null;
                    }
                    else
                    {
                        var trimmed = new byte[keepLen];
                        Buffer.BlockCopy(this.OverlayData, 0, trimmed, 0, keepLen);
                        this.OverlayData = trimmed;
                    }
                }
            }

            ntHeaders.OptionalHeader.CertificateTable.VirtualAddress = 0;
            ntHeaders.OptionalHeader.CertificateTable.Size = 0;
            this.NtHeaders = ntHeaders;
        }

        /// <summary>
        /// Obtains the relative virtual address from the given virtual address.
        /// </summary>
        /// <param name="va"></param>
        /// <returns></returns>
        public uint GetRvaFromVa(uint va)
        {
            return va - this.NtHeaders.OptionalHeader.ImageBase;
        }

        /// <summary>
        /// Obtains the file offset from the given relative virtual address.
        /// </summary>
        /// <param name="rva"></param>
        /// <returns></returns>
        public uint GetFileOffsetFromRva(uint rva)
        {
            var section = this.GetOwnerSection(rva);
            return (rva - (section.VirtualAddress - section.PointerToRawData));
        }

        /// <summary>
        /// Aligns the value based on the given alignment.
        /// </summary>
        /// <param name="val"></param>
        /// <param name="align"></param>
        /// <returns></returns>
        public uint GetAlignment(uint val, uint align)
        {
            if (align == 0)
                return val;

            var aligned = (((ulong)val + align - 1UL) / align) * align;
            return aligned > uint.MaxValue ? val : (uint)aligned;
        }

        /// <summary>
        /// Gets or sets the path to the file being processed.
        /// </summary>
        public string FilePath { get; set; }

        /// <summary>
        /// Gets or sets the raw file data read from disk.
        /// </summary>
        public byte[] FileData { get; set; }

        /// <summary>
        /// Gets or sets the dos header of the file.
        /// </summary>
        public NativeApi32.ImageDosHeader32 DosHeader { get; set; }

        /// <summary>
        /// Gets or sets the NT headers of the file.
        /// </summary>
        public NativeApi32.ImageNtHeaders32 NtHeaders { get; set; }

        /// <summary>
        /// Gets or sets the optional dos stub size.
        /// </summary>
        public uint DosStubSize { get; set; }

        /// <summary>
        /// Gets or sets the optional dos stub offset.
        /// </summary>
        public uint DosStubOffset { get; set; }

        /// <summary>
        /// Gets or sets the optional dos stub data.
        /// </summary>
        public byte[] DosStubData { get; set; }

        /// <summary>
        /// Gets or sets the sections of the file.
        /// </summary>
        public List<NativeApi32.ImageSectionHeader32> Sections;

        /// <summary>
        /// Gets or sets the section data of the file.
        /// </summary>
        public List<byte[]> SectionData;

        /// <summary>
        /// Gets or sets the overlay data of the file.
        /// </summary>
        public byte[] OverlayData;

        /// <summary>
        /// Gets or sets the original file offset where OverlayData starts.
        /// </summary>
        public ulong OverlayOffset { get; set; }

        /// <summary>
        /// Gets or sets the Tls directory of the file.
        /// </summary>
        public NativeApi32.ImageTlsDirectory32 TlsDirectory { get; set; }

        /// <summary>
        /// Gets or sets a list of Tls callbacks of the file.
        /// </summary>
        public List<uint> TlsCallbacks { get; set; }
    }
}