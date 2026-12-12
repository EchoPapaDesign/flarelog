using System.Globalization;
using AeroflyAcars.Core.Airports;
using AeroflyAcars.Core.SimBrief;

namespace AeroflyAcars.Core.Tracking;

/// <summary>
/// Erkennt die Flugphasen aus den Messpunkten und zeichnet Block-, Start- und Landezeiten auf.
///
/// Einschränkung des UDP-Broadcasts: Es gibt keine Höhe über Grund, kein On-Ground-Signal,
/// kein Fahrwerk und keinen Treibstoff. Deshalb arbeitet die Erkennung mit Heuristiken:
/// - Bodenhöhe = Höhe beim Rollen am Abflugort; am Ziel die Elevation aus SimBrief, --dest-elev
///   oder des nächstgelegenen Flugplatzes (OurAirports)
/// - Aufsetzen = Sinken endet, die Position läuft weiter, die Höhe bleibt stehen,
///   danach wird das Flugzeug deutlich langsamer
/// - Pause = Position und Höhe bleiben exakt gleich, obwohl Groundspeed gemeldet wird
///   (Aerofly sendet in der Pause die letzten Werte weiter)
/// Für Hubschrauber (Schwebeflug!) ist diese Logik noch nicht geeignet.
/// </summary>
public sealed class FlightTracker
{
    public const double TaxiStartKt = 3;
    public const double TakeoffRollKt = 40;
    public const double RejectTakeoffKt = 30;
    public const double AirborneStartKt = 80;
    public const double LiftoffAboveGroundFt = 15;
    /// <summary>Im Startlauf: bis so hoch über der Bahn (ft) gilt ein Messpunkt sicher als am Boden.</summary>
    public const double RollOnGroundFt = 3;
    public const double ClimbVsFpm = 300;
    public const double DescentVsFpm = -300;
    /// <summary>
    /// Aus dem Reiseflug wird ein Sinken erst dann zum Sinkflug (Descent), wenn es deutlich unter die Reiseflughöhe geht
    /// oder das Ziel nahe ist. Kleinere Abweichungen sind Stufensinkflüge (Step descent) – sonst löste jede kleine
    /// Korrektur „Sinkflug begonnen“ samt Kabinenansage aus (Testbericht AeRodri, Langstrecke FAOR–YPPH).
    /// </summary>
    public const double StepDescentMaxFt = 4000;
    public const double StepDescentMinFt = 1000;
    public const double ApproachHeightFt = 3000;
    /// <summary>Unterteilung des Anflugs (Testbericht AeRodri): Initial approach beim Durchsinken von FL100,
    /// Approach bei 5.000 ft über Platz, Final approach bei 3.000 ft (<see cref="ApproachHeightFt"/>).</summary>
    public const double InitialApproachAltFt = 10000;
    public const double IntermediateApproachHeightFt = 5000;
    /// <summary>Als Durchstarten zählt erneutes Steigen nur, wenn der Anflug tiefer als das (ft über Platz) war.
    /// Höher ist es Manövrieren, etwa in der Platzrunde oder beim Warten.</summary>
    public const double GoAroundMaxHeightFt = 1000;
    public const int PhaseConfirmSamples = 5;
    /// <summary>
    /// Zwischen Steigflug und Endanflug wird erst gewechselt, wenn sich die Höhe seit dem Höchst- bzw. Tiefpunkt um so
    /// viel geändert hat. Sonst kippt die Phase bei Rundflügen in geringer Höhe (Ju 52 über Lugano) bei jedem leichten
    /// Auf und Ab hin und her.
    /// </summary>
    public const double ClimbApproachSwitchFt = 300;
    public const double TouchdownMaxAltChangeFtPerSec = 1.0;
    public const double TouchdownMaxSampleGapSec = 3;
    public const double TouchdownToleranceFt = 30;
    public const double TouchdownMaxAboveFieldFt = 300;
    public const double TouchdownConfirmKt = 50;
    public const double TouchdownConfirmDecelKt = 8;
    /// <summary>
    /// So viel Geschwindigkeit (kt) verliert nur ein Flugzeug am Boden in <see cref="GroundRollWindow"/> – in der Luft,
    /// auch beim Abfangen und Ausschweben, geht es deutlich langsamer. Danach gilt der Kandidat als Aufsetzen, auch wenn
    /// die Höhe weiter fällt: Bahnen in Aerofly sind nicht immer eben (LEAS 29: Kuppe, dahinter 12 ft Gefälle).
    /// </summary>
    public const double GroundRollDecelKt = 10;
    public static readonly TimeSpan GroundRollWindow = TimeSpan.FromSeconds(8);
    public const double TaxiInKt = 30;
    public const double StoppedKt = 1;
    public static readonly TimeSpan PauseMinTime = TimeSpan.FromSeconds(2);
    public const double PauseMinExpectedMoveM = 50;
    public const double DepartureAirportRadiusNm = 3;
    public const double ArrivalAirportRadiusNm = 5;
    public static readonly TimeSpan ParkingTime = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan TouchdownAnnounceDelay = TimeSpan.FromSeconds(2.5);
    public const double TouchdownAnnounceFlatFt = 3;
    /// <summary>Sinkt die Höhe nach dem Kandidaten um mehr als das, war es nur das Abfangen (Flare/Ausschweben).</summary>
    public const double TouchdownSettleFt = 2;
    /// <summary>Wie <see cref="TouchdownSettleFt"/>, wenn die Bahnneigung bekannt ist und herausgerechnet wird.</summary>
    public const double TouchdownSettleOnRunwayFt = 1;
    /// <summary>Schnelle Ansage nur so nah an der Bahnoberfläche (ft) – mit bzw. ohne Abgleich am Abflugort.</summary>
    public const double AnnounceNearRunwayFt = 25;
    public const double AnnounceNearRunwayUncalibratedFt = 35;
    /// <summary>Ohne Bahndaten: so nah an der Platzhöhe (ft). Die Platzhöhe kann deutlich von der Bahn abweichen.</summary>
    public const double AnnounceNearFieldFt = 75;
    /// <summary>Ohne Bahndaten zusätzlich nötig: so viel langsamer (kt) seit dem Aufsetzen.</summary>
    public const double AnnounceMinDecelKt = 3;
    /// <summary>Über einer bekannten Bahn: höher als das ist kein Aufsetzen, sondern ein Abfangen in der Luft.</summary>
    public const double CandidateMaxAboveRunwayFt = 60;
    /// <summary>So nah an der späteren Rollhöhe gilt ein Messpunkt als Bodenkontakt (erster Kontakt vor Bounces).</summary>
    public const double FirstContactFt = 1.5;
    public static readonly TimeSpan FirstContactLookBack = TimeSpan.FromSeconds(30);
    /// <summary>
    /// So langsam fliegt kein Flächenflugzeug: Ist das Flugzeug „in der Luft“ (laut Phase) und am Platz so langsam,
    /// ist es gelandet, ohne dass das Aufsetzen erkannt wurde – typisch für stark geneigte Bahnen wie Courchevel,
    /// wo die Höhe beim Ausrollen bergauf weiter steigt.
    /// </summary>
    public const double SlowLandingKt = 20;
    /// <summary>Größte Bahnneigung, die beim Ausrollen angenommen wird (Courchevel: ca. 19 %).</summary>
    public const double MaxRunwaySlope = 0.25;
    /// <summary>So nah (ft) an der verlängerten Rollstrecke gilt ein Messpunkt als am Boden.</summary>
    public const double RollLineToleranceFt = 4;
    /// <summary>Nach dem Ausrollen wieder so schnell: neuer Start (Stop-and-go, Platzrunden).</summary>
    public const double RestartTakeoffKt = 40;
    /// <summary>Für einen neuen Start nach der Landung muss das Flugzeug so viel (kt) schneller sein als nach dem
    /// Ausrollen. Sonst ist es nur Rollen mit schwankender Geschwindigkeit (LPPT, beta.8: 48 → 43 → 42 kt beim Abrollen
    /// galt als „neuer Startlauf“ und danach als „Startabbruch“).</summary>
    public const double RestartAccelKt = 15;
    /// <summary>Abgehoben erst mit deutlichem Steigen. Auf ansteigenden Bahnen (LPPR 17) steigt die Höhe schon im
    /// Startlauf um 100–150 fpm – das ist kein Abheben.</summary>
    public const double LiftoffMinVsFpm = 250;


    private readonly List<FlightSample> _samples = new();
    private readonly List<FlightEvent> _events = new();
    private readonly IAirportLookup? _airports;
    private readonly IRunwayLookup? _runways;
    private bool _settling;
    private bool _initialApproachLogged, _approach5000Logged;
    private bool _announcedWhileSettling;
    /// <summary>Gemessene Höhe am Boden minus Bahnhöhe laut Datenbank, bestimmt am Startlauf.</summary>
    private double? _groundOffsetFt;

    private DateTimeOffset? _lastOnGround;
    private FlightPhase? _pendingPhase;
    private int _pendingCount;
    private DateTimeOffset _pendingSince;
    private double _pendingFromAltFt;
    /// <summary>Höhe des aktuellen Reiseflugs (nach jedem Stufensteig-/sinkflug neu).</summary>
    private double? _cruiseRefAltFt;
    /// <summary>Beginn eines Stufensinkflugs im Reiseflug (Zeit und Höhe), solange er noch kein Sinkflug ist.</summary>
    private DateTimeOffset? _stepDownSince;
    private double _stepDownFromFt;
    private TouchdownCandidate? _candidate;
    private double _approachMinAltFt = double.MaxValue;
    private DateTimeOffset _approachMinTime;
    // Höchstpunkt im Steigflug (für den Wechsel in den Endanflug)
    private FlightPhase? _climbExtremeFor;
    private double _climbMaxAltFt;
    private DateTimeOffset _climbMaxTime;
    private readonly HashSet<FlightEvent> _goAroundEvents = new(ReferenceEqualityComparer.Instance);
    /// <summary>Startlauf: Strecke (ft) und Höhe der Messpunkte am Boden – für geneigte Bahnen.</summary>
    private readonly List<(double D, double Alt)> _roll = new();
    private double _rollDistFt;
    private DateTimeOffset? _stoppedSince;
    private int _frozenCount;
    private DateTimeOffset _frozenSince;

    private sealed class TouchdownCandidate(FlightSample sample, double landingRateFpm, bool fieldKnown, Airport? airport)
    {
        public FlightSample Sample { get; } = sample;
        public double LandingRateFpm { get; } = Math.Min(landingRateFpm, 0);
        public bool FieldElevationKnown { get; } = fieldKnown;
        public Airport? Airport { get; } = airport;
        public bool Announced { get; set; }
        /// <summary>Seit dem Kandidaten so stark abgebremst, wie es nur am Boden geht.</summary>
        public bool Rolling { get; set; }
    }

    /// <param name="plan">SimBrief-Plan (optional).</param>
    /// <param name="destinationElevationFt">Zielelevation, falls ohne SimBrief bekannt; sonst aus dem Plan.</param>
    /// <param name="airports">Flughafendatenbank für Abflug-/Zielplatz und Elevation (optional).</param>
    /// <param name="runways">Bahndaten für die Bodenhöhe beim Aufsetzen (optional).</param>
    public FlightTracker(FlightPlan? plan = null, double? destinationElevationFt = null, IAirportLookup? airports = null,
        IRunwayLookup? runways = null)
    {
        _runways = runways;
        Plan = plan;
        DestinationElevationFt = destinationElevationFt ?? plan?.DestinationElevationFt;
        _airports = airports;
    }

    /// <summary>Elevation des Zielflughafens aus SimBrief oder --dest-elev.</summary>
    public double? DestinationElevationFt { get; }

    public FlightPlan? Plan { get; }
    public FlightPhase Phase { get; private set; } = FlightPhase.Preflight;
    public IReadOnlyList<FlightSample> Samples => _samples;
    public IReadOnlyList<FlightEvent> Events => _events;
    public FlightSample? LastSample => _samples.Count > 0 ? _samples[^1] : null;

    public DateTimeOffset? BlockOff { get; private set; }
    public DateTimeOffset? Takeoff { get; private set; }
    public DateTimeOffset? Touchdown { get; private set; }
    public DateTimeOffset? BlockOn { get; private set; }

    public Airport? DepartureAirport { get; private set; }
    public Airport? ArrivalAirport { get; private set; }

    public double? DepartureElevationFt { get; private set; }
    public double MaxAltitudeFt { get; private set; } = double.MinValue;
    public double? LandingRateFpm { get; private set; }
    public FlightSample? TouchdownSample { get; private set; }
    /// <summary>Neigung der Landebahn in Rollrichtung (0,19 = 19 % bergauf), falls aus dem Ausrollen bestimmt.</summary>
    public double? TouchdownSlope { get; private set; }
    public int GoArounds { get; private set; }
    public bool StartedAirborne { get; private set; }
    public double? LiftoffSpeedKt { get; private set; }
    /// <summary>Groundspeed beim Aufsetzen: der höhere Wert aus dem Kontakt-Messpunkt und dem davor – der Kontakt-
    /// Messpunkt kann schon eine knappe Sekunde abgebremst sein.</summary>
    public double? TouchdownGroundSpeedKt => TouchdownSample is { } td ? ContactGroundSpeedKt(td) : null;

    public double ContactGroundSpeedKt(FlightSample contact)
    {
        int i = _samples.LastIndexOf(contact);
        return i > 0 ? Math.Max(contact.GroundSpeedKt, _samples[i - 1].GroundSpeedKt) : contact.GroundSpeedKt;
    }

    private double _minGsSinceLanding = double.MaxValue;

    /// <summary>Missweisung je Position (positiv = Ost) für Kursangaben im Flight Log; null = rechtweisend lassen.</summary>
    public Func<double, double, double?>? Variation { get; set; }

    /// <summary>Kurs für Anzeige und Flight Log: missweisend, wenn die Variation bekannt ist.</summary>
    public double DisplayHeading(FlightSample s) =>
        AeroflyAcars.Core.Airports.MagneticVariation.ToMagnetic(s.HeadingDeg, Variation?.Invoke(s.Latitude, s.Longitude));

    public bool IsPaused { get; private set; }
    public int PauseCount { get; private set; }
    public TimeSpan PausedTime { get; private set; }

    public bool IsFinished => Phase == FlightPhase.Arrived;

    /// <summary>
    /// Nach Block on die Position weiter aufzeichnen (Rollspur auf der Karte), bis der Flug von Hand beendet wird.
    /// Phasen und Auswertung ändern sich dann nicht mehr (Testbericht AeRodri: „die grüne Linie hört auf“).
    /// </summary>
    public bool KeepTrackingAfterArrival { get; set; }

    /// <summary>Wird bei jedem Eintrag ins Flight Log ausgelöst (im Thread des Aufrufers von <see cref="Add"/>).</summary>
    public event Action<FlightEvent>? EventRaised;

    /// <summary>
    /// Wird möglichst früh nach dem Aufsetzen ausgelöst (Sample, Landerate in fpm):
    /// mit bekannter Platz- bzw. Bahnhöhe ca. 2,5 s nach dem Aufsetzen, sonst bei der Bestätigung beim Abbremsen.
    /// Bei einem Touch-and-go kann es pro Flug mehrfach kommen.
    /// </summary>
    public event Action<FlightSample, double>? TouchdownDetected;

    public void Add(FlightSample s)
    {
        if (IsFinished)
        {
            if (KeepTrackingAfterArrival && (LastSample is not { } last || !SamePosition(last, s))) _samples.Add(s);
            return;
        }

        var prev = LastSample;

        // Gleiche Position trotz gemeldeter Geschwindigkeit: enthält keine neue Information und wird nicht
        // ausgewertet. Als Pause gilt es erst, wenn die Position mindestens 3 s steht, obwohl das Flugzeug
        // sich laut Groundspeed deutlich (> 50 m) hätte bewegen müssen – langsames Rollen löst das nicht aus.
        if (prev is not null && s.GroundSpeedKt > StoppedKt && SamePosition(prev, s))
        {
            if (_frozenCount++ == 0) _frozenSince = prev.Time;
            var frozenFor = s.Time - _frozenSince;
            double expectedMoveM = s.GroundSpeedKt * 0.514444 * frozenFor.TotalSeconds;
            if (!IsPaused && frozenFor >= PauseMinTime && expectedMoveM > PauseMinExpectedMoveM)
            {
                IsPaused = true;
                PauseCount++;
                Log(_frozenSince, Lang.T("Simulator pausiert", "Simulator paused"));
            }
            return;
        }
        if (IsPaused)
        {
            IsPaused = false;
            PausedTime += s.Time - _frozenSince;
            Log(s.Time, Lang.T("Simulator fortgesetzt", "Simulator resumed"));
        }
        _frozenCount = 0;

        _samples.Add(s);
        if (s.AltitudeFt > MaxAltitudeFt) MaxAltitudeFt = s.AltitudeFt;

        switch (Phase)
        {
            case FlightPhase.Preflight:
                if (s.GroundSpeedKt > AirborneStartKt && (_samples.Count == 1 || Jumped(prev, s)))
                {
                    StartInFlight();
                    StartedAirborne = true;
                    SetPhase(FlightPhase.Cruise, s.Time, Lang.T("Aufzeichnung im Flug begonnen – Start wird nicht erfasst", "Recording started in flight – takeoff not recorded"));
                    break;
                }
                if (s.GroundSpeedKt < TakeoffRollKt) DepartureElevationFt = s.AltitudeFt;
                if (s.GroundSpeedKt > TaxiStartKt)
                {
                    BlockOff = s.Time;
                    DepartureAirport = _airports?.Nearest(s.Latitude, s.Longitude, DepartureAirportRadiusNm);
                    SetPhase(FlightPhase.TaxiOut, s.Time, "Block off" + At(DepartureAirport) + Lang.T(" – Rollen zum Start", " – taxi to runway"));
                }
                break;

            case FlightPhase.TaxiOut:
                if (s.GroundSpeedKt > AirborneStartKt && Jumped(prev, s))
                {
                    // Vom Boden in die Luft versetzt (z. B. in den Anflug): kein Start, sondern Beginn im Flug.
                    StartInFlight();
                    SetPhase(FlightPhase.Cruise, s.Time, Lang.T("Flugzeug in die Luft versetzt – Start wird nicht erfasst", "Aircraft repositioned into the air – takeoff not recorded"));
                    break;
                }
                if (s.GroundSpeedKt < TakeoffRollKt)
                {
                    DepartureElevationFt = s.AltitudeFt;
                    _lastOnGround = s.Time;
                }
                else
                {
                    DepartureAirport ??= _airports?.Nearest(s.Latitude, s.Longitude, DepartureAirportRadiusNm);
                    CalibrateGround(s);
                    _roll.Clear(); _rollDistFt = 0;
                    SetPhase(FlightPhase.TakeoffRoll, s.Time, Lang.T($"Startlauf auf Kurs {DisplayHeading(s):000}°", $"Takeoff roll, heading {DisplayHeading(s):000}°"));
                }
                break;

            case FlightPhase.TakeoffRoll:
                DepartureElevationFt ??= s.AltitudeFt;
                if (LiftedOff(s, prev))
                {
                    var liftoff = _lastOnGround ?? s.Time;
                    Takeoff ??= liftoff;               // bei Stop-and-go zählt der erste Start
                    // Werte beim Abheben: erster Messpunkt nach dem letzten Bodenpunkt, Pitch als Höchstwert bis jetzt
                    // (Rotation) – nicht der Messpunkt, an dem das Steigen erkannt wurde.
                    var air = _samples.Where(x => x.Time > liftoff && x.Time <= s.Time).ToList();
                    double liftGs = air.Count > 0 ? air[0].GroundSpeedKt : s.GroundSpeedKt;
                    double liftPitch = air.Count > 0 ? air.Max(x => x.PitchDeg) : s.PitchDeg;
                    double liftBank = air.Count > 0 ? air[0].RollDeg : s.RollDeg;
                    LiftoffSpeedKt ??= liftGs;
                    SetPhase(FlightPhase.Climb, liftoff,
                        Lang.English
                            ? string.Create(Lang.Culture, $"Liftoff at {liftGs:F0} kt, pitch {liftPitch:F1}°, bank {Math.Abs(liftBank):F1}°")
                            : string.Create(Lang.Culture, $"Abheben mit {liftGs:F0} kt, Pitch {liftPitch:F1}°, Querlage {Math.Abs(liftBank):F1}°"));
                }
                else
                {
                    if (s.GroundSpeedKt < RejectTakeoffKt)
                        SetPhase(FlightPhase.TaxiOut, s.Time, Lang.T("Startabbruch – wieder Rollen", "Rejected takeoff – taxiing"));
                }
                break;

            case FlightPhase.Climb:
            case FlightPhase.Cruise:
            case FlightPhase.Descent:
            case FlightPhase.Approach:
                if (!DetectTouchdown(s, prev) && !DetectSlowLanding(s))
                    UpdateAirbornePhase(s);
                break;

            case FlightPhase.Landing:
                _minGsSinceLanding = Math.Min(_minGsSinceLanding, s.GroundSpeedKt);
                if (Accelerating(s)) { Restart(s); break; }
                if (s.GroundSpeedKt < TaxiInKt)
                    SetPhase(FlightPhase.TaxiIn, s.Time, Lang.T("Rollen zur Parkposition", "Taxi to gate"));
                break;

            case FlightPhase.TaxiIn:
                _minGsSinceLanding = Math.Min(_minGsSinceLanding, s.GroundSpeedKt);
                if (Accelerating(s)) { Restart(s); break; }
                // Stehen auf der Bahn (z. B. am Bahnende vor dem Abrollen) ist noch nicht die Parkposition.
                if (s.GroundSpeedKt < StoppedKt && !OnRunway(s))
                {
                    _stoppedSince ??= s.Time;
                    if (s.Time - _stoppedSince.Value >= ParkingTime)
                    {
                        BlockOn = _stoppedSince;
                        SetPhase(FlightPhase.Arrived, _stoppedSince.Value, "Block on" + At(ArrivalAirport) + Lang.T(" – angekommen", " – arrived"));
                    }
                }
                else
                {
                    _stoppedSince = null;
                }
                break;
        }
    }

    /// <summary>Positionssprung zwischen zwei Messpunkten, der durch Fliegen nicht erklärbar ist (Versetzen, Slew).</summary>
    private static bool Jumped(FlightSample? prev, FlightSample s)
    {
        if (prev is null) return false;
        double hours = Math.Max((s.Time - prev.Time).TotalHours, 1.0 / 3600);
        double distNm = Geo.DistanceNm(prev.Latitude, prev.Longitude, s.Latitude, s.Longitude);
        double plausibleNm = Math.Max(Math.Max(prev.GroundSpeedKt, s.GroundSpeedKt), 250) * hours * 1.5;
        return (distNm > 0.3 && distNm > plausibleNm) || Math.Abs(s.AltitudeFt - prev.AltitudeFt) > 500;
    }

    /// <summary>Verwirft Abflugdaten vom Boden, weil die Aufzeichnung faktisch erst in der Luft beginnt.</summary>
    private void StartInFlight()
    {
        StartedAirborne = true;
        BlockOff = null;
        DepartureAirport = null;
        DepartureElevationFt = null;
        _lastOnGround = null;
    }

    private void UpdateAirbornePhase(FlightSample s)
    {
        double groundRef = DestinationElevationFt ?? DepartureElevationFt ?? 0;
        double departureRef = DepartureElevationFt ?? groundRef;
        if (Phase == FlightPhase.Approach && s.AltitudeFt < _approachMinAltFt) { _approachMinAltFt = s.AltitudeFt; _approachMinTime = s.Time; }
        if (Phase == FlightPhase.Climb)
        {
            if (_climbExtremeFor != FlightPhase.Climb || s.AltitudeFt > _climbMaxAltFt) { _climbMaxAltFt = s.AltitudeFt; _climbMaxTime = s.Time; }
            _climbExtremeFor = FlightPhase.Climb;
        }
        else _climbExtremeFor = null;
        LogApproachMilestones(s, groundRef);

        FlightPhase target;
        if (s.VerticalSpeedFpm > ClimbVsFpm)
        {
            target = FlightPhase.Climb;
        }
        else if (s.VerticalSpeedFpm < DescentVsFpm)
        {
            target = s.AltitudeFt - groundRef < ApproachHeightFt ? FlightPhase.Approach : FlightPhase.Descent;
        }
        else
        {
            bool atCruiseLevel = Plan?.CruiseAltitudeFt is { } planned
                ? s.AltitudeFt >= planned - 1000
                : s.AltitudeFt >= MaxAltitudeFt - 500 && s.AltitudeFt - departureRef > 2000;
            target = atCruiseLevel && Phase != FlightPhase.Approach ? FlightPhase.Cruise : Phase;
        }

        // Im Anflug bleibt man im Anflug, außer es wird wieder gestiegen (Durchstarten).
        if (Phase == FlightPhase.Approach && target == FlightPhase.Descent)
            target = FlightPhase.Approach;

        // Reiseflug: Sinken nur dann als Sinkflug werten, wenn es wirklich runter geht – sonst Stufensinkflug.
        if (Phase == FlightPhase.Cruise)
        {
            // Reiseflughöhe: beim Erreichen gemerkt; begann die Aufzeichnung im Reiseflug, die höchste bisher.
            double cruiseAlt = _cruiseRefAltFt ??= MaxAltitudeFt;
            if (target == FlightPhase.Descent)
            {
                if (_stepDownSince is null) { _stepDownSince = s.Time; _stepDownFromFt = _samples.Count > 1 ? Math.Max(_samples[^2].AltitudeFt, s.AltitudeFt) : s.AltitudeFt; }
                double drop = cruiseAlt - s.AltitudeFt;
                double limit = Math.Clamp(0.2 * (cruiseAlt - groundRef), StepDescentMinFt, StepDescentMaxFt);
                if (drop < limit && !NearDestination(s, groundRef)) target = FlightPhase.Cruise;
            }
            else if (target == FlightPhase.Cruise && _stepDownSince is not null && Math.Abs(s.VerticalSpeedFpm) < ClimbVsFpm)
            {
                // Wieder in der Waagerechten: Stufensinkflug abgeschlossen.
                if (++_stepLevelCount >= PhaseConfirmSamples)
                {
                    if (_stepDownFromFt - s.AltitudeFt >= 500)
                    {
                        Milestone(_stepDownSince.Value, Lang.T($"Stufensinkflug von {FormatAltitude(_stepDownFromFt)} auf {FormatAltitude(s.AltitudeFt)}",
                            $"Step descent from {FormatAltitude(_stepDownFromFt)} to {FormatAltitude(s.AltitudeFt)}"));
                        _cruiseRefAltFt = s.AltitudeFt;
                    }
                    _stepDownSince = null;
                    _stepLevelCount = 0;
                }
            }
        }

        // Steigflug ↔ Endanflug erst nach deutlicher Höhenänderung (siehe ClimbApproachSwitchFt). Der Wechsel beginnt
        // dann am Höchst- bzw. Tiefpunkt – so stimmen Uhrzeit und Ausgangshöhe im Flight Log.
        (DateTimeOffset Time, double Alt)? switchFrom = null;
        if (Phase == FlightPhase.Climb && target == FlightPhase.Approach && _climbExtremeFor == FlightPhase.Climb)
        {
            if (_climbMaxAltFt - s.AltitudeFt < ClimbApproachSwitchFt) target = Phase;
            else switchFrom = (_climbMaxTime, _climbMaxAltFt);
        }
        else if (Phase == FlightPhase.Approach && target == FlightPhase.Climb && _approachMinAltFt < double.MaxValue)
        {
            if (s.AltitudeFt - _approachMinAltFt < ClimbApproachSwitchFt) target = Phase;
            else if (_approachMinTime != default) switchFrom = (_approachMinTime, _approachMinAltFt);
        }

        if (target == Phase)
        {
            _pendingPhase = null;
            return;
        }

        if (_pendingPhase != target)
        {
            _pendingPhase = target;
            _pendingCount = 0;
            _pendingSince = switchFrom?.Time ?? s.Time;
            _pendingFromAltFt = switchFrom?.Alt ?? s.AltitudeFt;   // Höhe, an der der Phasenwechsel begann
        }

        if (++_pendingCount < PhaseConfirmSamples) return;

        string text;
        bool goAround = false;
        if (Phase == FlightPhase.Approach && target == FlightPhase.Climb && _approachMinAltFt - groundRef < GoAroundMaxHeightFt)
        {
            GoArounds++;
            text = Lang.T("Durchstarten", "Go-around");
            goAround = true;
        }
        else if (target == FlightPhase.Cruise)
        {
            text = Lang.T($"Reiseflughöhe {FormatAltitude(s.AltitudeFt)} erreicht", $"Cruise reached at {FormatAltitude(s.AltitudeFt)}");
        }
        else if (target == FlightPhase.Climb)
        {
            // Nach dem Reiseflug ist erneutes Steigen ein Stufensteigflug (Step climb), kein neuer Start.
            string from = FormatAltitude(_pendingFromAltFt);
            text = Phase == FlightPhase.Cruise
                ? Lang.T($"Stufensteigflug ab {from}", $"Step climb from {from}")
                : Lang.T($"Steigflug ab {from}", $"Climb from {from}");
        }
        else if (target == FlightPhase.Descent)
        {
            // Begann das Sinken schon als vermeintlicher Stufensinkflug, zählt dessen Anfang.
            if (_stepDownSince is { } since && since < _pendingSince) { _pendingSince = since; _pendingFromAltFt = _stepDownFromFt; }
            string from = FormatAltitude(_pendingFromAltFt);
            text = Lang.T($"Sinkflug ab {from} begonnen", $"Descent started from {from}");
        }
        else if (target == FlightPhase.Approach)
        {
            // Höhe über dem Platz statt über dem Meer – so passt die Angabe zur Grenze von 3.000 ft über Grund.
            string agl = (Math.Round(Math.Max(0, s.AltitudeFt - groundRef) / 100) * 100).ToString("N0", Lang.Culture);
            text = Lang.T($"Endanflug begonnen ({agl} ft über Platz)", $"Final approach started ({agl} ft above airport)");
        }
        else
        {
            text = target.ToDisplay();
        }

        _pendingPhase = null;
        _stepDownSince = null;
        _stepLevelCount = 0;
        if (target == FlightPhase.Approach) { _approachMinAltFt = s.AltitudeFt; _approachMinTime = s.Time; }
        if (target == FlightPhase.Cruise) _cruiseRefAltFt = s.AltitudeFt;
        SetPhase(target, _pendingSince, text);
        if (goAround) _goAroundEvents.Add(_events[^1]);
    }

    private int _stepLevelCount;

    /// <summary>
    /// Ziel nahe genug für den eigentlichen Sinkflug (rund 3,5 NM je 1.000 ft über dem Platz plus Reserve) – nur mit
    /// Flugplan bekannt.
    /// </summary>
    private bool NearDestination(FlightSample s, double groundRef) =>
        Plan is { DestinationLatitude: { } lat, DestinationLongitude: { } lon }
        && Geo.DistanceNm(s.Latitude, s.Longitude, lat, lon) < (s.AltitudeFt - groundRef) / 1000 * 3.5 + 30;

    /// <summary>Im Sinkflug: „Initial approach“ beim Durchsinken von FL100, „Approach“ bei 5.000 ft über Platz.</summary>
    private void LogApproachMilestones(FlightSample s, double groundRef)
    {
        if (_samples.Count < 2 || s.VerticalSpeedFpm >= DescentVsFpm) return;
        if (Phase is not (FlightPhase.Cruise or FlightPhase.Descent or FlightPhase.Approach)) return;
        var p = _samples[^2];
        if (!_initialApproachLogged && p.AltitudeFt >= InitialApproachAltFt && s.AltitudeFt < InitialApproachAltFt
            && MaxAltitudeFt > InitialApproachAltFt + 500)
        {
            _initialApproachLogged = true;
            Milestone(s.Time, Lang.T("Einleitender Anflug (Initial approach) – FL100 durchsunken", "Initial approach – passing FL100"));
        }
        double h = IntermediateApproachHeightFt;
        if (!_approach5000Logged && p.AltitudeFt - groundRef >= h && s.AltitudeFt - groundRef < h
            && MaxAltitudeFt - groundRef > h + 500)
        {
            _approach5000Logged = true;
            Milestone(s.Time, Lang.T(string.Create(Lang.Culture, $"Anflug – {h:N0} ft über Platz"),
                                     string.Create(Lang.Culture, $"Approach – {h:N0} ft above airport")));
        }
    }

    /// <summary>Abgleich der Aerofly-Höhe mit der Bahnhöhe aus der Datenbank, solange das Flugzeug am Boden steht.</summary>
    private void CalibrateGround(FlightSample s)
    {
        if (DepartureAirport is null || DepartureElevationFt is null) return;
        var rwy = _runways?.GroundElevationAt(DepartureAirport, s.Latitude, s.Longitude);
        if (rwy is null) return;
        double offset = DepartureElevationFt.Value - rwy.Value;
        _groundOffsetFt = Math.Abs(offset) <= 100 ? offset : null;   // sonst passt die Datenbank nicht
    }

    /// <summary>
    /// Wie weit das Flugzeug über dem Boden ist, soweit bekannt: über einer Bahn genau (Bahnhöhe + Abgleich),
    /// sonst grob über der Platzhöhe. Dazu die Grenze, bis zu der eine sofortige Landeansage erlaubt ist.
    /// </summary>
    private (double? Height, double AnnounceLimit, bool OverRunway) HeightAboveGround(FlightSample s, Airport? airport)
    {
        if (airport is not null && _runways?.GroundElevationAt(airport, s.Latitude, s.Longitude) is { } rwy)
        {
            return _groundOffsetFt is { } off
                ? (s.AltitudeFt - (rwy + off), AnnounceNearRunwayFt, true)
                : (s.AltitudeFt - rwy, AnnounceNearRunwayUncalibratedFt, true);
        }
        double? field = DestinationElevationFt ?? airport?.ElevationFt;
        // Sind die Bahnen des Platzes bekannt, gibt es neben der Bahn keine schnelle Ansage: Die Platzhöhe liegt
        // oft weit über der Schwelle (KAFW: 722 ft gegenüber 664 ft an der 34R), ein Abfangen im Endanflug sähe
        // sonst wie ein Aufsetzen aus. Gemeldet wird dann erst beim Abbremsen.
        double limit = airport is not null && _runways?.HasRunwayElevations(airport) == true ? -1 : AnnounceNearFieldFt;
        return (s.AltitudeFt - field, limit, false);
    }

    /// <summary>
    /// Höhenunterschied a − b. Liegen beide Punkte auf einer bekannten Bahn, wird deren Neigung herausgerechnet.
    /// </summary>
    private double LevelDiff(FlightSample a, FlightSample b, Airport? airport) => LevelDiff(a, b, airport, out _);

    private double LevelDiff(FlightSample a, FlightSample b, Airport? airport, out bool runwayRelative)
    {
        runwayRelative = false;
        if (airport is not null && _runways is not null &&
            _runways.GroundElevationAt(airport, a.Latitude, a.Longitude) is { } ga &&
            _runways.GroundElevationAt(airport, b.Latitude, b.Longitude) is { } gb)
        {
            runwayRelative = true;
            return (a.AltitudeFt - ga) - (b.AltitudeFt - gb);
        }
        return a.AltitudeFt - b.AltitudeFt;
    }

    /// <summary>Gibt true zurück, wenn in diesem Schritt eine Landung bestätigt wurde.</summary>
    private bool DetectTouchdown(FlightSample s, FlightSample? prev)
    {
        if (prev is null) return false;
        double dt = (s.Time - prev.Time).TotalSeconds;
        if (dt <= 0) return false;

        var cand = _candidate;
        if (cand is not null)
        {
            double diff = LevelDiff(s, cand.Sample, cand.Airport, out bool onRunway);
            if (Math.Abs(diff) > TouchdownToleranceFt)
            {
                // Nur ein Abfangen in der Luft (Level-off, Durchstarten, Touch-and-go).
                _candidate = null;
                _settling = false;
                _announcedWhileSettling = false;
                return false;
            }
            // Über einer bekannten Bahn ist die Neigung herausgerechnet: Schon 1 ft weiteres Sinken heißt Ausschweben.
            // Ohne Bahndaten ist gleichmäßiges leichtes Sinken (< 1 ft/s) eher eine abschüssige Bahn.
            double sinceCand = (s.Time - cand.Sample.Time).TotalSeconds;
            if (!cand.Rolling && s.Time - cand.Sample.Time <= GroundRollWindow &&
                cand.Sample.GroundSpeedKt - s.GroundSpeedKt >= GroundRollDecelKt)
                cand.Rolling = true;
            // Wer so bremst, rollt – weiteres Sinken ist dann die Bahn selbst, kein Ausschweben.
            bool settled = !cand.Rolling && (onRunway
                ? diff < -TouchdownSettleOnRunwayFt
                : diff < -TouchdownSettleFt && sinceCand > 0 && diff / sinceCand < -TouchdownMaxAltChangeFtPerSec);
            if (settled)
            {
                // Weiter gesunken: Das war das Abfangen bzw. Ausschweben, aufgesetzt wird erst noch.
                // (Ein Abfangen hoch im Endanflug ist dagegen einfach erledigt.)
                _candidate = null;
                _settling = HeightAboveGround(cand.Sample, cand.Airport).Height is not { } ch || ch <= TouchdownToleranceFt;
                _announcedWhileSettling |= cand.Announced;
            }
        }

        if (_candidate is null)
        {
            if (Phase is not (FlightPhase.Approach or FlightPhase.Descent)) { _settling = false; return false; }
            // Nach einer Pause oder Datenlücke ist die Höhenänderung pro Sekunde nicht aussagekräftig.
            if (dt > TouchdownMaxSampleGapSec) return false;

            // Platzhöhe: SimBrief/--dest-elev, sonst der nächste Flugplatz aus der Datenbank.
            var airport = _airports?.Nearest(s.Latitude, s.Longitude, ArrivalAirportRadiusNm);

            double altRate = LevelDiff(s, prev, airport) / dt;
            // Flach oder leicht steigend (Bahnneigung ohne Bahndaten). Nach dem Ausschweben zählt jedes Sinken.
            bool flat = altRate >= -TouchdownMaxAltChangeFtPerSec && altRate <= 2 * TouchdownMaxAltChangeFtPerSec;
            bool sinkingEnded = flat && (_settling || prev.VerticalSpeedFpm < -60);
            if (!sinkingEnded) return false;
            var (height, _, overRunway) = HeightAboveGround(s, airport);
            if (height is { } h && h > (overRunway ? CandidateMaxAboveRunwayFt : TouchdownMaxAboveFieldFt)) return false;

            // Landerate gegenüber der Bahn: Auf einer ansteigenden Bahn kommt der Boden dem Flugzeug entgegen.
            double rate = prev.VerticalSpeedFpm;
            if (airport is not null && _runways?.GroundElevationAt(airport, s.Latitude, s.Longitude) is { } gNow &&
                _runways!.GroundElevationAt(airport, prev.Latitude, prev.Longitude) is { } gPrev)
                rate -= (gNow - gPrev) / dt * 60;

            _candidate = new TouchdownCandidate(s, rate, height is not null, airport)
            {
                Announced = _announcedWhileSettling,
            };
            _settling = false;
            _announcedWhileSettling = false;
            return false;
        }

        cand = _candidate;

        // Bestätigung: deutlich langsamer geworden (auch für langsame Flugzeuge wie eine Cub).
        bool confirmed = s.GroundSpeedKt < TouchdownConfirmKt
                         && s.GroundSpeedKt <= cand.Sample.GroundSpeedKt - TouchdownConfirmDecelKt;
        if (!confirmed)
        {
            if (!cand.Announced && (QuickAnnounce(cand, s) || RollingAnnounce(cand, s)))
            {
                cand.Announced = true;
                var first = FirstContact(cand);
                TouchdownDetected?.Invoke(first.Sample, first.LandingRateFpm);
            }
            return false;
        }

        _candidate = null;
        // Nach Bounces liegt der Kandidat erst beim endgültigen Ausrollen – gezählt wird der erste Bodenkontakt.
        cand = FirstContact(cand);
        if (!cand.Announced) TouchdownDetected?.Invoke(cand.Sample, cand.LandingRateFpm);
        Touchdown = cand.Sample.Time;
        TouchdownSample = cand.Sample;
        LandingRateFpm = cand.LandingRateFpm;
        ArrivalAirport = cand.Airport ?? _airports?.Nearest(s.Latitude, s.Longitude, ArrivalAirportRadiusNm);
        SetPhase(FlightPhase.Landing, cand.Sample.Time,
            TouchdownText(cand.LandingRateFpm, ContactGroundSpeedKt(cand.Sample)) + At(ArrivalAirport));
        return true;
    }

    /// <summary>Steht das Flugzeug auf einer Bahn des Zielplatzes? Ohne Bahndaten: nein.</summary>
    private bool OnRunway(FlightSample s)
    {
        var airport = ArrivalAirport ?? _airports?.Nearest(s.Latitude, s.Longitude, ArrivalAirportRadiusNm);
        return airport is not null && _runways?.GroundElevationAt(airport, s.Latitude, s.Longitude) is not null;
    }

    /// <summary>Schnelle Meldung: seit 2,5 s flach und nah genug an der Bahn bzw. Platzhöhe.</summary>
    private bool QuickAnnounce(TouchdownCandidate cand, FlightSample s)
    {
        if (!cand.FieldElevationKnown || s.Time - cand.Sample.Time < TouchdownAnnounceDelay) return false;
        if (Math.Abs(LevelDiff(s, cand.Sample, cand.Airport)) > TouchdownAnnounceFlatFt) return false;
        var g = HeightAboveGround(cand.Sample, cand.Airport);
        if (g.Height is not { } h || Math.Abs(h) > g.AnnounceLimit) return false;
        // Nur über die Platzhöhe (keine Bahndaten) ist das ungenau – Courchevel: Platz 6.583 ft, Schwelle rund
        // 300 ft tiefer, ein Abfangen im Anflug sähe wie ein Aufsetzen aus. Dann muss auch gebremst werden.
        return g.OverRunway || cand.Sample.GroundSpeedKt - s.GroundSpeedKt >= AnnounceMinDecelKt;
    }

    /// <summary>
    /// Meldung beim Ausrollen: so stark gebremst, wie es nur am Boden geht, und die Höhe hat sich seit dem Kandidaten
    /// kaum geändert. Greift auch, wenn die Bahn hinter dem Aufsetzpunkt nicht eben ist oder die Höhe aus der
    /// Datenbank um mehr als die enge Grenze der schnellen Meldung von der Szenerie abweicht (bis 300 ft).
    /// </summary>
    private bool RollingAnnounce(TouchdownCandidate cand, FlightSample s)
    {
        // Ohne bekannte Platz- oder Bahnhöhe bleibt es bei der Meldung nach dem Ausrollen (Bestätigung).
        if (!cand.Rolling || !cand.FieldElevationKnown) return false;
        if (Math.Abs(LevelDiff(s, cand.Sample, cand.Airport)) > TouchdownToleranceFt) return false;
        return HeightAboveGround(cand.Sample, cand.Airport).Height is { } h && Math.Abs(h) <= TouchdownMaxAboveFieldFt;
    }

    /// <summary>
    /// Sucht vor dem Kandidaten (Flugzeug rollt auf der Bahn) den ersten Bodenkontakt. Bei einer harten Landung
    /// springt das Flugzeug wieder hoch; jedes erneute Sinken gilt dann als Ausschweben, und der Kandidat landet
    /// erst beim letzten, sanften Kontakt. Die Höhe beim Ausrollen ist die echte Bodenhöhe im Simulator – der
    /// erste Messpunkt, der ihr auf 1,5 ft nahekommt, ist das eigentliche Aufsetzen.
    /// </summary>
    private TouchdownCandidate FirstContact(TouchdownCandidate cand)
    {
        int ci = _samples.LastIndexOf(cand.Sample);
        if (ci <= 0) return cand;

        double? gCand = cand.Airport is null ? null : _runways?.GroundElevationAt(cand.Airport, cand.Sample.Latitude, cand.Sample.Longitude);
        double Ground(FlightSample x) =>
            (cand.Airport is null ? null : _runways?.GroundElevationAt(cand.Airport, x.Latitude, x.Longitude)) ?? gCand ?? 0;
        double H(int i) => _samples[i].AltitudeFt - Ground(_samples[i]) - (cand.Sample.AltitudeFt - Ground(cand.Sample));

        // Rückwärts nur der zusammenhängende tiefe Teil direkt vor dem Kandidaten.
        int start = ci;
        for (int i = ci - 1; i >= 0; i--)
        {
            if (cand.Sample.Time - _samples[i].Time > FirstContactLookBack || H(i) > TouchdownToleranceFt) break;
            start = i;
        }

        for (int i = start; i < ci; i++)
        {
            double h = H(i);
            // Nur echte Bodennähe zählt. Ein Wiederansteigen im Flare (Ballooning) ein paar Fuß über der Bahn ist
            // kein Kontakt und darf nicht als Bounce gewertet werden.
            if (h > FirstContactFt) continue;
            if (i == 0) return cand;

            var x = _samples[i];
            var p = _samples[i - 1];
            double dt = (x.Time - p.Time).TotalSeconds;
            // Sinkrate gegenüber der Bahn in der letzten Sekunde vor dem Kontakt – direkt aus der Höhe über der Bahn
            // (Bahnneigung herausgerechnet). Früher zählte der ungünstigste von mehreren Werten, darunter die über 2 s
            // gemittelte Vertikalgeschwindigkeit; die enthält noch das Sinken vor dem Abfangen, Landungen wirkten
            // dadurch härter, als sie waren (Testbericht AeRodri, LEAS: -356 fpm).
            double contact = dt > 0 ? (H(i) - H(i - 1)) / dt * 60 : double.NaN;
            double airborne = double.NaN;
            if (i >= 2)
            {
                var pp = _samples[i - 2];
                double dta = (p.Time - pp.Time).TotalSeconds;
                if (dta > 0 && dta <= TouchdownMaxSampleGapSec) airborne = (H(i - 1) - H(i - 2)) / dta * 60;
            }
            // Fällt der Kontakt mitten in die letzte Sekunde, unterschätzt sie das Sinken – dann zählt die Sekunde davor.
            double rate = double.IsNaN(airborne) ? contact : double.IsNaN(contact) ? airborne : Math.Min(airborne, contact);
            if (double.IsNaN(rate) || rate > -10)
            {
                // Keine verwertbare Höhenänderung (z. B. sehr weiches Aufsetzen nach Ballooning): berechnete VS.
                double slope = dt > 0 ? (Ground(x) - Ground(p)) / dt * 60 : 0;
                rate = Math.Min(rate is double r && !double.IsNaN(r) ? r : 0, x.VerticalSpeedFpm - slope);
            }
            return new TouchdownCandidate(x, rate, cand.FieldElevationKnown, cand.Airport)
            {
                Announced = cand.Announced,
            };
        }
        return cand;
    }

    /// <summary>
    /// Abgehoben, sobald die Höhe 15 ft über dem Boden liegt. Der Boden ist die Startbahn, wie sie sich im Startlauf
    /// zeigt: Höhe über Strecke als Gerade aus den letzten Messpunkten. Auf einer abschüssigen Bahn (Courchevel:
    /// 19 % bergab) sinkt die Höhe beim Startlauf – gegenüber der Höhe am Startpunkt hebt man dort nie „ab“.
    /// </summary>
    private bool LiftedOff(FlightSample s, FlightSample? prev)
    {
        if (prev is not null) _rollDistFt += Geo.DistanceNm(prev.Latitude, prev.Longitude, s.Latitude, s.Longitude) * 6076.12;
        double d = _rollDistFt;
        double ground = DepartureElevationFt ?? s.AltitudeFt;
        var pts = _roll.Count > 8 ? _roll.GetRange(_roll.Count - 8, 8) : _roll;
        if (pts.Count >= 3 && pts[^1].D - pts[0].D >= 100)
        {
            double mx = pts.Average(p => p.D), my = pts.Average(p => p.Alt);
            double sxx = pts.Sum(p => (p.D - mx) * (p.D - mx)), sxy = pts.Sum(p => (p.D - mx) * (p.Alt - my));
            double slope = Math.Clamp(sxy / sxx, -MaxRunwaySlope, MaxRunwaySlope);
            ground = my + slope * (d - mx);
        }
        double above = s.AltitudeFt - ground;
        if (above > LiftoffAboveGroundFt && s.VerticalSpeedFpm >= LiftoffMinVsFpm) return true;
        // Nur eindeutig am Boden liegende Punkte bilden die Bahn – sonst wanderte die Gerade beim flachen Steigen mit.
        // Ohne deutliches Steigen ist es noch die Bahn (ansteigende Bahn, Kuppe): dann folgt die Gerade ihr.
        if (above <= RollOnGroundFt || s.VerticalSpeedFpm < LiftoffMinVsFpm)
        {
            _roll.Add((d, s.AltitudeFt));
            _lastOnGround = s.Time;
        }
        return false;
    }

    /// <summary>Nach der Landung deutlich wieder beschleunigt – und nicht nur mit schwankender Geschwindigkeit gerollt.</summary>
    private bool Accelerating(FlightSample s) =>
        s.GroundSpeedKt >= RestartTakeoffKt && s.GroundSpeedKt >= _minGsSinceLanding + RestartAccelKt;

    /// <summary>Nach einer Landung wieder beschleunigt: neuer Startlauf (Stop-and-go, Platzrunde).</summary>
    private void Restart(FlightSample s)
    {
        _stoppedSince = null;
        _candidate = null;
        _settling = false;
        DepartureElevationFt = s.AltitudeFt;
        _lastOnGround = s.Time;
        _minGsSinceLanding = double.MaxValue;
        _roll.Clear(); _rollDistFt = 0;
        SetPhase(FlightPhase.TakeoffRoll, s.Time, Lang.T($"Erneuter Startlauf auf Kurs {DisplayHeading(s):000}°", $"New takeoff roll, heading {DisplayHeading(s):000}°"));
    }

    /// <summary>
    /// Rückfall, wenn das Aufsetzen nicht erkannt wurde: Das Flugzeug ist „in der Luft“, aber am Platz langsamer als
    /// <see cref="SlowLandingKt"/>. Die Rollstrecke wird als Gerade (Höhe über Strecke) rückwärts verlängert – das
    /// gibt die Bahnneigung auch ohne Bahndaten. Aufgesetzt wurde am ersten Punkt, der auf dieser Geraden liegt.
    /// </summary>
    private bool DetectSlowLanding(FlightSample s)
    {
        if (s.GroundSpeedKt >= SlowLandingKt || _samples.Count < 3) return false;
        var airport = _airports?.Nearest(s.Latitude, s.Longitude, ArrivalAirportRadiusNm);
        if (_airports is not null && airport is null) return false;   // fernab jedes Platzes: eher starker Gegenwind

        // Strecke rückwärts vom aktuellen Punkt (ft).
        int end = _samples.Count - 1;
        var dist = new double[_samples.Count];
        int first = end;
        for (int i = end - 1; i >= 0; i--)
        {
            if (s.Time - _samples[i].Time > TimeSpan.FromSeconds(120)) break;
            dist[i] = dist[i + 1] + Geo.DistanceNm(_samples[i].Latitude, _samples[i].Longitude,
                _samples[i + 1].Latitude, _samples[i + 1].Longitude) * 6076.12;
            first = i;
        }

        // Bahnneigung aus den ersten Sekunden am Boden: Beim Ausrollen wird deutlich gebremst (bergauf auch durch die
        // Schwerkraft), in der Luft kaum. Der Beginn dieses Abbremsens liegt nah am Aufsetzen, die Punkte direkt danach
        // liegen noch auf der Bahn – weiter hinten kann ein flaches Vorfeld kommen (Courchevel oben).
        int last = end;
        while (last > first && _samples[last].GroundSpeedKt < 8) last--;
        // Das Ausrollen beginnt mit deutlichem Abbremsen (Bremsen, bergauf auch die Schwerkraft): Gesucht wird – vom
        // Ende her – der zusammenhängende Abschnitt, in dem die Geschwindigkeit innerhalb von 6 s um mindestens 12 kt
        // fällt, und darin die stärkste Verzögerung. Danach ist das Flugzeug sicher am Boden und noch auf der Bahn;
        // später kann es mit Leistung bergauf rollen oder auf ein flaches Vorfeld kommen.
        double Decel(int i)
        {
            double min = _samples[i].GroundSpeedKt;
            for (int j = i + 1; j <= last && _samples[j].Time - _samples[i].Time <= TimeSpan.FromSeconds(6); j++)
                min = Math.Min(min, _samples[j].GroundSpeedKt);
            return _samples[i].GroundSpeedKt - min;
        }
        int peak = -1;
        double peakDecel = 0;
        bool inRegion = false;
        for (int i = last - 1; i >= first && s.Time - _samples[i].Time <= TimeSpan.FromSeconds(90); i--)
        {
            double d = Decel(i);
            if (d >= 12)
            {
                inRegion = true;
                double dt1 = (_samples[i + 1].Time - _samples[i].Time).TotalSeconds;
                double step = dt1 > 0 ? (_samples[i].GroundSpeedKt - _samples[i + 1].GroundSpeedKt) / dt1 : 0;
                if (step >= peakDecel) { peakDecel = step; peak = i + 1; }
            }
            else if (inRegion) break;
        }

        var fit = new List<(double D, double Alt)>();
        int anchor = last;
        if (peak >= 0)
        {
            for (int i = peak; i <= last && _samples[i].Time - _samples[peak].Time <= TimeSpan.FromSeconds(5); i++)
                fit.Add((dist[i], _samples[i].AltitudeFt));
            anchor = peak;
        }
        else
        {
            for (int i = last; i >= first && _samples[i].GroundSpeedKt is >= 8 and < 40; i--) fit.Add((dist[i], _samples[i].AltitudeFt));
        }
        double slope = 0, at0;
        if (fit.Count >= 2 && Math.Abs(fit[^1].D - fit[0].D) >= 100)
        {
            double mx = fit.Average(f => f.D), my = fit.Average(f => f.Alt);
            double sxx = fit.Sum(f => (f.D - mx) * (f.D - mx)), sxy = fit.Sum(f => (f.D - mx) * (f.Alt - my));
            slope = Math.Clamp(sxy / sxx, -MaxRunwaySlope, MaxRunwaySlope);
            at0 = my - slope * mx;
        }
        else
        {
            at0 = _samples[anchor].AltitudeFt - slope * dist[anchor];
        }
        double Off(int i) => _samples[i].AltitudeFt - (at0 + slope * dist[i]);

        // Vom Ausrollen rückwärts, solange die Punkte auf der Geraden liegen.
        int td = anchor;
        for (int i = anchor - 1; i >= first; i--)
        {
            if (Math.Abs(Off(i)) > RollLineToleranceFt + Math.Abs(slope) * 30) break;   // etwas Spiel für die Messung
            td = i;
        }
        // Bodenkontakt: erster Punkt ab td, der dicht an der Geraden liegt (Toleranz je nach Messgenauigkeit der Geraden).
        double rms = fit.Count >= 3
            ? Math.Sqrt(fit.Average(f => Math.Pow(f.Alt - (at0 + slope * f.D), 2)))
            : 0;
        double contactFt = Math.Max(FirstContactFt, 2 * rms);
        int c = td;
        while (c < anchor && Off(c) > contactFt) c++;

        // Sinkrate gegenüber der Bahn = Änderung der Höhe über der Geraden. So fällt die Bahnneigung heraus:
        // Bergauf steigt das Flugzeug beim Aufsetzen, obwohl es auf die Bahn zu sinkt.
        // Gewertet werden die letzten Fuß vor dem Kontakt (wie bei der Landerate auf flacher Bahn), nicht der Anflug.
        double StepRate(int k)
        {
            double dt = (_samples[k].Time - _samples[k - 1].Time).TotalSeconds;
            return dt <= 0 || dt > TouchdownMaxSampleGapSec ? 0 : (Off(k) - Off(k - 1)) / dt * 60;
        }
        double rate = 0;
        bool any = false;
        for (int k = Math.Max(td, 1); k <= c; k++)
        {
            if (Off(k - 1) > 6) continue;
            rate = Math.Min(rate, StepRate(k));
            any = true;
        }
        if (!any && c >= 1) rate = Math.Min(0, StepRate(c));
        var x = _samples[c];

        // Was nach dem Aufsetzen als Steigen/Durchstarten erschien, war das Ausrollen bergauf – und kurz davor das
        // Abfangen gegen den Hang (bergauf steigt man beim Flare).
        foreach (var e in _events.Where(e => e.PhaseChange && e.Phase.IsAirborne() &&
                     (e.Time > x.Time || (e.Phase == FlightPhase.Climb && e.Time > x.Time - TimeSpan.FromSeconds(10)))).ToList())
        {
            if (_goAroundEvents.Remove(e)) GoArounds--;
            _events.Remove(e);
        }

        _candidate = null;
        _settling = false;
        TouchdownDetected?.Invoke(x, rate);
        Touchdown = x.Time;
        TouchdownSample = x;
        LandingRateFpm = rate;
        TouchdownSlope = -slope;
        ArrivalAirport = airport;
        SetPhase(FlightPhase.Landing, x.Time, TouchdownText(rate, ContactGroundSpeedKt(x)) + At(ArrivalAirport));
        return true;
    }

    private static bool SamePosition(FlightSample a, FlightSample b) =>
        Math.Abs(a.Latitude - b.Latitude) < 1e-7 &&
        Math.Abs(a.Longitude - b.Longitude) < 1e-7 &&
        Math.Abs(a.AltitudeFt - b.AltitudeFt) < 0.01;

    private static string At(Airport? airport) => airport is null ? "" : $" in {airport.Ident}";

    private static string TouchdownText(double rateFpm, double gsKt) =>
        Lang.T($"Aufsetzen mit {rateFpm:F0} fpm bei {gsKt:F0} kt", $"Touchdown at {rateFpm:F0} fpm, {gsKt:F0} kt");

    public static string FormatAltitude(double altFt) =>
        altFt >= 10000
            ? $"FL{Math.Round(altFt / 100):000}"
            : (Math.Round(altFt / 100) * 100).ToString("N0", Lang.Culture) + " ft";

    private void SetPhase(FlightPhase phase, DateTimeOffset time, string text)
    {
        // Wieder gestiegen (Durchstarten, Platzrunde): beim nächsten Anflug erneut unterteilen.
        if (phase == FlightPhase.Climb) _initialApproachLogged = _approach5000Logged = false;
        Phase = phase;
        Raise(new FlightEvent(time, phase, text));
    }

    private void Log(DateTimeOffset time, string text) =>
        Raise(new FlightEvent(time, Phase, text, PhaseChange: false));

    private void Milestone(DateTimeOffset time, string text) =>
        Raise(new FlightEvent(time, Phase, text, PhaseChange: false, Milestone: true));

    private void Raise(FlightEvent e)
    {
        _events.Add(e);
        EventRaised?.Invoke(e);
    }
}
