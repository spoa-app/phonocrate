using System.Reflection; using System.Runtime.InteropServices; using System.Text; using Avalonia.Platform.Storage; using DvdSicherung.Oberflaeche;
Directory.CreateDirectory(@"C:\Ziel\A"); Directory.CreateDirectory(@"C:\Ziel\B"); File.WriteAllText(@"C:\Ziel\bild.png", "x");
var typ = typeof(Auswahl).Assembly.GetType("DvdSicherung.Oberflaeche.Fensterwahl")!;
var schlecht = 0;
void Probe(string name, Wahlart art, PickerOptions o, string? start, string eingabe, string soll)
{
    var w = Activator.CreateInstance(typ, art, o, start)!;
    var erg = (Task<List<string>>)typ.GetProperty("Ergebnis")!.GetValue(w)!;
    nint f = 0; for (var i = 0; i < 100 && f == 0 && !erg.IsCompleted; i++) { Thread.Sleep(100); f = (nint)typ.GetProperty("Fenster")!.GetValue(w)!; }
    Thread.Sleep(2500);
    var titel = new StringBuilder(200); U.GetWindowTextW(f, titel, 200);
    var ordner = ""; nint feld = 0, knopf = 0; var alle = new List<string>();
    U.EnumChildWindows(f, (h, _) => { var id = U.GetDlgCtrlID(h); var c = new StringBuilder(100); U.GetClassNameW(h, c, 100); var t = new StringBuilder(300); U.GetWindowTextW(h, t, 300);
        if (c.ToString() == "Edit" && id is 1152 or 1148 or 1001 && c.ToString() == "Edit") feld = h; if (id == 1 && c.ToString() == "Button") knopf = h; if (t.ToString().StartsWith("Address")) ordner = t.ToString(); if (c.ToString() is "ComboBox" && t.Length > 0) alle.Add(t.ToString()); return true; }, 0);
    if (eingabe == "") U.PostMessageW(f, 0x10, 0, 0); else { U.SendMessageW(feld, 0xC, 0, eingabe); U.PostMessageW(knopf, 0xF5, 0, 0); }
    var fertig = erg.Wait(8000); var ist = fertig ? string.Join("|", erg.Result) : "keine Antwort"; if (ist != soll) schlecht++;
    Console.WriteLine($"{(ist == soll ? "ok  " : "FALSCH")} {name}: Titel [{titel}], {ordner}, {string.Join(";", alle)} -> [{ist}]");
}
FilePickerFileType[] bilder = [new("Bilder") { Patterns = ["*.png", "*.jpg"] }];
Probe("Ordner", Wahlart.Ordner, new FolderPickerOpenOptions { Title = "Ordner wählen" }, @"C:\Ziel", @"C:\Ziel\A", @"C:\Ziel\A");
Probe("Ordner, Start fehlt", Wahlart.Ordner, new FolderPickerOpenOptions { Title = "x" }, @"Q:\weg", @"C:\Ziel\A", @"C:\Ziel\A");
Probe("Ordner, Start tot im Netz", Wahlart.Ordner, new FolderPickerOpenOptions { Title = "x" }, @"\\10.255.255.1\weg", @"C:\Ziel\A", @"C:\Ziel\A");
Probe("Mehrere Ordner", Wahlart.Ordner, new FolderPickerOpenOptions { Title = "x", AllowMultiple = true }, @"C:\Ziel", "\"A\" \"B\"", @"C:\Ziel\A|C:\Ziel\B");
Probe("Datei", Wahlart.Datei, new FilePickerOpenOptions { Title = "x", FileTypeFilter = bilder }, @"C:\Ziel", @"C:\Ziel\bild.png", @"C:\Ziel\bild.png");
Probe("Speichern", Wahlart.Speichern, new FilePickerSaveOptions { Title = "x", SuggestedFileName = "Liste.csv", DefaultExtension = "csv" }, @"C:\Ziel", @"C:\Ziel\neu", @"C:\Ziel\neu.csv");
Probe("Abbrechen", Wahlart.Ordner, new FolderPickerOpenOptions { Title = "x" }, null, "", "");
return schlecht;
static class U {
    public delegate bool E(nint h, nint l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(nint p, E e, nint l);
    [DllImport("user32.dll")] public static extern int GetDlgCtrlID(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(nint h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint SendMessageW(nint h, uint m, nint w, string l);
    [DllImport("user32.dll")] public static extern bool PostMessageW(nint h, uint m, nint w, nint l);
}
