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

namespace Steamless.CLI
{
    using Steamless.API;
    using Steamless.API.Events;
    using Steamless.API.Model;
    using Steamless.API.Services;
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Reflection;

    internal class Program
    {
        private static readonly ConcurrentDictionary<string, Assembly> s_AssemblyCache = new ConcurrentDictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        /// <summary>
        /// Steamless API Version
        /// 
        /// Main define for this is within DataService.cs and should match that value.
        /// </summary>
        private static readonly Version SteamlessApiVersion = new Version(1, 0);

        /// <summary>
        /// Prints the Steamless header information.
        /// </summary>
        static void PrintHeader()
        {
            Console.WriteLine("  _________ __                        .__                        ");
            Console.WriteLine(" /   _____//  |_  ____ _____    _____ |  |   ____   ______ ______");
            Console.WriteLine(" \\_____  \\\\   __\\/ __ \\\\__  \\  /     \\|  | _/ __ \\ /  ___//  ___/");
            Console.WriteLine(" /        \\|  | \\  ___/ / __ \\|  Y Y  \\  |_\\  ___/ \\___ \\ \\___ \\ ");
            Console.WriteLine("/_______  /|__|  \\___  >____  /__|_|  /____/\\___  >____  >____  >");
            Console.WriteLine("        \\/           \\/     \\/      \\/          \\/     \\/     \\/ \n");
            Console.WriteLine("Steamless - SteamStub DRM Remover");
            Console.WriteLine("by atom0s\n");
            Console.WriteLine("GitHub    : https://github.com/atom0s/Steamless");
            Console.WriteLine("Homepage  : https://atom0s.com");
            Console.WriteLine("Donations : https://paypal.me/atom0s");
            Console.WriteLine("Donations : https://github.com/sponsors/atom0s");
            Console.WriteLine("Donations : https://patreon.com/atom0s\n");
        }

        /// <summary>
        /// Prints the Steamless command line help information.
        /// </summary>
        static void PrintHelp()
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("    Steamless.CLI.exe [options] [file]\n\n");
            Console.WriteLine("Options:");
            Console.WriteLine("    --quiet          - Disables output of debug log messages.");
            Console.WriteLine("    --keepbind       - Keeps the .bind section in the unpacked file.");
            Console.WriteLine("    --keepstub       - Keeps the DOS stub in the unpacked file.");
            Console.WriteLine("    --dumppayload    - Dumps the stub payload to disk.");
            Console.WriteLine("    --dumpdrmp       - Dumps the SteamDRMP.dll to disk.");
            Console.WriteLine("    --realign        - Realigns the unpacked file sections.");
            Console.WriteLine("    --recalcchecksum - Recalculates the unpacked file checksum.");
            Console.WriteLine("    --exp            - Use experimental features.");
            Console.WriteLine("    --file <path>    - Specifies the input file path.");
            Console.WriteLine("    -h, --help       - Displays this help message.");
        }

        /// <summary>
        /// Obtains a list of available Steamless plugins.
        /// </summary>
        /// <param name="logService">The logging service passed to initialized plugins.</param>
        /// <returns>A sorted list of initialized plugins.</returns>
        static List<SteamlessPlugin> GetSteamlessPlugins(LoggingService logService)
        {
            try
            {
                // The list of valid plugins..
                var plugins = new List<SteamlessPlugin>();

                // Build a path to the plugins folder..
                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins");
                if (!Directory.Exists(path))
                {
                    Debug.WriteLine($"Plugins directory not found: {path}");
                    return plugins;
                }

                // Loop the DLL files and attempt to load them..
                foreach (var dll in Directory.GetFiles(path, "*.dll"))
                {
                    // Skip the Steamless.API.dll file..
                    if (dll.IndexOf("steamless.api.dll", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    try
                    {
                        // Load the assembly..
                        var asm = Assembly.Load(File.ReadAllBytes(dll));

                        // Locate the class inheriting the plugin base..
                        var baseClass = asm.GetTypes().SingleOrDefault(t => t.BaseType == typeof(SteamlessPlugin));
                        if (baseClass == null)
                            continue;

                        // Locate the SteamlessApiVersion attribute on the base class..
                        var baseAttr = baseClass.GetCustomAttributes(typeof(SteamlessApiVersionAttribute), false);
                        if (baseAttr.Length == 0)
                            continue;

                        // Validate the interface version..
                        var apiVersion = (SteamlessApiVersionAttribute)baseAttr[0];
                        if (apiVersion.Version != SteamlessApiVersion)
                            continue;

                        // Create an instance of the plugin..
                        var plugin = (SteamlessPlugin)Activator.CreateInstance(baseClass);
                        if (!plugin.Initialize(logService))
                            continue;

                        plugins.Add(plugin);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Failed to load plugin {Path.GetFileName(dll)}: {ex.Message}");
                    }
                }

                // Order the plugins by their name..
                return plugins.OrderBy(p => p.Name).ToList();
            }
            catch
            {
                return new List<SteamlessPlugin>();
            }
        }

        /// <summary>
        /// Application entry point.
        /// </summary>
        /// <param name="args"></param>
        static int Main(string[] args)
        {
            // AssemblyResolve override to load modules from the Plugins folder..
            AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
            {
                // Obtain the name of the assembly being loaded..
                var commaIndex = e.Name.IndexOf(",", StringComparison.InvariantCultureIgnoreCase);
                var name = commaIndex >= 0 ? e.Name.Substring(0, commaIndex) : e.Name.Replace(".dll", "");

                // Ignore resource assembly loading..
                if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                    return null;

                return s_AssemblyCache.GetOrAdd(name, key =>
                {
                    var execAsm = Assembly.GetExecutingAssembly();
                    var entryNs = execAsm.EntryPoint?.DeclaringType?.Namespace ?? typeof(Program).Namespace;
                    var fullName = $"{entryNs}.Embedded.{new AssemblyName(e.Name).Name}.dll";

                    using (var stream = execAsm.GetManifestResourceStream(fullName))
                    {
                        // If not embedded try to load from the plugin folder..
                        if (stream == null)
                        {
                            var f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins", key + ".dll");
                            return File.Exists(f) ? Assembly.Load(File.ReadAllBytes(f)) : null;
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
            };

            return Program.Run(args);
        }

        /// <summary>
        /// Runs the Steamless command line operations.
        /// </summary>
        /// <param name="args">Command line arguments.</param>
        /// <returns>Exit code (0 on success, 1 on failure).</returns>
        static int Run(string[] args)
        {
            var logService = new LoggingService();
            var opts = new SteamlessOptions();
            var file = string.Empty;

            // Prepare the logging service..
            logService.AddLogMessage += (sender, e) =>
            {
                if (e == null || (!opts.VerboseOutput && e.MessageType == LogMessageType.Debug))
                    return;

                var formatted = e.Message;
                try
                {
                    var prefix = sender != null ? sender.GetType().Assembly.GetName().Name : "Steamless";
                    formatted = $"[{prefix}] {e.Message}";
                }
                catch
                {
                }

                Console.WriteLine(formatted);
            };

            // Print the program header..
            Program.PrintHeader();

            // Process command line arguments for the various Steamless options..
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                switch (arg.ToLowerInvariant())
                {
                    case "--quiet":
                        opts.VerboseOutput = false;
                        break;
                    case "--keepbind":
                        opts.KeepBindSection = true;
                        break;
                    case "--keepstub":
                        opts.ZeroDosStubData = false;
                        break;
                    case "--dumppayload":
                        opts.DumpPayloadToDisk = true;
                        break;
                    case "--dumpdrmp":
                        opts.DumpSteamDrmpToDisk = true;
                        break;
                    case "--realign":
                        opts.DontRealignSections = false;
                        break;
                    case "--recalcchecksum":
                        opts.RecalculateFileChecksum = true;
                        break;
                    case "--exp":
                        opts.UseExperimentalFeatures = true;
                        break;
                    case "--help":
                    case "-h":
                    case "/?":
                        Program.PrintHelp();
                        return 0;
                    case "--file":
                        if (i + 1 >= args.Length)
                        {
                            logService.OnAddLogMessage(null, new LogMessageEventArgs("Missing file path after --file.", LogMessageType.Error));
                            return 1;
                        }
                        file = args[++i];
                        break;
                    default:
                        if (arg.StartsWith("-", StringComparison.Ordinal))
                        {
                            logService.OnAddLogMessage(null, new LogMessageEventArgs($"Unknown option: {arg}", LogMessageType.Error));
                            Program.PrintHelp();
                            return 1;
                        }
                        file = arg;
                        break;
                }
            }

            // Ensure an input file was given..
            if (string.IsNullOrEmpty(file))
            {
                Program.PrintHelp();
                return 1;
            }

            // Ensure the input file exists..
            if (!File.Exists(file))
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs("Invalid input file given; cannot continue.", LogMessageType.Error));
                return 1;
            }

            // Collect the list of available plugins..
            var plugins = GetSteamlessPlugins(logService);
            plugins.ForEach(p => logService.OnAddLogMessage(null, new LogMessageEventArgs($"Loaded plugin: {p.Name} - by {p.Author} (v.{p.Version})", LogMessageType.Success)));

            // Ensure plugins were found and loaded..
            if (plugins.Count == 0)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs("No plugins were loaded; be sure to fully extract Steamless before running!", LogMessageType.Error));
                return 1;
            }

            // Loop through the plugins and try to unpack the file..
            foreach (var p in plugins)
            {
                // Check if the plugin can process the file..
                if (p.CanProcessFile(file))
                {
                    var ret = p.ProcessFile(file, opts);

                    logService.OnAddLogMessage(null, !ret
                        ? new LogMessageEventArgs("Failed to unpack file.", LogMessageType.Error)
                        : new LogMessageEventArgs("Successfully unpacked file!", LogMessageType.Success));

                    if (ret) return 0;
                }
            }

            logService.OnAddLogMessage(null, new LogMessageEventArgs("All unpackers failed to unpack file.", LogMessageType.Error));
            return 1;
        }
    }
}