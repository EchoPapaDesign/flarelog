using System.Globalization;
using System.Text;
using AeroflyAcars.Core;
using AeroflyAcars.Core.Airline;
using AeroflyAcars.Core.Airports;
using AeroflyAcars.Core.Reporting;
using AeroflyAcars.Core.Sim;
using AeroflyAcars.Core.SimBrief;
using AeroflyAcars.Core.Testing;
using AeroflyAcars.Core.Tracking;

Console.OutputEncoding = Encoding.UTF8;
// Absichtlich deutsche Kultur: Zahlen müssen trotzdem mit Punkt gelesen werden.
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

var t = new TestRunner();

t.Test("XGPS wird gelesen (auch unter de-DE)", () =>
{
    t.True(ForeFlightProtocol.TryParseLine("XGPSAerofly FS 4,10.00512,53.63021,16.2,233.50,51.4\0", out var m), "parse");
    var gps = t.Is<GpsMessage>(m);
    t.Equal("Aerofly FS 4", gps.Source);
    t.Near(10.00512, gps.Longitude, 1e-9);
    t.Near(53.63021, gps.Latitude, 1e-9);
    t.Near(16.2, gps.AltitudeMslMeters, 1e-9);
    t.Near(233.5, gps.TrackDeg, 1e-9);
    t.Near(51.4, gps.GroundSpeedMps, 1e-9);
});

t.Test("XATT wird gelesen, Zusatzfelder werden ignoriert", () =>
{
    t.True(ForeFlightProtocol.TryParseLine("XATTAerofly FS 4,233.1,-2.5,10.25,0,0,0", out var m), "parse");
    var att = t.Is<AttitudeMessage>(m);
    t.Near(233.1, att.HeadingDeg, 1e-9);
    t.Near(-2.5, att.PitchDeg, 1e-9);
    t.Near(10.25, att.RollDeg, 1e-9);
});

t.Test("Ungültige Zeilen werden verworfen", () =>
{
    t.False(ForeFlightProtocol.TryParseLine("", out _), "leer");
    t.False(ForeFlightProtocol.TryParseLine("XGPSAerofly,1,2", out _), "zu kurz");
    t.False(ForeFlightProtocol.TryParseLine("XGPSAerofly,abc,53,1,1,1", out _), "keine Zahl");
    t.False(ForeFlightProtocol.TryParseLine("XGPSAerofly,10,95,1,1,1", out _), "Breite > 90");
    t.False(ForeFlightProtocol.TryParseLine("XGPSAerofly FS 4,0.000000,0.000000,0.0,0.00,0.0", out _), "0/0 beim Laden");
    t.False(ForeFlightProtocol.TryParseLine("XTRAFFICAerofly,1,2,3,4,5,6,7,8,X", out _), "Traffic");
});

t.Test("Format und Parse sind umkehrbar", () =>
{
    var original = new GpsMessage("Test", 10.123456, 53.654321, 1234.5, 90.25, 77.7);
    t.True(ForeFlightProtocol.TryParseLine(ForeFlightProtocol.Format(original), out var m), "parse");
    var gps = t.Is<GpsMessage>(m);
    t.Near(original.Latitude, gps.Latitude, 1e-6);
    t.Near(original.AltitudeMslMeters, gps.AltitudeMslMeters, 1e-9);
});

t.Test("Vertikalgeschwindigkeit aus der Höhe", () =>
{
    var b = new SampleBuilder();
    var start = DateTimeOffset.UnixEpoch;
    FlightSample? last = null;
    for (int i = 0; i <= 10; i++)
    {
        // 1000 fpm = 16,67 ft/s = 5,08 m/s
        double altM = 100 + i * 1000.0 / 60.0 / 3.280839895;
        last = b.Add(new GpsMessage("T", 10, 53, altM, 0, 50), start.AddSeconds(i));
    }
    t.Near(1000, last!.VerticalSpeedFpm, 5);
});

t.Test("Kompletter künstlicher Flug: Phasen, Zeiten, Landerate", () =>
{
    var tracker = Fly(null);
    var phases = tracker.Events.Where(e => e.PhaseChange).Select(e => e.Phase).ToArray();
    var expected = new[]
    {
        FlightPhase.TaxiOut, FlightPhase.TakeoffRoll, FlightPhase.Climb, FlightPhase.Cruise,
        FlightPhase.Descent, FlightPhase.Approach, FlightPhase.Landing, FlightPhase.TaxiIn, FlightPhase.Arrived,
    };
    t.Equal(string.Join(" → ", expected), string.Join(" → ", phases));
    t.True(tracker.IsFinished, "Flug beendet");
    t.Range(tracker.LandingRateFpm!.Value, -200, -90, "Landerate");
    t.Range((tracker.Touchdown!.Value - tracker.Takeoff!.Value).TotalMinutes, 8, 13, "Flugzeit (min)");
    t.True(tracker.BlockOn > tracker.Touchdown, "Block on nach Aufsetzen");
    t.True(tracker.BlockOff < tracker.Takeoff, "Block off vor Abheben");
    t.Equal(0, tracker.GoArounds);

    var report = FlightReportBuilder.Build(tracker, DateTimeOffset.UnixEpoch);
    t.Range(report.DistanceFlownNm!.Value, 20, 60, "Strecke (NM)");
    t.Equal("gut", report.LandingRating);
    var text = ReportWriter.ToText(report);
    t.True(text.Contains("Landerate"), "Textbericht enthält Landerate");
    t.True(ReportWriter.ToJson(report).Contains("\"landingRateFpm\""), "JSON enthält landingRateFpm");
});

t.Test("Mit SimBrief-Plan: Reiseflughöhe und Zielelevation werden genutzt", () =>
{
    var plan = new FlightPlan
    {
        OriginIcao = "EDDH",
        DestinationIcao = "EDDH",
        DestinationElevationFt = ScriptedFlight.GroundElevationFt,
        DestinationLatitude = 53.6304,
        DestinationLongitude = 9.9883,
        CruiseAltitudeFt = 4500,
        PlannedAirTime = TimeSpan.FromMinutes(10),
    };
    var tracker = Fly(plan);
    t.True(tracker.IsFinished, "Flug beendet");
    t.True(tracker.Events.Any(e => e.Phase == FlightPhase.Cruise), "Reiseflug erkannt");
    var report = FlightReportBuilder.Build(tracker, DateTimeOffset.UnixEpoch);
    t.True(report.TouchdownDistanceToDestinationNm < 15, "Aufsetzpunkt in Zielnähe");
    t.True(ReportWriter.ToText(report).Contains("Flugzeit"), "Soll/Ist-Zeile vorhanden");
});

t.Test("Aufzeichnung im Flug begonnen", () =>
{
    var tracker = new FlightTracker();
    var b = new SampleBuilder();
    var start = DateTimeOffset.UnixEpoch;
    tracker.Add(b.Add(new GpsMessage("T", 10, 53, 3000, 90, 120), start)!);
    t.True(tracker.StartedAirborne, "StartedAirborne");
    t.Equal(FlightPhase.Cruise, tracker.Phase);
});

t.Test("SimBrief-JSON wird gelesen (Strings, einzelner Fix)", () =>
{
    const string json = """
    {
      "fetch": { "status": "Success" },
      "params": { "airac": "2610" },
      "general": { "icao_airline": "DLH", "flight_number": "123", "initial_altitude": "36000",
                   "route": "DCT XAMOD Y900", "route_distance": "245" },
      "atc": { "callsign": "DLH123" },
      "aircraft": { "icaocode": "A320" },
      "origin": { "icao_code": "EDDH", "name": "Hamburg", "pos_lat": "53.630389", "pos_long": "9.988228", "elevation": "53" },
      "destination": { "icao_code": "EDDM", "name": "Munich", "pos_lat": "48.353783", "pos_long": "11.786086", "elevation": "1487" },
      "times": { "est_time_enroute": "3420", "est_block": "4200" },
      "navlog": { "fix": { "ident": "XAMOD", "pos_lat": "52.1", "pos_long": "10.5", "altitude_feet": "36000" } },
      "fuel": {}
    }
    """;
    var plan = SimBriefParser.Parse(json);
    t.Equal("DLH123", plan.Callsign);
    t.Equal("EDDM", plan.DestinationIcao);
    t.Equal("2610", plan.Airac);
    t.Near(1487, plan.DestinationElevationFt!.Value, 1e-9);
    t.Near(36000, plan.CruiseAltitudeFt!.Value, 1e-9);
    t.Equal(TimeSpan.FromSeconds(4200), plan.PlannedBlockTime);
    t.Equal(3, plan.Waypoints.Count);
    t.Equal("XAMOD", plan.Waypoints[1].Ident);
});

t.Test("SimBrief-Fehler wird gemeldet", () =>
{
    try
    {
        SimBriefParser.Parse("""{ "fetch": { "status": "Error: Unknown UserID" } }""");
        t.Fail("keine Exception");
    }
    catch (SimBriefException ex)
    {
        t.True(ex.Message.Contains("Unknown UserID"), "Fehlertext");
    }
});

t.Test("Landeansage: Text und Bewertung", () =>
{
    t.Equal("Touchdown with minus 177 feet per minute. Good.", LandingCallout.Text(-177.2));
    t.Equal("Touchdown with minus 320 feet per minute. Mediocre.", LandingCallout.Text(-320));
    t.Equal("Touchdown with minus 512 feet per minute. Hard.", LandingCallout.Text(-512));
    t.Equal("Good", LandingCallout.Rating(-240));
    t.Equal("Mediocre", LandingCallout.Rating(-400));
});

t.Test("Landeansage mit Zielelevation: einmal, ca. 2–3 s nach dem Aufsetzen", () =>
{
    var calls = new List<(FlightSample Sample, double Rate)>();
    var tracker = FlyWith(null, ScriptedFlight.GroundElevationFt, (s, r) => calls.Add((s, r)), out var announcedAt);
    t.Equal(1, calls.Count);
    var delay = (announcedAt[0] - tracker.Touchdown!.Value).TotalSeconds;
    t.Range(delay, 1, 4, "Verzögerung (s)");
    t.Near(tracker.LandingRateFpm!.Value, calls[0].Rate, 1e-9);
});

t.Test("Landeansage ohne Zielelevation: einmal, bei der Bestätigung", () =>
{
    var calls = 0;
    var tracker = FlyWith(null, null, (_, _) => calls++, out var announcedAt);
    t.Equal(1, calls);
    t.True(announcedAt[0] > tracker.Touchdown!.Value.AddSeconds(5), "erst nach dem Ausrollen");
});

const string AirportCsv = """
"id","ident","type","name","latitude_deg","longitude_deg","elevation_ft","continent","iso_country","iso_region","municipality","scheduled_service","icao_code","iata_code","gps_code","local_code"
2212,"EDDH","large_airport","Hamburg Helmut Schmidt Airport",53.630402,9.988230,53,"EU","DE","DE-HH","Hamburg","yes","EDDH","HAM","EDDH",""
2213,"DE-0001","heliport","Klinik, Hamburg",53.6390,10.0030,60,"EU","DE","DE-HH","Hamburg","no","","","",""
2214,"EDDW","large_airport","Bremen Airport",53.0475,8.78667,14,"EU","DE","DE-HB","Bremen","yes","EDDW","BRE","EDDW",""
2215,"EDHX","small_airport","Testfeld Nord",53.7170,10.0700,53,"EU","DE","DE-SH","","no","EDHX","","EDHX",""
9999,"XX-CLOSED","closed","Alter Platz",53.6400,10.0000,50,"EU","DE","DE-HH","","no","","","",""
""";

t.Test("Flughafenliste: CSV mit Anführungszeichen und Komma im Namen", () =>
{
    var db = AirportDatabase.ParseCsv(new StringReader(AirportCsv));
    t.Equal(4, db.Count);
    var heli = db.Nearest(53.6390, 10.0030, 0.1);
    t.Equal("Klinik, Hamburg", heli?.Name);
    t.Equal("EDDW", db.Nearest(53.05, 8.79, 5)?.Ident);
    t.True(db.Nearest(50.0, 8.0, 5) is null, "nichts im Umkreis");
});

t.Test("Flughafenliste: Flughafen schlägt nahen Hubschrauberlandeplatz", () =>
{
    var db = AirportDatabase.ParseCsv(new StringReader(AirportCsv));
    // Position näher am Heliport (0,2 NM) als am Flughafenbezugspunkt (0,55 NM)
    t.Equal("EDDH", db.Nearest(53.6370, 9.9990, 5)?.Ident);
});

t.Test("Mit Flughafenliste: Abflug/Ziel erkannt, Ansage ~2–3 s nach dem Aufsetzen", () =>
{
    var db = AirportDatabase.ParseCsv(new StringReader(AirportCsv));
    var tracker = FlyWith(null, null, null, out var announcedAt, airports: db);
    t.Equal("EDDH", tracker.DepartureAirport?.Ident);
    t.Equal("EDHX", tracker.ArrivalAirport?.Ident);
    t.Equal(1, announcedAt.Count);
    t.Range((announcedAt[0] - tracker.Touchdown!.Value).TotalSeconds, 1, 4, "Verzögerung (s)");
    var report = FlightReportBuilder.Build(tracker, DateTimeOffset.UnixEpoch);
    t.Equal("EDDH", report.Origin);
    t.True(ReportWriter.ToText(report).Contains("EDDH → EDHX"), "Kopfzeile mit Plätzen");
});

t.Test("Pause im Anflug zählt nicht als Landung", () =>
{
    var tracker = FlyWith(null, null, null, out var announcedAt, pauseInStage: "Anflug", pauseSeconds: 40);
    t.Equal(1, tracker.PauseCount);
    t.Range(tracker.PausedTime.TotalSeconds, 35, 45, "Pausendauer (s)");
    t.Equal(1, announcedAt.Count);
    t.Range(tracker.LandingRateFpm!.Value, -200, -90, "Landerate");
    t.True(tracker.Events.Any(e => e.Text == "Simulator pausiert"), "Log: pausiert");
    t.True(tracker.Events.Any(e => e.Text == "Simulator fortgesetzt"), "Log: fortgesetzt");
    t.True(tracker.IsFinished, "Flug beendet");
});

t.Test("Hohe Senderate mit doppelten Positionen beim Rollen: keine Pause", () =>
{
    var tracker = new FlightTracker();
    var b = new SampleBuilder();
    var start = DateTimeOffset.UnixEpoch;
    double lat = 53.0;
    // 20 Pakete pro Sekunde, Position ändert sich nur alle 2 s (wie bei grober Auflösung), 8 kt Rollen
    for (int i = 0; i < 20 * 60; i++)
    {
        double sec = i / 20.0;
        if (i % 40 == 0) lat += 8 * 2 / 3600.0 / 60.0;
        var sample = b.Add(new GpsMessage("T", 10, Math.Round(lat, 5), 10, 0, 8 / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(sec));
        if (sample is not null) tracker.Add(sample);
    }
    t.Equal(0, tracker.PauseCount);
    t.Equal(FlightPhase.TaxiOut, tracker.Phase);
});

t.Test("Langsames Flugzeug hält im Anflug die Höhe: keine Landung", () =>
{
    var tracker = new FlightTracker();
    var b = new SampleBuilder();
    var start = DateTimeOffset.UnixEpoch;
    double lat = 53.0, alt = 2000;
    int sec = 0;
    void Feed(double gsKt, double vsFpm, int seconds)
    {
        for (int i = 0; i < seconds; i++, sec++)
        {
            alt += vsFpm / 60;
            lat += gsKt / 3600 / 60;   // nach Norden
            var sample = b.Add(new GpsMessage("T", 10, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, gsKt / Geo.KnotsPerMeterPerSecond),
                start.AddSeconds(sec));
            tracker.Add(sample!);
        }
    }
    // Start-Simulation: am Boden losrollen, abheben
    alt = 100;
    Feed(0, 0, 5); Feed(15, 0, 10); Feed(45, 0, 5); Feed(45, 600, 120);
    // Sinken auf Platzrundenhöhe, dann 2 Minuten Höhe halten bei 45 kt
    Feed(45, -500, 60); Feed(45, 0, 120); Feed(44, 0, 30);
    t.True(tracker.Touchdown is null, "keine Landung erkannt");
    t.True(tracker.Phase.IsAirborne(), $"noch in der Luft (Phase {tracker.Phase})");
});

t.Test("Routenfortschritt: nächster Wegpunkt, DTG, TOD", () =>
{
    var route = new List<Waypoint>
    {
        new("AAAA", 50.0, 10.0, null), new("WPT1", 51.0, 10.0, null), new("TOD", 52.0, 10.0, null), new("BBBB", 53.0, 10.0, null),
    };
    var p = RouteProgress.Compute(route, 50.5, 10.0)!;
    t.Equal("WPT1", p.Next.Ident);
    t.Near(30, p.DistanceToNextNm, 0.5);
    t.Near(150, p.DistanceToGoNm, 1);
    t.Near(90, p.DistanceToTodNm!.Value, 1);
    var q = RouteProgress.Compute(route, 52.5, 10.0)!;
    t.Equal("BBBB", q.Next.Ident);
    t.True(q.DistanceToTodNm is null, "TOD schon passiert");
});

t.Test("phpVMS: Pilot wird gelesen", () =>
{
    const string json = """
    { "data": { "id": 501, "pilot_id": 1001, "ident": "XVA1001", "name": "Max M.", "curr_airport_id": "KDFW", "airline_id": 3,
                "airline": { "icao": "XVA", "name": "Example Virtual" }, "rank": { "name": "Captain" } } }
    """;
    var p = PhpVmsParser.ParseUser(json);
    t.Equal("XVA1001 Max M.", p.Display);
    t.Equal("KDFW", p.CurrentAirport);
    t.Equal("XVA", p.AirlineIcao);
    t.Equal("Captain", p.Rank);
    t.Equal("3", p.AirlineId);
});

t.Test("Airline-Edition: airline.json", () =>
{
    var p = AirlinePreset.Parse("""
    {
      // Kommentare und ein Komma am Ende sind erlaubt
      "Name": "Example Virtual",
      "url": " https://www.example-va.de ",
    }
    """);
    t.Equal("Example Virtual", p?.Name);
    t.Equal("https://www.example-va.de", p?.Url);
    t.True(AirlinePreset.Parse("""{ "name": "X", "url": "javascript:alert(1)" }""")?.Url is null, "nur http(s)");
    t.True(AirlinePreset.Parse("kein json") is null, "ungültig");
    t.True(AirlinePreset.Parse("{}") is null, "leer");
});

t.Test("phpVMS: Buchungen (Bids mit Flug und als reine Flugliste)", () =>
{
    const string bids = """
    { "data": [
      { "id": 77, "user_id": 501, "flight_id": "abc",
        "flight": { "id": "abc", "ident": "XVA123", "flight_number": 123, "airline": { "icao": "XVA" },
                    "dpt_airport_id": "eddw", "arr_airport_id": "EDDM", "route": "DCT TOBAK", "level": 340,
                    "distance": { "mi": 345.1, "nmi": 300.2, "km": 555.9 }, "flight_time": 75,
                    "subfleets": [ { "type": "A320", "name": "Airbus A320" }, { "type": "A320", "name": "A320 neo" } ] } },
      { "id": 78, "flight": { "id": "kaputt" } }
    ] }
    """;
    var list = PhpVmsParser.ParseBids(bids);
    t.Equal(1, list.Count);
    var b = list[0];
    t.Equal("XVA123", b.Ident);
    t.Equal("EDDW", b.Departure);
    t.Equal("EDDM", b.Arrival);
    t.Equal("77", b.BidId);
    t.Near(300.2, b.DistanceNm!.Value, 1e-9);
    t.Equal(75, b.FlightTimeMin);
    t.Equal(1, b.AircraftTypes.Count);

    const string flights = """
    { "data": [ { "id": "xyz", "airline": { "icao": "XVA" }, "flight_number": "9", "dpt_airport_id": "KDFW",
                  "arr_airport_id": "KAUS", "distance": 165 } ] }
    """;
    var f = PhpVmsParser.ParseBids(flights).Single();
    t.Equal("XVA9", f.Ident);
    t.True(f.BidId is null, "keine Bid-ID");
    t.Near(165, f.DistanceNm!.Value, 1e-9);
});

t.Test("phpVMS: Flotte, PIREP-ID, Fehlermeldungen, Flugnummer", () =>
{
    const string fleet = """
    { "data": [ { "id": 3, "type": "B738", "name": "Boeing 737-800",
                  "aircraft": [ { "id": 41, "registration": "D-AXVA", "icao": "B738", "airport_id": "kdfw", "state": 0 },
                                { "id": 42, "registration": "D-AXVB", "icao": "B738", "airport_id": "KCLE", "state": 2 } ] },
                { "id": 4, "type": "C172", "aircraft": [] } ] }
    """;
    var list = PhpVmsParser.ParseFleet(fleet);
    t.Equal(2, list.Count);
    t.Equal("41", list[0].Id);
    t.Equal("KDFW", list[0].AirportId);
    t.Equal("B738", list[0].SubfleetType);
    t.Equal(2, list[1].State);

    var paged = PhpVmsParser.ParseFleetPage("""{ "data": [ { "id": 5, "type": "C172", "aircraft": { "data": [ { "id": 7, "registration": "D-EXVA" } ] } } ], "meta": { "last_page": 3 } }""");
    t.Equal(1, paged.Aircraft.Count);
    t.Equal(1, paged.Subfleets);
    t.Equal(3, paged.LastPage);
    var direct = PhpVmsParser.ParseFleetPage("""{ "data": [ { "id": 9, "registration": "N172AB", "subfleet": { "type": "C172" } } ] }""");
    t.Equal("C172", direct.Aircraft[0].SubfleetType);
    t.Equal("N172AB", PhpVmsParser.ParseAircraft("""{ "data": { "id": 9, "registration": "N172AB" } }""")!.Registration);

    t.Equal("abc123", PhpVmsParser.ParseId("""{ "data": { "id": "abc123", "state": 0 } }"""));
    t.Equal("Aircraft is not at the departure airport",
        PhpVmsParser.ParseError("""{ "error": { "status": 400, "message": "Aircraft is not at the departure airport" } }"""));
    t.Equal("The given data was invalid. – flight_time: The flight time field is required.",
        PhpVmsParser.ParseError("""{ "message": "The given data was invalid.", "errors": { "flight_time": ["The flight time field is required."] } }"""));
    t.True(PhpVmsParser.ParseError("<html>") is null, "kein JSON");

    var bids = PhpVmsParser.ParseBids("""
    { "data": [ { "id": 1, "flight": { "id": "f1", "ident": "XV215/C.FTR/L.1", "airline_id": 1, "flight_number": "215",
      "route_code": "FTR", "route_leg": "1", "dpt_airport_id": "KDFW", "arr_airport_id": "KCLE" } } ] }
    """);
    var b = bids.Single();
    t.Equal("XV215", b.ShortIdent);
    t.Equal("C.FTR/L.1", b.IdentSuffix);
    t.Equal("1", b.AirlineId);
    t.Equal("215", b.FlightNumber);
    t.Equal("FTR", b.RouteCode);
    t.True(b.AircraftId is null, "kein Flugzeug in der Buchung");

    var withAircraft = PhpVmsParser.ParseBids("""
    { "data": [ { "id": 2, "aircraft_id": 17, "aircraft": { "id": 17, "registration": "N172XV", "icao": "C172" },
      "flight": { "id": "f2", "ident": "XV1001/C.TEST", "airline_id": 1, "flight_number": "1001",
                  "dpt_airport_id": "KDFW", "arr_airport_id": "KDFW" } } ] }
    """).Single();
    t.Equal("17", withAircraft.AircraftId);
    t.Equal("N172XV", withAircraft.AircraftRegistration);
    t.Equal("C172", withAircraft.AircraftIcao);
});

t.Test("Aerofly-Flugzeug aus main.mcf und Abgleich mit der Buchung", () =>
{
    const string mcf = """
    <[file][][]
        <[tmsettings_aircraft][aircraft][]
            <[string8][name][c172]>
            <[string8][paintscheme][default]>
        >
        <[tmsettings_flight][flight][]
            <[string8][name][something_else]>
        >
    >
    """;
    var sel = AeroflyConfig.ParseSelectedAircraft(mcf)!;
    t.Equal("c172", sel.Name);
    t.Equal("default", sel.Paintscheme);
    t.True(AeroflyConfig.ParseSelectedAircraft("<[file][][]>") is null, "ohne Gruppe");
    t.Equal("Boeing 737-800", AeroflyConfig.AircraftDisplayName("b737_800"));
    t.Equal("Cessna 172", sel.DisplayName == "Cessna 172" ? "Cessna 172" : AeroflyConfig.AircraftDisplayName("c172"));
    t.Equal("XYZ 9", AeroflyConfig.AircraftDisplayName("xyz_9"));
    t.Equal("Airbus A320neo", AeroflyConfig.AircraftDisplayName("a320_neo"));
    // Aus Aeroflys Protokoll: zuletzt geladenes Flugzeug zählt
    const string log = """
            4.66-tmsimulator:             done loading model a320_neo
           28.04-tmmodelmanager:              model: (name='c172') (directory='aircraft/c172/')
           29.42-tmsimulator:             done loading model c172
           32.81-tmsimulator_placement:   aircraft 0 position = -682521.82 -5310670.64 3454545.72
    """;
    t.Equal("c172", AeroflyConfig.LastLoadedModel(log));
    t.True(AeroflyConfig.LastLoadedModel("nichts geladen") is null, "ohne Eintrag");

    t.Equal(true, AircraftCheck.Compare("C172", "c172", 61).Ok);
    t.Equal(true, AircraftCheck.Compare("B738", "b737", 145).Ok);
    t.Equal(false, AircraftCheck.Compare("C172", "b737", null).Ok);
    t.Equal(false, AircraftCheck.Compare("B738", null, 60).Ok);
    t.Equal(false, AircraftCheck.Compare("C172", "c172", 140).Ok);
    t.True(AircraftCheck.Compare(null, null, null).Ok is null, "nichts bekannt");
    t.True(AircraftCheck.Compare("CSE", "c172", 61).Ok is null, "Typgruppe CSE: keine Warnung");
});

t.Test("phpVMS: Adresse wird ergänzt", () =>
{
    t.Equal("https://www.example-va.de/", PhpVmsClient.NormalizeBaseUrl("www.example-va.de").ToString());
    t.Equal("https://www.example-va.de/api/user",
        new Uri(PhpVmsClient.NormalizeBaseUrl("https://www.example-va.de/"), "api/user").ToString());
});

t.Test("Auswertung des Testflugs: Bounces, Anflug, Rollout, Zeitraffer, Slew, Rollzeiten", () =>
{
    var tracker = Fly(null);
    var an = FlightAnalysis.Analyze(tracker);
    t.Equal(0, an.Bounces);
    t.Equal("stabil", an.ApproachRating);
    t.Range(an.ApproachVsMeanFpm!.Value, -1100, -600, "Ø Sinkrate Endanflug");
    t.Range(an.RolloutM!.Value, 300, 2500, "Rollout (m)");
    t.Equal(1.0, an.MaxSimRate);
    t.Equal(0, an.SlewEvents);
    t.Range(an.TaxiOut!.Value.TotalSeconds, 60, 120, "Taxi-out (s)");
    t.True(an.TaxiIn is not null, "Taxi-in vorhanden");
    t.True(an.DaylightTakeoff is not null, "Tageslicht bestimmt");
    var text = ReportWriter.ToText(FlightReportBuilder.Build(tracker, DateTimeOffset.UnixEpoch));
    t.True(text.Contains("Bounces:") && text.Contains("Zeitraffer:"), "Auswertung im Textbericht");
});

t.Test("Zeitraffer und Slew werden erkannt", () =>
{
    FlightAnalysis Run(double factor, bool slew)
    {
        var tr = new FlightTracker();
        var b = new SampleBuilder();
        var start = DateTimeOffset.UnixEpoch;
        double lat = 50, lon = 8;
        // am Boden losrollen, dann 3 min mit 120 kt (laut GS) geradeaus – die Position wandert factor-mal so schnell
        for (int i = 0; i < 240; i++)
        {
            double gs = i < 20 ? 10 : 120;
            (lat, lon) = Geo.Move(lat, lon, 90, gs * factor / 3600);
            if (slew && i == 150) (lat, lon) = Geo.Move(lat, lon, 90, 5);
            var smp = b.Add(new GpsMessage("T", lon, lat, 300, 90, gs / Geo.KnotsPerMeterPerSecond), start.AddSeconds(i));
            if (smp is not null) tr.Add(smp);
        }
        return FlightAnalysis.Analyze(tr);
    }
    t.Equal(1.0, Run(1, false).MaxSimRate);
    t.Equal(2.0, Run(2, false).MaxSimRate);
    t.Equal(4.0, Run(4, false).MaxSimRate);
    t.Equal(1, Run(1, true).SlewEvents);
    t.Equal(0, Run(4, false).SlewEvents);
});

t.Test("Bahnerkennung aus Position und Kurs", () =>
{
    const string csv = """
"id","airport_ref","airport_ident","length_ft","width_ft","surface","lighted","closed","le_ident","le_latitude_deg","le_longitude_deg","le_elevation_ft","le_heading_degT","le_displaced_threshold_ft","he_ident","he_latitude_deg","he_longitude_deg","he_elevation_ft","he_heading_degT","he_displaced_threshold_ft"
1,1,"XXAA",7300,150,"ASP",1,0,"18",53.02,10.0,50,180,,"36",53.0,10.0,50,0,
2,1,"XXAA",3000,100,"GRS",0,0,"09",,,,90,,"27",,,,270,
3,1,"XXAA",3000,100,"GRS",0,1,"05",53.0,10.0,,45,,"23",53.01,10.01,,225,
""";
    var db = RunwayDatabase.ParseCsv(new StringReader(csv));
    t.Equal(2, db.Count);
    var apt = new Airport("XXAA", "Testplatz", "small_airport", 53.01, 10.0, 50, null, "XXAA");
    t.Equal("36", db.Match(apt, 53.002, 10.0, 2)?.Ident);
    t.Equal("18", db.Match(apt, 53.015, 10.0, 181)?.Ident);
    t.True(db.Match(apt, 53.01, 10.02, 0) is null, "1,3 km neben der Bahn");
    t.Equal("27", db.Match(apt, 53.01, 10.0, 268)?.Ident);   // nur über den Kurs (keine Koordinaten)
});

t.Test("Landung auf geneigter Bahn: kein Fehlalarm im Endanflug, Aufsetzen nach dem Ausschweben", () =>
{
    // Wie KAFW 34R: Schwelle 664 ft, Gegenende 723 ft, Platzhöhe 722 ft. Bahn nach Norden.
    const string rwyCsv = """
"id","airport_ref","airport_ident","length_ft","width_ft","surface","lighted","closed","le_ident","le_latitude_deg","le_longitude_deg","le_elevation_ft","le_heading_degT","le_displaced_threshold_ft","he_ident","he_latitude_deg","he_longitude_deg","he_elevation_ft","he_heading_degT","he_displaced_threshold_ft"
1,1,"XAFW",11000,150,"CON",1,0,"16",33.030,-97.0,723,180,,"34",33.000,-97.0,664,0,
""";
    var runways = RunwayDatabase.ParseCsv(new StringReader(rwyCsv));
    var apt = new Airport("XAFW", "Testplatz", "medium_airport", 33.015, -97.0, 722, null, "XAFW");
    t.Near(664, runways.GroundElevationAt(apt, 33.0, -97.0)!.Value, 0.5);
    t.Near(693.5, runways.GroundElevationAt(apt, 33.015, -97.0)!.Value, 0.5);
    t.True(runways.GroundElevationAt(apt, 32.99, -97.0) is null, "1 km vor der Schwelle nicht auf der Bahn");

    var airports = new AirportDatabase(new[] { apt });
    var tracker = new FlightTracker(null, null, airports, runways);
    var announced = new List<(DateTimeOffset Time, double Rate)>();
    DateTimeOffset now = default;
    tracker.TouchdownDetected += (_, r) => announced.Add((now, r));

    const double refFt = 5;   // Aerofly meldet die Höhe des Flugzeugbezugspunkts, ein paar Fuß über dem Boden
    double Ground(double lat) => 664 + (723 - 664) * Math.Clamp((lat - 33.0) / 0.030, 0, 1);
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 4, 18, 0, 0, TimeSpan.Zero);
    double lat = 32.936, alt = 2200, gs = 90;
    int sec = 0;
    DateTimeOffset contact = default;
    void Step(double vsFpm, double decelKt = 0)
    {
        gs = Math.Max(0, gs - decelKt);
        lat += gs / 3600.0 / 60.0;
        alt += vsFpm / 60.0;
        double floor = Ground(lat) + refFt;
        if (alt < floor) alt = floor;
        now = start.AddSeconds(++sec);
        var smp = b.Add(new GpsMessage("T", -97.0, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, gs / Geo.KnotsPerMeterPerSecond), now);
        if (smp is not null) tracker.Add(smp);
    }

    while (alt > 664 + 130 + refFt) Step(-600);                  // Endanflug
    for (int i = 0; i < 6; i++) Step(0);                          // Abfangen ~130 ft über Schwellenhöhe, 500 m vor der Bahn
    t.Equal(0, announced.Count);
    while (lat < 33.0005) Step(-500);                              // weiter bis über die Schwelle
    while (alt > Ground(lat) + refFt + 20) Step(-500);
    while (alt > Ground(lat) + refFt + 6) Step(-150);             // Flare
    Step(0); Step(0);                                              // ausschweben, ein paar Fuß über der Bahn
    while (alt > Ground(lat) + refFt + 0.01) Step(-60);            // sanft absetzen
    contact = now;
    for (int i = 0; i < 40 && gs > 0; i++) Step(0, decelKt: 2);   // ausrollen (Höhe folgt der Bahn)

    t.True(tracker.Touchdown is not null, "Landung erkannt");
    t.Range((tracker.Touchdown!.Value - contact).TotalSeconds, -1.5, 1.5, "Aufsetzzeitpunkt (s ggü. Bodenkontakt)");
    t.Range(tracker.LandingRateFpm!.Value, -200, -30, "Landerate nach dem Ausschweben");
    t.Equal(1, announced.Count);
    t.True(announced[0].Time >= contact, "Ansage nicht vor dem Bodenkontakt");
    t.Range((announced[0].Time - contact).TotalSeconds, 0, 4, "Ansage kurz nach dem Aufsetzen");
});

t.Test("Harte Landung mit Bounces: erster Bodenkontakt zählt, nicht das spätere Ausrollen", () =>
{
    const string rwyCsv = """
"id","airport_ref","airport_ident","length_ft","width_ft","surface","lighted","closed","le_ident","le_latitude_deg","le_longitude_deg","le_elevation_ft","le_heading_degT","le_displaced_threshold_ft","he_ident","he_latitude_deg","he_longitude_deg","he_elevation_ft","he_heading_degT","he_displaced_threshold_ft"
1,1,"XDFW",13400,150,"CON",1,0,"36",32.860,-97.0,600,0,,"18",32.897,-97.0,600,180,
""";
    var runways = RunwayDatabase.ParseCsv(new StringReader(rwyCsv));
    var apt = new Airport("XDFW", "Testplatz", "large_airport", 32.88, -97.0, 607, null, "XDFW");
    var tracker = new FlightTracker(null, null, new AirportDatabase(new[] { apt }), runways);
    var announced = new List<double>();
    tracker.TouchdownDetected += (_, r) => announced.Add(r);

    const double floor = 605;
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 6, 12, 50, 0, TimeSpan.Zero);
    double lat = 32.807, alt = 2000, gs = 90;   // > 80 kt: Aufzeichnung beginnt im Flug
    int sec = 0;
    DateTimeOffset contact = default;
    void Step(double vsFpm, double decelKt = 0)
    {
        gs = Math.Max(0, gs - decelKt);
        lat += gs / 3600.0 / 60.0;
        alt = Math.Max(floor, alt + vsFpm / 60.0);
        var smp = b.Add(new GpsMessage("T", -97.0, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, gs / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }

    while (alt > floor) Step(-600);                               // Endanflug ohne Abfangen, Bodenkontakt über der Bahn
    contact = start.AddSeconds(sec);
    Step(420); Step(420); Step(-300); Step(-300); Step(-300);    // Bounce ~14 ft
    Step(150); Step(-200); Step(-200);                            // zweiter, kleiner Bounce
    for (int i = 0; i < 40 && gs > 0; i++) Step(0, decelKt: 2);  // ausrollen

    t.True(tracker.Touchdown is not null, "Landung erkannt");
    t.Range((tracker.Touchdown!.Value - contact).TotalSeconds, -1.5, 1.5, "Aufsetzzeitpunkt (s ggü. erstem Kontakt)");
    t.Range(tracker.LandingRateFpm!.Value, -800, -450, "Landerate des ersten Kontakts");
    t.Equal(1, announced.Count);
    t.Range(announced[0], -800, -450, "angesagte Landerate");
    t.Range(FlightAnalysis.Analyze(tracker, runways).Bounces, 1, 3, "Bounces");
});

t.Test("Flare mit leichtem Wiederansteigen (Ballooning): kein Bounce, sanfte Landerate", () =>
{
    const string rwyCsv = """
"id","airport_ref","airport_ident","length_ft","width_ft","surface","lighted","closed","le_ident","le_latitude_deg","le_longitude_deg","le_elevation_ft","le_heading_degT","le_displaced_threshold_ft","he_ident","he_latitude_deg","he_longitude_deg","he_elevation_ft","he_heading_degT","he_displaced_threshold_ft"
1,1,"XDFW",13400,150,"CON",1,0,"36",32.860,-97.0,600,0,,"18",32.897,-97.0,600,180,
""";
    var runways = RunwayDatabase.ParseCsv(new StringReader(rwyCsv));
    var apt = new Airport("XDFW", "Testplatz", "large_airport", 32.88, -97.0, 607, null, "XDFW");
    var tracker = new FlightTracker(null, null, new AirportDatabase(new[] { apt }), runways);

    const double floor = 605;
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 6, 12, 50, 0, TimeSpan.Zero);
    double lat = 32.807, alt = 2000, gs = 90;
    int sec = 0;
    void Step(double vsFpm, double decelKt = 0)
    {
        gs = Math.Max(0, gs - decelKt);
        lat += gs / 3600.0 / 60.0;
        alt = Math.Max(floor, alt + vsFpm / 60.0);
        var smp = b.Add(new GpsMessage("T", -97.0, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, gs / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }

    while (alt > floor + 35) Step(-600);                          // Endanflug
    while (alt > floor + 5) Step(-250, decelKt: 0.5);             // Flare
    Step(120, 0.5); Step(120, 0.5); Step(0, 0.5);                 // leicht wieder gestiegen, ohne Bodenkontakt
    while (alt > floor) Step(-120, 0.5);                           // sanft aufsetzen
    var contact = start.AddSeconds(sec);
    for (int i = 0; i < 40 && gs > 0; i++) Step(0, decelKt: 2);

    t.True(tracker.Touchdown is not null, "Landung erkannt");
    t.Range((tracker.Touchdown!.Value - contact).TotalSeconds, -1.5, 1.5, "Aufsetzzeitpunkt");
    t.Range(tracker.LandingRateFpm!.Value, -250, -30, "Landerate");
    t.Equal(0, FlightAnalysis.Analyze(tracker, runways).Bounces);
});

t.Test("Höhenmesser verstellt (Aerofly sendet die angezeigte Höhe): Sprung wird ausgeglichen", () =>
{
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 6, 12, 40, 0, TimeSpan.Zero);
    double lat = 32.99;
    var alts = new List<double>();
    void Gps(int sec, double altFt, double gsKt)
    {
        lat += gsKt / 3600.0 / 60.0;
        var smp = b.Add(new GpsMessage("T", -97.3, lat, altFt / Geo.FeetPerMeter, 0, gsKt / Geo.KnotsPerMeterPerSecond), start.AddSeconds(sec));
        if (smp is not null) alts.Add(smp.AltitudeFt);
    }
    int t0 = 0;
    for (; t0 < 5; t0++) Gps(t0, 704, 0);
    Gps(t0++, 450, 0); Gps(t0++, 200, 0); Gps(t0++, 0, 0);          // Pilot dreht den Höhenmesser auf 0
    for (int i = 0; i < 5; i++) Gps(t0++, 0, 10);                    // rollen
    t.Near(704, alts[^1], 1);
    t.Equal(3, b.AltimeterChanges);
    t.Range(Math.Abs(alts.Max() - alts.Min()), 0, 1, "Höhe bleibt konstant");

    // Normaler Steigflug wird nicht verändert.
    var c = new SampleBuilder();
    c.Add(new AttitudeMessage("T", 0, 10, 0), start);
    FlightSample? last = null;
    for (int i = 0; i < 10; i++)
        last = c.Add(new GpsMessage("T", -97.3, 33.0 + i * 0.0006, (1000 + i * 70.0) / Geo.FeetPerMeter, 0, 140 / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(i)) ?? last;
    t.Equal(0, c.AltimeterChanges);
    t.Near(1630, last!.AltitudeFt, 1);
});

t.Test("Kabinenansagen: Länge einer WAV-Datei (für „Ansage stoppen“ unter Windows)", () =>
{
    var path = Path.Combine(Path.GetTempPath(), "flarelog-wav-" + Guid.NewGuid().ToString("N") + ".wav");
    try
    {
        // 1,5 s, 8 kHz, 16 bit mono (16.000 Bytes/s), mit einem LIST-Chunk ungerader Länge davor
        using (var f = File.Create(path))
        using (var w = new BinaryWriter(f))
        {
            void Id(string id) => w.Write(System.Text.Encoding.ASCII.GetBytes(id));
            Id("RIFF"); w.Write(0u); Id("WAVE");
            Id("fmt "); w.Write(16u); w.Write((ushort)1); w.Write((ushort)1); w.Write(8000u); w.Write(16000u); w.Write((ushort)2); w.Write((ushort)16);
            Id("LIST"); w.Write(5u); w.Write(new byte[] { 1, 2, 3, 4, 5, 0 });
            Id("data"); w.Write(24000u); w.Write(new byte[24000]);
        }
        t.Near(1.5, AeroflyAcars.Runtime.CabinAnnouncer.WavSeconds(path) ?? -1, 0.001);
        File.WriteAllText(path, "keine WAV-Datei");
        t.True(AeroflyAcars.Runtime.CabinAnnouncer.WavSeconds(path) is null, "kein WAV-Kopf");
        foreach (var cue in CabinCues.All)
        {
            var builtIn = AeroflyAcars.Runtime.CabinAnnouncer.Resolve(cue);
            if (builtIn is null) continue;
            t.Range(AeroflyAcars.Runtime.CabinAnnouncer.WavSeconds(builtIn) ?? -1, 1, 300, cue);
        }
    }
    finally
    {
        try { File.Delete(path); } catch (IOException) { }
    }
});

t.Test("Gleitpfad: Bahn im Anflug erkennen, Abweichung, Farbe und Sinkrate", () =>
{
    // Bahn 36 (Süd → Nord) bei 600 ft, wie im Landetest
    var csv = "\"id\",\"airport_ref\",\"airport_ident\",\"length_ft\",\"width_ft\",\"surface\",\"lighted\",\"closed\",\"le_ident\",\"le_latitude_deg\",\"le_longitude_deg\",\"le_elevation_ft\",\"le_heading_degT\",\"le_displaced_threshold_ft\",\"he_ident\",\"he_latitude_deg\",\"he_longitude_deg\",\"he_elevation_ft\",\"he_heading_degT\",\"he_displaced_threshold_ft\"\n" +
              "1,1,\"XGPA\",13500,150,\"CON\",1,0,\"36\",32.860,-97.0,600,0,,\"18\",32.897,-97.0,600,180,\n";
    var runways = RunwayDatabase.ParseCsv(new StringReader(csv));
    var airports = new AirportDatabase(new[] { new Airport("XGPA", "Testplatz", "large_airport", 32.88, -97.0, 607, null, "XGPA") });
    var now = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    double tan3 = Math.Tan(3 * Math.PI / 180);
    // Punkt x NM vor der Schwelle (südlich), seitlich versetzt um latOffNm nach Osten
    FlightSample At(double nm, double heightFt, double track = 0, double gs = 120, double vs = -640, double eastNm = 0) =>
        new(now, 32.860 - nm / 60.0, -97.0 + eastNm / 60.0 / Math.Cos(32.86 * Math.PI / 180), 600 + heightFt, gs, track, track, -3, 0, vs);
    double OnPath(double nm) => 50 + nm * 6076.12 * tan3;

    var m = new GlidePathMonitor();
    var g = m.Update(At(3, OnPath(3)), true, airports, runways);
    t.True(g is not null, "auf 3 NM angezeigt");
    t.Equal("36", g!.Runway);
    t.Equal("XGPA", g.Airport);
    t.Near(3, g.DistanceNm, 0.03);
    t.Near(0, g.DeviationFt, 3);
    t.Equal(0, g.Level);
    t.Near(640, g.RequiredVsFpm, 10);                       // 120 kt × 3° ≈ 637 fpm
    t.Near(3.0, g.FlightPathDeg, 0.1);                      // 640 fpm bei 120 kt ≈ 3°

    t.Equal(1, m.Update(At(3, OnPath(3) + 200), true, airports, runways)!.Level);   // ≈ 0,6° zu hoch: gelb
    t.Equal(2, m.Update(At(3, OnPath(3) + 400), true, airports, runways)!.Level);   // ≈ 1,2° zu hoch: rot
    var low = m.Update(At(3, OnPath(3) - 400), true, airports, runways)!;
    t.Equal(2, low.Level);
    t.Near(-400, low.DeviationFt, 3);

    // Erst ab 5 NM – eine einmal gewählte Bahn bleibt bis 5,5 NM (kein Flackern an der Grenze)
    var fresh = new GlidePathMonitor();
    t.True(fresh.Update(At(5.3, OnPath(5.3)), true, airports, runways) is null, "5,3 NM: noch nicht");
    t.True(fresh.Update(At(4.9, OnPath(4.9)), true, airports, runways) is not null, "4,9 NM: angezeigt");
    t.True(fresh.Update(At(5.3, OnPath(5.3)), true, airports, runways) is not null, "5,3 NM: bleibt");
    t.True(fresh.Update(At(5.8, OnPath(5.8)), true, airports, runways) is null, "5,8 NM: weg");

    // Nicht angezeigt: Gegenrichtung, weit neben der Mittellinie, am Boden, im Reiseflug hoch darüber
    t.True(new GlidePathMonitor().Update(At(3, OnPath(3), track: 180), true, airports, runways) is null, "Gegenkurs");
    t.True(new GlidePathMonitor().Update(At(3, OnPath(3), eastNm: 1.2), true, airports, runways) is null, "1,2 NM seitlich (≈ 22°)");
    t.True(new GlidePathMonitor().Update(At(3, OnPath(3), eastNm: 0.3), true, airports, runways) is not null, "0,3 NM seitlich (≈ 6°)");
    t.True(new GlidePathMonitor().Update(At(3, OnPath(3)), false, airports, runways) is null, "am Boden");
    t.True(new GlidePathMonitor().Update(At(3, 6000), true, airports, runways) is null, "6.000 ft darüber");
    t.True(new GlidePathMonitor().Update(At(3, OnPath(3)), true, null, runways) is null, "ohne Flughafendaten");

    // Kurz nach der Schwelle noch sichtbar, danach weg
    var near = new GlidePathMonitor();
    t.True(near.Update(At(0.5, OnPath(0.5)), true, airports, runways) is not null, "0,5 NM");
    t.True(near.Update(At(-0.1, 30), true, airports, runways) is not null, "kurz hinter der Schwelle");
    t.True(near.Update(At(-0.5, 10), true, airports, runways) is null, "weit hinter der Schwelle");
});

t.Test("Kabinenansagen: Standard auf Knopfdruck, pro Ansage einstellbar, übersteht Speichern", () =>
{
    var st = new AeroflyAcars.Runtime.AcarsSettings();
    foreach (var cue in CabinCues.All) t.Equal(AeroflyAcars.Runtime.AcarsSettings.CabinModeManual, st.CabinMode(cue));
    st.CabinModes[CabinCues.CruiseAltitude] = "auto";
    st.CabinModes[CabinCues.AfterTouchdown] = "off";
    st.CabinModes[CabinCues.WelcomeOnboard] = "quatsch";
    var json = System.Text.Json.JsonSerializer.Serialize(st, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
    var back = System.Text.Json.JsonSerializer.Deserialize<AeroflyAcars.Runtime.AcarsSettings>(json, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
    t.Equal("auto", back.CabinMode(CabinCues.CruiseAltitude));
    t.Equal("off", back.CabinMode(CabinCues.AfterTouchdown));
    t.Equal("manual", back.CabinMode(CabinCues.WelcomeOnboard));   // Unsinn gilt als Standard
});

t.Test("Rundflug in geringer Höhe (Ju 52 über Lugano): kein ständiger Wechsel zwischen Steigflug und Endanflug", () =>
{
    var tracker = new FlightTracker(null, 915);   // LSZA
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 12, 12, 21, 5, 0, TimeSpan.Zero);
    double lat = 46.0, alt = 2050;
    for (int i = 0; i < 600; i++)
    {
        // Leichtes Auf und Ab (±150 ft, alle 40 s) bei 100 kt um 1.100–1.400 ft über dem Platz
        double a = alt + 150 * Math.Sin(i * 2 * Math.PI / 40);
        lat += 100 / 3600.0 / 60.0;
        var smp = b.Add(new GpsMessage("T", 8.91, lat, a / Geo.FeetPerMeter, 0, 100 / Geo.KnotsPerMeterPerSecond), start.AddSeconds(i));
        if (smp is not null) tracker.Add(smp);
    }
    int flips = tracker.Events.Count(e => e.PhaseChange && e.Phase is FlightPhase.Climb or FlightPhase.Approach);
    t.Range(flips, 0, 1, "Wechsel Steigflug/Endanflug");
    t.Equal(0, tracker.GoArounds);
});

t.Test("Platzrunde: Sinken und Steigen hoch über dem Platz ist kein Durchstarten", () =>
{
    var tracker = new FlightTracker(null, 800);
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 6, 14, 40, 0, TimeSpan.Zero);
    double lat = 45.70, alt = 3000;
    int sec = 0;
    void Fly(int seconds, double vsFpm)
    {
        for (int i = 0; i < seconds; i++)
        {
            lat += 150 / 3600.0 / 60.0;
            alt += vsFpm / 60.0;
            var smp = b.Add(new GpsMessage("T", 5.08, lat, alt / Geo.FeetPerMeter, 0, 150 / Geo.KnotsPerMeterPerSecond), start.AddSeconds(++sec));
            if (smp is not null) tracker.Add(smp);
        }
    }
    Fly(10, 0);
    Fly(30, -1500); Fly(30, 1200);      // runter auf ca. 2250 ft (1450 ft über Platz) und wieder hoch
    Fly(30, -1500); Fly(30, 1500);
    t.Equal(0, tracker.GoArounds);
    Fly(40, -2000); Fly(30, 1500);      // echter Anflug bis ca. 1500 ft (700 ft über Platz), dann Durchstarten
    t.Equal(1, tracker.GoArounds);
});

foreach (bool powerUphill in new[] { false, true })
t.Test($"Steile Bahn bergauf ohne Bahndaten (wie Courchevel{(powerUphill ? ", mit Leistung bergauf rollen" : "")}): Landung erkannt", () =>
{
    var apt = new Airport("XFLJ", "Altiport", "small_airport", 45.3975, 6.635, 6583, null, "XFLJ");
    var tracker = new FlightTracker(null, null, new AirportDatabase(new[] { apt }));
    var announced = new List<(DateTimeOffset At, double Rate)>();
    DateTimeOffset now = default;
    tracker.TouchdownDetected += (_, r) => announced.Add((now, r));

    const double thrLat = 45.3950, mPerDeg = 111_200;
    double Meters(double lat) => (lat - thrLat) * mPerDeg;
    double Ground(double lat)
    {
        double m = Meters(lat);
        if (m < 0) return 6000;                       // Tal vor der Bahn
        return m <= 537 ? 6260 + 0.186 * m * Geo.FeetPerMeter : 6588;   // 18,6 % bergauf, oben flach
    }
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 6, 14, 54, 0, TimeSpan.Zero);
    double lat = thrLat - 0.03, alt = 7300, gs = 85;
    int sec = 0;
    bool onGround = false;
    DateTimeOffset contact = default;
    void Step(double vsFpm, double decel)
    {
        gs = Math.Max(0, gs - decel);
        lat += gs / 3600.0 / 60.0;
        alt += vsFpm / 60.0;
        if (alt <= Ground(lat)) { alt = Ground(lat); if (!onGround) contact = start.AddSeconds(sec + 1); onGround = true; }
        now = start.AddSeconds(++sec);
        var smp = b.Add(new GpsMessage("T", 6.635, lat, alt / Geo.FeetPerMeter, 0, gs / Geo.KnotsPerMeterPerSecond), now);
        if (smp is not null) tracker.Add(smp);
    }

    while (alt > 6560) Step(-1000, 0.3);
    for (int i = 0; i < 8; i++) Step(0, 0.3);                       // kurz waagerecht knapp unter Platzhöhe – kein Aufsetzen
    while (lat < thrLat - 0.0004) Step(alt > 6290 ? -1000 : 0, 0.3);   // über der Schwelle ca. 30 ft
    // Abfangen gegen den Hang: Das Flugzeug steigt fast so schnell wie die Bahn ansteigt (200 fpm Annäherung).
    double Flare() => lat >= thrLat - 0.0002 ? 0.186 * gs * 101.27 - 200 : -300;
    while (!onGround) Step(Flare(), 0.3);
    for (int i = 0; i < 90 && gs > 0; i++)
    {
        bool climbing = Meters(lat) < 560;
        double decel = powerUphill && climbing ? (gs > 25 ? 3 : 0) : 3;   // mit Leistung: 25 kt bis oben halten
        Step(0, decel);
    }
    for (int i = 0; i < 40; i++) Step(0, 0);                        // oben stehen

    t.True(tracker.Touchdown is not null, "Landung erkannt");
    t.Range((tracker.Touchdown!.Value - contact).TotalSeconds, -2, 2, "Aufsetzzeitpunkt");
    t.Range(tracker.LandingRateFpm!.Value, -450, -50, "Landerate gegenüber der Bahn");
    t.Equal(0, tracker.GoArounds);
    t.Equal(1, announced.Count);
    t.True(announced[0].At >= contact, "keine Ansage in der Luft");
    t.Equal(0, FlightAnalysis.Analyze(tracker).Bounces);
    t.False(tracker.Events.Any(e => e.Text == "Durchstarten" || e.Phase == FlightPhase.Climb && e.Time > contact.AddSeconds(-10)),
        "Abfangen gegen den Hang ist kein Steigflug");
    t.False(tracker.Events.Any(e => e.Time > tracker.Touchdown && e.Phase is FlightPhase.Climb), "kein Steigflug nach dem Aufsetzen");
    t.True(tracker.Phase is FlightPhase.Landing or FlightPhase.TaxiIn or FlightPhase.Arrived, "Phase nach der Landung");
});

t.Test("Start bergab auf steiler Bahn (Courchevel): Abheben wird erkannt", () =>
{
    var tracker = new FlightTracker();
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 6, 18, 2, 0, TimeSpan.Zero);
    const double topLat = 45.3970, mPerDeg = 111_200;
    // Oben flach, dann 537 m mit 18,6 % bergab (Richtung Süden), danach fällt das Gelände steil ab.
    double Ground(double lat)
    {
        double m = (topLat - lat) * mPerDeg;
        if (m < 0) return 6588;
        return m <= 537 ? 6588 - 0.186 * m * Geo.FeetPerMeter : 5000;
    }
    double lat = topLat + 0.0003, alt = 6588, gs = 0;
    int sec = 0;
    DateTimeOffset leftGround = default;
    void Step(double accel, double climbFpm)
    {
        gs += accel;
        lat -= gs / 3600.0 / 60.0;
        double g = Ground(lat);
        if (leftGround == default && (Ground(lat) < 6000 || gs > 75)) leftGround = start.AddSeconds(sec + 1);
        alt = leftGround == default ? g : alt + climbFpm / 60.0;
        var smp = b.Add(new GpsMessage("T", 6.633, lat, alt / Geo.FeetPerMeter, 180, gs / Geo.KnotsPerMeterPerSecond), start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }
    for (int i = 0; i < 5; i++) Step(0, 0);
    for (int i = 0; i < 4; i++) Step(2, 0);          // losrollen
    while (leftGround == default) Step(4, 0);        // bergab beschleunigen
    for (int i = 0; i < 30; i++) Step(1, 300);       // fliegen, leicht steigend

    t.True(tracker.Takeoff is not null, "Abheben erkannt");
    t.Range((tracker.Takeoff!.Value - leftGround).TotalSeconds, -3, 3, "Abhebezeitpunkt");
    t.True(tracker.Phase.IsAirborne(), "in der Luft");
});

t.Test("Stop-and-go: nach dem Ausrollen erneut gestartet, zweite Landung wird gewertet", () =>
{
    var tracker = new FlightTracker(null, 600);
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 6, 15, 0, 0, TimeSpan.Zero);
    double lat = 50.0, alt = 1600, gs = 90;
    int sec = 0;
    void Step(double vsFpm, double dGs)
    {
        gs = Math.Max(0, gs + dGs);
        lat += gs / 3600.0 / 60.0;
        alt = Math.Max(605, alt + vsFpm / 60.0);
        var smp = b.Add(new GpsMessage("T", 8.0, lat, alt / Geo.FeetPerMeter, 0, gs / Geo.KnotsPerMeterPerSecond), start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }
    void Land() { while (alt > 605) Step(-600, 0); for (int i = 0; i < 30; i++) Step(0, -3); }
    Land();
    var first = tracker.Touchdown;
    t.True(first is not null, "erste Landung");
    for (int i = 0; i < 30; i++) Step(0, 3);                 // wieder beschleunigen
    for (int i = 0; i < 60; i++) Step(1000, 0);              // abheben, steigen
    Land();
    t.True(tracker.Events.Any(e => e.Text.StartsWith("Erneuter Startlauf")), "erneuter Startlauf im Flight Log");
    t.True(tracker.Touchdown > first, "zweite Landung gewertet");
});

t.Test("METAR lesen (Europa, USA, CAVOK, Meilenbrüche)", () =>
{
    var a = Metar.Parse("LOWI 061220Z 25008KT 9999 FEW045 BKN080 08/02 Q1018 NOSIG")!;
    t.Equal("LOWI", a.Station);
    t.Equal(250, a.WindDirection);
    t.Equal(8, a.WindKt);
    t.Equal(9999, a.VisibilityM);
    t.Equal(2, a.Clouds.Count);
    t.Equal("BKN", a.Clouds[1].Cover);
    t.Equal(8000, a.Clouds[1].BaseFt);
    t.Equal("250/08 kt, Sicht ≥ 10 km, FEW 4.500 ft BKN 8.000 ft", a.Summary);

    var b = Metar.Parse("METAR KDFW 061253Z 18015G25KT 10SM SCT030 OVC250 22/12 A2992 RMK AO2 SLP132")!;
    t.Equal(25, b.GustKt);
    t.Range(b.VisibilityM!.Value, 16000, 16200, "10 SM");
    t.Equal(25000, b.Clouds[1].BaseFt);

    var c = Metar.Parse("EDDH 061220Z VRB02KT CAVOK 10/05 Q1020")!;
    t.True(c.WindDirection is null, "VRB");
    t.Equal(10000, c.VisibilityM);
    t.Equal(0, c.Clouds.Count);

    var d = Metar.Parse("KSFO 061256Z 28010KT 1 1/2SM BR OVC004 12/11 A3001")!;
    t.Range(d.VisibilityM!.Value, 2400, 2430, "1 1/2 SM");
    t.Equal(400, d.Clouds[0].BaseFt);
    t.True(Metar.Parse("") is null && Metar.Parse("kein metar") is null, "ungültig");

    var taf = MetarClient.FormatTaf("TAF LOWI 061100Z 0612/0712 26008KT 9999 FEW040\n      TEMPO 0614/0618 30015G25KT PROB30 TEMPO 0618/0622 4000 SHRA BECMG 0700/0702 VRB03KT FM070600 08005KT CAVOK")!;
    t.Equal("TAF LOWI 061100Z 0612/0712 26008KT 9999 FEW040\n  TEMPO 0614/0618 30015G25KT\n  PROB30 TEMPO 0618/0622 4000 SHRA\n  BECMG 0700/0702 VRB03KT\n  FM070600 08005KT CAVOK", taf);
});

t.Test("Zeit und Wetter in Aeroflys main.mcf setzen", () =>
{
    var mcf = string.Join("\r\n", new[]
    {
        "        <[tm_time_utc][time_utc][]",
        "            <[int32][time_year][2022]>",
        "            <[int32][time_month][8]>",
        "            <[int32][time_day][15]>",
        "            <[float64][time_hours][18.1308324655725]>",
        "        >",
        "        <[float64][visibility][0.825930228184443]>",
        "        <[tmsettings_wind][wind][]",
        "            <[float64][strength][0.484883741638623]>",
        "            <[float64][direction_in_degree][340.493021697365]>",
        "            <[float64][turbulence][0.1]>",
        "            <[float64][thermal_activity][0]>",
        "        >",
        "        <[tmsettings_clouds][clouds][]",
        "            <[float64][cumulus_density][0.390261639433447]>",
        "            <[float64][cumulus_height][0.5]>",
        "            <[float64][cumulus_mediocris_density][0.15]>",
        "            <[float64][cumulus_mediocris_height][0.6]>",
        "            <[float64][cirrus_height][0.65]>",
        "            <[float64][cirrus_density][0.8]>",
        "        >",
        "        <[float64][graphics_hdr_strength][0.3]>",
    });
    var metar = Metar.Parse("LOWI 061220Z 25016KT 7500 SCT045 12/02 Q1018")!;
    var r = AeroflyConditions.Apply(mcf, new DateTimeOffset(2026, 11, 6, 12, 30, 0, TimeSpan.Zero), metar, out int changed);
    t.Equal(12, changed);
    t.True(r.Contains("<[int32][time_year][2026]>") && r.Contains("<[int32][time_month][11]>") && r.Contains("<[float64][time_hours][12.5]>"), "Zeit");
    t.True(r.Contains("<[float64][visibility][0.5]>"), "7500 m = 50 %");
    t.True(r.Contains("<[float64][strength][1]>"), "16 kt = 1");
    t.True(r.Contains("<[float64][direction_in_degree][250]>"), "Richtung");
    t.True(r.Contains("<[float64][cumulus_density][0.45]>") && r.Contains("<[float64][cumulus_height][0.45]>"), "SCT 4500 ft");
    t.True(r.Contains("<[float64][cirrus_density][0]>") && r.Contains("<[float64][cirrus_height][0.65]>"), "ohne dritte Schicht");
    t.True(r.Contains("<[float64][graphics_hdr_strength][0.3]>") && r.Contains("<[float64][thermal_activity][0]>"), "Rest bleibt");
    t.Near(0, AeroflyConditions.WindStrength(0), 1e-9);
    t.Near(1, AeroflyConditions.WindStrength(16), 1e-9);

    var onlyTime = AeroflyConditions.Apply(mcf, DateTimeOffset.UnixEpoch, null, out int n);
    t.Equal(4, n);
    t.True(onlyTime.Contains("<[float64][visibility][0.825930228184443]>"), "Wetter unverändert");
});

t.Test("Sonnenstand", () =>
{
    t.Range(Geo.SunElevationDeg(new DateTimeOffset(2026, 6, 21, 11, 0, 0, TimeSpan.Zero), 53.63, 9.99), 58, 61, "Hamburg Mittag Sommer");
    t.Range(Geo.SunElevationDeg(new DateTimeOffset(2026, 12, 21, 23, 0, 0, TimeSpan.Zero), 53.63, 9.99), -70, -50, "Hamburg Mitternacht Winter");
});

t.Test("Versionsvergleich für die Update-Prüfung", () =>
{
    t.True(UpdateChecker.IsNewer("v0.9.0", "0.8.0"), "0.9.0 > 0.8.0");
    t.True(UpdateChecker.IsNewer("v1.0.0", "0.10.2"), "1.0.0 > 0.10.2");
    t.False(UpdateChecker.IsNewer("v0.8.0", "0.8.0"), "gleich");
    t.False(UpdateChecker.IsNewer("v0.7.5", "0.8.0"), "älter");
    t.True(UpdateChecker.IsNewer("v0.9.0-beta.1", "0.8.0"), "Vorabversion zählt über Zahlen");
    t.True(UpdateChecker.IsNewer("v0.9.0-beta.2", "0.9.0-beta.1"), "beta.2 > beta.1");
    t.True(UpdateChecker.IsNewer("v0.9.0", "0.9.0-beta.3"), "fertige Version > Beta");
    t.False(UpdateChecker.IsNewer("v0.9.0-beta.1", "0.9.0"), "Beta < fertige Version");
    t.True(UpdateChecker.IsNewer("v0.9.0-beta.10", "0.9.0-beta.9"), "Zahlen, nicht Text");
    t.False(UpdateChecker.IsNewer("quatsch", "0.8.0"), "ungültig");
    t.True(AppInfo.Version.Length > 0, "Version vorhanden");
});

t.Test("Englische Texte: Flight Log, Bericht, Phasen", () =>
{
    Lang.English = true;
    try
    {
        var tracker = Fly(null);
        t.True(tracker.Events.Any(e => e.Text.StartsWith("Touchdown at")), "Aufsetzen auf Englisch");
        t.Equal("Approach", FlightPhase.Approach.ToDisplay());
        var text = ReportWriter.ToText(FlightReportBuilder.Build(tracker, DateTimeOffset.UnixEpoch));
        t.True(text.Contains("Landing rate:") && text.Contains("Flight log"), "Bericht auf Englisch");
        t.Equal("good", FlightReportBuilder.RateLanding(-150));
        t.Equal("4,500 ft", FlightTracker.FormatAltitude(4512));
    }
    finally
    {
        Lang.English = false;
    }
    t.Equal("gut", FlightReportBuilder.RateLanding(-150));
});

t.Test("Höhenformat", () =>
{
    t.Equal("4.500 ft", FlightTracker.FormatAltitude(4512));
    t.Equal("FL350", FlightTracker.FormatAltitude(34990));
});


t.Test("Kabinenansagen: richtige Reihenfolge, jede nur einmal", () =>
{
    var tracker = new FlightTracker();
    var cues = new CabinCues();
    var played = new List<string>();
    tracker.EventRaised += e => played.AddRange(cues.OnEvent(e));
    var builder = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 11, 10, 0, 0, TimeSpan.Zero);
    foreach (var f in ScriptedFlight.Generate())
    {
        var time = start + f.Offset;
        builder.Add(f.Attitude, time);
        var sample = builder.Add(f.Gps, time);
        if (sample is null) continue;
        tracker.Add(sample);
        played.AddRange(cues.OnSample(sample, tracker.Phase));
    }
    t.Equal(string.Join(",", new[] { CabinCues.WelcomeOnboard, CabinCues.PushbackStart, CabinCues.SafetyBriefing,
        CabinCues.ClimbingMessage, CabinCues.CruiseAltitude, CabinCues.DescendingStart, CabinCues.AfterTouchdown }),
        string.Join(",", played));
});

t.Test("Kabinenansagen: Aufzeichnung im Flug ohne Start-Ansagen", () =>
{
    var cues = new CabinCues();
    var now = DateTimeOffset.UtcNow;
    var inFlight = new FlightSample(now, 53, 10, 30000, 450, 90, 90, 0, 0, 0);
    t.Equal(0, cues.OnSample(inFlight, FlightPhase.Cruise).Count);
    t.Equal(0, cues.OnEvent(new FlightEvent(now, FlightPhase.Cruise, "im Flug")).Count);
    t.Equal(0, cues.OnEvent(new FlightEvent(now, FlightPhase.Descent, "Sinkflug")).Count);
    t.Equal(CabinCues.AfterTouchdown, cues.OnEvent(new FlightEvent(now, FlightPhase.TaxiIn, "Rollen")).Single());
});

t.Test("Kabinenansagen: Steigflug-Ansage beim Durchsteigen von FL100", () =>
{
    var cues = new CabinCues();
    var now = DateTimeOffset.UtcNow;
    FlightSample At(double alt) => new(now, 43, -3, alt, 250, 0, 0, 0, 0, 2000);
    cues.OnEvent(new FlightEvent(now, FlightPhase.TaxiOut, "Block off"));
    cues.OnEvent(new FlightEvent(now, FlightPhase.TakeoffRoll, "Start"));
    t.Equal(0, cues.OnEvent(new FlightEvent(now, FlightPhase.Climb, "Abheben")).Count);
    t.Equal(0, cues.OnSample(At(9000), FlightPhase.Climb).Count);
    t.Equal(CabinCues.ClimbingMessage, cues.OnSample(At(10100), FlightPhase.Climb).Single());
    t.Equal(0, cues.OnSample(At(12000), FlightPhase.Climb).Count);
    t.Equal(CabinCues.CruiseAltitude, cues.OnEvent(new FlightEvent(now, FlightPhase.Cruise, "FL350")).Single());
});

t.Test("Kabinenansagen: Dateinamen des Soundpacks liegen bei", () =>
{
    var dir = AppContext.BaseDirectory;
    while (dir is not null && !Directory.Exists(Path.Combine(dir, "sounds"))) dir = Path.GetDirectoryName(dir);
    t.True(dir is not null, "Ordner sounds gefunden");
    foreach (var cue in CabinCues.All)
        t.True(File.Exists(Path.Combine(dir!, "sounds", cue)), cue);
});


t.Test("Im Programm eingebettet: Änderungslisten (de/en) und Kabinenansagen", () =>
{
    var names = typeof(AeroflyAcars.Runtime.CabinAnnouncer).Assembly.GetManifestResourceNames();
    t.True(names.Contains("Flarelog.Changelog.de.md"), "Changelog deutsch");
    t.True(names.Contains("Flarelog.Changelog.en.md"), "Changelog englisch");
    foreach (var cue in CabinCues.All)
        t.True(names.Contains("Flarelog.Sounds." + cue), cue);
});

t.Test("Bericht: Zwischenstand „EDHL-XXXX“ bekommt den richtigen Namen, sobald das Ziel bekannt ist", () =>
{
    var dir = Path.Combine(Path.GetTempPath(), "flarelog-name-" + Guid.NewGuid().ToString("N"));
    try
    {
        var off = new DateTimeOffset(2026, 12, 1, 13, 2, 0, TimeSpan.Zero);
        var (json1, _) = ReportWriter.Save(new FlightReport { CreatedUtc = off, BlockOffUtc = off, Origin = "EDHL" }, dir);
        t.True(json1.Contains("EDHL-XXXX"), json1);
        var (json2, txt2) = ReportWriter.Save(new FlightReport { CreatedUtc = off, BlockOffUtc = off, Origin = "EDHL", Destination = "EDDW" },
            dir, Path.ChangeExtension(json1, null));
        t.True(json2.EndsWith("EDHL-EDDW.json"), json2);
        t.True(File.Exists(txt2), "Textbericht");
        t.True(!File.Exists(json1), "alter Zwischenstand entfernt");
        t.Equal(2, Directory.GetFiles(dir).Length);
    }
    finally
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }
});

t.Test("Logbuch: liest gespeicherte Berichte, neueste zuerst, mit Summen", () =>
{
    var dir = Path.Combine(Path.GetTempPath(), "flarelog-logbook-" + Guid.NewGuid().ToString("N"));
    try
    {
        var t0 = new DateTimeOffset(2026, 11, 14, 7, 30, 0, TimeSpan.Zero);
        FlightReport Rep(DateTimeOffset off, string o, string d, double air, double? rate, bool complete) => new()
        {
            CreatedUtc = off.AddHours(1), Complete = complete, Origin = o, Destination = d, Aircraft = "A20N",
            BlockOffUtc = off, AirTime = TimeSpan.FromMinutes(air), BlockTime = TimeSpan.FromMinutes(air + 15),
            DistanceFlownNm = air * 4, LandingRateFpm = rate, LandingRating = rate is null ? null : "Good",
            Track = { new TrackPoint(off, 43.3, -2.9, 150, 0, 0), new TrackPoint(off.AddMinutes(30), 43.5, -6.0, 400, 120, -700) },
        };
        ReportWriter.Save(Rep(t0.AddDays(-2), "EDDF", "EGLL", 70, -150, true), dir);
        ReportWriter.Save(Rep(t0, "LEBB", "LEAS", 36, -350, true), dir);
        ReportWriter.Save(Rep(t0.AddDays(-1), "EDDH", "EDDH", 20, 0, false), dir);   // 0 fpm = nicht gemessen
        File.WriteAllText(Path.Combine(dir, "fremd.json"), "{\"irgendwas\": 1}");
        File.WriteAllText(Path.Combine(dir, "kaputt.json"), "{ nicht json");

        var list = Logbook.Load(dir);
        t.Equal(3, list.Count);
        t.Equal("LEBB", list[0].Origin);
        t.Equal("EDDH", list[1].Origin);
        t.True(!list[1].Complete, "Teilbericht erkannt");
        t.True(list[1].LandingRateFpm is null && list[1].LandingRating is null, "0 fpm ausgeblendet");
        var tot = Logbook.Totals(list);
        t.Equal(3, tot.Flights);
        t.Equal(126.0, tot.AirMin);
        t.Equal(5, tot.Airports);
        t.Equal(-250.0, tot.AvgLandingRateFpm!.Value);
        t.Equal(3, tot.BlockFlights);

        var one = Logbook.LoadReport(dir, list[0].Id);
        t.True(one is not null && one.Track.Count == 2, "Einzelflug mit Spur");
        t.True(Logbook.LoadReport(dir, "../" + list[0].Id) is null, "Pfad außerhalb abgelehnt");
        t.True(Logbook.LoadReport(dir, null) is null, "ohne Kennung");

        File.Delete(Path.Combine(dir, list[2].Id + ".json"));
        t.Equal(2, Logbook.Load(dir).Count);
        t.True(Logbook.Delete(dir, list[1].Id), "über das Logbuch gelöscht");
        t.True(!File.Exists(Path.Combine(dir, list[1].Id + ".txt")), "Textbericht mit gelöscht");
        t.True(!Logbook.Delete(dir, "../" + list[0].Id), "Löschen außerhalb abgelehnt");
        t.Equal(1, Logbook.Load(dir).Count);
        t.Equal(0, Logbook.Load(Path.Combine(dir, "gibtsnicht")).Count);
    }
    finally
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }
});

t.Test("Kabinenansagen: aktuelles Soundpack gilt nicht als alte Fassung (sonst Dauer-Austausch)", () =>
{
    var asm = typeof(AeroflyAcars.Runtime.CabinAnnouncer).Assembly;
    t.Equal(6, AeroflyAcars.Runtime.CabinAnnouncer.PreviousDefaults.Count);
    foreach (var cue in CabinCues.All)
    {
        using var s = asm.GetManifestResourceStream("Flarelog.Sounds." + cue)!;
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(s));
        t.True(!AeroflyAcars.Runtime.CabinAnnouncer.PreviousDefaults.Contains(hash), cue);
    }
});


t.Test("Landung auf unebener Bahn (LEAS 29: Kuppe, dann Gefälle) wird beim Aufsetzen erkannt", () =>
{
    // Nachgestellt nach AeRodris Testflug LEBB–LEAS: Aufsetzen mit 120 kt, danach steigt die Bahn in Aerofly
    // um 4 ft und fällt dann um 12 ft. Früher galt das Gefälle als „Ausschweben“ – erkannt wurde erst bei 37 kt.
    const string rwyCsv = """
"id","airport_ref","airport_ident","length_ft","width_ft","surface","lighted","closed","le_ident","le_latitude_deg","le_longitude_deg","le_elevation_ft","le_heading_degT","le_displaced_threshold_ft","he_ident","he_latitude_deg","he_longitude_deg","he_elevation_ft","he_heading_degT","he_displaced_threshold_ft"
1,1,"XLEA",10500,150,"ASP",1,0,"36",32.860,-97.0,600,0,,"18",32.889,-97.0,600,180,
""";
    var runways = RunwayDatabase.ParseCsv(new StringReader(rwyCsv));
    var apt = new Airport("XLEA", "Testplatz", "large_airport", 32.875, -97.0, 600, null, "XLEA");
    var tracker = new FlightTracker(null, null, new AirportDatabase(new[] { apt }), runways);
    var announcedAt = new List<int>();
    var announcedRate = new List<double>();
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 13, 8, 9, 0, TimeSpan.Zero);
    double lat = 32.8256, alt = 1300, gs = 125, rolled = 0;   // setzt kurz hinter der Schwelle auf, rollt auf der Bahn aus
    int sec = 0, contactSec = -1;
    tracker.TouchdownDetected += (_, r) => { announcedAt.Add(sec); announcedRate.Add(r); };
    // Bahnoberfläche in Aerofly: 600 ft am Aufsetzpunkt, +4 ft nach 600 m, dann bis 1.800 m auf 592 ft.
    double Surface(double m) => m <= 600 ? 600 + 4 * m / 600 : 604 - 12 * Math.Min(1, (m - 600) / 1200);
    void Step(double vsFpm, double decelKt = 0)
    {
        gs = Math.Max(0, gs - decelKt);
        double moveM = gs * 0.514444;
        lat += gs / 3600.0 / 60.0;
        if (contactSec >= 0) { rolled += moveM; alt = Surface(rolled); }
        else alt = Math.Max(600, alt + vsFpm / 60.0);
        var smp = b.Add(new GpsMessage("T", -97.0, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, gs / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }

    while (alt > 600) Step(-650, decelKt: 0.05);                 // stabiler Endanflug bis zum Aufsetzen
    contactSec = sec;
    gs = 120;
    for (int i = 0; i < 60 && gs > 0; i++) Step(0, decelKt: gs > 60 ? 2.5 : 1.5);   // Bremsen, Reverse
    for (int i = 0; i < 45; i++) Step(0);                          // steht noch auf der Bahn

    t.True(tracker.Touchdown is not null, "Landung erkannt");
    t.Range((tracker.Touchdown!.Value - start.AddSeconds(contactSec)).TotalSeconds, -2, 2, "Aufsetzzeitpunkt (s)");
    t.Range(tracker.TouchdownSample!.GroundSpeedKt, 110, 130, "Groundspeed beim Aufsetzen");
    t.Range(tracker.LandingRateFpm!.Value, -800, -400, "Landerate");
    t.Equal(1, announcedAt.Count);
    t.Range(announcedAt[0] - contactSec, 1, 8, "Ansage s nach dem Aufsetzen");
    t.Range(announcedRate[0], -800, -400, "angesagte Landerate");
    t.False(tracker.IsFinished, "kein Block on, solange das Flugzeug auf der Bahn steht");
});


t.Test("Landerate: zählt das Sinken direkt vor dem Aufsetzen, nicht das vor dem Abfangen", () =>
{
    // A320: -700 fpm im Endanflug, ab 40 ft abgefangen auf rund -150 fpm. Gemeldet werden soll die Sinkrate beim
    // Kontakt – nicht der 2-s-Mittelwert, der noch das steile Sinken vor dem Abfangen enthält (AeRodri: zu hart).
    const string rwyCsv = """
"id","airport_ref","airport_ident","length_ft","width_ft","surface","lighted","closed","le_ident","le_latitude_deg","le_longitude_deg","le_elevation_ft","le_heading_degT","le_displaced_threshold_ft","he_ident","he_latitude_deg","he_longitude_deg","he_elevation_ft","he_heading_degT","he_displaced_threshold_ft"
1,1,"XFLR",10500,150,"ASP",1,0,"36",32.860,-97.0,600,0,,"18",32.889,-97.0,600,180,
""";
    var runways = RunwayDatabase.ParseCsv(new StringReader(rwyCsv));
    var apt = new Airport("XFLR", "Testplatz", "large_airport", 32.875, -97.0, 600, null, "XFLR");
    var tracker = new FlightTracker(null, null, new AirportDatabase(new[] { apt }), runways);
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 16, 8, 0, 0, TimeSpan.Zero);
    double lat = 32.8256, alt = 1300, gs = 130;
    int sec = 0;
    bool onGround = false;
    void Step(double vsFpm, double decelKt = 0)
    {
        gs = Math.Max(0, gs - decelKt);
        lat += gs / 3600.0 / 60.0;
        alt = onGround ? 600 : Math.Max(600, alt + vsFpm / 60.0);
        var smp = b.Add(new GpsMessage("T", -97.0, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, gs / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }
    while (alt > 640) Step(-700);                       // stabiler Endanflug bis 40 ft
    double vs = -700;
    while (alt > 600) { vs = Math.Min(-150, vs + 110); Step(vs); }   // Abfangen: in ~5 s auf -150 fpm
    onGround = true;
    for (int i = 0; i < 60 && gs > 0; i++) Step(0, decelKt: gs > 60 ? 2.5 : 1.5);
    for (int i = 0; i < 40; i++) Step(0);

    t.True(tracker.Touchdown is not null, "Landung erkannt");
    t.Range(tracker.LandingRateFpm!.Value, -280, -100, "Landerate beim Kontakt");
});

t.Test("Kabinenbesatzungen: Namen und Entpacken eines Packs (auch aus Unterordnern)", () =>
{
    t.Equal("United Kingdom", AeroflyAcars.Runtime.SoundPacks.DisplayName("English_UnitedKingdom"));
    t.Equal("New Zealand", AeroflyAcars.Runtime.SoundPacks.DisplayName("English_NewZealand"));
    t.Equal("Hong Kong", AeroflyAcars.Runtime.SoundPacks.DisplayName("English_HongKong"));
    t.Equal("USA", AeroflyAcars.Runtime.SoundPacks.DisplayName("English_USA"));
    t.True(!AeroflyAcars.Runtime.SoundPacks.ValidId("../x"), "Pfad abgelehnt");

    var dir = Path.Combine(Path.GetTempPath(), "flarelog-pack-" + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(dir);
        var zipPath = Path.Combine(dir, "English_Test.zip");
        using (var zip = System.IO.Compression.ZipFile.Open(zipPath, System.IO.Compression.ZipArchiveMode.Create))
        {
            foreach (var cue in CabinCues.All)
                using (var w = new StreamWriter(zip.CreateEntry("English_Test/" + cue.ToLowerInvariant()).Open())) w.Write("RIFF");
            using (var w = new StreamWriter(zip.CreateEntry("__MACOSX/English_Test/._Welcome_Onboard.wav").Open())) w.Write("x");
            using (var w = new StreamWriter(zip.CreateEntry("English_Test/readme.txt").Open())) w.Write("x");
        }
        var target = Path.Combine(dir, "pack");
        t.Equal(CabinCues.All.Count, AeroflyAcars.Runtime.SoundPacks.ExtractPack(zipPath, target));
        foreach (var cue in CabinCues.All) t.True(File.Exists(Path.Combine(target, cue)), cue);
        t.Equal(CabinCues.All.Count, Directory.GetFiles(target).Length);
    }
    finally
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }
});

t.Test("Nach der Landung: langsames Abrollen mit schwankender Geschwindigkeit ist kein neuer Start (LPPT, beta.8)", () =>
{
    // Nachgestellt nach AeRodris Flug LPPR–LPPT: Aufsetzen mit 125 kt, Ausrollen auf ~40 kt, dabei 48 → 43 → 42 kt.
    // Früher: „Neuer Startlauf“, danach „Startabbruch“, Phase blieb TAXI OUT, kein Block on, keine Ansage.
    const string rwyCsv = """
"id","airport_ref","airport_ident","length_ft","width_ft","surface","lighted","closed","le_ident","le_latitude_deg","le_longitude_deg","le_elevation_ft","le_heading_degT","le_displaced_threshold_ft","he_ident","he_latitude_deg","he_longitude_deg","he_elevation_ft","he_heading_degT","he_displaced_threshold_ft"
1,1,"XLPT",10500,150,"ASP",1,0,"36",32.860,-97.0,360,0,,"18",32.889,-97.0,360,180,
""";
    var runways = RunwayDatabase.ParseCsv(new StringReader(rwyCsv));
    var apt = new Airport("XLPT", "Testplatz", "large_airport", 32.875, -97.0, 360, null, "XLPT");
    var tracker = new FlightTracker(null, null, new AirportDatabase(new[] { apt }), runways);
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 16, 20, 0, 0, TimeSpan.Zero);
    double lat = 32.8256, lon = -97.0, alt = 1100, gs = 130;
    int sec = 0;
    bool onGround = false;
    void Step(double vsFpm, double setGs, double dLon = 0)
    {
        gs = setGs;
        lat += gs / 3600.0 / 60.0 * (dLon == 0 ? 1 : 0);
        lon += dLon;
        alt = onGround ? 360 : Math.Max(360, alt + vsFpm / 60.0);
        var smp = b.Add(new GpsMessage("T", lon, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, gs / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }
    while (alt > 400) Step(-700, 130);
    while (alt > 360) Step(-200, 128);
    onGround = true;
    foreach (var v in new double[] { 125, 120, 110, 100, 90, 80, 70, 60, 52, 48, 45, 43, 43, 42, 44, 42, 39, 41, 38, 35, 31, 30, 26, 24, 23, 20, 18, 16, 17, 18 })
        Step(0, v);
    for (int i = 0; i < 40; i++) Step(0, 15, dLon: 0.00008);      // Rollen zur Parkposition (neben der Bahn)
    for (int i = 0; i < 45; i++) Step(0, 0);                         // steht an der Parkposition

    var phases = tracker.Events.Where(e => e.PhaseChange).Select(e => e.Phase).ToList();
    t.True(!phases.Contains(FlightPhase.TakeoffRoll), "kein erfundener Startlauf: " + string.Join(",", phases));
    t.True(!phases.Contains(FlightPhase.TaxiOut), "kein Startabbruch");
    t.Equal(FlightPhase.Arrived, tracker.Phase);
});

t.Test("Startlauf auf ansteigender Bahn: Abheben erst beim Steigen, mit Geschwindigkeit und Pitch beim Abheben", () =>
{
    // LPPR 17, beta.8: Die Höhe stieg im Startlauf um ~35 ft (100–150 fpm). Erkannt wurde „Abheben mit 109 kt,
    // Pitch 1,1°“ – noch auf der Bahn. Rotation tatsächlich bei ~150 kt.
    var tracker = new FlightTracker();
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 16, 19, 30, 0, TimeSpan.Zero);
    double lat = 41.2, alt = 146, gs = 0, pitch = 0;
    int sec = 0;
    void Step(double vsFpm)
    {
        lat += gs / 3600.0 / 60.0;
        alt += vsFpm / 60.0;
        var time = start.AddSeconds(++sec);
        b.Add(new AttitudeMessage("T", 168, pitch, 0), time);
        var smp = b.Add(new GpsMessage("T", -8.68, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 168, gs / Geo.KnotsPerMeterPerSecond), time);
        if (smp is not null) tracker.Add(smp);
    }
    for (int i = 0; i < 10; i++) Step(0);
    for (int i = 0; i < 60; i++) { gs = Math.Min(15, gs + 3); Step(0); }      // Rollen
    while (gs < 150) { gs += 6; Step(130); }                                   // Startlauf, Bahn steigt an
    pitch = 8;
    for (int i = 0; i < 20; i++) { gs += 2; Step(1500); }                      // Rotation und Steigflug
    var liftoff = tracker.Events.FirstOrDefault(e => e.Phase == FlightPhase.Climb && e.PhaseChange);
    t.True(liftoff is not null, "Abheben erkannt");
    t.Range(tracker.LiftoffSpeedKt!.Value, 140, 175, "Geschwindigkeit beim Abheben");
    t.True(liftoff!.Text.Contains("8"), "Pitch beim Abheben im Text: " + liftoff.Text);
});

t.Test("Reiseflug: Stufensinkflug ist kein Sinkflug – erst deutliches Sinken (Langstrecke, beta.10)", () =>
{
    var tracker = new FlightTracker();
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 12, 8, 7, 0, 0, TimeSpan.Zero);
    double lat = -26.0, alt = 37000;
    int sec = 0;
    void Step(double vsFpm)
    {
        lat -= 450 / 3600.0 / 60.0;
        alt += vsFpm / 60.0;
        var smp = b.Add(new GpsMessage("T", 30.0, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 180, 450 / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }
    for (int i = 0; i < 40; i++) Step(0);                 // Reiseflug FL370 (Aufzeichnung im Flug begonnen)
    for (int i = 0; i < 20; i++) Step(-400);              // kleine Korrektur: −130 ft
    for (int i = 0; i < 30; i++) Step(0);
    t.True(!tracker.Events.Any(e => e.PhaseChange && e.Phase == FlightPhase.Descent), "kleine Korrektur ist kein Sinkflug");
    while (alt > 35000) Step(-1000);                      // Stufensinkflug auf FL350
    for (int i = 0; i < 60; i++) Step(0);
    t.True(!tracker.Events.Any(e => e.PhaseChange && e.Phase == FlightPhase.Descent), "Stufensinkflug ist kein Sinkflug");
    t.Equal(FlightPhase.Cruise, tracker.Phase);
    t.True(tracker.Events.Any(e => e.Milestone && (e.Text.Contains("Step descent") || e.Text.Contains("Stufensinkflug"))), "Stufensinkflug im Flight Log");
    var descentStart = start.AddSeconds(sec + 1);
    while (alt > 28000) Step(-2000);                      // eigentlicher Sinkflug
    var d = tracker.Events.FirstOrDefault(e => e.PhaseChange && e.Phase == FlightPhase.Descent);
    t.True(d is not null, "Sinkflug erkannt");
    t.True(Math.Abs((d!.Time - descentStart).TotalSeconds) <= 3, "Sinkflug ab Beginn des Sinkens: " + d.Time.ToString("HH:mm:ss"));
    t.True(d.Text.Contains("35"), "ab FL350: " + d.Text);
});

t.Test("Spur: Zeitsprung teilt die Linie, kein Strich quer über die Karte", () =>
{
    var t0 = new DateTimeOffset(2026, 12, 8, 7, 0, 0, TimeSpan.Zero);
    var list = new List<FlightSample>();
    for (int i = 0; i < 10; i++) list.Add(new FlightSample(t0.AddSeconds(i), -26 - i * 0.002, 30, 37000, 450, 180, 180, 0, 0, 0));
    for (int i = 0; i < 10; i++) list.Add(new FlightSample(t0.AddSeconds(10 + i), -28 - i * 0.002, 32, 37000, 450, 180, 180, 0, 0, 0));
    var segs = TrackSmoothing.Segments(list);
    t.Equal(2, segs.Count);
    t.True(!TrackSmoothing.IsJump(list[0], list[1]), "normaler Abstand ist kein Sprung");
});

t.Test("Magnetischer Kurs: Missweisung aus den Funkfeuern (Ost positiv)", () =>
{
    const string csv = """
"id","filename","ident","name","type","frequency_khz","latitude_deg","longitude_deg","elevation_ft","iso_country","dme_frequency_khz","dme_channel","dme_latitude_deg","dme_longitude_deg","dme_elevation_ft","slaved_variation_deg","magnetic_variation_deg","usageType","power","associated_airport"
1,"x","JSV","Johannesburg","VOR-DME",115200,-26.13,28.24,5500,"ZA",,,,,,,-20.5,"BOTH","HIGH","FAOR"
2,"y","PRT","Pretoria","VOR",114700,-25.75,28.20,4000,"ZA",,,,,,,-20.1,"BOTH","HIGH",
3,"z","FFM","Frankfurt","VOR-DME",114200,50.05,8.64,300,"DE",,,,,,,3.2,"BOTH","HIGH","EDDF"
""";
    var mv = AeroflyAcars.Core.Airports.MagneticVariation.Parse(new StringReader(csv));
    t.Equal(3, mv.Count);
    var v = mv.At(-26.0, 28.2)!.Value;
    t.Range(v, -20.6, -20.0, "Variation Johannesburg");
    t.Equal(143.0, Math.Round(AeroflyAcars.Core.Airports.MagneticVariation.ToMagnetic(123, -20)));
    t.Equal(357.0, Math.Round(AeroflyAcars.Core.Airports.MagneticVariation.ToMagnetic(0, 3)));
    t.True(mv.At(-40.0, 80.0) is null, "mitten im Indischen Ozean: keine Variation");
});

t.Test("Kabinenbesatzung: wird in den Sound-Ordner kopiert, fehlende Ansagen kommen vom Standard-Pack", () =>
{
    var dir = Path.Combine(Path.GetTempPath(), "flarelog-apply-" + Guid.NewGuid().ToString("N"));
    try
    {
        var pack = Path.Combine(dir, "Packs", "English_Test");
        var sounds = Path.Combine(dir, "Sounds");
        Directory.CreateDirectory(pack);
        Directory.CreateDirectory(sounds);
        // Pack mit sechs von sieben Ansagen; im Sound-Ordner liegt eine eigene Datei, die ersetzt werden soll.
        foreach (var cue in CabinCues.All.Skip(1)) File.WriteAllText(Path.Combine(pack, cue), "PACK " + cue);
        File.WriteAllText(Path.Combine(sounds, CabinCues.All[1]), "EIGENE");
        int n = AeroflyAcars.Runtime.CabinAnnouncer.ApplyPack(pack, sounds);
        t.Equal(CabinCues.All.Count - 1, n);
        foreach (var cue in CabinCues.All.Skip(1)) t.Equal("PACK " + cue, File.ReadAllText(Path.Combine(sounds, cue)));
        t.True(new FileInfo(Path.Combine(sounds, CabinCues.All[0])).Length > 1000, "fehlende Ansage aus dem Standard-Pack");
        t.Equal(CabinCues.All.Count, Directory.GetFiles(sounds).Length);   // keine .tmp-Reste
        t.Equal(CabinCues.All.Count - 1, Directory.GetFiles(pack).Length); // Archiv unverändert
    }
    finally
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }
});

t.Test("Anflug unterteilt: Initial approach bei FL100, Approach bei 5.000 ft über Platz", () =>
{
    var tracker = new FlightTracker();
    var b = new SampleBuilder();
    var start = new DateTimeOffset(2026, 11, 16, 9, 0, 0, TimeSpan.Zero);
    double lat = 50.0, alt = 12000;
    int sec = 0;
    void Step(double vsFpm)
    {
        lat += 250 / 3600.0 / 60.0;
        alt += vsFpm / 60.0;
        var smp = b.Add(new GpsMessage("T", 8.0, lat, Math.Round(alt / Geo.FeetPerMeter, 1), 0, 250 / Geo.KnotsPerMeterPerSecond),
            start.AddSeconds(++sec));
        if (smp is not null) tracker.Add(smp);
    }
    for (int i = 0; i < 30; i++) Step(0);            // Reiseflug (Aufzeichnung im Flug begonnen)
    while (alt > 2500) Step(-1500);                 // Sinkflug
    var ms = tracker.Events.Where(e => e.Milestone).ToList();
    t.Equal(2, ms.Count);
    t.True(ms[0].Text.Contains("FL100"), "zuerst FL100: " + ms[0].Text);
    t.True(ms[1].Text.Contains("5"), "dann 5.000 ft: " + ms[1].Text);
    t.True(ms[0].Time < ms[1].Time, "Reihenfolge");
});

t.Test("Rollspur: Treppenstufen durch grob gerundete Positionen werden geglättet", () =>
{
    // Rollen mit 15 kt auf Kurs 30°, Position wie bei Aerofly auf 4 Nachkommastellen gerundet.
    var samples = new List<FlightSample>();
    var start = new DateTimeOffset(2026, 11, 13, 7, 31, 0, TimeSpan.Zero);
    double lat0 = 43.3010, lon0 = -2.9100, ms = 15 * 0.514444;
    double cos = Math.Cos(lat0 * Math.PI / 180);
    var exact = new List<(double Lat, double Lon)>();
    for (int i = 0; i < 120; i++)
    {
        double north = ms * i * Math.Cos(30 * Math.PI / 180), east = ms * i * Math.Sin(30 * Math.PI / 180);
        double lat = lat0 + north / 111_120.0, lon = lon0 + east / (111_120.0 * cos);
        exact.Add((lat, lon));
        samples.Add(new FlightSample(start.AddSeconds(i), Math.Round(lat, 4), Math.Round(lon, 4), 150, 15, 30, 30, 0, 0, 0));
    }
    double MaxOffM(IReadOnlyList<(double Lat, double Lon)> pts)
    {
        double max = 0;
        for (int i = 10; i < pts.Count - 10; i++)   // Ränder ohne volles Fenster auslassen
        {
            double dn = (pts[i].Lat - lat0) * 111_120.0, de = (pts[i].Lon - lon0) * 111_120.0 * cos;
            // Abstand von der Geraden durch den Startpunkt mit Kurs 30°
            double off = Math.Abs(dn * Math.Sin(30 * Math.PI / 180) - de * Math.Cos(30 * Math.PI / 180));
            max = Math.Max(max, off);
        }
        return max;
    }
    var raw = samples.Select(x => (x.Latitude, x.Longitude)).ToList();
    var smooth = TrackSmoothing.ForDisplay(samples);
    double rawOff = MaxOffM(raw), smoothOff = MaxOffM(smooth);
    t.True(rawOff > 3, $"Rohspur zackig ({rawOff:F1} m)");
    t.True(smoothOff < rawOff / 2, $"geglättet deutlich ruhiger ({smoothOff:F1} m statt {rawOff:F1} m)");

    // In der Luft bleibt jeder Punkt unverändert.
    var air = new List<FlightSample> { new(start, 43.3, -2.9, 3000, 200, 0, 0, 0, 0, 0), new(start.AddSeconds(1), 43.31, -2.9, 3000, 200, 0, 0, 0, 0, 0) };
    t.Equal(43.31, TrackSmoothing.ForDisplay(air)[1].Lat);
});

t.Test("Flugbetrieb: der saubere Testflug hat keine Abweichungen", () =>
{
    var tracker = Fly(null);
    var a = FlightAnalysis.Analyze(tracker);
    t.True(a.OpsEvents is not null, "Auswertung nach der Landung vorhanden");
    t.Equal("", string.Join(" | ", a.OpsEvents!.Select(e => e.Text)));
    t.Equal(FlightOps.Grade(Array.Empty<OpsEvent>()), a.OpsGrade);
    t.True(a.RunwayLanding is null, "ohne Bahndaten keine Bahnskizze");
});

t.Test("Bahnskizze: Aufsetzpunkt, Mittellinie, Schwellenhöhe und Restbahn einer normalen Landung", () =>
{
    var sim = new LandingSim(displacedFt: 0);
    sim.Approach(startAlongM: -6400);
    var a = sim.Analyze();
    var r = a.RunwayLanding;
    t.True(r is not null, "Bahn erkannt");
    t.Equal("36", r!.Runway);
    t.Near(sim.ContactAlongM, r.TouchdownM, 80);
    t.Range(r.TouchdownM, 250, 900, "Aufsetzpunkt in der Aufsetzzone");
    t.Near(0, r.CenterlineOffsetM, 2);
    t.Range(r.ThresholdHeightFt ?? -1, 30, 80, "Überflughöhe der Schwelle");
    t.Equal(900.0, r.TouchdownZoneM);
    t.True(r.RemainingM is > 1500 and < 3500, "Restbahn");
    t.True(r.Path.Count > 10 && r.Path.Any(p => p[2] == 1) && r.Path.Any(p => p[2] == 0), "Verlauf mit Luft- und Bodenteil");
    // Gespeichertes Anflugprofil für das Logbuch: ab Beginn des Endanflugs (≈ 3,5 NM) bis zum Aufsetzen
    t.True(r.Profile.Count > 20, "Anflugprofil gespeichert");
    t.Range(r.Profile[0][0], 3.2, 3.6, "Profil beginnt beim Endanflug");
    t.Range(r.Profile[0][1], 1100, 1200, "Höhe über der Schwelle am Anfang");
    t.Range(r.Profile[^1][1], 0, 15, "Profil endet am Aufsetzpunkt");
    t.True(r.Profile.Zip(r.Profile.Skip(1)).All(pr => pr.Second[0] < pr.First[0]), "Entfernung nimmt ab");
    t.Equal("", string.Join(" | ", a.OpsEvents!.Select(e => e.Text)));
});

t.Test("Bahnskizze: lange Landung neben der Mittellinie, versetzte Schwelle", () =>
{
    var sim = new LandingSim(displacedFt: 1000, offsetM: 18);
    sim.Approach(startAlongM: -5300);
    var a = sim.Analyze();
    var r = a.RunwayLanding!;
    t.Near(305, r.DisplacedM, 2);
    t.Near(sim.ContactAlongM - 305, r.TouchdownM, 80);
    t.Near(18, r.CenterlineOffsetM, 2);   // rechts der Mittellinie (in Landerichtung)
    var codes = a.OpsEvents!.Select(e => e.Code + e.Level).OrderBy(c => c).ToList();
    t.Equal("centerline1,long1", string.Join(",", codes));
    t.Equal(FlightOps.Grade(new[] { new OpsEvent("x", 1, "") }), a.OpsGrade);
});

t.Test("Flugbetrieb: hohe Sinkrate unter 1.000 ft und Querneigung unter 500 ft", () =>
{
    var sim = new LandingSim(displacedFt: 0);
    sim.Approach(startAlongM: -5800, steepBetweenFt: (900, 600), rollBetweenFt: (400, 250), rollDeg: 22);
    var a = sim.Analyze();
    var codes = a.OpsEvents!.Select(e => e.Code + e.Level).OrderBy(c => c).ToList();
    t.True(codes.Contains("sink1"), "Sinkrate: " + string.Join(",", codes));
    t.True(codes.Contains("unstable1"), "nicht stabilisiert: " + string.Join(",", codes));
    t.False(codes.Any(c => c.StartsWith("bank")), "22° sind keine starke Querneigung");
});

t.Test("Flugbetrieb: Kurven im Tiefflug lange vor dem Endanflug zählen nicht als instabiler Anflug", () =>
{
    var sim = new LandingSim(displacedFt: 0);
    sim.LowLevelBeforeApproach(heightFt: 400, bankSeconds: 30, straightSeconds: 100, rollDeg: 25);
    var a = sim.Analyze();
    t.True(a.RunwayLanding is not null, "Landung auf der Bahn");
    t.Equal("", string.Join(" | ", a.OpsEvents!.Select(e => e.Text)));
});

t.Test("Bahnskizze: unplausibel spät erkanntes Aufsetzen ergibt keine Bahnauswertung", () =>
{
    // Wie ein früher Bericht (LEBB–LEAS, 13.11.): Bodenkontakt bei 120 kt, erkannt erst bei 31 kt.
    var t0 = new DateTimeOffset(2026, 11, 13, 8, 10, 0, TimeSpan.Zero);
    FlightSample S(int sec, double gs) => new(t0.AddSeconds(sec), 43.56, -6.03, 420, gs, 289, 289, 0, 0, 0);
    var late = new List<FlightSample>();
    for (int i = 0; i <= 30; i++) late.Add(S(i, i < 12 ? 120 : Math.Max(31, 120 - (i - 12) * 5)));
    t.False(FlightOps.TouchdownPlausible(late, 30), "bei 31 kt statt 120 kt erkannt");
    var normal = new List<FlightSample>();
    for (int i = 0; i <= 30; i++) normal.Add(S(i, 132 - i * 0.3));   // Anflug mit leichtem Fahrtabbau
    t.True(FlightOps.TouchdownPlausible(normal, 30), "normales Aufsetzen");
    var slowGa = new List<FlightSample>();
    for (int i = 0; i <= 30; i++) slowGa.Add(S(i, 70 - i * 0.5));    // C172: 70 → 55 kt im Flare
    t.True(FlightOps.TouchdownPlausible(slowGa, 30), "langsames Abfangen einer Cessna");
});

t.Test("Flugbetrieb: starke Querneigung im Flug", () =>
{
    var sim = new LandingSim(displacedFt: 0);
    sim.Cruise(seconds: 20, rollDeg: 50, endAlongM: -6400);
    sim.Approach(startAlongM: -6400);
    var a = sim.Analyze();
    var bank = a.OpsEvents!.Single(e => e.Code == "bank");
    t.Equal(2, bank.Level);
});

t.Test("Bahnskizze und Flugbetrieb überstehen Speichern und Laden des Berichts", () =>
{
    var sim = new LandingSim(displacedFt: 1000, offsetM: 18);
    sim.Approach(startAlongM: -5300);
    var report = FlightReportBuilder.Build(sim.Tracker, DateTimeOffset.UnixEpoch, runways: sim.Runways);
    var back = System.Text.Json.JsonSerializer.Deserialize<FlightReport>(ReportWriter.ToJson(report), ReportWriter.JsonOptions)!;
    t.Equal(report.Analysis!.RunwayLanding!.TouchdownM, back.Analysis!.RunwayLanding!.TouchdownM);
    t.Equal(report.Analysis.OpsEvents!.Count, back.Analysis.OpsEvents!.Count);
    t.Equal(report.Analysis.OpsGrade, back.Analysis.OpsGrade);
    var text = ReportWriter.ToText(report);
    t.True(text.Contains("36") && text.Contains(report.Analysis.OpsGrade!), "Textbericht enthält Bahn und Bewertung");
});

return t.Summary();

static FlightTracker Fly(FlightPlan? plan) => FlyWith(plan, null, null, out _);

static FlightTracker FlyWith(FlightPlan? plan, double? destElevation, Action<FlightSample, double>? onTouchdown,
    out List<DateTimeOffset> announcedAt, IAirportLookup? airports = null, string? pauseInStage = null, int pauseSeconds = 0)
{
    var tracker = new FlightTracker(plan, destElevation, airports);
    var times = new List<DateTimeOffset>();
    DateTimeOffset now = default;
    tracker.TouchdownDetected += (s, r) => { times.Add(now); onTouchdown?.Invoke(s, r); };
    announcedAt = times;
    var builder = new SampleBuilder();
    var start = new DateTimeOffset(2026, 10, 24, 10, 0, 0, TimeSpan.Zero);
    var frames = ScriptedFlight.Generate();
    // Optional: Pause mitten in einer Flugphase – Aerofly sendet dann immer wieder dasselbe Paket.
    int pauseAt = pauseInStage is null ? -1 : frames.ToList().FindIndex(f => f.Stage == pauseInStage) + 20;
    var shift = TimeSpan.Zero;
    for (int i = 0; i < frames.Count; i++)
    {
        var f = frames[i];
        var time = start + f.Offset + shift;
        now = time;
        builder.Add(f.Attitude, time);
        var sample = builder.Add(f.Gps, time);
        if (sample is not null) tracker.Add(sample);

        if (i == pauseAt)
        {
            for (int p = 1; p <= pauseSeconds; p++)
            {
                now = time.AddSeconds(p);
                builder.Add(f.Attitude, now);
                var frozen = builder.Add(f.Gps, now);
                if (frozen is not null) tracker.Add(frozen);
            }
            shift += TimeSpan.FromSeconds(pauseSeconds);
        }
    }
    return tracker;
}

internal sealed class TestRunner
{
    private int _passed;
    private readonly List<string> _failed = new();

    public void Test(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine($"  OK    {name}");
        }
        catch (Exception ex)
        {
            _failed.Add(name);
            Console.WriteLine($"  FEHLER {name}: {ex.Message}");
        }
    }

    public int Summary()
    {
        Console.WriteLine();
        Console.WriteLine(_failed.Count == 0
            ? $"Alle {_passed} Tests bestanden."
            : $"{_failed.Count} von {_passed + _failed.Count} Tests fehlgeschlagen.");
        return _failed.Count == 0 ? 0 : 1;
    }

    public void Fail(string message) => throw new Exception(message);
    public void True(bool? condition, string what) { if (condition != true) Fail($"erwartet wahr: {what}"); }
    public void False(bool condition, string what) { if (condition) Fail($"erwartet falsch: {what}"); }

    public void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) Fail($"erwartet {expected}, war {actual}");
    }

    public void Near(double expected, double actual, double tolerance)
    {
        if (Math.Abs(expected - actual) > tolerance) Fail($"erwartet {expected} ± {tolerance}, war {actual}");
    }

    public void Range(double value, double min, double max, string what)
    {
        if (value < min || value > max) Fail($"{what}: {value:F1} liegt nicht zwischen {min} und {max}");
    }

    public T Is<T>(object? value) where T : class =>
        value as T ?? throw new Exception($"erwartet {typeof(T).Name}, war {value?.GetType().Name ?? "null"}");
}

/// <summary>
/// Kleine Landesimulation für die Flugbetriebs-Tests: Bahn 36 (Süd → Nord, 4,1 km, 150 ft breit, 600 ft hoch),
/// Anflug mit 130 kt auf dem 3°-Gleitpfad, Abfangen ab 15 ft, Ausrollen und Rollen. Positionen als Meter ab Bahnanfang.
/// </summary>
internal sealed class LandingSim
{
    private const double RwyLat = 32.860, Lon = -97.0, Floor = 605;   // Bezugspunkt 5 ft über der Bahn
    private const double MPerDegLat = 6371008.8 * Math.PI / 180;
    private readonly SampleBuilder _b = new();
    private readonly DateTimeOffset _start = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
    private readonly double _offsetDeg;
    private int _sec;
    private double _along, _alt, _gs = 130;

    public FlightTracker Tracker { get; }
    public RunwayDatabase Runways { get; }
    public double ContactAlongM { get; private set; }

    public LandingSim(double displacedFt, double offsetM = 0)
    {
        var csv = "\"id\",\"airport_ref\",\"airport_ident\",\"length_ft\",\"width_ft\",\"surface\",\"lighted\",\"closed\",\"le_ident\",\"le_latitude_deg\",\"le_longitude_deg\",\"le_elevation_ft\",\"le_heading_degT\",\"le_displaced_threshold_ft\",\"he_ident\",\"he_latitude_deg\",\"he_longitude_deg\",\"he_elevation_ft\",\"he_heading_degT\",\"he_displaced_threshold_ft\"\n" +
                  "1,1,\"XOPS\",13500,150,\"CON\",1,0,\"36\",32.860,-97.0,600,0," + (displacedFt > 0 ? displacedFt.ToString(System.Globalization.CultureInfo.InvariantCulture) : "") +
                  ",\"18\",32.897,-97.0,600,180,\n";
        Runways = RunwayDatabase.ParseCsv(new StringReader(csv));
        var apt = new Airport("XOPS", "Testplatz", "large_airport", 32.88, -97.0, 607, null, "XOPS");
        Tracker = new FlightTracker(null, null, new AirportDatabase(new[] { apt }), Runways);
        _offsetDeg = offsetM / (MPerDegLat * Math.Cos(32.88 * Math.PI / 180));
    }

    public FlightAnalysis Analyze() => FlightAnalysis.Analyze(Tracker, Runways);

    private void Step(double vsFpm, double rollDeg = 0, double decelKt = 0)
    {
        _gs = Math.Max(0, _gs - decelKt);
        _along += _gs * Geo.MetersPerNm / 3600;
        _alt = Math.Max(Floor, _alt + vsFpm / 60);
        var now = _start.AddSeconds(++_sec);
        _b.Add(new AttitudeMessage("T", 0, vsFpm < -300 ? -2 : 2, rollDeg), now);
        var smp = _b.Add(new GpsMessage("T", Lon + _offsetDeg, RwyLat + _along / MPerDegLat, Math.Round(_alt / Geo.FeetPerMeter, 1), 0,
            _gs / Geo.KnotsPerMeterPerSecond), now);
        if (smp is not null) Tracker.Add(smp);
    }

    private double Height => _alt - Floor;

    /// <summary>Geradeausflug auf 1.150 ft (über dem Endanflugfenster), optional mit Querneigung; endet bei <paramref name="endAlongM"/>.</summary>
    public void Cruise(int seconds, double rollDeg, double endAlongM)
    {
        const int straight = 40;
        _along = endAlongM - (seconds + straight) * _gs * Geo.MetersPerNm / 3600;
        _alt = Floor + 1150;
        for (int i = 0; i < seconds; i++) Step(0, rollDeg);
        for (int i = 0; i < straight; i++) Step(0);
    }

    /// <summary>Endanflug ab 1.150 ft, Abfangen, Aufsetzen, Ausrollen und Rollen.</summary>
    public void Approach(double startAlongM, (double Top, double Bottom)? steepBetweenFt = null,
        (double Top, double Bottom)? rollBetweenFt = null, double rollDeg = 0)
    {
        if (_sec == 0) { _along = startAlongM; _alt = Floor + 1150; }
        Step(-690);
        while (Height > 15)
        {
            double vs = steepBetweenFt is { } st && Height <= st.Top && Height >= st.Bottom ? -1400 : -690;
            double roll = rollBetweenFt is { } rb && Height <= rb.Top && Height >= rb.Bottom ? rollDeg : 0;
            Step(vs, roll);
        }
        while (Height > 0.01) Step(-200);
        ContactAlongM = _along;
        Rollout();
    }

    /// <summary>Tiefflug auf konstanter Höhe mit Kurve, lange geradeaus, dann Sinkflug zur Bahn.</summary>
    public void LowLevelBeforeApproach(double heightFt, int bankSeconds, int straightSeconds, double rollDeg)
    {
        _gs = 100;
        double sinkSec = heightFt / 500 * 60;
        double needed = (bankSeconds + straightSeconds + sinkSec + 5) * _gs * Geo.MetersPerNm / 3600;
        _along = 400 - needed;
        _alt = Floor + heightFt;
        Step(0);
        for (int i = 0; i < bankSeconds; i++) Step(0, rollDeg);
        for (int i = 0; i < straightSeconds; i++) Step(0);
        while (Height > 15) Step(-500);
        while (Height > 0.01) Step(-200);
        ContactAlongM = _along;
        Rollout();
    }

    private void Rollout()
    {
        for (int i = 0; i < 80 && _gs > 15; i++) Step(0, 0, decelKt: 3);
        for (int i = 0; i < 40; i++) Step(0);
        for (int i = 0; i < 20; i++) Step(0, 0, decelKt: 2);
        for (int i = 0; i < 30; i++) Step(0);
    }
}
