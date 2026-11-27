using mage.Platform;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace mage;

public class Sound
{
    public static string SoundPackName { get; set; } = "default";
    public static string SoundPacksPath { get; set; } = @"";

    public static void PlaySound(string name, bool silentFail = true)
    {

        try
        {
            if (SoundPacksPath == "" || SoundPackName == "") return;

            string path = Path.Combine(new string[] { SoundPacksPath, SoundPackName, name });
            if (!File.Exists(path)) return;

            PlayFile(path);
        }
        catch (Exception e)
        {
            // PORT-NOTE: the condition is inverted in the original (the message is shown when silentFail is true); kept as is.
            if (!silentFail) return;
            MessageBox.Show($"An error occured while trying to play the sound {name}\n\n{e.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Plays a wav file asynchronously: winmm PlaySound on Windows, paplay/aplay on Linux, afplay on macOS.</summary>
    private static void PlayFile(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            // SND_ASYNC | SND_NODEFAULT | SND_FILENAME
            WinMm.PlaySound(path, IntPtr.Zero, 0x0001 | 0x0002 | 0x00020000);
        }
        else if (OperatingSystem.IsMacOS())
        {
            StartPlayer("afplay", path);
        }
        else
        {
            // fire and forget: prefer PulseAudio/PipeWire, fall back to ALSA
            if (!StartPlayer("paplay", path)) StartPlayer("aplay", path, "-q");
        }
    }

    private static bool StartPlayer(string program, string path, params string[] extraArgs)
    {
        try
        {
            var psi = new ProcessStartInfo(program)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string arg in extraArgs) psi.ArgumentList.Add(arg);
            psi.ArgumentList.Add(path);
            Process p = Process.Start(psi);
            if (p == null) return false;
            p.EnableRaisingEvents = true;
            p.Exited += (_, _) => p.Dispose();
            return true;
        }
        catch (Exception)
        {
            return false; // player not installed: ignore
        }
    }

    private static class WinMm
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "PlaySoundW")]
        public static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);
    }
}
