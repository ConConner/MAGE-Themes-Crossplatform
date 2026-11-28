using mage.Compiling;
using mage.Data;
using mage.Utility;
using System;
using System.Diagnostics;
using System.IO;
using mage.Platform;

namespace mage
{
    public static class Test
    {
        /// <summary>UI hook: opens the application preferences on the "Tools" page (where emulators are configured).
        /// Called when no usable emulator is configured and the user chose to fix it.</summary>
        public static Action ShowEmulatorPreferences { get; set; }

        public static void Room(IRoomTestHost main, bool debug, int xPos, int yPos, IsRam? ram = null)
        {
            ByteStream bs = ROM.Stream;
            Room room = main.Room;
            DoorList doorList = room.doorList;
            bool isMF = Version.IsMF;

            // backup previous rom data
            byte[] backup = ROM.BackupData();

            // apply changes to rom
            Patch p = Version.TestRoom;
            p.Apply();

            // debug menu
            if (debug)
            {
                if (isMF)
                {
                    p = new Patch(Properties.Resources.MF_U_debugMenu);
                }
                else
                {
                    p = new Patch(Properties.Resources.ZM_U_itemToggle);
                }
                p.Apply();
            }

            // if there are no doors, skip room overwrite
            byte doorNum;
            if (doorList.Count == 0)
            {
                int offset;
                if (isMF) { offset = 0x64C8C; }
                else { offset = 0x567E0; }
                bs.Write16(offset, 0xE001);
                doorNum = 0;
            }
            else
            {
                doorNum = doorList[0].doorNum;
                if (doorNum == 0 && doorList.Count >= 2)
                {
                    doorNum = doorList[1].doorNum;
                }
            }

            int sramAddr;
            if (isMF) { sramAddr = 0x65C500; }
            else { sramAddr = 0x7D8000; }

            // write area and room/door
            bs.Write8(sramAddr + 0x1D, room.AreaID);
            bs.Write8(sramAddr + 0x1E, room.RoomID);
            bs.Write8(sramAddr + 0x1F, doorNum);

            // write position and music
            xPos = xPos * 64 + 31;
            yPos = yPos * 64 + 63;
            int xEdge = room.Width * 64 - 0x440;
            int yEdge = room.Height * 64 - 0x300;
            ushort xScreen = (ushort)Math.Max(0x80, Math.Min(xEdge, xPos - 0x1E0));
            ushort yScreen = (ushort)Math.Max(0x80, Math.Min(yEdge, yPos - 0x150));
            ushort music = room.header.music;
            if (isMF)
            {
                bs.Write16(sramAddr + 0x76, (ushort)xPos);
                bs.Write16(sramAddr + 0x78, (ushort)yPos);
                bs.Write16(sramAddr + 0xE8, music);
                bs.Write16(sramAddr + 0x2C, xScreen);
                bs.Write16(sramAddr + 0x30, yScreen);
                bs.Write16(sramAddr + 0x40, xScreen);
                bs.Write16(sramAddr + 0x42, yScreen);
                bs.Write16(sramAddr + 0x44, xScreen);
                bs.Write16(sramAddr + 0x46, yScreen);
                bs.Write16(sramAddr + 0x48, xScreen);
                bs.Write16(sramAddr + 0x4A, yScreen);

                //Setting samus equipment
                ram?.WriteToRom();
            }
            else
            {
                bs.Write16(sramAddr + 0x72, (ushort)xPos);
                bs.Write16(sramAddr + 0x74, (ushort)yPos);
                bs.Write16(sramAddr + 0x244, music);
                bs.Write16(sramAddr + 0x24, xScreen);
                bs.Write16(sramAddr + 0x26, yScreen);
                bs.Write16(sramAddr + 0x2C, xScreen);
                bs.Write16(sramAddr + 0x2E, yScreen);
                bs.Write16(sramAddr + 0x30, xScreen);
                bs.Write16(sramAddr + 0x32, yScreen);
                bs.Write16(sramAddr + 0x34, xScreen);
                bs.Write16(sramAddr + 0x36, yScreen);

                //Setting samus equipment
                ram?.WriteToRom();

                if (ROM.useMotherShipHatches)
                {
                    bs.Write8(sramAddr + 0x3D, 1);
                }
            }

            // save new changes and launch
            try
            {
                string testDirectoryPath = GetTestRomPath();

                string baseRomName = Path.GetFileNameWithoutExtension(main.filename);
                baseRomName = Path.Combine(Path.GetDirectoryName(main.filename), baseRomName);
                string baseRomSymbolPath = baseRomName + ".sym";
                string testSymbolPath = Path.Combine(testDirectoryPath, $"test.sym");

                string testRomPath = Path.Combine(testDirectoryPath, "test.gba");
                room.SaveObjects();
                ROM.SaveROM(testRomPath, false);

                // Compilation
                if (Version.ProjectConfig.EnableProjectCompilation && File.Exists(Version.ProjectConfig.CompilationScriptPath))
                {
                    // UI hook: ScriptOutputHook shows the FormScriptOutput window in the desktop app
                    var scriptResult = ScriptOutputHook.Run(Version.ProjectConfig.CompilationScriptPath, testRomPath);
                    var dr = scriptResult.Result;

                    if (dr == DialogResult.OK && !string.IsNullOrEmpty(scriptResult.NewOutputPath))
                    {
                        testRomPath = scriptResult.NewOutputPath;

                        string testSymbolName = Path.GetFileNameWithoutExtension(testRomPath);
                        string newTestRomDirectory = Path.GetDirectoryName(testRomPath);
                        testSymbolPath = Path.Combine(newTestRomDirectory, $"{testSymbolName}.sym");
                    }
                    else if (dr == DialogResult.Cancel) return;
                }

                //Copy a symbol file if it exists
                if (File.Exists(baseRomSymbolPath) && AppState.Config.IncludeSymbolFile) File.Copy(baseRomSymbolPath, testSymbolPath, true);

                Sound.PlaySound("test.wav");
                RunEmulator(testRomPath);
            }
            catch (Exception e)
            {
                MessageBox.Show("Test ROM could not be launched.\n\n" + e.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                // restore data
                ROM.RestoreData(backup);
            }
        }

        public static void Demo(byte demoNum)
        {
            // backup previous rom data
            byte[] backup = ROM.BackupData();

            // apply changes to rom
            Patch p = Version.TestDemo;
            p.Apply();

            // write demo number
            switch (Version.GameCode)
            {
                case "AMTE":
                    ROM.Stream.Write8(0x718E8, demoNum);
                    break;
                case "BMXE":
                    ROM.Stream.Write8(0x60B42, demoNum);
                    break;
            }

            // save new changes and launch
            try
            {
                string path = GetTestRomPath();
                path = Path.Combine(path, "test.gba");
                ROM.SaveROM(path, false);
                RunEmulator(path);
            }
            catch (Exception e)
            {
                MessageBox.Show("Test ROM could not be launched.\n\n" + e.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            // restore data
            ROM.RestoreData(backup);
        }

        public static void Credits(Credits credits)
        {
            byte[] backup = ROM.BackupData();
            credits.Write(ROM.Stream);

            //Tweak to instantly launch into Credits
            if (Version.IsMF)
            {
                ROM.Stream.Write16(0x82A, 0x0);
                ROM.Stream.Write8(0x82E, 0xB);
            }
            else ROM.Stream.Write8(0x2D4, 0x8);

            //save changes and launch
            try
            {
                string path = GetTestRomPath();
                path = Path.Combine(path, "test.gba");
                ROM.SaveROM(path, false);
                RunEmulator(path);
            }
            catch (Exception e)
            {
                MessageBox.Show("Test ROM could not be launched.\n\n" + e.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            ROM.RestoreData(backup);
        }

        private static string GetTestRomPath()
        {
            return AppState.Config.TestRomPath != string.Empty ? AppState.Config.TestRomPath : Path.GetTempPath();
        }

        private static void RunEmulator(string romPath)
        {
            // check for emulator path (paths picked on macOS by older builds end with "/": "Mesen.app/")
            string emuPath = NormalizeEmulatorPath(AppState.Config.SelectedEmulatorPath);
            string error = null;
            if (string.IsNullOrEmpty(emuPath) && AppState.Config.EmulatorPaths.Count == 0)
            {
                error = "No GBA emulator paths have been added. Would you like to add one now?";
            }
            else if (string.IsNullOrEmpty(emuPath))
            {
                error = "No GBA emulator has been selected. Would you like to select one now?";
            }
            else if (!File.Exists(emuPath) && !IsMacAppBundle(emuPath))
            {
                error = $"Could not find GBA emulator {Path.GetFileName(emuPath)} at path:\n\n{emuPath}" +
                    "\n\nWould you like to update it now or choose a different path?";
            }
            if (error != null)
            {
                AskForNewPath(error);
                return;
            }

            ProcessStartInfo psi = CreateEmulatorStartInfo(emuPath, romPath);
            try { Process.Start(psi); }
            catch (Exception ex)   // PORT-NOTE: e.g. a Windows .exe / a file without the executable bit on Linux or macOS (the original let the exception escape)
            {
                MessageBox.Show($"Could not start the GBA emulator {Path.GetFileName(emuPath)}.\n\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// How the emulator is started (no shell; ArgumentList quotes the ROM path). A macOS .app bundle is started through the executable
        /// inside it (<c>Contents/MacOS/&lt;CFBundleExecutable&gt;</c>), so that - like on Windows / Linux - a new emulator process gets the ROM
        /// as its argument. (<c>open -a Mesen.app --args rom</c> drops the arguments when the emulator is already running.) If the
        /// executable cannot be found: <c>open -n -a &lt;bundle&gt; --args &lt;rom&gt;</c> (-n: new instance, receives the arguments).
        /// </summary>
        public static ProcessStartInfo CreateEmulatorStartInfo(string emuPath, string romPath)
        {
            emuPath = NormalizeEmulatorPath(emuPath);
            ProcessStartInfo psi;
            if (IsMacAppBundle(emuPath))
            {
                string exe = GetBundleExecutable(emuPath);
                if (exe != null)
                {
                    psi = new ProcessStartInfo(exe) { UseShellExecute = false };
                }
                else
                {
                    psi = new ProcessStartInfo("open") { UseShellExecute = false };
                    psi.ArgumentList.Add("-n");
                    psi.ArgumentList.Add("-a");
                    psi.ArgumentList.Add(emuPath);
                    psi.ArgumentList.Add("--args");
                }
            }
            else
            {
                psi = new ProcessStartInfo(emuPath) { UseShellExecute = false };
            }
            psi.ArgumentList.Add(romPath);
            return psi;
        }

        /// <summary>Removes a trailing path separator ("/Applications/Mesen.app/" from the macOS picker -> "/Applications/Mesen.app").</summary>
        public static string NormalizeEmulatorPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            string trimmed = path.TrimEnd('/', '\\');
            return trimmed.Length == 0 || trimmed.EndsWith(':') ? path : trimmed;
        }

        /// <summary>Full path of the main executable of a macOS .app bundle (CFBundleExecutable of Contents/Info.plist), or null.</summary>
        public static string GetBundleExecutable(string bundlePath)
        {
            try
            {
                string macOS = Path.Combine(bundlePath, "Contents", "MacOS");
                string plist = Path.Combine(bundlePath, "Contents", "Info.plist");
                if (File.Exists(plist))
                {
                    // XML plist: <key>CFBundleExecutable</key> <string>Mesen</string>
                    var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(plist),
                        @"<key>\s*CFBundleExecutable\s*</key>\s*<string>\s*([^<]+?)\s*</string>");
                    if (m.Success)
                    {
                        string exe = Path.Combine(macOS, m.Groups[1].Value);
                        if (File.Exists(exe)) return exe;
                    }
                }
                // binary plist or no key: the executable named like the bundle, or the only file in Contents/MacOS
                string byName = Path.Combine(macOS, Path.GetFileNameWithoutExtension(bundlePath));
                if (File.Exists(byName)) return byName;
                if (Directory.Exists(macOS))
                {
                    string[] files = Directory.GetFiles(macOS);
                    if (files.Length == 1) return files[0];
                }
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>A macOS application bundle: a "*.app" directory with a Contents folder.</summary>
        public static bool IsMacAppBundle(string path)
        {
            return !string.IsNullOrEmpty(path)
                && path.EndsWith(".app", StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(Path.Combine(path, "Contents"));
        }

        private static void AskForNewPath(string msg)
        {
            var result = MessageBox.Show(msg, "",
                MessageBoxButtons.YesNo, MessageBoxIcon.Error);
            if (result != DialogResult.Yes) return;

            // UI hook: the desktop opens the preferences dialog on the "Tools" page (new FormOption(...).ShowDialog())
            ShowEmulatorPreferences?.Invoke();
        }

    }
}
