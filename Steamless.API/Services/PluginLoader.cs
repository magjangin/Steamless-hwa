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

namespace Steamless.API.Services
{
    using Model;
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Reflection;

    /// <summary>
    /// Provides shared plugin discovery, validation, and assembly resolution for Steamless hosts (GUI and CLI).
    /// </summary>
    public static class PluginLoader
    {
        /// <summary>
        /// The Steamless API version supported by this host.
        /// </summary>
        public static readonly Version SupportedApiVersion = new Version(1, 0);

        private static readonly ConcurrentDictionary<string, Assembly> s_AssemblyCache = new ConcurrentDictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Loads and initializes all valid <see cref="SteamlessPlugin"/> implementations from the <c>Plugins</c> directory.
        /// </summary>
        /// <param name="logService">The logging service passed to initialized plugins.</param>
        /// <param name="pluginsDirectory">Optional custom plugins directory; defaults to <c>BaseDirectory\Plugins</c>.</param>
        /// <returns>A list of initialized plugins sorted by <see cref="SteamlessPlugin.Name"/>.</returns>
        public static List<SteamlessPlugin> LoadPlugins(LoggingService logService, string pluginsDirectory = null)
        {
            var plugins = new List<SteamlessPlugin>();

            try
            {
                var path = string.IsNullOrEmpty(pluginsDirectory)
                    ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins")
                    : pluginsDirectory;

                if (!Directory.Exists(path))
                {
                    Debug.WriteLine($"Plugins directory not found: {path}");
                    return plugins;
                }

                foreach (var dll in Directory.GetFiles(path, "*.dll"))
                {
                    if (dll.IndexOf("steamless.api.dll", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    try
                    {
                        var asmName = Path.GetFileNameWithoutExtension(dll);
                        var asm = s_AssemblyCache.TryGetValue(asmName, out var cached)
                            ? cached
                            : Assembly.Load(File.ReadAllBytes(dll));

                        if (asm == null)
                            continue;

                        s_AssemblyCache.TryAdd(asmName, asm);

                        Type[] types;
                        try
                        {
                            types = asm.GetTypes();
                        }
                        catch (ReflectionTypeLoadException rtle)
                        {
                            types = rtle.Types.Where(t => t != null).ToArray();
                        }

                        var pluginTypes = types.Where(t => !t.IsAbstract && typeof(SteamlessPlugin).IsAssignableFrom(t)).ToList();
                        if (pluginTypes.Count == 0)
                        {
                            Debug.WriteLine($"Failed to load plugin; could not find SteamlessPlugin class. ({Path.GetFileName(dll)})");
                            continue;
                        }

                        foreach (var baseClass in pluginTypes)
                        {
                            var baseAttr = baseClass.GetCustomAttributes(typeof(SteamlessApiVersionAttribute), false);
                            if (baseAttr.Length == 0)
                            {
                                Debug.WriteLine($"Failed to load plugin; could not find SteamlessApiVersion attribute. ({Path.GetFileName(dll)})");
                                continue;
                            }

                            var apiVersion = (SteamlessApiVersionAttribute)baseAttr[0];
                            if (apiVersion.Version != SupportedApiVersion)
                            {
                                Debug.WriteLine($"Failed to load plugin; invalid API version is being used. ({Path.GetFileName(dll)})");
                                continue;
                            }

                            var plugin = (SteamlessPlugin)Activator.CreateInstance(baseClass);
                            if (!plugin.Initialize(logService))
                            {
                                Debug.WriteLine($"Failed to load plugin; plugin failed to initialize. ({Path.GetFileName(dll)})");
                                continue;
                            }

                            plugins.Add(plugin);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Failed to load DLL as a Steamless plugin ({Path.GetFileName(dll)}): {ex.Message}");
                    }
                }

                return plugins.OrderBy(p => p.Name).ToList();
            }
            catch
            {
                return plugins;
            }
        }

        /// <summary>
        /// Resolves assemblies from embedded resources of <paramref name="hostAssembly"/> or the <c>Plugins</c> folder.
        /// </summary>
        /// <param name="hostAssembly">The host assembly containing optional embedded DLL resources.</param>
        /// <param name="fallbackNamespace">Fallback namespace when <c>EntryPoint</c> is unavailable.</param>
        /// <param name="args">The <see cref="ResolveEventArgs"/> describing the requested assembly.</param>
        /// <returns>The resolved <see cref="Assembly"/>, or <c>null</c> if not found.</returns>
        public static Assembly ResolveAssembly(Assembly hostAssembly, string fallbackNamespace, ResolveEventArgs args)
        {
            if (args == null || string.IsNullOrEmpty(args.Name))
                return null;

            var commaIndex = args.Name.IndexOf(",", StringComparison.InvariantCultureIgnoreCase);
            var name = commaIndex >= 0 ? args.Name.Substring(0, commaIndex) : args.Name.Replace(".dll", "");

            if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                return null;

            if (s_AssemblyCache.TryGetValue(name, out var cached))
                return cached;

            var entryNs = hostAssembly?.EntryPoint?.DeclaringType?.Namespace ?? fallbackNamespace;
            var fullName = $"{entryNs}.Embedded.{new AssemblyName(args.Name).Name}.dll";
            Assembly resolved;

            using (var stream = hostAssembly?.GetManifestResourceStream(fullName))
            {
                if (stream == null)
                {
                    var file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins", name + ".dll");
                    resolved = File.Exists(file) ? Assembly.Load(File.ReadAllBytes(file)) : null;
                }
                else
                {
                    var data = new byte[stream.Length];
                    var offset = 0;
                    while (offset < data.Length)
                    {
                        var read = stream.Read(data, offset, data.Length - offset);
                        if (read == 0)
                            break;
                        offset += read;
                    }

                    resolved = Assembly.Load(data);
                }
            }

            if (resolved != null)
                s_AssemblyCache.TryAdd(name, resolved);

            return resolved;
        }
    }
}
