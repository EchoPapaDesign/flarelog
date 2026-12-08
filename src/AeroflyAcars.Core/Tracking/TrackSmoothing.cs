namespace AeroflyAcars.Core.Tracking;

/// <summary>
/// Glättet die Spur am Boden für die Kartenanzeige. Aerofly sendet die Position nur auf 4 Nachkommastellen
/// (etwa 11 m Nord-Süd, 8 m Ost-West in Mitteleuropa) – beim Rollen mit 15 kt springt der Punkt deshalb von Raster
/// zu Raster, und die Linie wird zur Treppe. In der Luft fällt das bei den großen Abständen nicht auf.
/// Geglättet wird nur die Anzeige; Bericht und PIREP bekommen die gemessenen Punkte.
/// </summary>
public static class TrackSmoothing
{
    /// <summary>Darunter gilt ein Punkt als „am Boden“ (Rollen, Ausrollen).</summary>
    public const double GroundKt = 50;

    /// <summary>Halbe Fensterbreite des gleitenden Mittels.</summary>
    public static readonly TimeSpan HalfWindow = TimeSpan.FromSeconds(3);

    public static List<(double Lat, double Lon)> ForDisplay(IReadOnlyList<FlightSample> samples)
    {
        var result = new List<(double, double)>(samples.Count);
        for (int i = 0; i < samples.Count; i++)
        {
            var s = samples[i];
            if (s.GroundSpeedKt >= GroundKt)
            {
                result.Add((s.Latitude, s.Longitude));
                continue;
            }
            double lat = 0, lon = 0;
            int n = 0;
            for (int j = i; j >= 0 && s.Time - samples[j].Time <= HalfWindow && samples[j].GroundSpeedKt < GroundKt; j--)
            { lat += samples[j].Latitude; lon += samples[j].Longitude; n++; }
            for (int j = i + 1; j < samples.Count && samples[j].Time - s.Time <= HalfWindow && samples[j].GroundSpeedKt < GroundKt; j++)
            { lat += samples[j].Latitude; lon += samples[j].Longitude; n++; }
            result.Add((lat / n, lon / n));
        }
        return result;
    }

    /// <summary>
    /// Ein Sprung zwischen zwei Messpunkten – Zeitsprung (Time skip), Slew, neue Position gewählt: deutlich weiter, als
    /// das Flugzeug mit seiner Geschwindigkeit in der Zeit hätte kommen können.
    /// </summary>
    public static bool IsJump(FlightSample a, FlightSample b)
    {
        double dt = Math.Max(1, (b.Time - a.Time).TotalSeconds);
        double nm = Geo.DistanceNm(a.Latitude, a.Longitude, b.Latitude, b.Longitude);
        double possible = Math.Max(a.GroundSpeedKt, b.GroundSpeedKt) * dt / 3600;
        return nm > 2 && nm > possible * 3 + 1;
    }

    /// <summary>
    /// Spur für die Karte in Abschnitten: An Sprüngen beginnt ein neuer Abschnitt, damit keine Verbindungslinie quer
    /// über die Karte entsteht (Testbericht AeRodri: „Dreieck“ nach Time skip). Höchstens rund <paramref name="maxPoints"/>
    /// Punkte; Anfang und Ende jedes Abschnitts bleiben immer erhalten.
    /// </summary>
    public static List<List<double[]>> Segments(IReadOnlyList<FlightSample> samples, int maxPoints = 1500)
    {
        var display = ForDisplay(samples);
        var segments = new List<List<double[]>>();
        if (display.Count == 0) return segments;
        int step = Math.Max(1, display.Count / maxPoints);
        var current = new List<double[]>();
        for (int i = 0; i < display.Count; i++)
        {
            bool jump = i > 0 && IsJump(samples[i - 1], samples[i]);
            if (jump)
            {
                if (current.Count > 0) segments.Add(current);
                current = new List<double[]>();
            }
            bool last = i == display.Count - 1 || IsJump(samples[i], samples[Math.Min(i + 1, samples.Count - 1)]);
            if (current.Count == 0 || last || i % step == 0)
                current.Add(new[] { display[i].Lat, display[i].Lon });
        }
        if (current.Count > 0) segments.Add(current);
        return segments;
    }
}
