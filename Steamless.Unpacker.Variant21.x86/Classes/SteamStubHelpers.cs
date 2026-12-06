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

namespace Steamless.Unpacker.Variant21.x86.Classes
{
    using Steamless.API.Crypto;

    /// <summary>
    /// Delegates SteamStub XOR and XTEA decryption operations to <see cref="SteamStubCrypto"/>.
    /// </summary>
    public static class SteamStubHelpers
    {
        /// <summary>
        /// Xor decrypts the given data starting with the given key, if any.
        /// </summary>
        public static uint SteamXor(ref byte[] data, uint size, uint key = 0)
            => SteamStubCrypto.SteamXor(ref data, size, key);

        /// <summary>
        /// The second pass of decryption for the SteamDRMP.dll file (XTEA).
        /// </summary>
        public static void SteamDrmpDecryptPass2(ref uint[] res, uint[] keys, uint v1, uint v2, uint n = 32)
            => SteamStubCrypto.SteamDrmpDecryptPass2(ref res, keys, v1, v2, n);

        /// <summary>
        /// The first pass of the decryption for the SteamDRMP.dll file.
        /// </summary>
        public static void SteamDrmpDecryptPass1(ref byte[] data, uint size, uint[] keys)
            => SteamStubCrypto.SteamDrmpDecryptPass1(ref data, size, keys);
    }
}