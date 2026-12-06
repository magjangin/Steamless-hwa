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

namespace Steamless
{
    using System;
    using System.Collections.Concurrent;
    using System.IO;
    using System.Reflection;

    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App
    {
        private static readonly ConcurrentDictionary<string, Assembly> s_AssemblyCache = new ConcurrentDictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Default Constructor
        /// </summary>
        public App()
        {
            // Override the assembly resolve event..
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
        }

        /// <summary>
        /// Assembly resolve override to allow loading of embedded modules.
        /// </summary>
        /// <param name="sender">The event sender.</param>
        /// <param name="args">The resolve event arguments.</param>
        /// <returns>The resolved assembly, or <c>null</c> if not found.</returns>
        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            // Obtain the name of the assembly being loaded..
            var commaIndex = args.Name.IndexOf(",", StringComparison.InvariantCultureIgnoreCase);
            var name = commaIndex >= 0 ? args.Name.Substring(0, commaIndex) : args.Name.Replace(".dll", "");

            // Ignore resource assembly loading..
            if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                return null;

            return s_AssemblyCache.GetOrAdd(name, key =>
            {
                var execAsm = Assembly.GetExecutingAssembly();
                var entryNs = execAsm.EntryPoint?.DeclaringType?.Namespace ?? typeof(App).Namespace;
                var fullName = $"{entryNs}.Embedded.{new AssemblyName(args.Name).Name}.dll";

                using (var stream = execAsm.GetManifestResourceStream(fullName))
                {
                    // If not embedded try to load from the plugin folder..
                    if (stream == null)
                    {
                        var file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins", key + ".dll");
                        return File.Exists(file) ? Assembly.Load(File.ReadAllBytes(file)) : null;
                    }

                    // Read the full embedded resource stream safely..
                    var data = new byte[stream.Length];
                    var offset = 0;
                    while (offset < data.Length)
                    {
                        var read = stream.Read(data, offset, data.Length - offset);
                        if (read == 0)
                            break;
                        offset += read;
                    }

                    return Assembly.Load(data);
                }
            });
        }
    }
}