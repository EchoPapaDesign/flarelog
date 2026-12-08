using System.Globalization;

namespace AeroflyAcars.Core.Airports;

/// <summary>
/// Missweisung (magnetische Variation) aus der OurAirports-Navaid-Liste: Jedes VOR/NDB führt seine Variation, positiv =
/// Ost. Für eine Position wird zwischen den nächstgelegenen Funkfeuern gemittelt (Gewicht 1/Abstand²) – genau genug für
/// die Anzeige (±1–2°). Über offenem Meer, fern von Funkfeuern, gibt es keinen Wert; dann bleibt der rechtweisende Kurs.
/// Aerofly liefert per UDP nur den rechtweisenden Kurs; Piloten arbeiten mit dem missweisenden (Testbericht AeRodri).
/// </summary>
public sealed class MagneticVariation
{
    public const double MaxDistanceNm = 600;
    private const int CellDeg = 5;

    private readonly Dictionary<(int, int), List<(double Lat, double Lon, double Var)>> _cells = new();

    public int Count { get; private set; }

    public static MagneticVariation LoadCsv(string path)
    {
        using var reader = new StreamReader(path);
        return Parse(reader);
    }

    public static MagneticVariation Parse(TextReader reader)
    {
        var mv = new MagneticVariation();
        var header = reader.ReadLine();
        if (header is null) return mv;
        var cols = AirportDatabase.SplitCsvLine(header);
        int iLat = cols.IndexOf("latitude_deg"), iLon = cols.IndexOf("longitude_deg"), iVar = cols.IndexOf("magnetic_variation_deg");
        if (iLat < 0 || iLon < 0 || iVar < 0) throw new InvalidDataException("navaids.csv: Spalten fehlen.");
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var f = AirportDatabase.SplitCsvLine(line);
            if (f.Count <= Math.Max(iVar, Math.Max(iLat, iLon))) continue;
            if (!double.TryParse(f[iLat], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(f[iLon], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) ||
                !double.TryParse(f[iVar], NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) continue;
            if (Math.Abs(v) > 90) continue;
            mv.Add(lat, lon, v);
        }
        return mv;
    }

    public void Add(double lat, double lon, double variationEast)
    {
        var key = Cell(lat, lon);
        if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new();
        list.Add((lat, lon, variationEast));
        Count++;
    }

    private static (int, int) Cell(double lat, double lon) =>
        ((int)Math.Floor(lat / CellDeg), (int)Math.Floor(lon / CellDeg));

    /// <summary>Variation in Grad (positiv = Ost) oder null, wenn kein Funkfeuer in der Nähe ist.</summary>
    public double? At(double lat, double lon)
    {
        var (cy, cx) = Cell(lat, lon);
        var near = new List<(double D, double V)>();
        int ring = Math.Abs(lat) > 60 ? 6 : 3;
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -ring; dx <= ring; dx++)
            {
                int x = cx + dx;
                const int cells = 360 / CellDeg, half = 180 / CellDeg;
                x = ((x + half) % cells + cells) % cells - half;   // über die Datumsgrenze hinweg
                if (!_cells.TryGetValue((cy + dy, x), out var list)) continue;
                foreach (var p in list)
                {
                    double d = Geo.DistanceNm(lat, lon, p.Lat, p.Lon);
                    if (d <= MaxDistanceNm) near.Add((d, p.Var));
                }
            }
        if (near.Count == 0) return null;
        near.Sort((a, b) => a.D.CompareTo(b.D));
        if (near[0].D < 1) return near[0].V;
        double sw = 0, sv = 0;
        foreach (var (d, v) in near.Take(6))
        {
            double w = 1 / (d * d);
            sw += w; sv += w * v;
        }
        return sv / sw;
    }

    /// <summary>Missweisender Kurs aus rechtweisendem; ohne Variation unverändert.</summary>
    public static double ToMagnetic(double trueDeg, double? variationEast) =>
        variationEast is { } v ? ((trueDeg - v) % 360 + 360) % 360 : trueDeg;
}
