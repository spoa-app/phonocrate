using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Platform.Storage;

namespace DvdSicherung.Oberflaeche;

public enum Wahlart { Ordner, Datei, Speichern }

/// <summary>
/// Ein Auswahlfenster von Windows auf einem eigenen Faden und ohne Besitzer. Mit Besitzer teilten sich beide Fenster die Eingabe:
/// Wartet Windows auf ein Netzlaufwerk, das nicht antwortet, stünde dann das ganze Programm.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class Fensterwahl
{
    private readonly TaskCompletionSource<List<string>> _ergebnis = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Wahlart _art;
    private readonly PickerOptions _angaben;
    private readonly string? _start;
    private volatile uint _faden;
    private volatile bool _aufgegeben;

    public Fensterwahl(Wahlart art, PickerOptions angaben, string? start)
    {
        (_art, _angaben, _start) = (art, angaben, start);
        var faden = new Thread(() =>
        {
            _faden = GetCurrentThreadId();
            try { _ergebnis.TrySetResult(Zeige()); }
            catch (Exception e) { _ergebnis.TrySetException(e); }
        }) { IsBackground = true, Name = "Auswahlfenster" };
        faden.SetApartmentState(ApartmentState.STA);
        faden.Start();
    }

    public Task<List<string>> Ergebnis => _ergebnis.Task;

    /// <summary>Das sichtbare Auswahlfenster, sonst 0.</summary>
    public nint Fenster
    {
        get
        {
            nint gefunden = 0;
            if (_faden != 0) EnumThreadWindows(_faden, (w, _) => { if (!IsWindowVisible(w)) return true; gefunden = w; return false; }, 0);
            return gefunden;
        }
    }

    /// <summary>Noch nicht zu sehen oder ohne Antwort.</summary>
    public bool Steckt => Fenster is var w && (w == 0 || IsHungAppWindow(w));

    public void NachVorn()
    {
        if (Fenster is var w && w != 0 && !IsHungAppWindow(w)) SetForegroundWindow(w);
    }

    /// <summary>Legt das Auswahlfenster mittig über das Fenster, das es geöffnet hat.</summary>
    public void Mittig(nint ueber)
    {
        if (Fenster is not (not 0 and var w) || !GetWindowRect(w, out var ich) || !GetWindowRect(ueber, out var dort)) return;
        // Ohne Größe, ohne Reihenfolge, ohne auf den anderen Faden zu warten.
        SetWindowPos(w, 0, Math.Max(dort.Links, (dort.Links + dort.Rechts - ich.Rechts + ich.Links) / 2), Math.Max(dort.Oben, (dort.Oben + dort.Unten - ich.Unten + ich.Oben) / 2), 0, 0, 0x1 | 0x4 | 0x10 | 0x4000);
        NachVorn();
    }

    /// <summary>Wartet nicht länger. Taucht das Fenster später doch noch auf, schließt es sich gleich wieder.</summary>
    public void GibAuf()
    {
        _aufgegeben = true;
        _ = Task.Run(async () =>
        {
            while (!Ergebnis.IsCompleted)
            {
                if (Fenster is var w && w != 0) PostMessage(w, 0x10, 0, 0);
                await Task.Delay(500);
            }
            _ = Ergebnis.Exception;
        });
    }

    private List<string> Zeige()
    {
        var typ = Type.GetTypeFromCLSID(new Guid(_art == Wahlart.Speichern ? "C0B4E2F3-BA21-4773-8DBA-335EC946EB8B" : "DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7"))!;
        var dialog = (IFileDialog)Activator.CreateInstance(typ)!;
        dialog.GetOptions(out var schalter);
        // Nur echte Dateien, nicht probehalber schreiben, nicht in „Zuletzt verwendet“ eintragen.
        schalter |= 0x40 | 0x100 | 0x800 | 0x10000 | 0x2000000;
        if (_art == Wahlart.Ordner) schalter |= 0x20;
        var mehrere = _angaben is FolderPickerOpenOptions { AllowMultiple: true } or FilePickerOpenOptions { AllowMultiple: true };
        if (mehrere) schalter |= 0x200;
        dialog.SetOptions(schalter);
        dialog.SetTitle(_angaben.Title ?? "");
        if (!string.IsNullOrEmpty(_angaben.SuggestedFileName)) dialog.SetFileName(_angaben.SuggestedFileName);
        if (_angaben is FilePickerSaveOptions { DefaultExtension: { Length: > 0 } endung }) dialog.SetDefaultExtension(endung);
        var arten = (_angaben as FilePickerOpenOptions)?.FileTypeFilter ?? (_angaben as FilePickerSaveOptions)?.FileTypeChoices;
        if (arten is { Count: > 0 }) dialog.SetFileTypes((uint)arten.Count, arten.Select(a => new Filter { Name = a.Name, Muster = string.Join(';', a.Patterns ?? ["*.*"]) }).ToArray());
        // Ohne Vorgabe öffnet Windows den zuletzt benutzten Ordner und wartet darauf, auch wenn das Laufwerk gerade weg ist.
        if (Startordner() is { } start && SHCreateItemFromParsingName(start, 0, typeof(IShellItem).GUID, out var ordner) == 0) dialog.SetFolder(ordner);
        if (_aufgegeben) return [];
        var antwort = dialog.Show(0);
        if (antwort == unchecked((int)0x800704C7) || _aufgegeben) return [];
        Marshal.ThrowExceptionForHR(antwort);
        var gewaehlt = new List<IShellItem>();
        if (mehrere)
        {
            ((IFileOpenDialog)dialog).GetResults(out var liste);
            liste.GetCount(out var zahl);
            for (var i = 0u; i < zahl; i++) { liste.GetItemAt(i, out var eins); gewaehlt.Add(eins); }
        }
        else { dialog.GetResult(out var eins); gewaehlt.Add(eins); }
        return gewaehlt.Select(g => { g.GetDisplayName(0x80058000, out var pfad); return pfad; }).ToList();
    }

    /// <summary>Der gewünschte Ordner, wenn er zügig antwortet, sonst einer auf diesem PC.</summary>
    private string? Startordner() => new[] { _start, Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }
        .FirstOrDefault(o => !string.IsNullOrWhiteSpace(o) && Task.Run(() => Directory.Exists(o)) is var da && da.Wait(2_000) && da.Result);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Filter
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        [MarshalAs(UnmanagedType.LPWStr)] public string Muster;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rechteck { public int Links, Oben, Rechts, Unten; }

    private delegate bool Fund(nint fenster, nint daten);
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint faden, Fund fund, nint daten);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint fenster);
    [DllImport("user32.dll")] private static extern bool IsHungAppWindow(nint fenster);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint fenster);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint fenster, out Rechteck r);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint fenster, nint nach, int x, int y, int breite, int hoehe, uint schalter);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(nint fenster, uint nachricht, nint w, nint l);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string pfad, nint bindung, in Guid art, out IShellItem ordner);

    // Die Reihenfolge der Methoden ist von Windows vorgegeben, auch die der ungenutzten.
    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialog
    {
        [PreserveSig] int Show(nint besitzer);
        void SetFileTypes(uint zahl, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Filter[] filter);
        void SetFileTypeIndex(uint nummer);
        void GetFileTypeIndex(out uint nummer);
        void Advise(nint ereignisse, out uint nummer);
        void Unadvise(uint nummer);
        void SetOptions(uint schalter);
        void GetOptions(out uint schalter);
        void SetDefaultFolder(IShellItem ordner);
        void SetFolder(IShellItem ordner);
        void GetFolder(out IShellItem ordner);
        void GetCurrentSelection(out IShellItem eins);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string titel);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetResult(out IShellItem eins);
        void AddPlace(IShellItem ordner, uint wo);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string endung);
    }

    [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        void Platz01(); void Platz02(); void Platz03(); void Platz04(); void Platz05(); void Platz06(); void Platz07(); void Platz08();
        void Platz09(); void Platz10(); void Platz11(); void Platz12(); void Platz13(); void Platz14(); void Platz15(); void Platz16();
        void Platz17(); void Platz18(); void Platz19(); void Platz20(); void Platz21(); void Platz22(); void Platz23(); void Platz24();
        void GetResults(out IShellItemArray liste);
    }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint bindung, in Guid was, in Guid art, out nint ergebnis);
        void GetParent(out IShellItem ordner);
        void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [ComImport, Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemArray
    {
        void BindToHandler(nint bindung, in Guid was, in Guid art, out nint ergebnis);
        void GetPropertyStore(int schalter, in Guid art, out nint ergebnis);
        void GetPropertyDescriptionList(nint schluessel, in Guid art, out nint ergebnis);
        void GetAttributes(int schalter, uint maske, out uint werte);
        void GetCount(out uint zahl);
        void GetItemAt(uint nummer, out IShellItem eins);
    }
}
