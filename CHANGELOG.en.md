# Changes

## 0.9.0-beta.15 – 3D view, approach in the logbook, share image

- **3D view in the logbook:** With "3D" at the top right of the map, the flight path floats at its altitude above the
  ground – with thin lines down to the ground, so climb, cruise and descent are visible at a glance. Right mouse
  button: rotate and tilt, mouse wheel: zoom. **Satellite** (on by default) puts satellite imagery under the flight
  (EOxCloudless, Sentinel-2), **Terrain** shows mountains and valleys in relief (elevation data: AWS Open Data). Height
  can be exaggerated (×1, ×3, ×10) – Flarelog picks the level to suit the route, because a long flight looks almost
  flat at true scale. Works with all flights, including older ones. Needs an internet connection.
- **Approach in the logbook:** The side view of the final approach (green track against the 3° path) is stored when
  you land and appears in the logbook and the landing panel above the runway sketch – so you can compare approaches.
  Applies to flights from this version on.
- **Share image:** In the logbook, "Share image" creates a picture of the flight – route, landing rate, rating, times,
  flight operations, approach and runway sketch – and saves it to `Documents/Flarelog/Images` (and, where possible, to
  the clipboard for pasting straight into the forum).

## 0.9.0-beta.14 – Glide path on approach

- **Glide path display:** From 5 NM before the runway, a side view of the approach appears at the top right of the
  map: runway, 3° glide path (grey dashed, with a tolerance band), the track flown so far in green and your aircraft
  as a white triangle, tilted like the current descent angle. The top right shows "on the path" or how many feet high
  or low (green, amber, red like an ILS), below that target and actual height and the sink rate that holds the path at
  the current groundspeed. Works on every runway with coordinates – no ILS needed, ideal for VFR. Flarelog detects
  the runway itself (roughly on the extended centreline and in landing direction). Heights refer to the threshold
  elevation from OurAirports.
- **"Stop announcement" now works on Windows:** Previously the stop had to wait until the running announcement had
  finished – another announcement button only took effect afterwards too, and closing the window during an
  announcement could briefly show "Not responding". Now "Stop announcement" stops immediately, and another button
  starts the new announcement right away.

## 0.9.0-beta.13 – Flight operations check, runway landing, announcements on demand

> **Important – cabin announcements no longer play automatically.** From this version on, Flarelog does not play any
> announcement by itself. Like the PA panel in the cockpit, you pick the announcement yourself: **"Announcements"
> button at the bottom left of the map** → click the announcement (also "Stop announcement" there). If you want the
> announcements automatic as before: **Settings → Cabin announcements** → choose "Automatic" for each announcement.
> Each of the seven announcements can also be set to "Off" – e.g. for the Ju 52 or a Cessna.

- **Flight operations check:** After landing, Flarelog checks the flight the way airline flight data monitoring does
  and shows a rating in words ("clean", "minor deviations", "significant deviations") with the individual items: bank
  angle above 30° or 45°, sink rate above 1,000 ft/min below 1,000 ft, approach not stabilised below 500 ft (bank above
  15° or off the runway heading), hard landing, bounce, long or short landing, touchdown off the centreline and taxiing
  above 30 kt. A deviation only counts if it lasts a few seconds – single spikes do not. Only what Aerofly actually
  sends is checked; speed limits (e.g. 250 kt below FL100) are left out on purpose, because Aerofly only provides
  groundspeed.
- **Runway landing:** A sketch of the runway shows the approach, touchdown point and rollout, together with the
  touchdown distance past the threshold (displaced thresholds included), centreline offset, threshold crossing height
  and runway left from 30 kt. Runway data from OurAirports; checked against real Aerofly flights (centreline offset
  usually 1–3 m).
- Both appear in the landing panel, the logbook and the text report. Older reports stay unchanged.
- **Low-level sightseeing flights:** The flight log kept switching between "Final approach started" and "Climb from …"
  on gentle ups and downs. It now only switches after at least 300 ft of altitude change; time and altitude in the log
  count from the highest or lowest point.
- **Windows: full screen.** The window can be fully maximised again (the 1600 × 1000 limit is gone) and always starts
  as a normal window.

## 0.9.0-beta.12 – One sound folder, smoother map

- **One folder for announcements:** Flarelog now plays only from `Documents/Flarelog/Sounds`. Picking a cabin crew
  copies its seven announcements there (replacing the files in the folder, including your own). `Sounds/Packs` is
  just the archive of downloaded crews. "Default" or "Restore defaults" copies the built-in announcements back. A crew
  you had already picked is carried over once on first start. Suggested by AeRodri – one place to read, one place to
  write, fewer iCloud headaches.
- **Smoother map:** Instead of sending the whole track every second, only new points are sent; the full track comes
  every 30 s (every 5 s on the ground) and after a jump. The aircraft symbol is only rotated instead of rebuilt, the
  map follows more calmly, and requests no longer overtake each other. The map stays smooth on long flights.

## 0.9.0-beta.11 – Step flights, magnetic heading, track after time skip, Mac window

- **Step descent instead of descent:** in cruise, even a small deviation downwards triggered "Descent started" and
  the cabin announcement – on long-haul flights in the middle of the ocean. Now only a clear descent (up to 4,000 ft
  below cruise) or being near the destination counts as the descent; smaller changes appear as "Step descent from
  FL370 to FL350" in the flight log. The descent starts in the log where the sinking really began.
- **Magnetic heading:** display and flight log ("Takeoff roll, heading …") show the magnetic heading as in the
  cockpit. The variation comes from the OurAirports navaid list; far from any navaid the true heading stays, labelled
  "Heading (T)".
- **Track after time skip:** if the aircraft jumps (time skip, slew), the green line starts anew – no more connecting
  lines across the map. Also in the logbook.
- **Mac: fixed window size** (1200 × 750, no resizing) and a **dark title bar** matching the app
- **Aircraft symbol** on the map with a rounded nose and engines

## 0.9.0-beta.10 – Setup check and support package

- **Setup check:** if no data arrives from Aerofly after starting, Flarelog shows step by step where to turn on
  "Broadcast flight info to IP address" in Aerofly – with a display of whether Aerofly is running and whether data is
  arriving. Closes by itself once everything works; later under Settings → "Check setup".
- **Report name:** a flight whose destination was unknown at taxi-out kept the name "EDHL-XXXX". It now gets the
  correct name (EDHL-EDDW) once the destination is known.
- **Support package:** Settings → "Save support package" puts the log, the settings (without API key) and the last
  three flight reports into a ZIP file in Documents/Flarelog/Support – to attach when you have a question.

## 0.9.0-beta.9 – Fixes from the beta.8 test report

- **No invented phases after landing:** slow taxiing off the runway with a fluctuating speed (48 → 43 → 42 kt) was
  taken as a "new takeoff roll" and then a "rejected takeoff" – the phase stayed TAXI OUT, and block on, the
  after-landing announcement and automatic finish never came. A new takeoff now needs a clear acceleration (at least
  15 kt above the speed after rollout).
- **No data loss with manual start:** after "Start" the flight counts as running immediately – also at the gate, also
  after "New flight" and after restarting Flarelog. Closing asks, the report is saved, and "Finish" is available.
- **Mac: window size strictly limited** to 1150 × 700 up to 1440 × 900 points, opening at 1200 × 750. The green
  button no longer switches to full screen (where the limits did not apply), it only zooms up to the maximum.
- **Liftoff detected correctly:** on runways that rise (LPPR 17) the takeoff roll was taken as liftoff. Liftoff now
  needs a clear climb; speed and pitch are taken from the moment of liftoff.
- **Touchdown groundspeed** from the moment of contact, not from the already decelerated sample after it
- **Final approach** shown with height above the airport ("3,000 ft above airport") instead of above sea level
- **Sim rate:** no false "1.5×" at normal speed anymore (averaged over 10 s, reported only from almost 2×)
- **Pause** is detected faster (2 instead of 3 s); the time in the flight log already was the time of the pause
- **Cabin announcements:** volume slider; "Test announcement" plays the short pushback announcement; choosing a
  cabin crew no longer plays anything, it only confirms; explains where the announcements are read from
- **Logbook search** reacts reliably and shows "x of y flights"
- Settings: "Flight recording" now comes after the landing callout

## 0.9.0-beta.8 – Logbook, AeRodri's open points, report folder, window position

- **16 new cabin crews by AeRodri (RealFlightOps):** Australia, Canada, Hong Kong, India, Ireland, Japan, Kenya,
  New Zealand, Nigeria, Philippines, Singapore, South Africa, Spain, Tanzania, United Kingdom and USA – all recorded and
  produced by AeRodri himself. Settings → Cabin announcements → Cabin crew; Flarelog downloads the chosen crew once
  (about 30 MB each). Thank you, AeRodri!
- **Landing callout with sign:** "Touchdown with minus 356 feet per minute"
- **More accurate landing rate:** it now uses the sink rate in the last second before touchdown. Before, the least
  favourable of several values counted, including a 2-second average that still contained the sink before the flare –
  landings looked harder than they were.
- **Start the flight with a button:** Settings → Flight recording → "Start recording only with Start". Recording – and
  the welcome announcement – then begin only when you click Start in the flight log.
- **Finish the flight manually:** turn off "Finish the flight automatically at block on" – the flight stays open and the
  taxi track keeps being drawn until you click "Finish". Automatic stays the default.
- **Approach subdivided:** "Initial approach" passing FL100, "Approach" at 5,000 ft above the airport, "Final approach"
  from 3,000 ft
- **Window size limited** to at most 1600 × 1000 so the layout stays intact

- **Logbook:** new icon in the left bar. Shows all your flights from the report folder with date, route, aircraft,
  air time, distance and landing rate – plus totals (flights, air and block time, distance, airports, avg. landing
  rate) and a search. A click opens the flight with its track on the map, all data and the flight log. No airline
  or account needed. Test flights can be deleted right in the logbook. Idea by AeRodri.
- **Choose your report folder:** Settings → Flight reports: enter a path, "Apply" – existing reports can move
  along. "Default" goes back to `Documents/Flarelog/Flights`. Requested by ApfelFlieger.
- **Window position:** Flarelog opens where it was last (Windows and Mac). If that spot is no longer on any screen, it
  opens centred. Requested by ApfelFlieger.
- **Mac menu tidied up:** Copy and Paste are in the "Edit" menu, "Quit Flarelog" is the last line of the app menu –
  like other Mac apps. Requested by ApfelFlieger.
- **Own confirmation dialogs:** questions like "Delete flight?" or "Stop recording?" now appear in the Flarelog
  style with clear buttons (e.g. "Delete"/"Cancel") instead of the system box saying "localhost:8080 says"

## 0.9.0-beta.7 – Safer quitting, automatic backup, tidier settings

- **New soundpack 1.1 by AeRodri:** cleaner recordings, balanced volume, sound effects and boarding ambience in
  the welcome. Unchanged old announcements in the sound folder are replaced automatically; your own files stay.
- **Mac: "No" when quitting now really cancels.** Previously Flarelog quit anyway and the flight was lost. You are
  asked on the red button and on Cmd+Q; "Yes" saves the flight so far as a partial report.
- **Automatic backup:** a flight in progress is saved every minute – after a crash or power cut at most the last
  minute is missing. The final report replaces the backup.
- **Report folder is now called "Flights"** (previously "Fluege"); existing reports move automatically
- **Visible sound folder:** the announcements are in `Documents/Flarelog/Sounds` and can be replaced with your own
  there; "Restore defaults" brings back the originals
- **Discard SimBrief plan** with a button; without "Load automatically on start" Flarelog starts without a plan
- **Settings reordered:** language, SimBrief, time and weather, cabin announcements, landing callout, flight reports,
  Aerofly and about
- Left bar tidied up: no logo and no folder icon anymore (report folder is in the settings), selection highlighted instantly
- Waypoint tag appears above the waypoint, no longer under the mouse pointer
- Recording started in flight: air time and distance from the start of recording; no more empty partial reports
- Mac: window opens at a size that fits every MacBook; full version number (with "beta")
- **Mac (Apple Silicon):** the first launch after a longer break could fail with "quit unexpectedly". The window
  library is now shipped signed inside Flarelog.app instead of being unpacked at every launch.

## 0.9.0-beta.6 – Mac app with its own window, cabin announcements, feedback from the Mac test

- **Standalone Mac app:** on the Mac, Flarelog opens its own program window with a Dock icon – no browser needed
  anymore. Features, detection, reports and settings stay the same.
- Closing the window during a flight asks first and saves the flight so far as a partial report
- External links (update, PIREP on the VA website, map sources) open in your normal browser
- If the window can't be opened, Flarelog starts in the browser as before (note in `~/Library/Logs/Flarelog/Flarelog.log`)
- **Cabin announcements:** welcome at the gate, pushback and safety briefing, climb (passing FL100), cruise altitude, descent and
  after landing – automatically matched to the flight phase, each announcement once per flight. Soundpack by AeRodri.
- Settings → Cabin announcements: on/off, "Test announcement", "Own announcements …" (WAV files with the same name in
  `Documents/Flarelog/Sounds` replace the built-in ones)
- **What's new:** after an update Flarelog shows the changes once; later via Settings → About → "What's new?"
- **Touchdown detected right away, also on uneven runways:** if the runway dropped away after the touchdown point
  (e.g. LEAS 29), Flarelog took it for floating and only detected the landing during the rollout – with a wrong
  landing rate, ground speed and rollout distance, and the callout 10–15 s late. Now the actual touchdown counts and
  the callout comes after a few seconds.
- **Standing on the runway is no longer block on:** recording continues until you stop at the parking position
- **Smoother taxi track:** Aerofly reports the position only to about 10 m; on the ground the line is now smoothed
- **Clearer interface:** every icon on the left opens its own view instead of a window over the map; the flight log
  stays visible. Making the window smaller no longer covers the flight log.
- **Settings in one place:** time and weather for Aerofly are now in the settings
- **Discreet update notice:** a red dot on the gear icon and a short message instead of a fixed button at the top
- **Flight log in past tense with altitude:** e.g. "Descent started from FL150", "Step climb from FL350"
- **Waypoints on the map:** the name appears as an easy-to-read light tag on hover

## 0.9.0-beta.4 – Feedback from the first Mac tests

- **Landing rate with sign:** the landing popup and landing card now show the rate with a minus, matching the flight
  report (e.g. −77 fpm), instead of a positive value
- **SimBrief route easier to see:** departure and arrival airports in red, waypoints and route line in orange
- **English instructions:** `README.en.md` and `docs/PILOTS.md`
- **Airport names in the report:** code and name always match (previously e.g. "EDDL" could appear with the name of the
  actual departure airport)
- **Repositioned into the air:** moving the aircraft from the ground into the air (e.g. onto final) no longer counts as
  a takeoff, but as "recording started in flight"

## 0.9.0-beta.3 – English

- **English interface:** Flarelog speaks German or English – automatically based on the system language or switchable
  under Settings → Language. Also applies to the flight log, messages and flight reports.

## 0.9.0-beta.2 – Mac version

- **Mac version:** Flarelog.app for macOS 12+ (Apple Silicon and Intel). Runs in the background, the interface opens
  in the browser; API key in the Keychain, landing callout with the Mac voice

## 0.9.0-beta.1 – first public beta

- Live tracking via the UDP broadcast of Aerofly FS 4, flight phases and pause detection
- Landing rate with voice callout, bounces, final approach stability, rollout, departure and landing runway
  (runway slope is taken into account, floating is detected)
- Time acceleration and slew detection, check of the aircraft loaded in Aerofly against the booking
- SimBrief: load plan, route on the map, route overview (SID, enroute, STAR), planned vs. actual
- Virtual airlines with phpVMS 7: load bookings, submit PIREPs (also free flights), airline edition via `airline.json`
- Live tracking: flight on the airline's live map from the moment you start taxiing
- "Copy data" for manual PIREP forms
- Weather window with METAR and TAF; optionally real time and departure weather when Aerofly starts
- Flight reports as text and JSON
- Steep runways like Courchevel: downhill takeoff and uphill landing are detected, landing rate relative to the slope
- Bounces: the first ground contact counts; flaring doesn't count as a bounce
- Altimeter set wrong (Aerofly sends the indicated altitude) is compensated
- Traffic patterns and stop-and-go: no false go-around, a new takeoff is detected
