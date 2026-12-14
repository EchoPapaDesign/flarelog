using AeroflyAcars.Core.Airports;

namespace AeroflyAcars.Core.Tracking;

/// <summary>Lage zum 3°-Gleitpfad der Bahn, auf die gerade zugeflogen wird (für die Seitenansicht im Anflug).</summary>
public sealed record GlidePathInfo
{
    public string Airport { get; init; } = "";
    public string Runway { get; init; } = "";
    /// <summary>Entfernung zur Landeschwelle (NM); negativ, wenn die Schwelle schon überflogen ist.</summary>
    public double DistanceNm { get; init; }
    /// <summary>Höhe über der Schwelle (ft).</summary>
    public double HeightFt { get; init; }
    /// <summary>Höhe, die der Gleitpfad hier vorsieht (ft über der Schwelle).</summary>
    public double TargetFt { get; init; }
    /// <summary>+ = zu hoch, − = zu tief (ft).</summary>
    public double DeviationFt { get; init; }
    /// <summary>Abweichung als Winkel (°) – danach richtet sich die Farbe, wie beim ILS.</summary>
    public double DeviationDeg { get; init; }
    /// <summary>0 = auf dem Pfad, 1 = leichte, 2 = deutliche Abweichung.</summary>
    public int Level { get; init; }
    /// <summary>Sinkrate, die bei der aktuellen Groundspeed den Pfad hält (ft/min).</summary>
    public double RequiredVsFpm { get; init; }
    /// <summary>Aktueller Bahnneigungswinkel (°, + = sinkend) – für die Neigung des Dreiecks.</summary>
    public double FlightPathDeg { get; init; }
    public double PathDeg { get; init; }
    public double ShowFromNm { get; init; }
}

/// <summary>
/// Erkennt die Bahn, auf die das Flugzeug zufliegt (höchstens 5 NM vor der Schwelle, ungefähr auf der verlängerten
/// Mittellinie und in Landerichtung), und rechnet die Lage zum 3°-Gleitpfad aus. Funktioniert an jeder Bahn mit
/// Koordinaten, auch ohne ILS. Die gewählte Bahn wird gehalten, solange sie passt – kein Springen zwischen Parallelbahnen.
/// </summary>
public sealed class GlidePathMonitor
{
    public const double PathDeg = 3.0;
    /// <summary>Überflughöhe der Schwelle auf dem Pfad (wie bei ILS und PAPI).</summary>
    public const double ThresholdCrossingFt = 50;
    public const double ShowFromNm = 5.0;
    /// <summary>Eine gewählte Bahn bleibt bis hierhin, damit die Anzeige an der 5-NM-Grenze nicht flackert.</summary>
    public const double KeepUntilNm = 5.5;
    public const double MaxOffsetDeg = 10, KeepOffsetDeg = 15;
    public const double MaxTrackDiffDeg = 30, KeepTrackDiffDeg = 45;
    /// <summary>Nahe der Schwelle zählt der seitliche Abstand in Metern statt als Winkel.</summary>
    public const double NearLateralM = 200;
    public const double MaxHeightFt = 3500;
    /// <summary>Nach dem Überfliegen der Schwelle bleibt die Anzeige noch so weit sichtbar (m).</summary>
    public const double PastThresholdM = 300;
    // Farbgrenzen: Winkel wie bei einem ILS-Gleitpfad, mit Mindestwerten in Fuß kurz vor der Schwelle
    public const double GreenDeg = 0.35, AmberDeg = 0.7, GreenMinFt = 30, AmberMinFt = 60;

    private const double FtPerNm = 6076.12;
    private const double MetersPerNm = 1852;

    private (Airport Airport, Runway Runway, RunwayEnd End, RunwayEnd Other)? _current;

    public void Reset() => _current = null;

    /// <param name="airborne">Nur in der Luft (am Boden gibt es keinen Anflug).</param>
    public GlidePathInfo? Update(FlightSample? s, bool airborne, AirportDatabase? airports, RunwayDatabase? runways)
    {
        if (s is null || !airborne || airports is null || runways is null)
        {
            _current = null;
            return null;
        }

        // Erst die bisherige Bahn – solange sie noch passt (großzügigere Grenzen), sonst neu suchen.
        if (_current is { } cur && Evaluate(s, cur.Airport, cur.End, cur.Other, keep: true) is { } kept)
            return kept;
        _current = null;

        GlidePathInfo? best = null;
        double bestScore = double.MaxValue;
        foreach (var apt in airports.Within(s.Latitude, s.Longitude, ShowFromNm + 4))
        {
            foreach (var rwy in runways.ForAirport(apt.Ident))
            {
                foreach (var (end, other) in new[] { (rwy.Low, rwy.High), (rwy.High, rwy.Low) })
                {
                    if (Evaluate(s, apt, end, other, keep: false) is not { } info) continue;
                    // Am besten: nah an der Mittellinie und in Bahnrichtung
                    double score = OffsetDeg(s, end, other) + TrackDiff(s, end, other) / 3;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = info;
                        _current = (apt, rwy, end, other);
                    }
                }
            }
        }
        return best;
    }

    private static (double Along, double Cross)? Project(FlightSample s, RunwayEnd end, RunwayEnd other)
    {
        if (end.Latitude is not { } la || end.Longitude is not { } lo || other.Latitude is not { } lb || other.Longitude is not { } lob)
            return null;
        double cos0 = Math.Cos(la * Math.PI / 180);
        const double r = 6371008.8;
        (double X, double Y) Local(double lat, double lon)
        {
            double d = lon - lo;
            if (d > 180) d -= 360;
            if (d < -180) d += 360;
            return (d * Math.PI / 180 * r * cos0, (lat - la) * Math.PI / 180 * r);
        }
        var (ox, oy) = Local(lb, lob);
        double len = Math.Sqrt(ox * ox + oy * oy);
        if (len < 100) return null;
        double ux = ox / len, uy = oy / len;
        double displaced = Math.Clamp((end.DisplacedFt ?? 0) / Geo.FeetPerMeter, 0, len / 2);
        var (x, y) = Local(s.Latitude, s.Longitude);
        return (x * ux + y * uy - displaced, x * uy - y * ux);
    }

    private static double OffsetDeg(FlightSample s, RunwayEnd end, RunwayEnd other)
    {
        if (Project(s, end, other) is not { } p) return 999;
        double before = Math.Max(1, -p.Along);
        return Math.Atan2(Math.Abs(p.Cross), before) * 180 / Math.PI;
    }

    private static double RunwayHeading(RunwayEnd end, RunwayEnd other) =>
        Geo.BearingDeg(end.Latitude!.Value, end.Longitude!.Value, other.Latitude!.Value, other.Longitude!.Value);

    private static double TrackDiff(FlightSample s, RunwayEnd end, RunwayEnd other) =>
        s.GroundSpeedKt < 30 ? 0 : Geo.AngleDiff(s.TrackDeg, RunwayHeading(end, other));

    private GlidePathInfo? Evaluate(FlightSample s, Airport apt, RunwayEnd end, RunwayEnd other, bool keep)
    {
        if (Project(s, end, other) is not { } p) return null;
        double before = -p.Along;                                   // m vor der Schwelle
        double maxNm = keep ? KeepUntilNm : ShowFromNm;
        if (before > maxNm * MetersPerNm || before < -PastThresholdM) return null;
        // Seitlich: im Keil um die verlängerte Mittellinie, kurz vor der Schwelle in Metern
        double offsetDeg = Math.Atan2(Math.Abs(p.Cross), Math.Max(1, before)) * 180 / Math.PI;
        if (offsetDeg > (keep ? KeepOffsetDeg : MaxOffsetDeg) && Math.Abs(p.Cross) > NearLateralM) return null;
        if (TrackDiff(s, end, other) > (keep ? KeepTrackDiffDeg : MaxTrackDiffDeg)) return null;

        double elev = end.ElevationFt ?? apt.ElevationFt ?? double.NaN;
        if (double.IsNaN(elev)) return null;
        double height = s.AltitudeFt - elev;
        if (height > MaxHeightFt || height < -200) return null;

        double tan = Math.Tan(PathDeg * Math.PI / 180);
        double beforeFt = before * Geo.FeetPerMeter;
        double target = ThresholdCrossingFt + Math.Max(0, beforeFt) * tan;
        double dev = height - target;
        // Winkel zum Zielpunkt des Pfads (dort, wo er die Bahn trifft) – wie beim ILS
        double aimFt = beforeFt + ThresholdCrossingFt / tan;
        double devDeg = Math.Atan2(height, Math.Max(1, aimFt)) * 180 / Math.PI - PathDeg;
        double absDev = Math.Abs(dev);
        int level = Math.Abs(devDeg) <= GreenDeg || absDev <= GreenMinFt ? 0
            : Math.Abs(devDeg) <= AmberDeg || absDev <= AmberMinFt ? 1 : 2;

        double gsFtMin = s.GroundSpeedKt * FtPerNm / 60;
        return new GlidePathInfo
        {
            Airport = apt.Ident,
            Runway = end.Ident,
            DistanceNm = Math.Round(before / MetersPerNm, 2),
            HeightFt = Math.Round(height),
            TargetFt = Math.Round(target),
            DeviationFt = Math.Round(dev),
            DeviationDeg = Math.Round(devDeg, 2),
            Level = level,
            RequiredVsFpm = Math.Round(gsFtMin * tan / 10) * 10,
            FlightPathDeg = gsFtMin > 1 ? Math.Round(Math.Atan2(-s.VerticalSpeedFpm, gsFtMin) * 180 / Math.PI, 1) : 0,
            PathDeg = PathDeg,
            ShowFromNm = ShowFromNm,
        };
    }
}
