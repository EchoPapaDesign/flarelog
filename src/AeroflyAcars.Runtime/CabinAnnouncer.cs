using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AeroflyAcars.Core;
using AeroflyAcars.Core.Tracking;

namespace AeroflyAcars.Runtime;

/// <summary>
/// Spielt Kabinenansagen (WAV) nacheinander ab – nie zwei gleichzeitig. Windows: winmm PlaySound, macOS: afplay.
/// Mitgelieferte Ansagen stecken im Programm und werden beim ersten Abspielen in den Zwischenspeicher entpackt.
/// Eine gleichnamige Datei in Dokumente/Flarelog/Sounds hat Vorrang – so lassen sich Ansagen austauschen.
/// </summary>
public sealed class CabinAnnouncer : IDisposable
{
    private const string ResourcePrefix = "Flarelog.Sounds.";

    private readonly BlockingCollection<string> _queue = new();
    private readonly Thread? _thread;
    private Process? _current;
    // Windows: Abbruch der laufenden Ansage (PlaySound läuft asynchron, der Thread wartet hierauf)
    private readonly ManualResetEventSlim _stopSignal = new(false);

    public CabinAnnouncer()
    {
        Available = OperatingSystem.IsWindows() || (OperatingSystem.IsMacOS() && File.Exists("/usr/bin/afplay"));
        if (!Available) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "Kabinenansagen" };
        _thread.Start();
    }

    public bool Available { get; }

    /// <summary>Ordner für eigene Ansagen (Dokumente/Flarelog/Sounds).</summary>
    public static string UserFolder => Path.Combine(AppPaths.Documents, AppInfo.FolderName, "Sounds");

    private static string BuiltInFolder => Path.Combine(AppPaths.Cache, "Sounds");

    /// <summary>
    /// Legt die mitgelieferten Ansagen sichtbar im Sound-Ordner ab, wenn dort noch keine WAV-Dateien liegen –
    /// so sieht jeder, welche Dateien es gibt und wie sie heißen. Vorhandene Dateien bleiben unangetastet.
    /// </summary>
    public static void EnsureUserFolder()
    {
        try
        {
            if (Directory.Exists(UserFolder) && Directory.EnumerateFiles(UserFolder, "*.wav").Any())
                UpgradeOldDefaults();
            else
                CopyBuiltIns(overwrite: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Dann spielen die eingebauten Ansagen – auch ohne Ordner.
        }
    }

    /// <summary>
    /// SHA-256 früher mitgelieferter Ansagen (Soundpack 1.0). Liegt eine davon unverändert im Sound-Ordner,
    /// ersetzt Flarelog sie durch die aktuelle Fassung – eigene Dateien haben andere Prüfsummen und bleiben.
    /// </summary>
    public static readonly HashSet<string> PreviousDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        "0f603e367de51ea13ce404cd94645b0d12ddd05466331aff789a832ac3d74136", // After_Touchdown 1.0
        "cadf0494bec6471275b09b7807bb007e27366b7b96cbf00915efdddbd4c15e04", // Climbing_Message 1.0
        "19f6c5c547ea323dfc0dbc55fe562f13a619702b017c93f5c2fd75444c98cd4c", // Cruise_Altitude 1.0
        "568d71fb7096e91815878861e036bed56530f19e5149dcd5c0ec10c2ea1f868e", // Descending_Start 1.0
        "8f94d9f0ad02d005ed337d501c814e312a29ad5d02d9d99702e3f141fff7771b", // Safety_Briefing 1.0
        "b3b8972a51cefcc77e5e1840552c79a4927a83bcfa507ecbc9735acbc0892cd3", // Welcome_Onboard 1.0
    };

    /// <summary>Unveränderte alte Standard-Ansagen im Sound-Ordner durch die aktuellen ersetzen; liefert die Anzahl.</summary>
    public static int UpgradeOldDefaults()
    {
        int replaced = 0;
        foreach (var res in typeof(CabinAnnouncer).Assembly.GetManifestResourceNames())
        {
            if (!res.StartsWith(ResourcePrefix, StringComparison.Ordinal)) continue;
            var target = Path.Combine(UserFolder, res[ResourcePrefix.Length..]);
            if (!File.Exists(target)) continue;
            string hash;
            using (var f = File.OpenRead(target))
                hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f));
            if (!PreviousDefaults.Contains(hash)) continue;
            using var stream = typeof(CabinAnnouncer).Assembly.GetManifestResourceStream(res)!;
            using (var file = File.Create(target + ".tmp")) stream.CopyTo(file);
            File.Move(target + ".tmp", target, overwrite: true);
            replaced++;
        }
        return replaced;
    }

    /// <summary>Mitgelieferte Ansagen in den Sound-Ordner kopieren; mit overwrite werden eigene Dateien ersetzt.</summary>
    public static int CopyBuiltIns(bool overwrite)
    {
        Directory.CreateDirectory(UserFolder);
        int copied = 0;
        foreach (var res in typeof(CabinAnnouncer).Assembly.GetManifestResourceNames())
        {
            if (!res.StartsWith(ResourcePrefix, StringComparison.Ordinal)) continue;
            var target = Path.Combine(UserFolder, res[ResourcePrefix.Length..]);
            if (!overwrite && File.Exists(target)) continue;
            using var stream = typeof(CabinAnnouncer).Assembly.GetManifestResourceStream(res)!;
            WriteAtomically(target, stream);
            copied++;
        }
        return copied;
    }

    /// <summary>
    /// Eine Kabinenbesatzung aktivieren: ihre sieben Ansagen aus dem Archiv (Sounds/Packs/&lt;Name&gt;) in den Sound-
    /// Ordner kopieren und die dortigen Dateien ersetzen. Abgespielt wird immer nur aus dem Sound-Ordner – ein Lese-
    /// und ein Schreibort (Vorschlag AeRodri, weniger Ärger mit iCloud). Fehlt im Pack eine Ansage, kommt die
    /// mitgelieferte. Liefert die Zahl der Ansagen aus dem Pack.
    /// </summary>
    public static int ApplyPack(string packFolder, string? soundFolder = null)
    {
        soundFolder ??= UserFolder;
        Directory.CreateDirectory(soundFolder);
        int fromPack = 0;
        foreach (var cue in CabinCues.All)
        {
            var target = Path.Combine(soundFolder, cue);
            var source = Path.Combine(packFolder, cue);
            if (File.Exists(source))
            {
                using var stream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
                WriteAtomically(target, stream);
                fromPack++;
            }
            else
            {
                using var stream = typeof(CabinAnnouncer).Assembly.GetManifestResourceStream(ResourcePrefix + cue);
                if (stream is not null) WriteAtomically(target, stream);
            }
        }
        return fromPack;
    }

    /// <summary>
    /// Erst in eine Hilfsdatei schreiben, dann in einem Schritt ersetzen – so liegt nie eine halbe Datei im Ordner
    /// (auch nicht für iCloud). Ist die Datei gerade kurz gesperrt (Windows spielt sie noch ab), kurz warten und
    /// erneut versuchen.
    /// </summary>
    private static void WriteAtomically(string target, Stream content)
    {
        var temp = target + ".tmp";
        using (var file = File.Create(temp)) content.CopyTo(file);
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, target, overwrite: true);
                return;
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < 10)
            {
                Thread.Sleep(200);
            }
        }
    }

    public void Play(string fileName)
    {
        if (Available && !_queue.IsAddingCompleted) _queue.Add(fileName);
    }

    /// <summary>Laufende und wartende Ansagen abbrechen (z. B. neuer Flug, Ansagen ausgeschaltet).</summary>
    public void Stop()
    {
        while (_queue.TryTake(out _)) { }
        StopCurrent();
    }

    /// <summary>Lautstärke der Ansagen, 0–1 (gilt ab der nächsten Ansage).</summary>
    public static double Volume { get; set; } = 1.0;

    /// <summary>
    /// Gewählte Zusatz-Besatzung (nur zur Anzeige) oder null für das Standard-Pack. Ihre Dateien liegen nach der
    /// Auswahl im Sound-Ordner; abgespielt wird nur von dort.
    /// </summary>
    public static string? ActivePack { get; set; }

    /// <summary>
    /// Datei zu einer Ansage: aus dem Sound-Ordner (dem einzigen Ort, aus dem gespielt wird), sonst die
    /// mitgelieferte; null, wenn es keine gibt.
    /// </summary>
    public static string? Resolve(string fileName)
    {
        try
        {
            var own = Path.Combine(UserFolder, fileName);
            if (File.Exists(own)) return own;
            return ExtractBuiltIn(fileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? ExtractBuiltIn(string fileName)
    {
        using var stream = typeof(CabinAnnouncer).Assembly.GetManifestResourceStream(ResourcePrefix + fileName);
        if (stream is null) return null;
        var path = Path.Combine(BuiltInFolder, fileName);
        if (File.Exists(path) && new FileInfo(path).Length == stream.Length) return path;
        Directory.CreateDirectory(BuiltInFolder);
        var temp = path + ".tmp";
        using (var file = File.Create(temp)) stream.CopyTo(file);
        File.Move(temp, path, overwrite: true);
        return path;
    }

    private void Run()
    {
        foreach (var name in _queue.GetConsumingEnumerable())
        {
            try
            {
                var path = Resolve(name);
                if (path is null) continue;
                if (OperatingSystem.IsWindows()) PlayWindows(path);
                else PlayMac(path);
            }
            catch (Exception)
            {
                // Eine fehlgeschlagene Ansage soll das Programm nicht stören.
            }
        }
    }

    private void PlayMac(string path)
    {
        var psi = new ProcessStartInfo("/usr/bin/afplay") { UseShellExecute = false };
        psi.ArgumentList.Add("-v");
        psi.ArgumentList.Add(Math.Clamp(Volume, 0, 1).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        psi.ArgumentList.Add(path);
        using var p = Process.Start(psi);
        if (p is null) return;
        _current = p;
        p.WaitForExit(600_000);   // Sicherheitseinweisungen der Zusatz-Packs dauern bis zu 2,5 min
        _current = null;
    }

    private const uint SndAsync = 0x0001, SndNoDefault = 0x0002, SndFilename = 0x00020000;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PlaySound(string? pszSound, IntPtr hmod, uint fdwSound);

    [DllImport("winmm.dll")]
    private static extern int waveOutSetVolume(IntPtr hwo, uint dwVolume);

    /// <summary>
    /// Windows: asynchron abspielen und so lange warten, wie die Datei dauert. Synchron (SND_SYNC) ließe sich eine
    /// laufende Ansage nicht abbrechen – „Ansage stoppen“ und ein neuer Ansage-Knopf kämen erst danach an.
    /// </summary>
    private void PlayWindows(string path)
    {
        _stopSignal.Reset();
        double seconds = WavSeconds(path) ?? 600;   // ohne lesbaren Kopf: bis zum Stopp bzw. höchstens 10 min
        // Lautstärke nur für Flarelog (eigener Regler im Windows-Lautstärkemixer), links und rechts gleich.
        uint v = (uint)Math.Round(Math.Clamp(Volume, 0, 1) * 0xFFFF);
        try { waveOutSetVolume(IntPtr.Zero, v | (v << 16)); } catch (Exception) { /* dann eben Systemlautstärke */ }
        try
        {
            if (!PlaySound(path, IntPtr.Zero, SndAsync | SndFilename | SndNoDefault)) return;
            if (_stopSignal.Wait(TimeSpan.FromSeconds(seconds + 0.3))) PlaySound(null, IntPtr.Zero, 0);
        }
        finally
        {
            // Danach wieder voll – die Landeansage (Sprachausgabe) läuft im selben Programm.
            try { waveOutSetVolume(IntPtr.Zero, 0xFFFFFFFF); } catch (Exception) { }
        }
    }

    private static string Id(BinaryReader br) => System.Text.Encoding.ASCII.GetString(br.ReadBytes(4));

    /// <summary>Länge einer WAV-Datei aus ihrem Kopf (Datenmenge ÷ Bytes pro Sekunde); null, wenn nicht lesbar.</summary>
    public static double? WavSeconds(string path)
    {
        try
        {
            using var f = File.OpenRead(path);
            using var br = new BinaryReader(f);
            if (f.Length < 12 || Id(br) != "RIFF") return null;
            br.ReadUInt32();
            if (Id(br) != "WAVE") return null;
            uint byteRate = 0;
            while (f.Position + 8 <= f.Length)
            {
                var id = Id(br);
                uint size = br.ReadUInt32();
                if (id == "fmt " && size >= 12)
                {
                    long start = f.Position;
                    br.ReadUInt16(); br.ReadUInt16(); br.ReadUInt32();
                    byteRate = br.ReadUInt32();
                    f.Position = start + size;
                }
                else if (id == "data")
                {
                    // Manche Programme schreiben 0 oder zu viel als Größe – dann den Rest der Datei nehmen.
                    long data = size == 0 || f.Position + size > f.Length ? f.Length - f.Position : size;
                    return byteRate > 0 ? data / (double)byteRate : null;
                }
                else f.Position += size;
                if ((size & 1) == 1 && f.Position < f.Length) f.Position++;   // Chunks sind auf gerade Längen aufgefüllt
            }
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EndOfStreamException)
        {
            return null;
        }
    }

    private void StopCurrent()
    {
        try
        {
            // Windows: nur das Signal setzen – der Ansage-Thread beendet den Ton selbst. Ein PlaySound-Aufruf von hier
            // aus müsste warten, bis Windows den Ton freigibt (bei SND_SYNC bis zum Ende der Ansage), und würde den
            // Aufrufer blockieren – beim Schließen des Fensters bis zu „Keine Rückmeldung“.
            if (OperatingSystem.IsWindows()) _stopSignal.Set();
            else if (_current is { HasExited: false } p) p.Kill();
        }
        catch (Exception)
        {
            // nichts zu tun
        }
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        Stop();
        _thread?.Join(TimeSpan.FromSeconds(2));
    }
}
