using BAModManager.Core;
using BAModManager.Ui;

namespace BAModManager;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
#if LAUNCHER
        // 1.1.16: under Proton/Wine, use the Linux desktop scale (WineDpi). Wine reads the DPI when its session starts, so the new DPI is
        // used from the next start. A restart inside the same Wine session drew most labels at the old size (tested on a 4K KDE desktop).
        WineDpi.Apply();
#endif
        // Files passed on the command line, e.g. when a .bamod is double-clicked
        var files = args.Where(a => File.Exists(a) || Directory.Exists(a)).ToArray();

        // Only one Mod Manager: a second launch hands its files to the open window
        using var mutex = new Mutex(true, $@"Local\{AppInfo.Id}.SingleInstance", out bool firstInstance);
        if (!firstInstance)
        {
            if (args.Contains(Loc.RestartArg))
            {
                // Restarting after a language change: wait for the old window to close
                try { mutex.WaitOne(10000); }
                catch (AbandonedMutexException) { /* the old one has exited */ }
            }
            else if (SingleInstance.SendToRunning(files))
            {
                return;
            }
        }

        Loc.SetLanguage(AppSettings.Load().Language);
        ApplicationConfiguration.Initialize();
        AppFonts.Load();
#if LAUNCHER
        // Mod Launcher: one PLAY button for one modpack. .bamod files only open with it when the player turns that on.
        // An error while the window is made ended the launcher without a word (Osama's laptop, Dec 2026): log it and show it.
        try { Application.Run(new LauncherForm(ManagerConfig.Load(), files)); }
        catch (Exception ex)
        {
            NetDiagnostics.Append("The launcher could not start: " + ex);
            MessageBox.Show($"{AppInfo.FullName} could not start:\n\n{ex.Message}\n\nDetails: {NetDiagnostics.LogPath}", AppInfo.FullName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
#else
        FileAssociation.Register();
        Application.Run(new MainForm(ManagerConfig.Load(), files));
#endif
        GC.KeepAlive(mutex);
    }
}
