namespace Svitac;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        int sceneIdx = Array.FindIndex(args, a => a.Equals("--render-scenes", StringComparison.OrdinalIgnoreCase));
        if (sceneIdx >= 0)
        {
            // provjera generiranih pozadina bez prozora (GitHub Actions, WARP): slike svake scene u mapu
            Environment.ExitCode = Scenes.SceneTest.Run(args.Skip(sceneIdx + 1).ToArray());
            return;
        }
        // samo jedan SVITAC: novo pokretanje (prečac, exe, autostart) samo otvori prozor postojećeg
        using var instance = new SingleInstance();
        if (!instance.IsFirst && args.Any(a => a.Equals("--restart", StringComparison.OrdinalIgnoreCase)))
        {
            // ponovno pokretanje (npr. kao administrator): pričekaj da se stari primjerak zatvori
            instance.WaitForPrevious(20_000);
        }
        if (!instance.IsFirst)
        {
            // već radi – samo mu javi da otvori prozor
            bool sent = instance.SignalFirst();
            Log.Write($"Drugo pokretanje SVITCA ({instance.Reason}) – {(sent ? "otvaram prozor postojećeg" : "postojećem se ne može javiti")}, ovo se zatvara.");
            return;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ReportError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            FanMonitor.EmergencyRestore();   // program se ruši: ventilatori odmah natrag BIOS-u
            ReportError(e.ExceptionObject as Exception);
        };

        Timing.DisableBackgroundThrottling();
        ApplicationConfiguration.Initialize();
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        int shotIdx = Array.FindIndex(args, a => a.Equals("--screenshots", StringComparison.OrdinalIgnoreCase));
        if (shotIdx >= 0)
        {
            // način za snimke zaslona (koristi ga GitHub Actions za slike u README-u)
            string dir = shotIdx + 1 < args.Length ? args[shotIdx + 1] : "screenshots";
            Application.Run(new ScreenshotRunner(dir));
            return;
        }

        SettingsStore.MigrateFromG815Studio();
        L.Init(SettingsStore.Load().Language);

        bool startHidden = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        Log.Write("Pokretanje SVITAC " + typeof(Program).Assembly.GetName().Version);
        LogOtherProcesses();

        var ctx = new TrayContext(startHidden);
        var wait = instance.ShowSignal == null ? null
            : ThreadPool.RegisterWaitForSingleObject(instance.ShowSignal, (_, _) => ctx.PostShow(), null, -1, false);
        Application.Run(ctx);
        wait?.Unregister(null);
        Log.Write("Izlaz iz SVITCA – proces se gasi.");

        // ako nešto zapne pri gašenju procesa, ne smije ostati "duh" SVITCA bez ikone u trayu
        // (uređaji su već vraćeni u _c.Dispose, pa je nakon 10 s sigurno prekinuti proces)
        new Thread(() =>
        {
            Thread.Sleep(10_000);
            Log.Write("Proces se nije ugasio 10 s nakon izlaza – prekidam ga.");
            try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
        }) { IsBackground = true, Name = "Izlaz (čuvar)" }.Start();
        GC.KeepAlive(instance);
    }

    /// <summary>Za dijagnostiku: zapiše ako uz ovaj prvi primjerak već radi još neki SVITAC proces.</summary>
    private static void LogOtherProcesses()
    {
        try
        {
            using var me = System.Diagnostics.Process.GetCurrentProcess();
            var others = System.Diagnostics.Process.GetProcessesByName(me.ProcessName).Where(p => p.Id != me.Id).ToList();
            if (others.Count > 0)
                Log.Write($"Upozorenje: uz ovaj radi još {others.Count} SVITAC proces(a) (PID {string.Join(", ", others.Select(p => p.Id))}).");
            foreach (var p in others) p.Dispose();
        }
        catch
        {
        }
    }

    private static void ReportError(Exception ex)
    {
        if (ex == null) return;
        Log.Write("NEOČEKIVANA GREŠKA: " + ex);
        try
        {
            MessageBox.Show(L.T("Dogodila se greška:") + "\n\n" + ex.Message + "\n\n" + L.T("Detalji su u log.txt (Postavke → Otvori mapu)."),
                "SVITAC", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch
        {
        }
    }
}
