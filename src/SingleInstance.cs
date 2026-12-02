using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Svitac;

/// <summary>
/// Pazi da SVITAC radi samo jednom. Prvo pokretanje drži imenovani mutex i čeka signal "pokaži prozor";
/// svako sljedeće pokretanje samo pošalje taj signal i odmah se zatvori.
/// Mutex i signal imaju dozvole za sve razine (obično pokretanje i "kao administrator"), pa
/// zaštita radi i kad jedan primjerak radi kao administrator (npr. zbog ventilatora), a drugi ne.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\SVITAC_SingleInstance";
    private const string ShowEventName = @"Local\SVITAC_Show";

    // svi smiju čekati/mijenjati stanje; oznaka "srednja razina" da ga obično pokretanje smije otvoriti
    // i kad ga je stvorio primjerak pokrenut kao administrator
    private const string Sddl = "D:(A;;GA;;;WD)(A;;GA;;;SY)(A;;GA;;;BA)S:(ML;;NW;;;ME)";

    private const int ERROR_ALREADY_EXISTS = 183;
    private const int ERROR_ACCESS_DENIED = 5;
    private const uint WAIT_OBJECT_0 = 0, WAIT_ABANDONED = 0x80;
    private const uint SYNCHRONIZE = 0x00100000, EVENT_MODIFY_STATE = 0x0002;
    private const uint ASFW_ANY = unchecked((uint)-1);

    private readonly SafeWaitHandle _mutex;

    /// <summary>true = ovaj proces je jedini primjerak i smije se pokrenuti.</summary>
    public bool IsFirst { get; private set; }

    /// <summary>Signal "pokaži prozor" (null ako se nije dao otvoriti).</summary>
    public EventWaitHandle ShowSignal { get; }

    /// <summary>Zašto ovo pokretanje nije prvo (za log).</summary>
    public string Reason { get; private set; } = "";

    public SingleInstance()
    {
        IntPtr sd = IntPtr.Zero;
        try
        {
            ConvertStringSecurityDescriptorToSecurityDescriptor(Sddl, 1, out sd, IntPtr.Zero);
        }
        catch
        {
            sd = IntPtr.Zero;   // bez posebnih dozvola – i dalje radi za istu razinu ovlasti
        }
        try
        {
            var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), lpSecurityDescriptor = sd };

            _mutex = CreateMutex(ref sa, true, MutexName);
            int err = Marshal.GetLastWin32Error();
            if (_mutex.IsInvalid)
            {
                // mutex postoji, ali ga ne smijemo otvoriti (stara verzija pokrenuta kao administrator):
                // SVITAC sigurno već radi
                _mutex.Dispose();
                _mutex = OpenMutex(SYNCHRONIZE, false, MutexName);
                IsFirst = false;
                Reason = err == ERROR_ACCESS_DENIED ? "već radi (kao administrator)" : "mutex nije dostupan (" + err + ")";
            }
            else
            {
                IsFirst = err != ERROR_ALREADY_EXISTS;
                if (!IsFirst) Reason = "već radi";
            }

            ShowSignal = OpenOrCreateEvent(ref sa);
        }
        finally
        {
            if (sd != IntPtr.Zero) LocalFree(sd);
        }
    }

    private static EventWaitHandle OpenOrCreateEvent(ref SECURITY_ATTRIBUTES sa)
    {
        var h = CreateEvent(ref sa, false, false, ShowEventName);
        if (h.IsInvalid)
        {
            h.Dispose();
            h = OpenEvent(EVENT_MODIFY_STATE | SYNCHRONIZE, false, ShowEventName);
            if (h.IsInvalid) { h.Dispose(); return null; }
        }
        var ev = new EventWaitHandle(false, EventResetMode.AutoReset);
        ev.SafeWaitHandle.Dispose();
        ev.SafeWaitHandle = h;
        return ev;
    }

    /// <summary>
    /// Ponovno pokretanje (--restart): pričekaj da se stari primjerak zatvori i preuzmi mutex.
    /// </summary>
    public bool WaitForPrevious(int timeoutMs)
    {
        if (IsFirst) return true;
        if (_mutex == null || _mutex.IsInvalid) return false;
        uint r = WaitForSingleObject(_mutex, (uint)timeoutMs);
        if (r == WAIT_OBJECT_0 || r == WAIT_ABANDONED)
        {
            IsFirst = true;
            Reason = "";
        }
        return IsFirst;
    }

    /// <summary>Javi primjerku koji već radi da otvori i aktivira svoj prozor.</summary>
    public bool SignalFirst()
    {
        // ovo je pokretanje koje je korisnik upravo pokrenuo, pa smije predati fokus prvom primjerku
        try { AllowSetForegroundWindow(ASFW_ANY); } catch { }
        try { return ShowSignal != null && ShowSignal.Set(); }
        catch { return false; }
    }

    public void Dispose()
    {
        if (IsFirst && _mutex != null && !_mutex.IsInvalid)
        {
            try { ReleaseMutex(_mutex); } catch { }
        }
        _mutex?.Dispose();
        ShowSignal?.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SECURITY_ATTRIBUTES
    {
        public int nLength;
        public IntPtr lpSecurityDescriptor;
        public int bInheritHandle;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(string sddl, uint revision, out IntPtr sd, IntPtr size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr mem);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateMutexW")]
    private static extern SafeWaitHandle CreateMutex(ref SECURITY_ATTRIBUTES sa, bool initialOwner, string name);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "OpenMutexW")]
    private static extern SafeWaitHandle OpenMutex(uint access, bool inherit, string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReleaseMutex(SafeWaitHandle h);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "CreateEventW")]
    private static extern SafeWaitHandle CreateEvent(ref SECURITY_ATTRIBUTES sa, bool manualReset, bool initialState, string name);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "OpenEventW")]
    private static extern SafeWaitHandle OpenEvent(uint access, bool inherit, string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeWaitHandle h, uint ms);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool AllowSetForegroundWindow(uint processId);
}
