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
    using API;
    using API.Model;
    using API.PE32;
    using API.PE64;
    using API.Services;
    using Steamless.API.Events;
    using System;
    using System.Linq;
    using System.Windows;
    using ViewModel;

    [SteamlessApiVersion(1, 0)]
    internal class AutomaticPlugin : SteamlessPlugin
    {
        /// <summary>
        /// Internal logging service instance.
        /// </summary>
        private LoggingService m_LoggingService;

        /// <summary>
        /// Gets the author of this plugin.
        /// </summary>
        public override string Author => "Steamless Development Team";

        /// <summary>
        /// Gets the name of this plugin.
        /// </summary>
        public override string Name => "자동 선택";

        /// <summary>
        /// Gets the description of this plugin.
        /// </summary>
        public override string Description => "지정된 파일에 적합한 플러그인을 자동으로 감지하여 언팩합니다.";

        /// <summary>
        /// Gets the version of this plugin.
        /// </summary>
        public override Version Version => new Version(1, 0, 0, 0);

        /// <summary>
        /// Internal wrapper to log a message.
        /// </summary>
        /// <param name="msg"></param>
        /// <param name="type"></param>
        private void Log(string msg, LogMessageType type)
        {
            this.m_LoggingService.OnAddLogMessage(this, new LogMessageEventArgs(msg, type));
        }

        /// <summary>
        /// Initialize function called when this plugin is first loaded.
        /// </summary>
        /// <param name="logService"></param>
        /// <returns></returns>
        public override bool Initialize(LoggingService logService)
        {
            this.m_LoggingService = logService;
            return true;
        }

        /// <summary>
        /// Processing function called when a file is being unpacked. Allows plugins to check the file
        /// and see if it can handle the file for its intended purpose.
        /// </summary>
        /// <param name="file"></param>
        /// <returns></returns>
        public override bool CanProcessFile(string file)
        {
            return true;
        }

        /// <summary>
        /// Processing function called to allow the plugin to process the file.
        /// </summary>
        /// <param name="file"></param>
        /// <param name="options"></param>
        /// <returns></returns>
        public override bool ProcessFile(string file, SteamlessOptions options)
        {
            // Obtain the view model locator..
            var vml = Application.Current?.FindResource("ViewModelLocator") as ViewModelLocator;

            // Obtain a snapshot of the plugins..
            var plugins = vml?.MainWindow?.Plugins?.ToList();
            if (plugins == null || plugins.Count == 0)
                return false;

            // Try each compatible plugin in order until one succeeds (matching CLI behavior)..
            foreach (var p in plugins)
            {
                if (p == null || p == this)
                    continue;

                try
                {
                    if (p.CanProcessFile(file) && p.ProcessFile(file, options))
                        return true;
                }
                catch (Exception ex)
                {
                    this.Log($"플러그인 '{p.Name}' 실행 중 예외가 발생했습니다: {ex.Message}", LogMessageType.Error);
                }
            }

            // Determine if the file was not packed with SteamStub..
            try
            {
                // First attempt to read the file as 32bit..
                var pe32 = new Pe32File(file);

                if (pe32.Parse())
                {
                    bool hasBind;
                    if (pe32.IsFile64Bit())
                    {
                        var pe64 = new Pe64File(file);
                        if (!pe64.Parse())
                            return false;
                        hasBind = pe64.HasSection(".bind");
                    }
                    else
                    {
                        hasBind = pe32.HasSection(".bind");
                    }

                    // Ensure the file had a .bind section..
                    if (!hasBind)
                    {
                        this.Log("", LogMessageType.Error);
                        this.Log("이 파일은 SteamStub로 패킹되지 않은 것으로 보입니다!", LogMessageType.Error);
                        this.Log("파일에 예상된 '.bind' 섹션이 없습니다!", LogMessageType.Error);
                        this.Log("", LogMessageType.Error);
                        return false;
                    }
                }
                else
                {
                    this.Log("", LogMessageType.Error);
                    this.Log("이 파일은 올바른 Win32 PE 파일이 아닌 것 같습니다. 언팩할 수 없습니다!", LogMessageType.Error);
                    this.Log("", LogMessageType.Error);
                }
            }
            catch (Exception e)
            {
                this.Log("예외 발생으로 인해 선택한 파일을 파싱하거나 언팩하지 못했습니다:", LogMessageType.Error);
                this.Log("", LogMessageType.Error);
                this.Log(e.Message, LogMessageType.Error);
            }

            return false;
        }
    }
}