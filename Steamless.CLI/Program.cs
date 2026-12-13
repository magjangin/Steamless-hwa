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
    using Steamless.API.Events;
    using Steamless.API.Model;
    using Steamless.API.Services;
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;

    internal class Program
    {
        private static readonly ConcurrentDictionary<string, Assembly> s_AssemblyCache = new ConcurrentDictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);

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
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            Console.WriteLine($"Steamless-hwa v{version} - SteamStub DRM Remover");
            Console.WriteLine("by atom0s (maintained by Hwa-young-wang)\n");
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
            Console.WriteLine("    --check          - Checks if the file has SteamStub DRM without unpacking (exit 0=detected, 2=none).");
            Console.WriteLine("    --inplace        - Atomically backs up the original file (.orig) and replaces it with the unpacked file.");
            Console.WriteLine("    --restore        - Restores the target file from its .orig backup (preserving .orig).");
            Console.WriteLine("    --file <path>    - Specifies the input file path.");
            Console.WriteLine("    -v, --version    - Displays the Steamless CLI version.");
            Console.WriteLine("    -h, --help       - Displays this help message.");
        }

        /// <summary>
        /// Obtains a list of available Steamless plugins.
        /// </summary>
        /// <param name="logService">The logging service passed to initialized plugins.</param>
        /// <returns>A sorted list of initialized plugins.</returns>
        static List<SteamlessPlugin> GetSteamlessPlugins(LoggingService logService)
        {
            return PluginLoader.LoadPlugins(logService);
        }

        /// <summary>
        /// Resolves assemblies from embedded resources or the Plugins folder without depending on Steamless.API.
        /// </summary>
        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs e)
        {
            var commaIndex = e.Name.IndexOf(",", StringComparison.InvariantCultureIgnoreCase);
            var name = commaIndex >= 0 ? e.Name.Substring(0, commaIndex) : e.Name.Replace(".dll", "");

            if (name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                return null;

            if (s_AssemblyCache.TryGetValue(name, out var cached))
                return cached;

            var execAsm = Assembly.GetExecutingAssembly();
            var entryNs = execAsm.EntryPoint?.DeclaringType?.Namespace ?? typeof(Program).Namespace;
            var fullName = $"{entryNs}.Embedded.{new AssemblyName(e.Name).Name}.dll";
            Assembly resolved;

            using (var stream = execAsm.GetManifestResourceStream(fullName))
            {
                if (stream == null)
                {
                    var f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins", name + ".dll");
                    resolved = File.Exists(f) ? Assembly.Load(File.ReadAllBytes(f)) : null;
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

        /// <summary>
        /// Application entry point.
        /// </summary>
        /// <param name="args"></param>
        static int Main(string[] args)
        {
            // AssemblyResolve override must not reference Steamless.API types before Steamless.API.dll is loaded..
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;

            return Program.Run(args);
        }

        /// <summary>
        /// Safely replaces <paramref name="targetFile"/> with <paramref name="unpackedFile"/> while preserving
        /// the initial original in <c>.orig</c> (or rotating subsequent updates into <c>.prev.bak</c>).
        /// Rolls back automatically if the replacement step fails.
        /// </summary>
        private static bool ReplaceInPlaceSafe(string targetFile, string unpackedFile, LoggingService logService)
        {
            if (!File.Exists(unpackedFile))
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs($"Expected unpacked file not found for --inplace: {unpackedFile}", LogMessageType.Error));
                return false;
            }

            var origPath = targetFile + ".orig";
            try
            {
                if (!File.Exists(origPath))
                {
                    File.Move(targetFile, origPath);
                    try
                    {
                        File.Move(unpackedFile, targetFile);
                    }
                    catch
                    {
                        // Roll back original file if moving the unpacked binary fails..
                        try
                        {
                            if (!File.Exists(targetFile) && File.Exists(origPath))
                                File.Move(origPath, targetFile);
                        }
                        catch
                        {
                        }
                        throw;
                    }
                }
                else
                {
                    var prevBackup = targetFile + ".prev.bak";
                    File.Replace(unpackedFile, targetFile, prevBackup, ignoreMetadataErrors: true);
                }

                logService.OnAddLogMessage(null, new LogMessageEventArgs($"Replaced original file in-place: {targetFile}", LogMessageType.Success));
                return true;
            }
            catch (Exception ex)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs($"Failed to replace file in-place (original preserved): {ex.Message}", LogMessageType.Error));
                return false;
            }
        }

        /// <summary>
        /// Restores <paramref name="targetFile"/> from its <c>.orig</c> backup atomically while keeping <c>.orig</c>.
        /// </summary>
        private static bool RestoreFromOrigSafe(string targetFile, LoggingService logService)
        {
            var origPath = targetFile + ".orig";
            if (!File.Exists(origPath))
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs($"Original backup not found: {origPath}", LogMessageType.Error));
                return false;
            }

            var tempRestore = targetFile + ".restore.tmp";
            try
            {
                File.Copy(origPath, tempRestore, overwrite: true);
                if (File.Exists(targetFile))
                    File.Replace(tempRestore, targetFile, null, ignoreMetadataErrors: true);
                else
                    File.Move(tempRestore, targetFile);

                logService.OnAddLogMessage(null, new LogMessageEventArgs($"Restored original file from backup: {origPath} -> {targetFile}", LogMessageType.Success));
                return true;
            }
            catch (Exception ex)
            {
                try
                {
                    if (File.Exists(tempRestore))
                        File.Delete(tempRestore);
                }
                catch
                {
                }

                logService.OnAddLogMessage(null, new LogMessageEventArgs($"Failed to restore original file: {ex.Message}", LogMessageType.Error));
                return false;
            }
        }

        /// <summary>
        /// Runs the Steamless command line operations.
        /// </summary>
        /// <param name="args">Command line arguments.</param>
        /// <returns>Exit code (0 on success/detected, 1 on failure, 2 when no SteamStub DRM is detected in --check/--inplace).</returns>
        static int Run(string[] args)
        {
            var logService = new LoggingService();
            var opts = new SteamlessOptions();
            var file = string.Empty;
            var checkOnly = false;
            var inplace = false;
            var restore = false;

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
                    case "--check":
                        checkOnly = true;
                        break;
                    case "--inplace":
                        inplace = true;
                        break;
                    case "--restore":
                        restore = true;
                        break;
                    case "--version":
                    case "-v":
                        Console.WriteLine($"Steamless.CLI {Assembly.GetExecutingAssembly().GetName().Version}");
                        return 0;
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

            // Ensure mutually exclusive workflow modes are not combined..
            var modeCount = (checkOnly ? 1 : 0) + (inplace ? 1 : 0) + (restore ? 1 : 0);
            if (modeCount > 1)
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs("Options --check, --inplace, and --restore are mutually exclusive.", LogMessageType.Error));
                return 1;
            }

            // Handle --restore immediately without requiring plugins or existing target file..
            if (restore)
                return RestoreFromOrigSafe(file, logService) ? 0 : 1;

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

            // Loop through the plugins and try to check or unpack the file..
            var anyDetected = false;
            var unpacked = false;
            foreach (var p in plugins)
            {
                try
                {
                    // Check if the plugin can process the file..
                    if (p.CanProcessFile(file))
                    {
                        anyDetected = true;
                        if (checkOnly)
                        {
                            logService.OnAddLogMessage(null, new LogMessageEventArgs($"Detected SteamStub DRM ({p.Name}).", LogMessageType.Success));
                            return 0;
                        }

                        var ret = p.ProcessFile(file, opts);

                        logService.OnAddLogMessage(null, !ret
                            ? new LogMessageEventArgs($"Failed to unpack file with {p.Name}.", LogMessageType.Error)
                            : new LogMessageEventArgs("Successfully unpacked file!", LogMessageType.Success));

                        if (ret)
                        {
                            unpacked = true;
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    logService.OnAddLogMessage(null, new LogMessageEventArgs($"Plugin '{p.Name}' threw an unhandled exception: {ex.Message}", LogMessageType.Error));
                }
            }

            if (unpacked)
            {
                if (inplace)
                    return ReplaceInPlaceSafe(file, file + ".unpacked.exe", logService) ? 0 : 1;

                return 0;
            }

            if (!anyDetected && (checkOnly || inplace))
            {
                logService.OnAddLogMessage(null, new LogMessageEventArgs("No SteamStub DRM detected.", LogMessageType.Warning));
                return 2;
            }

            logService.OnAddLogMessage(null, new LogMessageEventArgs("All unpackers failed to unpack file.", LogMessageType.Error));
            return 1;
        }
    }
}