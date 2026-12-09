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

namespace Steamless.API.Crypto
{
    using System;
    using System.IO;
    using System.Security.Cryptography;

    /// <summary>
    /// Provides AES encryption/decryption helpers for SteamStub unpacking.
    /// </summary>
    public class AesHelper : IDisposable
    {
        /// <summary>
        /// Internal original key set by the user of this class.
        /// </summary>
        private readonly byte[] m_OriginalKey;

        /// <summary>
        /// Internal original iv set by the user of this class.
        /// </summary>
        private readonly byte[] m_OriginalIv;

        /// <summary>
        /// Internal AES crypto provider.
        /// </summary>
        private AesCryptoServiceProvider m_AesCryptoProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="AesHelper"/> class.
        /// </summary>
        /// <param name="key">The AES key bytes.</param>
        /// <param name="iv">The initialization vector bytes.</param>
        /// <param name="mode">The cipher mode to use.</param>
        /// <param name="padding">The padding mode to use.</param>
        public AesHelper(byte[] key, byte[] iv, CipherMode mode = CipherMode.ECB, PaddingMode padding = PaddingMode.None)
        {
            if (key == null)
                throw new ArgumentNullException(nameof(key));
            if (iv == null)
                throw new ArgumentNullException(nameof(iv));

            // Store defensive copies of the original key and iv..
            this.m_OriginalKey = (byte[])key.Clone();
            this.m_OriginalIv = (byte[])iv.Clone();

            // Create the AES crypto provider..
            this.m_AesCryptoProvider = new AesCryptoServiceProvider
            {
                Key = this.m_OriginalKey,
                IV = this.m_OriginalIv,
                Mode = mode,
                Padding = padding
            };
        }

        /// <summary>
        /// Default Deconstructor
        /// </summary>
        ~AesHelper()
        {
            this.Dispose(false);
        }

        /// <summary>
        /// IDispose implementation.
        /// </summary>
        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Releases the unmanaged resources used by the <see cref="AesHelper"/> and optionally releases the managed resources.
        /// </summary>
        /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.m_AesCryptoProvider?.Dispose();
                this.m_AesCryptoProvider = null;
            }
        }

        /// <summary>
        /// Rebuilds the current iv (or the one given).
        /// </summary>
        /// <param name="iv">Optional IV bytes to transform; if <c>null</c>, uses the stored IV.</param>
        /// <returns><c>true</c> if the IV was rebuilt successfully; otherwise, <c>false</c>.</returns>
        public bool RebuildIv(byte[] iv = null)
        {
            if (this.m_AesCryptoProvider == null)
                return false;

            // Use the current iv if none is set..
            if (iv == null)
                iv = this.m_OriginalIv;

            if (iv.Length < this.m_OriginalIv.Length)
                return false;

            try
            {
                using (var decryptor = this.m_AesCryptoProvider.CreateDecryptor())
                {
                    var transformed = new byte[this.m_OriginalIv.Length];
                    var written = decryptor.TransformBlock(iv, 0, iv.Length, transformed, 0);
                    if (written > 0)
                    {
                        Buffer.BlockCopy(transformed, 0, this.m_OriginalIv, 0, Math.Min(written, this.m_OriginalIv.Length));
                        return true;
                    }
                    return false;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Decrypts the given data using the given mode and padding.
        /// </summary>
        /// <param name="data">The encrypted byte array.</param>
        /// <param name="mode">The cipher mode for decryption.</param>
        /// <param name="padding">The padding mode for decryption.</param>
        /// <returns>The decrypted byte array, or <c>null</c> if decryption fails.</returns>
        public byte[] Decrypt(byte[] data, CipherMode mode, PaddingMode padding)
        {
            if (data == null || this.m_AesCryptoProvider == null)
                return null;

            try
            {
                // Update the mode and padding for the decryption..
                this.m_AesCryptoProvider.Mode = mode;
                this.m_AesCryptoProvider.Padding = padding;

                // Create the decryptor and decrypt into a pre-sized memory stream..
                using (var decryptor = this.m_AesCryptoProvider.CreateDecryptor(this.m_OriginalKey, this.m_OriginalIv))
                using (var mStream = new MemoryStream(data))
                using (var cStream = new CryptoStream(mStream, decryptor, CryptoStreamMode.Read))
                using (var outStream = new MemoryStream(data.Length))
                {
                    cStream.CopyTo(outStream);
                    return outStream.ToArray();
                }
            }
            catch
            {
                return null;
            }
        }
    }
}