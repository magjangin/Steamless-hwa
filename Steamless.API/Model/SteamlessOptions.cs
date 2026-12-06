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

namespace Steamless.API.Model
{
    /// <summary>
    /// Represents configurable options passed to Steamless unpacker plugins.
    /// </summary>
    public class SteamlessOptions : NotifiableModel
    {
        private bool m_VerboseOutput = true;
        private bool m_KeepBindSection;
        private bool m_DumpPayloadToDisk;
        private bool m_DumpSteamDrmpToDisk;
        private bool m_UseExperimentalFeatures;
        private bool m_DontRealignSections = true;
        private bool m_ZeroDosStubData = true;
        private bool m_RecalculateFileChecksum;

        /// <summary>
        /// Default Constructor
        /// </summary>
        public SteamlessOptions()
        {
        }

        private bool SetBool(ref bool field, bool value, string propertyName)
        {
            if (field == value)
                return false;

            field = value;
            this.OnPropertyChanged(propertyName);
            return true;
        }

        /// <summary>
        /// Gets or sets the verbose output option value.
        /// </summary>
        public bool VerboseOutput
        {
            get => this.m_VerboseOutput;
            set => this.SetBool(ref this.m_VerboseOutput, value, nameof(this.VerboseOutput));
        }

        /// <summary>
        /// Gets or sets the keep bind section option value.
        /// </summary>
        public bool KeepBindSection
        {
            get => this.m_KeepBindSection;
            set => this.SetBool(ref this.m_KeepBindSection, value, nameof(this.KeepBindSection));
        }

        /// <summary>
        /// Gets or sets the dump payload to disk option value.
        /// </summary>
        public bool DumpPayloadToDisk
        {
            get => this.m_DumpPayloadToDisk;
            set => this.SetBool(ref this.m_DumpPayloadToDisk, value, nameof(this.DumpPayloadToDisk));
        }

        /// <summary>
        /// Gets or sets the dump SteamDRMP.dll to disk option value.
        /// </summary>
        public bool DumpSteamDrmpToDisk
        {
            get => this.m_DumpSteamDrmpToDisk;
            set => this.SetBool(ref this.m_DumpSteamDrmpToDisk, value, nameof(this.DumpSteamDrmpToDisk));
        }

        /// <summary>
        /// Gets or sets the use experimental features option value.
        /// </summary>
        public bool UseExperimentalFeatures
        {
            get => this.m_UseExperimentalFeatures;
            set => this.SetBool(ref this.m_UseExperimentalFeatures, value, nameof(this.UseExperimentalFeatures));
        }

        /// <summary>
        /// Gets or sets the don't realign sections option value.
        /// </summary>
        public bool DontRealignSections
        {
            get => this.m_DontRealignSections;
            set => this.SetBool(ref this.m_DontRealignSections, value, nameof(this.DontRealignSections));
        }

        /// <summary>
        /// Gets or sets if the DOS stub data should be zeroed.
        /// </summary>
        public bool ZeroDosStubData
        {
            get => this.m_ZeroDosStubData;
            set => this.SetBool(ref this.m_ZeroDosStubData, value, nameof(this.ZeroDosStubData));
        }

        /// <summary>
        /// Gets or sets if the file checksum should be recalculated.
        /// </summary>
        public bool RecalculateFileChecksum
        {
            get => this.m_RecalculateFileChecksum;
            set => this.SetBool(ref this.m_RecalculateFileChecksum, value, nameof(this.RecalculateFileChecksum));
        }
    }
}