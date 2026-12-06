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

namespace Steamless.Model
{
    using API.Model;
    using API.Services;
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Threading.Tasks;
    using System.Windows;
    using ViewModel;

    public class DataService : IDataService
    {
        /// <summary>
        /// Obtains the version of Steamless.
        /// </summary>
        /// <returns>A task containing the entry assembly version.</returns>
        public Task<Version> GetSteamlessVersion()
        {
            try
            {
                var version = Assembly.GetExecutingAssembly().EntryPoint?.DeclaringType?.Assembly.GetName().Version ?? new Version(0, 0, 0, 0);
                return Task.FromResult(version);
            }
            catch
            {
                return Task.FromResult(new Version(0, 0, 0, 0));
            }
        }

        /// <summary>
        /// Obtains a list of available Steamless plugins.
        /// </summary>
        /// <returns>A task containing the initialized plugin list.</returns>
        public Task<List<SteamlessPlugin>> GetSteamlessPlugins()
        {
            return Task.Run(() =>
            {
                try
                {
                    var vml = Application.Current?.FindResource("ViewModelLocator") as ViewModelLocator;
                    if (vml == null)
                        return new List<SteamlessPlugin>();

                    return PluginLoader.LoadPlugins(vml.LoggingService);
                }
                catch
                {
                    return new List<SteamlessPlugin>();
                }
            });
        }
    }
}