/**
 * Steamless - Copyright (c) 2015 - 2024 atom0s [atom0s@live.com]
 *
 * This work is licensed under the Creative Commons Attribution-NonCommercial-NoDerivatives 4.0 International License.
 * To view a copy of this license, visit http://creativecommons.org/licenses/by-nc-nd/4.0/ or send a letter to
 * Creative Commons, PO Box 1866, Mountain View, CA 94042, USA.
 */

namespace Steamless.Tests
{
    using Steamless.API.Crypto;
    using Steamless.API.Model;
    using Steamless.API.PE;
    using Steamless.API.PE32;
    using Steamless.API.PE64;
    using Steamless.API.Services;
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Security.Cryptography;
    using System.Text;

    internal static class Program
    {
        private static int s_Passed;
        private static int s_Failed;

        private static int Main()
        {
            RunTest(nameof(TestAesDecryptWithPkcs7Padding), TestAesDecryptWithPkcs7Padding);
            RunTest(nameof(TestFindPatternExactAndWildcard), TestFindPatternExactAndWildcard);
            RunTest(nameof(TestFindPatternBoundaryAndInvalid), TestFindPatternBoundaryAndInvalid);
            RunTest(nameof(TestStructureMarshalAndBounds), TestStructureMarshalAndBounds);
            RunTest(nameof(TestPeParseHandlesMalformedInputs), TestPeParseHandlesMalformedInputs);
            RunTest(nameof(TestSteamStubCryptoXorAndXtea), TestSteamStubCryptoXorAndXtea);
            RunTest(nameof(TestSteamlessOptionsPropertyChanged), TestSteamlessOptionsPropertyChanged);
            RunTest(nameof(TestSteamDrmpXteaBlockDecrypt), TestSteamDrmpXteaBlockDecrypt);
            RunTest(nameof(TestPeFileAlignmentAndBounds), TestPeFileAlignmentAndBounds);
            RunTest(nameof(TestPluginLoaderMissingAndBuiltPlugins), TestPluginLoaderMissingAndBuiltPlugins);
            RunTest(nameof(TestFindPatternTwoAnchorAndLargeBuffer), TestFindPatternTwoAnchorAndLargeBuffer);
            RunTest(nameof(TestPeParseOverlayWithTrailingBssAndReuse), TestPeParseOverlayWithTrailingBssAndReuse);
            RunTest(nameof(TestPeParseRejectsCorruptSectionTable), TestPeParseRejectsCorruptSectionTable);
            RunTest(nameof(TestCryptoAndAlignmentDefensiveGuards), TestCryptoAndAlignmentDefensiveGuards);
            RunTest(nameof(TestRebuildSectionsSizeOfImageAndStripCertificate), TestRebuildSectionsSizeOfImageAndStripCertificate);
            RunTest(nameof(TestVariant31X64SignatureFallbackAndMultiTls), TestVariant31X64SignatureFallbackAndMultiTls);
            RunTest(nameof(TestCliUpdateResilienceOptions), TestCliUpdateResilienceOptions);

            Console.WriteLine($"\nSummary: {s_Passed} passed, {s_Failed} failed.");
            return s_Failed == 0 ? 0 : 1;
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                s_Passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                s_Failed++;
                Console.WriteLine($"[FAIL] {name}: {ex.Message}");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void TestAesDecryptWithPkcs7Padding()
        {
            var key = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
            var iv = Enumerable.Range(10, 16).Select(i => (byte)i).ToArray();
            var plaintext = Encoding.UTF8.GetBytes("Steamless short text 21b"); // 24 bytes -> not multiple of 16

            byte[] encrypted;
            using (var aes = new AesCryptoServiceProvider { Key = key, IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 })
            using (var enc = aes.CreateEncryptor())
            using (var ms = new MemoryStream())
            using (var cs = new CryptoStream(ms, enc, CryptoStreamMode.Write))
            {
                cs.Write(plaintext, 0, plaintext.Length);
                cs.FlushFinalBlock();
                encrypted = ms.ToArray();
            }

            using (var helper = new AesHelper(key, iv, CipherMode.CBC, PaddingMode.PKCS7))
            {
                var decrypted = helper.Decrypt(encrypted, CipherMode.CBC, PaddingMode.PKCS7);
                Assert(decrypted != null, "Decrypted result should not be null.");
                Assert(decrypted.Length == plaintext.Length, $"Expected length {plaintext.Length}, got {decrypted.Length}.");
                Assert(decrypted.SequenceEqual(plaintext), "Decrypted bytes do not match original plaintext.");
            }
        }

        private static void TestFindPatternExactAndWildcard()
        {
            var data = new byte[] { 0x00, 0x55, 0x8B, 0xEC, 0xAA, 0xBB, 0x90, 0xC3 };
            Assert(PeCommon.FindPattern(data, "55 8B EC ?? ?? 90") == 1, "Expected pattern match at offset 1.");
            Assert(PeCommon.FindPattern(data, "90 C3") == 6, "Expected end-of-buffer match at offset 6.");
            Assert(Pe32Helpers.FindPattern(data, "?? ??") == 0, "Expected all-wildcard match at offset 0.");
        }

        private static void TestFindPatternBoundaryAndInvalid()
        {
            var data = new byte[] { 0x01, 0x02, 0x03 };
            Assert(PeCommon.FindPattern(data, "01 02 03 04") == -1, "Pattern longer than data must return -1.");
            Assert(PeCommon.FindPattern(data, "03 04") == -1, "Partial match at end must not throw or match.");
            Assert(PeCommon.FindPattern(data, "") == -1, "Empty pattern must return -1.");
            Assert(PeCommon.FindPattern(data, "01 2") == -1, "Odd-length hex pattern must return -1.");
            Assert(PeCommon.FindPattern(null, "01") == -1, "Null data must return -1.");
        }

        private static void TestStructureMarshalAndBounds()
        {
            var header = new NativeApi32.ImageDosHeader32
            {
                e_magic = 0x5A4D,
                e_lfanew = 0x80
            };

            var bytes = Pe32Helpers.GetStructureBytes(header);
            var roundtrip = Pe32Helpers.GetStructure<NativeApi32.ImageDosHeader32>(bytes);
            Assert(roundtrip.e_magic == 0x5A4D && roundtrip.e_lfanew == 0x80, "Structure roundtrip failed.");

            // Short buffer zero-initialization test
            var shortBuf = new byte[] { 0x4D, 0x5A };
            var partial = Pe32Helpers.GetStructure<NativeApi32.ImageDosHeader32>(shortBuf);
            Assert(partial.e_magic == 0x5A4D && partial.e_lfanew == 0, "Short buffer tail must be zero-initialized.");

            var threw = false;
            try
            {
                Pe32Helpers.GetStructure<NativeApi32.ImageDosHeader32>(shortBuf, 5);
            }
            catch (ArgumentOutOfRangeException)
            {
                threw = true;
            }
            Assert(threw, "Out-of-range offset must throw ArgumentOutOfRangeException.");
        }

        private static void TestPeParseHandlesMalformedInputs()
        {
            var tmp = Path.GetTempFileName();
            try
            {
                // Valid MZ magic, but e_lfanew = 16 (< sizeof(ImageDosHeader32) = 64) -> must return false cleanly
                var badPe = new byte[256];
                badPe[0] = 0x4D;
                badPe[1] = 0x5A;
                badPe[60] = 16;
                File.WriteAllBytes(tmp, badPe);

                var pe32 = new Pe32File(tmp);
                Assert(!pe32.Parse(), "Pe32File.Parse should safely reject e_lfanew < 64.");

                var pe64 = new Pe64File(tmp);
                Assert(!pe64.Parse(), "Pe64File.Parse should safely reject e_lfanew < 64.");
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
        }

        private static void TestSteamStubCryptoXorAndXtea()
        {
            // Encrypt 8 bytes with key 0x12345678 using chained SteamXor encoding
            uint key = 0x12345678;
            uint p1 = 0x11223344;
            uint p2 = 0xAABBCCDD;
            uint c1 = p1 ^ key;
            uint c2 = p2 ^ c1;

            var buf = new byte[8];
            Buffer.BlockCopy(BitConverter.GetBytes(c1), 0, buf, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(c2), 0, buf, 4, 4);

            var finalKey = SteamStubCrypto.SteamXor(ref buf, 8, key);
            Assert(BitConverter.ToUInt32(buf, 0) == p1, "SteamXor first dword mismatch.");
            Assert(BitConverter.ToUInt32(buf, 4) == p2, "SteamXor second dword mismatch.");
            Assert(finalKey == c2, "SteamXor final key mismatch.");

            // Verify null/short guard does not throw
            byte[] nullBuf = null;
            Assert(SteamStubCrypto.SteamXor(ref nullBuf, 8, 1) == 1, "Null buffer should return original key.");
        }

        private static void TestSteamlessOptionsPropertyChanged()
        {
            var opts = new SteamlessOptions();
            var changed = new List<string>();
            opts.PropertyChanged += (s, e) => changed.Add(e.PropertyName);

            opts.VerboseOutput = true; // already true -> no event
            Assert(changed.Count == 0, "Setting identical value should not raise PropertyChanged.");

            opts.VerboseOutput = false;
            opts.RecalculateFileChecksum = true;
            Assert(changed.Count == 2 && changed[0] == nameof(SteamlessOptions.VerboseOutput) && changed[1] == nameof(SteamlessOptions.RecalculateFileChecksum),
                "Expected PropertyChanged notifications for modified options.");
        }

        private static void TestSteamDrmpXteaBlockDecrypt()
        {
            uint[] keys = { 0x01234567u, 0x89ABCDEFu, 0xFEDCBA98u, 0x76543210u };
            uint v1 = 0x11112222u;
            uint v2 = 0x33334444u;

            // Encrypt 32 rounds of XTEA to produce ciphertext, then decrypt with SteamDrmpDecryptPass1
            const uint delta = 0x9E3779B9u;
            uint sum = 0;
            uint e1 = v1 ^ 0x55555555u;
            uint e2 = v2 ^ 0x55555555u;
            for (var i = 0; i < 32; i++)
            {
                e1 = unchecked(e1 + (((e2 << 4 ^ e2 >> 5) + e2) ^ (sum + keys[sum & 3])));
                sum = unchecked(sum + delta);
                e2 = unchecked(e2 + (((e1 << 4 ^ e1 >> 5) + e1) ^ (sum + keys[(sum >> 11) & 3])));
            }

            var data = new byte[8];
            Buffer.BlockCopy(BitConverter.GetBytes(e1), 0, data, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(e2), 0, data, 4, 4);

            SteamStubCrypto.SteamDrmpDecryptPass1(ref data, 8, keys);
            Assert(BitConverter.ToUInt32(data, 0) == v1, "XTEA Pass1 word 0 mismatch.");
            Assert(BitConverter.ToUInt32(data, 4) == v2, "XTEA Pass1 word 1 mismatch.");
        }

        private static void TestPeFileAlignmentAndBounds()
        {
            var pe32 = new Pe32File("nonexistent.exe");
            Assert(pe32.GetAlignment(0x123, 0) == 0x123, "Alignment with 0 must return original value without DivideByZeroException.");
            Assert(pe32.GetAlignment(0x101, 0x200) == 0x200, "Alignment to 0x200 failed.");
            Assert(pe32.GetSectionData(-1) == null, "Negative section index must return null.");
            Assert(pe32.GetSectionData(0) == null, "Out-of-bounds section index 0 on empty PE must return null.");
        }

        private static void TestPluginLoaderMissingAndBuiltPlugins()
        {
            var logService = new LoggingService();
            var missing = PluginLoader.LoadPlugins(logService, Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Assert(missing.Count == 0, "Missing plugins directory must return empty list.");

            // Locate built Plugins directory relative to Steamless.Tests output
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidate = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\Steamless\bin\x86\Release\Plugins"));
            if (!Directory.Exists(candidate))
                candidate = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\Steamless\bin\x86\Debug\Plugins"));

            if (Directory.Exists(candidate))
            {
                var loaded = PluginLoader.LoadPlugins(logService, candidate);
                Assert(loaded.Count >= 7, $"Expected at least 7 built plugins in {candidate}, got {loaded.Count}.");
            }
        }

        private static void TestFindPatternTwoAnchorAndLargeBuffer()
        {
            // Leading and trailing wildcards, single-byte concrete pattern, and large buffer scan
            var small = new byte[] { 0x10, 0x20, 0x30, 0x40, 0x50 };
            Assert(PeCommon.FindPattern(small, "?? 20 ?? 40 ??") == 0, "Leading/trailing wildcard match failed.");
            Assert(PeCommon.FindPattern(small, "?? ?? 30") == 0, "Single concrete byte with leading wildcards failed.");
            Assert(PeCommon.FindPattern(small, "50") == 4, "Single concrete byte at end failed.");

            var large = new byte[256 * 1024];
            var targetOffset = large.Length - 12;
            large[targetOffset + 0] = 0xDE;
            large[targetOffset + 1] = 0xAD;
            large[targetOffset + 2] = 0x99;
            large[targetOffset + 3] = 0xBE;
            large[targetOffset + 4] = 0xEF;
            Assert(PeCommon.FindPattern(large, "DE AD ?? BE EF") == targetOffset, "Large buffer 2-anchor pattern match failed.");
        }

        private static void TestPeParseOverlayWithTrailingBssAndReuse()
        {
            var tmpWithOverlay = Path.GetTempFileName();
            var tmpNoOverlay = Path.GetTempFileName();
            try
            {
                // Build a minimal valid PE32 with 2 sections: .text (raw 0x200..0x400) and .bss (SizeOfRawData = 0) + 16-byte overlay
                var dos = new NativeApi32.ImageDosHeader32 { e_magic = 0x5A4D, e_lfanew = 0x40 };
                var nt = new NativeApi32.ImageNtHeaders32
                {
                    Signature = 0x00004550,
                    FileHeader = new NativeApi32.ImageFileHeader32
                    {
                        Machine = (ushort)NativeApi32.MachineType.I386,
                        NumberOfSections = 2,
                        SizeOfOptionalHeader = (ushort)Marshal.SizeOf(typeof(NativeApi32.ImageOptionalHeader32))
                    },
                    OptionalHeader = new NativeApi32.ImageOptionalHeader32
                    {
                        Magic = (NativeApi32.MagicType)0x10B,
                        SectionAlignment = 0x1000,
                        FileAlignment = 0x200,
                        ImageBase = 0x00400000
                    }
                };
                var textSec = new NativeApi32.ImageSectionHeader32
                {
                    Name = ".text\0\0\0".ToCharArray(),
                    VirtualSize = 0x200,
                    VirtualAddress = 0x1000,
                    SizeOfRawData = 0x200,
                    PointerToRawData = 0x200
                };
                var bssSec = new NativeApi32.ImageSectionHeader32
                {
                    Name = ".bss\0\0\0\0".ToCharArray(),
                    VirtualSize = 0x1000,
                    VirtualAddress = 0x2000,
                    SizeOfRawData = 0,
                    PointerToRawData = 0
                };

                var baseBuf = new byte[0x400];
                var dosBytes = Pe32Helpers.GetStructureBytes(dos);
                var ntBytes = Pe32Helpers.GetStructureBytes(nt);
                var s1Bytes = Pe32Helpers.GetStructureBytes(textSec);
                var s2Bytes = Pe32Helpers.GetStructureBytes(bssSec);

                Buffer.BlockCopy(dosBytes, 0, baseBuf, 0, dosBytes.Length);
                Buffer.BlockCopy(ntBytes, 0, baseBuf, 0x40, ntBytes.Length);
                var secOff = 0x40 + ntBytes.Length;
                Buffer.BlockCopy(s1Bytes, 0, baseBuf, secOff, s1Bytes.Length);
                Buffer.BlockCopy(s2Bytes, 0, baseBuf, secOff + s1Bytes.Length, s2Bytes.Length);

                var overlay = Encoding.ASCII.GetBytes("OVERLAY_TEST_123");
                var withOverlay = new byte[baseBuf.Length + overlay.Length];
                Buffer.BlockCopy(baseBuf, 0, withOverlay, 0, baseBuf.Length);
                Buffer.BlockCopy(overlay, 0, withOverlay, baseBuf.Length, overlay.Length);

                File.WriteAllBytes(tmpWithOverlay, withOverlay);
                File.WriteAllBytes(tmpNoOverlay, baseBuf);

                var pe = new Pe32File(tmpWithOverlay);
                Assert(pe.Parse(), "Minimal PE32 with trailing BSS and overlay should parse.");
                Assert(pe.OverlayData != null && pe.OverlayData.SequenceEqual(overlay),
                    $"Overlay mismatch with trailing BSS section (got {pe.OverlayData?.Length ?? -1} bytes).");

                // Reuse the same Pe32File instance on a file without overlay: OverlayData must reset to null
                Assert(pe.Parse(tmpNoOverlay), "Reusing Pe32File instance should parse cleanly.");
                Assert(pe.OverlayData == null, "OverlayData must be cleared when re-parsing a file without overlay.");
            }
            finally
            {
                if (File.Exists(tmpWithOverlay)) File.Delete(tmpWithOverlay);
                if (File.Exists(tmpNoOverlay)) File.Delete(tmpNoOverlay);
            }
        }

        private static void TestPeParseRejectsCorruptSectionTable()
        {
            var tmp = Path.GetTempFileName();
            try
            {
                var dos = new NativeApi32.ImageDosHeader32 { e_magic = 0x5A4D, e_lfanew = 0x40 };
                var nt = new NativeApi32.ImageNtHeaders32
                {
                    Signature = 0x00004550,
                    FileHeader = new NativeApi32.ImageFileHeader32
                    {
                        Machine = (ushort)NativeApi32.MachineType.I386,
                        NumberOfSections = 500, // exceeds file length
                        SizeOfOptionalHeader = (ushort)Marshal.SizeOf(typeof(NativeApi32.ImageOptionalHeader32))
                    }
                };
                var buf = new byte[0x200];
                var dosBytes = Pe32Helpers.GetStructureBytes(dos);
                var ntBytes = Pe32Helpers.GetStructureBytes(nt);
                Buffer.BlockCopy(dosBytes, 0, buf, 0, dosBytes.Length);
                Buffer.BlockCopy(ntBytes, 0, buf, 0x40, ntBytes.Length);
                File.WriteAllBytes(tmp, buf);

                var pe = new Pe32File(tmp);
                Assert(!pe.Parse(), "Pe32File.Parse should safely reject corrupt NumberOfSections exceeding file bounds.");
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        private static void TestCryptoAndAlignmentDefensiveGuards()
        {
            uint[] res = null;
            SteamStubCrypto.SteamDrmpDecryptPass2(ref res, new uint[4], 1, 2); // must not throw
            res = new uint[2];
            SteamStubCrypto.SteamDrmpDecryptPass2(ref res, new uint[2], 1, 2); // short keys must not throw

            using (var aes = new AesHelper(new byte[32], new byte[16]))
            {
                Assert(!aes.RebuildIv(new byte[4]), "RebuildIv must reject IV shorter than 16 bytes.");
            }

            var pe32 = new Pe32File();
            Assert(pe32.GetAlignment(uint.MaxValue, 0x1000) == uint.MaxValue, "GetAlignment must not overflow uint.MaxValue.");

            var pe64 = new Pe64File();
            Assert(pe64.GetAlignment(ulong.MaxValue, 0x1000) == ulong.MaxValue, "Pe64File.GetAlignment must not overflow ulong.MaxValue.");
        }

        private static byte[] EncodeSteamXorBlock(uint key, uint[] plainDwords)
        {
            var buf = new byte[plainDwords.Length * 4];
            var curKey = key;
            for (var i = 0; i < plainDwords.Length; i++)
            {
                var cipher = plainDwords[i] ^ curKey;
                Buffer.BlockCopy(BitConverter.GetBytes(cipher), 0, buf, i * 4, 4);
                curKey = cipher;
            }
            return buf;
        }

        private static void TestRebuildSectionsSizeOfImageAndStripCertificate()
        {
            var tmp = Path.GetTempFileName();
            try
            {
                var gameOverlay = Encoding.ASCII.GetBytes("GAME_OVERLAY_DATA");
                var fakeCert = Encoding.ASCII.GetBytes("FAKE_CERT_BYTES_");
                var rawEnd = 0x600u;
                var certOffset = rawEnd + (uint)gameOverlay.Length;

                var dos = new NativeApi64.ImageDosHeader64 { e_magic = 0x5A4D, e_lfanew = 0x40 };
                var nt = new NativeApi64.ImageNtHeaders64
                {
                    Signature = 0x00004550,
                    FileHeader = new NativeApi64.ImageFileHeader64
                    {
                        Machine = (ushort)NativeApi64.MachineType.X64,
                        NumberOfSections = 2,
                        SizeOfOptionalHeader = (ushort)Marshal.SizeOf(typeof(NativeApi64.ImageOptionalHeader64))
                    },
                    OptionalHeader = new NativeApi64.ImageOptionalHeader64
                    {
                        Magic = (NativeApi64.MagicType)0x20B,
                        SectionAlignment = 0x1000,
                        FileAlignment = 0x200,
                        ImageBase = 0x140000000UL,
                        CertificateTable = new NativeApi64.ImageDataDirectory64
                        {
                            VirtualAddress = certOffset,
                            Size = (uint)fakeCert.Length
                        }
                    }
                };
                var textSec = new NativeApi64.ImageSectionHeader64
                {
                    Name = ".text\0\0\0".ToCharArray(),
                    VirtualSize = 0x200,
                    VirtualAddress = 0x1000,
                    SizeOfRawData = 0x200,
                    PointerToRawData = 0x200
                };
                // Trailing section with VirtualSize = 0 but SizeOfRawData = 0x200
                var dataSec = new NativeApi64.ImageSectionHeader64
                {
                    Name = ".rdata\0\0".ToCharArray(),
                    VirtualSize = 0,
                    VirtualAddress = 0x2000,
                    SizeOfRawData = 0x200,
                    PointerToRawData = 0x400
                };

                var buf = new byte[rawEnd + gameOverlay.Length + fakeCert.Length];
                var dosBytes = Pe64Helpers.GetStructureBytes(dos);
                var ntBytes = Pe64Helpers.GetStructureBytes(nt);
                var s1Bytes = Pe64Helpers.GetStructureBytes(textSec);
                var s2Bytes = Pe64Helpers.GetStructureBytes(dataSec);
                Buffer.BlockCopy(dosBytes, 0, buf, 0, dosBytes.Length);
                Buffer.BlockCopy(ntBytes, 0, buf, 0x40, ntBytes.Length);
                var secOff = 0x40 + ntBytes.Length;
                Buffer.BlockCopy(s1Bytes, 0, buf, secOff, s1Bytes.Length);
                Buffer.BlockCopy(s2Bytes, 0, buf, secOff + s1Bytes.Length, s2Bytes.Length);
                Buffer.BlockCopy(gameOverlay, 0, buf, (int)rawEnd, gameOverlay.Length);
                Buffer.BlockCopy(fakeCert, 0, buf, (int)certOffset, fakeCert.Length);
                File.WriteAllBytes(tmp, buf);

                var pe = new Pe64File(tmp);
                Assert(pe.Parse(), "Synthetic PE64 with CertificateTable and overlay should parse.");
                pe.RebuildSections(realign: false);

                Assert(pe.NtHeaders.OptionalHeader.SizeOfImage == 0x3000,
                    $"Expected SizeOfImage 0x3000 when trailing section has VirtualSize=0 and SizeOfRawData=0x200, got 0x{pe.NtHeaders.OptionalHeader.SizeOfImage:X}.");
                Assert(pe.NtHeaders.OptionalHeader.CertificateTable.VirtualAddress == 0 && pe.NtHeaders.OptionalHeader.CertificateTable.Size == 0,
                    "CertificateTable must be cleared after RebuildSections.");
                Assert(pe.OverlayData != null && pe.OverlayData.SequenceEqual(gameOverlay),
                    "Game overlay must be preserved while trailing Authenticode certificate bytes are stripped.");
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        private static string FindBuiltPluginsDirectory()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidate = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\Steamless\bin\x86\Release\Plugins"));
            if (!Directory.Exists(candidate))
                candidate = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\Steamless\bin\x86\Debug\Plugins"));
            return Directory.Exists(candidate) ? candidate : null;
        }

        private static void TestVariant31X64SignatureFallbackAndMultiTls()
        {
            var pluginsDir = FindBuiltPluginsDirectory();
            if (pluginsDir == null)
                return;

            var logService = new LoggingService();
            var plugins = PluginLoader.LoadPlugins(logService, pluginsDir);
            var var31x64 = plugins.FirstOrDefault(p => p.Name.IndexOf("3.1", StringComparison.OrdinalIgnoreCase) >= 0 && p.Name.IndexOf("x64", StringComparison.OrdinalIgnoreCase) >= 0);
            Assert(var31x64 != null, "Expected SteamStub Variant 3.1 x64 plugin to be loaded.");

            var tmpEp = Path.GetTempFileName();
            var tmpTls = Path.GetTempFileName();
            try
            {
                // Build XOR-encoded 0xF0 header with Signature = 0xC0DEC0DF at offset 4 (dword[0] = key, dword[1] = 0xC0DEC0DF ^ key)
                const uint xorKey = 0x13572468u;
                var plainDwords = new uint[0xF0 / 4];
                plainDwords[0] = xorKey;
                plainDwords[1] = 0xC0DEC0DFu;
                var encodedHeader = new byte[0xF0];
                Buffer.BlockCopy(BitConverter.GetBytes(xorKey), 0, encodedHeader, 0, 4);
                var restPlain = new uint[(0xF0 / 4) - 1];
                restPlain[0] = 0xC0DEC0DFu;
                var restEncoded = EncodeSteamXorBlock(xorKey, restPlain);
                Buffer.BlockCopy(restEncoded, 0, encodedHeader, 4, restEncoded.Length);

                // Case 1: EP fallback without any assembly stub patterns in .bind
                var peEp = BuildSyntheticPe64WithBind(epRva: 0x2000 + 0x100, tlsCallbacksRva: 0, bindPayloadOffset: 0x10, headerBytes: encodedHeader, tlsCallbackVAs: null);
                File.WriteAllBytes(tmpEp, peEp);
                Assert(var31x64.CanProcessFile(tmpEp), "Variant 3.1 x64 must detect stub via XOR header signature fallback even if stub asm patterns change.");

                // Case 2: Multi-TLS fallback where callback[0] is non-SteamStub and callback[1] carries the 0xC0DEC0DF header
                const ulong imageBase = 0x140000000UL;
                var peTls = BuildSyntheticPe64WithBind(
                    epRva: 0x1000,
                    tlsCallbacksRva: 0x1100,
                    bindPayloadOffset: 0x10,
                    headerBytes: encodedHeader,
                    tlsCallbackVAs: new[] { imageBase + 0x1020, imageBase + 0x2000 + 0x100 });
                File.WriteAllBytes(tmpTls, peTls);
                Assert(var31x64.CanProcessFile(tmpTls), "Variant 3.1 x64 must detect stub on secondary TLS callback (TlsCallbacks[1]).");
            }
            finally
            {
                if (File.Exists(tmpEp)) File.Delete(tmpEp);
                if (File.Exists(tmpTls)) File.Delete(tmpTls);
            }
        }

        private static byte[] BuildSyntheticPe64WithBind(uint epRva, uint tlsCallbacksRva, int bindPayloadOffset, byte[] headerBytes, ulong[] tlsCallbackVAs)
        {
            const ulong imageBase = 0x140000000UL;
            var dos = new NativeApi64.ImageDosHeader64 { e_magic = 0x5A4D, e_lfanew = 0x40 };
            var nt = new NativeApi64.ImageNtHeaders64
            {
                Signature = 0x00004550,
                FileHeader = new NativeApi64.ImageFileHeader64
                {
                    Machine = (ushort)NativeApi64.MachineType.X64,
                    NumberOfSections = 2,
                    SizeOfOptionalHeader = (ushort)Marshal.SizeOf(typeof(NativeApi64.ImageOptionalHeader64))
                },
                OptionalHeader = new NativeApi64.ImageOptionalHeader64
                {
                    Magic = (NativeApi64.MagicType)0x20B,
                    AddressOfEntryPoint = epRva,
                    SectionAlignment = 0x1000,
                    FileAlignment = 0x200,
                    ImageBase = imageBase,
                    TLSTable = tlsCallbacksRva != 0
                        ? new NativeApi64.ImageDataDirectory64 { VirtualAddress = 0x1080, Size = 0x28 }
                        : default(NativeApi64.ImageDataDirectory64)
                }
            };
            var textSec = new NativeApi64.ImageSectionHeader64
            {
                Name = ".text\0\0\0".ToCharArray(),
                VirtualSize = 0x200,
                VirtualAddress = 0x1000,
                SizeOfRawData = 0x200,
                PointerToRawData = 0x200
            };
            var bindSec = new NativeApi64.ImageSectionHeader64
            {
                Name = ".bind\0\0\0".ToCharArray(),
                VirtualSize = 0x400,
                VirtualAddress = 0x2000,
                SizeOfRawData = 0x400,
                PointerToRawData = 0x400
            };

            var buf = new byte[0x800];
            var dosBytes = Pe64Helpers.GetStructureBytes(dos);
            var ntBytes = Pe64Helpers.GetStructureBytes(nt);
            var s1Bytes = Pe64Helpers.GetStructureBytes(textSec);
            var s2Bytes = Pe64Helpers.GetStructureBytes(bindSec);
            Buffer.BlockCopy(dosBytes, 0, buf, 0, dosBytes.Length);
            Buffer.BlockCopy(ntBytes, 0, buf, 0x40, ntBytes.Length);
            var secOff = 0x40 + ntBytes.Length;
            Buffer.BlockCopy(s1Bytes, 0, buf, secOff, s1Bytes.Length);
            Buffer.BlockCopy(s2Bytes, 0, buf, secOff + s1Bytes.Length, s2Bytes.Length);

            // Place XOR-encoded 0xF0 header right before RVA 0x2100 (file offset 0x400 + 0x100 - 0xF0 = 0x410)
            Buffer.BlockCopy(headerBytes, 0, buf, 0x400 + bindPayloadOffset, headerBytes.Length);

            if (tlsCallbacksRva != 0 && tlsCallbackVAs != null)
            {
                // Write TLS directory at RVA 0x1080 -> file offset 0x280
                var tlsDir = new NativeApi64.ImageTlsDirectory64
                {
                    AddressOfCallBacks = imageBase + tlsCallbacksRva
                };
                var tlsDirBytes = Pe64Helpers.GetStructureBytes(tlsDir);
                Buffer.BlockCopy(tlsDirBytes, 0, buf, 0x280, tlsDirBytes.Length);

                // Write TLS callbacks array at RVA 0x1100 -> file offset 0x300
                var cbOffset = 0x200 + (int)(tlsCallbacksRva - 0x1000);
                for (var i = 0; i < tlsCallbackVAs.Length; i++)
                {
                    Buffer.BlockCopy(BitConverter.GetBytes(tlsCallbackVAs[i]), 0, buf, cbOffset + (i * 8), 8);
                }
            }

            return buf;
        }

        private static void TestCliUpdateResilienceOptions()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var cliPath = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\Steamless\bin\x86\Release\Steamless.CLI.exe"));
            if (!File.Exists(cliPath))
                cliPath = Path.GetFullPath(Path.Combine(baseDir, @"..\..\..\..\Steamless\bin\x86\Debug\Steamless.CLI.exe"));
            if (!File.Exists(cliPath))
                return;

            var workDir = Path.Combine(Path.GetTempPath(), "SteamlessCliTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDir);
            try
            {
                var dummyExe = Path.Combine(workDir, "game.exe");
                var origPath = dummyExe + ".orig";
                var originalContent = Encoding.ASCII.GetBytes("ORIGINAL_BINARY_CONTENT");
                var modifiedContent = Encoding.ASCII.GetBytes("UNPACKED_BINARY_CONTENT");
                File.WriteAllBytes(dummyExe, modifiedContent);
                File.WriteAllBytes(origPath, originalContent);

                // 1) --check on non-SteamStub file must return exit code 2
                var checkCode = RunCli(cliPath, $"--quiet --check \"{dummyExe}\"");
                Assert(checkCode == 2, $"Expected --check exit code 2 for non-SteamStub file, got {checkCode}.");

                // 2) Mutually exclusive options (--check --inplace) must return exit code 1
                var conflictCode = RunCli(cliPath, $"--quiet --check --inplace \"{dummyExe}\"");
                Assert(conflictCode == 1, $"Expected exit code 1 for conflicting options, got {conflictCode}.");

                // 3) --restore must atomically restore .orig into target while preserving .orig
                var restoreCode = RunCli(cliPath, $"--quiet --restore \"{dummyExe}\"");
                Assert(restoreCode == 0, $"Expected --restore exit code 0, got {restoreCode}.");
                Assert(File.ReadAllBytes(dummyExe).SequenceEqual(originalContent), "Restored file content must match .orig.");
                Assert(File.Exists(origPath), ".orig backup must be preserved after --restore.");
            }
            finally
            {
                if (Directory.Exists(workDir))
                    Directory.Delete(workDir, recursive: true);
            }
        }

        private static int RunCli(string cliPath, string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = cliPath,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using (var proc = Process.Start(psi))
            {
                proc.StandardOutput.ReadToEnd();
                proc.StandardError.ReadToEnd();
                proc.WaitForExit(15000);
                return proc.ExitCode;
            }
        }
    }
}
