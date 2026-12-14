using AeroflyAcars.Core.Airports;

namespace AeroflyAcars.Core.Tracking;

/// <summary>
/// Eine Abweichung in der Flugbetriebs-Auswertung (angelehnt an FOQA bei echten Airlines).
/// <see cref="Level"/> 1 = kleinere Abweichung, 2 = deutliche Abweichung.
/// </summary>
public sealed record OpsEvent(string Code, int Level, string Text, DateTimeOffset? Time = null);

/// <summary>
/// Die Landung auf der Bahn: Aufsetzpunkt, Abstand zur Mittellinie, Überflughöhe der Schwelle und Restbahn.
/// Längen in Metern ab der Landeschwelle (eine versetzte Schwelle ist berücksichtigt); seitlich + = rechts.
/// </summary>
public sealed record RunwayLanding
{
    public string Runway { get; init; } = "";
    /// <summary>Ganze Bahn vom Bahnanfang bis zum Ende (m).</summary>
    public double LengthM { get; init; }
    public double WidthM { get; init; }
    /// <summary>So weit hinter dem Bahnanfang liegt die Landeschwelle (m).</summary>
    public double DisplacedM { get; init; }
    /// <summary>Landestrecke ab der Schwelle (m).</summary>
    public double LandingDistanceM { get; init; }
    /// <summary>Aufsetzzone: bis hierhin gilt eine Landung nicht als lang (m ab Schwelle).</summary>
    public double TouchdownZoneM { get; init; }
    public double TouchdownM { get; init; }
    public double CenterlineOffsetM { get; init; }
    public double? ThresholdHeightFt { get; init; }
    /// <summary>Wo das Flugzeug unter 30 kt war (m ab Schwelle).</summary>
    public double? SlowedM { get; init; }
    /// <summary>Restliche Bahn ab dort (m).</summary>
    public double? RemainingM { get; init; }
    /// <summary>Verlauf für die Skizze: [m ab Schwelle, m seitlich, 1 = in der Luft / 0 = am Boden].</summary>
    public List<double[]> Path { get; init; } = new();
    /// <summary>
    /// Anflugprofil für die Seitenansicht: [NM vor der Schwelle, ft über der Schwelle], vom Eindrehen auf den Endanflug
    /// (höchstens 5,5 NM) bis zum Aufsetzen. Leer bei älteren Berichten.
    /// </summary>
    public List<double[]> Profile { get; init; } = new();
}

/// <summary>Flugbetriebs-Auswertung und Bahngeometrie der Landung – nur aus Werten, die Aerofly wirklich sendet.</summary>
public static class FlightOps
{
    // Schwellen – bewusst mit etwas Spielraum: Lieber eine echte Abweichung übersehen als einen Fehlalarm melden.
    public const double BankMinorDeg = 30, BankMinorSec = 5;
    public const double BankMajorDeg = 45, BankMajorSec = 3;
    public const double SinkTopFt = 1000, SinkBottomFt = 50;
    public const double SinkMinorFpm = 1000, SinkMajorFpm = 1500, SinkSec = 3;
    public const double StableGateFt = 500, StableBankDeg = 15, StableTrackDeg = 15, StableSec = 3;
    /// <summary>
    /// Zeitfenster vor dem Aufsetzen: Ein Endanflug ab 1.000 ft dauert auch langsam selten über 3 min, ab 500 ft selten
    /// über 90 s. Was davor lag (Tiefflug, Platzrunde, Hubschrauber in geringer Höhe), ist kein Endanflug.
    /// </summary>
    public static readonly TimeSpan SinkWindow = TimeSpan.FromMinutes(4), StableWindow = TimeSpan.FromSeconds(90);
    public const double TaxiMaxKt = 30, TaxiSec = 15, TaxiEdgeSec = 30;
    public const double HardLandingFpm = -400, VeryHardLandingFpm = -600;

    /// <summary>Aufsetzzone: höchstens 900 m bzw. ein Drittel der Landestrecke.</summary>
    public const double TouchdownZoneMaxM = 900;
    /// <summary>Spielraum für den Aufsetzpunkt: Messpunkte kommen einmal pro Sekunde (bei 140 kt ≈ 70 m Abstand).</summary>
    public const double TouchdownToleranceM = 50;
    /// <summary>So weit vor der Schwelle gilt eine Landung als zu kurz (Ungenauigkeit der Bahndaten).</summary>
    public const double ShortLandingM = 30;
    /// <summary>Weiter als so weit neben der Bahnachse passt die Landung nicht zu dieser Bahn.</summary>
    public const double MaxOffsetForRunwayM = 100;
    public const double DefaultWidthM = 45;
    /// <summary>
    /// Plausibilität: Ist das Flugzeug beim erkannten Aufsetzen schon über 25 % langsamer als 10 s davor, wurde das
    /// Aufsetzen zu spät erkannt (so stark bremst kein Flugzeug in der Luft) – dann keine Bahnauswertung statt einer falschen.
    /// </summary>
    public const double MaxAirborneSlowdown = 0.25;
    private const double EarthRadiusM = 6371008.8;
    private const double MaxGapSec = 3;

    private static string N(double v) => v.ToString("N0", Lang.Culture);

    /// <summary>
    /// Geometrie der Landung auf der erkannten Bahn. Null, wenn Koordinaten fehlen oder das Aufsetzen nicht auf dieser
    /// Bahn lag (z. B. Gras daneben oder abweichende Bahndaten).
    /// </summary>
    public static RunwayLanding? MeasureLanding(FlightTracker t, Runway runway, RunwayEnd end, RunwayEnd other, double? airportElevationFt = null)
    {
        var td = t.TouchdownSample;
        if (td is null || end.Latitude is not { } lat0 || end.Longitude is not { } lon0 ||
            other.Latitude is not { } lat1 || other.Longitude is not { } lon1)
            return null;

        double cos0 = Math.Cos(lat0 * Math.PI / 180);
        (double X, double Y) Local(double lat, double lon)
        {
            double dLon = lon - lon0;
            if (dLon > 180) dLon -= 360;
            if (dLon < -180) dLon += 360;
            return (dLon * Math.PI / 180 * EarthRadiusM * cos0, (lat - lat0) * Math.PI / 180 * EarthRadiusM);
        }

        var (ox, oy) = Local(lat1, lon1);
        double length = Math.Sqrt(ox * ox + oy * oy);
        if (length < 100) return null;
        double ux = ox / length, uy = oy / length;
        double displaced = Math.Clamp((end.DisplacedFt ?? 0) / Geo.FeetPerMeter, 0, length / 2);
        double lda = length - displaced;
        double width = runway.WidthFt is { } w && w / Geo.FeetPerMeter is >= 10 and <= 100 ? w / Geo.FeetPerMeter : DefaultWidthM;

        (double Along, double Cross) Project(FlightSample s)
        {
            var (x, y) = Local(s.Latitude, s.Longitude);
            return (x * ux + y * uy - displaced, x * uy - y * ux);
        }

        var (tdAlong, tdCross) = Project(td);
        if (Math.Abs(tdCross) > MaxOffsetForRunwayM || tdAlong < -600 || tdAlong > lda + 300) return null;

        var samples = t.Samples;
        int tdIdx = IndexOf(samples, td);
        if (tdIdx < 0 || !TouchdownPlausible(samples, tdIdx)) return null;

        // Überflughöhe der Schwelle: Höhe zwischen den zwei Messpunkten davor und dahinter, über der Aufsetzhöhe.
        // Bahnneigung zwischen Schwelle und Aufsetzpunkt aus den Bahnhöhen (falls bekannt).
        double? thresholdFt = null;
        if (tdAlong >= 0)
        {
            double slopeFtPerM = end.ElevationFt is { } e0 && other.ElevationFt is { } e1 ? (e1 - e0) / length : 0;
            for (int k = tdIdx; k > 0; k--)
            {
                var a = samples[k - 1];
                var b = samples[k];
                if ((b.Time - a.Time).TotalSeconds > MaxGapSec || (td.Time - a.Time).TotalMinutes > 3) break;
                double pa = Project(a).Along, pb = Project(b).Along;
                if (pa < 0 && pb >= 0)
                {
                    double f = pb - pa > 0 ? -pa / (pb - pa) : 0;
                    double alt = a.AltitudeFt + (b.AltitudeFt - a.AltitudeFt) * f;
                    thresholdFt = Math.Max(0, alt - td.AltitudeFt + slopeFtPerM * tdAlong);
                    break;
                }
            }
        }

        // Wo das Flugzeug langsam war (unter 30 kt) – daraus die Restbahn.
        double? slowed = null;
        int lastIdx = samples.Count - 1;
        for (int i = tdIdx; i < samples.Count; i++)
        {
            if ((samples[i].Time - td.Time).TotalMinutes > 5) { lastIdx = i; break; }
            if (samples[i].GroundSpeedKt < FlightTracker.TaxiInKt)
            {
                slowed = Project(samples[i]).Along;
                lastIdx = i;
                break;
            }
        }

        // Verlauf für die Skizze: ab 1,5 km vor der Schwelle (höchstens 2 min vor dem Aufsetzen) bis zum Langsamwerden.
        var path = new List<double[]>();
        int first = tdIdx;
        while (first > 0 && (td.Time - samples[first - 1].Time).TotalSeconds <= 120 && Project(samples[first - 1]).Along >= -1500)
            first--;
        int count = lastIdx - first + 1;
        int step = Math.Max(1, (int)Math.Ceiling(count / 80.0));
        for (int i = first; i <= lastIdx; i++)
        {
            if ((i - first) % step != 0 && i != tdIdx && i != lastIdx) continue;
            var (al, cr) = Project(samples[i]);
            path.Add(new[] { Math.Round(al), Math.Round(cr, 1), i < tdIdx ? 1 : 0 });
        }

        // Anflugprofil: vom Aufsetzen rückwärts, solange das Flugzeug im Endanflug war – höchstens 5,5 NM vor der Schwelle,
        // im Keil um die verlängerte Mittellinie und ungefähr in Landerichtung (wie die Live-Anzeige). Höhe über der
        // Schwelle aus den Bahndaten (sonst Flugplatzhöhe, zur Not die Aufsetzhöhe).
        double thrElev = end.ElevationFt ?? airportElevationFt ?? td.AltitudeFt;
        double rwyHdg = (Math.Atan2(ux, uy) * 180 / Math.PI + 360) % 360;
        var profile = new List<double[]>();
        int pFirst = tdIdx;
        for (int i = tdIdx - 1; i >= 0; i--)
        {
            var smp = samples[i];
            if ((td.Time - smp.Time).TotalMinutes > 10 || (samples[i + 1].Time - smp.Time).TotalSeconds > MaxGapSec) break;
            var (al, cr) = Project(smp);
            double before = -al;
            if (before > GlidePathMonitor.KeepUntilNm * 1852) break;
            if (Math.Abs(cr) > Math.Max(GlidePathMonitor.NearLateralM, Math.Tan(GlidePathMonitor.KeepOffsetDeg * Math.PI / 180) * Math.Max(0, before))) break;
            if (smp.GroundSpeedKt > 30 && Geo.AngleDiff(smp.TrackDeg, rwyHdg) > GlidePathMonitor.KeepTrackDiffDeg) break;
            pFirst = i;
        }
        if (tdIdx - pFirst >= 3)
        {
            int pCount = tdIdx - pFirst + 1;
            int pStep = Math.Max(1, (int)Math.Ceiling(pCount / 200.0));
            for (int i = pFirst; i <= tdIdx; i++)
            {
                if ((i - pFirst) % pStep != 0 && i != tdIdx) continue;
                profile.Add(new[] { Math.Round(-Project(samples[i]).Along / 1852, 3), Math.Round(samples[i].AltitudeFt - thrElev) });
            }
        }

        return new RunwayLanding
        {
            Runway = end.Ident,
            Profile = profile,
            LengthM = Math.Round(length),
            WidthM = Math.Round(width),
            DisplacedM = Math.Round(displaced),
            LandingDistanceM = Math.Round(lda),
            TouchdownZoneM = Math.Round(Math.Min(TouchdownZoneMaxM, lda / 3)),
            TouchdownM = Math.Round(tdAlong),
            CenterlineOffsetM = Math.Round(tdCross, 1),
            ThresholdHeightFt = thresholdFt is { } h ? Math.Round(h) : null,
            SlowedM = slowed is { } sl ? Math.Round(sl) : null,
            RemainingM = slowed is { } sl2 ? Math.Round(Math.Max(0, lda - sl2)) : null,
            Path = path,
        };
    }

    /// <summary>
    /// Abweichungen des Flugs. Nur sinnvoll nach dem Aufsetzen (vorher fehlt der Anflug); ohne Landung leer.
    /// </summary>
    public static List<OpsEvent> Check(FlightTracker t, int bounces, RunwayLanding? rwy, double? runwayHeadingTrue)
    {
        var events = new List<OpsEvent>();
        var samples = t.Samples;
        var td = t.TouchdownSample;
        if (td is null || samples.Count < 2) return events;
        int tdIdx = IndexOf(samples, td);
        if (tdIdx < 0) return events;
        double tdAlt = td.AltitudeFt;

        // --- Querneigung im Flug ---
        DateTimeOffset? airFrom = t.Takeoff ?? (t.StartedAirborne ? samples[0].Time : null);
        if (airFrom is { } af)
        {
            int from = FirstIndexAtOrAfter(samples, af);
            if (from >= 0 && from < tdIdx)
            {
                var major = Runs(samples, from, tdIdx - 1, s => Math.Abs(s.RollDeg) > BankMajorDeg, s => Math.Abs(s.RollDeg), BankMajorSec);
                var minor = Runs(samples, from, tdIdx - 1, s => Math.Abs(s.RollDeg) > BankMinorDeg, s => Math.Abs(s.RollDeg), BankMinorSec);
                if (major.Count > 0)
                    events.Add(new OpsEvent("bank", 2, Lang.T($"Querneigung bis {N(major.Peak)}° (über {N(BankMajorDeg)}°)",
                        $"Bank angle up to {N(major.Peak)}° (above {N(BankMajorDeg)}°)"), major.First));
                else if (minor.Count > 0)
                    events.Add(new OpsEvent("bank", 1, Lang.T($"Querneigung bis {N(minor.Peak)}° ({N(minor.TotalSec)} s über {N(BankMinorDeg)}°)",
                        $"Bank angle up to {N(minor.Peak)}° ({N(minor.TotalSec)} s above {N(BankMinorDeg)}°)"), minor.First));
            }
        }

        // --- Endanflug: Sinkrate unter 1.000 ft, Stabilität unter 500 ft (Höhe über dem Aufsetzpunkt) ---
        int top = FinalApproachStart(samples, tdIdx, td, SinkTopFt, SinkWindow);
        if (top >= 0)
        {
            bool InBand(FlightSample s, double upper)
            {
                double h = s.AltitudeFt - tdAlt;
                return h >= SinkBottomFt && h <= upper;
            }
            var major = Runs(samples, top, tdIdx - 1, s => InBand(s, SinkTopFt) && s.VerticalSpeedFpm < -SinkMajorFpm, s => -s.VerticalSpeedFpm, SinkSec);
            var minor = Runs(samples, top, tdIdx - 1, s => InBand(s, SinkTopFt) && s.VerticalSpeedFpm < -SinkMinorFpm, s => -s.VerticalSpeedFpm, SinkSec);
            if (major.Count > 0)
                events.Add(new OpsEvent("sink", 2, Lang.T($"Sinkrate bis {N(major.Peak)} fpm unter {N(SinkTopFt)} ft",
                    $"Sink rate up to {N(major.Peak)} fpm below {N(SinkTopFt)} ft"), major.First));
            else if (minor.Count > 0)
                events.Add(new OpsEvent("sink", 1, Lang.T($"Sinkrate bis {N(minor.Peak)} fpm unter {N(SinkTopFt)} ft",
                    $"Sink rate up to {N(minor.Peak)} fpm below {N(SinkTopFt)} ft"), minor.First));
        }

        int gate = FinalApproachStart(samples, tdIdx, td, StableGateFt, StableWindow);
        if (gate >= 0)
        {
            var reasons = new List<string>();
            DateTimeOffset? at = null;
            var bank = Runs(samples, gate, tdIdx - 1,
                s => s.AltitudeFt - tdAlt >= SinkBottomFt && Math.Abs(s.RollDeg) > StableBankDeg, s => Math.Abs(s.RollDeg), StableSec);
            if (bank.Count > 0)
            {
                reasons.Add(Lang.T($"Querneigung bis {N(bank.Peak)}°", $"bank up to {N(bank.Peak)}°"));
                at = bank.First;
            }
            if (runwayHeadingTrue is { } rh)
            {
                var off = Runs(samples, gate, tdIdx - 1,
                    s => s.AltitudeFt - tdAlt >= SinkBottomFt && s.GroundSpeedKt > 30 && Geo.AngleDiff(s.TrackDeg, rh) > StableTrackDeg,
                    s => Geo.AngleDiff(s.TrackDeg, rh), StableSec);
                if (off.Count > 0)
                {
                    reasons.Add(Lang.T($"bis {N(off.Peak)}° neben dem Bahnkurs", $"up to {N(off.Peak)}° off the runway heading"));
                    at = at is { } a0 && a0 < off.First!.Value ? a0 : off.First;
                }
            }
            if (reasons.Count > 0)
                events.Add(new OpsEvent("unstable", 1, Lang.T($"Anflug unter {N(StableGateFt)} ft nicht stabilisiert: ", $"Approach not stabilised below {N(StableGateFt)} ft: ") +
                    string.Join(", ", reasons), at));
        }

        // --- Landung ---
        if (t.LandingRateFpm is { } rate)
        {
            if (rate < VeryHardLandingFpm)
                events.Add(new OpsEvent("hard", 2, Lang.T($"Sehr harte Landung ({N(rate)} fpm)", $"Very hard landing ({N(rate)} fpm)"), td.Time));
            else if (rate < HardLandingFpm)
                events.Add(new OpsEvent("hard", 1, Lang.T($"Harte Landung ({N(rate)} fpm)", $"Hard landing ({N(rate)} fpm)"), td.Time));
        }
        if (bounces > 0)
            events.Add(new OpsEvent("bounce", 1, Lang.T($"Bounce ({bounces}×)", $"Bounce ({bounces}×)"), td.Time));

        if (rwy is not null)
        {
            if (rwy.TouchdownM < -ShortLandingM)
                events.Add(new OpsEvent("short", 2, Lang.T($"Vor der Schwelle aufgesetzt ({N(-rwy.TouchdownM)} m davor)",
                    $"Touched down before the threshold ({N(-rwy.TouchdownM)} m short)"), td.Time));
            else if (rwy.TouchdownM > rwy.LandingDistanceM / 2 + TouchdownToleranceM)
                events.Add(new OpsEvent("long", 2, Lang.T($"Sehr lange Landung: aufgesetzt nach {N(rwy.TouchdownM)} m, hinter der Bahnmitte",
                    $"Very long landing: touched down after {N(rwy.TouchdownM)} m, past the runway midpoint"), td.Time));
            else if (rwy.TouchdownM > rwy.TouchdownZoneM + TouchdownToleranceM)
                events.Add(new OpsEvent("long", 1, Lang.T($"Lange Landung: aufgesetzt nach {N(rwy.TouchdownM)} m (Aufsetzzone {N(rwy.TouchdownZoneM)} m)",
                    $"Long landing: touched down after {N(rwy.TouchdownM)} m (touchdown zone {N(rwy.TouchdownZoneM)} m)"), td.Time));

            double offLimit = Math.Max(10, rwy.WidthM * 0.3);
            if (Math.Abs(rwy.CenterlineOffsetM) > offLimit)
                events.Add(new OpsEvent("centerline", 1, Lang.T($"{N(Math.Abs(rwy.CenterlineOffsetM))} m {(rwy.CenterlineOffsetM > 0 ? "rechts" : "links")} der Mittellinie aufgesetzt",
                    $"Touched down {N(Math.Abs(rwy.CenterlineOffsetM))} m {(rwy.CenterlineOffsetM > 0 ? "right" : "left")} of the centreline"), td.Time));
        }

        // --- Rollen: über 30 kt (nicht kurz vor dem Startlauf und nicht direkt nach einem Startabbruch) ---
        var taxi = TaxiOverspeed(t);
        if (taxi.Count > 0)
            events.Add(new OpsEvent("taxi", 1, Lang.T($"Rollen mit bis zu {N(taxi.Peak)} kt (über {N(TaxiMaxKt)} kt)",
                $"Taxiing at up to {N(taxi.Peak)} kt (above {N(TaxiMaxKt)} kt)"), taxi.First));

        events.Sort((a, b) => Nullable.Compare(a.Time, b.Time));
        return events;
    }

    /// <summary>Bewertung in Worten: sauber, kleinere oder deutliche Abweichungen.</summary>
    public static string Grade(IReadOnlyList<OpsEvent> events) =>
        events.Count == 0 ? Lang.T("sauber", "clean")
        : events.Any(e => e.Level >= 2) ? Lang.T("deutliche Abweichungen", "significant deviations")
        : Lang.T("kleinere Abweichungen", "minor deviations");

    private readonly record struct RunResult(int Count, double TotalSec, double Peak, DateTimeOffset? First);

    /// <summary>
    /// Zusammenhängende Abschnitte, in denen die Bedingung mindestens <paramref name="minSec"/> lang gilt.
    /// Einzelne Ausreißer zählen nicht; Lücken über 3 s (Pause, Zeitsprung) beenden einen Abschnitt.
    /// </summary>
    private static RunResult Runs(IReadOnlyList<FlightSample> s, int from, int to, Func<FlightSample, bool> cond,
        Func<FlightSample, double> value, double minSec)
    {
        int count = 0;
        double total = 0, peak = 0;
        DateTimeOffset? first = null;
        int start = -1;
        double runPeak = 0;
        void Close(int endIdx)
        {
            if (start < 0) return;
            double dur = (s[endIdx].Time - s[start].Time).TotalSeconds;
            if (dur >= minSec)
            {
                count++;
                total += dur;
                peak = Math.Max(peak, runPeak);
                first ??= s[start].Time;
            }
            start = -1;
        }
        for (int i = Math.Max(0, from); i <= to && i < s.Count; i++)
        {
            bool ok = cond(s[i]);
            if (ok && start >= 0 && (s[i].Time - s[i - 1].Time).TotalSeconds > MaxGapSec) Close(i - 1);
            if (ok)
            {
                if (start < 0) { start = i; runPeak = 0; }
                runPeak = Math.Max(runPeak, value(s[i]));
            }
            else if (start >= 0) Close(i - 1);
        }
        if (start >= 0) Close(Math.Min(to, s.Count - 1));
        return new RunResult(count, total, peak, first);
    }

    /// <summary>
    /// Erster Messpunkt des Endanflugs unter <paramref name="topFt"/> über dem Aufsetzpunkt: vom Aufsetzen rückwärts,
    /// bis es höher wird, höchstens <paramref name="window"/> zurück. -1, wenn nichts davon aufgezeichnet ist.
    /// </summary>
    private static int FinalApproachStart(IReadOnlyList<FlightSample> s, int tdIdx, FlightSample td, double topFt, TimeSpan window)
    {
        int first = -1;
        for (int i = tdIdx - 1; i >= 0; i--)
        {
            if (s[i].AltitudeFt - td.AltitudeFt > topFt) break;
            if (td.Time - s[i].Time > window) break;
            first = i;
        }
        return first;
    }

    private static RunResult TaxiOverspeed(FlightTracker t)
    {
        var samples = t.Samples;
        var phases = t.Events.Where(e => e.PhaseChange).ToList();
        var result = new RunResult(0, 0, 0, null);
        for (int p = 0; p < phases.Count; p++)
        {
            if (phases[p].Phase is not (FlightPhase.TaxiOut or FlightPhase.TaxiIn)) continue;
            var from = phases[p].Time;
            var to = p + 1 < phases.Count ? phases[p + 1].Time : (t.BlockOn ?? DateTimeOffset.MaxValue);
            // Am Rand der Rollphase wird beschleunigt bzw. gebremst (Startlauf, Startabbruch) – das ist kein Rollen.
            var edge = TimeSpan.FromSeconds(TaxiEdgeSec);
            if (phases[p].Phase == FlightPhase.TaxiOut) from += edge;
            if (to != DateTimeOffset.MaxValue) to -= edge;
            if (to <= from) continue;
            int i0 = FirstIndexAtOrAfter(samples, from);
            if (i0 < 0) continue;
            int i1 = i0;
            while (i1 + 1 < samples.Count && samples[i1 + 1].Time <= to) i1++;
            var r = Runs(samples, i0, i1, s => s.GroundSpeedKt > TaxiMaxKt, s => s.GroundSpeedKt, TaxiSec);
            if (r.Count > 0)
                result = new RunResult(result.Count + r.Count, result.TotalSec + r.TotalSec, Math.Max(result.Peak, r.Peak), result.First ?? r.First);
        }
        return result;
    }

    /// <summary>False, wenn das Flugzeug am Aufsetzpunkt schon deutlich langsamer ist als 8–15 s davor.</summary>
    public static bool TouchdownPlausible(IReadOnlyList<FlightSample> samples, int tdIdx)
    {
        var td = samples[tdIdx];
        for (int i = tdIdx - 1; i >= 0; i--)
        {
            double back = (td.Time - samples[i].Time).TotalSeconds;
            if (back < 8) continue;
            return back > 15 || td.GroundSpeedKt >= samples[i].GroundSpeedKt * (1 - MaxAirborneSlowdown);
        }
        return true;
    }

    private static int IndexOf(IReadOnlyList<FlightSample> s, FlightSample x)
    {
        for (int i = s.Count - 1; i >= 0; i--)
            if (ReferenceEquals(s[i], x)) return i;
        for (int i = s.Count - 1; i >= 0; i--)
            if (s[i].Time == x.Time) return i;
        return -1;
    }

    private static int FirstIndexAtOrAfter(IReadOnlyList<FlightSample> s, DateTimeOffset time)
    {
        for (int i = 0; i < s.Count; i++)
            if (s[i].Time >= time) return i;
        return -1;
    }
}
