using System.Runtime.InteropServices;

namespace Svitac;

/// <summary>
/// Windows 10/11 u pozadini usporava programe kojima prozor nije u fokusu ili je skriven (tray):
/// uključuje „štednju“ (EcoQoS, sporije jezgre) i od Windowsa 11 zanemaruje timeBeginPeriod(1),
/// pa Thread.Sleep(1) traje ~15,6 ms. Animacije tada jako uspore. Ovdje se to isključuje za SVITAC
/// i daje precizno čekanje preko timera visoke razlučivosti.
/// </summary>
internal static class Timing
{
    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    private const int ProcessPowerThrottling = 4;
    private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;
    private const uint PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION = 0x4;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PROCESS_POWER_THROTTLING_STATE info, int size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string name, uint flags, uint access);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr completion, IntPtr arg, bool resume);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint ms);

    private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x2;
    private const uint TIMER_ALL_ACCESS = 0x1F0003;

    /// <summary>Isključi pozadinsko usporavanje (EcoQoS) i zanemarivanje razlučivosti timera za ovaj proces.</summary>
    public static void DisableBackgroundThrottling()
    {
        try
        {
            var state = new PROCESS_POWER_THROTTLING_STATE
            {
                Version = 1,
                // bit u ControlMask = „sam odlučujem“, bit u StateMask = 0 → usporavanje isključeno
                ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED | PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION,
                StateMask = 0
            };
            if (!SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>()))
            {
                // stariji Windows ne zna za IGNORE_TIMER_RESOLUTION: pokušaj samo s EcoQoS
                state.ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED;
                SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
            }
        }
        catch (Exception ex)
        {
            Log.Write("Isključivanje pozadinskog usporavanja: " + ex.Message);
        }
        try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.AboveNormal; }
        catch { }
    }

    [ThreadStatic] private static IntPtr _timer;
    [ThreadStatic] private static bool _timerTried;

    /// <summary>Spavanje s točnošću ~0,5 ms i kad prozor nije u fokusu (timer visoke razlučivosti, Windows 10 1803+).</summary>
    public static void Sleep(double ms)
    {
        if (ms <= 0) return;
        if (!_timerTried)
        {
            _timerTried = true;
            try { _timer = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS); }
            catch { _timer = IntPtr.Zero; }
        }
        if (_timer != IntPtr.Zero)
        {
            long due = -(long)(ms * 10_000);   // negativno = relativno, u jedinicama od 100 ns
            if (SetWaitableTimer(_timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
            {
                WaitForSingleObject(_timer, 0xFFFFFFFF);
                return;
            }
        }
        Thread.Sleep(Math.Max(1, (int)Math.Round(ms)));
    }
}
