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
    }
}
